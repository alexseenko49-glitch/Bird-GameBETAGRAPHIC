using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.Gameplay;
using Xunit;

namespace BirdGame.Tests
{
    public class RankedTests
    {
        readonly Xunit.Abstractions.ITestOutputHelper _out;
        public RankedTests(Xunit.Abstractions.ITestOutputHelper o) { _out = o; }

        [Theory]
        [InlineData(0, "novice_1")]
        [InlineData(99, "novice_1")]
        [InlineData(100, "novice_2")]
        [InlineData(200, "novice_3")]
        [InlineData(299, "novice_3")]
        [InlineData(300, "silver_1")]
        [InlineData(500, "silver_2")]
        [InlineData(700, "silver_3")]
        [InlineData(800, "gold_1")]
        [InlineData(1000, "gold_2")]
        [InlineData(1300, "gold_3")]
        [InlineData(1600, "pro_1")]
        [InlineData(2000, "pro_2")]
        [InlineData(2500, "pro_3")]
        [InlineData(3000, "grandmaster_1")]
        [InlineData(5000, "grandmaster_2")]
        [InlineData(7000, "grandmaster_3")]
        [InlineData(9999, "grandmaster_3")]
        [InlineData(10000, "elite")]
        [InlineData(250000, "elite")]
        [InlineData(-40, "novice_1")]
        public void RanksFollowTheEloLadder(int elo, string id)
        {
            Assert.Equal(id, RankTable.For(elo).Id);
        }

        [Fact]
        public void LadderHasSixteenContiguousRanks()
        {
            Assert.Equal(16, RankTable.All.Length);
            for (int i = 0; i + 1 < RankTable.All.Length; i++) Assert.Equal(RankTable.All[i].MaxElo, RankTable.All[i + 1].MinElo);
            Assert.Equal(int.MaxValue, RankTable.All[15].MaxElo);
            Assert.Equal(0.5f, RankTable.Progress(400), 3);   // Silver: 300..500
            Assert.Equal(1f, RankTable.Progress(12000), 3);
            Assert.Equal("", RankTable.TierSuffix(RankTable.For(300)));
            Assert.Equal(" II", RankTable.TierSuffix(RankTable.For(500)));
            Assert.Equal(" III", RankTable.TierSuffix(RankTable.For(700)));
        }

        [Fact]
        public void EloRewardsStayInsideTheirRanges()
        {
            var rng = new Random(5);
            var seenWin = new HashSet<int>(); var seenLoss = new HashSet<int>();
            for (int i = 0; i < 20000; i++)
            {
                int w = EloRules.Roll(MatchMode.Ranked5v5, false, true, rng);
                int l = EloRules.Roll(MatchMode.Ranked5v5, false, false, rng);
                Assert.InRange(w, 30, 80);
                Assert.InRange(l, -86, -10);
                seenWin.Add(w); seenLoss.Add(l);
                int dw = EloRules.Roll(MatchMode.Duel, true, true, rng);
                int dl = EloRules.Roll(MatchMode.Duel, true, false, rng);
                Assert.InRange(dw, 23, 60);   // local NPC duel gives a bit less
                Assert.InRange(dl, -65, -8);
                Assert.InRange(EloRules.Roll(MatchMode.Duel, false, true, rng), 30, 80); // multiplayer duel: full rewards
            }
            Assert.Contains(30, seenWin); Assert.Contains(80, seenWin);   // both ends are reachable
            Assert.Contains(-10, seenLoss); Assert.Contains(-86, seenLoss);
            Assert.Equal(0, EloRules.Apply(20, -86));
            Assert.Equal(150, EloRules.Apply(100, 50));
            Assert.True(EloRules.BotSkill(0) < EloRules.BotSkill(1500));
            Assert.True(EloRules.BotSkill(1500) < EloRules.BotSkill(6000));
            Assert.InRange(EloRules.BotSkill(100000), 0.99f, 1f);
        }

        [Fact]
        public void FirstTeamToThreeRoundsWins()
        {
            var m = new MatchState(MatchMode.Ranked5v5);
            m.Start();
            Assert.Equal(MatchPhase.Countdown, m.Phase);
            int[] present = { 5, 5 };
            // countdown
            m.Update(MatchState.CountdownTime + 0.01f, new[] { 5, 5 }, new[] { 1f, 1f }, present);
            Assert.True(m.FightStarted);
            for (int round = 1; round <= 3; round++)
            {
                Assert.Equal(MatchPhase.Fight, m.Phase);
                m.Update(0.1f, new[] { 2, 0 }, new[] { 0.4f, 0f }, present); // red knocked out
                Assert.True(m.RoundEnded);
                Assert.Equal(0, m.RoundWinner);
                Assert.Equal(round, m.Score[0]);
                m.Update(MatchState.RoundEndTime + 0.01f, new[] { 5, 5 }, new[] { 1f, 1f }, present);
                if (round < 3)
                {
                    Assert.True(m.RoundStarted);
                    m.Update(MatchState.CountdownTime + 0.01f, new[] { 5, 5 }, new[] { 1f, 1f }, present);
                }
            }
            Assert.True(m.MatchEnded);
            Assert.Equal(MatchPhase.MatchEnd, m.Phase);
            Assert.Equal(0, m.MatchWinner);
            Assert.Equal(3, m.Round);
        }

        [Fact]
        public void TimeLimitTieBreakAndForfeit()
        {
            var m = new MatchState(MatchMode.Duel);
            m.Start();
            m.Update(MatchState.CountdownTime + 0.01f, new[] { 1, 1 }, new[] { 1f, 1f }, null);
            m.Update(MatchState.RoundTimeLimit + 0.01f, new[] { 1, 1 }, new[] { 0.3f, 0.7f }, null);
            Assert.Equal(1, m.RoundWinner);
            Assert.Equal("time", m.RoundEndReason);
            m.Update(MatchState.RoundEndTime + 0.01f, new[] { 1, 1 }, new[] { 1f, 1f }, null);
            m.Update(MatchState.CountdownTime + 0.01f, new[] { 1, 1 }, new[] { 1f, 1f }, null);
            m.Update(MatchState.RoundTimeLimit + 0.01f, new[] { 1, 1 }, new[] { 0.5f, 0.5f }, null);
            Assert.Equal(-1, m.RoundWinner); // exact tie: replayed, nobody scores
            Assert.Equal(0, m.Score[0]); Assert.Equal(1, m.Score[1]);
            m.Update(MatchState.RoundEndTime + 0.01f, new[] { 1, 1 }, new[] { 1f, 1f }, null);
            Assert.Equal(3, m.Round);
            m.Update(0.1f, new[] { 1, 1 }, new[] { 1f, 1f }, new[] { 1, 0 }); // red left the server
            Assert.True(m.MatchEnded);
            Assert.Equal(0, m.MatchWinner);
            Assert.Equal("forfeit", m.RoundEndReason);
        }

        static ArenaMatch BotMatch(MatchMode mode, float skill0, float skill1, int seed)
        {
            var world = new FlatWorld();
            var match = new ArenaMatch(mode, new Vector3(200, 0, 0), (x, z) => 0f, seed);
            int n = MatchState.TeamSize(mode), id = 0;
            var rng = new Random(seed);
            for (int team = 0; team < 2; team++)
                for (int i = 0; i < n; i++)
                {
                    var sp = BirdSpecies.Get(BirdSpecies.PlayableIds[rng.Next(BirdSpecies.PlayableIds.Length)]);
                    var body = new PlayerController(sp, world, match.Center);
                    float sk = team == 0 ? skill0 : skill1;
                    var f = match.Add(id, team, sp.Id + id, sp, body, new PlayerCombat(sp.Combat), new ArenaBrain(sk, seed * 31 + id));
                    f.DamageMul = ArenaBrain.DamageMulFor(sk);
                    id++;
                }
            match.PlaceSpawns();
            match.State.Start();
            match.ResetRound();
            return match;
        }

        [Fact]
        public void NpcFightersFlyAndUseAbilities()
        {
            var m = BotMatch(MatchMode.Ranked5v5, 0.7f, 0.7f, 21);
            int air = 0, abilities = 0;
            for (int i = 0; i < 30 * 120 && m.State.Phase != MatchPhase.MatchEnd; i++)
            {
                m.Update(1f / 30f);
                abilities += m.AbilityUses.Count;
                if (m.State.Phase == MatchPhase.Fight) foreach (var f in m.Fighters) if (f.Body.Airborne) air++;
            }
            Assert.True(abilities >= 5, "abilities used: " + abilities);
            Assert.True(air > 30 * 5, "airborne fighter-frames: " + air);
        }

        [Theory]
        [InlineData(MatchMode.Ranked5v5, 11)]
        [InlineData(MatchMode.Ranked5v5, 12)]
        [InlineData(MatchMode.Duel, 13)]
        [InlineData(MatchMode.Duel, 14)]
        public void NpcFightersFinishAMatch(MatchMode mode, int seed)
        {
            var m = BotMatch(mode, 0.6f, 0.6f, seed);
            float t = 0; int hits = 0, kos = 0, rounds = 0;
            const float dt = 1f / 30f;
            while (m.State.Phase != MatchPhase.MatchEnd && t < 60f * 25f)
            {
                m.Update(dt);
                hits += m.Hits.Count;
                foreach (var h in m.Hits) if (h.KnockedOut) kos++;
                if (m.State.RoundEnded) rounds++;
                foreach (var f in m.Fighters)
                {
                    Assert.False(float.IsNaN(f.Body.Position.X));
                    Assert.True(Vector3.Distance(new Vector3(f.Body.Position.X, 0, f.Body.Position.Z), new Vector3(200, 0, 0)) <= m.Radius + 0.01f);
                }
                t += dt;
            }
            Assert.Equal(MatchPhase.MatchEnd, m.State.Phase);
            Assert.InRange(m.State.MatchWinner, 0, 1);
            Assert.Equal(MatchState.RoundsToWin, m.State.Score[m.State.MatchWinner]);
            Assert.True(rounds >= 3);
            Assert.True(hits > 10, "hits " + hits);
            Assert.True(kos >= 3, "knockouts " + kos);
            foreach (var h in m.Hits) Assert.NotEqual(m.Get(h.AttackerId).Team, m.Get(h.TargetId).Team);
        }

        /// <summary>Round length, use of space and idle time of bot matches in the arena.</summary>
        [Theory]
        [InlineData(MatchMode.Ranked5v5)]
        [InlineData(MatchMode.Duel)]
        public void BotsUseTheArenaAndRoundsDoNotDrag(MatchMode mode)
        {
            const float dt = 1f / 30f;
            int rounds = 0, timeouts = 0; long alive = 0, idle = 0, outer = 0; float fight = 0, first = 0, high = 0; int longestIdle = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                var m = BotMatch(mode, 0.3f + 0.08f * seed, 0.3f + 0.08f * seed, 300 + seed);
                var still = new Dictionary<int, int>();
                float t = 0, roundT = 0; bool contact = false;
                while (m.State.Phase != MatchPhase.MatchEnd && t < 60f * 25f)
                {
                    m.Update(dt); t += dt;
                    if (m.State.Phase == MatchPhase.Fight)
                    {
                        fight += dt; roundT += dt;
                        if (!contact && m.Hits.Count > 0) { contact = true; first += roundT; }
                        foreach (var f in m.Fighters)
                        {
                            if (!f.Alive) continue;
                            alive++;
                            var d = f.Body.Position - m.Center; high = Math.Max(high, d.Y); d.Y = 0;
                            if (d.Length() > m.Radius * 0.4f) outer++;
                            float near = float.MaxValue;
                            foreach (var e in m.Fighters) if (e.Team != f.Team && e.Alive) near = Math.Min(near, Vector3.Distance(e.Body.Position, f.Body.Position));
                            int n; still.TryGetValue(f.Id, out n);
                            n = f.Body.Velocity.Length() < 0.2f && near > 5f && !f.Combat.Stunned ? n + 1 : 0;
                            still[f.Id] = n; if (n > 0) idle++;
                            longestIdle = Math.Max(longestIdle, n);
                        }
                    }
                    if (m.State.RoundEnded) { rounds++; if (m.State.RoundEndReason == "time") timeouts++; roundT = 0; contact = false; }
                }
                Assert.Equal(MatchPhase.MatchEnd, m.State.Phase);
            }
            _out.WriteLine(mode + ": rounds " + rounds + ", mean " + (fight / rounds) + " s, first hit after " + (first / rounds) + " s, timeouts " + timeouts
                + ", outer " + (100.0 * outer / alive) + " %, idle " + (100.0 * idle / alive) + " %, longest idle " + longestIdle * dt + " s, highest " + high);
            Assert.InRange(first / rounds, 1f, 9f);
            Assert.InRange(fight / rounds, 8f, MatchState.RoundTimeLimit * 0.6f);
            Assert.True(timeouts <= rounds / 10, "timeouts " + timeouts + " of " + rounds);
            Assert.True(idle < alive * 0.02, "idle share");
            Assert.True(longestIdle * dt < 4f, "longest idle " + longestIdle * dt);
            Assert.True(outer > alive * 0.08, "outer share " + (double)outer / alive);
        }

        [Fact]
        public void StrongerBotsUsuallyWin()
        {
            int strongWins = 0;
            for (int seed = 0; seed < 6; seed++)
            {
                var m = BotMatch(MatchMode.Ranked5v5, 0.95f, 0.15f, 100 + seed);
                float t = 0;
                while (m.State.Phase != MatchPhase.MatchEnd && t < 60f * 25f) { m.Update(1f / 30f); t += 1f / 30f; }
                if (m.State.MatchWinner == 0) strongWins++;
            }
            Assert.True(strongWins >= 5, "strong team won " + strongWins + " of 6");
        }
    }
}
