using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;
using Silk.NET.OpenGL;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// CONTRACT (owned by the 3D Model agent). GPU meshes for one BirdModelData + drawing with an animator pose.
    /// Create once per species/appearance combination and reuse across birds of that look (see BirdModelCache).
    /// Draw cost: one draw call per visible part (~15). For many distant birds use BirdModelCache.DrawLod (instanced).
    /// </summary>
    public sealed class BirdModelInstance : IDisposable
    {
        public BirdModelData Model { get; private set; }
        readonly List<Mesh> _meshes = new List<Mesh>();
        readonly List<Mesh[]> _variants = new List<Mesh[]>();

        public BirdModelInstance(GL gl, BirdModelData model)
        {
            Model = model;
            foreach (var p in model.Parts)
            {
                _meshes.Add(p.Mesh != null && p.Mesh.VertexCount > 0 ? new Mesh(gl, p.Mesh) : null);
                if (p.MeshVariants != null)
                {
                    var arr = new Mesh[p.MeshVariants.Length];
                    for (int i = 0; i < arr.Length; i++)
                        arr[i] = p.MeshVariants[i] == p.Mesh ? _meshes[_meshes.Count - 1] : (p.MeshVariants[i] != null && p.MeshVariants[i].VertexCount > 0 ? new Mesh(gl, p.MeshVariants[i]) : null);
                    _variants.Add(arr);
                }
                else _variants.Add(null);
            }
            _custom = model.SkinTexture != null || model.SkinGlow != Vector3.Zero || model.SkinOpacity < 1f || model.SkinMetallic >= 0f;
            foreach (var p in model.Parts) if (p.Glow != Vector3.Zero) _custom = true;
        }

        // 0.3: per-part materials for skins (pattern texture, opacity, metal, glow) and glowing parts (phoenix flames)
        readonly bool _custom;
        readonly Dictionary<Material, Material[]> _partMats = new Dictionary<Material, Material[]>();

        /// <summary>Material of part i derived from the caller's base material (null = use the base unchanged).</summary>
        Material PartMaterial(Material baseMat, int i, float time)
        {
            if (!_custom || baseMat == null) return null;
            Material[] arr;
            if (!_partMats.TryGetValue(baseMat, out arr))
            {
                if (_partMats.Count > 8) _partMats.Clear();
                arr = new Material[Model.Parts.Count];
                Material skinMat = BirdMaterials.ForSkin(baseMat, Model), skinNoTex = BirdMaterials.ForSkin(baseMat, Model, false);
                for (int k = 0; k < arr.Length; k++)
                {
                    var part = Model.Parts[k];
                    bool skinned = skinMat != baseMat && BirdMaterials.SkinTextured(part.Name);
                    Material m = skinned ? skinMat : skinNoTex;
                    if (part.Glow != Vector3.Zero) { m = m.Clone(); m.Emissive = m.Emissive + part.Glow; }
                    arr[k] = m == baseMat ? null : m;
                }
                _partMats[baseMat] = arr;
            }
            var pm = arr[i];
            if (pm != null)
            {
                var part = Model.Parts[i];
                if (part.Glow != Vector3.Zero && part.GlowFlicker > 0)
                {
                    float f = part.GlowFlicker;
                    float k = 1f + f * (0.22f * F.Sin(time * 7.3f + i * 1.7f) + 0.14f * F.Sin(time * 13.1f + i * 2.3f) + 0.09f * F.Sin(time * 23.7f + i));
                    pm.Emissive = baseMat.Emissive + Model.SkinGlow + part.Glow * k;
                }
            }
            return pm;
        }

        /// <summary>Draw the bird. world = placement of the model origin (feet) in the world.</summary>
        public void Draw(SceneRenderer r, Material mat, Matrix4x4 world, BirdAnimator anim)
        {
            float time = anim != null ? anim.Time : 0f;
            for (int i = 0; i < _meshes.Count; i++)
            {
                Mesh m = _meshes[i];
                if (anim != null && i < anim.PartVariant.Length)
                {
                    int v = anim.PartVariant[i];
                    var vars = _variants[i];
                    if (v >= 0 && vars != null && v < vars.Length) m = vars[v];
                }
                if (m == null) continue;
                Matrix4x4 pt = anim != null && i < anim.PartTransforms.Length ? anim.PartTransforms[i] : Matrix4x4.CreateTranslation(Model.Parts[i].Pivot);
                r.Draw(m, PartMaterial(mat, i, time) ?? mat, pt * world);
            }
        }

        public void Dispose()
        {
            var done = new HashSet<Mesh>();
            foreach (var m in _meshes) if (m != null && done.Add(m)) m.Dispose();
            foreach (var arr in _variants) if (arr != null) foreach (var m in arr) if (m != null && done.Add(m)) m.Dispose();
        }
    }

    /// <summary>
    /// Shared cache of bird GPU models keyed by species + appearance (+ lod), so 80 NPCs share a handful of meshes.
    /// Also renders distant birds as single merged meshes of pre-baked poses (BirdAnimator.LodFrame), batched with
    /// instancing: call DrawLod(...) for each far bird, then Flush(renderer) once per frame before renderer.End().
    /// </summary>
    public sealed class BirdModelCache : IDisposable
    {
        public const int LodFrameCount = 10;
        readonly GL _gl;
        readonly Dictionary<string, BirdModelInstance> _instances = new Dictionary<string, BirdModelInstance>();
        readonly Dictionary<string, LodSet> _lods = new Dictionary<string, LodSet>();
        readonly List<LodSet> _pending = new List<LodSet>();
        bool _flushed;

        sealed class LodSet
        {
            public Mesh[] Frames = new Mesh[LodFrameCount];
            public Matrix4x4[][] Inst = new Matrix4x4[LodFrameCount][];
            public int[] Count = new int[LodFrameCount];
            public Material Mat, BaseMat;
            public BirdModelData Model;
            public bool Queued;
        }

        public BirdModelCache(GL gl) { _gl = gl; }

        public static string Key(string species, BirdAppearance a, int lod)
        {
            var sb = new StringBuilder(species ?? "?");
            sb.Append('|').Append(lod);
            if (a != null)
            {
                if (a.PrimaryColor.HasValue) sb.Append("|p").Append(a.PrimaryColor.Value.ToString());
                if (a.SecondaryColor.HasValue) sb.Append("|s").Append(a.SecondaryColor.Value.ToString());
                foreach (var acc in a.Accessories) sb.Append('|').Append(acc);
                if (!string.IsNullOrEmpty(a.Skin)) sb.Append("|k").Append(a.Skin);
            }
            return sb.ToString();
        }

        /// <summary>Shared GPU model for a look (built on first use).</summary>
        public BirdModelInstance Get(string species, BirdAppearance appearance = null, int lod = 0)
        {
            string k = Key(species, appearance, lod);
            BirdModelInstance inst;
            if (!_instances.TryGetValue(k, out inst))
            {
                inst = new BirdModelInstance(_gl, BirdModels.Build(species, appearance, lod));
                _instances[k] = inst;
            }
            return inst;
        }

        /// <summary>Queue a distant bird (one merged mesh of the nearest baked pose). Batched per look + pose.</summary>
        public void DrawLod(SceneRenderer r, Material mat, Matrix4x4 world, BirdAnimator anim, string species, BirdAppearance appearance = null)
        {
            if (_flushed) { foreach (var s in _pending) { Array.Clear(s.Count, 0, s.Count.Length); s.Queued = false; } _pending.Clear(); _flushed = false; }
            string k = Key(species, appearance, 1);
            LodSet set;
            if (!_lods.TryGetValue(k, out set)) { set = BuildLod(species, appearance); _lods[k] = set; }
            int f = anim != null ? anim.LodFrame : 0;
            if (f < 0 || f >= LodFrameCount) f = 0;
            var arr = set.Inst[f];
            if (arr == null) { arr = new Matrix4x4[16]; set.Inst[f] = arr; }
            if (set.Count[f] >= arr.Length) { Array.Resize(ref arr, arr.Length * 2); set.Inst[f] = arr; }
            arr[set.Count[f]++] = world;
            if (set.BaseMat != mat) { set.BaseMat = mat; set.Mat = BirdMaterials.ForSkin(mat, set.Model); }
            if (!set.Queued) { set.Queued = true; _pending.Add(set); }
        }

        /// <summary>Submit all queued distant birds (one DrawInstanced per look + pose). Call once per frame before renderer.End().</summary>
        public void Flush(SceneRenderer r)
        {
            if (_flushed) return;
            foreach (var s in _pending)
                for (int f = 0; f < LodFrameCount; f++)
                    if (s.Count[f] > 0 && s.Frames[f] != null) r.DrawInstanced(s.Frames[f], s.Mat, s.Inst[f], s.Count[f]);
            _flushed = true;
        }

        LodSet BuildLod(string species, BirdAppearance appearance)
        {
            var model = BirdModels.Build(species, appearance, 1);
            var set = new LodSet { Model = model };
            var anim = new BirdAnimator(model);
            for (int f = 0; f < LodFrameCount; f++)
            {
                anim.BakePose(f);
                var merged = new MeshData();
                for (int i = 0; i < model.Parts.Count; i++)
                {
                    var part = model.Parts[i];
                    MeshData md = part.Mesh;
                    int v = anim.PartVariant[i];
                    if (v >= 0 && part.MeshVariants != null && v < part.MeshVariants.Length) md = part.MeshVariants[v];
                    if (md == null || md.VertexCount == 0) continue;
                    merged.Append(md, anim.PartTransforms[i]);
                }
                set.Frames[f] = new Mesh(_gl, merged);
            }
            return set;
        }

        public void Dispose()
        {
            foreach (var i in _instances.Values) i.Dispose();
            foreach (var s in _lods.Values) foreach (var m in s.Frames) if (m != null) m.Dispose();
            _instances.Clear(); _lods.Clear();
        }
    }

    /// <summary>
    /// Bird materials. Expected look: Material { Kind = Lit, Albedo = birds/feather_detail.png (greyscale, multiplied with the
    /// plumage vertex colors), Normal = birds/feather_normal.png, Roughness 0.7, Rim 0.5 }.
    /// UV convention of the bird meshes: on feathers U runs along the feather (0 base -> 1 tip, one tile per feather), V across;
    /// on the body U runs along the body (3 tiles) and V around (4 tiles).
    /// Missing textures fall back to white (vertex colors only) instead of the checker.
    /// </summary>
    public static class BirdMaterials
    {
        public static Material Create(BirdEngine.Core.Engine engine)
        {
            var a = engine.Assets;
            return new Material
            {
                Kind = MaterialKind.Lit,
                Albedo = Pick(a, "textures/birds/feather_detail_hi.png", "textures/birds/feather_detail.png"),
                Normal = Pick(a, "textures/birds/feather_normal_hi.png", "textures/birds/feather_normal.png"),
                Roughness = 0.7f,
                NormalStrength = 0.45f,
                Rim = 0.5f,
                UVScale = 1f,
            };
        }

        /// <summary>With <see cref="BirdModels.HighDetail"/> the 0.2 hi-res feather textures are used when present.</summary>
        static Texture2D Pick(BirdEngine.Assets.AssetManager a, string hi, string normal)
        {
            if ((BirdModels.HighDetail || BirdModels.SuperDetail) && a.Exists(hi)) return a.OptionalTexture(hi, true, false);
            return a.OptionalTexture(normal, true, false);
        }

        /// <summary>Parts that take the skin pattern texture (plumage); legs, beak, eyes-only parts and extras keep the base albedo.</summary>
        public static bool SkinTextured(string part)
        {
            return part == "body" || part == "neck" || part == "head" || part == "tail" || part.StartsWith("wing");
        }

        /// <summary>UV scale of skin pattern textures (body ≈ 1.5 tiles along, one tile per ~3 feathers).</summary>
        public static float SkinUVScale = 0.4f;

        static readonly Dictionary<string, Texture2D> SkinTex = new Dictionary<string, Texture2D>();

        /// <summary>
        /// 0.3: the base bird material adjusted for the model's skin (whole-bird glow, opacity, metal; with withTexture the
        /// optional pattern texture textures/birds/skins/&lt;skin&gt;.png replaces the feather-detail albedo — it is multiplied with
        /// the skin's vertex colours like feather_detail). Returns baseMat itself when the model has no skin.
        /// </summary>
        public static Material ForSkin(Material baseMat, BirdModelData model, bool withTexture = true)
        {
            if (baseMat == null || model == null) return baseMat;
            Texture2D tex = null;
            if (withTexture && model.SkinTexture != null)
            {
                if (!SkinTex.TryGetValue(model.SkinTexture, out tex))
                {
                    var e = BirdEngine.Core.Engine.Instance;
                    try { tex = e != null && e.Assets != null && e.Assets.Exists(model.SkinTexture) ? e.Assets.OptionalTexture(model.SkinTexture, true, false) : null; }
                    catch (Exception) { tex = null; }
                    SkinTex[model.SkinTexture] = tex;
                }
            }
            if (tex == null && model.SkinGlow == Vector3.Zero && model.SkinOpacity >= 1f && model.SkinMetallic < 0f) return baseMat;
            var m = baseMat.Clone();
            if (tex != null) { m.Albedo = tex; m.UVScale = baseMat.UVScale * SkinUVScale; }
            m.Emissive = baseMat.Emissive + model.SkinGlow;
            if (model.SkinOpacity < 1f) { m.Opacity = Math.Min(baseMat.Opacity, model.SkinOpacity); m.CastShadows = false; }
            if (model.SkinMetallic >= 0f) { m.Metallic = model.SkinMetallic; m.Roughness = Math.Min(m.Roughness, 0.38f); }
            return m;
        }

        /// <summary>Same material, translucent (Raven "Shadow Flight").</summary>
        public static Material CreateGhost(BirdEngine.Core.Engine engine, float opacity = 0.4f)
        {
            var m = Create(engine);
            m.Opacity = opacity; m.CastShadows = false;
            return m;
        }
    }
}
