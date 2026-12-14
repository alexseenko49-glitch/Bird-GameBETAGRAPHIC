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
    ///   -> composite (exposure, ACES, gamma, grading, vignette) -> FXAA -> back buffer.
    /// Every resource creation is checked; on failure the renderer falls back to forward rendering into the back buffer.
    /// </summary>
    public sealed unsafe class PostProcess : IDisposable
    {
        readonly GL _gl;
        readonly uint _vao;
        ShaderProgram _down, _downPrefilter, _up, _composite, _fxaa, _copy, _ssao, _blur4, _blurBilateral;
        RenderTarget _scene, _msaa, _ldr, _copyTarget, _aoA, _aoB;
        RenderTarget[] _bloom = new RenderTarget[0];
        int _w, _h, _samples, _bloomLevels;
        bool _hdr, _fxaaOn, _wantPost, _ssaoWanted, _ssaoOn, _extreme;
        /// <summary>True when the Extreme (effects 4) post chain runs: full-res SSAO with bilateral blur, 64-step shafts, CA/grain/map grade.</summary>
        public bool Extreme { get { return _extreme && Active; } }
        float _timeSeed;
        /// <summary>True when the Super-preset SSAO + light-shaft pass is running.</summary>
        public bool Ssao { get { return _ssaoOn; } }
        bool _ssaoFailed;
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
                _ssao = ShaderLibrary.Create(gl, assets, "ssao", "shaders/post.vert", "shaders/ssao.frag");
                _blur4 = ShaderLibrary.Create(gl, assets, "blur4", "shaders/post.vert", "shaders/blur4.frag");
                _blurBilateral = ShaderLibrary.Create(gl, assets, "blur_bilateral", "shaders/post.vert", "shaders/blur_bilateral.frag");
            }
            catch (Exception ex)
            {
                Log.Error("SSAO / light-shaft shaders failed - Super extras disabled", ex);
                _ssaoFailed = true;
            }
        }

        /// <summary>Creates/recreates targets for the current size and settings. Returns whether post-processing is active.</summary>
        public bool Configure(int w, int h, GraphicsSettings s)
        {
            bool wantPost = !_allFailed && (s.EffectsQuality >= 1 || s.AntiAliasing >= 1);
            bool hdr = s.EffectsQuality >= 1 && !_floatFailed;
            int samples = s.AntiAliasing >= 2 ? Math.Min(s.AntiAliasing, Math.Max(0, GLDevice.MaxSamples)) : 0;
            if (samples < 2) samples = 0;
            bool fxaa = s.AntiAliasing == 1;
            int bloomLevels = s.EffectsQuality >= 4 ? 7 : s.EffectsQuality >= 2 ? 6 : s.EffectsQuality == 1 ? 4 : 0;
            if (!hdr) bloomLevels = 0;
            bool ssao = hdr && s.EffectsQuality >= 3 && !_ssaoFailed;
            bool extreme = hdr && s.EffectsQuality >= 4;
            if (extreme != _extreme) { _extreme = extreme; _w = -1; }
            if (w == _w && h == _h && wantPost == _wantPost && hdr == _hdr && samples == _samples && fxaa == _fxaaOn && bloomLevels == _bloomLevels && ssao == _ssaoWanted && (Active || !wantPost))
                return Active;
            Release();
            _w = w; _h = h; _wantPost = wantPost; _hdr = hdr; _samples = samples; _fxaaOn = fxaa; _bloomLevels = bloomLevels; _ssaoWanted = ssao; _ssaoOn = false;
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
            if (ssao && _hdr)
            {
                int div = _extreme ? 1 : 2; // Extreme: full-resolution AO / shafts
                _aoA = new RenderTarget(_gl, Math.Max(4, w / div), Math.Max(4, h / div), TargetFormat.Rgba8, true, false, 0);
                _aoB = new RenderTarget(_gl, Math.Max(4, w / div), Math.Max(4, h / div), TargetFormat.Rgba8, true, false, 0);
                if (_aoA.Valid && _aoB.Valid) _ssaoOn = true;
                else { _aoA.Dispose(); _aoB.Dispose(); _aoA = _aoB = null; Log.Warn("SSAO targets unsupported - SSAO/light shafts off"); }
            }
            Active = true;
            Log.Info("Post-processing: " + (hdr ? "HDR16F" : "LDR8") + ", MSAA " + _samples + ", FXAA " + _fxaaOn + ", bloom levels " + _bloomLevels + ", SSAO+shafts " + _ssaoOn + (_extreme ? " (Extreme: full-res AO, bilateral blur, 64-step shafts, CA/grain)" : "") + " (" + w + "x" + h + ")");
            return true;
        }

        /// <summary>Binds the framebuffer the scene is rendered into.</summary>
        public void BeginScene()
        {
            if (_msaa != null) _msaa.Bind(); else _scene.Bind();
        }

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

        /// <summary>Runs bloom + composite + AA and writes the final image into the default framebuffer.</summary>
        public void Finish(Lighting L, int backW, int backH) { Finish(L, backW, backH, null); }

        /// <summary>Resolves, runs SSAO/light shafts (Super, needs the camera), bloom, composite and FXAA.</summary>
        public void Finish(Lighting L, int backW, int backH, Camera cam)
        {
            _gl.Disable(EnableCap.DepthTest);
            _gl.DepthMask(false);
            _gl.Disable(EnableCap.CullFace);
            _gl.Disable(EnableCap.Blend);
            bool ao = _ssaoOn && cam != null;
            if (_msaa != null) _msaa.BlitTo(_scene, true, ao);
            Vector3 shaftColor = Vector3.Zero;
            if (ao)
            {
                float far = cam.Far, near = cam.Near;
                float tanY = (float)Math.Tan(cam.FovDegrees * Math.PI / 360.0);
                _aoA.Bind();
                _ssao.Use();
                _scene.BindDepth(0);
                _ssao.Set("uDepth", 0);
                _ssao.Set("uProj", new Vector4(near, far, tanY * cam.Aspect, tanY));
                _ssao.Set("uTexel", new Vector2(1f / _scene.Width, 1f / _scene.Height));
                _ssao.Set("uAORadius", _extreme ? 1.1f : 0.9f);
                _ssao.Set("uAOSamples", _extreme ? 24 : 12);
                _ssao.Set("uShaftSteps", _extreme ? 64 : 28);
                // sun position on screen
                Vector3 sunUV = Vector3.Zero;
                Vector3 sd = L.SunDirection;
                if (L.LightShafts > 0f && sd.Y > -0.05f && Vector3.Dot(cam.Forward, sd) > 0.05f)
                {
                    Vector4 clip = Vector4.Transform(new Vector4(cam.Position + sd * 1000f, 1f), cam.View * cam.Projection);
                    if (clip.W > 1e-3f)
                    {
                        float u = clip.X / clip.W * 0.5f + 0.5f, v = clip.Y / clip.W * 0.5f + 0.5f;
                        float edge = Math.Max(Math.Max(-u, u - 1f), Math.Max(-v, v - 1f));
                        float vis = 1f - Math.Max(0f, Math.Min(1f, (edge + 0.05f) / 0.45f));
                        vis *= Math.Max(0f, Math.Min(1f, (sd.Y + 0.05f) / 0.15f));
                        sunUV = new Vector3(u, v, vis);
                        shaftColor = L.SunColor * (L.LightShafts * vis * (_extreme ? 1.4f : 1f));
                    }
                }
                _ssao.Set("uSunUV", sunUV);
                Fullscreen();
                _aoB.Bind();
                if (_extreme && _blurBilateral != null)
                {
                    _blurBilateral.Use();
                    _aoA.BindColor(0);
                    _scene.BindDepth(1);
                    _blurBilateral.Set("uSource", 0);
                    _blurBilateral.Set("uDepth", 1);
                    _blurBilateral.Set("uTexel", new Vector2(1f / _aoA.Width, 1f / _aoA.Height));
                    _blurBilateral.Set("uNearFar", new Vector2(near, far));
                }
                else
                {
                    _blur4.Use();
                    _aoA.BindColor(0);
                    _blur4.Set("uSource", 0);
                    _blur4.Set("uTexel", new Vector2(1f / _aoA.Width, 1f / _aoA.Height));
                }
                Fullscreen();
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
                    if (i == 0) _scene.BindColor(0); else _bloom[i - 1].BindColor(0);
                    s.Set("uSource", 0);
                    s.Set("uTexel", new System.Numerics.Vector2(1f / srcW, 1f / srcH));
                    float thr = Math.Max(0.1f, L.BloomThreshold);
                    s.Set("uThreshold", new System.Numerics.Vector2(thr, 0.6f));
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
            _scene.BindColor(0);
            _composite.Set("uScene", 0);
            if (bloom) { _bloom[0].BindColor(1); }
            _composite.Set("uBloom", 1);
            _composite.Set("uHasBloom", bloom ? 1 : 0);
            _composite.Set("uBloomStrength", _bloom.Length > 0 ? L.BloomStrength * 6f / _bloom.Length : 0f);
            _composite.Set("uInputLDR", _hdr ? 0 : 1);
            _composite.Set("uExposure", L.Exposure);
            _composite.Set("uGrade", L.GradeGain);
            _composite.Set("uLift", L.GradeLift);
            _composite.Set("uSaturation", L.Saturation);
            _composite.Set("uContrast", L.Contrast);
            _composite.Set("uVignette", _hdr ? L.Vignette : 0f);
            if (ao) _aoB.BindColor(2);
            _composite.Set("uAO", 2);
            _composite.Set("uHasAO", ao ? 1 : 0);
            _composite.Set("uAOStrength", L.AOStrength);
            _composite.Set("uShaftColor", shaftColor);
            _composite.Set("uExtreme", _extreme && _hdr ? 1 : 0);
            _composite.Set("uMapGrade", L.MapGrade);
            _composite.Set("uChromatic", L.ChromaticAberration);
            _composite.Set("uGrain", L.FilmGrain);
            _timeSeed = (_timeSeed + 0.6180339f) % 1f;
            _composite.Set("uTimeSeed", _timeSeed);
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
            if (_aoA != null) { _aoA.Dispose(); _aoA = null; }
            if (_aoB != null) { _aoB.Dispose(); _aoB = null; }
            _ssaoOn = false;
            foreach (var b in _bloom) b.Dispose();
            _bloom = new RenderTarget[0];
            Active = false;
        }

        public void Dispose()
        {
            Release();
            foreach (var s in new[] { _down, _downPrefilter, _up, _composite, _fxaa, _copy, _ssao, _blur4, _blurBilateral }) if (s != null) s.Dispose();
        }
    }
}
