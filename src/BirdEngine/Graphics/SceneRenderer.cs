using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using BirdEngine.Assets;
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
            public Matrix4x4 World;
            public Matrix4x4[] Instances;
            public int InstanceCount;
            public Vector3 Center;
            public float Radius;
            public float ItemRadius;
            public float DistSq;
            public bool Visible;
            public long Key;
        }

        sealed class Prog
        {
            public ShaderProgram S;
            public int Id;
            public long FrameSet = -1;
            public int LocModel = -1;
            public int ShadowCascadeSet = -1;
        }

        // program ids (draw order of the opaque pass)
        const int PLitInst = 0, PLit = 1, PUnlitInst = 2, PUnlit = 3, PTerrainInst = 4, PTerrain = 5, PWaterInst = 6, PWater = 7, PBirdInst = 8, PBird = 9, ProgCount = 10;
        const int UnitAlbedo = 0, UnitNormal = 1, UnitOrm = 2, UnitTrans = 3, UnitTerrainA = 6, UnitTerrainB = 7, UnitShadow = 10, UnitSceneColor = 11, UnitSceneDepth = 12, UnitClouds = 13, UnitWaterNormal = 14, UnitShadowRaw = 15;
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
        /// <summary>Density factor for optional detail (grass, small props, ambient particles): 0.4 low, 0.7 medium, 1 high.</summary>
        public float DetailDensity { get { return Settings.EffectsQuality <= 0 ? 0.4f : Settings.EffectsQuality == 1 ? 0.7f : Settings.EffectsQuality == 2 ? 1f : 1f; } }
        /// <summary>Generation-time multiplier for grass/detail instance counts (world builds this many times more detail instances; DetailDensity stays a 0..1 fraction): 1, Super 1.5.</summary>
        public float DetailSpawnScale { get { return Settings == null ? 1f : Settings.EffectsQuality >= 4 ? 2.2f : Settings.EffectsQuality >= 3 ? 1.5f : 1f; } }
        /// <summary>Suggested max distance for small detail (grass, pebbles, flowers) in metres.</summary>
        public float DetailDistance { get { return Settings.EffectsQuality <= 0 ? 45f : Settings.EffectsQuality == 1 ? 75f : Settings.EffectsQuality == 2 ? 110f : Settings.EffectsQuality == 3 ? 170f : 260f; } }
        /// <summary>Multiplier for world LOD switch distances: 0.75 (Low) .. 1 (Medium/High) .. 1.25 (Ultra) .. 1.6 (Super). World code multiplies its LOD distances by this.</summary>
        public float LodDistanceScale { get { var s = Settings; if (s == null) return 1f; return s.EffectsQuality >= 4 ? 2.6f : s.EffectsQuality >= 3 ? 1.6f : s.ShadowQuality >= 3 ? 1.25f : s.EffectsQuality <= 0 ? 0.75f : 1f; } }
        /// <summary>True on the Super preset (EffectsQuality 3): the world may use its highest-detail model tier.</summary>
        public bool SuperDetail { get { return Settings != null && Settings.EffectsQuality >= 3; } }

        public SceneRenderer(GL gl, AssetManager assets, GraphicsSettings settings)
        {
            _gl = gl; _assets = assets; Settings = settings;
            _assets.TextureQuality = settings.TextureQuality;
            _emptyVao = gl.GenVertexArray();
            CompileShaders();
            _shadow = new ShadowMap(gl);
            _shadow.Configure(settings.ShadowQuality);
            _post = new PostProcess(gl, assets, _emptyVao);
            CreateDummyShadow();
            LoadEnvironmentTextures();
            Particles.Configure(settings.EffectsQuality);
        }

        void CompileShaders()
        {
            const string V = "shaders/lit.vert", F = "shaders/lit.frag";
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
            _shadowProgs[0] = MakeShadow("shadow", false, false);
            _shadowProgs[1] = MakeShadow("shadow_inst", true, false);
            _shadowProgs[2] = MakeShadow("shadow_alpha", false, true);
            _shadowProgs[3] = MakeShadow("shadow_alpha_inst", true, true);
            _shadowProgs[4] = MakeShadow("shadow_bird", false, false, true);
            _shadowProgs[5] = MakeShadow("shadow_bird_inst", true, false, true);
            _sky = ShaderLibrary.Create(_gl, _assets, "sky", "shaders/sky.vert", "shaders/sky.frag");
            _sky.Use(); _sky.Set("uClouds", UnitClouds);
            _particleShader = ShaderLibrary.Create(_gl, _assets, "particles", "shaders/particle.vert", "shaders/particle.frag");
            _particleShader.Use(); _particleShader.Set("uSceneDepth", UnitSceneDepth);
        }

        void Make(int id, string name, string v, string f, params string[] defines)
        {
            var s = ShaderLibrary.Create(_gl, _assets, name, v, f, defines);
            s.Use();
            s.Set("uAlbedo", UnitAlbedo); s.Set("uNormalMap", UnitNormal);
            s.Set("uOrm", UnitOrm); s.Set("uTransMap", UnitTrans); s.Set("uTerrainA", UnitTerrainA); s.Set("uTerrainB", UnitTerrainB);
            s.Set("uShadowMap", UnitShadow); s.Set("uSceneColor", UnitSceneColor); s.Set("uSceneDepth", UnitSceneDepth);
            s.Set("uClouds", UnitClouds); s.Set("uWaterNormal", UnitWaterNormal); s.Set("uShadowRaw", UnitShadowRaw);
            _progs[id] = new Prog { S = s, Id = id, LocModel = s.Loc("uModel") };
        }

        Prog MakeShadow(string name, bool inst, bool alpha, bool bird = false)
        {
            var defs = new List<string>();
            if (inst) defs.Add("INSTANCED");
            if (alpha) defs.Add("ALPHA_TEST");
            if (bird) defs.Add("BIRD");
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
            _assets.TextureQuality = settings.TextureQuality;
            _shadow.Configure(settings.ShadowQuality);
            Particles.Configure(settings.EffectsQuality);
            _post.Configure(Width, Height, settings);
        }

        public void Resize(int w, int h) { Width = w; Height = h; }

        public void Begin(Camera camera, Lighting lighting, float time)
        {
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
            camera.UpdateFrustum();
            _opaque.Clear(); _transparent.Clear();
            _groundSum = Vector3.Zero; _groundWeight = 0f; _waterBodies = 0;
            DrawCalls = 0; Triangles = 0; ShadowDrawCalls = 0;
            _shadowsThisFrame = _shadow.Valid && Lighting.SunDirection.Y > 0.02f && Lighting.SunIntensity > 0.05f;
            _cloudOffset += Lighting.CloudSpeed * dt;
            if (_cloudOffset.X > 1000f || _cloudOffset.Y > 1000f) _cloudOffset = Vector2.Zero;
        }

        static float MaxScale(ref Matrix4x4 m)
        {
            float a = m.M11 * m.M11 + m.M12 * m.M12 + m.M13 * m.M13;
            float b = m.M21 * m.M21 + m.M22 * m.M22 + m.M23 * m.M23;
            float c = m.M31 * m.M31 + m.M32 * m.M32 + m.M33 * m.M33;
            return (float)Math.Sqrt(Math.Max(a, Math.Max(b, c)));
        }

        readonly float[] _layerUV = new float[TerrainTextures.MaxLayers], _layerRelief = new float[TerrainTextures.MaxLayers];
        readonly Vector4[] _waterBody = new Vector4[4];
        readonly float[] _waterDist = new float[4];
        int _waterBodies;
        ShaderProgram _packShader;
        readonly List<TerrainTextures> _packed = new List<TerrainTextures>();

        void PackTerrain(Material m)
        {
            if (_packShader == null) _packShader = ShaderLibrary.Create(_gl, _assets, "terrain_pack", "shaders/post.vert", "shaders/terrain_pack.frag");
            int size = Settings.TextureQuality <= 0 ? 512 : Settings.TextureQuality >= 3 && Environment.Is64BitProcess ? 2048 : 1024;
            m.Packed = new TerrainTextures(_gl, _packShader, _emptyVao, m, _assets.White, _assets.FlatNormal, size);
            _packed.Add(m.Packed);
            _gl.Viewport(0, 0, (uint)Math.Max(1, Width), (uint)Math.Max(1, Height));
        }

        /// <summary>Remembers the four water surfaces nearest to the camera (terrain gets wet shores there).</summary>
        void AddWaterBody(Vector3 c, float r)
        {
            float d = Math.Max(0f, Vector3.Distance(c, Camera.Position) - r);
            int slot = _waterBodies < 4 ? _waterBodies++ : -1;
            if (slot < 0) { int far = 0; for (int i = 1; i < 4; i++) if (_waterDist[i] > _waterDist[far]) far = i; if (_waterDist[far] > d) slot = far; }
            if (slot < 0) return;
            _waterDist[slot] = d; _waterBody[slot] = new Vector4(c.X, c.Z, r, c.Y);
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
            _bounce = Lighting.SunColor * _groundAlbedo * (Lighting.SunIntensity * (0.15f + 0.85f * Math.Max(sunY, 0f)) * Lighting.BounceStrength);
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
                if (mat.Packed == null) PackTerrain(mat);
                if (inst == null) AddGround(mesh, mat, c, r);
            }
            else if (mat.Kind == MaterialKind.Water && inst == null && mat.Frozen < 0.5f) AddWaterBody(c, r);
            float d2 = Vector3.DistanceSquared(c, Camera.Position);
            float maxD = Camera.Far + r;
            if (d2 > maxD * maxD) return;
            bool visible = !mat.ShadowOnly && Camera.SphereVisible(c, r + 0.25f);
            bool transparent = mat.Kind == MaterialKind.Water || mat.Opacity < 0.999f;
            if (!visible)
            {
                if (transparent || !_shadowsThisFrame || !mat.CastShadows || mat.Kind == MaterialKind.Unlit) return;
                float sd = _shadow.MaxDistance + r + 40f;
                if (d2 > sd * sd) return;
            }
            var cmd = new DrawCmd { Mesh = mesh, Mat = mat, World = world, Instances = inst, InstanceCount = count, Center = c, Radius = r, ItemRadius = itemRadius, DistSq = d2, Visible = visible };
            int prog = ProgramFor(mat, inst != null);
            float dist = (float)Math.Sqrt(d2);
            long bucket = Math.Min(255, (long)(Math.Log(1.0 + dist) * 24.0));
            cmd.Key = ((long)prog << 56) | (bucket << 40) | (uint)mat.GetRenderId();
            if (transparent) _transparent.Add(cmd); else _opaque.Add(cmd);
        }

        static int ProgramFor(Material m, bool inst)
        {
            switch (m.Kind)
            {
                case MaterialKind.Terrain: return inst ? PTerrainInst : PTerrain;
                case MaterialKind.Water: return inst ? PWaterInst : PWater;
                case MaterialKind.Unlit: return inst ? PUnlitInst : PUnlit;
                case MaterialKind.Bird: return inst ? PBirdInst : PBird;
                default: return inst ? PLitInst : PLit;
            }
        }

        // ------------------------------------------------------------------ End
        public void End()
        {
            if (Camera == null) return;
            _endWatch.Restart();
            _lastMat = null; _lastProg = -1; _cullState = -1;
            Particles.UpdateInternal(_dt, Camera, Lighting);
            UpdateBounce();

            _postThisFrame = _post.Configure(Width, Height, Settings);
            if (_shadowsThisFrame) RenderShadowPass();

            // bind global textures for this frame
            if (_shadowsThisFrame) _shadow.Bind(UnitShadow);
            else { _gl.ActiveTexture(TextureUnit.Texture0 + UnitShadow); _gl.BindTexture(TextureTarget.Texture2DArray, _dummyShadowTex); }
            BindRawShadow();
            _clouds.Bind(UnitClouds);
            _waterNormal.Bind(UnitWaterNormal);

            if (_postThisFrame) _post.BeginScene();
            else { _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0); _gl.Viewport(0, 0, (uint)Width, (uint)Height); }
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

            DrawSky();

            if (_transparent.Count > 0)
            {
                bool hasWater = false;
                for (int i = 0; i < _transparent.Count; i++) if (_transparent[i].Mat.Kind == MaterialKind.Water) { hasWater = true; break; }
                if (hasWater && _postThisFrame)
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

            if (_postThisFrame)
            {
                if (MapGradeOverride.HasValue) Lighting.MapGrade = MapGradeOverride.Value;
                _post.Finish(Lighting, Width, Height, Camera);
                DrawCalls += 3 + _post.BloomLevels * 2 + (_post.Ssao ? 2 : 0);
            }
            // leave a clean state for the UI
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            _gl.Viewport(0, 0, (uint)Width, (uint)Height);
            _gl.DepthMask(true);
            _gl.Disable(EnableCap.Blend);
            _gl.Enable(EnableCap.CullFace);
            _gl.CullFace(TriangleFace.Back);
            _gl.ActiveTexture(TextureUnit.Texture0);
            _gl.BindVertexArray(0);
            _endWatch.Stop();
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
                    if (!m.CastShadows || m.Kind == MaterialKind.Unlit || m.Kind == MaterialKind.Water) continue;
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

        // ------------------------------------------------------------------ main pass
        void SetCommon(ShaderProgram s)
        {
            var L = Lighting;
            s.Set("uView", Camera.View);
            s.Set("uProj", Camera.Projection);
            s.Set("uCameraPos", Camera.Position);
            s.Set("uCamForward", Camera.Forward);
            Vector3 sun = L.SunDirection.LengthSquared() > 1e-8f ? Vector3.Normalize(L.SunDirection) : Vector3.UnitY;
            s.Set("uSunDir", sun);
            s.Set("uSunColor", L.SunColor * L.SunIntensity);
            s.Set("uSunTint", L.SunColor);
            s.Set("uSkyZenith", ToLinear(L.SkyZenith));
            s.Set("uSkyHorizon", ToLinear(L.SkyHorizon));
            s.Set("uAmbientSky", L.AmbientSky);
            s.Set("uAmbientGround", L.AmbientGround);
            s.Set("uBounce", _bounce);
            s.Set("uFogColor", ToLinear(L.FogColor));
            s.Set("uFogParams", new Vector4(L.FogDensity, L.FogHeightDensity, L.FogHeightFalloff, L.FogBaseHeight));
            s.Set("uFarDistance", Camera.Far);
            s.Set("uTime", Time);
            s.Set("uExposure", L.Exposure);
            s.Set("uDirectOut", _postThisFrame && _post.Hdr ? 0 : 1);
            s.Set("uNight", Smooth(0.06f, -0.12f, sun.Y));
            s.Set("uStars", Smooth(0.02f, -0.16f, sun.Y));
            s.Set("uCloudParams", new Vector4(_cloudOffset, L.CloudCoverage, L.CloudOpacity));
            s.Set("uWindParams", new Vector3(L.WindDirection, L.WindStrength));
            s.Set("uCloudDetail", Settings.EffectsQuality >= 4 ? 2 : Settings.EffectsQuality >= 3 ? 1 : 0);
            s.Set("uDetail", Settings.EffectsQuality <= 0 ? 0 : Settings.EffectsQuality >= 4 ? 4 : Settings.EffectsQuality >= 3 ? 3 : Settings.EffectsQuality >= 2 || Settings.TextureQuality >= 2 ? 2 : 1);
            s.Set("uAerial", Settings.EffectsQuality >= 4 ? 1 : 0);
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
            s.Set("uNearFar", new Vector2(Camera.Near, Camera.Far));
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
            int pid = ProgramFor(m, cmd.Instances != null);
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
            if (cmd.Instances != null)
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
                s.Set("uLayerUV", _layerUV, TerrainTextures.MaxLayers);
                s.Set("uLayerRelief", _layerRelief, TerrainTextures.MaxLayers);
                s.Set("uWaterCount", _waterBodies);
                s.Set("uWaterBody", _waterBody, 4);
            }
            int wantCull = (m.DoubleSided || m.Kind == MaterialKind.Foliage || m.Kind == MaterialKind.Water || m.Kind == MaterialKind.Bird) ? 0 : 1;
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
                + (PostProcessingActive ? "  post" + (_post.Hdr ? " HDR" : " LDR") + (_post.Samples > 0 ? " MSAA" + _post.Samples : "") + (_post.Fxaa ? " FXAA" : "") + (_post.Ssao ? " SSAO" : "") : "  direct")
                + (ShadowsEnabled ? "  shadows " + _shadow.Cascades + "x" + _shadow.Size : "");
        }

        public void Dispose()
        {
            foreach (var p in _progs) if (p != null) p.S.Dispose();
            foreach (var p in _shadowProgs) if (p != null) p.S.Dispose();
            if (_sky != null) _sky.Dispose();
            if (_packShader != null) _packShader.Dispose();
            foreach (var p in _packed) p.Dispose();
            if (_particleShader != null) _particleShader.Dispose();
            if (_shadow != null) _shadow.Dispose();
            if (_post != null) _post.Dispose();
            Particles.DisposeInternal();
            if (_dummyShadowTex != 0) { _gl.DeleteTexture(_dummyShadowTex); _dummyShadowTex = 0; }
        }
    }
}
