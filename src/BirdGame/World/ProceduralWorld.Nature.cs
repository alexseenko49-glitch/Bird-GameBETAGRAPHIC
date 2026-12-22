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
            "grass_green_short_a", "grass_green_tall_a", "grass_golden_tall_a", "litter_a", "leaf_drift_a", "moss_a", "cones_a", "seedling_b", "roots_a",
            "fern_a", "fern_b", "herb_a", "nettle_a", "dock_a", "celandine_a", "stone_a", "branch_a", "spruce_young_a", "bush_a", "turf_green_a", "turf_dry_a", "bramble_a", "sapling_a", "thin_dead_a"
        };

        /// <summary>1 at a tree trunk, 0 `reach` metres away: leaves, moss, snow and ferns gather at the roots.</summary>
        protected float Foot(float x, float z, float reach) { float r; float d = TrunkDist(x, z, out r); return d < -0.1f ? 0f : S(reach + r, 0f, d); }

        /// <summary>Animal paths: narrow winding lines, 1 on the path (half width in metres), broken into stretches. Bare soil in the splat, no cover.</summary>
        protected float TrailAt(float x, float z, float halfWidth)
        {
            float gate = S(-.15f, .1f, _nA.Sample(x / 210f + 31f, z / 210f - 8f));
            if (gate <= 0f) return 0f;
            float u = x / 85f + 77f, v = z / 85f - 41f, n = _nC.Sample(u, v);
            if (n > .12f || n < -.12f) return 0f;
            float gx = (_nC.Sample(u + .02f, v) - n) / 1.7f, gz = (_nC.Sample(u, v + .02f) - n) / 1.7f; // per metre
            float d = Math.Abs(n) / Math.Max(.002f, (float)Math.Sqrt(gx * gx + gz * gz));
            return gate * S(halfWidth * 1.5f, halfWidth * .6f, d);
        }

        /// <summary>Temperate forest and meadow floor. weights: X = forest share, Y = meadow share (0..1); shade = canopy 0..1;
        /// open = 0 where nothing grows (water, snow, rock faces); ferns / mossy scale those two (1 = Forest Valley).</summary>
        protected void TemperateCover(NatureKit kit, List<CoverLayer> cover, Func<float, float, Vector2> weights, Func<float, float, float> shade, Func<float, float, float> openGround, float ferns, float mossy)
        {
            Func<float, float, float> open = (x, z) => { float o = openGround(x, z); return o <= 0f ? 0f : o * (1f - TrailAt(x, z, 1.0f)); };
            Func<float, float, float, float> patch = (x, z, size) => _nB.Sample(x / size + size, z / size - size);
            Func<float, float, float, float, float, float> mix = (x, z, forest, plains, o) => { var w = weights(x, z); return o * (w.X * forest + w.Y * plains); };
            string[] gs = { "grass_green_short_a" }, gt = { "grass_green_tall_a" }, dt = { "grass_golden_tall_a" };
            string[] litter = { "litter_a" }, fernSet = { "fern_a", "fern_b" }, herbs = { "herb_a", "nettle_a", "dock_a" }, flowers = { "celandine_a" }, stones = { "stone_a" }, sticks = { "branch_a" };
            string[] drifts = { "leaf_drift_a" }, moss = { "moss_a" };
            // grass geometry: a continuous sward in the glades, thin tufts in the shade; the meadow ground texture carries on behind it
            Func<float, float, float> gap = (x, z) => { float r; return S(2.5f, 5f, TrunkDist(x, z, out r)); };
            Func<float, float, float> sward = (x, z) => mix(x, z, C01(1.1f - .75f * S(.35f, .85f, shade(x, z)) + .7f * patch(x, z, 6f) + .55f * gap(x, z)), .97f, open(x, z));
            cover.Add(new CoverLayer { Prefabs = kit.Set("turf_green_a"), Spacing = .66f, Distance = 24f, ScaleMin = .8f, ScaleMax = 1.35f, KeepClear = false, ClearScale = .8f, Lush = true, Density = sward });
            cover.Add(new CoverLayer { Prefabs = kit.Set("turf_dry_a"), HighOnly = true, Spacing = 1.3f, Distance = 24f, ScaleMin = .8f, ScaleMax = 1.2f, KeepClear = false, ClearScale = .5f, Lush = true, Density = (x, z) => mix(x, z, .10f, C01(.3f + .9f * patch(x, z, 12f)), open(x, z)) });
            // brown leaves, few and gathered
            cover.Add(new CoverLayer { Prefabs = kit.Set(litter), Spacing = 1.15f, Distance = 16f, ScaleMin = .9f, ScaleMax = 1.2f, KeepClear = false, Density = (x, z) => mix(x, z, S(.35f, .8f, shade(x, z) + .7f * patch(x, z, 4.5f)) * .6f, 0f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(drifts), Spacing = 1.25f, Distance = 26f, ScaleMin = .7f, ScaleMax = 1.4f, KeepClear = false, Density = (x, z) => mix(x, z, C01(.85f * Foot(x, z, 1.3f) + .3f * S(.4f, .65f, patch(x, z, 5.5f)) * shade(x, z)), .3f * Foot(x, z, 1.1f), open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(moss), Spacing = 1.15f, Distance = 26f, ScaleMin = .7f, ScaleMax = 1.5f, KeepClear = false, Density = (x, z) => mix(x, z, C01(.75f * Foot(x, z, 1.1f) + .75f * mossy * S(.05f, .45f, patch(x, z, 7f)) * shade(x, z)), .05f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set("cones_a"), Spacing = 1.8f, Distance = 14f, KeepClear = false, Density = (x, z) => mix(x, z, .35f * Foot(x, z, 3.5f), 0f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set("seedling_b"), HighOnly = true, Spacing = 1.9f, Distance = 30f, Align = .3f, ScaleMin = .7f, ScaleMax = 1.4f, Density = (x, z) => mix(x, z, .10f + .5f * S(.1f, .5f, patch(x, z, 9f)), .03f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set("roots_a"), HighOnly = true, Spacing = 1.5f, Distance = 40f, KeepClear = false, Thin = false, ScaleMin = .5f, ScaleMax = .85f, Sink = .06f, Density = (x, z) => { float r; float d = TrunkDist(x, z, out r); return r > .28f && d > 0f && d < .55f ? open(x, z) * .55f : 0f; } });
            cover.Add(new CoverLayer { Prefabs = kit.Set(gs), Spacing = .92f, Distance = 48f, ScaleMin = .8f, ScaleMax = 1.35f, Density = (x, z) => mix(x, z, C01(.9f - .75f * S(.3f, .8f, shade(x, z)) + .9f * patch(x, z, 5f)), C01(.8f - .4f * patch(x, z, 9f)), open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(gt), Spacing = 1.2f, Distance = 60f, ScaleMin = .8f, ScaleMax = 1.3f, Density = (x, z) => mix(x, z, C01(.6f - 1.0f * shade(x, z) + 1.1f * patch(x, z, 8f)), C01(.5f + .6f * patch(x, z, 14f)), open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(dt), Spacing = 1.15f, Distance = 65f, ScaleMin = .8f, ScaleMax = 1.35f, Density = (x, z) => mix(x, z, .02f, C01(.35f + 1.1f * _nG.Fbm(x / 50f, z / 50f, 2)), open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(fernSet), Spacing = 1.5f, Distance = 48f, ScaleMin = .7f, ScaleMax = 1.35f, Align = .4f, Density = (x, z) => mix(x, z, C01(S(-.02f, .35f, patch(x, z, 13f)) * .85f * ferns + .3f * Foot(x, z, 1.6f)) * S(.15f, .45f, shade(x, z)), 0f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(herbs), Spacing = 1.9f, Distance = 30f, Align = .4f, ScaleMin = .75f, ScaleMax = 1.3f, Density = (x, z) => mix(x, z, .12f + .6f * S(-.05f, .4f, patch(x, z, 6f)), .02f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(flowers), HighOnly = true, Spacing = 1.7f, Distance = 28f, Align = .6f, Density = (x, z) => mix(x, z, .45f * S(.2f, .5f, patch(x, z, 11f)) * (1f - shade(x, z)), .16f * S(.15f, .5f, patch(x, z, 17f)), open(x, z)) });
            // undergrowth: thick along the edge between canopy and glade and in belts between the trunks, open aisles in between
            Func<float, float, float> belt = (x, z) => { float c = shade(x, z); return C01(.95f * S(.22f, .42f, c) * S(.78f, .52f, c) + .9f * S(.0f, .32f, patch(x, z, 15f)) * S(.2f, .5f, c)); };
            cover.Add(new CoverLayer { Prefabs = kit.Set("bramble_a"), ClearRadius = 4f, Spacing = 2.0f, Distance = 75f, Align = .5f, ScaleMin = .6f, ScaleMax = 1.35f, Density = (x, z) => mix(x, z, .62f * belt(x, z), .02f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set("bush_a"), ClearRadius = 6.5f, Spacing = 3.3f, Distance = 190f, Thin = false, Align = 0f, ScaleMin = .5f, ScaleMax = 1.65f, Density = (x, z) => mix(x, z, .04f + .48f * belt(x, z), .015f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set("spruce_young_a"), ClearRadius = 6.5f, Spacing = 5.0f, Distance = 210f, Thin = false, Align = 0f, ScaleMin = .18f, ScaleMax = .8f, Density = (x, z) => mix(x, z, .08f + .6f * S(-.05f, .4f, patch(x, z, 31f)), .01f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set("sapling_a"), ClearRadius = 7f, Spacing = 3.8f, Distance = 170f, Thin = false, Align = 0f, ScaleMin = .55f, ScaleMax = 1.5f, Density = (x, z) => mix(x, z, .10f + .55f * belt(x, z), .01f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set("thin_dead_a"), HighOnly = true, Spacing = 7f, Distance = 90f, Thin = false, Align = 0f, ScaleMin = .5f, ScaleMax = 1.5f, Density = (x, z) => mix(x, z, .28f * S(.4f, .8f, shade(x, z)), 0f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(stones), Spacing = 2.4f, Distance = 38f, KeepClear = false, Thin = false, ScaleMin = .35f, ScaleMax = 1.3f, Density = (x, z) => { int li; float q = LakeQ(x, z, out li); return q < .95f ? 0f : q < 1.25f ? .55f : mix(x, z, .16f, .10f, open(x, z)); } });
            cover.Add(new CoverLayer { Prefabs = kit.Set(sticks), Spacing = 2.3f, Distance = 36f, KeepClear = false, ScaleMin = .6f, ScaleMax = 1.7f, Density = (x, z) => mix(x, z, .55f * S(.25f, .6f, shade(x, z)), .01f, open(x, z)) });
        }
    }
}
