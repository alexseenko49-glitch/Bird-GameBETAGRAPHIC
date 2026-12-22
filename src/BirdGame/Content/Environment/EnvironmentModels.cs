using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.Content.Geometry;
using BirdGame.World;

namespace BirdGame.Content.Environment
{
    /// <summary>One GPU mesh + material of a prop LOD.</summary>
    public sealed class PropPart
    {
        public Mesh Mesh;
        public Material Material;
        public MeshData Data;
    }

    public sealed class PropLod
    {
        public readonly List<PropPart> Parts = new List<PropPart>();
        public int Triangles;
    }

    /// <summary>A placeable environment object with LODs, collision and bird points (perches, nest spots) in local space.</summary>
    public sealed class Prefab
    {
        public string Name;
        public PropLod[] Lods;
        /// <summary>LOD i is used up to LodDistances[i] metres (scaled by instance scale); beyond the last value the prop is culled.</summary>
        public float[] LodDistances;
        public float BoundRadius = 2f, Height = 1f;
        /// <summary>Collision cylinder radius at the base (0 = walk-through, e.g. grass).</summary>
        public float CollisionRadius;
        public float CollisionHeight;
        public bool SphereCollision;
        public readonly List<Vector3> Perches = new List<Vector3>();
        public readonly List<Vector3> NestSpots = new List<Vector3>();
        public int TriangleCount(int lod) { return Lods[Math.Min(lod, Lods.Length - 1)].Triangles; }
    }

    /// <summary>Shared environment materials (textures from assets/textures/nature, terrain, water).</summary>
    public sealed class EnvMaterials
    {
        public Material Bark, BirchBark, DeadBark, Needles, Leaves, BirchLeaves, Grass, TallGrass, Reeds, Bush, Rock, Plain, PlainFoliage, Snow, Ice, Crystal, Terrain, Water, FrozenWater, Wood;
        // Phase 2 (fall back to tinted 0.1 textures when the Texture agent's files are missing)
        public Material AncientBark, MossBark, FrostBark, FrostNeedles, Fern, Ivy, Moss, DryGrass, FrostReeds;
        readonly Engine _e;
        readonly Dictionary<string, Material> _terrains = new Dictionary<string, Material>();

        /// <summary>minimal: only bark, water, ice and snow textures (maps whose plants, rocks and ground come from the NatureKit).</summary>
        public EnvMaterials(Engine e, bool minimal = false)
        {
            _e = e;
            var a = e.Assets;
            Func<string, Texture2D> T = p => a.Exists(p) && (!minimal || p.StartsWith("textures/water/", StringComparison.Ordinal) || p.StartsWith("textures/nature/bark_", StringComparison.Ordinal)) ? a.Texture(p, true, false) : null;
            Bark = new Material { Albedo = T("textures/nature/bark_albedo.png"), Normal = T("textures/nature/bark_normal.png"), Roughness = 0.92f, UVScale = 1f };
            BirchBark = new Material { Albedo = T("textures/nature/birch_bark_albedo.png"), Normal = T("textures/nature/birch_bark_normal.png"), Roughness = 0.85f };
            DeadBark = new Material { Albedo = T("textures/nature/bark_albedo.png"), Normal = T("textures/nature/bark_normal.png"), Roughness = 0.95f, Tint = new Vector4(0.85f, 0.82f, 0.8f, 1) };
            Wood = new Material { Albedo = T("textures/nature/bark_albedo.png"), Normal = T("textures/nature/bark_normal.png"), Roughness = 0.9f };
            Needles = new Material { Kind = MaterialKind.Foliage, Albedo = T("textures/nature/pine_needles_albedo.png"), AlphaCutoff = 0.42f, Wind = 0.25f, Roughness = 0.85f, DoubleSided = true };
            Leaves = new Material { Kind = MaterialKind.Foliage, Albedo = T("textures/nature/leaves_albedo.png"), AlphaCutoff = 0.42f, Wind = 0.35f, Roughness = 0.8f, DoubleSided = true };
            BirchLeaves = Leaves.Clone(); BirchLeaves.Wind = 0.5f;
            Grass = new Material { Kind = MaterialKind.Foliage, Albedo = T("textures/nature/grass_blades_albedo.png"), AlphaCutoff = 0.4f, Wind = 1.6f, Roughness = 0.9f, DoubleSided = true, CastShadows = false };
            TallGrass = Grass.Clone(); TallGrass.Wind = 1.3f; TallGrass.CastShadows = false;
            Reeds = Grass.Clone(); Reeds.Wind = 0.9f;
            Bush = new Material { Kind = MaterialKind.Foliage, Albedo = T("textures/nature/bush_albedo.png"), AlphaCutoff = 0.4f, Wind = 0.35f, Roughness = 0.85f, DoubleSided = true };
            Rock = new Material { Albedo = T("textures/nature/rock_detail_albedo.png"), Normal = T("textures/nature/rock_detail_normal.png"), Roughness = 0.85f, UVScale = 1f };
            Plain = new Material { Roughness = 0.75f };
            PlainFoliage = new Material { Roughness = 0.9f };
            Snow = new Material { Albedo = T("textures/nature/snow_cover_albedo.png"), Normal = T("textures/nature/snow_cover_normal.png"), Roughness = 0.6f, Sparkle = 0.6f };
            Ice = new Material { Roughness = 0.15f, Sparkle = 1f, Emissive = new Vector3(0.05f, 0.09f, 0.12f) };
            Crystal = new Material { Roughness = 0.12f, Sparkle = 1.2f, Emissive = new Vector3(0.12f, 0.2f, 0.28f) };
            Terrain = new Material { Kind = MaterialKind.Terrain, Roughness = 0.9f };
            string[] layers = { "grass", "snow", "rock", "dirt" };
            for (int i = 0; i < 4; i++)
            {
                Terrain.Layers[i] = T("textures/terrain/" + layers[i] + "_albedo.png") ?? Solid(e, i);
                Terrain.LayerNormals[i] = T("textures/terrain/" + layers[i] + "_normal.png");
            }
            Terrain.LayerUVScale = new[] { 0.12f, 0.08f, 0.06f, 0.1f };
            Water = new Material { Kind = MaterialKind.Water, Normal = T("textures/water/water_normal.png"), Roughness = 0.1f };
            var ancient = T("textures/nature/ancient_bark_albedo.png");
            AncientBark = new Material { Albedo = ancient ?? Bark.Albedo, Normal = T("textures/nature/ancient_bark_normal.png") ?? Bark.Normal, Roughness = 0.95f, Tint = ancient != null ? Vector4.One : new Vector4(0.78f, 0.74f, 0.68f, 1), NormalStrength = 1.3f };
            var mossBark = T("textures/nature/moss_bark_albedo.png");
            MossBark = new Material { Albedo = mossBark ?? Bark.Albedo, Normal = Bark.Normal, Roughness = 0.95f, Tint = mossBark != null ? Vector4.One : new Vector4(0.7f, 0.85f, 0.55f, 1) };
            var frostBark = T("textures/nature/frost_bark_albedo.png");
            FrostBark = new Material { Albedo = frostBark ?? Bark.Albedo, Normal = Bark.Normal, Roughness = 0.8f, Tint = frostBark != null ? Vector4.One : new Vector4(0.82f, 0.86f, 0.92f, 1), Sparkle = 0.3f };
            var snowyNeedles = T("textures/nature/snowy_needles_albedo.png");
            FrostNeedles = Needles.Clone(); if (snowyNeedles != null) FrostNeedles.Albedo = snowyNeedles; else FrostNeedles.Tint = new Vector4(0.8f, 0.92f, 0.95f, 1); FrostNeedles.Sparkle = 0.4f;
            var fern = T("textures/nature/fern_albedo.png");
            Fern = new Material { Kind = MaterialKind.Foliage, Albedo = fern ?? Leaves.Albedo, AlphaCutoff = 0.42f, Wind = 0.5f, Roughness = 0.85f, DoubleSided = true, CastShadows = false, Tint = fern != null ? Vector4.One : new Vector4(0.75f, 0.95f, 0.6f, 1) };
            FernAtlas = 2; // fern_albedo is a 2x2 atlas like leaves
            var ivy = T("textures/nature/ivy_albedo.png");
            Ivy = new Material { Kind = MaterialKind.Foliage, Albedo = ivy ?? Leaves.Albedo, AlphaCutoff = 0.42f, Wind = 0.1f, Roughness = 0.8f, DoubleSided = true, Tint = ivy != null ? Vector4.One : new Vector4(0.55f, 0.75f, 0.45f, 1) };
            IvyAtlas = ivy != null ? 1 : 2;
            var moss = T("textures/terrain/moss_albedo.png");
            Moss = new Material { Albedo = moss ?? T("textures/terrain/grass_albedo.png"), Normal = T("textures/terrain/moss_normal.png"), Roughness = 0.95f, UVScale = 1.5f, Tint = moss != null ? Vector4.One : new Vector4(0.65f, 0.85f, 0.45f, 1) };
            // snow-region grass/reeds: frosted straw (assets/models/textures/frost_grass_albedo.png, generated by
            // tools/models/gen_frost_grass.py); the tint cancels the clumps' green vertex colours
            var frostGrass = T("models/textures/frost_grass_albedo.png");
            DryGrass = Grass.Clone(); DryGrass.Wind = 0.8f;
            if (frostGrass != null) { DryGrass.Albedo = frostGrass; DryGrass.Tint = new Vector4(1.25f, 1.0f, 1.2f, 1); } else DryGrass.Tint = new Vector4(1.15f, 0.85f, 0.6f, 1);
            FrostReeds = DryGrass.Clone(); FrostReeds.Wind = 0.3f;
            FrozenWater = new Material { Kind = MaterialKind.Water, Frozen = 1f, Albedo = T("textures/water/ice_albedo.png"), Normal = T("textures/water/ice_normal.png"), Roughness = 0.3f, Sparkle = 0.8f };
        }

        public int FernAtlas = 2, IvyAtlas = 2;

        /// <summary>A terrain material with custom layers, e.g. {"moss","snow","rock","leaf_litter"}; each layer falls back to
        /// grass/snow/rock/dirt (slot order) when the texture is missing. Slot 1 sparkles like snow in the shader.</summary>
        public Material TerrainWith(string l0, string l1, string l2, string l3)
        {
            string key = l0 + "|" + l1 + "|" + l2 + "|" + l3;
            Material m;
            if (_terrains.TryGetValue(key, out m)) return m;
            var a = _e.Assets;
            Func<string, Texture2D> T = p => a.Exists(p) ? a.Texture(p, true, false) : null;
            m = new Material { Kind = MaterialKind.Terrain, Roughness = 0.9f };
            string[] want = { l0, l1, l2, l3 }, fb = { "grass", "snow", "rock", "dirt" };
            for (int i = 0; i < 4; i++)
            {
                var t = T("textures/terrain/" + want[i] + "_albedo.png");
                m.Layers[i] = t ?? Terrain.Layers[i];
                m.LayerNormals[i] = t != null ? T("textures/terrain/" + want[i] + "_normal.png") : Terrain.LayerNormals[i];
            }
            m.LayerUVScale = new[] { 0.12f, 0.08f, 0.06f, 0.1f };
            _terrains[key] = m;
            return m;
        }

        static Texture2D Solid(Engine e, int layer)
        {
            switch (layer)
            {
                case 0: return Texture2D.Solid(e.GL, 86, 120, 52);
                case 1: return Texture2D.Solid(e.GL, 236, 240, 246);
                case 2: return Texture2D.Solid(e.GL, 120, 116, 110);
                default: return Texture2D.Solid(e.GL, 112, 90, 62);
            }
        }
    }

    /// <summary>
    /// Procedural environment props: conifers (pine/spruce), snowy pines, oaks, birches, dead trees, bushes, berry bushes,
    /// grass clumps, reeds, flowers, rocks, boulders, fallen logs, stumps, nests, mushrooms, ice crystal clusters, plus
    /// item pickup meshes (static ItemMesh). Trees: bark tubes (tiling bark UVs) + alpha-cutout foliage cards with
    /// crown-spherical normals and vertex-color AO/tint; 3 LODs (near cards, reduced cards, low-poly far shapes).
    /// </summary>
    public sealed class EnvironmentModels : IDisposable
    {
        public readonly EnvMaterials Mat;
        readonly Engine _engine;
        public readonly Dictionary<string, Prefab[]> Sets = new Dictionary<string, Prefab[]>();
        readonly List<Mesh> _owned = new List<Mesh>();

        public const int Variants = 3;

        readonly HashSet<string> _only;

        public EnvironmentModels(Engine engine) : this(engine, null) { }

        /// <summary>only = prop set names to build (null = all). Prefabs are deterministic per set, so filtering does not change them.</summary>
        public EnvironmentModels(Engine engine, HashSet<string> only)
        {
            _engine = engine;
            _only = only;
            bool minimal = only != null && NatureTerrain.Available(engine);
            if (minimal) foreach (var n in only) if (n != "nest" && n != "ice_crystals") { minimal = false; break; }
            Mat = new EnvMaterials(engine, minimal);
            Add("pine", 4, i => Conifer(1000 + i, false, i % 2 == 1));
            Add("snow_pine", 3, i => Conifer(2000 + i, true, i % 2 == 0));
            Add("oak", 3, i => Broadleaf(3000 + i, false));
            Add("birch", 3, i => Birch(4000 + i));
            Add("dead_tree", 2, i => DeadTree(5000 + i));
            Add("bush", 3, i => Bush(6000 + i, false));
            Add("berry_bush", 2, i => Bush(6500 + i, true));
            Add("grass", 2, i => GrassClump(7000 + i, false));
            Add("tall_grass", 3, i => GrassClump(7100 + i, true));
            Add("reeds", 2, i => Reeds(7200 + i));
            Add("flowers", 3, i => Flowers(7300 + i));
            Add("rock", 4, i => Rock(8000 + i, false, 0));
            Add("boulder", 3, i => Rock(8100 + i, true, 0));
            Add("snow_rock", 3, i => Rock(8200 + i, false, 1));
            Add("mossy_rock", 2, i => Rock(8300 + i, false, 2));
            Add("log", 2, i => Log(9000 + i));
            Add("stump", 2, i => Stump(9100 + i));
            Add("nest", 1, i => Nest(9200 + i));
            Add("mushrooms", 2, i => Mushrooms(9300 + i));
            Add("ice_crystals", 2, i => IceCrystals(9400 + i));
            Add("snow_bush", 2, i => SnowMound(9500 + i));
            // ---- Phase 2 props (Snowy Fall, Endless Forest)
            Add("snow_spruce", 3, i => Conifer(2100 + i, true, true, 1));
            Add("snow_pine_laden", 2, i => Conifer(2300 + i, true, false, 1));
            Add("frost_pine", 2, i => Swap(Swap(Conifer(2200 + i, false, i % 2 == 0), Mat.Needles, Mat.FrostNeedles), Mat.Bark, Mat.FrostBark));
            Add("giant_oak", 3, i => Scaled(Swap(Broadleaf(3100 + i, false), Mat.Bark, Mat.AncientBark), 2.3f + 0.25f * i));
            Add("giant_pine", 2, i => Scaled(Swap(Conifer(1100 + i, false, false), Mat.Bark, Mat.AncientBark), 1.7f + 0.2f * i));
            Add("ivy_tree", 2, i => IvyTree(Broadleaf(3200 + i, false), 3200 + i));
            Add("fern", 3, i => Fern(9600 + i));
            Add("moss_mound", 2, i => MossMound(9700 + i));
            Add("big_log", 2, i => Scaled(Swap(Log(9010 + i), Mat.Bark, Mat.MossBark), 2.2f));
            Add("mossy_log", 2, i => Swap(Log(9020 + i), Mat.Bark, Mat.MossBark));
            Add("snow_log", 2, i => SnowLog(Swap(Log(9030 + i), Mat.Bark, Mat.FrostBark)));
            Add("frozen_reeds", 2, i => Swap(Reeds(7250 + i), Mat.Reeds, Mat.FrostReeds));
            Add("snow_grass", 2, i => Swap(GrassClump(7050 + i, false), Mat.Grass, Mat.DryGrass));
        }

        void Add(string name, int count, Func<int, Prefab> build)
        {
            if (_only != null && !_only.Contains(name)) return;
            var arr = new Prefab[count];
            for (int i = 0; i < count; i++) { arr[i] = build(i); arr[i].Name = name + "_" + i; Upload(arr[i]); }
            Sets[name] = arr;
        }

        void Upload(Prefab p)
        {
            foreach (var l in p.Lods)
            {
                l.Triangles = 0;
                foreach (var part in l.Parts)
                {
                    if (part.Data == null || part.Data.VertexCount == 0) continue;
                    part.Mesh = new Mesh(_engine.GL, part.Data);
                    l.Triangles += part.Data.TriangleCount;
                    _owned.Add(part.Mesh);
                    part.Data = null;
                }
                l.Parts.RemoveAll(x => x.Mesh == null);
            }
        }

        static PropLod Lod(params object[] pairs)
        {
            var l = new PropLod();
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                var md = pairs[i] as MeshData;
                if (md != null && md.VertexCount > 0) l.Parts.Add(new PropPart { Data = md, Material = (Material)pairs[i + 1] });
            }
            return l;
        }

        // ---------------------------------------------------------------- Phase 2 helpers / props
        static Prefab Swap(Prefab p, Material from, Material to)
        {
            foreach (var l in p.Lods) foreach (var part in l.Parts) if (part.Material == from) part.Material = to;
            return p;
        }

        /// <summary>Uniformly scales a prefab (geometry, sizes, perches, nest spots); LOD distances grow with size.</summary>
        static Prefab Scaled(Prefab p, float k)
        {
            var m = Matrix4x4.CreateScale(k);
            foreach (var l in p.Lods)
                foreach (var part in l.Parts)
                    if (part.Data != null)
                        for (int i = 0; i < part.Data.VertexCount; i++) part.Data.Positions[i] *= k;
            p.Height *= k; p.BoundRadius *= k; p.CollisionRadius *= k; p.CollisionHeight *= k;
            for (int i = 0; i < p.Perches.Count; i++) p.Perches[i] *= k;
            for (int i = 0; i < p.NestSpots.Count; i++) p.NestSpots[i] *= k;
            if (p.LodDistances != null) for (int i = 0; i < p.LodDistances.Length; i++) p.LodDistances[i] *= Math.Min(2f, (float)Math.Sqrt(k));
            return p;
        }

        /// <summary>Broadleaf tree with ivy climbing the trunk (cards spiralling up to the first forks).</summary>
        Prefab IvyTree(Prefab p, int seed)
        {
            var r = new Rng(seed * 3 + 1);
            float top = p.Height * 0.4f, R = p.CollisionRadius / 1.2f;
            for (int lod = 0; lod < 2; lod++)
            {
                var ivy = new MeshData();
                int n = lod == 0 ? 26 : 10;
                for (int i = 0; i < n; i++)
                {
                    float t = (i + r.NextFloat()) / n;
                    float a = t * 9f + r.Range(-0.6f, 0.6f);
                    float y = t * top;
                    Vector3 d = new Vector3(F.Cos(a), 0, F.Sin(a));
                    Vector3 c = d * (R * 1.08f) + Vector3.UnitY * y;
                    float sz = r.Range(0.45f, 0.75f) * (lod == 0 ? 1f : 1.5f);
                    Vector3 side = new Vector3(-d.Z, 0, d.X);
                    var col = F.Mul(Col(0.85f, 1f, 0.8f), r.Range(0.75f, 1.05f) * F.Lerp(0.7f, 1f, t));
                    ClusterCard(ivy, c + d * 0.05f, side * sz, Vector3.UnitY * sz, Mat.IvyAtlas == 1 ? 0 : r.Range(0, 4), c - d, col, Mat.IvyAtlas);
                }
                p.Lods[lod].Parts.Add(new PropPart { Data = ivy, Material = Mat.Ivy });
            }
            return p;
        }

        /// <summary>Fern clump: 7-11 arching fronds (fern atlas or leaf-atlas fallback).</summary>
        Prefab Fern(int seed)
        {
            var r = new Rng(seed);
            var m = new MeshData();
            int n = r.Range(7, 12);
            float L = r.Range(0.6f, 1.0f);
            for (int i = 0; i < n; i++)
            {
                float a = i * F.TwoPi / n + r.Range(-0.3f, 0.3f);
                Vector3 d = new Vector3(F.Cos(a), 0, F.Sin(a));
                float len = L * r.Range(0.75f, 1.15f);
                Vector3 tip = d * len * 0.85f + Vector3.UnitY * len * r.Range(0.35f, 0.6f);
                Vector3 side = new Vector3(-d.Z, 0, d.X);
                var cb = F.Mul(Col(0.55f, 0.7f, 0.45f), r.Range(0.85f, 1.05f)); var ct = F.Mul(Col(0.95f, 1.05f, 0.85f), r.Range(0.9f, 1.1f));
                FoliageCard(m, Vector3.UnitY * 0.02f, tip, side, len * 0.32f, len * 0.22f, Mat.FernAtlas == 1 ? 0 : r.Range(0, 4), new Vector3(0, -0.3f, 0), cb, ct, 3, Mat.FernAtlas);
            }
            var prefab = new Prefab { Height = L * 0.7f, Lods = new[] { Lod(m, Mat.Fern) }, LodDistances = new[] { 2000f }, BoundRadius = L };
            return prefab;
        }

        /// <summary>Low lumpy moss cushion (moss texture).</summary>
        Prefab MossMound(int seed)
        {
            var r = new Rng(seed);
            var m = new MeshData();
            int n = r.Range(2, 4);
            for (int i = 0; i < n; i++)
            {
                float rad = r.Range(0.4f, 0.9f);
                MeshKit.Ellipsoid(m, new Vector3(r.Range(-0.5f, 0.5f), -rad * 0.15f, r.Range(-0.5f, 0.5f)), new Vector3(rad, rad * r.Range(0.25f, 0.4f), rad * r.Range(0.8f, 1.2f)), F.Mul(Col(0.9f, 1f, 0.85f), r.Range(0.8f, 1f)), 8, 4);
            }
            return new Prefab { Height = 0.4f, Lods = new[] { Lod(m, Mat.Moss) }, LodDistances = new[] { 2000f }, BoundRadius = 1.4f };
        }

        /// <summary>Log with a snow cap along its top.</summary>
        Prefab SnowLog(Prefab p)
        {
            float L = p.BoundRadius / 0.55f, R = p.Height / 2f;
            var snow = new MeshData();
            MeshKit.Ellipsoid(snow, new Vector3(0, R * 1.75f, 0), new Vector3(R * 0.95f, R * 0.4f, L * 0.47f), Col(0.95f, 0.97f, 1f), 8, 5);
            p.Lods[0].Parts.Add(new PropPart { Data = snow, Material = Mat.Snow });
            p.Height += R * 0.3f;
            return p;
        }

        /// <summary>Draws one of every prop in rows (model viewer).</summary>
        public void DrawShowcase(SceneRenderer r, float time)
        {
            float x = -30;
            int row = 0;
            foreach (var kv in Sets)
            {
                var p = kv.Value[0];
                float w = Math.Max(1.5f, p.BoundRadius * 1.1f);
                var m = Matrix4x4.CreateTranslation(x + w, 0, -row * 14f);
                foreach (var part in p.Lods[0].Parts) r.Draw(part.Mesh, part.Material, m);
                x += w * 2;
                if (x > 30) { x = -30; row++; }
            }
        }

        public void Dispose() { foreach (var m in _owned) m.Dispose(); _owned.Clear(); }

        // ================================================================== helpers

        static Vector4 Col(float r, float g, float b) { return new Vector4(r, g, b, 1); }

        /// <summary>Bark tube with tiling UVs (U around, V up the trunk ~1.6 m per tile).</summary>
        static void BarkTube(MeshData m, List<Vector3> path, List<float> radii, int sides, Vector4 tint, float aoBase = 0.6f)
        {
            float r0 = radii[0];
            float uv = Math.Max(1f, (float)Math.Round(F.TwoPi * r0 / 0.7f));
            MeshKit.Tube(m, path, radii, sides, (t, v) => F.Mul(tint, F.Lerp(aoBase, 1f, F.Smooth(0f, 0.25f, t))), false, true, Vector3.UnitX, uv, 1f / 1.6f);
        }

        /// <summary>Foliage card (quad strip bent along a curve) using an atlas cell; normals blended towards the crown sphere.</summary>
        static void FoliageCard(MeshData m, Vector3 a, Vector3 b, Vector3 side, float width, float sag, int cell, Vector3 crown, Vector4 cBase, Vector4 cTip, int segs = 2, float cellsPerRow = 2)
        {
            float cs = 1f / cellsPerRow;
            float u0 = (cell % (int)cellsPerRow) * cs, v0 = (cell / (int)cellsPerRow % (int)cellsPerRow) * cs;
            Vector3 dir = b - a;
            Vector3 cardN = MathX.SafeNormalize(Vector3.Cross(dir, side), Vector3.UnitY);
            int start = m.VertexCount;
            for (int i = 0; i <= segs; i++)
            {
                float t = (float)i / segs;
                Vector3 c = a + dir * t - Vector3.UnitY * sag * t * t;
                float w = width * (0.55f + 0.45f * F.Sin(F.Pi * F.Clamp(t * 0.9f + 0.1f, 0, 1)));
                Vector4 col = F.Mix(cBase, cTip, t);
                for (int k = 0; k < 2; k++)
                {
                    Vector3 p = c + side * (k == 0 ? -w : w) * 0.5f;
                    Vector3 sph = MathX.SafeNormalize(p - crown, Vector3.UnitY);
                    Vector3 n = MathX.SafeNormalize(sph * 0.75f + cardN * (Vector3.Dot(cardN, sph) >= 0 ? 0.25f : -0.25f) + Vector3.UnitY * 0.15f, Vector3.UnitY);
                    m.AddVertex(p, n, new Vector2(u0 + (k == 0 ? 0.02f : cs - 0.02f), v0 + cs - 0.01f - (cs - 0.02f) * t), col);
                }
            }
            for (int i = 0; i < segs; i++)
            {
                int q = start + i * 2;
                m.AddQuad(q, q + 1, q + 3, q + 2);
            }
        }

        /// <summary>Flat quad facing an arbitrary direction (leaf cluster cards).</summary>
        static void ClusterCard(MeshData m, Vector3 c, Vector3 ax, Vector3 ay, int cell, Vector3 crown, Vector4 col, float cellsPerRow = 2)
        {
            float cs = 1f / cellsPerRow;
            float u0 = (cell % (int)cellsPerRow) * cs, v0 = (cell / (int)cellsPerRow % (int)cellsPerRow) * cs;
            Vector3[] P = { c - ax - ay, c + ax - ay, c + ax + ay, c - ax + ay };
            Vector2[] U = { new Vector2(u0 + 0.01f, v0 + cs - 0.01f), new Vector2(u0 + cs - 0.01f, v0 + cs - 0.01f), new Vector2(u0 + cs - 0.01f, v0 + 0.01f), new Vector2(u0 + 0.01f, v0 + 0.01f) };
            int s = m.VertexCount;
            for (int i = 0; i < 4; i++)
            {
                Vector3 n = MathX.SafeNormalize((P[i] - crown) * 0.8f + Vector3.UnitY * 0.35f, Vector3.UnitY);
                float ao = F.Lerp(0.6f, 1.05f, F.Smooth(-0.6f, 0.8f, n.Y));
                m.AddVertex(P[i], n, U[i], F.Mul(col, ao));
            }
            m.AddQuad(s, s + 1, s + 2, s + 3);
        }

        static Vector3 RandDir(Rng r) { var v = r.InsideUnitSphere(); return MathX.SafeNormalize(v, Vector3.UnitY); }

        // ================================================================== trees

        /// <summary>Pine / spruce. spruce = narrow conical crown down low; pine = higher, rounder crown.</summary>
        Prefab Conifer(int seed, bool snowy, bool spruce, int style = 0)
        {
            var r = new Rng(seed);
            float H = spruce ? r.Range(16f, 24f) : r.Range(18f, 27f);
            float trunkR = H * r.Range(0.016f, 0.02f);
            float crownBase = spruce ? H * r.Range(0.12f, 0.22f) : H * r.Range(0.38f, 0.5f);
            float maxLen = spruce ? H * 0.21f : H * 0.17f;
            Vector4 tint = F.Mul(Col(0.85f, 0.95f, 0.8f), r.Range(0.85f, 1.1f));
            if (snowy) tint = F.Mul(Col(0.8f, 0.9f, 0.85f), 0.95f);
            if (style == 1) tint = Col(0.95f, 1f, 0.97f);
            var lods = new PropLod[3];
            var prefab = new Prefab { Height = H, CollisionRadius = trunkR * 1.4f, CollisionHeight = H };
            for (int lod = 0; lod < 2; lod++)
            {
                var rr = new Rng(seed * 7 + 1);
                var bark = new MeshData(); var fol = new MeshData(); var snow = new MeshData();
                // trunk
                var path = new List<Vector3>(); var radii = new List<float>();
                Vector3 lean = new Vector3(rr.Range(-0.3f, 0.3f), 0, rr.Range(-0.3f, 0.3f));
                int ts = lod == 0 ? 8 : 5;
                for (int i = 0; i <= ts; i++)
                {
                    float t = (float)i / ts;
                    path.Add(new Vector3(0, -0.4f + (H + 0.4f) * t, 0) + lean * t * t);
                    radii.Add(trunkR * (F.Lerp(1f, 0.08f, F.Pow(t, 0.9f)) + (t < 0.05f ? 0.35f * (1 - t / 0.05f) : 0)));
                }
                BarkTube(bark, path, radii, lod == 0 ? 7 : 5, Col(0.95f, 0.9f, 0.88f));
                // whorls
                float y = crownBase;
                float step = spruce ? 0.85f : 1.0f;
                int whorl = 0;
                while (y < H - 0.6f)
                {
                    float rel = (y - crownBase) / (H - crownBase);
                    float len = maxLen * F.Pow(1 - rel, spruce ? 0.95f : 0.7f) * rr.Range(0.85f, 1.1f) + 0.35f;
                    if (!spruce) len *= F.Lerp(0.7f, 1f, F.Smooth(0f, 0.3f, rel));
                    int nb = lod == 0 ? rr.Range(5, 8) : 3;
                    float a0 = rr.Range(0f, F.TwoPi);
                    Vector3 axis = Vector3.Lerp(path[0], path[path.Count - 1], (y + 0.4f) / (H + 0.4f));
                    axis = new Vector3(lean.X * F.Pow(y / H, 2), y, lean.Z * F.Pow(y / H, 2));
                    for (int b = 0; b < nb; b++)
                    {
                        float a = a0 + b * F.TwoPi / nb + rr.Range(-0.25f, 0.25f);
                        Vector3 d = new Vector3(F.Cos(a), 0, F.Sin(a));
                        float droop = spruce ? F.Lerp(0.35f, 0.1f, rel) : F.Lerp(0.1f, -0.15f, rel);
                        Vector3 tip = axis + d * len + Vector3.UnitY * (-droop * len);
                        Vector3 side = new Vector3(-d.Z, 0, d.X);
                        float w = len * (lod == 0 ? 0.62f : 0.95f);
                        float ao = F.Lerp(0.5f, 1f, F.Smooth(0f, 0.9f, rel));
                        Vector4 cb = F.Mul(tint, ao * 0.65f), ct = F.Mul(tint, ao * 1.05f);
                        Vector3 crown = new Vector3(0, y + 0.5f, 0);
                        int cell = rr.Range(0, 4);
                        FoliageCard(fol, axis + d * trunkR * 0.5f, tip, side + Vector3.UnitY * 0.15f, w, len * 0.18f, cell, crown, cb, ct, lod == 0 ? 2 : 1);
                        if (lod == 0)
                        {
                            Vector3 side2 = Vector3.Normalize(side * 0.35f + Vector3.UnitY);
                            FoliageCard(fol, axis + d * trunkR, tip + Vector3.UnitY * 0.15f, side2, w * 0.7f, len * 0.15f, (cell + 1) & 3, crown, cb, ct, 2);
                            if (whorl % 3 == 1 && rel > 0.2f && rel < 0.75f && b % 3 == 0) prefab.Perches.Add(axis + d * len * 0.45f + Vector3.UnitY * 0.12f);
                        }
                    }
                    if (style == 1 && lod == 0)
                    {
                        // snow-laden spruce: the needle cards already carry snow (snowy_needles); add only thin, irregular
                        // clumps lying along some branches, following the droop. LOD1 relies on the texture alone.
                        for (int b = 0; b < nb; b++)
                        {
                            uint hh = (uint)(seed * 7919 + whorl * 131 + b * 17);
                            if (F.Hash((int)hh) > 0.45f + 0.25f * rel) continue;
                            float a = a0 + b * F.TwoPi / nb;
                            Vector3 d = new Vector3(F.Cos(a), 0, F.Sin(a));
                            float droop = F.Lerp(0.35f, 0.1f, rel);
                            Vector3 tip = axis + d * len + Vector3.UnitY * (-droop * len);
                            float t0 = 0.12f + 0.15f * F.Hash((int)hh + 3), t1 = 0.6f + 0.3f * F.Hash((int)hh + 5);
                            float w = len * (0.16f + 0.1f * F.Hash((int)hh + 7));
                            var sp = new List<Vector3>(); var sr = new List<float>();
                            for (int k = 0; k < 4; k++)
                            {
                                float t = F.Lerp(t0, t1, k / 3f);
                                float bend = t * t * droop * len * 0.35f; // sag a little more than the straight card toward the tip
                                sp.Add(Vector3.Lerp(axis, tip, t) + Vector3.UnitY * (0.09f - bend * 0.2f) + new Vector3(-d.Z, 0, d.X) * (F.Hash((int)hh + 11 + k) - 0.5f) * w * 0.6f);
                                sr.Add(w * (k == 0 ? 0.5f : k == 3 ? 0.25f : 0.75f + 0.45f * F.Hash((int)hh + 20 + k)));
                            }
                            int s0 = snow.VertexCount;
                            MeshKit.Tube(snow, sp, sr, 4, (t, v) => Col(0.95f, 0.97f, 1f), false, true, Vector3.UnitY, 2f, 0.5f);
                            Vector3 st = sp[0], dir = sp[3] - sp[0]; float dl = dir.Length(); dir /= Math.Max(1e-4f, dl);
                            for (int i = s0; i < snow.VertexCount; i++)
                            {
                                var p = snow.Positions[i];
                                float t = F.Clamp01(Vector3.Dot(p - st, dir) / dl);
                                Vector3 onLine = st + dir * dl * t;
                                Vector3 off = p - onLine;
                                off.Y *= off.Y > 0 ? 0.3f : 0.12f; // thin cap, almost flat underside
                                snow.Positions[i] = onLine + off;
                                if (off.Y < -0.005f) snow.Colors[i] = Col(0.74f, 0.79f, 0.86f);
                            }
                        }
                    }
                    else if (snowy && style != 1)
                    {
                        // snow tier: a lumpy flattened white cone resting on the whorl
                        var sp = new List<Vector3>(); var sr = new List<float>();
                        float sl = len * 0.95f;
                        sp.Add(axis + Vector3.UnitY * (0.25f + len * 0.12f)); sr.Add(0.02f);
                        sp.Add(axis + Vector3.UnitY * (0.18f + len * 0.04f)); sr.Add(sl * 0.55f);
                        sp.Add(axis + Vector3.UnitY * (0.02f - len * 0.12f)); sr.Add(sl * 0.98f);
                        sp.Add(axis + Vector3.UnitY * (-0.08f - len * 0.14f)); sr.Add(sl * 0.9f);
                        int start = snow.VertexCount;
                        MeshKit.Tube(snow, sp, sr, lod == 0 ? 9 : 6, (t, v) => Col(0.95f, 0.97f, 1f), true, false, Vector3.UnitX, 2f, 0.5f);
                        var nz = new Noise(seed + whorl);
                        for (int i = start; i < snow.VertexCount; i++)
                        {
                            var p = snow.Positions[i];
                            float n = nz.Sample(p.X * 1.3f, p.Z * 1.3f + y);
                            Vector3 rad = new Vector3(p.X, 0, p.Z);
                            snow.Positions[i] = p + rad * 0.12f * n + Vector3.UnitY * 0.08f * n;
                        }
                        // snow underside darker (shadowed)
                        for (int i = start; i < snow.VertexCount; i++) if (snow.Normals[i].Y < 0) snow.Colors[i] = Col(0.7f, 0.74f, 0.8f);
                    }
                    y += step * (style == 1 ? rr.Range(0.7f, 1.35f) : rr.Range(0.85f, 1.15f)) * (lod == 0 ? 1f : 1.6f);
                    whorl++;
                }
                // top tuft
                FoliageCard(fol, new Vector3(lean.X, H - 1.4f, lean.Z), new Vector3(lean.X, H + 0.4f, lean.Z), Vector3.UnitX, 0.9f, 0f, 0, new Vector3(0, H - 1, 0), F.Mul(tint, 0.9f), tint, 1);
                FoliageCard(fol, new Vector3(lean.X, H - 1.4f, lean.Z), new Vector3(lean.X, H + 0.4f, lean.Z), Vector3.UnitZ, 0.9f, 0f, 1, new Vector3(0, H - 1, 0), F.Mul(tint, 0.9f), tint, 1);
                lods[lod] = Lod(bark, Mat.Bark, fol, style == 1 ? Mat.FrostNeedles : Mat.Needles, snow, Mat.Snow);
            }
            prefab.Perches.Add(new Vector3(0, H + 0.2f, 0));
            // far LOD: stacked cones
            {
                var far = new MeshData();
                Vector4 green = F.Mul(Col(0.11f, 0.2f, 0.11f), tint.Y);
                if (snowy) green = Col(0.62f, 0.68f, 0.7f);
                MeshKit.Cylinder(far, Vector3.Zero, new Vector3(0, crownBase + 0.5f, 0), trunkR, trunkR * 0.7f, 3, Col(0.25f, 0.2f, 0.16f), false);
                int tiers = 3;
                for (int i = 0; i < tiers; i++)
                {
                    float y0 = F.Lerp(crownBase, H, (float)i / tiers) - 0.5f, y1 = Math.Min(H + 0.3f, y0 + (H - crownBase) / tiers * 1.7f);
                    float rad = maxLen * (1 - (float)i / tiers) * 0.95f + 0.3f;
                    MeshKit.Cylinder(far, new Vector3(0, y0, 0), new Vector3(0, y1, 0), rad, 0.05f, 6, F.Mul(green, 0.8f + 0.1f * i), false);
                }
                lods[2] = Lod(far, Mat.Plain);
            }
            prefab.Lods = lods;
            prefab.LodDistances = new[] { 55f, 150f, 2000f };
            prefab.BoundRadius = Math.Max(H * 0.55f, maxLen + 1);
            return prefab;
        }

        /// <summary>Recursive branch skeleton (tubes) collecting branch-end points for leaf clusters.</summary>
        static void Branch(MeshData bark, Rng r, Vector3 p0, Vector3 dir, float len, float rad, int depth, int maxDepth, List<Vector3> ends, List<Vector3> forks, int sides, float upPull, Vector4 tint)
        {
            int segs = depth == 0 ? 5 : 3;
            var path = new List<Vector3>(); var radii = new List<float>();
            Vector3 p = p0, d = dir;
            for (int i = 0; i <= segs; i++)
            {
                float t = (float)i / segs;
                path.Add(p); radii.Add(rad * F.Lerp(1f, 0.55f, t));
                d = MathX.SafeNormalize(d + new Vector3(r.Range(-0.18f, 0.18f), upPull, r.Range(-0.18f, 0.18f)), Vector3.UnitY);
                p += d * len / segs;
            }
            BarkTube(bark, path, radii, Math.Max(3, sides - depth * 2), tint, depth == 0 ? 0.6f : 0.85f);
            if (depth >= maxDepth) { ends.Add(path[path.Count - 1]); ends.Add(path[path.Count - 2]); return; }
            int kids = depth == 0 ? r.Range(3, 6) : r.Range(2, 4);
            for (int k = 0; k < kids; k++)
            {
                float t = depth == 0 ? r.Range(0.55f, 0.95f) : r.Range(0.4f, 1f);
                int idx = Math.Min(path.Count - 1, (int)(t * segs));
                Vector3 bp = path[idx];
                if (depth == 0) forks.Add(bp);
                float ang = r.Range(0f, F.TwoPi);
                Vector3 side = new Vector3(F.Cos(ang), 0, F.Sin(ang));
                Vector3 nd = MathX.SafeNormalize(dir * 0.45f + side * r.Range(0.6f, 1.1f) + Vector3.UnitY * r.Range(0.1f, 0.5f), Vector3.UnitY);
                Branch(bark, r, bp, nd, len * r.Range(0.5f, 0.7f), radii[idx] * 0.6f, depth + 1, maxDepth, ends, forks, sides, upPull, tint);
            }
        }

        Prefab Broadleaf(int seed, bool dead)
        {
            var r = new Rng(seed);
            float H = r.Range(10f, 15f);
            float trunkH = H * r.Range(0.28f, 0.38f);
            float trunkR = r.Range(0.32f, 0.45f);
            var prefab = new Prefab { Height = H, CollisionRadius = trunkR * 1.2f, CollisionHeight = H * 0.8f };
            Vector4 leafTint = F.Mul(Col(0.95f, 1f, 0.85f), r.Range(0.85f, 1.1f));
            var lods = new PropLod[3];
            Vector3 crown = new Vector3(0, trunkH + (H - trunkH) * 0.5f, 0);
            float crownR = (H - trunkH) * 0.6f;
            for (int lod = 0; lod < 2; lod++)
            {
                var rr = new Rng(seed * 13 + 5);
                var bark = new MeshData(); var fol = new MeshData();
                var ends = new List<Vector3>(); var forks = new List<Vector3>();
                Branch(bark, rr, new Vector3(0, -0.4f, 0), Vector3.UnitY, trunkH + 0.4f + (H - trunkH) * 0.35f, trunkR, 0, lod == 0 ? 2 : 1, ends, forks, lod == 0 ? 8 : 5, 0.05f, Col(0.9f, 0.88f, 0.86f));
                if (lod == 0) foreach (var f in forks) prefab.NestSpots.Add(f + Vector3.UnitY * 0.15f);
                // leaf clusters around the branch ends + fill the crown volume
                var centers = new List<Vector3>(ends);
                int fill = lod == 0 ? 14 : 6;
                for (int i = 0; i < fill; i++) { var v = rr.InsideUnitSphere(); centers.Add(crown + new Vector3(v.X * crownR, v.Y * crownR * 0.7f + crownR * 0.15f, v.Z * crownR)); }
                foreach (var c in centers)
                {
                    float cr = rr.Range(1.3f, 2.1f) * (lod == 0 ? 1f : 1.35f);
                    int cards = lod == 0 ? 3 : 2;
                    float rel = F.Clamp01((c.Y - trunkH) / (H - trunkH));
                    Vector4 col = F.Mul(leafTint, F.Lerp(0.6f, 1.05f, rel) * rr.Range(0.9f, 1.08f));
                    for (int k = 0; k < cards; k++)
                    {
                        Vector3 n = RandDir(rr);
                        Vector3 ax = MathX.SafeNormalize(Vector3.Cross(n, Vector3.UnitY + new Vector3(0.01f, 0, 0)), Vector3.UnitX) * cr;
                        Vector3 ay = MathX.SafeNormalize(Vector3.Cross(n, ax), Vector3.UnitY) * cr;
                        ClusterCard(fol, c + RandDir(rr) * cr * 0.25f, ax, ay, rr.Range(0, 4), crown, col);
                    }
                }
                for (int i = 0; i < ends.Count; i += 4) if (lod == 0 && ends[i].Y > trunkH + 1.5f) prefab.Perches.Add(ends[i] - Vector3.UnitY * 0.2f);
                lods[lod] = Lod(bark, Mat.Bark, fol, Mat.Leaves);
            }
            {
                var far = new MeshData();
                MeshKit.Cylinder(far, Vector3.Zero, new Vector3(0, trunkH + 1, 0), trunkR, trunkR * 0.7f, 4, Col(0.28f, 0.22f, 0.17f), false);
                var rr = new Rng(seed + 99);
                Vector4 g = F.Mul(Col(0.2f, 0.3f, 0.12f), leafTint.Y);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 c = crown + new Vector3(rr.Range(-1, 1) * crownR * 0.4f, rr.Range(-0.2f, 0.5f) * crownR * 0.5f, rr.Range(-1, 1) * crownR * 0.4f);
                    MeshKit.Ellipsoid(far, c, new Vector3(crownR * 0.7f, crownR * 0.55f, crownR * 0.7f), F.Mul(g, rr.Range(0.85f, 1.1f)), 6, 4);
                }
                lods[2] = Lod(far, Mat.Plain);
            }
            prefab.Lods = lods;
            prefab.LodDistances = new[] { 55f, 150f, 2000f };
            prefab.BoundRadius = Math.Max(H * 0.6f, crownR * 1.4f);
            return prefab;
        }

        Prefab Birch(int seed)
        {
            var r = new Rng(seed);
            float H = r.Range(12f, 18f);
            float trunkR = r.Range(0.14f, 0.2f);
            var prefab = new Prefab { Height = H, CollisionRadius = trunkR * 1.3f, CollisionHeight = H };
            var lods = new PropLod[3];
            Vector4 leafTint = Col(1.05f, 1.1f, 0.75f);
            float crownBase = H * 0.35f, crownR = H * 0.16f;
            for (int lod = 0; lod < 2; lod++)
            {
                var rr = new Rng(seed * 17 + 3);
                var bark = new MeshData(); var fol = new MeshData();
                var path = new List<Vector3>(); var radii = new List<float>();
                Vector3 lean = new Vector3(rr.Range(-0.5f, 0.5f), 0, rr.Range(-0.5f, 0.5f));
                for (int i = 0; i <= 7; i++)
                {
                    float t = i / 7f;
                    path.Add(new Vector3(0, -0.3f + (H + 0.3f) * t, 0) + lean * t * t + new Vector3(F.Sin(t * 7 + seed) * 0.08f, 0, 0));
                    radii.Add(trunkR * F.Lerp(1f, 0.1f, t));
                }
                MeshKit.Tube(bark, path, radii, lod == 0 ? 7 : 5, (t, v) => F.Mul(Col(1, 1, 1), F.Lerp(0.7f, 1f, F.Smooth(0, 0.2f, t))), false, true, Vector3.UnitX, 1f, 1f / 1.6f);
                int nb = lod == 0 ? 16 : 8;
                for (int b = 0; b < nb; b++)
                {
                    float t = F.Lerp(0.38f, 0.95f, (float)b / nb) + rr.Range(-0.03f, 0.03f);
                    Vector3 bp = new Vector3(0, H * t, 0) + lean * t * t;
                    float ang = b * 2.4f + rr.Range(-0.3f, 0.3f);
                    Vector3 d = MathX.SafeNormalize(new Vector3(F.Cos(ang), rr.Range(0.4f, 0.9f), F.Sin(ang)), Vector3.UnitY);
                    float len = crownR * F.Lerp(1.3f, 0.6f, (t - 0.38f) / 0.6f) * rr.Range(0.8f, 1.2f);
                    var bpath = new List<Vector3> { bp, bp + d * len * 0.5f, bp + d * len + Vector3.UnitY * -len * 0.15f };
                    BarkTube(bark, bpath, new List<float> { trunkR * 0.3f, trunkR * 0.18f, trunkR * 0.08f }, 3, Col(0.35f, 0.32f, 0.3f), 0.8f);
                    Vector3 end = bpath[2];
                    int cards = lod == 0 ? 3 : 2;
                    for (int k = 0; k < cards; k++)
                    {
                        float cr = rr.Range(0.9f, 1.4f) * (lod == 0 ? 1 : 1.3f);
                        Vector3 c = Vector3.Lerp(bp, end, rr.Range(0.5f, 1.05f)) + Vector3.UnitY * -0.3f;
                        Vector3 n = RandDir(rr);
                        Vector3 ax = MathX.SafeNormalize(Vector3.Cross(n, Vector3.UnitY), Vector3.UnitX) * cr;
                        Vector3 ay = new Vector3(0, -cr * 1.2f, 0) + ax * 0.1f; // hanging (drooping) clusters
                        ClusterCard(fol, c, ax, ay, rr.Range(0, 4), new Vector3(0, H * 0.65f, 0), F.Mul(leafTint, rr.Range(0.85f, 1.05f) * F.Lerp(0.7f, 1f, t)));
                    }
                    if (lod == 0 && b % 5 == 2) prefab.Perches.Add(bp + d * len * 0.5f);
                }
                lods[lod] = Lod(bark, Mat.BirchBark, fol, Mat.BirchLeaves);
            }
            {
                var far = new MeshData();
                MeshKit.Cylinder(far, Vector3.Zero, new Vector3(0, H * 0.6f, 0), trunkR, trunkR * 0.6f, 3, Col(0.85f, 0.85f, 0.82f), false);
                MeshKit.Ellipsoid(far, new Vector3(0, H * 0.68f, 0), new Vector3(crownR * 1.2f, H * 0.3f, crownR * 1.2f), Col(0.33f, 0.45f, 0.16f), 6, 4);
                lods[2] = Lod(far, Mat.Plain);
            }
            prefab.Lods = lods;
            prefab.LodDistances = new[] { 50f, 140f, 2000f };
            prefab.BoundRadius = H * 0.55f;
            return prefab;
        }

        Prefab DeadTree(int seed)
        {
            var r = new Rng(seed);
            float H = r.Range(8f, 13f);
            var prefab = new Prefab { Height = H, CollisionRadius = 0.4f, CollisionHeight = H };
            var lods = new PropLod[2];
            for (int lod = 0; lod < 2; lod++)
            {
                var rr = new Rng(seed * 3 + 1);
                var bark = new MeshData(); var ends = new List<Vector3>(); var forks = new List<Vector3>();
                Branch(bark, rr, new Vector3(0, -0.4f, 0), Vector3.UnitY, H * 0.65f, r.Range(0.28f, 0.38f), 0, lod == 0 ? 2 : 1, ends, forks, lod == 0 ? 7 : 4, 0.1f, Col(0.62f, 0.6f, 0.58f));
                if (lod == 0) { for (int i = 0; i < ends.Count; i += 3) prefab.Perches.Add(ends[i]); foreach (var f in forks) prefab.NestSpots.Add(f); }
                lods[lod] = Lod(bark, Mat.DeadBark);
            }
            prefab.Lods = lods;
            prefab.LodDistances = new[] { 70f, 300f };
            prefab.BoundRadius = H * 0.6f;
            return prefab;
        }

        // ================================================================== small vegetation

        Prefab Bush(int seed, bool berries)
        {
            var r = new Rng(seed);
            float R = r.Range(0.8f, 1.3f);
            var prefab = new Prefab { Height = R * 1.3f };
            var lods = new PropLod[2];
            for (int lod = 0; lod < 2; lod++)
            {
                var rr = new Rng(seed * 5 + 2);
                var fol = new MeshData(); var extra = new MeshData();
                Vector3 c = new Vector3(0, R * 0.6f, 0);
                int cards = lod == 0 ? 7 : 3;
                for (int k = 0; k < cards; k++)
                {
                    float a = k * F.Pi / cards + rr.Range(-0.2f, 0.2f);
                    Vector3 n = new Vector3(F.Cos(a), rr.Range(-0.3f, 0.5f), F.Sin(a));
                    n = Vector3.Normalize(n);
                    Vector3 ax = MathX.SafeNormalize(Vector3.Cross(n, Vector3.UnitY), Vector3.UnitX) * R * rr.Range(0.9f, 1.15f);
                    Vector3 ay = MathX.SafeNormalize(Vector3.Cross(ax, n), Vector3.UnitY) * R * 0.75f;
                    if (ay.Y < 0) ay = -ay;
                    float cr = 1f / 1f;
                    var col = F.Mul(berries ? Col(0.85f, 0.95f, 0.8f) : Col(0.95f, 1f, 0.9f), rr.Range(0.85f, 1.05f));
                    ClusterCard(fol, c + RandDir(rr) * R * 0.2f, ax, ay, 0, c - Vector3.UnitY * R * 0.4f, col, cr);
                }
                if (berries)
                {
                    int nb = lod == 0 ? 22 : 8;
                    for (int i = 0; i < nb; i++)
                    {
                        Vector3 d = RandDir(rr); if (d.Y < -0.2f) d.Y = -d.Y * 0.5f;
                        Vector3 p = c + new Vector3(d.X * R * 0.85f, d.Y * R * 0.65f, d.Z * R * 0.85f);
                        Vector4 bc = rr.Chance(0.75f) ? Col(0.75f, 0.06f, 0.1f) : Col(0.45f, 0.05f, 0.3f);
                        MeshKit.Ellipsoid(extra, p, new Vector3(0.05f), bc, lod == 0 ? 6 : 4, lod == 0 ? 4 : 2);
                    }
                }
                lods[lod] = Lod(fol, Mat.Bush, extra, Mat.Plain);
            }
            prefab.Lods = lods;
            prefab.LodDistances = new[] { 45f, 130f };
            prefab.BoundRadius = R * 1.3f;
            return prefab;
        }

        Prefab GrassClump(int seed, bool tall)
        {
            var r = new Rng(seed);
            var prefab = new Prefab();
            var m = new MeshData();
            float h = tall ? r.Range(0.8f, 1.15f) : r.Range(0.35f, 0.55f);
            float w = tall ? 0.7f : 0.55f;
            int cards = 3;
            for (int k = 0; k < cards; k++)
            {
                float a = k * F.Pi / cards + r.Range(-0.2f, 0.2f);
                Vector3 side = new Vector3(F.Cos(a), 0, F.Sin(a)) * w * 0.5f;
                Vector3 lean = new Vector3(-side.Z, 0, side.X) * r.Range(-0.4f, 0.4f);
                int s = m.VertexCount;
                Vector4 cb = tall ? Col(0.62f, 0.66f, 0.42f) : Col(0.55f, 0.66f, 0.4f), ct = tall ? Col(1.05f, 1.0f, 0.7f) : Col(1f, 1.05f, 0.85f);
                for (int i = 0; i <= 2; i++)
                {
                    float t = i / 2f;
                    Vector3 c = Vector3.UnitY * h * t + lean * t * t;
                    for (int j = 0; j < 2; j++)
                        m.AddVertex(c + side * (j == 0 ? -1 : 1) * (1 - 0.15f * t), Vector3.Normalize(Vector3.UnitY + side * 0.3f), new Vector2(j, 1 - t), F.Mix(cb, ct, t));
                }
                m.AddQuad(s, s + 1, s + 3, s + 2); m.AddQuad(s + 2, s + 3, s + 5, s + 4);
            }
            prefab.Lods = new[] { Lod(m, tall ? Mat.TallGrass : Mat.Grass) };
            prefab.LodDistances = new[] { 2000f };
            prefab.BoundRadius = h;
            prefab.Height = h;
            return prefab;
        }

        Prefab Reeds(int seed)
        {
            var r = new Rng(seed);
            var prefab = new Prefab();
            var m = new MeshData(); var heads = new MeshData();
            for (int k = 0; k < 4; k++)
            {
                float a = k * F.Pi / 4 + r.Range(-0.2f, 0.2f);
                float h = r.Range(1.3f, 2f);
                Vector3 side = new Vector3(F.Cos(a), 0, F.Sin(a)) * 0.35f;
                int s = m.VertexCount;
                for (int i = 0; i <= 1; i++)
                    for (int j = 0; j < 2; j++)
                        m.AddVertex(Vector3.UnitY * h * i + side * (j == 0 ? -1 : 1) * (1 - 0.4f * i), Vector3.UnitY, new Vector2(j, 1 - i), i == 0 ? Col(0.5f, 0.55f, 0.35f) : Col(0.85f, 0.85f, 0.6f));
                m.AddQuad(s, s + 1, s + 3, s + 2);
            }
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = new Vector3(r.Range(-0.25f, 0.25f), 0, r.Range(-0.25f, 0.25f));
                float h = r.Range(1.4f, 2.1f);
                MeshKit.Cylinder(heads, p, p + Vector3.UnitY * h, 0.012f, 0.008f, 3, Col(0.45f, 0.5f, 0.3f), false);
                MeshKit.Cylinder(heads, p + Vector3.UnitY * (h - 0.05f), p + Vector3.UnitY * (h + 0.22f), 0.035f, 0.035f, 5, Col(0.35f, 0.22f, 0.12f), true);
            }
            prefab.Lods = new[] { Lod(m, Mat.Reeds, heads, Mat.Plain) };
            prefab.LodDistances = new[] { 2000f };
            prefab.BoundRadius = 2f; prefab.Height = 2f;
            return prefab;
        }

        Prefab Flowers(int seed)
        {
            var r = new Rng(seed);
            var prefab = new Prefab();
            var m = new MeshData();
            Vector4[] petals = { Col(0.95f, 0.85f, 0.2f), Col(0.95f, 0.95f, 0.95f), Col(0.55f, 0.35f, 0.85f), Col(0.95f, 0.35f, 0.5f), Col(0.95f, 0.5f, 0.15f) };
            Vector4 pc = petals[seed % petals.Length];
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = new Vector3(r.Range(-0.3f, 0.3f), 0, r.Range(-0.3f, 0.3f));
                float h = r.Range(0.2f, 0.45f);
                Vector3 top = p + new Vector3(r.Range(-0.05f, 0.05f), h, r.Range(-0.05f, 0.05f));
                MeshKit.Cylinder(m, p, top, 0.006f, 0.004f, 3, Col(0.3f, 0.5f, 0.2f), false);
                // petal disc
                int c = m.AddVertex(top + Vector3.UnitY * 0.01f, Vector3.UnitY, Vector2.Zero, Col(0.9f, 0.7f, 0.1f));
                int n = 6, s0 = m.VertexCount;
                float pr = r.Range(0.035f, 0.055f);
                for (int k = 0; k < n; k++)
                {
                    float a = k * F.TwoPi / n;
                    m.AddVertex(top + new Vector3(F.Cos(a) * pr, -0.005f, F.Sin(a) * pr), Vector3.UnitY, Vector2.Zero, F.Mul(pc, r.Range(0.9f, 1.05f)));
                }
                for (int k = 0; k < n; k++) { m.AddTriangle(c, s0 + (k + 1) % n, s0 + k); m.AddTriangle(c, s0 + k, s0 + (k + 1) % n); }
            }
            prefab.Lods = new[] { Lod(m, Mat.Plain) };
            prefab.LodDistances = new[] { 2000f };
            prefab.BoundRadius = 0.6f; prefab.Height = 0.5f;
            return prefab;
        }

        // ================================================================== rocks & wood

        /// <summary>Noise-displaced subdivided icosphere. kind: 0 plain, 1 snow-capped, 2 mossy.</summary>
        Prefab Rock(int seed, bool boulder, int kind)
        {
            var r = new Rng(seed);
            var noise = new Noise(seed);
            float R = boulder ? r.Range(2.2f, 4f) : r.Range(0.5f, 1.4f);
            Vector3 squash = new Vector3(r.Range(0.85f, 1.25f), r.Range(0.5f, 0.8f), r.Range(0.85f, 1.25f));
            var prefab = new Prefab { Height = R * squash.Y * 1.4f, CollisionRadius = R * Math.Max(squash.X, squash.Z) * 0.92f, CollisionHeight = R * squash.Y * 1.3f, SphereCollision = true };
            var lods = new PropLod[2];
            for (int lod = 0; lod < 2; lod++)
            {
                var m = Icosphere(lod == 0 ? (boulder ? 3 : 2) : 1);
                for (int i = 0; i < m.VertexCount; i++)
                {
                    Vector3 d = m.Positions[i];
                    float n = noise.Fbm(d.X * 1.6f + 7, d.Z * 1.6f + d.Y * 1.3f, 4) * 0.35f + noise.Sample(d.X * 5f, d.Y * 5f + d.Z * 3f) * 0.06f;
                    // flatten facets a bit (rocky planes)
                    Vector3 p = d * (1 + n) * R * squash;
                    p.Y = p.Y < -0.15f * R ? -0.15f * R + (p.Y + 0.15f * R) * 0.3f : p.Y;
                    p.Y += R * squash.Y * 0.35f;
                    m.Positions[i] = p;
                }
                MeshKit.RecalcNormals(m);
                var nz2 = new Noise(seed + 1);
                for (int i = 0; i < m.VertexCount; i++)
                {
                    Vector3 p = m.Positions[i], n = m.Normals[i];
                    float v = nz2.Sample(p.X * 0.8f, p.Z * 0.8f + p.Y) * 0.5f + 0.5f;
                    Vector4 c = F.Mul(Col(0.78f, 0.76f, 0.73f), F.Lerp(0.75f, 1.08f, v) * F.Lerp(0.6f, 1f, F.Smooth(-0.1f, 0.4f, p.Y / (R + 0.01f))));
                    if (kind == 1) c = F.Mix(c, Col(1.25f, 1.28f, 1.32f), F.Smooth(0.35f, 0.7f, n.Y + 0.15f * v));
                    if (kind == 2 || (kind == 0 && seed % 3 == 0)) c = F.Mix(c, Col(0.35f, 0.5f, 0.2f), F.Smooth(0.5f, 0.85f, n.Y + 0.2f * v) * (kind == 2 ? 0.9f : 0.45f));
                    m.Colors[i] = c;
                    // triplanar-ish UV: project on the dominant axis
                    Vector3 an = new Vector3(Math.Abs(n.X), Math.Abs(n.Y), Math.Abs(n.Z));
                    m.UVs[i] = (an.Y > an.X && an.Y > an.Z ? new Vector2(p.X, p.Z) : an.X > an.Z ? new Vector2(p.Z, p.Y) : new Vector2(p.X, p.Y)) * 0.45f;
                }
                lods[lod] = Lod(m, Mat.Rock);
            }
            prefab.Perches.Add(new Vector3(0, R * squash.Y * 1.3f, 0));
            prefab.Lods = lods;
            prefab.LodDistances = boulder ? new[] { 90f, 700f } : new[] { 40f, 220f };
            prefab.BoundRadius = R * 1.5f;
            return prefab;
        }

        static MeshData Icosphere(int subdiv)
        {
            float t = (1f + F.Sqrt(5f)) / 2f;
            var verts = new List<Vector3> {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
            for (int i = 0; i < verts.Count; i++) verts[i] = Vector3.Normalize(verts[i]);
            var faces = new List<int[]> {
                new[]{0,11,5}, new[]{0,5,1}, new[]{0,1,7}, new[]{0,7,10}, new[]{0,10,11}, new[]{1,5,9}, new[]{5,11,4}, new[]{11,10,2}, new[]{10,7,6}, new[]{7,1,8},
                new[]{3,9,4}, new[]{3,4,2}, new[]{3,2,6}, new[]{3,6,8}, new[]{3,8,9}, new[]{4,9,5}, new[]{2,4,11}, new[]{6,2,10}, new[]{8,6,7}, new[]{9,8,1} };
            for (int s = 0; s < subdiv; s++)
            {
                var cache = new Dictionary<long, int>();
                Func<int, int, int> mid = (a, b) =>
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    int idx;
                    if (cache.TryGetValue(key, out idx)) return idx;
                    verts.Add(Vector3.Normalize((verts[a] + verts[b]) * 0.5f));
                    cache[key] = verts.Count - 1;
                    return verts.Count - 1;
                };
                var nf = new List<int[]>();
                foreach (var f in faces)
                {
                    int a = mid(f[0], f[1]), b = mid(f[1], f[2]), c = mid(f[2], f[0]);
                    nf.Add(new[] { f[0], a, c }); nf.Add(new[] { f[1], b, a }); nf.Add(new[] { f[2], c, b }); nf.Add(new[] { a, b, c });
                }
                faces = nf;
            }
            var m = new MeshData();
            foreach (var v in verts) m.AddVertex(v, v, Vector2.Zero, Vector4.One);
            foreach (var f in faces) m.AddTriangle(f[0], f[1], f[2]);
            return m;
        }

        Prefab Log(int seed)
        {
            var r = new Rng(seed);
            float L = r.Range(4f, 7f), R = r.Range(0.25f, 0.4f);
            var prefab = new Prefab { Height = R * 2, CollisionRadius = R * 1.1f, CollisionHeight = R * 2 };
            var bark = new MeshData(); var cut = new MeshData();
            var path = new List<Vector3>(); var radii = new List<float>();
            for (int i = 0; i <= 5; i++) { float t = i / 5f; path.Add(new Vector3(0, R * 0.85f + F.Sin(t * 3 + seed) * 0.05f, -L / 2 + L * t)); radii.Add(R * F.Lerp(1f, 0.8f, t)); }
            MeshKit.Tube(bark, path, radii, 8, (t, v) => F.Mix(Col(0.85f, 0.82f, 0.78f), Col(0.45f, 0.6f, 0.3f), F.Smooth(0.6f, 0.9f, F.Sin(v * F.TwoPi)) * 0.7f), false, false, Vector3.UnitY, 2f, 1f / 1.6f);
            MeshKit.Tube(cut, new List<Vector3> { path[0] - Vector3.UnitZ * 0.01f, path[0] }, new List<float> { radii[0] * 0.98f, radii[0] * 0.98f }, 8, (t, v) => Col(0.72f, 0.58f, 0.4f), true, false, Vector3.UnitY);
            MeshKit.Tube(cut, new List<Vector3> { path[5], path[5] + Vector3.UnitZ * 0.01f }, new List<float> { radii[5] * 0.98f, radii[5] * 0.98f }, 8, (t, v) => Col(0.72f, 0.58f, 0.4f), false, true, Vector3.UnitY);
            // two broken branch stubs
            MeshKit.Cylinder(bark, path[2], path[2] + new Vector3(0.4f, 0.6f, 0.2f), R * 0.3f, R * 0.12f, 4, Col(0.8f, 0.78f, 0.75f));
            MeshKit.Cylinder(bark, path[4], path[4] + new Vector3(-0.5f, 0.3f, 0.1f), R * 0.25f, R * 0.1f, 4, Col(0.8f, 0.78f, 0.75f));
            prefab.Lods = new[] { Lod(bark, Mat.Bark, cut, Mat.Plain) };
            prefab.LodDistances = new[] { 160f };
            prefab.BoundRadius = L * 0.55f;
            prefab.Perches.Add(new Vector3(0, R * 1.85f, 0));
            prefab.SphereCollision = true; prefab.CollisionRadius = R * 1.2f;
            return prefab;
        }

        Prefab Stump(int seed)
        {
            var r = new Rng(seed);
            float R = r.Range(0.3f, 0.5f), h = r.Range(0.4f, 0.8f);
            var prefab = new Prefab { Height = h, CollisionRadius = R, CollisionHeight = h };
            var bark = new MeshData(); var top = new MeshData();
            MeshKit.Tube(bark, new List<Vector3> { new Vector3(0, -0.2f, 0), new Vector3(0, h * 0.3f, 0), new Vector3(0, h, 0) }, new List<float> { R * 1.35f, R * 1.05f, R }, 9, (t, v) => Col(0.85f, 0.82f, 0.78f), false, false, Vector3.UnitX, 2f, 1f / 1.6f);
            int c = top.AddVertex(new Vector3(0, h + 0.01f, 0), Vector3.UnitY, Vector2.Zero, Col(0.75f, 0.6f, 0.42f));
            int n = 9, s0 = top.VertexCount;
            for (int k = 0; k < n; k++) { float a = k * F.TwoPi / n; top.AddVertex(new Vector3(F.Cos(a) * R, h, F.Sin(a) * R), Vector3.UnitY, Vector2.Zero, Col(0.55f, 0.42f, 0.3f)); }
            for (int k = 0; k < n; k++) top.AddTriangle(c, s0 + (k + 1) % n, s0 + k);
            prefab.Lods = new[] { Lod(bark, Mat.Bark, top, Mat.Plain) };
            prefab.LodDistances = new[] { 120f };
            prefab.BoundRadius = R * 1.5f;
            prefab.Perches.Add(new Vector3(0, h + 0.02f, 0));
            return prefab;
        }

        /// <summary>Woven twig bowl (~0.5 m across).</summary>
        Prefab Nest(int seed)
        {
            var r = new Rng(seed);
            var m = new MeshData();
            float R = 0.26f, depth = 0.12f;
            int twigs = 34;
            for (int i = 0; i < twigs; i++)
            {
                float a0 = r.Range(0f, F.TwoPi), span = r.Range(1.2f, 2.4f);
                float rad = R * r.Range(0.75f, 1.1f), y = r.Range(0.02f, depth + 0.04f);
                var path = new List<Vector3>(); var radii = new List<float>();
                for (int k = 0; k <= 4; k++)
                {
                    float a = a0 + span * k / 4f;
                    float rr2 = rad * (1 + 0.06f * F.Sin(k * 2.3f + i));
                    path.Add(new Vector3(F.Cos(a) * rr2, y + F.Sin(k * 1.7f + i) * 0.025f, F.Sin(a) * rr2));
                    radii.Add(0.012f * r.Range(0.7f, 1.2f));
                }
                Vector4 c = F.Mul(Col(0.48f, 0.36f, 0.22f), r.Range(0.7f, 1.2f));
                MeshKit.Tube(m, path, radii, 3, (t, v) => c, true, true, Vector3.UnitY);
            }
            // bowl inside (darker, soft lining) + base
            MeshKit.Grid(m, 4, 10, (u, v) =>
            {
                float a = v * F.TwoPi, rr2 = R * 0.85f * F.Sin(u * F.Pi * 0.5f);
                return new Vector3(F.Cos(a) * rr2, 0.04f + depth * (1 - F.Cos(u * F.Pi * 0.5f)) * 0.9f, F.Sin(a) * rr2);
            }, (u, v, p) => Col(0.32f, 0.24f, 0.15f), new Vector2(1, 1), true, false, true);
            MeshKit.Ellipsoid(m, new Vector3(0, 0.06f, 0), new Vector3(R * 1.02f, 0.07f, R * 1.02f), Col(0.4f, 0.3f, 0.19f), 10, 4);
            var prefab = new Prefab { Height = 0.2f };
            prefab.Lods = new[] { Lod(m, Mat.Plain) };
            prefab.LodDistances = new[] { 120f };
            prefab.BoundRadius = 0.4f;
            prefab.Perches.Add(new Vector3(0, 0.12f, 0));
            return prefab;
        }

        /// <summary>Raw nest mesh (for gameplay highlighting / UI).</summary>
        public Prefab NestPrefab { get { return Sets["nest"][0]; } }

        Prefab Mushrooms(int seed)
        {
            var r = new Rng(seed);
            var m = new MeshData();
            bool red = seed % 2 == 0;
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = new Vector3(r.Range(-0.25f, 0.25f), 0, r.Range(-0.25f, 0.25f));
                float h = r.Range(0.06f, 0.16f), cr = h * r.Range(0.5f, 0.8f);
                MeshKit.Cylinder(m, p - Vector3.UnitY * 0.02f, p + Vector3.UnitY * h, cr * 0.25f, cr * 0.2f, 5, Col(0.92f, 0.9f, 0.84f));
                Vector4 capC = red ? Col(0.8f, 0.12f, 0.08f) : Col(0.55f, 0.38f, 0.22f);
                int s = m.VertexCount;
                MeshKit.Ellipsoid(m, p + Vector3.UnitY * h, new Vector3(cr, cr * 0.55f, cr), capC, 8, 4);
                for (int k = s; k < m.VertexCount; k++)
                {
                    var q = m.Positions[k];
                    if (q.Y < p.Y + h) { q.Y = p.Y + h - (p.Y + h - q.Y) * 0.15f; m.Positions[k] = q; m.Colors[k] = Col(0.9f, 0.86f, 0.78f); }
                    else if (red && F.Hash(k, seed) > 0.8f) m.Colors[k] = Col(0.95f, 0.95f, 0.92f);
                }
            }
            var prefab = new Prefab { Height = 0.2f };
            prefab.Lods = new[] { Lod(m, Mat.Plain) };
            prefab.LodDistances = new[] { 60f };
            prefab.BoundRadius = 0.4f;
            return prefab;
        }

        Prefab IceCrystals(int seed)
        {
            var r = new Rng(seed);
            var m = new MeshData();
            for (int i = 0; i < 7; i++)
            {
                Vector3 d = MathX.SafeNormalize(new Vector3(r.Range(-0.6f, 0.6f), 1f, r.Range(-0.6f, 0.6f)), Vector3.UnitY);
                float h = r.Range(0.5f, 1.4f), rad = h * r.Range(0.12f, 0.2f);
                Vector3 b = new Vector3(r.Range(-0.3f, 0.3f), -0.1f, r.Range(-0.3f, 0.3f));
                AddPrism(m, b, d, h, rad, Col(0.72f, 0.88f, 0.98f), Col(0.92f, 0.98f, 1f));
            }
            var prefab = new Prefab { Height = 1.4f, CollisionRadius = 0.5f, CollisionHeight = 1.2f };
            prefab.Lods = new[] { Lod(m, Mat.Crystal) };
            prefab.LodDistances = new[] { 180f };
            prefab.BoundRadius = 1.2f;
            prefab.Perches.Add(new Vector3(0, 1.3f, 0));
            return prefab;
        }

        /// <summary>Hexagonal crystal prism with pointed tip (flat shaded).</summary>
        static void AddPrism(MeshData m, Vector3 b, Vector3 d, float h, float rad, Vector4 cBase, Vector4 cTip)
        {
            Vector3 u = MathX.SafeNormalize(Vector3.Cross(d, Vector3.UnitX), Vector3.UnitZ), v = Vector3.Cross(d, u);
            Vector3 top = b + d * h * 0.78f, tip = b + d * h;
            for (int k = 0; k < 6; k++)
            {
                float a0 = k * F.TwoPi / 6, a1 = (k + 1) * F.TwoPi / 6;
                Vector3 o0 = (u * F.Cos(a0) + v * F.Sin(a0)) * rad, o1 = (u * F.Cos(a1) + v * F.Sin(a1)) * rad;
                Vector3 n = Vector3.Normalize(o0 + o1);
                int s = m.VertexCount;
                m.AddVertex(b + o0, n, Vector2.Zero, cBase); m.AddVertex(b + o1, n, Vector2.Zero, cBase);
                m.AddVertex(top + o1, n, Vector2.Zero, cTip); m.AddVertex(top + o0, n, Vector2.Zero, cTip);
                if (Vector3.Dot(Vector3.Cross(m.Positions[s + 3] - m.Positions[s], m.Positions[s + 2] - m.Positions[s]), n) > 0) m.AddQuad(s, s + 3, s + 2, s + 1); else m.AddQuad(s, s + 1, s + 2, s + 3);
                Vector3 tn = Vector3.Normalize(Vector3.Cross(o0 - (tip - top), o1 - (tip - top)));
                tn = Vector3.Normalize(n + d * 0.8f);
                int t0 = m.AddVertex(top + o0, tn, Vector2.Zero, cTip), t1 = m.AddVertex(top + o1, tn, Vector2.Zero, cTip), t2 = m.AddVertex(tip, tn, Vector2.Zero, Col(1, 1, 1));
                if (Vector3.Dot(Vector3.Cross(m.Positions[t2] - m.Positions[t0], m.Positions[t1] - m.Positions[t0]), tn) > 0) m.AddTriangle(t0, t2, t1); else m.AddTriangle(t0, t1, t2);
            }
        }

        Prefab SnowMound(int seed)
        {
            var r = new Rng(seed);
            var noise = new Noise(seed);
            var m = Icosphere(2);
            float R = r.Range(0.8f, 1.6f);
            for (int i = 0; i < m.VertexCount; i++)
            {
                var d = m.Positions[i];
                float n = noise.Fbm(d.X * 2, d.Z * 2 + d.Y, 3) * 0.25f;
                var p = d * (1 + n) * new Vector3(R, R * 0.45f, R * r.Range(0.9f, 1.1f));
                if (p.Y < 0) p.Y *= 0.2f;
                m.Positions[i] = p;
            }
            MeshKit.RecalcNormals(m);
            for (int i = 0; i < m.VertexCount; i++) { m.Colors[i] = F.Mul(Col(1, 1, 1), F.Lerp(0.82f, 1f, F.Smooth(-0.3f, 0.6f, m.Normals[i].Y))); m.UVs[i] = new Vector2(m.Positions[i].X, m.Positions[i].Z) * 0.5f; }
            var prefab = new Prefab { Height = R * 0.5f };
            prefab.Lods = new[] { Lod(m, Mat.Snow) };
            prefab.LodDistances = new[] { 200f };
            prefab.BoundRadius = R * 1.2f;
            return prefab;
        }

        // ================================================================== item pickups (static, CPU meshes)

        /// <summary>
        /// Collectible item mesh (vertex colored; draw with a plain Lit material, roughly 0.25-0.4 m tall, origin at the ground).
        /// </summary>
        public static MeshData ItemMesh(ResourceKind kind)
        {
            var m = new MeshData();
            var r = new Rng(77 + (int)kind);
            switch (kind)
            {
                case ResourceKind.Berries:
                    {
                        Vector3[] pts = { new Vector3(0, 0.07f, 0), new Vector3(0.065f, 0.06f, 0.03f), new Vector3(-0.06f, 0.06f, 0.04f), new Vector3(0.02f, 0.06f, -0.065f), new Vector3(-0.03f, 0.055f, -0.04f), new Vector3(0.01f, 0.125f, 0.01f), new Vector3(0.05f, 0.115f, -0.02f) };
                        foreach (var p in pts)
                        {
                            Vector4 c = r.Chance(0.7f) ? Col(0.78f, 0.06f, 0.1f) : Col(0.5f, 0.06f, 0.3f);
                            int s = m.VertexCount;
                            MeshKit.Ellipsoid(m, p, new Vector3(0.036f), c, 10, 7);
                            // tiny highlight-ish lighter top
                            for (int k = s; k < m.VertexCount; k++) if (m.Normals[k].Y > 0.75f) m.Colors[k] = F.Mul(c, 1.5f);
                        }
                        // two leaves + stem
                        MeshKit.Cylinder(m, new Vector3(0, 0.14f, 0), new Vector3(0.01f, 0.2f, 0), 0.005f, 0.004f, 4, Col(0.35f, 0.25f, 0.12f));
                        Leaf(m, new Vector3(0.01f, 0.18f, 0), new Vector3(0.12f, 0.05f, 0.04f), Col(0.25f, 0.55f, 0.2f));
                        Leaf(m, new Vector3(0.01f, 0.18f, 0), new Vector3(-0.1f, 0.06f, -0.06f), Col(0.22f, 0.5f, 0.18f));
                        break;
                    }
                case ResourceKind.Water:
                    {
                        // droplet over a small puddle
                        MeshKit.Grid(m, 10, 14, (u, v) =>
                        {
                            float a = v * F.TwoPi;
                            float h = 0.22f * u;
                            float rad = 0.075f * F.Sin(F.Pi * F.Pow(1 - u, 0.8f)) * F.Pow(1 - u, 0.15f);
                            return new Vector3(F.Cos(a) * rad, 0.1f + h, F.Sin(a) * rad);
                        }, (u, v, p) => F.Mix(Col(0.25f, 0.55f, 0.95f), Col(0.75f, 0.9f, 1f), u), new Vector2(1, 1));
                        MeshKit.Ellipsoid(m, new Vector3(0, 0.005f, 0), new Vector3(0.2f, 0.008f, 0.16f), Col(0.3f, 0.55f, 0.85f), 14, 3);
                        MeshKit.Ellipsoid(m, new Vector3(-0.025f, 0.2f, 0.05f), new Vector3(0.012f), Col(1.6f, 1.6f, 1.6f), 5, 3);
                        break;
                    }
                case ResourceKind.Seeds:
                    {
                        for (int i = 0; i < 26; i++)
                        {
                            float a = r.Range(0f, F.TwoPi), d = F.Sqrt(r.NextFloat()) * 0.12f;
                            float y = 0.015f + (0.12f - d) * 0.45f * r.Range(0.6f, 1f);
                            var c = r.Chance(0.5f) ? Col(0.85f, 0.72f, 0.45f) : Col(0.55f, 0.42f, 0.28f);
                            var sm = new MeshData();
                            MeshKit.Ellipsoid(sm, Vector3.Zero, new Vector3(0.011f, 0.009f, 0.02f), c, 6, 4);
                            m.Append(sm, Matrix4x4.CreateRotationY(r.Range(0f, F.TwoPi)) * Matrix4x4.CreateRotationX(r.Range(-0.5f, 0.5f)) * Matrix4x4.CreateTranslation(F.Cos(a) * d, y, F.Sin(a) * d));
                        }
                        break;
                    }
                case ResourceKind.Acorns:
                    {
                        Vector3[] pos = { new Vector3(0, 0, 0), new Vector3(0.07f, 0, 0.04f), new Vector3(-0.05f, 0, 0.06f) };
                        for (int i = 0; i < pos.Length; i++)
                        {
                            var am = new MeshData();
                            MeshKit.Ellipsoid(am, new Vector3(0, 0.045f, 0), new Vector3(0.03f, 0.042f, 0.03f), Col(0.62f, 0.42f, 0.18f), 10, 7);
                            int s = am.VertexCount;
                            MeshKit.Ellipsoid(am, new Vector3(0, 0.072f, 0), new Vector3(0.034f, 0.022f, 0.034f), Col(0.42f, 0.32f, 0.2f), 10, 5);
                            for (int k = s; k < am.VertexCount; k++) if (F.Hash(k) > 0.5f) am.Colors[k] = Col(0.34f, 0.26f, 0.16f);
                            MeshKit.Cylinder(am, new Vector3(0, 0.09f, 0), new Vector3(0.005f, 0.11f, 0), 0.005f, 0.003f, 4, Col(0.35f, 0.25f, 0.15f));
                            m.Append(am, Matrix4x4.CreateRotationZ(i == 0 ? 0 : 1.4f) * Matrix4x4.CreateRotationY(i * 2.1f) * Matrix4x4.CreateTranslation(pos[i] + new Vector3(0, i == 0 ? 0 : 0.03f, 0)));
                        }
                        Leaf(m, new Vector3(0, 0.01f, 0), new Vector3(-0.12f, 0.0f, -0.06f), Col(0.55f, 0.45f, 0.18f));
                        break;
                    }
                case ResourceKind.IceCrystals:
                    {
                        for (int i = 0; i < 5; i++)
                        {
                            Vector3 d = MathX.SafeNormalize(new Vector3(r.Range(-0.5f, 0.5f), 1f, r.Range(-0.5f, 0.5f)), Vector3.UnitY);
                            float h = i == 0 ? 0.28f : r.Range(0.12f, 0.22f);
                            AddPrism(m, new Vector3(r.Range(-0.04f, 0.04f), 0, r.Range(-0.04f, 0.04f)), d, h, h * 0.18f, Col(0.6f, 0.85f, 1f), Col(0.9f, 0.98f, 1f));
                        }
                        break;
                    }
                default: // Feathers
                    {
                        Vector3 b = new Vector3(0, 0.02f, -0.12f), dir = Vector3.Normalize(new Vector3(0.1f, 0.35f, 1f));
                        Vector3 side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, dir)), nrm = Vector3.Cross(dir, side);
                        float L = 0.3f, W = 0.07f;
                        int n = 8;
                        for (int sideI = 0; sideI < 2; sideI++)
                        {
                            int s = m.VertexCount;
                            for (int i = 0; i <= n; i++)
                            {
                                float t = (float)i / n;
                                float w = W * 0.5f * F.Smooth(0.05f, 0.25f, t) * F.Sqrt(1 - F.Pow(F.Max(0, (t - 0.7f) / 0.3f), 2)) * (sideI == 0 ? 0.8f : 1.1f);
                                Vector3 c = b + dir * L * t + nrm * (0.02f * F.Sin(t * F.Pi));
                                Vector4 col = F.Mix(Col(0.92f, 0.92f, 0.95f), Col(0.4f, 0.55f, 0.85f), F.Smooth(0.55f, 0.95f, t));
                                m.AddVertex(c, nrm, new Vector2(t, 0.5f), F.Mul(col, 1.05f));
                                m.AddVertex(c + side * w * (sideI == 0 ? -1 : 1) - nrm * 0.008f, nrm, new Vector2(t, sideI), col);
                            }
                            for (int i = 0; i < n; i++)
                            {
                                int q = s + i * 2;
                                m.AddTriangle(q, q + 1, q + 3); m.AddTriangle(q, q + 3, q + 2);
                                m.AddTriangle(q, q + 3, q + 1); m.AddTriangle(q, q + 2, q + 3);
                            }
                        }
                        MeshKit.Cylinder(m, b - dir * 0.04f, b + dir * L * 0.98f, 0.0035f, 0.001f, 4, Col(0.95f, 0.95f, 0.9f));
                        break;
                    }
            }
            // the scene draws items 1.8x: half size keeps them near life size, muted colours keep them from looking like plastic (the ring marks them)
            float size = kind == ResourceKind.Water ? 0.8f : kind == ResourceKind.IceCrystals ? 0.7f : 0.5f;
            for (int i = 0; i < m.VertexCount; i++)
            {
                m.Positions[i] *= size;
                if (kind == ResourceKind.Water || kind == ResourceKind.IceCrystals) continue;
                var c = m.Colors[i]; float g = (c.X + c.Y + c.Z) / 3f, f = kind == ResourceKind.Berries ? 0.62f : 0.78f;
                m.Colors[i] = new Vector4((g + (c.X - g) * 0.85f) * f, (g + (c.Y - g) * 0.85f) * f, (g + (c.Z - g) * 0.85f) * f, c.W);
            }
            return m;
        }

        static void Leaf(MeshData m, Vector3 b, Vector3 d, Vector4 c)
        {
            Vector3 dir = d; float L = d.Length();
            Vector3 side = MathX.SafeNormalize(Vector3.Cross(Vector3.UnitY, dir), Vector3.UnitX) * L * 0.28f;
            Vector3 n = MathX.SafeNormalize(Vector3.Cross(dir, side), Vector3.UnitY);
            if (n.Y < 0) n = -n;
            int a = m.AddVertex(b, n, Vector2.Zero, c), p1 = m.AddVertex(b + dir * 0.5f + side + n * 0.01f, n, Vector2.Zero, c), tip = m.AddVertex(b + dir, n, Vector2.Zero, c), p2 = m.AddVertex(b + dir * 0.5f - side + n * 0.01f, n, Vector2.Zero, c);
            m.AddTriangle(a, p1, tip); m.AddTriangle(a, tip, p2); m.AddTriangle(a, tip, p1); m.AddTriangle(a, p2, tip);
        }
    }
}
