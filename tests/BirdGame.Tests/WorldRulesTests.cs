using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.Common;
using BirdGame.Gameplay;
using BirdGame.World;
using Xunit;

namespace BirdGame.Tests
{
    /// <summary>Lava, salt water and "every build generates the same world".</summary>
    public class WorldRulesTests
    {
        static readonly Vector3 Lava = new Vector3(0, 0, 60); // FlatWorld: pool of 10 m radius

        static PlayerController Bird(string id, Vector3 at) { return new PlayerController(BirdSpecies.Get(id), new FlatWorld(), at); }

        [Fact]
        public void LavaBurnsAndThrowsTheBirdUp()
        {
            var p = Bird("parrot", Lava);
            float hp = p.Stats.Hp, top = 0; bool ev = false;
            for (int i = 0; i < 30; i++) { p.Update(1f / 30, default(PlayerInput)); top = Math.Max(top, p.Position.Y); ev |= p.Events.Contains(PlayerEvent.Burned); }
            float lost = hp - p.Stats.Hp;
            Assert.InRange(lost, 15f, 27f); // about 25 HP per second
            Assert.True(ev); Assert.True(top > 0.2f, "no knock: " + top);
            Assert.Equal(DamageCause.Burn, p.Stats.LastDamage);
            for (int i = 0; i < 600 && !p.Stats.IsDead; i++) p.Update(1f / 30, default(PlayerInput));
            Assert.True(p.Stats.IsDead);
        }

        [Fact]
        public void PhoenixProtectedAndFlyingBirdsDoNotBurn()
        {
            var phoenix = Bird("phoenix", Lava);
            var safe = Bird("parrot", Lava); safe.FireProof = true;
            var beside = Bird("parrot", Lava + new Vector3(12, 0, 0));
            foreach (var p in new[] { phoenix, safe, beside })
            {
                float hp = p.Stats.Hp;
                for (int i = 0; i < 60; i++) p.Update(1f / 30, default(PlayerInput));
                Assert.Equal(hp, p.Stats.Hp);
            }
            float y;
            Assert.False(new FlatWorld().Hazard(12, 60, out y));
        }

        [Fact]
        public void FightersOfAMatchKeepOutOfLava()
        {
            // lava pool in the middle of the way between the teams
            var world = new FlatWorld(); float bot = 0, all = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var m = new ArenaMatch(MatchMode.Ranked5v5, new Vector3(0, 0, 60), (x, z) => 0f, seed);
                string[] ids = { "kiwi", "ostrich", "crow", "eagle", "pigeon" };
                for (int i = 0; i < 10; i++)
                {
                    var sp = BirdSpecies.Get(ids[i % 5]);
                    m.Add(i, i / 5, sp.Id, sp, new PlayerController(sp, world, m.Center), new PlayerCombat(sp.Combat), new ArenaBrain(0.7f, seed * 10 + i));
                }
                m.PlaceSpawns(); m.State.Start(); m.ResetRound();
                for (int k = 0; k < 40 * 30; k++)
                {
                    m.Update(1f / 30);
                    foreach (var f in m.Fighters) if (!f.Body.Stats.IsDead) { all++; if (f.Body.OnLava) bot++; }
                }
            }
            Assert.True(bot / all < 0.005f, "share of time in lava: " + bot / all);
        }

        [Fact]
        public void NpcsNeverStandInLava()
        {
            var info = MapCatalog.Get("ashen_peak");
            using (var w = MapCatalog.Create(info.Id))
            {
                var m = new NpcManager(new ValleyNpcWorld(w), 11, 1f, MapRules.Get(info.Id).Birds);
                var ctx = new NpcContext { PlayerPos = w.PlayerSpawn, PlayerVisibility = 1f };
                for (int i = 0; i < 1500; i++)
                {
                    m.Update(0.1f, ctx);
                    foreach (var b in m.Birds)
                    {
                        float y;
                        if (w.GetHazard(b.Position.X, b.Position.Z, out y)) Assert.True(b.Position.Y > y, b.Def.Id + " " + b.State + " stands in lava at step " + i);
                    }
                }
            }
        }

        [Fact]
        public void NothingLiesInLavaAndLavaExistsOnlyOnAshenPeak()
        {
            foreach (var info in MapCatalog.All)
                using (var w = MapCatalog.Create(info.Id))
                {
                    float y; int lava = 0;
                    for (float x = -w.HalfSizeX; x < w.HalfSizeX; x += 8) for (float z = -w.HalfSizeZ; z < w.HalfSizeZ; z += 8) if (w.GetHazard(x, z, out y)) lava++;
                    Assert.Equal(info.Id == "ashen_peak", lava > 0);
                    Assert.False(w.GetHazard(w.PlayerSpawn.X, w.PlayerSpawn.Z, out y));
                    foreach (var r in w.ResourceSpawns) Assert.False(w.GetHazard(r.Position.X, r.Position.Z, out y), info.Id + " item in lava");
                    foreach (var n in w.Nests) Assert.False(w.GetHazard(n.Position.X, n.Position.Z, out y), info.Id + " nest in lava");
                    foreach (var mode in new[] { MatchMode.Ranked5v5, MatchMode.Duel })
                    {
                        float r = ArenaRules.Radius(mode);
                        var c = ArenaSite.Find(new ValleyNpcWorld(w), w.PlayerSpawn, r);
                        int hot = 0;
                        for (float a = 0; a < 6.28f; a += 0.2f) for (float d = 0; d < r * 0.7f; d += 5) if (w.GetHazard(c.X + d * (float)Math.Cos(a), c.Z + d * (float)Math.Sin(a), out y)) hot++;
                        Assert.Equal(0, hot);
                    }
                }
        }

        [Fact]
        public void SeaIsSaltyLakesAreNot()
        {
            foreach (string id in new[] { "gull_coast", "coral_crown" })
                using (var w = MapCatalog.Create(id))
                {
                    int salt = 0, fresh = 0; float wh; bool ice;
                    for (float x = -w.HalfSizeX; x < w.HalfSizeX; x += 6) for (float z = -w.HalfSizeZ; z < w.HalfSizeZ; z += 6)
                        {
                            bool wet = w.GetWater(x, z, out wh, out ice);
                            if (w.IsSaltWater(x, z)) { Assert.True(wet); salt++; } else if (wet) fresh++;
                        }
                    Assert.True(salt > 100, id + " has no sea"); Assert.True(fresh > 3, id + " has no fresh water (" + fresh + ")");
                }
            using (var v = MapCatalog.Create("forest_valley"))
                foreach (var l in v.Lakes) Assert.False(v.IsSaltWater(l.Center.X, l.Center.Z));
        }

        [Fact]
        public void WorldsAreGeneratedTheSameWayEveryTime()
        {
            var seen = new HashSet<string>();
            foreach (var info in MapCatalog.All)
                using (var a = MapCatalog.Create(info.Id)) using (var b = MapCatalog.Create(info.Id))
                {
                    var fa = WorldFingerprint.Of(a); var fb = WorldFingerprint.Of(b);
                    Assert.Equal(fa.HashLine(), fb.HashLine());
                    Assert.True(seen.Add(fa.HashLine().Substring(info.Id.Length)));
                    string report;
                    // rounding differences of another runtime are fine ...
                    for (int i = 0; i < fb.Heights.Count; i++) fb.Heights[i] += 0.0005f;
                    Assert.True(WorldFingerprint.Compatible(fa, fb, out report), report);
                    // ... a missing item or a shifted wall is not
                    fb.Resources.RemoveAt(fb.Resources.Count / 2);
                    Assert.False(WorldFingerprint.Compatible(fa, fb, out report));
                    Assert.Contains("resources", report);
                }
        }

        [Fact]
        public void BurnTextsAreLocalised()
        {
            foreach (string k in new[] { "hud.lava", "hud.protected", "hud.sea_water", "death.lava" }) Assert.True(Localization.HasKey(k), k);
        }
    }
}
