using System.Numerics;

namespace BirdEngine.UI
{
    /// <summary>
    /// The look of every menu and the HUD: dark glass surfaces, hairlines instead of bevels, one accent colour (amber) that marks the
    /// main action, the selection and keyboard focus. Colours with a meaning (good, bad, rarity, teams) are used only for that meaning.
    /// Layouts are authored for 1280x720 and multiplied by UIRenderer.Scale; margins 40, gaps 8 / 16 / 24.
    /// </summary>
    public static class Theme
    {
        // ---- surfaces ----
        /// <summary>Screen backdrop where nothing 3D is shown.</summary>
        public static readonly Vector4 Ink = new Vector4(0.035f, 0.042f, 0.050f, 1f);
        /// <summary>Panel over the 3D picture.</summary>
        public static readonly Vector4 Glass = new Vector4(0.043f, 0.052f, 0.062f, 0.80f);
        /// <summary>Dialogs, tooltips: must be readable over anything.</summary>
        public static readonly Vector4 GlassStrong = new Vector4(0.055f, 0.065f, 0.077f, 0.97f);
        /// <summary>Things on a panel: cards, rows, secondary buttons.</summary>
        public static readonly Vector4 Raise = new Vector4(1f, 1f, 1f, 0.065f);
        public static readonly Vector4 RaiseHover = new Vector4(1f, 1f, 1f, 0.13f);
        public static readonly Vector4 Line = new Vector4(1f, 1f, 1f, 0.12f);
        /// <summary>Text fields, tracks of bars and sliders.</summary>
        public static readonly Vector4 Well = new Vector4(0f, 0f, 0f, 0.38f);

        // ---- text ----
        public static readonly Vector4 Text = new Vector4(0.955f, 0.960f, 0.965f, 1f);
        public static readonly Vector4 Dim = new Vector4(0.690f, 0.725f, 0.755f, 1f);
        public static readonly Vector4 Faint = new Vector4(0.500f, 0.535f, 0.565f, 1f);

        // ---- accent and meanings ----
        public static readonly Vector4 Accent = new Vector4(0.970f, 0.715f, 0.300f, 1f);
        public static readonly Vector4 AccentHover = new Vector4(1f, 0.790f, 0.420f, 1f);
        /// <summary>Text on the accent colour.</summary>
        public static readonly Vector4 AccentInk = new Vector4(0.120f, 0.085f, 0.030f, 1f);
        public static readonly Vector4 Good = new Vector4(0.430f, 0.800f, 0.520f, 1f);
        public static readonly Vector4 Bad = new Vector4(0.930f, 0.410f, 0.360f, 1f);
        /// <summary>Diamonds and prices.</summary>
        public static readonly Vector4 Diamond = new Vector4(0.560f, 0.850f, 0.960f, 1f);

        /// <summary>Rarity of drops and items: common, uncommon, rare, epic, legendary.</summary>
        public static readonly Vector4[] Rarity =
        {
            new Vector4(0.62f, 0.67f, 0.72f, 1f), new Vector4(0.40f, 0.76f, 0.50f, 1f), new Vector4(0.36f, 0.62f, 0.95f, 1f),
            new Vector4(0.70f, 0.46f, 0.94f, 1f), new Vector4(0.98f, 0.70f, 0.24f, 1f),
        };

        // ---- type scale (before Scale) ----
        public const float Caption = 12f, Body = 14f, Label = 16f, Heading = 20f, Title = 30f, Display = 44f;
        public const float Radius = 8f;

        public static Vector4 Alpha(Vector4 c, float a) { return new Vector4(c.X, c.Y, c.Z, c.W * a); }

        /// <summary>A glass surface with a hairline.</summary>
        public static void Surface(UIRenderer ui, RectF r, float alpha = 1f, float radius = 12f, bool strong = false)
        {
            float rad = radius * ui.Scale;
            ui.FillRoundedRect(r, rad, Alpha(strong ? GlassStrong : Glass, alpha));
            ui.StrokeRoundedRect(r, rad, Alpha(Line, alpha));
        }

        /// <summary>A card on a surface or over the picture. sel and hover are 0..1 animation values.</summary>
        public static void Card(UIRenderer ui, RectF r, float hover, float sel, float alpha = 1f, float radius = Radius)
        {
            float s = ui.Scale, rad = radius * s;
            ui.FillRoundedRect(r, rad, Alpha(Vector4.Lerp(Raise, RaiseHover, hover), alpha));
            if (sel > 0.01f)
            {
                ui.FillRoundedRect(r, rad, new Vector4(Accent.X, Accent.Y, Accent.Z, 0.10f * sel * alpha));
                Frame(ui, r, rad, 2f * s, Alpha(Accent, sel * alpha));
            }
            else ui.StrokeRoundedRect(r, rad, Alpha(Line, alpha * (0.7f + 0.8f * hover)));
        }

        /// <summary>Outline of the given thickness, drawn inwards.</summary>
        public static void Frame(UIRenderer ui, RectF r, float radius, float thickness, Vector4 color)
        {
            for (float t = 0f; t < thickness; t += 1f) ui.StrokeRoundedRect(r.Inflate(-t), radius - t, color);
        }

        /// <summary>Darkening from the left edge (menu columns over a bright picture).</summary>
        public static void ScrimLeft(UIRenderer ui, float width, float height, float alpha)
        {
            const int n = 8;
            for (int i = 0; i < n; i++)
            {
                float x0 = (float)System.Math.Round(width * i / n), x1 = (float)System.Math.Round(width * (i + 1) / n); // whole pixels: no seams
                ui.FillRectGradientH(new RectF(x0, 0, x1 - x0, height), Shade(alpha, 1f - i / (float)n), Shade(alpha, 1f - (i + 1f) / n));
            }
        }

        static Vector4 Shade(float alpha, float k) { return new Vector4(0.02f, 0.025f, 0.03f, alpha * k * k * (3f - 2f * k)); }

        /// <summary>Soft darkening behind text that stands directly on the 3D picture.</summary>
        public static void Scrim(UIRenderer ui, RectF r, float top, float bottom) { ui.FillRectGradient(r, new Vector4(0.02f, 0.025f, 0.03f, top), new Vector4(0.02f, 0.025f, 0.03f, bottom)); }
    }
}
