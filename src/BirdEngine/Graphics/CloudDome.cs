using System;
using System.Numerics;
using System.Threading.Tasks;
using BirdGame.Common;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    /// <summary>
    /// Ray-marched clouds as a picture of the whole sky (Medium and up, by day). One strip per frame is drawn into the back picture; when it is
    /// complete the pictures are swapped. Between swaps the lookup is shifted with the wind, so the drift is smooth. Sky and water reflections read it.
    /// </summary>
    sealed unsafe class CloudDome : IDisposable
    {
        const int N = 64;
        int Strips = 48;
        /// <summary>Metres of drift per unit of Lighting.CloudSpeed.</summary>
        public const float DriftScale = 4000f;
        readonly GL _gl;
        uint _noise;
        RenderTarget _front, _back;
        int _strip = 48, _size, _seed;
        Vector2 _frontDrift, _backDrift;
        Task<byte[]> _gen;
        public bool Ready { get; private set; }

        public CloudDome(GL gl) { _gl = gl; _gen = Task.Run((Func<byte[]>)MakeNoise); }

        /// <summary>Metres the clouds have moved since the visible picture was made.</summary>
        public Vector2 Shift(Vector2 drift) { return drift - _frontDrift; }

        /// <summary>Draws the next strip (everything the first time). prepare sets the common uniforms of the program.</summary>
        public void Update(ShaderProgram s, uint vao, int size, int steps, float coverage, Vector2 drift, Action<ShaderProgram> prepare, bool fine)
        {
            if (_noise == 0) Upload();
            if (size != _size)
            {
                if (_front != null) { _front.Dispose(); _back.Dispose(); }
                _front = new RenderTarget(_gl, size, size, TargetFormat.Rgba16F, true, false, 0);
                _back = new RenderTarget(_gl, size, size, TargetFormat.Rgba16F, true, false, 0);
                _size = size; Ready = false; Strips = fine ? 96 : 48; _strip = Strips;
            }
            if (!_front.Valid || !_back.Valid) return;
            // the first picture is averaged from several passes at once, later ones refine it strip by strip
            int passes = fine ? 2 : 4; // short steps leave little noise
            for (int pass = Ready ? passes - 1 : 0; pass < passes; pass++) Strip(s, vao, size, steps, coverage, drift, prepare, fine, pass);
            Ready = true;
        }

        void Strip(ShaderProgram s, uint vao, int size, int steps, float coverage, Vector2 drift, Action<ShaderProgram> prepare, bool fine, int pass)
        {
            if (_strip >= Strips) { _strip = 0; _backDrift = drift; _seed++; }
            int first = _strip, count = Ready ? 1 : Strips;
            _back.Bind();
            _gl.Disable(EnableCap.DepthTest); _gl.Disable(EnableCap.Blend); _gl.Disable(EnableCap.CullFace); _gl.DepthMask(false);
            _gl.Enable(EnableCap.ScissorTest);
            int y0 = size * first / Strips, y1 = size * (first + count) / Strips;
            _gl.Scissor(0, y0, (uint)size, (uint)(y1 - y0));
            s.Use();
            prepare(s);
            _gl.ActiveTexture(TextureUnit.Texture0); _gl.BindTexture(TextureTarget.Texture3D, _noise);
            _front.BindColor(1);
            s.Set("uPrev", 1); s.Set("uPrevShift", _backDrift - _frontDrift); s.Set("uSeed", (float)(_seed % 64));
            s.Set("uBlend", Ready ? (fine ? 0.45f : 0.3f) : 1f / (pass + 1));
            s.Set("uNoise", 0); s.Set("uDrift", _backDrift); s.Set("uCoverage", coverage); s.Set("uSteps", steps); s.Set("uFine", fine ? 1 : 0);
            _gl.BindVertexArray(vao);
            _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
            _gl.Disable(EnableCap.ScissorTest);
            _strip += count;
            if (_strip >= Strips) { var t = _front; _front = _back; _back = t; _frontDrift = _backDrift; }
        }

        public void Bind(int unit) { _front.BindColor(unit); }

        void Upload()
        {
            var data = _gen.Result; _gen = null;
            _noise = _gl.GenTexture();
            _gl.ActiveTexture(TextureUnit.Texture0);
            _gl.BindTexture(TextureTarget.Texture3D, _noise);
            _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
            fixed (byte* p = data) _gl.TexImage3D(TextureTarget.Texture3D, 0, InternalFormat.RG8, N, N, N, 0, PixelFormat.RG, PixelType.UnsignedByte, p);
            _gl.GenerateMipmap(TextureTarget.Texture3D);
            _gl.TexParameter(TextureTarget.Texture3D, TextureParameterName.TextureMinFilter, (int)GLEnum.Linear);
            _gl.TexParameter(TextureTarget.Texture3D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
        }

        // Tileable inverted Worley noise: round billows. r: 4, 8, 16 cells; g: 8, 16, 32 cells.
        static byte[] MakeNoise()
        {
            var g = new[] { Points(4, 1), Points(8, 2), Points(16, 3), Points(32, 4) };
            int[] c = { 4, 8, 16, 32 };
            var d = new byte[N * N * N * 2];
            Parallel.For(0, N, z =>
            {
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        var p = new Vector3(x, y, z) / N;
                        float a = Worley(g[0], c[0], p), b = Worley(g[1], c[1], p), e = Worley(g[2], c[2], p), f = Worley(g[3], c[3], p);
                        int o = (z * N * N + y * N + x) * 2;
                        d[o] = Byte(a * 0.60f + b * 0.27f + e * 0.13f);
                        d[o + 1] = Byte(b * 0.55f + e * 0.30f + f * 0.15f);
                    }
            });
            return d;
        }

        static byte Byte(float v) { return (byte)Math.Max(0f, Math.Min(255f, v * 255f)); }

        static Vector3[] Points(int n, int seed)
        {
            var r = new Random(seed * 7919);
            var a = new Vector3[n * n * n];
            for (int i = 0; i < a.Length; i++) a[i] = new Vector3((float)r.NextDouble(), (float)r.NextDouble(), (float)r.NextDouble());
            return a;
        }

        static float Worley(Vector3[] pts, int n, Vector3 p)
        {
            p *= n;
            int ix = (int)p.X, iy = (int)p.Y, iz = (int)p.Z;
            float best = 9f;
            for (int dz = -1; dz <= 1; dz++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = ix + dx, y = iy + dy, z = iz + dz;
                        var q = pts[((z + n) % n * n + (y + n) % n) * n + (x + n) % n] + new Vector3(x, y, z) - p;
                        float l = q.LengthSquared();
                        if (l < best) best = l;
                    }
            return Math.Max(0f, 1f - (float)Math.Sqrt(best) * 1.05f);
        }

        public void Dispose()
        {
            if (_noise != 0) { _gl.DeleteTexture(_noise); _noise = 0; }
            if (_front != null) { _front.Dispose(); _back.Dispose(); _front = _back = null; }
        }
    }
}
