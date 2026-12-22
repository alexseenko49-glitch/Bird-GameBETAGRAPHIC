using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using BirdEngine.Core;
using BirdEngine.Graphics;

namespace BirdGame.Content.Environment
{
    /// <summary>
    /// Scanned and scan-based vegetation, rocks and dead wood (assets/nature/models/*.bgm) as <see cref="Prefab"/>s with LODs, impostors,
    /// collision, perches and nest spots. Maps use only this API:
    ///   kit.Preload(names)            loads models and textures together (textures are decoded in parallel),
    ///   kit.Get("spruce_a")           one prefab (null when the file is missing),
    ///   kit.Set("spruce_a", "pine_b") prefabs that exist, in order,
    ///   kit.Find("rock", "granite")   model names carrying all the tags, sorted.
    /// One kit per loaded world; Dispose frees meshes and textures.
    /// </summary>
    public sealed class NatureKit : IDisposable
    {
        const string Dir = "nature/models/";
        readonly Engine _e;
        readonly Dictionary<string, Prefab> _prefabs = new Dictionary<string, Prefab>();
        readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        readonly List<Mesh> _meshes = new List<Mesh>();
        SortedDictionary<string, BgmModel> _catalog;

        public NatureKit(Engine engine) { _e = engine; }

        /// <summary>Largest texture side for this machine: Low 512, Medium and 32-bit processes 1024, else 2048.</summary>
        int MaxTexture { get { int q = _e.Assets.TextureQuality; return q <= 0 ? 512 : q == 1 || IntPtr.Size == 4 ? 1024 : 2048; } }

        public static bool Available(Engine e) { return e.Assets.Exists(Dir + "spruce_a.bgm"); }

        /// <summary>All models with their tags and sizes (headers only).</summary>
        public SortedDictionary<string, BgmModel> Catalog
        {
            get
            {
                if (_catalog != null) return _catalog;
                _catalog = new SortedDictionary<string, BgmModel>(StringComparer.Ordinal);
                string dir = _e.Assets.FullPath(Dir);
                if (Directory.Exists(dir))
                    foreach (var f in Directory.GetFiles(dir, "*.bgm"))
                    {
                        try { var m = BgmModel.Load(f, true); _catalog[m.Name] = m; }
                        catch (Exception ex) { BirdGame.Common.Log.Warn("Nature model skipped: " + f + ": " + ex.Message); }
                    }
                return _catalog;
            }
        }

        public List<string> Find(params string[] tags)
        {
            var res = new List<string>();
            foreach (var kv in Catalog)
            {
                bool ok = true;
                foreach (var t in tags) if (Array.IndexOf(kv.Value.Tags, t) < 0) { ok = false; break; }
                if (ok) res.Add(kv.Key);
            }
            return res;
        }

        public Prefab Get(string name)
        {
            Prefab p;
            if (_prefabs.TryGetValue(name, out p)) return p;
            Preload(new[] { name });
            _prefabs.TryGetValue(name, out p);
            return p;
        }

        public Prefab[] Set(params string[] names)
        {
            Preload(names);
            var l = new List<Prefab>();
            foreach (var n in names) { var p = Get(n); if (p != null) l.Add(p); }
            return l.ToArray();
        }

        sealed class Image { public string Path; public byte[] Data; public int W, H; }

        /// <summary>Loads several models at once. Missing files give a warning and a null prefab.</summary>
        public void Preload(IEnumerable<string> names)
        {
            var todo = new List<string>();
            foreach (var n in names) if (!_prefabs.ContainsKey(n) && !todo.Contains(n)) todo.Add(n);
            if (todo.Count == 0) return;
            var models = new BgmModel[todo.Count];
            Parallel.For(0, todo.Count, i =>
            {
                string f = _e.Assets.FullPath(Dir + todo[i] + ".bgm");
                try { if (File.Exists(f)) models[i] = BgmModel.Load(f); }
                catch (Exception ex) { BirdGame.Common.Log.Error("Bad nature model " + todo[i], ex); }
            });
            var paths = new List<string>();
            foreach (var m in models)
                if (m != null)
                    foreach (var t in m.Materials)
                        foreach (var p in new[] { t.Albedo, t.Normal, _e.Assets.TextureQuality <= 0 ? "" : t.Orm })
                            if (p.Length > 0 && !_tex.ContainsKey(p) && !paths.Contains(p)) paths.Add(p);
            LoadTextures(paths);
            for (int i = 0; i < todo.Count; i++)
            {
                if (models[i] == null) { BirdGame.Common.Log.Warn("Nature model missing: " + todo[i]); _prefabs[todo[i]] = null; continue; }
                _prefabs[todo[i]] = Build(models[i]);
            }
        }

        void LoadTextures(List<string> paths)
        {
            int max = MaxTexture, batch = IntPtr.Size == 4 ? 3 : 12; // decoded images are large: bounded batches keep 32-bit processes safe
            for (int b = 0; b < paths.Count; b += batch)
            {
                int n = Math.Min(batch, paths.Count - b), b0 = b;
                var im = new Image[n];
                Parallel.For(0, n, i =>
                {
                    string f = _e.Assets.FullPath(paths[b0 + i]);
                    try
                    {
                        if (!File.Exists(f)) return;
                        int w, h; var d = ImageIO.LoadRgba(f, out w, out h);
                        while (w > max || h > max) d = Half(d, ref w, ref h);
                        im[i] = new Image { Data = d, W = w, H = h };
                    }
                    catch (Exception ex) { BirdGame.Common.Log.Error("Bad texture " + paths[b0 + i], ex); }
                });
                for (int i = 0; i < n; i++)
                {
                    if (im[i] == null) { BirdGame.Common.Log.Warn("Nature texture missing: " + paths[b0 + i]); _tex[paths[b0 + i]] = null; continue; }
                    _tex[paths[b0 + i]] = new Texture2D(_e.GL, im[i].W, im[i].H, im[i].Data, true, true);
                    im[i] = null;
                }
            }
        }

        static byte[] Half(byte[] s, ref int w, ref int h)
        {
            int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
            var d = new byte[nw * nh * 4];
            for (int y = 0; y < nh; y++)
                for (int x = 0; x < nw; x++)
                {
                    int a = (y * 2 * w + x * 2) * 4, b = a + (w > 1 ? 4 : 0), c = a + (h > 1 ? w * 4 : 0), e = c + (w > 1 ? 4 : 0), o = (y * nw + x) * 4;
                    for (int k = 0; k < 4; k++) d[o + k] = (byte)((s[a + k] + s[b + k] + s[c + k] + s[e + k] + 2) >> 2);
                }
            w = nw; h = nh;
            return d;
        }

        Texture2D Tex(string p) { Texture2D t; return p.Length > 0 && _tex.TryGetValue(p, out t) ? t : null; }

        Material MaterialOf(BgmModel.Mat t)
        {
            string key = t.Name + "|" + t.Wind + "|" + t.Tint + "|" + t.CastShadows;
            Material m;
            if (_mats.TryGetValue(key, out m)) return m;
            m = new Material
            {
                Kind = t.Foliage ? MaterialKind.Foliage : MaterialKind.Lit,
                Albedo = Tex(t.Albedo), Normal = Tex(t.Normal), Orm = Tex(t.Orm), Parallax = t.Parallax,
                AlphaCutoff = t.Cutoff, Wind = t.Wind, Roughness = t.Roughness, Translucency = t.Translucency,
                DoubleSided = t.DoubleSided, CastShadows = t.CastShadows, Tint = new Vector4(t.Tint, 1f)
            };
            _mats[key] = m;
            return m;
        }

        Prefab Build(BgmModel m)
        {
            var p = new Prefab
            {
                Name = m.Name, BoundRadius = m.Radius, Height = m.Height, CollisionRadius = m.CollisionRadius, CollisionHeight = m.CollisionHeight,
                SphereCollision = m.Sphere, LodDistances = m.LodDistances, Lods = new PropLod[m.Lods.Length]
            };
            p.Perches.AddRange(m.Perches); p.NestSpots.AddRange(m.Nests);
            for (int l = 0; l < m.Lods.Length; l++)
            {
                var lod = new PropLod();
                foreach (var part in m.Lods[l])
                {
                    var mesh = new Mesh(_e.GL, part.Data);
                    _meshes.Add(mesh);
                    lod.Parts.Add(new PropPart { Mesh = mesh, Material = MaterialOf(m.Materials[part.Material]) });
                    lod.Triangles += part.Data.TriangleCount;
                }
                p.Lods[l] = lod;
            }
            return p;
        }

        /// <summary>Draws every model once in rows (model viewer: --set view=nature).</summary>
        public void DrawShowcase(SceneRenderer r, int lod)
        {
            float x = -34, z = 0, depth = 0;
            foreach (var kv in Catalog)
            {
                var p = Get(kv.Key);
                if (p == null) continue;
                float w = Math.Max(.6f, p.BoundRadius * 1.05f);
                if (x + w * 2 > 34) { x = -34; z -= depth + 3f; depth = 0; }
                foreach (var part in p.Lods[Math.Min(lod, p.Lods.Length - 1)].Parts) r.Draw(part.Mesh, part.Material, Matrix4x4.CreateTranslation(x + w, 0, z));
                x += w * 2; depth = Math.Max(depth, w * 2);
            }
        }

        public void Dispose()
        {
            foreach (var m in _meshes) m.Dispose();
            foreach (var t in _tex.Values) if (t != null) t.Dispose();
            _meshes.Clear(); _tex.Clear(); _mats.Clear(); _prefabs.Clear();
        }
    }
}
