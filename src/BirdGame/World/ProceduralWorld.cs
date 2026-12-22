using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using BirdEngine.MathUtil;

namespace BirdGame.World
{
    /// <summary>
    /// Shared machinery of the procedural maps: analytic height function (BaseHeight + carved lakes + ExtraCarve) cached
    /// in a 2 m heightfield covering the playable rectangle plus a mountain margin; jittered-grid prop scatter with an
    /// occupancy grid; nests / perches / colliders (spatial grid); chunked LOD terrain + instanced props (ProceduralWorld.Render.cs).
    /// Subclasses provide the height model, lakes, region rules, scatter rules, nests, resources and terrain splat.
    /// </summary>
    public abstract partial class ProceduralWorld : GameWorld
    {
        /// <summary>Heightfield cell size (m).</summary>
        public const float CellSize = 2f;

        protected readonly float GX0, GZ0, GX1, GZ1;
        protected readonly float MarginSize;
        protected readonly Noise _nWarp, _nA, _nB, _nC, _nTree, _nG;
        int _nx, _nz;
        float[] _h;

        protected sealed class LakeShape
        {
            public float Cx, Cz, R, W, Depth, A1, A2, A3;
            public bool Frozen;
            public float RadiusAt(float ang) { return R * (1f + 0.15f * (float)Math.Sin(3 * ang + A1) + 0.08f * (float)Math.Sin(5 * ang + A2) + 0.04f * (float)Math.Sin(7 * ang + A3)); }
            /// <summary>Normalized distance (1 = nominal shoreline).</summary>
            public float Q(float x, float z)
            {
                float dx = x - Cx, dz = z - Cz;
                float d = (float)Math.Sqrt(dx * dx + dz * dz);
                if (d < 1e-3f) return 0f;
                return d / RadiusAt((float)Math.Atan2(dz, dx));
            }
        }
        protected readonly List<LakeShape> _lakes = new List<LakeShape>();

        /// <summary>Prop types. APPEND ONLY (values index TypeSet / TypeVariants and drive deterministic variant picks).</summary>
        protected internal enum PT
        {
            Pine, SnowPine, Oak, Birch, Dead, Bush, Berry, Grass, TallGrass, Reeds, Flowers, Rock, Boulder, SnowRock, MossyRock, Log, Stump, Nest, Mushrooms, Ice, SnowBush,
            // Phase 2
            SnowSpruce, FrostPine, GiantOak, GiantPine, Fern, MossMound, BigLog, MossyLog, IvyTree, SnowLog, FrozenReeds, SnowGrass, Count
        }
        /// <summary>EnvironmentModels set used for a prop type; maps may substitute their own variant (same collision/perch layout).</summary>
        protected virtual string SetName(int type) { return TypeSet[type]; }

        protected internal static readonly string[] TypeSet =
        {
            "pine", "snow_pine", "oak", "birch", "dead_tree", "bush", "berry_bush", "grass", "tall_grass", "reeds", "flowers", "rock", "boulder", "snow_rock", "mossy_rock", "log", "stump", "nest", "mushrooms", "ice_crystals", "snow_bush",
            "snow_spruce", "frost_pine", "giant_oak", "giant_pine", "fern", "moss_mound", "big_log", "mossy_log", "ivy_tree", "snow_log", "frozen_reeds", "snow_grass"
        };
        // variants actually used in the world (fewer variants = fewer instanced draw calls; scale/yaw add variety)
        protected internal static readonly int[] TypeVariants = { 3, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 3, 2, 2, 2, 2, 2, 1, 2, 2, 2, 3, 2, 3, 2, 3, 2, 2, 2, 2, 2, 2, 2 };
        // nominal (unscaled) sizes, refined from the real prefabs in LoadGraphics
        static readonly float[] NomHeight = { 14, 12, 11, 12, 8, 1.2f, 1.2f, 0.4f, 1f, 1.8f, 0.4f, 0.9f, 2.4f, 1f, 1f, 0.6f, 0.6f, 0.2f, 0.2f, 1.2f, 0.6f, 14, 14, 26, 34, 0.8f, 0.4f, 1.4f, 0.7f, 12, 0.7f, 1.2f, 0.4f };
        static readonly float[] NomRadius = { 0.35f, 0.33f, 0.5f, 0.22f, 0.3f, 0, 0, 0, 0, 0, 0, 0.8f, 2.2f, 0.9f, 0.9f, 0.3f, 0.4f, 0, 0, 0.5f, 0, 0.4f, 0.35f, 1.6f, 1.3f, 0, 0, 0.7f, 0.35f, 0.5f, 0.3f, 0, 0 };

        protected internal struct Inst
        {
            public byte Type, Var;
            public float X, Y, Z, Yaw, S;
            public uint Hash;
            public Vector3 Pos { get { return new Vector3(X, Y, Z); } }
            public Matrix4x4 Matrix
            {
                get
                {
                    float w = Type == (byte)PT.Grass || Type == (byte)PT.TallGrass || Type == (byte)PT.SnowGrass ? 2.0f : Type == (byte)PT.Flowers ? 1.5f : 1f;
                    return Matrix4x4.CreateScale(S * w, S, S * w) * Matrix4x4.CreateRotationY(Yaw) * Matrix4x4.CreateTranslation(X, Y, Z);
                }
            }
        }
        protected internal readonly List<Inst> _inst = new List<Inst>();

        protected struct NestPlan { public int Inst; public Vector3 Ground; public Region Region; public string Species; }
        protected readonly List<NestPlan> _nestPlan = new List<NestPlan>();

        struct Col { public float X, Z, Y0, R, H; }
        readonly List<Col> _cols = new List<Col>();
        const float ColCell = 8f;
        int _cgx, _cgz;
        int[] _colStart, _colIdx;
        float _maxColR = 1f;

        bool[] _occ; // 2 m occupancy for trunk/rock spacing

        protected ProceduralWorld(string mapId, int seed, float halfX, float halfZ, float margin) : base(mapId, seed, halfX, halfZ)
        {
            MarginSize = margin;
            GX0 = -halfX - margin; GZ0 = -halfZ - margin; GX1 = halfX + margin; GZ1 = halfZ + margin;
            _nWarp = new Noise(seed * 7 + 1); _nA = new Noise(seed * 7 + 2); _nB = new Noise(seed * 7 + 3);
            _nC = new Noise(seed * 7 + 4); _nTree = new Noise(seed * 7 + 5); _nG = new Noise(seed * 7 + 6);
        }

        /// <summary>Runs the whole CPU generation. Call at the end of the subclass constructor.</summary>
        protected void Generate()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var rng = new Rng(Seed);
            PlaceLakes(rng);
            foreach (var l in _lakes)
                Lakes.Add(new Lake { Center = new Vector3(l.Cx, l.W, l.Cz), Radius = l.R, WaterHeight = l.W, Frozen = l.Frozen });

            _nx = (int)Math.Round((GX1 - GX0) / CellSize) + 1;
            _nz = (int)Math.Round((GZ1 - GZ0) / CellSize) + 1;
            _h = new float[_nx * _nz];
            int nx = _nx;
            Parallel.For(0, _nz, j =>
            {
                float z = GZ0 + j * CellSize;
                for (int i = 0; i < nx; i++) _h[j * nx + i] = HeightAnalytic(GX0 + i * CellSize, z);
            });

            ChooseSpawn();
            _occ = new bool[_nx * _nz];
            MarkOcc(PlayerSpawn.X, PlayerSpawn.Z, 11f);
            Populate();
            PlanNests(new Rng(Seed + 77));
            BuildResources(new Rng(Seed + 99));
            BuildPerchesNestsColliders(null);
            _occ = null;
            GenerationMs = (float)sw.Elapsed.TotalMilliseconds;
        }

        // ---------------------------------------------------------------- hooks
        /// <summary>Terrain height before lakes are carved (also used for the far horizon ring).</summary>
        protected abstract float BaseHeight(float x, float z);
        /// <summary>Extra carving after lakes. Default: carves the streams added with AddStream.</summary>
        protected virtual float ExtraCarve(float x, float z, float h)
        {
            for (int i = 0; i < _streams.Count; i++)
            {
                var st = _streams[i];
                float d, w;
                if (!st.Eval(x, z, out d, out w)) continue;
                if (d > st.Width + 12f) continue;
                if (d < st.Width)
                {
                    float q = d / st.Width;
                    h = Math.Min(h, w - 0.35f - st.Depth * (1f - q * q));
                }
                else h = Math.Min(h, MathX.Lerp(w + 0.1f, h, S(st.Width, st.Width + 12f, d)));
            }
            return h;
        }

        /// <summary>A stream following center(t) along X (alongX) or Z, sampled every 2 m; water level follows the smoothed terrain.</summary>
        protected sealed class StreamPath
        {
            public bool AlongX, Frozen;
            public float T0, Step = 2f, Width, Depth;
            public float[] C, W;
            public bool Eval(float x, float z, out float d, out float w)
            {
                float t = AlongX ? x : z, o = AlongX ? z : x;
                float f = (t - T0) / Step;
                d = 0; w = 0;
                if (f < 0 || f >= C.Length - 1) return false;
                int i = (int)f; float u = f - i;
                float c = C[i] + (C[i + 1] - C[i]) * u;
                float slope = (C[i + 1] - C[i]) / Step;
                d = Math.Abs(o - c) / (float)Math.Sqrt(1f + slope * slope);
                w = W[i] + (W[i + 1] - W[i]) * u;
                return true;
            }
        }
        protected readonly List<StreamPath> _streams = new List<StreamPath>();

        protected StreamPath AddStream(bool alongX, float t0, float t1, Func<float, float> center, float width, float depth, bool frozen)
        {
            var st = new StreamPath { AlongX = alongX, T0 = t0, Width = width, Depth = depth, Frozen = frozen };
            int n = (int)((t1 - t0) / st.Step) + 1;
            st.C = new float[n]; st.W = new float[n];
            var raw = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = t0 + i * st.Step;
                st.C[i] = center(t);
                float x = alongX ? t : st.C[i], z = alongX ? st.C[i] : t;
                raw[i] = Math.Min(Math.Min(BaseHeight(x, z), BaseHeight(x + width, z)), Math.Min(BaseHeight(x - width, z), Math.Min(BaseHeight(x, z + width), BaseHeight(x, z - width)))) - 0.5f;
            }
            // smooth (box 24 m) but never above the raw bed level
            for (int pass = 0; pass < 2; pass++)
            {
                var src = pass == 0 ? raw : (float[])st.W.Clone();
                for (int i = 0; i < n; i++)
                {
                    float sum = 0; int cnt = 0;
                    for (int k = -6; k <= 6; k++) { int j = Math.Max(0, Math.Min(n - 1, i + k)); sum += src[j]; cnt++; }
                    st.W[i] = Math.Min(sum / cnt, raw[i]);
                }
            }
            _streams.Add(st);
            return st;
        }

        /// <summary>Distance (m) from (x,z) to the nearest stream bank (negative = in the stream). 999 if none near.</summary>
        protected float StreamDist(float x, float z)
        {
            float best = 999f;
            for (int i = 0; i < _streams.Count; i++)
            {
                float d, w;
                if (_streams[i].Eval(x, z, out d, out w)) best = Math.Min(best, d - _streams[i].Width);
            }
            return best;
        }
        protected abstract void PlaceLakes(Rng rng);
        protected abstract void ChooseSpawn();
        protected abstract void Populate();
        protected abstract void PlanNests(Rng rng);
        protected abstract void BuildResources(Rng rng);

        // ---------------------------------------------------------------- height
        protected static float S(float a, float b, float x) { return MathX.SmoothStep(a, b, x); }
        protected static float C01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        protected float HeightAnalytic(float x, float z)
        {
            float h = BaseHeight(x, z);
            for (int i = 0; i < _lakes.Count; i++)
            {
                var l = _lakes[i];
                float dx = x - l.Cx, dz = z - l.Cz;
                float reach = l.R * 1.45f + 30f;
                if (dx * dx + dz * dz > reach * reach) continue;
                float q = l.Q(x, z);
                if (q < 1f)
                {
                    float bed = l.W - 0.35f - l.Depth * (1f - q * q) + 0.4f * _nB.Sample(x * 0.1f, z * 0.1f) * q;
                    h = bed;
                }
                else
                {
                    float dist = (q - 1f) * l.R;
                    float shore = l.W - 0.35f + dist * 0.08f;
                    h = MathX.Lerp(shore, h, S(0f, 30f, dist));
                }
            }
            return ExtraCarve(x, z, h);
        }

        /// <summary>Adds a lake; its water level is the lowest base height around the shore minus 0.3 m.</summary>
        protected LakeShape AddLake(float x, float z, float r, float depth, bool frozen, Rng rng)
        {
            var l = new LakeShape { Cx = x, Cz = z, R = r, Depth = depth, Frozen = frozen, A1 = rng.Range(0f, 6.28f), A2 = rng.Range(0f, 6.28f), A3 = rng.Range(0f, 6.28f) };
            float mn = float.MaxValue;
            for (int k = 0; k < 24; k++)
            {
                float a = k * 6.2831853f / 24f;
                float rr = l.RadiusAt(a) * 1.3f;
                mn = Math.Min(mn, BaseHeight(x + (float)Math.Cos(a) * rr, z + (float)Math.Sin(a) * rr));
            }
            l.W = mn - 0.3f;
            _lakes.Add(l);
            return l;
        }

        // ---------------------------------------------------------------- queries
        public override float GetHeight(float x, float z)
        {
            float fx = (x - GX0) / CellSize, fz = (z - GZ0) / CellSize;
            if (fx < 0 || fz < 0 || fx >= _nx - 1 || fz >= _nz - 1) return BaseHeight(x, z);
            int i = (int)fx, j = (int)fz;
            float tx = fx - i, tz = fz - j;
            int k = j * _nx + i;
            float h00 = _h[k], h10 = _h[k + 1], h01 = _h[k + _nx], h11 = _h[k + _nx + 1];
            // match the triangulation used by the terrain mesh (diagonal 00-11)
            if (tx > tz) return h00 + (h10 - h00) * tx + (h11 - h10) * tz;
            return h00 + (h11 - h01) * tx + (h01 - h00) * tz;
        }

        public override Vector3 GetNormal(float x, float z)
        {
            float e = CellSize;
            float hl = GetHeight(x - e, z), hr = GetHeight(x + e, z), hd = GetHeight(x, z - e), hu = GetHeight(x, z + e);
            return Vector3.Normalize(new Vector3(hl - hr, 2f * e, hd - hu));
        }

        public override bool GetWater(float x, float z, out float waterHeight, out bool frozen)
        {
            for (int i = 0; i < _lakes.Count; i++)
            {
                var l = _lakes[i];
                float dx = x - l.Cx, dz = z - l.Cz;
                float reach = l.R * 1.45f;
                if (dx * dx + dz * dz > reach * reach) continue;
                if (l.Q(x, z) < 1.35f && GetHeight(x, z) < l.W) { waterHeight = l.W; frozen = l.Frozen; return true; }
            }
            return GetStreamWater(x, z, out waterHeight, out frozen);
        }

        /// <summary>Water outside lakes (streams added with AddStream).</summary>
        protected virtual bool GetStreamWater(float x, float z, out float waterHeight, out bool frozen)
        {
            for (int i = 0; i < _streams.Count; i++)
            {
                float d, w;
                var st = _streams[i];
                if (st.Eval(x, z, out d, out w) && d < st.Width * 1.2f && GetHeight(x, z) < w) { waterHeight = w; frozen = st.Frozen; return true; }
            }
            waterHeight = 0; frozen = false; return false;
        }

        public override bool ResolveCollision(ref Vector3 position, float radius)
        {
            bool hit = false;
            float hx = HalfSizeX, hz = HalfSizeZ;
            if (position.X < -hx + 5) { position.X = -hx + 5; hit = true; }
            if (position.X > hx - 5) { position.X = hx - 5; hit = true; }
            if (position.Z < -hz + 5) { position.Z = -hz + 5; hit = true; }
            if (position.Z > hz - 5) { position.Z = hz - 5; hit = true; }
            if (_colStart == null) return hit;
            float reach = radius + _maxColR;
            int i0 = Math.Max(0, (int)((position.X - reach - GX0) / ColCell)), i1 = Math.Min(_cgx - 1, (int)((position.X + reach - GX0) / ColCell));
            int j0 = Math.Max(0, (int)((position.Z - reach - GZ0) / ColCell)), j1 = Math.Min(_cgz - 1, (int)((position.Z + reach - GZ0) / ColCell));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    int c = j * _cgx + i;
                    for (int k = _colStart[c]; k < _colStart[c + 1]; k++)
                    {
                        var col = _cols[_colIdx[k]];
                        if (position.Y > col.Y0 + col.H + radius * 0.5f || position.Y < col.Y0 - 1f) continue;
                        float dx = position.X - col.X, dz = position.Z - col.Z;
                        float min = col.R + radius;
                        float d2 = dx * dx + dz * dz;
                        if (d2 >= min * min) continue;
                        float d = (float)Math.Sqrt(d2);
                        if (d < 1e-4f) { dx = 1; dz = 0; d = 1; }
                        float push = min - (d < 1e-4f ? 0 : d);
                        position.X += dx / d * push; position.Z += dz / d * push;
                        hit = true;
                    }
                }
            return hit;
        }

        // ---------------------------------------------------------------- placement helpers
        protected static uint Mix(uint h) { h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16; return h; }
        protected static uint Hash(int i, int j, int salt) { return Mix((uint)i * 73856093u ^ Mix((uint)j * 19349663u ^ (uint)salt * 83492791u)); }
        protected static float U(uint h, int k) { return (Mix(h + (uint)k * 0x9E3779B9u) & 0xFFFFFF) / 16777216f; }

        protected bool InPlay(float x, float z, float inset) { return Math.Abs(x) < HalfSizeX - inset && Math.Abs(z) < HalfSizeZ - inset; }

        protected float LakeQ(float x, float z, out int idx)
        {
            float best = 99f; idx = -1;
            for (int i = 0; i < _lakes.Count; i++)
            {
                var l = _lakes[i];
                float dx = x - l.Cx, dz = z - l.Cz, reach = l.R * 2.2f;
                if (dx * dx + dz * dz > reach * reach) continue;
                float q = l.Q(x, z);
                if (q < best) { best = q; idx = i; }
            }
            return best;
        }

        protected bool Occupied(float x, float z, float r)
        {
            int i0 = (int)((x - r - GX0) / CellSize), i1 = (int)((x + r - GX0) / CellSize);
            int j0 = (int)((z - r - GZ0) / CellSize), j1 = (int)((z + r - GZ0) / CellSize);
            for (int j = Math.Max(0, j0); j <= Math.Min(_nz - 1, j1); j++)
                for (int i = Math.Max(0, i0); i <= Math.Min(_nx - 1, i1); i++)
                    if (_occ[j * _nx + i]) return true;
            return false;
        }

        protected void MarkOcc(float x, float z, float r)
        {
            int i0 = (int)((x - r - GX0) / CellSize), i1 = (int)((x + r - GX0) / CellSize);
            int j0 = (int)((z - r - GZ0) / CellSize), j1 = (int)((z + r - GZ0) / CellSize);
            for (int j = Math.Max(0, j0); j <= Math.Min(_nz - 1, j1); j++)
                for (int i = Math.Max(0, i0); i <= Math.Min(_nx - 1, i1); i++)
                    _occ[j * _nx + i] = true;
        }

        protected void Add(PT t, float x, float z, uint h, float sMin, float sMax, float sink)
        {
            float s = MathX.Lerp(sMin, sMax, U(h, 11));
            _inst.Add(new Inst
            {
                Type = (byte)t, Var = (byte)(Mix(h + 5u) % (uint)TypeVariants[(int)t]),
                X = x, Z = z, Y = GetHeight(x, z) - sink * s, Yaw = U(h, 12) * 6.2831853f, S = s, Hash = h
            });
        }

        /// <summary>Position of a scatter cell. In double and then rounded to 1/256 m: the 32-bit build (x87 arithmetic) must get exactly the same number.</summary>
        static float Site(float start, int cell, float jitter, float spacing) { return (float)(Math.Floor((start + ((double)cell + jitter) * spacing) * 256.0 + 0.5) / 256.0); }

        protected delegate void SiteFn(float x, float z, uint h);

        protected void Jitter(float spacing, int salt, float x0, float x1, float z0, float z1, SiteFn fn)
        {
            int ni = (int)((x1 - x0) / spacing + 0.001f), nj = (int)((z1 - z0) / spacing + 0.001f); // 1200 / 1.6f is 750 or 749.99998, depending on the build
            for (int j = 0; j < nj; j++)
                for (int i = 0; i < ni; i++)
                {
                    uint h = Hash(i, j, salt + Seed * 31);
                    fn(Site(x0, i, U(h, 0), spacing), Site(z0, j, U(h, 1), spacing), h);
                }
        }

        // ---------------------------------------------------------------- nests helpers
        protected void AddGroundNest(Rng rng, Region region, string species, float x0, float x1, float zr)
        {
            for (int t = 0; t < 60; t++)
            {
                float x = rng.Range(x0, x1), z = rng.Range(-zr, zr);
                int li;
                if (LakeQ(x, z, out li) < 1.5f || GetRegion(x, z) != region || GetNormal(x, z).Y < 0.9f) continue;
                _nestPlan.Add(new NestPlan { Inst = -1, Ground = new Vector3(x, 0, z), Region = region, Species = species });
                return;
            }
        }

        /// <summary>Puts `count` nests of a species into trees of type a or b inside the given region.</summary>
        protected void Pick(Rng rng, Region region, string species, int count, PT a, PT b)
        {
            var cands = new List<int>();
            for (int i = 0; i < _inst.Count; i++)
            {
                var it = _inst[i];
                if (it.Type != (byte)a && it.Type != (byte)b) continue;
                if (!InPlay(it.X, it.Z, 40f) || GetRegion(it.X, it.Z) != region) continue;
                if (Vector2.Distance(new Vector2(it.X, it.Z), new Vector2(PlayerSpawn.X, PlayerSpawn.Z)) < 25f) continue;
                cands.Add(i);
            }
            for (int c = 0; c < count && cands.Count > 0; c++)
            {
                for (int t = 0; t < 20; t++)
                {
                    int idx = cands[rng.Range(0, cands.Count)];
                    var it = _inst[idx];
                    bool near = false;
                    foreach (var np in _nestPlan)
                        if (np.Inst >= 0 && Vector2.Distance(new Vector2(_inst[np.Inst].X, _inst[np.Inst].Z), new Vector2(it.X, it.Z)) < 40f) near = true;
                    if (near && t < 19) continue;
                    _nestPlan.Add(new NestPlan { Inst = idx, Region = region, Species = species });
                    break;
                }
            }
        }

        protected void AddRes(ResourceKind k, float x, float z)
        {
            float wh; bool fr;
            if (k != ResourceKind.Water && k != ResourceKind.IceCrystals && GetWater(x, z, out wh, out fr)) return;
            ResourceSpawns.Add(new ResourceSpawn { Kind = k, Position = new Vector3(x, GetGroundHeight(x, z), z), Region = GetRegion(x, z) });
        }

        // ---------------------------------------------------------------- perches / nests / colliders
        protected static bool IsTree(PT t)
        {
            return t == PT.Pine || t == PT.SnowPine || t == PT.Oak || t == PT.Birch || t == PT.Dead
                || t == PT.SnowSpruce || t == PT.FrostPine || t == PT.GiantOak || t == PT.GiantPine || t == PT.IvyTree;
        }

        static bool IsSolid(PT t)
        {
            return IsTree(t) || t == PT.Rock || t == PT.Boulder || t == PT.SnowRock || t == PT.MossyRock || t == PT.Stump || t == PT.Ice;
        }

        static bool IsLog(PT t) { return t == PT.Log || t == PT.BigLog || t == PT.MossyLog || t == PT.SnowLog; }

        /// <summary>Builds Perches, Nests and colliders. prefabs == null uses nominal sizes (CPU only);
        /// LoadGraphics calls it again with the real prefabs so perch/nest points sit on actual branches.</summary>
        protected void BuildPerchesNestsColliders(BirdGame.Content.Environment.EnvironmentModels prefabs)
        {
            Perches.Clear(); Nests.Clear(); _cols.Clear();
            _maxColR = 1f;
            for (int i = 0; i < _inst.Count; i++)
            {
                var it = _inst[i];
                PT t = (PT)it.Type;
                var pf = PrefabOf(prefabs, it);
                bool play = InPlay(it.X, it.Z, 8f);
                // colliders
                if (IsSolid(t))
                {
                    float r = pf != null ? pf.CollisionRadius : NomRadius[(int)t];
                    float hh = pf != null ? pf.CollisionHeight : NomHeight[(int)t];
                    if (r > 0.01f) AddCol(it.X, it.Z, it.Y, r * it.S, Math.Max(0.3f, hh * it.S));
                }
                else if (IsLog(t))
                {
                    float len = pf != null ? pf.BoundRadius / 0.55f : 3.5f;
                    float r = (pf != null ? pf.CollisionRadius / 1.2f : 0.3f) * it.S;
                    // log prefabs lie along local Z; 0.1 Forest Valley logs keep their original (X-axis) colliders so that world stays identical
                    float cx = (float)Math.Cos(it.Yaw), cz = -(float)Math.Sin(it.Yaw);
                    if (t != PT.Log || KitSets[it.Type] != null) { cx = (float)Math.Sin(it.Yaw); cz = (float)Math.Cos(it.Yaw); }
                    int segs = t == PT.BigLog ? 3 : 1;
                    for (int k = -segs; k <= segs; k++) AddCol(it.X + cx * k * len * (0.33f / segs) * it.S, it.Z + cz * k * len * (0.33f / segs) * it.S, it.Y, r * 1.1f, r * 2f);
                }
                if (!play) continue;
                // perches
                uint h = it.Hash;
                if (IsTree(t) && U(h, 30) < 0.4f)
                {
                    var m = it.Matrix;
                    if (pf != null && pf.Perches.Count > 0)
                    {
                        int n = Math.Min(2, pf.Perches.Count);
                        for (int k = 0; k < n; k++)
                        {
                            var lp = pf.Perches[(int)((Mix(h + (uint)k * 7u)) % (uint)pf.Perches.Count)];
                            var wp = Vector3.Transform(lp, m);
                            Perches.Add(new Perch { Position = wp, Yaw = U(h, 31 + k) * 6.283f, High = lp.Y > pf.Height * 0.35f });
                        }
                    }
                    else Perches.Add(new Perch { Position = new Vector3(it.X, it.Y + NomHeight[(int)t] * it.S * 0.9f, it.Z), Yaw = U(h, 31) * 6.283f, High = true });
                }
                else if ((t == PT.Boulder || t == PT.Stump || IsLog(t) || t == PT.SnowRock || (t == PT.Rock && U(h, 30) < 0.3f)) && pf != null && pf.Perches.Count > 0)
                    Perches.Add(new Perch { Position = Vector3.Transform(pf.Perches[0], it.Matrix), Yaw = U(h, 31) * 6.283f, High = false });
                else if (t == PT.Boulder || t == PT.Stump)
                    Perches.Add(new Perch { Position = new Vector3(it.X, it.Y + NomHeight[(int)t] * it.S, it.Z), Yaw = U(h, 31) * 6.283f, High = false });
            }
            // nests
            foreach (var np in _nestPlan)
            {
                Vector3 p;
                if (np.Inst < 0) p = new Vector3(np.Ground.X, GetGroundHeight(np.Ground.X, np.Ground.Z), np.Ground.Z);
                else
                {
                    var it = _inst[np.Inst];
                    var pf = PrefabOf(prefabs, it);
                    if (pf != null && pf.NestSpots.Count > 0) p = Vector3.Transform(pf.NestSpots[(int)(it.Hash % (uint)pf.NestSpots.Count)], it.Matrix);
                    else
                    {
                        float hh = (pf != null ? pf.Height : NomHeight[it.Type]) * it.S;
                        float off = (pf != null ? pf.CollisionRadius : NomRadius[it.Type]) * it.S + 0.25f;
                        p = new Vector3(it.X + (float)Math.Cos(it.Yaw) * off, it.Y + hh * 0.45f, it.Z - (float)Math.Sin(it.Yaw) * off);
                    }
                }
                Nests.Add(new Nest { Position = p, Region = np.Region, Species = np.Species });
            }
            // collider grid (CSR)
            _cgx = (int)Math.Ceiling((GX1 - GX0) / ColCell) + 1; _cgz = (int)Math.Ceiling((GZ1 - GZ0) / ColCell) + 1;
            var counts = new int[_cgx * _cgz + 1];
            Func<Col, int> cellOf = c => Math.Max(0, Math.Min(_cgz - 1, (int)((c.Z - GZ0) / ColCell))) * _cgx + Math.Max(0, Math.Min(_cgx - 1, (int)((c.X - GX0) / ColCell)));
            foreach (var c in _cols) counts[cellOf(c) + 1]++;
            for (int i = 1; i < counts.Length; i++) counts[i] += counts[i - 1];
            var idx = new int[_cols.Count];
            var fill = (int[])counts.Clone();
            for (int i = 0; i < _cols.Count; i++) idx[fill[cellOf(_cols[i])]++] = i;
            _colStart = counts; _colIdx = idx;
            _maxColR += ColCell; // colliders are bucketed by centre: search one extra cell
        }

        /// <summary>Distance (m) from a point to the nearest tree trunk surface, 9 when none is closer than about 6 m. For ground cover that gathers at
        /// roots (leaf drifts, moss, ferns). trunk = its radius.</summary>
        protected float TrunkDist(float x, float z, out float trunk)
        {
            trunk = 0f; float best = 9f;
            if (_colStart == null) return best;
            int i0 = Math.Max(0, (int)((x - 6f - GX0) / ColCell)), i1 = Math.Min(_cgx - 1, (int)((x + 6f - GX0) / ColCell)), j0 = Math.Max(0, (int)((z - 6f - GZ0) / ColCell)), j1 = Math.Min(_cgz - 1, (int)((z + 6f - GZ0) / ColCell));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                    for (int k = _colStart[j * _cgx + i]; k < _colStart[j * _cgx + i + 1]; k++)
                    {
                        var c = _cols[_colIdx[k]];
                        if (c.H < 3f) continue;
                        float dx = c.X - x, dz = c.Z - z, d = (float)Math.Sqrt(dx * dx + dz * dz) - c.R;
                        if (d < best) { best = d; trunk = c.R; }
                    }
            return best;
        }

        void AddCol(float x, float z, float y0, float r, float h)
        {
            _cols.Add(new Col { X = x, Z = z, Y0 = y0, R = r, H = h });
            if (r > _maxColR) _maxColR = r;
        }

        BirdGame.Content.Environment.Prefab PrefabOf(BirdGame.Content.Environment.EnvironmentModels prefabs, Inst it)
        {
            if (prefabs == null) return null;
            var kit = KitSets[it.Type];
            if (kit != null) return kit.Length == 0 ? null : kit[VariantOf(it) % kit.Length];
            BirdGame.Content.Environment.Prefab[] arr;
            if (!prefabs.Sets.TryGetValue(SetName(it.Type), out arr) || arr.Length == 0) return null;
            return arr[it.Var % arr.Length];
        }

        protected int ColliderCount { get { return _cols.Count; } }

        // ---------------------------------------------------------------- minimap: trees as darker dots
        protected override void DecorateMinimap(MinimapImage img)
        {
            float sx = img.Size / (img.MaxX - img.MinX), sz = img.Size / (img.MaxZ - img.MinZ);
            foreach (var it in _inst)
            {
                PT t = (PT)it.Type;
                if (!IsTree(t)) continue;
                int col = (int)((it.X - img.MinX) * sx), row = (int)((it.Z - img.MinZ) * sz);
                if (col < 0 || row < 0 || col >= img.Size || row >= img.Size) continue;
                int k = (row * img.Size + col) * 4;
                bool snowy = t == PT.SnowPine || t == PT.SnowSpruce || t == PT.FrostPine;
                float f = snowy ? 0.82f : 0.72f;
                img.Rgba[k] = (byte)(img.Rgba[k] * f); img.Rgba[k + 1] = (byte)(img.Rgba[k + 1] * (snowy ? 0.86f : 0.8f)); img.Rgba[k + 2] = (byte)(img.Rgba[k + 2] * f);
            }
        }
    }
}
