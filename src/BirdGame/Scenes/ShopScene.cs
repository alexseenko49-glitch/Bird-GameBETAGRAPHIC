using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Core;
using BirdGame.Gameplay;
using BirdGame.Rendering;
using BirdGame.UI;

namespace BirdGame.Scenes
{
    /// <summary>
    /// SHOP: cosmetic feather colors and accessories bought with the local diamond balance (the ONLY place diamonds are shown).
    /// Live 3D preview on a chosen bird, purchase confirmation, owned/equipped state, equip/unequip per bird, challenges list.
    /// </summary>
    public sealed class ShopScene : Scene
    {
        enum Tab { Colors, Accessories, Challenges }

        MenuStage _stage;
        Gui _gui;
        ShopService _shop;
        Achievements _ach;
        Tab _tab = Tab.Colors;
        string _selected;
        int _birdIndex;
        string _previewKey;
        string _confirmItem;
        float _errorTime, _successTime;
        string _message;

        public override void Enter()
        {
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            var app = GameApp.Instance;
            _shop = new ShopService(app.Profile);
            _ach = new Achievements(app.Profile);
            _birdIndex = Math.Max(0, Array.IndexOf(BirdSpecies.PlayableIds, app.SelectedBird));
            _stage = new MenuStage(Engine) { ScreenOffset = 0.95f, Zoom = 1.05f };
            var args = app.Args;
            if (args.Get("tab") == "accessories") _tab = Tab.Accessories;
            if (args.Get("tab") == "challenges") _tab = Tab.Challenges;
            _selected = args.Get("item") ?? (_tab == Tab.Accessories ? "acc_top_hat" : "color_golden");
            if (args.Get("confirm") == "1") _confirmItem = _selected;
            RefreshPreview();
            Engine.Input.CursorLocked = false;
            Engine.Audio.PlayMusic("music/shop", 2f);
        }

        public override void Exit() { if (_stage != null) _stage.Dispose(); GameApp.Instance.SaveProfile(); }

        string Bird { get { return BirdSpecies.PlayableIds[_birdIndex]; } }

        void RefreshPreview()
        {
            var equipped = _shop.Profile.EquippedFor(Bird);
            string key = Bird + "|" + _selected + "|" + string.Join(",", equipped.ToArray());
            if (key == _previewKey) return;
            _previewKey = key;
            var a = ShopService.AppearanceFor(_shop.Profile, Bird);
            if (_selected != null) ShopService.Apply(a, _selected);
            _stage.SetBird(Bird, a);
        }

        public override void Update(float dt)
        {
            _stage.Update(dt);
            if (_errorTime > 0) _errorTime -= dt;
            if (_successTime > 0) _successTime -= dt;
            if (Engine.Input.ActionPressed("Pause"))
            {
                if (_confirmItem != null) _confirmItem = null;
                else { Engine.Audio.PlayUI("ui/back"); GameApp.Go("menu"); }
            }
            RefreshPreview();
        }

        void Buy(string id)
        {
            var it = ShopCatalog.Get(id);
            var r = _shop.Purchase(id);
            if (r == PurchaseResult.Purchased)
            {
                Engine.Audio.PlayUI("ui/purchase");
                _shop.Equip(Bird, id);
                _message = Localization.Format("shop.purchased", T(it.NameKey));
                _successTime = 3f;
                GameApp.Instance.SaveProfile();
            }
            else if (r == PurchaseResult.NotEnoughDiamonds)
            {
                Engine.Audio.PlayUI("ui/error");
                _message = T("shop.not_enough");
                _errorTime = 3f;
            }
        }

        public override void Render(float dt)
        {
            _stage.Render();
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            ui.Begin(Engine.Width, Engine.Height);
            _gui.Begin(dt);
            _gui.Interactive = _confirmItem == null;
            UiKit.Title(ui, T("shop.title"), W, s);

            // ---- balance (top right) — diamonds are shown only in this scene ----
            string bal = _shop.Profile.Diamonds.ToString();
            float bw = ui.MeasureText(bal, 28 * s, true).X + 90 * s;
            var balR = new RectF(W - bw - 20 * s, 10 * s, bw, 44 * s);
            ui.FillRoundedRect(balR, 22 * s, new Vector4(0.02f, 0.08f, 0.18f, 0.9f));
            ui.StrokeRoundedRect(balR, 22 * s, new Vector4(0.45f, 0.8f, 1f, 0.9f));
            ui.DrawDiamondIcon(new Vector2(balR.X + 30 * s, balR.Center.Y), 30 * s);
            ui.DrawTextShadow(bal, new Vector2(balR.X + 56 * s, balR.Y + 7 * s), 28 * s, Vector4.One, TextAlign.Left, true, 1.5f * s);
            ui.DrawTextShadow(T("shop.balance"), new Vector2(balR.X - 10 * s, balR.Y + 13 * s), 16 * s, Gui.TextDim, TextAlign.Right, false, 1f);

            // ---- tabs ----
            string[] tabs = { T("shop.cat_colors"), T("shop.cat_accessories"), T("shop.cat_challenges") };
            for (int i = 0; i < 3; i++)
            {
                var tr = new RectF(24 * s + i * 238 * s, 78 * s, 228 * s, 44 * s);
                if ((int)_tab == i) ui.FillRoundedRect(tr.Inflate(3 * s), 9 * s, new Vector4(1f, 0.85f, 0.3f, 0.9f));
                if (_gui.Button(tr, tabs[i], (int)_tab == i ? ButtonStyle.Blue : ButtonStyle.Tab, true, 17))
                {
                    _tab = (Tab)i;
                    if (_tab == Tab.Colors) _selected = "color_golden";
                    else if (_tab == Tab.Accessories) _selected = "acc_top_hat";
                }
            }

            var area = new RectF(24 * s, 134 * s, 714 * s, 470 * s);
            _gui.Panel(area);
            if (_tab == Tab.Challenges) DrawChallenges(area, s);
            else DrawGrid(area, s);

            // ---- preview controls (right) ----
            var side = new RectF(W - 470 * s, H - 214 * s, 446 * s, 196 * s);
            _gui.Panel(side);
            int nb = _gui.Selector(new RectF(side.X + 18 * s, side.Y + 14 * s, side.W - 36 * s, 40 * s), T("shop.for_bird"), _birdIndex, BirdNames());
            if (nb != _birdIndex) { _birdIndex = nb; }
            if (_selected != null && _tab != Tab.Challenges)
            {
                var it = ShopCatalog.Get(_selected);
                ui.DrawTextShadow(T(it.NameKey), new Vector2(side.X + 18 * s, side.Y + 66 * s), 20 * s, Gui.Accent, TextAlign.Left, true, 1.5f * s);
                var br = new RectF(side.X + 18 * s, side.Bottom - 70 * s, side.W - 36 * s, 54 * s);
                if (!_shop.Profile.Owns(it.Id))
                {
                    bool afford = _shop.CanAfford(it.Id);
                    if (_gui.Button(br, T("shop.buy") + "   " + it.Price, afford ? ButtonStyle.Green : ButtonStyle.Grey, true, 22))
                    {
                        if (afford) { _confirmItem = it.Id; Engine.Audio.PlayUI("ui/open"); }
                        else { Engine.Audio.PlayUI("ui/error"); _message = T("shop.not_enough"); _errorTime = 3f; }
                    }
                    var m = ui.MeasureText(T("shop.buy") + "   " + it.Price, 22 * s, true);
                    ui.DrawDiamondIcon(new Vector2(br.Center.X - m.X / 2 + ui.MeasureText(T("shop.buy") + " ", 22 * s, true).X + 6 * s, br.Center.Y), 18 * s);
                }
                else if (_shop.IsEquipped(Bird, it.Id))
                {
                    if (_gui.Button(br, T("shop.unequip"), ButtonStyle.Red, true, 22)) { _shop.Unequip(Bird, it.Id); GameApp.Instance.SaveProfile(); }
                }
                else if (_gui.Button(br, T("shop.equip"), ButtonStyle.Blue, true, 22)) { _shop.Equip(Bird, it.Id); GameApp.Instance.SaveProfile(); }
            }

            // ---- footer ----
            if (_gui.Button(new RectF(24 * s, H - 74 * s, 200 * s, 56 * s), T("menu.back"), ButtonStyle.Grey)) GameApp.Go("menu");
            ui.DrawTextShadow(T("shop.cosmetic_only"), new Vector2(240 * s, H - 70 * s), 14 * s, Gui.TextDim, TextAlign.Left, false, 1f);
            ui.DrawTextShadow(T("shop.earn_hint"), new Vector2(240 * s, H - 46 * s), 14 * s, Gui.TextDim, TextAlign.Left, false, 1f);

            if (_errorTime > 0 || _successTime > 0)
            {
                bool err = _errorTime > 0;
                float a = Math.Min(1f, err ? _errorTime : _successTime);
                var mr = RectF.Centered(new Vector2(W / 2, 640 * s), ui.MeasureText(_message, 20 * s, true).X + 50 * s, 44 * s);
                ui.FillRoundedRect(mr, 10 * s, err ? new Vector4(0.6f, 0.1f, 0.08f, 0.92f * a) : new Vector4(0.1f, 0.45f, 0.15f, 0.92f * a));
                ui.StrokeRoundedRect(mr, 10 * s, new Vector4(1, 1, 1, 0.5f * a));
                ui.DrawTextShadow(_message, new Vector2(mr.Center.X, mr.Y + 10 * s), 20 * s, new Vector4(1, 1, 1, a), TextAlign.Center, true, 1f);
            }

            if (_confirmItem != null) DrawConfirm(W, H, s);
            _gui.End();
            ui.End();
        }

        string[] BirdNames()
        {
            var n = new string[BirdSpecies.PlayableIds.Length];
            for (int i = 0; i < n.Length; i++) n[i] = T("bird." + BirdSpecies.PlayableIds[i]);
            return n;
        }

        void DrawGrid(RectF area, float s)
        {
            var ui = Engine.UI;
            var cat = _tab == Tab.Colors ? ShopCategory.FeatherColor : ShopCategory.Accessory;
            var items = new List<ShopItem>();
            foreach (var it in ShopCatalog.Items) if (it.Category == cat) items.Add(it);
            float cw = 162 * s, ch = 212 * s, gap = 12 * s;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                var r = new RectF(area.X + 18 * s + (i % 4) * (cw + gap), area.Y + 18 * s + (i / 4) * (ch + gap), cw, ch);
                bool sel = _selected == it.Id;
                bool owned = _shop.Profile.Owns(it.Id);
                bool equipped = _shop.IsEquipped(Bird, it.Id);
                bool hover = _gui.Interactive && r.Contains(Engine.Input.MousePosition);
                if (sel) ui.FillRoundedRect(r.Inflate(4 * s), 12 * s, new Vector4(1f, 0.85f, 0.3f, 0.95f));
                ui.FillRoundedRect(r, 10 * s, hover ? new Vector4(0.2f, 0.42f, 0.75f, 0.95f) : new Vector4(0.12f, 0.3f, 0.58f, 0.95f), new Vector4(0.05f, 0.14f, 0.3f, 0.95f));
                ui.StrokeRoundedRect(r, 10 * s, Gui.PanelBorder);
                var icon = new RectF(r.X + 26 * s, r.Y + 14 * s, r.W - 52 * s, r.W - 52 * s);
                if (cat == ShopCategory.FeatherColor) DrawSwatch(ui, icon, it, s);
                else AccessoryIcon.Draw(ui, icon, it.Id, s);
                ui.DrawTextShadow(ui.Wrap(T(it.NameKey), 15 * s, r.W - 12 * s, true), new Vector2(r.Center.X, r.Y + 128 * s), 15 * s, Vector4.One, TextAlign.Center, true, 1f);
                if (equipped) UiKit.Badge(ui, new Vector2(r.Center.X, r.Bottom - 22 * s), T("shop.equipped"), new Vector4(0.2f, 0.65f, 0.25f, 1), s);
                else if (owned) UiKit.Badge(ui, new Vector2(r.Center.X, r.Bottom - 22 * s), T("shop.owned"), new Vector4(0.35f, 0.45f, 0.6f, 1), s);
                else
                {
                    string price = it.Price.ToString();
                    float pw = ui.MeasureText(price, 20 * s, true).X;
                    ui.DrawDiamondIcon(new Vector2(r.Center.X - pw / 2 - 8 * s, r.Bottom - 22 * s), 18 * s);
                    bool afford = _shop.Profile.Diamonds >= it.Price;
                    ui.DrawTextShadow(price, new Vector2(r.Center.X - pw / 2 + 6 * s, r.Bottom - 34 * s), 20 * s, afford ? Vector4.One : new Vector4(1f, 0.55f, 0.5f, 1), TextAlign.Left, true, 1f);
                }
                if (hover && Engine.Input.MouseReleased(0) && _selected != it.Id) { _selected = it.Id; Engine.Audio.PlayUI("ui/click"); }
            }
        }

        static void DrawSwatch(UIRenderer ui, RectF r, ShopItem it, float s)
        {
            ui.FillRoundedRect(r, r.W / 2, it.Primary, it.Secondary);
            ui.FillRoundedRect(new RectF(r.X + r.W * 0.18f, r.Y + r.H * 0.1f, r.W * 0.64f, r.H * 0.3f), r.H * 0.15f, new Vector4(1, 1, 1, 0.35f), new Vector4(1, 1, 1, 0.02f));
            ui.StrokeRoundedRect(r, r.W / 2, new Vector4(1, 1, 1, 0.5f));
        }

        void DrawChallenges(RectF area, float s)
        {
            var ui = Engine.UI;
            float y = area.Y + 14 * s, rowH = 44 * s;
            foreach (var d in Achievements.Defs)
            {
                bool done = _ach.IsUnlocked(d.Id);
                var r = new RectF(area.X + 14 * s, y, area.W - 28 * s, rowH - 6 * s);
                ui.FillRoundedRect(r, 6 * s, done ? new Vector4(0.1f, 0.35f, 0.15f, 0.8f) : new Vector4(0.05f, 0.12f, 0.25f, 0.8f));
                ui.DrawTextShadow((done ? "✔ " : "") + T(d.NameKey), new Vector2(r.X + 10 * s, r.Y + 2 * s), 15 * s, done ? new Vector4(0.6f, 1f, 0.6f, 1) : Vector4.One, TextAlign.Left, true, 1f);
                ui.DrawTextShadow(T(d.DescKey), new Vector2(r.X + 10 * s, r.Y + 20 * s), 12 * s, Gui.TextDim, TextAlign.Left, false, 1f);
                var bar = new RectF(r.Right - 250 * s, r.Y + 10 * s, 150 * s, 16 * s);
                float prog = _ach.Progress(d);
                _gui.Bar(bar, prog, new Vector4(0.35f, 0.75f, 1f, 1), null, ((int)Math.Min(d.Target, _shop.Profile.GetStat(d.Stat))) + "/" + (int)d.Target);
                ui.DrawDiamondIcon(new Vector2(r.Right - 76 * s, r.Center.Y), 18 * s);
                ui.DrawTextShadow("+" + d.Reward, new Vector2(r.Right - 62 * s, r.Y + 8 * s), 17 * s, Gui.Accent, TextAlign.Left, true, 1f);
                y += rowH;
            }
        }

        void DrawConfirm(float W, float H, float s)
        {
            var ui = Engine.UI;
            _gui.Interactive = true;
            UiKit.Dim(ui, W, H);
            var it = ShopCatalog.Get(_confirmItem);
            var d = RectF.Centered(new Vector2(W / 2, H / 2), 540 * s, 250 * s);
            _gui.Panel(d, T("shop.confirm_title"));
            UiKit.Paragraph(ui, Localization.Format("shop.confirm", T(it.NameKey), it.Price), new Vector2(d.X + 28 * s, d.Y + 64 * s), 19 * s, d.W - 56 * s, Vector4.One);
            ui.DrawDiamondIcon(new Vector2(d.X + 40 * s, d.Y + 140 * s), 22 * s);
            ui.DrawTextShadow(Localization.Format("shop.after_purchase", _shop.Profile.Diamonds - it.Price), new Vector2(d.X + 60 * s, d.Y + 128 * s), 16 * s, Gui.TextDim, TextAlign.Left, false, 1f);
            if (_gui.Button(new RectF(d.X + 28 * s, d.Bottom - 72 * s, 220 * s, 52 * s), T("shop.buy"), ButtonStyle.Green)) { Buy(_confirmItem); _confirmItem = null; }
            else if (_gui.Button(new RectF(d.Right - 248 * s, d.Bottom - 72 * s, 220 * s, 52 * s), T("menu.cancel"), ButtonStyle.Grey)) { _confirmItem = null; Engine.Audio.PlayUI("ui/close"); }
        }

        static string T(string k) { return Localization.T(k); }
    }

    /// <summary>Small vector-style icons for accessories in the shop grid (drawn with UI rectangles).</summary>
    public static class AccessoryIcon
    {
        public static void Draw(UIRenderer ui, RectF r, string id, float s)
        {
            ui.FillRoundedRect(r, 12 * s, new Vector4(0.85f, 0.92f, 1f, 0.95f), new Vector4(0.6f, 0.72f, 0.88f, 0.95f));
            var c = r.Center; float u = r.W / 10f;
            var black = new Vector4(0.1f, 0.1f, 0.12f, 1);
            switch (id)
            {
                case "acc_top_hat":
                    ui.FillRoundedRect(new RectF(c.X - 3 * u, c.Y - 3.5f * u, 6 * u, 5 * u), u * 0.5f, black);
                    ui.FillRect(new RectF(c.X - 3 * u, c.Y + 0.2f * u, 6 * u, 0.8f * u), new Vector4(0.7f, 0.1f, 0.15f, 1));
                    ui.FillRoundedRect(new RectF(c.X - 4.5f * u, c.Y + 1.4f * u, 9 * u, 1.2f * u), u * 0.6f, black);
                    break;
                case "acc_crown":
                    {
                        var gold = new Vector4(1f, 0.8f, 0.2f, 1);
                        ui.FillRect(new RectF(c.X - 3.5f * u, c.Y, 7 * u, 2 * u), gold);
                        for (int i = 0; i < 4; i++)
                            for (int k = 0; k < 6; k++)
                            {
                                float w = (6 - k) * 0.28f * u;
                                ui.FillRect(new RectF(c.X - 3.2f * u + i * 2.1f * u + 0.5f * u - w / 2, c.Y - (k + 1) * 0.5f * u, w, 0.52f * u), gold);
                            }
                        ui.FillRoundedRect(new RectF(c.X - 0.5f * u, c.Y + 0.5f * u, u, u), 0.5f * u, new Vector4(0.9f, 0.1f, 0.2f, 1));
                        break;
                    }
                case "acc_scarf":
                    for (int i = 0; i < 6; i++) ui.FillRect(new RectF(c.X - 4 * u + i * 1.33f * u, c.Y - 1.5f * u, 1.33f * u, 2 * u), i % 2 == 0 ? new Vector4(0.85f, 0.15f, 0.15f, 1) : new Vector4(0.95f, 0.95f, 0.9f, 1));
                    for (int i = 0; i < 3; i++) ui.FillRect(new RectF(c.X + 1.5f * u, c.Y + 0.5f * u + i * 1.1f * u, 1.8f * u, 1.1f * u), i % 2 == 0 ? new Vector4(0.85f, 0.15f, 0.15f, 1) : new Vector4(0.95f, 0.95f, 0.9f, 1));
                    break;
                case "acc_sunglasses":
                    ui.FillRoundedRect(new RectF(c.X - 4 * u, c.Y - u, 3.4f * u, 2.2f * u), u, black);
                    ui.FillRoundedRect(new RectF(c.X + 0.6f * u, c.Y - u, 3.4f * u, 2.2f * u), u, black);
                    ui.FillRect(new RectF(c.X - 0.7f * u, c.Y - 0.6f * u, 1.4f * u, 0.4f * u), black);
                    ui.FillRoundedRect(new RectF(c.X - 3.4f * u, c.Y - 0.7f * u, 1.2f * u, 0.5f * u), 0.25f * u, new Vector4(1, 1, 1, 0.5f));
                    break;
                case "acc_bow_tie":
                    {
                        var red = new Vector4(0.8f, 0.1f, 0.2f, 1);
                        for (int k = 0; k < 8; k++)
                        {
                            float h = (0.6f + k * 0.35f) * u;
                            ui.FillRect(new RectF(c.X - 0.6f * u - (k + 1) * 0.4f * u, c.Y - h / 2, 0.42f * u, h), red);
                            ui.FillRect(new RectF(c.X + 0.6f * u + k * 0.4f * u, c.Y - h / 2, 0.42f * u, h), red);
                        }
                        ui.FillRoundedRect(new RectF(c.X - 0.7f * u, c.Y - 0.7f * u, 1.4f * u, 1.4f * u), 0.3f * u, new Vector4(0.6f, 0.05f, 0.12f, 1));
                        break;
                    }
                case "acc_flower":
                    for (int i = 0; i < 6; i++)
                    {
                        double a = i * Math.PI / 3;
                        var p = new Vector2(c.X + (float)Math.Cos(a) * 1.8f * u, c.Y + (float)Math.Sin(a) * 1.8f * u);
                        ui.FillRoundedRect(RectF.Centered(p, 2.2f * u, 2.2f * u), 1.1f * u, new Vector4(1f, 0.55f, 0.75f, 1));
                    }
                    ui.FillRoundedRect(RectF.Centered(c, 1.8f * u, 1.8f * u), 0.9f * u, new Vector4(1f, 0.85f, 0.2f, 1));
                    break;
                case "acc_headphones":
                    ui.StrokeRoundedRect(new RectF(c.X - 3.2f * u, c.Y - 3.5f * u, 6.4f * u, 6 * u), 3 * u, black);
                    ui.StrokeRoundedRect(new RectF(c.X - 3.1f * u, c.Y - 3.4f * u, 6.2f * u, 5.8f * u), 2.9f * u, black);
                    ui.FillRoundedRect(new RectF(c.X - 4 * u, c.Y - 0.2f * u, 1.8f * u, 3 * u), 0.8f * u, new Vector4(0.2f, 0.5f, 0.9f, 1));
                    ui.FillRoundedRect(new RectF(c.X + 2.2f * u, c.Y - 0.2f * u, 1.8f * u, 3 * u), 0.8f * u, new Vector4(0.2f, 0.5f, 0.9f, 1));
                    break;
                default: // party hat
                    for (int k = 0; k < 10; k++)
                    {
                        float w = (k + 1) * 0.6f * u;
                        ui.FillRect(new RectF(c.X - w / 2, c.Y - 3.5f * u + k * 0.6f * u, w, 0.62f * u), k % 3 == 0 ? new Vector4(0.2f, 0.75f, 0.9f, 1) : new Vector4(0.95f, 0.35f, 0.75f, 1));
                    }
                    ui.FillRoundedRect(RectF.Centered(new Vector2(c.X, c.Y - 3.6f * u), 1.2f * u, 1.2f * u), 0.6f * u, new Vector4(1f, 0.9f, 0.2f, 1));
                    break;
            }
        }
    }
}
