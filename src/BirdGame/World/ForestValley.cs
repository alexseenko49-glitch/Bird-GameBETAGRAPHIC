using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;

namespace BirdGame.World
{
    public enum Region { Forest, Winter, Plains }

    public enum ResourceKind { Berries, Water, Seeds, Acorns, IceCrystals, Feathers }

    /// <summary>A point where a collectible item can spawn (gameplay decides when/if it is present).</summary>
    public struct ResourceSpawn
    {
        public ResourceKind Kind;
        public Vector3 Position;
        public Region Region;
    }

    /// <summary>A spot where a bird can sit (tree branch, rock top, fence...).</summary>
    public struct Perch
    {
        public Vector3 Position;
        /// <summary>Facing direction yaw in radians.</summary>
        public float Yaw;
        /// <summary>True if high in a tree (owls, woodpeckers prefer these).</summary>
        public bool High;
    }

    public struct Nest
    {
        public Vector3 Position;
        public Region Region;
        /// <summary>NPC species that owns this nest (e.g. "robin"), or null.</summary>
        public string Species;
    }

    public struct Lake
    {
        public Vector3 Center;
        public float Radius;
        public float WaterHeight;
        public bool Frozen;
    }

    /// <summary>
    /// CONTRACT (owned by the 3D Model agent). The FOREST VALLEY map: terrain, vegetation, lakes, nests,
    /// perches, resource spawns and collision. Layout along X: LEFT (X &lt; -Size/6) forest, CENTER winter, RIGHT plains.
    /// World units are metres, +Y up. The map is a rectangle [-HalfSizeX, HalfSizeX] x [-HalfSizeZ, HalfSizeZ].
    /// Generation is deterministic for a given seed.
    /// Implementation: analytic height function (region blends with noise-warped borders, mountain ring, carved lakes)
    /// cached in a 2 m heightfield that also covers a 200 m mountain margin outside the playable rectangle;
    /// jittered-grid vegetation scatter with region/slope/lake/altitude rules; colliders in a spatial grid.
    /// Graphics (chunked LOD terrain, water, instanced props) live in ForestValley.Render.cs.
    /// </summary>
    public sealed partial class ForestValley : IDisposable
    {
        public const float HalfSizeX = 600f;
        public const float HalfSizeZ = 400f;
        /// <summary>Mountain margin (m) modelled outside the playable rectangle.</summary>
        public const float Margin = 200f;
        /// <summary>Heightfield cell size (m).</summary>
        public const float CellSize = 2f;
        const float GX0 = -HalfSizeX - Margin, GZ0 = -HalfSizeZ - Margin, GX1 = HalfSizeX + Margin, GZ1 = HalfSizeZ + Margin;

        public int Seed { get; private set; }

        public readonly List<ResourceSpawn> ResourceSpawns = new List<ResourceSpawn>();
        public readonly List<Perch> Perches = new List<Perch>();
        public readonly List<Nest> Nests = new List<Nest>();
        public readonly List<Lake> Lakes = new List<Lake>();

        /// <summary>Where a new player starts (on the ground in the forest, near a nest).</summary>
        public Vector3 PlayerSpawn { get; private set; }

        /// <summary>Altitude ceiling for flight (m above sea level).</summary>
        public float FlightCeiling { get { return 220f; } }

        /// <summary>CPU generation time of the constructor (ms).</summary>
        public float GenerationMs { get; private set; }

        // ---------------------------------------------------------------- internal data
        readonly Noise _nWarp, _nA, _nB, _nC, _nTree, _nG;
        readonly int _nx, _nz;
        readonly float[] _h;

        sealed class LakeShape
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
        readonly List<LakeShape> _lakes = new List<LakeShape>();

        internal enum PT { Pine, SnowPine, Oak, Birch, Dead, Bush, Berry, Grass, TallGrass, Reeds, Flowers, Rock, Boulder, SnowRock, MossyRock, Log, Stump, Nest, Mushrooms, Ice, SnowBush, Count }
        internal static readonly string[] TypeSet = { "pine", "snow_pine", "oak", "birch", "dead_tree", "bush", "berry_bush", "grass", "tall_grass", "reeds", "flowers", "rock", "boulder", "snow_rock", "mossy_rock", "log", "stump", "nest", "mushrooms", "ice_crystals", "snow_bush" };
        // variants actually used in the world (fewer variants = fewer instanced draw calls; scale/yaw add variety)
        internal static readonly int[] TypeVariants = { 3, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 3, 2, 2, 2, 2, 2, 1, 2, 2, 2 };
        // nominal (unscaled) sizes, refined from the real prefabs in LoadGraphics
        static readonly float[] NomHeight = { 14, 12, 11, 12, 8, 1.2f, 1.2f, 0.4f, 1f, 1.8f, 0.4f, 0.9f, 2.4f, 1f, 1f, 0.6f, 0.6f, 0.2f, 0.2f, 1.2f, 0.6f };
        static readonly float[] NomRadius = { 0.35f, 0.33f, 0.5f, 0.22f, 0.3f, 0, 0, 0, 0, 0, 0, 0.8f, 2.2f, 0.9f, 0.9f, 0.3f, 0.4f, 0, 0, 0.5f, 0 };

        internal struct Inst
        {
            public byte Type, Var;
            public float X, Y, Z, Yaw, S;
            public uint Hash;
            public Vector3 Pos { get { return new Vector3(X, Y, Z); } }
            public Matrix4x4 Matrix
            {
                get
                {
                    float w = Type == (byte)PT.Grass || Type == (byte)PT.TallGrass ? 2.0f : Type == (byte)PT.Flowers ? 1.5f : 1f;
                    return Matrix4x4.CreateScale(S * w, S, S * w) * Matrix4x4.CreateRotationY(Yaw) * Matrix4x4.CreateTranslation(X, Y, Z);
                }
            }
        }
        internal readonly List<Inst> _inst = new List<Inst>();

        struct NestPlan { public int Inst; public Vector3 Ground; public Region Region; public string Species; }
        readonly List<NestPlan> _nestPlan = new List<NestPlan>();

        struct Col { public float X, Z, Y0, R, H; }
        readonly List<Col> _cols = new List<Col>();
        const float ColCell = 8f;
        int _cgx, _cgz;
        int[] _colStart, _colIdx;
        float _maxColR = 1f;

        bool[] _occ; // 2 m occupancy for trunk/rock spacing

        // ---------------------------------------------------------------- construction
        public ForestValley(int seed = 1337)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Seed = seed;
            _nWarp = new Noise(seed * 7 + 1); _nA = new Noise(seed * 7 + 2); _nB = new Noise(seed * 7 + 3);
            _nC = new Noise(seed * 7 + 4); _nTree = new Noise(seed * 7 + 5); _nG = new Noise(seed * 7 + 6);
            var rng = new Rng(seed);

            PlaceLakes(rng);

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
            PlanNests(new Rng(seed + 77));
            BuildResources(new Rng(seed + 99));
            BuildPerchesNestsColliders(null);
            _occ = null;
            GenerationMs = (float)sw.Elapsed.TotalMilliseconds;
        }

        // ---------------------------------------------------------------- height model
        static float S(float a, float b, float x) { return MathX.SmoothStep(a, b, x); }
        static float C01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        float WarpX(float x, float z)
        {
            return x + 48f * _nWarp.Fbm(z * 0.0045f + 3.7f, x * 0.002f, 3) + 14f * _nWarp.Sample(x * 0.021f + 7.1f, z * 0.021f);
        }

        void RegionWeights(float x, float z, out float wf, out float ww, out float wp)
        {
            float xw = WarpX(x, z);
            wf = 1f - S(-232f, -168f, xw);
            wp = S(168f, 232f, xw);
            ww = Math.Max(0f, 1f - wf - wp);
        }

        /// <summary>0 inside the playable valley, grows to ~1.5 in the outer mountains.</summary>
        float MountainT(float x, float z)
        {
            float dx = Math.Abs(x) - (HalfSizeX - 110f), dz = Math.Abs(z) - (HalfSizeZ - 110f);
            float ox = Math.Max(dx, 0), oz = Math.Max(dz, 0);
            float e = (float)Math.Sqrt(ox * ox + oz * oz) + Math.Min(Math.Max(dx, dz), 0f);
            e += 28f * _nC.Fbm(x / 210f, z / 210f, 3);
            return Math.Max(0f, Math.Min(1.5f, e / 240f));
        }

        float BaseHeight(float x, float z)
        {
            float wf, ww, wp;
            RegionWeights(x, z, out wf, out ww, out wp);
            float h = 0;
            if (wf > 0) h += wf * (6f + 8f * _nA.Fbm(x / 150f, z / 150f, 4) + 2.5f * _nB.Fbm(x / 40f, z / 40f, 3));
            if (ww > 0) h += ww * (10f + 12f * _nA.Fbm(x / 180f + 3.1f, z / 180f, 4) + 9f * _nB.Ridged(x / 120f + 5f, z / 120f, 3));
            if (wp > 0) h += wp * (4f + 4.5f * _nA.Fbm(x / 240f + 7f, z / 240f, 3) + 1.2f * _nB.Fbm(x / 70f, z / 70f, 2));
            float t = MountainT(x, z);
            if (t > 0)
            {
                float ridge = _nC.Ridged(x / 150f + 11f, z / 150f, 4);
                h += (float)Math.Pow(t, 1.7f) * (110f + 110f * ridge);
            }
            return h;
        }

        float HeightAnalytic(float x, float z)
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
            return h;
        }

        void PlaceLakes(Rng rng)
        {
            // forest lakes (2-3 small)
            int forestCount = 3;
            for (int i = 0, tries = 0; i < forestCount && tries < 400; tries++)
            {
                float x = rng.Range(-520f, -250f), z = rng.Range(-290f, 290f);
                if (Math.Abs(x + 410f) < 70f && Math.Abs(z) < 90f) continue; // keep spawn area dry
                bool ok = true;
                foreach (var o in _lakes) if (Vector2.Distance(new Vector2(o.Cx, o.Cz), new Vector2(x, z)) < 150f) ok = false;
                if (!ok) continue;
                AddLake(x, z, rng.Range(22f, 34f), 3f, false, rng);
                i++;
            }
            // big frozen lake in the centre
            AddLake(rng.Range(-25f, 25f), rng.Range(-60f, 60f), 78f, 4f, true, rng);
            // plains pond (geese)
            AddLake(rng.Range(300f, 430f), rng.Range(-200f, 200f), 30f, 2.5f, false, rng);
            foreach (var l in _lakes)
                Lakes.Add(new Lake { Center = new Vector3(l.Cx, l.W, l.Cz), Radius = l.R, WaterHeight = l.W, Frozen = l.Frozen });
        }

        void AddLake(float x, float z, float r, float depth, bool frozen, Rng rng)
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
        }

        // ---------------------------------------------------------------- queries
        /// <summary>Terrain height at (x, z) in metres.</summary>
        public float GetHeight(float x, float z)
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

        public Vector3 GetNormal(float x, float z)
        {
            float e = CellSize;
            float hl = GetHeight(x - e, z), hr = GetHeight(x + e, z), hd = GetHeight(x, z - e), hu = GetHeight(x, z + e);
            return Vector3.Normalize(new Vector3(hl - hr, 2f * e, hd - hu));
        }

        public Region GetRegion(float x, float z)
        {
            float xw = WarpX(x, z);
            return xw < -HalfSizeX / 3f ? Region.Forest : xw > HalfSizeX / 3f ? Region.Plains : Region.Winter;
        }

        /// <summary>0..1 snow coverage at a point (drives temperature and footstep sounds).</summary>
        public float GetSnowAmount(float x, float z)
        {
            float wf, ww, wp;
            RegionWeights(x, z, out wf, out ww, out wp);
            float s = S(0.25f, 0.75f, ww);
            float h = GetHeight(x, z);
            s = Math.Max(s, S(85f, 125f, h + 15f * _nG.Sample(x / 60f, z / 60f)));
            return s;
        }

        /// <summary>True if (x, z) is over a lake. waterHeight = surface Y; frozen = ice you can stand on.</summary>
        public bool GetWater(float x, float z, out float waterHeight, out bool frozen)
        {
            for (int i = 0; i < _lakes.Count; i++)
            {
                var l = _lakes[i];
                float dx = x - l.Cx, dz = z - l.Cz;
                float reach = l.R * 1.45f;
                if (dx * dx + dz * dz > reach * reach) continue;
                if (l.Q(x, z) < 1.35f && GetHeight(x, z) < l.W) { waterHeight = l.W; frozen = l.Frozen; return true; }
            }
            waterHeight = 0; frozen = false; return false;
        }

        /// <summary>Height a walking bird stands on: max(terrain, ice surface).</summary>
        public float GetGroundHeight(float x, float z)
        {
            float wh; bool frozen;
            float h = GetHeight(x, z);
            if (GetWater(x, z, out wh, out frozen) && frozen) h = Math.Max(h, wh);
            return h;
        }

        /// <summary>Pushes a sphere (bird) out of solid objects (tree trunks, rocks) and keeps it inside the map. Returns true if a collision happened.</summary>
        public bool ResolveCollision(ref Vector3 position, float radius)
        {
            bool hit = false;
            if (position.X < -HalfSizeX + 5) { position.X = -HalfSizeX + 5; hit = true; }
            if (position.X > HalfSizeX - 5) { position.X = HalfSizeX - 5; hit = true; }
            if (position.Z < -HalfSizeZ + 5) { position.Z = -HalfSizeZ + 5; hit = true; }
            if (position.Z > HalfSizeZ - 5) { position.Z = HalfSizeZ - 5; hit = true; }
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
        static uint Mix(uint h) { h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16; return h; }
        static uint Hash(int i, int j, int salt) { return Mix((uint)i * 73856093u ^ Mix((uint)j * 19349663u ^ (uint)salt * 83492791u)); }
        static float U(uint h, int k) { return (Mix(h + (uint)k * 0x9E3779B9u) & 0xFFFFFF) / 16777216f; }

        bool InPlay(float x, float z, float inset) { return Math.Abs(x) < HalfSizeX - inset && Math.Abs(z) < HalfSizeZ - inset; }

        float LakeQ(float x, float z, out int idx)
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

        bool Occupied(float x, float z, float r)
        {
            int i0 = (int)((x - r - GX0) / CellSize), i1 = (int)((x + r - GX0) / CellSize);
            int j0 = (int)((z - r - GZ0) / CellSize), j1 = (int)((z + r - GZ0) / CellSize);
            for (int j = Math.Max(0, j0); j <= Math.Min(_nz - 1, j1); j++)
                for (int i = Math.Max(0, i0); i <= Math.Min(_nx - 1, i1); i++)
                    if (_occ[j * _nx + i]) return true;
            return false;
        }

        void MarkOcc(float x, float z, float r)
        {
            int i0 = (int)((x - r - GX0) / CellSize), i1 = (int)((x + r - GX0) / CellSize);
            int j0 = (int)((z - r - GZ0) / CellSize), j1 = (int)((z + r - GZ0) / CellSize);
            for (int j = Math.Max(0, j0); j <= Math.Min(_nz - 1, j1); j++)
                for (int i = Math.Max(0, i0); i <= Math.Min(_nx - 1, i1); i++)
                    _occ[j * _nx + i] = true;
        }

        void Add(PT t, float x, float z, uint h, float sMin, float sMax, float sink)
        {
            float s = MathX.Lerp(sMin, sMax, U(h, 11));
            _inst.Add(new Inst
            {
                Type = (byte)t, Var = (byte)(Mix(h + 5u) % (uint)TypeVariants[(int)t]),
                X = x, Z = z, Y = GetHeight(x, z) - sink * s, Yaw = U(h, 12) * 6.2831853f, S = s, Hash = h
            });
        }

        delegate void SiteFn(float x, float z, uint h);

        void Jitter(float spacing, int salt, float x0, float x1, float z0, float z1, SiteFn fn)
        {
            int ni = (int)((x1 - x0) / spacing), nj = (int)((z1 - z0) / spacing);
            for (int j = 0; j < nj; j++)
                for (int i = 0; i < ni; i++)
                {
                    uint h = Hash(i, j, salt + Seed * 31);
                    fn(x0 + (i + U(h, 0)) * spacing, z0 + (j + U(h, 1)) * spacing, h);
                }
        }

        void ChooseSpawn()
        {
            Vector3 best = new Vector3(-410, 0, 0);
            float bestScore = float.MaxValue;
            for (int k = 0; k < 120; k++)
            {
                float x = -440f + (k % 12) * 6f, z = -50f + (k / 12) * 10f;
                int li;
                float q = LakeQ(x, z, out li);
                if (q < 2.2f) continue;
                if (GetRegion(x, z) != Region.Forest) continue;
                float ny = GetNormal(x, z).Y;
                float score = (1f - ny) * 100f + Math.Abs(z) * 0.02f + Math.Abs(x + 410f) * 0.02f;
                if (score < bestScore) { bestScore = score; best = new Vector3(x, 0, z); }
            }
            best.Y = GetHeight(best.X, best.Z);
            PlayerSpawn = best;
        }

        // ---------------------------------------------------------------- vegetation & props
        void Populate()
        {
            float ax0 = GX0 + 8, ax1 = GX1 - 8, az0 = GZ0 + 8, az1 = GZ1 - 8;
            float px0 = -HalfSizeX - 30, px1 = HalfSizeX + 30, pz0 = -HalfSizeZ - 30, pz1 = HalfSizeZ + 30;

            // trees
            Jitter(6.5f, 1, ax0, ax1, az0, az1, (x, z, h) =>
            {
                int li; float q = LakeQ(x, z, out li);
                if (q < 1.3f) return;
                float hh = GetHeight(x, z);
                if (hh > 135f) return;
                Vector3 n = GetNormal(x, z);
                if (n.Y < 0.76f) return;
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                float clump = _nTree.Fbm(x / 60f, z / 60f, 3);
                float mt = MountainT(x, z);
                float dens = wf * C01(0.6f + 0.6f * clump) + ww * C01(0.12f + 0.55f * clump) + wp * (0.012f + (clump > 0.5f ? 0.12f : 0f));
                dens *= 1f - S(95f, 135f, hh);
                if (mt > 0.2f) dens = Math.Max(dens * 0.7f, 0.3f * (1f - S(95f, 135f, hh)) * (wf + ww * 0.6f + wp * 0.2f));
                if (q < 1.8f) dens *= 0.5f;
                if (U(h, 2) > dens) return;
                if (Occupied(x, z, 2f)) return;
                float r = U(h, 3);
                float snow = S(0.35f, 0.7f, ww) + S(80f, 110f, hh);
                PT t;
                if (snow > 0.5f) t = r < 0.88f ? PT.SnowPine : PT.Dead;
                else if (wf >= ww && wf >= wp)
                {
                    float pB = 0.08f + 0.5f * S(0.15f, 0.5f, _nG.Sample(x / 95f + 3f, z / 95f));
                    float pO = 0.15f + 0.35f * S(0.1f, 0.45f, _nG.Sample(x / 80f - 9f, z / 80f + 2f));
                    t = r < 0.03f ? PT.Dead : r < 0.03f + pB ? PT.Birch : r < 0.03f + pB + pO ? PT.Oak : PT.Pine;
                    if (mt > 0.3f) t = r < 0.85f ? PT.Pine : PT.Dead;
                }
                else if (wp > ww) t = r < 0.55f ? PT.Oak : r < 0.9f ? PT.Birch : PT.Dead;
                else t = r < 0.7f ? PT.SnowPine : r < 0.85f ? PT.Pine : PT.Dead;
                MarkOcc(x, z, 2.2f);
                Add(t, x, z, h, 0.78f, 1.22f, 0.12f);
            });

            // boulders & rocks
            Jitter(34f, 2, ax0, ax1, az0, az1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.15f) return;
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                float mt = MountainT(x, z);
                float dens = 0.1f * wf + 0.14f * ww + 0.2f * wp + 0.5f * S(0.1f, 0.5f, mt);
                if (U(h, 2) > dens || Occupied(x, z, 3f)) return;
                MarkOcc(x, z, 3f);
                Add(GetSnowAmount(x, z) > 0.55f ? PT.SnowRock : PT.Boulder, x, z, h, ww > 0.5f ? 1.6f : 0.8f, ww > 0.5f ? 2.4f : 1.3f, 0.12f);
            });
            Jitter(12f, 3, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.05f) return;
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                float rocky = S(0.2f, 0.6f, _nG.Sample(x / 70f + 20f, z / 70f));
                float dens = 0.1f * wf + 0.09f * ww + (0.05f + 0.25f * rocky) * wp + 0.3f * S(0.1f, 0.5f, MountainT(x, z));
                if (U(h, 2) > dens || Occupied(x, z, 1f)) return;
                MarkOcc(x, z, 1f);
                PT t = GetSnowAmount(x, z) > 0.55f ? PT.SnowRock : (wf > 0.5f && U(h, 4) < 0.6f) ? PT.MossyRock : PT.Rock;
                Add(t, x, z, h, 0.6f, 1.4f, 0.15f);
            });

            // logs / stumps
            Jitter(26f, 4, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.3f) return;
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                if (U(h, 2) > 0.24f * wf + 0.05f * ww || Occupied(x, z, 2.5f)) return;
                MarkOcc(x, z, 2.5f);
                Add(U(h, 5) < 0.5f ? PT.Log : PT.Stump, x, z, h, 0.85f, 1.2f, 0.05f);
            });

            // bushes (+ snow mounds in winter)
            Jitter(8f, 5, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.2f) return;
                if (GetNormal(x, z).Y < 0.8f) return;
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                float clump = _nTree.Fbm(x / 60f, z / 60f, 3);
                float dens = wf * 0.3f * C01(0.6f + clump) + wp * 0.05f + ww * 0.12f;
                if (U(h, 2) > dens || Occupied(x, z, 0.8f)) return;
                Add(GetSnowAmount(x, z) > 0.5f ? PT.SnowBush : PT.Bush, x, z, h, 0.75f, 1.3f, 0.08f);
            });
            Jitter(20f, 6, px0, px1, pz0, pz1, (x, z, h) =>
            {
                if (!InPlay(x, z, 20f)) return;
                int li; if (LakeQ(x, z, out li) < 1.25f) return;
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                if (GetSnowAmount(x, z) > 0.4f) return;
                if (U(h, 2) > wf * 0.32f + wp * 0.09f || Occupied(x, z, 1f)) return;
                MarkOcc(x, z, 1f);
                Add(PT.Berry, x, z, h, 0.85f, 1.15f, 0.05f);
            });

            // grass, tall grass, flowers, mushrooms (detail; playable area only)
            Jitter(1.5f, 7, px0, px1, pz0, pz1, (x, z, h) =>
            {
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                if (ww > 0.75f) return;
                int li; if (LakeQ(x, z, out li) < 1.08f) return;
                float snow = GetSnowAmount(x, z);
                if (snow > 0.45f) return;
                if (GetNormal(x, z).Y < 0.8f) return;
                float clearing = C01(-_nTree.Fbm(x / 60f, z / 60f, 3) * 1.4f + 0.15f);
                float dens = wf * (0.1f + 0.6f * clearing) + wp * 0.32f + ww * 0.25f;
                dens *= 1f - snow * 2f;
                if (U(h, 2) > dens) return;
                Add(PT.Grass, x, z, h, 1.0f, 1.7f, 0.02f);
            });
            Jitter(1.4f, 8, px0, px1, pz0, pz1, (x, z, h) =>
            {
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                if (wp < 0.2f && wf < 0.3f) return;
                int li; if (LakeQ(x, z, out li) < 1.1f) return;
                if (GetNormal(x, z).Y < 0.82f || GetSnowAmount(x, z) > 0.3f) return;
                float clearing = C01(-_nTree.Fbm(x / 60f, z / 60f, 3) * 1.4f + 0.1f);
                float dens = wp * C01(0.45f + 0.6f * _nG.Fbm(x / 50f, z / 50f, 2)) + wf * 0.12f * clearing;
                if (U(h, 2) > dens) return;
                Add(PT.TallGrass, x, z, h, 0.9f, 1.5f, 0.03f);
            });
            Jitter(6f, 9, px0, px1, pz0, pz1, (x, z, h) =>
            {
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                int li; if (LakeQ(x, z, out li) < 1.1f || GetSnowAmount(x, z) > 0.3f) return;
                float meadow = S(0.05f, 0.45f, _nG.Sample(x / 40f - 30f, z / 40f));
                float clearing = C01(-_nTree.Fbm(x / 60f, z / 60f, 3) * 1.4f);
                if (U(h, 2) > wp * 0.3f * meadow + wf * 0.3f * clearing) return;
                Add(PT.Flowers, x, z, h, 0.8f, 1.2f, 0.02f);
            });
            Jitter(7f, 10, px0, px1, pz0, pz1, (x, z, h) =>
            {
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                if (wf < 0.5f) return;
                int li; if (LakeQ(x, z, out li) < 1.2f) return;
                if (U(h, 2) > 0.12f * C01(0.4f + _nTree.Fbm(x / 60f, z / 60f, 3))) return;
                Add(PT.Mushrooms, x, z, h, 0.8f, 1.3f, 0.01f);
            });

            // ice crystals in winter
            Jitter(18f, 11, px0, px1, pz0, pz1, (x, z, h) =>
            {
                if (GetSnowAmount(x, z) < 0.7f) return;
                int li; if (LakeQ(x, z, out li) < 1.15f) return;
                if (U(h, 2) > 0.14f || Occupied(x, z, 1f)) return;
                MarkOcc(x, z, 1f);
                Add(PT.Ice, x, z, h, 0.7f, 1.3f, 0.05f);
            });

            // reeds around open lakes, ice crystals on the frozen lake shore
            for (int li = 0; li < _lakes.Count; li++)
            {
                var l = _lakes[li];
                float circ = 6.2831853f * l.R;
                int n = (int)(circ / (l.Frozen ? 9f : 1.6f));
                for (int k = 0; k < n; k++)
                {
                    uint h = Hash(k, li, 555 + Seed);
                    float a = (k + U(h, 0) * 0.8f) / n * 6.2831853f;
                    float qq = l.Frozen ? 1.08f + 0.15f * U(h, 1) : 0.9f + 0.22f * U(h, 1);
                    float rr = l.RadiusAt(a) * qq;
                    float x = l.Cx + (float)Math.Cos(a) * rr, z = l.Cz + (float)Math.Sin(a) * rr;
                    if (l.Frozen) { if (U(h, 3) < 0.5f) Add(PT.Ice, x, z, h, 0.7f, 1.2f, 0.05f); continue; }
                    if (_nG.Sample(a * 2.3f + li * 10f, 0.5f) < -0.35f) continue; // gaps along the shore
                    var inst = new Inst { Type = (byte)PT.Reeds, Var = (byte)(Mix(h) % 2u), X = x, Z = z, Y = Math.Max(GetHeight(x, z), l.W - 0.6f) - 0.05f, Yaw = U(h, 4) * 6.283f, S = 0.8f + 0.5f * U(h, 5), Hash = h };
                    _inst.Add(inst);
                }
            }
        }

        // ---------------------------------------------------------------- nests
        void PlanNests(Rng rng)
        {
            // player / free ground nests
            var sp = PlayerSpawn;
            _nestPlan.Add(new NestPlan { Inst = -1, Ground = new Vector3(sp.X + 2.4f, 0, sp.Z + 1.3f), Region = Region.Forest, Species = null });
            AddGroundNest(rng, Region.Forest, null, -470f, -300f, 180f);
            AddGroundNest(rng, Region.Winter, null, -120f, 120f, 250f);
            AddGroundNest(rng, Region.Plains, null, 260f, 480f, 250f);

            Pick(rng, Region.Forest, "robin", 3, PT.Oak, PT.Birch);
            Pick(rng, Region.Forest, "blue_jay", 2, PT.Pine, PT.Oak);
            Pick(rng, Region.Forest, "woodpecker", 2, PT.Dead, PT.Birch);
            Pick(rng, Region.Forest, "owl", 2, PT.Oak, PT.Dead);
            Pick(rng, Region.Forest, "magpie", 2, PT.Birch, PT.Oak);
            Pick(rng, Region.Winter, "owl", 1, PT.SnowPine, PT.Dead);
            Pick(rng, Region.Winter, "magpie", 1, PT.SnowPine, PT.Dead);
            Pick(rng, Region.Plains, "robin", 1, PT.Oak, PT.Birch);
            Pick(rng, Region.Plains, "magpie", 1, PT.Birch, PT.Oak);
            // geese nest on the ground near the plains pond
            var pond = _lakes[_lakes.Count - 1];
            for (int k = 0; k < 3; k++)
            {
                float a = rng.Range(0f, 6.283f);
                float rr = pond.RadiusAt(a) * 1.25f;
                _nestPlan.Add(new NestPlan { Inst = -1, Ground = new Vector3(pond.Cx + (float)Math.Cos(a) * rr, 0, pond.Cz + (float)Math.Sin(a) * rr), Region = Region.Plains, Species = "wild_goose" });
            }
        }

        void AddGroundNest(Rng rng, Region region, string species, float x0, float x1, float zr)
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

        void Pick(Rng rng, Region region, string species, int count, PT a, PT b)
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

        // ---------------------------------------------------------------- resources
        void BuildResources(Rng rng)
        {
            for (int i = 0; i < _inst.Count; i++)
            {
                var it = _inst[i];
                if (!InPlay(it.X, it.Z, 15f)) continue;
                PT t = (PT)it.Type;
                if (t == PT.Berry && U(it.Hash, 20) < 0.45f)
                    AddRes(ResourceKind.Berries, it.X + (float)Math.Cos(it.Yaw) * 1.1f * it.S, it.Z + (float)Math.Sin(it.Yaw) * 1.1f * it.S);
                else if (t == PT.Oak && U(it.Hash, 20) < 0.18f)
                    AddRes(ResourceKind.Acorns, it.X + (float)Math.Cos(it.Yaw) * 2.4f, it.Z + (float)Math.Sin(it.Yaw) * 2.4f);
                else if (t == PT.Ice && U(it.Hash, 20) < 0.35f)
                    AddRes(ResourceKind.IceCrystals, it.X + 0.9f, it.Z + 0.4f);
            }
            Jitter(28f, 40, -HalfSizeX + 15, HalfSizeX - 15, -HalfSizeZ + 15, HalfSizeZ - 15, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.15f) return;
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                if (U(h, 2) < wp * 0.45f + wf * 0.1f + ww * 0.05f) AddRes(ResourceKind.Seeds, x, z);
                else if (U(h, 3) < 0.035f) AddRes(ResourceKind.Feathers, x, z);
            });
            for (int li = 0; li < _lakes.Count; li++)
            {
                var l = _lakes[li];
                int n = l.Frozen ? 6 : 8;
                for (int k = 0; k < n; k++)
                {
                    float a = (k + rng.Range(0f, 0.6f)) / n * 6.2831853f;
                    float rr = l.RadiusAt(a) * (l.Frozen ? 0.95f : 1.0f);
                    float x = l.Cx + (float)Math.Cos(a) * rr, z = l.Cz + (float)Math.Sin(a) * rr;
                    ResourceSpawns.Add(new ResourceSpawn { Kind = l.Frozen && k % 2 == 1 ? ResourceKind.IceCrystals : ResourceKind.Water, Position = new Vector3(x, Math.Max(GetHeight(x, z), l.W), z), Region = GetRegion(x, z) });
                }
            }
            // a few starter items right next to the spawn
            var s = PlayerSpawn;
            AddRes(ResourceKind.Seeds, s.X + 3f, s.Z - 2f);
            AddRes(ResourceKind.Berries, s.X - 3f, s.Z + 2.5f);
            AddRes(ResourceKind.Feathers, s.X + 1f, s.Z + 4f);
        }

        void AddRes(ResourceKind k, float x, float z)
        {
            float wh; bool fr;
            if (k != ResourceKind.Water && k != ResourceKind.IceCrystals && GetWater(x, z, out wh, out fr)) return;
            ResourceSpawns.Add(new ResourceSpawn { Kind = k, Position = new Vector3(x, GetGroundHeight(x, z), z), Region = GetRegion(x, z) });
        }

        // ---------------------------------------------------------------- perches / nests / colliders
        static bool IsTree(PT t) { return t == PT.Pine || t == PT.SnowPine || t == PT.Oak || t == PT.Birch || t == PT.Dead; }

        /// <summary>Builds Perches, Nests and colliders. prefabs == null uses nominal sizes (CPU only);
        /// LoadGraphics calls it again with the real prefabs so perch/nest points sit on actual branches.</summary>
        void BuildPerchesNestsColliders(BirdGame.Content.Environment.EnvironmentModels prefabs)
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
                if (IsTree(t) || t == PT.Rock || t == PT.Boulder || t == PT.SnowRock || t == PT.MossyRock || t == PT.Stump || t == PT.Ice)
                {
                    float r = pf != null ? pf.CollisionRadius : NomRadius[(int)t];
                    float hh = pf != null ? pf.CollisionHeight : NomHeight[(int)t];
                    if (r > 0.01f) AddCol(it.X, it.Z, it.Y, r * it.S, Math.Max(0.3f, hh * it.S));
                }
                else if (t == PT.Log)
                {
                    float len = pf != null ? pf.BoundRadius / 0.55f : 3.5f;
                    float r = (pf != null ? pf.CollisionRadius / 1.2f : 0.3f) * it.S;
                    float cx = (float)Math.Cos(it.Yaw), cz = -(float)Math.Sin(it.Yaw);
                    for (int k = -1; k <= 1; k++) AddCol(it.X + cx * k * len * 0.33f * it.S, it.Z + cz * k * len * 0.33f * it.S, it.Y, r * 1.1f, r * 2f);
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
                else if ((t == PT.Boulder || t == PT.Stump || t == PT.Log || t == PT.SnowRock || (t == PT.Rock && U(h, 30) < 0.3f)) && pf != null && pf.Perches.Count > 0)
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

        void AddCol(float x, float z, float y0, float r, float h)
        {
            _cols.Add(new Col { X = x, Z = z, Y0 = y0, R = r, H = h });
            if (r > _maxColR) _maxColR = r;
        }

        static BirdGame.Content.Environment.Prefab PrefabOf(BirdGame.Content.Environment.EnvironmentModels prefabs, Inst it)
        {
            if (prefabs == null) return null;
            BirdGame.Content.Environment.Prefab[] arr;
            if (!prefabs.Sets.TryGetValue(TypeSet[it.Type], out arr) || arr.Length == 0) return null;
            return arr[it.Var % arr.Length];
        }
    }
}
