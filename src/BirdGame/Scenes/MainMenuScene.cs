using System;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.MathUtil;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Core;
using Silk.NET.Input;

namespace BirdGame.Scenes
{
    /// <summary>
    /// MAIN MENU. Animated Forest Valley background, text-only "BIRD GAME / <GameInfo.Subtitle>" logo at the top,
    /// one centered column of blue buttons (PLAY, RANKED, SHOP, MULTIPLAYER, SETTINGS, EXIT), version label bottom-left.
    /// No diamond balance here (diamonds appear only in the shop). Keyboard: Up/Down + Enter.
    /// Automation (--set): menu_ui=0 hides the UI, menu_cam=N picks a vantage, dialog=1 opens the multiplayer
    /// message, focus=N focuses a button, perf=1 logs frame timings every 2 s.
    /// Owned by the Graphics agent.
    /// </summary>
    public sealed class MainMenuScene : Scene
    {
        MenuBackground _bg;
        Gui _gui;
        float _time, _fade;
        int _focus = -1;
        bool _showMultiplayer;
        bool _showUi = true;
        bool _perf;
        float _perfAccum; int _perfFrames; float _perfTimer;
        readonly System.Diagnostics.Stopwatch _perfWatch = new System.Diagnostics.Stopwatch();
        bool _leaving;
        // test hooks (screenshots only): --set ui_gallery=1, --set particles=1
        bool _gallery, _particleTest;
        int _minimapTest;           // --set minimap_test=1 (corner maps) | 2 (big map) | 3 (loading screen)
        BirdGame.World.MinimapImage _testMap;
        readonly System.Collections.Generic.List<BirdGame.UI.MinimapMarker> _testMarkers = new System.Collections.Generic.List<BirdGame.UI.MinimapMarker>();
        int _galleryTab;
        float _gSlider = 0.65f; bool _gToggle = true; int _gSel = 1; string _gText = "Robin";
        float _burstTimer;
        static readonly string[] Keys = { "menu.play", "menu.ranked", "menu.shop", "menu.multiplayer", "menu.settings", "menu.exit" };

        public MainMenuScene() { }

        public override void Enter()
        {
            var args = GameArgs.Current;
            int vantage = 0;
            int.TryParse(args.Get("menu_cam", "0"), out vantage);
            _bg = new MenuBackground(Engine, 1337, vantage);
            BirdGame.Rendering.MapGrading.Clear(Engine.Renderer);
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            _showUi = args.Get("menu_ui", "1") != "0";
            _showMultiplayer = args.Get("dialog") == "1";
            _perf = args.Get("perf") == "1";
            _gallery = args.Get("ui_gallery") == "1";
            int.TryParse(args.Get("minimap_test", "0"), out _minimapTest);
            _particleTest = args.Get("particles") == "1";
            int f;
            if (int.TryParse(args.Get("focus", "-1"), out f)) _focus = f;
            Engine.Input.CursorLocked = false;
            try { Engine.Audio.PlayMusic("music/main_menu"); } catch (Exception ex) { Log.Error("Menu music failed", ex); }
        }

        public override void Exit()
        {
            if (_bg != null) { _bg.Dispose(); _bg = null; }
            try { Engine.Renderer.Particles.Clear(); } catch (Exception) { }
        }

        public override void Update(float dt)
        {
            _time += dt;
            _fade = Math.Min(1f, _fade + dt / 1.2f);
            _bg.Update(dt);
            if (_particleTest)
            {
                _burstTimer -= dt;
                if (_burstTimer <= 0f)
                {
                    _burstTimer = 1.6f;
                    var cam = _bg.Camera;
                    var f = cam.Forward; var rt = cam.Right;
                    var presets = (BirdEngine.Graphics.ParticlePreset[])Enum.GetValues(typeof(BirdEngine.Graphics.ParticlePreset));
                    for (int i = 0; i < presets.Length; i++)
                    {
                        var pos = cam.Position + f * 7f + rt * ((i - (presets.Length - 1) * 0.5f) * 1.15f) + new Vector3(0, (i % 2) * 0.8f - 0.6f, 0);
                        Engine.Renderer.Particles.Burst(presets[i], pos, i == 6 || i == 7 ? rt : Vector3.UnitY * 0.2f);
                    }
                }
            }
            var input = Engine.Input;
            string mouse = GameArgs.Current.Get("mouse");
            if (mouse != null)
            {
                // automation: --set mouse=X,Y (1280x720 reference coordinates) hovers a point
                var parts = mouse.Split(',');
                float mx, my;
                if (parts.Length == 2 && float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out mx)
                    && float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out my))
                    input.InjectMouse(new Vector2(mx, my) * Engine.UI.Scale, false);
            }
            if (!_showMultiplayer && !_leaving)
            {
                if (input.WasPressed(Key.Down) || input.WasPressed(Key.S)) { _focus = _focus < 0 ? 0 : (_focus + 1) % Keys.Length; Engine.Audio.PlayUI("ui/hover"); }
                if (input.WasPressed(Key.Up) || input.WasPressed(Key.W)) { _focus = _focus < 0 ? Keys.Length - 1 : (_focus + Keys.Length - 1) % Keys.Length; Engine.Audio.PlayUI("ui/hover"); }
                if (_focus >= 0 && (input.WasPressed(Key.Enter) || input.WasPressed(Key.KeypadEnter) || input.WasPressed(Key.Space)))
                {
                    Engine.Audio.PlayUI("ui/click");
                    Activate(_focus);
                }
                if (input.MouseDelta.LengthSquared() > 4f) _focus = _focus >= 0 && _gui.MouseOverWidget ? _focus : -1;
            }
            if (_perf)
            {
                float real = (float)_perfWatch.Elapsed.TotalSeconds; _perfWatch.Restart();
                if (real > 0f && real < 5f) { _perfAccum += real; _perfFrames++; }
                _perfTimer += dt;
                if (_perfTimer >= 2f && _perfFrames > 0)
                {
                    Log.Info("PERF menu: " + (_perfAccum / _perfFrames * 1000f).ToString("0.0") + " ms/frame (" + (_perfFrames / _perfAccum).ToString("0.0") + " fps)  " + Engine.Renderer.StatsText());
                    _perfAccum = 0; _perfFrames = 0; _perfTimer = 0;
                }
            }
        }

        void Activate(int index)
        {
            switch (index)
            {
                case 0: Go("local"); break;
                case 1: Go("ranked"); break;
                case 2: Go("shop"); break;
                case 3: OpenMultiplayer(); break;
                case 4: Go("settings"); break;
                case 5: Engine.Quit(); break;
            }
        }

        /// <summary>MULTIPLAYER: the Code agent's server browser ("servers"); if that scene does not exist yet
        /// (GameApp falls back to the main menu for unknown names) show the "not open yet" dialog instead.</summary>
        void OpenMultiplayer()
        {
            Scene sc = null;
            try { if (GameApp.Instance != null) sc = GameApp.Instance.CreateScene("servers"); }
            catch (Exception ex) { Log.Error("Server browser failed to construct", ex); }
            if (sc == null || sc is MainMenuScene)
            {
                _showMultiplayer = true;
                Engine.Audio.PlayUI("ui/open");
                return;
            }
            _leaving = true;
            Engine.SetScene(sc);
        }

        void Go(string scene)
        {
            if (GameApp.Instance == null) return;
            _leaving = true;
            Engine.SetScene(GameApp.Instance.CreateScene(scene));
        }

        public override void Render(float dt)
        {
            _bg.Render((float)Engine.TotalTime);

            var ui = Engine.UI;
            ui.Begin(Engine.Width, Engine.Height);
            _gui.Begin(dt);
            float s = ui.Scale;
            float W = Engine.Width, H = Engine.Height;
            if (_showUi)
            {
                // readability: soft darkening at the top (logo) and behind the button column
                ui.FillRectGradient(new RectF(0, 0, W, 250 * s), new Vector4(0.0f, 0.03f, 0.08f, 0.5f), new Vector4(0.0f, 0.03f, 0.08f, 0f));
                ui.FillRectGradient(new RectF(0, H - 90 * s, W, 90 * s), new Vector4(0, 0, 0, 0f), new Vector4(0, 0.02f, 0.05f, 0.4f));

                DrawLogo(ui, s, W);

                float bw = 330 * s, bh = 56 * s, gap = 13 * s;
                float total = Keys.Length * bh + (Keys.Length - 1) * gap;
                float y0 = H * 0.5f - total * 0.5f + 22 * s;
                for (int i = 0; i < Keys.Length; i++)
                {
                    // staggered slide-in on enter
                    float appear = MathX.SmoothStep(0f, 1f, (_time - 0.25f - i * 0.07f) / 0.45f);
                    var r = new RectF(W * 0.5f - bw * 0.5f + (1f - appear) * -40f * s, y0 + i * (bh + gap), bw, bh);
                    if (appear <= 0.01f) continue;
                    if (_gui.Button(r, Localization.T(Keys[i]), i == _focus, ButtonStyle.Blue, true, 0) && !_leaving) Activate(i);
                }

                // version label (bottom-left)
                ui.DrawTextShadow(GameInfo.VersionLabel, new Vector2(16 * s, H - 34 * s), 17 * s, new Vector4(1, 1, 1, 0.9f), TextAlign.Left, false, 1.5f * s);

                if (_gallery) DrawGallery(ui, s, W, H);
                if (_minimapTest != 0) DrawMinimapTest(ui, s, W, H);

                if (_showMultiplayer)
                {
                    var res = _gui.Dialog(Localization.T("menu.multiplayer"), Localization.T("menu.multiplayer_closed"), Localization.T("menu.ok"));
                    if (res != DialogResult.None) { _showMultiplayer = false; Engine.Audio.PlayUI("ui/close"); }
                }
            }
            _gui.End();
            if (_fade < 1f) ui.FillRect(new RectF(0, 0, W, H), new Vector4(0, 0, 0, 1f - MathX.SmoothStep(0f, 1f, _fade)));
            ui.End();
        }

        void DrawMinimapTest(UIRenderer ui, float s, float W, float H)
        {
            if (_minimapTest == 3) { BirdGame.UI.LoadingScreen.Draw(ui, (_time * 0.25f) % 1f, Localization.T("loading.title"), GameArgs.Current.Get("map", "snowy_fall")); return; }
            if (_testMap == null)
            {
                using (var w = BirdGame.World.MapCatalog.Create(GameArgs.Current.Get("map", "forest_valley"), -1)) _testMap = w.BuildMinimap(256);
                var M = BirdGame.UI.MinimapMarkerKind.Npc;
                _testMarkers.Add(new BirdGame.UI.MinimapMarker(new Vector3(20, 0, 40), M));
                _testMarkers.Add(new BirdGame.UI.MinimapMarker(new Vector3(-35, 0, 10), BirdGame.UI.MinimapMarkerKind.HostileNpc));
                _testMarkers.Add(new BirdGame.UI.MinimapMarker(new Vector3(10, 0, -30), BirdGame.UI.MinimapMarkerKind.Item));
                _testMarkers.Add(new BirdGame.UI.MinimapMarker(new Vector3(-60, 0, -50), BirdGame.UI.MinimapMarkerKind.Nest));
                _testMarkers.Add(new BirdGame.UI.MinimapMarker(new Vector3(300, 0, 200), BirdGame.UI.MinimapMarkerKind.OtherPlayer, "Robin42", 1.2f));
                _testMarkers.Add(new BirdGame.UI.MinimapMarker(new Vector3(-50, 0, 90), BirdGame.UI.MinimapMarkerKind.Objective, "Lake"));
            }
            var p = new Vector3(0, 0, 0);
            float yaw = 0.6f;
            if (_minimapTest == 2) { BirdGame.UI.Minimap.DrawBigMap(ui, _testMap, p, yaw, _testMarkers, _time); return; }
            BirdGame.UI.Minimap.Draw(ui, BirdGame.UI.Minimap.CornerRect(ui, BirdGame.Common.MinimapPosition.Right), _testMap, p, yaw, true, 1f, _testMarkers);
            BirdGame.UI.Minimap.Draw(ui, BirdGame.UI.Minimap.CornerRect(ui, BirdGame.Common.MinimapPosition.Left), _testMap, p, yaw, false, 0.6f, _testMarkers);
        }

        void DrawGallery(UIRenderer ui, float s, float W, float H)
        {
            var panel = new RectF(W - 440 * s, 170 * s, 410 * s, 430 * s);
            _gui.Panel(panel, "UI GALLERY");
            _galleryTab = _gui.Tabs(new RectF(panel.X + 14 * s, panel.Y + 56 * s, panel.W - 28 * s, 38 * s), _galleryTab, new[] { "VIDEO", "AUDIO", "CONTROLS" });
            var view = new RectF(panel.X + 14 * s, panel.Y + 102 * s, panel.W - 28 * s, panel.H - 116 * s);
            float rowH = 46 * s;
            float y = _gui.BeginScrollView(view, "gallery", rowH * 9);
            float w = view.W - 18 * s;
            _gSlider = _gui.Slider(new RectF(view.X, y, w, 40 * s), "Volume", _gSlider, 0, 1); y += rowH;
            _gToggle = _gui.Toggle(new RectF(view.X, y, w, 40 * s), "Shadows", _gToggle); y += rowH;
            _gSel = _gui.Selector(new RectF(view.X, y, w, 40 * s), "Quality", _gSel, new[] { "LOW", "MEDIUM", "HIGH", "ULTRA" }); y += rowH;
            _gui.TextField(new RectF(view.X, y, w, 38 * s), "g_name", ref _gText, "Name"); y += rowH;
            _gui.Button(new RectF(view.X, y, w * 0.48f, 40 * s), "GREEN", ButtonStyle.Green, true, 17);
            _gui.Button(new RectF(view.X + w * 0.52f, y, w * 0.48f, 40 * s), "RED", ButtonStyle.Red, true, 17); y += rowH;
            _gui.Button(new RectF(view.X, y, w, 40 * s), "HOVER ME", ButtonStyle.Blue, true, 17);
            _gui.Tooltip("Tooltips appear after a short hover.");
            y += rowH;
            for (int i = 0; i < 3; i++) { _gui.Bar(new RectF(view.X, y + 8 * s, w, 22 * s), 0.3f + i * 0.25f, new Vector4(0.3f + i * 0.2f, 0.75f, 0.35f, 1f), "Bar " + i, (30 + i * 25) + "%"); y += rowH; }
            _gui.EndScrollView();
        }

        void DrawLogo(UIRenderer ui, float s, float W)
        {
            float a = MathX.SmoothStep(0f, 1f, (_time - 0.1f) / 0.9f);
            float size = 92 * s;
            float y = 34 * s + (1f - a) * -12f * s;
            var top = new Vector4(1f, 1f, 1f, a);
            var bottom = new Vector4(0.72f, 0.87f, 1f, a);
            var outline = new Vector4(0.02f, 0.13f, 0.32f, 0.95f * a);
            // soft glow behind the lettering
            ui.DrawTextEx(GameInfo.Title, new Vector2(W * 0.5f, y + 4 * s), size, new Vector4(0.2f, 0.55f, 1f, 0.18f * a), new Vector4(0.2f, 0.55f, 1f, 0.05f * a), TextAlign.Center, true, 6 * s);
            ui.DrawTextOutlined(GameInfo.Title, new Vector2(W * 0.5f, y), size, top, bottom, outline, 3.2f * s, TextAlign.Center, true, 6 * s, 7 * s);
            // glossy highlight on the upper part of the letters
            ui.DrawTextEx(GameInfo.Title, new Vector2(W * 0.5f, y), size, new Vector4(1f, 1f, 1f, 0.35f * a), new Vector4(1f, 1f, 1f, 0f), TextAlign.Center, true, 6 * s);

            float sub = 25 * s;
            float sy = y + ui.LineHeight(size, true) - 6 * s;
            float tw = ui.MeasureTextWidth(GameInfo.Subtitle, sub, true, 7 * s);
            var gold = new Vector4(1f, 0.86f, 0.42f, a);
            var goldLow = new Vector4(0.95f, 0.66f, 0.2f, a);
            float lineY = sy + ui.LineHeight(sub, true) * 0.55f;
            float lw = 70 * s;
            ui.FillRect(new RectF(W * 0.5f - tw * 0.5f - lw - 18 * s, lineY, lw, 2 * s), new Vector4(1f, 0.86f, 0.42f, 0.75f * a));
            ui.FillRect(new RectF(W * 0.5f + tw * 0.5f + 18 * s, lineY, lw, 2 * s), new Vector4(1f, 0.86f, 0.42f, 0.75f * a));
            ui.DrawTextOutlined(GameInfo.Subtitle, new Vector2(W * 0.5f, sy), sub, gold, goldLow, new Vector4(0.12f, 0.06f, 0.0f, 0.85f * a), 1.6f * s, TextAlign.Center, true, 7 * s, 3 * s);
        }
    }
}
