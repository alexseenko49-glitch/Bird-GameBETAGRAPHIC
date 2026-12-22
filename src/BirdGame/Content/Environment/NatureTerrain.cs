using System;
using BirdEngine.Core;
using BirdEngine.Graphics;

namespace BirdGame.Content.Environment
{
    /// <summary>Terrain materials from the scanned ground / rock sets (assets/nature/ground, assets/nature/rock).</summary>
    public static class NatureTerrain
    {
        public static bool Available(Engine e) { return e.Assets.Exists("nature/ground/forest_floor_albedo.jpg"); }

        /// <summary>4 to 6 layers: names of ground sets, or "rock:name" for a rock set. Weights: vertex colour = layers 0-3, vertex UV = layers 4-5
        /// (ProceduralWorld.ExtraLayers + SplatExtra). snowLayer = index of the snow layer or -1.</summary>
        public static Material Create(Engine e, int snowLayer, params string[] sets)
        {
            int n = sets.Length;
            var m = new Material { Kind = MaterialKind.Terrain, Roughness = 0.9f, SnowLayer = snowLayer };
            m.Layers = new Texture2D[n]; m.LayerNormals = new Texture2D[n]; m.LayerOrms = new Texture2D[n]; m.LayerUVScale = new float[n]; m.LayerRelief = new float[n];
            for (int i = 0; i < n; i++)
            {
                bool rock = sets[i].StartsWith("rock:", StringComparison.Ordinal);
                string p = rock ? "nature/rock/" + sets[i].Substring(5) : "nature/ground/" + sets[i];
                m.Layers[i] = e.Assets.Texture(p + "_albedo.jpg");
                m.LayerNormals[i] = e.Assets.OptionalTexture(p + "_normal.jpg");
                m.LayerOrms[i] = e.Assets.OptionalTexture(p + "_orm.jpg");
                m.LayerUVScale[i] = rock ? 0.22f : 0.45f;
                m.LayerRelief[i] = rock ? 0.10f : i == snowLayer ? 0.03f : 0.045f;
            }
            return m;
        }
    }
}
