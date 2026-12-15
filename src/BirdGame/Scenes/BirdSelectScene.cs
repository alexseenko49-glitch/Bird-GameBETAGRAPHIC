using System;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Core;
using BirdGame.Gameplay;
using BirdGame.Rendering;
using BirdGame.UI;

namespace BirdGame.Scenes
{
    /// <summary>BIRD SELECTION: all six birds are free. Rotating 3D preview, stats, passive + active ability, START / BACK.</summary>
    public sealed class BirdSelectScene : Scene
    {
        MenuStage _stage;
        Gui _gui;
        int _index;
        Texture2D[] _abilityIcons = new Texture2D[BirdSpecies.PlayableIds.Length];

        /// <summary>BACK goes to the map selection (Local Mode), the host settings (creating a server) or the server browser (joining).</summary>
        static string BackScene { get { var n = GameApp.Instance.Net; return n == null ? "mapselect" : n.Host ? "host" : "servers"; } }
        bool _dragging;

        public override void Enter()
        {
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            _stage = new MenuStage(Engine) { ScreenOffset = 0f };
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
            if (input.WasPressed(Silk.NET.Input.Key.Enter)) Start();
            if (input.ActionPressed("Pause")) { Engine.Audio.PlayUI("ui/back"); GameApp.Go(BackScene); }
            // drag the bird to rotate it
            float s = Engine.UI.Scale;
            var drag = new RectF(360 * s, 90 * s, 480 * s, 520 * s);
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
            _stage.Render();
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            ui.Begin(Engine.Width, Engine.Height);
            _gui.Begin(dt);
            UiKit.Title(ui, T("menu.select_bird"), W, s);

            // ---- bird list (left) ----
            var list = new RectF(24 * s, 84 * s, 300 * s, 520 * s);
            _gui.Panel(list);
            // two columns (10 birds)
            int rows = (BirdSpecies.PlayableIds.Length + 1) / 2;
            float cellW = (list.W - 28 * s - 10 * s) / 2, cellH = (list.H - 28 * s) / rows - 10 * s;
            for (int i = 0; i < BirdSpecies.PlayableIds.Length; i++)
            {
                var sp = BirdSpecies.Get(BirdSpecies.PlayableIds[i]);
                int col = i % 2, row = i / 2;
                var r = new RectF(list.X + 14 * s + col * (cellW + 10 * s), list.Y + 14 * s + row * (cellH + 10 * s), cellW, cellH);
                bool sel = i == _index;
                if (sel) ui.FillRoundedRect(r.Inflate(4 * s), 10 * s, new Vector4(1f, 0.85f, 0.3f, 0.85f));
                if (_gui.Button(new RectF(r.X, r.Y, r.W, r.H - 16 * s), T(sp.NameKey), sel ? ButtonStyle.Blue : ButtonStyle.Tab, true, 16)) Select(i, true);
                bool isNew = Array.IndexOf(BirdSpecies.NewIds, sp.Id) >= 0;
                var prof = GameApp.Instance.Profile;
                string badge; Vector4 bc;
                if (BirdEconomy.IsFree(sp.Id)) { badge = T("menu.free"); bc = new Vector4(0.2f, 0.7f, 0.25f, 1); }
                else if (BirdEconomy.Owns(prof, sp.Id)) { badge = T("select.owned"); bc = new Vector4(0.2f, 0.55f, 0.75f, 1); }
                else if (BirdEconomy.IsCaseOnly(sp.Id)) { badge = T(BirdEconomy.IsRare(sp.Id) ? "select.rare" : "select.case_only"); bc = BirdEconomy.IsRare(sp.Id) ? new Vector4(0.85f, 0.55f, 0.1f, 1) : new Vector4(0.5f, 0.3f, 0.75f, 1); }
                else { badge = "◆ " + BirdEconomy.PriceOf(sp.Id); bc = new Vector4(0.25f, 0.45f, 0.8f, 1); }
                UiKit.Badge(ui, new Vector2(r.Right - 34 * s, r.Bottom - 10 * s), badge, bc, s, 10);
                if (isNew) UiKit.Badge(ui, new Vector2(r.Right - 20 * s, r.Y + 4 * s), T("select.new"), new Vector4(0.85f, 0.3f, 0.6f, 1), s, 9);
                if (!sp.CanFly) UiKit.Badge(ui, new Vector2(r.X + 36 * s, r.Bottom - 10 * s), T(sp.Id == "penguin" ? "select.swimmer" : "select.ground"), new Vector4(0.75f, 0.45f, 0.15f, 1), s, 10);
            }
            var net = GameApp.Instance.Net;
            if (net != null)
                ui.DrawTextShadow(net.Host ? Localization.Format("net.hosting_short", net.Server.Name) : Localization.Format("net.joining", net.Address + ":" + net.Port),
                    new Vector2(W / 2, 62 * s), 15 * s, new Vector4(0.7f, 0.9f, 1f, 1), TextAlign.Center, true, 1f);

            // ---- details (right) ----
            var species = BirdSpecies.Get(BirdSpecies.PlayableIds[_index]);
            var ability = AbilityDef.Get(species.Ability);
            var panel = new RectF(W - 444 * s, 84 * s, 420 * s, 540 * s);
            _gui.Panel(panel);
            float x = panel.X + 22 * s, w = panel.W - 44 * s, y = panel.Y + 14 * s;
            ui.DrawTextShadow(T(species.NameKey).ToUpperInvariant(), new Vector2(x, y), 32 * s, Gui.Accent, TextAlign.Left, true, 2 * s);
            if (!species.CanFly)
                UiKit.Badge(ui, new Vector2(panel.Right - 80 * s, y + 20 * s), T("menu.cannot_fly"), new Vector4(0.8f, 0.25f, 0.2f, 1), s, 14);
            y += 46 * s;
            y += UiKit.Paragraph(ui, T(species.DescriptionKey), new Vector2(x, y), 15 * s, w, Gui.TextDim) + 12 * s;

            UiKit.StatMeter(ui, new RectF(x, y, w, 22 * s), T("select.stat_speed"), species.SpeedStat, new Vector4(1f, 0.75f, 0.25f, 1), s); y += 27 * s;
            UiKit.StatMeter(ui, new RectF(x, y, w, 22 * s), T("select.stat_flight"), species.FlightStat, new Vector4(0.35f, 0.75f, 1f, 1), s);
            if (!species.CanFly) ui.DrawTextShadow(T("menu.cannot_fly"), new Vector2(x + w * 0.69f, y + 1 * s), 14 * s, new Vector4(1f, 0.55f, 0.5f, 1), TextAlign.Center, true, 1f);
            y += 27 * s;
            UiKit.StatMeter(ui, new RectF(x, y, w, 22 * s), T("select.stat_stamina"), species.StaminaStat, new Vector4(0.55f, 0.9f, 0.35f, 1), s); y += 27 * s;
            UiKit.StatMeter(ui, new RectF(x, y, w, 22 * s), T("select.stat_toughness"), species.ToughnessStat, new Vector4(0.95f, 0.35f, 0.35f, 1), s); y += 27 * s;
            UiKit.StatMeter(ui, new RectF(x, y, w, 22 * s), T("select.stat_attack"), species.AttackStat, new Vector4(0.95f, 0.55f, 0.85f, 1), s); y += 34 * s;

            // passive
            ui.FillRoundedRect(new RectF(x - 6 * s, y - 4 * s, w + 12 * s, 1.5f * s), 1, new Vector4(1, 1, 1, 0.2f));
            ui.DrawTextShadow(T("menu.passive") + ": " + T(species.PassiveKey), new Vector2(x, y + 2 * s), 18 * s, new Vector4(0.6f, 0.95f, 0.6f, 1), TextAlign.Left, true, 1.5f * s);
            y += 26 * s;
            y += UiKit.Paragraph(ui, T(species.PassiveDescKey), new Vector2(x, y), 14 * s, w, Vector4.One) + 12 * s;

            // active
            var iconR = new RectF(x, y + 4 * s, 56 * s, 56 * s);
            ui.FillRoundedRect(iconR, 8 * s, new Vector4(0.1f, 0.25f, 0.5f, 1), new Vector4(0.05f, 0.12f, 0.28f, 1));
            if (_abilityIcons[_index] != null) ui.DrawTexture(_abilityIcons[_index], iconR.Inflate(-4 * s), Vector4.One);
            else ui.DrawText("Q", new Vector2(iconR.Center.X, iconR.Y + 12 * s), 28 * s, Vector4.One, TextAlign.Center, true);
            ui.StrokeRoundedRect(iconR, 8 * s, Gui.PanelBorder);
            float ax = x + 66 * s;
            ui.DrawTextShadow(T("menu.active") + ": " + T(species.AbilityKey), new Vector2(ax, y + 2 * s), 18 * s, new Vector4(0.55f, 0.85f, 1f, 1), TextAlign.Left, true, 1.5f * s);
            ui.DrawTextShadow(Localization.Format("select.cooldown", ability.Cooldown.ToString("0")), new Vector2(ax, y + 26 * s), 13 * s, Gui.TextDim, TextAlign.Left, false, 1f);
            y += 48 * s;
            y += UiKit.Paragraph(ui, T(species.AbilityDescKey), new Vector2(ax, y), 14 * s, w - 66 * s, Vector4.One) + 6 * s;
            if (species.SecondAbility.HasValue)
            {
                ui.DrawTextShadow("E: " + T(species.SecondAbilityKey), new Vector2(x, y), 16 * s, new Vector4(1f, 0.45f, 0.5f, 1), TextAlign.Left, true, 1.5f * s);
                UiKit.Paragraph(ui, T(species.SecondAbilityKey + ".desc"), new Vector2(x, y + 22 * s), 13 * s, w, Vector4.One);
            }

            // ---- arrows + buttons ----
            // keep the arrows between the species list (right edge 324*s) and the info panel (left edge W-444*s)
            // so they never overlap the panels at narrow resolutions (e.g. 1024x640)
            float leftEdge = 324 * s, rightEdge = W - 444 * s;
            float cx = W / 2;
            float arrowDx = Math.Max(60 * s, Math.Min(210 * s, Math.Min(cx - leftEdge, rightEdge - cx) - 36 * s));
            if (_gui.Button(RectF.Centered(new Vector2(cx - arrowDx, H - 150 * s), 54 * s, 54 * s), "<", ButtonStyle.Blue, true, 26)) Select(_index - 1, true);
            if (_gui.Button(RectF.Centered(new Vector2(cx + arrowDx, H - 150 * s), 54 * s, 54 * s), ">", ButtonStyle.Blue, true, 26)) Select(_index + 1, true);
            ui.DrawTextShadow(T(species.NameKey), new Vector2(cx, H - 168 * s), 30 * s, Vector4.One, TextAlign.Center, true, 2 * s);
            ui.DrawTextShadow(T("select.drag_hint"), new Vector2(cx, H - 128 * s), 13 * s, Gui.TextDim, TextAlign.Center, false, 1f);

            if (_gui.Button(new RectF(24 * s, H - 84 * s, 220 * s, 60 * s), T("menu.back"), ButtonStyle.Grey)) GameApp.Go(BackScene);
            var pr = GameApp.Instance.Profile;
            var sb = new RectF(W - 324 * s, H - 90 * s, 300 * s, 70 * s);
            if (BirdEconomy.Owns(pr, species.Id)) { if (_gui.Button(sb, T("menu.start"), ButtonStyle.Green, true, 30)) Start(); }
            else if (!BirdEconomy.IsCaseOnly(species.Id))
            {
                int price = BirdEconomy.PriceOf(species.Id);
                if (_gui.Button(sb, Localization.Format("select.buy", price), ButtonStyle.Blue, pr.Diamonds >= price, 24) && BirdEconomy.Buy(pr, species.Id) == PurchaseResult.Purchased)
                { Engine.Audio.PlayUI("ui/purchase"); GameApp.Instance.SaveProfile(); }
            }
            else if (_gui.Button(sb, T("select.open_cases"), ButtonStyle.Blue, true, 24)) GameApp.Go("cases");
            ui.DrawTextShadow("◆ " + pr.Diamonds, new Vector2(W - 24 * s, H - 118 * s), 18 * s, new Vector4(0.55f, 0.9f, 1f, 1), TextAlign.Right, true, 1.5f * s);
            _gui.End();
            ui.End();
        }

        static string T(string k) { return Localization.T(k); }
    }
}
