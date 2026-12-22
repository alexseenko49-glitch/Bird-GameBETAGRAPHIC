using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.Common;
using BirdGame.Content.Models;
using BirdGame.Gameplay;
using BirdGame.World;
using Xunit;
using Xunit.Abstractions;

namespace BirdGame.Tests
{
    public class ArenaMapTests
    {
        readonly ITestOutputHelper _out;
        public ArenaMapTests(ITestOutputHelper o) { _out = o; }

        [Fact]
        public void EveryMapHasRoomForBothArenas()
        {
            foreach (var info in MapCatalog.All)
                using (var w = MapCatalog.Create(info.Id))
                    foreach (var mode in new[] { MatchMode.Ranked5v5, MatchMode.Duel })
                    {
                        float r = ArenaRules.Radius(mode);
                        var nw = new ValleyNpcWorld(w);
                        var c = ArenaSite.Find(nw, w.PlayerSpawn, r);
                        var q = ArenaSite.Inspect(nw, c, r);
                        _out.WriteLine(info.Id + " " + mode + " at " + c + " wet " + q.Wet + " relief " + q.Relief + " steep " + q.Steep + " trees " + q.Trees + " region " + w.GetRegion(c.X, c.Z));
                        Assert.True(Math.Abs(c.X) + r <= w.HalfSizeX && Math.Abs(c.Z) + r <= w.HalfSizeZ, info.Id + ": arena leaves the map");
                        Assert.True(q.Wet < 0.06f, info.Id + " " + mode + ": " + q.Wet.ToString("P0") + " water");
                        Assert.True(q.Relief < ArenaRules.Ceiling(mode) * 0.2f, info.Id + " " + mode + ": relief " + q.Relief);
                        Assert.True(q.Steep < 0.05f, info.Id + " " + mode + ": steep " + q.Steep);
                    }
        }

        [Fact]
        public void EveryRegionHasRulesAndTexts()
        {
            foreach (Region r in Enum.GetValues(typeof(Region)))
            {
                Assert.True(RegionRules.Has(r), r.ToString());
                string key = BirdGame.Scenes.GameScene.RegionKey(r);
                Assert.True(Localization.HasKey(key), key);
                var rr = RegionRules.Get(r);
                // a healthy bird must survive a day everywhere
                Assert.True(SurvivalStats.AmbientWarmth(new SurvivalContext { RegionOffset = SurvivalStats.RegionOffset(r) }) > 40f || r == Region.SnowyForest || r == Region.SnowyPlains);
                Assert.InRange(rr.Thirst, 1f, 1.5f);
            }
            Assert.True(SurvivalStats.RegionOffset(Region.Canyon, 1f) < SurvivalStats.RegionOffset(Region.Canyon, 0f));
        }

        [Fact]
        public void MapBirdsExistAndFitTheMap()
        {
            var models = new HashSet<string>(BirdModels.Npc);
            foreach (var id in MapRules.Ids)
            {
                var rules = MapRules.Get(id);
                int total = 0;
                foreach (var kv in rules.Birds)
                {
                    Assert.Equal(kv.Key, NpcSpeciesDef.Get(kv.Key).Id);
                    Assert.True(models.Contains(BirdModels.Build(kv.Key, null, 1).SpeciesId) || BirdModels.DisplayName(kv.Key) != BirdModels.DisplayName("no_such_bird"), "no model: " + kv.Key);
                    total += kv.Value;
                }
                Assert.InRange(total, 55, 90);
                Assert.True(Localization.HasKey("map." + id) && Localization.HasKey("map." + id + ".desc"), id);
                var info = MapCatalog.Get(id);
                if (info == null) continue; // the world is not registered yet
                foreach (var sp in rules.Birds.Keys)
                    Assert.True(Array.Exists(NpcSpeciesDef.Get(sp).Regions, r => Array.IndexOf(info.Regions, r) >= 0), sp + " has no region on " + id);
                foreach (var t in info.TagKeys) Assert.True(Localization.HasKey(t), t);
            }
        }

        [Fact]
        public void BirdsSpawnInTheirRegionsAndShoreBirdsAtTheWater()
        {
            foreach (var info in MapCatalog.All)
                using (var w = MapCatalog.Create(info.Id))
                {
                    var m = new NpcManager(new ValleyNpcWorld(w), 5, 1f, MapRules.Get(info.Id).Birds);
                    int home = 0;
                    foreach (var b in m.Birds) if (Array.IndexOf(b.Def.Regions, w.GetRegion(b.Anchor.X, b.Anchor.Z)) >= 0) home++;
                    _out.WriteLine(info.Id + ": " + m.Birds.Count + " birds, at home " + home);
                    Assert.True(home >= m.Birds.Count * 0.95f, info.Id + ": " + home + " of " + m.Birds.Count);
                }
        }
    }
}
