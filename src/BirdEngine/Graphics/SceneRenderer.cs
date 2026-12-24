using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using BirdEngine.Assets;
using BirdEngine.Core;
using BirdGame.Common;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    /// <summary>
    /// 3D world renderer (forward, OpenGL 3.3 core). Usage per frame:
    ///   renderer.Begin(camera, lighting, time);      // time must increase monotonically (drives wind, water, particles)
    ///   renderer.Draw(mesh, material, world);  /  renderer.DrawInstanced(mesh, material, transforms, count);
    ///   renderer.End();
    /// End() executes: cascaded sun shadows -> opaque (sorted by shader, distance, material) -> sky -> scene copy
    /// (water refraction) -> water/transparent (back to front) -> particles -> post-processing (HDR, bloom, ACES,
    /// grading, FXAA/MSAA) -> back buffer. With post-processing off (Low preset / unsupported) everything is rendered
    /// straight into the back buffer with tonemapping done in the shaders.
    /// Helpers for world code: IsVisible, CullInstances, DetailDensity, ViewDistance, QueuedCount, stats.
    /// </summary>
    public sealed partial class SceneRenderer : IDisposable
    {
        struct DrawCmd
        {
            public Mesh Mesh;
            public Material Mat;
            public Matrix4x4 World, PrevWorld;
            public Matrix4x4[] Instances;
            public int InstanceCount;
            public Vector3 Center;
            public float Radius;
            public float ItemRadius;
            public float DistSq;
            public bool Visible, Backdrop;
            public long Key;
        }

        sealed class Prog
        {
            public ShaderProgram S;
            public int Id;
            public long FrameSet = -1;
            public int LocModel = -1, LocPrevModel = -1;
            public int ShadowCascadeSet = -1;
        }

        // program ids (draw order of the opaque pass)
        const int PLitInst = 0, PLit = 1, PUnlitInst = 2, PUnlit = 3, PTerrainInst = 4, PTerrain = 5, PWaterInst = 6, PWater = 7, PBirdInst = 8, PBird = 9, PLavaInst = 10, PLava = 11, PHazeInst = 12, PHaze = 13, PSmoke = 14, PCutInst = 15, PCut = 16, ProgCount = 17;
        const int UnitAlbedo = 0, UnitNormal = 1, UnitOrm = 2, UnitTrans = 3, UnitSkyVis0 = 4, UnitSkyVis1 = 5, UnitTerrainA = 6, UnitTerrainB = 7, UnitSkyLut = 8, UnitShadow = 10, UnitSceneColor = 11, UnitSceneDepth = 12, UnitClouds = 13, UnitWaterNormal = 14, UnitShadowRaw = 15;
        uint _rawShadowSampler;
        bool _softDepthThisFrame;

        readonly GL _gl;
        readonly AssetManager _assets;
        public GraphicsSettings Settings { get; private set; }
        readonly List<DrawCmd> _opaque = new List<DrawCmd>(4096);
        readonly List<DrawCmd> _transparent = new List<DrawCmd>(128);
        readonly Comparison<DrawCmd> _sortOpaque = (a, b) => a.Key.CompareTo(b.Key);
        readonly Comparison<DrawCmd> _sortTransparent = (a, b) => b.DistSq.CompareTo(a.DistSq);

        readonly Prog[] _progs = new Prog[ProgCount];
        readonly Prog[] _shadowProgs = new Prog[6]; // 0 opaque, 1 opaque inst, 2 alpha, 3 alpha inst, 4 bird, 5 bird inst
        ShaderProgram _sky, _particleShader;
        uint _emptyVao;
        ShadowMap _shadow;
        PostProcess _post;
        uint _dummyShadowTex;
        Texture2D _clouds, _waterNormal, _iceAlbedo, _iceNormal;
        bool _hasIceTex;
        long _frame;
        float _dt = 1f / 60f;
        bool _firstFrame = true;
        bool _shadowsThisFrame;
        bool _postThisFrame;
        bool _sceneCopyThisFrame;
        Vector2 _cloudOffset;
        Material _lastMat;
        int _lastProg = -1;
        int _cullState = -1;
        readonly Stopwatch _endWatch = new Stopwatch();

        /// <summary>Particle effects (bursts + ambient), simulated and drawn inside End().</summary>
        public ParticleSystem Particles { get; private set; } = new ParticleSystem();
        public Camera Camera { get; private set; }
        public Lighting Lighting { get; private set; }
        /// <summary>Extreme preset: per-map colour balance that survives scene changes (scenes own their Lighting objects).
        /// When set it replaces Lighting.MapGrade in the composite. Set by MapSelectScene / BirdGame.Rendering.MapGrading; null = use Lighting.MapGrade.</summary>
        public Vector3? MapGradeOverride { get; set; }
        public float Time { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        /// <summary>Statistics for the last frame (debug overlay). DrawCalls includes shadow, sky, particle and post passes.</summary>
        public int DrawCalls { get; private set; }
        public int Triangles { get; private set; }
        public int ShadowDrawCalls { get; private set; }
        /// <summary>CPU time spent in the last End() (ms).</summary>
        public float LastEndMs { get; private set; }
        /// <summary>Frame delta derived from Begin(time) (seconds, clamped).</summary>
        public float FrameDelta { get { return _dt; } }
        public bool ShadowsEnabled { get { return _shadow != null && _shadow.Valid; } }
        public bool PostProcessingActive { get { return _post != null && _post.Active; } }
        /// <summary>Number of draw commands queued since Begin (lets callers detect empty worlds).</summary>
        public int QueuedCount { get { return _opaque.Count + _transparent.Count; } }
        /// <summary>Current far distance (view distance setting unless the camera overrides it).</summary>
        public float ViewDistance { get { return Camera != null ? Camera.Far : Settings.ViewDistance; } }
        /// <summary>World code that sends ground, sea and landmarks up to <see cref="LandDistance"/> (not only ViewDistance) sets this in every Render call:
        /// the shape of the land then reaches the horizon on all presets, trees and props still end at ViewDistance (they dissolve).</summary>
        public bool LandToHorizon { get; set; }
        /// <summary>Submit terrain chunks, sea and landmarks up to this distance.</summary>
        public float LandDistance { get { return Camera != null ? Camera.DrawFar : Settings.ViewDistance; } }
        /// <summary>Density factor for optional detail (grass, small props, ambient particles): 0.4 low, 0.7 medium, 1 high.</summary>
        public float DetailDensity { get { return Phone(0.75f) * (Settings.EffectsQuality <= 0 ? 0.4f : Settings.EffectsQuality == 1 ? 0.7f : Settings.EffectsQuality == 2 ? 1f : 1f); } }
        /// <summary>Generation-time multiplier for grass/detail instance counts (world builds this many times more detail instances; DetailDensity stays a 0..1 fraction): 1, Super 1.5.</summary>
        public float DetailSpawnScale { get { return Settings == null ? 1f : Settings.EffectsQuality >= 4 ? 2.2f : Settings.EffectsQuality >= 3 ? 1.5f : 1f; } }
        /// <summary>Suggested max distance for small detail (grass, pebbles, flowers) in metres.</summary>
        public float DetailDistance { get { return Phone(0.7f) * (Settings.EffectsQuality <= 0 ? 45f : Settings.EffectsQuality == 1 ? 75f : Settings.EffectsQuality == 2 ? 110f : Settings.EffectsQuality == 3 ? 170f : 260f); } }
        /// <summary>Multiplier for world LOD switch distances: 0.75 (Low) .. 1 (Medium/High) .. 1.25 (Ultra) .. 1.6 (Super). World code multiplies its LOD distances by this.</summary>
        public float LodDistanceScale { get { var s = Settings; if (s == null) return 1f; return Phone(0.7f) * (s.EffectsQuality >= 4 ? 2.6f : s.EffectsQuality >= 3 ? 1.6f : s.ShadowQuality >= 3 ? 1.25f : s.EffectsQuality <= 0 ? 0.75f : 1f); } }
        /// <summary>True on the Super preset (EffectsQuality 3): the world may use its highest-detail model tier.</summary>
        public bool SuperDetail { get { return Settings != null && Settings.EffectsQuality >= 3; } }

        public SceneRenderer(GL gl, AssetManager assets, GraphicsSettings settings)
        {
            _gl = gl; _assets = assets; Settings = settings;
            _assets.TextureQuality = settings.TextureQuality;
            if (Platform.Mobile) ShaderLibrary.FixedDetail = DetailLevel(settings);
            _emptyVao = gl.GenVertexArray();
            CompileShaders();
            _shadow = new ShadowMap(gl);
            _shadow.Configure(settings.ShadowQuality);
            _post = new PostProcess(gl, assets, _emptyVao);
            CreateDummyShadow();
            LoadEnvironmentTextures();
            Particles.Configure(settings.EffectsQuality);
        }

        static int DetailLevel(GraphicsSettings s) { return s.EffectsQuality <= 0 ? 0 : s.EffectsQuality >= 4 ? 4 : s.EffectsQuality >= 3 ? 3 : s.EffectsQuality >= 2 || s.TextureQuality >= 2 ? 2 : 1; }

        void CompileShaders()
        {
            const string V = "shaders/lit.vert", F = "shaders/lit.frag";
            _simple = Platform.Mobile && ShaderLibrary.FixedDetail <= 1;
            if (_simple) CompileSimple();
            else
            {
            Make(PLit, "lit", V, F);
            Make(PLitInst, "lit_instanced", V, F, "INSTANCED");
            Make(PTerrain, "terrain", V, F, "TERRAIN");
            Make(PTerrainInst, "terrain_instanced", V, F, "TERRAIN", "INSTANCED");
            Make(PWater, "water", V, F, "WATER");
            Make(PWaterInst, "water_instanced", V, F, "WATER", "INSTANCED");
            Make(PUnlit, "unlit", V, F, "UNLIT");
            Make(PUnlitInst, "unlit_instanced", V, F, "UNLIT", "INSTANCED");
            Make(PBird, "bird", V, F, "BIRD");
            Make(PBirdInst, "bird_instanced", V, F, "BIRD", "INSTANCED");
            }
            Make(PLava, "lava", V, F, "LAVA");
            Make(PLavaInst, "lava_instanced", V, F, "LAVA", "INSTANCED");
            Make(PHaze, "haze", V, F, "HAZE");
            Make(PSmoke, "smoke", V, F, "SMOKE");
            Make(PHazeInst, "haze_instanced", V, F, "HAZE", "INSTANCED");
            _shadowProgs[0] = MakeShadow("shadow", false, false);
            _shadowProgs[1] = MakeShadow("shadow_inst", true, false);
            _shadowProgs[2] = MakeShadow("shadow_alpha", false, true);
            _shadowProgs[3] = MakeShadow("shadow_alpha_inst", true, true);
            _shadowProgs[4] = MakeShadow("shadow_bird", false, false, true);
            _shadowProgs[5] = MakeShadow("shadow_bird_inst", true, false, true);
            _sky = ShaderLibrary.Create(_gl, _assets, "sky", "shaders/sky.vert", "shaders/sky.frag");
            _sky.Use(); _sky.Set("uClouds", UnitClouds);
            _particleShader = ShaderLibrary.Create(_gl, _assets, "particles", "shaders/particle.vert", "shaders/particle.frag");
            _particleShader.Use(); _particleShader.Set("uSceneDepth", UnitSceneDepth); _particleShader.Set("uSkyLut", UnitSkyLut);
            _sky.Use(); _sky.Set("uSkyLut", UnitSkyLut);
            try
            {
                _airShader = ShaderLibrary.Create(_gl, _assets, "air", "shaders/post.vert", "shaders/air.frag");
                _airShader.Use(); _airShader.Set("uSkyLut", UnitSkyLut); _airShader.Set("uShadowMap", UnitShadow); _airShader.Set("uShadowRaw", UnitShadowRaw); _airShader.Set("uDepth", 0);
                _cloudShader = ShaderLibrary.Create(_gl, _assets, "cloud_dome", "shaders/post.vert", "shaders/cloud_dome.frag");
                _cloudShader.Use(); _cloudShader.Set("uSkyLut", UnitSkyLut);
                _visShader = ShaderLibrary.Create(_gl, _assets, "skyvis", "shaders/post.vert", "shaders/skyvis.frag");
                for (int i = 0; i < 4; i++) _cover[i] = MakeShadow("cover" + i, (i & 1) != 0, (i & 2) != 0, false, true);
            }
            catch (Exception ex) { Log.Error("Sky visibility / air shaders failed - Super extras reduced", ex); _airShader = null; _visShader = null; _cloudShader = null; }
        }

        /// <summary>Phones, Low and Medium: light per vertex and hardly any work per pixel (mobile.vert / mobile.frag). Only leaves and what may dissolve
        /// in front of the camera use a program with "discard": a phone chip skips hidden pixels of everything else.</summary>
        bool _simple;
        void CompileSimple()
        {
            const string V = "shaders/mobile.vert", F = "shaders/mobile.frag";
            Make(PLit, "m_lit", V, F); Make(PLitInst, "m_lit_i", V, F, "INSTANCED");
            Make(PCut, "m_cut", V, F, "CUTOUT"); Make(PCutInst, "m_cut_i", V, F, "CUTOUT", "INSTANCED");
            Make(PTerrain, "m_terrain", V, F, "TERRAIN"); Make(PTerrainInst, "m_terrain_i", V, F, "TERRAIN", "INSTANCED");
            Make(PWater, "m_water", V, F, "WATER"); Make(PWaterInst, "m_water_i", V, F, "WATER", "INSTANCED");
            Make(PUnlit, "m_unlit", V, F, "UNLIT"); Make(PUnlitInst, "m_unlit_i", V, F, "UNLIT", "INSTANCED");
            Make(PBird, "m_bird", V, F, "BIRD"); Make(PBirdInst, "m_bird_i", V, F, "BIRD", "INSTANCED");
        }

        void Make(int id, string name, string v, string f, params string[] defines)
        {
            var s = ShaderLibrary.Create(_gl, _assets, name, v, f, defines);
            s.Use();
            s.Set("uAlbedo", UnitAlbedo); s.Set("uNormalMap", UnitNormal);
            s.Set("uOrm", UnitOrm); s.Set("uTransMap", UnitTrans); s.Set("uTerrainA", UnitTerrainA); s.Set("uTerrainB", UnitTerrainB);
            s.Set("uShadowMap", UnitShadow); s.Set("uSceneColor", UnitSceneColor); s.Set("uSceneDepth", UnitSceneDepth);
            s.Set("uSkyVis0", UnitSkyVis0); s.Set("uSkyVis1", UnitSkyVis1); s.Set("uSkyLut", UnitSkyLut);
            s.Set("uClouds", UnitClouds); s.Set("uWaterNormal", UnitWaterNormal); s.Set("uShadowRaw", UnitShadowRaw);
            _progs[id] = new Prog { S = s, Id = id, LocModel = s.Loc("uModel"), LocPrevModel = s.Loc("uPrevModel") };
        }

        Prog MakeShadow(string name, bool inst, bool alpha, bool bird = false, bool color = false)
        {
            var defs = new List<string>();
            if (inst) defs.Add("INSTANCED");
            if (alpha) defs.Add("ALPHA_TEST");
            if (bird) defs.Add("BIRD");
            if (color) defs.Add("COLOR");
            var s = ShaderLibrary.Create(_gl, _assets, name, "shaders/shadow.vert", "shaders/shadow.frag", defs.ToArray());
            s.Use(); s.Set("uAlbedo", UnitAlbedo);
            return new Prog { S = s, LocModel = s.Loc("uModel") };
        }

        unsafe void CreateDummyShadow()
        {
            _dummyShadowTex = _gl.GenTexture();
            _gl.BindTexture(TextureTarget.Texture2DArray, _dummyShadowTex);
            uint one = 0xFFFFFFFF;
            _gl.TexImage3D(TextureTarget.Texture2DArray, 0, InternalFormat.DepthComponent24, 1, 1, 1, 0, PixelFormat.DepthComponent, PixelType.UnsignedInt, &one);
            _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)GLEnum.Nearest);
            _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)GLEnum.Nearest);
            _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureCompareMode, (int)GLEnum.CompareRefToTexture);
            _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureCompareFunc, (int)GLEnum.Lequal);
            _gl.BindTexture(TextureTarget.Texture2DArray, 0);
            while (_gl.GetError() != GLEnum.NoError) { }
        }

        void LoadEnvironmentTextures()
        {
            _clouds = _assets.OptionalTexture("textures/sky/clouds.png") ?? ProceduralTextures.Clouds(_gl);
            _waterNormal = _assets.OptionalTexture("textures/water/water_normal.png") ?? ProceduralTextures.WaterNormal(_gl);
            _iceAlbedo = _assets.OptionalTexture("textures/water/ice_albedo.png");
            _iceNormal = _assets.OptionalTexture("textures/water/ice_normal.png");
            _hasIceTex = _iceAlbedo != null;
        }

        /// <summary>Re-read GraphicsSettings (after the player changes them). Applies live: shadows, AA, effects, view distance,
        /// texture quality (for textures loaded afterwards).</summary>
        public void ApplySettings(GraphicsSettings settings)
        {
            if (settings == null) return;
            Settings = settings;
            if (Platform.Mobile && ShaderLibrary.FixedDetail != DetailLevel(settings))
            {
                // the programs of a phone are made for one level: exchange them at once, not at the next start
                ShaderLibrary.FixedDetail = DetailLevel(settings);
                DisposeShaders(); CompileShaders();
                _lastProg = -1; _lastMat = null;
            }
            _assets.TextureQuality = settings.TextureQuality;
            _shadow.Configure(settings.ShadowQuality);
            Particles.Configure(settings.EffectsQuality);
            _post.Configure(Width, Height, settings);
        }

        public void Resize(int w, int h) { OutWidth = w; OutHeight = h; SetScale(_scale); }

        /// <summary>Phones: resolution of the 3D picture relative to the screen.</summary>
        public void SetScale(float k)
        {
            _scale = k;
            Width = Math.Max(1, (int)Math.Round(OutWidth * k)); Height = Math.Max(1, (int)Math.Round(OutHeight * k));
        }
        float _scale = 1f;
        /// <summary>Size of the finished picture (Width / Height = size the scene is drawn at).</summary>
        public int OutWidth { get; private set; }
        public int OutHeight { get; private set; }
        /// <summary>Water shows what lies below it. Phones: only on High, copying the picture in the middle of a frame is slow on their chips.</summary>
        bool SceneCopy { get { return Settings.EffectsQuality >= (Platform.Mobile ? 2 : 1) || !Platform.Mobile; } }
        static float Phone(float k) { return Platform.Mobile ? k : 1f; }

        /// <summary>The bird a third-person camera follows: plants between it and the camera dissolve. Set after Begin, every frame; 0 = off.</summary>
        public Vector3 FocusPosition;
        public float FocusRadius;

        public void Begin(Camera camera, Lighting lighting, float time)
        {
            FocusRadius = 0f;
            Camera = camera; Lighting = lighting ?? new Lighting();
            float dt = time - Time;
            if (_firstFrame || dt < 0f || dt > 0.25f) dt = _firstFrame ? 1f / 60f : (dt < 0f ? 0f : 0.1f);
            _firstFrame = false;
            _dt = dt;
            Time = time;
            _frame++;
            Mesh.FrameStamp = _frame;
            camera.Aspect = Height > 0 ? (float)Width / Height : 1f;
            if (camera.UseViewDistanceSetting) camera.Far = Settings.ViewDistance;
            camera.Far = Math.Max(camera.Far, 50f);
            camera.BackdropFar = LandToHorizon && camera.UseViewDistanceSetting ? (Settings.EffectsQuality <= 0 ? 1200f : 3200f) : 0f;
            LandToHorizon = false;
            camera.UpdateFrustum();
            _opaque.Clear(); _transparent.Clear();
            _groundSum = Vector3.Zero; _groundWeight = 0f; _waterBodies = 0; _sea = false; _glows = 0;
            DrawCalls = 0; Triangles = 0; ShadowDrawCalls = 0;
            _shadowsThisFrame = _shadow.Valid && Lighting.SunDirection.Y > 0.02f && Lighting.SunIntensity > 0.05f;
            _cloudOffset += Lighting.CloudSpeed * dt;
            if (_cloudOffset.X > 1000f || _cloudOffset.Y > 1000f) _cloudOffset = Vector2.Zero;
        }

        // ------------------------------------------------------------------ sky, sun, camera of the frame
        Atmosphere _atmo;
        SkyVisibility _vis;
        ShaderProgram _airShader, _visShader;
        readonly Prog[] _cover = new Prog[4]; // coloured occluders for the sky visibility: opaque, inst, alpha, alpha inst
        bool _visThisFrame, _temporal;
        float _phys, _lastTime, _night;
        Vector3 _moonDir;
        Vector3 _sunLight, _sunTint, _ambUp, _ambSide, _ambGround;
        Matrix4x4 _curVP, _prevVP, _projJittered;
        bool _havePrevVP;
        Vector2 _jitter;
        CloudDome _clouds3D;
        ShaderProgram _cloudShader;
        bool _domeThisFrame;

        static float Halton(long i, int b) { float f = 1f, r = 0f; for (; i > 0; i /= b) { f /= b; r += f * (i % b); } return r; }

        void UpdateFrameLight()
        {
            var L = Lighting;
            Vector3 dir = L.SunDirection.LengthSquared() > 1e-8f ? Vector3.Normalize(L.SunDirection) : Vector3.UnitY;
            // The scenes put the moon into SunDirection as soon as the sun is 3 degrees below the horizon. The light must be out when that happens,
            // or shadows and colours jump: the sun fades before, the moon rises in brightness after it.
            float e = (float)Math.Sin((L.TimeOfDay - 0.25) * Math.PI * 2.0);
            const float Switch = -0.05f;
            bool moon = e < Switch;
            float sunset = Smooth(Switch, 0.03f, e), moonrise = Smooth(Switch, -0.20f, e);
            Vector3 legacySun = moon ? new Vector3(0.20f, 0.25f, 0.36f) * moonrise : L.SunColor * (L.SunIntensity * sunset);
            _moonDir = moon ? dir : Vector3.Normalize(new Vector3(-dir.X, Math.Max(-dir.Y, 0.25f), -dir.Z + 0.2f));
            _night = 1f - Smooth(-0.16f, -0.02f, e);
            _phys = Settings.EffectsQuality <= 0 ? 0f : 1f - Smooth(0.03f, Switch, e);
            if (_phys > 0f)
            {
                if (_atmo == null) _atmo = new Atmosphere(_gl);
                _atmo.Update(dir);
                float cover = Smooth(0.75f, 1f, L.CloudCoverage);
                Vector3 sun = _atmo.Sun * (1f - 0.92f * cover);
                // clouds add white light to the shade; a closed cover spreads the sun over the whole sky
                float gain = 1f + 0.5f * L.CloudCoverage * L.CloudOpacity;
                Vector3 white = new Vector3(0.96f, 1f, 1.04f) * (0.16f * _atmo.Sun.Y * Math.Max(dir.Y, 0.05f) * (L.CloudCoverage * 0.35f + cover));
                Vector3 up = (_atmo.Up * gain * (1f - 0.5f * cover) + white) * L.HazeTint, side = (_atmo.Side * gain * (1f - 0.5f * cover) + white * 0.5f) * L.HazeTint;
                Vector3 ground = _groundAlbedo * up;
                _sunLight = moon ? legacySun : sun * sunset;
                _ambUp = Vector3.Lerp(L.AmbientSky, up, _phys);
                _ambSide = Vector3.Lerp((L.AmbientSky + L.AmbientGround) * 0.5f, side + ground * 0.5f, _phys);
                _ambGround = Vector3.Lerp(L.AmbientGround, ground, _phys);
            }
            else { _sunLight = legacySun; _ambUp = L.AmbientSky; _ambSide = (L.AmbientSky + L.AmbientGround) * 0.5f; _ambGround = L.AmbientGround; }
            float m = Math.Max(_sunLight.X, Math.Max(_sunLight.Y, _sunLight.Z));
            Vector3 tint = moon ? new Vector3(0.05f, 0.06f, 0.08f) * moonrise : L.SunColor * sunset;
            _sunTint = _phys > 0f && m > 1e-3f ? Vector3.Lerp(tint, _sunLight / m, _phys) : tint;
        }

        void UpdateFrameCamera()
        {
            _temporal = _postThisFrame && _post.Temporal;
            _curVP = Camera.View * Camera.Projection;
            if (!_havePrevVP) { _prevVP = _curVP; _lastTime = Time; _havePrevVP = true; }
            _projJittered = Camera.Projection;
            if (_temporal)
            {
                long k = _frame % 16 + 1;
                // the picture moves by +d pixels (clip x = x M11 + z M31, w = -z), so a pixel shows the scene at -d from its centre
                Vector2 d = new Vector2(Halton(k, 2) - 0.5f, Halton(k, 3) - 0.5f);
                _projJittered.M31 -= d.X * 2f / Math.Max(1, Width);
                _projJittered.M32 -= d.Y * 2f / Math.Max(1, Height);
                _jitter = -d;
            }
        }

        void UpdateClouds()
        {
            _domeThisFrame = false;
            if (_cloudShader == null || !_postThisFrame || Settings.EffectsQuality < (Platform.Mobile ? 2 : 1)) return;
            if (_clouds3D == null) _clouds3D = new CloudDome(_gl);
            if (_atmo != null) { _gl.ActiveTexture(TextureUnit.Texture0 + UnitSkyLut); _gl.BindTexture(TextureTarget.Texture2D, _atmo.Texture); }
            int q = Settings.EffectsQuality;
            _clouds3D.Update(_cloudShader, _emptyVao, q >= 4 ? 2048 : q >= 3 ? 1024 : 768, q >= 4 ? 48 : q >= 3 ? 40 : 28,
                Lighting.CloudCoverage * Math.Min(1f, Lighting.CloudOpacity), _cloudOffset * CloudDome.DriftScale, SetCommon, q >= 4);
            _domeThisFrame = _clouds3D.Ready;
            _gl.Enable(EnableCap.DepthTest); _gl.DepthMask(true); _gl.Enable(EnableCap.CullFace);
        }

        /// <summary>Extinction of the air per metre and ground mist. Lighting.FogDensity 0.0025 = clear day, 35-40 km visibility; twice that = 9 km.</summary>
        float _mist;
        Vector4 AirParams()
        {
            var L = Lighting;
            float k = L.FogDensity / 0.0025f, beta = Math.Max(6e-5f, 1.05e-4f * k * k);
            // the default ground mist belongs to the morning; what a map adds on top stays all day
            float t = L.TimeOfDay, mist = 0.03f + 0.97f * Smooth(0.19f, 0.25f, t) * (1f - Smooth(0.28f, 0.37f, t)) + 0.2f * Smooth(0.72f, 0.80f, t);
            _mist = Math.Min(1f, mist);
            float h = Math.Max(0f, L.FogHeightDensity - 0.0012f) + Math.Min(L.FogHeightDensity, 0.0012f) * Math.Min(1f, mist);
            return new Vector4(beta, h, L.FogHeightFalloff, L.FogBaseHeight);
        }

        /// <summary>Depth and colour of everything around the camera from sky directions -> SkyVisibility grid.</summary>
        void RenderSkyVisibility()
        {
            _visThisFrame = false;
            if (Settings.EffectsQuality < 3 || _visShader == null || !_postThisFrame) return;
            if (_vis == null) _vis = new SkyVisibility(_gl);
            if (!_vis.Valid) return;
            Vector3 cam = Camera.Position;
            _vis.BeginFrame(cam);
            int n = _vis.Pending;
            var still = new Vector3(1f, 0f, 0f);
            for (int k = 0; k < n; k++)
            {
                _vis.NextDirection(cam);
                _vis.Map.Bind();
                _gl.Enable(EnableCap.DepthTest); _gl.DepthMask(true); _gl.DepthFunc(DepthFunction.Lequal); _gl.Disable(EnableCap.Blend); _gl.Disable(EnableCap.CullFace);
                _gl.ClearColor(0f, 0f, 0f, 0f);
                _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
                Prog cur = null; Material last = null;
                for (int i = 0; i < _opaque.Count; i++)
                {
                    var cmd = _opaque[i]; var m = cmd.Mat;
                    if (m.Kind == MaterialKind.Bird || m.Kind == MaterialKind.Unlit || !m.CastShadows && m.Kind != MaterialKind.Terrain) continue;
                    if (cmd.ItemRadius < 1.2f && m.Kind != MaterialKind.Terrain) continue;
                    if (Vector3.Distance(cmd.Center, cam) - cmd.Radius > 62f) continue;
                    bool alpha = m.AlphaCutoff > 0f && m.Albedo != null, inst = cmd.Instances != null;
                    var p = _cover[(alpha ? 2 : 0) + (inst ? 1 : 0)];
                    if (p != cur)
                    {
                        cur = p; last = null; p.S.Use();
                        p.S.Set("uLightViewProj", _vis.ViewProj); p.S.Set("uTime", 0f); p.S.Set("uWind", 0f); p.S.Set("uWindParams", still);
                    }
                    if (m != last || m.Kind == MaterialKind.Terrain)
                    {
                        last = m;
                        (m.Kind == MaterialKind.Terrain ? _assets.White : m.Albedo ?? _assets.White).Bind(UnitAlbedo);
                        p.S.Set("uAlphaCutoff", m.AlphaCutoff); p.S.Set("uUVScale", m.UVScale); p.S.Set("uTintAlpha", m.Tint.W);
                        p.S.Set("uTintRgb", new Vector3(m.Tint.X, m.Tint.Y, m.Tint.Z));
                        Vector4 flat = Vector4.Zero;
                        if (m.Kind == MaterialKind.Terrain) { var g = _groundAlbedo; flat = new Vector4((float)Math.Pow(g.X, 1 / 2.2), (float)Math.Pow(g.Y, 1 / 2.2), (float)Math.Pow(g.Z, 1 / 2.2), 1f); }
                        p.S.Set("uFlatColor", flat);
                    }
                    if (inst) cmd.Mesh.DrawInstanced(cmd.Instances, cmd.InstanceCount);
                    else { SetModel(p, ref cmd.World); cmd.Mesh.Draw(); }
                    DrawCalls++;
                    Triangles += cmd.Mesh.IndexCount / 3 * Math.Max(1, cmd.InstanceCount);
                }
                _gl.Disable(EnableCap.DepthTest);
                // leaves pass on roughly a fifth of the sun that hits the crown, and what the sky puts on them
                _vis.Accumulate(_visShader, _emptyVao, _sunLight * (0.20f * (0.25f + 0.75f * Math.Max(0f, Vector3.Normalize(Lighting.SunDirection).Y))), _ambUp * 0.35f, k);
            }
            _vis.EndFrame();
            _gl.Enable(EnableCap.DepthTest); _gl.Enable(EnableCap.CullFace);
            _visThisFrame = true;
        }

        static float MaxScale(ref Matrix4x4 m)
        {
            float a = m.M11 * m.M11 + m.M12 * m.M12 + m.M13 * m.M13;
            float b = m.M21 * m.M21 + m.M22 * m.M22 + m.M23 * m.M23;
            float c = m.M31 * m.M31 + m.M32 * m.M32 + m.M33 * m.M33;
            return (float)Math.Sqrt(Math.Max(a, Math.Max(b, c)));
        }

        readonly float[] _layerUV = new float[TerrainTextures.MaxLayers], _layerRelief = new float[TerrainTextures.MaxLayers], _layerKind = new float[TerrainTextures.MaxLayers];
        readonly Vector4[] _waterBody = new Vector4[4];
        readonly float[] _waterDist = new float[4];
        int _waterBodies;
        bool _sea;
        readonly Vector4[] _glowPos = new Vector4[8];
        readonly Vector3[] _glowCol = new Vector3[8];
        readonly float[] _glowKey = new float[8];
        int _glows;

        /// <summary>Warm light of lava, fire or lamps for this frame (call between Begin and End, any number: the 8 most important near the camera are
        /// used). reach = metres to about a fifth of the strength; colour as light on a white surface, e.g. (2.2, 0.7, 0.15) for lava. No shadows.</summary>
        public void AddGlow(Vector3 position, float reach, Vector3 color)
        {
            if (Camera == null || Settings.EffectsQuality < 1) return;
            float key = Math.Max(0f, Vector3.Distance(position, Camera.Position) - reach);
            if (key > 260f) return;
            int slot = _glows < 8 ? _glows++ : -1;
            if (slot < 0) { int far = 0; for (int i = 1; i < 8; i++) if (_glowKey[i] > _glowKey[far]) far = i; if (_glowKey[far] <= key) return; slot = far; }
            _glowKey[slot] = key; _glowPos[slot] = new Vector4(position, reach); _glowCol[slot] = color * (1f - key / 260f);
        }
        Vector4 _farSea;
        ShaderProgram _packShader;
        readonly List<TerrainTextures> _packed = new List<TerrainTextures>();

        void PackTerrain(Material m)
        {
            if (_packShader == null) _packShader = ShaderLibrary.Create(_gl, _assets, "terrain_pack", "shaders/post.vert", "shaders/terrain_pack.frag");
            int size = Settings.TextureQuality <= 0 ? 512 : Settings.TextureQuality >= 3 && Environment.Is64BitProcess ? 2048 : 1024;
            m.Packed = new TerrainTextures(_gl, _packShader, _emptyVao, m, _assets.White, _assets.FlatNormal, size, Settings.TextureQuality, Settings.EffectsQuality >= 3);
            _packed.Add(m.Packed);
            _gl.Viewport(0, 0, (uint)Math.Max(1, Width), (uint)Math.Max(1, Height));
        }

        /// <summary>Remembers the four water surfaces nearest to the camera (terrain gets wet shores there).</summary>
        void AddWaterBody(Vector3 c, float r, float waves)
        {
            float d = Math.Max(0f, Vector3.Distance(c, Camera.Position) - r);
            int slot = _waterBodies < 4 ? _waterBodies++ : -1;
            if (slot < 0) { int far = 0; for (int i = 1; i < 4; i++) if (_waterDist[i] > _waterDist[far]) far = i; if (_waterDist[far] > d) slot = far; }
            if (slot < 0) return;
            _waterDist[slot] = d; _waterBody[slot] = new Vector4(c.X, c.Z, r, c.Y + waves * 0.5f);
        }

        // Local ground colour for the light bounce: average splat weights of the terrain chunks around the camera (no GPU work).
        Vector3 _groundSum, _groundAlbedo = new Vector3(0.11f, 0.13f, 0.045f), _bounce;
        float _groundWeight;

        void AddGround(Mesh mesh, Material mat, Vector3 center, float radius)
        {
            float dx = center.X - Camera.Position.X, dz = center.Z - Camera.Position.Z;
            float d = (float)Math.Sqrt(dx * dx + dz * dz) / Math.Max(radius, 1f);
            float w = 1f / (0.02f + d * d * d * d);
            Vector4 c = mesh.AverageColor;
            Vector2 e = mat.Packed.Layers > 4 ? mesh.AverageUV : Vector2.Zero;
            var alb = mat.Packed.MeanAlbedo;
            float sum = c.X + c.Y + c.Z + c.W + e.X + e.Y;
            if (sum < 1e-3f) return;
            _groundSum += (alb[0] * c.X + alb[1] * c.Y + alb[2] * c.Z + alb[3] * c.W + alb[4] * e.X + alb[5] * e.Y) * (w / sum);
            _groundWeight += w;
        }

        void UpdateBounce()
        {
            if (_groundWeight > 0f)
            {
                Vector3 target = _groundSum / _groundWeight;
                float k = _bounceInit ? 1f - (float)Math.Exp(-_dt * 1.5f) : 1f;
                _groundAlbedo += (target - _groundAlbedo) * k;
                _bounceInit = true;
            }
            float sunY = Vector3.Normalize(Lighting.SunDirection).Y;
            _bounce = _sunLight * _groundAlbedo * ((0.15f + 0.85f * Math.Max(sunY, 0f)) * Lighting.BounceStrength);
        }
        bool _bounceInit;

        /// <summary>True if a world-space sphere is inside the view frustum and view distance (call between Begin and End).</summary>
        public bool IsVisible(Vector3 center, float radius)
        {
            if (Camera == null) return true;
            float maxD = Camera.Far + radius;
            if (Vector3.DistanceSquared(center, Camera.Position) > maxD * maxD) return false;
            return Camera.SphereVisible(center, radius);
        }

        /// <summary>
        /// Copies the transforms of visible instances (frustum + maxDistance) from src into dst and returns the count.
        /// itemRadius = bounding radius of one instance. Allocation-free; dst must be at least count long.
        /// </summary>
        public int CullInstances(Matrix4x4[] src, int count, Matrix4x4[] dst, float itemRadius, float maxDistance = 0f)
        {
            if (Camera == null) { Array.Copy(src, dst, count); return count; }
            float maxD = maxDistance > 0 ? Math.Min(maxDistance, Camera.Far) : Camera.Far;
            float maxD2 = (maxD + itemRadius) * (maxD + itemRadius);
            Vector3 cp = Camera.Position;
            int n = 0;
            for (int i = 0; i < count; i++)
            {
                var p = new Vector3(src[i].M41, src[i].M42, src[i].M43);
                if (Vector3.DistanceSquared(p, cp) > maxD2) continue;
                if (!Camera.SphereVisible(p, itemRadius)) continue;
                dst[n++] = src[i];
            }
            return n;
        }

        public void Draw(Mesh mesh, Material mat, Matrix4x4 world)
        {
            if (mesh == null || mat == null || Camera == null) return;
            Vector3 c = Vector3.Transform(mesh.BoundsCenter, world);
            float r = mesh.BoundsRadius * MaxScale(ref world) + 0.05f;
            Queue(mesh, mat, world, null, 0, c, r, r);
        }

        /// <summary>Instanced draw. The array is read during End(), so do not modify it until then.</summary>
        public void DrawInstanced(Mesh mesh, Material mat, Matrix4x4[] transforms, int count)
        {
            if (mesh == null || mat == null || transforms == null || count <= 0 || Camera == null) return;
            count = Math.Min(count, transforms.Length);
            float mnx = float.MaxValue, mny = float.MaxValue, mnz = float.MaxValue, mxx = float.MinValue, mxy = float.MinValue, mxz = float.MinValue;
            float maxScale2 = 0f;
            for (int i = 0; i < count; i++)
            {
                float x = transforms[i].M41, y = transforms[i].M42, z = transforms[i].M43;
                if (x < mnx) mnx = x; if (x > mxx) mxx = x;
                if (y < mny) mny = y; if (y > mxy) mxy = y;
                if (z < mnz) mnz = z; if (z > mxz) mxz = z;
                float s2 = transforms[i].M11 * transforms[i].M11 + transforms[i].M12 * transforms[i].M12 + transforms[i].M13 * transforms[i].M13;
                float s2y = transforms[i].M21 * transforms[i].M21 + transforms[i].M22 * transforms[i].M22 + transforms[i].M23 * transforms[i].M23;
                if (s2 > maxScale2) maxScale2 = s2;
                if (s2y > maxScale2) maxScale2 = s2y;
            }
            float scale = (float)Math.Sqrt(maxScale2);
            float item = (mesh.BoundsCenter.Length() + mesh.BoundsRadius) * scale;
            var mn = new Vector3(mnx, mny, mnz); var mx = new Vector3(mxx, mxy, mxz);
            Vector3 c = (mn + mx) * 0.5f;
            float r = (mx - mn).Length() * 0.5f + item;
            Queue(mesh, mat, Matrix4x4.Identity, transforms, count, c, r, item);
        }

        void Queue(Mesh mesh, Material mat, Matrix4x4 world, Matrix4x4[] inst, int count, Vector3 c, float r, float itemRadius)
        {
            if (mat.Kind == MaterialKind.Terrain)
            {
                if (mat.Packed != null && mat.LayerGrade != null && mat.Packed.Graded != Settings.EffectsQuality >= 3) { _packed.Remove(mat.Packed); mat.Packed.Dispose(); mat.Packed = null; }     // preset changed
                if (mat.Packed == null) PackTerrain(mat);
                if (inst == null) AddGround(mesh, mat, c, r);
            }
            else if (mat.Kind == MaterialKind.Water && inst == null && mat.Frozen < 0.5f)
            {
                // lakes and seas; a stream falls along its bed, one height would wet the whole valley
                Vector3 e = (mesh.BoundsMax - mesh.BoundsMin) * MaxScale(ref world);
                if (mat.Waves > 0f) { _sea = true; _farSea = new Vector4(mat.WaterScatter, c.Y); }
                if (e.Y < 0.5f) AddWaterBody(c, Math.Max(e.X, e.Z) * (mat.Waves > 0f ? 1f : 0.5f), mat.Waves);
            }
            float d2 = Vector3.DistanceSquared(c, Camera.Position);
            // the shape of the land does not end at the view distance; trees and props do
            bool backdrop = mat.Kind == MaterialKind.Terrain || mat.Kind == MaterialKind.Water || mat.Kind == MaterialKind.Lava || mat.Kind == MaterialKind.Smoke || inst == null && r > 14f;
            float maxD = (backdrop ? Camera.DrawFar : Camera.Far) + r;
            if (d2 > maxD * maxD) return;
            bool visible = !mat.ShadowOnly && Camera.SphereVisible(c, r + 0.25f);
            if (mat.Kind == MaterialKind.HeatHaze && !(PostProcessingActive && Settings.EffectsQuality >= 1 && SceneCopy)) return;
            bool transparent = mat.Kind == MaterialKind.Water || mat.Kind == MaterialKind.HeatHaze || mat.Kind == MaterialKind.Smoke || mat.Opacity < 0.999f;
            if (!visible)
            {
                if (transparent || !_shadowsThisFrame || !mat.CastShadows || mat.Kind == MaterialKind.Unlit) return;
                float sd = _shadow.MaxDistance + r + 40f;
                if (d2 > sd * sd) return;
            }
            var cmd = new DrawCmd { Mesh = mesh, Mat = mat, World = world, PrevWorld = inst == null && _post != null && _post.Temporal ? mesh.PreviousWorld(ref world) : world, Instances = inst, InstanceCount = count, Center = c, Radius = r, ItemRadius = itemRadius, DistSq = d2, Visible = visible, Backdrop = backdrop };
            int prog = ProgramFor(mat, mesh, inst != null);
            float dist = (float)Math.Sqrt(d2);
            long bucket = Math.Min(255, (long)(Math.Log(1.0 + dist) * 24.0));
            cmd.Key = ((long)prog << 56) | (bucket << 40) | (uint)mat.GetRenderId();
            if (transparent) _transparent.Add(cmd); else _opaque.Add(cmd);
        }

        int ProgramFor(Material m, Mesh mesh, bool inst)
        {
            if (_simple && (m.Kind == MaterialKind.Lit || m.Kind == MaterialKind.Foliage) && (m.AlphaCutoff > 0f || m.Kind == MaterialKind.Foliage || mesh.FadeCore >= 0f)) return inst ? PCutInst : PCut;
            switch (m.Kind)
            {
                case MaterialKind.Terrain: return inst ? PTerrainInst : PTerrain;
                case MaterialKind.Water: return inst ? PWaterInst : PWater;
                case MaterialKind.Unlit: return inst ? PUnlitInst : PUnlit;
                case MaterialKind.Bird: return inst ? PBirdInst : PBird;
                case MaterialKind.Lava: return inst ? PLavaInst : PLava;
                case MaterialKind.Smoke: return PSmoke;
                case MaterialKind.HeatHaze: return inst ? PHazeInst : PHaze;
                default: return inst ? PLitInst : PLit;
            }
        }

        // ------------------------------------------------------------------ End
        /// <summary>Phones: shows the last 3D picture once more without drawing the scene. False when there is none of this size.</summary>
        public bool ShowAgain()
        {
            if (Camera == null || !_postThisFrame || !_post.Active || !_post.Has(Width, Height)) return false;
            _post.Finish(Lighting, OutWidth, OutHeight, Camera, false, Matrix4x4.Identity, _jitter, _frame, 0f);
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            _gl.Viewport(0, 0, (uint)OutWidth, (uint)OutHeight);
            _gl.DepthMask(true); _gl.Disable(EnableCap.Blend); _gl.Enable(EnableCap.CullFace); _gl.CullFace(TriangleFace.Back);
            _gl.ActiveTexture(TextureUnit.Texture0); _gl.BindVertexArray(0);
            return true;
        }

        public void End()
        {
            if (Camera == null) return;
            _endWatch.Restart();
            FrameTimes.Mark(FrameTimes.Part.World);
            _lastMat = null; _lastProg = -1; _cullState = -1;
            Particles.UpdateInternal(_dt, Camera, Lighting);
            UpdateFrameLight();
            UpdateBounce();

            _postThisFrame = _post.Configure(Width, Height, Settings);
            UpdateFrameCamera();
            if (_shadowsThisFrame) RenderShadowPass();
            RenderSkyVisibility();

            UpdateClouds();

            // bind global textures for this frame
            if (_shadowsThisFrame) _shadow.Bind(UnitShadow);
            else { _gl.ActiveTexture(TextureUnit.Texture0 + UnitShadow); _gl.BindTexture(TextureTarget.Texture2DArray, _dummyShadowTex); }
            BindRawShadow();
            if (_domeThisFrame) _clouds3D.Bind(UnitClouds); else _clouds.Bind(UnitClouds);
            _waterNormal.Bind(UnitWaterNormal);
            if (_visThisFrame) _vis.Bind(UnitSkyVis0, UnitSkyVis1);
            if (_atmo != null) { _gl.ActiveTexture(TextureUnit.Texture0 + UnitSkyLut); _gl.BindTexture(TextureTarget.Texture2D, _atmo.Texture); }

            FrameTimes.Mark(FrameTimes.Part.Shadows);
            if (_postThisFrame) _post.BeginScene(true);
            else { _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0); _gl.Viewport(0, 0, (uint)OutWidth, (uint)OutHeight); }
            _gl.DepthMask(true);
            _gl.ClearColor(0f, 0f, 0f, 1f);
            _gl.Clear(_postThisFrame ? (ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit) : ClearBufferMask.DepthBufferBit);
            _gl.Enable(EnableCap.DepthTest);
            _gl.DepthFunc(DepthFunction.Lequal);
            _gl.Disable(EnableCap.Blend);
            _sceneCopyThisFrame = false;

            _opaque.Sort(_sortOpaque);
            for (int i = 0; i < _opaque.Count; i++) if (_opaque[i].Visible) Execute(_opaque[i]);

            SetAlphaToCoverage(false);
            if (_temporal) _post.BeginScene();
            FrameTimes.Mark(FrameTimes.Part.Opaque);

            DrawSky();
            FrameTimes.Mark(FrameTimes.Part.Sky);

            if (_transparent.Count > 0)
            {
                bool hasWater = false;
                for (int i = 0; i < _transparent.Count; i++) if (_transparent[i].Mat.Kind == MaterialKind.Water || _transparent[i].Mat.Kind == MaterialKind.HeatHaze || _transparent[i].Mat.Kind == MaterialKind.Smoke) { hasWater = true; break; }
                if (hasWater && _postThisFrame && SceneCopy)
                {
                    RenderTarget copy;
                    if (_post.CopySceneForRefraction(out copy))
                    {
                        _sceneCopyThisFrame = true;
                        copy.BindColor(UnitSceneColor);
                        copy.BindDepth(UnitSceneDepth);
                    }
                }
                _transparent.Sort(_sortTransparent);
                _gl.Enable(EnableCap.Blend);
                _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
                _gl.DepthMask(false);
                _lastMat = null; _lastProg = -1;
                int birdPrepassEnd = 0;
                for (int i = 0; i < _transparent.Count; i++)
                {
                    // Translucent birds (ghost ability, ghost skins): layered feather cards would add up to an opaque clump, so a run of
                    // bird parts lays down its depth first and only the front layer is blended.
                    if (i >= birdPrepassEnd && _transparent[i].Mat.Kind == MaterialKind.Bird)
                    {
                        birdPrepassEnd = i;
                        _gl.ColorMask(false, false, false, false);
                        _gl.DepthMask(true);
                        while (birdPrepassEnd < _transparent.Count && _transparent[birdPrepassEnd].Mat.Kind == MaterialKind.Bird) Execute(_transparent[birdPrepassEnd++]);
                        _gl.ColorMask(true, true, true, true);
                        _gl.DepthMask(false);
                    }
                    Execute(_transparent[i]);
                }
                _gl.DepthMask(true);
                _gl.Disable(EnableCap.Blend);
            }

            SetAlphaToCoverage(false);
            FrameTimes.Mark(FrameTimes.Part.Water);

            // Extreme: soft particles need the opaque depth as a texture (copy it unless the water pass already did)
            _softDepthThisFrame = false;
            if (_postThisFrame && Settings.EffectsQuality >= 4)
            {
                RenderTarget copy = null;
                if (_sceneCopyThisFrame || _post.CopySceneForRefraction(out copy))
                {
                    if (!_sceneCopyThisFrame && copy != null) { copy.BindColor(UnitSceneColor); copy.BindDepth(UnitSceneDepth); }
                    _softDepthThisFrame = true;
                }
            }
            int pdc = Particles.RenderInternal(_gl, _particleShader, this);
            DrawCalls += pdc;
            FrameTimes.Mark(FrameTimes.Part.Effects);

            if (_postThisFrame)
            {
                bool air = _temporal && _airShader != null && _shadowsThisFrame && Lighting.LightShafts > 0f;
                Matrix4x4 inv;
                Matrix4x4.Invert(_curVP, out inv);
                if (air)
                {
                    _post.BeginAir();
                    _airShader.Use();
                    SetCommon(_airShader);
                    _airShader.Set("uInvViewProj", inv);
                    _airShader.Set("uShafts", Lighting.LightShafts * (Settings.EffectsQuality >= 4 ? 0.07f + 0.93f * _mist : 0.25f + 0.75f * _mist)); // clear midday air shows no beams
                    _airShader.Set("uFrame", (float)(_frame % 64));
                    _airShader.Set("uSteps", Settings.EffectsQuality >= 4 ? 24 : 14);
                    _gl.BindVertexArray(_emptyVao);
                    _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
                }
                _post.Night = _night;
                _post.Finish(Lighting, OutWidth, OutHeight, Camera, air, inv * _prevVP, _jitter, _frame, _dt);
                DrawCalls += 3 + _post.BloomLevels * 2 + (_temporal ? 4 : 0);
            }
            _prevVP = _curVP; _lastTime = Time;
            // leave a clean state for the UI
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            _gl.Viewport(0, 0, (uint)OutWidth, (uint)OutHeight);
            _gl.DepthMask(true);
            _gl.Disable(EnableCap.Blend);
            _gl.Enable(EnableCap.CullFace);
            _gl.CullFace(TriangleFace.Back);
            _gl.ActiveTexture(TextureUnit.Texture0);
            _gl.BindVertexArray(0);
            _endWatch.Stop();
            FrameTimes.Mark(FrameTimes.Part.Final);
            LastEndMs = (float)_endWatch.Elapsed.TotalMilliseconds;
        }

        // ------------------------------------------------------------------ shadows
        void RenderShadowPass()
        {
            _shadow.Update(Camera, Lighting.SunDirection);
            _gl.Enable(EnableCap.DepthTest);
            _gl.DepthFunc(DepthFunction.Lequal);
            _gl.DepthMask(true);
            _gl.Disable(EnableCap.Blend);
            _gl.Enable(EnableCap.PolygonOffsetFill);
            _gl.PolygonOffset(1.6f, 4f);
            var windParams = new Vector3(Lighting.WindDirection, Lighting.WindStrength);
            for (int c = 0; c < _shadow.Cascades; c++)
            {
                _shadow.BeginCascade(c);
                Prog current = null;
                Material lastMat = null;
                int cull = -1;
                for (int i = 0; i < _opaque.Count; i++)
                {
                    var cmd = _opaque[i];
                    var m = cmd.Mat;
                    if (!m.CastShadows || m.Kind == MaterialKind.Unlit || m.Kind == MaterialKind.Water || m.Kind == MaterialKind.Lava) continue;
                    if (c > 0 && m.Kind == MaterialKind.Foliage && cmd.ItemRadius < 1.2f) continue; // grass/small plants only in the first cascade
                    if (!_shadow.SphereInCascade(c, cmd.Center, cmd.Radius)) continue;
                    bool bird = m.Kind == MaterialKind.Bird;
                    bool alpha = !bird && m.AlphaCutoff > 0f && m.Albedo != null;
                    bool inst = cmd.Instances != null;
                    // feather cut-outs are only resolvable in the first cascade; further out the card quads are smaller than a texel
                    var p = _shadowProgs[(bird && c == 0 ? 4 : alpha ? 2 : 0) + (inst ? 1 : 0)];
                    if (p != current)
                    {
                        current = p;
                        p.S.Use();
                        if (p.ShadowCascadeSet != c || p.FrameSet != _frame)
                        {
                            p.S.Set("uLightViewProj", _shadow.ViewProj[c]);
                            p.S.Set("uTime", Time);
                            p.S.Set("uWindParams", windParams);
                            p.ShadowCascadeSet = c; p.FrameSet = _frame;
                        }
                        lastMat = null;
                    }
                    if (m != lastMat)
                    {
                        p.S.Set("uWind", m.Wind);
                        if (alpha)
                        {
                            m.Albedo.Bind(UnitAlbedo);
                            p.S.Set("uAlphaCutoff", m.AlphaCutoff);
                            p.S.Set("uUVScale", m.UVScale);
                            p.S.Set("uTintAlpha", m.Tint.W);
                        }
                        lastMat = m;
                    }
                    int wantCull = (m.DoubleSided || m.Kind == MaterialKind.Foliage || bird) ? 0 : 1;
                    if (wantCull != cull) { if (wantCull == 1) _gl.Enable(EnableCap.CullFace); else _gl.Disable(EnableCap.CullFace); cull = wantCull; }
                    if (inst)
                    {
                        cmd.Mesh.DrawInstanced(cmd.Instances, cmd.InstanceCount);
                        Triangles += cmd.Mesh.IndexCount / 3 * cmd.InstanceCount;
                    }
                    else
                    {
                        SetModel(p, ref cmd.World);
                        cmd.Mesh.Draw();
                        Triangles += cmd.Mesh.IndexCount / 3;
                    }
                    ShadowDrawCalls++;
                }
            }
            _gl.Disable(EnableCap.PolygonOffsetFill);
            _gl.Enable(EnableCap.CullFace);
            DrawCalls += ShadowDrawCalls;
        }

        unsafe void SetModel(Prog p, ref Matrix4x4 m)
        {
            if (p.LocModel < 0) return;
            fixed (Matrix4x4* ptr = &m) _gl.UniformMatrix4(p.LocModel, 1, false, (float*)ptr);
        }

        unsafe void SetPrevModel(Prog p, ref Matrix4x4 m)
        {
            if (p.LocPrevModel < 0) return;
            fixed (Matrix4x4* ptr = &m) _gl.UniformMatrix4(p.LocPrevModel, 1, false, (float*)ptr);
        }

        // ------------------------------------------------------------------ main pass
        void SetCommon(ShaderProgram s)
        {
            var L = Lighting;
            s.Set("uView", Camera.View);
            s.Set("uProj", _projJittered);
            s.Set("uCurVP", _curVP); s.Set("uPrevVP", _prevVP); s.Set("uPrevTime", _lastTime);
            s.Set("uTemporal", _temporal ? 1 : 0); s.Set("uFrameIndex", (float)(_frame % 1024));
            s.Set("uPhysSky", _phys); s.Set("uHazeTint", L.HazeTint); s.Set("uAmbientSide", _ambSide);
            s.Set("uHasSkyVis", _visThisFrame ? 1 : 0);
            if (_visThisFrame) { s.Set("uVisOrigin", _vis.Origin); s.Set("uVisExtent", SkyVisibility.Extent); }
            s.Set("uCameraPos", Camera.Position);
            s.Set("uCamPosV", Camera.Position);
            s.Set("uCamForward", Camera.Forward);
            Vector3 sun = L.SunDirection.LengthSquared() > 1e-8f ? Vector3.Normalize(L.SunDirection) : Vector3.UnitY;
            s.Set("uSunDir", sun);
            s.Set("uSunColor", _sunLight);
            s.Set("uSunTint", _sunTint);
            s.Set("uSkyZenith", ToLinear(L.SkyZenith));
            s.Set("uSkyHorizon", ToLinear(L.SkyHorizon));
            s.Set("uAmbientSky", _ambUp);
            s.Set("uAmbientGround", _ambGround);
            s.Set("uBounce", _bounce);
            s.Set("uFogColor", ToLinear(L.FogColor));
            s.Set("uFogParams", AirParams());
            s.Set("uFarDistance", Camera.DrawFar); s.Set("uFadeDistance", Camera.Far); s.Set("uBackdrop", 1);
            s.Set("uFocus", new Vector4(FocusPosition, FocusRadius));
            s.Set("uTime", Time);
            s.Set("uExposure", L.Exposure * (1f + 1.6f * _night));
            s.Set("uDirectOut", _postThisFrame && _post.Hdr ? 0 : 1);
            s.Set("uNight", _night); s.Set("uMoonDir", _moonDir); s.Set("uSkyTurn", L.TimeOfDay * 6.2831853f);
            s.Set("uStars", _night * _night);
            s.Set("uCloudParams", new Vector4(_cloudOffset, L.CloudCoverage, L.CloudOpacity));
            s.Set("uWindParams", new Vector3(L.WindDirection, L.WindStrength));
            s.Set("uCloudDome", _domeThisFrame ? 1 : 0);
            if (_domeThisFrame) s.Set("uCloudShift", _clouds3D.Shift(_cloudOffset * CloudDome.DriftScale));
            s.Set("uHasSea", _sea ? 1 : 0); s.Set("uFarSea", _farSea);
            s.Set("uGlowCount", _glows);
            if (_glows > 0) { s.Set("uGlowPos", _glowPos, 8); s.Set("uGlowColor", _glowCol, 8); }
            s.Set("uMipBias", !_temporal ? 0f : Settings.EffectsQuality >= 4 ? -1f : -0.8f);
            s.Set("uCloudDetail", Settings.EffectsQuality >= 4 ? 2 : Settings.EffectsQuality >= 3 ? 1 : 0);
            s.Set("uDetail", DetailLevel(Settings));
            s.Set("uSoftParticles", _softDepthThisFrame ? 1 : 0);
            // shadows
            if (_shadowsThisFrame)
            {
                s.Set("uShadowCount", _shadow.Cascades);
                s.Set("uShadowMatrix", _shadow.ViewProj, _shadow.Cascades);
                s.Set("uCascadeFar", _shadow.CascadeFar);
                s.Set("uShadowTexel", _shadow.TexelWorld);
                s.Set("uShadowTaps", _shadow.PcfTaps);
                s.Set("uShadowMapSize", (float)_shadow.Size);
            }
            else s.Set("uShadowCount", 0);
            s.Set("uHasSceneCopy", _sceneCopyThisFrame ? 1 : 0);
            s.Set("uScreenSize", new Vector2(Width, Height));
            s.Set("uNearFar", new Vector2(Camera.Near, Camera.DrawFar));
            s.Set("uHasIceTex", _hasIceTex ? 1 : 0);
        }

        internal void SetParticleUniforms(ShaderProgram s) { SetCommon(s); _lastProg = -1; }

        /// <summary>Extreme: the shadow array bound a second time without depth comparison (GL 3.3 sampler object) for the PCSS blocker search.</summary>
        void BindRawShadow()
        {
            if (_rawShadowSampler == 0)
            {
                _rawShadowSampler = _gl.GenSampler();
                _gl.SamplerParameter(_rawShadowSampler, SamplerParameterI.CompareMode, (int)GLEnum.None);
                _gl.SamplerParameter(_rawShadowSampler, SamplerParameterI.MinFilter, (int)GLEnum.Nearest);
                _gl.SamplerParameter(_rawShadowSampler, SamplerParameterI.MagFilter, (int)GLEnum.Nearest);
                _gl.SamplerParameter(_rawShadowSampler, SamplerParameterI.WrapS, (int)GLEnum.ClampToEdge);
                _gl.SamplerParameter(_rawShadowSampler, SamplerParameterI.WrapT, (int)GLEnum.ClampToEdge);
            }
            _gl.ActiveTexture(TextureUnit.Texture0 + UnitShadowRaw);
            _gl.BindTexture(TextureTarget.Texture2DArray, _shadowsThisFrame ? _shadow.Handle : _dummyShadowTex);
            _gl.BindSampler((uint)UnitShadowRaw, _rawShadowSampler);
            _gl.ActiveTexture(TextureUnit.Texture0);
        }

        static Vector3 ToLinear(Vector3 c)
        {
            return new Vector3((float)Math.Pow(Math.Max(c.X, 0), 2.2), (float)Math.Pow(Math.Max(c.Y, 0), 2.2), (float)Math.Pow(Math.Max(c.Z, 0), 2.2));
        }

        static float Smooth(float e0, float e1, float x) { float k = (x - e0) / (e1 - e0); k = k < 0 ? 0 : k > 1 ? 1 : k; return k * k * (3 - 2 * k); }

        void DrawSky()
        {
            _gl.DepthMask(false);
            _gl.DepthFunc(DepthFunction.Lequal);
            _gl.Disable(EnableCap.CullFace);
            _sky.Use();
            Matrix4x4 vp = Camera.View * Camera.Projection, inv;
            Matrix4x4.Invert(vp, out inv);
            _sky.Set("uInvViewProj", inv);
            SetCommon(_sky);
            _gl.BindVertexArray(_emptyVao);
            _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
            DrawCalls++;
            _gl.DepthMask(true);
            _gl.Enable(EnableCap.CullFace);
            _cullState = 1;
            _lastProg = -1;
        }

        void Execute(DrawCmd cmd)
        {
            var m = cmd.Mat;
            int pid = ProgramFor(m, cmd.Mesh, cmd.Instances != null);
            var p = _progs[pid];
            var s = p.S;
            if (pid != _lastProg)
            {
                s.Use();
                _lastProg = pid;
                _lastMat = null;
                if (p.FrameSet != _frame || m.Kind == MaterialKind.Water) { SetCommon(s); p.FrameSet = _frame; }
            }
            if (m != _lastMat)
            {
                ApplyMaterial(s, m);
                _lastMat = m;
            }
            if (m.Kind == MaterialKind.Water) s.Set("uWaterLevel", cmd.Center.Y);
            s.Set("uBackdrop", cmd.Backdrop ? 1 : 0);
            s.Set("uFadeCore", m.Kind == MaterialKind.Foliage ? 0f : m.Kind == MaterialKind.Lit ? cmd.Mesh.FadeCore : -1f);
            if (cmd.Instances != null)
            {
                cmd.Mesh.DrawInstanced(cmd.Instances, cmd.InstanceCount);
                Triangles += cmd.Mesh.IndexCount / 3 * cmd.InstanceCount;
            }
            else
            {
                SetModel(p, ref cmd.World);
                SetPrevModel(p, ref cmd.PrevWorld);
                cmd.Mesh.Draw();
                Triangles += cmd.Mesh.IndexCount / 3;
            }
            DrawCalls++;
        }

        bool _a2cOn;
        /// <summary>Feather edges at MSAA quality: the fragment alpha selects the covered samples (GL 3.3 core).</summary>
        void SetAlphaToCoverage(bool on)
        {
            if (on == _a2cOn) return;
            _a2cOn = on;
            if (on) _gl.Enable(EnableCap.SampleAlphaToCoverage); else _gl.Disable(EnableCap.SampleAlphaToCoverage);
        }

        void ApplyMaterial(ShaderProgram s, Material m)
        {
            s.Set("uTint", m.Tint);
            s.Set("uRoughness", m.Roughness);
            s.Set("uMetallic", m.Metallic);
            s.Set("uAlphaCutoff", m.AlphaCutoff);
            s.Set("uWind", m.Wind);
            s.Set("uUVScale", m.UVScale);
            s.Set("uEmissive", m.Emissive);
            s.Set("uFlow", m.Kind == MaterialKind.Lava ? m.FlowSpeed : m.UVFlow);
            if (m.Kind == MaterialKind.Smoke)
            {
                s.Set("uSmoke", new Vector4(m.SmokeHeight, m.SmokeDrift, Math.Max(1f, m.SmokePeriod), 0f));
                s.Set("uSmokeR", m.SmokeRadius); s.Set("uSmokeWind", new Vector3(Lighting.WindDirection, Lighting.WindStrength));
                s.Set("uSmokeTint", new Vector3(m.Tint.X, m.Tint.Y, m.Tint.Z)); s.Set("uSmokeGlow", 1f / Math.Max(0.5f, m.SmokeGlowHeight));
            }
            s.Set("uOpacity", m.Opacity);
            s.Set("uFrozen", m.Frozen);
            s.Set("uFoliage", m.Kind == MaterialKind.Foliage ? 1 : 0);
            s.Set("uRim", m.Rim);
            s.Set("uSparkle", m.Sparkle);
            s.Set("uAO", m.AO);
            s.Set("uVertexAO", m.VertexAO ? 1 : 0);
            s.Set("uNormalStrength", m.NormalStrength);
            s.Set("uTranslucency", m.Kind == MaterialKind.Foliage ? m.Translucency : 0f);
            if (m.Kind == MaterialKind.Bird)
            {
                bool a2c = _postThisFrame && _post.Samples >= 2 && m.Opacity >= 0.999f;
                s.Set("uAlphaToCoverage", a2c ? 1 : 0);
                s.Set("uHasPattern", m.Albedo != null ? 1 : 0);
                s.Set("uPatternScale", m.PatternScale);
                SetAlphaToCoverage(a2c);
            }
            else SetAlphaToCoverage(false);
            bool hasNormal = m.Kind != MaterialKind.Bird && m.Normal != null && Settings.EffectsQuality > 0;
            s.Set("uHasNormalMap", hasNormal ? 1 : 0);
            if (m.Kind == MaterialKind.Water)
            {
                (m.Albedo ?? _iceAlbedo ?? _assets.White).Bind(UnitAlbedo);
                (m.Normal ?? _iceNormal ?? _assets.FlatNormal).Bind(UnitNormal);
                s.Set("uWaves", m.Waves); s.Set("uWaterScatter", m.WaterScatter); s.Set("uWaterAbsorb", m.WaterAbsorb);
                s.Set("uSeaWind", new Vector3(Lighting.WindDirection, Lighting.WindStrength));
                s.Set("uHasIceTex", (m.Albedo != null || _hasIceTex) ? 1 : 0);
            }
            else
            {
                (m.Albedo ?? _assets.White).Bind(UnitAlbedo);
                if (hasNormal) m.Normal.Bind(UnitNormal);
                if (m.Kind == MaterialKind.Lit || m.Kind == MaterialKind.Foliage)
                {
                    bool orm = m.Orm != null && Settings.EffectsQuality > 0, trans = m.Transmission != null && m.Kind == MaterialKind.Foliage;
                    s.Set("uHasOrm", orm ? 1 : 0); s.Set("uHasTrans", trans ? 1 : 0); s.Set("uParallax", m.Parallax);
                    if (orm) m.Orm.Bind(UnitOrm);
                    if (trans) m.Transmission.Bind(UnitTrans);
                }
            }
            if (m.Kind == MaterialKind.Terrain)
            {
                m.Packed.Bind(UnitTerrainA, UnitTerrainB);
                s.Set("uLayerCount", m.Packed.Layers);
                s.Set("uSnowLayer", m.SnowLayer);
                for (int i = 0; i < TerrainTextures.MaxLayers; i++)
                {
                    _layerUV[i] = m.LayerUVScale != null && i < m.LayerUVScale.Length ? m.LayerUVScale[i] : 0.1f;
                    _layerRelief[i] = m.LayerRelief != null ? (i < m.LayerRelief.Length ? m.LayerRelief[i] : 0f)
                        : m.LayerOrms != null && i < m.LayerOrms.Length && m.LayerOrms[i] != null ? 0.04f : 0f;
                }
                for (int i = 0; i < TerrainTextures.MaxLayers; i++) _layerKind[i] = m.LayerKind != null && i < m.LayerKind.Length ? m.LayerKind[i] : i == m.SnowLayer ? 4f : 0f;
                s.Set("uLayerKind", _layerKind, TerrainTextures.MaxLayers);
                s.Set("uLayerUV", _layerUV, TerrainTextures.MaxLayers);
                s.Set("uLayerRelief", _layerRelief, TerrainTextures.MaxLayers);
                s.Set("uWaterCount", _waterBodies);
                s.Set("uWaterBody", _waterBody, 4);
            }
            int wantCull = (m.DoubleSided || m.Kind == MaterialKind.Foliage || m.Kind == MaterialKind.Water || m.Kind == MaterialKind.Bird || m.Kind == MaterialKind.HeatHaze || m.Kind == MaterialKind.Smoke) ? 0 : 1;
            if (wantCull != _cullState)
            {
                if (wantCull == 1) _gl.Enable(EnableCap.CullFace); else _gl.Disable(EnableCap.CullFace);
                _cullState = wantCull;
            }
        }

        /// <summary>One-line stats for debug overlays (allocates a string - call at most a few times per second).</summary>
        public string StatsText()
        {
            return "draws " + DrawCalls + " (shadow " + ShadowDrawCalls + ")  tris " + (Triangles / 1000) + "k  end " + LastEndMs.ToString("0.0") + "ms  particles " + Particles.ActiveCount
                + (PostProcessingActive ? "  post" + (_post.Hdr ? " HDR" : " LDR") + (_post.Samples > 0 ? " MSAA" + _post.Samples : "") + (_post.Fxaa ? " FXAA" : "") + (_post.Temporal ? " TAA+GI" : "") : "  direct")
                + (ShadowsEnabled ? "  shadows " + _shadow.Cascades + "x" + _shadow.Size : "");
        }

        void DisposeShaders()
        {
            foreach (var p in _progs) if (p != null) p.S.Dispose();
            foreach (var p in _shadowProgs) if (p != null) p.S.Dispose();
            foreach (var p in _cover) if (p != null) p.S.Dispose();
            foreach (var s in new[] { _sky, _airShader, _visShader, _cloudShader, _particleShader }) if (s != null) s.Dispose();
            Array.Clear(_progs, 0, _progs.Length);
            _sky = _airShader = _visShader = _cloudShader = _particleShader = null;
        }

        public void Dispose()
        {
            DisposeShaders();
            if (_packShader != null) _packShader.Dispose();
            if (_atmo != null) _atmo.Dispose();
            if (_vis != null) _vis.Dispose();
            if (_clouds3D != null) _clouds3D.Dispose();
            foreach (var p in _packed) p.Dispose();
            if (_shadow != null) _shadow.Dispose();
            if (_post != null) _post.Dispose();
            Particles.DisposeInternal();
            if (_dummyShadowTex != 0) { _gl.DeleteTexture(_dummyShadowTex); _dummyShadowTex = 0; }
        }
    }
}
