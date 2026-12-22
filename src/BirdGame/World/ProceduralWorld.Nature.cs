using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.Content.Environment;

namespace BirdGame.World
{
    /// <summary>Ground cover recipes shared by the maps (render only).</summary>
    public abstract partial class ProceduralWorld
    {
        /// <summary>Models used by <see cref="TemperateCover"/>, for Preload.</summary>
        protected static readonly string[] TemperateCoverModels =
        {
            "grass_green_short_a", "grass_green_tall_a", "grass_golden_tall_a", "litter_a", "leaf_drift_a", "leaf_drift_b", "moss_a", "moss_b", "cones_a", "seedling_a", "seedling_b", "roots_a",
            "fern_a", "fern_b", "herb_a", "nettle_a", "dock_a", "celandine_a", "stone_a", "stone_b", "branch_a", "spruce_young_a", "bush_a"
        };

        /// <summary>1 at a tree trunk, 0 `reach` metres away: leaves, moss, snow and ferns gather at the roots.</summary>
        protected float Foot(float x, float z, float reach) { float r; float d = TrunkDist(x, z, out r); return d < -0.1f ? 0f : S(reach + r, 0f, d); }

        /// <summary>Temperate forest and meadow floor. weights: X = forest share, Y = meadow share (0..1); shade = canopy 0..1;
        /// open = 0 where nothing grows (water, snow, rock faces); ferns / mossy scale those two (1 = Forest Valley).</summary>
        protected void TemperateCover(NatureKit kit, List<CoverLayer> cover, Func<float, float, Vector2> weights, Func<float, float, float> shade, Func<float, float, float> open, float ferns, float mossy)
        {
            Func<float, float, float, float> patch = (x, z, size) => _nB.Sample(x / size + size, z / size - size);
            Func<float, float, float, float, float, float> mix = (x, z, forest, plains, o) => { var w = weights(x, z); return o * (w.X * forest + w.Y * plains); };
            string[] gs = { "grass_green_short_a" }, gt = { "grass_green_tall_a" }, dt = { "grass_golden_tall_a" };
            string[] litter = { "litter_a" }, fernSet = { "fern_a", "fern_b" }, herbs = { "herb_a", "nettle_a", "dock_a" }, flowers = { "celandine_a" }, stones = { "stone_a", "stone_b" }, sticks = { "branch_a" };
            string[] drifts = { "leaf_drift_a", "leaf_drift_b" }, moss = { "moss_a", "moss_b" };
            cover.Add(new CoverLayer { Prefabs = kit.Set(litter), Spacing = 1.05f, Distance = 20f, ScaleMin = .9f, ScaleMax = 1.2f, KeepClear = false, Density = (x, z) => mix(x, z, S(.3f, .7f, shade(x, z) + .5f * patch(x, z, 4.5f)) * .75f, 0f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(drifts), Spacing = 1.25f, Distance = 30f, ScaleMin = .8f, ScaleMax = 1.6f, KeepClear = false, Density = (x, z) => mix(x, z, C01(.9f * Foot(x, z, 1.5f) + .5f * S(.35f, .6f, patch(x, z, 5.5f)) * shade(x, z)), .4f * Foot(x, z, 1.2f), open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(moss), Spacing = 1.15f, Distance = 26f, ScaleMin = .7f, ScaleMax = 1.5f, KeepClear = false, Density = (x, z) => mix(x, z, C01(.75f * Foot(x, z, 1.1f) + .75f * mossy * S(.05f, .45f, patch(x, z, 7f)) * shade(x, z)), .05f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set("cones_a"), Spacing = 1.8f, Distance = 14f, KeepClear = false, Density = (x, z) => mix(x, z, .35f * Foot(x, z, 3.5f), 0f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set("seedling_a", "seedling_b"), Spacing = 1.9f, Distance = 30f, Align = .3f, ScaleMin = .7f, ScaleMax = 1.4f, Density = (x, z) => mix(x, z, .10f + .5f * S(.1f, .5f, patch(x, z, 9f)), .03f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set("roots_a"), Spacing = 1.5f, Distance = 40f, KeepClear = false, Thin = false, ScaleMin = .5f, ScaleMax = .85f, Sink = .06f, Density = (x, z) => { float r; float d = TrunkDist(x, z, out r); return r > .28f && d > 0f && d < .55f ? open(x, z) * .55f : 0f; } });
            cover.Add(new CoverLayer { Prefabs = kit.Set(gs), Spacing = .92f, Distance = 48f, ScaleMin = .8f, ScaleMax = 1.35f, Density = (x, z) => mix(x, z, C01(.9f - .75f * S(.3f, .8f, shade(x, z)) + .9f * patch(x, z, 5f)), C01(.8f - .4f * patch(x, z, 9f)), open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(gt), Spacing = 1.2f, Distance = 60f, ScaleMin = .8f, ScaleMax = 1.3f, Density = (x, z) => mix(x, z, C01(.6f - 1.0f * shade(x, z) + 1.1f * patch(x, z, 8f)), C01(.5f + .6f * patch(x, z, 14f)), open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(dt), Spacing = 1.15f, Distance = 65f, ScaleMin = .8f, ScaleMax = 1.35f, Density = (x, z) => mix(x, z, .02f, C01(.35f + 1.1f * _nG.Fbm(x / 50f, z / 50f, 2)), open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(fernSet), Spacing = 1.5f, Distance = 48f, ScaleMin = .7f, ScaleMax = 1.35f, Align = .4f, Density = (x, z) => mix(x, z, C01(S(-.02f, .35f, patch(x, z, 13f)) * .85f * ferns + .3f * Foot(x, z, 1.6f)) * S(.15f, .45f, shade(x, z)), 0f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(herbs), Spacing = 1.9f, Distance = 30f, Align = .4f, ScaleMin = .75f, ScaleMax = 1.3f, Density = (x, z) => mix(x, z, .12f + .6f * S(-.05f, .4f, patch(x, z, 6f)), .02f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(flowers), Spacing = 1.7f, Distance = 28f, Align = .6f, Density = (x, z) => mix(x, z, .45f * S(.2f, .5f, patch(x, z, 11f)) * (1f - shade(x, z)), .16f * S(.15f, .5f, patch(x, z, 17f)), open(x, z)) });
            // understorey: young spruces and hazel between the trunks (visual only, like the bushes of the world data nothing collides)
            cover.Add(new CoverLayer { Prefabs = kit.Set("spruce_young_a", "bush_a"), Spacing = 5.2f, Distance = 170f, Thin = false, Align = 0f, ScaleMin = .3f, ScaleMax = .85f, Density = (x, z) => mix(x, z, .10f + .7f * S(-.05f, .4f, patch(x, z, 31f)), .015f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(stones), Spacing = 2.4f, Distance = 38f, KeepClear = false, Thin = false, ScaleMin = .35f, ScaleMax = 1.3f, Density = (x, z) => { int li; float q = LakeQ(x, z, out li); return q < .95f ? 0f : q < 1.25f ? .55f : mix(x, z, .16f, .10f, open(x, z)); } });
            cover.Add(new CoverLayer { Prefabs = kit.Set(sticks), Spacing = 2.6f, Distance = 32f, KeepClear = false, ScaleMin = .6f, ScaleMax = 1.2f, Density = (x, z) => mix(x, z, .42f * S(.25f, .6f, shade(x, z)), .01f, open(x, z)) });
        }
    }
}
