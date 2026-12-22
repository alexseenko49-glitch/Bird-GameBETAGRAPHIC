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
            Theme.ScrimLeft(ui, W * 0.62f, H, 0.75f);
            Theme.Scrim(ui, new RectF(0, 0, W, H * 0.25f), 0.5f, 0f);
            Theme.Scrim(ui, new RectF(0, H * 0.4f, W, H * 0.6f), 0f, 0.94f);
            float x0 = 40f * s;
            ui.DrawText(GameInfo.Title, new Vector2(x0, 24f * s), 20f * s, Theme.Text, TextAlign.Left, true);

            // map name, tags, description (from the bottom up)
            var bar = new RectF(x0, H - 84f * s, W - x0 * 2f, 4f * s);
            float y = bar.Y - 56f * s;
            if (info != null)
            {
                string desc = ui.Wrap(Localization.T(info.DescKey), 16f * s, Math.Min(W * 0.55f, 700f * s));
                y -= ui.MeasureText(desc, 16f * s).Y;
                ui.DrawTextShadow(desc, new Vector2(x0, y), 16f * s, new Vector4(0.86f, 0.885f, 0.905f, 1f));
                y -= 36f * s;
                float tx = x0;
                if (info.TagKeys != null) foreach (var k in info.TagKeys) tx += UiKit.Tag(ui, tx, y, Localization.T(k), s) + 8f * s;
            }
            ui.DrawTextShadow(info != null ? Localization.T(info.NameKey) : (mapId ?? ""), new Vector2(x0, y - 58f * s), Theme.Display * s, Theme.Text, TextAlign.Left, true);

            // progress
            ui.FillRoundedRect(bar, 2f * s, new Vector4(1, 1, 1, 0.16f));
            ui.FillRoundedRect(new RectF(bar.X, bar.Y, Math.Max(bar.H, bar.W * _shown), bar.H), 2f * s, Theme.Accent);
            ui.DrawText(((int)Math.Round(_shown * 100f)).ToString() + " %", new Vector2(bar.Right, bar.Y - 26f * s), 14f * s, Theme.Text, TextAlign.Right, true);
            ui.DrawText(string.IsNullOrEmpty(status) ? Localization.T("loading.title") : status, new Vector2(bar.X, bar.Y - 26f * s), 14f * s, Theme.Dim);

            // tip
            int tip = ((int)(t / 7f)) % TipCount;
            float tipFade = Math.Min(1f, Math.Min((t % 7f) * 2f, (7f - t % 7f) * 2f));
            string tipText = Localization.T("tip.label") + "  " + Localization.T("tip." + (tip + 1));
            ui.DrawText(tipText, new Vector2(x0, H - 60f * s), 14f * s, Theme.Alpha(Theme.Dim, tipFade));
        }
    }
}
