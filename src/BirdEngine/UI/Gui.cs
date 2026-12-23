using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.Common;
using BirdEngine.Audio;
using BirdEngine.Input;
using BirdEngine.MathUtil;

namespace BirdEngine.UI
{
    public enum ButtonStyle { Blue, Grey, Green, Red, Tab, Gold }

    public enum DialogResult { None, Ok, Cancel }

    /// <summary>
    /// Immediate-mode widgets in the look defined by <see cref="Theme"/> (dark glass, hairlines, one accent colour).
    /// ButtonStyle: Green / Gold = the main action of the screen (accent), Blue = normal, Grey / Tab = quiet, Red = destructive.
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

        public static readonly Vector4 TextColor = Theme.Text;
        public static readonly Vector4 TextDim = Theme.Dim;
        public static readonly Vector4 Accent = Theme.Accent;
        public static readonly Vector4 PanelBorder = Theme.Line;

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

        /// <summary>For custom cards: is the mouse over r, considering scroll views and dialogs? Blocks world clicks like a widget.</summary>
        public bool Hovered(RectF r)
        {
            bool h = Hit(r);
            if (h) { MouseOverWidget = true; _hoveredThisFrame = "card:" + (int)r.X + "," + (int)r.Y; }
            return h;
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
            Theme.Surface(_ui, r, 1f, 12f, _insideModal);
            if (!string.IsNullOrEmpty(title))
                _ui.DrawText(title, new Vector2(r.X + 24 * s, r.Y + 18 * s), Theme.Heading * s, TextColor, TextAlign.Left, true);
        }

        public void Label(Vector2 pos, string text, float size, Vector4 color, TextAlign align = TextAlign.Left, bool bold = false)
        {
            _ui.DrawTextShadow(text, pos, size * Scale, color, align, bold, 1.5f * Scale);
        }

        // ---------------- Button ----------------
        /// <summary>Button. Returns true on click (mouse released over the button).</summary>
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
            DrawButtonVisual(r, label, style, enabled, h, p, fontSize);
            if (focused && enabled)
            {
                float s = Scale;
                Theme.Frame(_ui, r.Inflate(3 * s), (Theme.Radius + 3) * s, 2f * s, Theme.Accent);
            }
            Track(id, hover);
            if (clicked) { Play("ui/click"); _activeId = null; }
            return clicked;
        }

        public void DrawButtonVisual(RectF r, string label, ButtonStyle style, bool enabled, float hover, float press, float fontSize = 0)
        {
            float s = Scale, rad = Theme.Radius * s;
            bool primary = style == ButtonStyle.Green || style == ButtonStyle.Gold;
            Vector4 text = TextColor;
            if (!enabled)
            {
                _ui.FillRoundedRect(r, rad, new Vector4(1, 1, 1, 0.04f));
                text = Theme.Faint;
            }
            else if (primary)
            {
                _ui.FillRoundedRect(r, rad, Vector4.Lerp(Theme.Accent, Theme.AccentHover, hover));
                text = Theme.AccentInk;
            }
            else if (style == ButtonStyle.Red)
            {
                _ui.FillRoundedRect(r, rad, new Vector4(Theme.Bad.X, Theme.Bad.Y, Theme.Bad.Z, 0.16f + 0.16f * hover));
                _ui.StrokeRoundedRect(r, rad, Theme.Alpha(Theme.Bad, 0.55f));
                text = Vector4.Lerp(Theme.Bad, TextColor, 0.35f + 0.5f * hover);
            }
            else
            {
                // a little of the panel colour first: these buttons also stand directly on the 3D picture
                _ui.FillRoundedRect(r, rad, new Vector4(0.043f, 0.052f, 0.062f, 0.55f));
                _ui.FillRoundedRect(r, rad, Vector4.Lerp(Theme.Raise, Theme.RaiseHover, hover) * new Vector4(1, 1, 1, style == ButtonStyle.Blue ? 1.25f : 0.8f));
                _ui.StrokeRoundedRect(r, rad, Theme.Alpha(Theme.Line, 1f + hover));
                if (style != ButtonStyle.Blue) text = Vector4.Lerp(new Vector4(0.82f, 0.845f, 0.865f, 1f), TextColor, hover);
            }
            if (press > 0.01f) _ui.FillRoundedRect(r, rad, new Vector4(0, 0, 0, 0.18f * press));
            if (string.IsNullOrEmpty(label)) return;
            float fs = fontSize > 0 ? fontSize * s : Math.Min(r.H * 0.40f, 19 * s);
            // long words (ru / uk) shrink instead of leaving the button
            float w = _ui.MeasureText(label, fs, true).X, room = r.W - 14 * s;
            if (w > room) fs *= Math.Max(0.6f, room / w);
            _ui.DrawText(label, new Vector2(r.Center.X, r.Center.Y - _ui.LineHeight(fs, true) * 0.5f), fs, text, TextAlign.Center, true);
        }

        // ---------------- Slider ----------------
        public float Slider(RectF r, string label, float value, float min, float max, string valueText = null)
        {
            float s = Scale;
            string id = "sld:" + label + "@" + (int)r.X + "," + (int)r.Y;
            float labelW = r.W * 0.45f;
            _ui.DrawTextShadow(label, new Vector2(r.X, r.Y + (r.H - _ui.LineHeight(18 * s)) * 0.5f), 18 * s, TextColor, TextAlign.Left, false, 1.5f * s);
            var track = new RectF(r.X + labelW, r.Center.Y - 2 * s, r.W - labelW - 70 * s, 4 * s);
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
            float h = Anim(_hover, id, hover || _activeId == id, 14f);
            _ui.FillRoundedRect(track, track.H / 2, new Vector4(1, 1, 1, 0.14f));
            _ui.FillRoundedRect(new RectF(track.X, track.Y, Math.Max(track.H, track.W * tt), track.H), track.H / 2, Theme.Accent);
            _ui.FillCircle(new Vector2(track.X + track.W * tt, track.Center.Y), (8f + 1.5f * h) * s, TextColor);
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
            var sw = new RectF(r.Right - 48 * s, r.Center.Y - 13 * s, 48 * s, 26 * s);
            float h = Anim(_hover, id, value, 16f);
            float hv = Anim(_press, id + "#h", hover, 14f);
            _ui.FillRoundedRect(sw, 13 * s, Vector4.Lerp(new Vector4(1, 1, 1, 0.14f + 0.08f * hv), Theme.Accent, h));
            _ui.FillCircle(new Vector2(sw.X + 13 * s + (sw.W - 26 * s) * h, sw.Center.Y), 10 * s, Vector4.Lerp(new Vector4(0.86f, 0.88f, 0.9f, 1f), Vector4.One, h));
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
            _ui.FillRoundedRect(box, Theme.Radius * s, Theme.Well);
            _ui.StrokeRoundedRect(box, Theme.Radius * s, Theme.Line);
            if (Arrow(left, false, label)) index = (index - 1 + options.Length) % options.Length;
            if (Arrow(right, true, label)) index = (index + 1) % options.Length;
            string v = options[MathX.Clamp(index, 0, options.Length - 1)];
            float fs = 16 * s, room = box.W - box.H * 2 - 4 * s, vw = _ui.MeasureText(v, fs, true).X;
            if (vw > room) fs *= Math.Max(0.6f, room / vw);
            _ui.DrawText(v, new Vector2(box.Center.X, box.Center.Y - _ui.LineHeight(fs, true) * 0.5f), fs, TextColor, TextAlign.Center, true);
            return index;
        }

        /// <summary>Small chevron button without a frame.</summary>
        public bool Arrow(RectF r, bool right, string key)
        {
            float s = Scale;
            string id = "arr:" + key + (right ? ">" : "<") + "@" + (int)r.X + "," + (int)r.Y;
            bool hover = Hit(r);
            if (hover) { MouseOverWidget = true; _hoveredThisFrame = id; }
            if (hover && _input.MousePressed(0)) _activeId = id;
            bool clicked = hover && _activeId == id && _input.MouseReleased(0);
            float h = Anim(_hover, id, hover, 14f);
            if (h > 0.01f) _ui.FillRoundedRect(r.Inflate(-2 * s), (Theme.Radius - 2) * s, Theme.Alpha(Theme.RaiseHover, h));
            float d = right ? 1f : -1f, k = Math.Min(r.W, r.H) * 0.13f;
            var col = Vector4.Lerp(Theme.Dim, TextColor, h);
            _ui.DrawTextureRotated(null, r.Center + new Vector2(d * k * 0.1f, -k * 0.62f), new Vector2(k * 2f, 2f * s), d * 0.785f, col);
            _ui.DrawTextureRotated(null, r.Center + new Vector2(d * k * 0.1f, k * 0.62f), new Vector2(k * 2f, 2f * s), -d * 0.785f, col);
            Track(id, hover);
            if (clicked) { Play("ui/click"); _activeId = null; }
            return clicked;
        }

        // ---------------- Tabs ----------------
        /// <summary>Horizontal tab strip filling r. Returns the (possibly new) selected index. Draw the content panel right below r.</summary>
        public int Tabs(RectF r, int selected, string[] labels, float fontSize = 0)
        {
            if (labels == null || labels.Length == 0) return selected;
            float s = Scale;
            float w = r.W / labels.Length;
            _ui.FillRect(new RectF(r.X, r.Bottom - 1f, r.W, 1f), Theme.Line);
            for (int i = 0; i < labels.Length; i++)
            {
                bool sel = i == selected;
                var tr = new RectF(r.X + i * w, r.Y, w, r.H);
                string id = "tab:" + labels[i] + "@" + (int)r.X + "," + (int)r.Y + "#" + i;
                bool hover = Hit(tr);
                if (hover) { MouseOverWidget = true; _hoveredThisFrame = id; }
                if (hover && _input.MousePressed(0)) _activeId = id;
                bool clicked = hover && _activeId == id && _input.MouseReleased(0);
                float h = Anim(_hover, id, hover, 14f);
                float on = Anim(_press, id + "#s", sel, 14f);
                if (h > 0.01f && !sel) _ui.FillRoundedRect(tr.Inflate(-3 * s), Theme.Radius * s, Theme.Alpha(Theme.Raise, h));
                if (on > 0.01f) _ui.FillRect(new RectF(tr.Center.X - tr.W * 0.5f * on, tr.Bottom - 3 * s, tr.W * on, 3 * s), Theme.Accent);
                float fs = fontSize > 0 ? fontSize * s : Math.Min(tr.H * 0.42f, 16 * s);
                float lw = _ui.MeasureText(labels[i], fs, true).X, room = tr.W - 12 * s;
                if (lw > room) fs *= Math.Max(0.6f, room / lw);
                _ui.DrawText(labels[i], new Vector2(tr.Center.X, tr.Center.Y - _ui.LineHeight(fs, true) * 0.5f), fs, sel ? TextColor : Vector4.Lerp(TextDim, TextColor, h), TextAlign.Center, true);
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
                var thumb = ThumbRect(st, s);
                bool active = _activeId == "scroll:" + st.Id || thumb.Inflate(4 * s).Contains(_input.MousePosition);
                var bar = new RectF(thumb.X + 3 * s, thumb.Y, 4 * s, thumb.H);
                _ui.FillRoundedRect(new RectF(bar.X, view.Y + 2 * s, bar.W, view.H - 4 * s), 2 * s, new Vector4(1, 1, 1, 0.05f));
                _ui.FillRoundedRect(bar, 2 * s, new Vector4(1, 1, 1, active ? 0.55f : 0.28f));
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
            _ui.FillRect(new RectF(0, 0, W, H), new Vector4(0f, 0f, 0f, 0.62f * Math.Max(a, 0.2f)));
            float pw = 560 * s;
            float msgSize = 17 * s;
            string wrapped = _ui.Wrap(message ?? "", msgSize, pw - 48 * s);
            float msgH = _ui.MeasureText(wrapped, msgSize).Y;
            float ph = (title != null ? 44 * s : 0) + 40 * s + msgH + 40 * s + 54 * s + 26 * s;
            float scale = 0.92f + 0.08f * a;
            var panel = RectF.Centered(new Vector2(W * 0.5f, H * 0.5f + (1 - a) * 20 * s), pw * scale, ph * scale);
            panel = RectF.Centered(panel.Center, pw, ph);
            Panel(panel, title);
            float y = panel.Y + (title != null ? 44 * s : 0) + 36 * s;
            _ui.DrawText(wrapped, new Vector2(panel.X + 24 * s, y - 14 * s), msgSize, TextDim, TextAlign.Left, false);
            float by = panel.Bottom - 24 * s - 48 * s;
            DialogResult result = DialogResult.None;
            float bw = 180 * s, right = panel.Right - 24 * s;
            if (Button(new RectF(right - bw, by, bw, 48 * s), okLabel, true, ButtonStyle.Green)) result = DialogResult.Ok;
            if (cancelLabel != null && Button(new RectF(right - bw * 2 - 12 * s, by, bw, 48 * s), cancelLabel, ButtonStyle.Grey)) result = DialogResult.Cancel;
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
            Theme.Surface(_ui, r, alpha, 8f, true);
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
            if (focused)
            {
                _input.KeepKeyboard();
                // the soft keyboard covers the lower part: tap elsewhere = done; the picture moves up so that the field stays visible
                if (Platform.Mobile && !hover && _input.MousePressed(0)) { FocusedTextField = null; focused = false; }
                else _ui.Reveal(r.Bottom);
            }
            _ui.FillRoundedRect(r, Theme.Radius * s, Theme.Well);
            if (focused) Theme.Frame(_ui, r, Theme.Radius * s, 1.5f * s, Theme.Accent);
            else _ui.StrokeRoundedRect(r, Theme.Radius * s, Theme.Alpha(Theme.Line, hover ? 2f : 1.2f));
            float fs = Math.Min(r.H * 0.44f, 18 * s);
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
            _ui.FillRoundedRect(r, r.H * 0.5f, Theme.Well);
            if (fraction > 0.001f) _ui.FillRoundedRect(new RectF(r.X, r.Y, Math.Max(r.H, r.W * fraction), r.H), r.H * 0.5f, color);
            if (label != null) _ui.DrawTextShadow(label, new Vector2(r.X + 8 * s, r.Center.Y - _ui.LineHeight(13 * s) * 0.5f), 13 * s, TextColor, TextAlign.Left, true, 1f);
            if (valueText != null) _ui.DrawTextShadow(valueText, new Vector2(r.Right - 8 * s, r.Center.Y - _ui.LineHeight(13 * s) * 0.5f), 13 * s, TextColor, TextAlign.Right, false, 1f);
        }
    }
}
