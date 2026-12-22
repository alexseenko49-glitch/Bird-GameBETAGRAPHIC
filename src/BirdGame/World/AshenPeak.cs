using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.Content.Environment;

namespace BirdGame.World
{
    /// <summary>
    /// ASHEN PEAK: a 200 m volcano with a breached crater and a lava lake; two lava streams run down to a cooling field, gullies in the ash, basalt walls with
    /// columns, a belt of burnt forest and green pockets the flows spared. Lava is a hazard (GetHazard), not water.
    /// </summary>
    public sealed class AshenPeak : SceneryWorld
    {
        public const string Id = "ashen_peak"; public const float HalfX = 640f, HalfZ = 470f;
        const float Px = 130f, Pz = -20f, Top = 245f, CraterR = 40f, Reach = 390f; float _lakeY;

        public AshenPeak(int seed = 6061) : base(Id, seed, HalfX, HalfZ, 200f)
        {
            PondScatter = new Vector3(0.02f, 0.06f, 0.05f); Home = new Vector2(-420, 150); MainRegion = Region.Volcanic; Generate(); AddLava();
        }

        static float Sin(float a) { return (float)Math.Sin(a); }
        static float Wrap(float a) { while (a > 3.14159265f) a -= 6.2831853f; while (a < -3.14159265f) a += 6.2831853f; return a; }
        static void Polar(float x, float z, out float r, out float a) { float dx = x - Px, dz = z - Pz; r = (float)Math.Sqrt(dx * dx + dz * dz); a = (float)Math.Atan2(dz, dx); }

        /// <summary>Lava stream i: angle of its centre at distance r from the summit, half width there, last r.</summary>
        static float FlowA(int i, float r) { return i == 0 ? 2.72f + 0.20f * Sin(r / 47f) + 0.10f * Sin(r / 19f) + r * 0.0006f : 1.72f + 0.17f * Sin(r / 41f + 2f) + 0.09f * Sin(r / 17f + 1f) - r * 0.0004f; }
        static float FlowW(int i, float r) { float w = (i == 0 ? 5.5f : 4.2f) + 1.6f * Sin(r / 23f + i); return r > FlowEnd(i) - 60f ? w + 9f * Shapes.S(FlowEnd(i) - 60f, FlowEnd(i) - 15f, r) : w; }
        static float FlowEnd(int i) { return i == 0 ? 392f : 330f; }
        /// <summary>Metres from the edge of the nearest lava stream (negative = on it).</summary>
        static float FlowD(float x, float z)
        {
            float r, a, best = 999f; Polar(x, z, out r, out a);
            for (int i = 0; i < 2; i++)
            {
                float e = FlowEnd(i); if (r < 26f || r > e + 60f) continue;
                float d = Math.Abs(Wrap(a - FlowA(i, Math.Min(r, e)))) * r - FlowW(i, Math.Min(r, e));
                if (r > e) d = (float)Math.Sqrt(Math.Max(0, d) * Math.Max(0, d) + (r - e) * (r - e));
                best = Math.Min(best, d);
            }
            return best;
        }

        float Cone(float r, float a)
        {
            // concave flanks: steep near the top; gullies widen downhill
            float t = Shapes.C01(1f - r / Reach), h = Top * (0.42f * t * t * t + 0.40f * t * t + 0.18f * t), g = _nC.Ridged(a * 5.2f + 11f, r / 260f, 3) * 0.7f + 0.3f * _nC.Ridged(a * 11f, r / 120f + 4f, 2);
            h -= (7f + 6f * t) * g * S(CraterR + 6f, 110f, r) * S(Reach, 230f, r);
            // rim breached where the streams leave
            float breach = S(0.30f, 0.06f, Math.Abs(Wrap(a - FlowA(0, 50f)))) * 17f + S(0.22f, 0.05f, Math.Abs(Wrap(a - FlowA(1, 50f)))) * 11f, rim = Top * 0.755f + 5f * _nA.Sample((float)Math.Cos(a) * 2f, (float)Math.Sin(a) * 2f) - breach + 19f * (_nC.Ridged((float)Math.Cos(a) * 1.5f + r / 90f, (float)Math.Sin(a) * 1.5f, 4) - 0.55f) - 9f * S(0.1f, 0.5f, _nA.Sample((float)Math.Cos(a) * 1.2f + 6f, (float)Math.Sin(a) * 1.2f));
            if (r < CraterR + 14f)
            {
                float inner = Shapes.Lerp(Top * 0.755f - 44f, rim, Shapes.Terrace((r - 22f) / 20f, 2, 0.3f, 0.25f));
                h = r < CraterR ? inner : Shapes.Lerp(Math.Min(h, rim), h, S(CraterR, CraterR + 14f, r));
            }
            return h;
        }

        protected override float BaseHeight(float x, float z)
        {
            float r, a; Polar(x, z, out r, out a); float rough = _nB.Fbm(x / 21f, z / 21f, 3), h = 14f + 9f * _nA.Fbm(x / 170f, z / 170f, 3) + 1.4f * rough;
            if (r < Reach) h = Shapes.Lerp(h, 15f, S(Reach, 300f, r)) + Cone(r, a);
            // old flows: rubbly tongues with steep fronts, and basalt escarpments with columns
            float tongue = S(0.10f, 0.16f, _nG.Fbm(x / 95f + 7f, z / 95f, 3)) * S(95f, 150f, r); h += tongue * (4.5f + 2.2f * rough);
            float bl, esc = x + 200f + 34f * Sin(z / 71f) + 12f * _nWarp.Fbm(x / 37f, z / 37f, 2), side = Shapes.Crag(-esc, x, z, 9f, Seed, out bl); h += (17f + 6f * bl) * side * S(-330f, -258f, x) * S(-100f, -150f, z);
            float side2 = Shapes.Crag(z - 300f - 26f * Sin(x / 83f + 1f), x, z, 8f, Seed + 3, out bl); h += (15f + 7f * bl) * side2 * S(-210f, -140f, x);
            // parasitic cone
            float q = Shapes.Dist(x, z, 440f, 215f); if (q < 95f) h += 42f * (float)Math.Pow(1f - q / 95f, 1.25f) - 20f * S(24f, 6f, q);
            float o = Math.Max(Math.Abs(x) - HalfX + 70f, Math.Abs(z) - HalfZ + 70f); if (o > 0) h += (float)Math.Pow(Math.Min(1.4f, o / 260f), 1.5f) * (60f + 90f * _nC.Ridged(x / 230f, z / 230f, 4));
            return h;
        }

        protected override float ExtraCarve(float x, float z, float h)
        {
            h = Pad(h, _padY, x, z, Home, 88f, 50f, 0.25f);
            float d = FlowD(x, z);
            if (d < 14f && Shapes.Dist(x, z, Px, Pz) > 30f) 
            {
                // channel cut to the level of the lava, levees beside it
                float r, a; Polar(x, z, out r, out a); float y = FlowY(x, z, r, a); h = d < 0.5f ? y - 1.3f : Shapes.Lerp(Math.Max(y + 0.7f, Math.Min(h, y + 2.2f)), h, S(0.5f, 14f, d));
            }
            return h;
        }
        /// <summary>Lava level of the nearest stream at distance r from the summit (falls all the way down).</summary>
        float FlowY(float x, float z, float r, float a) { int i = Math.Abs(Wrap(a - FlowA(0, r))) < Math.Abs(Wrap(a - FlowA(1, r))) ? 0 : 1; float f = Math.Min(r, FlowEnd(i) + 3f) / 2f; int k = Math.Min(_fy[i].Length - 2, (int)f); return Shapes.Lerp(_fy[i][k], _fy[i][k + 1], Math.Min(1f, f - k)); }
        readonly float[][] _fy = new float[2][];
        float _padY;
        protected override void PlaceLakes(Rng rng)
        {
            for (int i = 0; i < 2; i++)
            {
                _fy[i] = new float[202]; float low = Top * 0.755f - 44f + 3.2f;
                for (int k = 0; k < 202; k++) { float r = k * 2f, a = FlowA(i, r); if (r > 40f && r < FlowEnd(i) + 5f) low = Math.Min(low, BaseHeight(Px + (float)Math.Cos(a) * r, Pz + (float)Math.Sin(a) * r) - 0.8f); _fy[i][k] = low; }
            }
            _padY = BaseHeight(Home.X, Home.Y); AddLake(-215, 205, 20f, 1.8f, false, rng); AddLake(-520, -150, 26f, 2f, false, rng); AddLake(470, -300, 18f, 1.8f, false, rng); }

        public override bool GetHazard(float x, float z, out float y)
        {
            float r = Shapes.Dist(x, z, Px, Pz); if (r < 28f && GetHeight(x, z) < _lakeY) { y = _lakeY; return true; }
            if (FlowD(x, z) < 0f) { y = GetHeight(x, z) + 1.3f; return true; }
            y = 0; return false;
        }
        protected override bool Calm(float x, float z) { return FlowD(x, z) > 5f && Shapes.Dist(x, z, Px, Pz) > CraterR + 6f; }

        void AddLava()
        {
            _lakeY = Top * 0.755f - 44f + 3.2f; float ly = _lakeY;
            Func<float, Material> lava = sp => new Material { Kind = MaterialKind.Lava, FlowSpeed = sp, Emissive = new Vector3(2.1f, 1.9f, 1.8f), CastShadows = false };
            Landmarks.Add(new Landmark { Mat = lava(0.10f), Build = () =>
            {
                var m = new MeshData(); int c = m.AddVertex(new Vector3(Px, ly, Pz), Vector3.UnitY, Vector2.Zero, Vector4.One); const int n = 40;
                for (int k = 1; k <= 3; k++) for (int i = 0; i <= n; i++)
                {
                    float a = i * 6.2831853f / n, r = 11f * k; var o = new Vector2((float)Math.Cos(a) * r, (float)Math.Sin(a) * r); m.AddVertex(new Vector3(Px + o.X, ly, Pz + o.Y), Vector3.UnitY, o, Vector4.One);
                }
                for (int i = 0; i < n; i++)
                {
                    m.AddTriangle(c, c + 2 + i, c + 1 + i);
                    for (int k = 0; k < 2; k++) { int p = c + 1 + k * (n + 1) + i, q = p + n + 1; m.AddTriangle(p, q + 1, q); m.AddTriangle(p, p + 1, q + 1); }
                }
                return m;
            } });
            for (int fl = 0; fl < 2; fl++)
            {
                int f = fl;
                Landmarks.Add(new Landmark { Mat = lava(f == 0 ? 0.55f : 0.4f), Build = () =>
                {
                    var m = new MeshData(); float v = 0; Vector3 last = Vector3.Zero; int prev = -1; const int w = 6; float low = float.MaxValue;
                    for (float r = 27f; r <= FlowEnd(f) + 4f; r += 2.2f)
                    {
                        float a = FlowA(f, r), a2 = FlowA(f, r + 1f), hw = FlowW(f, r) + 1.2f;
                        Vector3 c = new Vector3(Px + (float)Math.Cos(a) * r, 0, Pz + (float)Math.Sin(a) * r), t = Vector3.Normalize(new Vector3(Px + (float)Math.Cos(a2) * (r + 1f), 0, Pz + (float)Math.Sin(a2) * (r + 1f)) - c), sd = new Vector3(-t.Z, 0, t.X);
                        low = Math.Min(low, FlowY(c.X, c.Z, r, a)); c.Y = low;
                        if (prev >= 0) v += Vector3.Distance(c, last); last = c; int first = m.VertexCount;
                        for (int k = 0; k <= w; k++) { float s = (float)k / w * 2 - 1; Vector3 p = c + sd * (s * hw); p.Y -= 0.35f * s * s; m.AddVertex(p, Vector3.UnitY, new Vector2(s * hw, v), Vector4.One); }
                        if (prev >= 0) for (int k = 0; k < w; k++) { m.AddTriangle(prev + k, prev + k + 1, first + k + 1); m.AddTriangle(prev + k, first + k + 1, first + k); }
                        prev = first;
                    }
                    Shapes.Smooth(m, 0); for (int i = 0; i < m.VertexCount; i++) if (m.Normals[i].Y < 0) m.Normals[i] = -m.Normals[i];
                    return m;
                } });
            }
            Landmarks.Add(new Landmark { Mat = new Material { Kind = MaterialKind.HeatHaze, CastShadows = false }, Build = () =>
            {
                var m = new MeshData();
                Action<Vector3, float, float> quad = (p, w, hh) =>
                {
                    for (int k = 0; k < 2; k++)
                    {
                        Vector3 s = k == 0 ? Vector3.UnitX : Vector3.UnitZ; int o = m.VertexCount;
                        for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++) m.AddVertex(p + s * ((i - 1) * w) + Vector3.UnitY * (hh * j * 0.5f), k == 0 ? Vector3.UnitZ : Vector3.UnitX, new Vector2(i, j), new Vector4(1, 1, 1, i == 1 && j < 2 ? 0.8f : 0f));
                        for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++) { int a = o + j * 3 + i; m.AddQuad(a, a + 1, a + 4, a + 3); }
                    }
                };
                quad(new Vector3(Px, ly, Pz), 30f, 26f);
                for (int f = 0; f < 2; f++) for (float r = 60f; r < FlowEnd(f); r += 26f) { float a = FlowA(f, r), x = Px + (float)Math.Cos(a) * r, z = Pz + (float)Math.Sin(a) * r; quad(new Vector3(x, GetHeight(x, z) + 0.8f, z), 9f, 8f); }
                return m;
            } });
            // smoke over the crater: soft puffs that drift with the wind; steam at the end of the flows
            for (int f = 0; f < (Smoke ? 3 : 0); f++)
            {
                bool ash = f == 0; float e = ash ? 0f : FlowEnd(f - 1) - 12f, a0 = ash ? 0f : FlowA(f - 1, e); int seed = Seed + 60 + f;
                Vector3 vent = ash ? new Vector3(Px, _lakeY + 2f, Pz) : new Vector3(Px + (float)Math.Cos(a0) * e, FlowY(0, 0, e, a0) + 0.5f, Pz + (float)Math.Sin(a0) * e);
                var mat = ash
                    ? new Material { Kind = MaterialKind.Smoke, CastShadows = false, Tint = new Vector4(0.54f, 0.52f, 0.50f, 1f), Opacity = 0.66f, SmokeHeight = 380f, SmokeDrift = 300f, SmokePeriod = 95f, SmokeRadius = new Vector2(13f, 85f), Emissive = new Vector3(1.5f, 0.36f, 0.06f), SmokeGlowHeight = 28f }
                    : new Material { Kind = MaterialKind.Smoke, CastShadows = false, Tint = new Vector4(0.86f, 0.86f, 0.86f, 1f), Opacity = 0.30f, SmokeHeight = 34f, SmokeDrift = 20f, SmokePeriod = 16f, SmokeRadius = new Vector2(2.5f, 9f), Emissive = new Vector3(0.35f, 0.09f, 0.02f), SmokeGlowHeight = 4f };
                Landmarks.Add(new Landmark { Mat = mat, Build = () => SmokeColumn.Build(vent, ash ? 14f : 5f, ash ? 90 : 26, seed, mat) });
            }
            // basalt arches: over the lower stream and in the west, both flight gates
            float ar = 250f, aa = FlowA(0, ar); Vector2 at = new Vector2((float)Math.Cos(aa), (float)Math.Sin(aa)), ac = new Vector2(Px, Pz) + at * ar, an = new Vector2(-at.Y, at.X);
            AddArch(ac.X - an.X * 24f, ac.Y - an.Y * 24f, ac.X + an.X * 25f, ac.Y + an.Y * 25f, 17f, 8f, 3f, "rock/basalt", Seed, 1.7f);
            AddArch(-300, -70, -262, -112, 22f, 9f, -5f, "rock/basalt", Seed + 4, 2.1f);
        }

        static readonly bool Smoke = true;

        /// <summary>The crater and points along both lava flows light the rock around them (visible at dusk and at night).</summary>
        public override void Render(SceneRenderer r, Camera camera, float time)
        {
            if (r != null && camera != null)
            {
                r.AddGlow(new Vector3(Px, _lakeY + 4f, Pz), 26f, new Vector3(9f, 2.6f, 0.5f));
                for (int f = 0; f < 2; f++)
                    for (float d = 60f; d < FlowEnd(f); d += 24f) { float a = FlowA(f, d), x = Px + (float)Math.Cos(a) * d, z = Pz + (float)Math.Sin(a) * d; r.AddGlow(new Vector3(x, GetHeight(x, z) + 2f, z), 11f, new Vector3(7f, 1.9f, 0.36f)); }
            }
            base.Render(r, camera, time);
        }

        /// <summary>Green pockets that the lava spared.</summary>
        float Green(float x, float z)
        {
            float r = Shapes.Dist(x, z, Px, Pz);
            return S(0.12f, 0.30f, _nTree.Fbm(x / 120f + 5f, z / 120f, 3) + 0.22f * S(330f, 520f, r) + 0.35f * S(120f, 60f, Shapes.Dist(x, z, Home.X, Home.Y - 20f))) * S(240f, 330f, r) * S(4f, 16f, FlowD(x, z));
        }
        float Rubble(float x, float z) { return S(0.10f, 0.16f, _nG.Fbm(x / 95f + 7f, z / 95f, 3)); }
        public override Region GetRegion(float x, float z) { return Green(x, z) > 0.55f ? Region.Forest : Region.Volcanic; }
        protected override string[] Layers { get { return new[] { "volcanic_ash", "lava_rock", "rock:basalt", "kit:meadow", "kit:canopy_green", "rock:basalt" }; } }
        protected override void TuneTerrain(Material m) { m.LayerUVScale[5] = 0.075f; m.LayerUVScale[1] = 0.30f; m.LayerUVScale[4] = 0.20f; m.LayerRelief[5] = 0.12f; }
        protected override Vector4 Splat(float x, float z, float h, Vector3 n) { return new Vector4(1, 0, 0, 0); }

        protected override Vector2 SplatExtra(float x, float z, float h, Vector3 n, ref Vector4 w)
        {
            float patch = _nB.Fbm(x / 13f, z / 13f, 2), fl = FlowD(x, z), g = Green(x, z) * S(0.80f, 0.90f, n.Y), rock = S(0.82f, 0.66f, n.Y + 0.06f * patch), rub = Math.Max(S(10f, 3f, fl), Math.Max(Rubble(x, z) * 0.8f, S(-0.1f, 0.4f, patch) * 0.45f));
            float r1 = rock * (1 - g), gr = (1 - r1) * g, rest = Math.Max(0, 1 - r1 - gr), big = r1 * S(-0.35f, 0.35f, _nA.Fbm(x / 27f, z / 27f + h * 0.05f, 2));
            float moss = gr * Beyond(x, z), cold = 0f;
            w = new Vector4((rest - cold) * (1 - rub), (rest - cold) * rub, r1 - big, gr - moss); return new Vector2(moss + cold, big);
        }

        protected override void Populate()
        {
            Func<float, float, float> r = (x, z) => Shapes.Dist(x, z, Px, Pz), pad = (x, z) => S(78f, 105f, Shapes.Dist(x, z, Home.X, Home.Y));
            Scatter(PT.SnowRock, 15f, 1, 6f, 0.55f, 1.35f, 0.8f, 0.05f, (x, z) => (0.75f * CliffFoot(x, z) + 0.25f * S(0.80f, 0.6f, GetNormal(x, z).Y)) * S(130f, 210f, r(x, z)));   // columns
            Scatter(PT.Boulder, 19f, 2, 3f, 0.6f, 1.7f, 0.22f, 0.5f, (x, z) => (0.08f + 0.35f * Rubble(x, z) + 0.4f * S(22f, 6f, FlowD(x, z))) * pad(x, z));
            Scatter(PT.Dead, 10f, 3, 2.2f, 0.65f, 1.15f, 0.15f, 0.72f, (x, z) => { float q = r(x, z); return 0.62f * S(215f, 260f, q) * S(520f, 400f, q) * (1 - Green(x, z)) * C01(0.55f + 1.1f * _nTree.Fbm(x / 55f, z / 55f, 2)) * pad(x, z); });
            Scatter(PT.Pine, 7.5f, 4, 2.2f, 0.7f, 1.15f, 0.12f, 0.76f, (x, z) => 0.62f * S(0.35f, 0.9f, Green(x, z)) * pad(x, z));
            Scatter(PT.Birch, 9f, 5, 2f, 0.7f, 1.05f, 0.1f, 0.8f, (x, z) => 0.36f * S(0.3f, 0.8f, Green(x, z)) * (0.12f + 0.88f * pad(x, z)));
            Scatter(PT.Rock, 8f, 6, 1.1f, 0.4f, 1.2f, 0.12f, 0.5f, (x, z) => 0.10f + 0.22f * S(18f, 5f, FlowD(x, z)));
            Scatter(PT.Bush, 8f, 7, 0f, 0.6f, 1.1f, 0.06f, 0.8f, (x, z) => 0.40f * Green(x, z) + 0.015f);
            Scatter(PT.Berry, 18f, 8, 1f, 0.8f, 1.1f, 0.05f, 0.85f, (x, z) => 0.55f * Green(x, z));
            Scatter(PT.Log, 30f, 9, 2.5f, 0.7f, 1.1f, 0.08f, 0.85f, (x, z) => 0.25f * S(560f, 420f, r(x, z)));
        }

        protected override float SlopeDensity(float x, float z, float h) { return Green(x, z); }
        protected override void SetupKit(NatureKit kit, List<CoverLayer> cover)
        {
            KitSets[(int)PT.SnowRock] = Any(kit, new[] { "basalt_columns_a", "basalt_columns_b" }); KitSets[(int)PT.Boulder] = Any(kit, new[] { "lava_boulder_a", "lava_boulder_b" }); KitSets[(int)PT.Rock] = Any(kit, new[] { "lava_boulder_b" });
            KitSets[(int)PT.Dead] = Any(kit, new[] { "burnt_a", "burnt_c" }); KitSets[(int)PT.Pine] = Any(kit, new[] { "spruce_a", "pine_b" }); KitSets[(int)PT.Birch] = Any(kit, new[] { "birch_a", "birch_c" });
            KitSets[(int)PT.Bush] = Any(kit, new[] { "bush_a", "bush_b" }); KitSets[(int)PT.Berry] = Any(kit, new[] { "berry_a" }); KitSets[(int)PT.Log] = Any(kit, new[] { "log_a" });
            Func<float, float, float> open = (x, z) => Wet(x, z, 0.5f) || !Calm(x, z) || GetNormal(x, z).Y < 0.78f ? 0f : 1f; Func<float, float, float, float> patch = (x, z, s) => _nB.Sample(x / s + s, z / s);
            SlopeTrees = new[] { "spruce_a" }; TreeLine = 190f;
            Turf(kit, cover, false, Vector4.One, 1f, .68f, (x, z) => open(x, z) * S(.25f, .7f, Green(x, z)));
            Thicket(kit, cover, "bush_a", "bramble_a", null, Vector4.One, .9f, open, (x, z) => .75f * Green(x, z));
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_green_short_a" }), Spacing = 1.0f, Distance = 48f, Density = (x, z) => open(x, z) * Green(x, z) * C01(.9f + .5f * patch(x, z, 7f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_green_tall_a" }), Spacing = 1.6f, Distance = 60f, Density = (x, z) => open(x, z) * Green(x, z) * C01(.35f + .8f * patch(x, z, 12f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "fern_a", "fern_b" }), Spacing = 2.2f, Distance = 48f, ScaleMin = .6f, Density = (x, z) => open(x, z) * .5f * Green(x, z) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_golden_short_a" }), Spacing = 2.4f, Distance = 40f, ScaleMin = .6f, Density = (x, z) => open(x, z) * (1 - Green(x, z)) * .5f * S(.1f, .5f, patch(x, z, 16f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "lava_boulder_b" }), Spacing = 1.7f, Distance = 34f, KeepClear = false, Thin = false, ScaleMin = .05f, ScaleMax = .22f, Density = (x, z) => .45f * (1 - Green(x, z)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "branch_a" }), Spacing = 3.4f, Distance = 32f, KeepClear = false, Density = (x, z) => open(x, z) * .3f });
        }

        public override float FlightCeiling { get { return 300f; } }
        public override void SetupAir(Lighting l) { l.HazeTint = new Vector3(1f, 0.85f, 0.70f); l.FogBaseHeight = 14f; l.CloudCoverage = 0.62f; }
        protected override Vector3 MinimapTint(float x, float z, Vector3 c) { float y; return GetHazard(x, z, out y) ? new Vector3(1.0f, 0.42f, 0.10f) : c; }
    }
}
