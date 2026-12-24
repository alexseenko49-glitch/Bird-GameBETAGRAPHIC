using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.Graphics;
using Silk.NET.OpenGL;

namespace BirdGame.Content.Cases
{
    /// <summary>Surface of a studio object. Tex = scan set in assets/cases (name without _albedo/_normal/_orm); null = plain.</summary>
    public sealed class StudioMaterial
    {
        public string Tex;
        public Vector3 Tint = Vector3.One, WearTint = new Vector3(0.55f, 0.54f, 0.52f), Emissive;
        /// <summary>Roughness factor of the scan (or the roughness itself is this times 1), metalness, tiles per metre, normal strength.</summary>
        public float Rough = 1f, Metal, Scale = 1.4f, Bump = 1f;
        /// <summary>Edge wear (0 none .. 2 battered) and what appears below; Dirt darkens occluded corners.</summary>
        public float Wear, WearRough = 0.4f, WearMetal = 1f, Dirt = 0.8f;
        /// <summary>Lacquer layer, velvet sheen, glitter, colour saturation of the scan, cut-gem look.</summary>
        public float Coat, Sheen, Glitter, Saturation = 1f, Glass;
        /// <summary>Base colour comes from the vertex colour (accessories, baubles).</summary>
        public bool VertexColor;
        /// <summary>Jack-o'-lantern layer (0 = off).</summary>
        public int Carve;
        /// <summary>Emissive follows the case's inner light (0..1 animated) instead of being constant.</summary>
        public bool Animated;
        /// <summary>Emissive surface looks like glowing coals instead of an even sheet of light.</summary>
        public bool Ember;
    }

    public struct StudioView
    {
        public Vector3 Eye, Target; public float Fov;
        public static StudioView Of(Vector3 eye, Vector3 target, float fov) { return new StudioView { Eye = eye, Target = target, Fov = fov }; }
    }

    /// <summary>
    /// Small stand-alone renderer for product shots (loot cases, icons): own soft box light, HDR, MSAA, alpha output. It does not touch the scene
    /// renderer, so it looks the same in every graphics preset, and costs nothing when it is not used. GL 3.3.
    /// Usage: Clear(); Add(...)...; Render(target, view). Call outside SceneRenderer.Begin/End and UI Begin/End.
    /// </summary>
    public sealed unsafe class StudioRenderer : IDisposable
    {
        struct Item { public Mesh Mesh; public StudioMaterial Mat; public Material Bird; public Matrix4x4 World; public float Glow; }

        readonly Engine _e; readonly GL _gl;
        readonly List<Item> _items = new List<Item>();
        ShaderProgram _s, _depth, _final, _bird; uint _vao;
        RenderTarget _ms, _hdr, _shadow; int _w, _h, _samples = 4;
        readonly Dictionary<string, Texture2D[]> _tex = new Dictionary<string, Texture2D[]>();
        readonly Lighting _light = new Lighting();

        /// <summary>Light from inside a case: colour (linear) and position.</summary>
        public Vector3 Inner, InnerPos;
        /// <summary>Overall light level of the set (1 = normal; dim it for the burst).</summary>
        public float Dim = 1f, Exposure = 1f, Glow = 1f;
        public bool Backdrop; public Vector3 BackColor = new Vector3(0.055f, 0.065f, 0.085f);
        /// <summary>Light burst behind the object: strength 0 = off.</summary>
        public float Burst; public Vector3 BurstColor = new Vector3(1f, 0.8f, 0.5f), BurstPos; public float Time;
        public Vector3 KeyDir = Vector3.Normalize(new Vector3(-0.55f, 0.95f, 0.62f)), KeyColor = new Vector3(1f, 0.94f, 0.86f) * 2.3f;

        public StudioRenderer(Engine e) { _e = e; _gl = e.GL; _vao = _gl.GenVertexArray(); if (BirdGame.Common.Platform.Mobile) _samples = Simple ? 0 : 2; }
        /// <summary>Phones on Low and Medium: light shaders, no multisampling, fewer lines.</summary>
        bool Simple { get { return BirdGame.Common.Platform.Mobile && _e.Settings.Graphics.EffectsQuality <= 1; } }

        void Init()
        {
            if (_s != null) return;
            _s = ShaderLibrary.Create(_gl, _e.Assets, "studio", "shaders/studio.vert", "shaders/studio.frag", Simple ? new[] { "PHONE" } : new string[0]);
            _depth = ShaderLibrary.Create(_gl, _e.Assets, "studio_depth", "shaders/studio.vert", "shaders/studio_depth.frag");
            _final = ShaderLibrary.Create(_gl, _e.Assets, "studio_final", "shaders/post.vert", "shaders/studio_final.frag", Simple ? new[] { "PHONE" } : new string[0]);
            _s.Use(); _s.Set("uAlbedo", 0); _s.Set("uNormalMap", 1); _s.Set("uOrm", 2); _s.Set("uShadow", 3);
            _final.Use(); _final.Set("uTex", 0);
        }

        Texture2D[] Maps(string name)
        {
            Texture2D[] t;
            if (_tex.TryGetValue(name, out t)) return t;
            t = new Texture2D[3]; string[] sfx = { "_albedo.jpg", "_normal.jpg", "_orm.jpg" };
            for (int i = 0; i < 3; i++) t[i] = _e.Assets.OptionalTexture("cases/" + name + sfx[i]);
            if (t[0] == null || t[1] == null || t[2] == null) t = null;
            _tex[name] = t;
            return t;
        }

        public void Clear() { _items.Clear(); Inner = Vector3.Zero; Dim = 1f; Exposure = 1f; Glow = 1f; Burst = 0f; Backdrop = false; }
        public void Add(Mesh mesh, StudioMaterial mat, Matrix4x4 world, float glow = 1f) { if (mesh != null) _items.Add(new Item { Mesh = mesh, Mat = mat, World = world, Glow = glow }); }
        /// <summary>A bird part (MaterialKind.Bird), shaded by the game's own bird shader under the studio light.</summary>
        public void AddBird(Mesh mesh, Material mat, Matrix4x4 world) { if (mesh != null) _items.Add(new Item { Mesh = mesh, Bird = mat, World = world }); }

        /// <summary>Texture that Render can write to (UI friendly: straight alpha, top row first).</summary>
        public Texture2D CreateTarget(int w, int h, bool mipmaps = false) { return new Texture2D(_gl, w, h, null, mipmaps, false); }

        void Resize(int w, int h)
        {
            if (_hdr != null && _w == w && _h == h) return;
            if (_ms != null) _ms.Dispose(); if (_hdr != null) _hdr.Dispose();
            _w = w; _h = h; _ms = null;
            if (_samples > 0) { _ms = new RenderTarget(_gl, w, h, TargetFormat.Rgba16F, true, true, _samples); if (!_ms.Valid) { _ms.Dispose(); _ms = null; _samples = 0; } }
            _hdr = new RenderTarget(_gl, w, h, TargetFormat.Rgba16F, true, true);
            _hdr.BindColor(0);
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.LinearMipmapLinear);
        }

        /// <param name="scale">Supersampling factor (icons use 2).</param>
        public void Render(Texture2D target, StudioView v, float scale = 1f)
        {
            Init();
            // phones: whole-screen pictures behind the menus at 720 lines at most, the interface on top stays sharp
            int lines = _e.AutoResolution.TooSlow ? 360 : Simple ? 540 : 720;
            if (BirdGame.Common.Platform.Mobile && scale == 1f && target.Height > lines) scale = (float)lines / target.Height;
            int w = Math.Max(8, (int)(target.Width * scale)), h = Math.Max(8, (int)(target.Height * scale));
            Resize(w, h);
            Matrix4x4 view = Matrix4x4.CreateLookAt(v.Eye, v.Target, Vector3.UnitY), proj = Matrix4x4.CreatePerspectiveFieldOfView(v.Fov * (float)Math.PI / 180f, (float)w / h, 0.05f, 60f), vp = view * proj;

            // bounds for the shadow frustum
            Vector3 mn = new Vector3(1e9f), mx = new Vector3(-1e9f);
            foreach (var it in _items) { Vector3 c = Vector3.Transform(it.Mesh.BoundsCenter, it.World); float r = it.Mesh.BoundsRadius * new Vector3(it.World.M11, it.World.M12, it.World.M13).Length(); if (r > 4f) continue; mn = Vector3.Min(mn, c - new Vector3(r)); mx = Vector3.Max(mx, c + new Vector3(r)); }
            Vector3 mid = (mn + mx) * 0.5f; float rad = Math.Min(2.2f, Math.Max(0.02f, (mx - mn).Length() * 0.5f));
            Matrix4x4 lv = Matrix4x4.CreateLookAt(mid + KeyDir * rad * 3f, mid, Vector3.UnitY) * Matrix4x4.CreateOrthographic(rad * 2f, rad * 2f, rad * 1f, rad * 5f);
            // the frustum maths of CreateOrthographic is z 0..1; the shader expects GL's -1..1
            lv = lv * new Matrix4x4(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 2, 0, 0, 0, -1, 1);

            _gl.Disable(EnableCap.Blend); _gl.Disable(EnableCap.CullFace); _gl.Disable(EnableCap.ScissorTest); _gl.Enable(EnableCap.DepthTest); _gl.DepthMask(true); _gl.DepthFunc(DepthFunction.Lequal); _gl.ColorMask(true, true, true, true);
            int sm = BirdGame.Common.Platform.Mobile ? 1024 : 1536;
            if (_shadow == null) { _shadow = new RenderTarget(_gl, sm, sm, TargetFormat.Rgba8, false, true); _shadow.BindDepth(3); _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.Linear); _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear); }
            _shadow.Bind(); _gl.Clear(ClearBufferMask.DepthBufferBit);
            _depth.Use(); _depth.Set("uViewProj", lv);
            foreach (var it in _items) { _depth.Set("uCarve", it.Mat != null ? it.Mat.Carve : 0); _depth.Set("uModel", it.World); it.Mesh.Draw(); }

            var dst = _ms ?? _hdr;
            dst.Bind(); _gl.ClearColor(0, 0, 0, 0); _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
            if (_ms != null && !BirdGame.Common.Platform.Gles) _gl.Enable(EnableCap.Multisample);
            _s.Use(); _s.Set("uViewProj", vp); _s.Set("uCam", v.Eye); _s.Set("uKeyDir", KeyDir); _s.Set("uKeyColor", KeyColor); _s.Set("uShadowMat", lv); _s.Set("uShadowSize", (float)sm);
            _s.Set("uInner", Inner); _s.Set("uInnerPos", InnerPos); _s.Set("uDim", Dim);
            _shadow.BindDepth(3);
            bool birds = false;
            foreach (var it in _items)
            {
                if (it.Mat == null) { birds = true; continue; }
                var m = it.Mat; var t = m.Tex != null ? Maps(m.Tex) : null;
                if (t != null) for (int i = 0; i < 3; i++) t[i].Bind(i);
                _s.Set("uTextured", t != null ? 1 : 0); _s.Set("uVertexColor", m.VertexColor ? 1 : 0); _s.Set("uTint", m.Tint); _s.Set("uWearTint", m.WearTint);
                _s.Set("uParams", new Vector4(m.Rough, m.Metal, m.Scale, m.Bump)); _s.Set("uWear", new Vector4(m.Wear, m.WearRough, m.WearMetal, m.Dirt));
                _s.Set("uExtra", new Vector4(m.Coat, m.Sheen, m.Ember ? -1f : m.Glitter, m.Saturation)); _s.Set("uEmissive", m.Emissive * it.Glow); _s.Set("uGlass", m.Glass); _s.Set("uCarve", m.Carve); _s.Set("uModel", it.World);
                it.Mesh.Draw();
            }
            if (birds) DrawBirds(v, view, proj);
            if (_ms != null) _ms.BlitTo(_hdr, true, false);

            // glow pyramid, film curve, straight alpha
            _hdr.BindColor(0); _gl.GenerateMipmap(TextureTarget.Texture2D);
            uint fbo = _gl.GenFramebuffer(); _gl.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
            _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, target.Handle, 0);
            _gl.Viewport(0, 0, (uint)target.Width, (uint)target.Height); _gl.Disable(EnableCap.DepthTest);
            _final.Use(); _final.Set("uGlow", Glow); _final.Set("uExposure", Exposure); _final.Set("uBackdrop", Backdrop ? 1 : 0); _final.Set("uBack", BackColor); _final.Set("uAspect", (float)w / h);
            Vector4 bp = Vector4.Transform(new Vector4(BurstPos, 1), vp); _final.Set("uBurst", new Vector4(bp.X / bp.W * 0.5f + 0.5f, 0.5f + bp.Y / bp.W * 0.5f, Burst, Time)); _final.Set("uBurstColor", BurstColor);
            _gl.BindVertexArray(_vao); _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
            _gl.DeleteFramebuffer(fbo);
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0); _gl.Viewport(0, 0, (uint)_e.Width, (uint)_e.Height); _gl.BindVertexArray(0); _gl.UseProgram(0);
            _gl.Enable(EnableCap.DepthTest); _gl.ActiveTexture(TextureUnit.Texture0);
        }

        /// <summary>
        /// The scene shader has more samplers than the studio uses (shadow maps, probes...). GL refuses to draw when two sampler types point at one
        /// unit, so every type gets a unit of its own; uAlbedo keeps unit 0.
        /// </summary>
        void AssignSamplers(ShaderProgram p)
        {
            int n; _gl.GetProgram(p.Handle, ProgramPropertyARB.ActiveUniforms, out n); var unit = new Dictionary<int, int>(); int next = 5;
            for (uint i = 0; i < n; i++)
            {
                int size; UniformType type; string name = _gl.GetActiveUniform(p.Handle, i, out size, out type); string t = type.ToString(); if (t.IndexOf("Sampler", StringComparison.OrdinalIgnoreCase) < 0) continue;
                int u = 0; if (name != "uAlbedo") { if (type == UniformType.Sampler2D) u = 4; else if (!unit.TryGetValue((int)type, out u)) { u = next++; unit[(int)type] = u; } }
                int b = name.IndexOf('['); if (b > 0) for (int k = 0; k < size; k++) p.Set(name.Substring(0, b) + "[" + k + "]", u); else p.Set(name, u);
            }
            _e.Assets.White.Bind(4);
        }

        void DrawBirds(StudioView v, Matrix4x4 view, Matrix4x4 proj)
        {
            if (_bird == null)
            {
                string file = Simple ? "shaders/mobile" : "shaders/lit";
                _bird = ShaderLibrary.Create(_gl, _e.Assets, "studio_bird", file + ".vert", file + ".frag", "BIRD");
                _bird.Use(); AssignSamplers(_bird);
            }
            var s = _bird; s.Use(); _e.Assets.White.Bind(4);
            Vector3 key = Vector3.Normalize(new Vector3(-0.45f, 0.75f, 0.85f)), sun = new Vector3(1f, 0.95f, 0.88f);
            s.Set("uView", view); s.Set("uProj", proj); s.Set("uCameraPos", v.Eye); s.Set("uCamForward", Vector3.Normalize(v.Target - v.Eye));
            s.Set("uSunDir", key); s.Set("uSunColor", sun * 2.1f * Dim); s.Set("uSunTint", sun);
            s.Set("uSkyZenith", new Vector3(0.42f, 0.46f, 0.52f)); s.Set("uSkyHorizon", new Vector3(0.55f, 0.58f, 0.62f)); s.Set("uFogColor", new Vector3(0.30f, 0.31f, 0.33f));
            s.Set("uAmbientSky", new Vector3(0.62f, 0.66f, 0.72f) * Dim); s.Set("uAmbientGround", new Vector3(0.24f, 0.23f, 0.22f) * Dim); s.Set("uBounce", Vector3.Zero);
            s.Set("uFogParams", new Vector4(0, 0, 0.03f, 0)); s.Set("uFarDistance", 1e6f); s.Set("uTime", 0f); s.Set("uExposure", 1f); s.Set("uDirectOut", 0); s.Set("uNight", 0f);
            s.Set("uShadowCount", 0); s.Set("uDetail", 3); s.Set("uAerial", 0); s.Set("uAO", 1f); s.Set("uWind", 0f); s.Set("uNormalStrength", 1f);
            s.Set("uAlphaToCoverage", _ms != null ? 1 : 0);
            if (_ms != null) { _gl.Enable(EnableCap.SampleAlphaToCoverage); if (!BirdGame.Common.Platform.Gles) _gl.Enable(EnableCap.SampleAlphaToOne); }
            foreach (var it in _items)
            {
                if (it.Bird == null) continue; var m = it.Bird;
                if (m.Albedo != null) m.Albedo.Bind(0); else _e.Assets.White.Bind(0);
                s.Set("uTint", m.Tint); s.Set("uRoughness", m.Roughness); s.Set("uMetallic", m.Metallic); s.Set("uUVScale", m.UVScale); s.Set("uEmissive", m.Emissive * 0.6f); s.Set("uOpacity", 1f);
                s.Set("uHasPattern", m.Albedo != null ? 1 : 0); s.Set("uPatternScale", m.PatternScale); s.Set("uModel", it.World); it.Mesh.Draw();
            }
            if (_ms != null) { _gl.Disable(EnableCap.SampleAlphaToCoverage); if (!BirdGame.Common.Platform.Gles) _gl.Disable(EnableCap.SampleAlphaToOne); }
        }

        public void Dispose()
        {
            foreach (var p in new[] { _s, _depth, _final, _bird }) if (p != null) p.Dispose();
            if (_ms != null) _ms.Dispose(); if (_hdr != null) _hdr.Dispose(); if (_shadow != null) _shadow.Dispose();
            if (_vao != 0) { _gl.DeleteVertexArray(_vao); _vao = 0; }
            _s = null;
        }
    }
}
