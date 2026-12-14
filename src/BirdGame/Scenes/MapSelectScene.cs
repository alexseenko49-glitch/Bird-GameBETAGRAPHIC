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
    /// MAP SELECT (Graphics agent). Cards for every MapCatalog.All entry: preview (textures/ui/maps/&lt;id&gt;.jpg, or the map's
    /// minimap image generated in the background when the preview is missing), name, description and biome tags.
    /// Confirm sets GameApp.Instance.SelectedMap and goes to nextScene ("select" for local play, "host" for creating a server).
    /// Mouse, Left/Right (A/D), Enter, Esc.
    /// </summary>
    public sealed class MapSelectScene : Scene
    {
        readonly string _next;
        Gui _gui;
        MapInfo[] _maps;
        int _sel, _prevSel;
        float _time, _intro, _switch = 1f, _leave;
        bool _leaving;
        readonly Texture2D[] _preview = new Texture2D[8];
        readonly bool[] _isMinimap = new bool[8];
        readonly Task<MinimapImage>[] _jobs = new Task<MinimapImage>[8];
        readonly float[] _hover = new float[8];
        readonly List<Texture2D> _owned = new List<Texture2D>();

        public MapSelectScene(string nextScene) { _next = string.IsNullOrEmpty(nextScene) ? "select" : nextScene; }

        public override void Enter()
        {
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            _maps = MapCatalog.All;
            string cur = GameApp.Instance != null ? GameApp.Instance.SelectedMap : MapCatalog.DefaultMapId;
            _sel = 0;
            for (int i = 0; i < _maps.Length; i++) if (_maps[i].Id == cur) _sel = i;
            _prevSel = _sel;
            for (int i = 0; i < _maps.Length && i < _preview.Length; i++)
            {
                try { _preview[i] = Engine.Assets.OptionalTexture(_maps[i].PreviewTexture, false); } catch (Exception) { _preview[i] = null; }
                if (_preview[i] == null)
                {
                    // fallback: the map's own minimap image, built off the main thread (world generation is CPU only)
                    var info = _maps[i];
                    _jobs[i] = Task.Run(() =>
                    {
                        using (var w = MapCatalog.Create(info.Id, info.DefaultSeed)) return w.BuildMinimap(256);
                    });
                }
            }
            Engine.Input.CursorLocked = false;
        }

        public override void Exit()
        {
            foreach (var t in _owned) t.Dispose();
            _owned.Clear();
        }

        void PollJobs()
        {
            for (int i = 0; i < _maps.Length && i < _jobs.Length; i++)
            {
                var j = _jobs[i];
                if (j == null || !j.IsCompleted) continue;
                _jobs[i] = null;
                if (j.IsFaulted || j.Result == null) { Log.Warn("Map preview fallback failed for " + _maps[i].Id + (j.Exception != null ? ": " + j.Exception.GetBaseException().Message : "")); continue; }
                var img = j.Result;
                var tex = new Texture2D(Engine.GL, img.Size, img.Size, img.Rgba, true, false);
                _owned.Add(tex);
                _preview[i] = tex;
                _isMinimap[i] = true;
            }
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

        public override void Update(float dt)
        {
            _time += dt;
            _intro = Math.Min(1f, _intro + dt * 2f);
            _switch = Math.Min(1f, _switch + dt * 3.5f);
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
            if (input.WasPressed(Key.Enter) || input.WasPressed(Key.KeypadEnter)) Confirm();
            if (input.ActionPressed("Pause")) { Engine.Audio.PlayUI("ui/back"); GameApp.Go(_next == "host" ? "servers" : "local"); }
        }

        static float Ease(float t) { t = Math.Max(0f, Math.Min(1f, t)); return 1f - (1f - t) * (1f - t) * (1f - t); }

        void DrawCover(UIRenderer ui, Texture2D tex, RectF r, float alpha, float zoom, bool minimap)
        {
            if (tex == null) return;
            float ia = tex.Width / (float)Math.Max(1, tex.Height), ra = r.W / Math.Max(1f, r.H);
            // UV crop for "cover" fitting
            float uw = 1f, vh = 1f;
            if (ia > ra) uw = ra / ia; else vh = ia / ra;
            uw /= zoom; vh /= zoom;
            var uv = new RectF((1f - uw) * 0.5f, (1f - vh) * 0.5f, uw, vh);
            if (minimap) uv = new RectF(uv.X + uv.W, uv.Y + uv.H, -uv.W, -uv.H); // world +Z (north) up, +X left
            ui.DrawTexture(tex, r, new Vector4(1, 1, 1, alpha), uv);
        }

        public override void Render(float dt)
        {
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            ui.Begin(Engine.Width, Engine.Height);
            _gui.Begin(dt);
            _gui.Interactive = !_leaving;

            // background: selected map preview (cross-fade), slow drift
            ui.FillRect(new RectF(0, 0, W, H), new Vector4(0.02f, 0.04f, 0.08f, 1f));
            float sw = Ease(_switch);
            float drift = 1.08f + 0.03f * (float)Math.Sin(_time * 0.12f);
            if (sw < 1f && _preview[_prevSel] != null) DrawCover(ui, _preview[_prevSel], new RectF(0, 0, W, H), 1f, drift, _isMinimap[_prevSel]);
            if (_preview[_sel] != null) DrawCover(ui, _preview[_sel], new RectF(0, 0, W, H), sw, drift, _isMinimap[_sel]);
            ui.FillRect(new RectF(0, 0, W, H), new Vector4(0.01f, 0.03f, 0.07f, 0.55f));
            ui.FillRectGradient(new RectF(0, 0, W, 140 * s), new Vector4(0, 0, 0, 0.6f), new Vector4(0, 0, 0, 0));
            ui.FillRectGradient(new RectF(0, H - 160 * s, W, 160 * s), new Vector4(0, 0, 0, 0), new Vector4(0, 0, 0, 0.75f));

            float intro = Ease(_intro);
            ui.DrawTextOutlined(Localization.T("mapselect.title"), new Vector2(W * 0.5f, 26 * s - (1f - intro) * 40 * s), 46 * s,
                new Vector4(1, 1, 1, intro), new Vector4(0.8f, 0.9f, 1f, intro), new Vector4(0.02f, 0.05f, 0.14f, 0.9f * intro), 2f * s, TextAlign.Center, true, 4f * s, 3f * s);
            ui.DrawTextShadow(Localization.T(_next == "host" ? "mapselect.subtitle_host" : "mapselect.subtitle"), new Vector2(W * 0.5f, 84 * s), 17 * s,
                new Vector4(1f, 0.9f, 0.6f, 0.9f * intro), TextAlign.Center, false, 1.2f * s);

            // cards
            int n = _maps.Length;
            float gap = 26 * s;
            float cw = Math.Min(360 * s, (W - 80 * s - gap * (n - 1)) / Math.Max(1, n));
            float ch = Math.Min(392 * s, H - 290 * s);
            float total = n * cw + (n - 1) * gap;
            float x0 = (W - total) * 0.5f, y0 = 128 * s;
            var mouse = Engine.Input.MousePosition;
            for (int i = 0; i < n; i++)
            {
                var info = _maps[i];
                bool sel = i == _sel;
                var r0 = new RectF(x0 + i * (cw + gap), y0, cw, ch);
                bool hov = _gui.Interactive && r0.Contains(mouse);
                _hover[i] += ((hov || sel ? 1f : 0f) - _hover[i]) * Math.Min(1f, dt * 10f);
                float h = _hover[i];
                float ent = Ease(_intro * 1.5f - i * 0.15f);
                float grow = sel ? 6f * s : 0f;
                var r = new RectF(r0.X - grow, r0.Y - grow - h * 6 * s + (1f - ent) * 50 * s, r0.W + grow * 2, r0.H + grow * 2);
                float a = ent * (_leaving && !sel ? 1f - Math.Min(1f, _leave * 1.5f) : 1f);
                if (a <= 0.01f) continue;

                ui.FillRoundedRect(new RectF(r.X + 4 * s, r.Y + 10 * s, r.W, r.H), 18 * s, new Vector4(0, 0, 0, 0.45f * a));
                if (sel)
                {
                    float pulse = 0.5f + 0.5f * (float)Math.Sin(_time * 3.5f);
                    ui.FillRoundedRect(r.Inflate((5f + 2f * pulse) * s), 21 * s, new Vector4(1f, 0.82f, 0.3f, (0.75f + 0.25f * pulse) * a));
                }
                ui.FillRoundedRect(r, 18 * s, new Vector4(0.08f, 0.16f, 0.32f, 0.97f * a), new Vector4(0.03f, 0.06f, 0.14f, 0.97f * a));

                // preview
                var pr = new RectF(r.X + 10 * s, r.Y + 10 * s, r.W - 20 * s, r.H * 0.56f);
                ui.FillRoundedRect(pr, 12 * s, new Vector4(0.05f, 0.1f, 0.12f, a));
                if (_preview[i] != null)
                {
                    ui.PushClip(pr);
                    DrawCover(ui, _preview[i], pr, a, 1f + 0.06f * h, _isMinimap[i]);
                    ui.PopClip();
                }
                else
                {
                    // generating
                    Vector2 c = pr.Center;
                    for (int k = 0; k < 8; k++)
                    {
                        float ang = _time * 5f - k * 0.55f;
                        ui.FillCircle(c + new Vector2((float)Math.Cos(ang), (float)Math.Sin(ang)) * 14 * s, (3f - k * 0.25f) * s, new Vector4(1f, 0.85f, 0.4f, (1f - k / 8f) * a));
                    }
                }
                ui.FillRectGradient(new RectF(pr.X, pr.Bottom - 50 * s, pr.W, 50 * s), new Vector4(0, 0, 0, 0), new Vector4(0.03f, 0.06f, 0.14f, 0.85f * a));
                if (h > 0.02f) ui.FillSheen(pr, 12 * s, (_time * 0.35f) % 1f, new Vector4(1, 1, 1, 0.12f * h * a));
                ui.StrokeRoundedRect(pr, 12 * s, new Vector4(1, 1, 1, 0.25f * a));

                // name + tags + description
                float ty = pr.Bottom + 12 * s;
                ui.DrawTextOutlined(Localization.T(info.NameKey).ToUpperInvariant(), new Vector2(r.Center.X, ty), 27 * s, new Vector4(1, 1, 1, a),
                    sel ? new Vector4(1f, 0.88f, 0.55f, a) : new Vector4(0.82f, 0.9f, 1f, a), new Vector4(0.01f, 0.03f, 0.1f, 0.9f * a), 1.4f * s, TextAlign.Center, true, 2f * s, 0f);
                ty += 42 * s;
                if (info.TagKeys != null)
                {
                    float tw = 0f;
                    float tsz = 13 * s;
                    for (int k = 0; k < info.TagKeys.Length; k++) tw += ui.MeasureText(Localization.T(info.TagKeys[k]), tsz, true).X + 20 * s + 6 * s;
                    float tx = r.Center.X - (tw - 6 * s) * 0.5f;
                    if (tw > r.W - 20 * s) tx = r.X + 10 * s;
                    for (int k = 0; k < info.TagKeys.Length; k++)
                    {
                        string tag = Localization.T(info.TagKeys[k]);
                        float w = ui.MeasureText(tag, tsz, true).X + 20 * s;
                        if (tx + w > r.Right - 8 * s) break;
                        var chip = new RectF(tx, ty, w, 22 * s);
                        ui.FillRoundedRect(chip, 11 * s, new Vector4(0.15f, 0.32f, 0.55f, 0.9f * a));
                        ui.StrokeRoundedRect(chip, 11 * s, new Vector4(0.6f, 0.82f, 1f, 0.45f * a));
                        ui.DrawText(tag, new Vector2(chip.Center.X, chip.Y + 3 * s), tsz, new Vector4(1, 1, 1, a), TextAlign.Center, true);
                        tx += w + 6 * s;
                    }
                }
                ty += 34 * s;
                string desc = ui.Wrap(Localization.T(info.DescKey), 14 * s, r.W - 36 * s);
                ui.DrawText(desc, new Vector2(r.Center.X, ty), 14 * s, new Vector4(0.88f, 0.92f, 1f, 0.92f * a), TextAlign.Center);

                if (sel)
                {
                    var check = new Vector2(r.Right - 22 * s, r.Y + 22 * s);
                    ui.FillCircle(check, 15 * s, new Vector4(1f, 0.8f, 0.25f, a));
                    ui.DrawTextureRotated(null, check + new Vector2(-4f * s, 3f * s), new Vector2(3.4f * s, 9f * s), -0.75f, new Vector4(0.25f, 0.15f, 0f, a));
                    ui.DrawTextureRotated(null, check + new Vector2(3f * s, -1f * s), new Vector2(3.4f * s, 16f * s), 0.65f, new Vector4(0.25f, 0.15f, 0f, a));
                }
                if (hov && Engine.Input.MouseReleased(0))
                {
                    if (sel) Confirm(); else Choose(i);
                }
            }

            // dots + buttons
            float by = H - 82 * s;
            if (_gui.Button(new RectF(30 * s, by, 210 * s, 56 * s), Localization.T("menu.back"), ButtonStyle.Grey))
                GameApp.Go(_next == "host" ? "servers" : "local");
            if (_gui.Button(new RectF(W - 330 * s, by, 300 * s, 60 * s), Localization.T(_next == "host" ? "mapselect.host" : "mapselect.play"), ButtonStyle.Green, true, 24))
                Confirm();
            ui.DrawTextShadow(Localization.T("mapselect.hint"), new Vector2(W * 0.5f, by + 20 * s), 14 * s, Gui.TextDim, TextAlign.Center, false, 1f);

            if (_leaving) ui.FillRect(new RectF(0, 0, W, H), new Vector4(0, 0, 0, Math.Min(1f, _leave)));
            _gui.End();
            ui.End();
        }
    }
}
