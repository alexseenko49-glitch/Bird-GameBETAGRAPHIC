using BirdEngine.Input;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using BirdEngine.Audio;
using BirdEngine.Core;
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
using BirdGame.World;
using Silk.NET.Input;

namespace BirdGame.Scenes
{
    /// <summary>
    /// Gameplay in FOREST VALLEY: third-person bird, survival, items, NPC birds, abilities, HUD, inventory,
    /// local chat, voice reactions, pause menu, death/respawn, autosave. Split into partial files:
    /// GameScene.cs (simulation), GameScene.Hud.cs (HUD + overlays), GameScene.Audio.cs (sound).
    /// </summary>
    public sealed partial class GameScene : Scene
    {
        public static GameScene NewGame(string bird) { return new GameScene(bird, null); }
        public static GameScene FromSave(SaveGame save) { return new GameScene(save.Bird, save); }

        enum Overlay { None, Inventory, Chat, Pause, Settings, Dead, Disconnected, MatchResult }

        public const float AutosaveInterval = 120f;
        public const int SaveSlot = 1;

        readonly string _birdId;
        readonly SaveGame _save;
        readonly BirdSpecies _species;
        bool _loaded;
        int _frame;
        string _loadError;

        // world
        GameWorld _valley;
        string _mapId;
        MapInfo _mapInfo;
        ValleyWorld _world;
        readonly Camera _cam = new Camera();
        readonly Lighting _light = new Lighting();
        readonly WorldClock _clock = new WorldClock();
        readonly ThirdPersonCamera _tpc = new ThirdPersonCamera();
        float _time;

        // player
        PlayerController _player;
        BirdVisual _playerVisual;
        BirdAnimator _playerAnim;
        readonly Inventory _inv = new Inventory();
        Achievements _ach;
        Vector3 _nestPos;
        Region _region;
        readonly HashSet<string> _discovered = new HashSet<string>();
        readonly Dictionary<string, float> _runStats = new Dictionary<string, float>();
        float _playTime;
        bool _aliveSinceNightfall;
        float _callCooldown, _sipCooldown;
        bool _wasAirborne;
        float _airTimeForStat;

        // NPCs
        NpcManager _npcs;
        readonly Dictionary<string, BirdVisual> _npcVisuals = new Dictionary<string, BirdVisual>();
        BirdAnimator[] _npcAnims;
        readonly List<int> _npcDraw = new List<int>();
        bool _echoThisFrame, _calledThisFrame;
        float _echoPulse;

        // items
        ResourceField _items;
        Mesh[] _itemMeshes;
        Material[] _itemMats, _itemGlowMats;
        Mesh _ringMesh;
        Material _ringMat;
        int _nearItem = -1;
        /// <summary>_nearSea: salt water, no drinking.</summary>
        bool _nearWater, _nearSea, _onIce;

        // UI
        Gui _gui;
        SettingsPanel _settings;
        Overlay _overlay;
        readonly ToastQueue _toasts = new ToastQueue();
        LocalSession _session;
        string _chatText = "";
        bool _hudVisible = true, _debug;
        float _regionToast;
        float _autosaveTimer;
        float _deathTime;
        string _deathCause;
        float _hintTimer = 25f;
        float _savedToast;

        // voice
        bool _voiceActive;
        float _micLevel;
        float _simulatedMic = -1f;

        // automation (--set)
        readonly List<KeyValuePair<float, Action>> _timed = new List<KeyValuePair<float, Action>>();

        GameScene(string birdId, SaveGame save)
        {
            _birdId = BirdSpecies.Exists(birdId) ? birdId.ToLowerInvariant() : "parrot";
            _save = save;
            _species = BirdSpecies.Get(_birdId);
            var app = GameApp.Instance;
            _mapId = save != null ? (MapCatalog.Exists(save.Map) ? save.Map : MapCatalog.DefaultMapId) : app.SelectedMap;
            _net = save == null ? app.Net : null;
            if (_net != null && _net.Host) _mapId = _net.Server.MapId;
            _mode = save != null ? MatchMode.FreeRoam : _net != null ? (_net.Host ? _net.Server.Mode : MatchMode.FreeRoam) : app.LocalMatch;
        }

        GameArgs Args { get { return GameApp.Instance.Args; } }
        PlayerProfile Profile { get { return GameApp.Instance.Profile; } }
        static string T(string k) { return Localization.T(k); }

        public override void Enter()
        {
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            _settings = new SettingsPanel(Engine, _gui);
            Engine.Audio.StopMusic(1.5f);
        }

        void Load()
        {
            var e = Engine;
            int seed = (MapCatalog.Get(_mapId) ?? MapCatalog.All[0]).DefaultSeed;
            NetPrepare(ref _mapId, ref seed); // host: start the server; client: connect and get the host's map + seed
            if (_client != null) _mode = _client.Mode;
            _mapInfo = MapCatalog.Get(_mapId) ?? MapCatalog.All[0];
            _mapId = _mapInfo.Id;
            _valley = MapCatalog.Create(_mapId, seed);
            if (_mode != MatchMode.FreeRoam)
            {
                // the arena floor is found before the graphics are built so its tall grass can be left out (birds were hidden in it)
                _arenaCenterPre = FindArenaCenter();
                var pw = _valley as ProceduralWorld;
                if (pw != null) pw.ClearZones.Add(new Vector3(_arenaCenterPre.Value.X, ArenaRules.ClearRadius(_mode), _arenaCenterPre.Value.Z));
            }
            BirdGame.Rendering.MapGrading.Apply(Engine.Renderer, _mapId); // Extreme per-map grade (new game, continue, multiplayer)
            _valley.LoadGraphics(e);
            _world = new ValleyWorld(_valley);

            Vector3 spawn = _valley.PlayerSpawn;
            if (_client != null && _client.LocalId > 0)
            {
                // joiners appear in a ring around the host's spawn instead of inside the host's bird
                for (int k = 0; k < 8; k++)
                {
                    float ang = _client.LocalId * 2.39996f + k * 0.785f, rad = 2.6f + 0.5f * (_client.LocalId % 4);
                    float x = spawn.X + (float)Math.Cos(ang) * rad, z = spawn.Z + (float)Math.Sin(ang) * rad;
                    float wh; bool frozen;
                    if (_valley.GetWater(x, z, out wh, out frozen) && !frozen) continue;
                    if (Math.Abs(_valley.GetGroundHeight(x, z) - spawn.Y) > 1.5f) continue;
                    spawn = new Vector3(x, _valley.GetGroundHeight(x, z), z);
                    break;
                }
            }
            float yaw = 0;
            if (_save != null) { spawn = new Vector3(_save.Position[0], _save.Position[1], _save.Position[2]); yaw = _save.Yaw; }
            string sp = Args.Get("spawn");
            if (sp != null)
            {
                var parts = sp.Split(',');
                float x, y = float.NaN, z;
                if (parts.Length >= 2 && float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x))
                {
                    if (parts.Length == 3) { float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y); float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z); }
                    else float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out z);
                    spawn = new Vector3(x, float.IsNaN(y) ? _valley.GetGroundHeight(x, z) : y, z);
                }
            }
            if (Args.Has("yaw")) yaw = Args.GetFloat("yaw", 0) * MathX.Deg2Rad;

            // 0.2 hi-detail bird meshes/feather textures on High+ presets (must be set before any BirdVisual is built)
            var gs = e.Settings.Graphics;
            BirdModels.HighDetail = gs.Preset == GraphicsPreset.High || gs.Preset == GraphicsPreset.Ultra || gs.Preset == GraphicsPreset.Super || gs.Preset == GraphicsPreset.Extreme
                || (gs.Preset == GraphicsPreset.Custom && gs.TextureQuality >= 2 && gs.EffectsQuality >= 2);
            var appearance = ShopService.AppearanceFor(Profile, _birdId);
            _playerVisual = new BirdVisual(e, _birdId, appearance);
            _playerAnim = new BirdAnimator(_playerVisual.Model);
            _player = new PlayerController(_species, _world, spawn) { Yaw = yaw };
            _player.BodyHeight = Math.Max(0.1f, _playerVisual.Model.Height);
            float mh = Math.Max(0.15f, Math.Max(_playerVisual.Model.Height, _playerVisual.Model.Length * 0.6f));
            _tpc.Cast = _valley.SphereCast;
            _tpc.Configure(MathX.Clamp(mh * 4.5f, 1.2f, 7f), mh * 0.9f); // bird fills ~15 % of the screen height; mouse wheel zooms
            _tpc.Yaw = yaw;

            // nest = respawn point
            _nestPos = _valley.PlayerSpawn;
            float best = float.MaxValue;
            foreach (var n in _valley.Nests)
            {
                if (n.Species != null) continue;
                float d = Vector3.Distance(n.Position, _valley.PlayerSpawn);
                if (d < best) { best = d; _nestPos = n.Position; }
            }

            if (_save != null) RestoreSave(_save);
            else _clock.TimeOfDay = MapRules.Get(_mapId).StartTime;
            if (Args.Has("time")) _clock.TimeOfDay = Args.GetFloat("time", 0.3f) % 1f;
            _clock.Speed = Args.GetFloat("timescale", 1f);
            if (Args.Get("fly") != null && Args.Get("fly") != "0") _player.StartFlying(Math.Max(3f, Args.GetFloat("fly", 1) > 1 ? Args.GetFloat("fly", 20) : 20f));
            else if (_save != null && _save.Flying) _player.StartFlying(0);

            _ach = new Achievements(Profile);
            _session = new LocalSession(Multiplayer ? GameApp.Instance.PlayerName : T(_species.NameKey));
            if (!Multiplayer && !Phone && GameArgs.Current.Get("quiet") != "1") _session.PostSystem(T("net.chat_local"), 0); // quiet=1: trailer footage without the notice and pop-ups

            // NPCs: Local Mode density follows the effects quality; multiplayer always uses 1.0 so host and clients spawn the same birds
            int fx = Engine.Settings.Graphics.EffectsQuality;
            float density = Multiplayer ? 1f : fx == 0 ? 0.75f : fx >= 2 ? 1.2f : 1f;
            if (InMatch) density *= 0.5f; // a match: fewer ambient birds (they ignore the fight)
            int npcSeed = _mapId == MapCatalog.DefaultMapId && !Multiplayer ? 4242 : seed + 7;
            _npcs = new NpcManager(new ValleyNpcWorld(_valley), npcSeed, density, MapRules.Get(_mapId).Birds);
            _npcAnims = new BirdAnimator[_npcs.Birds.Count];
            foreach (var b in _npcs.Birds)
                if (!_npcVisuals.ContainsKey(b.Def.Id))
                {
                    try { _npcVisuals[b.Def.Id] = new BirdVisual(e, b.Def.Id, null); }
                    catch (Exception ex) { Log.Error("NPC model '" + b.Def.Id + "' failed, using robin", ex); _npcVisuals[b.Def.Id] = new BirdVisual(e, "robin", null); }
                }
            _lodCache = new BirdModelCache(e.GL);
            _birdShadows = new BirdShadows(e);
            if (Args.Get("npcdemo") == "flock") _npcs.GatherFlock(_player.Position, yaw, _valley.GetGroundHeight);
            else if (Args.Get("npcdemo") == "1") _npcs.GatherNear(_player.Position + _player.Forward * 4f, _valley.GetGroundHeight);

            _items = new ResourceField(_client != null && _client.ItemSpawns.Count > 0 ? _client.ItemSpawns : _valley.ResourceSpawns); // clients use the host's list
            if (_save != null) RestoreItemTimers(_save);
            _itemMeshes = ItemMeshes.Load(e.GL);
            int kinds = _itemMeshes.Length;
            _itemMats = new Material[kinds]; _itemGlowMats = new Material[kinds];
            for (int i = 0; i < kinds; i++)
            {
                _itemMats[i] = new Material { Roughness = (ResourceKind)i == ResourceKind.Water || (ResourceKind)i == ResourceKind.IceCrystals ? 0.15f : 0.6f, CastShadows = false };
                _itemGlowMats[i] = _itemMats[i].Clone();
                _itemGlowMats[i].Emissive = new Vector3(0.09f, 0.075f, 0.04f);
            }
            var ring = new MeshData();
            Primitives.Ring(ring, Vector3.Zero, 0.32f, 0.4f, new Vector4(1f, 0.9f, 0.4f, 1f), 32);
            _ringMesh = new Mesh(e.GL, ring);
            _ringMat = new Material { Kind = MaterialKind.Unlit, Tint = new Vector4(1f, 0.85f, 0.35f, 1f), DoubleSided = true, CastShadows = false, Emissive = new Vector3(1f, 0.85f, 0.35f) };

            _region = _valley.GetRegion(_player.Position.X, _player.Position.Z);
            Discover(_region, false);
            _regionToast = 5f;
            _aliveSinceNightfall = _clock.IsNight;

            InitCombat();
            NetAttach();
            InitMatch();
            ApplyAutomation();
            _tpc.Update(0.016f, Vector2.Zero, 0, _player.Position, _player.Yaw, _player.Airborne, 0, _valley.GetGroundHeight);
            _tpc.Snap();
            InitAudio();
            _loaded = true;
            Log.Info("Gameplay loaded: map=" + _mapId + " bird=" + _birdId + (InMatch ? " mode=" + _mode : "") + " npcs=" + _npcs.Birds.Count + " items=" + _items.Points.Count + (_net != null ? " net=" + _net.Describe() : ""));
        }

        // ================= automation (--set key=value, see docs/GAMEPLAY.md) =================
        void ApplyAutomation()
        {
            var a = Args;
            if (a.Get("hud") == "0") _hudVisible = false;
            if (a.Get("f3") == "1") _debug = true;
            if (a.Has("campitch")) _tpc.Pitch = a.GetFloat("campitch", 15) * MathX.Deg2Rad;
            if (a.Has("camyaw")) _tpc.Yaw = _player.Yaw + a.GetFloat("camyaw", 0) * MathX.Deg2Rad;
            if (a.Has("camdist")) _tpc.Distance = a.GetFloat("camdist", 3);
            if (a.Has("hp")) _player.Stats.Hp = a.GetFloat("hp", 100);
            if (a.Has("hunger")) _player.Stats.Hunger = a.GetFloat("hunger", 100);
            if (a.Has("thirst")) _player.Stats.Thirst = a.GetFloat("thirst", 100);
            if (a.Has("warmth")) _player.Stats.Warmth = a.GetFloat("warmth", 80);
            if (a.Has("stamina")) _player.Stats.Stamina = a.GetFloat("stamina", 100);
            string give = a.Get("give");
            if (give != null)
                foreach (var part in give.Split(','))
                {
                    var kv = part.Split(':');
                    foreach (var d in ItemDef.All)
                        if (d.Id == kv[0]) _inv.Add(d.Kind, kv.Length > 1 ? int.Parse(kv[1]) : 1);
                }
            if (a.Get("inventory") == "1") OpenOverlay(Overlay.Inventory);
            if (a.Get("chat") == "1")
            {
                string msg = a.Get("chatmsg", "Hello Forest Valley!");
                if (_server != null) _server.HostChat(msg); else if (_client != null) _client.SendChat(msg); else _session.SendChat(msg, 1);
                _chatText = a.Get("chattext", "");
                OpenOverlay(Overlay.Chat);
            }
            if (a.Get("pause") == "1") OpenOverlay(Overlay.Pause);
            if (a.Get("settings") == "1") OpenOverlay(Overlay.Settings);
            if (a.Get("dead") == "1") { _player.Stats.Hp = 0; }
            if (a.Has("mic")) _simulatedMic = a.GetFloat("mic", 0.8f);
            string hold = a.Get("hold");
            if (hold != null)
                foreach (var k in hold.Split(','))
                {
                    Key key;
                    if (Enum.TryParse(k, true, out key)) { var kk = key; _timed.Add(new KeyValuePair<float, Action>(a.GetFloat("holdat", 0.2f), () => Engine.Input.InjectKeyDown(kk))); }
                }
            if (a.Has("ability")) _timed.Add(new KeyValuePair<float, Action>(a.GetFloat("ability", 1f), () => Engine.Input.InjectKeyTap(Engine.Input.KeyFor("Ability"))));
            if (a.Has("call")) _timed.Add(new KeyValuePair<float, Action>(a.GetFloat("call", 1f), () => Engine.Input.InjectKeyTap(Engine.Input.KeyFor("Call"))));
            if (a.Has("interact")) _timed.Add(new KeyValuePair<float, Action>(a.GetFloat("interact", 1f), () => Engine.Input.InjectKeyTap(Engine.Input.KeyFor("Interact"))));
            if (a.Has("sendchat")) Timed(a.GetFloat("sendchatat", 2f), () => { string m = a.Get("sendchat"); if (_server != null) _server.HostChat(m); else if (_client != null) _client.SendChat(m); else _session.SendChat(m, _time); });
            if (a.Get("playerlist") == "1") _showPlayerList = true;
            if (a.Get("bigmap") == "1") _bigMap = true;
            if (a.Has("release")) _timed.Add(new KeyValuePair<float, Action>(a.GetFloat("release", 2f), () => { foreach (var k in (hold ?? "").Split(',')) { Key key; if (Enum.TryParse(k, true, out key)) Engine.Input.InjectKeyUp(key); } }));
        }

        void RunTimed()
        {
            for (int i = _timed.Count - 1; i >= 0; i--)
                if (_time >= _timed[i].Key) { var act = _timed[i].Value; _timed.RemoveAt(i); act(); }
        }

        // ================= save / load =================
        SaveGame BuildSave()
        {
            var st = _player.Stats;
            var s = new SaveGame
            {
                Bird = _birdId,
                Map = _mapId,
                Position = new[] { _player.Position.X, _player.Position.Y, _player.Position.Z },
                Yaw = _player.Yaw,
                Flying = _player.Airborne,
                Hp = st.Hp, Hunger = st.Hunger, Thirst = st.Thirst, Stamina = st.Stamina, Warmth = st.Warmth,
                AbilityCooldown = _player.Ability.CooldownRemaining,
                TimeOfDay = _clock.TimeOfDay, Day = _clock.Day,
                DiscoveredRegions = new List<string>(_discovered),
                PlayTimeSeconds = _playTime,
            };
            s.CaptureInventory(_inv);
            foreach (var kv in _runStats) s.Stats[kv.Key] = kv.Value;
            foreach (var kv in _items.CaptureTimers()) s.Stats["respawn_" + kv.Key] = kv.Value;
            return s;
        }

        void RestoreSave(SaveGame s)
        {
            var st = _player.Stats;
            st.Hp = s.Hp > 0 ? Math.Min(s.Hp, st.MaxHp) : st.MaxHp;
            st.Hunger = s.Hunger; st.Thirst = s.Thirst; st.Stamina = Math.Min(s.Stamina, st.MaxStamina); st.Warmth = s.Warmth;
            _clock.TimeOfDay = s.TimeOfDay; _clock.Day = Math.Max(1, s.Day);
            _playTime = s.PlayTimeSeconds;
            s.RestoreInventory(_inv);
            foreach (var r in s.DiscoveredRegions) _discovered.Add(r);
            foreach (var kv in s.Stats) if (!kv.Key.StartsWith("respawn_")) _runStats[kv.Key] = kv.Value;
        }

        void RestoreItemTimers(SaveGame s)
        {
            foreach (var kv in s.Stats)
            {
                if (!kv.Key.StartsWith("respawn_r")) continue;
                int idx;
                if (int.TryParse(kv.Key.Substring(9), out idx) && idx >= 0 && idx < _items.Points.Count)
                { _items.Points[idx].Active = false; _items.Points[idx].RespawnTimer = kv.Value; }
            }
        }

        public override void Suspend()
        {
            SaveNow(false);
            if (_loaded && !Multiplayer && _overlay == Overlay.None) OpenOverlay(Overlay.Pause);
        }

        void SaveNow(bool showToast)
        {
            if (!_loaded || _player.Stats.IsDead || Multiplayer || _net != null || InMatch) return; // multiplayer and matches never touch the Local Mode save
            try
            {
                BuildSave().Save(SaveSlot);
                GameApp.Instance.SaveProfile();
                if (showToast) _savedToast = 2.5f;
            }
            catch (Exception ex) { Log.Error("Save failed", ex); }
        }

        public override void Exit()
        {
            if (_loaded)
            {
                // closing the game during a running match counts as leaving it (a loss); not when the server went away
                if (InMatch && !_matchFinished && _playedThisMatch && MatchSt.Running && MeInRound && _overlay != Overlay.Disconnected)
                {
                    _matchFinished = true;
                    try { FinishMatch(false, true); } catch (Exception ex) { Log.Error("Match result on exit failed", ex); }
                }
                SaveNow(false);
                StopAudio();
                if (Engine.Audio.Microphone.IsActive) Engine.Audio.Microphone.Stop();
                ShutdownNet();
                _valley.Dispose();
                Minimap.Invalidate();
                if (_lodCache != null) _lodCache.Dispose();
                if (_birdShadows != null) _birdShadows.Dispose();
                _playerVisual.Dispose();
                foreach (var v in _npcVisuals.Values) v.Dispose();
                if (!ItemMeshes.UsingModelAgentMeshes) foreach (var m in _itemMeshes) m.Dispose();
                _ringMesh.Dispose();
                DisposeMatch();
            }
            else ShutdownNet();
            Engine.Input.CursorLocked = false;
        }

        // ================= overlays =================
        void OpenOverlay(Overlay o)
        {
            if (_overlay == Overlay.Settings && o != Overlay.Settings) _settings.Close();
            _overlay = o;
            if (o == Overlay.Inventory || o == Overlay.Pause || o == Overlay.Settings) Engine.Audio.PlayUI("ui/open");
            if (o == Overlay.Chat) _chatText = _chatText ?? "";
            _gui.FocusedTextField = o == Overlay.Chat ? "chat" : null;
        }

        void CloseOverlay()
        {
            if (_overlay == Overlay.Settings) _settings.Close();
            if (_overlay != Overlay.None && _overlay != Overlay.Chat) Engine.Audio.PlayUI("ui/close");
            _overlay = Overlay.None;
            _gui.FocusedTextField = null;
        }

        bool WorldPaused { get { return _overlay == Overlay.Pause || _overlay == Overlay.Settings; } }

        void SetCursorLock(bool locked)
        {
            try { Engine.Input.CursorLocked = locked; } catch (Exception) { }
        }

        public override void OnTextInput(char c)
        {
            if (_overlay == Overlay.Chat)
            {
                if (_chatJustOpened) return; // the key that opened the chat ("T") is not typed
                _chatText = Gui.AppendChar(_chatText, c, LocalSession.MaxLength);
            }
        }
        bool _chatJustOpened;

        // ================= update =================
        public override void Update(float dt)
        {
            _frame++;
            if (!_loaded)
            {
                if (_frame >= 2 && _loadError == null)
                {
                    try { Load(); }
                    catch (Exception ex) { _loadError = ex.Message; Log.Error("Gameplay load failed", ex); }
                }
                if (_loadError != null && Engine.Input.ActionPressed("Pause")) { ShutdownNet(); GameApp.Go(_net != null ? "servers" : "menu"); }
                return;
            }
            _chatJustOpened = false;
            _time += dt;
            RunTimed();
            var input = Engine.Input;
            UpdateTouch(input);

            // ---------- overlay keys ----------
            if (_player.Stats.IsDead && _overlay != Overlay.Dead && !InMatch) EnterDeath();
            if (InMatch && _player.Stats.IsDead && _overlay == Overlay.Inventory) CloseOverlay();
            switch (_overlay)
            {
                case Overlay.None:
                    if (input.ActionPressed("Pause")) OpenOverlay(Overlay.Pause);
                    else if (input.ActionPressed("Inventory") && !InMatch) OpenOverlay(Overlay.Inventory);
                    else if (InMatch && _server != null && (input.WasPressed(Key.Enter) || input.ActionPressed("StartMatch")) && _server.CanStartMatch) _server.StartMatch();
                    else if (input.ActionPressed("Chat")) { OpenOverlay(Overlay.Chat); _chatText = ""; _chatJustOpened = true; }
                    else if (input.WasPressed(Key.F3)) _debug = !_debug;
                    else if (input.WasPressed(Key.F1)) _hudVisible = !_hudVisible;
                    else if (input.ActionPressed("Minimap")) { _bigMap = !_bigMap; Engine.Audio.PlayUI(_bigMap ? "ui/open" : "ui/close"); }
                    break;
                case Overlay.Inventory:
                    if (input.ActionPressed("Inventory") || input.ActionPressed("Pause")) CloseOverlay();
                    break;
                case Overlay.Chat:
                    if (input.WasPressed(Key.Escape)) CloseOverlay();
                    break;
                case Overlay.Pause:
                    if (input.ActionPressed("Pause")) CloseOverlay();
                    break;
                case Overlay.Settings:
                    if (input.ActionPressed("Pause") && !_settings.CapturingKey) { _settings.Close(); _overlay = Overlay.Pause; }
                    break;
                case Overlay.MatchResult:
                    if (!LocalNpcMatch && MatchSt.Phase == MatchPhase.Waiting) CloseOverlay(); // the host opened the lobby again
                    break;
            }
            SetCursorLock(_overlay == Overlay.None);
            if (_overlay != Overlay.None) _bigMap = false;
            _showPlayerList = (_overlay == Overlay.None && input.ActionDown("PlayerList")) || Args.Get("playerlist") == "1";

            // the world keeps running while the pause menu is open in multiplayer (other players do not pause)
            if (WorldPaused && !Multiplayer) { UpdateAudioPaused(); return; }
            _playTime += dt;
            _clock.Update(dt);
            _clock.ApplyTo(_light);
            if (_valley != null) _valley.SetupAir(_light);
            if (_callCooldown > 0) _callCooldown -= dt;
            if (_sipCooldown > 0) _sipCooldown -= dt;
            if (_regionToast > 0) _regionToast -= dt;
            if (_hintTimer > 0) _hintTimer -= dt;
            if (_savedToast > 0) _savedToast -= dt;
            if (GameArgs.Current.Get("quiet") == "1") _toasts.Update(99f); else _toasts.Update(dt);

            // ---------- player input ----------
            bool control = _overlay == Overlay.None && !_player.Stats.IsDead && !MatchFrozen && (!InMatch || !Multiplayer || MatchSt.Phase == MatchPhase.Waiting || MeInRound);
            var pin = new PlayerInput { CameraYaw = _tpc.Yaw };
            if (control)
            {
                pin.Move = input.MoveVector();
                pin.FlyHeld = input.ActionDown("Fly");
                pin.FlyPressed = input.ActionPressed("Fly");
                pin.DescendHeld = input.ActionDown("Descend");
                pin.SprintHeld = input.ActionDown("Sprint");
                pin.AbilityPressed = input.ActionPressed("Ability");
            }
            _echoThisFrame = false; _calledThisFrame = false;
            UpdateCombatInput(dt, control, input);
            _player.FireProof = _combat.IFrames > 0.45f; // spawn protection also covers lava
            _player.Update(dt, pin);
            HandlePlayerEvents();
            UpdateCombatPost(dt);
            UpdateDrain(dt);
            UpdatePhoenix(dt);
            if (control && !InMatch) HandleInteraction(input);
            UpdateMatch(dt);
            UpdateVoice(control && input.ActionDown("Voice"), control && input.ActionPressed("Voice"));

            // ---------- survival ----------
            var p = _player.Position;
            float ground = _valley.GetHeight(p.X, p.Z);
            float snow = _valley.GetSnowAmount(p.X, p.Z);
            var region = _valley.GetRegion(p.X, p.Z);
            var ctx = new SurvivalContext
            {
                Snow = _player.Airborne ? snow * 0.6f : snow,
                Altitude = Math.Max(0, p.Y - ground) + Math.Max(0, ground - 20f) * 0.5f,
                Night = _clock.NightFactor,
                Sheltered = SurvivalStats.IsSheltered(region) && !_player.Airborne,
                RegionOffset = SurvivalStats.RegionOffset(region, _clock.NightFactor),
                Dryness = RegionRules.Get(region).Thirst - 1f,
                Flying = _player.Airborne,
                Exerting = _player.Flapping || _player.Boosting || _player.Sprinting,
                InWater = _player.State == MoveState.Swim || _player.Wading,
            };
            if (!InMatch) _player.Stats.Update(dt, ctx); // a match has no hunger / thirst / cold

            // ---------- clock / regions / stats ----------
            if (_clock.JustNightfall) { _aliveSinceNightfall = true; _toasts.Add(T("hud.nightfall"), T("hud.nightfall_sub"), 4f, new Vector4(0.6f, 0.75f, 1f, 1)); }
            if (_clock.JustSunrise && _aliveSinceNightfall) { _aliveSinceNightfall = false; _ach.Add("nights_survived", 1); _toasts.Add(T("hud.sunrise"), null, 4f); }
            if (region != _region) { _region = region; _regionToast = 4.5f; Discover(region, true); }
            if (_player.Airborne)
            {
                _airTimeForStat += _player.FlownThisFrame;
                if (_airTimeForStat >= 10f) { _ach.Add("distance_flown", _airTimeForStat); AddRun("distance_flown", _airTimeForStat); _airTimeForStat = 0; }
                _ach.Max("max_altitude", p.Y - ground);
            }

            // ---------- NPCs ----------
            float visibility = 1f;
            if ((_species.Ability == AbilityKind.ShadowFlight || _species.Ability == AbilityKind.SilentSwoop) && _player.Ability.IsActive) visibility = _player.Ability.Def.Power;
            else if (_species.Passive == PassiveKind.SilentWings) visibility = 0.6f;
            var nctx = new NpcContext
            {
                PlayerPos = p,
                PlayerSpeed = _player.Airborne ? _player.AirSpeed : _player.HorizontalSpeed,
                PlayerVisibility = visibility,
                Mimicry = _species.Passive == PassiveKind.Mimicry,
                Night = _clock.NightFactor,
                PlayerCalled = _calledThisFrame,
                EchoCall = _echoThisFrame || (_species.Ability == AbilityKind.EchoCall && _player.Ability.IsActive && ((int)(_player.Ability.ActiveRemaining * 2) % 4 == 0)),
                EchoRadius = AbilityDef.Get(AbilityKind.EchoCall).Power,
                MicLevel = _voiceActive ? _micLevel : 0f,
            };
            if (_client == null)
            {
                nctx.Targets = InMatch ? (IList<NpcTarget>)new List<NpcTarget>() : BuildNpcTargets(visibility);
                _npcs.Update(dt, nctx);
                HandleNpcHits();
                if (_npcs.AttackingCount > 0)
                    foreach (var b in _npcs.Birds) if (b.State == NpcState.Attack && b.TargetId == LocalId && Vector3.DistanceSquared(b.Position, p) < 40f * 40f) { _sinceCombat = 0; break; }
            }
            else ClientNpcCalls(dt);
            foreach (var snd in _npcs.Sounds) Engine.Audio.PlayAt(snd.Id, snd.Position, AudioBus.Environment, snd.Volume, snd.Pitch, 4f, 90f);
            if (_npcs.AnswersThisFrame > 0) _ach.Add("npc_answers", _npcs.AnswersThisFrame);
            NetUpdate(dt);

            // ---------- items ----------
            if (_client == null) _items.Update(dt);
            if (_species.Ability == AbilityKind.EchoCall && _player.Ability.IsActive)
            {
                _echoPulse -= dt;
                if (_echoPulse <= 0) { _echoPulse = 1.2f; Engine.Renderer.Particles.Burst(ParticlePreset.EchoWave, p + Vector3.UnitY * 0.3f, Vector3.UnitY, 0, null); }
            }

            // ---------- achievements → toasts ----------
            while (_ach.Unlocked.Count > 0)
            {
                var d = _ach.Unlocked.Dequeue();
                _toasts.Add(Localization.Format("hud.achievement", T(d.NameKey)), Localization.Format("hud.reward_added", d.Reward), 6f, new Vector4(1f, 0.85f, 0.3f, 1));
                _session.PostSystem(Localization.Format("hud.achievement", T(d.NameKey)), _time);
                Engine.Audio.PlayUI("ui/purchase");
                GameApp.Instance.SaveProfile();
            }

            // ---------- autosave ----------
            _autosaveTimer += dt;
            if (_autosaveTimer >= AutosaveInterval && !_player.Stats.IsDead) { _autosaveTimer = 0; SaveNow(true); }

            // ---------- camera ----------
            Vector2 look = Vector2.Zero;
            if (_overlay == Overlay.None)
            {
                var c = Engine.Settings.Controls;
                float sens = 0.0028f * c.MouseSensitivity;
                look = new Vector2(input.MouseDelta.X * sens, input.MouseDelta.Y * sens * (c.InvertY ? -1f : 1f));
            }
            float speed = _player.Airborne ? _player.AirSpeed : _player.HorizontalSpeed;
            Vector3 camAt = _player.Position; float camYaw = _player.Yaw; bool camAir = _player.Airborne;
            if (SpectateTarget(out camAt, out camYaw, out camAir)) speed = 0f; // knocked out in a match: watch a teammate
            else { camAt = _player.Position; camYaw = _player.Yaw; camAir = _player.Airborne; }
            _tpc.Update(dt, look, _overlay == Overlay.None ? input.Scroll : 0f, camAt, camYaw, camAir, speed, _valley.GetGroundHeight);
            _cam.FovDegrees = Engine.Settings.Graphics.FieldOfView + Math.Min(12f, Math.Max(0, speed - 12f) * 0.5f);
            _cam.Near = 0.05f;
            _cam.Far = Engine.Settings.Graphics.ViewDistance;
            _tpc.ApplyTo(_cam);
            ApplyCameraShake();

            // ---------- player animation ----------
            _playerAnim.Update(dt, PlayerAnimParams());
            UpdateAudio(dt);
            UpdateAmbientParticles();
            _session.UpdateLocalPlayer(new PlayerState { BirdId = _birdId, Position = p, Yaw = _player.Yaw, Flying = _player.Airborne });
        }

        void AddRun(string k, float v) { float o; _runStats.TryGetValue(k, out o); _runStats[k] = o + v; }

        void Discover(Region r, bool toast)
        {
            if (_discovered.Add(r.ToString()) && toast) _session.PostSystem(Localization.Format("hud.discovered", T(RegionKey(r))), _time);
            _ach.Max("regions_visited", _discovered.Count);
        }

        public static string RegionKey(Region r) { return "hud.region_" + BirdSpecies.Snake(r.ToString()); }

        BirdAnimParams PlayerAnimParams()
        {
            var a = new BirdAnimParams { FlapRate = 1f, Bank = _player.Bank, Pitch = _player.BodyPitch };
            float hs = _player.HorizontalSpeed;
            if (_player.Airborne)
            {
                a.Speed = _player.AirSpeed;
                if (_player.Diving) a.Mode = BirdLocomotion.Dive;
                else if (_player.TimeInState < 0.45f && _wasAirborne == false) a.Mode = BirdLocomotion.TakeOff;
                else if (_player.Hovering) a.Mode = BirdLocomotion.Hover;
                else if (_player.Flapping) { a.Mode = BirdLocomotion.Fly; a.FlapRate = _player.Boosting ? 1.5f : 1f; }
                else a.Mode = BirdLocomotion.Glide;
            }
            else
            {
                a.Speed = hs;
                if (_player.State == MoveState.Swim) a.Mode = BirdLocomotion.Swim;
                else if (_player.TimeInState < 0.3f && _wasAirborne) a.Mode = BirdLocomotion.Land;
                else if (_player.Flapping) { a.Mode = BirdLocomotion.Fly; a.FlapRate = 1.3f; }   // ostrich jump flaps
                else if (_peckTimer > 0) a.Mode = BirdLocomotion.Peck;
                else if (hs < 0.15f) a.Mode = BirdLocomotion.Idle;
                else if (hs <= _species.WalkSpeed * 1.15f) a.Mode = BirdLocomotion.Walk;
                else a.Mode = BirdLocomotion.Run;
            }
            ApplyCombatAnim(ref a, _combat.Stunned, _player.Stats.IsDead, _combat.Charge01, _attackAnim, _player.Sliding,
                _combat.Dodging || _player.RollProgress > 0, _dodgeDir, _hurtFlash > 0.2f);
            return a;
        }
        float _peckTimer;

        // ================= player events → feedback =================
        /// <summary>Flames, smoke and a hiss at a burning bird.</summary>
        void BurnFx(Vector3 p, bool mine)
        {
            var parts = Engine.Renderer.Particles;
            parts.Burst(ParticlePreset.Sparkle, p + Vector3.UnitY * 0.25f, Vector3.UnitY * 1.5f, 10, new Vector4(1f, 0.45f, 0.08f, 1f));
            parts.Burst(ParticlePreset.ShadowSmoke, p + Vector3.UnitY * 0.4f, Vector3.UnitY, 4, null);
            if (mine) { _hurtFlash = 0.35f; Sfx("sfx/hurt", 0.8f, Rand(0.9f, 1.05f)); Sfx("sfx/dodge", 0.6f, 0.55f); }
            else Engine.Audio.PlayAt("sfx/dodge", p, AudioBus.Effects, 0.6f, 0.55f, 3f, 40f);
        }

        void HandlePlayerEvents()
        {
            var p = _player.Position;
            var parts = Engine.Renderer.Particles;
            float snow = _valley.GetSnowAmount(p.X, p.Z);
            foreach (var ev in _player.Events)
            {
                switch (ev)
                {
                    case PlayerEvent.Burned: BurnFx(p, true); break;
                    case PlayerEvent.TookOff:
                        Sfx("sfx/takeoff", 0.8f);
                        parts.Burst(ParticlePreset.Feathers, p + Vector3.UnitY * 0.2f, Vector3.UnitY, 4, null);
                        parts.Burst(snow > 0.5f ? ParticlePreset.SnowPuff : ParticlePreset.Dust, p, Vector3.UnitY, 0, null);
                        _ach.Add("flights", 1);
                        break;
                    case PlayerEvent.Landed:
                        Sfx("sfx/land", 0.7f);
                        parts.Burst(snow > 0.5f ? ParticlePreset.SnowPuff : ParticlePreset.Dust, p, Vector3.UnitY, 0, null);
                        break;
                    case PlayerEvent.HardLanding: Sfx("sfx/hurt", 0.8f); break;
                    case PlayerEvent.Jumped: Sfx("sfx/takeoff", 0.5f, 0.8f); parts.Burst(ParticlePreset.Dust, p, Vector3.UnitY, 0, null); break;
                    case PlayerEvent.Flap: Sfx(_species.FlapSound, _species.Id == "hummingbird" ? 0.45f : 0.6f, Rand(0.92f, 1.08f)); break;
                    case PlayerEvent.Footstep: Footstep(p, snow); break;
                    case PlayerEvent.Splash:
                    case PlayerEvent.EnterWater:
                        Sfx("sfx/splash", ev == PlayerEvent.EnterWater ? 0.8f : 0.35f, Rand(0.9f, 1.1f));
                        parts.Burst(ParticlePreset.WaterSplash, p, Vector3.UnitY, ev == PlayerEvent.EnterWater ? 0 : 6, null);
                        break;
                    case PlayerEvent.Bump:
                        Sfx("sfx/hurt", 0.7f);
                        parts.Burst(ParticlePreset.Leaves, p + Vector3.UnitY * 0.5f, -_player.Forward, 0, null);
                        parts.Burst(ParticlePreset.Feathers, p, Vector3.UnitY, 3, null);
                        break;
                    case PlayerEvent.Exhausted: if (_hintTimer <= 0 || true) ShowHintOnce("hud.exhausted"); break;
                    case PlayerEvent.AbilityDenied:
                        Engine.Audio.PlayUI("ui/error");
                        if (!_player.Ability.IsReady) ShowHintOnce("hud.ability_cooldown");
                        else if (_player.Ability.Def.RequiresAir) ShowHintOnce("hud.ability_needs_air");
                        else ShowHintOnce("hud.ability_needs_ground");
                        break;
                    case PlayerEvent.AbilityUsed: AbilityFeedback(); break;
                    case PlayerEvent.DivePullUp:
                        Sfx("sfx/wind_rush", 0.8f, 1.3f);
                        parts.Burst(ParticlePreset.SpeedLines, p, _player.Forward, 0, null);
                        break;
                }
            }
            if (_player.Ability.JustBecameReady) Engine.Audio.Play("sfx/ability_ready", AudioBus.UI, 0.6f);
            // sustained trails
            if (_player.Diving && _frame % 3 == 0) parts.Burst(ParticlePreset.DiveTrail, p, -_player.Velocity, 2, null);
            if (_player.Ability.IsActive && _frame % 4 == 0)
            {
                var k = _species.Ability;
                if (k == AbilityKind.ShadowFlight || k == AbilityKind.SilentSwoop) parts.Burst(ParticlePreset.ShadowSmoke, p + Vector3.UnitY * 0.2f, -_player.Velocity * 0.2f, 2, null);
                if (k == AbilityKind.PowerSprint && _player.HorizontalSpeed > 4f) parts.Burst(ParticlePreset.Dust, p, -_player.Velocity * 0.2f, 3, null);
                if (k == AbilityKind.QuickDash) parts.Burst(ParticlePreset.SpeedLines, p, _player.Velocity, 2, null);
            }
            _wasAirborne = _player.Airborne;
        }

        void AbilityFeedback()
        {
            var d = _player.Ability.Def;
            var p = _player.Position + Vector3.UnitY * 0.3f;
            var parts = Engine.Renderer.Particles;
            Sfx(d.Sound, 1f);
            _ach.Add("abilities_used", 1);
            AddRun("abilities_used", 1);
            switch (d.Kind)
            {
                case AbilityKind.EchoCall:
                    _echoThisFrame = true; _echoPulse = 1.2f;
                    parts.Burst(ParticlePreset.EchoWave, p, Vector3.UnitY, 0, null);
                    Engine.Audio.PlayAt(_species.CallSound, _player.Position, AudioBus.Effects, 1f, 1f, 4f, 90f);
                    break;
                case AbilityKind.QuickDash: parts.Burst(ParticlePreset.SpeedLines, p, _player.Velocity, 0, null); break;
                case AbilityKind.SkyDive: parts.Burst(ParticlePreset.DiveTrail, p, Vector3.UnitY * -1, 0, null); break;
                case AbilityKind.ShadowFlight: parts.Burst(ParticlePreset.ShadowSmoke, p, Vector3.UnitY, 0, null); break;
                case AbilityKind.PowerSprint: parts.Burst(ParticlePreset.Dust, _player.Position, -_player.Forward, 0, null); parts.Burst(ParticlePreset.SpeedLines, p, _player.Forward, 0, null); break;
                case AbilityKind.AirBrake: parts.Burst(ParticlePreset.BrakeBurst, p, _player.Forward, 0, null); parts.Burst(ParticlePreset.Feathers, p, Vector3.UnitY, 3, null); break;
                case AbilityKind.StoopStrike: parts.Burst(ParticlePreset.DiveTrail, p, -Vector3.UnitY, 0, null); parts.Burst(ParticlePreset.SpeedLines, p, _player.Forward, 0, null); break;
                case AbilityKind.SilentSwoop: parts.Burst(ParticlePreset.ShadowSmoke, p, Vector3.UnitY, 0, null); AbilityStrike(); break;
                case AbilityKind.BellySlide: parts.Burst(ParticlePreset.SnowPuff, _player.Position, -_player.Forward, 0, null); break;
                case AbilityKind.BeakBash: AbilityStrike(); break;
                case AbilityKind.FireNova: FireNova(); break;
            }
        }

        readonly HashSet<string> _shownHints = new HashSet<string>();
        float _hintCooldown;
        void ShowHintOnce(string key)
        {
            if (_time < _hintCooldown) return;
            _hintCooldown = _time + 3f;
            _toasts.Add(T(key), null, 2.5f, new Vector4(0.8f, 0.9f, 1f, 1));
        }

        void Footstep(Vector3 p, float snow)
        {
            string id;
            if (_species.FootstepOverride != null) id = _species.FootstepOverride;
            else if (_onIce) id = "sfx/footstep_ice";
            else if (snow > 0.45f) id = "sfx/footstep_snow";
            else if (_valley.GetNormal(p.X, p.Z).Y < 0.86f) id = "sfx/footstep_dirt";
            else
            {
                var rr = RegionRules.Get(_region);
                id = rr.FootstepAlt != null && ((int)(p.X * 0.25f + p.Z * 0.35f) & 3) == 0 ? rr.FootstepAlt : rr.Footstep;
            }
            float vol = MathX.Clamp(0.25f + _player.BodyHeight * 0.25f, 0.25f, 0.8f);
            Sfx(id, vol, Rand(0.9f, 1.1f));
            if (_onIce && Rand(0, 1) < 0.12f) Sfx("sfx/ice_crack", 0.35f, Rand(0.9f, 1.2f));
            if (snow > 0.5f && _species.Id == "ostrich") Engine.Renderer.Particles.Burst(ParticlePreset.SnowPuff, p, Vector3.UnitY, 3, null);
        }

        // ================= interaction (E / F) =================
        void HandleInteraction(InputManager input)
        {
            var p = _player.Position;
            if (_peckTimer > 0) _peckTimer -= Engine.DeltaTime;
            float reach = ResourceField.PickupRadius + _species.Radius;
            _nearItem = _player.Airborne && p.Y - _valley.GetGroundHeight(p.X, p.Z) > 2f ? -1 : _items.FindNearest(p + Vector3.UnitY * 0.1f, reach);
            float wh; bool frozen;
            bool overWater = _valley.GetWater(p.X, p.Z, out wh, out frozen);
            _onIce = overWater && frozen && !_player.Airborne;
            _nearWater = false; _nearSea = false;
            if (!_player.Airborne)
            {
                if (overWater && !frozen) { if (_valley.IsSaltWater(p.X, p.Z)) _nearSea = true; else _nearWater = true; }
                else if (!overWater)
                {
                    // shore: probe around the bird for liquid water
                    for (int i = 0; i < 6 && !_nearWater; i++)
                    {
                        float a = i * 1.047f;
                        float x = p.X + (float)Math.Sin(a) * 1.4f, z = p.Z + (float)Math.Cos(a) * 1.4f;
                        float h2; bool f2;
                        if (_valley.GetWater(x, z, out h2, out f2) && !f2 && h2 > _valley.GetHeight(x, z)) { if (_valley.IsSaltWater(x, z)) _nearSea = true; else _nearWater = true; }
                    }
                }
            }

            if (input.ActionPressed("Interact"))
            {
                if (TryStartDrain()) { } // hummingbird: E latches onto a nearby enemy (Vampire Drain)
                else if (_nearItem >= 0) PickUp(_nearItem);
                else if (_nearWater && _sipCooldown <= 0) Drink(false);
                else if (_onIce && _sipCooldown <= 0) Drink(true);
                else if (_nearSea) ShowHintOnce("hud.sea_water");
            }

            if (input.ActionPressed("Call") && _callCooldown <= 0)
            {
                _callCooldown = 1.5f;
                _calledThisFrame = true;
                Engine.Audio.PlayAt(_species.CallSound, p, AudioBus.Effects, 1f, Rand(0.95f, 1.05f), 4f, 90f);
            }
        }

        void PickUp(int index)
        {
            var pt = _items.Points[index];
            var def = ItemDef.Get(pt.Spawn.Kind);
            if (!_inv.CanAdd(def.Kind)) { Engine.Audio.PlayUI("ui/error"); ShowHintOnce("hud.inventory_full"); return; }
            if (_client != null) { _client.RequestPickup(index); _peckTimer = 0.5f; return; } // the host decides; CollectItem runs on PickupGranted
            if (_server != null) { if (!_server.HostPickup(index)) return; }
            else _items.Take(index);
            CollectItem(index);
        }

        /// <summary>Adds a picked-up item to the inventory (+ feedback). The item point is already taken.</summary>
        void CollectItem(int index)
        {
            if (index < 0 || index >= _items.Points.Count) return;
            var pt = _items.Points[index];
            pt.Active = false;
            var def = ItemDef.Get(pt.Spawn.Kind);
            if (!_inv.CanAdd(def.Kind)) return;
            int count = 1;
            // Raven Cunning: sometimes finds one extra
            if (_species.Passive == PassiveKind.Cunning && Rand(0, 1) < 0.3f) { count = 2; _toasts.Add(T("hud.cunning_bonus"), null, 2f, new Vector4(0.7f, 0.9f, 0.7f, 1)); }
            _inv.Add(def.Kind, count);
            _peckTimer = 0.5f;
            Sfx(def.Kind == ResourceKind.Water ? "sfx/drink" : def.Kind == ResourceKind.IceCrystals ? "sfx/ice_crack" : "sfx/pickup", 0.8f, Rand(0.95f, 1.05f));
            Engine.Renderer.Particles.Burst(ParticlePreset.Sparkle, pt.Spawn.Position + Vector3.UnitY * 0.2f, Vector3.UnitY, 0, null);
            if (def.Kind == ResourceKind.Feathers) { _ach.Add("feathers_collected", count); Engine.Renderer.Particles.Burst(ParticlePreset.Feathers, pt.Spawn.Position, Vector3.UnitY, 3, null); }
            _toasts.Add("+" + count + " " + T(def.NameKey), null, 1.6f, new Vector4(0.85f, 1f, 0.85f, 1));
        }

        void Drink(bool ice)
        {
            _sipCooldown = 0.9f;
            _peckTimer = 0.7f;
            var st = _player.Stats;
            if (ice)
            {
                st.Eat(0, ItemEffects.LakeSip * 0.6f, -3f);
                Sfx("sfx/ice_crack", 0.8f, Rand(0.95f, 1.1f));
                Engine.Renderer.Particles.Burst(ParticlePreset.SnowPuff, _player.Position + _player.Forward * 0.2f, Vector3.UnitY, 4, null);
                _ach.Add("frozen_lake_drinks", 1);
            }
            else
            {
                st.Eat(0, ItemEffects.LakeSip, 0f);
                Sfx("sfx/drink", 0.8f, Rand(0.95f, 1.05f));
                Engine.Renderer.Particles.Burst(ParticlePreset.WaterSplash, _player.Position + _player.Forward * 0.25f, Vector3.UnitY, 5, null);
            }
            AddRun("drinks", 1);
        }

        void UseInventorySlot(int i)
        {
            var slot = _inv.Slots[i];
            if (slot == null) return;
            var def = ItemDef.Get(slot.Kind);
            if (!def.Consumable) { Engine.Audio.PlayUI("ui/error"); ShowHintOnce("hud.feathers_info"); return; }
            if (_inv.UseSlot(i, _player.Stats))
            {
                Sfx(def.Sound, 0.8f, Rand(0.95f, 1.05f));
                if (def.Food > 0) { _ach.Add("food_eaten", 1); AddRun("food_eaten", 1); }
                _peckTimer = 0.6f;
            }
        }

        // ================= voice =================
        void UpdateVoice(bool held, bool pressed)
        {
            var mic = Engine.Audio.Microphone;
            if (_simulatedMic >= 0) { _voiceActive = true; _micLevel = _simulatedMic; return; }
            if (pressed && !Engine.Settings.Audio.MicrophoneEnabled) { ShowHintOnce("hud.mic_disabled"); }
            bool want = held && Engine.Settings.Audio.MicrophoneEnabled;
            if (want && !mic.IsActive)
            {
                if (!mic.Start() && pressed) _toasts.Add(T("hud.mic_error"), mic.Error, 3f, new Vector4(1f, 0.6f, 0.5f, 1));
            }
            if (!want && mic.IsActive) mic.Stop();
            _voiceActive = want && mic.IsActive;
            _micLevel = _voiceActive ? mic.Level : 0f;
        }

        // ================= death =================
        void EnterDeath()
        {
            CloseOverlay();
            _overlay = Overlay.Dead;
            _deathTime = 0;
            var c = _player.Stats.LastDamage;
            _deathCause = T(c == DamageCause.Starvation ? "death.starvation" : c == DamageCause.Dehydration ? "death.dehydration" : c == DamageCause.Cold ? "death.cold" : c == DamageCause.Attack ? "death.attack" : c == DamageCause.Burn ? "death.lava" : "death.impact");
            if (c == DamageCause.Attack && _koBy != int.MinValue)
            {
                string by = null;
                if (_koBy < 0) { int i = -1 - _koBy; if (i < _npcs.Birds.Count) by = T(_npcs.Birds[i].Def.NameKey); }
                else { var rp = FindRemote(_koBy); if (rp != null) by = rp.Info.Name; }
                if (by != null) _deathCause = Localization.Format("death.attack_by", by);
            }
            _koBy = int.MinValue;
            Sfx("sfx/death", 1f);
            Engine.Renderer.Particles.Burst(ParticlePreset.Feathers, _player.Position + Vector3.UnitY * 0.2f, Vector3.UnitY, 12, null);
            AddRun("deaths", 1);
        }

        void Respawn()
        {
            int lost = _inv.LoseFraction(0.5f);
            _player.Stats.ResetForRespawn();
            _player.Teleport(_nestPos + new Vector3(1.2f, 0, 1.2f), _player.Yaw);
            _player.Ability.ResetCooldown();
            _combat.Reset();
            _combat.GrantIFrames(3f);
            Sfx("sfx/respawn", 0.9f);
            Engine.Renderer.Particles.Burst(ParticlePreset.Sparkle, _player.Position + Vector3.UnitY * 0.3f, Vector3.UnitY, 0, null);
            _tpc.Snap();
            _overlay = Overlay.None;
            _aliveSinceNightfall = false;
            _toasts.Add(T("hud.respawned"), lost > 0 ? Localization.Format("hud.items_lost", lost) : null, 4f, new Vector4(0.8f, 0.9f, 1f, 1));
            SaveNow(false);
        }

        // ================= render =================
        public override void Render(float dt)
        {
            if (!_loaded) { DrawLoading(); return; }
            if (PerfSkipRender) return;
            PerfBeginRender();
            var r = Engine.Renderer;
            r.Begin(_cam, _light, _time);
            r.FocusPosition = _tpc.Target - new Vector3(0, _tpc.Height * 0.45f, 0); r.FocusRadius = Math.Max(0.3f, _tpc.Height * 0.75f);
            _valley.Render(r, _cam, _time);
            if (!PerfHideBirds)
            {
                _birdLod.Configure(Engine.Settings.Graphics.EffectsQuality);
                _birdLod.BeginFrame(_cam.FovDegrees, r.Height);
                DrawPlayer(r);
                DrawRemotePlayers(r); // fighters and players get the detail budget before the NPCs
                DrawFighters(r);
                DrawNpcs(r, dt);
                _birdShadows.Flush(r);
            }
            DrawItems(r);
            r.End();
            PerfEndRender(r);
            DrawUI(dt);
        }

        void DrawPlayer(SceneRenderer r)
        {
            var p = _player.Position;
            var world = BirdVisual.World(p, _player.Yaw, _player.BodyPitch, _player.Bank);
            bool ghost = (_species.Ability == AbilityKind.ShadowFlight || _species.Ability == AbilityKind.SilentSwoop) && _player.Ability.IsActive;
            _playerVisual.Draw(r, world, _playerAnim, ghost); // spawn protection no longer blinks: with temporal anti-aliasing it looked like a see-through bird
        }

        BirdModelCache _lodCache;
        BirdShadows _birdShadows;
        int _npcLodDrawn;
        readonly BirdLodPolicy _birdLod = new BirdLodPolicy();
        BirdLevel[] _npcLevels;

        /// <summary>Null = the bird casts its own shadow (near, or in a combat pose).</summary>
        BirdShadows StandIn(BirdVisual vis, float distance, BirdLevel level, BirdAnimator anim)
        {
            return _birdLod.OwnShadow(vis.Size, distance, level, anim.CurrentAction) ? null : _birdShadows;
        }

        /// <summary>Near NPCs: full models (BirdLodPolicy decides the level). Far NPCs: pre-baked LOD poses drawn instanced (BirdModelCache.DrawLod).</summary>
        void DrawNpcs(SceneRenderer r, float dt)
        {
            var g = Engine.Settings.Graphics;
            float maxDist = Math.Min(g.ShadowQuality >= 4 ? 260f : 200f, g.ViewDistance * 0.5f);
            _npcDraw.Clear();
            _npcLodDrawn = 0;
            if (_npcLevels == null) { _npcLevels = new BirdLevel[_npcs.Birds.Count]; for (int i = 0; i < _npcLevels.Length; i++) _npcLevels[i] = BirdLevel.Far; }
            var cp = _cam.Position;
            for (int i = 0; i < _npcs.Birds.Count; i++)
            {
                var b = _npcs.Birds[i];
                if (!NpcVisibleNet(i)) continue;
                if (Vector3.DistanceSquared(b.Position, cp) < maxDist * maxDist && _cam.SphereVisible(b.Position, 2f)) _npcDraw.Add(i);
            }
            _npcDraw.Sort((a, b) => Vector3.DistanceSquared(_npcs.Birds[a].Position, cp).CompareTo(Vector3.DistanceSquared(_npcs.Birds[b].Position, cp)));
            for (int n = 0; n < _npcDraw.Count; n++)
            {
                int i = _npcDraw[n];
                var b = _npcs.Birds[i];
                var vis = _npcVisuals[b.Def.Id];
                if (_npcAnims[i] == null) _npcAnims[i] = new BirdAnimator(vis.Model);
                float d = Vector3.Distance(b.Position, cp);
                var level = _npcLevels[i] = _birdLod.Choose(vis.Size, d, vis.Triangles, vis.HasMid, n, _npcLevels[i]);
                _npcAnims[i].Update(dt, NpcAnim(b));
                float pitch = b.KnockedOut ? 0f : b.Pitch, bank = b.KnockedOut ? 0f : b.Bank; // KO pose comes from BirdAction.KnockedOut
                var world = BirdVisual.World(b.Position, b.Yaw, pitch, bank);
                if (level != BirdLevel.Far) vis.Draw(r, world, _npcAnims[i], false, level, StandIn(vis, d, level, _npcAnims[i]));
                else { _lodCache.DrawLod(r, vis.Material, world, _npcAnims[i], b.Def.Id); _npcLodDrawn++; }
            }
            _lodCache.Flush(r);
        }

        /// <summary>Clients do not simulate NPCs; they still hear their ambient calls.</summary>
        void ClientNpcCalls(float dt)
        {
            if (_npcNetVisible == null) return;
            var p = _player.Position;
            foreach (var b in _npcs.Birds)
            {
                if (!_npcNetVisible[b.Index] || b.KnockedOut) continue;
                b.CallTimer -= dt;
                if (b.CallTimer > 0) continue;
                b.CallTimer = Rand(b.Def.CallMin, b.Def.CallMax) * (b.Def.Nocturnal == _clock.IsNight ? 1f : 3f);
                if (Vector3.DistanceSquared(b.Position, p) < 90f * 90f)
                    Engine.Audio.PlayAt(b.State == NpcState.Attack ? (b.Def.AngrySound ?? b.Def.Call) : b.Def.Call, b.Position, AudioBus.Environment, b.Def.CallVolume, Rand(0.92f, 1.08f), 4f, 90f);
            }
        }

        /// <summary>
        /// Combat layer on top of the locomotion animation, using the Model agent's BirdAnimParams.Action API:
        /// Peck (ground) / TalonStrike (air) for strikes, ChargeWindup while charging, DodgeHop (ground) / BarrelRoll (air),
        /// Flinch when hit, Stunned, KnockedOut, and Slide + BellySlide for the penguin.
        /// </summary>
        static void ApplyCombatAnim(ref BirdAnimParams a, bool stunned, bool knockedOut, float charge, float attack, bool sliding,
            bool dodging = false, float dodgeDir = 1f, bool flinch = false)
        {
            bool air = a.Mode == BirdLocomotion.Fly || a.Mode == BirdLocomotion.Glide || a.Mode == BirdLocomotion.Dive
                || a.Mode == BirdLocomotion.Hover || a.Mode == BirdLocomotion.TakeOff;
            a.DodgeDir = dodgeDir < 0 ? -1f : 1f;
            if (knockedOut) { a.Mode = BirdLocomotion.Idle; a.Speed = 0; a.Alert = 0; a.Action = BirdAction.KnockedOut; return; }
            if (sliding) { a.Mode = BirdLocomotion.Slide; a.Speed = Math.Max(a.Speed, 4f); a.Action = BirdAction.BellySlide; return; }
            if (dodging) a.Action = air ? BirdAction.BarrelRoll : BirdAction.DodgeHop;
            else if (stunned) a.Action = BirdAction.Stunned;
            else if (attack > 0) a.Action = air ? BirdAction.TalonStrike : BirdAction.Peck;
            else if (charge > 0) { a.Action = BirdAction.ChargeWindup; a.Charge = MathX.Clamp01(charge); }
            else if (flinch) a.Action = BirdAction.Flinch;
        }

        static BirdAnimParams NpcAnim(NpcBird b)
        {
            var a = new BirdAnimParams { FlapRate = 1f, Alert = b.Alert, HeadYaw = b.HeadYaw, Bank = b.Bank, Pitch = b.Pitch };
            float hs = new Vector2(b.Velocity.X, b.Velocity.Z).Length();
            a.Speed = hs;
            switch (b.State)
            {
                case NpcState.Flying:
                case NpcState.Flee:
                case NpcState.Attack:
                    a.Mode = b.Flapping ? BirdLocomotion.Fly : BirdLocomotion.Glide;
                    a.FlapRate = b.State == NpcState.Flying ? 1f : 1.5f;
                    if (b.State == NpcState.Attack) a.Alert = 1f;
                    break;
                case NpcState.KnockedOut: a.Mode = BirdLocomotion.Idle; a.Alert = 0f; break;
                case NpcState.Perched: a.Mode = b.Pecking ? BirdLocomotion.Peck : BirdLocomotion.Perched; break;
                case NpcState.Curious:
                    a.Mode = b.Flapping ? BirdLocomotion.Fly : b.Pecking ? BirdLocomotion.Peck : hs > 0.1f ? BirdLocomotion.Walk : BirdLocomotion.Idle;
                    a.Alert = 0.6f;
                    break;
                default:
                    a.Mode = b.Pecking ? BirdLocomotion.Peck : (hs > 0.1f || b.Hopping) ? BirdLocomotion.Walk : BirdLocomotion.Idle;
                    break;
            }
            ApplyCombatAnim(ref a, b.StunTime > 0, b.KnockedOut, 0f, b.SinceStrike < 0.3f ? 0.3f - b.SinceStrike : 0f, false,
                false, (b.Index & 1) == 0 ? 1f : -1f, b.HitFlash > 0.02f);
            return a;
        }

        void DrawItems(SceneRenderer r)
        {
            bool sharp = _species.Passive == PassiveKind.SharpSight;
            float drawDist = sharp ? 90f : 60f, glowDist = sharp ? 45f : 10f;
            var pp = _player.Position;
            foreach (var pt in _items.Points)
            {
                if (!pt.Active) continue;
                var pos = pt.Spawn.Position;
                float d2 = Vector3.DistanceSquared(pos, pp);
                if (d2 > drawDist * drawDist) continue;
                int k = (int)pt.Spawn.Kind;
                float bob = 0.12f + (float)Math.Sin(_time * 2.2f + pt.Phase) * 0.06f;
                bool glow = d2 < glowDist * glowDist;
                float scale = pt.Spawn.Kind == ResourceKind.Water ? 1.4f : 1.8f;
                var world = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateRotationY(_time * 1.2f + pt.Phase) * Matrix4x4.CreateTranslation(pos + new Vector3(0, pt.Spawn.Kind == ResourceKind.Water ? 0.02f : bob, 0));
                var mat = glow ? _itemGlowMats[k] : _itemMats[k];
                if (glow)
                {
                    float pulse = 0.5f + 0.5f * (float)Math.Sin(_time * 4f + pt.Phase);
                    mat.Emissive = new Vector3(0.065f, 0.055f, 0.025f) * (0.6f + pulse);
                    r.Draw(_ringMesh, _ringMat, Matrix4x4.CreateScale(1f + pulse * 0.15f) * Matrix4x4.CreateTranslation(pos + new Vector3(0, 0.03f, 0)));
                }
                r.Draw(_itemMeshes[k], mat, world);
            }
        }

        // ================= helpers =================
        readonly Rng _rng = new Rng(99);
        float Rand(float a, float b) { return _rng.Range(a, b); }

        void Sfx(string id, float volume, float pitch = 1f)
        {
            if (string.IsNullOrEmpty(id)) return;
            Engine.Audio.PlayAt(id, _player.Position, AudioBus.Effects, volume, pitch, 3f, 60f);
        }
    }
}
