using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using BirdEngine.Audio;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Content.Cases;
using BirdGame.Content.Models;
using BirdGame.Core;
using BirdGame.Gameplay;
using BirdGame.Rendering;
using BirdGame.UI;
using Silk.NET.Input;

namespace BirdGame.Scenes
{
    /// <summary>
    /// CASES screen (from the Shop): three tabs.
    /// CASES - the cases on sale today in 3D (event cases only in their dates) with every possible drop as a card with its chance.
    /// Opening: the case shakes, unlocks, the lid flies open, a reel of the real icons runs and stops on the reward, which then appears
    /// in 3D above the case. Space / Enter / click / Esc skips to the reward. Odds and rules: Gameplay/Cases.cs.
    /// BIRDS - buy birds for diamonds. SKINS - equip the skins won from cases.
    /// Automation: --set tab=birds|skins, --set case=ID (select), --set open=T (open at T s), --set date=YYYY-MM-DD, --set drop=N (force the
    /// N-th drop, screenshots only: nothing is saved), --set skip=T (skip to the reward T s after opening).
    /// </summary>
    public sealed class CasesScene : Scene
    {
        enum Tab { Cases, Birds, Skins }
        enum Step { Case, Reel, Reward }
        Tab _tab;
        MenuStage _birdStage;
        CaseStage _caseStage;
        StudioBird _rewardBird;
        static Mesh _gem;
        static Engine _gemEngine;
        Gui _gui;
        float _time;
        string _selCase = "case_common", _shownCase, _selBird, _selSkin;
        DateTime _today = DateTime.Today;
        readonly Random _rng = new Random();
        readonly Dictionary<string, float> _hover = new Dictionary<string, float>();
        string _message; float _messageTime;

        // opening
        bool _opening, _dryRun;
        Step _step;
        float _stepTime, _openTime;
        CaseReward _reward;
        readonly List<CaseDrop> _reel = new List<CaseDrop>();
        /// <summary>Pictures on the reel: for "random ..." drops one concrete example each, for the winning tile the real reward.</summary>
        readonly List<string> _reelIcons = new List<string>();
        const int ReelLength = 46, ReelWin = 40;
        /// <summary>Shake before the locks give way; length of the reel run.</summary>
        const float ShakeTime = 1.0f, SpinTime = 4.6f;
        float _reelJitter;
        int _lastTick = -1;

        static string T(string k) { return Localization.T(k); }
        PlayerProfile Profile { get { return GameApp.Instance.Profile; } }
        static IconRenderer Icons { get { return IconRenderer.Shared; } }

        public override void Enter()
        {
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            _birdStage = new MenuStage(Engine) { ScreenOffset = 0.60f, ScreenRise = 0.10f, Zoom = 0.86f };
            _caseStage = new CaseStage(Engine);
            _rewardBird = new StudioBird(Engine);
            var app = GameApp.Instance;
            _selBird = app.SelectedBird;
            var a = GameArgs.Current;
            if (a.Get("tab") == "birds") _tab = Tab.Birds;
            if (a.Get("tab") == "skins") _tab = Tab.Skins;
            DateTime d;
            if (a.Has("date") && DateTime.TryParseExact(a.Get("date"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) _today = d;
            if (a.Has("case") && CaseCatalog.Get(a.Get("case")) != null) _selCase = a.Get("case");
            ShowBird(_selBird);
            Engine.Input.CursorLocked = false;
            Engine.Audio.PlayMusic("music/main_menu", 2f);
        }

        public override void Exit()
        {
            if (_birdStage != null) _birdStage.Dispose();
            if (_caseStage != null) _caseStage.Dispose();
            if (_rewardBird != null) _rewardBird.Dispose();
        }

        List<CaseDef> Available()
        {
            var l = new List<CaseDef>();
            foreach (var c in CaseCatalog.All) if (c.Available(_today)) l.Add(c);
            return l;
        }

        void ShowCase(string id)
        {
            _shownCase = id;
            _caseStage.SetCase(id);
            var anim = _caseStage.Case;
            var au = Engine.Audio;
            anim.LatchClick += i => au.Play("sfx/hit_light", AudioBus.UI, 0.55f, 1.25f + 0.12f * i);
            anim.LidOpen += () => { au.Play("ui/open", AudioBus.UI, 0.9f, 0.8f); au.Play("sfx/attack_whoosh_heavy", AudioBus.UI, 0.6f, 0.75f); };
            anim.Burst += () => au.Play("sfx/ability_ready", AudioBus.UI, 0.9f, 0.9f);
        }

        // ================= update =================
        public override void Update(float dt)
        {
            _time += dt;
            if (_messageTime > 0) _messageTime -= dt;
            var input = Engine.Input;
            var avail = Available();
            var sel = CaseCatalog.Get(_selCase);
            if (sel == null || !sel.Available(_today)) _selCase = avail.Count > 0 ? avail[0].Id : null;
            if (_selCase != null && _selCase != _shownCase && !_opening) ShowCase(_selCase);

            if (_tab == Tab.Cases) _caseStage.Update(dt); else _birdStage.Update(dt);
            _rewardBird.Update(dt, new BirdAnimParams { Mode = BirdLocomotion.Idle, FlapRate = 1f, HeadYaw = (float)Math.Sin(_time * 0.8f) * 0.3f });

            var a = GameArgs.Current;
            if (a.Has("open") && !_opening && _reward == null && _tab == Tab.Cases && _time >= a.GetFloat("open", 1f)) { a.Values.Remove("open"); Open(_selCase); }
            if (_opening) { UpdateOpening(dt); return; }

            if (_tab == Tab.Cases && avail.Count > 0)
            {
                int i = avail.FindIndex(c => c.Id == _selCase);
                if (input.WasPressed(Key.Left)) SelectCase(avail[(i + avail.Count - 1) % avail.Count].Id);
                if (input.WasPressed(Key.Right)) SelectCase(avail[(i + 1) % avail.Count].Id);
                if (input.WasPressed(Key.Enter)) Open(_selCase);
            }
            if (input.ActionPressed("Pause")) { Engine.Audio.PlayUI("ui/back"); GameApp.Go("shop"); }
        }

        void SelectCase(string id) { if (id == _selCase) return; _selCase = id; Engine.Audio.PlayUI("ui/hover"); }

        void UpdateOpening(float dt)
        {
            _stepTime += dt; _openTime += dt;
            var input = Engine.Input;
            bool skip = _openTime > 0.25f && (input.WasPressed(Key.Space) || input.WasPressed(Key.Enter) || input.ActionPressed("Pause") || (_step != Step.Reward && input.MousePressed(0)));
            var args = GameArgs.Current;
            if (args.Has("skip") && _step != Step.Reward && _openTime >= args.GetFloat("skip", 0f)) skip = true;
            var anim = _caseStage.Case;
            if (_step == Step.Case)
            {
                if (skip) { anim.Skip(); SetStep(Step.Reward); return; }
                if (anim.State == CaseState.Shake && anim.StateTime >= ShakeTime) anim.Play(CaseState.Unlock);
                if (anim.IsOpen) SetStep(Step.Reel);
            }
            else if (_step == Step.Reel)
            {
                if (skip || _stepTime >= SpinTime + 0.55f) SetStep(Step.Reward);
            }
            else if (skip && _stepTime > 0.4f) CloseOpening();
        }

        void SetStep(Step st)
        {
            _step = st; _stepTime = 0f;
            if (st != Step.Reward) return;
            var c = CaseCatalog.Get(_selCase);
            int tier = Tier(c, _reward.Drop);
            _caseStage.Accent = Glow(tier);
            Engine.Audio.PlayUI(_reward.Duplicate ? "ui/open" : "ui/purchase");
            if (tier >= 3) Engine.Audio.Play("sfx/hit_critical", AudioBus.UI, 0.45f, 0.7f);
        }

        // ================= opening =================
        void Open(string caseId)
        {
            CaseReward r;
            var c = CaseCatalog.Get(caseId);
            if (c == null) return;
            var a = GameArgs.Current;
            _dryRun = a.Has("drop");
            if (_dryRun) r = CaseService.Grant(new PlayerProfile(), c.Drops[(int)a.GetFloat("drop", 0) % c.Drops.Count], _rng);
            else
            {
                var res = CaseService.Open(Profile, caseId, _rng, _today, out r);
                if (res == OpenResult.NotEnoughDiamonds) { Toast(T("shop.not_enough")); Engine.Audio.PlayUI("ui/error"); return; }
                if (res != OpenResult.Opened) { Toast(T("case.not_available")); Engine.Audio.PlayUI("ui/error"); return; }
                GameApp.Instance.SaveProfile();
            }
            _reward = r;
            // the reel: random drops of this case, the real reward at ReelWin
            _reel.Clear();
            for (int i = 0; i < ReelLength; i++) _reel.Add(i == ReelWin ? r.Drop : CaseCatalog.Roll(c, _rng));
            _reelIcons.Clear();
            for (int i = 0; i < ReelLength; i++) _reelIcons.Add(i == ReelWin ? r.ItemId ?? r.Bird ?? IconOf(r.Drop) : Example(_reel[i]));
            _reelJitter = (float)_rng.NextDouble() * 0.7f - 0.35f;
            _opening = true; _openTime = 0f; _lastTick = -1;
            ShowCase(caseId);
            _caseStage.Accent = Glow(0);
            _caseStage.Case.Play(CaseState.Shake);
            _caseStage.Reward = DrawReward;
            Engine.Audio.Play("sfx/charge_up", AudioBus.UI, 0.45f, 0.8f);
            PrepareReward(r);
            Log.Info("Case " + caseId + " opened: " + Describe(r) + (r.Duplicate ? " (duplicate, +" + r.Diamonds + " diamonds)" : ""));
            _step = Step.Case; _stepTime = 0f;
        }

        /// <summary>Everything except diamonds is shown on a bird: the bird itself, its skin, or the player's bird with the colour / accessory.</summary>
        void PrepareReward(CaseReward r)
        {
            if (r.Kind == CaseDropKind.Diamonds) return;
            var app = new BirdAppearance();
            var it = r.ItemId != null ? ShopCatalog.Get(r.ItemId) : null;
            if (it != null) ShopService.Apply(app, it.Id);
            _rewardBird.Set(r.Bird ?? GameApp.Instance.SelectedBird, app);
        }

        void DrawReward(StudioRenderer r, Matrix4x4 world)
        {
            if (_step != Step.Reward || _reward == null) return;
            float t = _stepTime, k = t < 0.7f ? 1f - (float)Math.Exp(-7f * t) * (float)Math.Cos(9f * t) : 1f;
            k = Math.Max(0.001f, k);
            if (_reward.Kind == CaseDropKind.Diamonds)
            {
                if (_gem == null || _gemEngine != Engine) { _gem = new Mesh(Engine.GL, IconRenderer.Brilliant()); _gemEngine = Engine; }
                var mat = new StudioMaterial { Glass = 0.94f, Tint = new Vector3(0.32f, 0.78f, 1f), Rough = 0.05f };
                r.Add(_gem, mat, Matrix4x4.CreateScale(0.30f * k) * Matrix4x4.CreateRotationX(0.3f) * world);
                return;
            }
            if (_rewardBird.Model == null) return;
            float s = _rewardBird.FitScale(0.74f) * k;
            _rewardBird.Draw(r, Matrix4x4.CreateScale(s) * Matrix4x4.CreateRotationY(-0.5f) * Matrix4x4.CreateTranslation(0, -0.30f, 0) * world);
        }

        void CloseOpening()
        {
            _opening = false;
            _caseStage.Reward = null;
            _caseStage.Accent = Glow(0);
            _caseStage.Case.Play(CaseState.Close);
            Engine.Audio.PlayUI("ui/close");
            if (_reward != null && _reward.Bird != null && BirdEconomy.Owns(Profile, _reward.Bird)) ShowBird(_reward.Bird);
            _reward = null;
        }

        void ShowBird(string bird)
        {
            _selBird = bird;
            _birdStage.SetBird(bird, ShopService.AppearanceFor(Profile, bird));
        }

        void Toast(string m) { _message = m; _messageTime = 2.5f; }

        /// <summary>Rarity tier of a drop from its chance: 0 common .. 4 legendary.</summary>
        public static int Tier(CaseDef c, CaseDrop d)
        {
            float p = c.Percent(d);
            return p >= 20f ? 0 : p >= 5f ? 1 : p > 1.001f ? 2 : p >= 0.3f ? 3 : 4;
        }

        static Vector3 Glow(int tier)
        {
            if (tier == 0) return new Vector3(1f, 0.75f, 0.4f);
            var c = Theme.Rarity[tier];
            return new Vector3(c.X * c.X, c.Y * c.Y, c.Z * c.Z) * 1.2f;
        }

        static string Percent(float p) { return p.ToString(p < 1f ? "0.###" : "0.#", CultureInfo.InvariantCulture) + " %"; }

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

        /// <summary>Name of the rendered icon of a drop (see IconRenderer).</summary>
        public static string IconOf(CaseDrop d)
        {
            switch (d.Kind)
            {
                case CaseDropKind.Diamonds: return "diamonds:" + d.Diamonds;
                case CaseDropKind.Bird: return d.Bird;
                case CaseDropKind.BirdAndSkin: case CaseDropKind.Skin: return d.Skin;
                case CaseDropKind.SkinChoice: return d.Choices[0];
                case CaseDropKind.RandomBird: return "random_bird";
                default: return "random_skin";
            }
        }

        string Example(CaseDrop d)
        {
            if (d.Kind == CaseDropKind.RandomCosmetic)
            {
                var pool = ShopCatalog.Items.FindAll(it => it.Category != ShopCategory.Skin);
                return pool[_rng.Next(pool.Count)].Id;
            }
            if (d.Kind == CaseDropKind.RandomBird) { var pool = BirdEconomy.RandomBirdPool(); return pool[_rng.Next(pool.Count)]; }
            if (d.Kind == CaseDropKind.SkinChoice) return d.Choices[_rng.Next(d.Choices.Length)];
            return IconOf(d);
        }

        float Hover(string id, bool on, float dt)
        {
            float v; _hover.TryGetValue(id, out v);
            v += ((on ? 1f : 0f) - v) * Math.Min(1f, dt * 12f);
            _hover[id] = v;
            return v;
        }

        // ================= render =================
        public override void Render(float dt)
        {
            Icons.Pump(2);
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            float stageW = _opening ? W : W - 520 * s; // the case gets everything left of the drop list
            if (_tab == Tab.Cases) { _caseStage.Zoom = _opening ? 1f : 0.95f; _caseStage.Render((int)stageW, (int)H); } else _birdStage.Render();
            ui.Begin(Engine.Width, Engine.Height);
            ui.FillRect(new RectF(0, 0, W, H), Theme.Ink);
            if (_tab != Tab.Cases) _birdStage.Draw(ui);
            else if (_caseStage.Texture != null)
            {
                float lift = !_opening ? 62 * s : _step == Step.Reward ? 80 * s * MathX.SmoothStep(0f, 1f, _stepTime / 0.6f) : 0f; // room for the strip of cases / the name
                ui.DrawTexture(_caseStage.Texture, new RectF(0, -lift, stageW, H), Vector4.One);
                if (!_opening)
                {
                    ui.FillRectGradient(new RectF(0, H - 260 * s, stageW, 260 * s - lift + 1), Theme.Alpha(Theme.Ink, 0f), Theme.Ink);
                    const int n = 28;
                    for (int i = 0; i < n; i++)
                    {
                        float fx = (float)Math.Round(stageW - (n - i) * 4 * s), fx1 = (float)Math.Round(stageW - (n - i - 1) * 4 * s);
                        ui.FillRect(new RectF(fx, 0, fx1 - fx + (i == n - 1 ? 2 : 0), H), Theme.Alpha(Theme.Ink, (i + 1f) / n));
                    }
                }
            }
            _gui.Begin(dt);
            if (_opening) DrawOpening(ui, s, W, H);
            else
            {
                UiKit.Title(ui, T("case.title"), W, s, Profile.Diamonds);
                _tab = (Tab)_gui.Tabs(new RectF(40 * s, 78 * s, 420 * s, 42 * s), (int)_tab, new[] { T("case.tab_cases"), T("case.tab_birds"), T("case.tab_skins") });
                if (_tab == Tab.Cases) DrawCases(ui, s, W, H, dt);
                else if (_tab == Tab.Birds) DrawBirds(ui, s, W, H, dt);
                else DrawSkins(ui, s, H, dt);
                if (UiKit.Back(_gui, H, s)) GameApp.Go("shop");
            }
            if (_messageTime > 0 && _message != null)
            {
                float al = Math.Min(1f, _messageTime), w = ui.MeasureText(_message, 16 * s, true).X + 40 * s;
                var r = RectF.Centered(new Vector2(W / 2, 150 * s), w, 42 * s);
                Theme.Surface(ui, r, al, 10f, true);
                ui.DrawText(_message, new Vector2(r.Center.X, r.Center.Y - ui.LineHeight(16 * s, true) / 2), 16 * s, Theme.Alpha(Theme.Text, al), TextAlign.Center, true);
            }
            _gui.End();
            ui.End();
        }

        void DrawCases(UIRenderer ui, float s, float W, float H, float dt)
        {
            var avail = Available();
            var cd = CaseCatalog.Get(_selCase);
            if (cd == null) return;

            // ---- the cases on sale: strip under the 3D case ----
            float gap = 10 * s, left = 40 * s, room = W - 520 * s - left - 20 * s;
            float cw = Math.Min(118 * s, (room - gap * (avail.Count - 1)) / avail.Count), ch = 118 * s;
            float x0 = left + (room - (cw * avail.Count + gap * (avail.Count - 1))) * 0.5f, y0 = H - 92 * s - ch - 14 * s;
            for (int i = 0; i < avail.Count; i++)
            {
                var c = avail[i];
                var r = new RectF(x0 + i * (cw + gap), y0, cw, ch);
                bool sel = c.Id == _selCase, hov = _gui.Hovered(r);
                float h = Hover(c.Id, hov, dt);
                ui.FillRoundedRect(r, Theme.Radius * s, new Vector4(0.043f, 0.052f, 0.062f, 0.75f));
                Theme.Card(ui, r, h, sel ? 1f : 0f);
                var icon = Icons.Get(c.Id, 160);
                float k = Math.Min(cw - 8 * s, (78 + 5 * h) * s);
                if (icon != null) ui.DrawTexture(icon, RectF.Centered(new Vector2(r.Center.X, r.Y + 44 * s), k, k), Vector4.One);
                UiKit.Price(ui, new Vector2(r.Center.X, r.Bottom - 18 * s), s, c.Price, Profile.Diamonds >= c.Price, 14f);
                if (c.IsEvent) UiKit.Badge(ui, new Vector2(r.Center.X, r.Y + 4 * s), T("case.limited"), new Vector4(1f, 0.40f, 0.40f, 1f), s, 10);
                if (hov && Engine.Input.MouseReleased(0)) SelectCase(c.Id);
            }

            // ---- what is inside ----
            var pr = new RectF(W - 520 * s, 78 * s, 480 * s, H - 78 * s - 92 * s);
            Theme.Surface(ui, pr);
            float x = pr.X + 20 * s, w = pr.W - 40 * s, y = pr.Y + 16 * s;
            UiKit.Clamped(ui, T(cd.NameKey), new Vector2(x, y), 24 * s, w, 1, Theme.Text, TextAlign.Left, true);
            y += 32 * s;
            ui.DrawText(cd.IsEvent ? Localization.Format("case.until", cd.To.Value.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)) : T("case.duplicates"), new Vector2(x, y), 13 * s, cd.IsEvent ? new Vector4(1f, 0.60f, 0.55f, 1f) : Theme.Dim);
            y += 28 * s;
            const int cols = 3;
            float g = 10 * s, tw = (w - g * (cols - 1)) / cols;
            int rows = (cd.Drops.Count + cols - 1) / cols;
            float th = Math.Min(214 * s, (pr.Bottom - 16 * s - y - g * (rows - 1)) / rows);
            var drops = new List<CaseDrop>(cd.Drops);
            drops.Sort((p, q) => q.Weight.CompareTo(p.Weight));
            for (int i = 0; i < drops.Count; i++)
            {
                var d = drops[i];
                int tier = Tier(cd, d);
                var tc = Theme.Rarity[tier];
                var r = new RectF(x + (i % cols) * (tw + g), y + (i / cols) * (th + g), tw, th);
                float h = Hover("d" + i, _gui.Hovered(r), dt);
                Theme.Card(ui, r, h, 0f);
                var tile = new RectF(r.X + 7 * s, r.Y + 7 * s, r.W - 14 * s, r.H - 72 * s);
                UiKit.IconTile(ui, tile, Icons.Get(IconOf(d), 256), tc, s, 1f, h);
                UiKit.Clamped(ui, DropName(d), new Vector2(r.Center.X, tile.Bottom + 7 * s), 12.5f * s, r.W - 12 * s, 2, Theme.Text, TextAlign.Center);
                ui.DrawText(Percent(cd.Percent(d)), new Vector2(r.Center.X, r.Bottom - 24 * s), 14 * s, tc, TextAlign.Center, true);
            }
            if (_gui.Button(new RectF(W - 300 * s, H - 72 * s, 260 * s, 48 * s), Localization.Format("case.open", cd.Price), ButtonStyle.Green, Profile.Diamonds >= cd.Price, 18)) Open(cd.Id);
        }

        void DrawBirds(UIRenderer ui, float s, float W, float H, float dt)
        {
            const int cols = 5;
            const float CardW = 118f, CardH = 116f, Gap = 10f;
            var ids = BirdSpecies.PlayableIds;
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                var r = new RectF((40 + (i % cols) * (CardW + Gap)) * s, (138 + (i / cols) * (CardH + Gap)) * s, CardW * s, CardH * s);
                bool owned = BirdEconomy.Owns(Profile, id), sel = id == _selBird, hov = _gui.Hovered(r);
                float h = Hover("b" + id, hov, dt);
                ui.FillRoundedRect(r, Theme.Radius * s, new Vector4(0.043f, 0.052f, 0.062f, 0.72f));
                ui.FillRoundedRect(new RectF(r.X, r.Y, r.W, 74 * s), Theme.Radius * s, new Vector4(0.62f, 0.68f, 0.74f, 0.20f), new Vector4(0.62f, 0.68f, 0.74f, 0.05f));
                Theme.Card(ui, r, h, sel ? 1f : 0f);
                var icon = Icons.Get(id, 160);
                float k = (70 + 4 * h) * s;
                if (icon != null) ui.DrawTexture(icon, RectF.Centered(new Vector2(r.Center.X, r.Y + 38 * s), k, k), Vector4.One);
                UiKit.Clamped(ui, T("bird." + id), new Vector2(r.Center.X, r.Y + 76 * s), 13 * s, r.W - 8 * s, 1, Theme.Text, TextAlign.Center, true);
                var c = new Vector2(r.Center.X, r.Bottom - 12 * s);
                if (!owned && !BirdEconomy.IsCaseOnly(id)) UiKit.Price(ui, c, s, BirdEconomy.PriceOf(id), Profile.Diamonds >= BirdEconomy.PriceOf(id), 12.5f);
                else ui.DrawText(BirdEconomy.IsFree(id) ? T("menu.free") : owned ? T("select.owned") : T(BirdEconomy.IsRare(id) ? "select.rare" : "select.case_only"), new Vector2(c.X, c.Y - ui.LineHeight(11 * s, true) / 2), 11 * s, owned ? Theme.Good : BirdEconomy.IsRare(id) ? Theme.Rarity[4] : Theme.Rarity[3], TextAlign.Center, true);
                if (hov && Engine.Input.MouseReleased(0) && !sel) { ShowBird(id); Engine.Audio.PlayUI("ui/click"); }
            }
            var sp = BirdSpecies.Get(_selBird);
            var panel = new RectF(W - 420 * s, H - 210 * s, 380 * s, 118 * s);
            Theme.Surface(ui, panel);
            ui.DrawText(T(sp.NameKey), new Vector2(panel.X + 20 * s, panel.Y + 14 * s), 22 * s, Theme.Text, TextAlign.Left, true);
            UiKit.Clamped(ui, T(sp.DescriptionKey), new Vector2(panel.X + 20 * s, panel.Y + 46 * s), 13.5f * s, panel.W - 40 * s, 3, Theme.Dim);
            var br = new RectF(W - 300 * s, H - 72 * s, 260 * s, 48 * s);
            if (BirdEconomy.Owns(Profile, _selBird)) return;
            if (BirdEconomy.IsCaseOnly(_selBird)) { if (_gui.Button(br, T("select.open_cases"), ButtonStyle.Blue, true, 18)) _tab = Tab.Cases; }
            else
            {
                int price = BirdEconomy.PriceOf(_selBird);
                if (_gui.Button(br, Localization.Format("select.buy", price), ButtonStyle.Green, Profile.Diamonds >= price, 18) && BirdEconomy.Buy(Profile, _selBird) == PurchaseResult.Purchased)
                { Engine.Audio.PlayUI("ui/purchase"); GameApp.Instance.SaveProfile(); Toast(Localization.Format("case.bought", T(sp.NameKey))); }
            }
        }

        void DrawSkins(UIRenderer ui, float s, float H, float dt)
        {
            var owned = ShopCatalog.Items.FindAll(it => it.Category == ShopCategory.Skin && Profile.Owns(it.Id));
            if (owned.Count == 0) { UiKit.Paragraph(ui, T("case.no_skins"), new Vector2(40 * s, 146 * s), 16 * s, 480 * s, Theme.Dim); return; }
            var shop = new ShopService(Profile);
            const float RowH = 92f;
            var view = new RectF(40 * s, 138 * s, 620 * s, H - 138 * s - 92 * s);
            float top = _gui.BeginScrollView(view, "skins", owned.Count * RowH * s);
            for (int i = 0; i < owned.Count; i++)
            {
                var it = owned[i];
                var r = new RectF(view.X, top + i * RowH * s, view.W - 16 * s, (RowH - 10) * s);
                bool eq = shop.IsEquipped(it.Bird, it.Id), sel = _selSkin == it.Id;
                var pick = new RectF(r.X, r.Y, r.W - 170 * s, r.H);
                bool hov = _gui.Hovered(pick);
                ui.FillRoundedRect(r, Theme.Radius * s, new Vector4(0.043f, 0.052f, 0.062f, 0.78f));
                Theme.Card(ui, r, Hover("s" + it.Id, hov, dt), sel ? 1f : 0f);
                UiKit.IconTile(ui, new RectF(r.X + 7 * s, r.Y + 7 * s, 68 * s, 68 * s), Icons.Get(it.Id, 160), Theme.Rarity[3], s);
                UiKit.Clamped(ui, T(it.NameKey), new Vector2(r.X + 90 * s, r.Y + 17 * s), 16 * s, r.W - 270 * s, 1, Theme.Text, TextAlign.Left, true);
                ui.DrawText(T("bird." + it.Bird) + (BirdEconomy.Owns(Profile, it.Bird) ? "" : "  •  " + T("case.skin_needs_bird")), new Vector2(r.X + 90 * s, r.Y + 43 * s), 13 * s, Theme.Dim);
                if (_gui.Button(new RectF(r.Right - 156 * s, r.Y + 20 * s, 142 * s, 42 * s), T(eq ? "shop.unequip" : "shop.equip"), eq ? ButtonStyle.Grey : ButtonStyle.Green, true, 14))
                {
                    if (eq) shop.Unequip(it.Bird, it.Id); else shop.Equip(it.Bird, it.Id);
                    GameApp.Instance.SaveProfile();
                    _selSkin = it.Id; ShowBird(it.Bird);
                }
                if (hov && Engine.Input.MouseReleased(0))
                {
                    _selSkin = it.Id;
                    var app = ShopService.AppearanceFor(Profile, it.Bird);
                    ShopService.Apply(app, it.Id); // preview even when not equipped
                    _selBird = it.Bird; _birdStage.SetBird(it.Bird, app);
                }
            }
            _gui.EndScrollView();
        }

        void DrawOpening(UIRenderer ui, float s, float W, float H)
        {
            var c = CaseCatalog.Get(_selCase);
            if (_step == Step.Reel) DrawReel(ui, s, W, H, c);
            if (_step != Step.Reward)
            {
                ui.DrawText(T("case.skip"), new Vector2(W / 2, H - 40 * s), 13 * s, Theme.Faint, TextAlign.Center);
                return;
            }
            float a = MathX.Clamp01((_stepTime - 0.25f) / 0.45f), up = MathX.Clamp01(_stepTime / 0.2f);
            int tier = Tier(c, _reward.Drop);
            Theme.Scrim(ui, new RectF(0, H - 330 * s, W, 210 * s), 0f, up);
            ui.FillRect(new RectF(0, H - 120 * s - 1, W, 120 * s + 1), new Vector4(0.02f, 0.025f, 0.03f, up)); // hides the lower edge of the lifted picture
            float y = H - 200 * s + (1f - a) * 14 * s;
            ui.DrawText(T("case.rarity_" + tier).ToUpperInvariant(), new Vector2(W / 2, y), 14 * s, Theme.Alpha(Theme.Rarity[tier], a), TextAlign.Center, true);
            ui.DrawTextShadow(Describe(_reward), new Vector2(W / 2, y + 20 * s), 36 * s, Theme.Alpha(Theme.Text, a), TextAlign.Center, true);
            string sub = _reward.Duplicate ? Localization.Format("case.duplicate", _reward.Diamonds) : _reward.Kind == CaseDropKind.Diamonds ? T("case.added") : T("case.new_item");
            ui.DrawText(sub, new Vector2(W / 2, y + 68 * s), 15 * s, Theme.Alpha(Theme.Dim, a), TextAlign.Center);
            if (_stepTime < 0.5f) return;
            bool more = !_dryRun && c.Available(_today) && Profile.Diamonds >= c.Price;
            float bw = 240 * s, by = H - 92 * s, x0 = more ? W / 2 - bw - 6 * s : W / 2 - bw / 2;
            if (more && _gui.Button(new RectF(W / 2 + 6 * s, by, bw, 48 * s), T("case.again") + "  ◆ " + c.Price, ButtonStyle.Blue, true, 16)) { CloseOpening(); Open(c.Id); return; }
            if (_gui.Button(new RectF(x0, by, bw, 48 * s), T("menu.ok"), ButtonStyle.Green, true, 18)) CloseOpening();
        }

        void DrawReel(UIRenderer ui, float s, float W, float H, CaseDef c)
        {
            float tile = 148 * s, step = tile + 10 * s;
            float k = MathX.Clamp01(_stepTime / SpinTime), ease = 1f - (float)Math.Pow(1f - k, 4);
            float offset = ease * (ReelWin + 0.5f + _reelJitter * 0.6f) * step;
            float a = MathX.Clamp01(_stepTime / 0.3f);
            var strip = new RectF(0, H - 260 * s, W, tile + 24 * s);
            ui.FillRect(strip, new Vector4(0.03f, 0.036f, 0.043f, 0.86f * a));
            ui.FillRect(new RectF(0, strip.Y, W, 1f), Theme.Alpha(Theme.Line, a));
            ui.FillRect(new RectF(0, strip.Bottom - 1f, W, 1f), Theme.Alpha(Theme.Line, a));
            float x0 = W / 2 - offset;
            for (int i = 0; i < _reel.Count; i++)
            {
                float x = x0 + i * step;
                if (x + tile < 0 || x > W) continue;
                var d = _reel[i];
                float edge = 1f - 0.65f * MathX.Clamp01(Math.Abs(x + tile / 2 - W / 2) / (W * 0.5f)); // fades towards the sides
                UiKit.IconTile(ui, new RectF(x, strip.Y + 12 * s, tile, tile), Icons.Get(_reelIcons[i], 256), Theme.Rarity[Tier(c, d)], s, a * edge);
            }
            ui.FillRect(new RectF(W / 2 - 1.5f * s, strip.Y - 10 * s, 3 * s, strip.H + 20 * s), Theme.Alpha(Theme.Accent, a));
            int passed = (int)(offset / step);
            if (passed != _lastTick && k < 1f) { _lastTick = passed; Engine.Audio.Play("ui/hover", AudioBus.UI, 0.7f, 0.9f + 0.3f * k); }
        }
    }
}
