using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.UI;
using BirdGame.Common;

namespace BirdGame.UI
{
    /// <summary>Shared drawing helpers for the game's menus/HUD (on top of the Graphics agent's UIRenderer + Gui).</summary>
    public static class UiKit
    {
        public static RectF R(float x, float y, float w, float h, float s) { return new RectF(x * s, y * s, w * s, h * s); }

        /// <summary>Big screen title with a glossy blue banner.</summary>
        public static void Title(UIRenderer ui, string text, float width, float s)
        {
            var bar = new RectF(0, 0, width, 64 * s);
            ui.FillRectGradient(bar, new Vector4(0.12f, 0.36f, 0.72f, 0.92f), new Vector4(0.04f, 0.16f, 0.38f, 0.92f));
            ui.FillRect(new RectF(0, bar.Bottom - 2 * s, width, 2 * s), new Vector4(0.45f, 0.75f, 1f, 0.9f));
            ui.DrawTextShadow(text, new Vector2(width / 2f, 12 * s), 34 * s, Vector4.One, TextAlign.Center, true, 2.5f * s);
        }

        public static void Footer(UIRenderer ui, float width, float height, float s)
        {
            ui.DrawTextShadow(GameInfo.ReleaseTitle + "  " + GameInfo.VersionLabel, new Vector2(width - 12 * s, height - 24 * s), 14 * s, new Vector4(1, 1, 1, 0.75f), TextAlign.Right, false, 1f);
        }

        /// <summary>Darkens the whole screen (behind modal dialogs).</summary>
        public static void Dim(UIRenderer ui, float w, float h, float a = 0.55f) { ui.FillRect(new RectF(0, 0, w, h), new Vector4(0, 0, 0, a)); }

        /// <summary>Draws wrapped text and returns its height.</summary>
        public static float Paragraph(UIRenderer ui, string text, Vector2 pos, float size, float maxW, Vector4 color, bool bold = false)
        {
            string wrapped = ui.Wrap(text ?? "", size, maxW, bold);
            ui.DrawTextShadow(wrapped, pos, size, color, TextAlign.Left, bold, Math.Max(1f, size / 14f));
            return ui.MeasureText(wrapped, size, bold).Y;
        }

        /// <summary>Simple horizontal stat meter with label (bird selection).</summary>
        public static void StatMeter(UIRenderer ui, RectF r, string label, float value, Vector4 color, float s)
        {
            ui.DrawTextShadow(label, new Vector2(r.X, r.Y), 15 * s, Gui.TextDim, TextAlign.Left, false, 1f);
            var track = new RectF(r.X + r.W * 0.38f, r.Y + 3 * s, r.W * 0.62f, r.H - 6 * s);
            ui.FillRoundedRect(track, track.H / 2, new Vector4(0.02f, 0.05f, 0.1f, 0.9f));
            int segs = 10;
            float gap = 2 * s, sw = (track.W - gap * (segs + 1)) / segs;
            int lit = (int)Math.Round(MathClamp01(value) * segs);
            for (int i = 0; i < segs; i++)
            {
                var seg = new RectF(track.X + gap + i * (sw + gap), track.Y + 2 * s, sw, track.H - 4 * s);
                ui.FillRoundedRect(seg, 2 * s, i < lit ? color : new Vector4(1, 1, 1, 0.08f), i < lit ? color * 0.7f + new Vector4(0, 0, 0, 0.3f) : new Vector4(1, 1, 1, 0.05f));
            }
        }

        static float MathClamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        /// <summary>Pill-shaped badge (FREE / OWNED / EQUIPPED).</summary>
        public static void Badge(UIRenderer ui, Vector2 center, string text, Vector4 color, float s, float size = 13)
        {
            var m = ui.MeasureText(text, size * s, true);
            var r = RectF.Centered(center, m.X + 16 * s, m.Y + 4 * s);
            ui.FillRoundedRect(r, r.H / 2, color, color * 0.75f + new Vector4(0, 0, 0, 0.25f));
            ui.StrokeRoundedRect(r, r.H / 2, new Vector4(1, 1, 1, 0.4f));
            ui.DrawText(text, new Vector2(center.X, r.Y + 2 * s), size * s, Vector4.One, TextAlign.Center, true);
        }
    }

    /// <summary>Queue of short messages that slide in and fade out (achievements, saves, hints).</summary>
    public sealed class ToastQueue
    {
        sealed class Toast { public string Text; public string Sub; public float Time; public float Duration; public Vector4 Color; }
        readonly List<Toast> _items = new List<Toast>();

        public void Add(string text, string sub = null, float duration = 4f, Vector4? color = null)
        {
            _items.Add(new Toast { Text = text, Sub = sub, Duration = duration, Color = color ?? new Vector4(1f, 0.85f, 0.3f, 1f) });
            if (_items.Count > 4) _items.RemoveAt(0);
        }

        public int Count { get { return _items.Count; } }

        public void Update(float dt)
        {
            for (int i = _items.Count - 1; i >= 0; i--) { _items[i].Time += dt; if (_items[i].Time > _items[i].Duration) _items.RemoveAt(i); }
        }

        public void Draw(UIRenderer ui, float centerX, float top, float s)
        {
            float y = top;
            foreach (var t in _items)
            {
                float a = Math.Min(1f, Math.Min(t.Time * 4f, (t.Duration - t.Time) * 2f));
                float slide = (1f - Math.Min(1f, t.Time * 5f)) * -20 * s;
                float w = Math.Max(ui.MeasureText(t.Text, 19 * s, true).X, t.Sub != null ? ui.MeasureText(t.Sub, 14 * s).X : 0) + 48 * s;
                float h = (t.Sub != null ? 58 : 38) * s;
                var r = new RectF(centerX - w / 2, y + slide, w, h);
                ui.FillRoundedRect(r, 9 * s, new Vector4(0.08f, 0.2f, 0.42f, 0.9f * a), new Vector4(0.03f, 0.09f, 0.2f, 0.9f * a));
                ui.StrokeRoundedRect(r, 9 * s, new Vector4(t.Color.X, t.Color.Y, t.Color.Z, 0.9f * a));
                ui.DrawTextShadow(t.Text, new Vector2(centerX, r.Y + 7 * s), 19 * s, new Vector4(t.Color.X, t.Color.Y, t.Color.Z, a), TextAlign.Center, true, 1.5f * s);
                if (t.Sub != null) ui.DrawTextShadow(t.Sub, new Vector2(centerX, r.Y + 33 * s), 14 * s, new Vector4(0.9f, 0.95f, 1f, a), TextAlign.Center, false, 1f);
                y += h + 8 * s;
            }
        }
    }
}
