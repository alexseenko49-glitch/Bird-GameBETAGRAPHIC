using System.Numerics;

namespace BirdEngine.Graphics
{
    public enum MaterialKind
    {
        /// <summary>Standard lit surface (birds, rocks, bark).</summary>
        Lit,
        /// <summary>Lit, alpha-tested, double-sided, wind-animated (leaves, grass, bushes).</summary>
        Foliage,
        /// <summary>Terrain: vertex color RGBA = blend weights of Layers[0..3] (grass, snow, rock, dirt).</summary>
        Terrain,
        /// <summary>Animated water / ice surface, drawn after opaque objects.</summary>
        Water,
        /// <summary>No lighting (effects, markers).</summary>
        Unlit,
    }

    /// <summary>Surface description consumed by SceneRenderer. Albedo textures are sRGB-authored PNGs.</summary>
    public sealed class Material
    {
        public MaterialKind Kind = MaterialKind.Lit;
        public Texture2D Albedo;
        public Texture2D Normal;
        /// <summary>Optional roughness map (R channel).</summary>
        public Texture2D RoughnessMap;
        /// <summary>Multiplied with albedo texture and vertex color.</summary>
        public Vector4 Tint = Vector4.One;
        public float Roughness = 0.8f;
        public float Metallic = 0f;
        /// <summary>Alpha-test threshold (0 = disabled).</summary>
        public float AlphaCutoff = 0f;
        /// <summary>Wind sway amplitude multiplier (foliage). Vertex sway is scaled by height above the object origin.</summary>
        public float Wind = 0f;
        public float UVScale = 1f;
        public bool DoubleSided = false;
        public bool CastShadows = true;
        public Vector3 Emissive = Vector3.Zero;
        /// <summary>Terrain layers: [0] grass, [1] snow, [2] rock, [3] dirt/sand. Normal maps optional.</summary>
        public Texture2D[] Layers = new Texture2D[4];
        public Texture2D[] LayerNormals = new Texture2D[4];
        public float[] LayerUVScale = { 0.08f, 0.06f, 0.05f, 0.08f };
        /// <summary>Water: 0 = liquid, 1 = frozen ice.</summary>
        public float Frozen = 0f;
        /// <summary>Extra per-draw transparency (0..1) — e.g. Raven's Shadow Flight.</summary>
        public float Opacity = 1f;

        public Material Clone() { return (Material)MemberwiseClone(); }
    }

    /// <summary>Global light/atmosphere state for a frame.</summary>
    public sealed class Lighting
    {
        /// <summary>Direction pointing TOWARDS the sun (normalized).</summary>
        public Vector3 SunDirection = Vector3.Normalize(new Vector3(0.4f, 0.75f, 0.3f));
        public Vector3 SunColor = new Vector3(1.0f, 0.95f, 0.85f);
        public float SunIntensity = 3.0f;
        public Vector3 SkyZenith = new Vector3(0.25f, 0.45f, 0.8f);
        public Vector3 SkyHorizon = new Vector3(0.7f, 0.8f, 0.9f);
        public Vector3 AmbientSky = new Vector3(0.45f, 0.55f, 0.7f);
        public Vector3 AmbientGround = new Vector3(0.25f, 0.22f, 0.18f);
        public Vector3 FogColor = new Vector3(0.68f, 0.76f, 0.84f);
        public float FogDensity = 0.0025f;
        /// <summary>0..1 (0 = midnight, 0.25 = sunrise, 0.5 = noon, 0.75 = sunset).</summary>
        public float TimeOfDay = 0.42f;
        public float Exposure = 1.0f;
    }
}
