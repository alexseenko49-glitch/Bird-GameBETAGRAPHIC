using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using BirdEngine.Core;
using BirdEngine.Graphics;

namespace BirdGame.Content.Environment
{
    /// <summary>Terrain materials from the scanned ground / rock sets (assets/nature/ground, assets/nature/rock).</summary>
    public static class NatureTerrain
    {
        public static bool Available(Engine e) { return e.Assets.Exists("nature/ground/forest_floor_albedo.jpg"); }

        /// <summary>4 to 6 layers: names of ground sets, "rock:name" for a rock set, "kit:name" for the ground baked from the kit plants (meadow, undergrowth). Weights: vertex colour = layers 0-3, vertex UV = layers 4-5
        /// (ProceduralWorld.ExtraLayers + SplatExtra). snowLayer = index of the snow layer or -1.</summary>
        public static Material Create(Engine e, int snowLayer, params string[] sets)
        {
            int n = sets.Length;
            var m = new Material { Kind = MaterialKind.Terrain, Roughness = 0.9f, SnowLayer = snowLayer };
            m.Layers = new Texture2D[n]; m.LayerNormals = new Texture2D[n]; m.LayerOrms = new Texture2D[n]; m.LayerUVScale = new float[n]; m.LayerRelief = new float[n]; m.LayerKind = new float[n]; m.LayerGrade = new System.Numerics.Vector4[n];
            string[] kinds = { "_albedo.jpg", "_normal.jpg", "_orm.jpg" };
            var paths = new List<string>();
            for (int i = 0; i < n; i++) foreach (var k in kinds) paths.Add(Base(sets[i]) + k);
            var t = Load(e, paths);
            for (int i = 0; i < n; i++)
            {
                bool rock = Base(sets[i]).StartsWith("nature/rock/", StringComparison.Ordinal);
                m.Layers[i] = t[i * 3] ?? e.Assets.MissingTexture; m.LayerNormals[i] = t[i * 3 + 1]; m.LayerOrms[i] = t[i * 3 + 2];
                m.LayerUVScale[i] = rock ? 0.22f : 0.45f;
                m.LayerKind[i] = i == snowLayer ? 4f : KindOf(Base(sets[i])); System.Numerics.Vector4 g; Grade.TryGetValue(sets[i], out g); m.LayerGrade[i] = g;
                m.LayerRelief[i] = rock ? 0.10f : i == snowLayer ? 0.03f : 0.045f;
            }
            return m;
        }

        /// <summary>Super / Extreme: mean colours (linear albedo) and contrast as in photographs of such ground; the scans were lit and graded differently.</summary>
        static readonly Dictionary<string, System.Numerics.Vector4> Grade = new Dictionary<string, System.Numerics.Vector4>
        {
            { "coral_sand", new System.Numerics.Vector4(.62f, .545f, .445f, .32f) }, { "sand_beach", new System.Numerics.Vector4(.47f, .395f, .305f, .7f) }, { "wet_sand", new System.Numerics.Vector4(.21f, .175f, .13f, 1f) },
            { "red_sand", new System.Numerics.Vector4(.44f, .262f, .142f, 1.6f) }, { "savanna_soil", new System.Numerics.Vector4(.32f, .195f, .12f, 1f) }, { "cracked_earth", new System.Numerics.Vector4(.33f, .245f, .165f, 1.1f) },
            { "rock:red_sandstone", new System.Numerics.Vector4(.45f, .225f, .108f, .9f) }, { "kit:golden_grass", new System.Numerics.Vector4(.205f, .155f, .072f, 1.1f) }, { "volcanic_ash", new System.Numerics.Vector4(.052f, .049f, .046f, 3f) },
            { "kit:jungle", new System.Numerics.Vector4(.030f, .040f, .016f, 1.1f) }, { "kit:undergrowth", new System.Numerics.Vector4(.041f, .049f, .020f, 1.1f) },
            { "kit:meadow", new System.Numerics.Vector4(.066f, .074f, .024f, 1.1f) }, { "kit:snow", new System.Numerics.Vector4(.87f, .88f, .90f, .8f) }, { "kit:snow_wind", new System.Numerics.Vector4(.82f, .835f, .86f, 1f) },
        };

        static float KindOf(string path)
        {
            string n = path.Substring(path.LastIndexOf('/') + 1);
            if (path.StartsWith("nature/rock/", StringComparison.Ordinal)) return n == "red_sandstone" || n == "limestone" ? 2f : 1f;
            if (n.StartsWith("canopy", StringComparison.Ordinal)) return 6f;
            if (n.StartsWith("snow", StringComparison.Ordinal) || n.EndsWith("snow", StringComparison.Ordinal)) return 4f;
            switch (n)
            {
                case "coral_sand": case "sand_beach": case "red_sand": return 3f;
                case "wet_sand": return 8f;
                case "meadow": case "undergrowth": case "jungle": case "golden_grass": case "lavender": case "moss_floor": case "short_grass": case "mossy_ground": return 5f;
                case "litter": case "forest_floor": case "autumn_leaves": return 7f;
                default: return 0f;
            }
        }

        static string Base(string set) { return set.StartsWith("kit:", StringComparison.Ordinal) ? "nature/models/ground/" + set.Substring(4) : set.StartsWith("rock:", StringComparison.Ordinal) ? "nature/rock/" + set.Substring(5) : "nature/ground/" + set; }

        // decoded in parallel; kept like the textures of the AssetManager (several maps share the sets)
        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        static Texture2D[] Load(Engine e, List<string> paths)
        {
            int q = e.Assets.TextureQuality, max = q <= 0 ? 512 : q == 1 || IntPtr.Size == 4 ? 1024 : 2048, batch = IntPtr.Size == 4 ? 3 : 9;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var res = new Texture2D[paths.Count];
            for (int b = 0; b < paths.Count; b += batch)
            {
                int n = Math.Min(batch, paths.Count - b), b0 = b;
                var data = new byte[n][]; var w = new int[n]; var h = new int[n];
                Parallel.For(0, n, i =>
                {
                    string f = e.Assets.FullPath(paths[b0 + i]), lo = e.Assets.FullPath("nature/models/ground/lo/" + Path.GetFileName(paths[b0 + i]));
                    if (max <= 1024 && File.Exists(lo)) f = lo;
                    lock (Cache) if (Cache.ContainsKey(paths[b0 + i] + max)) return;
                    try
                    {
                        if (!File.Exists(f)) return;
                        int iw, ih; var d = ImageIO.LoadRgba(f, out iw, out ih);
                        while (iw > max || ih > max) d = Half(d, ref iw, ref ih);
                        data[i] = d; w[i] = iw; h[i] = ih;
                    }
                    catch (Exception ex) { BirdGame.Common.Log.Error("Bad texture " + paths[b0 + i], ex); }
                });
                for (int i = 0; i < n; i++)
                {
                    string key = paths[b + i] + max;
                    Texture2D t;
                    if (!Cache.TryGetValue(key, out t)) Cache[key] = t = data[i] == null ? null : new Texture2D(e.GL, w[i], h[i], data[i]);
                    res[b + i] = t;
                }
            }
            BirdGame.Common.Log.Info("Nature ground textures: " + sw.ElapsedMilliseconds + " ms");
            return res;
        }

        static byte[] Half(byte[] s, ref int w, ref int h)
        {
            int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
            var d = new byte[nw * nh * 4];
            for (int y = 0; y < nh; y++)
                for (int x = 0; x < nw; x++)
                {
                    int a = (y * 2 * w + x * 2) * 4, b = a + (w > 1 ? 4 : 0), c = a + (h > 1 ? w * 4 : 0), g = c + (w > 1 ? 4 : 0), o = (y * nw + x) * 4;
                    for (int k = 0; k < 4; k++) d[o + k] = (byte)((s[a + k] + s[b + k] + s[c + k] + s[g + k] + 2) >> 2);
                }
            w = nw; h = nh;
            return d;
        }
    }
}
