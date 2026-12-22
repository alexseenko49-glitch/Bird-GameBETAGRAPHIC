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
    /// <summary>
    /// RANKED screen: the player's rank emblem, Elo, progress to the next rank, W/L for both modes, the full rank ladder,
    /// and two mode cards (5x5 Ranked / Duel) that start a local NPC match (map select -> bird select -> arena).
    /// "Multiplayer" opens the server browser (host a ranked/duel server there or join one).
    /// </summary>
    public sealed class RankedScene : Scene
    {
        MenuStage _stage;
        Gui _gui;
        Texture2D _card5, _cardDuel;
        float _time;

        public override void Enter()
        {
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            _stage = new MenuStage(Engine);
            var app = GameApp.Instance;
            _stage.SetBird(app.SelectedBird, ShopService.AppearanceFor(app.Profile, app.SelectedBird));
            _stage.ScreenOffset = 1.15f;
            _card5 = Tex.Ui(Engine.Assets, "textures/ui/modes/ranked5v5.jpg");
            _cardDuel = Tex.Ui(Engine.Assets, "textures/ui/modes/duel.jpg");
            Engine.Input.CursorLocked = false;
            Engine.Audio.PlayMusic("music/main_menu", 2f);
            string auto = GameArgs.Current.Get("ranked_play");
            if (auto != null) { var m = BirdGame.Net.NetLaunch.ParseMode(auto); if (m != MatchMode.FreeRoam) Play(m); }
        }

        public override void Exit() { if (_stage != null) _stage.Dispose(); }

        public override void Update(float dt)
        {
            _time += dt;
            _stage.Update(dt);
            if (Engine.Input.ActionPressed("Pause")) { Engine.Audio.PlayUI("ui/back"); GameApp.Go("menu"); }
        }

        void Play(MatchMode mode)
        {
            var app = GameApp.Instance;
            app.Net = null;
            app.LocalMatch = mode;
            Engine.SetScene(app.CreateMapSelect("select"));
        }

        Texture2D Emblem(RankInfo r) { return Tex.Ui(Engine.Assets, "textures/ui/ranks/" + r.Id + ".png"); }

        public override void Render(float dt)
        {
            _stage.Render();
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            ui.Begin(Engine.Width, Engine.Height);
            _stage.Draw(ui);
            _gui.Begin(dt);
            var p = GameApp.Instance.Profile;
            var rank = RankTable.For(p.Elo);
            var rc = new Vector4(rank.R, rank.G, rank.B, 1f);

            UiKit.Title(ui, T("menu.ranked"), W, s);

            // ---- profile panel (left) ----
            var panel = new RectF(50 * s, 100 * s, 500 * s, H - 130 * s);
            _gui.Panel(panel, T("ranked.your_rank"));
            var em = new RectF(panel.X + 24 * s, panel.Y + 60 * s, 150 * s, 150 * s);
            var tex = Emblem(rank);
            float pulse = 1f + 0.02f * (float)Math.Sin(_time * 2f);
            if (tex != null) ui.DrawTexture(tex, RectF.Centered(em.Center, em.W * pulse, em.H * pulse), Vector4.One);
            float x = em.Right + 20 * s, y = em.Y + 8 * s;
            ui.DrawTextShadow(GameScene.RankName(rank), new Vector2(x, y), 28 * s, rc, TextAlign.Left, true, 2 * s);
            y += 42 * s;
            ui.DrawTextShadow(p.Elo + " " + T("rank.elo"), new Vector2(x, y), 24 * s, Vector4.One, TextAlign.Left, true, 1.5f * s);
            y += 38 * s;
            var bar = new RectF(x, y, panel.Right - x - 24 * s, 12 * s);
            ui.FillRoundedRect(bar, 6 * s, new Vector4(0, 0, 0, 0.45f));
            ui.FillRoundedRect(new RectF(bar.X, bar.Y, Math.Max(12 * s, bar.W * RankTable.Progress(p.Elo)), bar.H), 6 * s, rc);
            y += 20 * s;
            string next = rank.Index + 1 < RankTable.All.Length
                ? Localization.Format("rank.to_next", RankTable.All[rank.Index + 1].MinElo - p.Elo, GameScene.RankName(RankTable.All[rank.Index + 1]))
                : T("rank.top");
            ui.DrawTextShadow(next, new Vector2(x, y), 14 * s, Gui.TextDim, TextAlign.Left, false, 1f);

            y = em.Bottom + 22 * s;
            float lx = panel.X + 24 * s;
            ui.DrawTextShadow(Localization.Format("ranked.record", T("mode.ranked5v5"), p.RankedWins, p.RankedLosses), new Vector2(lx, y), 16 * s, Vector4.One, TextAlign.Left, false, 1f); y += 26 * s;
            ui.DrawTextShadow(Localization.Format("ranked.record", T("mode.duel"), p.DuelWins, p.DuelLosses), new Vector2(lx, y), 16 * s, Vector4.One, TextAlign.Left, false, 1f); y += 26 * s;
            ui.DrawTextShadow(Localization.Format("ranked.best", p.BestElo, GameScene.RankName(RankTable.For(p.BestElo))), new Vector2(lx, y), 16 * s, Gui.TextDim, TextAlign.Left, false, 1f); y += 34 * s;

            // ---- rank ladder: 16 rows in two columns ----
            ui.DrawTextShadow(T("ranked.ladder"), new Vector2(lx, y), 17 * s, new Vector4(1f, 0.9f, 0.6f, 1), TextAlign.Left, true, 1f); y += 28 * s;
            float rowH = Math.Max(20 * s, Math.Min(30 * s, (panel.Bottom - 16 * s - y) / 8f));
            float colW = (panel.W - 48 * s) / 2f;
            for (int i = 0; i < RankTable.All.Length; i++)
            {
                var r = RankTable.All[i];
                float cx = lx + (i / 8) * colW, cy = y + (i % 8) * rowH;
                bool mine = r.Index == rank.Index;
                if (mine) ui.FillRoundedRect(new RectF(cx - 4 * s, cy - 2 * s, colW - 6 * s, rowH - 2 * s), 6 * s, new Vector4(rank.R, rank.G, rank.B, 0.25f));
                var et = Emblem(r);
                float isz = rowH - 4 * s;
                if (et != null) ui.DrawTexture(et, new RectF(cx, cy, isz, isz), Vector4.One);
                string range = r.MaxElo == int.MaxValue ? r.MinElo + "+" : r.MinElo + "–" + r.MaxElo;
                ui.DrawText(GameScene.RankName(r), new Vector2(cx + isz + 6 * s, cy + 1 * s), 13 * s, new Vector4(r.R, r.G, r.B, 1), TextAlign.Left, mine);
                ui.DrawText(range, new Vector2(cx + colW - 12 * s, cy + 1 * s), 12 * s, Gui.TextDim, TextAlign.Right, false);
            }

            // ---- mode cards (right): two 16:9 cards, each with a PLAY row; MULTIPLAYER / BACK at the bottom ----
            float avail = H - 100 * s - 86 * s;
            float ch = Math.Min((W - panel.Right - 90 * s) * 9f / 16f, Math.Min(260 * s, (avail - 2 * 66 * s) / 2f)), cw = ch * 16f / 9f;
            float rx = W - cw - 50 * s, ry = 100 * s;
            ModeCard(ui, s, new RectF(rx, ry, cw, ch), _card5, MatchMode.Ranked5v5, "mode.ranked5v5", "ranked.desc_5v5");
            ry += ch + 66 * s;
            ModeCard(ui, s, new RectF(rx, ry, cw, ch), _cardDuel, MatchMode.Duel, "mode.duel", "ranked.desc_duel");
            float bw2 = (cw - 12 * s) / 2f, by = H - 76 * s;
            if (_gui.Button(new RectF(rx, by, bw2, 48 * s), T("menu.multiplayer"))) GameApp.Go("servers");
            if (_gui.Button(new RectF(rx + bw2 + 12 * s, by, bw2, 48 * s), T("menu.back"), ButtonStyle.Grey)) GameApp.Go("menu");

            UiKit.Footer(ui, W, H, s);
            _gui.End();
            ui.End();
        }

        void ModeCard(UIRenderer ui, float s, RectF r, Texture2D tex, MatchMode mode, string titleKey, string descKey)
        {
            if (tex != null) ui.DrawTexture(tex, r, Vector4.One);
            else ui.FillRoundedRect(r, 10 * s, new Vector4(0.1f, 0.2f, 0.35f, 0.8f));
            ui.FillRectGradient(new RectF(r.X, r.Bottom - 70 * s, r.W, 70 * s), new Vector4(0, 0, 0, 0f), new Vector4(0, 0, 0, 0.7f));
            ui.StrokeRoundedRect(r, 6 * s, new Vector4(1, 1, 1, 0.5f));
            ui.DrawTextShadow(T(titleKey), new Vector2(r.X + 16 * s, r.Bottom - 62 * s), 22 * s, Vector4.One, TextAlign.Left, true, 2 * s);
            UiKit.Paragraph(ui, T(descKey), new Vector2(r.X + 16 * s, r.Bottom - 32 * s), 12 * s, r.W - 32 * s, new Vector4(0.9f, 0.93f, 1f, 1f));
            if (_gui.Button(new RectF(r.Right - 170 * s, r.Bottom + 8 * s, 170 * s, 46 * s), T("ranked.play_local"), ButtonStyle.Green)) Play(mode);
            ui.DrawTextShadow(T(mode == MatchMode.Duel ? "ranked.elo_duel" : "ranked.elo_5v5"), new Vector2(r.X, r.Bottom + 22 * s), 13 * s, Gui.TextDim, TextAlign.Left, false, 1f);
        }

        static string T(string k) { return Localization.T(k); }
    }
}
