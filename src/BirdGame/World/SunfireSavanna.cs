using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.Content.Environment;

namespace BirdGame.World
{
    /// <summary>
    /// SUNFIRE SAVANNA: a wide golden plain with single acacias, granite kopjes, four muddy water holes, a sandy river bed and a long escarpment in the north;
    /// one great rock with a wind-worn gate in the middle.
    /// </summary>
    public sealed class SunfireSavanna : SceneryWorld
    {
        public const string Id = "sunfire_savanna"; public const float HalfX = 680f, HalfZ = 480f;
        // kopjes: x, z, radius, height
        static readonly Vector4[] Kopjes = { new Vector4(35, 70, 58, 47), new Vector4(-300, -210, 34, 21), new Vector4(-150, 255, 27, 17), new Vector4(330, -150, 40, 28), new Vector4(480, 160, 30, 19), new Vector4(-520, 40, 26, 16), new Vector4(170, -330, 24, 14), new Vector4(-60, -120, 17, 9), new Vector4(255, 215, 20, 12) };
        public SunfireSavanna(int seed = 4747) : base(Id, seed, HalfX, HalfZ, 200f)
        {
            PondScatter = new Vector3(0.055f, 0.045f, 0.025f); PondAbsorb = 3f; Home = new Vector2(-300, 95); MainRegion = Region.Savanna; Generate();
            AddArch(64, 28, 104, 58, 27f, 12f, 6f, "rock/granite_cliff", seed, 5f); AddArch(338, -196, 372, -176, 15f, 7f, -3f, "rock/granite_cliff", seed + 2, 4f);
        }
        static float Sin(float a) { return (float)Math.Sin(a); }
        static float RiverZ(float x) { return -62f + 66f * Sin(x / 140f + 2.1f) + 22f * Sin(x / 49f); }
        static float RiverD(float x, float z) { float s = (RiverZ(x + 3) - RiverZ(x - 3)) / 6f; return Math.Abs(z - RiverZ(x)) / (float)Math.Sqrt(1 + s * s); }

        protected override float BaseHeight(float x, float z)
        {
            float rough = _nB.Fbm(x / 25f, z / 25f, 3), h = 22f + 6f * _nA.Fbm(x / 260f, z / 260f, 3) + 1.6f * _nA.Sample(x / 75f, z / 75f) + 0.35f * rough;
            for (int i = 0; i < Kopjes.Length; i++)
            {
                var k = Kopjes[i]; float q = Shapes.Dist(x, z, k.X, k.Y); if (q > k.Z * 1.9f) continue; q += 0.28f * k.Z * _nWarp.Fbm(x / (k.Z * 0.75f), z / (k.Z * 0.75f), 3);
                // whale-back dome that splits into blocks along joints
                float b1, b2, dome = (float)Math.Sqrt(Math.Max(0f, 1f - (q / k.Z) * (q / k.Z))), c1 = Shapes.Crag(k.Z * 0.86f - q, x, z, k.Z * 0.55f, Seed + i, out b1), c2 = Shapes.Crag(k.Z * 0.5f - q, x, z, k.Z * 0.42f, Seed + i * 7, out b2);
                h += k.W * (0.72f * dome * (0.85f + 0.3f * b1) + 0.24f * c1 * (0.5f + 1.0f * b1) + 0.05f * c2 * (0.3f + 1.4f * b2)) + 2.2f * S(k.Z * 1.8f, k.Z, q);
            }
            float es = z - 368f - 34f * Sin(x / 137f) - 16f * _nWarp.Fbm(x / 66f, 1f, 3);
            if (es > -70f) h += 13f * S(-70f, 0f, es) + (38f + 12f * _nC.Sample(x / 90f, 4f)) * (0.55f * Shapes.Crag(es, x, z, 15f, Seed + 50) + 0.45f * Shapes.Crag(es - 17f, x, z, 11f, Seed + 60)) + 0.03f * Math.Max(0, es);
            float far = S(720f, 1300f, Math.Max(Math.Abs(x), -z * 1.2f)); if (far > 0) h += far * 70f * S(0.05f, 0.4f, _nC.Fbm(x / 420f, z / 420f, 3));
            return h;
        }
        protected override float ExtraCarve(float x, float z, float h)
        {
            h = Pad(h, _padY, x, z, Home, 90f, 60f, 0.35f);
            float d = RiverD(x, z), w = 9f + 3.5f * Sin(x / 37f); if (d < w + 9f) h -= 2.6f * S(w + 9f, w - 1f, d) * (1f - 0.15f * S(4f, 0f, d));
            return h;
        }
        float _padY;
        protected override void PlaceLakes(Rng rng)
        {
            _padY = BaseHeight(Home.X, Home.Y); AddLake(-130, 95, 25f, 1.6f, false, rng); AddLake(215, 40, 19f, 1.4f, false, rng); AddLake(-450, -120, 21f, 1.4f, false, rng); AddLake(440, -30, 17f, 1.3f, false, rng);
            foreach (var x in new[] { -240f, 90f, 520f }) AddLake(x, RiverZ(x), 8f, 1.0f, false, rng).W -= 2.0f; // last pools in the river bed
        }

        float WaterNear(float x, float z) { int li; float q = LakeQ(x, z, out li); return li < 0 ? 0 : S(2.1f, 1.15f, q); }
        float Rocky(float x, float z) { float b = 0; for (int i = 0; i < Kopjes.Length; i++) b = Math.Max(b, S(Kopjes[i].Z * 1.75f, Kopjes[i].Z * 0.95f, Shapes.Dist(x, z, Kopjes[i].X, Kopjes[i].Y))); return b; }
        public override Region GetRegion(float x, float z) { return Region.Savanna; }
        protected override string[] Layers { get { return new[] { "kit:golden_grass", "savanna_soil", "rock:granite_cliff", "cracked_earth", "sand_beach", "rock:granite_cliff" }; } }
        protected override void TuneTerrain(Material m) { m.LayerUVScale[5] = 0.075f; m.LayerUVScale[0] = 0.28f; }
        protected override Vector4 Splat(float x, float z, float h, Vector3 n) { return new Vector4(1, 0, 0, 0); }
        protected override Vector2 SplatExtra(float x, float z, float h, Vector3 n, ref Vector4 w)
        {
            float patch = _nB.Fbm(x / 15f, z / 15f, 2), rock = Math.Max(S(0.84f, 0.68f, n.Y + 0.05f * patch), S(0.75f, 1f, Rocky(x, z) + 0.12f * patch)), bed = S(12f, 7f, RiverD(x, z) + 2f * patch), soil = 0.30f * C01(0.05f + 0.9f * _nG.Fbm(x / 58f, z / 58f, 3) + 0.4f * patch);
            float big = rock * S(-0.35f, 0.35f, _nA.Fbm(x / 29f, z / 29f, 2)), rest = 1 - rock, m = rest * WaterNear(x, z); rest -= m; float b = rest * bed; rest -= b; float red = rest * 0.14f * S(0.05f, 0.5f, _nC.Fbm(x / 90f, z / 90f, 2)); rest -= red;
            w = new Vector4(rest * (1 - soil), rest * soil, rock - big, m); return new Vector2(b + red, big);
        }

        protected override void Populate()
        {
            Func<float, float, float> pad = (x, z) => S(84f, 112f, Shapes.Dist(x, z, Home.X, Home.Y)), plain = (x, z) => S(14f, 22f, RiverD(x, z)) * (1 - Rocky(x, z));
            Scatter(PT.Oak, 17f, 1, 6f, 0.75f, 1.6f, 0.12f, 0.88f, (x, z) => (0.18f + 0.42f * S(0.12f, 0.45f, _nTree.Fbm(x / 110f, z / 110f, 3)) + 0.4f * S(46f, 16f, RiverD(x, z))) * plain(x, z) * pad(x, z), 14f);   // acacias
            Scatter(PT.SnowRock, 15f, 21, 7f, 0.5f, 1.4f, 1.5f, 0.04f, (x, z) => 0.85f * CliffFoot(x, z) * S(330f, 350f, z), 120f);
            Scatter(PT.Boulder, 11f, 2, 4.5f, 0.35f, 1.15f, 0.3f, 0.4f, (x, z) => 0.42f * S(0.25f, 0.8f, Rocky(x, z)) * S(30f, 40f, Shapes.Dist(x, z, 85f, 43f)) + 0.10f * S(0.9f, 0.7f, GetNormal(x, z).Y));
            Scatter(PT.Rock, 13f, 3, 1.4f, 0.4f, 1.3f, 0.15f, 0.6f, (x, z) => 0.04f + 0.35f * Rocky(x, z)); Scatter(PT.Dead, 60f, 4, 3f, 0.6f, 1f, 0.1f, 0.88f, (x, z) => 0.3f * plain(x, z));
            Scatter(PT.Bush, 8f, 5, 0f, 0.6f, 1.5f, 0.05f, 0.82f, (x, z) => C01(0.06f + 0.45f * _nTree.Fbm(x / 47f + 8f, z / 47f, 2) + 0.18f * Rocky(x, z)) * pad(x, z)); Scatter(PT.Berry, 23f, 6, 1f, 0.8f, 1.1f, 0.05f, 0.86f, (x, z) => 0.2f);
            foreach (var l in _lakes)
            {
                int n = (int)(l.R * 2.2f);
                for (int k = 0; k < n; k++)
                {
                    uint h = Hash(k, (int)l.Cx, 555 + Seed); float a = (k + U(h, 0) * 0.8f) / n * 6.2831853f, rr = l.RadiusAt(a) * (0.93f + 0.18f * U(h, 1));
                    if (_nG.Sample(a * 2.3f, l.R) > 0.05f) Add(PT.Reeds, l.Cx + (float)Math.Cos(a) * rr, l.Cz + (float)Math.Sin(a) * rr, h, 0.6f, 1.0f, 0.05f);
                }
            }
        }

        protected override float SlopeDensity(float x, float z, float h) { return 0.05f + 0.16f * S(0.05f, 0.4f, _nTree.Fbm(x / 110f, z / 110f, 3)); }
        protected override void SetupKit(NatureKit kit, List<CoverLayer> cover)
        {
            KitSets[(int)PT.Oak] = Any(kit, new[] { "acacia_a", "acacia_b" }); KitSets[(int)PT.SnowRock] = Any(kit, new[] { "granite_cliff_a", "granite_cliff_b" }); KitSets[(int)PT.Boulder] = Any(kit, new[] { "kopje_a", "kopje_b" }); KitSets[(int)PT.Rock] = Any(kit, new[] { "granite_boulder_a", "granite_boulder_b" }); KitSets[(int)PT.Dead] = Any(kit, new[] { "dead_a" });
            KitSets[(int)PT.Bush] = Any(kit, new[] { "dry_shrub_a", "dry_shrub_b", "bush_c" }); KitSets[(int)PT.Berry] = Any(kit, new[] { "berry_a" }); KitSets[(int)PT.Reeds] = Any(kit, new[] { "reeds_a" });
            Func<float, float, float, float> patch = (x, z, s) => _nB.Sample(x / s + s, z / s);
            Func<float, float, float> g = (x, z) => GetNormal(x, z).Y < 0.82f || Wet(x, z, 0.5f) ? 0f : (1 - S(0.72f, 0.95f, Rocky(x, z))) * S(8f, 14f, RiverD(x, z)) * (1 - 0.8f * WaterNear(x, z));
            SlopeTrees = new[] { "acacia_a", "acacia_b" }; TreeLine = 190f;
            Turf(kit, cover, true, new Vector4(1.10f, 1.0f, 0.80f, 1), 1.2f, .62f, (x, z) => g(x, z) * C01(.95f + .4f * patch(x, z, 8f)));
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_golden_tall_a" }), Spacing = 1.05f, Distance = 80f, ScaleMin = .9f, ScaleMax = 1.7f, Density = (x, z) => g(x, z) * C01(.80f + .8f * patch(x, z, 17f) + .4f * patch(x, z, 6f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_golden_tall_a" }), Spacing = 2.7f, Distance = 190f, ScaleMin = 1.7f, ScaleMax = 2.8f, Density = (x, z) => g(x, z) * C01(.45f + 1.0f * patch(x, z, 29f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_golden_short_a" }), Spacing = 0.95f, Distance = 50f, Density = (x, z) => g(x, z) * C01(.8f + .3f * patch(x, z, 9f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_green_short_a" }), Spacing = 1.2f, Distance = 40f, Density = (x, z) => Wet(x, z, 0.3f) ? 0 : .7f * WaterNear(x, z) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "stone_a" }), Spacing = 2.4f, Distance = 34f, KeepClear = false, Thin = false, ScaleMin = .2f, ScaleMax = 1f, Density = (x, z) => .08f + .3f * S(13f, 8f, RiverD(x, z)) + .3f * Rocky(x, z) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "branch_a" }), Spacing = 5f, Distance = 30f, KeepClear = false, Density = (x, z) => .2f * g(x, z) });
        }
        public override void SetupAir(Lighting l) { l.HazeTint = new Vector3(1.06f, 0.95f, 0.80f); l.FogDensity *= 0.65f; l.CloudCoverage = 0.3f; }
        protected override Vector3 MinimapTint(float x, float z, Vector3 c) { return Rocky(x, z) > 0.85f ? new Vector3(0.58f, 0.52f, 0.46f) : RiverD(x, z) < 9f ? new Vector3(0.88f, 0.74f, 0.54f) : c; }
    }
}
