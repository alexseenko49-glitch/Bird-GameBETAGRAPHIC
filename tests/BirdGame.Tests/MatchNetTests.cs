using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Threading;
using BirdGame.Gameplay;
using BirdGame.Net;
using Xunit;

namespace BirdGame.Tests
{
    /// <summary>5x5 Ranked / Duel over real loopback sockets: mode in Welcome/discovery, team balancing, the MatchState broadcast,
    /// no attacks outside the fight phase, no friendly fire, rounds won by knock-outs.</summary>
    public class MatchNetTests
    {
        static GameServer StartServer(MatchMode mode)
        {
            var s = new GameServer(new ServerConfig { Name = "Arena", MapId = "forest_valley", Seed = 7, Port = 0, DiscoveryPort = -1, Pvp = false, MaxPlayers = 16, EmptyShutdownDelay = 5f, Mode = mode });
            s.ArenaCenter = new Vector3(100, 0, 100);
            s.Ground = (x, z) => 0f;
            s.Start();
            return s;
        }

        static GameClient Join(GameServer s, string name)
        {
            var c = new GameClient(new NetPlayerInfo { Name = name, Bird = "parrot", Elo = 640 });
            bool done = false;
            var t = new Thread(() => { while (!done) { s.Tick(0.02f); Thread.Sleep(5); } });
            t.Start();
            bool ok = c.Connect("127.0.0.1", s.Port, 3000);
            done = true; t.Join();
            Assert.True(ok, "connect failed: " + c.Reason);
            return c;
        }

        static bool Pump(GameServer s, GameClient[] clients, List<HitResult>[] hits, Func<bool> until, int ms = 3000, float dt = 0.02f)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                s.Tick(dt);
                for (int i = 0; i < clients.Length; i++) { clients[i].Poll(dt); if (hits != null) hits[i].AddRange(clients[i].Hits); }
                if (until()) return true;
                Thread.Sleep(5);
            }
            return until();
        }

        static NetPlayerState St(Vector3 p) { return new NetPlayerState { Position = p, Hp = 100, MaxHp = 100 }; }
        static AttackInfo Peck() { return new AttackInfo { Kind = AttackKind.Peck, Damage = 12, Range = 1f, ArcCos = 0.3f, Knockback = 4, CritChance = 0, CritMultiplier = 1.6f }; }
        static List<HitResult>[] Hits(int n) { var h = new List<HitResult>[n]; for (int i = 0; i < n; i++) h[i] = new List<HitResult>(); return h; }

        [Fact]
        public void DuelServerForcesTwoPlayersPvpAndSendsTheMode()
        {
            using (var s = StartServer(MatchMode.Duel))
            {
                Assert.Equal(2, s.Config.MaxPlayers);
                Assert.True(s.Config.Pvp);
                Assert.NotNull(s.Match);
                var a = Join(s, "A"); var b = Join(s, "B");
                Assert.Equal(MatchMode.Duel, a.Mode);
                Assert.Equal(MatchMode.Duel, b.Mode);
                // discovery reply carries the mode
                var info = LanDiscovery.Parse(s.BuildInfo(), System.Net.IPAddress.Loopback);
                Assert.NotNull(info);
                Assert.Equal(MatchMode.Duel, info.Mode);
                // a third player is refused (full)
                var c = new GameClient(new NetPlayerInfo { Name = "C", Bird = "parrot" });
                bool done = false;
                var t = new Thread(() => { while (!done) { s.Tick(0.02f); Thread.Sleep(5); } });
                t.Start();
                Assert.False(c.Connect("127.0.0.1", s.Port, 2000));
                done = true; t.Join();
                a.Leave(); b.Leave();
            }
        }

        [Fact]
        public void DuelRoundsAreWonByKnockOutAndSyncedToClients()
        {
            using (var s = StartServer(MatchMode.Duel))
            {
                var a = Join(s, "A"); var b = Join(s, "B");
                var cl = new[] { a, b }; var hits = Hits(2);
                Assert.NotEqual(s.TeamOf(a.LocalId), s.TeamOf(b.LocalId));
                Assert.True(Pump(s, cl, hits, () => a.Match != null && b.Match != null && b.Match.Roster.Count == 2));
                Assert.Equal(MatchPhase.Waiting, b.Match.Phase);
                Assert.True(s.StartMatch());
                Assert.True(Pump(s, cl, hits, () => a.Match.Phase == MatchPhase.Countdown && b.Match.Phase == MatchPhase.Countdown));
                NetRosterEntry ra, rb;
                Assert.True(a.Match.TryGet(a.LocalId, out ra));
                Assert.True(a.Match.TryGet(b.LocalId, out rb));
                Assert.True(ra.InRound && rb.InRound);
                Assert.True(Vector3.Distance(ra.Spawn, rb.Spawn) > 10f, "duelists spawn apart");
                Assert.True(Vector3.Distance(ra.Spawn, s.ArenaCenter) < 15f);
                // attacks during the countdown do nothing
                a.SendState(St(new Vector3(100, 0, 100))); b.SendState(St(new Vector3(100, 0, 101.1f)));
                Pump(s, cl, hits, () => false, 150);
                a.SendAttack(Peck(), new Vector3(100, 0, 100), Vector3.UnitZ, 0.3f);
                Pump(s, cl, hits, () => false, 200);
                Assert.DoesNotContain(hits[1], h => h.TargetIsPlayer);
                // fight
                Assert.True(Pump(s, cl, hits, () => b.Match.Phase == MatchPhase.Fight, 6000, 0.05f));
                a.SendAttack(Peck(), new Vector3(100, 0, 100), Vector3.UnitZ, 0.3f);
                Assert.True(Pump(s, cl, hits, () => hits[1].Exists(h => h.TargetId == b.LocalId)));
                Assert.Equal(a.LocalId, hits[1][0].AttackerId);
                // B is knocked out -> A's team takes the round
                var ko = St(new Vector3(100, 0, 101.1f)); ko.Hp = 0; ko.Flags = NetPlayerFlags.KnockedOut;
                b.SendState(ko);
                Assert.True(Pump(s, cl, hits, () => b.Match.Phase == MatchPhase.RoundEnd));
                int ta = s.TeamOf(a.LocalId);
                Assert.Equal(ta, b.Match.RoundWinner);
                Assert.Equal(1, ta == 0 ? b.Match.Score0 : b.Match.Score1);
                Assert.Equal("ko", b.Match.Reason);
                // the next round starts with a new serial (clients revive on it)
                int serial = b.Match.Serial;
                b.SendState(St(new Vector3(100, 0, 101.1f)));
                Assert.True(Pump(s, cl, hits, () => b.Match.Serial != serial && b.Match.Round == 2, 8000, 0.05f));
                a.Leave(); b.Leave();
            }
        }

        [Fact]
        public void FiveVFiveBalancesTeamsAndHasNoFriendlyFire()
        {
            using (var s = StartServer(MatchMode.Ranked5v5))
            {
                Assert.Equal(10, s.Config.MaxPlayers);
                var a = Join(s, "A"); var b = Join(s, "B"); var c = Join(s, "C");
                var cl = new[] { a, b, c }; var hits = Hits(3);
                Assert.Equal(2, s.TeamCount(0));
                Assert.Equal(1, s.TeamCount(1));
                // find a teammate and an enemy of A
                var mate = s.TeamOf(b.LocalId) == s.TeamOf(a.LocalId) ? b : c;
                var foe = mate == b ? c : b;
                Assert.NotEqual(s.TeamOf(a.LocalId), s.TeamOf(foe.LocalId));
                Assert.True(s.StartMatch());
                Assert.True(Pump(s, cl, hits, () => a.Match != null && a.Match.Phase == MatchPhase.Fight, 8000, 0.05f));
                a.SendState(St(new Vector3(100, 0, 100)));
                mate.SendState(St(new Vector3(100, 0, 101.1f)));
                foe.SendState(St(new Vector3(100.3f, 0, 101.0f)));
                Pump(s, cl, hits, () => false, 150);
                a.SendAttack(Peck(), new Vector3(100, 0, 100), Vector3.UnitZ, 0.6f);
                int fi = Array.IndexOf(cl, foe);
                Assert.True(Pump(s, cl, hits, () => hits[fi].Exists(h => h.TargetId == foe.LocalId)));
                Pump(s, cl, hits, () => false, 200);
                // hits are broadcast to everyone (effects): none of them may target the teammate
                foreach (var hl in hits) Assert.DoesNotContain(hl, h => h.TargetIsPlayer && h.TargetId == mate.LocalId);
                // a team whose players all leave forfeits the match
                foe.Leave();
                Assert.True(Pump(s, new[] { a, mate }, null, () => a.Match.Phase == MatchPhase.MatchEnd, 3000, 0.05f));
                Assert.Equal(s.TeamOf(a.LocalId), a.Match.MatchWinner);
                a.Leave(); mate.Leave();
            }
        }

        [Fact]
        public void MatchInfoRoundTrips()
        {
            var m = new NetMatchInfo { Mode = MatchMode.Ranked5v5, Phase = MatchPhase.RoundEnd, Round = 3, Score0 = 2, Score1 = 1, RoundWinner = 0, MatchWinner = -1, Serial = 9, PhaseTime = 1.5f, Reason = "time", ArenaCenter = new Vector3(1, 2, 3), ArenaRadius = 46, ArenaCeiling = 24 };
            m.Roster.Add(new NetRosterEntry { Id = 4, Team = 1, InRound = true, Spawn = new Vector3(5, 6, 7), Yaw = 1.2f });
            var ms = new System.IO.MemoryStream();
            var w = new System.IO.BinaryWriter(ms); m.Write(w); w.Flush();
            ms.Position = 0;
            var r = NetMatchInfo.Read(new System.IO.BinaryReader(ms));
            Assert.Equal(MatchPhase.RoundEnd, r.Phase); Assert.Equal(3, r.Round); Assert.Equal(2, r.Score0); Assert.Equal(1, r.Score1);
            Assert.Equal(-1, r.MatchWinner); Assert.Equal("time", r.Reason); Assert.Equal(9, r.Serial);
            Assert.Single(r.Roster); Assert.Equal(1, r.Roster[0].Team); Assert.Equal(new Vector3(5, 6, 7), r.Roster[0].Spawn);
        }
    }
}
