using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.Input;
using BirdEngine.MathUtil;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Gameplay;
using BirdGame.Net;
using BirdGame.UI;
using BirdGame.World;

namespace BirdGame.Scenes
{
    // Phones: stick on the left (push past the ring = sprint), camera by dragging anywhere on the right, round buttons for everything else.
    // Dragging that starts on ATTACK also turns the camera, so one thumb can aim and strike.
    public sealed partial class GameScene
    {
        static bool Phone { get { return Platform.Mobile; } }

        sealed class PadButton { public string Action; public Vector2 C; public float R; public bool Down, Big; }

        const float StickR = 74f;      // units; full speed at the ring
        const float SprintAt = 1.45f;  // ring radii
        readonly List<PadButton> _pad = new List<PadButton>();
        readonly Dictionary<string, PadButton> _padAll = new Dictionary<string, PadButton>();
        static readonly object StickOwner = new object(), LookOwner = new object(), TakenOwner = new object();
        Vector2 _stickCentre, _stickKnob;
        bool _stickOn, _stickSprint;
        RectF _promptRect;
        string _promptAction = "Interact";

        /// <summary>"[E] Drink" -> "Drink".</summary>
        static string PhoneText(string t) { int i = t.IndexOf("] ", StringComparison.Ordinal); return t.StartsWith("[", StringComparison.Ordinal) && i > 0 ? t.Substring(i + 2) : t; }

        void Pad(string action, float x, float y, float r, bool big = false)
        {
            PadButton b;
            if (!_padAll.TryGetValue(action, out b)) _padAll[action] = b = new PadButton { Action = action };
            float s = Engine.UI.Scale;
            b.C = new Vector2(x, y); b.R = r * s; b.Big = big;
            _pad.Add(b);
        }

        float PhoneLeft { get { return Math.Max(Platform.SafeLeft, 16f * Engine.UI.Scale); } }
        float PhoneRight { get { return Engine.Width - Math.Max(Platform.SafeRight, 16f * Engine.UI.Scale); } }

        void LayoutPad()
        {
            float s = Engine.UI.Scale, H = Engine.Height, R = PhoneRight;
            _pad.Clear();
            bool alive = !_player.Stats.IsDead;
            if (alive)
            {
                Pad("Attack", R - 92 * s, H - 100 * s, 60, true);
                Pad("Dodge", R - 208 * s, H - 62 * s, 40);
                Pad("Ability", R - 204 * s, H - 162 * s, 46);
                Pad("Fly", R - 58 * s, H - 226 * s, 44);
                if (_species.CanFly) Pad("Descend", R - 158 * s, H - 262 * s, 36);
                if (HasDrain) Pad("Interact", R - 304 * s, H - 118 * s, 38);
                if (!InMatch) Pad("Call", R - 300 * s, H - 46 * s, 30);
            }
            // small ones in a row at the top, left of the map
            float x = PhoneMapRect(s).X - 34 * s, y = 38 * s, step = 58 * s;
            Pad("Pause", x, y, 24);
            Pad("Chat", x - step, y, 24);
            if (!InMatch) Pad("Inventory", x - 2 * step, y, 24);
            if (Multiplayer) Pad("PlayerList", x - 3 * step, y, 24);
        }

        RectF PhoneMapRect(float s)
        {
            float size = 150 * s;
            return new RectF(PhoneRight - size, 12 * s, size, size);
        }

        PadButton PadAt(Vector2 p)
        {
            PadButton best = null; float bestD = 1.18f; // fingers are thicker than the picture of a button
            foreach (var b in _pad) { float d = Vector2.Distance(p, b.C) / b.R; if (d < bestD) { bestD = d; best = b; } }
            return best;
        }

        /// <summary>Before the actions of this frame are read: fingers become actions, movement and camera turns.</summary>
        void UpdateTouch(InputManager input)
        {
            if (!Phone) return;
            LayoutPad();
            foreach (var b in _padAll.Values) b.Down = false;
            _stickOn = false;
            if (_overlay != Overlay.None || !input.CursorLocked) { _stickSprint = false; return; }
            float s = Engine.UI.Scale, R = StickR * s;
            Vector2 look = Vector2.Zero, move = Vector2.Zero;
            foreach (var t in input.Touches)
            {
                if (t.Pressed && t.Owner == null)
                {
                    var b = PadAt(t.Position);
                    if (_bigMap) { input.SetVirtual("Minimap", true); t.Owner = TakenOwner; }
                    else if (b != null) t.Owner = b;
                    else if (_promptRect.W > 0 && _promptRect.Inflate(10 * s).Contains(t.Position)) { input.SetVirtual(_promptAction, true); t.Owner = TakenOwner; }
                    else if (PhoneMapRect(s).Contains(t.Position) && MinimapRect(s, Engine.Width).W > 0) { input.SetVirtual("Minimap", true); t.Owner = TakenOwner; }
                    else if (t.Position.X < Engine.Width * 0.42f && t.Position.Y > Engine.Height * 0.36f && !StickTaken(input, t))
                    {
                        t.Owner = StickOwner;
                        // the ring appears under the thumb, but never partly outside the screen
                        _stickCentre = new Vector2(Math.Max(PhoneLeft + R * 0.8f, t.Position.X), Math.Min(Engine.Height - R * 1.1f, t.Position.Y));
                    }
                    else t.Owner = LookOwner;
                }
                if (t.Owner == StickOwner)
                {
                    if (t.Released) continue;
                    Vector2 d = (t.Position - _stickCentre) / R;
                    float len = d.Length();
                    _stickOn = true;
                    _stickSprint = len > (_stickSprint ? SprintAt - 0.2f : SprintAt);
                    _stickKnob = _stickCentre + (len > 1f ? d / len : d) * R;
                    if (len > 0.14f) move = new Vector2(d.X, -d.Y) / len * Math.Min(1f, (len - 0.14f) / 0.76f);
                }
                else if (t.Owner == LookOwner) look += t.Delta;
                else
                {
                    var b = t.Owner as PadButton;
                    if (b == null) continue;
                    if (!t.Released) b.Down = true;
                    if (b.Action == "Attack") look += t.Delta;
                }
            }
            if (!_stickOn) _stickSprint = false;
            foreach (var b in _padAll.Values) input.SetVirtual(b.Action, b.Down);
            if (!TouchHeld(input)) { input.SetVirtual("Minimap", false); input.SetVirtual("StartMatch", false); if (!HasDrain) input.SetVirtual("Interact", false); }
            input.SetVirtual("Sprint", _stickSprint);
            input.MoveOverride = move;
            // a swipe over the whole height of the screen turns the camera by about 170 degrees, whatever the resolution
            input.InjectMouseDelta(look * (1080f / Math.Max(1, Engine.Height)));
        }

        static bool StickTaken(InputManager input, Touch me) { foreach (var t in input.Touches) if (t != me && t.Owner == StickOwner && !t.Released) return true; return false; }
        static bool TouchHeld(InputManager input) { foreach (var t in input.Touches) if (t.Owner == TakenOwner && (t.Pressed || !t.Released)) return true; return false; }

        void DrawTouch(UIRenderer ui, float s, float W, float H)
        {
            if (!Phone || _overlay != Overlay.None || _bigMap) return;
            // ---- stick ----
            float R = StickR * s;
            var c = _stickOn ? _stickCentre : new Vector2(PhoneLeft + 118 * s, H - 118 * s);
            var knob = _stickOn ? _stickKnob : c;
            float a = _stickOn ? 1f : 0.55f;
            ui.FillCircle(c, R, new Vector4(0.04f, 0.05f, 0.06f, 0.30f * a));
            ui.StrokeRoundedRect(new RectF(c.X - R, c.Y - R, 2 * R, 2 * R), R, new Vector4(1, 1, 1, 0.40f * a));
            if (_stickOn && _stickSprint) ui.StrokeRoundedRect(new RectF(c.X - R * SprintAt, c.Y - R * SprintAt, 2 * R * SprintAt, 2 * R * SprintAt), R * SprintAt, Theme.Alpha(Theme.Accent, 0.8f));
            ui.FillCircle(knob, 30 * s, _stickSprint ? Theme.Alpha(Theme.Accent, 0.9f) : new Vector4(1, 1, 1, 0.55f * a));

            // ---- buttons ----
            foreach (var b in _pad)
            {
                var r = new RectF(b.C.X - b.R, b.C.Y - b.R, 2 * b.R, 2 * b.R);
                switch (b.Action)
                {
                    case "Attack": PadFace(ui, s, b, _combat.AttackCooldownFraction, _combat.Charging ? _combat.Charge01 : -1f); CombatIcon(ui, "attack", r.Inflate(-b.R * 0.34f)); break;
                    case "Dodge": PadFace(ui, s, b, _combat.DodgeCooldownFraction, -1f); CombatIcon(ui, "dodge", r.Inflate(-b.R * 0.34f)); break;
                    case "Ability": PadAbility(ui, s, b, _player.Ability, _abilityIcon, _player.Ability.IsActive); break;
                    case "Interact":
                        if (_drain == null) _drain = new VampireDrain();
                        if (_secondIcon == null) _secondIcon = BirdGame.Rendering.Tex.Ui(Engine.Assets, _drain.Ability.Def.Icon);
                        PadAbility(ui, s, b, _drain.Ability, _secondIcon, _drain.Active); break;
                    default: PadFace(ui, s, b, 1f, -1f); PadGlyph(ui, b); break;
                }
            }
            if (_player.Ability.IsActive && _player.Ability.Def.Duration > 0.5f)
            {
                PadButton ab;
                if (_padAll.TryGetValue("Ability", out ab)) _gui.Bar(new RectF(ab.C.X - ab.R, ab.C.Y + ab.R + 5 * s, ab.R * 2, 6 * s), _player.Ability.ActiveRemaining / _player.Ability.Def.Duration, Theme.Accent);
            }
        }

        void PadFace(UIRenderer ui, float s, PadButton b, float ready, float charge)
        {
            var r = new RectF(b.C.X - b.R, b.C.Y - b.R, 2 * b.R, 2 * b.R);
            ui.FillCircle(b.C, b.R, new Vector4(0.043f, 0.052f, 0.062f, b.Down ? 0.72f : 0.46f));
            if (b.Down) ui.FillCircle(b.C, b.R, new Vector4(1, 1, 1, 0.16f));
            if (ready < 1f) ui.FillCircle(b.C, b.R * (1f - MathX.Clamp01(ready)), new Vector4(0, 0, 0, 0.55f));
            if (charge >= 0f) { ui.StrokeRoundedRect(r.Inflate(3 * s), b.R + 3 * s, new Vector4(1f, 0.6f + 0.3f * charge, 0.2f, 1f)); ui.FillCircle(b.C, b.R * charge, new Vector4(1f, 0.6f, 0.2f, 0.35f)); }
            ui.StrokeRoundedRect(r, b.R, new Vector4(1, 1, 1, b.Down ? 0.75f : ready >= 1f ? 0.38f : 0.15f));
        }

        void PadAbility(UIRenderer ui, float s, PadButton b, AbilityState ab, Texture2D icon, bool active)
        {
            PadFace(ui, s, b, 1f, -1f);
            bool ready = ab.IsReady;
            var r = new RectF(b.C.X - b.R, b.C.Y - b.R, 2 * b.R, 2 * b.R);
            if (icon != null) ui.DrawImage(icon, r.Inflate(-4 * s), b.R - 4 * s, 1f, ready || active ? 1f : 0.4f);
            if (!ready && !active) ui.DrawTextShadow(Math.Ceiling(ab.CooldownRemaining).ToString(), new Vector2(b.C.X, b.C.Y - ui.LineHeight(28 * s, true) / 2), 28 * s, Vector4.One, TextAlign.Center, true, 2 * s);
            if (ready || active) ui.StrokeRoundedRect(r, b.R, Theme.Alpha(Theme.Accent, active ? 0.5f + 0.5f * (float)Math.Sin(_time * 10) : 0.95f));
        }

        void CombatIcon(UIRenderer ui, string icon, RectF r)
        {
            Texture2D tex;
            if (!_combatIcons.TryGetValue(icon, out tex)) { tex = BirdGame.Rendering.Tex.Ui(Engine.Assets, "textures/ui/combat/" + icon + ".png"); _combatIcons[icon] = tex; }
            if (tex != null) ui.DrawImage(tex, r, r.W * 0.5f);
        }

        /// <summary>Simple white signs, so that no letters are needed.</summary>
        void PadGlyph(UIRenderer ui, PadButton b)
        {
            var w = new Vector4(1, 1, 1, 0.92f);
            Vector2 c = b.C; float k = b.R;
            switch (b.Action)
            {
                case "Fly":
                    if (_species.CanFly)
                    {
                        // wings: up
                        ui.FillTriangle(c + new Vector2(0, -0.50f) * k, c + new Vector2(0.52f, 0.02f) * k, c + new Vector2(-0.52f, 0.02f) * k, w);
                        ui.FillTriangle(c + new Vector2(0, -0.02f) * k, c + new Vector2(0.52f, 0.50f) * k, c + new Vector2(-0.52f, 0.50f) * k, new Vector4(1, 1, 1, 0.5f));
                    }
                    else { ui.FillTriangle(c + new Vector2(0, -0.5f) * k, c + new Vector2(0.5f, 0.05f) * k, c + new Vector2(-0.5f, 0.05f) * k, w); ui.FillRect(new RectF(c.X - 0.16f * k, c.Y + 0.04f * k, 0.32f * k, 0.42f * k), w); }
                    break;
                case "Descend": ui.FillTriangle(c + new Vector2(-0.52f, -0.25f) * k, c + new Vector2(0.52f, -0.25f) * k, c + new Vector2(0, 0.38f) * k, w); break;
                case "Pause":
                    ui.FillRoundedRect(new RectF(c.X - 0.34f * k, c.Y - 0.42f * k, 0.24f * k, 0.84f * k), 0.06f * k, w);
                    ui.FillRoundedRect(new RectF(c.X + 0.10f * k, c.Y - 0.42f * k, 0.24f * k, 0.84f * k), 0.06f * k, w); break;
                case "Chat":
                    ui.FillRoundedRect(new RectF(c.X - 0.5f * k, c.Y - 0.42f * k, k, 0.66f * k), 0.18f * k, w);
                    ui.FillTriangle(c + new Vector2(-0.28f, 0.2f) * k, c + new Vector2(0.06f, 0.2f) * k, c + new Vector2(-0.3f, 0.52f) * k, w); break;
                case "Inventory":
                    ui.StrokeRoundedRect(new RectF(c.X - 0.22f * k, c.Y - 0.52f * k, 0.44f * k, 0.5f * k), 0.2f * k, w);
                    ui.FillRoundedRect(new RectF(c.X - 0.46f * k, c.Y - 0.26f * k, 0.92f * k, 0.76f * k), 0.16f * k, w);
                    ui.FillRoundedRect(new RectF(c.X - 0.2f * k, c.Y + 0.02f * k, 0.4f * k, 0.12f * k), 0.05f * k, new Vector4(0.08f, 0.09f, 0.1f, 0.9f)); break;
                case "PlayerList":
                    for (int i = -1; i <= 1; i += 2)
                    {
                        ui.FillCircle(c + new Vector2(i * 0.26f, -0.2f) * k, 0.19f * k, w);
                        ui.FillRoundedRect(new RectF(c.X + (i * 0.26f - 0.24f) * k, c.Y + 0.06f * k, 0.48f * k, 0.36f * k), 0.16f * k, w);
                    }
                    break;
                case "Call":
                    // beak with sound waves
                    ui.FillTriangle(c + new Vector2(-0.5f, -0.3f) * k, c + new Vector2(-0.5f, 0.3f) * k, c + new Vector2(-0.02f, 0f) * k, w);
                    for (int i = 0; i < 3; i++) { float h = (0.2f + 0.16f * i) * k; ui.FillRoundedRect(new RectF(c.X + (0.1f + 0.17f * i) * k, c.Y - h, 0.08f * k, 2 * h), 0.04f * k, new Vector4(1, 1, 1, 0.9f - 0.22f * i)); }
                    break;
            }
        }

        /// <summary>Compact bars at the top left: the lower corners belong to the thumbs.</summary>
        void DrawPhoneStats(UIRenderer ui, float s)
        {
            var st = _player.Stats;
            float x = PhoneLeft, y = 12 * s, w = 200 * s;
            PhoneBar(ui, s, x, ref y, w, 16, st.Hp / st.MaxHp, new Vector4(0.9f, 0.2f, 0.22f, 1), (int)Math.Ceiling(st.Hp) + " / " + (int)st.MaxHp, st.Hp < st.MaxHp * 0.25f, -1);
            PhoneBar(ui, s, x, ref y, w, 9, st.Stamina / st.MaxStamina, _player.Exhausted ? new Vector4(0.6f, 0.6f, 0.6f, 1) : new Vector4(0.55f, 0.9f, 0.3f, 1), null, _player.Exhausted, (int)ResourceKind.Feathers);
            if (InMatch) return;
            y += 2 * s;
            float third = (w - 16 * s) / 3f, y0 = y;
            PhoneBar(ui, s, x, ref y, third, 7, st.Hunger / 100f, new Vector4(0.95f, 0.6f, 0.2f, 1), null, st.Hunger < 15, (int)ResourceKind.Berries); y = y0;
            PhoneBar(ui, s, x + third + 8 * s, ref y, third, 7, st.Thirst / 100f, new Vector4(0.25f, 0.6f, 1f, 1), null, st.Thirst < 15, (int)ResourceKind.Water); y = y0;
            PhoneBar(ui, s, x + 2 * (third + 8 * s), ref y, third, 7, st.Warmth / 100f, Vector4.Lerp(new Vector4(0.35f, 0.7f, 1f, 1), new Vector4(1f, 0.6f, 0.25f, 1), MathX.Clamp01(st.Warmth / 70f)), null, st.IsCold, -2);
        }

        void PhoneBar(UIRenderer ui, float s, float x, ref float y, float w, float h, float frac, Vector4 col, string value, bool warn, int icon)
        {
            if (warn) col = Vector4.Lerp(col, Vector4.One, 0.4f * (0.5f + 0.5f * (float)Math.Sin(_time * 8)));
            float ic = Math.Max(18f, h + 4f) * s;
            var row = new RectF(x, y, w, ic);
            if (icon >= 0) ItemIcon(ui, (ResourceKind)icon, new RectF(x, y, ic, ic));
            else if (icon == -1) ui.DrawTextShadow("♥", new Vector2(x + ic / 2, y + ic / 2 - ui.LineHeight(20 * s, true) / 2), 20 * s, new Vector4(1f, 0.25f, 0.3f, 1), TextAlign.Center, true, 1f);
            else { ui.FillRoundedRect(new RectF(x + ic / 2 - 2.5f * s, y + 1 * s, 5 * s, 13 * s), 2.5f * s, Vector4.One); ui.FillCircle(new Vector2(x + ic / 2, y + ic - 5 * s), 4.5f * s, col); }
            var bar = new RectF(x + ic + 5 * s, row.Center.Y - h * s / 2, w - ic - 5 * s, h * s);
            ui.FillRoundedRect(bar.Inflate(1.5f * s), bar.H * 0.5f + 1.5f * s, new Vector4(0, 0, 0, 0.45f));
            _gui.Bar(bar, frac, col);
            if (value != null) ui.DrawTextShadow(value, new Vector2(bar.Center.X, bar.Center.Y - ui.LineHeight(12 * s, true) / 2), 12 * s, Vector4.One, TextAlign.Center, true, 1f);
            y += ic + 3 * s;
        }
    }
}
