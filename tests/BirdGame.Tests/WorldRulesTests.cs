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

        /// <summary>Walks and flies a bird in eight directions on every map: never below the ground, out of the map or stuck near the spawn.</summary>
        [Fact]
        public void BirdsCanWalkAndFlyOnEveryMap()
        {
            var bad = new List<string>();
            foreach (var info in MapCatalog.All)
                using (var w = MapCatalog.Create(info.Id))
                {
                    int walkedFar = 0, swam = 0;
                    foreach (bool fly in new[] { false, true })
                        for (int d = 0; d < 8; d++)
                        {
                            var p = new PlayerController(BirdSpecies.Get("eagle"), new ValleyWorld(w), w.PlayerSpawn);
                            var input = new PlayerInput { Move = new Vector2(0, 1), CameraYaw = d * 0.785f, SprintHeld = true };
                            for (int i = 0; i < 30 * 60; i++)
                            {
                                input.FlyPressed = fly && i % 20 == 0; input.FlyHeld = fly && i % 60 < 40; input.DescendHeld = fly && i > 1200;
                                p.Stats.Hp = p.Stats.MaxHp; p.Stats.Stamina = p.Stats.MaxStamina;
                                p.Update(1f / 30, input);
                                if (p.State == MoveState.Swim) swam++;
                                Vector3 q = p.Position;
                                if (float.IsNaN(q.X + q.Y + q.Z) || q.Y < w.GetHeight(q.X, q.Z) - 0.3f || Math.Abs(q.X) > w.HalfSizeX + 1 || Math.Abs(q.Z) > w.HalfSizeZ + 1)
                                { bad.Add(info.Id + (fly ? " fly " : " walk ") + d + ": " + q + " ground " + w.GetHeight(q.X, q.Z)); break; }
                            }
                            if (!fly && Vector3.Distance(p.Position, w.PlayerSpawn) > 60f) walkedFar++;
                        }
                    if (walkedFar < 5) bad.Add(info.Id + ": only " + walkedFar + " of 8 ways out of the spawn on foot");
                    // open sea: the bird floats on it, unharmed
                    for (float x = -w.HalfSizeX + 60; x < w.HalfSizeX - 60; x += 97)
                    {
                        float wh; bool ice;
                        if (!w.IsSaltWater(x, 40) || !w.GetWater(x, 40, out wh, out ice) || wh - w.GetHeight(x, 40) < 2f) continue;
                        var p = new PlayerController(BirdSpecies.Get("eagle"), new ValleyWorld(w), new Vector3(x, wh + 2, 40));
                        for (int i = 0; i < 300; i++) p.Update(1f / 30, default(PlayerInput));
                        if (Math.Abs(p.Position.Y - wh) > 0.8f || p.Stats.Hp < p.Stats.MaxHp) bad.Add(info.Id + ": sea at " + x + " bird y " + p.Position.Y + " hp " + p.Stats.Hp);
                        for (int i = 0; i < 150; i++) p.Update(1f / 30, new PlayerInput { FlyPressed = i % 20 == 0, FlyHeld = true, Move = new Vector2(0, 1) });
                        if (p.Position.Y < wh + 1f) bad.Add(info.Id + ": cannot take off from the sea at " + x);
                    }
                }
            Assert.True(bad.Count == 0, string.Join("\n", bad));
        }

        [Fact]
        public void CameraKeepsOutOfRocksWithoutJitter()
        {
            float wall = 100f; bool thickWall = true;
            var c = new ThirdPersonCamera { Pitch = 0f, Cast = (Vector3 f, Vector3 d, float m, float r, out bool t) => { t = thickWall; return Math.Min(m, wall); } };
            c.Configure(4f, 0.5f);
            Action<int> run = n => { for (int i = 0; i < n; i++) c.Update(1f / 60, Vector2.Zero, 0, Vector3.Zero, 0, false, 0, (x, z) => -50f); };
            Func<float> dist = () => Vector3.Distance(c.Position, c.Target);
            run(30); Assert.InRange(dist(), 3.9f, 4.1f);
            wall = 1.5f; run(1); Assert.InRange(dist(), 2.5f, 3.9f); // smooth, no jump
            run(40); Assert.InRange(dist(), 1.4f, 1.6f);
            wall = 100f; run(10); Assert.InRange(dist(), 1.4f, 1.6f); // waits before it moves out
            run(200); Assert.InRange(dist(), 3.9f, 4.1f);
            // trees passing by quickly do not move it at all
            thickWall = false;
            for (int k = 0; k < 10; k++) { wall = 1f; run(8); wall = 100f; run(8); Assert.InRange(dist(), 3.9f, 4.1f); }
            wall = 1f; run(90); Assert.InRange(dist(), 0.9f, 1.1f); // one that stays in the way does
        }

        [Fact]
        public void SphereCastAgreesWithTheCollisionOfTheBird()
        {
            foreach (string id in new[] { "amber_canyon", "gull_coast", "endless_forest", "coral_crown" })
                using (var w = MapCatalog.Create(id))
                {
                    var rng = new Random(5); int hits = 0, wrong = 0;
                    for (int n = 0; n < 20000; n++)
                    {
                        var from = new Vector3((float)(rng.NextDouble() - 0.5) * w.HalfSizeX * 1.6f, 0, (float)(rng.NextDouble() - 0.5) * w.HalfSizeZ * 1.6f);
                        from.Y = w.GetHeight(from.X, from.Z) + 1f + (float)rng.NextDouble() * 6f;
                        var dir = Vector3.Normalize(new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() * 0.3f, (float)rng.NextDouble() - 0.5f));
                        var p = from; if (w.ResolveCollision(ref p, 0.25f)) continue;
                        bool thick; float d = w.SphereCast(from, dir, 8f, 0.25f, out thick);
                        if (d >= 8f) continue;
                        hits++;
                        // ResolveCollision treats the ends of trunks a little differently: test just inside the surface
                        p = from + dir * (d + 0.1f);
                        if (!w.ResolveCollision(ref p, 0.25f)) wrong++;
                    }
                    Assert.True(hits > 20, id + " hits " + hits);
                    Assert.True(wrong <= hits / 10, id + ": " + wrong + " of " + hits + " hits without an object");
                }
        }

        [Fact]
        public void BurnTextsAreLocalised()
        {
            foreach (string k in new[] { "hud.lava", "hud.protected", "hud.sea_water", "death.lava" }) Assert.True(Localization.HasKey(k), k);
        }
    }
}
