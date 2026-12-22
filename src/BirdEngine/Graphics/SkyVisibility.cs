using System;
using System.Numerics;
using BirdGame.Common;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    /// <summary>
    /// Super / Extreme: how much sky every point near the camera sees, and the coloured light that comes through the canopy instead. A 3D grid
    /// (84 x 28 x 84 m) that moves with the camera; one depth map from one sky direction per frame, 24 directions in turn.
    /// Makes the inside of a forest an inside: darker and greener than the clearing, without any screen-space guessing.
    /// </summary>
    sealed unsafe class SkyVisibility : IDisposable
    {
        public const int NX = 48, NY = 16, NZ = 48, Directions = 24;
        public static readonly Vector3 Extent = new Vector3(84f, 28f, 84f);
        const int MapSize = 256;
        readonly GL _gl;
        readonly uint[] _tex = new uint[4]; // [set * 2 + target]
        uint _fbo;
        int _set, _dir;
        bool _filled;
        Vector3 _origin;
        public RenderTarget Map { get; private set; }
        public bool Valid { get; private set; }
        public Matrix4x4 ViewProj { get; private set; }
        public Vector3 Direction { get; private set; }
        public Vector3 Origin { get { return _origin; } }
        /// <summary>Directions to render now: all of them after a jump, otherwise one.</summary>
        public int Pending { get; private set; }
        Vector3 _newOrigin;

        public SkyVisibility(GL gl)
        {
            _gl = gl;
            Map = new RenderTarget(gl, MapSize, MapSize, TargetFormat.Rgba8, true, true, 0);
            while (gl.GetError() != GLEnum.NoError) { }
            for (int i = 0; i < 4; i++)
            {
                _tex[i] = gl.GenTexture();
                gl.BindTexture(TextureTarget.Texture3D, _tex[i]);
                gl.TexImage3D(TextureTarget.Texture3D, 0, InternalFormat.Rgba16f, NX, NY, NZ, 0, PixelFormat.Rgba, PixelType.Float, null);
                gl.TexParameter(TextureTarget.Texture3D, TextureParameterName.TextureMinFilter, (int)GLEnum.Linear);
                gl.TexParameter(TextureTarget.Texture3D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
                gl.TexParameter(TextureTarget.Texture3D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
                gl.TexParameter(TextureTarget.Texture3D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);
                gl.TexParameter(TextureTarget.Texture3D, TextureParameterName.TextureWrapR, (int)GLEnum.ClampToEdge);
            }
            _fbo = gl.GenFramebuffer();
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
            Attach(0, 0);
            var bufs = stackalloc DrawBufferMode[2]; bufs[0] = DrawBufferMode.ColorAttachment0; bufs[1] = DrawBufferMode.ColorAttachment1;
            gl.DrawBuffers(2, bufs);
            Valid = Map.Valid && gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer) == GLEnum.FramebufferComplete && gl.GetError() == GLEnum.NoError;
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            if (!Valid) Log.Warn("Sky visibility grid unsupported - uniform sky light");
        }

        void Attach(int set, int slice)
        {
            // grid axes: texture x = world x, texture y = height, texture z = world z; rendered slices are layers of z
            _gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, _tex[set * 2], 0, slice);
            _gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment1, _tex[set * 2 + 1], 0, slice);
        }

        public void BeginFrame(Vector3 cam)
        {
            Vector3 cell = new Vector3(Extent.X / NX, Extent.Y / NY, Extent.Z / NZ);
            Vector3 o = cam + new Vector3(0, 6f, 0) - Extent * 0.5f;
            _newOrigin = new Vector3((float)Math.Round(o.X / cell.X) * cell.X, (float)Math.Round(o.Y / cell.Y) * cell.Y, (float)Math.Round(o.Z / cell.Z) * cell.Z);
            if (!_filled || (_newOrigin - _origin).Length() > 30f) { _filled = false; Pending = Directions; } else Pending = 1;
        }

        public void NextDirection(Vector3 cam)
        {
            // cosine-weighted would starve the horizon that lights trunks: uniform over the hemisphere, golden-angle spiral
            _dir = (_dir + 7) % Directions;
            float y = 0.06f + 0.92f * (_dir + 0.5f) / Directions, a = _dir * 2.3999632f, c = (float)Math.Sqrt(1f - y * y);
            Direction = new Vector3(c * (float)Math.Cos(a), y, c * (float)Math.Sin(a));
            Vector3 centre = cam + new Vector3(0, 4f, 0);
            Matrix4x4 view = Matrix4x4.CreateLookAt(centre + Direction * 90f, centre, Math.Abs(Direction.Y) > 0.95f ? Vector3.UnitX : Vector3.UnitY);
            ViewProj = view * Matrix4x4.CreateOrthographicOffCenter(-46f, 46f, -46f, 46f, 1f, 180f);
        }

        public void Accumulate(ShaderProgram s, uint vao, Vector3 leafSun, Vector3 leafSky, int index)
        {
            int dst = 1 - _set;
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
            _gl.Viewport(0, 0, NX, NY);
            s.Use();
            Map.BindDepth(2); Map.BindColor(3);
            _gl.ActiveTexture(TextureUnit.Texture4); _gl.BindTexture(TextureTarget.Texture3D, _tex[_set * 2]);
            _gl.ActiveTexture(TextureUnit.Texture5); _gl.BindTexture(TextureTarget.Texture3D, _tex[_set * 2 + 1]);
            s.Set("uDepthMap", 2); s.Set("uColorMap", 3); s.Set("uOld0", 4); s.Set("uOld1", 5);
            s.Set("uDirVP", ViewProj); s.Set("uDir", Direction);
            s.Set("uOrigin", _newOrigin); s.Set("uExtent", Extent);
            Vector3 sh = _newOrigin - _origin;
            s.Set("uShift", new Vector3(sh.X / Extent.X, sh.Y / Extent.Y, sh.Z / Extent.Z));
            s.Set("uBlend", _filled ? 1.6f / Directions : 1f / (index + 1f));
            s.Set("uLeafSun", leafSun); s.Set("uLeafSky", leafSky);
            _gl.BindVertexArray(vao);
            for (int z = 0; z < NZ; z++)
            {
                Attach(dst, z);
                s.Set("uSlice", (z + 0.5f) / NZ);
                _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
            }
            _set = dst;
            _origin = _newOrigin;
        }

        public void EndFrame() { _filled = true; }

        public void Bind(int unit0, int unit1)
        {
            _gl.ActiveTexture(TextureUnit.Texture0 + unit0); _gl.BindTexture(TextureTarget.Texture3D, _tex[_set * 2]);
            _gl.ActiveTexture(TextureUnit.Texture0 + unit1); _gl.BindTexture(TextureTarget.Texture3D, _tex[_set * 2 + 1]);
        }

        public void Dispose()
        {
            for (int i = 0; i < 4; i++) if (_tex[i] != 0) { _gl.DeleteTexture(_tex[i]); _tex[i] = 0; }
            if (_fbo != 0) { _gl.DeleteFramebuffer(_fbo); _fbo = 0; }
            Map.Dispose();
        }
    }
}
