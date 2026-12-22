using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Core;
using BirdGame.Gameplay;
using BirdGame.Rendering;
using BirdGame.UI;

namespace BirdGame.Scenes
{
    /// <summary>
    /// 0.3 CASES screen (from the Shop): three tabs.
    /// CASES — the cases on sale today (event cases only in their dates), their drop chances, and the opening animation
    /// (a reel that spins and stops on the reward). BIRDS — buy birds for diamonds (free / case-only birds are marked).
    /// SKINS — equip the skins won from cases. Automation: --set tab=birds|skins, --set case=ID (select), --set open=T (open at T s),
    /// --set date=YYYY-MM-DD (pretend today is that date).
    /// </summary>
    public sealed class CasesScene : Scene
    {
        enum Tab { Cases, Birds, Skins }
        Tab _tab;
        MenuStage _stage;
        Gui _gui;
        float _time;
        string _selCase = "case_common", _selBird, _selSkin;
        DateTime _today = DateTime.Today;
        readonly Random _rng = new Random();
        readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();
        string _message; float _messageTime;

        // opening animation
        bool _opening;
        float _openTime;
        CaseReward _reward;
        readonly List<CaseDrop> _reel = new List<CaseDrop>();
        const int ReelLength = 46, ReelWin = 40;
        const float SpinTime = 5.2f;
        float _reelJitter;

        static string T(string k) { return Localization.T(k); }
        PlayerProfile Profile { get { return GameApp.Instance.Profile; } }

        public override void Enter()
        {
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            _stage = new MenuStage(Engine) { ScreenOffset = 1.25f };
            var app = GameApp.Instance;
            _selBird = app.SelectedBird;
            _stage.SetBird(_selBird, ShopService.AppearanceFor(app.Profile, _selBird));
            var a = GameArgs.Current;
            if (a.Get("tab") == "birds") _tab = Tab.Birds;
            if (a.Get("tab") == "skins") _tab = Tab.Skins;
            DateTime d;
            if (a.Has("date") && DateTime.TryParseExact(a.Get("date"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) _today = d;
            if (a.Has("case") && CaseCatalog.Get(a.Get("case")) != null) _selCase = a.Get("case");
            Engine.Input.CursorLocked = false;
            Engine.Audio.PlayMusic("music/main_menu", 2f);
        }

        public override void Exit() { if (_stage != null) _stage.Dispose(); }

        Texture2D Tex(string path)
        {
            Texture2D t;
            if (!_tex.TryGetValue(path, out t)) { t = BirdGame.Rendering.Tex.Ui(Engine.Assets, path); _tex[path] = t; }
            return t;
        }

        public override void Update(float dt)
        {
            _time += dt;
            _stage.Update(dt);
            if (_messageTime > 0) _messageTime -= dt;
            var a = GameArgs.Current;
            if (a.Has("open") && !_opening && _reward == null && _time >= a.GetFloat("open", 1f)) Open(_selCase);
            if (_opening)
            {
                _openTime += dt;
                if (Engine.Input.ActionPressed("Pause") && _openTime > SpinTime) CloseOpening();
                return;
            }
            if (Engine.Input.ActionPressed("Pause")) { Engine.Audio.PlayUI("ui/back"); GameApp.Go("shop"); }
        }

        // ================= opening =================
        void Open(string caseId)
        {
            CaseReward r;
            var res = CaseService.Open(Profile, caseId, _rng, _today, out r);
            if (res == OpenResult.NotEnoughDiamonds) { Toast(T("shop.not_enough")); Engine.Audio.PlayUI("ui/error"); return; }
            if (res != OpenResult.Opened) { Toast(T("case.not_available")); Engine.Audio.PlayUI("ui/error"); return; }
            GameApp.Instance.SaveProfile();
            _reward = r;
            // the reel: random drops of this case, the real reward at ReelWin
            var c = CaseCatalog.Get(caseId);
            _reel.Clear();
            for (int i = 0; i < ReelLength; i++) _reel.Add(i == ReelWin ? r.Drop : CaseCatalog.Roll(c, _rng));
            _reelJitter = (float)_rng.NextDouble() * 0.7f - 0.35f;
            _opening = true; _openTime = 0f;
            Engine.Audio.PlayUI("ui/open");
            Log.Info("Case " + caseId + " opened: " + Describe(r) + (r.Duplicate ? " (duplicate, +" + r.Diamonds + " diamonds)" : ""));
        }

        void CloseOpening()
        {
            _opening = false; _revealed = false; _lastTick = -1;
            if (_reward != null && _reward.Bird != null && BirdEconomy.Owns(Profile, _reward.Bird)) ShowBird(_reward.Bird);
            _reward = null;
        }

        void ShowBird(string bird)
        {
            _selBird = bird;
            _stage.SetBird(bird, ShopService.AppearanceFor(Profile, bird));
        }

        void Toast(string m) { _message = m; _messageTime = 2.5f; }

        /// <summary>Rarity tier of a drop from its chance: 0 common .. 4 legendary.</summary>
        static int Tier(CaseDef c, CaseDrop d)
        {
            float p = c.Percent(d);
            return p >= 20f ? 0 : p >= 5f ? 1 : p >= 1f ? 2 : p >= 0.3f ? 3 : 4;
        }

        static readonly Vector4[] TierColors =
        {
            new Vector4(0.55f, 0.68f, 0.85f, 1f), new Vector4(0.35f, 0.85f, 0.4f, 1f), new Vector4(0.7f, 0.4f, 1f, 1f),
            new Vector4(1f, 0.3f, 0.3f, 1f), new Vector4(1f, 0.8f, 0.2f, 1f),
        };

        static string DropName(CaseDrop d)
        {
            switch (d.Kind)
            {
                case CaseDropKind.RandomCosmetic: return T("case.drop_cosmetic");
                case CaseDropKind.RandomBird: return T("case.drop_random_bird");
                case CaseDropKind.Bird: return T("bird." + d.Bird);
                case CaseDropKind.Skin: return T("shop.item." + d.Skin);
                case CaseDropKind.SkinChoice: return T("shop.item." + d.Choices[0]) + " / " + T("bird." + ShopCatalog.Get(d.Choices[1]).Bird);
                case CaseDropKind.BirdAndSkin: return T("bird." + d.Bird) + " + " + T("shop.item." + d.Skin);
                case CaseDropKind.Diamonds: return Localization.Format("case.diamonds", d.Diamonds);
            }
            return "?";
        }

        static string Describe(CaseReward r)
        {
            if (r.Kind == CaseDropKind.Diamonds) return Localization.Format("case.diamonds", r.Diamonds);
            if (r.Kind == CaseDropKind.BirdAndSkin) return T("bird." + r.Bird) + " + " + T("shop.item." + r.ItemId);
            if (r.ItemId != null) return T("shop.item." + r.ItemId);
            if (r.Bird != null) return T("bird." + r.Bird);
            return "?";
        }

        string DropIcon(CaseDrop d)
        {
            switch (d.Kind)
            {
                case CaseDropKind.Diamonds: return "textures/ui/cases/reward_diamonds.png";
                case CaseDropKind.Bird: case CaseDropKind.RandomBird: case CaseDropKind.BirdAndSkin: return "textures/ui/cases/reward_bird.png";
                default: return "textures/ui/cases/reward_skin.png";
            }
        }

        // ================= render =================
        public override void Render(float dt)
        {
            _stage.Render();
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            ui.Begin(Engine.Width, Engine.Height);
            _stage.Draw(ui);
            _gui.Begin(dt);
            _gui.Interactive = !_opening;
            UiKit.Title(ui, T("case.title"), W, s);
            ui.DrawTextShadow("◆ " + Profile.Diamonds, new Vector2(W - 28 * s, 20 * s), 26 * s, new Vector4(0.55f, 0.9f, 1f, 1), TextAlign.Right, true, 2 * s);

            // tabs
            string[] tabs = { T("case.tab_cases"), T("case.tab_birds"), T("case.tab_skins") };
            for (int i = 0; i < 3; i++)
            {
                var r = new RectF(40 * s + i * 186 * s, 82 * s, 176 * s, 46 * s);
                if (_gui.Button(r, tabs[i], (int)_tab == i ? ButtonStyle.Blue : ButtonStyle.Tab, true, 17)) _tab = (Tab)i;
            }
            var area = new RectF(40 * s, 140 * s, Math.Min(W * 0.62f, W - 420 * s), H - 230 * s);
            if (_tab == Tab.Cases) DrawCases(ui, s, area);
            else if (_tab == Tab.Birds) DrawBirds(ui, s, area);
            else DrawSkins(ui, s, area);

            if (_gui.Button(new RectF(24 * s, H - 76 * s, 220 * s, 56 * s), T("menu.back"), ButtonStyle.Grey)) GameApp.Go("shop");
            if (_messageTime > 0 && _message != null)
                ui.DrawTextShadow(_message, new Vector2(W / 2, H - 120 * s), 20 * s, new Vector4(1f, 0.8f, 0.5f, Math.Min(1f, _messageTime)), TextAlign.Center, true, 1.5f * s);
            if (_opening) DrawOpening(ui, s, W, H, dt);
            UiKit.Footer(ui, W, H, s);
            _gui.End();
            ui.End();
        }

        void DrawCases(UIRenderer ui, float s, RectF area)
        {
            var avail = new List<CaseDef>();
            foreach (var c in CaseCatalog.All) if (c.Available(_today)) avail.Add(c);
            if (CaseCatalog.Get(_selCase) == null || !CaseCatalog.Get(_selCase).Available(_today)) _selCase = avail.Count > 0 ? avail[0].Id : null;
            // case cards (left part)
            float listW = area.W * 0.56f;
            int cols = 3;
            float cw = (listW - (cols - 1) * 10 * s) / cols, ch = cw * 1.18f;
            for (int i = 0; i < avail.Count; i++)
            {
                var c = avail[i];
                var r = new RectF(area.X + (i % cols) * (cw + 10 * s), area.Y + (i / cols) * (ch + 10 * s), cw, ch);
                bool sel = c.Id == _selCase;
                ui.FillRoundedRect(r, 12 * s, sel ? new Vector4(0.16f, 0.32f, 0.62f, 0.95f) : new Vector4(0.04f, 0.1f, 0.22f, 0.85f));
                ui.StrokeRoundedRect(r, 12 * s, sel ? new Vector4(1f, 0.85f, 0.3f, 1f) : new Vector4(0.4f, 0.65f, 1f, 0.35f));
                var icon = Tex(c.Icon);
                float isz = Math.Min(r.W - 16 * s, r.H - 56 * s);
                float bob = sel ? (float)Math.Sin(_time * 3f) * 3f * s : 0f;
                if (icon != null) ui.DrawTexture(icon, new RectF(r.Center.X - isz / 2, r.Y + 6 * s + bob, isz, isz), Vector4.One);
                ui.DrawTextShadow(T(c.NameKey), new Vector2(r.Center.X, r.Bottom - 46 * s), 14 * s, Vector4.One, TextAlign.Center, true, 1f);
                ui.DrawTextShadow("◆ " + c.Price, new Vector2(r.Center.X, r.Bottom - 26 * s), 15 * s, new Vector4(0.55f, 0.9f, 1f, 1), TextAlign.Center, true, 1f);
                if (c.IsEvent) UiKit.Badge(ui, new Vector2(r.Right - 34 * s, r.Y + 12 * s), T("case.limited"), new Vector4(0.85f, 0.25f, 0.35f, 1), s, 10);
                if (_gui.Interactive && r.Contains(Engine.Input.MousePosition) && Engine.Input.MouseReleased(0) && !sel) { _selCase = c.Id; Engine.Audio.PlayUI("ui/hover"); }
            }
            if (_selCase == null) return;
            // drop table (right part)
            var cd = CaseCatalog.Get(_selCase);
            var pr = new RectF(area.X + listW + 16 * s, area.Y, area.W - listW - 16 * s, area.H);
            _gui.Panel(pr, T(cd.NameKey));
            float y = pr.Y + 58 * s, x = pr.X + 16 * s, w = pr.W - 32 * s;
            if (cd.IsEvent)
            {
                ui.DrawTextShadow(Localization.Format("case.until", cd.To.Value.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)), new Vector2(x, y), 14 * s, new Vector4(1f, 0.6f, 0.6f, 1), TextAlign.Left, true, 1f);
                y += 24 * s;
            }
            ui.DrawText(T("case.chances"), new Vector2(x, y), 14 * s, Gui.TextDim, TextAlign.Left, false); y += 24 * s;
            foreach (var d in cd.Drops)
            {
                var tc = TierColors[Tier(cd, d)];
                ui.FillRoundedRect(new RectF(x, y, 6 * s, 22 * s), 3 * s, tc);
                string pct = cd.Percent(d).ToString(cd.Percent(d) < 1f ? "0.###" : "0.#", CultureInfo.InvariantCulture) + "%";
                ui.DrawText(DropName(d), new Vector2(x + 14 * s, y + 3 * s), 13 * s, Vector4.One, TextAlign.Left, false);
                ui.DrawText(pct, new Vector2(x + w, y + 3 * s), 13 * s, tc, TextAlign.Right, true);
                y += 28 * s;
            }
            ui.DrawText(T("case.duplicates"), new Vector2(x, y + 4 * s), 11 * s, Gui.TextDim, TextAlign.Left, false);
            bool afford = Profile.Diamonds >= cd.Price;
            if (_gui.Button(new RectF(pr.X + 16 * s, pr.Bottom - 70 * s, pr.W - 32 * s, 54 * s), Localization.Format("case.open", cd.Price), ButtonStyle.Green, afford, 20)) Open(cd.Id);
        }

        void DrawBirds(UIRenderer ui, float s, RectF area)
        {
            int cols = 4;
            var ids = BirdSpecies.PlayableIds;
            float cw = (area.W - (cols - 1) * 8 * s) / cols, ch = 64 * s;
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                var r = new RectF(area.X + (i % cols) * (cw + 8 * s), area.Y + (i / cols) * (ch + 8 * s), cw, ch);
                bool owned = BirdEconomy.Owns(Profile, id), sel = id == _selBird;
                if (_gui.Button(new RectF(r.X, r.Y, r.W, r.H - 18 * s), T("bird." + id), sel ? ButtonStyle.Blue : ButtonStyle.Tab, true, 15)) ShowBird(id);
                string tag = BirdEconomy.IsFree(id) ? T("menu.free") : owned ? T("select.owned") : BirdEconomy.IsCaseOnly(id) ? T(BirdEconomy.IsRare(id) ? "select.rare" : "select.case_only") : "◆ " + BirdEconomy.PriceOf(id);
                var tcol = owned ? new Vector4(0.5f, 1f, 0.55f, 1) : BirdEconomy.IsCaseOnly(id) ? new Vector4(1f, 0.75f, 0.35f, 1) : new Vector4(0.55f, 0.9f, 1f, 1);
                ui.DrawTextShadow(tag, new Vector2(r.Center.X, r.Bottom - 16 * s), 12 * s, tcol, TextAlign.Center, true, 1f);
            }
            // buy panel for the selected bird
            float y = area.Y + ((ids.Length + cols - 1) / cols) * (ch + 8 * s) + 10 * s;
            var sp = BirdSpecies.Get(_selBird);
            ui.DrawTextShadow(T(sp.NameKey), new Vector2(area.X, y), 26 * s, Gui.Accent, TextAlign.Left, true, 2 * s);
            UiKit.Paragraph(ui, T(sp.DescriptionKey), new Vector2(area.X, y + 36 * s), 14 * s, area.W * 0.6f, Gui.TextDim);
            var br = new RectF(area.Right - 280 * s, y, 280 * s, 56 * s);
            if (BirdEconomy.Owns(Profile, _selBird)) ui.DrawTextShadow(T("select.owned"), br.Center - new Vector2(0, 10 * s), 20 * s, new Vector4(0.5f, 1f, 0.55f, 1), TextAlign.Center, true, 1.5f * s);
            else if (BirdEconomy.IsCaseOnly(_selBird))
            {
                if (_gui.Button(br, T("select.open_cases"), ButtonStyle.Blue, true, 18)) _tab = Tab.Cases;
            }
            else
            {
                int price = BirdEconomy.PriceOf(_selBird);
                if (_gui.Button(br, Localization.Format("select.buy", price), ButtonStyle.Green, Profile.Diamonds >= price, 20))
                {
                    if (BirdEconomy.Buy(Profile, _selBird) == PurchaseResult.Purchased) { Engine.Audio.PlayUI("ui/purchase"); GameApp.Instance.SaveProfile(); Toast(Localization.Format("case.bought", T(sp.NameKey))); }
                }
            }
        }

        void DrawSkins(UIRenderer ui, float s, RectF area)
        {
            float y = area.Y;
            bool any = false;
            foreach (var it in ShopCatalog.Items)
            {
                if (it.Category != ShopCategory.Skin || !Profile.Owns(it.Id)) continue;
                any = true;
                var r = new RectF(area.X, y, area.W * 0.75f, 52 * s);
                bool sel = _selSkin == it.Id;
                ui.FillRoundedRect(r, 10 * s, sel ? new Vector4(0.16f, 0.32f, 0.62f, 0.95f) : new Vector4(0.04f, 0.1f, 0.22f, 0.85f));
                var ic = Tex("textures/ui/cases/reward_skin.png");
                if (ic != null) ui.DrawTexture(ic, new RectF(r.X + 6 * s, r.Y + 4 * s, 44 * s, 44 * s), Vector4.One);
                ui.DrawTextShadow(T(it.NameKey), new Vector2(r.X + 58 * s, r.Y + 6 * s), 16 * s, Vector4.One, TextAlign.Left, true, 1f);
                ui.DrawText(T("bird." + it.Bird), new Vector2(r.X + 58 * s, r.Y + 28 * s), 12 * s, Gui.TextDim, TextAlign.Left, false);
                var shop = new ShopService(Profile);
                bool eq = shop.IsEquipped(it.Bird, it.Id);
                bool ownsBird = BirdEconomy.Owns(Profile, it.Bird);
                var b = new RectF(r.Right - 150 * s, r.Y + 8 * s, 140 * s, 36 * s);
                if (_gui.Button(b, T(eq ? "shop.unequip" : "shop.equip"), eq ? ButtonStyle.Grey : ButtonStyle.Green, true, 14))
                {
                    if (eq) shop.Unequip(it.Bird, it.Id); else shop.Equip(it.Bird, it.Id);
                    GameApp.Instance.SaveProfile();
                    _selSkin = it.Id; ShowBird(it.Bird);
                }
                if (!ownsBird) ui.DrawText(T("case.skin_needs_bird"), new Vector2(r.Right + 10 * s, r.Y + 18 * s), 11 * s, new Vector4(1f, 0.7f, 0.5f, 1), TextAlign.Left, false);
                if (_gui.Interactive && new RectF(r.X, r.Y, r.W - 160 * s, r.H).Contains(Engine.Input.MousePosition) && Engine.Input.MouseReleased(0))
                {
                    _selSkin = it.Id;
                    var app = ShopService.AppearanceFor(Profile, it.Bird);
                    ShopService.Apply(app, it.Id); // preview even when not equipped
                    _selBird = it.Bird; _stage.SetBird(it.Bird, app);
                }
                y += 58 * s;
            }
            if (!any) UiKit.Paragraph(ui, T("case.no_skins"), new Vector2(area.X, area.Y + 10 * s), 16 * s, area.W * 0.7f, Gui.TextDim);
        }

        void DrawOpening(UIRenderer ui, float s, float W, float H, float dt)
        {
            _gui.Interactive = true;
            UiKit.Dim(ui, W, H, 0.78f);
            var c = CaseCatalog.Get(_selCase);
            float t = _openTime;
            // reel
            float tile = 150 * s, gap = 10 * s, step = tile + gap;
            float k = MathX.Clamp01(t / SpinTime);
            float ease = 1f - (float)Math.Pow(1f - k, 4);
            float target = (ReelWin + 0.5f + _reelJitter * 0.6f) * step;
            float offset = ease * target;
            var strip = new RectF(0, H * 0.36f - tile / 2 - 10 * s, W, tile + 20 * s);
            ui.FillRect(strip, new Vector4(0.02f, 0.04f, 0.1f, 0.9f));
            ui.PushClip(strip);
            float x0 = W / 2 - offset;
            var frame = Tex("textures/ui/cases/reel_frame.png");
            for (int i = 0; i < _reel.Count; i++)
            {
                float x = x0 + i * step;
                if (x + tile < 0 || x > W) continue;
                var d = _reel[i];
                var tc = TierColors[Tier(c, d)];
                var r = new RectF(x, strip.Y + 10 * s, tile, tile);
                ui.FillRoundedRect(r, 12 * s, new Vector4(tc.X * 0.25f, tc.Y * 0.25f, tc.Z * 0.3f, 1f));
                if (frame != null) ui.DrawTexture(frame, r, tc); else ui.StrokeRoundedRect(r, 12 * s, tc);
                var ic = Tex(DropIcon(d));
                if (ic != null) ui.DrawTexture(ic, new RectF(r.X + 30 * s, r.Y + 14 * s, 90 * s, 90 * s), Vector4.One);
                ui.DrawText(DropName(d), new Vector2(r.Center.X, r.Bottom - 30 * s), 11 * s, Vector4.One, TextAlign.Center, true);
            }
            ui.PopClip();
            // centre marker
            ui.FillRect(new RectF(W / 2 - 2 * s, strip.Y - 8 * s, 4 * s, strip.H + 16 * s), new Vector4(1f, 0.85f, 0.3f, 1f));
            // tick sound as tiles pass the marker
            int passed = (int)(offset / step);
            if (passed != _lastTick && k < 1f) { _lastTick = passed; Engine.Audio.PlayUI("ui/hover"); }
            if (t < SpinTime) return;
            // reveal
            if (!_revealed) { _revealed = true; Engine.Audio.PlayUI(_reward != null && !_reward.Duplicate ? "ui/purchase" : "ui/open"); }
            var win = _reel[ReelWin];
            var wc = TierColors[Tier(c, win)];
            float a = MathX.Clamp01((t - SpinTime) / 0.5f);
            var rays = Tex("textures/ui/cases/rays.png");
            var center = new Vector2(W / 2, H * 0.68f);
            if (rays != null)
            {
                float rs = 360 * s * (0.9f + 0.1f * (float)Math.Sin(_time * 2f));
                ui.DrawTexture(rays, RectF.Centered(center, rs, rs), new Vector4(wc.X, wc.Y, wc.Z, 0.55f * a));
            }
            var ric = Tex(DropIcon(win));
            if (ric != null) ui.DrawTexture(ric, RectF.Centered(center - new Vector2(0, 20 * s), 120 * s * a, 120 * s * a), new Vector4(1, 1, 1, a));
            ui.DrawTextShadow(Describe(_reward), new Vector2(W / 2, center.Y + 52 * s), 28 * s, new Vector4(wc.X, wc.Y, wc.Z, a), TextAlign.Center, true, 2 * s);
            string sub = _reward.Duplicate ? Localization.Format("case.duplicate", _reward.Diamonds) : _reward.Kind == CaseDropKind.Diamonds ? T("case.added") : T("case.new_item");
            ui.DrawTextShadow(sub, new Vector2(W / 2, center.Y + 90 * s), 17 * s, new Vector4(1, 1, 1, a), TextAlign.Center, false, 1f);
            if (t > SpinTime + 0.6f && _gui.Button(RectF.Centered(new Vector2(W / 2, H - 90 * s), 260 * s, 56 * s), T("menu.ok"), ButtonStyle.Green, true, 20))
            {
                CloseOpening();
            }
        }

        int _lastTick = -1;
        bool _revealed;
    }
}
