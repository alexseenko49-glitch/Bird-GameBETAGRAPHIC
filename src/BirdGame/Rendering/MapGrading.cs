using System.Numerics;
using BirdEngine.Graphics;

namespace BirdGame.Rendering
{
    /// <summary>
    /// Per-map colour balance for the Extreme preset (applied by the composite pass only at EffectsQuality 4;
    /// lower presets ignore it). Call when a world is created: MapGrading.Apply(engine.Renderer, mapId) (persists across scenes),
    /// MapGrading.Clear(engine.Renderer) in menus.
    /// </summary>
    public static class MapGrading
    {
        public static Vector3 For(string mapId)
        {
            switch (mapId)
            {
                case "snowy_fall": return new Vector3(0.95f, 1.0f, 1.07f);      // cold, blue-white
                case "endless_forest": return new Vector3(1.02f, 1.03f, 0.93f); // green-gold canopy
                default: return new Vector3(1.04f, 1.0f, 0.95f);                // forest_valley: warm
            }
        }

        public static void Apply(Lighting lighting, string mapId)
        {
            if (lighting != null) lighting.MapGrade = For(mapId);
        }

        public static void Apply(SceneRenderer renderer, string mapId)
        {
            if (renderer != null) renderer.MapGradeOverride = For(mapId);
        }

        public static void Clear(SceneRenderer renderer)
        {
            if (renderer != null) renderer.MapGradeOverride = null;
        }
    }
}
