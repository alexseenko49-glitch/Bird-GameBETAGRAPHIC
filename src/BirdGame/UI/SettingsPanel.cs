using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.UI;
using BirdGame.Common;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace BirdGame.UI
{
    /// <summary>
    /// The in-game settings UI (tabs Graphics / Audio / Controls / Language). Edits the shared GameSettings
    /// (same file as the launcher) and applies changes immediately where the engine allows it.
    /// Used by SettingsScene and by the pause menu overlay.
    /// </summary>
    public sealed class SettingsPanel
    {
        public enum Tab { Graphics, Audio, Controls, Language, Interface }
        static readonly Tab[] TabOrder = { Tab.Graphics, Tab.Interface, Tab.Audio, Tab.Controls, Tab.Language };

        readonly Engine _engine;
        readonly Gui _gui;
        public Tab Current = Tab.Graphics;
        string _capturing;           // action being rebound
        bool _needsRestart;
        bool _windowDirty;
        bool _micMeter;
        List<KeyValuePair<int, string>> _devices;
        float _savedFlash;
        float _tabAnim = 1f;
        readonly string[] _tabNames = new string[5];

        static readonly int[][] Resolutions =
        {
            new[] { 800, 600 }, new[] { 1024, 768 }, new[] { 1280, 720 }, new[] { 1280, 1024 }, new[] { 1366, 768 },
            new[] { 1440, 900 }, new[] { 1600, 900 }, new[] { 1680, 1050 }, new[] { 1920, 1080 }, new[] { 2560, 1440 }, new[] { 3840, 2160 },
        };
        static readonly string[] Actions = { "MoveForward", "MoveBack", "MoveLeft", "MoveRight", "Fly", "Descend", "Sprint", "Attack", "Dodge", "Ability", "Interact", "Call", "Inventory", "Minimap", "PlayerList", "Chat", "Voice", "Pause" };
        int _captureFrames;

        public SettingsPanel(Engine engine, Gui gui)
        {
            _engine = engine; _gui = gui;
            // screenshot hook: --set settings_tab=graphics|interface|audio|controls|language
            string t = BirdGame.Core.GameArgs.Current != null ? BirdGame.Core.GameArgs.Current.Get("settings_tab") : null;
            if (t != null) { Tab parsed; if (Enum.TryParse(t, true, out parsed)) Current = parsed; }
        }

        GameSettings S { get { return _engine.Settings; } }
        /// <summary>True while waiting for a key press (the host must not treat Esc as "close").</summary>
        public bool CapturingKey { get { return _capturing != null; } }

        public void Close()
        {
            StopMeter();
            Save();
        }

        void Save()
        {
            S.Save();
            _engine.Audio.ApplySettings(S.Audio);
            _engine.Renderer.ApplySettings(S.Graphics);
            _engine.Input.RebuildBindings();
        }

        void StopMeter()
        {
            if (_micMeter) { _engine.Audio.Microphone.Stop(); _micMeter = false; }
        }

        /// <summary>Draws the panel inside r. Returns true when the user pressed BACK.</summary>
        public bool Draw(RectF r, float dt)
        {
            var ui = _engine.UI;
            float s = ui.Scale;
            if (_savedFlash > 0) _savedFlash -= dt;
            HandleKeyCapture();

            _gui.Panel(r, L("menu.settings"));
            // tabs
            _tabNames[0] = L("set.graphics"); _tabNames[1] = L("set.interface"); _tabNames[2] = L("set.audio"); _tabNames[3] = L("set.controls"); _tabNames[4] = L("set.language");
            int curIdx = Array.IndexOf(TabOrder, Current);
            int ni = _gui.Tabs(new RectF(r.X + 20 * s, r.Y + 54 * s, r.W - 40 * s, 44 * s), curIdx, _tabNames, 17);
            if (ni != curIdx && !CapturingKey && ni >= 0 && ni < TabOrder.Length)
            {
                if (Current == Tab.Audio && TabOrder[ni] != Tab.Audio) StopMeter();
                Current = TabOrder[ni];
                _tabAnim = 0f;
            }
            if (_tabAnim < 1f) _tabAnim = Math.Min(1f, _tabAnim + dt * 6f);
            float slide = (1f - _tabAnim) * (1f - _tabAnim) * 24f * s;
            var content = new RectF(r.X + 30 * s + slide, r.Y + 112 * s, r.W - 60 * s, r.H - 190 * s);
            switch (Current)
            {
                case Tab.Graphics: DrawGraphics(content, s); break;
                case Tab.Audio: DrawAudio(content, s); break;
                case Tab.Controls: DrawControls(content, s); break;
                case Tab.Language: DrawLanguage(content, s); break;
                case Tab.Interface: DrawInterface(content, s); break;
            }
            if (Current != Tab.Audio) StopMeter();

            // footer
            float fy = r.Bottom - 66 * s;
            if (_needsRestart) ui.DrawTextShadow(L("set.restart_needed"), new Vector2(r.X + 30 * s, fy - 22 * s), 14 * s, new Vector4(1f, 0.8f, 0.4f, 1), TextAlign.Left, false, 1f);
            if (_savedFlash > 0) ui.DrawTextShadow(L("set.saved"), new Vector2(r.Center.X, fy + 16 * s), 16 * s, new Vector4(0.6f, 1f, 0.6f, Math.Min(1f, _savedFlash)), TextAlign.Center, true, 1f);
            if (_gui.Button(new RectF(r.Right - 470 * s, fy, 210 * s, 48 * s), L("set.apply"), ButtonStyle.Green, !CapturingKey))
            {
                ApplyWindow();
                Save();
                _savedFlash = 2f;
            }
            if (_gui.Button(new RectF(r.Right - 240 * s, fy, 210 * s, 48 * s), L("menu.back"), ButtonStyle.Grey, !CapturingKey))
            {
                ApplyWindow();
                Close();
                return true;
            }
            return false;
        }

        // ---------------- Graphics ----------------
        void DrawGraphics(RectF c, float s)
        {
            if (Platform.Mobile) { DrawPhoneGraphics(c, s); return; }
            var g = S.Graphics;
            float rowH = 40 * s, colW = (c.W - 40 * s) / 2f;
            float x0 = c.X, x1 = c.X + colW + 40 * s, y = c.Y;
            bool changed = false;

            string[] presets = { L("set.low"), L("set.medium"), L("set.high"), L("set.ultra"), L("set.super"), L("set.extreme"), L("set.custom") }; // order = GraphicsPreset enum
            int p = _gui.Selector(new RectF(x0, y, colW, 36 * s), L("set.preset"), (int)g.Preset, presets);
            if (p != (int)g.Preset)
            {
                if ((GraphicsPreset)p == GraphicsPreset.Custom) g.Preset = GraphicsPreset.Custom;
                else { int aa = g.AntiAliasing; g.ApplyPreset((GraphicsPreset)p); if (aa != g.AntiAliasing) _needsRestart |= aa >= 2 || g.AntiAliasing >= 2; }
                _engine.Renderer.ApplySettings(g);
            }

            int resIdx = 0; var resNames = new string[Resolutions.Length];
            for (int i = 0; i < Resolutions.Length; i++)
            {
                resNames[i] = Resolutions[i][0] + " x " + Resolutions[i][1];
                if (Resolutions[i][0] == g.ResolutionWidth && Resolutions[i][1] == g.ResolutionHeight) resIdx = i;
            }
            int nr = _gui.Selector(new RectF(x1, y, colW, 36 * s), L("set.resolution"), resIdx, resNames);
            if (nr != resIdx) { g.ResolutionWidth = Resolutions[nr][0]; g.ResolutionHeight = Resolutions[nr][1]; _windowDirty = true; }
            y += rowH;

            bool fs = _gui.Toggle(new RectF(x0, y, colW, 36 * s), L("set.fullscreen"), g.Fullscreen);
            if (fs != g.Fullscreen) { g.Fullscreen = fs; _windowDirty = true; }
            bool vs = _gui.Toggle(new RectF(x1, y, colW, 36 * s), L("set.vsync"), g.VSync);
            if (vs != g.VSync) { g.VSync = vs; try { _engine.Window.VSync = vs; } catch (Exception) { } }
            y += rowH;

            string[] shadowOpts = { L("set.off"), L("set.low"), L("set.medium"), L("set.high"), L("set.super"), L("set.extreme") };
            int sh = _gui.Selector(new RectF(x0, y, colW, 36 * s), L("set.shadows"), g.ShadowQuality, shadowOpts);
            if (sh != g.ShadowQuality) { g.ShadowQuality = sh; changed = true; }
            string[] lmh = { L("set.low"), L("set.medium"), L("set.high") };
            int tq = _gui.Selector(new RectF(x1, y, colW, 36 * s), L("set.textures"), g.TextureQuality, new[] { L("set.low"), L("set.medium"), L("set.high"), L("set.extreme") });
            if (tq != g.TextureQuality) { g.TextureQuality = tq; changed = true; _needsRestart = true; }
            y += rowH;

            float vd = _gui.Slider(new RectF(x0, y, colW, 36 * s), L("set.view_distance"), g.ViewDistance, 150f, 3000f, ((int)g.ViewDistance) + " m");
            if (Math.Abs(vd - g.ViewDistance) > 0.5f) { g.ViewDistance = (float)Math.Round(vd / 10f) * 10f; changed = true; }
            string[] aaOpts = { L("set.off"), "FXAA", "MSAA 2x", "MSAA 4x", "MSAA 8x" };
            int aaIdx = g.AntiAliasing == 0 ? 0 : g.AntiAliasing == 1 ? 1 : g.AntiAliasing == 2 ? 2 : g.AntiAliasing == 4 ? 3 : 4;
            int na = _gui.Selector(new RectF(x1, y, colW, 36 * s), L("set.antialiasing"), aaIdx, aaOpts);
            if (na != aaIdx) { int[] map = { 0, 1, 2, 4, 8 }; bool msaaBefore = g.AntiAliasing >= 2; g.AntiAliasing = map[na]; changed = true; if (msaaBefore || g.AntiAliasing >= 2) _needsRestart = true; }
            y += rowH;

            string[] fxOpts = { L("set.low"), L("set.medium"), L("set.high"), L("set.super"), L("set.extreme") };
            int fx = _gui.Selector(new RectF(x0, y, colW, 36 * s), L("set.effects"), g.EffectsQuality, fxOpts);
            if (fx != g.EffectsQuality) { g.EffectsQuality = fx; changed = true; }
            float fov = _gui.Slider(new RectF(x1, y, colW, 36 * s), L("set.fov"), g.FieldOfView, 50f, 100f, ((int)g.FieldOfView) + "°");
            if (Math.Abs(fov - g.FieldOfView) > 0.4f) { g.FieldOfView = (float)Math.Round(fov); _engine.Renderer.ApplySettings(g); }
            y += rowH + 8 * s;

            if (_windowDirty) { _engine.UI.DrawTextShadow(L("set.window_apply_hint"), new Vector2(x0, y), 14 * s, Gui.TextDim, TextAlign.Left, false, 1f); y += 22 * s; }
            // preset description card
            string descKey = "set.preset_desc." + g.Preset.ToString().ToLowerInvariant();
            var card = new RectF(x0, y, c.W, 52 * s);
            if (card.Bottom <= c.Bottom + 40 * s)
            {
                bool super = g.Preset == GraphicsPreset.Super;
                _engine.UI.FillRoundedRect(card, 10 * s, Theme.Raise);
                _engine.UI.StrokeRoundedRect(card, 10 * s, super ? Theme.Alpha(Theme.Accent, 0.6f) : Theme.Line);
                UiKit.Paragraph(_engine.UI, L(descKey), new Vector2(card.X + 14 * s, card.Y + 8 * s), 14 * s, card.W - 28 * s, new Vector4(1, 1, 1, 0.92f));
            }
            if (changed)
            {
                g.Preset = GraphicsPreset.Custom;
                g.Clamp();
                _engine.Renderer.ApplySettings(g);
            }
        }

        bool _reportCopied;
        /// <summary>Phones: three presets, frame rate and sharpness; no window, no presets that only a PC can draw.</summary>
        void DrawPhoneGraphics(RectF c, float s)
        {
            var g = S.Graphics;
            float rowH = 52 * s, h = 42 * s, colW = (c.W - 40 * s) / 2f, x0 = c.X, x1 = c.X + colW + 40 * s, y = c.Y;
            bool changed = false;
            int fxBefore = g.EffectsQuality, txBefore = g.TextureQuality;
            string[] lmh = { L("set.low"), L("set.medium"), L("set.high") }, off = { L("set.off"), L("set.low"), L("set.medium") };
            int cur = g.Preset == GraphicsPreset.Custom ? 3 : Math.Min(2, (int)g.Preset);
            int p = _gui.Selector(new RectF(x0, y, colW, h), L("set.preset"), cur, new[] { lmh[0], lmh[1], lmh[2], L("set.custom") });
            if (p != cur) { if (p == 3) g.Preset = GraphicsPreset.Custom; else g.ApplyPreset((GraphicsPreset)p); _engine.Renderer.ApplySettings(g); }
            int fps = _gui.Selector(new RectF(x1, y, colW, h), L("set.fps_limit"), g.FpsLimit == 30 ? 0 : 1, new[] { "30", "60" });
            if (fps != (g.FpsLimit == 30 ? 0 : 1)) { g.FpsLimit = fps == 0 ? 30 : 60; if (Platform.DisplayChanged != null) Platform.DisplayChanged(g); }
            y += rowH;
            float rs = _gui.Slider(new RectF(x0, y, colW, h), L("set.render_scale"), g.RenderScale, 0.5f, 1f, (int)Math.Round(g.RenderScale * 100) + "%");
            rs = (float)Math.Round(rs * 20f) / 20f;
            if (Math.Abs(rs - g.RenderScale) > 0.01f) { g.RenderScale = rs; changed = true; }
            float vd = _gui.Slider(new RectF(x1, y, colW, h), L("set.view_distance"), g.ViewDistance, 150f, 600f, ((int)g.ViewDistance) + " m");
            if (Math.Abs(vd - g.ViewDistance) > 0.5f) { g.ViewDistance = (float)Math.Round(vd / 10f) * 10f; changed = true; }
            y += rowH;
            int sh = _gui.Selector(new RectF(x0, y, colW, h), L("set.shadows"), g.ShadowQuality, off);
            if (sh != g.ShadowQuality) { g.ShadowQuality = sh; changed = true; }
            int fx = _gui.Selector(new RectF(x1, y, colW, h), L("set.effects"), g.EffectsQuality, lmh);
            if (fx != g.EffectsQuality) { g.EffectsQuality = fx; changed = true; }
            y += rowH;
            int tq = _gui.Selector(new RectF(x0, y, colW, h), L("set.textures"), g.TextureQuality, new[] { lmh[0], lmh[2] });
            if (tq != g.TextureQuality) { g.TextureQuality = tq; changed = true; }
            float fov = _gui.Slider(new RectF(x1, y, colW, h), L("set.fov"), g.FieldOfView, 50f, 100f, ((int)g.FieldOfView) + "°");
            if (Math.Abs(fov - g.FieldOfView) > 0.4f) { g.FieldOfView = (float)Math.Round(fov); _engine.Renderer.ApplySettings(g); }
            y += rowH + 6 * s;
            UiKit.Paragraph(_engine.UI, L("set.phone_note") + "  (" + (int)Math.Round(_engine.Fps) + " FPS)", new Vector2(x0, y), 14 * s, c.W, Gui.TextDim);
            y += 44 * s;
            if (_gui.Button(new RectF(x0, y, 330 * s, 40 * s), L(_reportCopied ? "set.speed_copied" : "set.speed_report"), ButtonStyle.Grey, !CapturingKey, 15) && Platform.CopyText != null)
            {
                Platform.CopyText(FrameTimes.FullReport() + "\n" + g.Preset + " " + g.RenderScale.ToString("0.00") + " " + (int)g.ViewDistance + " m, " + g.FpsLimit + " fps");
                _reportCopied = true;
            }
            if (fxBefore != g.EffectsQuality || txBefore != g.TextureQuality) _needsRestart = true; // shaders and textures are made for one level
            if (changed) { g.Preset = GraphicsPreset.Custom; g.Clamp(); _engine.Renderer.ApplySettings(g); }
        }

        void ApplyWindow()
        {
            if (!_windowDirty || _engine.Window == null) return;
            _windowDirty = false;
            var g = S.Graphics;
            try
            {
                var w = _engine.Window;
                if (g.Fullscreen)
                {
                    w.WindowBorder = WindowBorder.Hidden;
                    w.WindowState = WindowState.Fullscreen;
                }
                else
                {
                    w.WindowState = WindowState.Normal;
                    w.WindowBorder = WindowBorder.Resizable;
                    w.Size = new Vector2D<int>(g.ResolutionWidth, g.ResolutionHeight);
                }
            }
            catch (Exception ex) { Log.Warn("Could not change window mode: " + ex.Message); _needsRestart = true; }
        }

        // ---------------- Interface ----------------
        void DrawInterface(RectF c, float s)
        {
            var it = S.Interface;
            var ui = _engine.UI;
            float colW = c.W * 0.56f, rowH = 44 * s, y = c.Y;
            string[] pos = { L("set.minimap_right"), L("set.minimap_left"), L("set.off") }; // order = MinimapPosition enum
            int np = _gui.Selector(new RectF(c.X, y, colW, 36 * s), L("set.minimap"), (int)it.MinimapPosition, pos);
            if (np != (int)it.MinimapPosition) it.MinimapPosition = (MinimapPosition)np;
            y += rowH;
            float z = _gui.Slider(new RectF(c.X, y, colW, 36 * s), L("set.minimap_zoom"), it.MinimapZoom, 0.5f, 3f, it.MinimapZoom.ToString("0.0") + "x");
            it.MinimapZoom = (float)Math.Round(z * 10f) / 10f;
            y += rowH;
            it.MinimapRotate = _gui.Toggle(new RectF(c.X, y, colW, 36 * s), L("set.minimap_rotate"), it.MinimapRotate);
            y += rowH + 10 * s;
            it.ShowDamageNumbers = _gui.Toggle(new RectF(c.X, y, colW, 36 * s), L("set.damage_numbers"), it.ShowDamageNumbers);
            y += rowH;
            float sh = _gui.Slider(new RectF(c.X, y, colW, 36 * s), L("set.camera_shake"), it.CameraShake, 0f, 1f, ((int)Math.Round(it.CameraShake * 100f)) + "%");
            it.CameraShake = (float)Math.Round(sh * 20f) / 20f;
            it.Clamp();

            // live preview: a little screen with the minimap in its corner
            float pw = c.W - colW - 40 * s, ph = pw * 9f / 16f;
            var scr = new RectF(c.X + colW + 40 * s, c.Y + 4 * s, pw, ph);
            ui.FillRoundedRect(scr.Inflate(6 * s), 12 * s, new Vector4(0.02f, 0.04f, 0.08f, 0.9f));
            ui.FillRectGradient(scr, new Vector4(0.42f, 0.62f, 0.86f, 1f), new Vector4(0.2f, 0.38f, 0.2f, 1f));
            ui.FillRect(new RectF(scr.X, scr.Y + ph * 0.62f, pw, ph * 0.38f), new Vector4(0.18f, 0.34f, 0.16f, 1f));
            ui.StrokeRoundedRect(scr.Inflate(6 * s), 12 * s, Theme.Line);
            if (it.MinimapPosition != MinimapPosition.Off)
            {
                float ms = ph * 0.3f * (0.85f + 0.15f * Math.Min(2f, it.MinimapZoom) / 2f);
                float mx = it.MinimapPosition == MinimapPosition.Left ? scr.X + 8 * s : scr.Right - 8 * s - ms;
                Vector2 mc = new Vector2(mx + ms * 0.5f, scr.Y + 8 * s + ms * 0.5f);
                ui.FillCircle(mc, ms * 0.5f + 2 * s, new Vector4(0.3f, 0.55f, 0.95f, 1f));
                ui.FillCircle(mc, ms * 0.5f - 1 * s, new Vector4(0.25f, 0.42f, 0.22f, 1f));
                float ang = it.MinimapRotate ? 0f : 0.7f;
                float sn = (float)Math.Sin(ang), cs = (float)Math.Cos(ang), al = ms * 0.2f;
                Vector2 up = new Vector2(sn, -cs), rt = new Vector2(cs, sn);
                ui.FillTriangle(mc + up * al, mc - up * al * 0.7f - rt * al * 0.65f, mc - up * al * 0.35f, new Vector4(1f, 0.92f, 0.35f, 1f));
                ui.FillTriangle(mc + up * al, mc - up * al * 0.35f, mc - up * al * 0.7f + rt * al * 0.65f, new Vector4(0.85f, 0.75f, 0.25f, 1f));
            }
            ui.DrawTextShadow(L("set.preview"), new Vector2(scr.Center.X, scr.Bottom + 12 * s), 14 * s, Gui.TextDim, TextAlign.Center, false, 1f);
        }

        // ---------------- Audio ----------------
        void DrawAudio(RectF c, float s)
        {
            var a = S.Audio;
            var ui = _engine.UI;
            float y = c.Y, w = c.W * 0.62f, rowH = 40 * s;
            float before = a.Master + a.Music + a.Effects + a.Environment;
            a.Master = _gui.Slider(new RectF(c.X, y, w, 36 * s), L("set.master"), a.Master, 0, 1); y += rowH;
            a.Music = _gui.Slider(new RectF(c.X, y, w, 36 * s), L("set.music"), a.Music, 0, 1); y += rowH;
            a.Effects = _gui.Slider(new RectF(c.X, y, w, 36 * s), L("set.sfx"), a.Effects, 0, 1); y += rowH;
            a.Environment = _gui.Slider(new RectF(c.X, y, w, 36 * s), L("set.environment"), a.Environment, 0, 1); y += rowH + 10 * s;
            if (Math.Abs(before - (a.Master + a.Music + a.Effects + a.Environment)) > 1e-4f) _engine.Audio.ApplySettings(a);

            var mic = _engine.Audio.Microphone;
            bool en = _gui.Toggle(new RectF(c.X, y, w, 36 * s), L("set.microphone"), a.MicrophoneEnabled);
            if (en != a.MicrophoneEnabled) { a.MicrophoneEnabled = en; _engine.Audio.ApplySettings(a); if (!en) StopMeter(); }
            y += rowH;
            if (_devices == null) { try { _devices = mic.ListDevices(); } catch (Exception) { _devices = new List<KeyValuePair<int, string>>(); } }
            var names = new List<string> { L("set.mic_default") };
            int sel = 0;
            for (int i = 0; i < _devices.Count; i++)
            {
                if (_devices[i].Key < 0) continue;
                names.Add(_devices[i].Value);
                if (_devices[i].Key == a.MicrophoneDevice) sel = names.Count - 1;
            }
            int ns = _gui.Selector(new RectF(c.X, y, w, 36 * s), L("set.mic_device"), sel, names.ToArray());
            if (ns != sel)
            {
                int dev = -1, k = 0;
                for (int i = 0; i < _devices.Count; i++) { if (_devices[i].Key < 0) continue; k++; if (k == ns) dev = _devices[i].Key; }
                a.MicrophoneDevice = dev;
                _engine.Audio.ApplySettings(a);
                if (_micMeter) { mic.Stop(); _micMeter = false; }
            }
            y += rowH;
            a.MicrophoneSensitivity = _gui.Slider(new RectF(c.X, y, w, 36 * s), L("set.mic_sensitivity"), a.MicrophoneSensitivity, 0, 1);
            y += rowH;

            // live level meter (local only)
            if (a.MicrophoneEnabled && !_micMeter) { _micMeter = mic.Start(); }
            var meter = new RectF(c.X + w * 0.45f, y + 6 * s, w * 0.55f - 70 * s, 18 * s);
            ui.DrawTextShadow(L("set.mic_level"), new Vector2(c.X, y + 4 * s), 18 * s, Vector4.One, TextAlign.Left, false, 1f);
            float lvl = _micMeter ? mic.Level : 0f;
            _gui.Bar(meter, lvl, lvl > 0.55f ? new Vector4(1f, 0.4f, 0.3f, 1) : new Vector4(0.35f, 0.9f, 0.4f, 1));
            string status = !a.MicrophoneEnabled ? L("set.mic_disabled") : mic.Error != null ? mic.Error : _micMeter ? L("set.mic_listening") : "";
            ui.DrawTextShadow(status, new Vector2(c.X + w * 0.45f, y + 28 * s), 13 * s, mic.Error != null ? new Vector4(1f, 0.6f, 0.5f, 1) : Gui.TextDim, TextAlign.Left, false, 1f);
            y += 56 * s;
            // privacy note
            var note = new RectF(c.X + w + 24 * s, c.Y, c.W - w - 24 * s, 210 * s);
            ui.FillRoundedRect(note, 8 * s, Theme.Raise);
            ui.StrokeRoundedRect(note, 8 * s, Theme.Line);
            float ny = note.Y + 12 * s;
            ui.DrawTextShadow(L("set.privacy_title"), new Vector2(note.X + 12 * s, ny), 16 * s, Gui.Accent, TextAlign.Left, true, 1f);
            ny += 26 * s;
            ny += UiKit.Paragraph(ui, L("set.mic_privacy"), new Vector2(note.X + 12 * s, ny), 13 * s, note.W - 24 * s, Vector4.One) + 8 * s;
            UiKit.Paragraph(ui, L("set.voice_chat_note"), new Vector2(note.X + 12 * s, ny), 13 * s, note.W - 24 * s, Gui.TextDim);
        }

        // ---------------- Controls ----------------
        void DrawControls(RectF c, float s)
        {
            var ctl = S.Controls;
            var ui = _engine.UI;
            float half = (c.W - 30 * s) / 2f;
            if (Platform.Mobile)
            {
                ctl.MouseSensitivity = _gui.Slider(new RectF(c.X, c.Y, half, 42 * s), L("set.look_sensitivity"), ctl.MouseSensitivity, 0.1f, 3f, ctl.MouseSensitivity.ToString("0.00"));
                ctl.InvertY = _gui.Toggle(new RectF(c.X + half + 30 * s, c.Y, half, 42 * s), L("set.invert_y"), ctl.InvertY);
                UiKit.Paragraph(ui, L("set.touch_help"), new Vector2(c.X, c.Y + 66 * s), 17 * s, c.W, Theme.Text);
                return;
            }
            ctl.MouseSensitivity = _gui.Slider(new RectF(c.X, c.Y, half, 34 * s), L("set.mouse_sensitivity"), ctl.MouseSensitivity, 0.1f, 3f, ctl.MouseSensitivity.ToString("0.00"));
            ctl.InvertY = _gui.Toggle(new RectF(c.X + half + 30 * s, c.Y, half, 34 * s), L("set.invert_y"), ctl.InvertY);
            float y = c.Y + 44 * s;
            ui.DrawTextShadow(L("set.key_bindings"), new Vector2(c.X, y), 17 * s, Gui.Accent, TextAlign.Left, true, 1f);
            if (_gui.Button(new RectF(c.Right - 220 * s, y - 4 * s, 220 * s, 30 * s), L("set.reset_defaults"), ButtonStyle.Grey, !CapturingKey, 14))
            {
                ctl.KeyBindings = ControlSettings.DefaultBindings();
                _engine.Input.RebuildBindings();
            }
            y += 32 * s;
            int perCol = (Actions.Length + 1) / 2;
            float rowStep = Math.Min(33 * s, (c.Bottom + 60 * s - y) / perCol);
            for (int i = 0; i < Actions.Length; i++)
            {
                string act = Actions[i];
                float x = c.X + (i / perCol) * (half + 30 * s);
                float yy = y + (i % perCol) * rowStep;
                ui.DrawTextShadow(L("action." + act), new Vector2(x, yy + 6 * s), 15 * s, Vector4.One, TextAlign.Left, false, 1f);
                string key = _engine.Input.BindingName(act);
                bool cap = _capturing == act;
                string label = cap ? L("set.press_key") : KeyName(key);
                if (_gui.Button(new RectF(x + half - 170 * s, yy, 170 * s, 29 * s), label, cap ? ButtonStyle.Green : ButtonStyle.Blue, _capturing == null || cap, 14))
                { _capturing = act; _captureFrames = 0; }
            }
        }

        void HandleKeyCapture()
        {
            if (_capturing == null) return;
            _captureFrames++;
            var k = _engine.Input.LastKeyPressed;
            string name = null;
            if (k != Key.Unknown)
            {
                if (k == Key.Escape && _capturing != "Pause") { _capturing = null; return; }
                name = k.ToString();
            }
            else if (_captureFrames > 2)
            {
                // mouse buttons (skip the click that opened the capture)
                if (_engine.Input.MousePressed(0)) name = "MouseLeft";
                else if (_engine.Input.MousePressed(1)) name = "MouseRight";
                else if (_engine.Input.MousePressed(2)) name = "MouseMiddle";
                if (name == "MouseLeft" && _capturing == "Pause") name = null;
            }
            if (name == null) return;
            var binds = S.Controls.KeyBindings;
            // swap with an action that already uses this key
            string old; binds.TryGetValue(_capturing, out old);
            foreach (var a in Actions)
                if (a != _capturing && binds.ContainsKey(a) && binds[a] == name) binds[a] = old;
            binds[_capturing] = name;
            _engine.Input.RebuildBindings();
            _capturing = null;
        }

        public static string KeyName(string key)
        {
            if (string.IsNullOrEmpty(key)) return "-";
            switch (key)
            {
                case "ControlLeft": return "L-Ctrl";
                case "ControlRight": return "R-Ctrl";
                case "ShiftLeft": return "L-Shift";
                case "ShiftRight": return "R-Shift";
                case "AltLeft": return "L-Alt";
                case "Escape": return "Esc";
                case "MouseLeft": return L("set.mouse_left");
                case "MouseRight": return L("set.mouse_right");
                case "MouseMiddle": return L("set.mouse_middle");
                default: return key.StartsWith("Number") ? key.Substring(6) : key;
            }
        }

        // ---------------- Language ----------------
        void DrawLanguage(RectF c, float s)
        {
            var ui = _engine.UI;
            ui.DrawTextShadow(L("set.language_hint"), new Vector2(c.Center.X, c.Y), 17 * s, Gui.TextDim, TextAlign.Center, false, 1f);
            for (int i = 0; i < Localization.Languages.Length; i++)
            {
                string lang = Localization.Languages[i];
                var r = RectF.Centered(new Vector2(c.Center.X, c.Y + 80 * s + i * 72 * s), 360 * s, 58 * s);
                bool cur = S.Language == lang;
                if (cur) Theme.Frame(ui, r.Inflate(3 * s), 11 * s, 2 * s, Theme.Accent);
                if (_gui.Button(r, Localization.LanguageNames[i], cur ? ButtonStyle.Green : ButtonStyle.Blue, true, 22))
                {
                    S.Language = lang;
                    Localization.Current = lang;
                }
            }
        }

        static string L(string k) { return Localization.T(k); }
    }
}
