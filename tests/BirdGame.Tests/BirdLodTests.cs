using System;
using System.Collections.Generic;
using BirdGame.Content.Models;
using BirdGame.Rendering;
using Xunit;

namespace BirdGame.Tests
{
    public class BirdLodTests
    {
        const float Fov = 70f;

        static BirdLodPolicy Policy(int quality = 1, int screenHeight = 1080)
        {
            var p = new BirdLodPolicy();
            p.Configure(quality);
            p.BeginFrame(Fov, screenHeight);
            return p;
        }

        /// <summary>Distance at which a bird of the given size covers px pixels.</summary>
        static float At(BirdLodPolicy p, float size, float px) { return p.PixelSize(size, 1f) / px; }

        [Theory]
        [InlineData(0, 40f, 12)]
        [InlineData(1, 40f, 20)]
        [InlineData(2, 50f, 32)]
        [InlineData(3, 60f, 44)]
        [InlineData(4, 60f, 44)]
        public void SpeciesWithoutMidModelKeepTheDistanceRule(int quality, float dist, int cap)
        {
            var p = Policy(quality);
            foreach (var prev in new[] { BirdLevel.Full, BirdLevel.Far })
            {
                Assert.Equal(BirdLevel.Full, p.Choose(0.2f, dist - 0.01f, 16000, false, cap - 1, prev));
                Assert.Equal(BirdLevel.Far, p.Choose(0.2f, dist, 16000, false, 0, prev));
                Assert.Equal(BirdLevel.Far, p.Choose(0.2f, 1f, 16000, false, cap, prev));
                Assert.Equal(BirdLevel.Full, p.Choose(0.2f, 500f, 16000, false, -1, prev)); // match birds: always the full model
            }
            Assert.Equal(0, p.FullTrianglesUsed);
        }

        [Fact]
        public void LevelFollowsSizeOnScreen()
        {
            var p = Policy();
            const float eagle = 1f, robin = 0.2f;
            Assert.Equal(BirdLevel.Full, p.Choose(eagle, 5f, 12000, true, 0, BirdLevel.Far));
            Assert.Equal(BirdLevel.Mid, p.Choose(robin, 5f, 12000, true, 0, BirdLevel.Far));
            Assert.Equal(BirdLevel.Mid, p.Choose(eagle, 25f, 12000, true, 0, BirdLevel.Far));
            Assert.Equal(BirdLevel.Far, p.Choose(robin, 25f, 12000, true, 0, BirdLevel.Far));
            Assert.Equal(BirdLevel.Mid, p.Choose(robin, 300f, 12000, true, -1, BirdLevel.Mid)); // a fighter must stay animated
        }

        [Fact]
        public void NoFlickerWhileHoveringAroundAThreshold()
        {
            foreach (bool upper in new[] { true, false })
            {
                var p = Policy();
                float d = At(p, 1f, upper ? p.FullPixels : p.MidPixels);
                var level = BirdLevel.Far;
                int changes = 0;
                for (int i = 0; i < 100; i++)
                {
                    p.BeginFrame(Fov, 1080);
                    var next = p.Choose(1f, d * (i % 2 == 0 ? 0.95f : 1.05f), 12000, true, 0, level);
                    if (next != level) changes++;
                    level = next;
                }
                Assert.Equal(1, changes);
                Assert.Equal(upper ? BirdLevel.Full : BirdLevel.Mid, level);
                Assert.Equal(upper ? BirdLevel.Mid : BirdLevel.Far, p.Choose(1f, d * 1.3f, 12000, true, 0, level));
            }
        }

        [Fact]
        public void FullTrianglesStayInsideTheBudget()
        {
            var p = Policy(1);
            const int tris = 12000;
            var levels = new BirdLevel[20];
            for (int i = 0; i < levels.Length; i++) levels[i] = BirdLevel.Far;
            var rng = new Random(5);
            int changes = 0;
            for (int frame = 0; frame < 50; frame++)
            {
                p.BeginFrame(Fov, 1080);
                for (int i = 0; i < levels.Length; i++)
                {
                    var next = p.Choose(1f, 3f + 0.05f * i + 0.04f * (float)rng.NextDouble(), tris, true, i, levels[i]);
                    if (frame > 0 && next != levels[i]) changes++;
                    levels[i] = next;
                }
                Assert.True(p.FullTrianglesUsed <= p.FullTriangleBudget);
            }
            Assert.Equal(0, changes);
            int full = Array.FindAll(levels, l => l == BirdLevel.Full).Length;
            Assert.InRange(full, 3, 5);
            Assert.All(levels, l => Assert.NotEqual(BirdLevel.Far, l));
            // a fighter right in front of the camera is never degraded
            Assert.Equal(BirdLevel.Full, p.Choose(1f, 2f, tris, true, -1, BirdLevel.Mid));
        }

        [Fact]
        public void BudgetReturnsWhenANewFrameStarts()
        {
            var p = Policy(1);
            Assert.Equal(BirdLevel.Mid, p.Choose(1f, 3f, 70000, true, 0, BirdLevel.Full));
            for (int i = 0; i < 5; i++) p.Choose(1f, 3f, 12000, true, i, BirdLevel.Full);
            Assert.Equal(BirdLevel.Mid, p.Choose(1f, 3f, 12000, true, 5, BirdLevel.Full));
            p.BeginFrame(Fov, 1080);
            Assert.Equal(BirdLevel.Full, p.Choose(1f, 3f, 12000, true, 5, BirdLevel.Full));
        }

        /// <summary>Contract with the model builders: a species that has an intermediate model must have one the full model's animator can pose.</summary>
        [Fact]
        public void EveryIntermediateModelCanReplaceItsFullModel()
        {
            var bad = new List<string>();
            var ids = new HashSet<string>(BirdModels.Playable);
            ids.UnionWith(BirdModels.Npc);
            foreach (var id in ids)
            {
                var mid = BirdModels.Build(id, null, BirdLodPolicy.MidModelLod);
                if (mid.TriangleCount <= 600) continue; // not converted yet: answers with the distant model
                var full = BirdModels.Build(id, null, 0);
                if (!BirdLodPolicy.WantsMid(full) || !BirdLodPolicy.MidUsable(full, mid)) bad.Add(id + " " + full.TriangleCount + "/" + mid.TriangleCount + " triangles, " + full.Parts.Count + "/" + mid.Parts.Count + " parts");
            }
            Assert.Empty(bad);
        }
    }
}
