using System;
using System.Globalization;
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
    /// CREATE SERVER settings (reached from MapSelectScene("host")): server name, max players, PvP on/off, port.
    /// START → bird selection → gameplay; the server then runs inside this game until the host leaves.
    /// </summary>
    public sealed class HostSetupScene : Scene
    {
        Gui _gui;
        MenuStage _stage;
        string _name = "", _port = "";
        int _maxIndex;
        bool _pvp = true;
        int _modeIndex;   // 0 free roam, 1 5x5 Ranked, 2 Duel
        static readonly MatchMode[] Modes = { MatchMode.FreeRoam, MatchMode.Ranked5v5, MatchMode.Duel };
        static readonly string[] MaxOptions = { "2", "3", "4", "5", "6", "8", "10", "12", "16" };

        static string T(string k) { return Localization.T(k); }

        public override void Enter()
        {
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            _stage = new MenuStage(Engine) { ScreenOffset = 0.95f };
            var app = GameApp.Instance;
            _stage.SetBird(app.SelectedBird, ShopService.AppearanceFor(app.Profile, app.SelectedBird));
            var ms = Engine.Settings.Multiplayer;
            _name = !string.IsNullOrEmpty(ms.ServerName) ? ms.ServerName : Localization.Format("net.default_server_name", app.PlayerName);
            _port = (ms.Port > 0 ? ms.Port : NetProtocol.DefaultPort).ToString(CultureInfo.InvariantCulture);
            _maxIndex = Math.Max(0, Array.IndexOf(MaxOptions, ms.MaxPlayers.ToString(CultureInfo.InvariantCulture)));
            if (Array.IndexOf(MaxOptions, ms.MaxPlayers.ToString(CultureInfo.InvariantCulture)) < 0) _maxIndex = Array.IndexOf(MaxOptions, "8");
            if (app.Net != null && app.Net.Host) { _name = app.Net.Server.Name; _pvp = app.Net.Server.Pvp; _modeIndex = Math.Max(0, Array.IndexOf(Modes, app.Net.Server.Mode)); }
            Engine.Input.CursorLocked = false;
            Engine.Audio.PlayMusic("music/multiplayer", 2f);
        }

        public override void Exit() { if (_stage != null) _stage.Dispose(); }

        public override void OnTextInput(char c)
        {
            if (_gui.FocusedTextField == "sname") _name = Gui.AppendChar(_name, c, NetProtocol.MaxServerNameLength);
            else if (_gui.FocusedTextField == "port" && char.IsDigit(c)) _port = Gui.AppendChar(_port, c, 5);
        }

        public override void Update(float dt)
        {
            _stage.Update(dt);
            if (Engine.Input.ActionPressed("Pause") && _gui.FocusedTextField == null) { Engine.Audio.PlayUI("ui/back"); GameApp.Go("servers"); }
        }

        void Start()
        {
            int port;
            if (!int.TryParse(_port, NumberStyles.Integer, CultureInfo.InvariantCulture, out port) || port < 1024 || port > 65535) port = NetProtocol.DefaultPort;
            int max = int.Parse(MaxOptions[_maxIndex], CultureInfo.InvariantCulture);
            var mode = Modes[_modeIndex];
            var app = GameApp.Instance;
            var ms = Engine.Settings.Multiplayer;
            ms.ServerName = NetProtocol.CleanName(_name, NetProtocol.MaxServerNameLength, "Bird Server");
            if (mode == MatchMode.FreeRoam) ms.MaxPlayers = max;
            ms.Port = port;
            app.SaveSettings();
            if (mode != MatchMode.FreeRoam) max = MatchState.TeamSize(mode) * 2;
            app.Net = NetLaunch.HostServer(ms.ServerName, app.SelectedMap, max, _pvp || mode != MatchMode.FreeRoam, port, mode);
            GameApp.Go("select");
        }

        public override void Render(float dt)
        {
            _stage.Render();
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            ui.Begin(Engine.Width, Engine.Height);
            _stage.Draw(ui);
            _gui.Begin(dt);
            UiKit.Title(ui, T("net.create_server"), W, s);

            var panel = new RectF(60 * s, 100 * s, 620 * s, 560 * s);
            _gui.Panel(panel, T("net.host_settings"));
            float x = panel.X + 30 * s, w = panel.W - 60 * s, y = panel.Y + 66 * s;

            var map = MapCatalog.Get(GameApp.Instance.SelectedMap) ?? MapCatalog.All[0];
            ui.DrawTextShadow(T("net.col_map") + ": " + T(map.NameKey), new Vector2(x, y + 8 * s), 18 * s, Gui.Accent, TextAlign.Left, true, 1.5f * s);
            if (_gui.Button(new RectF(x + w - 200 * s, y, 200 * s, 40 * s), T("net.change_map"), ButtonStyle.Grey, true, 15))
                Engine.SetScene(GameApp.Instance.CreateMapSelect("host"));
            y += 58 * s;

            ui.DrawText(T("net.server_name"), new Vector2(x, y + 9 * s), 15 * s, Vector4.One, TextAlign.Left, true);
            _gui.TextField(new RectF(x + 200 * s, y, w - 200 * s, 38 * s), "sname", ref _name, "Bird Server");
            y += 54 * s;
            _modeIndex = _gui.Selector(new RectF(x, y, w, 42 * s), T("host.mode"), _modeIndex, new[] { T("mode.free_roam"), T("mode.ranked5v5"), T("mode.duel") });
            y += 54 * s;
            if (Modes[_modeIndex] == MatchMode.FreeRoam)
            {
                _maxIndex = _gui.Selector(new RectF(x, y, w, 42 * s), T("net.max_players"), _maxIndex, MaxOptions);
                y += 54 * s;
                _pvp = _gui.Toggle(new RectF(x, y, w, 42 * s), T("net.pvp"), _pvp);
                y += 54 * s;
            }
            else
            {
                y += UiKit.Paragraph(ui, T("host.mode_note"), new Vector2(x, y + 4 * s), 14 * s, w, new Vector4(1f, 0.9f, 0.6f, 1f)) + 22 * s;
            }
            ui.DrawText(T("net.port"), new Vector2(x, y + 9 * s), 15 * s, Vector4.One, TextAlign.Left, true);
            _gui.TextField(new RectF(x + 200 * s, y, 140 * s, 38 * s), "port", ref _port, NetProtocol.DefaultPort.ToString(CultureInfo.InvariantCulture));
            y += 56 * s;
            UiKit.Paragraph(ui, Localization.Format("net.host_info", _port), new Vector2(x, y), 13 * s, w, Gui.TextDim);

            if (_gui.Button(new RectF(24 * s, H - 84 * s, 220 * s, 60 * s), T("menu.back"), ButtonStyle.Grey)) GameApp.Go("servers");
            if (_gui.Button(new RectF(W - 324 * s, H - 90 * s, 300 * s, 70 * s), T("net.next_bird"), ButtonStyle.Green, true, 24)) Start();
            _gui.End();
            ui.End();
        }
    }
}
