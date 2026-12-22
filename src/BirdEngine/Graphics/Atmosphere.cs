using System;
using System.Numerics;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    /// <summary>
    /// Earth atmosphere in one small lookup texture: sky radiance by elevation and angle to the sun (single scattering of Rayleigh, Mie and ozone
    /// plus an isotropic estimate of the higher orders), and from the same integral the sun colour and the light the sky sends onto surfaces.
    /// So horizon, zenith, sun, shade and haze always belong together. CPU only: a few rows per frame when the sun has moved.
    /// Unit: radiance; a surface of albedo a shows a * (Sun * cos + SkyLight).
    /// </summary>
    sealed unsafe class Atmosphere : IDisposable
    {
        public const int W = 48, H = 32;
        const double Rg = 6360e3, Rt = 6460e3;
        /// <summary>Sunlight above the atmosphere / pi. Clear noon then gives about 3 on the ground.</summary>
        const float SunTop = 3.9f;
        static readonly Vector3 BetaR = new Vector3(5.802e-6f, 13.558e-6f, 33.1e-6f), BetaO = new Vector3(0.650e-6f, 1.881e-6f, 0.085e-6f);
        /// <summary>Repeated scattering favours blue: without this the horizon turns greenish.</summary>
        static readonly Vector3 MsColor = new Vector3(0.95f, 1.0f, 1.36f);
        const float BetaMs = 5.5e-6f, BetaMe = 6.1e-6f, MieG = 0.76f;
        readonly GL _gl;
        readonly float[] _data = new float[W * H * 4];
        Vector3 _sunFor = new Vector3(9, 9, 9), _sunWork;
        int _row = H;
        public uint Texture { get; private set; }
        /// <summary>Direct sunlight on the ground / pi (colour and strength).</summary>
        public Vector3 Sun { get; private set; }
        /// <summary>Sky irradiance / pi on surfaces facing up, sideways (mean of all directions).</summary>
        public Vector3 Up { get; private set; }
        public Vector3 Side { get; private set; }

        public Atmosphere(GL gl)
        {
            _gl = gl;
            Texture = gl.GenTexture();
            gl.BindTexture(TextureTarget.Texture2D, Texture);
            gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba16f, W, H, 0, PixelFormat.Rgba, PixelType.Float, null);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.Linear);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);
        }

        /// <summary>Elevation (sin) of a texture row: dense near the horizon, where the colour changes fastest. Must match skyLut() in common.glsl.</summary>
        static float RowY(int j) { float v = j / (H - 1f); return v * v; }

        public void Update(Vector3 sun)
        {
            bool first = _sunFor.X > 5f;
            if (_row >= H)
            {
                if (Vector3.Dot(_sunFor, sun) > 0.99999f && !first) return;
                _sunWork = sun; _row = 0;
            }
            int rows = first ? H : 4;
            for (int k = 0; k < rows && _row < H; k++) ComputeRow(_row++);
            if (_row < H) return;
            _sunFor = _sunWork;
            Sun = Transmittance(2f, _sunWork.Y) * SunTop * Smooth(-0.012f, 0.012f, _sunWork.Y);
            Integrate();
            _gl.ActiveTexture(TextureUnit.Texture0);
            _gl.BindTexture(TextureTarget.Texture2D, Texture);
            fixed (float* p = _data) _gl.TexSubImage2D(TextureTarget.Texture2D, 0, 0, 0, W, H, PixelFormat.Rgba, PixelType.Float, p);
        }

        // column i: azimuth from the sun 0..pi
        void ComputeRow(int j)
        {
            float y = RowY(j), c = (float)Math.Sqrt(Math.Max(0f, 1f - y * y));
            float sy = _sunWork.Y, sc = (float)Math.Sqrt(Math.Max(0f, 1f - sy * sy));
            const int N = 20;
            float h0 = 10f;
            double r0 = Rg + h0, b = r0 * y;
            float len = (float)(-b + Math.Sqrt(b * b - r0 * r0 + Rt * Rt));
            // the scattering coefficients along the ray do not depend on azimuth, only the phase functions do
            Vector3 sumR = Vector3.Zero, sumM = Vector3.Zero, sumMs = Vector3.Zero, tau = Vector3.Zero;
            float tPrev = 0f;
            for (int s = 0; s < N; s++)
            {
                float t1 = len * (float)Math.Pow((s + 1f) / N, 2.2), dt = t1 - tPrev, t = tPrev + dt * 0.4f;
                tPrev = t1;
                double x = c * t, z = r0 + y * t, r = Math.Sqrt(x * x + z * z);
                float h = (float)(r - Rg);
                // mean over azimuth of the sun height at that point is close enough (the ray is short against the earth)
                float mu = (float)((z * sy) / r);
                float dR = (float)Math.Exp(-h / 8000.0), dM = (float)Math.Exp(-h / 1200.0), dO = Math.Max(0f, 1f - Math.Abs(h - 25000f) / 15000f);
                Vector3 ext = BetaR * dR + new Vector3(BetaMe * dM) + BetaO * dO;
                Vector3 mid = Exp(-(tau + ext * dt * 0.5f));
                tau += ext * dt;
                Vector3 ts = Transmittance(h, mu);
                sumR += mid * ts * BetaR * (dR * dt);
                sumM += mid * ts * (BetaMs * dM * dt);
                Vector3 tsSoft = Transmittance(h, mu * 0.6f + 0.22f);
                sumMs += mid * tsSoft * (BetaR * dR + new Vector3(BetaMs * dM)) * dt * Smooth(-0.22f, 0.25f, mu);
            }
            for (int i = 0; i < W; i++)
            {
                float az = 2f * (float)Math.Asin(i / (W - 1f)); // must match skyLut()
                float cos = y * sy + c * sc * (float)Math.Cos(az);
                float pR = 3f / (16f * (float)Math.PI) * (1f + cos * cos);
                float g2 = MieG * MieG;
                float pM = 3f / (8f * (float)Math.PI) * ((1f - g2) * (1f + cos * cos)) / ((2f + g2) * (float)Math.Pow(Math.Max(1f + g2 - 2f * MieG * cos, 1e-4f), 1.5));
                // higher orders: isotropic estimate
                Vector3 L = (sumR * pR + sumM * pM + sumMs * MsColor * (1.0f / (4f * (float)Math.PI))) * (SunTop * (float)Math.PI);
                int o = (j * W + i) * 4;
                _data[o] = L.X; _data[o + 1] = L.Y; _data[o + 2] = L.Z; _data[o + 3] = 1f;
            }
        }

        static Vector3 Transmittance(float h, float mu)
        {
            double r = Rg + Math.Max(h, 0f), b = r * mu, disc = b * b - r * r + Rg * Rg;
            if (mu < 0 && disc > 0) return Vector3.Zero; // below the horizon
            double len = -b + Math.Sqrt(b * b - r * r + Rt * Rt);
            const int N = 12;
            double dR = 0, dM = 0, dO = 0, prev = 0;
            for (int i = 0; i < N; i++)
            {
                double t1 = len * Math.Pow((i + 1.0) / N, 2.0), dt = t1 - prev, t = prev + dt * 0.45;
                prev = t1;
                double hh = Math.Sqrt(r * r + t * t + 2 * b * t) - Rg;
                dR += Math.Exp(-hh / 8000.0) * dt; dM += Math.Exp(-hh / 1200.0) * dt; dO += Math.Max(0.0, 1.0 - Math.Abs(hh - 25000.0) / 15000.0) * dt;
            }
            return Exp(-(BetaR * (float)dR + new Vector3(BetaMe * (float)dM) + BetaO * (float)dO));
        }

        void Integrate()
        {
            Vector3 up = Vector3.Zero, side = Vector3.Zero;
            float wu = 0, ws = 0;
            for (int j = 0; j < H - 1; j++)
            {
                float y0 = RowY(j), y1 = RowY(j + 1), y = (y0 + y1) * 0.5f, dy = y1 - y0, c = (float)Math.Sqrt(1f - y * y);
                Vector3 mean = Vector3.Zero;
                float sw = 0f;
                for (int i = 0; i < W; i++)
                {
                    int o = (j * W + i) * 4;
                    float w = 2f * (float)(Math.Asin(Math.Min(1f, (i + 0.5f) / (W - 1f))) - Math.Asin(Math.Max(0f, (i - 0.5f) / (W - 1f)))); // columns are not equally wide
                    mean += new Vector3(_data[o], _data[o + 1], _data[o + 2]) * w; sw += w;
                }
                mean /= sw;
                up += mean * (y * dy); wu += y * dy;
                side += mean * (c * dy); ws += c * dy;
            }
            Up = up / wu;
            Side = side / ws * 0.5f; // half of what a wall sees is sky
        }

        static Vector3 Exp(Vector3 v) { return new Vector3((float)Math.Exp(v.X), (float)Math.Exp(v.Y), (float)Math.Exp(v.Z)); }
        static float Smooth(float a, float b, float x) { float k = Math.Max(0f, Math.Min(1f, (x - a) / (b - a))); return k * k * (3 - 2 * k); }

        public void Dispose() { if (Texture != 0) { _gl.DeleteTexture(Texture); Texture = 0; } }
    }
}
