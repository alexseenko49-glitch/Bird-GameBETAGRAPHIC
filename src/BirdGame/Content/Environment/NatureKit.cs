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
                    {
                        if (t.Foliage && t.Albedo.EndsWith("_albedo", StringComparison.Ordinal)) { string tr = t.Albedo.Substring(0, t.Albedo.Length - 6) + "trans"; if (!_tex.ContainsKey(tr) && !paths.Contains(tr) && _e.Assets.Exists(tr + ".btx")) paths.Add(tr); }
                        foreach (var p in new[] { t.Albedo, t.Normal, _e.Assets.TextureQuality <= 0 ? "" : t.Orm })
                            if (p.Length > 0 && !_tex.ContainsKey(p) && !paths.Contains(p)) paths.Add(p);
                    }
            foreach (var m in models)
            {
                string sh = m == null ? null : SheetOf(m);
                if (sh != null) foreach (var p in new[] { sh + "albedo", sh + "normal" }) if (!_tex.ContainsKey(p) && !paths.Contains(p)) paths.Add(p);
            }
            LoadTextures(paths);
            for (int i = 0; i < todo.Count; i++)
            {
                if (models[i] == null) { BirdGame.Common.Log.Warn("Nature model missing: " + todo[i]); _prefabs[todo[i]] = null; continue; }
                _prefabs[todo[i]] = Build(models[i]);
            }
        }

        void LoadTextures(List<string> paths)
        {
            int max = MaxTexture, batch = IntPtr.Size == 4 ? 6 : 24;
            bool gpu = GLDevice.HasS3tc;
            for (int b = 0; b < paths.Count; b += batch)
            {
                int n = Math.Min(batch, paths.Count - b), b0 = b;
                var im = new BtxImage[n];
                Parallel.For(0, n, i =>
                {
                    string f = _e.Assets.FullPath(paths[b0 + i] + ".btx");
                    try { if (File.Exists(f)) im[i] = BtxImage.Load(f, max, !gpu); }
                    catch (Exception ex) { BirdGame.Common.Log.Error("Bad texture " + paths[b0 + i], ex); }
                });
                for (int i = 0; i < n; i++)
                {
                    if (im[i] == null) { BirdGame.Common.Log.Warn("Nature texture missing: " + paths[b0 + i]); _tex[paths[b0 + i]] = null; continue; }
                    _tex[paths[b0 + i]] = im[i].Upload(_e.GL);
                    TextureBytes += im[i].Bytes;
                    im[i] = null;
                }
            }
        }

        /// <summary>Video memory of the kit textures.</summary>
        public long TextureBytes { get; private set; }

        Texture2D Tex(string p) { Texture2D t; return p.Length > 0 && _tex.TryGetValue(p, out t) ? t : null; }

        /// <summary>Super / Extreme: the plants of this map keep the colours of the scans and the plain impostors (Amber Canyon). Set before the first model is loaded.</summary>
        public bool ScanColours;
        /// <summary>Super / Extreme plants: view-dependent impostors, darker wood, leaf colours of lit.frag.</summary>
        public bool Lush { get { return PlantShadows && !ScanColours; } }

        /// <summary>Herbs, ferns and grass cards cast shadows on Super and Extreme only (they exist near the camera only). The blade geometry never
        /// does: it would cost as many triangles again in every cascade for shadows a few pixels long.</summary>
        bool PlantShadows { get { return _e.Renderer != null && _e.Renderer.SuperDetail; } }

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
                Transmission = t.Foliage ? Tex(t.Albedo.Replace("_albedo", "_trans")) : null, DoubleSided = t.DoubleSided, CastShadows = (t.CastShadows && (PlantShadows || !t.Name.StartsWith("imp_", StringComparison.Ordinal))) || (PlantShadows && t.Foliage && !t.Name.StartsWith("litter", StringComparison.Ordinal) && t.Name != "turf"), Tint = new Vector4(t.Tint, 1f),
                Frozen = t.Foliage && ScanColours ? 1f : 0f
            };
            _mats[key] = m;
            return m;
        }

        /// <summary>Texture prefix of the view-dependent impostors of a tree (tools/models/nature/impostors.py), Super and Extreme only; else null.</summary>
        string SheetOf(BgmModel m)
        {
            int k = m.Name.LastIndexOf('_');
            if (!Lush || k < 0 || m.Name.StartsWith("dry_shrub", StringComparison.Ordinal) || k != m.Name.Length - 2 || m.Lods.Length != 4) return null;
            string p = "nature/models/tex/sheet_" + m.Name.Substring(0, k) + "_";
            return _e.Assets.Exists(p + "albedo.btx") && _e.Assets.Exists(p + "normal.btx") ? p : null;
        }

        /// <summary>One quad that turns to the camera (wind.glsl, impostorVertex) in place of the crossed cards, which stay as shadow casters.</summary>
        void UseSheet(BgmModel m, Prefab p, string sheet)
        {
            // same size as in the bake: everything in LOD0
            float h = 0, r = 0;
            foreach (var part in m.Lods[0]) foreach (var v in part.Data.Positions) { h = Math.Max(h, v.Y); r = Math.Max(r, v.X * v.X + v.Z * v.Z); }
            h *= 1.01f; r = (float)Math.Sqrt(r) * 1.02f;
            int variants = 0;
            while (variants < 4 && _e.Assets.Exists(Dir + m.Name.Substring(0, m.Name.Length - 1) + (char)('a' + variants) + ".bgm")) variants++;
            var d = new MeshData(); var uv = new Vector2((m.Name[m.Name.Length - 1] - 'a') * 2, variants * 2);
            d.AddVertex(new Vector3(-r, 0, h), Vector3.UnitY, uv, Vector4.One); d.AddVertex(new Vector3(r, 0, h), Vector3.UnitY, uv, Vector4.One);
            d.AddVertex(new Vector3(r, h, h), Vector3.UnitY, uv, Vector4.One); d.AddVertex(new Vector3(-r, h, h), Vector3.UnitY, uv, Vector4.One); d.AddQuad(0, 1, 2, 3);
            Material mat;
            if (!_mats.TryGetValue(sheet, out mat))
            {
                float tr = .4f; foreach (var t in m.Materials) if (t.Name.StartsWith("imp_", StringComparison.Ordinal)) tr = t.Translucency;
                _mats[sheet] = mat = new Material { Kind = MaterialKind.Foliage, Albedo = Tex(sheet + "albedo"), Normal = Tex(sheet + "normal"), AlphaCutoff = .36f, Wind = -1f, Roughness = .75f, Translucency = tr, DoubleSided = true, CastShadows = false };
                if (m.Name.StartsWith("palm", StringComparison.Ordinal)) mat.Tint = new Vector4(PalmGreen, 1f);
            }
            var mesh = new Mesh(_e.GL, d); _meshes.Add(mesh);
            var last = p.Lods[3];
            foreach (var part in last.Parts)
            {
                Material caster;
                if (!_casters.TryGetValue(part.Material, out caster)) { caster = part.Material.Clone(); caster.ShadowOnly = true; _casters[part.Material] = caster; }
                part.Material = caster;
            }
            last.Parts.Add(new PropPart { Mesh = mesh, Material = mat }); last.Triangles += 2;
            // the coarse LOD2 has leaves of more than twice the size, which read as brush strokes: the fine LODs reach further and the impostor follows directly
            float near = p.LodDistances[0] * 1.3f, mid = p.LodDistances[1] * 1.7f;
            p.LodDistances = new[] { near, mid, mid, p.LodDistances[3] };
        }
        static readonly Vector3 PalmGreen = new Vector3(1.10f, 1.32f, 1.9f);
        readonly Dictionary<Material, Material> _casters = new Dictionary<Material, Material>();

        Prefab Build(BgmModel m)
        {
            var p = new Prefab
            {
                Name = m.Name, BoundRadius = m.Radius, Height = m.Height, CollisionRadius = m.CollisionRadius, CollisionHeight = m.CollisionHeight,
                SphereCollision = m.Sphere, LodDistances = m.LodDistances, Lods = new PropLod[m.Lods.Length]
            };
            p.Perches.AddRange(m.Perches); p.NestSpots.AddRange(m.Nests);
            // wood that may dissolve in front of the camera: twigs and thin stems; trunks over 25 cm, logs, cacti and all stone stay
            float core = Array.IndexOf(m.Tags, "tree") >= 0 && m.CollisionRadius > 0.125f ? m.CollisionRadius * 1.6f + 0.1f
                : m.CollisionRadius <= 0.125f && Array.Exists(m.Tags, t => t == "tree" || t == "bush" || t == "plant" || t == "branch" || t == "roots" || t == "flower" || t == "fern") ? 0f : -1f;
            // Super / Extreme: thin branches stand in the shade of their own leaves, pale twigs would shine through every bush
            if (Lush && !m.Name.StartsWith("dry_shrub", StringComparison.Ordinal) && (Array.IndexOf(m.Tags, "bush") >= 0 || Array.IndexOf(m.Tags, "young") >= 0))
            { foreach (var b in m.Materials) if (!b.Foliage) b.Tint *= .55f; }
            else if (Lush && Array.IndexOf(m.Tags, "broadleaf") >= 0) { foreach (var b in m.Materials) if (b.Name == "bark_beech") b.Tint *= .82f; }
            else if (Lush && Array.IndexOf(m.Tags, "conifer") >= 0) { foreach (var b in m.Materials) if (b.Name == "bark_spruce") b.Tint *= .62f; }
            if (Lush && m.Name.StartsWith("palm", StringComparison.Ordinal)) foreach (var b in m.Materials) if (b.Foliage) b.Tint *= PalmGreen;
            for (int l = 0; l < m.Lods.Length; l++)
            {
                var lod = new PropLod();
                foreach (var part in m.Lods[l])
                {
                    var mesh = new Mesh(_e.GL, part.Data) { FadeCore = core };
                    _meshes.Add(mesh);
                    lod.Parts.Add(new PropPart { Mesh = mesh, Material = MaterialOf(m.Materials[part.Material]) });
                    lod.Triangles += part.Data.TriangleCount;
                }
                p.Lods[l] = lod;
            }
            string sheet = SheetOf(m);
            if (sheet != null && Tex(sheet + "albedo") != null) UseSheet(m, p, sheet);
            return p;
        }

        /// <summary>Draws every model once in rows (model viewer: --set view=nature, --set only=palm,cactus filters by name or tag).</summary>
        public void DrawShowcase(SceneRenderer r, int lod, string only = "", float half = 34f)
        {
            var want = only.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            float x = -half, z = 0, depth = 0;
            foreach (var kv in Catalog)
            {
                bool show = want.Length == 0;
                foreach (var t in want) if (kv.Key.StartsWith(t, StringComparison.Ordinal) || Array.IndexOf(kv.Value.Tags, t) >= 0) show = true;
                if (!show) continue;
                var p = Get(kv.Key);
                if (p == null) continue;
                float w = Math.Max(.6f, p.BoundRadius * 1.05f);
                if (x + w * 2 > half) { x = -half; z -= depth + 3f; depth = 0; }
                foreach (var part in p.Lods[Math.Min(lod, p.Lods.Length - 1)].Parts) r.Draw(part.Mesh, part.Material, Matrix4x4.CreateTranslation(x + w, 0, z));
                x += w * 2; depth = Math.Max(depth, w * 2);
            }
        }

        public void Dispose()
        {
            foreach (var m in _meshes) m.Dispose();
            foreach (var t in _tex.Values) if (t != null) t.Dispose();
            _meshes.Clear(); _tex.Clear(); _mats.Clear(); _casters.Clear(); _prefabs.Clear();
        }
    }
}
