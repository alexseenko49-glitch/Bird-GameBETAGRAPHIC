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
    /// <summary>
    /// RANKED screen: the player's rank emblem, Elo, progress to the next rank, W/L for both modes, the full rank ladder,
    /// and two mode cards (5x5 Ranked / Duel) that start a local NPC match (map select -> bird select -> arena).
    /// "Multiplayer" opens the server browser (host a ranked/duel server there or join one).
    /// </summary>
    public sealed class RankedScene : Scene
    {
        Gui _gui;
        float _time;

        public override void Enter()
        {
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            Engine.Input.CursorLocked = false;
            Engine.Audio.PlayMusic("music/main_menu", 2f);
            string auto = GameArgs.Current.Get("ranked_play");
            if (auto != null) { var m = BirdGame.Net.NetLaunch.ParseMode(auto); if (m != MatchMode.FreeRoam) Play(m); }
        }

        public override void Update(float dt)
        {
            _time += dt;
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
            IconRenderer.Shared.Pump(2);
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            ui.Begin(Engine.Width, Engine.Height);
            ui.FillRectGradient(new RectF(0, 0, W, H), new Vector4(0.085f, 0.098f, 0.112f, 1f), Theme.Ink);
            _gui.Begin(dt);
            var p = GameApp.Instance.Profile;
            var rank = RankTable.For(p.Elo);
            var rc = new Vector4(rank.R, rank.G, rank.B, 1f);

            UiKit.Title(ui, T("menu.ranked"), W, s);

            // ---- profile panel (left) ----
            var panel = new RectF(40 * s, 92 * s, 520 * s, H - 92 * s - 92 * s);
            _gui.Panel(panel, T("ranked.your_rank"));
            var em = new RectF(panel.X + 24 * s, panel.Y + 54 * s, 116 * s, 116 * s);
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

            y = em.Bottom + 16 * s;
            float lx = panel.X + 24 * s;
            ui.DrawTextShadow(Localization.Format("ranked.record", T("mode.ranked5v5"), p.RankedWins, p.RankedLosses), new Vector2(lx, y), 16 * s, Vector4.One, TextAlign.Left, false, 1f); y += 26 * s;
            ui.DrawTextShadow(Localization.Format("ranked.record", T("mode.duel"), p.DuelWins, p.DuelLosses), new Vector2(lx, y), 16 * s, Vector4.One, TextAlign.Left, false, 1f); y += 26 * s;
            ui.DrawTextShadow(Localization.Format("ranked.best", p.BestElo, GameScene.RankName(RankTable.For(p.BestElo))), new Vector2(lx, y), 16 * s, Gui.TextDim, TextAlign.Left, false, 1f); y += 34 * s;

            // ---- rank ladder: 16 rows in two columns ----
            ui.DrawTextShadow(T("ranked.ladder"), new Vector2(lx, y), 17 * s, new Vector4(1f, 0.9f, 0.6f, 1), TextAlign.Left, true, 1f); y += 28 * s;
            float rowH = Math.Max(20 * s, Math.Min(30 * s, (panel.Bottom - 16 * s - y) / 8f));
            float col0 = (panel.W - 48 * s) * 0.44f, col1 = (panel.W - 48 * s) * 0.56f; // the long names are in the second column
            for (int i = 0; i < RankTable.All.Length; i++)
            {
                var r = RankTable.All[i];
                float colW = i < 8 ? col0 : col1, cx = lx + (i / 8) * col0, cy = y + (i % 8) * rowH;
                bool mine = r.Index == rank.Index;
                if (mine) ui.FillRoundedRect(new RectF(cx - 4 * s, cy - 2 * s, colW - 6 * s, rowH - 2 * s), 6 * s, new Vector4(rank.R, rank.G, rank.B, 0.25f));
                var et = Emblem(r);
                float isz = rowH - 4 * s;
                if (et != null) ui.DrawTexture(et, new RectF(cx, cy, isz, isz), Vector4.One);
                string range = r.MaxElo == int.MaxValue ? r.MinElo + "+" : r.MinElo + "–" + r.MaxElo;
                UiKit.Clamped(ui, GameScene.RankName(r), new Vector2(cx + isz + 6 * s, cy + 2 * s), 13 * s, colW - isz - 24 * s - ui.MeasureText(range, 12 * s).X, 1, new Vector4(r.R, r.G, r.B, 1), TextAlign.Left, mine);
                ui.DrawText(range, new Vector2(cx + colW - 12 * s, cy + 1 * s), 12 * s, Gui.TextDim, TextAlign.Right, false);
            }

            // ---- mode cards (right) ----
            float rx = panel.Right + 24 * s, cw = W - 40 * s - rx, ch = (panel.H - 16 * s) / 2f;
            ModeCard(ui, s, new RectF(rx, panel.Y, cw, ch), MatchMode.Ranked5v5, "mode.ranked5v5", "ranked.desc_5v5");
            ModeCard(ui, s, new RectF(rx, panel.Y + ch + 16 * s, cw, ch), MatchMode.Duel, "mode.duel", "ranked.desc_duel");
            if (UiKit.Back(_gui, H, s)) GameApp.Go("menu");
            if (_gui.Button(new RectF(W - 300 * s, H - 72 * s, 260 * s, 48 * s), T("menu.multiplayer"), ButtonStyle.Blue, true, 16)) GameApp.Go("servers");

            _gui.End();
            ui.End();
        }

        static readonly string[] Blue = { "eagle", "parrot", "falcon", "snowy_owl", "toucan" }, Red = { "raven", "flamingo", "phoenix", "crow", "penguin" };

        /// <summary>The two teams as rendered birds facing each other, text and PLAY below.</summary>
        void ModeCard(UIRenderer ui, float s, RectF r, MatchMode mode, string titleKey, string descKey)
        {
            Theme.Surface(ui, r, 1f, 12f);
            int n = mode == MatchMode.Duel ? 1 : 5;
            float ph = r.H - 84 * s;
            ui.FillRoundedRect(new RectF(r.X + 1, r.Y + 1, r.W / 2 - 1, ph), 12 * s, new Vector4(0.20f, 0.42f, 0.78f, 0.20f), new Vector4(0.20f, 0.42f, 0.78f, 0.02f));
            ui.FillRoundedRect(new RectF(r.Center.X, r.Y + 1, r.W / 2 - 1, ph), 12 * s, new Vector4(0.80f, 0.26f, 0.22f, 0.20f), new Vector4(0.80f, 0.26f, 0.22f, 0.02f));
            float size = ph * (n == 1 ? 1.02f : 0.80f);
            for (int side = 0; side < 2; side++)
                for (int k = n - 1; k >= 0; k--)
                {
                    var icon = IconRenderer.Shared.Get((side == 0 ? Blue : Red)[k], 256);
                    if (icon == null) continue;
                    float sc = 1f - 0.07f * k, off = (n == 1 ? r.W * 0.22f : r.W * 0.10f + k * r.W * 0.082f);
                    var c = new Vector2(r.Center.X + (side == 0 ? -off : off), r.Y + ph - size * sc * 0.47f - 2 * s - (k % 2) * 8 * s);
                    // the icons look to the left: the blue side is mirrored
                    ui.DrawTexture(icon, RectF.Centered(c, size * sc, size * sc), new Vector4(1, 1, 1, 1), side == 0 ? new RectF(1, 0, -1, 1) : new RectF(0, 0, 1, 1));
                }
            float y = r.Bottom - 74 * s, tw = r.W - 214 * s;
            ui.DrawText(T(titleKey), new Vector2(r.X + 20 * s, y), 19 * s, Theme.Text, TextAlign.Left, true);
            UiKit.Clamped(ui, T(descKey), new Vector2(r.X + 20 * s, y + 25 * s), 12.5f * s, tw, 2, Theme.Dim);
            if (_gui.Button(new RectF(r.Right - 176 * s, r.Bottom - 66 * s, 160 * s, 44 * s), T("ranked.play_local"), ButtonStyle.Green, true, 15)) Play(mode);
            ui.DrawText(T(mode == MatchMode.Duel ? "ranked.elo_duel" : "ranked.elo_5v5"), new Vector2(r.Right - 96 * s, r.Bottom - 19 * s), 11 * s, Theme.Faint, TextAlign.Center);
        }

        static string T(string k) { return Localization.T(k); }
    }
}
