using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Audio;
using BirdEngine.Input;
using BirdEngine.MathUtil;

namespace BirdEngine.UI
{
    public enum ButtonStyle { Blue, Grey, Green, Red, Tab }

    /// <summary>
    /// Immediate-mode widgets with the BIRD GAME look (blue, glossy, 2014-era PC game buttons).
    /// Call Begin() each frame before widgets and End() after. Widgets return their new value / whether clicked.
    /// Hover/press animation state is keyed by the widget's label + position, so keep labels stable.
    /// </summary>
    public sealed class Gui
    {
        readonly UIRenderer _ui;
        readonly InputManager _input;
        readonly AudioEngine _audio;
        readonly Dictionary<string, float> _hover = new Dictionary<string, float>();
        readonly Dictionary<string, float> _press = new Dictionary<string, float>();
        string _activeId;
        string _lastHovered;
        string _hoveredThisFrame;
        float _dt;
        public string FocusedTextField;

        public UIRenderer UI { get { return _ui; } }
        public InputManager Input { get { return _input; } }
        public float Scale { get { return _ui.Scale; } }
        /// <summary>True if the mouse is over any widget this frame (use to block world clicks).</summary>
        public bool MouseOverWidget { get; private set; }
        /// <summary>Set false to ignore mouse input (e.g. while a modal dialog is open over these widgets).</summary>
        public bool Interactive = true;

        // 2014-style palette
        public static readonly Vector4 BlueTop = MathX.ColorFromHex(0x5BB4F5);
        public static readonly Vector4 BlueBottom = MathX.ColorFromHex(0x1D63B8);
        public static readonly Vector4 BlueBorder = MathX.ColorFromHex(0x0B3970);
        public static readonly Vector4 BlueHoverTop = MathX.ColorFromHex(0x7DCBFF);
        public static readonly Vector4 BlueHoverBottom = MathX.ColorFromHex(0x2A7CD8);
        public static readonly Vector4 PanelTop = new Vector4(0.06f, 0.12f, 0.22f, 0.88f);
        public static readonly Vector4 PanelBottom = new Vector4(0.03f, 0.07f, 0.14f, 0.92f);
        public static readonly Vector4 PanelBorder = new Vector4(0.35f, 0.62f, 0.95f, 0.85f);
        public static readonly Vector4 TextColor = new Vector4(1, 1, 1, 1);
        public static readonly Vector4 TextDim = new Vector4(0.75f, 0.83f, 0.93f, 1);
        public static readonly Vector4 Accent = MathX.ColorFromHex(0xFFD34D);

        public Gui(UIRenderer ui, InputManager input, AudioEngine audio) { _ui = ui; _input = input; _audio = audio; }

        public void Begin(float dt)
        {
            _dt = dt;
            MouseOverWidget = false;
            _hoveredThisFrame = null;
            if (!_input.MouseDown(0)) _activeId = null;
        }

        public void End()
        {
            if (_hoveredThisFrame != null && _hoveredThisFrame != _lastHovered) Play("ui/hover");
            _lastHovered = _hoveredThisFrame;
        }

        void Play(string id) { if (_audio != null) _audio.PlayUI(id); }

        bool Hit(RectF r) { return Interactive && r.Contains(_input.MousePosition); }

        float Anim(Dictionary<string, float> d, string id, bool on, float speed)
        {
            float v; d.TryGetValue(id, out v);
            v = MathX.Damp(v, on ? 1f : 0f, speed, _dt);
            d[id] = v;
            return v;
        }

        // ---------------- Panels / labels ----------------
        public void Panel(RectF r, string title = null)
        {
            float s = Scale;
            _ui.FillRoundedRect(r.Offset(0, 4 * s), 10 * s, new Vector4(0, 0, 0, 0.35f));
            _ui.FillRoundedRect(r, 10 * s, PanelTop, PanelBottom);
            _ui.StrokeRoundedRect(r, 10 * s, PanelBorder);
            if (!string.IsNullOrEmpty(title))
            {
                var bar = new RectF(r.X, r.Y, r.W, 44 * s);
                _ui.FillRoundedRect(bar, 10 * s, new Vector4(0.25f, 0.55f, 0.92f, 0.95f), new Vector4(0.1f, 0.3f, 0.65f, 0.95f));
                _ui.FillRect(new RectF(r.X + 2, bar.Bottom - 10 * s, r.W - 4, 10 * s), new Vector4(0.1f, 0.3f, 0.65f, 0.95f));
                _ui.DrawTextShadow(title, new Vector2(r.Center.X, r.Y + 10 * s), 22 * s, TextColor, TextAlign.Center, true);
            }
        }

        public void Label(Vector2 pos, string text, float size, Vector4 color, TextAlign align = TextAlign.Left, bool bold = false)
        {
            _ui.DrawTextShadow(text, pos, size * Scale, color, align, bold, 1.5f * Scale);
        }

        // ---------------- Button ----------------
        /// <summary>Blue 2014-style glossy button. Returns true on click (mouse released over the button).</summary>
        public bool Button(RectF r, string label, ButtonStyle style = ButtonStyle.Blue, bool enabled = true, float fontSize = 0)
        {
            string id = "btn:" + label + "@" + (int)r.X + "," + (int)r.Y;
            bool hover = enabled && Hit(r);
            if (hover) { MouseOverWidget = true; _hoveredThisFrame = id; }
            if (hover && _input.MousePressed(0)) _activeId = id;
            bool pressed = _activeId == id && _input.MouseDown(0) && hover;
            bool clicked = hover && _activeId == id && _input.MouseReleased(0);
            float h = Anim(_hover, id, hover, 14f);
            float p = Anim(_press, id, pressed, 30f);
            DrawButtonVisual(r, label, style, enabled, h, p, fontSize);
            if (clicked) { Play("ui/click"); _activeId = null; }
            return clicked;
        }

        public void DrawButtonVisual(RectF r, string label, ButtonStyle style, bool enabled, float hover, float press, float fontSize = 0)
        {
            float s = Scale;
            float radius = 7f * s;
            Vector4 top, bottom, border;
            switch (style)
            {
                case ButtonStyle.Grey: top = MathX.ColorFromHex(0x8A96A6); bottom = MathX.ColorFromHex(0x4A5566); border = MathX.ColorFromHex(0x262D38); break;
                case ButtonStyle.Green: top = MathX.ColorFromHex(0x6EDB6A); bottom = MathX.ColorFromHex(0x23902A); border = MathX.ColorFromHex(0x0E4A14); break;
                case ButtonStyle.Red: top = MathX.ColorFromHex(0xF07A6A); bottom = MathX.ColorFromHex(0xB02A22); border = MathX.ColorFromHex(0x5A100C); break;
                case ButtonStyle.Tab: top = MathX.ColorFromHex(0x3F7FC8); bottom = MathX.ColorFromHex(0x1B4C8C); border = MathX.ColorFromHex(0x0B2E5A); break;
                default: top = BlueTop; bottom = BlueBottom; border = BlueBorder; break;
            }
            if (style == ButtonStyle.Blue)
            {
                top = Vector4.Lerp(top, BlueHoverTop, hover);
                bottom = Vector4.Lerp(bottom, BlueHoverBottom, hover);
            }
            else
            {
                top = Vector4.Lerp(top, top * 1.18f, hover); bottom = Vector4.Lerp(bottom, bottom * 1.18f, hover);
                top.W = bottom.W = 1f;
            }
            if (!enabled) { top = Desaturate(top) * 0.7f; bottom = Desaturate(bottom) * 0.7f; top.W = bottom.W = 0.85f; }
            float yOff = press * 2f * s;
            var rr = r.Offset(0, yOff);
            // drop shadow
            _ui.FillRoundedRect(r.Offset(0, 4 * s), radius, new Vector4(0, 0, 0, 0.35f * (1 - press)));
            // outer glow when hovered
            if (hover > 0.01f) _ui.FillRoundedRect(rr.Inflate(4 * s * hover), radius + 4 * s, new Vector4(0.45f, 0.8f, 1f, 0.25f * hover));
            _ui.FillRoundedRect(rr, radius, border);
            var inner = rr.Inflate(-2f * s);
            _ui.FillRoundedRect(inner, radius - 1.5f * s, Vector4.Lerp(top, bottom, press * 0.5f), Vector4.Lerp(bottom, top * 0.9f, press * 0.3f));
            // glossy top half
            var gloss = new RectF(inner.X + 2 * s, inner.Y + 1.5f * s, inner.W - 4 * s, inner.H * 0.46f);
            _ui.FillRoundedRect(gloss, radius - 2 * s, new Vector4(1, 1, 1, 0.38f - press * 0.2f), new Vector4(1, 1, 1, 0.06f));
            // inner highlight border
            _ui.StrokeRoundedRect(inner, radius - 1.5f * s, new Vector4(1, 1, 1, 0.28f + hover * 0.2f));
            float fs = fontSize > 0 ? fontSize * s : Math.Min(inner.H * 0.48f, 26 * s);
            float lh = _ui.LineHeight(fs, true);
            var textPos = new Vector2(rr.Center.X, rr.Center.Y - lh * 0.5f);
            _ui.DrawText(label, textPos + new Vector2(0, 2f * s), fs, new Vector4(0, 0.08f, 0.2f, 0.6f), TextAlign.Center, true);
            _ui.DrawText(label, textPos, fs, enabled ? TextColor : new Vector4(0.85f, 0.85f, 0.85f, 0.8f), TextAlign.Center, true);
        }

        static Vector4 Desaturate(Vector4 c) { float g = c.X * 0.3f + c.Y * 0.59f + c.Z * 0.11f; return new Vector4(g, g, g, c.W); }

        // ---------------- Slider ----------------
        public float Slider(RectF r, string label, float value, float min, float max, string valueText = null)
        {
            float s = Scale;
            string id = "sld:" + label + "@" + (int)r.X + "," + (int)r.Y;
            float labelW = r.W * 0.45f;
            _ui.DrawTextShadow(label, new Vector2(r.X, r.Y + (r.H - _ui.LineHeight(18 * s)) * 0.5f), 18 * s, TextColor, TextAlign.Left, false, 1.5f * s);
            var track = new RectF(r.X + labelW, r.Center.Y - 4 * s, r.W - labelW - 70 * s, 8 * s);
            var hit = new RectF(track.X - 8 * s, r.Y, track.W + 16 * s, r.H);
            bool hover = Hit(hit);
            if (hover) { MouseOverWidget = true; _hoveredThisFrame = id; }
            if (hover && _input.MousePressed(0)) _activeId = id;
            if (_activeId == id && _input.MouseDown(0))
            {
                float t = MathX.Clamp01((_input.MousePosition.X - track.X) / track.W);
                value = min + (max - min) * t;
            }
            float tt = MathX.Clamp01((value - min) / (max - min));
            _ui.FillRoundedRect(track, 4 * s, new Vector4(0.02f, 0.05f, 0.1f, 0.9f));
            _ui.FillRoundedRect(new RectF(track.X, track.Y, Math.Max(track.H, track.W * tt), track.H), 4 * s, BlueTop, BlueBottom);
            _ui.StrokeRoundedRect(track, 4 * s, new Vector4(0.4f, 0.65f, 1f, 0.6f));
            var knob = RectF.Centered(new Vector2(track.X + track.W * tt, track.Center.Y), 18 * s, 22 * s);
            float h = Anim(_hover, id, hover || _activeId == id, 14f);
            _ui.FillRoundedRect(knob.Offset(0, 2 * s), 5 * s, new Vector4(0, 0, 0, 0.4f));
            _ui.FillRoundedRect(knob, 5 * s, Vector4.Lerp(new Vector4(0.92f, 0.96f, 1f, 1f), new Vector4(1, 1, 1, 1), h), new Vector4(0.62f, 0.75f, 0.9f, 1f));
            _ui.StrokeRoundedRect(knob, 5 * s, BlueBorder);
            string vt = valueText ?? ((int)Math.Round(tt * 100)).ToString() + "%";
            _ui.DrawText(vt, new Vector2(r.Right, r.Y + (r.H - _ui.LineHeight(17 * s)) * 0.5f), 17 * s, TextDim, TextAlign.Right);
            return value;
        }

        // ---------------- Toggle ----------------
        public bool Toggle(RectF r, string label, bool value)
        {
            float s = Scale;
            string id = "tgl:" + label + "@" + (int)r.X + "," + (int)r.Y;
            bool hover = Hit(r);
            if (hover) { MouseOverWidget = true; _hoveredThisFrame = id; }
            if (hover && _input.MousePressed(0)) _activeId = id;
            if (hover && _activeId == id && _input.MouseReleased(0)) { value = !value; Play("ui/click"); _activeId = null; }
            _ui.DrawTextShadow(label, new Vector2(r.X, r.Y + (r.H - _ui.LineHeight(18 * s)) * 0.5f), 18 * s, TextColor, TextAlign.Left, false, 1.5f * s);
            var sw = new RectF(r.Right - 64 * s, r.Center.Y - 13 * s, 64 * s, 26 * s);
            float h = Anim(_hover, id, value, 16f);
            _ui.FillRoundedRect(sw, 13 * s, Vector4.Lerp(new Vector4(0.15f, 0.18f, 0.24f, 1), BlueTop, h), Vector4.Lerp(new Vector4(0.08f, 0.1f, 0.14f, 1), BlueBottom, h));
            _ui.StrokeRoundedRect(sw, 13 * s, BlueBorder);
            var knob = RectF.Centered(new Vector2(sw.X + 13 * s + (sw.W - 26 * s) * h, sw.Center.Y), 22 * s, 22 * s);
            _ui.FillRoundedRect(knob, 11 * s, new Vector4(1, 1, 1, 1), new Vector4(0.75f, 0.82f, 0.92f, 1));
            return value;
        }

        // ---------------- Selector (< value >) ----------------
        public int Selector(RectF r, string label, int index, string[] options)
        {
            float s = Scale;
            _ui.DrawTextShadow(label, new Vector2(r.X, r.Y + (r.H - _ui.LineHeight(18 * s)) * 0.5f), 18 * s, TextColor, TextAlign.Left, false, 1.5f * s);
            float w = r.W * 0.5f;
            var box = new RectF(r.Right - w, r.Y + 2 * s, w, r.H - 4 * s);
            var left = new RectF(box.X, box.Y, box.H, box.H);
            var right = new RectF(box.Right - box.H, box.Y, box.H, box.H);
            if (Button(left, "<", ButtonStyle.Blue, true, 18)) index = (index - 1 + options.Length) % options.Length;
            if (Button(right, ">", ButtonStyle.Blue, true, 18)) index = (index + 1) % options.Length;
            var mid = new RectF(left.Right + 4 * s, box.Y, box.W - box.H * 2 - 8 * s, box.H);
            _ui.FillRoundedRect(mid, 5 * s, new Vector4(0.02f, 0.06f, 0.12f, 0.85f));
            _ui.StrokeRoundedRect(mid, 5 * s, new Vector4(0.35f, 0.6f, 0.95f, 0.6f));
            if (options.Length > 0)
                _ui.DrawText(options[MathX.Clamp(index, 0, options.Length - 1)], new Vector2(mid.Center.X, mid.Center.Y - _ui.LineHeight(17 * s) * 0.5f), 17 * s, TextColor, TextAlign.Center, true);
            return index;
        }

        // ---------------- Text field ----------------
        /// <summary>Single-line text field. Feed typed characters via OnChar. Returns true when Enter is pressed.</summary>
        public bool TextField(RectF r, string id, ref string text, string placeholder = null)
        {
            float s = Scale;
            bool hover = Hit(r);
            if (hover && _input.MousePressed(0)) FocusedTextField = id;
            bool focused = FocusedTextField == id;
            _ui.FillRoundedRect(r, 6 * s, new Vector4(0.01f, 0.03f, 0.07f, 0.92f));
            _ui.StrokeRoundedRect(r, 6 * s, focused ? new Vector4(0.5f, 0.8f, 1f, 1f) : new Vector4(0.3f, 0.5f, 0.8f, 0.7f));
            float fs = Math.Min(r.H * 0.5f, 20 * s);
            var pos = new Vector2(r.X + 10 * s, r.Center.Y - _ui.LineHeight(fs) * 0.5f);
            _ui.PushClip(r.Inflate(-4 * s));
            if (string.IsNullOrEmpty(text) && placeholder != null) _ui.DrawText(placeholder, pos, fs, new Vector4(1, 1, 1, 0.35f));
            else
            {
                float tw = _ui.MeasureText(text, fs).X;
                float shift = Math.Max(0, tw - (r.W - 26 * s));
                _ui.DrawText(text, pos - new Vector2(shift, 0), fs, TextColor);
                if (focused && ((int)(Environment.TickCount / 500) % 2 == 0))
                    _ui.FillRect(new RectF(pos.X + tw - shift + 2, pos.Y + 2 * s, 2 * s, fs * 1.1f), TextColor);
            }
            if (string.IsNullOrEmpty(text) && focused && ((int)(Environment.TickCount / 500) % 2 == 0))
                _ui.FillRect(new RectF(pos.X, pos.Y + 2 * s, 2 * s, fs * 1.1f), TextColor);
            _ui.PopClip();
            if (focused && _input.WasPressed(Silk.NET.Input.Key.Backspace) && !string.IsNullOrEmpty(text)) text = text.Substring(0, text.Length - 1);
            return focused && (_input.WasPressed(Silk.NET.Input.Key.Enter) || _input.WasPressed(Silk.NET.Input.Key.KeypadEnter));
        }

        /// <summary>Route Scene.OnTextInput here while a text field is focused.</summary>
        public static string AppendChar(string text, char c, int maxLength = 120)
        {
            if (char.IsControl(c)) return text;
            if (text == null) text = "";
            return text.Length < maxLength ? text + c : text;
        }

        // ---------------- Bars ----------------
        /// <summary>Survival-style stat bar.</summary>
        public void Bar(RectF r, float fraction, Vector4 color, string label = null, string valueText = null)
        {
            float s = Scale;
            fraction = MathX.Clamp01(fraction);
            _ui.FillRoundedRect(r.Offset(0, 2 * s), r.H * 0.5f, new Vector4(0, 0, 0, 0.35f));
            _ui.FillRoundedRect(r, r.H * 0.5f, new Vector4(0.03f, 0.05f, 0.08f, 0.8f));
            if (fraction > 0.001f)
            {
                var f = new RectF(r.X + 2, r.Y + 2, Math.Max(r.H - 4, (r.W - 4) * fraction), r.H - 4);
                _ui.FillRoundedRect(f, (r.H - 4) * 0.5f, Vector4.Min(color * 1.25f, Vector4.One), color * 0.8f);
                _ui.FillRoundedRect(new RectF(f.X + 2, f.Y + 1, f.W - 4, f.H * 0.45f), f.H * 0.25f, new Vector4(1, 1, 1, 0.3f), new Vector4(1, 1, 1, 0.05f));
            }
            _ui.StrokeRoundedRect(r, r.H * 0.5f, new Vector4(1, 1, 1, 0.25f));
            if (label != null) _ui.DrawTextShadow(label, new Vector2(r.X + 8 * s, r.Center.Y - _ui.LineHeight(13 * s) * 0.5f), 13 * s, TextColor, TextAlign.Left, true, 1f);
            if (valueText != null) _ui.DrawTextShadow(valueText, new Vector2(r.Right - 8 * s, r.Center.Y - _ui.LineHeight(13 * s) * 0.5f), 13 * s, TextColor, TextAlign.Right, false, 1f);
        }
    }
}
