using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Core;
using BirdGame.UI;
using BirdGame.World;
using Silk.NET.Input;

namespace BirdGame.Scenes
{
    /// <summary>
    /// MAP SELECT: the chosen map fills the screen (textures/ui/maps/&lt;id&gt;.jpg, or the map's minimap image made in the background when
    /// the preview is missing) with name, tags and description; below it a strip with all maps that scrolls with the selection.
    /// Confirm sets GameApp.Instance.SelectedMap and goes to nextScene ("select" for local play, "host" for creating a server).
    /// Mouse (click, wheel), Left/Right (A/D), Enter, Esc. Test args: --set map=&lt;id&gt; preselects a map.
    /// </summary>
    public sealed class MapSelectScene : Scene
    {
        readonly string _next;
        Gui _gui;
        MapInfo[] _maps;
        int _sel, _prevSel;
        float _time, _intro, _switch = 1f, _leave, _scroll;
        bool _leaving;
        Texture2D[] _preview;
        bool[] _isMinimap, _missing;
        float[] _hover;
        Task<MinimapImage> _job;
        int _jobMap;
        readonly List<Texture2D> _owned = new List<Texture2D>();

        public MapSelectScene(string nextScene) { _next = string.IsNullOrEmpty(nextScene) ? "select" : nextScene; }

        public override void Enter()
        {
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            _maps = MapCatalog.All;
            int n = _maps.Length;
            _preview = new Texture2D[n]; _isMinimap = new bool[n]; _missing = new bool[n]; _hover = new float[n];
            string cur = GameApp.Instance != null ? GameApp.Instance.Args.Get("map") ?? GameApp.Instance.SelectedMap : MapCatalog.DefaultMapId;
            for (int i = 0; i < n; i++)
            {
                if (_maps[i].Id == cur) _sel = i;
                try { _preview[i] = Engine.Assets.OptionalTexture(_maps[i].PreviewTexture, true); } catch (Exception) { }
                _missing[i] = _preview[i] == null;
            }
            _prevSel = _sel;
            _scroll = _sel;
            Engine.Input.CursorLocked = false;
        }

        public override void Exit()
        {
            foreach (var t in _owned) t.Dispose();
            _owned.Clear();
        }

        /// <summary>Makes stand-in pictures one at a time (world generation is CPU only), the selected map first.</summary>
        void PollJobs()
        {
            if (_job == null)
            {
                int next = _missing[_sel] ? _sel : Array.IndexOf(_missing, true);
                if (next < 0) return;
                _missing[next] = false; _jobMap = next;
                var info = _maps[next];
                _job = Task.Run(() => { using (var w = MapCatalog.Create(info.Id, info.DefaultSeed)) return w.BuildMinimap(256); });
                return;
            }
            if (!_job.IsCompleted) return;
            var j = _job; _job = null;
            if (j.IsFaulted || j.Result == null) { Log.Warn("Map preview fallback failed for " + _maps[_jobMap].Id + (j.Exception != null ? ": " + j.Exception.GetBaseException().Message : "")); return; }
            var img = j.Result;
            var tex = new Texture2D(Engine.GL, img.Size, img.Size, img.Rgba, true, false);
            _owned.Add(tex);
            _preview[_jobMap] = tex;
            _isMinimap[_jobMap] = true;
        }

        void Choose(int i)
        {
            if (i == _sel || i < 0 || i >= _maps.Length) return;
            _prevSel = _sel; _sel = i; _switch = 0f;
            Engine.Audio.PlayUI("ui/hover");
        }

        void Confirm()
        {
            if (_leaving) return;
            _leaving = true;
            Engine.Audio.PlayUI("ui/map_select");
            if (GameApp.Instance != null) GameApp.Instance.SelectedMap = _maps[_sel].Id;
            BirdGame.Rendering.MapGrading.Apply(Engine.Renderer, _maps[_sel].Id);
        }

        void Back() { GameApp.Go(_next == "host" ? "servers" : "local"); }

        public override void Update(float dt)
        {
            _time += dt;
            _intro = Math.Min(1f, _intro + dt * 2f);
            _switch = Math.Min(1f, _switch + dt * 2.5f);
            PollJobs();
            var input = Engine.Input;
            if (_leaving)
            {
                _leave += dt * 3f;
                if (_leave >= 1f) GameApp.Go(_next);
                return;
            }
            if (input.WasPressed(Key.Left) || input.WasPressed(Key.A)) Choose((_sel + _maps.Length - 1) % _maps.Length);
            if (input.WasPressed(Key.Right) || input.WasPressed(Key.D)) Choose((_sel + 1) % _maps.Length);
            if (Math.Abs(input.Scroll) > 0.01f) Choose(Math.Max(0, Math.Min(_maps.Length - 1, _sel - Math.Sign(input.Scroll))));
            if (input.WasPressed(Key.Enter) || input.WasPressed(Key.KeypadEnter)) Confirm();
            if (input.ActionPressed("Pause")) { Engine.Audio.PlayUI("ui/back"); Back(); }
        }

        static float Ease(float t) { t = Math.Max(0f, Math.Min(1f, t)); return 1f - (1f - t) * (1f - t) * (1f - t); }

        public override void Render(float dt)
        {
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            ui.Begin(Engine.Width, Engine.Height);
            _gui.Begin(dt);
            _gui.Interactive = !_leaving;
            var full = new RectF(0, 0, W, H);

            // the selected map fills the screen, cross-fading, with a slow push in
            ui.FillRect(full, Theme.Ink);
            float sw = Ease(_switch), zoom = 1.04f + 0.03f * (float)Math.Sin(_time * 0.12f);
            if (sw < 1f) ui.DrawImage(_preview[_prevSel], full, 0, 1f, _isMinimap[_prevSel] ? 0.6f : 1f, zoom, _isMinimap[_prevSel]);
            ui.DrawImage(_preview[_sel], full, 0, sw, _isMinimap[_sel] ? 0.6f : 1f, zoom, _isMinimap[_sel]);
            Theme.ScrimLeft(ui, W * 0.62f, H, 0.80f); // white text must also work on the snow maps
            Theme.Scrim(ui, new RectF(0, H * 0.30f, W, H * 0.70f), 0f, 0.93f);
            UiKit.Title(ui, Localization.T("mapselect.title"), W, s);
            ui.DrawTextShadow(Localization.T(_next == "host" ? "mapselect.subtitle_host" : "mapselect.subtitle"), new Vector2(40 * s, 60 * s), Theme.Body * s, Theme.Text);

            // name, tags, description
            var info = _maps[_sel];
            float intro = Ease(_intro) * (0.3f + 0.7f * sw), x = 40 * s;
            float stripTop = H - 212 * s, y = stripTop - 22 * s;
            string desc = ui.Wrap(Localization.T(info.DescKey), 16 * s, 640 * s);
            y -= ui.MeasureText(desc, 16 * s).Y;
            ui.DrawTextShadow(desc, new Vector2(x, y), 16 * s, Theme.Alpha(new Vector4(0.86f, 0.885f, 0.905f, 1f), intro));
            y -= 36 * s;
            if (info.TagKeys != null)
            {
                float tx = x;
                foreach (var k in info.TagKeys) tx += UiKit.Tag(ui, tx, y, Localization.T(k), s, intro) + 8 * s;
            }
            y -= 58 * s;
            ui.DrawTextShadow(Localization.T(info.NameKey), new Vector2(x, y), Theme.Display * s, Theme.Alpha(Theme.Text, intro), TextAlign.Left, true);

            // strip with all maps
            const float CardW = 176f, CardH = 104f, Gap = 12f;
            float step = (CardW + Gap) * s, view = W - 80 * s;
            float maxScroll = Math.Max(0f, _maps.Length * step - Gap * s - view);
            float want = Math.Max(0f, Math.Min(maxScroll, _sel * step - (view - CardW * s) * 0.5f));
            _scroll = _time < 0.1f ? want : _scroll + (want - _scroll) * Math.Min(1f, dt * 9f);
            var mouse = Engine.Input.MousePosition;
            for (int i = 0; i < _maps.Length; i++)
            {
                var r = new RectF(x + i * step - _scroll, stripTop, CardW * s, CardH * s);
                if (r.Right < 0 || r.X > W) continue;
                bool sel = i == _sel, hov = _gui.Interactive && r.Contains(mouse);
                _hover[i] += ((hov ? 1f : 0f) - _hover[i]) * Math.Min(1f, dt * 12f);
                float h = _hover[i], rad = Theme.Radius * s;
                ui.FillRoundedRect(r, rad, new Vector4(0.09f, 0.10f, 0.115f, 1f));
                if (_preview[i] != null) ui.DrawImage(_preview[i], r, rad, 1f, sel ? 1f : 0.72f + 0.2f * h, 1f + 0.05f * h, _isMinimap[i]);
                else
                {
                    float p = 0.5f + 0.5f * (float)Math.Sin(_time * 4f);
                    ui.FillCircle(r.Center - new Vector2(0, 10 * s), 5 * s, new Vector4(1, 1, 1, 0.12f + 0.18f * p));
                }
                ui.FillRoundedRect(new RectF(r.X, r.Y + r.H * 0.4f, r.W, r.H * 0.6f), rad, new Vector4(0, 0, 0, 0f), new Vector4(0, 0, 0, 0.85f));
                string name = ui.Wrap(Localization.T(info == _maps[i] ? info.NameKey : _maps[i].NameKey), 13 * s, r.W - 20 * s, true);
                ui.DrawText(name, new Vector2(r.X + 10 * s, r.Bottom - 8 * s - ui.MeasureText(name, 13 * s, true).Y), 13 * s, sel ? Theme.Accent : Theme.Text, TextAlign.Left, true);
                if (sel) Theme.Frame(ui, r, rad, 2.5f * s, Theme.Accent);
                else ui.StrokeRoundedRect(r, rad, Theme.Alpha(Theme.Line, 1f + h));
                if (hov && Engine.Input.MouseReleased(0)) { if (sel) Confirm(); else Choose(i); }
            }

            if (UiKit.Back(_gui, H, s)) Back();
            if (!Platform.Mobile) ui.DrawText(Localization.T("mapselect.hint"), new Vector2(W * 0.5f, H - 56 * s), 13 * s, Theme.Faint, TextAlign.Center);
            if (_gui.Button(new RectF(W - 300 * s, H - 72 * s, 260 * s, 48 * s), Localization.T(_next == "host" ? "mapselect.host" : "mapselect.play"), ButtonStyle.Green, true, 18)) Confirm();

            if (_leaving) ui.FillRect(full, new Vector4(0, 0, 0, Math.Min(1f, _leave)));
            _gui.End();
            ui.End();
        }
    }
}
