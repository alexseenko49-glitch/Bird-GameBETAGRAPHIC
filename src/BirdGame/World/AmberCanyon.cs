using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.Content.Environment;

namespace BirdGame.World
{
    /// <summary>
    /// AMBER CANYON: a sandstone plateau cut by one winding canyon and two side canyons, walls in ledges and cliffs with pale bands, a wide basin with
    /// buttes, a dry river bed with three pools and three natural arches that cross the flight routes.
    /// </summary>
    public sealed class AmberCanyon : SceneryWorld
    {
        public const string Id = "amber_canyon"; public const float HalfX = 620f, HalfZ = 460f;
        const float Floor = 10f, Rim = 78f;
        // free-standing buttes: x, z, radius, height
        static readonly Vector4[] Buttes = { new Vector4(-470, 175, 34, 74), new Vector4(-215, 235, 22, 62), new Vector4(-505, -60, 20, 50), new Vector4(-120, 60, 15, 44), new Vector4(330, -40, 17, 52) };

        public AmberCanyon(int seed = 5150) : base(Id, seed, HalfX, HalfZ, 200f)
        {
            PondScatter = new Vector3(0.035f, 0.040f, 0.022f); PondAbsorb = 2.2f; Home = new Vector2(-335, 90); MainRegion = Region.Canyon; Generate();
            AddArch(62, CenterZ(62) - 52, 84, CenterZ(84) + 50, 46, 13, 7, "rock/red_sandstone", seed);
            AddArch(-250, 172, -300, 236, 24, 9, -4, "rock/red_sandstone", seed + 1, 2.4f);
            AddArch(402, CenterZ(402) - 44, 380, CenterZ(380) + 42, 34, 10, -6, "rock/red_sandstone", seed + 2, 2.8f);
        }

        static float Sin(float a) { return (float)Math.Sin(a); }
        static float CenterZ(float x) { return 20f + 78f * Sin(x / 128f + 0.6f) + 26f * Sin(x / 47f + 2f); }
        static float SideX(float z) { return 205f + 46f * Sin(z / 74f + 1f) + 14f * Sin(z / 27f); }
        static float SideX2(float z) { return 30f + 52f * Sin(z / 88f + 4f) + 12f * Sin(z / 31f + 1f); }

        static readonly float[] Wall = { 0f, 0f, 0.12f, 0.05f, 0.27f, 0.17f, 0.35f, 0.56f, 0.38f, 0.58f, 0.55f, 0.62f, 0.60f, 0.77f, 0.63f, 0.78f, 0.80f, 0.82f, 0.85f, 0.97f, 1f, 1f };

        /// <summary>Metres from the canyon floor edge (negative = on the floor), warped so that walls have buttresses and alcoves.</summary>
        float WallDist(float x, float z)
        {
            float wx = x + 13f * _nWarp.Fbm(x / 58f, z / 58f, 3), wz = z + 13f * _nWarp.Fbm(x / 58f + 31f, z / 58f - 9f, 3);
            float sl = (CenterZ(wx + 2f) - CenterZ(wx - 2f)) / 4f, d = Math.Abs(wz - CenterZ(wx)) / (float)Math.Sqrt(1 + sl * sl) - (30f + 9f * Sin(wx / 71f) + 8f * _nA.Sample(wx / 90f, 3f));
            float s1 = (SideX(wz + 2f) - SideX(wz - 2f)) / 4f, d1 = Math.Abs(wx - SideX(wz)) / (float)Math.Sqrt(1 + s1 * s1) - Shapes.Lerp(19f, 9f, S(60f, 440f, wz)); if (wz < 20f) d1 += (20f - wz) * 0.9f; if (wz > 380f) d1 += (wz - 380f) * 0.35f;
            float s2 = (SideX2(wz + 2f) - SideX2(wz - 2f)) / 4f, d2 = Math.Abs(wx - SideX2(wz)) / (float)Math.Sqrt(1 + s2 * s2) - Shapes.Lerp(16f, 8f, S(-60f, -420f, wz)); if (wz > 0f) d2 += wz * 0.9f; if (wz < -360f) d2 += (-360f - wz) * 0.35f;
            // the basin where the river once spread out
            float bx = (wx - Home.X) / 1.45f, bz = wz - Home.Y - 5f, d3 = (float)Math.Sqrt(bx * bx + bz * bz) - 158f;
            d = Smin(d, d3, 26f); d = Smin(Smin(d, d1, 14f), d2, 14f);
            // alcoves and buttresses
            return d + 9f * (_nC.Ridged(x / 47f, z / 47f, 2) - 0.45f) * S(-20f, 6f, d);
        }
        static float Smin(float a, float b, float k) { float h = Shapes.C01(0.5f + 0.5f * (b - a) / k); return Shapes.Lerp(b, a, h) - k * h * (1 - h); }

        protected override float BaseHeight(float x, float z)
        {
            float d = WallDist(x, z), rough = _nB.Fbm(x / 23f, z / 23f, 3);
            float floor = Floor + 2.2f * _nA.Fbm(x / 70f, z / 70f, 3) + 0.7f * rough + 4f * S(-26f, 0f, d);
            // rim: slick rock with shallow gullies, second storey of mesas further back
            float rim = Rim + 7f * _nA.Fbm(x / 150f + 5f, z / 150f, 3) + 2f * rough - 5f * S(0.25f, 0.7f, _nC.Ridged(x / 95f, z / 95f, 2));
            float mesa = _nC.Fbm(x / 210f + 3f, z / 210f + 8f, 3) + 0.5f * S(420f, 760f, Math.Max(Math.Abs(x) - 120f, Math.Abs(z))) - 0.24f;
            rim += 44f * Shapes.Terrace(Shapes.C01(mesa / 0.16f + 0.03f * rough) * S(62f, 105f, d), 3, 0.45f, 0.22f);
            float width = 62f + 14f * _nA.Sample(x / 120f, z / 120f - 4f), t = (d + 2.2f * rough) / width;
            // talus, the great wall, a ledge, two smaller walls; the ledges wander up and down along the canyon
            t += 0.05f * _nA.Sample(x / 75f + 20f, z / 75f) * S(0.2f, 0.5f, t) * S(1f, 0.85f, t);
            float h = floor + (rim - floor) * Shapes.Profile(t, Wall);
            for (int i = 0; i < Buttes.Length; i++)
            {
                var b = Buttes[i]; float q = Shapes.Dist(x, z, b.X, b.Y) + 5f * _nWarp.Fbm(x / 24f, z / 24f, 3) + 1.5f * rough; if (q > b.Z + 46f) continue;
                float talus = 0.30f * S(b.Z + 46f, b.Z, q), wall = Shapes.Terrace((b.Z + 4f - q) / 11f, 2, 0.2f, 0.1f); h = Math.Max(h, floor + b.W * Math.Max(talus * talus * 3.2f, 0.28f * S(b.Z + 4f, b.Z - 1f, q) + 0.72f * wall) + 1.2f * rough);
            }
            // far mesas on the horizon
            float far = S(700f, 1000f, Math.Max(Math.Abs(x), Math.Abs(z) + 120f)); if (far > 0) h = Shapes.Lerp(h, 34f + 100f * Shapes.Terrace(Shapes.C01((_nC.Fbm(x / 480f, z / 480f, 3) - 0.02f) / 0.14f), 2, 0.4f, 0.3f), far);
            return h;
        }

        /// <summary>Distance to the centre of the dry river bed.</summary>
        float RiverD(float x, float z) { float c = CenterZ(x) + 13f * Sin(x / 33f) * S(-120f, 40f, x) - 24f * S(-150f, -300f, x) * S(-560f, -420f, x); return Math.Abs(z - c); }

        protected override float ExtraCarve(float x, float z, float h)
        {
            if (h > Floor + 13f) return h;
            h = Pad(h, Floor + 0.6f, x, z, Home, 84f, 40f, 0.25f);
            float d = RiverD(x, z), w = 7f + 2.5f * _nA.Sample(x / 40f, 2f); if (d < w + 5f) h -= 1.7f * S(w + 5f, w - 2f, d) * (1f - 0.35f * S(3f, 0f, d));
            return h;
        }

        protected override void PlaceLakes(Rng rng)
        {
            foreach (var x in new[] { -30f, 225f, 520f }) AddLake(x, CenterZ(x) + 13f * Sin(x / 33f), x > 200 && x < 300 ? 13f : 10f, 1.4f, false, rng).W -= 1.2f;
        }

        public override Region GetRegion(float x, float z) { return Region.Canyon; }
        protected override string[] Layers { get { return new[] { "red_sand", "savanna_soil", "rock:red_sandstone", "gravel", "sand_beach", "rock:red_sandstone" }; } }
        protected override void TuneTerrain(Material m) { m.LayerUVScale[2] = 0.16f; m.LayerUVScale[5] = 0.07f; m.LayerUVScale[0] = 0.31f; }
        protected override Vector4 Splat(float x, float z, float h, Vector3 n) { return new Vector4(1, 0, 0, 0); }

        protected override Vector2 SplatExtra(float x, float z, float h, Vector3 n, ref Vector4 w)
        {
            float patch = _nB.Fbm(x / 21f, z / 21f, 2), steep = S(0.90f, 0.72f, n.Y + 0.05f * patch), d = RiverD(x, z), bed = S(9f, 5f, d) * S(Floor + 9f, Floor + 4f, h), li;
            // pale beds of different strength run through every wall at the same heights
            float y = h + 1.6f * _nA.Sample(x / 60f, z / 60f), pale = Math.Max(S(2.4f, 1.0f, Math.Abs(y - 38f)), Math.Max(S(1.8f, 0.8f, Math.Abs(y - 61f)), 0.7f * S(0.45f, 0.85f, _nA.Sample(y * 0.21f, 40f) * 1.7f))) * S(0.96f, 0.80f, n.Y);
            float slick = Math.Max(steep, S(0.05f, 0.4f, _nA.Fbm(x / 34f + 7f, z / 34f, 3)) * S(Floor + 24f, Floor + 40f, h) * 0.8f);
            int idx; li = LakeQ(x, z, out idx); float mud = S(1.9f, 1.1f, li);
            float gravel = 0.7f * bed * S(-0.1f, 0.4f, patch), crack = Math.Max(bed * S(0.2f, -0.3f, patch), mud), soil = S(-0.05f, 0.45f, _nG.Fbm(x / 48f, z / 48f, 3)) * 0.8f;
            float rest = 1f; float r = slick; rest -= r; float c = Math.Min(rest, crack); rest -= c; float g = rest * gravel; rest -= g; w = new Vector4(rest * (1 - soil), rest * soil + c, 0, g); float pl = r * pale * 0.5f; r -= pl;
            float big = r * S(-0.30f, 0.30f, _nA.Fbm(x / 24f + 3f, z / 24f + y * 0.03f, 2)); w.Z = r - big; return new Vector2(pl, big);
        }

        protected override void Populate()
        {
            Func<float, float, float> floor = (x, z) => S(Floor + 16f, Floor + 6f, GetHeight(x, z)) * S(7f, 10f, RiverD(x, z));
            // broken ledges and pillars out of the walls, blocks and scree at their feet
            Scatter(PT.SnowRock, 17f, 21, 8f, 0.5f, 1.5f, 1.6f, 0.04f, (x, z) => 0.85f * CliffFoot(x, z) * S(-0.25f, 0.2f, _nG.Fbm(x / 60f, z / 60f, 2)) * S(98f, 115f, Shapes.Dist(x, z, Home.X, Home.Y)), 120f);
            Scatter(PT.Boulder, 17f, 2, 4f, 0.45f, 1.9f, 0.25f, 0.5f, (x, z) => 0.08f + 0.55f * S(0.96f, 0.85f, GetNormal(x, z).Y) - S(100f, 70f, Shapes.Dist(x, z, Home.X, Home.Y)));
            Scatter(PT.Rock, 8.5f, 3, 1.2f, 0.35f, 1.5f, 0.15f, 0.5f, (x, z) => 0.10f + 0.45f * S(0.97f, 0.88f, GetNormal(x, z).Y));
            Scatter(PT.Birch, 17f, 4, 3f, 0.75f, 1.3f, 0.05f, 0.9f, (x, z) => 0.42f * floor(x, z) * S(60f, 95f, Shapes.Dist(x, z, Home.X, Home.Y)) + 0.05f);   // cacti
            Scatter(PT.Dead, 44f, 5, 3f, 0.6f, 1.0f, 0.1f, 0.88f, (x, z) => 0.20f * S(24f, 9f, RiverD(x, z)) * floor(x, z) + 0.05f);
            Scatter(PT.Bush, 7.5f, 6, 0f, 0.6f, 1.25f, 0.05f, 0.82f, (x, z) => C01(0.26f + 0.6f * _nTree.Fbm(x / 40f, z / 40f, 2)) * (0.35f + 0.65f * floor(x, z)));
            Scatter(PT.Berry, 24f, 7, 1f, 0.8f, 1.1f, 0.05f, 0.88f, (x, z) => 0.22f * floor(x, z));
        }

        protected override void SetupKit(NatureKit kit, List<CoverLayer> cover)
        {
            KitSets[(int)PT.Boulder] = Any(kit, new[] { "sandstone_boulder_a", "sandstone_boulder_b" }); KitSets[(int)PT.Rock] = Any(kit, new[] { "desert_rock_a" }); KitSets[(int)PT.SnowRock] = Any(kit, new[] { "sandstone_cliff_a", "sandstone_pillar_a" });
            KitSets[(int)PT.Birch] = Any(kit, new[] { "saguaro_a", "saguaro_c" }); KitSets[(int)PT.Dead] = Any(kit, new[] { "dead_a" });
            KitSets[(int)PT.Bush] = Any(kit, new[] { "dry_shrub_a", "dry_shrub_b", "barrel_a" }); KitSets[(int)PT.Berry] = Any(kit, new[] { "prickly_pear_a", "prickly_pear_b" });
            Func<float, float, float> open = (x, z) => Wet(x, z, 0.5f) ? 0f : S(0.80f, 0.92f, GetNormal(x, z).Y); Func<float, float, float, float> patch = (x, z, s) => _nB.Sample(x / s + s, z / s);
            // dry tufts follow the banks of the river bed
            Turf(kit, cover, true, new Vector4(1.05f, 0.98f, 0.82f, 1), 1f, .80f, (x, z) => { float d = RiverD(x, z); return open(x, z) * S(30f, 12f, d) * S(5f, 9f, d) * C01(.55f + 1.1f * patch(x, z, 6f)); });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_golden_short_a" }), Spacing = 1.5f, Distance = 45f, Density = (x, z) => open(x, z) * C01(0.18f + 0.8f * patch(x, z, 11f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_golden_tall_a" }), Spacing = 2.6f, Distance = 60f, ScaleMin = .6f, ScaleMax = 1.0f, Density = (x, z) => open(x, z) * C01(0.10f + 0.7f * patch(x, z, 17f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "dry_shrub_a", "dry_shrub_b" }), Spacing = 3.2f, Distance = 60f, ScaleMin = .25f, ScaleMax = .6f, Density = (x, z) => open(x, z) * C01(0.25f + 0.8f * patch(x, z, 23f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "desert_rock_a" }), Spacing = 2.6f, Distance = 45f, KeepClear = false, Thin = false, ScaleMin = .08f, ScaleMax = .3f, Density = (x, z) => 0.10f + 0.6f * S(0.97f, 0.88f, GetNormal(x, z).Y) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "stone_a" }), Spacing = 1.9f, Distance = 40f, KeepClear = false, Thin = false, ScaleMin = .3f, ScaleMax = 1.3f, Density = (x, z) => 0.30f + 0.5f * S(9f, 5f, RiverD(x, z)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "branch_a" }), Spacing = 6f, Distance = 30f, KeepClear = false, Density = (x, z) => open(x, z) * 0.12f });
        }

        public override float FlightCeiling { get { return 240f; } }
        public override void SetupAir(Lighting l) { l.HazeTint = new Vector3(1.05f, 0.95f, 0.82f); l.FogDensity *= 0.45f; l.FogHeightDensity *= 0.6f; l.CloudCoverage = 0.22f; }
    }
}
