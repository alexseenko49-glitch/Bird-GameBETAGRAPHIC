using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Core;
using BirdGame.Gameplay;
using BirdGame.Net;
using BirdGame.Rendering;
using BirdGame.UI;
using BirdGame.World;

namespace BirdGame.Scenes
{
    /// <summary>
    /// MULTIPLAYER: LAN server list (UDP discovery, refresh, ping), Direct connect (IP[:port]) and Create Server.
    /// If no server is found the screen offers to create one. Joining → bird selection → gameplay (GameScene connects).
    /// </summary>
    public sealed class ServerBrowserScene : Scene
    {
        Gui _gui;
        MenuStage _stage;
        LanDiscovery _lan;
        List<ServerInfo> _servers = new List<ServerInfo>();
        int _selected = -1;
        float _sinceRefresh, _autoRefresh;
        string _name = "", _direct = "", _error;
        string _pendingId; float _pendingTime; // Direct connect by server ID: waiting for a discovery reply

        static string T(string k) { return Localization.T(k); }

        public override void Enter()
        {
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            _stage = new MenuStage(Engine) { ScreenOffset = 0.64f, Zoom = 0.85f };
            var app = GameApp.Instance;
            _stage.SetBird(app.SelectedBird, ShopService.AppearanceFor(app.Profile, app.SelectedBird));
            var ms = Engine.Settings.Multiplayer;
            _name = app.PlayerName;
            _direct = app.Args.Get("direct", ms.LastDirectAddress ?? "");
            Engine.Input.CursorLocked = false;
            Engine.Audio.PlayMusic("music/multiplayer", 2f);
            _lan = new LanDiscovery(app.Args.Has("discoveryport") ? (int)app.Args.GetFloat("discoveryport", NetProtocol.DiscoveryPort) : NetProtocol.DiscoveryPort);
            Refresh();
        }

        public override void Exit()
        {
            if (_lan != null) _lan.Dispose();
            if (_stage != null) _stage.Dispose();
            SaveName();
        }

        void SaveName()
        {
            var ms = Engine.Settings.Multiplayer;
            string clean = NetProtocol.CleanName(_name, NetProtocol.MaxNameLength, "");
            if (clean.Length > 0 && clean != ms.PlayerName) { ms.PlayerName = clean; GameApp.Instance.SaveSettings(); }
        }

        void Refresh()
        {
            _lan.Refresh();
            _sinceRefresh = 0; _autoRefresh = 6f; _error = null;
            Engine.Audio.PlayUI("ui/click");
        }

        public override void OnTextInput(char c)
        {
            if (_gui.FocusedTextField == "name") _name = Gui.AppendChar(_name, c, NetProtocol.MaxNameLength);
            else if (_gui.FocusedTextField == "direct") _direct = Gui.AppendChar(_direct, c, 64);
        }

        public override void Update(float dt)
        {
            _stage.Update(dt);
            _sinceRefresh += dt;
            _autoRefresh -= dt;
            if (_autoRefresh <= 0) { _lan.Refresh(); _autoRefresh = 6f; _sinceRefresh = 0; }
            var list = _lan.Servers;
            if (list.Count > _servers.Count) Engine.Audio.PlayUI("ui/server_found");
            // keep the selection on the same server across refreshes
            string selKey = _selected >= 0 && _selected < _servers.Count ? _servers[_selected].Endpoint : null;
            if (list.Count > 0 || _sinceRefresh > 1.5f) _servers = list;
            _selected = selKey == null ? -1 : _servers.FindIndex(x => x.Endpoint == selKey);
            if (_pendingId != null)
            {
                var f = _lan.Find(_pendingId);
                if (f != null) { string id = _pendingId; _pendingId = null; if (f.Compatible && !f.Full) Join(f.Address, f.Port); else { _error = Localization.Format("net.id_not_found", id); Engine.Audio.PlayUI("ui/error"); } }
                else
                {
                    _pendingTime += dt;
                    if (_pendingTime > 0.5f && _pendingTime - dt <= 0.5f) _lan.Refresh();
                    if (_pendingTime > 3.5f) { _error = Localization.Format("net.id_not_found", _pendingId); _pendingId = null; Engine.Audio.PlayUI("ui/error"); }
                }
            }
            if (Engine.Input.ActionPressed("Pause") && _gui.FocusedTextField == null) { Engine.Audio.PlayUI("ui/back"); GameApp.Go("menu"); }
        }

        void Join(string host, int port)
        {
            SaveName();
            GameApp.Instance.Net = NetLaunch.Join(host, port);
            GameApp.Go("select");
        }

        void CreateServer()
        {
            SaveName();
            var app = GameApp.Instance;
            app.Net = null;
            Engine.SetScene(app.CreateMapSelect("host"));
        }

        public override void Render(float dt)
        {
            _stage.Render();
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            ui.Begin(Engine.Width, Engine.Height);
            _stage.Draw(ui);
            _gui.Begin(dt);
            UiKit.Title(ui, T("net.title"), W, s);

            // ---- player name ----
            var top = new RectF(40 * s, 84 * s, 760 * s, 64 * s);
            ui.DrawTextShadow(T("net.your_name"), new Vector2(top.X, top.Y + 4 * s), 15 * s, Gui.TextDim, TextAlign.Left, true, 1f);
            _gui.TextField(new RectF(top.X + 150 * s, top.Y, 300 * s, 36 * s), "name", ref _name, T("net.name_placeholder"));

            // ---- server list ----
            var panel = new RectF(40 * s, 136 * s, 760 * s, Math.Max(240f, Math.Min(400f, H / s - 400f)) * s); // leaves room for direct connect + BACK
            _gui.Panel(panel, T("net.lan_servers"));
            float y = panel.Y + 58 * s;
            float rowH = 54 * s;
            // header
            ui.DrawText(T("net.col_server"), new Vector2(panel.X + 24 * s, y), 13 * s, Gui.TextDim, TextAlign.Left, true);
            ui.DrawText(T("net.col_map"), new Vector2(panel.X + 330 * s, y), 13 * s, Gui.TextDim, TextAlign.Left, true);
            ui.DrawText(T("net.col_players"), new Vector2(panel.X + 520 * s, y), 13 * s, Gui.TextDim, TextAlign.Center, true);
            ui.DrawText(T("net.col_ping"), new Vector2(panel.Right - 40 * s, y), 13 * s, Gui.TextDim, TextAlign.Right, true);
            y += 22 * s;
            if (_servers.Count == 0)
            {
                bool searching = _sinceRefresh < 1.5f;
                string msg = searching ? T("net.searching") + new string('.', 1 + (int)(_sinceRefresh * 3) % 3) : T("net.no_servers");
                ui.DrawTextShadow(msg, new Vector2(panel.Center.X, y + 60 * s), 20 * s, Vector4.One, TextAlign.Center, true, 1.5f * s);
                if (!searching)
                {
                    ui.DrawTextShadow(T("net.no_servers_hint"), new Vector2(panel.Center.X, y + 94 * s), 14 * s, Gui.TextDim, TextAlign.Center, false, 1f);
                    // low screens (phones): no room, the button under the list does the same
                    if (y + 195 * s < panel.Bottom && _gui.Button(RectF.Centered(new Vector2(panel.Center.X, y + 170 * s), 340 * s, 50 * s), T("net.create_own"), ButtonStyle.Green, true, 17)) CreateServer();
                }
            }
            ui.PushClip(new RectF(panel.X, y, panel.W, panel.Bottom - y - 8 * s));
            for (int i = 0; i < _servers.Count; i++)
            {
                var sv = _servers[i];
                var r = new RectF(panel.X + 14 * s, y + i * (rowH + 6 * s), panel.W - 28 * s, rowH);
                bool sel = i == _selected;
                if (_gui.Button(r, "", sel ? ButtonStyle.Blue : ButtonStyle.Tab)) { _selected = i; }
                var map = MapCatalog.Get(sv.MapId);
                var textCol = sv.Compatible ? Vector4.One : new Vector4(0.7f, 0.7f, 0.7f, 1);
                ui.DrawTextShadow(sv.Name, new Vector2(r.X + 12 * s, r.Y + 6 * s), 18 * s, textCol, TextAlign.Left, true, 1f);
                if (sv.Id != "")
                {
                    // server ID tag right after the name
                    float nx = r.X + 12 * s + ui.MeasureText(sv.Name, 18 * s, true).X + 10 * s;
                    string tag = "#" + sv.Id;
                    var tr = new RectF(nx, r.Y + 7 * s, ui.MeasureText(tag, 12 * s, true).X + 12 * s, 19 * s);
                    ui.FillRoundedRect(tr, 6 * s, new Vector4(0.05f, 0.12f, 0.28f, 0.75f));
                    ui.DrawText(tag, new Vector2(tr.X + 6 * s, tr.Y + 3 * s), 12 * s, new Vector4(1f, 0.86f, 0.4f, 1), TextAlign.Left, true);
                }
                if (sv.Mode != BirdGame.Gameplay.MatchMode.FreeRoam)
                {
                    // mode tag (5x5 Ranked / Duel) at the right end of the name column
                    string mt = T(sv.Mode == BirdGame.Gameplay.MatchMode.Duel ? "mode.duel" : "mode.ranked5v5");
                    float mw = ui.MeasureText(mt, 12 * s, true).X + 12 * s;
                    var mr = new RectF(panel.X + 318 * s - mw, r.Y + 30 * s, mw, 18 * s);
                    ui.FillRoundedRect(mr, 6 * s, sv.Mode == BirdGame.Gameplay.MatchMode.Duel ? new Vector4(0.55f, 0.12f, 0.12f, 0.85f) : new Vector4(0.45f, 0.3f, 0.05f, 0.85f));
                    ui.DrawText(mt, new Vector2(mr.X + 6 * s, mr.Y + 2 * s), 12 * s, Vector4.One, TextAlign.Left, true);
                }
                string sub = (sv.HostName != "" ? "★ " + sv.HostName + "  •  " : "") + sv.Endpoint + (sv.Pvp ? "  •  " + T("net.pvp_on") : "  •  " + T("net.pvp_off"));
                if (!sv.Compatible) sub = T("net.incompatible") + "  •  " + sub;
                ui.DrawText(sub, new Vector2(r.X + 12 * s, r.Y + 30 * s), 12 * s, Gui.TextDim, TextAlign.Left, false);
                ui.DrawText(map != null ? T(map.NameKey) : sv.MapId, new Vector2(panel.X + 330 * s, r.Y + 16 * s), 15 * s, textCol, TextAlign.Left, false);
                ui.DrawText(sv.Players + " / " + sv.MaxPlayers, new Vector2(panel.X + 520 * s, r.Y + 16 * s), 16 * s, sv.Full ? new Vector4(1f, 0.5f, 0.4f, 1) : textCol, TextAlign.Center, true);
                var pc = sv.PingMs < 60 ? new Vector4(0.4f, 1f, 0.45f, 1) : sv.PingMs < 150 ? new Vector4(1f, 0.85f, 0.3f, 1) : new Vector4(1f, 0.4f, 0.35f, 1);
                ui.DrawText(sv.PingMs + " ms", new Vector2(r.Right - 26 * s, r.Y + 16 * s), 15 * s, pc, TextAlign.Right, true);
            }
            ui.PopClip();

            // ---- buttons under the list ----
            float by = panel.Bottom + 14 * s;
            if (_gui.Button(new RectF(panel.X, by, 180 * s, 44 * s), T("net.refresh"), ButtonStyle.Blue, true, 15)) Refresh();
            bool canJoin = _selected >= 0 && _selected < _servers.Count && _servers[_selected].Compatible && !_servers[_selected].Full;
            if (_gui.Button(new RectF(panel.X + 196 * s, by, 220 * s, 44 * s), T("net.join"), ButtonStyle.Green, canJoin, 16))
                Join(_servers[_selected].Address, _servers[_selected].Port);
            if (_gui.Button(new RectF(panel.Right - 280 * s, by, 280 * s, 44 * s), T("net.create_server"), ButtonStyle.Blue, true, 15)) CreateServer();

            // ---- direct connect ----
            var dc = new RectF(40 * s, by + 62 * s, 760 * s, 48 * s);
            ui.DrawTextShadow(T("net.direct"), new Vector2(dc.X, dc.Y + 10 * s), 15 * s, Vector4.One, TextAlign.Left, true, 1f);
            bool enter = _gui.TextField(new RectF(dc.X + 170 * s, dc.Y, 360 * s, 38 * s), "direct", ref _direct, "192.168.1.20:" + NetProtocol.DefaultPort + "  /  K7QF-M2XA");
            if (_gui.Button(new RectF(dc.X + 544 * s, dc.Y, 216 * s, 38 * s), T("net.connect"), ButtonStyle.Blue, _direct.Trim().Length > 0) || (enter && _direct.Trim().Length > 0))
            {
                string host; int port;
                string id = NetProtocol.NormalizeServerId(_direct);
                if (id != null)
                {
                    // a server ID: join the LAN server that has it (discovery answers within a second)
                    _error = null;
                    var f = _lan.Find(id);
                    if (f != null && f.Compatible && !f.Full) Join(f.Address, f.Port);
                    else { _pendingId = id; _pendingTime = 0; _lan.Refresh(); }
                }
                else if (GameClient.ParseAddress(_direct, out host, out port))
                {
                    Engine.Settings.Multiplayer.LastDirectAddress = _direct.Trim();
                    GameApp.Instance.SaveSettings();
                    Join(host, port);
                }
                else { _error = T("net.bad_address"); Engine.Audio.PlayUI("ui/error"); }
            }
            ui.DrawText(T("net.direct_hint"), new Vector2(dc.X, dc.Y + 44 * s), 12 * s, Gui.TextDim, TextAlign.Left, false);
            if (_pendingId != null) ui.DrawTextShadow(Localization.Format("net.id_searching", _pendingId), new Vector2(dc.X + 170 * s, dc.Y + 62 * s), 13 * s, new Vector4(0.6f, 0.85f, 1f, 1), TextAlign.Left, true, 1f);
            else if (_error != null) ui.DrawTextShadow(_error, new Vector2(dc.X + 170 * s, dc.Y + 62 * s), 13 * s, new Vector4(1f, 0.5f, 0.4f, 1), TextAlign.Left, true, 1f);
            if (_lan.Error != null) ui.DrawText(T("net.lan_error") + " " + _lan.Error, new Vector2(panel.X + 14 * s, panel.Bottom - 22 * s), 12 * s, new Vector4(1f, 0.6f, 0.5f, 1), TextAlign.Left, false);

            if (UiKit.Back(_gui, H, s)) GameApp.Go("menu");
            UiKit.Paragraph(ui, T("net.voice_local"), new Vector2(240 * s, H - 64 * s), 12.5f * s, 460 * s, Theme.Faint);
            _gui.End();
            ui.End();
        }
    }
}
