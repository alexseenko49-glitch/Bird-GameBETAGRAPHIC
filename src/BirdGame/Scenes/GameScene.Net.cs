using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Audio;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Content.Models;
using BirdGame.Core;
using BirdGame.Gameplay;
using BirdGame.Net;
using BirdGame.Rendering;
using BirdGame.UI;

namespace BirdGame.Scenes
{
    /// <summary>
    /// Multiplayer glue: hosting (GameServer inside this process) or joining (GameClient). The host simulates NPCs and items;
    /// clients only send their bird's state / attacks / pickups / chat and draw what the host sends. Voice never leaves this PC.
    /// </summary>
    public sealed partial class GameScene
    {
        GameServer _server;
        GameClient _client;
        NetLaunch _net;
        readonly Dictionary<int, RemotePlayer> _hostRemotes = new Dictionary<int, RemotePlayer>();
        readonly Dictionary<int, RemoteVisual> _remoteVis = new Dictionary<int, RemoteVisual>();
        readonly List<NpcTarget> _npcTargets = new List<NpcTarget>();
        bool[] _npcNetVisible;
        Vector3[] _npcNetPos;
        float _stateTimer;
        string _disconnectReason;
        readonly System.Diagnostics.Stopwatch _netClock = System.Diagnostics.Stopwatch.StartNew();

        sealed class RemoteVisual
        {
            public BirdVisual Visual;
            public BirdLevel Level = BirdLevel.Mid;
            public BirdAnimator Anim;
            public string Bird;
            public float AttackAnim;
            public float StepAccum;
        }

        bool Multiplayer { get { return _server != null || _client != null; } }
        bool NetPvp { get { return _server != null ? _server.Config.Pvp : _client != null && _client.Pvp; } }
        double NetNow { get { return _client != null ? _client.Now : _netClock.Elapsed.TotalSeconds; } }

        IEnumerable<RemotePlayer> RemotePlayers()
        {
            if (_client != null) { foreach (var rp in _client.Players.Values) if (rp.HasState) yield return rp; }
            else foreach (var rp in _hostRemotes.Values) if (rp.HasState) yield return rp;
        }

        RemotePlayer FindRemote(int id)
        {
            RemotePlayer rp;
            if (_client != null) return _client.Players.TryGetValue(id, out rp) ? rp : null;
            return _hostRemotes.TryGetValue(id, out rp) ? rp : null;
        }

        int PlayerCountNet { get { return _server != null ? _server.PlayerCount : _client != null ? _client.Players.Count + 1 : 1; } }

        NetPlayerInfo LocalInfo()
        {
            var info = new NetPlayerInfo { Name = GameApp.Instance.PlayerName, Bird = _birdId, Elo = Profile.Elo };
            List<string> eq;
            if (Profile.Equipped.TryGetValue(_birdId, out eq)) info.Cosmetics.AddRange(eq);
            return info;
        }

        /// <summary>Before the world is created: start the server or connect. Returns the map + seed to load.</summary>
        void NetPrepare(ref string mapId, ref int seed)
        {
            if (_net == null) return;
            if (_net.Host)
            {
                var cfg = _net.Server;
                cfg.MapId = mapId; seed = cfg.Seed;
                _server = new GameServer(cfg);
                try { _server.Start(); }
                catch (Exception ex)
                {
                    _server = null;
                    throw new InvalidOperationException(Localization.Format("net.error.port_in_use", cfg.Port) + " (" + ex.Message + ")");
                }
                _server.AddHost(LocalInfo());
                return;
            }
            _client = new GameClient(LocalInfo());
            if (!_client.Connect(_net.Address, _net.Port, 6000))
            {
                string reason = _client.Reason ?? "unreachable";
                _client = null;
                throw new InvalidOperationException(Localization.Format("net.error.connect", _net.Address + ":" + _net.Port) + " " + T("net.reason." + reason));
            }
            mapId = _client.MapId; seed = _client.Seed;
        }

        /// <summary>After the world, NPCs and items exist.</summary>
        void NetAttach()
        {
            if (_server != null)
            {
                _server.Npcs = _npcs; _server.Items = _items;
                _server.TimeOfDay = () => _clock.TimeOfDay;
                _server.Day = () => _clock.Day;
                _session.PostSystem(Localization.Format("net.hosting", _server.Config.Name, _server.Port), 0);
                _session.PostSystem(Localization.Format("net.id_share", _server.Config.Id), 0);
                foreach (var ip in LocalAddresses()) _session.PostSystem(Localization.Format("net.your_address", ip + ":" + _server.Port), 0);
            }
            if (_client != null)
            {
                _npcNetVisible = new bool[_npcs.Birds.Count];
                _npcNetPos = new Vector3[_npcs.Birds.Count];
                ApplyItemBits();
                _clock.TimeOfDay = _client.TimeOfDay; _clock.Day = Math.Max(1, _client.Day);
                _session.PostSystem(Localization.Format("net.joined", _client.ServerName), 0);
                if (!string.IsNullOrEmpty(_client.ServerId)) _session.PostSystem(Localization.Format("net.server_id", _client.ServerId), 0);
            }
        }

        static List<string> LocalAddresses()
        {
            var l = new List<string>();
            try
            {
                foreach (var a in System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName()))
                    if (a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !System.Net.IPAddress.IsLoopback(a)) l.Add(a.ToString());
            }
            catch { }
            if (l.Count > 3) l.RemoveRange(3, l.Count - 3);
            return l;
        }

        bool NpcVisibleNet(int i) { return _npcNetVisible == null || (i < _npcNetVisible.Length && _npcNetVisible[i]); }

        NetPlayerState LocalNetState()
        {
            var f = NetPlayerFlags.None;
            if (_player.Airborne) f |= NetPlayerFlags.Airborne;
            if (_player.Flapping) f |= NetPlayerFlags.Flapping;
            if (_player.State == MoveState.Swim) f |= NetPlayerFlags.Swimming;
            if (_combat.Stunned) f |= NetPlayerFlags.Stunned;
            if (_player.Stats.IsDead) f |= NetPlayerFlags.KnockedOut;
            if (_combat.Dodging || _combat.Invulnerable && _combat.DodgeTime > 0) f |= NetPlayerFlags.Dodging;
            if (_combat.Charging) f |= NetPlayerFlags.Charging;
            if (_player.Sliding) f |= NetPlayerFlags.Sliding;
            if (_player.Hovering) f |= NetPlayerFlags.Hovering;
            if (_player.Diving) f |= NetPlayerFlags.Diving;
            if (_species.Ability == AbilityKind.ShadowFlight && _player.Ability.IsActive) f |= NetPlayerFlags.Ghost;
            if (_species.Ability == AbilityKind.SilentSwoop && _player.Ability.IsActive) f |= NetPlayerFlags.Ghost;
            return new NetPlayerState
            {
                Id = LocalId, Position = _player.Position, Velocity = _player.Velocity, Yaw = _player.Yaw, Pitch = _player.BodyPitch,
                Bank = _player.Bank, Flags = f, Hp = _player.Stats.Hp, MaxHp = _player.Stats.MaxHp,
                AttackSeq = _attackSeq, LastAttack = _combat.LastAttack, Charge = _combat.Charge01,
            };
        }

        /// <summary>Before NpcManager.Update on the host / Local Mode: every living player is a potential NPC target.</summary>
        IList<NpcTarget> BuildNpcTargets(float visibility)
        {
            if (_server != null) { _server.FillNpcTargets(_npcTargets, visibility); return _npcTargets; }
            _npcTargets.Clear();
            _npcTargets.Add(new NpcTarget
            {
                Id = 0, Position = _player.Position, Radius = Math.Max(0.2f, _species.Radius), Visibility = visibility,
                Alive = !_player.Stats.IsDead, Invulnerable = _combat.Dodging, Defense = _species.Combat.Defense,
            });
            return _npcTargets;
        }

        void NetUpdate(float dt)
        {
            if (!Multiplayer) return;
            var st = LocalNetState();
            if (_server != null)
            {
                _server.SetHostState(st);
                _server.Tick(dt);
                foreach (var m in _server.NewChat) ReceiveChat(m);
                foreach (var p in _server.Joined) OnPlayerJoined(p);
                foreach (var p in _server.Left) OnPlayerLeft(p);
                foreach (var h in _server.Hits) OnHit(h);
                double now = NetNow;
                var seen = new HashSet<int>();
                foreach (var s in _server.PlayerStates())
                {
                    if (s.Id == GameServer.HostId) continue;
                    seen.Add(s.Id);
                    RemotePlayer rp;
                    if (!_hostRemotes.TryGetValue(s.Id, out rp))
                    {
                        NetPlayerInfo info = null;
                        foreach (var pi in _server.PlayerInfos) if (pi.Id == s.Id) info = pi;
                        if (info == null) continue;
                        rp = new RemotePlayer { Info = info };
                        _hostRemotes[s.Id] = rp;
                    }
                    rp.Push(now, s);
                }
                foreach (var id in new List<int>(_hostRemotes.Keys)) if (!seen.Contains(id)) _hostRemotes.Remove(id);
            }
            else
            {
                _stateTimer -= dt;
                if (_stateTimer <= 0) { _stateTimer = 1f / NetProtocol.ClientStateRate; _client.SendState(st); }
                _client.Poll(dt);
                foreach (var m in _client.NewChat) ReceiveChat(m);
                foreach (var p in _client.Joined) OnPlayerJoined(p);
                foreach (var p in _client.Left) OnPlayerLeft(p);
                foreach (var h in _client.Hits) OnHit(h);
                foreach (var kv in _client.Pickups) if (kv.Key == _client.LocalId) CollectItem(kv.Value);
                if (_client.ItemsUpdated) ApplyItemBits();
                if (_client.NpcsUpdated) ApplyNpcSnapshot();
                if (_client.TimeUpdated && Math.Abs(_client.TimeOfDay - _clock.TimeOfDay) > 0.002f) { _clock.TimeOfDay = _client.TimeOfDay; _clock.Day = Math.Max(1, _client.Day); }
                if (_client.Status != ClientStatus.Connected && _overlay != Overlay.Disconnected)
                {
                    _disconnectReason = _client.Reason ?? "lost";
                    CloseOverlay();
                    _overlay = Overlay.Disconnected;
                    Engine.Audio.PlayUI("ui/player_leave");
                }
                SmoothNpcs(dt);
            }
            UpdateRemoteVisuals(dt);
        }

        void ReceiveChat(ChatMessage m)
        {
            _session.Receive(new ChatMessage { Sender = m.Sender, Text = m.Text, Time = _time });
            if (Args.Get("netlog") == "1") Log.Info("netlog: chat " + m.Sender + ": " + m.Text);
            if (m.Sender != GameApp.Instance.PlayerName) Engine.Audio.PlayUI("ui/chat_message");
        }

        void OnPlayerJoined(NetPlayerInfo p)
        {
            _session.PostSystem(Localization.Format("net.player_joined", p.Name), _time);
            _toasts.Add(Localization.Format("net.player_joined", p.Name), T(BirdSpecies.Get(p.Bird).NameKey), 3f, new Vector4(0.6f, 0.9f, 1f, 1));
            Engine.Audio.PlayUI("ui/player_join");
        }

        void OnPlayerLeft(NetPlayerInfo p)
        {
            _session.PostSystem(Localization.Format("net.player_left", p.Name), _time);
            Engine.Audio.PlayUI("ui/player_leave");
            RemoteVisual v;
            if (_remoteVis.TryGetValue(p.Id, out v)) { v.Visual.Dispose(); _remoteVis.Remove(p.Id); }
        }

        void ApplyItemBits()
        {
            var bits = _client.ItemActive;
            int n = Math.Min(bits.Length, _items.Points.Count);
            for (int i = 0; i < n; i++) _items.Points[i].Active = bits[i];
        }

        void ApplyNpcSnapshot()
        {
            for (int i = 0; i < _npcNetVisible.Length; i++) _npcNetVisible[i] = false;
            foreach (var kv in _client.Npcs)
            {
                int i = kv.Key;
                if (i < 0 || i >= _npcs.Birds.Count) continue;
                var b = _npcs.Birds[i];
                Vector3 old = b.Position;
                bool wasVisible = _npcNetVisible[i] || b.Hp > 0;
                kv.Value.ApplyTo(b);
                _npcNetPos[i] = b.Position;
                // keep the smoothed position unless the bird jumped far (first sight / teleport)
                if (wasVisible && Vector3.DistanceSquared(old, b.Position) < 15f * 15f) b.Position = old;
                _npcNetVisible[i] = true;
            }
        }

        void SmoothNpcs(float dt)
        {
            for (int i = 0; i < _npcs.Birds.Count; i++)
            {
                if (!_npcNetVisible[i]) continue;
                var b = _npcs.Birds[i];
                var prev = b.Position;
                b.Position = MathX.Damp(b.Position, _npcNetPos[i], 12f, dt);
                b.Velocity = dt > 0 ? (b.Position - prev) / dt : Vector3.Zero;
                if (b.HitFlash > 0) b.HitFlash -= dt;
                b.SinceStrike += dt;
            }
        }

        float _netLogT;

        void UpdateRemoteVisuals(float dt)
        {
            double now = NetNow;
            if (Args.Get("netlog") == "1")
            {
                // --set netlog=1: every 2 s log where this player and every remote player are (multiplayer tests)
                _netLogT -= dt;
                if (_netLogT <= 0f)
                {
                    _netLogT = 2f;
                    var sb = new System.Text.StringBuilder("netlog: me " + LocalId + " at " + Fmt(_player.Position) + " hp " + _player.Stats.Hp.ToString("0"));
                    foreach (var rp in RemotePlayers())
                    {
                        var sp = rp.Sample(now).Position;
                        Vector2 sc;
                        bool on = Project(sp + Vector3.UnitY * 0.5f, 1f, 1f, out sc);
                        sb.Append(" | " + rp.Info.Id + " '" + rp.Info.Name + "' at " + Fmt(sp) + " hp " + rp.Latest.Hp.ToString("0")
                            + (on ? " on screen " + sc.X.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "," + sc.Y.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : " off screen"));
                    }
                    sb.Append(" | cam " + Fmt(_cam.Position));
                    Log.Info(sb.ToString());
                }
            }
            foreach (var rp in RemotePlayers())
            {
                RemoteVisual v;
                if (!_remoteVis.TryGetValue(rp.Info.Id, out v) || v.Bird != rp.Info.Bird)
                {
                    if (v != null) v.Visual.Dispose();
                    var app = new BirdAppearance();
                    foreach (var c in rp.Info.Cosmetics) ShopService.Apply(app, c);
                    var vis = new BirdVisual(Engine, rp.Info.Bird, app);
                    v = new RemoteVisual { Visual = vis, Anim = new BirdAnimator(vis.Model), Bird = rp.Info.Bird };
                    _remoteVis[rp.Info.Id] = v;
                }
                if (rp.Latest.AttackSeq != rp.SeenAttackSeq)
                {
                    rp.SeenAttackSeq = rp.Latest.AttackSeq;
                    v.AttackAnim = rp.Latest.LastAttack == AttackKind.Charged ? 0.55f : 0.35f;
                    var k = rp.Latest.LastAttack;
                    bool heavy = k == AttackKind.Charged || k == AttackKind.PeckFinisher || k == AttackKind.DiveStrike || k == AttackKind.AbilityStrike;
                    Engine.Audio.PlayAt(heavy ? "sfx/attack_whoosh_heavy" : "sfx/attack_whoosh", rp.Latest.Position, AudioBus.Effects, 0.8f, 1f, 3f, 50f);
                }
                if (v.AttackAnim > 0) v.AttackAnim -= dt;
                var s = rp.Sample(now);
                v.Anim.Update(dt, RemoteAnim(s, v));
            }
        }

        static string Fmt(Vector3 v) { return "(" + v.X.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ", " + v.Y.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ", " + v.Z.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ")"; }

        BirdAnimParams RemoteAnim(NetPlayerState s, RemoteVisual v)
        {
            var sp = BirdSpecies.Get(v.Bird);
            float hs = new Vector2(s.Velocity.X, s.Velocity.Z).Length();
            var a = new BirdAnimParams { FlapRate = 1f, Bank = s.Bank, Pitch = s.Pitch, Speed = s.Has(NetPlayerFlags.Airborne) ? s.Velocity.Length() : hs };
            if (s.Has(NetPlayerFlags.Airborne))
                a.Mode = s.Has(NetPlayerFlags.Diving) ? BirdLocomotion.Dive : s.Has(NetPlayerFlags.Hovering) ? BirdLocomotion.Hover : s.Has(NetPlayerFlags.Flapping) ? BirdLocomotion.Fly : BirdLocomotion.Glide;
            else if (s.Has(NetPlayerFlags.Swimming)) a.Mode = BirdLocomotion.Swim;
            else if (v.AttackAnim > 0) a.Mode = BirdLocomotion.Peck;
            else if (hs < 0.15f) a.Mode = BirdLocomotion.Idle;
            else a.Mode = hs <= sp.WalkSpeed * 1.15f ? BirdLocomotion.Walk : BirdLocomotion.Run;
            ApplyCombatAnim(ref a, s.Has(NetPlayerFlags.Stunned), s.Has(NetPlayerFlags.KnockedOut), s.Has(NetPlayerFlags.Charging) ? s.Charge : 0f, v.AttackAnim, s.Has(NetPlayerFlags.Sliding),
                s.Has(NetPlayerFlags.Dodging), 1f, false);
            return a;
        }

        void DrawRemotePlayers(SceneRenderer r)
        {
            double now = NetNow;
            foreach (var rp in RemotePlayers())
            {
                RemoteVisual v;
                if (!_remoteVis.TryGetValue(rp.Info.Id, out v)) continue;
                var s = rp.Sample(now);
                if (!_cam.SphereVisible(s.Position, 2f)) continue;
                float pitch = s.Pitch;
                float d = Vector3.Distance(s.Position, _cam.Position);
                v.Level = _birdLod.Choose(v.Visual.Size, d, v.Visual.Triangles, v.Visual.HasMid, -1, v.Level);
                v.Visual.Draw(r, BirdVisual.World(s.Position, s.Yaw, pitch, s.Bank), v.Anim, s.Has(NetPlayerFlags.Ghost), v.Level, StandIn(v.Visual, d, v.Level, v.Anim));
            }
        }

        void DrawRemoteNameTags(UIRenderer ui, float s, float W, float H)
        {
            double now = NetNow;
            foreach (var rp in RemotePlayers())
            {
                var st = rp.Sample(now);
                float d = Vector3.Distance(st.Position, _cam.Position);
                if (d > 120f) continue;
                RemoteVisual v;
                float h = _remoteVis.TryGetValue(rp.Info.Id, out v) ? v.Visual.Model.Height : 0.4f;
                Vector2 sc;
                if (!Project(st.Position + Vector3.UnitY * (h + 0.45f), W, H, out sc)) continue;
                float a = 1f - MathX.Clamp01((d - 80f) / 40f);
                string name = (rp.Info.IsHost ? "★ " : "") + rp.Info.Name;
                var size = ui.MeasureText(name, 14 * s, true);
                var r = RectF.Centered(sc, size.X + 14 * s, 22 * s);
                int team = InMatch ? TeamOfId(rp.Info.Id) : -1;
                var bg = team >= 0 ? new Vector4(TeamColors[team].X * 0.3f, TeamColors[team].Y * 0.3f, TeamColors[team].Z * 0.35f, 0.75f * a) : new Vector4(0.02f, 0.08f, 0.2f, 0.6f * a);
                ui.FillRoundedRect(r, 8 * s, bg);
                ui.DrawText(name, new Vector2(sc.X, r.Y + 3 * s), 14 * s, new Vector4(0.75f, 0.92f, 1f, a), TextAlign.Center, true);
                if (d < 35f && st.MaxHp > 0)
                {
                    var hb = new RectF(r.X + 4 * s, r.Bottom + 3 * s, r.W - 8 * s, 5 * s);
                    ui.FillRect(hb, new Vector4(0, 0, 0, 0.5f * a));
                    var hc = team >= 0 ? TeamColors[team] : new Vector4(0.3f, 0.9f, 0.4f, 1f);
                    ui.FillRect(new RectF(hb.X, hb.Y, hb.W * MathX.Clamp01(st.Hp / st.MaxHp), hb.H), new Vector4(hc.X, hc.Y, hc.Z, a));
                }
            }
        }

        /// <summary>Player list (hold P).</summary>
        void DrawPlayerList(UIRenderer ui, float s, float W, float H)
        {
            var rows = new List<string[]>();
            if (_server != null)
            {
                foreach (var p in _server.PlayerInfos) rows.Add(new[] { (p.IsHost ? "★ " : "") + p.Name, T(BirdSpecies.Get(p.Bird).NameKey), MatchTag(p.Id, p.Elo) + (p.Id == LocalId ? T("net.you") : "") });
            }
            else if (_client != null)
            {
                rows.Add(new[] { GameApp.Instance.PlayerName, T(_species.NameKey), MatchTag(LocalId, Profile.Elo) + T("net.you") + "  •  " + _client.RttMs + " ms" });
                foreach (var rp in _client.Players.Values) rows.Add(new[] { (rp.Info.IsHost ? "★ " : "") + rp.Info.Name, T(BirdSpecies.Get(rp.Info.Bird).NameKey), MatchTag(rp.Info.Id, rp.Info.Elo) });
            }
            else rows.Add(new[] { GameApp.Instance.PlayerName, T(_species.NameKey), T("net.local_mode") });
            float rowH = 34 * s;
            var panel = RectF.Centered(new Vector2(W / 2, H * 0.4f), (InMatch ? 720 : 560) * s, 90 * s + rows.Count * rowH);
            ui.FillRoundedRect(panel, 14 * s, new Vector4(0.02f, 0.06f, 0.15f, 0.88f));
            ui.StrokeRoundedRect(panel, 14 * s, new Vector4(0.45f, 0.7f, 1f, 0.6f));
            string title = _server != null ? _server.Config.Name : _client != null ? _client.ServerName : T("menu.local_mode");
            ui.DrawTextShadow(title, new Vector2(panel.Center.X, panel.Y + 12 * s), 24 * s, Vector4.One, TextAlign.Center, true, 2 * s);
            string sid = _server != null ? _server.Config.Id : _client != null ? _client.ServerId : "";
            string sub = Multiplayer ? Localization.Format("net.players_count", PlayerCountNet, _server != null ? _server.Config.MaxPlayers : _client.MaxPlayers) + "  •  " + T(NetPvp ? "net.pvp_on" : "net.pvp_off")
                + (string.IsNullOrEmpty(sid) ? "" : "  •  " + Localization.Format("net.id_short", sid)) : "";
            ui.DrawText(sub, new Vector2(panel.Center.X, panel.Y + 44 * s), 15 * s, new Vector4(0.75f, 0.85f, 1f, 1), TextAlign.Center, false);
            float y = panel.Y + 74 * s;
            foreach (var row in rows)
            {
                ui.FillRoundedRect(new RectF(panel.X + 16 * s, y, panel.W - 32 * s, rowH - 4 * s), 6 * s, new Vector4(1, 1, 1, 0.06f));
                ui.DrawText(row[0], new Vector2(panel.X + 28 * s, y + 6 * s), 17 * s, Vector4.One, TextAlign.Left, true);
                ui.DrawText(row[1], new Vector2(panel.X + 300 * s, y + 7 * s), 15 * s, new Vector4(0.8f, 0.9f, 1f, 1), TextAlign.Left, false);
                ui.DrawText(row[2], new Vector2(panel.Right - 28 * s, y + 7 * s), 15 * s, new Vector4(0.7f, 1f, 0.7f, 1), TextAlign.Right, false);
                y += rowH;
            }
        }

        /// <summary>"Blue • Gold II  " in a match (team + rank), empty in free roam.</summary>
        string MatchTag(int id, int elo)
        {
            if (!InMatch) return "";
            int t = TeamOfId(id);
            if (t < 0 && _server != null) t = _server.TeamOf(id);
            return (t == 0 ? T("match.blue") : t == 1 ? T("match.red") : "") + "  •  " + RankName(RankTable.For(elo)) + " (" + elo + ")  ";
        }

        void DrawDisconnected(UIRenderer ui, float s, float W, float H)
        {
            UiKit.Dim(ui, W, H, 0.6f);
            var panel = RectF.Centered(new Vector2(W / 2, H / 2), 620 * s, 260 * s);
            ui.FillRoundedRect(panel, 16 * s, new Vector4(0.03f, 0.07f, 0.16f, 0.95f));
            ui.StrokeRoundedRect(panel, 16 * s, new Vector4(1f, 0.55f, 0.45f, 0.8f));
            ui.DrawTextShadow(T("net.disconnected"), new Vector2(W / 2, panel.Y + 26 * s), 30 * s, Vector4.One, TextAlign.Center, true, 2 * s);
            ui.DrawText(T("net.reason." + (_disconnectReason ?? "lost")), new Vector2(W / 2, panel.Y + 84 * s), 18 * s, new Vector4(0.85f, 0.9f, 1f, 1), TextAlign.Center, false);
            if (_gui.Button(RectF.Centered(new Vector2(W / 2, panel.Bottom - 54 * s), 320 * s, 56 * s), T("net.back_to_servers"), ButtonStyle.Blue, true, 20))
                GameApp.Go("servers");
        }

        void ShutdownNet()
        {
            if (_server != null) { _server.HostLeave(); _server = null; }
            if (_client != null) { _client.Leave(); _client = null; }
            foreach (var v in _remoteVis.Values) v.Visual.Dispose();
            _remoteVis.Clear();
            GameApp.Instance.Net = null;
        }
    }
}
