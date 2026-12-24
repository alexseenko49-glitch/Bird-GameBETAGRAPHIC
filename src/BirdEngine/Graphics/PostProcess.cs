using System;
using System.Numerics;
using BirdEngine.Assets;
using BirdGame.Common;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    /// <summary>
    /// Post-processing chain (all GL 3.3 core):
    ///   scene (HDR RGBA16F, or MSAA renderbuffers resolved into it) -> bloom (downsample/upsample mip chain)
    ///   -> composite (exposure, AgX, region tint) -> FXAA -> back buffer.
    /// Super / Extreme ("temporal"): screen-space bounce light + AO and sun-lit air at half resolution -> resolve -> temporal anti-aliasing
    /// with motion vectors (replaces MSAA) -> the rest; exposure follows the picture (High and up).
    /// Every resource creation is checked; on failure the renderer falls back to forward rendering into the back buffer.
    /// </summary>
    public sealed unsafe class PostProcess : IDisposable
    {
        readonly GL _gl;
        readonly uint _vao;
        ShaderProgram _down, _downPrefilter, _up, _composite, _fxaa, _copy, _ssgi, _resolve, _taa, _exposure;
        RenderTarget _scene, _msaa, _ldr, _copyTarget, _gi, _air, _lit, _histA, _histB, _lum, _expA, _expB;
        RenderTarget[] _bloom = new RenderTarget[0];
        int _w, _h, _samples, _bloomLevels;
        bool _hdr, _fxaaOn, _wantPost, _temporal, _extreme, _autoExposure, _historyValid, _exposureValid;
        /// <summary>Super / Extreme image chain: sub-pixel jitter + history instead of MSAA, screen-space light.</summary>
        /// <summary>0 day .. 1 night.</summary>
        public float Night;
        public bool Temporal { get { return _temporal && Active; } }
        bool _temporalFailed;
        public bool Active { get; private set; }
        public bool Hdr { get { return _hdr; } }
        public int Samples { get { return _samples; } }
        public bool Fxaa { get { return _fxaaOn; } }
        public int BloomLevels { get { return _bloomLevels; } }
        bool _floatFailed, _allFailed;

        public PostProcess(GL gl, AssetManager assets, uint emptyVao)
        {
            _gl = gl; _vao = emptyVao;
            try
            {
                _down = ShaderLibrary.Create(gl, assets, "bloom_down", "shaders/post.vert", "shaders/bloom_down.frag");
                _downPrefilter = ShaderLibrary.Create(gl, assets, "bloom_prefilter", "shaders/post.vert", "shaders/bloom_down.frag", "PREFILTER");
                _up = ShaderLibrary.Create(gl, assets, "bloom_up", "shaders/post.vert", "shaders/bloom_up.frag");
                _composite = ShaderLibrary.Create(gl, assets, "composite", "shaders/post.vert", "shaders/composite.frag");
                _fxaa = ShaderLibrary.Create(gl, assets, "fxaa", "shaders/post.vert", "shaders/fxaa.frag");
                _copy = ShaderLibrary.Create(gl, assets, "copy", "shaders/post.vert", "shaders/copy.frag");
            }
            catch (Exception ex)
            {
                Log.Error("Post-processing shaders failed - post-processing disabled", ex);
                _allFailed = true;
            }
            try
            {
                _exposure = ShaderLibrary.Create(gl, assets, "exposure", "shaders/post.vert", "shaders/exposure.frag");
                _ssgi = ShaderLibrary.Create(gl, assets, "ssgi", "shaders/post.vert", "shaders/ssgi.frag");
                _resolve = ShaderLibrary.Create(gl, assets, "resolve", "shaders/post.vert", "shaders/resolve.frag");
                _taa = ShaderLibrary.Create(gl, assets, "taa", "shaders/post.vert", "shaders/taa.frag");
            }
            catch (Exception ex)
            {
                Log.Error("Temporal / screen-space light shaders failed - Super and Extreme run like Ultra", ex);
                _temporalFailed = true;
            }
        }

        /// <summary>Creates/recreates targets for the current size and settings. Returns whether post-processing is active.</summary>
        (int, int, bool, int, int, bool, bool) _asked;
        public bool Configure(int w, int h, GraphicsSettings s)
        {
            bool wantPost = !_allFailed && (s.EffectsQuality >= 1 || s.AntiAliasing >= 1 || Platform.Mobile); // phones: the scene is smaller than the screen
            bool hdr = s.EffectsQuality >= (Platform.Mobile ? 2 : 1) && !_floatFailed;
            bool extreme = hdr && s.EffectsQuality >= 4;
            bool temporal = hdr && s.EffectsQuality >= 3 && !_temporalFailed;
            bool autoExp = hdr && s.EffectsQuality >= 2 && _exposure != null;
            int samples = temporal ? 0 : s.AntiAliasing >= 2 ? Math.Min(s.AntiAliasing, Math.Max(0, GLDevice.MaxSamples)) : 0;
            if (samples < 2) samples = 0;
            bool fxaa = s.AntiAliasing == 1 && !temporal;
            int bloomLevels = s.EffectsQuality >= 4 ? 7 : s.EffectsQuality >= 2 ? 6 : s.EffectsQuality == 1 ? 4 : 0;
            if (!hdr) bloomLevels = 0;
            // compared as asked for: a driver that refuses one of the targets must not make them all again in every frame
            var asked = (w, h, wantPost, s.EffectsQuality, s.AntiAliasing, _floatFailed, _temporalFailed);
            if (Platform.Mobile && Active && asked.Equals(_asked)) return true;
            _asked = asked;
            if (extreme != _extreme || temporal != _temporal || autoExp != _autoExposure) { _extreme = extreme; _temporal = temporal; _autoExposure = autoExp; _w = -1; }
            if (w == _w && h == _h && wantPost == _wantPost && hdr == _hdr && samples == _samples && fxaa == _fxaaOn && bloomLevels == _bloomLevels && (Active || !wantPost))
                return Active;
            Release();
            _w = w; _h = h; _wantPost = wantPost; _hdr = hdr; _samples = samples; _fxaaOn = fxaa; _bloomLevels = bloomLevels;
            Active = false;
            if (!wantPost || w < 8 || h < 8) return false;

            var fmt = hdr ? TargetFormat.Rgba16F : TargetFormat.Rgba8;
            _scene = new RenderTarget(_gl, w, h, fmt, true, true, 0);
            if (!_scene.Valid && hdr)
            {
                _scene.Dispose();
                _floatFailed = true; _hdr = hdr = false; _bloomLevels = bloomLevels = 0;
                fmt = TargetFormat.Rgba8;
                _scene = new RenderTarget(_gl, w, h, fmt, true, true, 0);
            }
            if (!_scene.Valid) { Log.Warn("Scene framebuffer unsupported - rendering directly to the back buffer"); Release(); _allFailed = true; return false; }
            if (samples > 0)
            {
                _msaa = new RenderTarget(_gl, w, h, fmt, true, true, samples);
                if (!_msaa.Valid) { _msaa.Dispose(); _msaa = null; _samples = 0; Log.Warn("MSAA " + samples + "x unsupported - using FXAA"); _fxaaOn = true; }
            }
            if (_fxaaOn)
            {
                _ldr = new RenderTarget(_gl, w, h, TargetFormat.Rgba8, true, false, 0);
                if (!_ldr.Valid) { _ldr.Dispose(); _ldr = null; _fxaaOn = false; }
            }
            if (bloomLevels > 0)
            {
                var list = new System.Collections.Generic.List<RenderTarget>();
                int bw = w / 2, bh = h / 2;
                for (int i = 0; i < bloomLevels && bw >= 4 && bh >= 4; i++)
                {
                    var t = new RenderTarget(_gl, bw, bh, fmt, true, false, 0);
                    if (!t.Valid) { t.Dispose(); break; }
                    list.Add(t);
                    bw /= 2; bh /= 2;
                }
                _bloom = list.ToArray();
                _bloomLevels = _bloom.Length;
            }
            if (_temporal && _hdr)
            {
                _gi = new RenderTarget(_gl, w / 2, h / 2, TargetFormat.Rgba16F, true, false, 0);
                _air = new RenderTarget(_gl, w / 2, h / 2, TargetFormat.Rgba16F, true, false, 0);
                _lit = new RenderTarget(_gl, w, h, TargetFormat.Rgba16F, true, false, 0);
                _histA = new RenderTarget(_gl, w, h, TargetFormat.Rgba16F, true, false, 0);
                _histB = new RenderTarget(_gl, w, h, TargetFormat.Rgba16F, true, false, 0);
                if (!(_gi.Valid && _air.Valid && _lit.Valid && _histA.Valid && _histB.Valid && _scene.AttachExtra(InternalFormat.RG16f, InternalFormat.Rgba8)))
                {
                    Log.Warn("Temporal targets unsupported - Super / Extreme run like Ultra");
                    _temporalFailed = true;
                    return Configure(w, h, s);
                }
            }
            if (_autoExposure && _hdr)
            {
                _lum = new RenderTarget(_gl, 64, 64, TargetFormat.Rgba16F, true, false, 0);
                _expA = new RenderTarget(_gl, 1, 1, TargetFormat.Rgba16F, true, false, 0, false);
                _expB = new RenderTarget(_gl, 1, 1, TargetFormat.Rgba16F, true, false, 0, false);
                if (!(_lum.Valid && _expA.Valid && _expB.Valid)) _autoExposure = false;
                else
                {
                    _lum.BindColor(0); _gl.GenerateMipmap(TextureTarget.Texture2D);
                    _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.LinearMipmapLinear);
                }
            }
            _historyValid = _exposureValid = false;
            Active = true;
            Log.Info("Post-processing: " + (hdr ? "HDR16F" : "LDR8") + ", MSAA " + _samples + ", FXAA " + _fxaaOn + ", bloom levels " + _bloomLevels + (_temporal ? ", temporal AA + screen-space light" : "") + (_autoExposure ? ", auto exposure" : "") + " (" + w + "x" + h + ")");
            return true;
        }

        public bool Has(int w, int h) { return _w == w && _h == h; }

        /// <summary>Binds the framebuffer the scene is rendered into; aux = opaque surfaces also write motion vectors and albedo.</summary>
        public void BeginScene(bool aux = false)
        {
            if (_msaa != null) { _msaa.Bind(); return; }
            _scene.Bind();
            if (_temporal) _scene.DrawBuffers(aux ? 3 : 1);
        }

        /// <summary>Half-resolution target for the sun-lit air; the caller draws it with the scene depth on unit 0.</summary>
        public void BeginAir() { _gl.Disable(EnableCap.DepthTest); _gl.DepthMask(false); _gl.Disable(EnableCap.CullFace); _gl.Disable(EnableCap.Blend); _air.Bind(); _scene.BindDepth(0); }

        /// <summary>Copy of the opaque scene (color + depth) for water refraction / soft edges. Rebinds the scene target.</summary>
        public bool CopySceneForRefraction(out RenderTarget copy)
        {
            copy = null;
            if (!Active) return false;
            if (_copyTarget == null)
            {
                _copyTarget = new RenderTarget(_gl, _w, _h, _scene.Format, true, true, 0);
                if (!_copyTarget.Valid) { Log.Warn("Refraction copy unsupported"); }
            }
            if (!_copyTarget.Valid) return false;
            var src = _msaa ?? _scene;
            src.BlitTo(_copyTarget, true, true);
            while (_gl.GetError() != GLEnum.NoError) { }
            BeginScene();
            copy = _copyTarget;
            return true;
        }

        void Fullscreen() { _gl.BindVertexArray(_vao); _gl.DrawArrays(PrimitiveType.Triangles, 0, 3); }

        /// <summary>Everything after the 3D scene: writes the final image into the default framebuffer.</summary>
        public void Finish(Lighting L, int backW, int backH, Camera cam, bool air, Matrix4x4 reproject, Vector2 jitter, long frame, float dt)
        {
            _gl.Disable(EnableCap.DepthTest);
            _gl.DepthMask(false);
            _gl.Disable(EnableCap.CullFace);
            _gl.Disable(EnableCap.Blend);
            if (_msaa != null) _msaa.BlitTo(_scene, true, false);
            if (Platform.Gles && !_temporal)
            {
                // phone chips draw in tiles: say that the depth is not needed any more, so it is never written to memory
                var depth = InvalidateFramebufferAttachment.DepthAttachment;
                _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _scene.Fbo);
                _gl.InvalidateFramebuffer(FramebufferTarget.Framebuffer, 1, &depth);
            }
            RenderTarget final = _scene;
            if (_temporal)
            {
                float tanY = (float)Math.Tan(cam.FovDegrees * Math.PI / 360.0);
                _gi.Bind();
                _ssgi.Use();
                _scene.BindDepth(0); _scene.BindColor(1);
                _ssgi.Set("uDepth", 0); _ssgi.Set("uScene", 1);
                _ssgi.Set("uProj", new Vector4(cam.Near, cam.DrawFar, tanY * cam.Aspect, tanY));
                _ssgi.Set("uTexel", new Vector2(1f / _scene.Width, 1f / _scene.Height));
                _ssgi.Set("uReach", _extreme ? 1f : 0f);
                _ssgi.Set("uSamples", _extreme ? 16 : 10);
                _ssgi.Set("uFrame", (float)(frame % 64));
                Fullscreen();

                _lit.Bind();
                _resolve.Use();
                _scene.BindColor(0); _scene.BindExtra(1, 1); _scene.BindDepth(2); _gi.BindColor(3); _air.BindColor(4);
                _resolve.Set("uScene", 0); _resolve.Set("uAlbedo", 1); _resolve.Set("uDepth", 2); _resolve.Set("uGi", 3); _resolve.Set("uAir", 4);
                _resolve.Set("uHasAir", air ? 1 : 0);
                _resolve.Set("uHalfTexel", new Vector2(1f / _gi.Width, 1f / _gi.Height));
                _resolve.Set("uNearFar", new Vector2(cam.Near, cam.DrawFar));
                Fullscreen();

                var dst = _histA; _histA = _histB; _histB = dst; // _histB = last frame, _histA = this one
                dst = _histA;
                dst.Bind();
                _taa.Use();
                _lit.BindColor(0); _histB.BindColor(1); _scene.BindDepth(2); _scene.BindExtra(0, 3);
                _taa.Set("uScene", 0); _taa.Set("uHistory", 1); _taa.Set("uDepth", 2); _taa.Set("uVelocity", 3);
                _taa.Set("uTexel", new Vector2(1f / _lit.Width, 1f / _lit.Height));
                _taa.Set("uReproject", reproject);
                _taa.Set("uHasHistory", _historyValid ? 1f : 0f);
                _taa.Set("uExposure", 0.6f); _taa.Set("uSharp", _extreme ? 1f : 0f);
                _taa.Set("uJitter", jitter);
                _taa.Set("uNearFar", new Vector2(cam.Near, cam.DrawFar));
                Fullscreen();
                _historyValid = true;
                final = dst;
            }
            if (_autoExposure)
            {
                _exposure.Use();
                _lum.Bind();
                final.BindColor(0);
                _exposure.Set("uSource", 0); _exposure.Set("uLast", 1); _exposure.Set("uPass", 0);
                Fullscreen();
                var e = _expA; _expA = _expB; _expB = e;
                _expA.Bind();
                _lum.BindColor(0); _gl.GenerateMipmap(TextureTarget.Texture2D);
                _expB.BindColor(1);
                _exposure.Set("uPass", 1);
                _exposure.Set("uBias", L.ExposureBias); _exposure.Set("uPhoto", _temporal ? 1f : 0f);
                _exposure.Set("uSpeed", _exposureValid ? Math.Min(0.99f, 1f - (float)Math.Exp(-dt * 1.4f)) : 1f);
                Fullscreen();
                _exposureValid = true;
            }

            bool bloom = _hdr && _bloom.Length > 0 && L.BloomStrength > 0f;
            if (bloom)
            {
                // downsample
                for (int i = 0; i < _bloom.Length; i++)
                {
                    var dst = _bloom[i];
                    dst.Bind();
                    var s = i == 0 ? _downPrefilter : _down;
                    s.Use();
                    int srcW = i == 0 ? _scene.Width : _bloom[i - 1].Width, srcH = i == 0 ? _scene.Height : _bloom[i - 1].Height;
                    if (i == 0) final.BindColor(0); else _bloom[i - 1].BindColor(0);
                    s.Set("uSource", 0);
                    s.Set("uTexel", new System.Numerics.Vector2(1f / srcW, 1f / srcH));
                    Fullscreen();
                }
                // upsample (additive)
                _gl.Enable(EnableCap.Blend);
                _gl.BlendFunc(BlendingFactor.One, BlendingFactor.One);
                _up.Use();
                _up.Set("uSource", 0);
                _up.Set("uRadius", 1f);
                for (int i = _bloom.Length - 1; i > 0; i--)
                {
                    _bloom[i - 1].Bind();
                    _bloom[i].BindColor(0);
                    _up.Set("uTexel", new System.Numerics.Vector2(1f / _bloom[i].Width, 1f / _bloom[i].Height));
                    Fullscreen();
                }
                _gl.Disable(EnableCap.Blend);
            }

            // composite
            if (_fxaaOn) _ldr.Bind();
            else { _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0); _gl.Viewport(0, 0, (uint)backW, (uint)backH); }
            _composite.Use();
            final.BindColor(0);
            _composite.Set("uScene", 0);
            if (bloom) { _bloom[0].BindColor(1); }
            _composite.Set("uBloom", 1);
            _composite.Set("uHasBloom", bloom ? 1 : 0);
            _composite.Set("uBloomNorm", 1f / Math.Max(1, _bloom.Length));
            _composite.Set("uBloomStrength", Math.Min(0.2f, L.BloomStrength * (_temporal ? 0.35f : 0.8f)));
            if (_autoExposure) _expA.BindColor(2);
            _composite.Set("uExposureTex", 2);
            _composite.Set("uAutoExposure", _autoExposure ? 1 : 0);
            _composite.Set("uInputLDR", _hdr ? 0 : 1);
            _composite.Set("uExposure", _autoExposure ? L.Exposure : L.Exposure * (1f + 1.6f * Night));
            _composite.Set("uNight", Night);
            _composite.Set("uGrade", L.GradeGain);
            _composite.Set("uLift", L.GradeLift);
            _composite.Set("uSaturation", L.Saturation);
            _composite.Set("uContrast", L.Contrast);
            _composite.Set("uPhoto", _temporal ? 1f : 0f);
            _composite.Set("uTexel", new Vector2(1f / _scene.Width, 1f / _scene.Height));
            _composite.Set("uRestore", _temporal && _extreme ? 0.45f : 0f);
            Fullscreen();

            if (_fxaaOn)
            {
                _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
                _gl.Viewport(0, 0, (uint)backW, (uint)backH);
                _fxaa.Use();
                _ldr.BindColor(0);
                _fxaa.Set("uSource", 0);
                _fxaa.Set("uTexel", new System.Numerics.Vector2(1f / _ldr.Width, 1f / _ldr.Height));
                Fullscreen();
            }
            _gl.ActiveTexture(TextureUnit.Texture0);
            _gl.DepthMask(true);
            _gl.Enable(EnableCap.DepthTest);
        }

        void Release()
        {
            if (_scene != null) { _scene.Dispose(); _scene = null; }
            if (_msaa != null) { _msaa.Dispose(); _msaa = null; }
            if (_ldr != null) { _ldr.Dispose(); _ldr = null; }
            if (_copyTarget != null) { _copyTarget.Dispose(); _copyTarget = null; }
            foreach (var r in new[] { _gi, _air, _lit, _histA, _histB, _lum, _expA, _expB }) if (r != null) r.Dispose();
            _gi = _air = _lit = _histA = _histB = _lum = _expA = _expB = null;
            foreach (var b in _bloom) b.Dispose();
            _bloom = new RenderTarget[0];
            Active = false;
        }

        public void Dispose()
        {
            Release();
            foreach (var s in new[] { _down, _downPrefilter, _up, _composite, _fxaa, _copy, _ssgi, _resolve, _taa, _exposure }) if (s != null) s.Dispose();
        }
    }
}
