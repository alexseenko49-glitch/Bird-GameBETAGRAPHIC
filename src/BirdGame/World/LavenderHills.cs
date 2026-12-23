using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.Content.Environment;

namespace BirdGame.World
{
    /// <summary>
    /// LAVENDER HILLS: soft hills divided into fields: lavender in rows, stubble and meadows between dry stone walls; a white lane lined with cypresses winds up
    /// to a windmill; a ruined farm, an oak grove, a limestone ridge and two ponds.
    /// </summary>
    public sealed class LavenderHills : SceneryWorld
    {
        public const string Id = "lavender_hills"; public const float HalfX = 600f, HalfZ = 450f; const float MillYaw = 3.6f, MillScale = 1.25f;
        static readonly Vector2 Mill = new Vector2(168, 92), Farm = new Vector2(-150, -190);
        public LavenderHills(int seed = 3303) : base(Id, seed, HalfX, HalfZ, 200f) { PondScatter = new Vector3(0.02f, 0.05f, 0.035f); Home = new Vector2(-330, 95); MainRegion = Region.Lavender; Generate(); AddFarm(); }
        static float Sin(float a) { return (float)Math.Sin(a); }

        protected override float BaseHeight(float x, float z)
        {
            float h = 34f + 21f * _nA.Fbm(x / 250f, z / 250f, 2) + 9f * Sin(x / 118f + 0.012f * z) * Sin(z / 143f + 1f) + 2.2f * _nB.Sample(x / 63f, z / 63f) + 0.25f * _nB.Fbm(x / 14f, z / 14f, 2);
            float q = Shapes.Dist(x, z, Mill.X, Mill.Y); h += 27f * (float)Math.Exp(-q * q / 13500f);
            // limestone ridge behind the northern fields, blue hills around
            float ridge = z - 338f - 30f * Sin(x / 121f) - 14f * _nWarp.Fbm(x / 60f, 2f, 2); if (ridge > -40f) h += 12f * S(-40f, 30f, ridge) + (22f + 10f * _nC.Sample(x / 60f, z / 60f)) * Shapes.Crag(ridge, x, z, 12f, Seed);
            float o = Math.Max(Math.Abs(x) - HalfX + 50f, Math.Abs(z) - HalfZ + 50f); if (o > 0) h += (float)Math.Pow(Math.Min(1.6f, o / 280f), 1.6f) * (52f + 46f * _nC.Fbm(x / 260f, z / 260f, 3));
            return h;
        }

        protected override float ExtraCarve(float x, float z, float h) { h = Pad(h, _padY, x, z, Home, 86f, 60f, 0.35f); h = Pad(h, _millY, x, z, Mill, 9f, 14f, 0f); return Pad(h, _farmY, x, z, Farm, 20f, 18f, 0.15f); }
        float _padY, _millY, _farmY;
        protected override void PlaceLakes(Rng rng) { _padY = BaseHeight(Home.X, Home.Y); _millY = BaseHeight(Mill.X, Mill.Y); _farmY = BaseHeight(Farm.X, Farm.Y); AddLake(20, -80, 24f, 2f, false, rng); AddLake(395, -250, 19f, 1.8f, false, rng); }

        // ---- lane: z over x, and a spur to the mill
        static float LaneZ(float x) { return 5f + 48f * Sin(x / 135f + 0.4f) + 14f * Sin(x / 52f); }
        static float LaneD(float x, float z)
        {
            float s = (LaneZ(x + 2) - LaneZ(x - 2)) / 4f, d = Math.Abs(z - LaneZ(x)) / (float)Math.Sqrt(1 + s * s), z0 = LaneZ(Mill.X);
            if (Math.Abs(x - Mill.X) < 40f && z > z0 - 3f && z < Mill.Y - 6f) d = Math.Min(d, Math.Abs(x - Mill.X - 14f * Sin(Shapes.C01((z - z0) / (Mill.Y - 8f - z0)) * 3.14f)));
            return d;
        }

        /// <summary>Field cell: kind 0 lavender, 1 stubble / dry grass, 2 meadow; row = coordinate across the rows (m); edge = metres to the border.</summary>
        void Field(float x, float z, out int kind, out float row, out float edge, out int id)
        {
            // rows of fields of different width; each strip shifted, so walls never form a grid
            const float W = 118f, D = 92f; float wx = x + 16f * _nWarp.Sample(x / 190f, z / 190f), wz = z + 14f * _nWarp.Sample(x / 170f + 9f, z / 170f);
            int j = (int)Math.Floor(wz / D); float sh = 60f * Shapes.H(j, 77), fx = (wx + sh) / W; int i = (int)Math.Floor(fx);
            float u = fx - i, v = wz / D - j, cut = 0.32f + 0.36f * Shapes.H(i * 3 + 1, j * 5); bool split = Shapes.H(i + 9, j - 4) < 0.5f; int k = split && u > cut ? 1 : 0; id = i * 4001 + j * 31 + k * 7; float r = Shapes.H(id, 5);
            kind = r < 0.56f ? 0 : r < 0.76f ? 1 : 2; edge = Math.Min(Math.Min(u, 1 - u) * W, Math.Min(v, 1 - v) * D); if (split) edge = Math.Min(edge, Math.Abs(u - cut) * W);
            if (ShowField(x, z)) { kind = 0; id = 77; edge = Math.Min(62f - Math.Abs(x - 160f), 17f - Math.Abs(z - 30f)); }
            row = z;   // all rows run west-east, so plants, soil texture and far view agree
        }
        /// <summary>The field in front of the spawn, below the mill: always in flower.</summary>
        static bool ShowField(float x, float z) { return Math.Abs(x - 160f) < 62f && Math.Abs(z - 30f) < 17f; }
        static bool Harvested(int id) { return id != 77 && Shapes.H(id, 31) < 0.10f; }
        const float RowGap = 1.9f;
        float Edge(float x, float z) { int k, id; float r, e; Field(x, z, out k, out r, out e, out id); return e; }
        float Wild(float x, float z) { return Math.Max(Math.Max(S(318f, 340f, z - 24f * Sin(x / 121f)), S(-430f, -455f, z + 20f * Sin(x / 90f))), Math.Max(S(0.32f, 0.38f, _nTree.Fbm(x / 130f + 3f, z / 130f, 2)), S(34f, 28f, Shapes.Dist(x, z, Farm.X, Farm.Y)))); }
        /// <summary>1 on a lavender row (rows) or in a lavender field, else 0.</summary>
        float Lav(float x, float z, bool rows)
        {
            int k, id; float r, e; Field(x, z, out k, out r, out e, out id);
            if (k != 0 || e < 3.2f || Math.Abs(x) > HalfX + 24f || Math.Abs(z) > HalfZ + 24f || LaneD(x, z) < 5.5f || Shapes.Dist(x, z, Mill.X, Mill.Y) < 16f || Shapes.Dist(x, z, Home.X, Home.Y) < 62f || Shapes.Dist(x, z, PlayerSpawn.X, PlayerSpawn.Z) < 5f || (k != 0 || id != 77) && Wild(x, z) > 0.5f || Wet(x, z, 4f)) return 0f;
            if (!rows) return 1f; if (Harvested(id)) return 0f; float f = r / RowGap; f -= (float)Math.Floor(f); return Math.Abs(f - 0.5f) < 0.17f ? 1f : 0f;
        }

        public override Region GetRegion(float x, float z) { return Wild(x, z) > 0.5f ? Region.Plains : Region.Lavender; }
        protected override string[] Layers { get { return new[] { "kit:meadow", "gravel", "rock:limestone", "dirt_path", "dry_grass", "kit:canopy_green" }; } }
        protected override void TuneTerrain(Material m) { m.LayerUVScale[0] = 0.30f; m.LayerUVScale[5] = 0.20f; }
        protected override Vector4 Splat(float x, float z, float h, Vector3 n) { return new Vector4(1, 0, 0, 0); }
        protected override Vector2 SplatExtra(float x, float z, float h, Vector3 n, ref Vector4 w)
        {
            int k, id; float r, e; Field(x, z, out k, out r, out e, out id);
            float patch = _nB.Fbm(x / 12f, z / 12f, 2), rock = S(0.80f, 0.64f, n.Y + 0.05f * patch), lane = S(3.4f, 2.0f, LaneD(x, z) + 0.6f * patch), lav = Lav(x, z, false); int li; float q = LakeQ(x, z, out li); lane = Math.Max(lane, 0.8f * S(1.25f, 1.02f, q));
            float rest = 1 - rock, l = rest * lane; rest -= l; float lv = rest * lav * 0.50f, so = 0f, pale = rest * lav * 0.42f; rest -= lv + pale;
            float dry = rest * (k == 1 && Wild(x, z) < 0.5f ? 0.85f : 0.28f + 0.5f * S(-0.1f, 0.5f, _nG.Fbm(x / 41f, z / 41f, 2))); rest -= dry;
            so = (rest + dry) * Beyond(x, z) * S(-0.45f, -0.2f, _nTree.Sample(x / 170f, z / 170f)); float kp = 1 - so / Math.Max(1e-4f, rest + dry); w = new Vector4(rest * kp, lv, rock, l + pale); return new Vector2(dry * kp, so);
        }

        protected override void Populate()
        {
            Func<float, float, float> pad = (x, z) => S(84f, 108f, Shapes.Dist(x, z, Home.X, Home.Y));
            // cypress lane: pairs with gaps and different sizes
            for (float x = -HalfX - 20; x < HalfX + 20; x += 9.5f) foreach (var sd in new[] { -1f, 1f })
            {
                uint h = Hash((int)(x * 10), (int)sd, 91); if (U(h, 1) < 0.22f || _nG.Sample(x / 120f, 4f) < -0.25f) continue;
                float px = x + 1.6f * (U(h, 2) - 0.5f), pz = LaneZ(px) + sd * (6.2f + 0.8f * U(h, 3)); if (Math.Abs(px - Mill.X) < 13f || Wet(px, pz, 3f) || Shapes.Dist(px, pz, Home.X, Home.Y) < 80f) continue;
                MarkOcc(px, pz, 2f); Place(PT.GiantPine, px, pz, U(h, 4) * 6.28f, 0.72f + 0.5f * U(h, 5), 0.15f, h);
            }
            // dry stone walls along the borders of the fields, with gates and fallen stretches
            Jitter(1.6f, 31, -HalfX, HalfX, -HalfZ, HalfZ, (x, z, h) =>
            {
                int k, id; float r, e; Field(x, z, out k, out r, out e, out id);
                if (e > 1.1f || Shapes.H(id, 21) < 0.36f || LaneD(x, z) < 5f || Shapes.Dist(x, z, Home.X, Home.Y) < 88f || _nG.Sample(x / 26f, z / 26f) < -0.42f || Wild(x, z) > 0.4f || Wet(x, z, 4f) || Occupied(x, z, 1.55f)) return;
                float ex = Math.Abs(Edge(x + 1.2f, z) - Edge(x - 1.2f, z)), ez = Math.Abs(Edge(x, z + 1.2f) - Edge(x, z - 1.2f)); if (ex < 0.02f && ez < 0.02f) return;
                // slide onto the border and run along it (wall models lie along X)
                bool alongZ = ex > ez + 0.01f; float bx = x, bz = z, be = e;
                for (int c = -4; c <= 4; c++) { float cx = alongZ ? x + c * 0.3f : x, cz = alongZ ? z : z + c * 0.3f, t = Edge(cx, cz); if (t < be - 0.002f) { be = t; bx = cx; bz = cz; } }
                if (Occupied(bx, bz, 1.75f)) return; MarkOcc(bx, bz, 1.5f); Place(PT.MossyLog, bx, bz, (alongZ ? 1.5708f : 0f) + 0.10f * (U(h, 6) - 0.5f), 0.95f + 0.1f * U(h, 7), 0.10f, h);
            });
            Scatter(PT.Oak, 12f, 1, 4f, 0.65f, 1.05f, 0.12f, 0.8f, (x, z) => (0.55f * S(0.6f, 0.9f, Wild(x, z)) * S(330f, 300f, z) + 0.004f) * pad(x, z));
            Scatter(PT.Pine, 9f, 2, 2.6f, 0.7f, 1.1f, 0.12f, 0.72f, (x, z) => 0.5f * S(315f, 350f, z) * C01(0.6f + _nTree.Fbm(x / 60f, z / 60f, 2)), 120f);
            Scatter(PT.SnowRock, 17f, 21, 7f, 0.5f, 1.3f, 1.6f, 0.04f, (x, z) => 0.85f * CliffFoot(x, z)); Scatter(PT.Boulder, 30f, 3, 3.5f, 0.5f, 1.2f, 0.2f, 0.5f, (x, z) => 0.6f * S(0.9f, 0.75f, GetNormal(x, z).Y) + 0.02f);
            Scatter(PT.Bush, 9f, 4, 0f, 0.6f, 1.2f, 0.06f, 0.8f, (x, z) => 0.30f * Wild(x, z) + 0.01f); Scatter(PT.Berry, 21f, 5, 1f, 0.8f, 1.1f, 0.05f, 0.86f, (x, z) => 0.18f);
            Place(PT.GiantOak, Mill.X, Mill.Y, MillYaw, MillScale, 0.1f, 12345u);
        }

        void AddFarm()
        {
            float y = GetHeight(Farm.X, Farm.Y) - 0.3f; Vector3 f = new Vector3(Farm.X, y, Farm.Y); Vector4 st = new Vector4(0.92f, 0.86f, 0.76f, 1); int seed = Seed;
            Landmarks.Add(new Landmark { Look = "rock/limestone", Build = () =>
            {
                // broken walls: columns of stones of different height, door and window openings
                var m = new MeshData();
                Action<float, float, float, float, float, bool> wall = (x0, z0, x1, z1, h, gable) =>
                {
                    float yaw = -(float)Math.Atan2(z1 - z0, x1 - x0); int n = (int)(Shapes.Dist(x0, z0, x1, z1) / 0.55f);
                    for (int i = 0; i < n; i++)
                    {
                        float t = (i + 0.5f) / n, top = h * (0.45f + 0.55f * C01(0.6f + 1.3f * _nB.Sample(x0 + i * 0.23f, z0 * 3f))) + (gable ? h * 0.55f * (1 - Math.Abs(2 * t - 1)) : 0), j = Shapes.H(i, (int)(x0 * 7 + z0 * 3) + seed); if (Math.Abs(t - 0.5f) < 0.06f && !gable) top = 0.4f;
                        Vector3 p = f + new Vector3(x0 + (x1 - x0) * t, 0, z0 + (z1 - z0) * t); bool win = (Math.Abs(t - 0.24f) < 0.045f || Math.Abs(t - 0.77f) < 0.045f) && top > 2.5f;
                        if (!win) { Shapes.Box(m, p + Vector3.UnitY * (top * 0.5f), new Vector3(0.29f, top * 0.5f, 0.33f + 0.04f * j), yaw, 0.35f, st * (0.9f + 0.15f * j)); continue; }
                        Shapes.Box(m, p + Vector3.UnitY * 0.6f, new Vector3(0.29f, 0.6f, 0.34f), yaw, 0.35f, st); Shapes.Box(m, p + Vector3.UnitY * (2.3f + (top - 2.3f) * 0.5f), new Vector3(0.29f, (top - 2.3f) * 0.5f, 0.34f), yaw, 0.35f, st);
                    }
                };
                wall(-7, -4, 7, -4, 3.4f, false); wall(-7, 4, 7, 4, 3.0f, false); wall(-7, -4, -7, 4, 3.4f, true); wall(7, -4, 7, 4, 2.6f, false); wall(9, -9, 16, -9, 2.2f, false); wall(16, -9, 16, -2, 1.8f, false);
                for (int i = 0; i < 40; i++) { float a = Shapes.H(i, 1) * 20f - 9f, b = Shapes.H(i, 2) * 14f - 8f, s = 0.12f + 0.22f * Shapes.H(i, 3); Shapes.Box(m, f + new Vector3(a, 0.3f + s * 0.4f, b), new Vector3(s * 1.4f, s, s), a * 3f, 0.6f, st * 0.95f); }
                return m;
            } });
            for (int i = 0; i <= 7; i++) { Solid(f + new Vector3(-7 + 2f * i, 1.2f, -4), 1.1f); Solid(f + new Vector3(-7 + 2f * i, 1.2f, 4), 1.1f); }
            for (int i = 1; i < 4; i++) { Solid(f + new Vector3(-7, 1.4f, -4 + 2f * i), 1.1f); Solid(f + new Vector3(7, 1.1f, -4 + 2f * i), 1.0f); }
            ExtraPerches.Add(new Perch { Position = f + new Vector3(-7, 5.2f, 0), Yaw = 1.5f, High = true });
        }

        /// <summary>First view: lavender rows with the mill on its hill behind them.</summary>
        protected override void ChooseSpawn() { PlayerSpawn = new Vector3(158f, GetHeight(158f, 11.5f), 11.5f); }

        // ---- lavender hedges: one long cushion per row, silver-green below and violet on top; the plants of the ground cover stand on them near the camera
        readonly List<Mesh> _rows = new List<Mesh>(); Material _rowMat;
        bool _photoRows;     // Super / Extreme: colours and uneven cut rows, render only
        MeshData Rows(float x0, float z0, float size)
        {
            var m = new MeshData(); const float st = 2.4f; int nx = (int)(size / st); int r0 = (int)Math.Ceiling(z0 / RowGap - 0.5f), r1 = (int)Math.Ceiling((z0 + size) / RowGap - 0.5f);
            float[] off = { -0.64f, -0.46f, 0f, 0.46f, 0.64f }, up = { -0.06f, 0.30f, 0.47f, 0.30f, -0.06f };
            for (int r = r0; r < r1; r++)
            {
                float zc = (r + 0.5f) * RowGap; int prev = -1;
                for (int i = 0; i <= nx; i++)
                {
                    float x = x0 + i * size / nx; if (Lav(x, zc, false) <= 0f) { prev = -1; continue; }
                    int k, id; float a, e; Field(x, zc, out k, out a, out e, out id); bool cut = Harvested(id); float h1 = Shapes.H(r, (int)(x * 5f)), tone = 0.80f + 0.4f * Shapes.H(r, id), tall = (cut ? 0.55f : 0.86f + 0.34f * h1) * (h1 < 0.02f ? 0.3f : 1f), wide = 0.86f + 0.26f * Shapes.H((int)(x * 5f), r + 9), greener = cut ? 1f : C01(0.10f + 0.50f * _nB.Fbm(x / 19f, zc / 9f, 2) + 0.35f * (Shapes.H(id, 41) - 0.5f)); int first = m.VertexCount;
                    if (_photoRows && cut) { tall *= 0.45f + 0.95f * Shapes.H((int)(x * 5f), r + 27); wide *= 0.62f + 0.55f * Shapes.H((int)(x * 5f), r + 51); }
                    Vector3 low = new Vector3(0.17f, 0.19f, 0.12f), side = new Vector3(0.42f, 0.48f, 0.30f), top = Vector3.Lerp(new Vector3(0.50f, 0.38f, 0.78f), cut ? new Vector3(0.50f, 0.52f, 0.34f) : new Vector3(0.40f, 0.42f, 0.36f), greener);
                    for (int j = 0; j < 5; j++)
                    {
                        float z = zc + off[j] * wide + 0.10f * (h1 - 0.5f); Vector3 c = (j == 2 ? top : j == 1 || j == 3 ? Vector3.Lerp(side, top, 0.38f) : low) * tone;
                        if (_photoRows) c *= cut ? new Vector3(0.66f, 0.74f, 0.52f) : new Vector3(0.97f, 0.86f, 0.99f);
                        m.AddVertex(new Vector3(x, GetHeight(x, z) + up[j] * tall, z), Vector3.Normalize(new Vector3(0.5f * (Shapes.H(r + 3, (int)(x * 5f)) - 0.5f), j == 2 ? 1f : 0.55f, off[j] * 1.5f)), new Vector2(x, zc + off[j] * 1.5f) * 0.55f, new Vector4(c, 1));
                    }
                    if (prev >= 0) for (int j = 0; j < 4; j++) { m.AddTriangle(prev + j, prev + j + 1, first + j + 1); m.AddTriangle(prev + j, first + j + 1, first + j); }
                    prev = first;
                }
            }
            return m;
        }
        public override void LoadGraphics(BirdEngine.Core.Engine engine)
        {
            if (_rowMat != null) return; base.LoadGraphics(engine); Func<string, bool, Texture2D> tex = (n, srgb) => engine.Assets.OptionalTexture("nature/models/ground/lavender_" + n + ".jpg", true, false);
            _rowMat = new Material { Kind = MaterialKind.Lit, Albedo = tex("albedo", true), Normal = tex("normal", false), Orm = tex("orm", false), Roughness = 0.9f, CastShadows = false };
            // past the plants of the ground cover these cushions are the field: the violet of the flowers, not the grey of the scan's stems
            _photoRows = engine.Renderer != null && engine.Renderer.SuperDetail;
            const float size = 192f; for (float z = -HalfZ - 60; z < HalfZ + 60; z += size) for (float x = -HalfX - 60; x < HalfX + 60; x += size) { var d = Rows(x, z, size); if (d.VertexCount > 0) _rows.Add(new Mesh(engine.GL, d)); }
        }
        public override void Dispose() { foreach (var m in _rows) m.Dispose(); _rows.Clear(); base.Dispose(); }

        Prefab _sails; float _millBase;
        protected override void SetupKit(NatureKit kit, List<CoverLayer> cover)
        {
            _sails = kit.Get("windmill_sails"); _millBase = GetHeight(Mill.X, Mill.Y) - 0.1f * MillScale;
            KitSets[(int)PT.GiantOak] = Any(kit, new[] { "windmill" }); KitSets[(int)PT.GiantPine] = Any(kit, new[] { "cypress_a", "cypress_b" }); KitSets[(int)PT.MossyLog] = Any(kit, new[] { "wall_a", "wall_b" });
            KitSets[(int)PT.Oak] = Any(kit, new[] { "oak_a", "oak_b" }); KitSets[(int)PT.Pine] = Any(kit, new[] { "pine_a", "pine_b" }); KitSets[(int)PT.SnowRock] = Any(kit, new[] { "limestone_cliff_a", "limestone_cliff_b" }); KitSets[(int)PT.Boulder] = Any(kit, new[] { "limestone_boulder_a", "limestone_boulder_b" }); KitSets[(int)PT.Bush] = Any(kit, new[] { "bush_a", "bush_c" }); KitSets[(int)PT.Berry] = Any(kit, new[] { "berry_a" });
            Func<float, float, float, float> patch = (x, z, s) => _nB.Sample(x / s + s, z / s);
            Func<float, float, float> grass = (x, z) => LaneD(x, z) < 3f || GetNormal(x, z).Y < 0.78f || Shapes.Dist(x, z, Mill.X, Mill.Y) < 5f || Wet(x, z, 0.5f) || Lav(x, z, false) > 0 ? 0f : 1f;
            SlopeTrees = new[] { "oak_a", "pine_a", "oak_b" }; TreeLine = 170f;
            Func<float, float, bool> stub = (x, z) => { int k, id; float r, e; Field(x, z, out k, out r, out e, out id); return k == 1; };
            cover.Add(new CoverLayer { Prefabs = Tinted(Any(kit, new[] { "lavender_a" }), new Vector4(1.04f, 1.12f, 0.92f, 1)), Spacing = kit.Lush ? 0.41f : 0.50f, Distance = kit.Lush ? 64f : 75f, ScaleMin = .95f, ScaleMax = 1.4f, Align = .5f, Density = (x, z) => Lav(x, z, true) });
            // meadows and field margins in real grass, brambles on the banks and under the oaks
            Turf(kit, cover, false, Vector4.One, 1f, .68f, (x, z) => grass(x, z) * (stub(x, z) ? .12f : C01(1f + .4f * patch(x, z, 7f))));
            Turf(kit, cover, true, Vector4.One, 1f, .95f, (x, z) => grass(x, z) * (stub(x, z) ? .95f : C01(.3f + .8f * patch(x, z, 12f))));
            Thicket(kit, cover, "bush_a", "bramble_a", "sapling_a", Vector4.One, .8f, grass, (x, z) => .75f * Wild(x, z) + .3f * S(5f, 2f, Edge(x, z)));
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_golden_tall_a" }), Spacing = 1.5f, Distance = 60f, Density = (x, z) => grass(x, z) * (stub(x, z) ? .75f : C01(.15f + .7f * patch(x, z, 13f))) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "dandelion_a" }), Spacing = 1.8f, Distance = 28f, Density = (x, z) => grass(x, z) * .6f * S(.0f, .4f, patch(x, z, 15f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "stone_a" }), Spacing = 2.3f, Distance = 34f, KeepClear = false, Thin = false, ScaleMin = .2f, ScaleMax = .8f, Density = (x, z) => LaneD(x, z) < 4.5f ? .45f : .05f });
        }

        public override void Render(SceneRenderer r, Camera camera, float time)
        {
            base.Render(r, camera, time); if (r != null && camera != null) foreach (var row in _rows) r.Draw(row, _rowMat, Matrix4x4.Identity);
            if (_sails == null || r == null || camera == null) return;
            var m = Matrix4x4.CreateRotationZ(time * 0.55f) * Matrix4x4.CreateTranslation(0, 9.6f, 3.05f) * Matrix4x4.CreateScale(MillScale) * Matrix4x4.CreateRotationY(MillYaw) * Matrix4x4.CreateTranslation(Mill.X, _millBase, Mill.Y);
            float d = Vector3.Distance(camera.Position, new Vector3(Mill.X, _millBase, Mill.Y)); if (d > camera.Far) return;
            foreach (var p in _sails.Lods[Math.Min(_sails.Lods.Length - 1, d < 60f ? 0 : d < 150f ? 1 : 2)].Parts) r.Draw(p.Mesh, p.Material, m);
        }
        public override void SetupAir(Lighting l) { l.HazeTint = new Vector3(1.02f, 0.98f, 1.0f); l.FogDensity *= 0.6f; l.CloudCoverage = 0.4f; }
        protected override Vector3 MinimapTint(float x, float z, Vector3 c) { return LaneD(x, z) < 3.5f ? new Vector3(0.85f, 0.80f, 0.68f) : Lav(x, z, false) > 0 ? new Vector3(0.52f, 0.40f, 0.72f) : new Vector3(0.58f, 0.62f, 0.34f); }
    }
}
