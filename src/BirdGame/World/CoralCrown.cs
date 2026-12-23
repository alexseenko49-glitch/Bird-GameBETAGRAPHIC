using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.Content.Environment;

namespace BirdGame.World
{
    /// <summary>
    /// CORAL CROWN: a ring of palm islets around a turquoise lagoon with sandbars and coral heads; in the middle a steep jungle island, 95 m high, with two
    /// brooks that fall over its walls and run to the beach.
    /// </summary>
    public sealed class CoralCrown : SceneryWorld
    {
        public const string Id = "coral_crown"; public const float HalfX = 620f, HalfZ = 470f; const float Kx = 62f, Kz = -44f;
        public CoralCrown(int seed = 8228) : base(Id, seed, HalfX, HalfZ, 180f)
        {
            SeaLevel = 0f; SeaWaves = 0.4f; SeaAbsorb = 0.25f; SeaScatter = new Vector3(0.02f, 0.16f, 0.17f); PondScatter = new Vector3(0.012f, 0.07f, 0.06f); PondAbsorb = 0.6f;
            Home = new Vector2(-88, 62); MainRegion = Region.Tropics; Generate(); AddFalls(); AddArch(-396, -152, -360, -196, 19f, 8f, 5f, "rock/mossy_rock", seed, 2.2f);
        }
        static float Sin(float a) { return (float)Math.Sin(a); }
        static float Ell(float x, float z, float rx, float rz) { float a = x / rx, b = z / rz; return (float)Math.Sqrt(a * a + b * b); }

        protected override float BaseHeight(float x, float z)
        {
            float rough = _nB.Fbm(x / 24f, z / 24f, 3), wx = x + 24f * _nWarp.Fbm(x / 95f, z / 95f, 2), wz = z + 24f * _nWarp.Fbm(x / 95f + 20f, z / 95f, 2);
            // reef ring: metres from its crest; passages and low spots break it into islets
            float e = Ell(wx, wz, 455f, 335f), ring = Math.Abs(e - 1f) * 390f, ang = (float)Math.Atan2(wz / 335f, wx / 455f), isl = 0.35f + 0.9f * _nA.Sample((float)Math.Cos(ang) * 2.7f + 4f, (float)Math.Sin(ang) * 2.7f) + 0.35f * Sin(ang * 5f + 1f);
            float gap = Math.Max(S(0.16f, 0.07f, Math.Abs(ang - 0.55f)), Math.Max(S(0.16f, 0.07f, Math.Abs(ang - 2.35f)), S(0.16f, 0.07f, Math.Abs(ang + 1.45f))));
            float width = 34f + 30f * C01(isl), lagoon = -(3.2f + 1.6f * _nA.Sample(x / 80f, z / 80f)) + 2.6f * S(0.18f, 0.55f, _nG.Fbm(x / 85f, z / 85f + 3f, 2)), ocean = -2f - 34f * S(1.10f, 1.75f, e), sea = Shapes.Lerp(lagoon, ocean, S(0.97f, 1.03f, e));
            float crest = Shapes.Lerp(-1.0f, 2.4f + 2.2f * C01(isl) + 0.5f * rough, S(0.05f, 0.35f, isl)); crest = Shapes.Lerp(crest, -3.6f, gap); float h = Shapes.Lerp(crest, sea, S(width * 0.35f, width * 1.5f, ring));
            if (e < 0.95f) h += 1.7f * S(0.28f, 0.5f, _nC.Fbm(x / 17f, z / 17f, 2)) * S(-0.8f, -1.8f, h);   // coral heads
            float bar = Math.Abs(z - 118f - 26f * Sin(x / 60f)) / 17f; if (x < -150f && x > -420f) h = Math.Max(h, 0.55f - 1.9f * bar * bar + 0.25f * rough);   // sandbar to the ring
            // main island
            float m = (1f - Ell(wx + 18f, wz - 8f, 232f, 178f)) * 200f, land = -4.5f + 5.4f * S(-26f, 6f, m) + 0.055f * Math.Max(0, m) + 2.6f * rough * S(16f, 60f, m);
            float k = Shapes.Dist(x, z, Kx, Kz) + 13f * _nWarp.Fbm(x / 41f, z / 41f, 3); land += 34f * S(150f, 25f, k) + 9f * _nC.Ridged(x / 52f, z / 52f, 3) * S(150f, 90f, k) * S(8f, 30f, m);
            if (k < 90f) land += (34f + 9f * _nA.Sample(x / 33f, z / 33f)) * 0.62f * Shapes.Crag(66f - k, x, z, 19f, Seed) + 22f * Shapes.Crag(47f - k + 9f * _nC.Sample(x / 21f, z / 21f), x, z, 14f, Seed + 2) + 17f * Shapes.Crag(27f - k, x, z, 10f, Seed + 5);
            return Math.Max(h, land);
        }

        protected override float ExtraCarve(float x, float z, float h)
        {
            h = Pad(h, 5.4f, x, z, Home, 84f, 26f, 0.22f);
            for (int i = 0; i < 2; i++)
            {
                float s, t; BrookD(i, x, z, out s, out t); if (s > 9f) continue;
                float y = _by[i][(int)(t * Steps)]; h = s < 2.6f ? Math.Min(h, y - 0.5f) : Math.Min(h, Shapes.Lerp(y + 0.4f, h, S(2.6f, 9f, s)));
            }
            return h;
        }

        // ---- brooks: curves from the summit over the walls to the sea; levels only fall
        const int Steps = 200;
        static readonly Vector2[][] Bk =
        {
            new[] { new Vector2(54, -30), new Vector2(44, -8), new Vector2(38, 14), new Vector2(46, 40), new Vector2(66, 64), new Vector2(72, 96), new Vector2(60, 126), new Vector2(66, 160), new Vector2(60, 196) },
            new[] { new Vector2(76, -52), new Vector2(98, -50), new Vector2(122, -40), new Vector2(142, -46), new Vector2(166, -38), new Vector2(192, -46), new Vector2(222, -42) },
        };
        readonly float[][] _by = new float[2][];
        static Vector2 BkAt(int i, float t)
        {
            var p = Bk[i]; float f = Shapes.C01(t) * (p.Length - 1); int k = Math.Min(p.Length - 2, (int)f); f -= k; Vector2 a = p[Math.Max(0, k - 1)], b = p[k], c = p[k + 1], d = p[Math.Min(p.Length - 1, k + 2)];
            return 0.5f * ((2f * b) + (c - a) * f + (2f * a - 5f * b + 4f * c - d) * (f * f) + (3f * b - a - 3f * c + d) * (f * f * f));
        }
        static void BrookD(int i, float x, float z, out float dist, out float t)
        {
            dist = 999f; t = 0; if (x < 20f || x > 240f || z < -80f || z > 215f) return; var q = new Vector2(x, z); int best = 0;
            for (int k = 0; k <= 48; k++) { float d = Vector2.Distance(BkAt(i, k / 48f), q); if (d < dist) { dist = d; best = k; } }
            if (dist > 20f) return; float lo = Math.Max(0, best - 1) / 48f, hi = Math.Min(48, best + 1) / 48f; dist = 999f;
            for (int k = 0; k <= 8; k++) { float tt = Shapes.Lerp(lo, hi, k / 8f), d = Vector2.Distance(BkAt(i, tt), q); if (d < dist) { dist = d; t = tt; } }
        }
        protected override void PlaceLakes(Rng rng)
        {
            for (int i = 0; i < 2; i++) { _by[i] = new float[Steps + 1]; float low = 999f; for (int k = 0; k <= Steps; k++) { var p = BkAt(i, (float)k / Steps); low = Math.Min(low, BaseHeight(p.X, p.Y) - 0.25f); _by[i][k] = Math.Max(low, 0.05f); } }
        }
        public override bool GetWater(float x, float z, out float waterHeight, out bool frozen)
        {
            if (base.GetWater(x, z, out waterHeight, out frozen)) return true;
            for (int i = 0; i < 2; i++) { float s, t; BrookD(i, x, z, out s, out t); if (s < 2.4f) { waterHeight = _by[i][(int)(t * Steps)]; return GetHeight(x, z) < waterHeight + 0.1f; } }
            return false;
        }

        MeshData Ribbon(int i, bool foam)
        {
            var m = new MeshData(); int prev = -1; float v = 0; Vector3 last = Vector3.Zero;
            for (int k = 0; k <= Steps; k++)
            {
                float t = (float)k / Steps; Vector2 c = BkAt(i, t), p0 = BkAt(i, Math.Max(0, t - 0.01f)), p1 = BkAt(i, Math.Min(1, t + 0.01f)), n = Vector2.Normalize(p1 - p0);
                float steep = Math.Abs(_by[i][Math.Min(Steps, k + 2)] - _by[i][Math.Max(0, k - 2)]) / (Vector2.Distance(p0, p1) + 0.01f), fall = S(0.35f, 1.1f, steep), hw = Shapes.Lerp(2.7f, 1.7f, fall) * S(0f, 0.04f, t);
                Vector3 p = new Vector3(c.X, _by[i][k] + (foam ? 0.18f + 0.45f * fall : 0.02f), c.Y) + new Vector3(n.X, 0, n.Y) * (foam ? 0.7f * fall : 0); if (k > 0) v += Vector3.Distance(p, last); last = p; int first = m.VertexCount;
                for (int s = 0; s <= 4; s++) { float f = s / 2f - 1, w = foam ? 0.75f + 0.25f * _nB.Sample(v * 0.9f, f * 3f) : 1f; m.AddVertex(p + new Vector3(-n.Y, 0, n.X) * (f * hw), Vector3.UnitY, new Vector2(f * hw, v) * (foam ? 0.35f : 0.05f), new Vector4(w, w, w, 1)); }
                if (prev >= 0 && (!foam || fall > 0.25f)) for (int s = 0; s < 4; s++) { m.AddTriangle(prev + s, prev + s + 1, first + s + 1); m.AddTriangle(prev + s, first + s + 1, first + s); }
                prev = first;
            }
            if (foam) Shapes.Smooth(m, 0);
            return m;
        }
        /// <summary>Super / Extreme: strands and veils of falling water, open between them, running down.</summary>
        static Material FallMaterial(BirdEngine.Core.Engine e)
        {
            const int w = 256, h = 512; var px = new byte[w * h * 4];
            Func<int, int, int, float> cell = (x, y, s) => { uint q = (uint)(x * 374761393 + y * 668265263 + s * 974711); q = (q ^ (q >> 13)) * 1274126177u; return ((q ^ (q >> 16)) & 0xFFFF) / 65535f; };
            // value noise that repeats at the edges: nx cells across, ny along the fall
            Func<float, float, int, int, int, float> noise = (u, v, nx, ny, s) =>
            {
                float x = u * nx, y = v * ny; int i = (int)x, j = (int)y; x -= i; y -= j; x = x * x * (3 - 2 * x); y = y * y * (3 - 2 * y);
                float a = cell(i % nx, j % ny, s), b = cell((i + 1) % nx, j % ny, s), c = cell(i % nx, (j + 1) % ny, s), d = cell((i + 1) % nx, (j + 1) % ny, s);
                return (a + (b - a) * x) * (1 - y) + (c + (d - c) * x) * y;
            };
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h, sway = u + 0.03f * noise(u, v, 4, 5, 9); sway -= (float)Math.Floor(sway);
                float n = 0.40f * noise(sway, v, 7, 2, 1) + 0.33f * noise(sway, v, 23, 5, 2) + 0.27f * noise(sway, v, 61, 19, 3), l = 0.60f + 0.55f * (n - 0.25f) + 0.12f * noise(sway, v, 90, 40, 4); int o = (y * w + x) * 4;
                px[o] = (byte)(Shapes.C01(l * 0.97f) * 255); px[o + 1] = (byte)(Shapes.C01(l * 0.99f) * 255); px[o + 2] = (byte)(Shapes.C01(l) * 255); px[o + 3] = (byte)(Shapes.C01(0.5f + (n - 0.40f) * 3.2f) * 255);
            }
            return new Material { Kind = MaterialKind.Lit, Albedo = new Texture2D(e.GL, w, h, px), Roughness = 0.45f, DoubleSided = true, AlphaCutoff = 0.45f, UVFlow = 2.2f };
        }
        void AddFalls() { for (int b = 0; b < 2; b++) { int i = b; Landmarks.Add(new Landmark { Look = "", Rough = 0.35f, Tint = new Vector4(0.88f, 0.94f, 0.96f, 1), TwoSided = true, Build = () => Ribbon(i, true) }); } }
        readonly List<Mesh> _brooks = new List<Mesh>();
        public override void LoadGraphics(BirdEngine.Core.Engine engine) { if (_brooks.Count > 0) return; if (engine.Renderer != null && engine.Renderer.Settings.EffectsQuality >= 3) { var fall = FallMaterial(engine); foreach (var l in Landmarks) if (l.TwoSided && l.Rough == 0.35f) l.Mat = fall; } base.LoadGraphics(engine); for (int i = 0; i < 2; i++) _brooks.Add(new Mesh(engine.GL, Ribbon(i, false))); }
        public override void Render(SceneRenderer r, Camera camera, float time) { base.Render(r, camera, time); if (r != null && camera != null) foreach (var m in _brooks) r.Draw(m, LakeWater, Matrix4x4.Identity); }
        public override void Dispose() { foreach (var m in _brooks) m.Dispose(); _brooks.Clear(); base.Dispose(); }

        float Main(float x, float z) { return S(1.02f, 0.93f, Ell(x + 18f, z - 8f, 232f, 178f)); }
        public override Region GetRegion(float x, float z) { return Main(x, z) > 0.5f ? Region.Tropics : Region.Coast; }
        protected override string[] Layers { get { return new[] { "coral_sand", "kit:jungle", "rock:mossy_rock", "wet_sand", "kit:undergrowth", "rock:mossy_rock" }; } }
        protected override void TuneTerrain(Material m) { m.LayerUVScale[5] = 0.075f; m.LayerUVScale[0] = 0.31f; }
        protected override Vector4 Splat(float x, float z, float h, Vector3 n) { return new Vector4(1, 0, 0, 0); }
        float Green(float x, float z, float h) { return Math.Max(0.35f + 0.65f * S(-0.25f, 0.1f, _nG.Fbm(x / 19f, z / 19f, 2)), Main(x, z)) * S(1.9f, 3.4f, h + 0.9f * _nB.Fbm(x / 14f, z / 14f, 2)); }
        protected override Vector2 SplatExtra(float x, float z, float h, Vector3 n, ref Vector4 w)
        {
            float patch = _nB.Fbm(x / 13f, z / 13f, 2), rock = S(0.76f, 0.58f, n.Y + 0.05f * patch) * S(1f, 4f, h), wet = S(1.35f + 0.3f * patch, 0.25f, h) * S(-1.6f, -0.3f, h), jung = 0.55f * S(-0.15f, 0.35f, _nG.Fbm(x / 13f, z / 13f, 3)), cor = h < -0.8f ? 0.8f * S(0.26f, 0.42f, _nC.Fbm(x / 17f, z / 17f, 2)) * (1 - rock) : 0f; cor = Math.Max(cor, 0.9f * S(-7f, -14f, h));
            float rest = 1 - rock - cor, gg = rest * Green(x, z, h); rest -= gg; float big = rock * S(-0.3f, 0.3f, _nA.Fbm(x / 25f, z / 25f, 2));
            w = new Vector4(rest * (1 - wet), gg * (1 - jung), rock - big + cor, rest * wet); return new Vector2(gg * jung, big);
        }

        protected override void Populate()
        {
            Func<float, float, float> pad = (x, z) => S(82f, 100f, Shapes.Dist(x, z, Home.X, Home.Y)), hgt = GetHeight, jungle = (x, z) => Main(x, z) * S(3f, 5f, GetHeight(x, z)) * pad(x, z);
            Scatter(PT.Pine, 7.5f, 1, 2.2f, 0.75f, 1.25f, 0.15f, 0.80f, (x, z) => { float h = hgt(x, z); return S(1.4f, 2.4f, h) * (0.62f * S(9f, 5f, h) + 0.14f) * C01(0.75f + 0.9f * _nTree.Fbm(x / 45f, z / 45f, 2)) * (0.16f + 0.84f * pad(x, z)); });   // palms
            Scatter(PT.Oak, 5.4f, 2, 2.6f, 0.7f, 1.25f, 0.15f, 0.48f, (x, z) => 0.95f * jungle(x, z)); Scatter(PT.Bush, 5f, 3, 0f, 0.7f, 1.5f, 0.05f, 0.45f, (x, z) => (x - PlayerSpawn.X) * (x - PlayerSpawn.X) + (z - PlayerSpawn.Z) * (z - PlayerSpawn.Z) < 15f * 15f ? 0f : 0.20f * S(2f, 3f, hgt(x, z)) + 0.45f * jungle(x, z)); // no young palm in front of the camera at the start
            Scatter(PT.SnowRock, 17f, 4, 5f, 0.5f, 1.3f, 1.2f, 0.04f, (x, z) => 0.85f * CliffFoot(x, z) * S(3f, 8f, hgt(x, z))); Scatter(PT.MossyRock, 9f, 5, 1.2f, 0.5f, 1.5f, 0.15f, 0.5f, (x, z) => 0.14f * jungle(x, z) + 0.05f * S(2.5f, 0.8f, hgt(x, z)));
            Scatter(PT.Log, 26f, 6, 2.5f, 0.5f, 0.9f, 0.1f, 0.88f, (x, z) => 0.30f * S(3f, 1.5f, hgt(x, z))); Scatter(PT.Berry, 19f, 7, 1f, 0.8f, 1.1f, 0.05f, 0.8f, (x, z) => 0.4f * S(2.5f, 4f, hgt(x, z)));
        }

        protected override void SetupKit(NatureKit kit, List<CoverLayer> cover)
        {
            KitSets[(int)PT.Pine] = Any(kit, new[] { "palm_a", "palm_b" }); KitSets[(int)PT.Oak] = Tinted(Any(kit, new[] { "beech_a" }), new Vector4(0.80f, 0.86f, 0.75f, 1)); KitSets[(int)PT.Bush] = Any(kit, new[] { "palm_young_a" }); KitSets[(int)PT.SnowRock] = Any(kit, new[] { "cliff_a" });
            KitSets[(int)PT.MossyRock] = Any(kit, new[] { "rock_moss_a" }); KitSets[(int)PT.Log] = Any(kit, new[] { "driftwood_a" }); KitSets[(int)PT.Berry] = Any(kit, new[] { "berry_a" });
            Func<float, float, float, float> patch = (x, z, s) => _nB.Sample(x / s + s, z / s); Func<float, float, float> g = (x, z) => { float h = GetHeight(x, z); return h < 1.6f || GetNormal(x, z).Y < 0.72f || Wet(x, z, 0.2f) ? 0f : Green(x, z, h); };
            // jungle belt: shrubs, brambles and young trees close the space between the trunks; short grass in the light of the palms
            Func<float, float, float> g1 = (x, z) => g(x, z) * (1f - TrailAt(x, z, 1.0f));
            Turf(kit, cover, false, new Vector4(0.85f, 0.95f, 0.72f, 1), 1f, .80f, (x, z) => g1(x, z) * C01(.75f + .7f * patch(x, z, 6f)));
            Thicket(kit, cover, "bush_a", "bramble_a", "palm_young_a", new Vector4(0.70f, 0.74f, 0.62f, 1), 1.25f, g1, (x, z) => .7f * Main(x, z) * S(3f, 6f, GetHeight(x, z)));
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_green_tall_a" }), Spacing = 1.5f, Distance = 60f, Density = (x, z) => g(x, z) * C01(.4f + .8f * patch(x, z, 12f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "fern_a", "fern_b" }), Spacing = 1.25f, Distance = 65f, ScaleMin = .8f, ScaleMax = 1.8f, Align = .3f, Density = (x, z) => g(x, z) * (0.4f + 0.6f * Main(x, z)) * C01(.6f + .8f * patch(x, z, 13f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "calathea_a", "anthurium_a" }), Spacing = 1.4f, Distance = 38f, ScaleMin = 1f, ScaleMax = 2.4f, Align = .3f, Density = (x, z) => g(x, z) * (0.3f + 0.7f * Main(x, z)) * C01(.4f + .9f * patch(x, z, 9f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "dune_grass_a" }), Spacing = 2.1f, Distance = 55f, Density = (x, z) => { float h = GetHeight(x, z); return .5f * S(1.0f, 1.7f, h) * S(3.4f, 2.2f, h) * C01(.4f + patch(x, z, 9f)); } });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "litter_a" }), Spacing = 1.2f, Distance = 20f, KeepClear = false, Density = (x, z) => .6f * g(x, z) * Main(x, z) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "stone_a" }), Spacing = 2.4f, Distance = 34f, KeepClear = false, Thin = false, ScaleMin = .15f, ScaleMax = .6f, Density = (x, z) => GetHeight(x, z) < -3f ? 0 : .12f });
        }
        public override void SetupAir(Lighting l) { l.HazeTint = new Vector3(0.97f, 1.0f, 1.03f); l.FogDensity *= 0.45f; l.CloudCoverage = 0.42f; }
        protected override Vector3 MinimapTint(float x, float z, Vector3 c) { return GetHeight(x, z) < 2f ? new Vector3(0.93f, 0.89f, 0.76f) : new Vector3(0.30f, 0.52f, 0.26f); }
    }
}
