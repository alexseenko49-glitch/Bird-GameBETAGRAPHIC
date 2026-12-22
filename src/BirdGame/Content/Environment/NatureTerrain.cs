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
            m.Layers = new Texture2D[n]; m.LayerNormals = new Texture2D[n]; m.LayerOrms = new Texture2D[n]; m.LayerUVScale = new float[n]; m.LayerRelief = new float[n];
            string[] kinds = { "_albedo.jpg", "_normal.jpg", "_orm.jpg" };
            var paths = new List<string>();
            for (int i = 0; i < n; i++) foreach (var k in kinds) paths.Add(Base(sets[i]) + k);
            var t = Load(e, paths);
            for (int i = 0; i < n; i++)
            {
                bool rock = Base(sets[i]).StartsWith("nature/rock/", StringComparison.Ordinal);
                m.Layers[i] = t[i * 3] ?? e.Assets.MissingTexture; m.LayerNormals[i] = t[i * 3 + 1]; m.LayerOrms[i] = t[i * 3 + 2];
                m.LayerUVScale[i] = rock ? 0.22f : 0.45f;
                m.LayerRelief[i] = rock ? 0.10f : i == snowLayer ? 0.03f : 0.045f;
            }
            return m;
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
