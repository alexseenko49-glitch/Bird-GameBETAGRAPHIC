using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.UI;
using BirdGame.Common;

namespace BirdGame.UI
{
    /// <summary>Shared drawing helpers for the game's menus/HUD (on top of the Graphics agent's UIRenderer + Gui).</summary>
    public static class UiKit
    {
        public static RectF R(float x, float y, float w, float h, float s) { return new RectF(x * s, y * s, w * s, h * s); }

        /// <summary>Screen title at the top left, on a soft darkening instead of a bar. Diamonds (>= 0) go to the top right.</summary>
        public static void Title(UIRenderer ui, string text, float width, float s, int diamonds = -1)
        {
            Theme.Scrim(ui, new RectF(0, 0, width, 110 * s), 0.72f, 0f);
            ui.DrawText(text, new Vector2(40 * s, 22 * s), Theme.Title * s, Theme.Text, TextAlign.Left, true);
            if (diamonds >= 0) Balance(ui, width - 40 * s, 22 * s, s, diamonds);
        }

        /// <summary>Diamond balance, right-aligned at x.</summary>
        public static void Balance(UIRenderer ui, float right, float y, float s, int diamonds)
        {
            string t = diamonds.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');
            float w = ui.MeasureText(t, 18 * s, true).X;
            var r = new RectF(right - w - 52 * s, y, w + 52 * s, 38 * s);
            Theme.Surface(ui, r, 1f, 19f);
            ui.DrawDiamondIcon(new Vector2(r.X + 22 * s, r.Center.Y), 18 * s);
            ui.DrawText(t, new Vector2(r.X + 38 * s, r.Center.Y - ui.LineHeight(18 * s, true) / 2), 18 * s, Theme.Text, TextAlign.Left, true);
        }

        /// <summary>Price with a diamond icon, centred on c. Red when it cannot be afforded.</summary>
        public static void Price(UIRenderer ui, Vector2 c, float s, int price, bool afford, float size = 15f)
        {
            string t = price.ToString(System.Globalization.CultureInfo.InvariantCulture);
            float w = ui.MeasureText(t, size * s, true).X, ic = size * 1.05f * s, x = c.X - (w + ic + 5 * s) / 2;
            ui.DrawDiamondIcon(new Vector2(x + ic / 2, c.Y), ic);
            ui.DrawText(t, new Vector2(x + ic + 5 * s, c.Y - ui.LineHeight(size * s, true) / 2), size * s, afford ? Theme.Text : Theme.Bad, TextAlign.Left, true);
        }

        /// <summary>Text shortened to at most `lines` lines (ellipsis), drawn from the top; returns the height used.</summary>
        public static float Clamped(UIRenderer ui, string text, Vector2 pos, float size, float maxW, int lines, Vector4 color, TextAlign align = TextAlign.Left, bool bold = false)
        {
            var l = ui.Wrap(text ?? "", size, maxW, bold).Split('\n');
            string t;
            if (l.Length <= lines) t = string.Join("\n", l);
            else
            {
                string last = l[lines - 1];
                while (last.Length > 1 && ui.MeasureText(last + "…", size, bold).X > maxW) last = last.Substring(0, last.Length - 1);
                l[lines - 1] = last.TrimEnd(' ', ',', '.', ':') + "…";
                t = string.Join("\n", l, 0, lines);
            }
            ui.DrawText(t, pos, size, color, align, bold);
            return ui.MeasureText(t, size, bold).Y;
        }

        /// <summary>BACK at the bottom left, the same place on every screen.</summary>
        public static bool Back(Gui gui, float height, float s) { return gui.Button(new RectF(40 * s, height - 72 * s, 180 * s, 48 * s), Localization.T("menu.back"), ButtonStyle.Grey, true, 15); }

        /// <summary>Small quiet tag; returns its width.</summary>
        public static float Tag(UIRenderer ui, float x, float y, string text, float s, float alpha = 1f)
        {
            float w = ui.MeasureText(text, 12 * s).X + 16 * s;
            var r = new RectF(x, y, w, 22 * s);
            ui.FillRoundedRect(r, 6 * s, new Vector4(0, 0, 0, 0.45f * alpha));
            ui.FillRoundedRect(r, 6 * s, new Vector4(1, 1, 1, 0.13f * alpha));
            ui.DrawText(text, new Vector2(r.Center.X, r.Center.Y - ui.LineHeight(12 * s) / 2), 12 * s, Theme.Alpha(Theme.Text, 0.92f * alpha), TextAlign.Center);
            return w;
        }

        /// <summary>Tile background for a rendered icon: dark well with a glow of the rarity colour and a rarity line at the bottom.</summary>
        public static void IconTile(UIRenderer ui, RectF r, Texture2D icon, Vector4 rarity, float s, float alpha = 1f, float hover = 0f)
        {
            float rad = Theme.Radius * s;
            ui.FillRoundedRect(r, rad, new Vector4(0.150f, 0.166f, 0.184f, 0.96f * alpha), new Vector4(0.075f + rarity.X * 0.20f, 0.083f + rarity.Y * 0.20f, 0.092f + rarity.Z * 0.20f, 0.96f * alpha));
            float k = Math.Min(r.W, r.H) * (0.94f + 0.05f * hover);
            if (icon != null) ui.DrawTexture(icon, RectF.Centered(r.Center - new Vector2(0, 1 * s), k, k), new Vector4(1, 1, 1, alpha));
            else ui.FillCircle(r.Center, Math.Min(r.W, r.H) * 0.06f, new Vector4(1, 1, 1, 0.12f * alpha));
            ui.FillRoundedRect(new RectF(r.X + 10 * s, r.Bottom - 3 * s, r.W - 20 * s, 3 * s), 1.5f * s, Theme.Alpha(rarity, alpha));
        }

        public static void Footer(UIRenderer ui, float width, float height, float s)
        {
            ui.DrawTextShadow(GameInfo.ReleaseTitle + "  " + GameInfo.VersionLabel, new Vector2(width - 40 * s, height - 26 * s), 12 * s, Theme.Faint, TextAlign.Right, false, 1f);
        }

        /// <summary>Darkens the whole screen (behind modal dialogs).</summary>
        public static void Dim(UIRenderer ui, float w, float h, float a = 0.55f) { ui.FillRect(new RectF(0, 0, w, h), new Vector4(0, 0, 0, a)); }

        /// <summary>Draws wrapped text and returns its height.</summary>
        public static float Paragraph(UIRenderer ui, string text, Vector2 pos, float size, float maxW, Vector4 color, bool bold = false)
        {
            string wrapped = ui.Wrap(text ?? "", size, maxW, bold);
            ui.DrawText(wrapped, pos, size, color, TextAlign.Left, bold);
            return ui.MeasureText(wrapped, size, bold).Y;
        }

        /// <summary>Simple horizontal stat meter with label (bird selection).</summary>
        public static void StatMeter(UIRenderer ui, RectF r, string label, float value, Vector4 color, float s)
        {
            ui.DrawText(label, new Vector2(r.X, r.Center.Y - ui.LineHeight(13.5f * s) / 2), 13.5f * s, Theme.Dim);
            var track = new RectF(r.X + r.W * 0.38f, r.Y + 3 * s, r.W * 0.62f, r.H - 6 * s);
            ui.FillRoundedRect(new RectF(track.X, track.Center.Y - 3 * s, track.W, 6 * s), 3 * s, new Vector4(1, 1, 1, 0.11f));
            ui.FillRoundedRect(new RectF(track.X, track.Center.Y - 3 * s, Math.Max(6 * s, track.W * MathClamp01(value)), 6 * s), 3 * s, color);
        }

        static float MathClamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        /// <summary>Pill-shaped badge (FREE / OWNED / EQUIPPED).</summary>
        public static void Badge(UIRenderer ui, Vector2 center, string text, Vector4 color, float s, float size = 13)
        {
            var m = ui.MeasureText(text, size * s, true);
            var r = RectF.Centered(center, m.X + 14 * s, m.Y + 4 * s);
            ui.FillRoundedRect(r, Math.Min(6 * s, r.H / 2), new Vector4(color.X * 0.55f, color.Y * 0.55f, color.Z * 0.55f, color.W * 0.95f));
            ui.DrawText(text, new Vector2(center.X, r.Center.Y - m.Y / 2), size * s, new Vector4(1, 1, 1, color.W), TextAlign.Center, true);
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
                Theme.Surface(ui, r, a, 10f, true);
                ui.FillRoundedRect(new RectF(r.X, r.Y + 8 * s, 3 * s, r.H - 16 * s), 1.5f * s, Theme.Alpha(t.Color, a));
                ui.DrawTextShadow(t.Text, new Vector2(centerX, r.Y + 7 * s), 19 * s, new Vector4(t.Color.X, t.Color.Y, t.Color.Z, a), TextAlign.Center, true, 1.5f * s);
                if (t.Sub != null) ui.DrawTextShadow(t.Sub, new Vector2(centerX, r.Y + 33 * s), 14 * s, new Vector4(0.9f, 0.95f, 1f, a), TextAlign.Center, false, 1f);
                y += h + 8 * s;
            }
        }
    }
}
