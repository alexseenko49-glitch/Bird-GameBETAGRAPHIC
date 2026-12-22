using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Environment;

namespace BirdGame.World
{
    /// <summary>One kind of ground cover: prefabs on a jittered grid, kept where Density(x, z) beats a hash.</summary>
    public sealed class CoverLayer
    {
        public Prefab[] Prefabs;
        /// <summary>Grid spacing in metres.</summary>
        public float Spacing = 1f;
        /// <summary>Probability 0..1 at a point (cheap: called for every grid point near the camera).</summary>
        public Func<float, float, float> Density;
        public float ScaleMin = .8f, ScaleMax = 1.2f;
        /// <summary>Draw distance in metres on High (scaled by the preset).</summary>
        public float Distance = 40f;
        /// <summary>How far the piece leans with the slope (1 = lies flat on it, 0 = upright).</summary>
        public float Align = 1f;
        public float Sink = 0f;
        /// <summary>Thinned out by the preset's DetailDensity.</summary>
        public bool Thin = true;
        /// <summary>Kept away from the spawn, nests and the arena floor (anything taller than a few centimetres).</summary>
        public bool KeepClear = true;
        /// <summary>With KeepClear = false: scale used around the spawn, nests and on the arena floor (short grass instead of none).</summary>
        public float ClearScale = 1f;
        /// <summary>Clear radius (m) around the spawn and nests.</summary>
        public float ClearRadius = 2.2f;
        /// <summary>Grass geometry: the finest LOD is kept for High and up.</summary>
        public bool Lush = false;
        /// <summary>Left out on Medium and Low.</summary>
        public bool HighOnly = false;
    }

    /// <summary>
    /// Render-only ground cover (grass, litter, herbs, stones, twigs) generated in 8 m tiles around the camera from hashes, so whole maps are
    /// covered without storing instances. Never affects gameplay, perches or the world hash.
    /// </summary>
    public sealed class GroundCover
    {
        const float Tile = 8f;
        struct Item { public Matrix4x4 M; public Vector3 P; public ushort Prefab; public byte Layer; public float Rank; }
        sealed class TileData { public Item[] Items; public float MinY, MaxY; public int Used; }

        readonly List<CoverLayer> _layers;
        readonly List<Prefab> _prefabs = new List<Prefab>();
        readonly int[][] _prefabIndex;
        readonly Dictionary<long, TileData> _tiles = new Dictionary<long, TileData>();
        readonly Func<float, float, float> _height;
        readonly Func<float, float, Vector3> _normal;
        readonly Func<float, float, float, bool> _blocked;
        readonly int _seed;
        readonly Matrix4x4[][] _buf;
        readonly int[] _cnt;
        int _frame;
        public int LastInstances, LastTriangles, LastDraws;

        public GroundCover(List<CoverLayer> layers, int seed, Func<float, float, float> height, Func<float, float, Vector3> normal, Func<float, float, float, bool> blocked)
        {
            _layers = layers; _seed = seed; _height = height; _normal = normal; _blocked = blocked;
            _prefabIndex = new int[layers.Count][];
            for (int l = 0; l < layers.Count; l++)
            {
                _prefabIndex[l] = new int[layers[l].Prefabs.Length];
                for (int i = 0; i < layers[l].Prefabs.Length; i++)
                {
                    int k = _prefabs.IndexOf(layers[l].Prefabs[i]);
                    if (k < 0) { k = _prefabs.Count; _prefabs.Add(layers[l].Prefabs[i]); }
                    _prefabIndex[l][i] = k;
                }
            }
            _buf = new Matrix4x4[_prefabs.Count * 4][];
            _cnt = new int[_prefabs.Count * 4];
        }

        static uint Mix(uint h) { h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16; return h; }
        static float U(uint h, int k) { return (Mix(h + (uint)k * 0x9E3779B9u) & 0xFFFFFF) / 16777216f; }

        TileData Build(int ti, int tj)
        {
            var items = new List<Item>();
            float mn = float.MaxValue, mx = float.MinValue;
            for (int l = 0; l < _layers.Count; l++)
            {
                var L = _layers[l];
                if (L.Prefabs.Length == 0) continue;
                // global grid so neighbouring tiles join without seams
                int i0 = (int)Math.Ceiling(ti * Tile / L.Spacing), i1 = (int)Math.Ceiling((ti + 1) * Tile / L.Spacing);
                int j0 = (int)Math.Ceiling(tj * Tile / L.Spacing), j1 = (int)Math.Ceiling((tj + 1) * Tile / L.Spacing);
                for (int j = j0; j < j1; j++)
                    for (int i = i0; i < i1; i++)
                    {
                        uint h = Mix((uint)i * 73856093u ^ Mix((uint)j * 19349663u ^ (uint)(_seed + l * 7919) * 83492791u));
                        float x = (i + U(h, 0)) * L.Spacing, z = (j + U(h, 1)) * L.Spacing;
                        if (U(h, 2) >= L.Density(x, z) || (L.KeepClear && _blocked(x, z, L.ClearRadius))) continue;
                        float s = L.ScaleMin + (L.ScaleMax - L.ScaleMin) * U(h, 3), y = _height(x, z);
                        var up = Vector3.Normalize(Vector3.Lerp(Vector3.UnitY, _normal(x, z), L.Align));
                        if (!L.KeepClear && L.ClearScale != 1f && _blocked(x, z, L.ClearRadius)) s *= L.ClearScale;
                        float a = U(h, 4) * 6.2831853f;
                        var fw = new Vector3((float)Math.Sin(a), 0, (float)Math.Cos(a));
                        var rt = Vector3.Normalize(Vector3.Cross(up, fw)); fw = Vector3.Cross(rt, up);
                        y -= L.Sink * s;
                        items.Add(new Item
                        {
                            M = new Matrix4x4(rt.X * s, rt.Y * s, rt.Z * s, 0, up.X * s, up.Y * s, up.Z * s, 0, fw.X * s, fw.Y * s, fw.Z * s, 0, x, y, z, 1),
                            P = new Vector3(x, y, z), Prefab = (ushort)_prefabIndex[l][(int)(U(h, 5) * L.Prefabs.Length) % L.Prefabs.Length], Layer = (byte)l, Rank = U(h, 6)
                        });
                        if (y < mn) mn = y; if (y > mx) mx = y;
                    }
            }
            return new TileData { Items = items.ToArray(), MinY = mn, MaxY = mx + 1.5f };
        }

        public void Render(SceneRenderer r, Camera cam)
        {
            _frame++;
            float q = Math.Max(.45f, Math.Min(2f, r.DetailDistance / 110f)), density = Math.Max(.15f, Math.Min(1f, r.DetailDensity)), lodScale = Math.Max(.6f, Math.Min(1.35f, r.LodDistanceScale));
            if (density < 1f) lodScale *= .62f; // undergrowth is dense: Medium and Low switch to the lighter LODs early
            float maxD = 0;
            for (int l = 0; l < _layers.Count; l++) maxD = Math.Max(maxD, _layers[l].Distance * q);
            Vector3 cp = cam.Position;
            // the bird looks down from above: cover fades with height because the terrain texture is enough there
            int c0 = (int)Math.Floor((cp.X - maxD) / Tile), c1 = (int)Math.Floor((cp.X + maxD) / Tile), d0 = (int)Math.Floor((cp.Z - maxD) / Tile), d1 = (int)Math.Floor((cp.Z + maxD) / Tile);
            Array.Clear(_cnt, 0, _cnt.Length);
            int built = 0, ci = (int)Math.Floor(cp.X / Tile), cj = (int)Math.Floor(cp.Z / Tile), rings = Math.Max(c1 - c0, d1 - d0) / 2 + 1;
            bool cold = _tiles.Count == 0;
            float ground = _height(cp.X, cp.Z);
            if (cp.Y - ground > maxD) return;
            for (int ring = 0; ring <= rings; ring++)
                for (int tj = cj - ring; tj <= cj + ring; tj++)
                    for (int ti = ci - ring; ti <= ci + ring; ti++)
                    {
                        if (Math.Max(Math.Abs(ti - ci), Math.Abs(tj - cj)) != ring) continue;
                        float bx = Math.Max(Math.Max(ti * Tile - cp.X, 0), cp.X - (ti + 1) * Tile), bz = Math.Max(Math.Max(tj * Tile - cp.Z, 0), cp.Z - (tj + 1) * Tile);
                        if (bx * bx + bz * bz > maxD * maxD) continue;
                        long key = ((long)ti << 32) ^ (uint)tj;
                        TileData t;
                        if (!_tiles.TryGetValue(key, out t))
                        {
                            if (!cold && ring > 2 && built >= 5) continue; // spread generation over frames; the nearest tiles always exist
                            t = Build(ti, tj); _tiles[key] = t; built++;
                        }
                        t.Used = _frame;
                        if (t.Items.Length == 0) continue;
                        var centre = new Vector3((ti + .5f) * Tile, (t.MinY + t.MaxY) * .5f, (tj + .5f) * Tile);
                        if (ring > 0 && !r.IsVisible(centre, Tile * .75f + (t.MaxY - t.MinY) * .5f)) continue;
                        Emit(t, cp, q, density, lodScale);
                    }
            if (_tiles.Count > 900 && _frame % 120 == 0)
            {
                var old = new List<long>();
                foreach (var kv in _tiles) if (_frame - kv.Value.Used > 240) old.Add(kv.Key);
                foreach (var k in old) _tiles.Remove(k);
            }
            LastInstances = LastTriangles = LastDraws = 0;
            for (int b = 0; b < _cnt.Length; b++)
            {
                int n = _cnt[b];
                if (n == 0) continue;
                var lod = _prefabs[b / 4].Lods[b % 4];
                foreach (var part in lod.Parts) { r.DrawInstanced(part.Mesh, part.Material, _buf[b], n); LastDraws++; }
                LastInstances += n; LastTriangles += lod.Triangles * n;
            }
        }

        void Emit(TileData t, Vector3 cp, float q, float density, float lodScale)
        {
            for (int i = 0; i < t.Items.Length; i++)
            {
                var L = _layers[t.Items[i].Layer];
                if (L.HighOnly && density < 1f || L.Thin && t.Items[i].Rank > density || L.Distance * q < 10f) continue; // tiny pieces are not worth a draw call on the lower presets
                float md = L.Distance * q * (.75f + .25f * t.Items[i].Rank), d = Vector3.Distance(cp, t.Items[i].P);
                if (d > md) continue;
                var pf = _prefabs[t.Items[i].Prefab];
                int lod = pf.Lods.Length - 1;
                for (int k = 0; k < pf.Lods.Length - 1; k++) if (d < pf.LodDistances[k] * lodScale) { lod = k; break; }
                if (L.Lush && density < 1f && lod == 0) lod = Math.Min(density < .5f ? 2 : 1, pf.Lods.Length - 1);
                int b = t.Items[i].Prefab * 4 + Math.Min(3, lod);
                var a = _buf[b];
                if (a == null) _buf[b] = a = new Matrix4x4[256];
                if (_cnt[b] == a.Length) { Array.Resize(ref a, a.Length * 2); _buf[b] = a; }
                var m = t.Items[i].M;
                float fade = (md - d) / (md * .18f);
                if (fade < 1f) { m.M11 *= fade; m.M12 *= fade; m.M13 *= fade; m.M21 *= fade; m.M22 *= fade; m.M23 *= fade; m.M31 *= fade; m.M32 *= fade; m.M33 *= fade; }
                a[_cnt[b]++] = m;
            }
        }
    }
}
