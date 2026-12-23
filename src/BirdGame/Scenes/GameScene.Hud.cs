using System;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Core;
using BirdGame.Gameplay;
using BirdGame.Rendering;
using BirdGame.UI;
using BirdGame.World;

namespace BirdGame.Scenes
{
    /// <summary>HUD (survival bars, ability, compass, prompts, chat, mic) and overlays (inventory, chat, pause, settings, death).
    /// NOTE: diamonds are never shown here — achievement toasts only say "+N, added to your Shop balance".</summary>
    public sealed partial class GameScene
    {
        Texture2D[] _itemIcons;
        Texture2D _abilityIcon;
        bool _iconsLoaded;

        void LoadIcons()
        {
            _iconsLoaded = true;
            var kinds = (ResourceKind[])Enum.GetValues(typeof(ResourceKind));
            _itemIcons = new Texture2D[kinds.Length];
            foreach (var k in kinds) _itemIcons[(int)k] = Tex.Ui(Engine.Assets, ItemDef.Get(k).Icon);
            _abilityIcon = Tex.Ui(Engine.Assets, _player.Ability.Def.Icon);
        }

        static readonly Vector4[] ItemColors =
        {
            new Vector4(0.8f, 0.15f, 0.25f, 1), new Vector4(0.3f, 0.6f, 1f, 1), new Vector4(0.8f, 0.68f, 0.4f, 1),
            new Vector4(0.6f, 0.4f, 0.18f, 1), new Vector4(0.7f, 0.92f, 1f, 1), new Vector4(0.95f, 0.95f, 0.95f, 1),
        };

        void ItemIcon(UIRenderer ui, ResourceKind k, RectF r)
        {
            var tex = _itemIcons[(int)k];
            if (tex != null) ui.DrawTexture(tex, r, Vector4.One);
            else
            {
                var inner = r.Inflate(-r.W * 0.18f);
                ui.FillRoundedRect(inner, inner.W / 2, ItemColors[(int)k], ItemColors[(int)k] * 0.6f + new Vector4(0, 0, 0, 0.4f));
                ui.DrawText(T(ItemDef.Get(k).NameKey).Substring(0, 1), new Vector2(inner.Center.X, inner.Y + inner.H * 0.15f), inner.H * 0.6f, new Vector4(0, 0, 0, 0.6f), TextAlign.Center, true);
            }
        }

        void DrawLoading()
        {
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            ui.Begin(Engine.Width, Engine.Height);
            if (_loadError == null)
            {
                // Graphics agent's loading screen (map preview, tips, progress). Loading runs in one frame, so the bar shows the start.
                LoadingScreen.Draw(ui, Math.Min(0.9f, _frame * 0.3f), T("menu.loading") + "  " + T("bird." + _birdId), _mapId);
                ui.End();
                return;
            }
            ui.FillRectGradient(new RectF(0, 0, W, H), Theme.Ink, Theme.Ink);
            ui.DrawTextShadow(T(_mapInfo != null ? _mapInfo.NameKey : "hud.forest_valley"), new Vector2(W / 2, H * 0.36f), 56 * s, Vector4.One, TextAlign.Center, true, 3 * s);
            ui.DrawTextShadow(_loadError ?? T("menu.loading"), new Vector2(W / 2, H * 0.36f + 80 * s), 22 * s, _loadError != null ? new Vector4(1, 0.5f, 0.4f, 1) : Gui.TextDim, TextAlign.Center, false, 2 * s);
            ui.DrawTextShadow(T("bird." + _birdId), new Vector2(W / 2, H * 0.36f + 120 * s), 18 * s, Gui.Accent, TextAlign.Center, true, 1.5f * s);
            float t = (float)Engine.TotalTime;
            for (int i = 0; i < 3; i++)
            {
                float a = 0.3f + 0.7f * (0.5f + 0.5f * (float)Math.Sin(t * 5 - i));
                ui.FillRoundedRect(RectF.Centered(new Vector2(W / 2 + (i - 1) * 26 * s, H * 0.62f), 14 * s, 14 * s), 7 * s, new Vector4(1, 1, 1, a));
            }
            UiKit.Footer(ui, W, H, s);
            ui.End();
        }

        void DrawUI(float dt)
        {
            if (!_iconsLoaded) LoadIcons();
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            ui.Begin(Engine.Width, Engine.Height);
            _gui.Begin(dt);
            _gui.Interactive = _overlay != Overlay.None;
            if (_hudVisible && _overlay != Overlay.Dead && _overlay != Overlay.Disconnected && _overlay != Overlay.MatchResult) DrawHud(ui, s, W, H);
            if (_debug) DrawDebug(ui, s);
            if (_bigMap && _overlay == Overlay.None) DrawBigMap(ui, s, W, H);
            if (_showPlayerList && _overlay == Overlay.None) DrawPlayerList(ui, s, W, H);
            switch (_overlay)
            {
                case Overlay.Inventory: DrawInventory(ui, s, W, H); break;
                case Overlay.Chat: DrawChatInput(ui, s, W, H); break;
                case Overlay.Pause: DrawPause(ui, s, W, H); break;
                case Overlay.Settings:
                    UiKit.Dim(ui, W, H, 0.45f);
                    if (_settings.Draw(RectF.Centered(new Vector2(W / 2, H / 2), 1000 * s, 640 * s), dt)) _overlay = Overlay.Pause;
                    break;
                case Overlay.Dead: DrawDeath(ui, s, W, H, dt); break;
                case Overlay.Disconnected: DrawDisconnected(ui, s, W, H); break;
                case Overlay.MatchResult: DrawMatchResult(ui, s, W, H, dt); break;
            }
            _gui.End();
            ui.End();
        }

        // ---------------------------------------------------------------- HUD
        void DrawHud(UIRenderer ui, float s, float W, float H)
        {
            var st = _player.Stats;
            _promptRect = default(RectF); _promptAction = "Interact";
            DrawCombatHud(ui, s, W, H);
            DrawShieldAndFire(ui, s, W, H);
            if (InMatch) DrawFighterTags(ui, s, W, H);
            // ---- minimap (top-left / top-right / off) ----
            var mm = MinimapRect(s, W);
            if (mm.W > 0) DrawMinimap(ui, s, mm, false);
            if (InMatch)
            {
                if (Phone) { DrawPhoneStats(ui, s); DrawTouch(ui, s, W, H); }
                else
                {
                    DrawMatchStats(ui, s, W, H);
                    DrawAbility(ui, s, W, H);
                    DrawCombatButtons(ui, s, W, H, W - 112 * s - 10 * s);
                }
                DrawMatchHud(ui, s, W, H);
                _toasts.Draw(ui, W / 2, H * 0.78f, s);
                DrawChatLog(ui, s, H - 130 * s, false);
                return;
            }
            if (Phone) { DrawPhoneStats(ui, s); DrawTouch(ui, s, W, H); }
            else DrawSurvivalAndButtons(ui, s, W, H);

            // ---- compass + region/clock (top) ----
            if (!Phone) DrawCompass(ui, s, W);
            string info = T(RegionKey(_region)) + "  •  " + Localization.Format("hud.day", _clock.Day) + "  •  " + _clock.ClockText;
            if (Multiplayer) info = Localization.Format("net.players_short", PlayerCountNet) + "  •  " + info;
            // the top-right info column moves below the minimap when the minimap is on the right
            float ry = mm.W > 0 && mm.X > W / 2 ? mm.Bottom + 26 * s : 12 * s;
            ui.DrawTextShadow(info, new Vector2(Phone ? PhoneRight : W - 16 * s, Phone ? PhoneMapRect(s).Bottom + 4 * s : ry), 16 * s, Vector4.One, TextAlign.Right, true, 1.5f * s);
            if (_voiceActive)
            {
                var mr = new RectF(W - 170 * s, ry + 28 * s, 154 * s, 28 * s);
                ui.FillRoundedRect(mr, 14 * s, new Vector4(0.6f, 0.08f, 0.08f, 0.85f));
                ui.FillRoundedRect(new RectF(mr.X + 8 * s, mr.Y + 8 * s, 12 * s, 12 * s), 6 * s, new Vector4(1, 0.3f, 0.3f, 0.6f + 0.4f * (float)Math.Sin(_time * 8)));
                ui.DrawText(T("hud.voice_on"), new Vector2(mr.X + 28 * s, mr.Y + 5 * s), 14 * s, Vector4.One, TextAlign.Left, true);
                var lv = new RectF(mr.X + 74 * s, mr.Y + 9 * s, 70 * s, 10 * s);
                ui.FillRoundedRect(lv, 5 * s, new Vector4(0, 0, 0, 0.5f));
                ui.FillRoundedRect(new RectF(lv.X, lv.Y, Math.Max(lv.H, lv.W * MathX.Clamp01(_micLevel)), lv.H), 5 * s, _micLevel > 0.55f ? new Vector4(1f, 0.85f, 0.3f, 1) : new Vector4(0.4f, 1f, 0.5f, 1));
            }
            if (_savedToast > 0) ui.DrawTextShadow(T("menu.saved"), new Vector2(W - 16 * s, ry + 62 * s), 15 * s, new Vector4(0.7f, 1f, 0.7f, MathX.Clamp01(_savedToast)), TextAlign.Right, true, 1f);

            // ---- region toast ----
            if (_regionToast > 0)
            {
                float a = MathX.Clamp01(Math.Min(_regionToast, 4.5f - _regionToast) * 1.5f);
                ui.DrawTextShadow(T(_mapInfo != null ? _mapInfo.NameKey : "hud.forest_valley").ToUpperInvariant(), new Vector2(W / 2, 64 * s), 16 * s, new Vector4(0.85f, 0.92f, 1f, a), TextAlign.Center, true, 1.5f * s);
                ui.DrawTextShadow(T(RegionKey(_region)).ToUpperInvariant(), new Vector2(W / 2, 84 * s), 40 * s, new Vector4(1, 1, 1, a), TextAlign.Center, true, 3 * s);
            }
            _toasts.Draw(ui, W / 2, 140 * s, s);

            // ---- Sharp Sight markers ----
            if (_species.Passive == PassiveKind.SharpSight) DrawSharpSightMarkers(ui, s, W, H);

            // ---- interaction prompt + warnings ----
            string prompt = null;
            if (_nearItem >= 0) prompt = Localization.Format("hud.press_e_pick", T(ItemDef.Get(_items.Points[_nearItem].Spawn.Kind).NameKey));
            else if (_nearWater) prompt = T("hud.press_e_drink");
            else if (_onIce) prompt = T("hud.press_e_ice");
            else if (_nearSea) prompt = T("hud.sea_water");
            if (prompt != null)
            {
                if (Phone) prompt = PhoneText(prompt);
                var m = ui.MeasureText(prompt, 17 * s, true);
                var pr = RectF.Centered(new Vector2(W / 2, H * 0.7f), m.X + 40 * s, 40 * s);
                if (Phone && !_nearSea) { pr = pr.Inflate(6 * s); _promptRect = pr; }
                Theme.Surface(ui, pr, 1f, 10f);
                if (_promptRect.W > 0) Theme.Frame(ui, pr, 10 * s, 1.5f * s, Theme.Accent);
                ui.DrawTextShadow(prompt, new Vector2(W / 2, pr.Center.Y - m.Y / 2), 17 * s, Theme.Text, TextAlign.Center, true, 1.5f * s);
            }
            float wy = H * 0.7f - 50 * s;
            float blink = 0.6f + 0.4f * (float)Math.Sin(_time * 5);
            if (st.IsCold) { ui.DrawTextShadow(T("hud.cold"), new Vector2(W / 2, wy), 18 * s, new Vector4(0.6f, 0.85f, 1f, blink), TextAlign.Center, true, 1.5f * s); wy -= 26 * s; }
            if (st.IsStarving) { ui.DrawTextShadow(T("hud.starving"), new Vector2(W / 2, wy), 18 * s, new Vector4(1f, 0.6f, 0.3f, blink), TextAlign.Center, true, 1.5f * s); wy -= 26 * s; }
            if (st.IsDehydrated) { ui.DrawTextShadow(T("hud.dehydrated"), new Vector2(W / 2, wy), 18 * s, new Vector4(0.5f, 0.75f, 1f, blink), TextAlign.Center, true, 1.5f * s); }

            // ---- chat log (left) ----
            DrawChatLog(ui, s, H, false);

            // ---- controls hint (first seconds) ----
            if (_hintTimer > 0 && _overlay == Overlay.None)
            {
                float a = MathX.Clamp01(_hintTimer);
                string hint = T(Phone ? "hud.touch_hint" : _species.CanFly ? "hud.controls_hint" : "hud.controls_hint_ground");
                string wrapped = ui.Wrap(hint, 14 * s, 330 * s);
                var sz = ui.MeasureText(wrapped, 14 * s);
                float hy = Phone ? 104 * s : mm.W > 0 && mm.X < W / 2 ? mm.Bottom + 28 * s : 16 * s;
                var hr = new RectF(Phone ? PhoneLeft : 16 * s, hy, sz.X + 24 * s, sz.Y + 16 * s);
                Theme.Surface(ui, hr, 0.8f * a, 8f);
                ui.DrawTextShadow(wrapped, new Vector2(hr.X + 12 * s, hr.Y + 8 * s), 14 * s, new Vector4(1, 1, 1, a), TextAlign.Left, false, 1f);
            }
        }

        /// <summary>PC: survival bars bottom left, ability and combat buttons bottom right.</summary>
        void DrawSurvivalAndButtons(UIRenderer ui, float s, float W, float H)
        {
            var st = _player.Stats;
            var panel = new RectF(16 * s, H - 198 * s, 272 * s, 182 * s);
            Theme.Surface(ui, panel, 0.78f);
            float y = panel.Y + 12 * s;
            StatRow(ui, s, panel.X + 14 * s, ref y, -1, st.Hp / st.MaxHp, new Vector4(0.9f, 0.2f, 0.22f, 1), T("stat.hp"), ((int)Math.Ceiling(st.Hp)) + "/" + (int)st.MaxHp, st.Hp < st.MaxHp * 0.25f);
            StatRow(ui, s, panel.X + 14 * s, ref y, (int)ResourceKind.Berries, st.Hunger / 100f, new Vector4(0.95f, 0.6f, 0.2f, 1), T("stat.hunger"), ((int)st.Hunger) + "%", st.Hunger < 15);
            StatRow(ui, s, panel.X + 14 * s, ref y, (int)ResourceKind.Water, st.Thirst / 100f, new Vector4(0.25f, 0.6f, 1f, 1), T("stat.thirst"), ((int)st.Thirst) + "%", st.Thirst < 15);
            StatRow(ui, s, panel.X + 14 * s, ref y, (int)ResourceKind.Feathers, st.Stamina / st.MaxStamina, _player.Exhausted ? new Vector4(0.6f, 0.6f, 0.6f, 1) : new Vector4(0.55f, 0.9f, 0.3f, 1), T("stat.stamina"), _player.Exhausted ? T("hud.tired") : ((int)st.Stamina).ToString(), _player.Exhausted);
            var warmCol = Vector4.Lerp(new Vector4(0.35f, 0.7f, 1f, 1), new Vector4(1f, 0.6f, 0.25f, 1), MathX.Clamp01(st.Warmth / 70f));
            string trend = st.TargetWarmth > st.Warmth + 1 ? " ▲" : st.TargetWarmth < st.Warmth - 1 ? " ▼" : "";
            string wl = st.IsFreezing ? T("hud.freezing") : st.IsCold ? T("hud.cold_short") : st.Warmth < 50 ? T("hud.cool") : T("hud.warm");
            StatRow(ui, s, panel.X + 14 * s, ref y, -2, st.Warmth / 100f, warmCol, T("stat.temperature"), wl + trend, st.IsCold);

            // ---- ability + combat buttons (bottom-right) ----
            DrawAbility(ui, s, W, H);
            DrawCombatButtons(ui, s, W, H, W - 112 * s - 10 * s);
        }

        /// <summary>Spawn protection as a small timer above the bars; a warning while the bird burns.</summary>
        void DrawShieldAndFire(UIRenderer ui, float s, float W, float H)
        {
            if (_player.BurnTime > 0f && !_player.Stats.IsDead)
            {
                string warn = T("hud.lava");
                var box = RectF.Centered(new Vector2(W / 2, H * 0.27f), ui.MeasureText(warn, 24 * s, true).X + 48 * s, 48 * s);
                Theme.Surface(ui, box, 0.95f, 8f);
                ui.DrawText(warn, new Vector2(W / 2, box.Center.Y - ui.LineHeight(24 * s, true) / 2), 24 * s, new Vector4(1f, 0.55f + 0.2f * (float)Math.Sin(_time * 14f), 0.25f, 1f), TextAlign.Center, true);
            }
            float left = _combat.IFrames;
            if (left < 0.45f || _combat.Dodging || _player.Stats.IsDead) return; // hits and dodges only give a blink of it
            string text = T("hud.protected") + "  " + left.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            var r = new RectF(Phone ? PhoneLeft + 216 * s : 16 * s, Phone ? 12 * s : H - (InMatch ? 176 : 238) * s, ui.MeasureText(text, 13.5f * s, true).X + 48 * s, 32 * s);
            Theme.Surface(ui, r, 0.9f, 8f);
            // shield: a square top on a pointed bottom
            var c = new Vector2(r.X + 20 * s, r.Center.Y);
            var col = Theme.Diamond;
            ui.FillRoundedRect(new RectF(c.X - 7 * s, c.Y - 8 * s, 14 * s, 9 * s), 2 * s, col);
            ui.FillTriangle(c + new Vector2(-7, 0) * s, c + new Vector2(7, 0) * s, c + new Vector2(0, 9) * s, col);
            ui.DrawText(text, new Vector2(r.X + 36 * s, r.Center.Y - ui.LineHeight(13.5f * s, true) / 2), 13.5f * s, Theme.Text, TextAlign.Left, true);
            ui.FillRect(new RectF(r.X + 8 * s, r.Bottom - 2 * s, (r.W - 16 * s) * MathX.Clamp01(left / 3f), 2 * s), col);
        }

        void StatRow(UIRenderer ui, float s, float x, ref float y, int icon, float frac, Vector4 color, string label, string value, bool warn)
        {
            var ir = new RectF(x, y, 26 * s, 26 * s);
            if (icon >= 0) ItemIcon(ui, (ResourceKind)icon, ir);
            else if (icon == -1) ui.DrawTextShadow("♥", new Vector2(ir.Center.X, ir.Y - 1 * s), 26 * s, new Vector4(1f, 0.25f, 0.3f, 1), TextAlign.Center, true, 1.5f * s);
            else
            {
                // thermometer
                ui.FillRoundedRect(new RectF(ir.Center.X - 3.5f * s, ir.Y + 2 * s, 7 * s, 18 * s), 3.5f * s, new Vector4(0.9f, 0.95f, 1f, 1));
                ui.FillRoundedRect(RectF.Centered(new Vector2(ir.Center.X, ir.Bottom - 6 * s), 12 * s, 12 * s), 6 * s, color);
                ui.FillRect(new RectF(ir.Center.X - 1.5f * s, ir.Y + 20 * s - 14 * s * MathX.Clamp01(frac), 3 * s, 14 * s * MathX.Clamp01(frac)), color);
            }
            float bx = x + 36 * s, bw = 208 * s;
            var c = warn ? Vector4.Lerp(color, new Vector4(1, 1, 1, 1), 0.35f * (0.5f + 0.5f * (float)Math.Sin(_time * 8))) : color;
            ui.DrawTextShadow(label, new Vector2(bx, y + 1 * s), 12.5f * s, Theme.Dim, TextAlign.Left, false, 1f);
            ui.DrawTextShadow(value, new Vector2(bx + bw, y + 1 * s), 12.5f * s, warn ? c : Theme.Text, TextAlign.Right, true, 1f);
            _gui.Bar(new RectF(bx, y + 19 * s, bw, 5 * s), frac, c);
            y += 32 * s;
        }

        void DrawAbility(UIRenderer ui, float s, float W, float H)
        {
            DrawSecondAbility(ui, s, W, H);
            var ab = _player.Ability;
            var r = new RectF(W - 112 * s, H - 124 * s, 88 * s, 88 * s);
            bool ready = ab.IsReady;
            if (ab.IsActive) ui.FillRoundedRect(r.Inflate(6 * s), 16 * s, new Vector4(1f, 0.85f, 0.3f, 0.5f + 0.4f * (float)Math.Sin(_time * 10)));
            Theme.Surface(ui, r, 1f, 12f);
            if (_abilityIcon != null) ui.DrawTexture(_abilityIcon, r.Inflate(-6 * s), ready ? Vector4.One : new Vector4(0.5f, 0.5f, 0.55f, 1));
            else ui.DrawTextShadow(T(_species.AbilityKey).Substring(0, 1), new Vector2(r.Center.X, r.Y + 18 * s), 44 * s, Vector4.One, TextAlign.Center, true, 2 * s);
            if (!ready)
            {
                float f = 1f - ab.CooldownFraction;
                ui.FillRect(new RectF(r.X + 3 * s, r.Y + 3 * s, r.W - 6 * s, (r.H - 6 * s) * f), new Vector4(0, 0, 0, 0.55f));
                ui.DrawTextShadow(Math.Ceiling(ab.CooldownRemaining).ToString(), new Vector2(r.Center.X, r.Center.Y - 16 * s), 28 * s, Vector4.One, TextAlign.Center, true, 2 * s);
            }
            if (ready) Theme.Frame(ui, r, 12 * s, 2 * s, Theme.Accent);
            var key = new RectF(r.X - 10 * s, r.Y - 10 * s, 28 * s, 28 * s);
            ui.FillRoundedRect(key, 6 * s, Theme.Text);
            ui.DrawText(SettingsPanel.KeyName(Engine.Settings.Controls.KeyBindings["Ability"]), new Vector2(key.Center.X, key.Y + 5 * s), 15 * s, new Vector4(0.08f, 0.09f, 0.1f, 1), TextAlign.Center, true);
            ui.DrawTextShadow(T(_species.AbilityKey), new Vector2(r.Center.X, r.Bottom + 6 * s), 14 * s, ready ? Gui.Accent : Gui.TextDim, TextAlign.Center, true, 1f);
            if (ab.IsActive && ab.Def.Duration > 0.5f)
            {
                var bar = new RectF(r.X, r.Y - 18 * s, r.W, 8 * s);
                ui.FillRoundedRect(bar, 4 * s, new Vector4(0, 0, 0, 0.5f));
                ui.FillRoundedRect(new RectF(bar.X, bar.Y, bar.W * ab.ActiveRemaining / ab.Def.Duration, bar.H), 4 * s, new Vector4(1f, 0.85f, 0.3f, 1));
            }
        }

        Texture2D _secondIcon;

        /// <summary>Hummingbird: the second ability (Vampire Drain, key E) above the main one.</summary>
        void DrawSecondAbility(UIRenderer ui, float s, float W, float H)
        {
            if (!HasDrain) return;
            if (_drain == null) _drain = new VampireDrain();
            var ab = _drain.Ability;
            if (_secondIcon == null) _secondIcon = Tex.Ui(Engine.Assets, ab.Def.Icon);
            var r = new RectF(W - 100 * s, H - 230 * s, 64 * s, 64 * s);
            bool ready = ab.IsReady;
            if (_drain.Active) ui.FillRoundedRect(r.Inflate(5 * s), 14 * s, new Vector4(1f, 0.2f, 0.25f, 0.5f + 0.4f * (float)Math.Sin(_time * 10)));
            Theme.Surface(ui, r, 1f, 10f);
            if (_secondIcon != null) ui.DrawTexture(_secondIcon, r.Inflate(-5 * s), ready ? Vector4.One : new Vector4(0.5f, 0.5f, 0.55f, 1));
            if (!ready && !_drain.Active)
            {
                ui.FillRect(new RectF(r.X + 3 * s, r.Y + 3 * s, r.W - 6 * s, (r.H - 6 * s) * (1f - ab.CooldownFraction)), new Vector4(0, 0, 0, 0.55f));
                ui.DrawTextShadow(Math.Ceiling(ab.CooldownRemaining).ToString(), new Vector2(r.Center.X, r.Center.Y - 12 * s), 22 * s, Vector4.One, TextAlign.Center, true, 2 * s);
            }
            if (_drain.Active)
            {
                var bar = new RectF(r.X, r.Y - 14 * s, r.W, 6 * s);
                ui.FillRoundedRect(bar, 3 * s, new Vector4(0, 0, 0, 0.5f));
                ui.FillRoundedRect(new RectF(bar.X, bar.Y, bar.W * ab.ActiveRemaining / ab.Def.Duration, bar.H), 3 * s, new Vector4(1f, 0.25f, 0.3f, 1));
            }
            if (ready) Theme.Frame(ui, r, 10 * s, 2 * s, Theme.Bad);
            var key = new RectF(r.X - 9 * s, r.Y - 9 * s, 24 * s, 24 * s);
            ui.FillRoundedRect(key, 5 * s, Theme.Text);
            ui.DrawText(SettingsPanel.KeyName(Engine.Settings.Controls.KeyBindings["Interact"]), new Vector2(key.Center.X, key.Y + 4 * s), 13 * s, new Vector4(0.08f, 0.09f, 0.1f, 1), TextAlign.Center, true);
            ui.DrawTextShadow(T("ability.vampire_drain"), new Vector2(r.Center.X, r.Bottom + 4 * s), 12 * s, ready ? new Vector4(1f, 0.55f, 0.6f, 1) : Gui.TextDim, TextAlign.Center, true, 1f);
        }

        void DrawCompass(UIRenderer ui, float s, float W)
        {
            var r = new RectF(W / 2 - 190 * s, 12 * s, 380 * s, 30 * s);
            Theme.Surface(ui, r, 0.7f, 15f);
            ui.PushClip(r.Inflate(-6 * s));
            float heading = -_tpc.Yaw * MathX.Rad2Deg; // clockwise degrees, 0 = north (+Z)
            string[] names = { T("hud.n"), T("hud.ne"), T("hud.e"), T("hud.se"), T("hud.s"), T("hud.sw"), T("hud.w"), T("hud.nw") };
            for (int i = 0; i < 8; i++)
            {
                float deg = i * 45f;
                float d = deg - heading;
                while (d > 180) d -= 360; while (d < -180) d += 360;
                if (Math.Abs(d) > 95) continue;
                float x = r.Center.X + d * 1.9f * s;
                bool major = i % 2 == 0;
                ui.DrawText(names[i], new Vector2(x, r.Y + (major ? 4 : 7) * s), (major ? 17 : 12) * s, major ? (i == 0 ? new Vector4(1f, 0.45f, 0.35f, 1) : Vector4.One) : Gui.TextDim, TextAlign.Center, major);
            }
            // nest marker
            Vector3 toNest = _nestPos - _player.Position;
            if (new Vector2(toNest.X, toNest.Z).Length() > 15f)
            {
                float nestDeg = -(float)Math.Atan2(toNest.X, toNest.Z) * MathX.Rad2Deg;
                float d = nestDeg - heading; while (d > 180) d -= 360; while (d < -180) d += 360;
                if (Math.Abs(d) < 95) ui.FillRoundedRect(RectF.Centered(new Vector2(r.Center.X + d * 2f * s, r.Bottom - 5 * s), 8 * s, 8 * s), 4 * s, new Vector4(1f, 0.85f, 0.3f, 1));
            }
            ui.PopClip();
            ui.FillRect(new RectF(r.Center.X - 1 * s, r.Y - 2 * s, 2 * s, 6 * s), Gui.Accent);
        }

        bool Project(Vector3 p, float W, float H, out Vector2 screen)
        {
            var clip = Vector4.Transform(new Vector4(p, 1), _cam.View * _cam.Projection);
            screen = Vector2.Zero;
            if (clip.W <= 0.1f) return false;
            float x = clip.X / clip.W, y = clip.Y / clip.W;
            if (x < -1 || x > 1 || y < -1 || y > 1) return false;
            screen = new Vector2((x * 0.5f + 0.5f) * W, (1f - (y * 0.5f + 0.5f)) * H);
            return true;
        }

        void DrawSharpSightMarkers(UIRenderer ui, float s, float W, float H)
        {
            var pp = _player.Position;
            int shown = 0;
            // no markers under the minimap and the line below it, nor on the bars and buttons at the bottom
            var mm = MinimapRect(s, W);
            var keepOut = new RectF(mm.X - 20 * s, 0, mm.W > 0 ? mm.W + 40 * s : 0, mm.Bottom + 76 * s);
            foreach (var pt in _items.Points)
            {
                if (!pt.Active) continue;
                float d = Vector3.Distance(pt.Spawn.Position, pp);
                if (d > 60f || d < 4f) continue;
                Vector2 sc;
                if (!Project(pt.Spawn.Position + Vector3.UnitY * 0.6f, W, H, out sc)) continue;
                if (keepOut.Contains(sc) || sc.Y < 60 * s || (sc.Y > H - 220 * s && (sc.X < 310 * s || sc.X > W - 270 * s))) continue;
                var r = RectF.Centered(sc, 30 * s, 30 * s);
                ui.FillRoundedRect(r.Inflate(3 * s), 18 * s, new Vector4(1f, 0.85f, 0.3f, 0.75f));
                ui.FillRoundedRect(r, 15 * s, Theme.GlassStrong);
                ItemIcon(ui, pt.Spawn.Kind, r.Inflate(-3 * s));
                ui.DrawTextShadow(((int)d) + " m", new Vector2(sc.X, r.Bottom + 3 * s), 12 * s, Vector4.One, TextAlign.Center, true, 1f);
                if (++shown >= 12) break;
            }
        }

        void DrawDebug(UIRenderer ui, float s)
        {
            var r = Engine.Renderer;
            var p = _player.Position;
            string txt = "FPS " + Engine.Fps.ToString("0") + "   draw calls " + r.DrawCalls + "   tris " + r.Triangles + "\n" +
                         "pos " + p.X.ToString("0.0") + ", " + p.Y.ToString("0.0") + ", " + p.Z.ToString("0.0") + "   state " + _player.State + "   speed " + (_player.Airborne ? _player.AirSpeed : _player.HorizontalSpeed).ToString("0.0") + "\n" +
                         "NPC drawn " + _npcDraw.Count + "/" + _npcs.Birds.Count + "  fleeing " + _npcs.FleeingCount + "  curious " + _npcs.CountInState(NpcState.Curious) + "\n" +
                         "time " + _clock.TimeOfDay.ToString("0.000") + "  warmth->" + _player.Stats.TargetWarmth.ToString("0") + "  " + Engine.GpuRenderer;
            txt += "\nmap " + _mapId + "  hostile " + _npcs.AttackingCount + "  KOs " + _knockouts + (Multiplayer ? "  players " + PlayerCountNet + (_client != null ? "  rtt " + _client.RttMs + " ms" : "  host") : "");
            var mm = MinimapRect(s, Engine.Width);
            float dy = mm.W > 0 && mm.X < Engine.Width / 2 ? mm.Bottom + 8 * s : 86 * s;
            ui.FillRect(new RectF(8 * s, dy, 560 * s, 100 * s), new Vector4(0, 0, 0, 0.5f));
            ui.DrawText(txt, new Vector2(14 * s, dy + 4 * s), 13 * s, new Vector4(0.8f, 1f, 0.8f, 1));
        }

        // ---------------------------------------------------------------- Chat
        void DrawChatLog(UIRenderer ui, float s, float H, bool open)
        {
            if (GameArgs.Current.Get("quiet") == "1") return;
            var msgs = _session.Messages;
            int maxLines = open ? 10 : 5;
            float y = H - (Phone && !open ? 215 : Phone ? 365 : 280) * s, x = Phone ? PhoneLeft : 16 * s, fs = 14 * s;
            if (Phone && !open) maxLines = 3;
            int start = Math.Max(0, msgs.Count - maxLines);
            for (int i = msgs.Count - 1; i >= start; i--)
            {
                var m = msgs[i];
                float age = (float)(_time - m.Time);
                float a = open ? 1f : MathX.Clamp01((14f - age) / 2f);
                if (a <= 0) continue;
                string line = ui.Wrap(m.System ? m.Text : m.Sender + ": " + m.Text, fs, 420 * s);
                var size = ui.MeasureText(line, fs);
                y -= size.Y + 10 * s;
                if (open && y < H - (Phone ? 575 : 520) * s) break;
                if (!open) ui.FillRoundedRect(new RectF(x, y, size.X + 20 * s, size.Y + 7 * s), 6 * s, new Vector4(0.043f, 0.052f, 0.062f, 0.62f * a));
                ui.DrawTextShadow(line, new Vector2(x + 10 * s, y + 3 * s), fs, Theme.Alpha(m.System ? Theme.Dim : Theme.Text, a), TextAlign.Left, false, 1f);
            }
        }

        void DrawChatInput(UIRenderer ui, float s, float W, float H)
        {
            float cx = Phone ? PhoneLeft : 12 * s, up = Phone ? 70 * s : 0f; // phones: higher, the keyboard is below
            var box = new RectF(cx, H - 570 * s - up, 548 * s, 300 * s);
            Theme.Surface(ui, box);
            ui.DrawTextShadow(T("chat.title"), new Vector2(box.X + 10 * s, box.Y + 6 * s), 16 * s, Gui.Accent, TextAlign.Left, true, 1f);
            ui.DrawTextShadow(T(Multiplayer ? "net.chat_online" : "net.chat_local"), new Vector2(box.X + 10 * s, box.Y + 28 * s), 12 * s, Gui.TextDim, TextAlign.Left, false, 1f);
            DrawChatLog(ui, s, H, true);
            var field = new RectF(cx, H - 262 * s - up, 548 * s, 38 * s);
            _gui.FocusedTextField = "chat";
            bool enter = _gui.TextField(field, "chat", ref _chatText, T("chat.placeholder"));
            if (Phone && _gui.Button(new RectF(field.Right + 10 * s, field.Y, 130 * s, 38 * s), T("touch.send"), ButtonStyle.Green)) enter = true;
            if (Phone && _gui.Button(new RectF(field.Right + 10 * s, box.Y, 130 * s, 38 * s), T("touch.close"))) CloseOverlay();
            if (!Phone) ui.DrawTextShadow(T("chat.hint"), new Vector2(field.X, field.Bottom + 4 * s), 12 * s, Gui.TextDim, TextAlign.Left, false, 1f);
            if (enter)
            {
                if (!string.IsNullOrWhiteSpace(_chatText))
                {
                    if (_server != null) _server.HostChat(_chatText);       // comes back through _server.NewChat
                    else if (_client != null) _client.SendChat(_chatText);  // comes back from the host
                    else _session.SendChat(_chatText, _time);
                    Engine.Audio.PlayUI("ui/chat_message");
                }
                _chatText = "";
                CloseOverlay();
            }
        }

        // ---------------------------------------------------------------- Inventory
        void DrawInventory(UIRenderer ui, float s, float W, float H)
        {
            UiKit.Dim(ui, W, H, 0.35f);
            var panel = RectF.Centered(new Vector2(W / 2, H / 2), 640 * s, 500 * s);
            _gui.Panel(panel, T("inv.title"));
            float slot = 112 * s, gap = 12 * s;
            float gx = panel.X + (panel.W - (4 * slot + 3 * gap)) / 2, gy = panel.Y + 62 * s;
            int hover = -1;
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                var r = new RectF(gx + (i % 4) * (slot + gap), gy + (i / 4) * (slot + gap), slot, slot);
                bool h = r.Contains(Engine.Input.MousePosition);
                if (h) hover = i;
                Theme.Card(ui, r, h ? 1f : 0f, 0f);
                var it = _inv.Slots[i];
                if (it == null) continue;
                ItemIcon(ui, it.Kind, r.Inflate(-18 * s).Offset(0, -8 * s));
                ui.DrawTextShadow(T(ItemDef.Get(it.Kind).NameKey), new Vector2(r.Center.X, r.Bottom - 24 * s), 13 * s, Vector4.One, TextAlign.Center, true, 1f);
                ui.DrawTextShadow("x" + it.Count, new Vector2(r.Right - 8 * s, r.Y + 6 * s), 17 * s, Gui.Accent, TextAlign.Right, true, 1.5f * s);
                if (h && Engine.Input.MouseReleased(0)) UseInventorySlot(i);
            }
            float ty = gy + 3 * (slot + gap) + 4 * s;
            if (hover >= 0 && _inv.Slots[hover] != null)
            {
                var d = ItemDef.Get(_inv.Slots[hover].Kind);
                ui.DrawTextShadow(T(d.NameKey) + ":  " + EffectText(d), new Vector2(panel.Center.X, ty), 16 * s, Gui.Accent, TextAlign.Center, true, 1f);
            }
            else ui.DrawTextShadow(T(_inv.TotalItems == 0 ? "inv.empty_hint" : "inv.use"), new Vector2(panel.Center.X, ty), 15 * s, Gui.TextDim, TextAlign.Center, false, 1f);
            if (Phone) { if (_gui.Button(new RectF(panel.Right - 150 * s, panel.Y + 12 * s, 134 * s, 40 * s), T("touch.close"))) CloseOverlay(); }
            else ui.DrawTextShadow(T("inv.close_hint"), new Vector2(panel.Center.X, panel.Bottom - 26 * s), 13 * s, Gui.TextDim, TextAlign.Center, false, 1f);
        }

        string EffectText(ItemDef d)
        {
            if (!d.Consumable) return T("inv.feathers_effect");
            var parts = new System.Collections.Generic.List<string>();
            if (d.Food != 0) parts.Add(Fmt(d.Food) + " " + T("stat.hunger").ToLowerInvariant());
            if (d.Water != 0) parts.Add(Fmt(d.Water) + " " + T("stat.thirst").ToLowerInvariant());
            if (d.Warmth != 0) parts.Add(Fmt(d.Warmth) + " " + T("stat.temperature").ToLowerInvariant());
            return string.Join(", ", parts.ToArray());
        }

        static string Fmt(float v) { return (v > 0 ? "+" : "") + v.ToString("0"); }

        // ---------------------------------------------------------------- Pause / death
        void DrawPause(UIRenderer ui, float s, float W, float H)
        {
            UiKit.Dim(ui, W, H, 0.5f);
            var panel = RectF.Centered(new Vector2(W / 2 - (Phone ? 0 : 170 * s), H / 2), 400 * s, 380 * s);
            _gui.Panel(panel, T("menu.paused"));
            float x = panel.X + 30 * s, w = panel.W - 60 * s, y = panel.Y + 70 * s;
            if (_gui.Button(new RectF(x, y, w, 58 * s), T("menu.resume"), ButtonStyle.Green)) CloseOverlay();
            y += 72 * s;
            if (_gui.Button(new RectF(x, y, w, 58 * s), T("menu.settings"))) OpenOverlay(Overlay.Settings);
            y += 72 * s;
            if (InMatch)
            {
                if (_gui.Button(new RectF(x, y, w, 58 * s), T(Multiplayer ? "match.leave_server" : "match.leave"), ButtonStyle.Red, true, 18)) LeaveMatch();
                if (MatchSt.Running && MeInRound) ui.DrawTextShadow(T("match.leave_warning"), new Vector2(panel.Center.X, panel.Bottom - 36 * s), 13 * s, new Vector4(1f, 0.7f, 0.6f, 1), TextAlign.Center, false, 1f);
            }
            else if (_gui.Button(new RectF(x, y, w, 58 * s), T("menu.save_and_quit"), ButtonStyle.Red, true, 18))
            {
                SaveNow(false);
                GameApp.Go("menu");
            }
            if (!InMatch) ui.DrawTextShadow(Localization.Format("pause.autosave", (int)AutosaveInterval / 60), new Vector2(panel.Center.X, panel.Bottom - 36 * s), 13 * s, Gui.TextDim, TextAlign.Center, false, 1f);

            if (Phone) return;
            // controls help
            var help = new RectF(panel.Right + 20 * s, panel.Y, 340 * s, 380 * s);
            _gui.Panel(help, T("pause.controls"));
            string[] acts = { "MoveForward", "Fly", "Descend", "Sprint", "Ability", "Interact", "Call", "Inventory", "Chat", "Voice" };
            float hy = help.Y + 58 * s;
            foreach (var a in acts)
            {
                string k; Engine.Settings.Controls.KeyBindings.TryGetValue(a, out k);
                string keyText = a == "MoveForward" ? "WASD" : SettingsPanel.KeyName(k);
                string label = a == "MoveForward" ? T("pause.move") : T("action." + a);
                ui.DrawTextShadow(label, new Vector2(help.X + 18 * s, hy), 14 * s, Vector4.One, TextAlign.Left, false, 1f);
                ui.DrawTextShadow(keyText, new Vector2(help.Right - 18 * s, hy), 14 * s, Gui.Accent, TextAlign.Right, true, 1f);
                hy += 29 * s;
            }
            ui.DrawTextShadow(T("pause.mouse"), new Vector2(help.X + 18 * s, hy), 13 * s, Gui.TextDim, TextAlign.Left, false, 1f);
        }

        void DrawDeath(UIRenderer ui, float s, float W, float H, float dt)
        {
            _deathTime += dt;
            float a = MathX.Clamp01(_deathTime / 1.2f);
            ui.FillRectGradient(new RectF(0, 0, W, H), new Vector4(0.25f, 0.02f, 0.02f, 0.55f * a), new Vector4(0.05f, 0, 0, 0.8f * a));
            ui.DrawTextShadow(T("menu.died"), new Vector2(W / 2, H * 0.3f), 54 * s, new Vector4(1f, 0.85f, 0.8f, a), TextAlign.Center, true, 3 * s);
            ui.DrawTextShadow(_deathCause ?? "", new Vector2(W / 2, H * 0.3f + 76 * s), 22 * s, new Vector4(1, 1, 1, a), TextAlign.Center, false, 2 * s);
            ui.DrawTextShadow(T("death.penalty"), new Vector2(W / 2, H * 0.3f + 112 * s), 16 * s, new Vector4(1f, 0.8f, 0.6f, a), TextAlign.Center, false, 1.5f * s);
            if (_deathTime > 1f && _gui.Button(RectF.Centered(new Vector2(W / 2, H * 0.62f), 380 * s, 64 * s), T("menu.respawn"), ButtonStyle.Green, true, 22)) Respawn();
            if (_deathTime > 1f && _gui.Button(RectF.Centered(new Vector2(W / 2, H * 0.62f + 80 * s), 380 * s, 50 * s), T("menu.quit_to_menu"), ButtonStyle.Grey, true, 18))
            {
                Respawn();
                GameApp.Go("menu");
            }
        }
    }
}
