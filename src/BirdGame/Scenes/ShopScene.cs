using System;
using System.Collections.Generic;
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
    /// <summary>
    /// SHOP (visuals: Graphics agent; logic: Gameplay/Shop.cs, Code agent). Cosmetic feather colors and accessories bought with
    /// the local diamond balance (the ONLY place diamonds are shown). Tabs, item cards with rendered icons and rarity, large drag-to-rotate 3D
    /// preview, purchase confirmation.
    /// Test args: --set tab=accessories|challenges, --set item=&lt;id&gt;, --set confirm=1.
    /// </summary>
    public sealed class ShopScene : Scene
    {
        enum Tab { Colors, Accessories, Challenges }
        public enum Rarity { Common, Rare, Epic, Legendary }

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
        float _time, _intro, _tabAnim = 1f, _confirmAnim;
        bool _dragging;
        float _dragVel;
        readonly Dictionary<string, float> _hover = new Dictionary<string, float>();
        readonly List<ShopItem> _items = new List<ShopItem>();
        static readonly string[] RarityKeys = { "shop.rarity.common", "shop.rarity.rare", "shop.rarity.epic", "shop.rarity.legendary" };
        static readonly Vector4[] RarityColors = { Theme.Rarity[0], Theme.Rarity[2], Theme.Rarity[3], Theme.Rarity[4] };

        /// <summary>Display rarity derived from the price (the catalog has no rarity field).</summary>
        public static Rarity RarityOf(ShopItem it)
        {
            if (it == null) return Rarity.Common;
            return it.Price >= 60 ? Rarity.Legendary : it.Price >= 45 ? Rarity.Epic : it.Price >= 30 ? Rarity.Rare : Rarity.Common;
        }

        public override void Enter()
        {
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            var app = GameApp.Instance;
            _shop = new ShopService(app.Profile);
            _ach = new Achievements(app.Profile);
            _birdIndex = Math.Max(0, Array.IndexOf(BirdSpecies.PlayableIds, app.SelectedBird));
            _stage = new MenuStage(Engine) { ScreenOffset = 0.67f, ScreenRise = 0.30f, Zoom = 0.86f, AutoRotateSpeed = 0.3f };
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
            _time += dt;
            _intro = Math.Min(1f, _intro + dt * 2.2f);
            if (_tabAnim < 1f) _tabAnim = Math.Min(1f, _tabAnim + dt * 4f);
            _confirmAnim = _confirmItem != null ? Math.Min(1f, _confirmAnim + dt * 6f) : 0f;

            // drag to rotate the preview bird (right part of the screen)
            var input = Engine.Input;
            float W = Engine.Width, H = Engine.Height;
            bool inPreview = input.MousePosition.X > W * 0.62f && input.MousePosition.Y > H * 0.12f && input.MousePosition.Y < H * 0.62f;
            if (_confirmItem == null && input.MousePressed(0) && inPreview) _dragging = true;
            if (!input.MouseDown(0)) _dragging = false;
            if (_dragging)
            {
                _dragVel = input.MouseDelta.X * 0.012f;
                _stage.BirdYaw += _dragVel;
                _stage.AutoRotateSpeed = 0f;
            }
            else
            {
                _stage.BirdYaw += _dragVel;
                _dragVel *= (float)Math.Pow(0.02, dt);
                if (Math.Abs(_dragVel) < 0.0005f) _stage.AutoRotateSpeed = Math.Min(0.3f, _stage.AutoRotateSpeed + dt * 0.15f);
            }
            _stage.Update(dt);
            if (_errorTime > 0) _errorTime -= dt;
            if (_successTime > 0) _successTime -= dt;
            if (input.ActionPressed("Pause"))
            {
                if (_confirmItem != null) { _confirmItem = null; Engine.Audio.PlayUI("ui/close"); }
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

        void Select(string id)
        {
            if (_selected == id) return;
            _selected = id;
            Engine.Audio.PlayUI("ui/click");
        }

        void SetTab(Tab t)
        {
            if (_tab == t) return;
            _tab = t;
            _tabAnim = 0f;
            if (_tab == Tab.Colors) _selected = "color_golden";
            else if (_tab == Tab.Accessories) _selected = "acc_top_hat";
            Engine.Audio.PlayUI("ui/click");
        }

        static float Ease(float t) { t = Math.Max(0f, Math.Min(1f, t)); return 1f - (1f - t) * (1f - t) * (1f - t); }

        public override void Render(float dt)
        {
            IconRenderer.Shared.Pump();
            _stage.Render();
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            ui.Begin(Engine.Width, Engine.Height);
            _stage.Draw(ui);
            _gui.Begin(dt);
            _gui.Interactive = _confirmItem == null;
            UiKit.Title(ui, T("shop.title"), W, s, _shop.Profile.Diamonds);

            // ---- categories; cases, birds for diamonds and skins live on their own screen ----
            var tabs = new RectF(40 * s, 78 * s, 700 * s, 42 * s);
            int t = _gui.Tabs(tabs, (int)_tab, new[] { T("shop.cat_colors"), T("shop.cat_accessories"), T("shop.cat_challenges"), T("shop.cases_tab") });
            if (t == 3) GameApp.Go("cases");
            else if (t != (int)_tab) SetTab((Tab)t);

            float a = Ease(_tabAnim);
            var area = new RectF(40 * s, 138 * s + (1f - a) * 12 * s, 700 * s, H - 138 * s - 92 * s);
            if (_tab == Tab.Challenges) DrawChallenges(area, s, a); else DrawGrid(area, s, dt, a);
            DrawItemPanel(W, H, s);

            if (UiKit.Back(_gui, H, s)) GameApp.Go("menu");
            ui.DrawText(T("shop.cosmetic_only"), new Vector2(240 * s, H - 64 * s), 12.5f * s, Theme.Faint);
            ui.DrawText(T("shop.earn_hint"), new Vector2(240 * s, H - 45 * s), 12.5f * s, Theme.Faint);

            if (_errorTime > 0 || _successTime > 0)
            {
                bool err = _errorTime > 0;
                float left = err ? _errorTime : _successTime, al = Math.Min(1f, left);
                var mr = RectF.Centered(new Vector2(390 * s, H - 118 * s), ui.MeasureText(_message, 16 * s, true).X + 56 * s, 42 * s);
                Theme.Surface(ui, mr, al, 10f, true);
                ui.FillCircle(new Vector2(mr.X + 20 * s, mr.Center.Y), 4 * s, Theme.Alpha(err ? Theme.Bad : Theme.Good, al));
                ui.DrawText(_message, new Vector2(mr.X + 34 * s, mr.Center.Y - ui.LineHeight(16 * s, true) / 2), 16 * s, Theme.Alpha(Theme.Text, al), TextAlign.Left, true);
            }

            if (_confirmItem != null) DrawConfirm(W, H, s);
            _gui.End();
            ui.End();
        }

        float HoverAnim(string id, bool on, float dt)
        {
            float v;
            _hover.TryGetValue(id, out v);
            v += ((on ? 1f : 0f) - v) * Math.Min(1f, dt * 12f);
            _hover[id] = v;
            return v;
        }

        string[] _birdNames;
        string[] BirdNames()
        {
            if (_birdNames == null || _birdNames.Length != BirdSpecies.PlayableIds.Length) _birdNames = new string[BirdSpecies.PlayableIds.Length];
            for (int i = 0; i < _birdNames.Length; i++) _birdNames[i] = T("bird." + BirdSpecies.PlayableIds[i]);
            return _birdNames;
        }

        ShopItem FeaturedItem()
        {
            // the most valuable item the player does not own yet (falls back to the most valuable item)
            ShopItem best = null, any = null;
            foreach (var it in ShopCatalog.Items)
            {
                if (!it.Buyable) continue; // skins come from cases
                if (any == null || it.Price > any.Price) any = it;
                if (!_shop.Profile.Owns(it.Id) && (best == null || it.Price > best.Price)) best = it;
            }
            return best ?? any;
        }

        void DrawGrid(RectF area, float s, float dt, float alpha)
        {
            var ui = Engine.UI;
            var cat = _tab == Tab.Colors ? ShopCategory.FeatherColor : ShopCategory.Accessory;
            _items.Clear();
            foreach (var it in ShopCatalog.Items) if (it.Category == cat) _items.Add(it);
            var featured = FeaturedItem();
            const int cols = 4;
            float gap = 12 * s, cw = (area.W - gap * (cols - 1)) / cols;
            int rows = (_items.Count + cols - 1) / cols;
            float ch = Math.Min(236 * s, (area.H - gap * (rows - 1)) / Math.Max(1, rows));
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                var rc = RarityColors[(int)RarityOf(it)];
                var r = new RectF(area.X + (i % cols) * (cw + gap), area.Y + (i / cols) * (ch + gap), cw, ch);
                bool sel = _selected == it.Id, owned = _shop.Profile.Owns(it.Id), equipped = _shop.IsEquipped(Bird, it.Id), hover = _gui.Hovered(r);
                float h = HoverAnim(it.Id, hover, dt), a = alpha * Ease(_intro * 1.6f - i * 0.05f);
                if (a <= 0.01f) continue;
                ui.FillRoundedRect(r, Theme.Radius * s, new Vector4(0.043f, 0.052f, 0.062f, 0.72f * a));
                Theme.Card(ui, r, h, sel ? 1f : 0f, a);
                var tile = new RectF(r.X + 8 * s, r.Y + 8 * s, r.W - 16 * s, r.H - 68 * s);
                UiKit.IconTile(ui, tile, IconRenderer.Shared.Get(it.Id, 256), rc, s, a, h);
                if (featured == it && !owned) UiKit.Badge(ui, new Vector2(tile.X + 28 * s, tile.Y + 14 * s), T("shop.featured"), new Vector4(1f, 0.45f, 0.2f, a), s, 11);
                UiKit.Clamped(ui, T(it.NameKey), new Vector2(r.Center.X, tile.Bottom + 8 * s), 14.5f * s, r.W - 14 * s, 1, Theme.Alpha(Theme.Text, a), TextAlign.Center, true);
                var c = new Vector2(r.Center.X, r.Bottom - 17 * s);
                if (!owned) UiKit.Price(ui, c, s, it.Price, _shop.Profile.Diamonds >= it.Price);
                else ui.DrawText(T(equipped ? "shop.equipped" : "shop.owned"), new Vector2(c.X, c.Y - ui.LineHeight(12 * s, true) / 2), 12 * s, Theme.Alpha(equipped ? Theme.Accent : Theme.Dim, a), TextAlign.Center, true);
                if (hover && Engine.Input.MouseReleased(0)) Select(it.Id);
            }
        }

        void DrawItemPanel(float W, float H, float s)
        {
            var ui = Engine.UI;
            var side = new RectF(W - 420 * s, H - 252 * s, 380 * s, 212 * s);
            ui.DrawText(T("shop.drag_rotate"), new Vector2(side.Center.X, side.Y - 28 * s), 12.5f * s, Theme.Faint, TextAlign.Center);
            Theme.Surface(ui, side);
            float x = side.X + 20 * s, w = side.W - 40 * s;
            _birdIndex = _gui.Selector(new RectF(x, side.Y + 16 * s, w, 42 * s), T("shop.for_bird"), _birdIndex, BirdNames());
            var it = _tab == Tab.Challenges ? null : ShopCatalog.Get(_selected);
            if (it == null) return;
            var rar = RarityOf(it);
            UiKit.Clamped(ui, T(it.NameKey), new Vector2(x, side.Y + 74 * s), 22 * s, w, 1, Theme.Text, TextAlign.Left, true);
            ui.DrawText(T(RarityKeys[(int)rar]) + "  •  " + T(it.Category == ShopCategory.FeatherColor ? "shop.cat_colors" : "shop.cat_accessories"),
                new Vector2(x, side.Y + 104 * s), 13.5f * s, RarityColors[(int)rar]);
            var br = new RectF(x, side.Bottom - 68 * s, w, 48 * s);
            if (!_shop.Profile.Owns(it.Id))
            {
                bool afford = _shop.CanAfford(it.Id);
                if (_gui.Button(br, T("shop.buy") + "  ◆ " + it.Price, afford ? ButtonStyle.Green : ButtonStyle.Grey, true, 18))
                {
                    if (afford) { _confirmItem = it.Id; _confirmAnim = 0f; Engine.Audio.PlayUI("ui/open"); }
                    else { Engine.Audio.PlayUI("ui/error"); _message = T("shop.not_enough"); _errorTime = 3f; }
                }
            }
            else if (_shop.IsEquipped(Bird, it.Id))
            {
                if (_gui.Button(br, T("shop.unequip"), ButtonStyle.Blue, true, 18)) { _shop.Unequip(Bird, it.Id); GameApp.Instance.SaveProfile(); Engine.Audio.PlayUI("ui/click"); }
            }
            else if (_gui.Button(br, T("shop.equip"), ButtonStyle.Green, true, 18)) { _shop.Equip(Bird, it.Id); GameApp.Instance.SaveProfile(); Engine.Audio.PlayUI("ui/click"); }
        }

        void DrawChallenges(RectF area, float s, float alpha)
        {
            var ui = Engine.UI;
            const float RowH = 66f;
            float y = _gui.BeginScrollView(area, "shop_challenges", Achievements.Defs.Count * RowH * s);
            int i = 0;
            foreach (var d in Achievements.Defs)
            {
                bool done = _ach.IsUnlocked(d.Id);
                var r = new RectF(area.X, y + i * RowH * s, area.W - 16 * s, (RowH - 8) * s);
                i++;
                if (r.Bottom < area.Y || r.Y > area.Bottom) continue;
                ui.FillRoundedRect(r, Theme.Radius * s, new Vector4(0.043f, 0.052f, 0.062f, 0.80f * alpha));
                ui.StrokeRoundedRect(r, Theme.Radius * s, Theme.Alpha(done ? Theme.Good : Theme.Line, alpha * (done ? 0.6f : 1f)));
                float tw = r.W - 290 * s;
                UiKit.Clamped(ui, T(d.NameKey), new Vector2(r.X + 16 * s, r.Y + 9 * s), 15.5f * s, tw, 1, Theme.Alpha(Theme.Text, alpha), TextAlign.Left, true);
                UiKit.Clamped(ui, T(d.DescKey), new Vector2(r.X + 16 * s, r.Y + 31 * s), 13 * s, tw, 1, Theme.Alpha(Theme.Dim, alpha));
                var bar = new RectF(r.Right - 254 * s, r.Center.Y - 3 * s, 100 * s, 6 * s);
                _gui.Bar(bar, _ach.Progress(d), done ? Theme.Good : Theme.Accent);
                ui.DrawText(done ? "✓" : ((int)Math.Min(d.Target, _shop.Profile.GetStat(d.Stat))) + " / " + (int)d.Target, new Vector2(bar.Right + 10 * s, r.Center.Y - ui.LineHeight(12.5f * s) / 2), 12.5f * s, done ? Theme.Good : Theme.Dim);
                ui.DrawDiamondIcon(new Vector2(r.Right - 52 * s, r.Center.Y), 15 * s);
                ui.DrawText("+" + d.Reward, new Vector2(r.Right - 40 * s, r.Center.Y - ui.LineHeight(15 * s, true) / 2), 15 * s, done ? Theme.Faint : Theme.Text, TextAlign.Left, true);
            }
            _gui.EndScrollView();
        }

        void DrawConfirm(float W, float H, float s)
        {
            var ui = Engine.UI;
            _gui.Interactive = true;
            UiKit.Dim(ui, W, H, 0.6f * Ease(_confirmAnim));
            var it = ShopCatalog.Get(_confirmItem);
            if (it == null) { _confirmItem = null; return; }
            var rar = RarityOf(it);
            var d = RectF.Centered(new Vector2(W / 2, H / 2), 560 * s, 264 * s);
            Theme.Surface(ui, d, 1f, 12f, true);
            var icon = new RectF(d.X + 24 * s, d.Y + 24 * s, 144 * s, 144 * s);
            UiKit.IconTile(ui, icon, IconRenderer.Shared.Get(it.Id, 256), RarityColors[(int)rar], s);
            float tx = icon.Right + 24 * s, tw = d.Right - 24 * s - tx;
            ui.DrawText(T("shop.confirm_title"), new Vector2(tx, icon.Y), 13 * s, Theme.Faint, TextAlign.Left, true);
            UiKit.Paragraph(ui, Localization.Format("shop.confirm", T(it.NameKey), it.Price), new Vector2(tx, icon.Y + 24 * s), 20 * s, tw, Theme.Text, true);
            ui.DrawText(Localization.Format("shop.after_purchase", _shop.Profile.Diamonds - it.Price), new Vector2(tx, icon.Bottom - 20 * s), 14 * s, Theme.Dim);
            float bw = 180 * s, by = d.Bottom - 72 * s;
            if (_gui.Button(new RectF(d.Right - 24 * s - bw, by, bw, 48 * s), T("shop.buy") + "  ◆ " + it.Price, true, ButtonStyle.Green, true, 17) || Engine.Input.WasPressed(Silk.NET.Input.Key.Enter)) { Buy(_confirmItem); _confirmItem = null; }
            else if (_gui.Button(new RectF(d.Right - 36 * s - bw * 2, by, bw, 48 * s), T("menu.cancel"), ButtonStyle.Grey, true, 17)) { _confirmItem = null; Engine.Audio.PlayUI("ui/close"); }
        }

        static string T(string k) { return Localization.T(k); }
    }
}
