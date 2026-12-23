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
        /// <summary>
        /// Birds. Vertex colour RGB = base colour, ALPHA = surface id: 1.00 under-plumage (UV in feather units, u along the feather flow),
        /// 0.90 feather card (u 0 base..1 tip, v 0..1 across, 0.5 = shaft; adding a whole number to v gives the card its own barb pattern),
        /// 0.95 / 0.85 = the same card / solid plumage but iridescent (strength = saturation of the vertex colour),
        /// 0.75 bill/claw (u 0 base..1 tip), 0.60 bare skin, 0.50 eye (u 0 centre, 0.5 pupil edge, 1 iris edge, v = angle / 2pi),
        /// 0.40 or less = plain lit surface (accessories; also any surface with constant UVs). All vertices of a triangle must share one id.
        /// Always double-sided, cards are cut out procedurally (AlphaCutoff is ignored). Leave Albedo and Normal null:
        /// Albedo is only for skin pattern textures (see PatternScale). Rim, NormalStrength and VertexAO are not used.
        /// </summary>
        Bird,
        /// <summary>Glowing lava (opaque). UV in metres with v = flow direction, <see cref="Material.FlowSpeed"/> m/s, Emissive = glow strength
        /// (Vector3.One = natural; keep it above zero). Lights its surroundings on Super / Extreme.</summary>
        Lava,
        /// <summary>Hot air above lava, vents, desert ground: bends the picture behind it (needs post-processing, invisible on Low). Vertical quads
        /// or domes; vertex alpha = strength and must fade to 0 at the edges.</summary>
        HeatHaze,
        /// <summary>Smoke, ash, steam: soft puffs lit by sun and sky (transparent, no shadow). Mesh from <see cref="SmokeColumn.Build"/>; Tint = colour
        /// (sRGB: ash 0.3, steam 0.9), Opacity = density of one puff, Emissive = glow from below, plus the Smoke* fields.</summary>
        Smoke,
    }

    /// <summary>Surface description consumed by SceneRenderer. Albedo textures are sRGB-authored PNGs.</summary>
    public sealed class Material
    {
        public MaterialKind Kind = MaterialKind.Lit;
        public Texture2D Albedo;
        public Texture2D Normal;
        /// <summary>Lit / Foliage: R = ambient occlusion, G = roughness, B = height (assets/nature/*_orm). Replaces <see cref="Roughness"/>.</summary>
        public Texture2D Orm;
        /// <summary>Foliage: light transmitted by the leaf (assets/nature/foliage/*_trans, sRGB). Without it the albedo is used. Scaled by <see cref="Translucency"/>.</summary>
        public Texture2D Transmission;
        /// <summary>Lit with an Orm height: relief depth in UV units (0.02-0.05 for bark and rock), Super / Extreme near the camera only. 0 = off.</summary>
        public float Parallax = 0f;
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
        /// <summary>Drawn in the sun shadow pass only (needs CastShadows): an invisible, cheap stand-in that casts the shadow of a detailed
        /// object whose own material has CastShadows = false. Not visible to the camera, SSAO, refraction copy or soft particles.</summary>
        public bool ShadowOnly = false;
        public Vector3 Emissive = Vector3.Zero;
        /// <summary>
        /// Terrain layers, 4 to 6 (assign longer arrays). Weights: vertex colour RGBA = layers 0..3; with 5 or 6 layers the vertex UV = layers 4, 5
        /// (terrain does not use UVs otherwise). Normals and Orms optional; Orm.B (height) decides who is on top where layers meet.
        /// Set everything before the first draw: the layers are packed into texture arrays then.
        /// </summary>
        public Texture2D[] Layers = new Texture2D[4];
        public Texture2D[] LayerNormals = new Texture2D[4];
        public Texture2D[] LayerOrms = new Texture2D[4];
        /// <summary>Texture repeats per metre, one per layer (a scan of 2 x 2 m: 0.5).</summary>
        public float[] LayerUVScale = { 0.08f, 0.06f, 0.05f, 0.08f };
        /// <summary>Relief height in metres per layer (Super / Extreme near the camera; pebbles 0.03, litter 0.05, rock 0.10). Null = 0.04 with an Orm, else 0.</summary>
        public float[] LayerRelief;
        /// <summary>Terrain: what a layer is (0 soil, 1 massive rock, 2 bedded rock, 3 dry sand, 4 snow, 5 plants, 6 forest canopy seen from above, 7 litter, 8 wet sand). Steers
        /// ripples, strata, outcrops and borders on Super / Extreme; null = all soil.</summary>
        public float[] LayerKind;
        /// <summary>Terrain: natural mean colour per layer (linear rgb) and contrast factor for Super / Extreme; w = 0 keeps the scan as it is.</summary>
        public System.Numerics.Vector4[] LayerGrade;
        /// <summary>Which layer is snow (glitters, compressed in full sun); -1 = none.</summary>
        public int SnowLayer = 1;
        internal TerrainTextures Packed;
        /// <summary>Water: wave height in metres; above 0 the surface is a sea (Gerstner waves, breakers, foam caps). Vertex colour: R = depth, 0 at the
        /// beach .. 1 from about 6 m depth on; G, B = direction to the nearest beach * 0.5 + 0.5 (x, z; only read where R is below 1). Mesh cells of
        /// 2-3 m near the player, coarser far away. Lakes: 0, vertex colours white.</summary>
        public float Waves = 0f;
        /// <summary>Water: colour scattered by deep water (linear). Default = green-blue lake; tropical lagoon (0.02, 0.16, 0.17); cold ocean (0.006, 0.035, 0.05).</summary>
        public Vector3 WaterScatter = new Vector3(0.012f, 0.05f, 0.06f);
        /// <summary>Water: absorption relative to lake water (1). Clear tropical water 0.25, muddy pond 3.</summary>
        public float WaterAbsorb = 1f;
        /// <summary>Smoke: metres it rises, metres the wind carries it, seconds a puff lives.</summary>
        public float SmokeHeight = 60f, SmokeDrift = 25f, SmokePeriod = 30f;
        /// <summary>Smoke: puff radius at the vent and at the end of its life (m).</summary>
        public Vector2 SmokeRadius = new Vector2(3f, 14f);
        /// <summary>Smoke: metres above the vent over which the Emissive glow fades.</summary>
        public float SmokeGlowHeight = 20f;
        /// <summary>Lava: metres per second along UV v.</summary>
        public float FlowSpeed = 0.15f;
        /// <summary>Lit: the textures run along +v by this many repeats per second (falling water); 0 = still.</summary>
        public float UVFlow;
        /// <summary>Water: 0 = liquid, 1 = frozen ice.</summary>
        public float Frozen = 0f;
        /// <summary>Extra per-draw transparency (0..1) — e.g. Raven's Shadow Flight.</summary>
        public float Opacity = 1f;

        // ---- Additions (Graphics agent) — all optional, defaults keep the old look ----
        /// <summary>Normal map strength (1 = as authored).</summary>
        public float NormalStrength = 1f;
        /// <summary>Ambient occlusion multiplier (0..1) applied to ambient light.</summary>
        public float AO = 1f;
        /// <summary>If true, vertex color ALPHA is used as ambient occlusion instead of transparency (baked AO in procedural meshes).</summary>
        public bool VertexAO = false;
        /// <summary>Rim light strength (0 = off). ~0.6 for birds/players so they read well against the background.</summary>
        public float Rim = 0f;
        /// <summary>Glitter strength (snow, ice crystals). Terrain snow layer sparkles automatically.</summary>
        public float Sparkle = 0f;
        /// <summary>Light transmitted through foliage (Kind = Foliage only). 0 disables.</summary>
        public float Translucency = 0.6f;

        /// <summary>Kind = Bird with an Albedo (skin pattern): tiles per metre, projected in part space so the pattern runs across feather cards.
        /// 0 = sample with UV * UVScale.</summary>
        public float PatternScale = 0f;

        internal int RenderId;
        static int _nextRenderId;
        internal int GetRenderId() { if (RenderId == 0) RenderId = System.Threading.Interlocked.Increment(ref _nextRenderId); return RenderId; }

        /// <summary>Shallow copy (textures shared). The copy gets its own render id.</summary>
        public Material Clone() { var m = (Material)MemberwiseClone(); m.RenderId = 0; m.Layers = (Texture2D[])Layers.Clone(); m.LayerNormals = (Texture2D[])LayerNormals.Clone(); m.LayerUVScale = (float[])LayerUVScale.Clone(); m.LayerOrms = (Texture2D[])LayerOrms.Clone(); m.Packed = null; return m; }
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
        /// <summary>Photographic exposure correction on top of the automatic exposure (factor; 1 = none).</summary>
        public float ExposureBias = 1.0f;
        /// <summary>Colour of the air of a map, multiplied into sky and distance haze (ash (1, 0.85, 0.7), desert dust (1.05, 0.95, 0.82)); white = clean air.</summary>
        public Vector3 HazeTint = Vector3.One;
        /// <summary>One bounce of sunlight from the ground around the camera into the ambient light (0 = off). The colour follows the terrain (grass, snow, rock, dirt).</summary>
        public float BounceStrength = 0.9f;

        // ---- Additions (Graphics agent) — optional atmosphere / post parameters ----
        /// <summary>Exponential height fog: density at FogBaseHeight (0 disables).</summary>
        public float FogHeightDensity = 0.0012f;
        /// <summary>Height fog falloff per metre (larger = thinner layer).</summary>
        public float FogHeightFalloff = 0.035f;
        /// <summary>World height where the height fog is densest (e.g. valley floor).</summary>
        public float FogBaseHeight = 0f;
        /// <summary>Cloud coverage 0..1 (sky texture textures/sky/clouds.png, procedural fallback).</summary>
        public float CloudCoverage = 0.45f;
        public float CloudOpacity = 1f;
        /// <summary>Cloud drift in texture units per second.</summary>
        public Vector2 CloudSpeed = new Vector2(0.0025f, 0.0012f);
        /// <summary>Horizontal wind direction (x, z) for foliage, clouds and ambient particles.</summary>
        public Vector2 WindDirection = Vector2.Normalize(new Vector2(1f, 0.35f));
        /// <summary>Global wind strength multiplier (0 = calm, 1 = breeze, 2 = strong).</summary>
        public float WindStrength = 1f;
        /// <summary>Color grading (applied after tonemapping when post-processing is on): per-channel gain.</summary>
        public Vector3 GradeGain = Vector3.One;
        /// <summary>Color grading: tint added to dark tones.</summary>
        public Vector3 GradeLift = Vector3.Zero;
        public float Saturation = 1.05f;
        public float Contrast = 1.04f;
        public float BloomStrength = 0.05f;
        /// <summary>No longer used (bloom is the few per cent of light a lens spreads, without a threshold).</summary>
        public float BloomThreshold = 1.4f;
        /// <summary>No longer used.</summary>
        public float Vignette = 0f;
        /// <summary>No longer used.</summary>
        public float AOStrength = 0.8f;
        /// <summary>Super / Extreme: density of the sun-lit air near the camera (light shafts between trees); 1 = morning haze, 0 = off.</summary>
        public float LightShafts = 0.45f;
        /// <summary>No longer used.</summary>
        public Vector3 MapGrade = new Vector3(1.03f, 1.0f, 0.97f);
        /// <summary>No longer used.</summary>
        public float ChromaticAberration = 0.0016f;
        /// <summary>No longer used.</summary>
        public float FilmGrain = 0.018f;

        /// <summary>
        /// Physically-inspired preset for a time of day: sets sun direction/color/intensity, sky, ambient and fog colors.
        /// t: 0 = midnight, 0.25 = sunrise, 0.5 = noon, 0.75 = sunset. azimuthDegrees rotates the sun path around +Y.
        /// Scenes may tweak the fields afterwards (e.g. region fog).
        /// </summary>
        public void SetTimeOfDay(float t, float azimuthDegrees = 30f)
        {
            t = t - (float)System.Math.Floor(t);
            TimeOfDay = t;
            double ang = (t - 0.25) * System.Math.PI * 2.0;  // 0 at sunrise, pi/2 at noon
            float elev = (float)System.Math.Sin(ang) * 0.92f;  // max ~67 degrees
            float horiz = (float)System.Math.Cos(ang);
            double az = azimuthDegrees * System.Math.PI / 180.0;
            var dir = new Vector3(horiz * (float)System.Math.Cos(az), elev, horiz * (float)System.Math.Sin(az) + 0.25f);
            SunDirection = Vector3.Normalize(dir);
            float e = SunDirection.Y;
            // transmittance through the atmosphere: low sun -> red/orange
            float air = 1f / (System.Math.Max(e, 0f) + 0.15f);
            var extinction = new Vector3(0.06f, 0.13f, 0.30f);
            var trans = new Vector3((float)System.Math.Exp(-extinction.X * air), (float)System.Math.Exp(-extinction.Y * air), (float)System.Math.Exp(-extinction.Z * air));
            float day = Smooth(-0.08f, 0.12f, e);
            float twilight = Smooth(-0.25f, 0.02f, e) * (1f - Smooth(0.05f, 0.35f, e));
            SunColor = Vector3.Normalize(trans + new Vector3(0.02f)) * 1.6f;
            SunIntensity = 3.2f * day + 0.0f;
            var zenithDay = new Vector3(0.24f, 0.45f, 0.82f);
            var horizonDay = new Vector3(0.66f, 0.78f, 0.9f);
            var zenithNight = new Vector3(0.015f, 0.025f, 0.06f);
            var horizonNight = new Vector3(0.04f, 0.06f, 0.1f);
            var horizonDusk = new Vector3(0.95f, 0.6f, 0.38f);
            var zenithDusk = new Vector3(0.28f, 0.33f, 0.55f);
            SkyZenith = Vector3.Lerp(Vector3.Lerp(zenithNight, zenithDay, day), zenithDusk, twilight * 0.55f);
            SkyHorizon = Vector3.Lerp(Vector3.Lerp(horizonNight, horizonDay, day), horizonDusk, twilight * 0.7f);
            AmbientSky = Vector3.Lerp(new Vector3(0.05f, 0.07f, 0.13f), new Vector3(0.42f, 0.52f, 0.68f), day) + new Vector3(0.12f, 0.06f, 0.02f) * twilight;
            AmbientGround = Vector3.Lerp(new Vector3(0.03f, 0.03f, 0.035f), new Vector3(0.24f, 0.21f, 0.16f), day);
            FogColor = Vector3.Lerp(Vector3.Lerp(new Vector3(0.05f, 0.07f, 0.11f), new Vector3(0.68f, 0.76f, 0.84f), day), new Vector3(0.85f, 0.66f, 0.52f), twilight * 0.6f);
            Exposure = 1f + (1f - day) * 0.6f;
            if (System.Math.Sin(ang) < -0.05)
            {
                // the moon stands opposite the sun (same rule as the world clock of the game)
                SunDirection = Vector3.Normalize(new Vector3(-dir.X, System.Math.Max(-dir.Y, 0.25f), -dir.Z + 0.2f));
                SunColor = new Vector3(0.55f, 0.65f, 1f);
                SunIntensity = 0.35f;
            }
        }

        static float Smooth(float e0, float e1, float x) { float k = (x - e0) / (e1 - e0); k = k < 0 ? 0 : k > 1 ? 1 : k; return k * k * (3 - 2 * k); }
    }
}
