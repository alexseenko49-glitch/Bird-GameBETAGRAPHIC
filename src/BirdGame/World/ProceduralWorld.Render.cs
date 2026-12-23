using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.Content.Environment;

namespace BirdGame.World
{
    /// <summary>
    /// Graphics side of the Forest Valley: chunked terrain (100 m chunks, 4 LODs with skirts, vertex-colour splat
    /// [grass, snow, rock, dirt]), a coarse horizon ring, lake water / ice meshes and instanced props gathered per
    /// 64 m cell with per-instance LOD and distance culling (honours ViewDistance, DetailDensity, DetailDistance).
    /// </summary>
    public abstract partial class ProceduralWorld
    {
        const int ChunkCells = 50;                       // 100 m
        static readonly int[] LodStep = { 1, 2, 5, 10 };
        const float PropCell = 64f;

        EnvironmentModels _env;
        Material _terrainMat;
        Mesh[,][] _chunks;                               // [cz, cx][lod]
        Vector3[,] _chunkMin, _chunkMax;
        Mesh _ring;
        readonly List<Mesh> _water = new List<Mesh>();
        readonly List<Material> _waterMat = new List<Material>();

        sealed class Group { public int Key; public Matrix4x4[] M; public Vector3[] P; public bool Detail; }
        sealed class Cell { public Vector3 Min, Max; public readonly List<Group> Groups = new List<Group>(); }
        Cell[] _cells;
        Prefab[] _prefabOfKey;                            // key = type * 8 + variant
        PT[] _typeOfKey;
        int[] _bufKey;                                    // key whose buffers are used: types sharing a prefab share one draw call
        Matrix4x4[][] _buf;                               // [key * 4 + lod]
        int[] _cnt;
        Matrix4x4[] _nestMats;
        Prefab _nestPrefab;

        public int TerrainTriangles { get; private set; }

        /// <summary>Terrain material of this map (layers: 0 ground, 1 snow (sparkles), 2 rock, 3 soil). Default: grass/snow/rock/dirt.</summary>
        protected virtual Material CreateTerrainMaterial(EnvironmentModels env) { return env.Mat.Terrain; }
        // ---------------- nature kit (scanned vegetation); maps opt in by overriding SetupKit
        NatureKit _kit;
        GroundCover _cover;
        /// <summary>Per prop type: kit prefabs that replace the EnvironmentModels set (up to 8). An empty array hides the type (the generated
        /// instances stay in the world data), null keeps the old models. Fill in <see cref="SetupKit"/>.</summary>
        protected readonly Prefab[][] KitSets = new Prefab[(int)PT.Count][];
        /// <summary>Fills KitSets and the ground cover layers. Only called when the kit files exist. Must not change world data.</summary>
        protected virtual void SetupKit(NatureKit kit, List<CoverLayer> cover) { }
        /// <summary>Which kit prefab an instance uses (render, perches, collision). Must be deterministic.</summary>
        protected virtual int KitVariant(Inst it, int count) { return (int)(Mix(it.Hash ^ 0x5bd1e995u) % (uint)count); }
        int VariantOf(Inst it) { var k = KitSets[it.Type]; return k == null || k.Length == 0 ? it.Var % 8 : Math.Min(7, KitVariant(it, Math.Min(8, k.Length))); }
        /// <summary>True when the terrain material has 5-6 layers: SplatExtra then supplies the weights of layers 4 and 5 through the vertex UVs.</summary>
        protected bool ExtraLayers;
        /// <summary>Weights of terrain layers 4 and 5; w holds layers 0-3 and must be reduced so that all six add up to 1.</summary>
        protected virtual Vector2 SplatExtra(float x, float z, float h, Vector3 n, ref Vector4 w) { return Vector2.Zero; }

        /// <summary>Kit trees for the mountain sides that are too steep for the world's own trees (render only, never collide; outside the playable
        /// rectangle). Set in SetupKit.</summary>
        protected string[] SlopeTrees;
        /// <summary>Prepared prefabs instead of SlopeTrees (recoloured autumn trees).</summary>
        protected Prefab[] SlopeSet;
        /// <summary>Share of slope trees at a point, 0..1 (sea, lava fields, open plains).</summary>
        protected virtual float SlopeDensity(float x, float z, float h) { return 1f; }
        /// <summary>Height (m) where the slope forest ends.</summary>
        protected float TreeLine = 135f;
        sealed class SlopeCell { public Vector3 Min, Max; public Matrix4x4[] M; public Vector3[] P; public byte[] V; }
        readonly List<SlopeCell> _slope = new List<SlopeCell>();
        Prefab[] _slopePrefabs;
        Matrix4x4[][] _slopeBuf; int[] _slopeCnt;

        /// <summary>Moves bare rock below the tree line into undergrowth and scree; cliffs stay rock.</summary>
        protected void SlopeGreen(float x, float z, float h, Vector3 n, ref Vector4 w, ref float under)
        {
            float line = TreeLine + 28f * _nB.Sample(x / 70f + 3f, z / 70f);
            float green = S(line + 25f, line - 25f, h) * S(.42f, .62f, n.Y + .10f * _nB.Sample(x / 17f, z / 17f)) * .92f, rock = w.Z * green;
            if (rock <= 0f) return;
            float scree = .28f * S(-.1f, .4f, _nC.Sample(x / 31f, z / 31f));
            w.Z -= rock; under += rock * (1f - scree); w.W += rock * scree;
        }

        void BuildSlopeForest()
        {
            if (SlopeTrees == null && SlopeSet == null || _kit == null) return;
            _slopePrefabs = SlopeSet ?? _kit.Set(SlopeTrees);
            if (_slopePrefabs.Length == 0) return;
            const float ext = 1500f, cell = 150f, step = 8.5f;
            int nc = (int)(2 * ext / cell);
            var cells = new SlopeCell[nc * nc];
            Parallel.For(0, nc * nc, c =>
            {
                float x0 = -ext + (c % nc) * cell, z0 = -ext + (c / nc) * cell;
                if (Math.Abs(x0 + cell * .5f) < HalfSizeX - cell && Math.Abs(z0 + cell * .5f) < HalfSizeZ - cell) return;
                var m = new List<Matrix4x4>(); var p = new List<Vector3>(); var v = new List<byte>();
                float mn = float.MaxValue, mx = float.MinValue; int k = (int)(cell / step);
                for (int j = 0; j < k; j++)
                    for (int i = 0; i < k; i++)
                    {
                        uint q = Hash(c, j * k + i, 4711 + Seed);
                        float x = x0 + (i + U(q, 0)) * step, z = z0 + (j + U(q, 1)) * step;
                        if (Math.Abs(x) < HalfSizeX + 12f && Math.Abs(z) < HalfSizeZ + 12f) continue;
                        bool field = x > GX0 + 4 && x < GX1 - 4 && z > GZ0 + 4 && z < GZ1 - 4;
                        float h = field ? GetHeight(x, z) : BaseHeight(x, z);
                        float line = TreeLine + 28f * _nB.Sample(x / 70f + 3f, z / 70f);
                        float d = S(line + 12f, line - 40f, h) * .85f * C01(.75f + .9f * _nTree.Sample(x / 55f, z / 55f));
                        if (U(q, 2) > d || U(q, 2) > d * SlopeDensity(x, z, h)) continue;
                        float e = 6f, hx = (field ? GetHeight(x + e, z) : BaseHeight(x + e, z)) - h, hz = (field ? GetHeight(x, z + e) : BaseHeight(x, z + e)) - h;
                        float ny = e / (float)Math.Sqrt(e * e + hx * hx + hz * hz);
                        if (ny < .44f) continue;
                        float s = (.55f + .6f * U(q, 3)) * (.55f + .45f * S(line, line - 60f, h));
                        m.Add(Matrix4x4.CreateScale(s) * Matrix4x4.CreateRotationY(U(q, 4) * 6.283f) * Matrix4x4.CreateTranslation(x, h - .4f, z)); p.Add(new Vector3(x, h, z)); v.Add((byte)(q % (uint)_slopePrefabs.Length));
                        mn = Math.Min(mn, h); mx = Math.Max(mx, h);
                    }
                if (m.Count > 0) cells[c] = new SlopeCell { Min = new Vector3(x0, mn, z0), Max = new Vector3(x0 + cell, mx + 18f, z0 + cell), M = m.ToArray(), P = p.ToArray(), V = v.ToArray() };
            });
            foreach (var c in cells) if (c != null) _slope.Add(c);
            _slopeBuf = new Matrix4x4[_slopePrefabs.Length * 4][]; _slopeCnt = new int[_slopeBuf.Length];
        }

        void RenderSlopeForest(SceneRenderer r, Vector3 cp, float far, float kitLod, ref int tris, ref int draws)
        {
            if (_slopeCnt == null) return;
            Array.Clear(_slopeCnt, 0, _slopeCnt.Length);
            foreach (var c in _slope)
            {
                if (BoxDist(cp, c.Min, c.Max) > far || !r.IsVisible((c.Min + c.Max) * .5f, (c.Max - c.Min).Length() * .5f)) continue;
                for (int i = 0; i < c.M.Length; i++)
                {
                    float d = Vector3.Distance(cp, c.P[i]);
                    if (d > far) continue;
                    var pf = _slopePrefabs[c.V[i]];
                    int lod = pf.Lods.Length - 1;
                    for (int k = 1; k < pf.Lods.Length - 1; k++) if (d < pf.LodDistances[k] * kitLod) { lod = k; break; }
                    int b = c.V[i] * 4 + lod;
                    var a = _slopeBuf[b];
                    if (a == null) _slopeBuf[b] = a = new Matrix4x4[256];
                    if (_slopeCnt[b] == a.Length) { Array.Resize(ref a, a.Length * 2); _slopeBuf[b] = a; }
                    a[_slopeCnt[b]++] = c.M[i];
                }
            }
            for (int b = 0; b < _slopeCnt.Length; b++)
                if (_slopeCnt[b] > 0)
                    foreach (var part in _slopePrefabs[b / 4].Lods[b % 4].Parts) { r.DrawInstanced(part.Mesh, part.Material, _slopeBuf[b], _slopeCnt[b]); tris += part.Mesh.IndexCount / 3 * _slopeCnt[b]; draws++; }
        }

        /// <summary>Render only: how densely trees stand at each height field vertex, 0..1 (crown discs added up, soft edges). It travels to the
        /// terrain shader as the length of the normal minus 1: litter and shade under the canopy at any distance.</summary>
        float[] TreeShade()
        {
            var d = new float[_nx * _nz];
            Action<float, float, float, float> disc = (x, z, r, a) =>
            {
                int i0 = Math.Max(0, (int)((x - r - GX0) / CellSize)), i1 = Math.Min(_nx - 1, (int)((x + r - GX0) / CellSize) + 1), j0 = Math.Max(0, (int)((z - r - GZ0) / CellSize)), j1 = Math.Min(_nz - 1, (int)((z + r - GZ0) / CellSize) + 1);
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                {
                    float dx = GX0 + i * CellSize - x, dz = GZ0 + j * CellSize - z, q = (dx * dx + dz * dz) / (r * r);
                    if (q < 1f) d[j * _nx + i] += a * (1f - q);
                }
            };
            foreach (var it in _inst)
            {
                float r = 0f;
                switch ((PT)it.Type)
                {
                    case PT.Pine: case PT.SnowPine: case PT.SnowSpruce: case PT.FrostPine: r = 4.2f; break;
                    case PT.Oak: case PT.Birch: case PT.IvyTree: r = 5.5f; break;
                    case PT.GiantOak: case PT.GiantPine: r = 9f; break;
                    case PT.Bush: case PT.Berry: case PT.SnowBush: r = 1.9f; break;
                }
                if (r > 0f && it.S > 0.05f) disc(it.X, it.Z, Math.Max(2.2f, r * it.S), 0.75f);
            }
            foreach (var c in _slope) foreach (var p in c.P) disc(p.X, p.Z, 4.2f, 0.6f);
            for (int i = 0; i < d.Length; i++) d[i] = Math.Min(1f, d[i]);
            return d;
        }

        /// <summary>Terrain splat weights (layer0, snow, rock, layer3) at a heightfield vertex.</summary>
        protected abstract Vector4 Splat(float x, float z, float h, Vector3 n);

        /// <summary>Builds GPU resources (meshes, textures). Call once on the GL thread before Render.</summary>
        public override void LoadGraphics(BirdEngine.Core.Engine engine)
        {
            if (_env != null) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var coverLayers = new List<CoverLayer>();
            if (NatureKit.Available(engine)) { _kit = new NatureKit(engine); SetupKit(_kit, coverLayers); }
            float kitMs = (float)sw.Elapsed.TotalMilliseconds;
            var needed = new HashSet<string> { "nest" };
            foreach (var it in _inst) if (KitSets[it.Type] == null) needed.Add(SetName(it.Type));
            _env = new EnvironmentModels(engine, needed);
            _terrainMat = CreateTerrainMaterial(_env);
            if (coverLayers.Count > 0) _cover = new GroundCover(coverLayers, Seed, GetHeight, GetNormal, (x, z, rad) => NearNestOrSpawn(x, z, rad) || (ClearZones.Count > 0 && InClearZone(x, z)));
            var gl = engine.GL;

            float envMs = (float)sw.Elapsed.TotalMilliseconds;
            // ---------------- terrain
            var normals = new Vector3[_nx * _nz];
            var splat = new Vector4[_nx * _nz];
            var splat2 = ExtraLayers ? new Vector2[_nx * _nz] : null;
            Parallel.For(0, _nz, j =>
            {
                for (int i = 0; i < _nx; i++)
                {
                    int k = j * _nx + i;
                    float hl = _h[j * _nx + Math.Max(0, i - 1)], hr = _h[j * _nx + Math.Min(_nx - 1, i + 1)];
                    float hd = _h[Math.Max(0, j - 1) * _nx + i], hu = _h[Math.Min(_nz - 1, j + 1) * _nx + i];
                    var n = Vector3.Normalize(new Vector3(hl - hr, 2f * CellSize, hd - hu));
                    normals[k] = n;
                    splat[k] = Splat(GX0 + i * CellSize, GZ0 + j * CellSize, _h[k], n);
                    if (splat2 != null) splat2[k] = SplatExtra(GX0 + i * CellSize, GZ0 + j * CellSize, _h[k], n, ref splat[k]);
                }
            });
            BuildSlopeForest();
            var shade = TreeShade();
            for (int k = 0; k < normals.Length; k++) normals[k] *= 1f + shade[k];
            int ncx = (_nx - 1) / ChunkCells, ncz = (_nz - 1) / ChunkCells;
            _chunks = new Mesh[ncz, ncx][];
            _chunkMin = new Vector3[ncz, ncx]; _chunkMax = new Vector3[ncz, ncx];
            for (int cz = 0; cz < ncz; cz++)
                for (int cx = 0; cx < ncx; cx++)
                {
                    _chunks[cz, cx] = new Mesh[LodStep.Length];
                    float mn = float.MaxValue, mx = float.MinValue;
                    for (int j = 0; j <= ChunkCells; j++)
                        for (int i = 0; i <= ChunkCells; i++)
                        {
                            float h = _h[(cz * ChunkCells + j) * _nx + cx * ChunkCells + i];
                            if (h < mn) mn = h; if (h > mx) mx = h;
                        }
                    _chunkMin[cz, cx] = new Vector3(GX0 + cx * ChunkCells * CellSize, mn, GZ0 + cz * ChunkCells * CellSize);
                    _chunkMax[cz, cx] = new Vector3(GX0 + (cx + 1) * ChunkCells * CellSize, mx, GZ0 + (cz + 1) * ChunkCells * CellSize);
                    for (int l = 0; l < LodStep.Length; l++)
                    {
                        var md = BuildChunk(cx, cz, LodStep[l], normals, splat, splat2);
                        if (l == 0) TerrainTriangles += md.TriangleCount;
                        _chunks[cz, cx][l] = new Mesh(gl, md);
                    }
                }
            _ring = new Mesh(gl, BuildRing());

            float terrMs = (float)sw.Elapsed.TotalMilliseconds;
            // ---------------- water
            foreach (var l in _lakes)
            {
                _water.Add(new Mesh(gl, BuildWater(l)));
                _waterMat.Add(l.Frozen ? _env.Mat.FrozenWater : _env.Mat.Water);
            }
            foreach (var st in _streams)
            {
                var md = BuildStream(st);
                if (md.VertexCount == 0) continue;
                _water.Add(new Mesh(gl, md));
                _waterMat.Add(st.Frozen ? _env.Mat.FrozenWater : _env.Mat.Water);
            }

            // ---------------- real prefab data for perches / nests / colliders
            BuildPerchesNestsColliders(_env);

            // ---------------- prop cells
            int keys = (int)PT.Count * 8;
            _prefabOfKey = new Prefab[keys];
            _typeOfKey = new PT[keys];
            for (int t = 0; t < (int)PT.Count; t++)
            {
                Prefab[] arr = KitSets[t];
                if (arr != null && arr.Length == 0) continue;
                if (arr == null && !_env.Sets.TryGetValue(SetName(t), out arr)) continue;
                for (int v = 0; v < 8; v++) { _prefabOfKey[t * 8 + v] = arr[v % arr.Length]; _typeOfKey[t * 8 + v] = (PT)t; }
            }
            _bufKey = new int[keys];
            for (int k = 0; k < keys; k++) { _bufKey[k] = k; for (int j = 0; j < k && _prefabOfKey[k] != null; j++) if (ReferenceEquals(_prefabOfKey[j], _prefabOfKey[k])) { _bufKey[k] = j; break; } }
            int pcx = (int)Math.Ceiling((GX1 - GX0) / PropCell), pcz = (int)Math.Ceiling((GZ1 - GZ0) / PropCell);
            var lists = new Dictionary<long, List<int>>();
            for (int i = 0; i < _inst.Count; i++)
            {
                var it = _inst[i];
                int ci = Math.Max(0, Math.Min(pcx - 1, (int)((it.X - GX0) / PropCell)));
                int cj = Math.Max(0, Math.Min(pcz - 1, (int)((it.Z - GZ0) / PropCell)));
                long key = ((long)(cj * pcx + ci) << 16) | (long)(it.Type * 8 + VariantOf(it));
                List<int> li;
                if (!lists.TryGetValue(key, out li)) { li = new List<int>(); lists[key] = li; }
                li.Add(i);
            }
            _cells = new Cell[pcx * pcz];
            for (int c = 0; c < _cells.Length; c++)
            {
                int ci = c % pcx, cj = c / pcx;
                _cells[c] = new Cell { Min = new Vector3(GX0 + ci * PropCell, float.MaxValue, GZ0 + cj * PropCell), Max = new Vector3(GX0 + (ci + 1) * PropCell, float.MinValue, GZ0 + (cj + 1) * PropCell) };
            }
            float spawnScale = engine.Renderer != null ? Math.Max(1f, Math.Min(3f, engine.Renderer.DetailSpawnScale)) : 1f;
            var sortedKeys = new List<long>(lists.Keys);
            sortedKeys.Sort();
            foreach (var key in sortedKeys)
            {
                var li = lists[key];
                var cell = _cells[(int)(key >> 16)];
                int pk = (int)(key & 0xFFFF);
                if (_prefabOfKey[pk] == null) continue;
                var g = new Group { Key = pk, M = new Matrix4x4[li.Count], P = new Vector3[li.Count] };
                PT t = _typeOfKey[pk];
                g.Detail = t == PT.Grass || t == PT.TallGrass || t == PT.Flowers || t == PT.Mushrooms || t == PT.SnowGrass || t == PT.Fern || t == PT.MossMound;
                if (g.Detail)
                {
                    // deterministic shuffle so a density prefix is spatially uniform
                    var r = new Rng((int)(key & 0x7FFFFFFF) ^ Seed);
                    for (int i = li.Count - 1; i > 0; i--) { int j = r.Range(0, i + 1); int tmp = li[i]; li[i] = li[j]; li[j] = tmp; }
                }
                float top = _prefabOfKey[pk] != null ? _prefabOfKey[pk].Height : 2f;
                // Super: DetailSpawnScale (1.5) x more detail instances. Render-only extras placed next to the generated
                // ones (the generated world, its instances, perches and hash are unchanged). Extras are appended after the
                // shuffled originals, so DetailDensity prefixes still thin uniformly.
                int extra = g.Detail && spawnScale > 1f ? (int)(li.Count * (spawnScale - 1f) + 0.5f) : 0;
                if (extra > 0) { g.M = new Matrix4x4[li.Count + extra]; g.P = new Vector3[li.Count + extra]; }
                for (int i = 0; i < li.Count + extra; i++)
                {
                    var it = _inst[li[i % li.Count]];
                    if (i >= li.Count)
                    {
                        uint hh = it.Hash * 2654435761u + (uint)i * 40503u;
                        float a = (hh & 0xFFFF) / 65535f * 6.2831853f, rr = 0.7f + ((hh >> 16) & 0xFF) / 255f * 1.3f;
                        it.X += (float)Math.Cos(a) * rr; it.Z += (float)Math.Sin(a) * rr;
                        it.Y = GetHeight(it.X, it.Z); it.Yaw += a * 3f; it.S *= 0.8f + ((hh >> 24) & 0xFF) / 255f * 0.35f;
                        // keep the clearings around nests and the spawn free of extra clumps (they hid the birds on Extreme)
                        if (NearNestOrSpawn(it.X, it.Z, 8f)) { it.X = _inst[li[i % li.Count]].X; it.Z = _inst[li[i % li.Count]].Z; it.Y = _inst[li[i % li.Count]].Y; it.S *= 0.01f; }
                    }
                    // grass/fern clumps standing right on the spawn point or a nest hid the bird (all presets): shrink them away.
                    // Render-only: the generated instance list, perches and world hash are unchanged.
                    if (g.Detail && i < li.Count && NearNestOrSpawn(it.X, it.Z, 3.5f)) it.S *= 0.01f;
                    if (g.Detail && ClearZones.Count > 0 && InClearZone(it.X, it.Z)) it.S *= 0.01f; // arena floor
                    g.M[i] = it.Matrix; g.P[i] = it.Pos;
                    cell.Min.Y = Math.Min(cell.Min.Y, it.Y);
                    cell.Max.Y = Math.Max(cell.Max.Y, it.Y + top * it.S);
                }
                cell.Groups.Add(g);
            }
            _buf = new Matrix4x4[keys * 4][];
            _cnt = new int[keys * 4];

            // ---------------- nests
            _nestPrefab = _env.NestPrefab;
            _nestMats = new Matrix4x4[Nests.Count];
            for (int i = 0; i < Nests.Count; i++)
                _nestMats[i] = Matrix4x4.CreateRotationY(i * 1.7f) * Matrix4x4.CreateTranslation(Nests[i].Position);

            LoadGraphicsMs = (float)sw.Elapsed.TotalMilliseconds;
            if (_kit != null) BirdGame.Common.Log.Info(string.Format("nature kit: {0:0} ms, textures {1} MB; props and materials {2:0} ms, terrain meshes {3:0} ms", kitMs, _kit.TextureBytes >> 20, envMs - kitMs, terrMs - envMs));
            BirdGame.Common.Log.Info(string.Format(MapId + ": generate {0:0} ms, graphics {1:0} ms, {2} chunks ({3} tris at LOD0), {4} props, {5} perches, {6} nests, {7} lakes, {8} spawns, {9} colliders",
                GenerationMs, LoadGraphicsMs, ncx * ncz, TerrainTriangles, _inst.Count, Perches.Count, Nests.Count, Lakes.Count, ResourceSpawns.Count, ColliderCount));
            var sb = new System.Text.StringBuilder(MapId + " prefab tris (lod0/lod1/lod2) + counts:");
            var perType = new int[(int)PT.Count];
            foreach (var it in _inst) perType[it.Type]++;
            for (int t = 0; t < (int)PT.Count; t++)
            {
                var p = _prefabOfKey[t * 8];
                if (p == null) continue;
                sb.Append(' ').Append(SetName(t)).Append('=');
                for (int l = 0; l < p.Lods.Length; l++) sb.Append(l > 0 ? "/" : "").Append(p.Lods[l].Triangles);
                sb.Append('x').Append(perType[t]);
            }
            BirdGame.Common.Log.Info(sb.ToString());
        }

        // ---------------------------------------------------------------- meshes
        static void TriFacing(MeshData m, int a, int b, int c, Vector3 dir)
        {
            var pa = m.Positions[a];
            var n = Vector3.Cross(m.Positions[b] - pa, m.Positions[c] - pa);
            if (Vector3.Dot(n, dir) >= 0) m.AddTriangle(a, b, c); else m.AddTriangle(a, c, b);
        }

        MeshData BuildChunk(int cx, int cz, int step, Vector3[] normals, Vector4[] splat, Vector2[] splat2)
        {
            var m = new MeshData();
            int n = ChunkCells / step + 1;
            int i0 = cx * ChunkCells, j0 = cz * ChunkCells;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int gi = i0 + i * step, gj = j0 + j * step, k = gj * _nx + gi;
                    float x = GX0 + gi * CellSize, z = GZ0 + gj * CellSize;
                    m.AddVertex(new Vector3(x, _h[k], z), normals[k], splat2 != null ? splat2[k] : new Vector2(x * 0.1f, z * 0.1f), splat[k]);
                }
            for (int j = 0; j < n - 1; j++)
                for (int i = 0; i < n - 1; i++)
                {
                    int v00 = j * n + i, v10 = v00 + 1, v01 = v00 + n, v11 = v01 + 1;
                    m.AddTriangle(v00, v01, v11); m.AddTriangle(v00, v11, v10);
                }
            // skirts hide cracks between LODs
            float drop = 1.5f + step * 1.2f;
            var center = new Vector3(GX0 + (i0 + ChunkCells * 0.5f) * CellSize, 0, GZ0 + (j0 + ChunkCells * 0.5f) * CellSize);
            var ring = new List<int>();
            for (int i = 0; i < n; i++) ring.Add(i);
            for (int j = 1; j < n; j++) ring.Add(j * n + n - 1);
            for (int i = n - 2; i >= 0; i--) ring.Add((n - 1) * n + i);
            for (int j = n - 2; j >= 0; j--) ring.Add(j * n);
            int baseIdx = m.VertexCount;
            foreach (int v in ring) m.AddVertex(m.Positions[v] - new Vector3(0, drop, 0), m.Normals[v], m.UVs[v], m.Colors[v]);
            for (int r = 0; r < ring.Count - 1; r++)
            {
                int a = ring[r], b = ring[r + 1], a2 = baseIdx + r, b2 = baseIdx + r + 1;
                var mid = (m.Positions[a] + m.Positions[b]) * 0.5f;
                var outDir = new Vector3(mid.X - center.X, 0, mid.Z - center.Z);
                TriFacing(m, a, b, b2, outDir); TriFacing(m, a, b2, a2, outDir);
            }
            return m;
        }

        MeshData BuildRing()
        {
            var m = new MeshData();
            const float ext = 3200f, st = 100f;
            int n = (int)(2 * ext / st) + 1;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = -ext + i * st, z = -ext + j * st;
                    bool inner = x > GX0 && x < GX1 && z > GZ0 && z < GZ1;
                    float h = BaseHeight(x, z) - (inner ? 6f : 0f);
                    float e = 25f;
                    var nn = Vector3.Normalize(new Vector3(BaseHeight(x - e, z) - BaseHeight(x + e, z), 2 * e, BaseHeight(x, z - e) - BaseHeight(x, z + e)));
                    var c = RingSplat(x, z, h, nn);
                    var uv = ExtraLayers ? SplatExtra(x, z, h, nn, ref c) : new Vector2(x * 0.01f, z * 0.01f);
                    m.AddVertex(new Vector3(x, h, z), nn, uv, c);
                }
            for (int j = 0; j < n - 1; j++)
                for (int i = 0; i < n - 1; i++)
                {
                    float x0 = -ext + i * st, z0 = -ext + j * st;
                    if (x0 > GX0 + 60 && x0 + st < GX1 - 60 && z0 > GZ0 + 60 && z0 + st < GZ1 - 60) continue;
                    int v00 = j * n + i, v10 = v00 + 1, v01 = v00 + n, v11 = v01 + 1;
                    m.AddTriangle(v00, v01, v11); m.AddTriangle(v00, v11, v10);
                }
            return m;
        }

        /// <summary>Splat of the coarse horizon ring.</summary>
        protected virtual Vector4 RingSplat(float x, float z, float h, Vector3 nn)
        {
            float snow = S(130f, 200f, h + 40f * _nG.Sample(x / 300f, z / 300f));
            float rock = S(0.85f, 0.6f, nn.Y) * 0.8f + 0.2f;
            return new Vector4(Math.Max(0, 1 - snow - rock), snow, rock, 0);
        }

        MeshData BuildStream(StreamPath st)
        {
            var m = new MeshData();
            var up = Vector3.UnitY;
            int n = st.C.Length;
            int prev = -1;
            for (int i = 0; i < n; i += 2)
            {
                float t = st.T0 + i * st.Step;
                int i1 = Math.Min(n - 1, i + 1), i0 = Math.Max(0, i - 1);
                float slope = (st.C[i1] - st.C[i0]) / ((i1 - i0) * st.Step);
                Vector2 dir = Vector2.Normalize(st.AlongX ? new Vector2(1, slope) : new Vector2(slope, 1));
                Vector2 nrm = new Vector2(-dir.Y, dir.X) * st.Width * 1.25f;
                Vector2 c = st.AlongX ? new Vector2(t, st.C[i]) : new Vector2(st.C[i], t);
                int li; bool inLake = LakeQ(c.X, c.Y, out li) < 1.1f || !InPlay(c.X, c.Y, -40f);
                if (inLake) { prev = -1; continue; }
                int a = m.AddVertex(new Vector3(c.X - nrm.X, st.W[i], c.Y - nrm.Y), up, new Vector2(0, t * 0.05f), Vector4.One);
                int b = m.AddVertex(new Vector3(c.X + nrm.X, st.W[i], c.Y + nrm.Y), up, new Vector2(1, t * 0.05f), Vector4.One);
                if (prev >= 0) { TriFacing(m, prev, prev + 1, b, up); TriFacing(m, prev, b, a, up); }
                prev = a;
            }
            return m;
        }

        MeshData BuildWater(LakeShape l)
        {
            var m = new MeshData();
            const int seg = 64;
            float[] rings = { 0f, 0.35f, 0.65f, 0.85f, 1.0f, 1.15f, 1.32f };
            var up = Vector3.UnitY;
            for (int r = 0; r < rings.Length; r++)
                for (int s = 0; s < (r == 0 ? 1 : seg); s++)
                {
                    float a = s * 6.2831853f / seg;
                    float rr = l.RadiusAt(a) * rings[r];
                    float x = l.Cx + (float)Math.Cos(a) * rr, z = l.Cz + (float)Math.Sin(a) * rr;
                    m.AddVertex(new Vector3(x, l.W, z), up, new Vector2(x * 0.05f, z * 0.05f), Vector4.One);
                }
            for (int s = 0; s < seg; s++) TriFacing(m, 0, 1 + s, 1 + (s + 1) % seg, up);
            for (int r = 1; r < rings.Length - 1; r++)
            {
                int b0 = 1 + (r - 1) * seg, b1 = 1 + r * seg;
                for (int s = 0; s < seg; s++)
                {
                    int s1 = (s + 1) % seg;
                    TriFacing(m, b0 + s, b1 + s, b1 + s1, up); TriFacing(m, b0 + s, b1 + s1, b0 + s1, up);
                }
            }
            return m;
        }

        // ---------------------------------------------------------------- per-frame
        static float BoxDist(Vector3 p, Vector3 mn, Vector3 mx)
        {
            float dx = Math.Max(Math.Max(mn.X - p.X, 0), p.X - mx.X);
            float dy = Math.Max(Math.Max(mn.Y - p.Y, 0), p.Y - mx.Y);
            float dz = Math.Max(Math.Max(mn.Z - p.Z, 0), p.Z - mx.Z);
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        float MaxDist(PT t, SceneRenderer r, float far, float q)
        {
            float d;
            switch (t)
            {
                case PT.Grass: case PT.SnowGrass: d = r.DetailDistance; break;
                case PT.Fern: d = r.DetailDistance * 1.3f; break;
                case PT.MossMound: d = 90f * q; break;
                case PT.FrozenReeds: d = 150f * q; break;
                case PT.BigLog: d = 260f * q; break;
                case PT.MossyLog: case PT.SnowLog: d = 140f * q; break;
                case PT.TallGrass: d = r.DetailDistance * 1.2f; break;
                case PT.Flowers: d = r.DetailDistance * 0.9f; break;
                case PT.Mushrooms: d = 35f * q; break;
                case PT.Bush: case PT.Berry: case PT.SnowBush: d = 220f * q; break;
                case PT.Reeds: d = 150f * q; break;
                case PT.Rock: case PT.MossyRock: d = 150f * q; break;
                case PT.SnowRock: case PT.Ice: d = 180f * q; break;
                case PT.Log: case PT.Stump: d = 130f * q; break;
                case PT.Nest: d = 120f; break;
                default: d = far; break;
            }
            return Math.Min(d, far);
        }

        /// <summary>Render-only zones (x, radius, z) where grass and fern clumps are hidden, e.g. the 5x5 / Duel arena.
        /// Fill before <see cref="LoadGraphics"/>.</summary>
        public readonly List<Vector3> ClearZones = new List<Vector3>();

        bool InClearZone(float x, float z)
        {
            for (int i = 0; i < ClearZones.Count; i++)
            {
                var c = ClearZones[i];
                float dx = x - c.X, dz = z - c.Z;
                if (dx * dx + dz * dz < c.Y * c.Y) return true;
            }
            return false;
        }

        bool NearNestOrSpawn(float x, float z, float rad)
        {
            float r2 = rad * rad, dx = x - PlayerSpawn.X, dz = z - PlayerSpawn.Z;
            if (dx * dx + dz * dz < r2) return true;
            for (int n = 0; n < Nests.Count; n++)
            {
                dx = x - Nests[n].Position.X; dz = z - Nests[n].Position.Z;
                if (dx * dx + dz * dz < r2) return true;
            }
            return false;
        }

        /// <summary>Draws terrain, vegetation, water. time drives wind/water animation.</summary>
        public override void Render(SceneRenderer renderer, Camera camera, float time)
        {
            if (_chunks == null || renderer == null || camera == null) return;
            var r = renderer;
            Vector3 cp = camera.Position;
            float far = camera.Far;
            r.LandToHorizon = true; // terrain reaches the horizon on every preset; trees and props still end at the view distance
            float q = Math.Max(0.65f, Math.Min(r.ViewDistance > 1400f ? 3f : 1.8f, r.ViewDistance / 400f)); // Extreme (2400 m) reaches further; Low-Super unchanged
            float lodScale = Math.Max(0.25f, Math.Min(4f, r.LodDistanceScale)); // Super 1.6, High 1.25, Low 0.75

            float kitLod = Math.Min(2.3f, q * lodScale); // scans hold up closer than the old props: Extreme would draw 24 M triangles otherwise
            int tris = 0, draws = 0;
            // terrain
            int ncz = _chunks.GetLength(0), ncx = _chunks.GetLength(1);
            for (int cz = 0; cz < ncz; cz++)
                for (int cx = 0; cx < ncx; cx++)
                {
                    float d = BoxDist(cp, _chunkMin[cz, cx], _chunkMax[cz, cx]);
                    if (d > r.LandDistance) continue;
                    float tq = q * lodScale;
                    int lod = d < 90f * tq ? 0 : d < 200f * tq ? 1 : d < 420f * tq ? 2 : 3;
                    var cm = _chunks[cz, cx][lod];
                    r.Draw(cm, _terrainMat, Matrix4x4.Identity);
                    if (camera.SphereVisible((_chunkMin[cz, cx] + _chunkMax[cz, cx]) * 0.5f, (_chunkMax[cz, cx] - _chunkMin[cz, cx]).Length() * 0.5f)) { tris += cm.IndexCount / 3; draws++; }
                }
            if (far > 300f) r.Draw(_ring, _terrainMat, Matrix4x4.Identity);
            for (int i = 0; i < _water.Count; i++) r.Draw(_water[i], _waterMat[i], Matrix4x4.Identity);

            // props
            Array.Clear(_cnt, 0, _cnt.Length);
            var maxD = new float[(int)PT.Count];
            for (int t = 0; t < maxD.Length; t++) maxD[t] = MaxDist((PT)t, r, far, q);
            float density = Math.Max(0f, Math.Min(1f, r.DetailDensity)); // robust to presets reporting > 1
            int total = 0;
            foreach (var cell in _cells)
            {
                if (cell.Groups.Count == 0) continue;
                float cd = BoxDist(cp, cell.Min, cell.Max);
                if (cd > far) continue;
                var c = (cell.Min + cell.Max) * 0.5f;
                float rad = (cell.Max - cell.Min).Length() * 0.5f + 30f;
                if (cd > 40f && !r.IsVisible(c, rad)) continue;
                foreach (var g in cell.Groups)
                {
                    PT t = _typeOfKey[g.Key];
                    float md = maxD[(int)t];
                    if (cd > md) continue;
                    var pf = _prefabOfKey[g.Key];
                    if (pf == null) continue;
                    int n = g.Detail ? Math.Min(g.M.Length, (int)(g.M.Length * density + 0.5f)) : g.M.Length;
                    float md2 = md * md;
                    bool kitGroup = KitSets[(int)t] != null;
                    var ld = pf.LodDistances;
                    int nl = pf.Lods.Length;
                    for (int i = 0; i < n; i++)
                    {
                        float d2 = Vector3.DistanceSquared(cp, g.P[i]);
                        if (d2 > md2) continue;
                        int lod = nl - 1;
                        if (ld != null)
                        {
                            lod = -1;
                            for (int k = 0; k < ld.Length && k < nl; k++) { float L = ld[k] * (kitGroup ? kitLod : q * lodScale); if (d2 < L * L) { lod = k; break; } }
                            if (lod < 0) { if (IsTree(t) || t == PT.Boulder || t == PT.BigLog) lod = nl - 1; else continue; }
                        }
                        int bi = _bufKey[g.Key] * 4 + lod;
                        var b = _buf[bi];
                        if (b == null) { b = new Matrix4x4[256]; _buf[bi] = b; }
                        if (_cnt[bi] == b.Length) { Array.Resize(ref b, b.Length * 2); _buf[bi] = b; }
                        b[_cnt[bi]++] = g.M[i];
                        total++;
                    }
                }
            }
            for (int bi = 0; bi < _cnt.Length; bi++)
            {
                int n = _cnt[bi];
                if (n == 0) continue;
                var pf = _prefabOfKey[bi / 4];
                var lodData = pf.Lods[Math.Min(bi % 4, pf.Lods.Length - 1)];
                foreach (var part in lodData.Parts) { r.DrawInstanced(part.Mesh, part.Material, _buf[bi], n); tris += part.Mesh.IndexCount / 3 * n; draws++; }
            }
            if (_nestPrefab != null && _nestMats.Length > 0)
                foreach (var part in _nestPrefab.Lods[0].Parts) r.DrawInstanced(part.Mesh, part.Material, _nestMats, _nestMats.Length);
            RenderSlopeForest(r, cp, far, kitLod, ref tris, ref draws);
            if (_cover != null) { _cover.Render(r, camera); tris += _cover.LastTriangles; draws += _cover.LastDraws; total += _cover.LastInstances; }
            LastPropInstances = total;
            LastTriangles = tris; LastDraws = draws;
if (DBG++ < 4) BirdGame.Common.Log.Info("DBG tris main " + tris + " prev total " + r.Triangles);
        }

        int DBG;
        public override void Dispose()
        {
            if (_chunks != null) foreach (var arr in _chunks) foreach (var m in arr) if (m != null) m.Dispose();
            _chunks = null;
            if (_ring != null) { _ring.Dispose(); _ring = null; }
            foreach (var m in _water) m.Dispose();
            _water.Clear();
            if (_env != null) { _env.Dispose(); _env = null; }
            if (_kit != null) { _kit.Dispose(); _kit = null; _cover = null; }
        }
    }
}
