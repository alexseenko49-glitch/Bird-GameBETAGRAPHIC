using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.Content.Environment;

namespace BirdGame.World
{
    /// <summary>
    /// THOUSAND GULL COAST: the sea fills the south; from the west 45-65 m cliffs with coves, sea stacks, a rock arch and a headland with a lighthouse, towards
    /// the east the land sinks to a wide beach with dunes; meadows with a pond on top.
    /// </summary>
    public sealed class GullCoast : SceneryWorld
    {
        public const string Id = "gull_coast"; public const float HalfX = 640f, HalfZ = 460f;
        // sea stacks: x, metres off the coast line, radius, height above the sea
        static readonly Vector4[] Stacks = { new Vector4(-430, 66, 18, 44), new Vector4(-385, 116, 12, 27), new Vector4(-210, 80, 22, 52), new Vector4(-166, 130, 11, 21), new Vector4(-138, 66, 12, 33), new Vector4(26, 92, 17, 38), new Vector4(68, 140, 10, 16), new Vector4(-545, 96, 16, 36) };
        Vector2 _light;

        public GullCoast(int seed = 7007) : base(Id, seed, HalfX, HalfZ, 200f)
        {
            Home = new Vector2(-60, 190); MainRegion = Region.Coast; SeaLevel = 0f; SeaWaves = 1.0f; _light = new Vector2(152, CoastZ(152) + 26); Generate();
            // rock arch: from the cliff foot into the sea
            float ax = -300, az = CoastZ(ax); AddArch(ax, az + 8, ax + 16, az - 62, 34, 13, 5, "rock/limestone", seed, 4f);
            AddLighthouse();
        }

        static float Sin(float a) { return (float)Math.Sin(a); }
        /// <summary>z of the coast line: headlands and coves.</summary>
        float CoastZ(float x)
        {
            float c = -70f + 44f * Sin(x / 88f + 0.5f) + 20f * Sin(x / 37f + 1.3f) - 62f * (float)Math.Exp(-(x - 152f) * (x - 152f) / 2600f);
            return Shapes.Lerp(c, -60f + 26f * Sin(x / 130f), S(230f, 330f, x)) + 9f * _nWarp.Fbm(x / 31f, 5f, 3);
        }
        /// <summary>1 = cliff coast, 0 = beach and dunes.</summary>
        float Cliffy(float x) { return S(300f, 205f, x); }

        protected override float BaseHeight(float x, float z)
        {
            float cx = x + 7f * _nWarp.Fbm(x / 26f, z / 26f, 3), d = z - CoastZ(cx), cl = Cliffy(x), rough = _nB.Fbm(x / 19f, z / 19f, 3);
            float slope = (CoastZ(cx + 4f) - CoastZ(cx - 4f)) / 8f; d /= Shapes.Lerp((float)Math.Sqrt(1f + Math.Min(4f, slope * slope)), 1f, S(30f, 150f, Math.Abs(d)));
            // buttresses, gullies and collapsed corners
            d += cl * 8f * (_nC.Ridged(x / 41f, z / 41f, 2) - 0.5f) * S(70f, 25f, Math.Abs(d));
            // sea floor
            float sea = -Shapes.Lerp(1.4f + 0.11f * Math.Max(0, -d), 0.8f + 0.05f * Math.Max(0, -d), 1 - cl); sea = Math.Max(sea, -24f) + 0.5f * rough;
            // beach below the cliffs only in the coves
            float cove = S(-0.2f, 0.7f, _nA.Sample(x / 70f, 9f) + 0.6f * S(0f, 40f, CoastZ(x) + 70f)), shelf = 4f + 14f * cove;
            float hill = 13f * _nA.Fbm(x / 190f, z / 190f, 3) + 3f * _nB.Fbm(x / 55f, z / 55f, 3), top = 47f + 17f * _nC.Sample(x / 105f, 2f) + 0.035f * Math.Min(300f, Math.Max(0, d)) + hill * S(20f, 140f, d);
            float t = (d - shelf + 2.5f * rough) / 17f, cliff = Shapes.Lerp(1.0f + 2.2f * S(0, shelf, d) + 1.2f * Math.Max(0, rough), top, 0.24f * S(-0.25f, 0.35f, t) + 0.76f * Shapes.Terrace(t, 3, 0.26f, 0.22f)); if (t > 1) cliff = top - 2.5f * (float)Math.Exp(-(t - 1) * 2.5f);
            // dunes: ridges along the shore, higher inland, then meadow
            float ridge = Shapes.Dune(d / 46f + 0.35f * _nA.Fbm(x / 90f, z / 90f, 2)) * (6.5f + 4f * _nC.Sample(x / 80f, z / 80f)) * S(52f, 90f, d) * S(270f, 200f, d);
            float low = -0.5f + 0.045f * Math.Min(d, 60f) + 0.02f * Math.Max(0, d - 60f) + ridge + (hill + 9f) * S(170f, 330f, d) + 0.3f * rough * S(40f, 80f, d);
            float land = Shapes.Lerp(low, cliff, cl), h = d < 0 ? sea : Shapes.Lerp(sea, land, S(0f, 5f, d));
            for (int i = 0; i < Stacks.Length; i++)
            {
                var s = Stacks[i]; // leaning oval outlines that split into blocks; a wave-cut platform with fallen blocks around the foot
                float lean = Shapes.H(i, 3) * 3.14f, sx = x - s.X, sz = z - CoastZ(s.X) + s.Y, px = sx * (float)Math.Cos(lean) + sz * (float)Math.Sin(lean), pz = sz * (float)Math.Cos(lean) - sx * (float)Math.Sin(lean), q = (float)Math.Sqrt(px * px * 0.62f + pz * pz * 1.5f);
                if (q > s.Z + 26f) continue; q += 0.42f * s.Z * _nWarp.Fbm(x / (s.Z * 1.1f), z / (s.Z * 1.1f), 3) + 1.2f * rough; float b1, b2, c1 = Shapes.Crag(s.Z + 2f - q, x, z, s.Z * 0.62f, Seed + i, out b1), c2 = Shapes.Crag(s.Z * 0.74f - q, x, z, s.Z * 0.6f, Seed + 40 + i, out b2);
                h = Math.Max(h, -4f + (4.2f + 1.2f * rough) * S(s.Z + 15f, s.Z + 3f, q) + s.W * (c1 * (0.62f + 0.22f * b1) + c2 * (0.10f + 0.22f * b2)));
            }
            // inland hills
            float far = S(380f, 900f, d); if (far > 0) h += far * (60f + 70f * _nC.Fbm(x / 260f, z / 260f, 4));
            return h;
        }

        protected override float ExtraCarve(float x, float z, float h)
        {
            h = Pad(h, _padY, x, z, Home, 86f, 46f, 0.18f); h = Pad(h, _lightY, x, z, _light, 9f, 9f, 0f); return base.ExtraCarve(x, z, h);
        }
        float _padY, _lightY;

        protected override void PlaceLakes(Rng rng)
        {
            _padY = BaseHeight(Home.X, Home.Y); _lightY = BaseHeight(_light.X, _light.Y + 6f);
            AddLake(-330, 215, 34f, 2.4f, false, rng); AddLake(395, 235, 22f, 1.6f, false, rng);
        }

        void AddLighthouse()
        {
            float y = GetHeight(_light.X, _light.Y); Vector3 f = new Vector3(_light.X, y - 0.4f, _light.Y);
            Vector4 white = new Vector4(0.86f, 0.85f, 0.81f, 1), red = new Vector4(0.52f, 0.07f, 0.05f, 1), iron = new Vector4(0.06f, 0.07f, 0.08f, 1);
            Landmarks.Add(new Landmark { Look = "", Rough = 0.65f, Build = () =>
            {
                var m = new MeshData();
                Shapes.Lathe(m, f, new[] { new Vector2(4.6f, 0), new Vector2(4.6f, 0.9f), new Vector2(4.25f, 1.0f), new Vector2(3.95f, 5f), new Vector2(3.6f, 11f), new Vector2(3.35f, 17f), new Vector2(3.2f, 23f), new Vector2(3.3f, 24.4f), new Vector2(4.4f, 25.2f), new Vector2(4.4f, 25.5f), new Vector2(0.1f, 25.5f) }, 40, 0.5f,
                    (h, a) => { float g = 0.93f + 0.07f * _nB.Sample(a * 30f, h * 0.6f); return h > 24.4f ? iron : (h > 7f && h < 12f) || (h > 17f && h < 22f) ? red * g : white * g; });
                Shapes.Lathe(m, f, new[] { new Vector2(2.0f, 25.5f), new Vector2(2.0f, 26.3f), new Vector2(1.95f, 26.3f) }, 24, 0.5f, (h, a) => white);
                Shapes.Lathe(m, f, new[] { new Vector2(2.3f, 28.9f), new Vector2(1.7f, 30.0f), new Vector2(0.6f, 30.9f), new Vector2(0.15f, 31.2f), new Vector2(0.12f, 32.6f), new Vector2(0.01f, 32.7f) }, 24, 0.5f, (h, a) => red);
                for (int i = 0; i < 12; i++) { float a = i * 0.5236f; Shapes.Box(m, f + new Vector3((float)Math.Cos(a) * 1.95f, 27.6f, (float)Math.Sin(a) * 1.95f), new Vector3(0.05f, 1.3f, 0.05f), -a, 1, iron); }
                for (int i = 0; i < 24; i++) { float a = i * 0.2618f; var c = f + new Vector3((float)Math.Cos(a) * 4.25f, 26.0f, (float)Math.Sin(a) * 4.25f); Shapes.Box(m, c, new Vector3(0.03f, 0.55f, 0.03f), -a, 1, iron); Shapes.Box(m, c + Vector3.UnitY * 0.5f, new Vector3(0.03f, 0.03f, 0.58f), -a, 1, iron); }
                for (int k = 0; k < 4; k++) { float a = 1.2f + k * 1.9f, h = 5f + k * 4.6f, r = 4.0f - k * 0.2f; Shapes.Box(m, f + new Vector3((float)Math.Cos(a) * r, h, (float)Math.Sin(a) * r), new Vector3(0.12f, 0.62f, 0.38f), -a, 1, iron); }
                // keeper's house
                Vector3 hc = f + new Vector3(-9.5f, 1.9f, 5f); Shapes.Box(m, hc, new Vector3(4.6f, 2.1f, 2.9f), 0.3f, 0.5f, white);
                return m;
            } });
            Vector3 g0 = f; Landmarks.Add(new Landmark { Look = "", Rough = 0.15f, Tint = new Vector4(1, 0.93f, 0.75f, 1), Glow = new Vector3(2.4f, 1.9f, 1.1f), Build = () => { var m = new MeshData(); Shapes.Lathe(m, g0, new[] { new Vector2(0.9f, 26.4f), new Vector2(1.15f, 27.6f), new Vector2(0.9f, 28.8f) }, 20, 1, (h, a) => Vector4.One); return m; } });
            Landmarks.Add(new Landmark { Look = "", Rough = 0.8f, Build = () =>
            {
                // slate roof
                var m = new MeshData(); float c = (float)Math.Cos(0.3f), s = (float)Math.Sin(0.3f); Func<float, float, float, Vector3> P = (x, h, z) => g0 + new Vector3(-9.5f, 0, 5f) + new Vector3(x * c + z * s, h, -x * s + z * c); Vector4 slate = new Vector4(0.10f, 0.11f, 0.13f, 1);
                foreach (var sg in new[] { 1f, -1f }) { int v = m.AddVertex(P(-5.1f, 3.8f, 3.4f * sg), Vector3.UnitY, Vector2.Zero, slate); m.AddVertex(P(5.1f, 3.8f, 3.4f * sg), Vector3.UnitY, Vector2.UnitX, slate); m.AddVertex(P(5.1f, 6.4f, 0), Vector3.UnitY, Vector2.One, slate); m.AddVertex(P(-5.1f, 6.4f, 0), Vector3.UnitY, Vector2.UnitY, slate); var n = Vector3.Normalize(new Vector3(s * sg, 1.3f, c * sg)); for (int i = 0; i < 4; i++) m.Normals[v + i] = n; m.AddTriangle(v, v + 1, v + 2); m.AddTriangle(v, v + 2, v + 3); }
                Vector4 w = new Vector4(0.80f, 0.79f, 0.75f, 1); foreach (var e in new[] { -4.55f, 4.55f }) { int v = m.AddVertex(P(e, 3.8f, -2.9f), new Vector3(Math.Sign(e), 0, 0), Vector2.Zero, w); m.AddVertex(P(e, 3.8f, 2.9f), new Vector3(Math.Sign(e), 0, 0), Vector2.Zero, w); m.AddVertex(P(e, 6.3f, 0), new Vector3(Math.Sign(e), 0, 0), Vector2.Zero, w); m.AddTriangle(v, v + 1, v + 2); }
                return m;
            }, TwoSided = true });
            SolidPillar(f, 4.2f, 24f); Solid(f + Vector3.UnitY * 27f, 3f); Solid(f + new Vector3(-12, 2, 6), 3.6f); Solid(f + new Vector3(-7, 2, 4.4f), 3.6f);
            ExtraPerches.Add(new Perch { Position = f + new Vector3(4.2f, 26.6f, 0), Yaw = 1.57f, High = true }); ExtraPerches.Add(new Perch { Position = f + new Vector3(-9.5f, 6.4f, 5f), High = true });
        }

        public override Region GetRegion(float x, float z) { return z - CoastZ(x) > 240f ? Region.Plains : Region.Coast; }
        protected override string[] Layers { get { return new[] { "kit:meadow", "sand_beach", "rock:limestone", "wet_sand", "rock:limestone", "kit:canopy_green" }; } }
        protected override void TuneTerrain(Material m) { m.LayerUVScale[2] = 0.17f; m.LayerUVScale[4] = 0.075f; m.LayerUVScale[5] = 0.20f; }
        protected override Vector4 Splat(float x, float z, float h, Vector3 n) { return new Vector4(1, 0, 0, 0); }

        protected override Vector2 SplatExtra(float x, float z, float h, Vector3 n, ref Vector4 w)
        {
            float patch = _nB.Fbm(x / 15f, z / 15f, 2), d = z - CoastZ(x), cl = Cliffy(x), rock = S(0.86f, 0.68f, n.Y + 0.06f * patch), beach = S(5.5f, 3.2f, h + 0.8f * patch), dune = (1 - cl) * S(215f, 150f, d + 30f * patch);
            // dark, algae-covered foot of the cliffs and thin beds of darker stone
            float bedd = 0.55f * S(0.35f, 0.8f, Sin(h * 0.62f + 2f * _nA.Sample(x / 50f, z / 50f))) * rock * cl; float foot = rock * S(4.5f, 1.2f, h + patch);
            float sand = Math.Max(beach, dune), wet = S(1.1f, 0.35f, h + 0.2f * patch), dry = S(-0.1f, 0.5f, _nG.Fbm(x / 44f, z / 44f, 3)) * 0.55f + 0.5f * S(40f, 8f, d) * cl;
            float pebble = beach * cl * S(-0.25f, 0.25f, patch); int li; float q = LakeQ(x, z, out li); if (li >= 0) pebble = Math.Max(pebble, S(1.25f, 1.02f, q));
            float rest = 1 - rock; float p = rest * pebble * (1 - wet * 0.6f); rest -= p; float ws = rest * wet; rest -= ws; float s0 = rest * sand; rest -= s0; dry = C01(dry);
            float ex = rock * Math.Max(0.75f * foot, 0f), be = (rock - ex) * bedd;
            float rk = rock - ex - be, big = rk * S(-0.32f, 0.32f, _nA.Fbm(x / 23f + 3f, z / 23f + h * 0.035f, 2)), thin = rest * dry * 0.30f;
            float path = (rest - thin) * TrailAt(x, z, 1.7f) * S(12f, 24f, d), wood = (rest - thin - path) * Beyond(x, z) * S(-0.1f, 0.1f, _nTree.Fbm(x / 210f, z / 210f, 2)) * S(210f, 330f, d);
            w = new Vector4(rest - thin - path - wood, s0 + thin + path + 0.4f * p, rk - big + 0.6f * p + be, ws + ex); return new Vector2(big, wood);
        }

        protected override void Populate()
        {
            Func<float, float, float> inland = (x, z) => { float d = z - CoastZ(x); return S(30f, 90f, d) * Cliffy(x) + S(230f, 300f, d) * (1 - Cliffy(x)); }; Func<float, float, float> pad = (x, z) => S(80f, 110f, Shapes.Dist(x, z, Home.X, Home.Y));
            Scatter(PT.SnowRock, 11f, 21, 6f, 0.55f, 1.5f, 1.6f, 0.03f, (x, z) => 0.90f * CliffFoot(x, z) * Math.Max(S(-0.25f, 0.2f, _nG.Fbm(x / 55f, z / 55f, 2)), S(-18f, -30f, z - CoastZ(x))) * Cliffy(x));
            // fallen blocks in the surf around stacks and cliffs
            Jitter(8.5f, 22, -HalfX, HalfX, -HalfZ, HalfZ, (x, z, h) => { float y = GetHeight(x, z); if (y > 0.6f || y < -2.6f || Cliffy(x) < 0.5f || U(h, 2) > 0.5f || Occupied(x, z, 3f)) return; MarkOcc(x, z, 3f); Add(PT.Boulder, x, z, h, 0.45f, 1.6f, 0.2f); });
            Scatter(PT.Boulder, 18f, 2, 3.5f, 0.4f, 1.6f, 0.25f, 0.4f, (x, z) => { float h = GetHeight(x, z); return (0.55f * S(9f, 3f, h) * Cliffy(x) + 0.03f) * pad(x, z); });
            Scatter(PT.Rock, 9f, 3, 1.2f, 0.5f, 1.4f, 0.12f, 0.45f, (x, z) => 0.45f * S(8f, 2.5f, GetHeight(x, z)) * Cliffy(x) + 0.03f);
            Scatter(PT.Pine, 13f, 4, 2.4f, 0.7f, 1.15f, 0.12f, 0.8f, (x, z) => S(0.05f, 0.45f, _nTree.Fbm(x / 95f, z / 95f, 3)) * S(150f, 290f, z - CoastZ(x)) * 0.8f * pad(x, z));
            Scatter(PT.Bush, 9f, 5, 0f, 0.6f, 1.2f, 0.06f, 0.82f, (x, z) => inland(x, z) * C01(0.10f + 0.5f * _nTree.Fbm(x / 50f + 9f, z / 50f, 2)) * (0.3f + 0.7f * pad(x, z)));
            Scatter(PT.Berry, 20f, 6, 1f, 0.8f, 1.1f, 0.05f, 0.86f, (x, z) => 0.20f * inland(x, z));
            Scatter(PT.Log, 34f, 7, 2.5f, 0.6f, 1.1f, 0.10f, 0.9f, (x, z) => 0.7f * S(6f, 3f, GetHeight(x, z)));                                                                         // driftwood on the beach
            foreach (var l in _lakes) { int n = (int)(l.R * 3f); for (int k = 0; k < n; k++) { uint h = Hash(k, (int)l.Cx, 555 + Seed); float a = (k + U(h, 0) * 0.8f) / n * 6.2831853f, rr = l.RadiusAt(a) * (0.92f + 0.2f * U(h, 1)), x = l.Cx + (float)Math.Cos(a) * rr, z = l.Cz + (float)Math.Sin(a) * rr; if (_nG.Sample(a * 2.3f, 0.5f) > -0.2f) Add(PT.Reeds, x, z, h, 0.7f, 1.2f, 0.05f); } }
        }

        protected override float SlopeDensity(float x, float z, float h) { return h < 9f ? 0f : S(-0.1f, 0.15f, _nTree.Fbm(x / 210f, z / 210f, 2)) * S(210f, 330f, z - CoastZ(x)); }
        protected override void SetupKit(NatureKit kit, List<CoverLayer> cover)
        {
            KitSets[(int)PT.Boulder] = Any(kit, new[] { "limestone_boulder_a", "limestone_boulder_b" }); KitSets[(int)PT.SnowRock] = Any(kit, new[] { "limestone_cliff_a", "limestone_cliff_b" }); KitSets[(int)PT.Rock] = Any(kit, new[] { "coast_rock_a", "limestone_boulder_b" }); KitSets[(int)PT.Pine] = Any(kit, new[] { "pine_a", "pine_b" });
            KitSets[(int)PT.Bush] = Any(kit, new[] { "coast_shrub_a", "coast_shrub_b" }); KitSets[(int)PT.Berry] = Any(kit, new[] { "berry_a" }); KitSets[(int)PT.Log] = Any(kit, new[] { "driftwood_a" }, new[] { "log_a" }); KitSets[(int)PT.Reeds] = Any(kit, new[] { "reeds_a" });
            Func<float, float, float, float> patch = (x, z, s) => _nB.Sample(x / s + s, z / s);
            Func<float, float, float> grass = (x, z) => { if (Wet(x, z, 0.5f) || GetNormal(x, z).Y < 0.8f) return 0f; float d = z - CoastZ(x), h = GetHeight(x, z), cl = Cliffy(x); return S(5f, 9f, h) * cl + (1 - cl) * S(150f, 215f, d); };
            SlopeTrees = new[] { "pine_a", "oak_a" }; TreeLine = 190f; Func<float, float, float> sward = (x, z) => { float g = grass(x, z); return g <= 0f ? 0f : g * (1f - TrailAt(x, z, 1.0f)); };
            // short turf that streams in the sea wind, bleached towards the edge of the cliffs
            Turf(kit, cover, false, new Vector4(1.10f, 1.0f, 0.85f, 1), 1.9f, .66f, (x, z) => sward(x, z) * C01(1f + .3f * patch(x, z, 7f)));
            Turf(kit, cover, true, Vector4.One, 1.9f, 1.0f, (x, z) => sward(x, z) * C01(.35f + .8f * patch(x, z, 12f) + .5f * S(45f, 10f, z - CoastZ(x)) * Cliffy(x)));
            Func<float, float, float> dune = (x, z) => { float d = z - CoastZ(x); return (1 - Cliffy(x)) * S(46f, 70f, d) * S(240f, 190f, d); };
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_green_short_a" }), Spacing = 0.95f, Distance = 48f, ScaleMin = .8f, ScaleMax = 1.3f, Density = (x, z) => sward(x, z) * C01(.95f + .3f * patch(x, z, 7f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_green_tall_a" }), Spacing = 1.35f, Distance = 60f, Density = (x, z) => sward(x, z) * C01(.35f + .9f * patch(x, z, 13f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_golden_short_a" }), Spacing = 1.2f, Distance = 45f, Density = (x, z) => sward(x, z) * C01(.25f + .7f * patch(x, z, 10f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "dune_grass_a" }), Spacing = 1.7f, Distance = 75f, ScaleMin = .8f, ScaleMax = 1.4f, Density = (x, z) => dune(x, z) * C01(.30f + 1.2f * patch(x, z, 12f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "dandelion_a", "periwinkle_a" }), Spacing = 1.8f, Distance = 28f, Density = (x, z) => sward(x, z) * .5f * S(.05f, .4f, patch(x, z, 15f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "stone_a" }), Spacing = 1.5f, Distance = 38f, KeepClear = false, Thin = false, ScaleMin = .3f, ScaleMax = 1.2f, Density = (x, z) => { float h = GetHeight(x, z); return h < -1f ? 0f : 0.04f + 0.6f * S(5f, 2f, h) * Cliffy(x); } });
        }

        public override void SetupAir(Lighting l) { l.HazeTint = new Vector3(0.94f, 0.98f, 1.05f); l.FogDensity *= 0.55f; l.CloudCoverage = 0.5f; }
        protected override Vector3 MinimapTint(float x, float z, Vector3 c) { return GetHeight(x, z) < 5f ? new Vector3(0.84f, 0.78f, 0.60f) : c; }
    }
}
