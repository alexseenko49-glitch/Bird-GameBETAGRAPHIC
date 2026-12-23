using System;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Content.Cases;
using BirdGame.Core;
using BirdGame.Gameplay;
using BirdGame.Rendering;
using BirdGame.UI;

namespace BirdGame.Scenes
{
    /// <summary>BIRD SELECTION: cards with rendered portraits, a large turning 3D bird, stats and abilities, START / BUY / BACK.
    /// Mouse, arrow keys (4 columns), Enter, Esc.</summary>
    public sealed class BirdSelectScene : Scene
    {
        MenuStage _stage;
        Gui _gui;
        int _index;
        Texture2D[] _abilityIcons = new Texture2D[BirdSpecies.PlayableIds.Length];

        /// <summary>BACK goes to the map selection (Local Mode), the host settings (creating a server) or the server browser (joining).</summary>
        static string BackScene { get { var n = GameApp.Instance.Net; return n == null ? "mapselect" : n.Host ? "host" : "servers"; } }
        bool _dragging;
        const int Cols = 4;
        readonly float[] _hover = new float[BirdSpecies.PlayableIds.Length];

        public override void Enter()
        {
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            _stage = new MenuStage(Engine) { ScreenOffset = 0.10f, ScreenRise = 0.02f, Zoom = 0.92f };
            _index = Math.Max(0, Array.IndexOf(BirdSpecies.PlayableIds, GameApp.Instance.SelectedBird));
            Select(_index, false);
            Engine.Input.CursorLocked = false;
            Engine.Audio.PlayMusic("music/main_menu", 2f);
            int i = 0;
            foreach (var id in BirdSpecies.PlayableIds)
                _abilityIcons[i++] = Tex.Ui(Engine.Assets, AbilityDef.Get(BirdSpecies.Get(id).Ability).Icon);
        }

        public override void Exit() { if (_stage != null) _stage.Dispose(); }

        void Select(int i, bool sound)
        {
            _index = (i + BirdSpecies.PlayableIds.Length) % BirdSpecies.PlayableIds.Length;
            string id = BirdSpecies.PlayableIds[_index];
            var app = GameApp.Instance;
            app.SelectedBird = id;
            _stage.SetBird(id, ShopService.AppearanceFor(app.Profile, id));
            if (sound)
            {
                var sp = BirdSpecies.Get(id);
                if (sp.CallSound != null) Engine.Audio.Play(sp.CallSound, BirdEngine.Audio.AudioBus.UI, 0.6f);
            }
        }

        public override void Update(float dt)
        {
            var input = Engine.Input;
            _stage.Update(dt);
            if (input.WasPressed(Silk.NET.Input.Key.Left)) Select(_index - 1, true);
            if (input.WasPressed(Silk.NET.Input.Key.Right)) Select(_index + 1, true);
            if (input.WasPressed(Silk.NET.Input.Key.Up) && _index >= Cols) Select(_index - Cols, true);
            if (input.WasPressed(Silk.NET.Input.Key.Down) && _index + Cols < BirdSpecies.PlayableIds.Length) Select(_index + Cols, true);
            if (input.WasPressed(Silk.NET.Input.Key.Enter)) Start();
            if (input.ActionPressed("Pause")) { Engine.Audio.PlayUI("ui/back"); GameApp.Go(BackScene); }
            // drag the bird to rotate it
            float s = Engine.UI.Scale;
            var drag = new RectF(484 * s, 90 * s, Engine.Width - 880 * s, 540 * s);
            if (input.MousePressed(0) && drag.Contains(input.MousePosition)) _dragging = true;
            if (!input.MouseDown(0)) _dragging = false;
            if (_dragging) { _stage.BirdYaw += input.MouseDelta.X * 0.01f; _stage.AutoRotateSpeed = 0f; }
            else _stage.AutoRotateSpeed = MathUtilDamp(_stage.AutoRotateSpeed, 0.35f, dt);
        }

        static float MathUtilDamp(float a, float b, float dt) { return BirdEngine.MathUtil.MathX.Damp(a, b, 1.5f, dt); }

        void Start()
        {
            var app = GameApp.Instance;
            if (!BirdEconomy.Owns(app.Profile, app.SelectedBird)) { Engine.Audio.PlayUI("ui/error"); return; }
            app.Profile.LastBird = app.SelectedBird;
            app.SaveProfile();
            Engine.Audio.PlayUI("ui/open");
            app.GoTo("game");
        }

        public override void Render(float dt)
        {
            IconRenderer.Shared.Pump();
            _stage.Render();
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            var prof = GameApp.Instance.Profile;
            ui.Begin(Engine.Width, Engine.Height);
            _stage.Draw(ui);
            _gui.Begin(dt);
            UiKit.Title(ui, T("menu.select_bird"), W, s, prof.Diamonds);
            var net = GameApp.Instance.Net;
            if (net != null)
                ui.DrawText(net.Host ? Localization.Format("net.hosting_short", net.Server.Name) : Localization.Format("net.joining", net.Address + ":" + net.Port), new Vector2(40 * s, 60 * s), Theme.Body * s, Theme.Accent);

            // ---- cards (left) ----
            const float CardW = 100f, CardH = 122f, Gap = 10f;
            int rows = (BirdSpecies.PlayableIds.Length + Cols - 1) / Cols;
            var view = new RectF(40 * s, 92 * s, (Cols * (CardW + Gap) + 6) * s, H - 92 * s - 92 * s);
            float content = (rows * (CardH + Gap) - Gap) * s, top = _gui.BeginScrollView(view, "birds", content);
            for (int i = 0; i < BirdSpecies.PlayableIds.Length; i++)
            {
                string id = BirdSpecies.PlayableIds[i];
                var r = new RectF(view.X + (i % Cols) * (CardW + Gap) * s, top + (i / Cols) * (CardH + Gap) * s, CardW * s, CardH * s);
                bool sel = i == _index, owned = BirdEconomy.Owns(prof, id), hov = _gui.Hovered(r);
                _hover[i] += ((hov ? 1f : 0f) - _hover[i]) * Math.Min(1f, dt * 12f);
                ui.FillRoundedRect(r, Theme.Radius * s, new Vector4(0.043f, 0.052f, 0.062f, 0.72f));
                ui.FillRoundedRect(new RectF(r.X, r.Y, r.W, 82 * s), Theme.Radius * s, new Vector4(0.62f, 0.68f, 0.74f, 0.20f), new Vector4(0.62f, 0.68f, 0.74f, 0.05f));
                Theme.Card(ui, r, _hover[i], sel ? 1f : 0f);
                var icon = IconRenderer.Shared.Get(id, 160);
                float k = (76 + 4 * _hover[i]) * s;
                if (icon != null) ui.DrawTexture(icon, RectF.Centered(new Vector2(r.Center.X, r.Y + 42 * s), k, k), new Vector4(1, 1, 1, owned ? 1f : 0.55f));
                UiKit.Clamped(ui, T("bird." + id), new Vector2(r.Center.X, r.Y + 83 * s), 12.5f * s, r.W - 8 * s, 1, owned || sel ? Theme.Text : Theme.Dim, TextAlign.Center, true);
                var c = new Vector2(r.Center.X, r.Bottom - 13 * s);
                if (owned) { if (sel) ui.DrawText("✓", new Vector2(c.X, c.Y - ui.LineHeight(12 * s) / 2), 12 * s, Theme.Accent, TextAlign.Center); }
                else if (BirdEconomy.IsCaseOnly(id)) ui.DrawText(T(BirdEconomy.IsRare(id) ? "select.rare" : "select.case_only"), new Vector2(c.X, c.Y - ui.LineHeight(11 * s) / 2), 11 * s, BirdEconomy.IsRare(id) ? Theme.Rarity[4] : Theme.Rarity[3], TextAlign.Center, true);
                else UiKit.Price(ui, c, s, BirdEconomy.PriceOf(id), prof.Diamonds >= BirdEconomy.PriceOf(id), 12f);
                if (hov && Engine.Input.MouseReleased(0) && !sel) Select(i, true);
            }
            _gui.EndScrollView();

            // ---- details (right) ----
            var species = BirdSpecies.Get(BirdSpecies.PlayableIds[_index]);
            var ability = AbilityDef.Get(species.Ability);
            var panel = new RectF(W - 380 * s, 92 * s, 340 * s, H - 92 * s - 92 * s);
            Theme.Surface(ui, panel);
            float x = panel.X + 22 * s, w = panel.W - 44 * s, y = panel.Y + 18 * s;
            UiKit.Clamped(ui, T(species.NameKey), new Vector2(x, y), 27 * s, w, 1, Theme.Text, TextAlign.Left, true);
            y += 37 * s;
            if (!species.CanFly) { UiKit.Tag(ui, x, y, T("menu.cannot_fly"), s); y += 30 * s; }
            y += UiKit.Clamped(ui, T(species.DescriptionKey), new Vector2(x, y), 13.5f * s, w, 3, Theme.Dim) + 12 * s;
            Stat(ui, s, x, w, ref y, "select.stat_speed", species.SpeedStat);
            Stat(ui, s, x, w, ref y, "select.stat_flight", species.CanFly ? species.FlightStat : 0f);
            Stat(ui, s, x, w, ref y, "select.stat_stamina", species.StaminaStat);
            Stat(ui, s, x, w, ref y, "select.stat_toughness", species.ToughnessStat);
            Stat(ui, s, x, w, ref y, "select.stat_attack", species.AttackStat);
            y += 8 * s;
            ui.FillRect(new RectF(x, y, w, 1), Theme.Line);
            y += 12 * s;

            // active ability, second ability, passive: name first, one short text each
            var iconR = new RectF(x, y, 44 * s, 44 * s);
            ui.FillRoundedRect(iconR, Theme.Radius * s, Theme.Well);
            if (_abilityIcons[_index] != null) ui.DrawTexture(_abilityIcons[_index], iconR.Inflate(-3 * s), Vector4.One);
            float ax = iconR.Right + 12 * s;
            ui.DrawText(T(species.AbilityKey), new Vector2(ax, y + 2 * s), 16 * s, Theme.Text, TextAlign.Left, true);
            ui.DrawText((Platform.Mobile ? "" : "Q  •  ") + Localization.Format("select.cooldown", ability.Cooldown.ToString("0")), new Vector2(ax, y + 23 * s), 12 * s, Theme.Faint);
            y += 52 * s;
            y += UiKit.Clamped(ui, T(species.AbilityDescKey), new Vector2(x, y), 13 * s, w, 3, Theme.Dim) + 11 * s;
            if (species.SecondAbility.HasValue)
            {
                ui.DrawText("E  •  " + T(species.SecondAbilityKey), new Vector2(x, y), 14.5f * s, Theme.Text, TextAlign.Left, true);
                y += 21 * s;
                y += UiKit.Clamped(ui, T(species.SecondAbilityKey + ".desc"), new Vector2(x, y), 13 * s, w, 2, Theme.Dim) + 11 * s;
            }
            if (y < panel.Bottom - 60 * s)
            {
                ui.DrawText(T(species.PassiveKey), new Vector2(x, y), 14.5f * s, Theme.Text, TextAlign.Left, true);
                y += 21 * s;
                UiKit.Clamped(ui, T(species.PassiveDescKey), new Vector2(x, y), 13 * s, w, Math.Max(1, (int)((panel.Bottom - 12 * s - y) / (16 * s))), Theme.Dim);
            }

            // ---- bottom row ----
            float cx = (view.Right + panel.X) * 0.5f;
            if (!Platform.Mobile) ui.DrawTextShadow(T("select.drag_hint"), new Vector2(cx, H - 56 * s), 13 * s, Theme.Text, TextAlign.Center);
            if (UiKit.Back(_gui, H, s)) GameApp.Go(BackScene);
            var sb = new RectF(W - 300 * s, H - 72 * s, 260 * s, 48 * s);
            if (BirdEconomy.Owns(prof, species.Id)) { if (_gui.Button(sb, T("menu.start"), ButtonStyle.Green, true, 18)) Start(); }
            else if (!BirdEconomy.IsCaseOnly(species.Id))
            {
                int price = BirdEconomy.PriceOf(species.Id);
                if (_gui.Button(sb, Localization.Format("select.buy", price), ButtonStyle.Green, prof.Diamonds >= price, 18) && BirdEconomy.Buy(prof, species.Id) == PurchaseResult.Purchased)
                { Engine.Audio.PlayUI("ui/purchase"); GameApp.Instance.SaveProfile(); }
            }
            else if (_gui.Button(sb, T("select.open_cases"), ButtonStyle.Blue, true, 18)) GameApp.Go("cases");
            _gui.End();
            ui.End();
        }

        static void Stat(UIRenderer ui, float s, float x, float w, ref float y, string key, float value)
        {
            UiKit.StatMeter(ui, new RectF(x, y, w, 20 * s), T(key), value, Theme.Accent, s);
            y += 23 * s;
        }

        static string T(string k) { return Localization.T(k); }
    }
}
