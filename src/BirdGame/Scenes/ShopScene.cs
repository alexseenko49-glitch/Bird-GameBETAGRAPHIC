using System;
using System.Collections.Generic;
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
    /// <summary>
    /// SHOP (visuals: Graphics agent; logic: Gameplay/Shop.cs, Code agent). Cosmetic feather colors and accessories bought with
    /// the local diamond balance (the ONLY place diamonds are shown). Category sidebar, featured banner, item cards with rarity
    /// frames and owned/equipped ribbons, large drag-to-rotate 3D preview, animated hover/selection, purchase confirmation.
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
        float _time, _intro, _tabAnim = 1f, _confirmAnim, _selPulse;
        bool _dragging;
        float _dragVel;
        readonly Dictionary<string, float> _hover = new Dictionary<string, float>();
        readonly List<ShopItem> _items = new List<ShopItem>();
        Texture2D _banner, _catColors, _catAcc, _catChal;
        readonly Texture2D[] _rarityTex = new Texture2D[4];
        static readonly string[] RarityKeys = { "shop.rarity.common", "shop.rarity.rare", "shop.rarity.epic", "shop.rarity.legendary" };
        static readonly Vector4[] RarityColors =
        {
            new Vector4(0.78f, 0.8f, 0.84f, 1f), new Vector4(0.35f, 0.65f, 1f, 1f), new Vector4(0.72f, 0.4f, 1f, 1f), new Vector4(1f, 0.74f, 0.2f, 1f),
        };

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
            _stage = new MenuStage(Engine) { ScreenOffset = 1.0f, Zoom = 0.97f, AutoRotateSpeed = 0.3f };
            var args = app.Args;
            if (args.Get("tab") == "accessories") _tab = Tab.Accessories;
            if (args.Get("tab") == "challenges") _tab = Tab.Challenges;
            _selected = args.Get("item") ?? (_tab == Tab.Accessories ? "acc_top_hat" : "color_golden");
            if (args.Get("confirm") == "1") _confirmItem = _selected;
            var a = Engine.Assets;
            try
            {
                _banner = a.OptionalTexture("textures/ui/shop/banner_bg.png", false);
                _catColors = a.OptionalTexture("textures/ui/shop/cat_colors.png", false);
                _catAcc = a.OptionalTexture("textures/ui/shop/cat_accessories.png", false);
                _catChal = a.OptionalTexture("textures/ui/shop/cat_challenges.png", false);
                _rarityTex[0] = a.OptionalTexture("textures/ui/shop/rarity_common.png", false);
                _rarityTex[1] = a.OptionalTexture("textures/ui/shop/rarity_rare.png", false);
                _rarityTex[2] = a.OptionalTexture("textures/ui/shop/rarity_epic.png", false);
                _rarityTex[3] = a.OptionalTexture("textures/ui/shop/rarity_legendary.png", false);
            }
            catch (Exception ex) { Log.Error("Shop art failed to load - using drawn fallbacks", ex); }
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
            if (_selPulse > 0f) _selPulse = Math.Max(0f, _selPulse - dt * 2.5f);

            // drag to rotate the preview bird (right part of the screen)
            var input = Engine.Input;
            float W = Engine.Width, H = Engine.Height;
            bool inPreview = input.MousePosition.X > W * 0.62f && input.MousePosition.Y > H * 0.12f && input.MousePosition.Y < H * 0.72f;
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
                _selPulse = 1f;
                GameApp.Instance.SaveProfile();
                try { Engine.Renderer.Particles.Burst(ParticlePreset.Sparkle, new Vector3(0, 0.9f, 0), Vector3.UnitY, 30); } catch (Exception) { }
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
            _selPulse = 1f;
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
            _stage.Render();
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            ui.Begin(Engine.Width, Engine.Height);
            _stage.Draw(ui);
            _gui.Begin(dt);
            _gui.Interactive = _confirmItem == null;

            // readability gradients: left side darker, top + bottom bands
            ui.FillRectGradient(new RectF(0, 0, W, 90 * s), new Vector4(0.01f, 0.03f, 0.08f, 0.75f), new Vector4(0.01f, 0.03f, 0.08f, 0f));
            ui.FillRect(new RectF(0, 0, W * 0.6f, H), new Vector4(0.01f, 0.03f, 0.08f, 0.38f));
            ui.FillRectGradient(new RectF(0, H - 110 * s, W, 110 * s), new Vector4(0.01f, 0.03f, 0.08f, 0f), new Vector4(0.01f, 0.03f, 0.08f, 0.85f));

            float intro = Ease(_intro);
            UiKit.Title(ui, T("shop.title"), W * 0.6f, s);

            // ---- balance (top right) - diamonds are shown only in this scene ----
            string bal = _shop.Profile.Diamonds.ToString();
            float bw = ui.MeasureText(bal, 28 * s, true).X + 90 * s;
            var balR = new RectF(W - bw - 24 * s, 16 * s - (1f - intro) * 60 * s, bw, 46 * s);
            ui.FillRoundedRect(new RectF(balR.X, balR.Y + 3 * s, balR.W, balR.H), 23 * s, new Vector4(0, 0, 0, 0.35f));
            ui.FillRoundedRect(balR, 23 * s, new Vector4(0.06f, 0.16f, 0.32f, 0.95f), new Vector4(0.02f, 0.07f, 0.16f, 0.95f));
            ui.FillSheen(balR, 23 * s, (_time * 0.18f) % 1f, new Vector4(1, 1, 1, 0.12f));
            ui.StrokeRoundedRect(balR, 23 * s, new Vector4(0.45f, 0.8f, 1f, 0.9f));
            ui.DrawDiamondIcon(new Vector2(balR.X + 30 * s, balR.Center.Y), 30 * s);
            ui.DrawTextShadow(bal, new Vector2(balR.X + 56 * s, balR.Y + 8 * s), 28 * s, Vector4.One, TextAlign.Left, true, 1.5f * s);
            ui.DrawTextShadow(T("shop.balance"), new Vector2(balR.X - 10 * s, balR.Y + 14 * s), 16 * s, Gui.TextDim, TextAlign.Right, false, 1f);

            // ---- category sidebar ----
            float sx = 24 * s - (1f - intro) * 240 * s, sy = 88 * s;
            var sideR = new RectF(sx, sy, 196 * s, 3 * 104 * s + 16 * s);
            ui.FillRoundedRect(sideR, 14 * s, new Vector4(0.04f, 0.1f, 0.22f, 0.88f), new Vector4(0.02f, 0.05f, 0.12f, 0.88f));
            ui.StrokeRoundedRect(sideR, 14 * s, new Vector4(0.4f, 0.65f, 1f, 0.35f));
            Texture2D[] catIcons = { _catColors, _catAcc, _catChal };
            string[] catNames = { T("shop.cat_colors"), T("shop.cat_accessories"), T("shop.cat_challenges") };
            for (int i = 0; i < 3; i++)
            {
                var cr = new RectF(sideR.X + 8 * s, sideR.Y + 8 * s + i * 104 * s, sideR.W - 16 * s, 96 * s);
                bool cur = (int)_tab == i;
                bool hov = _gui.Interactive && cr.Contains(Engine.Input.MousePosition);
                float h = HoverAnim("cat" + i, hov || cur, dt);
                if (cur)
                {
                    ui.FillRoundedRect(cr, 12 * s, new Vector4(0.18f, 0.42f, 0.85f, 0.95f), new Vector4(0.08f, 0.22f, 0.55f, 0.95f));
                    ui.FillRoundedRect(new RectF(cr.X - 2 * s, cr.Y + 18 * s, 5 * s, cr.H - 36 * s), 2.5f * s, new Vector4(1f, 0.85f, 0.3f, 1f));
                    ui.FillSheen(cr, 12 * s, (_time * 0.25f) % 1f, new Vector4(1, 1, 1, 0.1f));
                }
                else if (h > 0.01f) ui.FillRoundedRect(cr, 12 * s, new Vector4(1, 1, 1, 0.07f * h));
                float isz = (52f + 6f * h) * s;
                var ir = new RectF(cr.Center.X - isz * 0.5f, cr.Y + 8 * s - 3 * s * h, isz, isz);
                if (catIcons[i] != null) ui.DrawTexture(catIcons[i], ir, new Vector4(1, 1, 1, 1));
                else ui.FillCircle(ir.Center, isz * 0.45f, new Vector4(0.3f, 0.55f, 0.95f, 1));
                ui.DrawTextShadow(catNames[i], new Vector2(cr.Center.X, cr.Bottom - 30 * s), 15 * s, cur ? Vector4.One : new Vector4(0.85f, 0.9f, 1f, 0.9f), TextAlign.Center, true, 1f);
                if (hov && Engine.Input.MouseReleased(0)) SetTab((Tab)i);
            }
            // 0.3: cases, birds for diamonds and skins live on their own screen
            if (_gui.Button(new RectF(sideR.X, sideR.Bottom + 12 * s, sideR.W, 62 * s), T("shop.cases_button"), ButtonStyle.Green, true, 15)) GameApp.Go("cases");

            // ---- content ----
            float cx = 236 * s, cw = W * 0.6f - cx - 6 * s;
            float slide = (1f - Ease(_tabAnim)) * 30 * s;
            float alpha = Ease(_tabAnim);
            if (_tab == Tab.Challenges)
            {
                var area = new RectF(cx + slide, 88 * s, cw, H - 88 * s - 100 * s);
                DrawChallenges(area, s, alpha);
            }
            else
            {
                var banner = new RectF(cx, 88 * s - (1f - intro) * 30 * s, cw, 118 * s);
                DrawFeatured(banner, s);
                var area = new RectF(cx + slide, banner.Bottom + 14 * s, cw, H - banner.Bottom - 14 * s - 100 * s);
                DrawGrid(area, s, dt, alpha);
            }

            // ---- preview + item panel (right) ----
            DrawPreviewPanel(W, H, s, intro);

            // ---- footer ----
            if (_gui.Button(new RectF(24 * s, H - 74 * s, 200 * s, 56 * s), T("menu.back"), ButtonStyle.Grey)) GameApp.Go("menu");
            ui.DrawTextShadow(T("shop.cosmetic_only"), new Vector2(240 * s, H - 70 * s), 14 * s, Gui.TextDim, TextAlign.Left, false, 1f);
            ui.DrawTextShadow(T("shop.earn_hint"), new Vector2(240 * s, H - 46 * s), 14 * s, Gui.TextDim, TextAlign.Left, false, 1f);

            if (_errorTime > 0 || _successTime > 0)
            {
                bool err = _errorTime > 0;
                float t = err ? _errorTime : _successTime;
                float a = Math.Min(1f, t);
                float pop = Ease(Math.Min(1f, (3f - t) * 5f));
                var mr = RectF.Centered(new Vector2(W * 0.3f + 110 * s, H - 140 * s + (1f - pop) * 20 * s), ui.MeasureText(_message, 20 * s, true).X + 60 * s, 46 * s);
                ui.FillRoundedRect(new RectF(mr.X, mr.Y + 4 * s, mr.W, mr.H), 12 * s, new Vector4(0, 0, 0, 0.35f * a));
                ui.FillRoundedRect(mr, 12 * s, err ? new Vector4(0.7f, 0.14f, 0.1f, 0.95f * a) : new Vector4(0.14f, 0.55f, 0.2f, 0.95f * a), err ? new Vector4(0.45f, 0.06f, 0.05f, 0.95f * a) : new Vector4(0.06f, 0.32f, 0.1f, 0.95f * a));
                ui.StrokeRoundedRect(mr, 12 * s, new Vector4(1, 1, 1, 0.5f * a));
                ui.DrawTextShadow(_message, new Vector2(mr.Center.X, mr.Y + 11 * s), 20 * s, new Vector4(1, 1, 1, a), TextAlign.Center, true, 1f);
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

        void DrawFeatured(RectF r, float s)
        {
            var ui = Engine.UI;
            var it = FeaturedItem();
            if (it == null) return;
            var rar = RarityOf(it);
            ui.FillRoundedRect(new RectF(r.X, r.Y + 4 * s, r.W, r.H), 14 * s, new Vector4(0, 0, 0, 0.35f));
            if (_banner != null)
            {
                ui.PushClip(r);
                ui.DrawTexture(_banner, r, new Vector4(1, 1, 1, 1), new RectF((_time * 0.01f) % 1f, 0, 0.75f, 1));
                ui.PopClip();
            }
            else ui.FillRoundedRect(r, 14 * s, new Vector4(0.1f, 0.3f, 0.7f, 1f), new Vector4(0.03f, 0.1f, 0.3f, 1f));
            ui.FillRectGradient(new RectF(r.X, r.Y, r.W, r.H), new Vector4(0, 0, 0, 0f), new Vector4(0, 0, 0, 0.35f));
            ui.FillSheen(r, 14 * s, (_time * 0.12f) % 1f, new Vector4(1, 1, 1, 0.1f));
            ui.StrokeRoundedRect(r, 14 * s, RarityColors[(int)rar] * new Vector4(1, 1, 1, 0.8f));
            // item icon
            var icon = new RectF(r.X + 16 * s, r.Y + 12 * s, r.H - 24 * s, r.H - 24 * s);
            DrawItemIcon(ui, icon, it, s);
            float tx = icon.Right + 18 * s;
            UiKit.Badge(ui, new Vector2(tx + 44 * s, r.Y + 22 * s), T("shop.featured"), new Vector4(0.9f, 0.35f, 0.15f, 1f), s);
            ui.DrawTextOutlined(T(it.NameKey), new Vector2(tx, r.Y + 38 * s), 30 * s, Vector4.One, new Vector4(0.85f, 0.92f, 1f, 1f), new Vector4(0.02f, 0.05f, 0.15f, 0.9f), 1.4f * s, TextAlign.Left, true, 1f * s, 2f * s);
            ui.DrawTextShadow(T(RarityKeys[(int)rar]), new Vector2(tx, r.Y + 78 * s), 15 * s, RarityColors[(int)rar], TextAlign.Left, true, 1f);
            var vb = new RectF(r.Right - 150 * s, r.Center.Y - 24 * s, 130 * s, 48 * s);
            if (_gui.Button(vb, T("shop.view"), _selected == it.Id ? ButtonStyle.Green : ButtonStyle.Gold, true, 18))
            {
                if (it.Category == ShopCategory.FeatherColor && _tab != Tab.Colors) { _tab = Tab.Colors; _tabAnim = 0f; }
                if (it.Category == ShopCategory.Accessory && _tab != Tab.Accessories) { _tab = Tab.Accessories; _tabAnim = 0f; }
                Select(it.Id);
            }
        }

        void DrawItemIcon(UIRenderer ui, RectF icon, ShopItem it, float s)
        {
            var rar = RarityOf(it);
            ui.FillRoundedRect(icon, 10 * s, new Vector4(0.08f, 0.12f, 0.22f, 0.95f), new Vector4(0.03f, 0.05f, 0.1f, 0.95f));
            ui.FillCircle(icon.Center, icon.W * 0.42f, RarityColors[(int)rar] * new Vector4(1, 1, 1, 0.18f));
            var inner = new RectF(icon.X + icon.W * 0.16f, icon.Y + icon.H * 0.16f, icon.W * 0.68f, icon.H * 0.68f);
            if (it.Category == ShopCategory.FeatherColor) DrawSwatch(ui, inner, it, s);
            else AccessoryIcon.Draw(ui, inner, it.Id, s);
            var frame = _rarityTex[(int)rar];
            if (frame != null) ui.DrawTexture(frame, icon.Inflate(icon.W * 0.04f), new Vector4(1, 1, 1, 1));
            else ui.StrokeRoundedRect(icon, 10 * s, RarityColors[(int)rar]);
        }

        void DrawGrid(RectF area, float s, float dt, float alpha)
        {
            var ui = Engine.UI;
            var cat = _tab == Tab.Colors ? ShopCategory.FeatherColor : ShopCategory.Accessory;
            _items.Clear();
            foreach (var it in ShopCatalog.Items) if (it.Category == cat) _items.Add(it);
            int cols = 4;
            float gap = 12 * s;
            float cw = (area.W - gap * (cols - 1)) / cols;
            int rows = (_items.Count + cols - 1) / cols;
            float ch = Math.Min(cw * 1.22f, (area.H - gap * (rows - 1)) / Math.Max(1, rows));
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                var rar = RarityOf(it);
                var rc = RarityColors[(int)rar];
                var r0 = new RectF(area.X + (i % cols) * (cw + gap), area.Y + (i / cols) * (ch + gap), cw, ch);
                bool sel = _selected == it.Id;
                bool owned = _shop.Profile.Owns(it.Id);
                bool equipped = _shop.IsEquipped(Bird, it.Id);
                bool hover = _gui.Interactive && r0.Contains(Engine.Input.MousePosition);
                float h = HoverAnim(it.Id, hover, dt);
                // staggered entrance
                float ent = Ease(Math.Min(1f, _intro * 1.6f - i * 0.05f)) * alpha;
                if (ent <= 0.01f) continue;
                var r = new RectF(r0.X, r0.Y - h * 5 * s + (1f - ent) * 16 * s, r0.W, r0.H);
                float a = ent;
                ui.FillRoundedRect(new RectF(r.X + 2 * s, r.Y + (4 + 4 * h) * s, r.W, r.H), 12 * s, new Vector4(0, 0, 0, (0.3f + 0.15f * h) * a));
                if (sel)
                {
                    float pulse = 0.5f + 0.5f * (float)Math.Sin(_time * 4f);
                    ui.FillRoundedRect(r.Inflate((4 + 2 * pulse + 6 * _selPulse) * s), 15 * s, new Vector4(1f, 0.85f, 0.3f, (0.55f + 0.35f * pulse) * a));
                }
                ui.FillRoundedRect(r, 12 * s, new Vector4(0.12f + 0.08f * h, 0.24f + 0.1f * h, 0.48f + 0.12f * h, 0.96f * a), new Vector4(0.04f, 0.09f, 0.2f, 0.96f * a));
                ui.FillRect(new RectF(r.X + 10 * s, r.Y, r.W - 20 * s, 3 * s), rc * new Vector4(1, 1, 1, 0.9f * a));
                if (h > 0.02f) ui.FillSheen(r, 12 * s, (_time * 0.5f) % 1f, new Vector4(1, 1, 1, 0.12f * h * a));
                ui.StrokeRoundedRect(r, 12 * s, new Vector4(rc.X, rc.Y, rc.Z, (0.35f + 0.4f * h) * a));
                float isz = Math.Min(r.W - 34 * s, r.H - 80 * s);
                var icon = new RectF(r.Center.X - isz * 0.5f, r.Y + 12 * s, isz, isz);
                DrawItemIcon(ui, icon, it, s);
                ui.DrawTextShadow(ui.Wrap(T(it.NameKey), 14 * s, r.W - 12 * s, true), new Vector2(r.Center.X, icon.Bottom + 6 * s), 14 * s, new Vector4(1, 1, 1, a), TextAlign.Center, true, 1f);
                if (!owned)
                {
                    string price = it.Price.ToString();
                    float pw = ui.MeasureText(price, 19 * s, true).X;
                    bool afford = _shop.Profile.Diamonds >= it.Price;
                    ui.DrawDiamondIcon(new Vector2(r.Center.X - pw / 2 - 8 * s, r.Bottom - 18 * s), 17 * s);
                    ui.DrawTextShadow(price, new Vector2(r.Center.X - pw / 2 + 6 * s, r.Bottom - 30 * s), 19 * s, afford ? new Vector4(1, 1, 1, a) : new Vector4(1f, 0.55f, 0.5f, a), TextAlign.Left, true, 1f);
                }
                else UiKit.Badge(ui, new Vector2(r.Center.X, r.Bottom - 18 * s), T(equipped ? "shop.equipped" : "shop.owned"), equipped ? new Vector4(0.2f, 0.65f, 0.25f, a) : new Vector4(0.35f, 0.45f, 0.6f, a), s);
                // corner ribbon
                if (equipped || owned)
                {
                    var cr = new Vector2(r.Right - 14 * s, r.Y + 14 * s);
                    ui.FillCircle(cr, 10 * s, equipped ? new Vector4(0.25f, 0.75f, 0.3f, a) : new Vector4(0.4f, 0.5f, 0.65f, a));
                    // drawn check mark
                    ui.DrawTextureRotated(null, cr + new Vector2(-3.2f * s, 2.2f * s), new Vector2(2.6f * s, 7f * s), -0.75f, new Vector4(1, 1, 1, a));
                    ui.DrawTextureRotated(null, cr + new Vector2(2.2f * s, -0.6f * s), new Vector2(2.6f * s, 12f * s), 0.65f, new Vector4(1, 1, 1, a));
                }
                if (hover && Engine.Input.MouseReleased(0)) Select(it.Id);
            }
        }

        void DrawPreviewPanel(float W, float H, float s, float intro)
        {
            var ui = Engine.UI;
            float px = W * 0.62f, pw = W - px - 24 * s;
            // pedestal glow under the bird
            Vector2 ped = new Vector2(px + pw * 0.5f, H * 0.62f);
            ui.FillCircle(ped, 150 * s, new Vector4(0.4f, 0.7f, 1f, 0.05f));
            ui.FillCircle(ped, 90 * s, new Vector4(0.5f, 0.8f, 1f, 0.05f));
            ui.DrawTextShadow(T("shop.drag_rotate"), new Vector2(ped.X, H - 266 * s), 13 * s, new Vector4(1, 1, 1, 0.55f), TextAlign.Center, false, 1f);

            var side = new RectF(px + (1f - intro) * 300 * s, H - 236 * s, pw, 212 * s);
            ui.FillRoundedRect(new RectF(side.X, side.Y + 5 * s, side.W, side.H), 16 * s, new Vector4(0, 0, 0, 0.35f));
            ui.FillRoundedRect(side, 16 * s, new Vector4(0.06f, 0.14f, 0.3f, 0.94f), new Vector4(0.02f, 0.06f, 0.15f, 0.94f));
            ui.StrokeRoundedRect(side, 16 * s, new Vector4(0.45f, 0.7f, 1f, 0.45f));
            int nb = _gui.Selector(new RectF(side.X + 16 * s, side.Y + 12 * s, side.W - 32 * s, 40 * s), T("shop.for_bird"), _birdIndex, BirdNames());
            if (nb != _birdIndex) { _birdIndex = nb; }
            if (_selected == null || _tab == Tab.Challenges) return;
            var it = ShopCatalog.Get(_selected);
            if (it == null) return;
            var rar = RarityOf(it);
            var icon = new RectF(side.X + 16 * s, side.Y + 62 * s, 64 * s, 64 * s);
            DrawItemIcon(ui, icon, it, s);
            ui.DrawTextShadow(T(it.NameKey), new Vector2(icon.Right + 14 * s, icon.Y + 6 * s), 22 * s, Vector4.One, TextAlign.Left, true, 1.5f * s);
            ui.DrawTextShadow(T(RarityKeys[(int)rar]) + "  -  " + T(it.Category == ShopCategory.FeatherColor ? "shop.cat_colors" : "shop.cat_accessories"),
                new Vector2(icon.Right + 14 * s, icon.Y + 38 * s), 14 * s, RarityColors[(int)rar], TextAlign.Left, true, 1f);
            var br = new RectF(side.X + 16 * s, side.Bottom - 70 * s, side.W - 32 * s, 54 * s);
            if (!_shop.Profile.Owns(it.Id))
            {
                bool afford = _shop.CanAfford(it.Id);
                string label = T("shop.buy") + "     " + it.Price;
                if (_gui.Button(br, label, afford ? ButtonStyle.Green : ButtonStyle.Grey, true, 22))
                {
                    if (afford) { _confirmItem = it.Id; _confirmAnim = 0f; Engine.Audio.PlayUI("ui/open"); }
                    else { Engine.Audio.PlayUI("ui/error"); _message = T("shop.not_enough"); _errorTime = 3f; }
                }
                var m = ui.MeasureText(label, 22 * s, true);
                ui.DrawDiamondIcon(new Vector2(br.Center.X - m.X / 2 + ui.MeasureText(T("shop.buy") + "  ", 22 * s, true).X + 6 * s, br.Center.Y), 18 * s);
            }
            else if (_shop.IsEquipped(Bird, it.Id))
            {
                if (_gui.Button(br, T("shop.unequip"), ButtonStyle.Red, true, 22)) { _shop.Unequip(Bird, it.Id); GameApp.Instance.SaveProfile(); Engine.Audio.PlayUI("ui/click"); }
            }
            else if (_gui.Button(br, T("shop.equip"), ButtonStyle.Blue, true, 22)) { _shop.Equip(Bird, it.Id); _selPulse = 1f; GameApp.Instance.SaveProfile(); Engine.Audio.PlayUI("ui/click"); }
        }

        static void DrawSwatch(UIRenderer ui, RectF r, ShopItem it, float s)
        {
            ui.FillRoundedRect(r, r.W / 2, it.Primary, it.Secondary);
            ui.FillRoundedRect(new RectF(r.X + r.W * 0.18f, r.Y + r.H * 0.1f, r.W * 0.64f, r.H * 0.3f), r.H * 0.15f, new Vector4(1, 1, 1, 0.35f), new Vector4(1, 1, 1, 0.02f));
            ui.StrokeRoundedRect(r, r.W / 2, new Vector4(1, 1, 1, 0.5f));
        }

        void DrawChallenges(RectF area, float s, float alpha)
        {
            var ui = Engine.UI;
            ui.FillRoundedRect(area, 14 * s, new Vector4(0.03f, 0.08f, 0.18f, 0.85f * alpha));
            ui.StrokeRoundedRect(area, 14 * s, new Vector4(0.4f, 0.65f, 1f, 0.35f * alpha));
            float rowH = 58 * s;
            var view = new RectF(area.X + 8 * s, area.Y + 8 * s, area.W - 16 * s, area.H - 16 * s);
            float y = _gui.BeginScrollView(view, "shop_challenges", Achievements.Defs.Count * rowH + 8 * s);
            int i = 0;
            foreach (var d in Achievements.Defs)
            {
                bool done = _ach.IsUnlocked(d.Id);
                var r = new RectF(view.X + 6 * s, y + i * rowH, view.W - 24 * s, rowH - 8 * s);
                i++;
                ui.FillRoundedRect(r, 10 * s, done ? new Vector4(0.1f, 0.38f, 0.16f, 0.9f * alpha) : new Vector4(0.07f, 0.16f, 0.32f, 0.9f * alpha), done ? new Vector4(0.05f, 0.22f, 0.08f, 0.9f * alpha) : new Vector4(0.03f, 0.08f, 0.18f, 0.9f * alpha));
                ui.FillRect(new RectF(r.X, r.Y + 8 * s, 4 * s, r.H - 16 * s), done ? new Vector4(0.45f, 1f, 0.5f, alpha) : new Vector4(0.4f, 0.65f, 1f, alpha));
                var ic = new Vector2(r.X + 30 * s, r.Center.Y);
                if (_catChal != null) ui.DrawTexture(_catChal, RectF.Centered(ic, 34 * s, 34 * s), new Vector4(1, 1, 1, done ? alpha : 0.45f * alpha));
                ui.DrawTextShadow(T(d.NameKey), new Vector2(r.X + 56 * s, r.Y + 6 * s), 16 * s, done ? new Vector4(0.65f, 1f, 0.65f, alpha) : new Vector4(1, 1, 1, alpha), TextAlign.Left, true, 1f);
                ui.DrawTextShadow(T(d.DescKey), new Vector2(r.X + 56 * s, r.Y + 27 * s), 12 * s, Gui.TextDim, TextAlign.Left, false, 1f);
                var bar = new RectF(r.Right - 260 * s, r.Y + 16 * s, 150 * s, 16 * s);
                float prog = _ach.Progress(d);
                _gui.Bar(bar, prog, done ? new Vector4(0.4f, 0.9f, 0.45f, 1) : new Vector4(0.35f, 0.75f, 1f, 1), null, ((int)Math.Min(d.Target, _shop.Profile.GetStat(d.Stat))) + "/" + (int)d.Target);
                ui.DrawDiamondIcon(new Vector2(r.Right - 80 * s, r.Center.Y), 18 * s);
                ui.DrawTextShadow("+" + d.Reward, new Vector2(r.Right - 66 * s, r.Y + 13 * s), 17 * s, Gui.Accent, TextAlign.Left, true, 1f);
            }
            _gui.EndScrollView();
        }

        void DrawConfirm(float W, float H, float s)
        {
            var ui = Engine.UI;
            _gui.Interactive = true;
            float a = Ease(_confirmAnim);
            UiKit.Dim(ui, W, H, 0.6f * a);
            var it = ShopCatalog.Get(_confirmItem);
            if (it == null) { _confirmItem = null; return; }
            var rar = RarityOf(it);
            float sc = 0.9f + 0.1f * a;
            var d = RectF.Centered(new Vector2(W / 2, H / 2 + (1f - a) * 20 * s), 600 * s * sc, 300 * s * sc);
            _gui.Panel(d, T("shop.confirm_title"));
            var icon = new RectF(d.X + 28 * s, d.Y + 70 * s, 120 * s, 120 * s);
            DrawItemIcon(ui, icon, it, s);
            float tx = icon.Right + 22 * s;
            ui.DrawTextShadow(T(it.NameKey), new Vector2(tx, icon.Y), 24 * s, Vector4.One, TextAlign.Left, true, 1.5f * s);
            ui.DrawTextShadow(T(RarityKeys[(int)rar]), new Vector2(tx, icon.Y + 32 * s), 15 * s, RarityColors[(int)rar], TextAlign.Left, true, 1f);
            UiKit.Paragraph(ui, Localization.Format("shop.confirm", T(it.NameKey), it.Price), new Vector2(tx, icon.Y + 58 * s), 16 * s, d.Right - tx - 24 * s, new Vector4(1, 1, 1, 0.92f));
            ui.DrawDiamondIcon(new Vector2(tx + 10 * s, icon.Bottom - 2 * s), 20 * s);
            ui.DrawTextShadow(Localization.Format("shop.after_purchase", _shop.Profile.Diamonds - it.Price), new Vector2(tx + 26 * s, icon.Bottom - 13 * s), 15 * s, Gui.TextDim, TextAlign.Left, false, 1f);
            if (_gui.Button(new RectF(d.X + 28 * s, d.Bottom - 74 * s, 250 * s, 54 * s), T("shop.buy") + "  " + it.Price, ButtonStyle.Green, true, 20)) { Buy(_confirmItem); _confirmItem = null; }
            else if (_gui.Button(new RectF(d.Right - 278 * s, d.Bottom - 74 * s, 250 * s, 54 * s), T("menu.cancel"), ButtonStyle.Grey, true, 20)) { _confirmItem = null; Engine.Audio.PlayUI("ui/close"); }
            else if (Engine.Input.WasPressed(Silk.NET.Input.Key.Enter)) { Buy(_confirmItem); _confirmItem = null; }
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
