using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BirdGame.Common;
using Silk.NET.Input;
using Silk.NET.Windowing;

namespace BirdEngine.Input
{
    /// <summary>
    /// Keyboard + mouse state with per-frame "pressed"/"released" edges and rebindable named actions
    /// (see ControlSettings.KeyBindings). Supports injected input for automated tests and screenshots.
    /// </summary>
    public sealed partial class InputManager
    {
        readonly IInputContext _ctx;
        readonly IKeyboard _kb;
        readonly IMouse _mouse;
        readonly GameSettings _settings;

        readonly HashSet<Key> _down = new HashSet<Key>();
        readonly HashSet<Key> _pressed = new HashSet<Key>();
        readonly HashSet<Key> _released = new HashSet<Key>();
        readonly HashSet<Key> _injected = new HashSet<Key>();
        readonly bool[] _mouseDown = new bool[3];
        readonly bool[] _mousePressed = new bool[3];
        readonly bool[] _mouseReleased = new bool[3];
        readonly List<char> _typed = new List<char>();
        readonly Dictionary<string, Key> _bindingCache = new Dictionary<string, Key>();

        Vector2 _mousePos, _lastMousePos, _mouseDelta, _pendingDelta;
        float _scroll, _pendingScroll;
        bool _cursorLocked;
        bool _firstMouse = true;

        /// <summary>The last key pressed this frame (for key rebinding UI), or Key.Unknown.</summary>
        public Key LastKeyPressed { get; private set; } = Key.Unknown;

        public InputManager(IWindow window, GameSettings settings)
        {
            _settings = settings;
            if (window != null)
            {
                _ctx = window.CreateInput();
                _kb = _ctx.Keyboards.FirstOrDefault();
                _mouse = _ctx.Mice.FirstOrDefault();
            }
            if (_mouse != null && Platform.Mobile) // phone interface on a PC: the mouse is finger 0
            {
                _mouse.MouseDown += (m, b) => { if (b == MouseButton.Left) HostTouch(0, 0, m.Position.X, m.Position.Y); };
                _mouse.MouseUp += (m, b) => { if (b == MouseButton.Left) HostTouch(2, 0, m.Position.X, m.Position.Y); };
                _mouse.MouseMove += (m, p) => HostTouch(1, 0, p.X, p.Y);
                _mouse = null;
            }
            if (_kb != null)
            {
                _kb.KeyDown += (k, key, code) => { if (key == Key.Unknown) return; if (_down.Add(key)) _pressed.Add(key); LastKeyPressed = key; };
                _kb.KeyUp += (k, key, code) => { if (_down.Remove(key)) _released.Add(key); };
                _kb.KeyChar += (k, c) => { lock (_typed) _typed.Add(c); };
            }
            if (_mouse != null)
            {
                _mouse.MouseDown += (m, b) => { int i = Idx(b); if (i >= 0) { if (!_mouseDown[i]) _mousePressed[i] = true; _mouseDown[i] = true; } };
                _mouse.MouseUp += (m, b) => { int i = Idx(b); if (i >= 0) { if (_mouseDown[i]) _mouseReleased[i] = true; _mouseDown[i] = false; } };
                _mouse.MouseMove += (m, p) =>
                {
                    var np = new Vector2(p.X, p.Y);
                    if (_firstMouse) { _lastMousePos = np; _firstMouse = false; }
                    _pendingDelta += np - _lastMousePos;
                    _lastMousePos = np;
                    _mousePos = np;
                };
                _mouse.Scroll += (m, w) => { _pendingScroll += w.Y; };
            }
            RebuildBindings();
        }

        static int Idx(MouseButton b) { return b == MouseButton.Left ? 0 : b == MouseButton.Right ? 1 : b == MouseButton.Middle ? 2 : -1; }

        internal void BeginFrame()
        {
            _mouseDelta = _pendingDelta; _pendingDelta = Vector2.Zero;
            _scroll = _pendingScroll; _pendingScroll = 0;
            if (Platform.Mobile) BeginTouch();
        }

        internal void EndFrame()
        {
            _pressed.Clear(); _released.Clear();
            for (int i = 0; i < 3; i++) { _mousePressed[i] = false; _mouseReleased[i] = false; }
            LastKeyPressed = Key.Unknown;
            foreach (var k in _injected) { _down.Remove(k); _released.Add(k); }
            _injected.Clear();
            if (Platform.Mobile) EndTouch();
        }

        internal List<char> TakeTypedChars()
        {
            lock (_typed) { var copy = new List<char>(_typed); _typed.Clear(); return copy; }
        }

        // ---------------- Raw keys ----------------
        public bool IsDown(Key k) { return _down.Contains(k); }
        public bool WasPressed(Key k) { return _pressed.Contains(k); }
        public bool WasReleased(Key k) { return _released.Contains(k); }

        // ---------------- Mouse ----------------
        public Vector2 MousePosition { get { return _mousePos; } }
        /// <summary>Mouse movement this frame in pixels (works with a locked cursor).</summary>
        public Vector2 MouseDelta { get { return _mouseDelta; } }
        public float Scroll { get { return _scroll; } }
        public bool MouseDown(int button) { return _mouseDown[button]; }
        public bool MousePressed(int button) { return _mousePressed[button]; }
        public bool MouseReleased(int button) { return _mouseReleased[button]; }

        /// <summary>Locks and hides the cursor for camera control (gameplay), or frees it (menus).</summary>
        public bool CursorLocked
        {
            get { return _cursorLocked; }
            set
            {
                if (_cursorLocked == value) return;
                _cursorLocked = value;
                if (_mouse != null) _mouse.Cursor.CursorMode = value ? CursorMode.Raw : CursorMode.Normal;
                _firstMouse = true; _pendingDelta = Vector2.Zero;
            }
        }

        // ---------------- Named actions ----------------
        /// <summary>Call after changing ControlSettings.KeyBindings.</summary>
        public void RebuildBindings()
        {
            _bindingCache.Clear();
            _mouseBindingCache.Clear();
            foreach (var kv in _settings.Controls.KeyBindings)
            {
                int mb = MouseButtonFromName(kv.Value);
                if (mb >= 0) { _mouseBindingCache[kv.Key] = mb; continue; }
                Key key;
                if (Enum.TryParse(kv.Value, true, out key)) _bindingCache[kv.Key] = key;
            }
        }

        readonly Dictionary<string, int> _mouseBindingCache = new Dictionary<string, int>();

        /// <summary>"MouseLeft" = 0, "MouseRight" = 1, "MouseMiddle" = 2, anything else = -1.</summary>
        public static int MouseButtonFromName(string name)
        {
            if (string.Equals(name, "MouseLeft", StringComparison.OrdinalIgnoreCase)) return 0;
            if (string.Equals(name, "MouseRight", StringComparison.OrdinalIgnoreCase)) return 1;
            if (string.Equals(name, "MouseMiddle", StringComparison.OrdinalIgnoreCase)) return 2;
            return -1;
        }

        /// <summary>Key for an action, or Key.Unknown (also for actions bound to a mouse button: see MouseButtonFor).</summary>
        public Key KeyFor(string action) { Key k; return _bindingCache.TryGetValue(action, out k) ? k : Key.Unknown; }

        /// <summary>Mouse button (0 left, 1 right, 2 middle) for an action, or -1 when it is bound to a key.</summary>
        public int MouseButtonFor(string action) { int b; return _mouseBindingCache.TryGetValue(action, out b) ? b : -1; }

        /// <summary>Binding as stored in settings ("W", "Space", "MouseLeft"...), for display in the UI.</summary>
        public string BindingName(string action)
        {
            string v;
            return _settings.Controls.KeyBindings != null && _settings.Controls.KeyBindings.TryGetValue(action, out v) ? v : "";
        }

        // Actions may be bound to a key or to a mouse button ("MouseLeft"/"MouseRight"/"MouseMiddle").
        public bool ActionDown(string action) { if (_vDown.Contains(action)) return true; int m = MouseButtonFor(action); if (m >= 0) return _mouseDown[m]; Key k = KeyFor(action); return k != Key.Unknown && IsDown(k); }
        public bool ActionPressed(string action) { if (_vPressed.Contains(action)) return true; int m = MouseButtonFor(action); if (m >= 0) return _mousePressed[m]; Key k = KeyFor(action); return k != Key.Unknown && WasPressed(k); }
        public bool ActionReleased(string action) { if (_vReleased.Contains(action)) return true; int m = MouseButtonFor(action); if (m >= 0) return _mouseReleased[m]; Key k = KeyFor(action); return k != Key.Unknown && WasReleased(k); }

        /// <summary>WASD as a vector: X = right, Y = forward. Length is at most 1.</summary>
        public Vector2 MoveVector()
        {
            if (MoveOverride.HasValue) return MoveOverride.Value;
            var v = new Vector2((ActionDown("MoveRight") ? 1 : 0) - (ActionDown("MoveLeft") ? 1 : 0),
                                (ActionDown("MoveForward") ? 1 : 0) - (ActionDown("MoveBack") ? 1 : 0));
            return v.LengthSquared() > 1 ? Vector2.Normalize(v) : v;
        }

        // ---------------- Automation ----------------
        /// <summary>Holds a key down until Release/next frame. Used by automated tests and screenshot scripts.</summary>
        public void InjectKeyDown(Key k) { if (_down.Add(k)) _pressed.Add(k); }
        public void InjectKeyUp(Key k) { if (_down.Remove(k)) _released.Add(k); }
        /// <summary>Simulates a press-and-release this frame.</summary>
        public void InjectKeyTap(Key k) { if (_down.Add(k)) _pressed.Add(k); _injected.Add(k); }
        public void InjectMouseDelta(Vector2 d) { _mouseDelta += d; }
        /// <summary>Simulates a click of a mouse button this frame (automation: e.g. Attack bound to MouseLeft).</summary>
        public void InjectMouseButton(int button, bool down)
        {
            if (button < 0 || button > 2) return;
            if (down && !_mouseDown[button]) _mousePressed[button] = true;
            if (!down && _mouseDown[button]) _mouseReleased[button] = true;
            _mouseDown[button] = down;
        }
        public void InjectMouse(Vector2 pos, bool leftDown)
        {
            _mousePos = pos;
            if (leftDown && !_mouseDown[0]) _mousePressed[0] = true;
            if (!leftDown && _mouseDown[0]) _mouseReleased[0] = true;
            _mouseDown[0] = leftDown;
        }
    }
}
