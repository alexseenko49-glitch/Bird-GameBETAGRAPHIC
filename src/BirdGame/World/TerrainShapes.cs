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
        /// Closed rock surface d(p) = 0 (d in metres, negative inside) as a mesh: surface nets on a grid of cell metres. Handles overhangs and holes that a
        /// heightfield or a tube cannot. tint(p) = weathering colour; textures are box-mapped with uv repeats per metre.
        /// </summary>
        public static MeshData Solid(Func<Vector3, float> d, Vector3 min, Vector3 max, float cell, float uv, Func<Vector3, Vector3, Vector4> tint)
        {
            int nx = (int)((max.X - min.X) / cell) + 2, ny = (int)((max.Y - min.Y) / cell) + 2, nz = (int)((max.Z - min.Z) / cell) + 2; var f = new float[nx * ny * nz]; var id = new int[nx * ny * nz]; var m = new MeshData(); var c = new Vector3[8]; var e = new float[8];
            Func<int, int, int, int> at = (x, y, z) => x + nx * (y + ny * z); Func<int, int, int, Vector3> pos = (x, y, z) => min + new Vector3(x, y, z) * cell;
            for (int z = 0; z < nz; z++) for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) { f[at(x, y, z)] = d(pos(x, y, z)); id[at(x, y, z)] = -1; }
            for (int z = 0; z < nz - 1; z++) for (int y = 0; y < ny - 1; y++) for (int x = 0; x < nx - 1; x++)
            {
                int inside = 0; for (int k = 0; k < 8; k++) { int a = k & 1, b = (k >> 1) & 1, g = k >> 2; c[k] = pos(x + a, y + b, z + g); e[k] = f[at(x + a, y + b, z + g)]; if (e[k] < 0) inside++; }
                if (inside == 0 || inside == 8) continue; Vector3 sum = Vector3.Zero; int n = 0;
                for (int k = 0; k < 8; k++) for (int b = 1; b < 8; b <<= 1) { int o = k | b; if (o == k || (e[k] < 0) == (e[o] < 0)) continue; sum += Vector3.Lerp(c[k], c[o], e[k] / (e[k] - e[o])); n++; }
                id[at(x, y, z)] = m.AddVertex(sum / n, Vector3.Zero, Vector2.Zero, Vector4.One);
            }
            Action<int, int, int, int, bool> quad = (a, b, g, h, flip) => { if (a < 0 || b < 0 || g < 0 || h < 0) return; if (flip) { m.AddTriangle(a, g, b); m.AddTriangle(a, h, g); } else { m.AddTriangle(a, b, g); m.AddTriangle(a, g, h); } };
            for (int z = 1; z < nz - 1; z++) for (int y = 1; y < ny - 1; y++) for (int x = 1; x < nx - 1; x++)
            {
                bool s = f[at(x, y, z)] < 0;
                if (s != f[at(x + 1, y, z)] < 0) quad(id[at(x, y - 1, z - 1)], id[at(x, y, z - 1)], id[at(x, y, z)], id[at(x, y - 1, z)], !s);
                if (s != f[at(x, y + 1, z)] < 0) quad(id[at(x - 1, y, z - 1)], id[at(x - 1, y, z)], id[at(x, y, z)], id[at(x, y, z - 1)], !s);
                if (s != f[at(x, y, z + 1)] < 0) quad(id[at(x - 1, y - 1, z)], id[at(x, y - 1, z)], id[at(x, y, z)], id[at(x - 1, y, z)], !s);
            }
            for (int i = 0; i < m.Indices.Count; i += 3) { int a = (int)m.Indices[i], b = (int)m.Indices[i + 1], g = (int)m.Indices[i + 2]; var n = Vector3.Cross(m.Positions[b] - m.Positions[a], m.Positions[g] - m.Positions[a]); m.Normals[a] += n; m.Normals[b] += n; m.Normals[g] += n; }
            for (int i = 0; i < m.VertexCount; i++) { m.Normals[i] = m.Normals[i].LengthSquared() > 1e-12f ? Vector3.Normalize(m.Normals[i]) : Vector3.UnitY; m.Colors[i] = tint(m.Positions[i], m.Normals[i]); }
            return BoxMapped(m, uv);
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
        protected sealed class Landmark { public Func<MeshData> Build; public string Look = ""; public Vector4 Tint = Vector4.One; public float Rough = 0.9f; public Vector3 Glow; public bool TwoSided; public Material Mat; }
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
            float ya = GetHeight(x0, z0), yb = GetHeight(x1, z1), y0 = Math.Min(ya, yb) - thick * 0.4f, top = Math.Max(ya, yb) + rise - y0, half = Shapes.Dist(x0, z0, x1, z1) * 0.5f, hw = Math.Max(3f, half - thick * 0.45f), hh = top - thick * 0.95f, ow = half + thick * 0.75f;
            Vector3 c = new Vector3((x0 + x1) * 0.5f, y0, (z0 + z1) * 0.5f), ax = Vector3.Normalize(new Vector3(x1 - x0, 0, z1 - z0)), ac = new Vector3(-ax.Z, 0, ax.X); var nz = new Noise(seed);
            // a wall of rock with a worn-through opening: uneven outline, beds that stand out or are cut back, joints, thicker feet
            Func<Vector3, float> d = p =>
            {
                float y = p.Y - y0, u = Vector3.Dot(p - c, ax), k = nz.Fbm(p.X * 1.1f / thick + 3f, p.Z * 1.1f / thick + p.Y * 0.8f / thick, 3), v = Vector3.Dot(p - c, ac) - skew * (float)Math.Sin(u / half * 2.2f); u += thick * 0.45f * nz.Sample(y / thick * 0.9f, 3f) + thick * 0.12f * k; float yy = Math.Max(0, y + thick * 0.30f * nz.Sample(u / thick * 0.7f, 9f));
                float hole = (float)Math.Sqrt(u * u / (hw * hw) + yy * yy / (hh * hh)) - 1f, o = Math.Abs(u) / ow, oy = yy / top, outer = (float)Math.Pow(o * o * o + oy * oy * oy, 1f / 3f) - 1f, bed = 1.9f * nz.Fbm(p.Y * 1.5f / band + 0.4f * nz.Sample(p.X * 0.05f, p.Z * 0.05f), 31f + u * 0.02f, 2);
                float th = thick * (0.44f + 0.20f * o * o + 0.16f * (1 - oy)) * (1f + 0.30f * nz.Sample(u / thick * 0.6f + 20f, y / thick * 0.6f)), r = Math.Max(Math.Max(outer * top, -hole * Math.Min(hw, hh)), Math.Abs(v) - th);
                return r - thick * (0.24f * k + (band > 3.9f ? 0.02f : 0.05f) * Math.Max(-1f, Math.Min(1f, bed * 1.8f)));
            };
            for (int i = 0; i <= 16; i++) { float an = 3.14159265f * i / 16f, u = -(float)Math.Cos(an); Solid(c + ax * (u * (hw + thick * 0.55f)) + ac * (skew * (float)Math.Sin(u * 2.2f)) + Vector3.UnitY * ((float)Math.Sin(an) * (hh + thick * 0.45f)), thick * 0.58f); }
            for (int i = -1; i <= 1; i++) { float u = i * hw * 0.3f; Vector3 p = c + ax * u + ac * (skew * (float)Math.Sin(u / half * 2.2f)) + Vector3.UnitY * (top + thick * 0.4f); for (int k = 0; k < 40 && d(p) > 0; k++) p.Y -= 0.25f; ExtraPerches.Add(new Perch { Position = p, Yaw = i, High = true }); }
            Func<Vector3, Vector3, Vector4> tint = (p, n) => { float bed = 0.92f + 0.18f * nz.Sample(p.Y * 0.45f, 11f), run = 1f - 0.42f * Shapes.S(0.10f, 0.45f, nz.Fbm(Vector3.Dot(p, ax) * 0.5f, Vector3.Dot(p, ac) * 0.5f + p.Y * 0.02f, 2)) * (1 - Math.Abs(n.Y)), s = bed * run * (0.90f + 0.10f * n.Y); return new Vector4(s, s * (0.97f + 0.03f * run), s * (0.94f + 0.06f * run), 1); };
            Landmarks.Add(new Landmark { Look = look, Build = () =>
            {
                // the grid is aligned with the arch: work in local axes, then turn the result
                float w = thick * 1.1f + Math.Abs(skew), cell = Math.Max(0.55f, thick * 0.085f); Func<Vector3, Vector3> world = q => c + ax * q.X + Vector3.UnitY * q.Y + ac * q.Z;
                var m = Shapes.Solid(q => d(world(q)), new Vector3(-ow - thick * 0.6f, -thick * 0.5f, -w), new Vector3(ow + thick * 0.6f, top + thick * 0.6f, w), cell, 0.10f, (q, n) => tint(world(q), n));
                for (int i = 0; i < m.VertexCount; i++) { m.Positions[i] = world(m.Positions[i]); Vector3 n = m.Normals[i]; m.Normals[i] = ax * n.X + Vector3.UnitY * n.Y + ac * n.Z; } return m;
            } });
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

        internal override void DumpTo(WorldFingerprint f)
        {
            base.DumpTo(f);
            foreach (var b in _balls) f.Colliders.Add(new WorldFingerprint.Item { Kind = 1, X = b.C.X, Y = b.C.Y, Z = b.C.Z, A = b.R });
        }

        /// <summary>Also arches, sea stacks and buildings.</summary>
        public override float SphereCast(Vector3 from, Vector3 dir, float maxDist, float radius, out bool thick)
        {
            float best = base.SphereCast(from, dir, maxDist, radius, out thick);
            for (int i = 0; i < _balls.Count; i++)
            {
                var o = from - _balls[i].C; float r = _balls[i].R + radius, b = Vector3.Dot(o, dir), c = o.LengthSquared() - r * r;
                if (b >= 0 || c <= 0) continue; // behind, or already touching
                float q = b * b - c; if (q <= 0) continue;
                float t = -b - (float)Math.Sqrt(q);
                if (t < best) { best = t; thick = true; }
            }
            return best;
        }

        // ------------------------------------------------------------------ water
        public override bool GetWater(float x, float z, out float waterHeight, out bool frozen)
        {
            if (base.GetWater(x, z, out waterHeight, out frozen)) return true;
            if (HasSea && GetHeight(x, z) < SeaLevel) { waterHeight = SeaLevel; return true; }
            return false;
        }

        public override bool IsSaltWater(float x, float z) { float wh; bool fr; return HasSea && GetWater(x, z, out wh, out fr) && wh == SeaLevel; }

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
        Material _seaMat; Mesh[] _seaNear, _seaFar; Vector3[] _seaC; Mesh _seaRing; const float SeaChunk = 128f;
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
                _lmMat.Add(new Material { Kind = MaterialKind.Lit, Albedo = t[0], Normal = t[1], Orm = t[2], Tint = l.Look == "rock/red_sandstone" && engine.Renderer != null && engine.Renderer.Settings.EffectsQuality >= 3 ? l.Tint * new Vector4(.97f, 1.04f, 1.20f, 1f) : l.Tint, Roughness = l.Rough, Emissive = l.Glow, DoubleSided = l.TwoSided });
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
                    for (int k = 0; k < 289 && !sea; k++) sea = GetHeight(x0 + (k % 17) * 8f, z0 + (k / 17) * 8f) < SeaLevel + 0.6f;
                    if (!sea) continue;
                    near.Add(new Mesh(gl, SeaPatch(x0, z0, 44))); far.Add(new Mesh(gl, SeaPatch(x0, z0, 12))); cs.Add(new Vector3(x0 + SeaChunk / 2, SeaLevel, z0 + SeaChunk / 2));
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
                float d = Vector3.Distance(camera.Position, _seaC[i]); if (d > r.LandDistance) continue;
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

        /// <summary>Copies of the prefabs with another leaf colour (crimson and gold maples from one model).</summary>
        protected static Prefab[] Tinted(Prefab[] src, Vector4 tint)
        {
            var mats = new Dictionary<Material, Material>();
            return Array.ConvertAll(src, p =>
            {
                var q = new Prefab { Name = p.Name, LodDistances = p.LodDistances, BoundRadius = p.BoundRadius, Height = p.Height, CollisionRadius = p.CollisionRadius, CollisionHeight = p.CollisionHeight, SphereCollision = p.SphereCollision, Lods = new PropLod[p.Lods.Length] }; q.Perches.AddRange(p.Perches); q.NestSpots.AddRange(p.NestSpots);
                for (int i = 0; i < p.Lods.Length; i++)
                {
                    var l = new PropLod { Triangles = p.Lods[i].Triangles };
                    foreach (var a in p.Lods[i].Parts) { Material m; if (!mats.TryGetValue(a.Material, out m)) { m = a.Material.Clone(); if (m.Kind != MaterialKind.Lit) m.Tint *= tint; mats[a.Material] = m; } l.Parts.Add(new PropPart { Mesh = a.Mesh, Material = m, Data = a.Data }); }
                    q.Lods[i] = l;
                }
                return q;
            });
        }

        /// <summary>1 where a rock face stands on fairly level ground: cliff models need a foot, on the open wall they would hang in the air.</summary>
        protected float CliffFoot(float x, float z)
        {
            Vector3 n = GetNormal(x, z); float l = (float)Math.Sqrt(n.X * n.X + n.Z * n.Z); if (l < 0.02f) return 0f; float dx = n.X / l, dz = n.Z / l, h = GetHeight(x, z);
            return GetHeight(x - dx * 6f, z - dz * 6f) - h > 5f && h - GetHeight(x + dx * 5f, z + dz * 5f) < 3.5f ? 1f : 0f;
        }

        /// <summary>0 on the map, 1 on the land beyond it: the hills there carry a closed wood in the ground texture, whatever the view distance of the trees.</summary>
        protected float Beyond(float x, float z) { return S(45f, 140f, Math.Max(Math.Abs(x) - HalfSizeX, Math.Abs(z) - HalfSizeZ)); }

        /// <summary>Blades of real grass around the camera; the ground texture carries on behind them. wind = extra sway for exposed places.</summary>
        protected static void Turf(NatureKit kit, List<CoverLayer> cover, bool dry, Vector4 tint, float wind, float spacing, Func<float, float, float> density)
        {
            var set = Tinted(kit.Set(dry ? "turf_dry_a" : "turf_green_a"), tint); foreach (var p in set) foreach (var l in p.Lods) foreach (var a in l.Parts) a.Material.Wind *= wind;
            cover.Add(new CoverLayer { Prefabs = set, Spacing = spacing, Distance = 24f, ScaleMin = .8f, ScaleMax = 1.35f, KeepClear = false, ClearScale = .7f, Lush = true, Density = density });
        }

        /// <summary>Bushes, brambles and young trees in belts. shade = canopy 0..1; belts run along the edge of the wood and in patches between the trunks.</summary>
        protected void Thicket(NatureKit kit, List<CoverLayer> cover, string bush, string low, string sapling, Vector4 tint, float amount, Func<float, float, float> open, Func<float, float, float> shade)
        {
            Func<float, float, float> belt = (x, z) => { float o = open(x, z); if (o <= 0f) return 0f; float c = shade(x, z); return o * amount * C01(.95f * S(.22f, .42f, c) * S(.85f, .55f, c) + .9f * S(0f, .32f, _nB.Sample(x / 15f + 15f, z / 15f - 15f)) * S(.2f, .5f, c)); };
            if (low != null) cover.Add(new CoverLayer { Prefabs = Tinted(kit.Set(low), tint), ClearRadius = 4f, Spacing = 2.0f, Distance = 60f, Align = .5f, ScaleMin = .6f, ScaleMax = 1.35f, Density = (x, z) => .6f * belt(x, z) });
            if (bush != null) cover.Add(new CoverLayer { Prefabs = Tinted(kit.Set(bush), tint), ClearRadius = 6.5f, Spacing = 3.3f, Distance = 130f, Thin = false, Align = 0f, ScaleMin = .5f, ScaleMax = 1.5f, Density = (x, z) => .5f * belt(x, z) });
            if (sapling != null) cover.Add(new CoverLayer { Prefabs = Tinted(kit.Set(sapling), tint), ClearRadius = 7f, Spacing = 4.0f, Distance = 130f, Thin = false, Align = 0f, ScaleMin = .55f, ScaleMax = 1.5f, Density = (x, z) => .5f * belt(x, z) });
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
