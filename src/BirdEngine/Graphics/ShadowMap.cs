using System;
using System.Numerics;
using BirdGame.Common;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    /// <summary>
    /// Cascaded sun shadow map stored in a depth texture array (GL 3.0+ core, sampler2DArrayShadow).
    /// Cascades are bounding spheres of camera frustum slices (rotation invariant) and are snapped to whole
    /// shadow texels, so shadows do not shimmer when the camera moves or turns.
    /// Quality: 0 off, 1 = 1024 x1, 2 = 2048 x2, 3 = 2048 x3 (+16-tap PCF).
    /// </summary>
    public sealed unsafe class ShadowMap : IDisposable
    {
        public const int MaxCascades = 4;
        readonly GL _gl;
        uint _tex, _fbo;
        public int Size { get; private set; }
        public int Cascades { get; private set; }
        public int Quality { get; private set; }
        public bool Valid { get; private set; }
        public int PcfTaps { get; private set; }
        public float MaxDistance { get; private set; }

        public readonly Matrix4x4[] ViewProj = new Matrix4x4[MaxCascades];
        public readonly Vector3[] SphereCenter = new Vector3[MaxCascades];
        public readonly float[] SphereRadius = new float[MaxCascades];
        public Vector4 CascadeFar;
        public Vector4 TexelWorld;
        readonly Vector3[] _corners = new Vector3[8];

        public ShadowMap(GL gl) { _gl = gl; }

        /// <summary>(Re)creates GPU resources for a quality level. Returns false (shadows off) if unsupported.</summary>
        public bool Configure(int quality)
        {
            quality = Math.Max(0, Math.Min(5, quality));
            if (quality == Quality && (Valid || quality == 0)) return Valid;
            Release();
            Quality = quality;
            if (quality == 0) { Valid = false; Cascades = 0; return false; }
            // 5 = Extreme: 4 x 4096 (<= 8192, ~256 MB depth), PCSS contact-hardening soft shadows (32 = flag), 520 m
            Size = quality == 1 ? 1024 : quality == 4 ? 3072 : quality == 5 ? 4096 : 2048;
            Cascades = quality == 1 ? 1 : quality == 2 ? 2 : quality == 3 ? 3 : 4;
            PcfTaps = quality == 1 ? 4 : quality == 2 ? 8 : quality == 3 ? 16 : quality == 4 ? 24 : 32;
            MaxDistance = quality == 1 ? 70f : quality == 2 ? 140f : quality == 3 ? 220f : quality == 4 ? 340f : 520f;
            Size = Math.Min(Math.Min(Size, 8192), GLDevice.MaxTextureSize);
            while (_gl.GetError() != GLEnum.NoError) { }
            _tex = _gl.GenTexture();
            _gl.BindTexture(TextureTarget.Texture2DArray, _tex);
            _gl.TexImage3D(TextureTarget.Texture2DArray, 0, InternalFormat.DepthComponent24, (uint)Size, (uint)Size, (uint)Cascades, 0, PixelFormat.DepthComponent, PixelType.UnsignedInt, null);
            _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)GLEnum.Linear);
            _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
            _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
            _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);
            _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureCompareMode, (int)GLEnum.CompareRefToTexture);
            _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureCompareFunc, (int)GLEnum.Lequal);
            _fbo = _gl.GenFramebuffer();
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
            _gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, _tex, 0, 0);
            var none = DrawBufferMode.None;
            _gl.DrawBuffers(1, &none);
            _gl.ReadBuffer(ReadBufferMode.None);
            var status = _gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            Valid = status == GLEnum.FramebufferComplete && _gl.GetError() == GLEnum.NoError;
            if (!Valid)
            {
                Log.Warn("Shadow map (" + Size + "x" + Cascades + ") not supported: " + status + " - shadows disabled");
                Release();
                Cascades = 0;
            }
            else Log.Info("Shadows: " + Cascades + " cascade(s) " + Size + "px, PCF " + PcfTaps);
            return Valid;
        }

        /// <summary>Computes cascade matrices for this frame.</summary>
        public void Update(Camera cam, Vector3 sunDir)
        {
            if (!Valid) return;
            float far = Math.Min(MaxDistance, cam.Far);
            float near = Math.Max(cam.Near, 0.05f);
            float lambda = 0.8f;
            Vector3 L = Vector3.Normalize(sunDir.LengthSquared() > 1e-6f ? sunDir : Vector3.UnitY);
            Vector3 fwd = cam.Forward;
            Vector3 right = Vector3.Cross(fwd, cam.Up);
            if (right.LengthSquared() < 1e-6f) right = Vector3.UnitX;
            right = Vector3.Normalize(right);
            Vector3 up = Vector3.Cross(right, fwd);
            float tanY = (float)Math.Tan(cam.FovDegrees * Math.PI / 360.0);
            float tanX = tanY * cam.Aspect;
            float splitNear = near;
            Vector3 lightUp = Math.Abs(L.Y) > 0.98f ? Vector3.UnitZ : Vector3.UnitY;
            for (int c = 0; c < Cascades; c++)
            {
                float p = (c + 1f) / Cascades;
                float logSplit = near * (float)Math.Pow(far / near, p);
                float linSplit = near + (far - near) * p;
                float splitFar = lambda * logSplit + (1 - lambda) * linSplit;
                if (c == Cascades - 1) splitFar = far;
                int k = 0;
                for (int z = 0; z < 2; z++)
                {
                    float d = z == 0 ? splitNear : splitFar;
                    Vector3 center = cam.Position + fwd * d;
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sy = -1; sy <= 1; sy += 2)
                            _corners[k++] = center + right * (sx * tanX * d) + up * (sy * tanY * d);
                }
                Vector3 sc = Vector3.Zero;
                for (int i = 0; i < 8; i++) sc += _corners[i];
                sc /= 8f;
                float r = 0;
                for (int i = 0; i < 8; i++) r = Math.Max(r, Vector3.Distance(sc, _corners[i]));
                r = (float)Math.Ceiling(r * 8f) / 8f;
                float back = 260f; // casters between the sun and the slice (tall trees, hills)
                Matrix4x4 view = Matrix4x4.CreateLookAt(sc + L * (r + back), sc, lightUp);
                Matrix4x4 proj = Matrix4x4.CreateOrthographicOffCenter(-r, r, -r, r, 0.5f, 2f * r + back + 40f);
                Matrix4x4 vp = view * proj;
                // snap to texels
                Vector4 o = Vector4.Transform(new Vector4(0, 0, 0, 1), vp);
                float half = Size * 0.5f;
                float ox = o.X * half, oy = o.Y * half;
                float dx = ((float)Math.Round(ox) - ox) / half, dy = ((float)Math.Round(oy) - oy) / half;
                proj.M41 += dx; proj.M42 += dy;
                ViewProj[c] = view * proj;
                SphereCenter[c] = sc;
                SphereRadius[c] = r;
                SetComponent(ref CascadeFar, c, splitFar);
                SetComponent(ref TexelWorld, c, 2f * r / Size);
                splitNear = splitFar;
            }
            for (int c = Cascades; c < 4; c++) SetComponent(ref CascadeFar, c, 1e9f);
        }

        static void SetComponent(ref Vector4 v, int i, float f)
        {
            switch (i) { case 0: v.X = f; break; case 1: v.Y = f; break; case 2: v.Z = f; break; default: v.W = f; break; }
        }

        /// <summary>True if a world-space sphere can cast into cascade c (ortho box test, extended towards the sun).</summary>
        public bool SphereInCascade(int c, Vector3 center, float radius)
        {
            var p = Vector4.Transform(new Vector4(center, 1f), ViewProj[c]);
            float rx = radius / SphereRadius[c];
            if (p.X < -1 - rx || p.X > 1 + rx || p.Y < -1 - rx || p.Y > 1 + rx) return false;
            // z in [-1,1] after ortho; anything beyond the far side cannot cast onto the slice
            float rz = radius / (SphereRadius[c] + 150f);
            return p.Z <= 1 + rz;
        }

        public void BeginCascade(int c)
        {
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
            _gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, _tex, 0, c);
            _gl.Viewport(0, 0, (uint)Size, (uint)Size);
            _gl.Clear(ClearBufferMask.DepthBufferBit);
        }

        public void Bind(int unit)
        {
            _gl.ActiveTexture(TextureUnit.Texture0 + unit);
            _gl.BindTexture(TextureTarget.Texture2DArray, _tex);
        }

        /// <summary>Texture handle of the depth array (for a second, non-comparing binding used by PCSS blocker search).</summary>
        public uint Handle { get { return _tex; } }

        void Release()
        {
            if (_fbo != 0) { _gl.DeleteFramebuffer(_fbo); _fbo = 0; }
            if (_tex != 0) { _gl.DeleteTexture(_tex); _tex = 0; }
            Valid = false;
        }

        public void Dispose() { Release(); }
    }
}
