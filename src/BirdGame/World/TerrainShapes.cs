using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.Content.Environment;
using BirdGame.Gameplay;

namespace BirdGame.World
{
    /// <summary>Landforms shared by the maps: cliffs, terraces, cones, dunes, and rock meshes a heightfield cannot make (arches).</summary>
    public static class Shapes
    {
        public static float S(float a, float b, float x) { return MathX.SmoothStep(a, b, x); }
        public static float C01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        public static float Dist(float x, float z, float cx, float cz) { float dx = x - cx, dz = z - cz; return (float)Math.Sqrt(dx * dx + dz * dz); }

        /// <summary>Layered cliff: 0..1 in, 0..1 out; n steps, each a talus slope (share 'bench' of the width, rising by 'talus' of the step) and a near vertical wall.</summary>
        public static float Terrace(float t, int n, float bench, float talus)
        {
            if (t <= 0) return 0; if (t >= 1) return 1;
            float f = t * n; int i = (int)f; f -= i;
            float g = f < bench ? talus * f / bench : talus + (1f - talus) * S(bench, 1f, f);
            return (i + g) / n;
        }

        /// <summary>Broken line through (x, y) keys.</summary>
        public static float Profile(float x, float[] k)
        {
            if (x <= k[0]) return k[1];
            for (int i = 2; i < k.Length; i += 2) if (x < k[i]) return Lerp(k[i - 1], k[i + 1], (x - k[i - 2]) / (k[i] - k[i - 2]));
            return k[k.Length - 1];
        }

        /// <summary>
        /// Rock mass with a broken outline: metres inside the outline (positive) become a height 0..1. Joints cut the plan into blocks of different size, every
        /// block has its own set-back and top, so stacks, columns and buttresses never repeat. cell = block size in metres.
        /// </summary>
        public static float Crag(float inside, float x, float z, float cell, int seed, out float block)
        {
            // nearest two block centres on a jittered grid
            float gx = x / cell, gz = z / cell; int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz); float d1 = 9, d2 = 9; int bi = 0, bj = 0;
            for (int j = iz - 1; j <= iz + 1; j++) for (int i = ix - 1; i <= ix + 1; i++)
            {
                float px = i + 0.15f + 0.7f * H(i * 7 + seed, j * 13), pz = j + 0.15f + 0.7f * H(j * 17 + seed, i * 11), d = (gx - px) * (gx - px) + (gz - pz) * (gz - pz);
                if (d < d1) { d2 = d1; d1 = d; bi = i; bj = j; } else if (d < d2) d2 = d;
            }
            block = H(bi * 31 + seed, bj * 37); float joint = S(0.16f, 0.02f, (float)Math.Sqrt(d2) - (float)Math.Sqrt(d1)), back = (block - 0.35f) * cell * 0.9f, t = inside - back - joint * cell * 0.22f;
            float low = 0.34f + 0.22f * H(bj, bi + seed), wall = 0.85f + 0.3f * H(bi + 5, bj + seed);
            return low * S(0f, 2.2f, t) + (1f - low) * S(cell * 0.35f * wall, cell * 0.35f * wall + 2.4f, t) - 0.05f * joint;
        }
        public static float Crag(float inside, float x, float z, float cell, int seed) { float b; return Crag(inside, x, z, cell, seed, out b); }

        /// <summary>Dune ridge profile across the wind: long windward slope, short slip face. p = position in wave lengths, 0..1 out.</summary>
        public static float Dune(float p) { p -= (float)Math.Floor(p); return p < 0.72f ? S(0f, 0.72f, p) : 1f - S(0.72f, 1f, p); }

        /// <summary>Deterministic hash 0..1.</summary>
        public static float H(int a, int b)
        {
            uint h = (uint)a * 73856093u ^ (uint)b * 19349663u; h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16; return (h & 0xFFFFFF) / 16777216f;
        }

        /// <summary>
        /// Natural rock arch: a tube along a path with an uneven, layered surface (hard bands stand out, soft ones are worn back). UVs in metres.
        /// radius(u) = half thickness; flat = height / width of the section.
        /// </summary>
        public static MeshData RockTube(IList<Vector3> path, Func<float, float> radius, float flat, float rough, float band, int seed, int sides = 22)
        {
            var m = new MeshData(); var nz = new Noise(seed); int n = path.Count; Vector3 ab = path[n - 1] - path[0], ah = Vector3.Normalize(new Vector3(ab.X, 0, ab.Z)), ac = new Vector3(-ah.Z, 0, ah.X);
            for (int i = 0; i < n; i++)
            {
                Vector3 t = Vector3.Normalize(path[Math.Min(n - 1, i + 1)] - path[Math.Max(0, i - 1)]);
                Vector3 side = ac, up = Vector3.Normalize(Vector3.Cross(ac, t));
                float r = radius((float)i / (n - 1));
                for (int j = 0; j <= sides; j++)
                {
                    float a = (j % sides) * 6.2831853f / sides, c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                    // squarish section: joints break sandstone into blocks
                    float q = 1f / (float)Math.Pow(Math.Pow(Math.Abs(c), 3.2) + Math.Pow(Math.Abs(s), 3.2), 1 / 3.2);
                    Vector3 d = side * c + up * (s * flat), p = path[i] + d * (r * q);
                    float w = nz.Fbm(p.X * 0.13f + p.Y * 0.21f, p.Z * 0.13f + p.Y * 0.17f, 4), strata = (float)Math.Sin(p.Y * 6.2831853f / band + 2.5f * nz.Sample(p.X * 0.03f, p.Z * 0.03f));
                    p += Vector3.Normalize(side * c + up * s) * r * (rough * w + 0.06f * Math.Sign(strata) * Math.Min(1f, Math.Abs(strata) * 2.2f));
                    m.AddVertex(p, Vector3.UnitY, new Vector2(Vector3.Dot(p, ah) + 0.5f * Vector3.Dot(p, ac), -p.Y + 0.35f * Vector3.Dot(p, ac)) * 0.13f, Vector4.One);
                }
            }
            for (int i = 0; i < n - 1; i++) for (int j = 0; j < sides; j++) { int a = i * (sides + 1) + j, b = a + sides + 1; m.AddTriangle(a, b + 1, b); m.AddTriangle(a, a + 1, b + 1); }
            Smooth(m, sides + 1);
            return BoxMapped(m, 0.13f);
        }

        /// <summary>Splits the triangles and maps each along its dominant axis: level beds on walls, no stretching on top; smooth normals stay.</summary>
        public static MeshData BoxMapped(MeshData s, float uv)
        {
            var m = new MeshData();
            for (int i = 0; i < s.Indices.Count; i += 3)
            {
                int a = (int)s.Indices[i], b = (int)s.Indices[i + 1], c = (int)s.Indices[i + 2]; var f = Vector3.Cross(s.Positions[b] - s.Positions[a], s.Positions[c] - s.Positions[a]); float x = Math.Abs(f.X), y = Math.Abs(f.Y), z = Math.Abs(f.Z);
                foreach (int k in new[] { a, b, c }) { Vector3 p = s.Positions[k]; m.AddVertex(p, s.Normals[k], (y > x && y > z ? new Vector2(p.X, p.Z) : x > z ? new Vector2(p.Z, -p.Y) : new Vector2(p.X, -p.Y)) * uv, s.Colors[k]); }
                int v = m.VertexCount - 3; m.AddTriangle(v, v + 1, v + 2);
            }
            return m;
        }

        /// <summary>Recomputes smooth normals pointing away from the tube axis; seam = row length whose first and last vertex coincide (0 = none).</summary>
        public static void Smooth(MeshData m, int seam)
        {
            var acc = new Vector3[m.VertexCount];
            for (int i = 0; i < m.Indices.Count; i += 3)
            {
                int a = (int)m.Indices[i], b = (int)m.Indices[i + 1], c = (int)m.Indices[i + 2]; var f = Vector3.Cross(m.Positions[b] - m.Positions[a], m.Positions[c] - m.Positions[a]);
                acc[a] += f; acc[b] += f; acc[c] += f;
            }
            if (seam > 1) for (int i = 0; i + seam <= acc.Length; i += seam) { acc[i] += acc[i + seam - 1]; acc[i + seam - 1] = acc[i]; }
            for (int i = 0; i < acc.Length; i++) { float l = acc[i].Length(); m.Normals[i] = l > 1e-9f ? acc[i] / l : Vector3.UnitY; }
        }

        /// <summary>Box with UVs in metres; local axes from yaw.</summary>
        public static void Box(MeshData m, Vector3 center, Vector3 half, float yaw, float uv, Vector4 color)
        {
            float c = (float)Math.Cos(yaw), s = (float)Math.Sin(yaw); Vector3 ax = new Vector3(c, 0, -s), ay = Vector3.UnitY, az = new Vector3(s, 0, c);
            Vector3[] n = { ax, -ax, ay, -ay, az, -az }, u = { -az, az, ax, ax, ax, -ax }, v = { ay, ay, -az, az, ay, ay };
            float[] hn = { half.X, half.X, half.Y, half.Y, half.Z, half.Z }, hu = { half.Z, half.Z, half.X, half.X, half.X, half.X }, hv = { half.Y, half.Y, half.Z, half.Z, half.Y, half.Y };
            for (int f = 0; f < 6; f++)
            {
                Vector3 o = center + n[f] * hn[f]; int i0 = m.VertexCount;
                for (int k = 0; k < 4; k++) { float a = k == 0 || k == 3 ? -1 : 1, b = k < 2 ? -1 : 1; m.AddVertex(o + u[f] * (a * hu[f]) + v[f] * (b * hv[f]), n[f], new Vector2(a * hu[f] * uv + center.X * uv, -b * hv[f] * uv + center.Y * uv), color); }
                var fn = Vector3.Cross(m.Positions[i0 + 1] - m.Positions[i0], m.Positions[i0 + 2] - m.Positions[i0]);
                if (Vector3.Dot(fn, n[f]) > 0) { m.AddTriangle(i0, i0 + 1, i0 + 2); m.AddTriangle(i0, i0 + 2, i0 + 3); } else { m.AddTriangle(i0, i0 + 2, i0 + 1); m.AddTriangle(i0, i0 + 3, i0 + 2); }
            }
        }

        /// <summary>Surface of revolution around +Y: profile of (radius, height) points, smooth sides. UVs in metres * uv.</summary>
        public static void Lathe(MeshData m, Vector3 foot, IList<Vector2> profile, int sides, float uv, Func<float, float, Vector4> color)
        {
            int i0 = m.VertexCount; float v = 0;
            for (int i = 0; i < profile.Count; i++)
            {
                if (i > 0) v += Vector2.Distance(profile[i], profile[i - 1]);
                Vector2 t = profile[Math.Min(profile.Count - 1, i + 1)] - profile[Math.Max(0, i - 1)];
                for (int j = 0; j <= sides; j++)
                {
                    float a = j * 6.2831853f / sides, c = (float)Math.Cos(a), s = (float)Math.Sin(a); Vector3 n = new Vector3(c * t.Y, -t.X, s * t.Y); n = n.LengthSquared() > 1e-9f ? Vector3.Normalize(n) : Vector3.UnitY;
                    m.AddVertex(foot + new Vector3(c * profile[i].X, profile[i].Y, s * profile[i].X), n, new Vector2(a * Math.Max(1f, profile[0].X) * uv, v * uv), color(profile[i].Y, (float)j / sides));
                }
            }
            for (int i = 0; i < profile.Count - 1; i++) for (int j = 0; j < sides; j++) { int a = i0 + i * (sides + 1) + j, b = a + sides + 1; m.AddTriangle(a, b, b + 1); m.AddTriangle(a, b + 1, a + 1); }
        }
    }

    /// <summary>
    /// Base of the 0.5 maps: a procedural map with an optional sea, landmark meshes (arches, lighthouse, pier...) with sphere colliders, its own
    /// air, and default spawn, nests and items that follow the rules of its regions. Subclasses give the terrain, the plants and the landmarks.
    /// </summary>
    public abstract class SceneryWorld : ProceduralWorld
    {
        protected SceneryWorld(string id, int seed, float hx, float hz, float margin) : base(id, seed, hx, hz, margin) { }

        /// <summary>Mean sea level; NaN = no sea.</summary>
        protected float SeaLevel = float.NaN;
        protected float SeaWaves = 0.9f, SeaAbsorb = 1f;
        protected Vector3 SeaScatter = new Vector3(0.006f, 0.035f, 0.05f);
        protected bool HasSea { get { return !float.IsNaN(SeaLevel); } }

        /// <summary>Middle of the flat dry ground every map has: arena and first nest.</summary>
        protected Vector2 Home;
        protected Region MainRegion;

        // ------------------------------------------------------------------ landmarks
        protected sealed class Landmark { public Func<MeshData> Build; public string Look; public Vector4 Tint = Vector4.One; public float Rough = 0.9f; public Vector3 Glow; public bool TwoSided; public Material Mat; }
        /// <summary>Meshes built on load; Look = texture set, e.g. "rock/red_sandstone" or "bark/oak" ("" = plain colour).</summary>
        protected readonly List<Landmark> Landmarks = new List<Landmark>();
        struct Ball { public Vector3 C; public float R; }
        readonly List<Ball> _balls = new List<Ball>();
        protected readonly List<Perch> ExtraPerches = new List<Perch>();
        readonly List<Mesh> _lmMesh = new List<Mesh>(); readonly List<Material> _lmMat = new List<Material>();

        protected void Solid(Vector3 c, float r) { _balls.Add(new Ball { C = c, R = r }); }
        protected void SolidPillar(Vector3 foot, float r, float height) { for (float y = r * 0.6f; y < height; y += r * 0.9f) Solid(foot + Vector3.UnitY * y, r); }

        /// <summary>An arch between two feet on the ground: collision along it, perches on top.</summary>
        protected void AddArch(float x0, float z0, float x1, float z1, float rise, float thick, float skew, string look, int seed, float band = 3.2f)
        {
            Vector3 a = new Vector3(x0, GetHeight(x0, z0) - thick * 0.7f, z0), b = new Vector3(x1, GetHeight(x1, z1) - thick * 0.7f, z1); float top = Math.Max(a.Y, b.Y) + rise; const int n = 40;
            Vector3 ab = b - a, across = Vector3.Normalize(new Vector3(-ab.Z, 0, ab.X)); var path = new List<Vector3>();
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n, h = 1f - (float)Math.Pow(Math.Abs(2 * t - 1), 2.6f), s = 0.5f - 0.5f * (float)Math.Cos(t * Math.PI);
                s = t + (s - t) * 0.55f; Vector3 p = a + ab * s; p.Y = Shapes.Lerp(Shapes.Lerp(a.Y, b.Y, t), top - thick * 0.5f, h); p += across * (skew * (float)Math.Sin(t * Math.PI * 1.6f)); path.Add(p);
            }
            Func<float, float> rad = u => thick * (0.5f + 0.42f * (float)Math.Pow(Math.Abs(2 * u - 1), 1.7f) + 0.06f * (float)Math.Sin(u * 17f + seed));
            for (int i = 0; i <= n; i += 2) Solid(path[i], rad((float)i / n) * 0.95f);
            for (int i = n / 2 - 6; i <= n / 2 + 6; i += 6) ExtraPerches.Add(new Perch { Position = path[i] + Vector3.UnitY * rad((float)i / n) * 1.02f, Yaw = i, High = true });
            Landmarks.Add(new Landmark { Look = look, Build = () => Shapes.RockTube(path, rad, 1.12f, 0.34f, band, seed) });
        }

        public override bool ResolveCollision(ref Vector3 position, float radius)
        {
            bool hit = base.ResolveCollision(ref position, radius);
            for (int i = 0; i < _balls.Count; i++)
            {
                var b = _balls[i]; Vector3 d = position - b.C; float m = b.R + radius, l2 = d.LengthSquared(); if (l2 >= m * m) continue;
                float l = (float)Math.Sqrt(l2); position = l > 1e-3f ? b.C + d * (m / l) : b.C + Vector3.UnitY * m; hit = true;
            }
            return hit;
        }

        // ------------------------------------------------------------------ water
        public override bool GetWater(float x, float z, out float waterHeight, out bool frozen)
        {
            if (base.GetWater(x, z, out waterHeight, out frozen)) return true;
            if (HasSea && GetHeight(x, z) < SeaLevel) { waterHeight = SeaLevel; return true; }
            return false;
        }

        protected bool Wet(float x, float z, float margin)
        {
            if (HasSea && GetHeight(x, z) < SeaLevel + margin * 0.12f) return true;
            int li; return LakeQ(x, z, out li) < 1f + margin * 0.02f || StreamDist(x, z) < margin;
        }

        // ------------------------------------------------------------------ defaults
        protected override void PlaceLakes(Rng rng) { }

        protected override void ChooseSpawn()
        {
            Vector3 best = new Vector3(Home.X, 0, Home.Y); float score = float.MaxValue;
            for (int k = 0; k < 144; k++)
            {
                float x = Home.X + (k % 12 - 5.5f) * 5f, z = Home.Y + (k / 12 - 5.5f) * 5f; if (Wet(x, z, 12f)) continue;
                float s = (1f - GetNormal(x, z).Y) * 100f + Shapes.Dist(x, z, Home.X, Home.Y) * 0.02f; if (s < score) { score = s; best = new Vector3(x, 0, z); }
            }
            best.Y = GetHeight(best.X, best.Z); PlayerSpawn = best;
        }

        protected override void PlanNests(Rng rng)
        {
            var s = PlayerSpawn;
            _nestPlan.Add(new NestPlan { Inst = -1, Ground = new Vector3(s.X + 2.4f, 0, s.Z + 1.3f), Region = GetRegion(s.X, s.Z) });
            for (int i = 0; i < 8; i++)
                for (int t = 0; t < 60; t++)
                {
                    float x = rng.Range(-HalfSizeX + 60, HalfSizeX - 60), z = rng.Range(-HalfSizeZ + 60, HalfSizeZ - 60);
                    if (Wet(x, z, 14f) || GetNormal(x, z).Y < 0.92f || GetRegion(x, z) != MainRegion || !Calm(x, z)) continue;
                    _nestPlan.Add(new NestPlan { Inst = -1, Ground = new Vector3(x, 0, z), Region = MainRegion }); break;
                }
        }

        /// <summary>False where nothing should lie or nest (lava).</summary>
        protected virtual bool Calm(float x, float z) { return true; }

        protected override void BuildResources(Rng rng)
        {
            Jitter(30f, 40, -HalfSizeX + 15, HalfSizeX - 15, -HalfSizeZ + 15, HalfSizeZ - 15, (x, z, h) =>
            {
                if (Wet(x, z, 3f) || GetNormal(x, z).Y < 0.86f || !Calm(x, z)) return;
                float r = U(h, 2); var kinds = RegionRules.Get(GetRegion(x, z)).Resources; int k = r < 0.17f ? 0 : r < 0.27f ? 1 : r < 0.33f ? 2 : r < 0.37f ? 3 : -1;
                if (k < 0 || k >= kinds.Length || kinds[k] == ResourceKind.Water) return;
                AddRes(kinds[k], x, z);
            });
            foreach (var l in _lakes)
            {
                int n = l.R > 40 ? 12 : 5;
                for (int k = 0; k < n; k++)
                {
                    float a = (k + rng.Range(0f, 0.6f)) / n * 6.2831853f, rr = l.RadiusAt(a), x = l.Cx + (float)Math.Cos(a) * rr, z = l.Cz + (float)Math.Sin(a) * rr;
                    ResourceSpawns.Add(new ResourceSpawn { Kind = ResourceKind.Water, Position = new Vector3(x, Math.Max(GetHeight(x, z), l.W), z), Region = GetRegion(x, z) });
                }
            }
            foreach (var st in _streams)
                for (int i = 20; i < st.C.Length - 20; i += 40)
                {
                    float t = st.T0 + i * st.Step, x = st.AlongX ? t : st.C[i], z = st.AlongX ? st.C[i] : t; if (!InPlay(x, z, 15f)) continue;
                    ResourceSpawns.Add(new ResourceSpawn { Kind = ResourceKind.Water, Position = new Vector3(x, st.W[i], z), Region = GetRegion(x, z) });
                }
            var s = PlayerSpawn; AddRes(ResourceKind.Seeds, s.X + 3f, s.Z - 2f); AddRes(ResourceKind.Berries, s.X - 3f, s.Z + 2.5f); AddRes(ResourceKind.Seeds, s.X + 1f, s.Z + 4f);
            Perches.AddRange(ExtraPerches);
        }

        /// <summary>Levels a disc: full strength inside r, blended out over soft metres.</summary>
        protected static float Pad(float h, float level, float x, float z, Vector2 c, float r, float soft, float keep)
        {
            float d = Shapes.Dist(x, z, c.X, c.Y); if (d > r + soft) return h; return Shapes.Lerp(level + (h - level) * keep, h, S(r, r + soft, d));
        }

        /// <summary>Scatter helper: jittered grid, density 0..1, spacing kept with the occupancy grid; not in water, not on walls.</summary>
        protected void Scatter(PT type, float spacing, int salt, float occ, float sMin, float sMax, float sink, float minNy, Func<float, float, float> density, float beyond = 40f)
        {
            Jitter(spacing, salt, -HalfSizeX - beyond, HalfSizeX + beyond, -HalfSizeZ - beyond, HalfSizeZ + beyond, (x, z, h) =>
            {
                if (U(h, 2) > density(x, z) || Wet(x, z, 1.5f) || GetNormal(x, z).Y < minNy || !Calm(x, z)) return;
                if (occ > 0) { if (Occupied(x, z, occ)) return; MarkOcc(x, z, occ); }
                Add(type, x, z, h, sMin, sMax, sink);
            });
        }

        // ------------------------------------------------------------------ graphics
        protected BirdEngine.Core.Engine Engine;
        Material _seaMat; Mesh[] _seaNear, _seaFar; Vector3[] _seaC; Mesh _seaRing; const float SeaChunk = 64f;
        protected Material LakeWater;
        /// <summary>Colour and clearness of the ponds and streams.</summary>
        protected Vector3 PondScatter = new Vector3(0.012f, 0.05f, 0.06f); protected float PondAbsorb = 1f;
        /// <summary>Terrain layers (4 to 6 names for NatureTerrain.Create).</summary>
        protected abstract string[] Layers { get; }

        /// <summary>Per-map layer scales: the same rock twice at two scales hides the tile.</summary>
        protected virtual void TuneTerrain(Material m) { }

        protected override Material CreateTerrainMaterial(EnvironmentModels env)
        {
            LakeWater = env.Mat.Water; LakeWater.WaterScatter = PondScatter; LakeWater.WaterAbsorb = PondAbsorb; var m = NatureTerrain.Create(Engine, -1, Layers); TuneTerrain(m); return m;
        }

        public override void LoadGraphics(BirdEngine.Core.Engine engine)
        {
            if (Engine != null) return;
            Engine = engine; ExtraLayers = Layers.Length > 4; base.LoadGraphics(engine); Perches.AddRange(ExtraPerches);
            var gl = engine.GL; var looks = new Dictionary<string, Texture2D[]>();
            foreach (var l in Landmarks)
            {
                Texture2D[] t;
                if (!looks.TryGetValue(l.Look, out t))
                {
                    Func<string, Texture2D> tex = k => l.Look.Length > 0 && engine.Assets.Exists("nature/" + l.Look + k) ? engine.Assets.OptionalTexture("nature/" + l.Look + k, true, false) : k == "_albedo.jpg" ? engine.Assets.White : null;
                    looks[l.Look] = t = new[] { tex("_albedo.jpg"), tex("_normal.jpg"), tex("_orm.jpg") };
                }
                _lmMesh.Add(new Mesh(gl, l.Build()));
                if (l.Mat != null) { _lmMat.Add(l.Mat); continue; }
                _lmMat.Add(new Material { Kind = MaterialKind.Lit, Albedo = t[0], Normal = t[1], Orm = t[2], Tint = l.Tint, Roughness = l.Rough, Emissive = l.Glow, DoubleSided = l.TwoSided });
            }
            if (HasSea) BuildSea(gl);
        }

        void BuildSea(Silk.NET.OpenGL.GL gl)
        {
            _seaMat = LakeWater.Clone(); _seaMat.Waves = SeaWaves; _seaMat.WaterScatter = SeaScatter; _seaMat.WaterAbsorb = SeaAbsorb; _seaMat.CastShadows = false;
            int nx = (int)Math.Ceiling((GX1 - GX0) / SeaChunk), nz = (int)Math.Ceiling((GZ1 - GZ0) / SeaChunk); var near = new List<Mesh>(); var far = new List<Mesh>(); var cs = new List<Vector3>();
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x0 = GX0 + i * SeaChunk, z0 = GZ0 + j * SeaChunk; bool sea = false;
                    for (int k = 0; k < 81 && !sea; k++) sea = GetHeight(x0 + (k % 9) * 8f, z0 + (k / 9) * 8f) < SeaLevel + 0.6f;
                    if (!sea) continue;
                    near.Add(new Mesh(gl, SeaPatch(x0, z0, 22))); far.Add(new Mesh(gl, SeaPatch(x0, z0, 6))); cs.Add(new Vector3(x0 + SeaChunk / 2, SeaLevel, z0 + SeaChunk / 2));
                }
            _seaNear = near.ToArray(); _seaFar = far.ToArray(); _seaC = cs.ToArray();
            // open sea to the horizon
            var m = new MeshData(); const float ext = 3200f, st = 160f; float ex = GX0 + nx * SeaChunk, ez = GZ0 + nz * SeaChunk;
            Action<float, float, float, float> rect = (xa, za, xb, zb) =>
            {
                int ni = Math.Max(1, (int)Math.Ceiling((xb - xa) / st)), nj = Math.Max(1, (int)Math.Ceiling((zb - za) / st));
                for (int j = 0; j < nj; j++) for (int i = 0; i < ni; i++)
                {
                    float x0 = Shapes.Lerp(xa, xb, (float)i / ni), x1 = Shapes.Lerp(xa, xb, (i + 1f) / ni), z0 = Shapes.Lerp(za, zb, (float)j / nj), z1 = Shapes.Lerp(za, zb, (j + 1f) / nj);
                    if (Math.Min(Math.Min(BaseHeight(x0, z0), BaseHeight(x1, z1)), Math.Min(BaseHeight(x0, z1), BaseHeight(x1, z0))) > SeaLevel) continue;
                    var c = new Vector4(1, 0.5f, 0.5f, 1); int v = m.AddVertex(new Vector3(x0, SeaLevel, z0), Vector3.UnitY, new Vector2(x0, z0) * 0.05f, c); m.AddVertex(new Vector3(x1, SeaLevel, z0), Vector3.UnitY, new Vector2(x1, z0) * 0.05f, c);
                    m.AddVertex(new Vector3(x1, SeaLevel, z1), Vector3.UnitY, new Vector2(x1, z1) * 0.05f, c); m.AddVertex(new Vector3(x0, SeaLevel, z1), Vector3.UnitY, new Vector2(x0, z1) * 0.05f, c);
                    m.AddTriangle(v, v + 2, v + 1); m.AddTriangle(v, v + 3, v + 2);
                }
            };
            rect(-ext, -ext, ext, GZ0); rect(-ext, ez, ext, ext); rect(-ext, GZ0, GX0, ez); rect(ex, GZ0, ext, ez);
            if (m.VertexCount > 0) _seaRing = new Mesh(gl, m);
        }

        MeshData SeaPatch(float x0, float z0, int n)
        {
            var m = new MeshData(); float st = SeaChunk / n;
            for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++)
            {
                float x = x0 + i * st, z = z0 + j * st, d = Shapes.C01((SeaLevel - GetHeight(x, z)) / 6f); const float e = 9f;
                var g = new Vector2(GetHeight(x + e, z) - GetHeight(x - e, z), GetHeight(x, z + e) - GetHeight(x, z - e)); g = g.LengthSquared() > 1e-6f ? Vector2.Normalize(g) : Vector2.Zero;
                m.AddVertex(new Vector3(x, SeaLevel, z), Vector3.UnitY, new Vector2(x, z) * 0.05f, new Vector4(d, g.X * 0.5f + 0.5f, g.Y * 0.5f + 0.5f, 1));
            }
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { int a = j * (n + 1) + i, b = a + n + 1; m.AddTriangle(a, b, b + 1); m.AddTriangle(a, b + 1, a + 1); }
            return m;
        }

        public override void Render(SceneRenderer r, Camera camera, float time)
        {
            if (r == null || camera == null || Engine == null) return;
            base.Render(r, camera, time);
            for (int i = 0; i < _lmMesh.Count; i++) r.Draw(_lmMesh[i], _lmMat[i], Matrix4x4.Identity);
            if (_seaNear == null) return;
            for (int i = 0; i < _seaNear.Length; i++)
            {
                float d = Vector3.Distance(camera.Position, _seaC[i]); if (d > camera.Far + 60f) continue;
                r.Draw(d < 230f ? _seaNear[i] : _seaFar[i], _seaMat, Matrix4x4.Identity);
            }
            if (_seaRing != null && camera.Far > 300f) r.Draw(_seaRing, _seaMat, Matrix4x4.Identity);
        }

        public override void Dispose()
        {
            foreach (var m in _lmMesh) m.Dispose(); _lmMesh.Clear();
            if (_seaNear != null) { foreach (var m in _seaNear) m.Dispose(); foreach (var m in _seaFar) m.Dispose(); _seaNear = null; }
            if (_seaRing != null) { _seaRing.Dispose(); _seaRing = null; }
            base.Dispose();
        }

        /// <summary>Puts one prop at an exact place (walls, lanes, buildings).</summary>
        protected void Place(PT type, float x, float z, float yaw, float scale, float sink, uint hash)
        {
            _inst.Add(new Inst { Type = (byte)type, Var = (byte)(Mix(hash + 5u) % (uint)TypeVariants[(int)type]), X = x, Z = z, Y = GetHeight(x, z) - sink * scale, Yaw = yaw, S = scale, Hash = hash });
        }

        /// <summary>First set that exists in the kit; later ones are placeholders until the real models are delivered.</summary>
        protected static Prefab[] Any(NatureKit kit, params string[][] sets)
        {
            foreach (var s in sets) { bool all = false; foreach (var n in s) if (kit.Catalog.ContainsKey(n)) all = true; if (all) { var have = new List<string>(); foreach (var n in s) if (kit.Catalog.ContainsKey(n)) have.Add(n); return kit.Set(have.ToArray()); } }
            return new Prefab[0];
        }

        public override float GetSnowAmount(float x, float z) { return 0f; }

        protected override Vector3 MinimapColor(float x, float z, float pixel)
        {
            float wh; bool fr; if (GetWater(x, z, out wh, out fr)) return base.MinimapColor(x, z, pixel);
            Vector3 n = GetNormal(x, z), c = RegionRules.Get(GetRegion(x, z)).Minimap; float shade = 0.5f + 0.5f * Vector3.Dot(n, Vector3.Normalize(new Vector3(-0.5f, 0.75f, 0.45f)));
            c = MinimapTint(x, z, c); if (Math.Abs(x) > HalfSizeX || Math.Abs(z) > HalfSizeZ) c *= 0.7f;
            return c * (shade + 0.12f);
        }
        protected virtual Vector3 MinimapTint(float x, float z, Vector3 c) { return c; }

        protected static Vector4 Norm(Vector4 w, ref Vector2 e) { float s = w.X + w.Y + w.Z + w.W + e.X + e.Y; if (s < 1e-4f) { e = Vector2.Zero; return new Vector4(1, 0, 0, 0); } e /= s; return w / s; }
    }
}
