using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Audio;
using BirdEngine.Input;
using BirdEngine.MathUtil;

namespace BirdEngine.UI
{
    public enum ButtonStyle { Blue, Grey, Green, Red, Tab, Gold }

    public enum DialogResult { None, Ok, Cancel }

    /// <summary>
    /// Immediate-mode widgets with the BIRD GAME look (blue, glossy, 2014-era PC game buttons).
    /// Call Begin() each frame before widgets and End() after (End draws tooltips). Widgets return their new value / whether clicked.
    /// Hover/press animation state is keyed by the widget's label + position, so keep labels stable.
    ///
    /// Widget reference (all rects in screen pixels; author layouts for 1280x720 and multiply by Scale):
    ///   bool  Button(RectF r, string label, ButtonStyle style = Blue, bool enabled = true, float fontSize = 0)
    ///   bool  Button(RectF r, string label, bool focused, ButtonStyle style = Blue, bool enabled = true, float fontSize = 0)  // keyboard focus highlight
    ///   float Slider(RectF r, string label, float value, float min, float max, string valueText = null)
    ///   bool  Toggle(RectF r, string label, bool value)
    ///   int   Selector(RectF r, string label, int index, string[] options)
    ///   bool  TextField(RectF r, string id, ref string text, string placeholder = null)   // returns true on Enter
    ///   void  Panel(RectF r, string title = null);  Label(...);  Bar(...)
    ///   int   Tabs(RectF r, int selected, string[] labels, float fontSize = 0)            // returns the selected tab index
    ///   float BeginScrollView(RectF view, string id, float contentHeight)                 // returns the Y where content starts
    ///   void  EndScrollView()                                                             // draws the scrollbar, pops clip
    ///   DialogResult Dialog(string title, string message, string okLabel, string cancelLabel = null)
    ///          // modal: call LAST each frame while open; blocks every other widget; Enter = OK, Escape = Cancel
    ///   void  Tooltip(string text)                                                        // for the widget drawn just before
    ///   bool  ModalOpen                                                                   // a Dialog was shown last frame
    ///
    /// Example scroll view:
    ///   float y = gui.BeginScrollView(area, "shop_items", rows * rowH);
    ///   for (...) { gui.Button(new RectF(area.X, y, area.W - 16 * s, rowH - 6 * s), name); y += rowH; }
    ///   gui.EndScrollView();
    /// </summary>
    public sealed class Gui
    {
        readonly UIRenderer _ui;
        readonly InputManager _input;
        readonly AudioEngine _audio;
        readonly Dictionary<string, float> _hover = new Dictionary<string, float>();
        readonly Dictionary<string, float> _press = new Dictionary<string, float>();
        readonly Dictionary<string, float> _sheen = new Dictionary<string, float>();
        string _activeId;
        string _lastHovered;
        string _hoveredThisFrame;
        float _dt;
        float _time;
        public string FocusedTextField;

        // modal handling
        bool _modalLastFrame, _modalThisFrame, _insideModal;
        float _modalAnim;

        // clipping for hit tests (scroll views)
        readonly Stack<RectF> _clip = new Stack<RectF>();

        sealed class ScrollState { public float Offset, Target, Content; public RectF View; public string Id; public float DragStartMouse, DragStartOffset; }
        readonly Dictionary<string, ScrollState> _scrolls = new Dictionary<string, ScrollState>();
        readonly Stack<ScrollState> _scrollStack = new Stack<ScrollState>();

        // tooltips
        string _lastWidgetId;
        bool _lastWidgetHover;
        string _tipId, _tipText;
        float _tipTime;
        bool _tipShownThisFrame;

        public UIRenderer UI { get { return _ui; } }
        public InputManager Input { get { return _input; } }
        public float Scale { get { return _ui.Scale; } }
        /// <summary>True if the mouse is over any widget this frame (use to block world clicks).</summary>
        public bool MouseOverWidget { get; private set; }
        /// <summary>Set false to ignore mouse input (e.g. while a modal dialog is open over these widgets).</summary>
        public bool Interactive = true;
        /// <summary>True while a Dialog() was shown in the previous frame (other widgets are blocked automatically).</summary>
        public bool ModalOpen { get { return _modalLastFrame; } }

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
            _time += dt;
            MouseOverWidget = false;
            _hoveredThisFrame = null;
            // Keep the pressed widget through the frame in which the button is released: widgets report a click as
            // "active && MouseReleased". Clearing it on release (MouseDown == false) made every click get lost.
            if (!_input.MouseDown(0) && !_input.MouseReleased(0)) _activeId = null;
            _modalLastFrame = _modalThisFrame;
            _modalThisFrame = false;
            if (!_modalLastFrame) _modalAnim = 0f;
            _clip.Clear();
            _scrollStack.Clear();
            _tipShownThisFrame = false;
            _lastWidgetId = null; _lastWidgetHover = false;
        }

        public void End()
        {
            if (_hoveredThisFrame != null && _hoveredThisFrame != _lastHovered) Play("ui/hover");
            _lastHovered = _hoveredThisFrame;
            if (_tipShownThisFrame && _tipText != null && _tipTime > 0.45f) DrawTooltip(_tipText);
            if (!_tipShownThisFrame) { _tipId = null; _tipTime = 0; }
        }

        void Play(string id) { if (_audio != null) _audio.PlayUI(id); }

        bool Blocked { get { return !Interactive || (_modalLastFrame && !_insideModal); } }

        bool Hit(RectF r)
        {
            if (Blocked) return false;
            var m = _input.MousePosition;
            if (_clip.Count > 0 && !_clip.Peek().Contains(m)) return false;
            return r.Contains(m);
        }

        float Anim(Dictionary<string, float> d, string id, bool on, float speed)
        {
            float v; d.TryGetValue(id, out v);
            v = MathX.Damp(v, on ? 1f : 0f, speed, _dt);
            d[id] = v;
            return v;
        }

        void Track(string id, bool hover) { _lastWidgetId = id; _lastWidgetHover = hover; }

        // ---------------- Panels / labels ----------------
        public void Panel(RectF r, string title = null)
        {
            float s = Scale;
            float rad = 10 * s;
            // soft layered shadow
            _ui.FillRoundedRect(r.Offset(0, 6 * s).Inflate(4 * s), rad + 4 * s, new Vector4(0, 0, 0, 0.12f));
            _ui.FillRoundedRect(r.Offset(0, 4 * s), rad, new Vector4(0, 0, 0, 0.3f));
            _ui.FillRoundedRect(r, rad, PanelTop, PanelBottom);
            // faint inner top highlight
            _ui.FillRect(new RectF(r.X + rad, r.Y + 1.5f * s, r.W - 2 * rad, 1f * s), new Vector4(1, 1, 1, 0.12f));
            _ui.StrokeRoundedRect(r, rad, PanelBorder);
            if (!string.IsNullOrEmpty(title))
            {
                var bar = new RectF(r.X, r.Y, r.W, 44 * s);
                _ui.FillRoundedRect(bar, rad, new Vector4(0.3f, 0.62f, 0.97f, 0.97f), new Vector4(0.1f, 0.32f, 0.68f, 0.97f));
                _ui.FillRect(new RectF(r.X + 1.5f * s, bar.Bottom - 10 * s, r.W - 3 * s, 10 * s), new Vector4(0.1f, 0.32f, 0.68f, 0.97f));
                _ui.FillRoundedRect(new RectF(bar.X + 3 * s, bar.Y + 2 * s, bar.W - 6 * s, bar.H * 0.45f), rad - 2 * s, new Vector4(1, 1, 1, 0.28f), new Vector4(1, 1, 1, 0.04f));
                _ui.FillRect(new RectF(r.X + 1.5f * s, bar.Bottom - 1 * s, r.W - 3 * s, 1.5f * s), new Vector4(0.02f, 0.1f, 0.25f, 0.9f));
                _ui.StrokeRoundedRect(r, rad, PanelBorder);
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
            return ButtonCore(r, label, false, style, enabled, fontSize);
        }

        /// <summary>Button with keyboard focus highlight (menus with Up/Down navigation). Activation by keyboard is up to the caller.</summary>
        public bool Button(RectF r, string label, bool focused, ButtonStyle style = ButtonStyle.Blue, bool enabled = true, float fontSize = 0)
        {
            return ButtonCore(r, label, focused, style, enabled, fontSize);
        }

        bool ButtonCore(RectF r, string label, bool focused, ButtonStyle style, bool enabled, float fontSize)
        {
            string id = "btn:" + label + "@" + (int)r.X + "," + (int)r.Y;
            bool hover = enabled && Hit(r);
            if (hover) { MouseOverWidget = true; _hoveredThisFrame = id; }
            if (hover && _input.MousePressed(0)) _activeId = id;
            bool pressed = _activeId == id && _input.MouseDown(0) && hover;
            bool clicked = hover && _activeId == id && _input.MouseReleased(0);
            float h = Anim(_hover, id, hover || (focused && enabled), 14f);
            float p = Anim(_press, id, pressed, 30f);
            // sheen sweep: restarts whenever the button becomes hovered/focused
            float sw; _sheen.TryGetValue(id, out sw);
            if (hover || focused) sw += _dt; else sw = 0f;
            _sheen[id] = sw;
            DrawButtonVisual(r, label, style, enabled, h, p, fontSize);
            if (sw > 0f && enabled)
            {
                float s = Scale;
                var rr = r.Offset(0, p * 2f * s).Inflate(-2f * s);
                float pos = -0.25f + (sw % 2.6f) / 0.7f * 1.5f;
                _ui.FillSheen(rr, 5.5f * s, pos, new Vector4(1, 1, 1, 0.22f));
            }
            if (focused && enabled)
            {
                float s = Scale;
                float pulse = 0.5f + 0.5f * (float)Math.Sin(_time * 4.0);
                _ui.StrokeRoundedRect(r.Inflate(3 * s), 9 * s, new Vector4(1f, 0.92f, 0.55f, 0.45f + 0.35f * pulse));
            }
            Track(id, hover);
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
                case ButtonStyle.Gold: top = MathX.ColorFromHex(0xFFD36A); bottom = MathX.ColorFromHex(0xC9821C); border = MathX.ColorFromHex(0x5E3A06); break;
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
            // soft drop shadow (two layers)
            _ui.FillRoundedRect(r.Offset(0, 5 * s).Inflate(2 * s), radius + 2 * s, new Vector4(0, 0, 0, 0.14f * (1 - press)));
            _ui.FillRoundedRect(r.Offset(0, 3 * s), radius, new Vector4(0, 0, 0, 0.32f * (1 - press * 0.7f)));
            // outer glow when hovered
            if (hover > 0.01f && enabled)
            {
                _ui.FillRoundedRect(rr.Inflate(6 * s * hover), radius + 6 * s, new Vector4(0.45f, 0.8f, 1f, 0.12f * hover));
                _ui.FillRoundedRect(rr.Inflate(3 * s * hover), radius + 3 * s, new Vector4(0.5f, 0.85f, 1f, 0.2f * hover));
            }
            _ui.FillRoundedRect(rr, radius, border);
            var inner = rr.Inflate(-2f * s);
            float ir = radius - 1.5f * s;
            Vector4 bTop = Vector4.Lerp(top, bottom, press * 0.5f), bBot = Vector4.Lerp(bottom, top * 0.9f, press * 0.3f);
            bTop.W = top.W; bBot.W = bottom.W;
            _ui.FillRoundedRect(inner, ir, bTop, bBot);
            // lower half: slightly deeper tone + soft bottom bounce light (gives a rounded, bevelled body)
            var low = new RectF(inner.X, inner.Y + inner.H * 0.5f, inner.W, inner.H * 0.5f);
            _ui.FillRoundedRect(low, ir, new Vector4(0, 0, 0, 0.0f), new Vector4(0, 0.02f, 0.08f, 0.16f));
            _ui.FillRect(new RectF(inner.X + ir, inner.Bottom - 3f * s, inner.W - 2 * ir, 1.5f * s), new Vector4(0.7f, 0.9f, 1f, 0.18f + hover * 0.1f));
            // glossy top half
            var gloss = new RectF(inner.X + 2 * s, inner.Y + 1.5f * s, inner.W - 4 * s, inner.H * 0.47f);
            _ui.FillRoundedRect(gloss, ir - 1 * s, new Vector4(1, 1, 1, 0.36f - press * 0.2f + hover * 0.05f), new Vector4(1, 1, 1, 0.05f));
            // crisp top highlight line (inner bevel)
            _ui.FillRect(new RectF(inner.X + ir * 0.8f, inner.Y + 1f * s, inner.W - ir * 1.6f, 1f * s), new Vector4(1, 1, 1, 0.6f - press * 0.3f));
            // inner highlight border
            _ui.StrokeRoundedRect(inner, ir, new Vector4(1, 1, 1, 0.2f + hover * 0.18f));
            float fs = fontSize > 0 ? fontSize * s : Math.Min(inner.H * 0.46f, 26 * s);
            float lh = _ui.LineHeight(fs, true);
            float track = fs > 20 * s ? 1.2f * s : 0f;
            var textPos = new Vector2(rr.Center.X, rr.Center.Y - lh * 0.5f);
            var shadowC = new Vector4(0, 0.06f, 0.18f, 0.65f);
            _ui.DrawTextEx(label, textPos + new Vector2(0, 1.8f * s), fs, shadowC, shadowC, TextAlign.Center, true, track);
            Vector4 tc = enabled ? TextColor : new Vector4(0.85f, 0.85f, 0.85f, 0.8f);
            _ui.DrawTextEx(label, textPos, fs, tc, enabled ? Vector4.Lerp(tc, new Vector4(0.86f, 0.94f, 1f, 1f), 1f - hover * 0.6f) : tc, TextAlign.Center, true, track);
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
            if (_activeId == id && _input.MouseDown(0) && !Blocked)
            {
                float t = MathX.Clamp01((_input.MousePosition.X - track.X) / track.W);
                value = min + (max - min) * t;
            }
            float tt = MathX.Clamp01((value - min) / (max - min));
            _ui.FillRoundedRect(track.Offset(0, 1 * s), 4 * s, new Vector4(1, 1, 1, 0.08f));
            _ui.FillRoundedRect(track, 4 * s, new Vector4(0.01f, 0.03f, 0.07f, 0.95f), new Vector4(0.04f, 0.08f, 0.15f, 0.95f));
            var fill = new RectF(track.X, track.Y, Math.Max(track.H, track.W * tt), track.H);
            _ui.FillRoundedRect(fill, 4 * s, BlueHoverTop, BlueBottom);
            _ui.FillRoundedRect(new RectF(fill.X + 1 * s, fill.Y + 1 * s, fill.W - 2 * s, fill.H * 0.45f), 3 * s, new Vector4(1, 1, 1, 0.35f), new Vector4(1, 1, 1, 0.05f));
            _ui.StrokeRoundedRect(track, 4 * s, new Vector4(0.4f, 0.65f, 1f, 0.55f));
            var knob = RectF.Centered(new Vector2(track.X + track.W * tt, track.Center.Y), 18 * s, 22 * s);
            float h = Anim(_hover, id, hover || _activeId == id, 14f);
            if (h > 0.01f) _ui.FillRoundedRect(knob.Inflate(4 * s * h), 8 * s, new Vector4(0.5f, 0.85f, 1f, 0.25f * h));
            _ui.FillRoundedRect(knob.Offset(0, 2 * s), 5 * s, new Vector4(0, 0, 0, 0.4f));
            _ui.FillRoundedRect(knob, 5 * s, Vector4.Lerp(new Vector4(0.92f, 0.96f, 1f, 1f), new Vector4(1, 1, 1, 1), h), new Vector4(0.62f, 0.75f, 0.9f, 1f));
            _ui.FillRect(new RectF(knob.X + 4 * s, knob.Y + 1.5f * s, knob.W - 8 * s, 1 * s), new Vector4(1, 1, 1, 0.9f));
            _ui.StrokeRoundedRect(knob, 5 * s, BlueBorder);
            string vt = valueText ?? ((int)Math.Round(tt * 100)).ToString() + "%";
            _ui.DrawTextShadow(vt, new Vector2(r.Right, r.Y + (r.H - _ui.LineHeight(17 * s)) * 0.5f), 17 * s, TextDim, TextAlign.Right, false, 1f * s);
            Track(id, hover);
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
            float hv = Anim(_press, id + "#h", hover, 14f);
            if (hv > 0.01f) _ui.FillRoundedRect(sw.Inflate(3 * s * hv), 16 * s, new Vector4(0.5f, 0.85f, 1f, 0.2f * hv));
            _ui.FillRoundedRect(sw, 13 * s, Vector4.Lerp(new Vector4(0.08f, 0.1f, 0.14f, 1), BlueTop, h), Vector4.Lerp(new Vector4(0.15f, 0.18f, 0.24f, 1), BlueBottom, h));
            _ui.FillRoundedRect(new RectF(sw.X + 4 * s, sw.Y + 2 * s, sw.W - 8 * s, sw.H * 0.42f), 9 * s, new Vector4(1, 1, 1, 0.22f * h + 0.04f), new Vector4(1, 1, 1, 0.02f));
            _ui.StrokeRoundedRect(sw, 13 * s, BlueBorder);
            var knob = RectF.Centered(new Vector2(sw.X + 13 * s + (sw.W - 26 * s) * h, sw.Center.Y), 22 * s, 22 * s);
            _ui.FillRoundedRect(knob.Offset(0, 1.5f * s), 11 * s, new Vector4(0, 0, 0, 0.35f));
            _ui.FillRoundedRect(knob, 11 * s, new Vector4(1, 1, 1, 1), new Vector4(0.75f, 0.82f, 0.92f, 1));
            Track(id, hover);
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
            if (options == null || options.Length == 0) return index;
            if (Button(left, "<", ButtonStyle.Blue, true, 18)) index = (index - 1 + options.Length) % options.Length;
            if (Button(right, ">", ButtonStyle.Blue, true, 18)) index = (index + 1) % options.Length;
            var mid = new RectF(left.Right + 4 * s, box.Y, box.W - box.H * 2 - 8 * s, box.H);
            _ui.FillRoundedRect(mid, 5 * s, new Vector4(0.01f, 0.04f, 0.09f, 0.9f), new Vector4(0.03f, 0.08f, 0.15f, 0.9f));
            _ui.StrokeRoundedRect(mid, 5 * s, new Vector4(0.35f, 0.6f, 0.95f, 0.6f));
            _ui.DrawText(options[MathX.Clamp(index, 0, options.Length - 1)], new Vector2(mid.Center.X, mid.Center.Y - _ui.LineHeight(17 * s) * 0.5f), 17 * s, TextColor, TextAlign.Center, true);
            return index;
        }

        // ---------------- Tabs ----------------
        /// <summary>Horizontal tab strip filling r. Returns the (possibly new) selected index. Draw the content panel right below r.</summary>
        public int Tabs(RectF r, int selected, string[] labels, float fontSize = 0)
        {
            if (labels == null || labels.Length == 0) return selected;
            float s = Scale;
            float gap = 4 * s;
            float w = (r.W - gap * (labels.Length - 1)) / labels.Length;
            // base line under the strip
            _ui.FillRect(new RectF(r.X, r.Bottom - 2 * s, r.W, 2 * s), new Vector4(0.35f, 0.62f, 0.95f, 0.85f));
            for (int i = 0; i < labels.Length; i++)
            {
                bool sel = i == selected;
                var tr = new RectF(r.X + i * (w + gap), r.Y + (sel ? 0 : 4 * s), w, r.H - (sel ? 0 : 4 * s));
                string id = "tab:" + labels[i] + "@" + (int)r.X + "," + (int)r.Y + "#" + i;
                bool hover = Hit(tr);
                if (hover) { MouseOverWidget = true; _hoveredThisFrame = id; }
                if (hover && _input.MousePressed(0)) _activeId = id;
                bool clicked = hover && _activeId == id && _input.MouseReleased(0);
                float h = Anim(_hover, id, hover, 14f);
                float rad = 7 * s;
                Vector4 top = sel ? BlueHoverTop : Vector4.Lerp(MathX.ColorFromHex(0x2F64A6), MathX.ColorFromHex(0x3F7FC8), h);
                Vector4 bot = sel ? BlueBottom : Vector4.Lerp(MathX.ColorFromHex(0x163B6B), MathX.ColorFromHex(0x1E4E8E), h);
                _ui.FillRoundedRect(tr, rad, BlueBorder);
                var inner = new RectF(tr.X + 2 * s, tr.Y + 2 * s, tr.W - 4 * s, tr.H - 2 * s);
                _ui.FillRoundedRect(inner, rad - 1.5f * s, top, bot);
                // square off the bottom corners so the tab merges into the strip
                _ui.FillRect(new RectF(inner.X, inner.Bottom - rad, inner.W, rad), bot);
                _ui.FillRoundedRect(new RectF(inner.X + 2 * s, inner.Y + 1 * s, inner.W - 4 * s, inner.H * 0.45f), rad - 2 * s, new Vector4(1, 1, 1, sel ? 0.34f : 0.16f + 0.1f * h), new Vector4(1, 1, 1, 0.03f));
                _ui.FillRect(new RectF(inner.X + rad, inner.Y + 1 * s, inner.W - 2 * rad, 1 * s), new Vector4(1, 1, 1, sel ? 0.6f : 0.3f));
                float fs = fontSize > 0 ? fontSize * s : Math.Min(tr.H * 0.42f, 19 * s);
                var tc = sel ? TextColor : Vector4.Lerp(TextDim, TextColor, h);
                _ui.DrawTextShadow(labels[i], new Vector2(tr.Center.X, tr.Center.Y - _ui.LineHeight(fs, true) * 0.5f + 1 * s), fs, tc, TextAlign.Center, true, 1.2f * s);
                Track(id, hover);
                if (clicked && !sel) { Play("ui/click"); selected = i; _activeId = null; }
            }
            return selected;
        }

        // ---------------- Scroll view ----------------
        /// <summary>
        /// Begins a vertically scrolling region (mouse wheel, scrollbar drag, smooth). Pushes a clip rect: widgets outside
        /// the view are neither drawn nor clickable. Returns the Y coordinate at which content starts (view.Y - scroll).
        /// contentHeight = total height of the content in pixels. Must be paired with EndScrollView().
        /// </summary>
        public float BeginScrollView(RectF view, string id, float contentHeight)
        {
            float s = Scale;
            ScrollState st;
            if (!_scrolls.TryGetValue(id, out st)) { st = new ScrollState { Id = id }; _scrolls[id] = st; }
            st.View = view; st.Content = contentHeight;
            float maxScroll = Math.Max(0f, contentHeight - view.H);
            bool hover = !Blocked && view.Contains(_input.MousePosition) && (_clip.Count == 0 || _clip.Peek().Contains(_input.MousePosition));
            if (hover && Math.Abs(_input.Scroll) > 0.001f) st.Target -= _input.Scroll * 70f * s;
            // scrollbar drag
            if (maxScroll > 0f)
            {
                RectF thumb = ThumbRect(st, s);
                RectF track = new RectF(view.Right - 10 * s, view.Y + 2 * s, 8 * s, view.H - 4 * s);
                string sid = "scroll:" + id;
                bool overBar = !Blocked && track.Inflate(4 * s).Contains(_input.MousePosition);
                if (overBar) MouseOverWidget = true;
                if (overBar && _input.MousePressed(0))
                {
                    _activeId = sid;
                    if (!thumb.Contains(_input.MousePosition))
                        st.Target = MathX.Clamp((_input.MousePosition.Y - track.Y - thumb.H * 0.5f) / Math.Max(1f, track.H - thumb.H) * maxScroll, 0, maxScroll);
                    st.DragStartMouse = _input.MousePosition.Y; st.DragStartOffset = st.Target;
                }
                if (_activeId == sid && _input.MouseDown(0))
                {
                    float k = maxScroll / Math.Max(1f, track.H - thumb.H);
                    st.Target = st.DragStartOffset + (_input.MousePosition.Y - st.DragStartMouse) * k;
                    st.Offset = MathX.Clamp(st.Target, 0, maxScroll);
                }
            }
            st.Target = MathX.Clamp(st.Target, 0f, maxScroll);
            st.Offset = MathX.Damp(st.Offset, st.Target, 16f, _dt);
            if (Math.Abs(st.Offset - st.Target) < 0.3f) st.Offset = st.Target;
            var clip = view;
            if (_clip.Count > 0)
            {
                var p = _clip.Peek();
                float x0 = Math.Max(p.X, clip.X), y0 = Math.Max(p.Y, clip.Y), x1 = Math.Min(p.Right, clip.Right), y1 = Math.Min(p.Bottom, clip.Bottom);
                clip = new RectF(x0, y0, Math.Max(0, x1 - x0), Math.Max(0, y1 - y0));
            }
            _clip.Push(clip);
            _scrollStack.Push(st);
            _ui.PushClip(view);
            return view.Y - (float)Math.Round(st.Offset);
        }

        RectF ThumbRect(ScrollState st, float s)
        {
            var view = st.View;
            float maxScroll = Math.Max(1f, st.Content - view.H);
            float trackH = view.H - 4 * s;
            float th = Math.Max(30 * s, trackH * view.H / Math.Max(view.H, st.Content));
            float ty = view.Y + 2 * s + (trackH - th) * MathX.Clamp01(st.Offset / maxScroll);
            return new RectF(view.Right - 10 * s, ty, 8 * s, th);
        }

        public void EndScrollView()
        {
            if (_scrollStack.Count == 0) return;
            var st = _scrollStack.Pop();
            if (_clip.Count > 0) _clip.Pop();
            _ui.PopClip();
            float s = Scale;
            var view = st.View;
            if (st.Content > view.H + 0.5f)
            {
                // fade hints at the edges
                if (st.Offset > 1f) _ui.FillRectGradient(new RectF(view.X, view.Y, view.W - 12 * s, 14 * s), new Vector4(0, 0, 0, 0.35f), new Vector4(0, 0, 0, 0));
                if (st.Offset < st.Content - view.H - 1f) _ui.FillRectGradient(new RectF(view.X, view.Bottom - 14 * s, view.W - 12 * s, 14 * s), new Vector4(0, 0, 0, 0), new Vector4(0, 0, 0, 0.35f));
                var track = new RectF(view.Right - 10 * s, view.Y + 2 * s, 8 * s, view.H - 4 * s);
                _ui.FillRoundedRect(track, 4 * s, new Vector4(0, 0.02f, 0.06f, 0.6f));
                var thumb = ThumbRect(st, s);
                bool active = _activeId == "scroll:" + st.Id || thumb.Inflate(4 * s).Contains(_input.MousePosition);
                _ui.FillRoundedRect(thumb, 4 * s, active ? BlueHoverTop : BlueTop, active ? BlueHoverBottom : BlueBottom);
                _ui.StrokeRoundedRect(thumb, 4 * s, new Vector4(1, 1, 1, 0.25f));
            }
        }

        /// <summary>Scrolls a scroll view so that the given content offset is visible (e.g. keyboard navigation).</summary>
        public void ScrollTo(string id, float contentOffset)
        {
            ScrollState st;
            if (_scrolls.TryGetValue(id, out st)) st.Target = contentOffset;
        }

        // ---------------- Modal dialog ----------------
        /// <summary>
        /// Modal message box. Call every frame while it should be open, AFTER all other widgets of the frame.
        /// Returns Ok / Cancel on the frame the player answers (then stop calling it), otherwise None.
        /// cancelLabel null = single OK button. Enter = OK, Escape = Cancel (or OK without a cancel button).
        /// </summary>
        public DialogResult Dialog(string title, string message, string okLabel, string cancelLabel = null)
        {
            float s = Scale;
            bool fresh = !_modalLastFrame;
            _modalThisFrame = true;
            _insideModal = true;
            _modalAnim = MathX.Damp(_modalAnim, 1f, 14f, _dt);
            float a = fresh ? 0f : _modalAnim;
            float W = _ui.Width, H = _ui.Height;
            _ui.FillRect(new RectF(0, 0, W, H), new Vector4(0.0f, 0.02f, 0.06f, 0.6f * Math.Max(a, 0.2f)));
            float pw = 560 * s;
            float msgSize = 20 * s;
            string wrapped = _ui.Wrap(message ?? "", msgSize, pw - 60 * s, true);
            float msgH = _ui.MeasureText(wrapped, msgSize, true).Y;
            float ph = (title != null ? 44 * s : 0) + 40 * s + msgH + 40 * s + 54 * s + 26 * s;
            float scale = 0.92f + 0.08f * a;
            var panel = RectF.Centered(new Vector2(W * 0.5f, H * 0.5f + (1 - a) * 20 * s), pw * scale, ph * scale);
            panel = RectF.Centered(panel.Center, pw, ph);
            Panel(panel, title);
            float y = panel.Y + (title != null ? 44 * s : 0) + 36 * s;
            _ui.DrawTextShadow(wrapped, new Vector2(panel.Center.X, y), msgSize, TextColor, TextAlign.Center, true, 1.5f * s);
            float by = panel.Bottom - 26 * s - 54 * s;
            DialogResult result = DialogResult.None;
            float bw = 200 * s;
            if (cancelLabel != null)
            {
                if (Button(new RectF(panel.Center.X - bw - 12 * s, by, bw, 54 * s), okLabel, ButtonStyle.Blue)) result = DialogResult.Ok;
                if (Button(new RectF(panel.Center.X + 12 * s, by, bw, 54 * s), cancelLabel, ButtonStyle.Grey)) result = DialogResult.Cancel;
            }
            else if (Button(new RectF(panel.Center.X - bw * 0.5f, by, bw, 54 * s), okLabel, true, ButtonStyle.Blue)) result = DialogResult.Ok;
            if (!fresh && result == DialogResult.None)
            {
                if (_input.WasPressed(Silk.NET.Input.Key.Enter) || _input.WasPressed(Silk.NET.Input.Key.KeypadEnter)) { result = DialogResult.Ok; Play("ui/click"); }
                else if (_input.WasPressed(Silk.NET.Input.Key.Escape)) { result = cancelLabel != null ? DialogResult.Cancel : DialogResult.Ok; Play("ui/back"); }
            }
            _insideModal = false;
            if (result != DialogResult.None) { _modalThisFrame = false; }
            MouseOverWidget = true;
            return result;
        }

        // ---------------- Tooltip ----------------
        /// <summary>Shows a tooltip for the widget drawn just before this call, after hovering ~0.45 s. Drawn in End().</summary>
        public void Tooltip(string text)
        {
            if (string.IsNullOrEmpty(text) || _lastWidgetId == null || !_lastWidgetHover) return;
            if (_tipId != _lastWidgetId) { _tipId = _lastWidgetId; _tipTime = 0f; }
            _tipTime += _dt;
            _tipText = text;
            _tipShownThisFrame = true;
        }

        void DrawTooltip(string text)
        {
            float s = Scale;
            float fs = 15 * s;
            string wrapped = _ui.Wrap(text, fs, 320 * s);
            var size = _ui.MeasureText(wrapped, fs);
            var m = _input.MousePosition;
            var r = new RectF(m.X + 16 * s, m.Y + 20 * s, size.X + 20 * s, size.Y + 14 * s);
            if (r.Right > _ui.Width - 4) r.X = _ui.Width - 4 - r.W;
            if (r.Bottom > _ui.Height - 4) r.Y = m.Y - r.H - 8 * s;
            float alpha = MathX.Clamp01((_tipTime - 0.45f) * 6f);
            _ui.FillRoundedRect(r.Offset(0, 3 * s), 6 * s, new Vector4(0, 0, 0, 0.35f * alpha));
            _ui.FillRoundedRect(r, 6 * s, new Vector4(0.05f, 0.1f, 0.2f, 0.95f * alpha), new Vector4(0.02f, 0.05f, 0.11f, 0.95f * alpha));
            _ui.StrokeRoundedRect(r, 6 * s, new Vector4(0.45f, 0.72f, 1f, 0.8f * alpha));
            _ui.DrawText(wrapped, new Vector2(r.X + 10 * s, r.Y + 7 * s), fs, new Vector4(1, 1, 1, alpha));
        }

        // ---------------- Text field ----------------
        /// <summary>Single-line text field. Feed typed characters via OnChar. Returns true when Enter is pressed.</summary>
        public bool TextField(RectF r, string id, ref string text, string placeholder = null)
        {
            float s = Scale;
            bool hover = Hit(r);
            if (hover && _input.MousePressed(0)) FocusedTextField = id;
            bool focused = FocusedTextField == id;
            if (focused) _ui.FillRoundedRect(r.Inflate(3 * s), 8 * s, new Vector4(0.4f, 0.75f, 1f, 0.18f));
            _ui.FillRoundedRect(r, 6 * s, new Vector4(0.0f, 0.02f, 0.05f, 0.94f), new Vector4(0.03f, 0.06f, 0.12f, 0.94f));
            _ui.FillRect(new RectF(r.X + 6 * s, r.Y + 1.5f * s, r.W - 12 * s, 1 * s), new Vector4(0, 0, 0, 0.5f));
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
            Track("txt:" + id, hover);
            if (Blocked) return false;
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
