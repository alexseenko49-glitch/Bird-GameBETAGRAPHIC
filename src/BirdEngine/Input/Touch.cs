using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.Common;
using Silk.NET.Input;

namespace BirdEngine.Input
{
    /// <summary>One finger on the screen.</summary>
    public sealed class Touch
    {
        public int Id;
        public Vector2 Position, Start, Delta;
        /// <summary>Went down / was lifted this frame. A lifted finger is reported for one frame.</summary>
        public bool Pressed, Released;
        public float Age;
        /// <summary>Whatever the screen part that took this finger wants to remember.</summary>
        public object Owner;
    }

    // Phones: fingers, on-screen buttons and the soft keyboard. Any thread may call the Host* methods; everything is applied in BeginFrame.
    // Menus (cursor not locked): one finger is the mouse. A tap clicks, a sideways drag drags (sliders, turning a bird), an up / down drag scrolls.
    // Gameplay (cursor locked): the fingers are left to the touch HUD, which sets virtual actions, MoveOverride and look.
    public sealed partial class InputManager
    {
        struct HostEvent { public int Kind, Id; public Vector2 Pos; public Key Key; } // 0 down, 1 move, 2 up, 3 cancel all, 4 key

        readonly List<HostEvent> _hostQueue = new List<HostEvent>();
        readonly List<HostEvent> _hostNow = new List<HostEvent>();
        readonly List<Touch> _touches = new List<Touch>();
        readonly HashSet<string> _vDown = new HashSet<string>(), _vPressed = new HashSet<string>(), _vReleased = new HashSet<string>();

        Touch _menuTouch;
        int _menuMode; // 0 undecided, 1 mouse button held, 2 scrolling
        bool _menuRelease, _menuLeave;
        float _fling;
        double _lastBegin = -1;
        readonly System.Diagnostics.Stopwatch _touchClock = System.Diagnostics.Stopwatch.StartNew();
        bool _textFocus, _keyboardShown;

        public IList<Touch> Touches { get { return _touches; } }
        /// <summary>On-screen stick: X = right, Y = forward, length up to 1. Null = the keys.</summary>
        public Vector2? MoveOverride;
        /// <summary>Picture height, for finger distances that do not depend on the resolution.</summary>
        internal float ScreenHeight = 720f;

        public void HostTouch(int phase, int id, float x, float y) { lock (_hostQueue) _hostQueue.Add(new HostEvent { Kind = phase, Id = id, Pos = new Vector2(x, y) }); }
        public void HostKeyTap(Key k) { lock (_hostQueue) _hostQueue.Add(new HostEvent { Kind = 4, Key = k }); }
        public void HostChar(char c) { lock (_typed) _typed.Add(c); }

        /// <summary>State of an on-screen button for a named action.</summary>
        public void SetVirtual(string action, bool down)
        {
            if (down) { if (_vDown.Add(action)) _vPressed.Add(action); }
            else if (_vDown.Remove(action)) _vReleased.Add(action);
        }
        public void ReleaseVirtual()
        {
            foreach (var a in _vDown) _vReleased.Add(a);
            _vDown.Clear(); MoveOverride = null;
        }

        /// <summary>A focused text field was drawn this frame (keeps the soft keyboard open).</summary>
        public void KeepKeyboard() { _textFocus = true; }

        void BeginTouch()
        {
            double now = _touchClock.Elapsed.TotalSeconds;
            float dt = _lastBegin < 0 ? 0.016f : (float)Math.Min(0.1, now - _lastBegin);
            _lastBegin = now;
            for (int i = _touches.Count - 1; i >= 0; i--)
            {
                var t = _touches[i];
                if (t.Released) { _touches.RemoveAt(i); continue; }
                t.Pressed = false; t.Delta = Vector2.Zero; t.Age += dt;
            }
            _hostNow.Clear();
            lock (_hostQueue)
            {
                // a finger that goes down and up within one frame still gets a frame of its own
                int n = 0;
                for (; n < _hostQueue.Count; n++)
                {
                    var e = _hostQueue[n];
                    if (e.Kind == 2 && _hostNow.Exists(o => o.Kind == 0 && o.Id == e.Id)) break;
                    _hostNow.Add(e);
                }
                _hostQueue.RemoveRange(0, n);
            }
            foreach (var ev in _hostNow)
            {
                var e = ev; e.Pos.Y += Platform.PanY;
                if (e.Kind == 4) { InjectKeyTap(e.Key); LastKeyPressed = e.Key; continue; }
                if (e.Kind == 3) { foreach (var o in _touches) o.Released = true; continue; }
                var t = _touches.Find(o => o.Id == e.Id && !o.Released);
                if (e.Kind == 0)
                {
                    if (t != null) t.Released = true;
                    _touches.Add(new Touch { Id = e.Id, Position = e.Pos, Start = e.Pos, Pressed = true });
                }
                else if (t != null)
                {
                    t.Delta += e.Pos - t.Position; t.Position = e.Pos;
                    if (e.Kind == 2) t.Released = true;
                }
            }
            if (_cursorLocked) { if (_menuTouch != null) EndMenuTouch(); _fling = 0; }
            else { if (_vDown.Count > 0 || MoveOverride != null) ReleaseVirtual(); MenuTouch(dt); }
        }

        void EndMenuTouch() { if (_mouseDown[0]) InjectMouse(_mousePos, false); _menuTouch = null; _menuMode = 0; _menuLeave = true; }

        void MenuTouch(float dt)
        {
            float s = Math.Max(0.5f, ScreenHeight / 720f), slop = 12f * s;
            if (_menuRelease) { InjectMouse(_mousePos, false); _menuRelease = false; _menuLeave = true; return; } // the frame after a tap
            if (_menuLeave && _menuTouch == null && Math.Abs(_fling) <= 20f * s) { _mousePos = new Vector2(-1000, -1000); _menuLeave = false; } // no hover without a finger
            if (_menuTouch == null)
            {
                _menuTouch = _touches.Find(t => t.Pressed);
                _menuMode = 0;
                if (_menuTouch != null) { _fling = 0; _menuLeave = false; }
                else if (Math.Abs(_fling) > 20f * s)
                {
                    _scroll += _fling * dt / (70f * s); _menuLeave = true;
                    _fling *= (float)Math.Exp(-dt * 4f);
                }
            }
            if (_menuTouch == null) return;
            var m = _menuTouch;
            Vector2 moved = m.Position - m.Start;
            if (_menuMode == 0)
            {
                _mousePos = m.Start;
                if (m.Released) { InjectMouse(m.Start, true); _menuRelease = true; _menuTouch = null; return; }
                if (moved.Length() > slop) _menuMode = Math.Abs(moved.Y) > Math.Abs(moved.X) * 1.2f ? 2 : 1;
                else if (m.Age > 0.18f) _menuMode = 1;
                if (_menuMode == 1) { InjectMouse(m.Start, true); return; }
                if (_menuMode == 0) return;
            }
            if (_menuMode == 1) { _mousePos = m.Position; _mouseDelta += m.Delta; }
            else
            {
                _mousePos = m.Start;
                _scroll += m.Delta.Y / (70f * s);
                float v = dt > 1e-4f ? m.Delta.Y / dt : 0f;
                _fling = _fling * 0.6f + v * 0.4f;
            }
            if (m.Released) EndMenuTouch();
        }

        void EndTouch()
        {
            _vPressed.Clear(); _vReleased.Clear();
            if (Platform.Keyboard != null && _textFocus != _keyboardShown) { _keyboardShown = _textFocus; Platform.Keyboard(_keyboardShown); }
            _textFocus = false;
        }
        /// <summary>The user closed the soft keyboard.</summary>
        public void HostKeyboardClosed() { _keyboardShown = false; }
    }
}
