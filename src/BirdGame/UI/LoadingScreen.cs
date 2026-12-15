using System;
using System.Diagnostics;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.World;

namespace BirdGame.UI
{
    /// <summary>
    /// Loading screen (Graphics agent). Call every frame while a world loads, between ui.Begin/ui.End:
    ///   LoadingScreen.Draw(Engine.UI, progress01, statusText, mapId);
    /// Shows the map preview (textures/ui/maps/&lt;id&gt;.jpg, slow pan/zoom), map name, description and biome tags,
    /// a progress bar, a spinner and rotating gameplay tips. Missing preview -> painted gradient background.
    /// </summary>
    public static class LoadingScreen
    {
        static readonly Stopwatch _clock = Stopwatch.StartNew();
        static float _shown;     // smoothed progress
        static double _lastT;
        const int TipCount = 8;

        public static void Draw(UIRenderer ui, float progress01, string status, string mapId)
        {
            float t = (float)_clock.Elapsed.TotalSeconds;
            float dt = (float)Math.Min(0.1, t - _lastT); _lastT = t;
            progress01 = Math.Max(0f, Math.Min(1f, progress01));
            if (progress01 < _shown - 0.2f) _shown = progress01;              // new load started
            _shown += (progress01 - _shown) * Math.Min(1f, dt * 8f);
            float s = ui.Scale, W = ui.Width, H = ui.Height;

            MapInfo info = null;
            try { info = MapCatalog.Get(string.IsNullOrEmpty(mapId) ? MapCatalog.DefaultMapId : mapId); } catch (Exception) { }
            Texture2D preview = null;
            if (info != null && !string.IsNullOrEmpty(info.PreviewTexture) && ui.Assets != null)
            {
                try { preview = ui.Assets.OptionalTexture(info.PreviewTexture, false); } catch (Exception) { preview = null; }
            }

            // background
            ui.FillRect(new RectF(0, 0, W, H), new Vector4(0.03f, 0.05f, 0.09f, 1f));
            if (preview != null)
            {
                float zoom = 1.06f + 0.04f * (float)Math.Sin(t * 0.07f);
                float ia = preview.Width / (float)Math.Max(1, preview.Height), sa = W / H;
                float bw = W, bh = H;
                if (ia > sa) bw = H * ia; else bh = W / ia;
                bw *= zoom; bh *= zoom;
                float px = (float)Math.Sin(t * 0.05f) * (bw - W) * 0.4f;
                ui.DrawTexture(preview, new RectF((W - bw) * 0.5f + px, (H - bh) * 0.5f, bw, bh), new Vector4(1, 1, 1, 1));
            }
            else
            {
                ui.FillRectGradient(new RectF(0, 0, W, H), new Vector4(0.16f, 0.3f, 0.5f, 1f), new Vector4(0.05f, 0.12f, 0.1f, 1f));
                for (int i = 0; i < 6; i++)
                {
                    float x = (i * 0.21f + t * 0.01f * (1 + i % 3)) % 1.2f - 0.1f;
                    ui.FillCircle(new Vector2(x * W, H * (0.3f + 0.1f * (i % 3))), (120f + i * 30f) * s, new Vector4(1, 1, 1, 0.025f));
                }
            }
            ui.FillRectGradient(new RectF(0, 0, W, H * 0.25f), new Vector4(0, 0, 0, 0.55f), new Vector4(0, 0, 0, 0f));
            ui.FillRectGradient(new RectF(0, H * 0.5f, W, H * 0.5f), new Vector4(0, 0, 0, 0f), new Vector4(0.0f, 0.01f, 0.03f, 0.9f));

            // small logo top-left
            float ls = 30f * s;
            ui.DrawTextOutlined(GameInfo.Title, new Vector2(34f * s, 26f * s), ls, new Vector4(1, 1, 1, 1), new Vector4(0.78f, 0.88f, 1f, 1f),
                new Vector4(0.02f, 0.06f, 0.16f, 0.9f), 1.4f * s, TextAlign.Left, true, 2f * s, 2f * s);
            ui.DrawTextEx(GameInfo.Subtitle, new Vector2(36f * s, 26f * s + ls * 1.1f), 13f * s, new Vector4(1f, 0.88f, 0.5f, 1f), new Vector4(0.95f, 0.62f, 0.2f, 1f), TextAlign.Left, true, 4f * s);

            // map title block
            float x0 = 60f * s, yb = H - 190f * s;
            string name = info != null ? Localization.T(info.NameKey) : (mapId ?? "");
            ui.DrawTextOutlined(name.ToUpperInvariant(), new Vector2(x0, yb - 64f * s), 54f * s, new Vector4(1, 1, 1, 1), new Vector4(0.85f, 0.92f, 1f, 1f),
                new Vector4(0.01f, 0.03f, 0.1f, 0.85f), 2f * s, TextAlign.Left, true, 3f * s, 3f * s);
            if (info != null)
            {
                string desc = ui.Wrap(Localization.T(info.DescKey), 18f * s, Math.Min(W * 0.55f, 760f * s));
                ui.DrawTextShadow(desc, new Vector2(x0 + 2f * s, yb + 2f * s), 18f * s, new Vector4(1, 1, 1, 0.9f), TextAlign.Left, false, 1.5f * s);
                float tx = x0, ty = yb - 92f * s;
                if (info.TagKeys != null)
                    for (int i = 0; i < info.TagKeys.Length; i++)
                    {
                        string tag = Localization.T(info.TagKeys[i]);
                        float tw = ui.MeasureText(tag, 14f * s, true).X + 22f * s;
                        ui.FillRoundedRect(new RectF(tx, ty, tw, 24f * s), 12f * s, new Vector4(0.1f, 0.2f, 0.36f, 0.85f));
                        ui.StrokeRoundedRect(new RectF(tx, ty, tw, 24f * s), 12f * s, new Vector4(0.6f, 0.8f, 1f, 0.45f));
                        ui.DrawText(tag, new Vector2(tx + tw * 0.5f, ty + 3f * s), 14f * s, new Vector4(1, 1, 1, 0.95f), TextAlign.Center, true);
                        tx += tw + 8f * s;
                    }
            }

            // progress bar
            var bar = new RectF(x0, H - 84f * s, W - x0 * 2f, 14f * s);
            ui.FillRoundedRect(new RectF(bar.X - 2f * s, bar.Y - 2f * s, bar.W + 4f * s, bar.H + 4f * s), 9f * s, new Vector4(0, 0, 0, 0.55f));
            ui.FillRoundedRect(bar, 7f * s, new Vector4(0.12f, 0.16f, 0.24f, 0.95f));
            float fw = Math.Max(bar.H, bar.W * _shown);
            var fill = new RectF(bar.X, bar.Y, fw, bar.H);
            ui.FillRoundedRect(fill, 7f * s, new Vector4(0.55f, 0.85f, 1f, 1f), new Vector4(0.18f, 0.5f, 0.95f, 1f));
            ui.FillSheen(fill, 7f * s, (t * 0.6f) % 1f, new Vector4(1, 1, 1, 0.35f));
            ui.FillRoundedRect(new RectF(fill.X + 3f * s, fill.Y + 2f * s, Math.Max(0, fill.W - 6f * s), fill.H * 0.35f), 3f * s, new Vector4(1, 1, 1, 0.25f));
            string pct = ((int)Math.Round(_shown * 100f)).ToString() + "%";
            ui.DrawTextShadow(pct, new Vector2(bar.Right, bar.Y - 30f * s), 20f * s, new Vector4(1, 1, 1, 1), TextAlign.Right, true, 1.5f * s);
            ui.DrawTextShadow(string.IsNullOrEmpty(status) ? Localization.T("loading.title") : status, new Vector2(bar.X + 36f * s, bar.Y - 28f * s), 16f * s,
                new Vector4(0.9f, 0.95f, 1f, 0.95f), TextAlign.Left, false, 1.2f * s);

            // spinner (8 dots orbiting)
            Vector2 sc = new Vector2(bar.X + 14f * s, bar.Y - 19f * s);
            for (int i = 0; i < 8; i++)
            {
                float a = t * 5f - i * 0.55f;
                float al = 1f - i / 8f;
                ui.FillCircle(sc + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * 8f * s, (2.6f - i * 0.18f) * s, new Vector4(1f, 0.85f, 0.4f, al));
            }

            // tip
            int tip = ((int)(t / 7f)) % TipCount;
            float tipFade = Math.Min(1f, Math.Min((t % 7f) * 2f, (7f - t % 7f) * 2f));
            string tipText = Localization.T("tip.label") + "  " + Localization.T("tip." + (tip + 1));
            ui.DrawTextShadow(tipText, new Vector2(W * 0.5f, H - 48f * s), 16f * s, new Vector4(1f, 0.95f, 0.8f, 0.85f * tipFade), TextAlign.Center, false, 1.2f * s);
        }
    }
}
