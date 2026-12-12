using System;
using System.Numerics;

namespace BirdEngine.MathUtil
{
    /// <summary>Math helpers. Engine convention: Y is up, -Z is "forward" for cameras, +Z forward for characters (yaw 0 faces +Z).</summary>
    public static class MathX
    {
        public const float Pi = (float)Math.PI;
        public const float TwoPi = (float)(Math.PI * 2);
        public const float Deg2Rad = (float)(Math.PI / 180.0);
        public const float Rad2Deg = (float)(180.0 / Math.PI);

        public static float Clamp(float v, float min, float max) { return v < min ? min : v > max ? max : v; }
        public static int Clamp(int v, int min, int max) { return v < min ? min : v > max ? max : v; }
        public static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        public static float InverseLerp(float a, float b, float v) { return Math.Abs(b - a) < 1e-6f ? 0f : (v - a) / (b - a); }
        public static float SmoothStep(float e0, float e1, float x) { float t = Clamp01((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t); }
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) { return a + (b - a) * t; }
        public static Vector4 Lerp(Vector4 a, Vector4 b, float t) { return a + (b - a) * t; }

        /// <summary>Frame-rate independent exponential smoothing: approach target with the given "sharpness" (1/s).</summary>
        public static float Damp(float current, float target, float sharpness, float dt) { return Lerp(current, target, 1f - (float)Math.Exp(-sharpness * dt)); }
        public static Vector3 Damp(Vector3 current, Vector3 target, float sharpness, float dt) { return Vector3.Lerp(current, target, 1f - (float)Math.Exp(-sharpness * dt)); }

        public static float WrapAngle(float a)
        {
            while (a > Pi) a -= TwoPi;
            while (a < -Pi) a += TwoPi;
            return a;
        }

        public static float DampAngle(float current, float target, float sharpness, float dt)
        {
            float delta = WrapAngle(target - current);
            return current + delta * (1f - (float)Math.Exp(-sharpness * dt));
        }

        public static Vector3 SafeNormalize(Vector3 v, Vector3 fallback)
        {
            float l = v.Length();
            return l > 1e-6f ? v / l : fallback;
        }

        /// <summary>Direction for yaw (around Y) and pitch (up positive). Yaw 0 = +Z.</summary>
        public static Vector3 DirectionFromYawPitch(float yaw, float pitch)
        {
            float cp = (float)Math.Cos(pitch);
            return new Vector3((float)Math.Sin(yaw) * cp, (float)Math.Sin(pitch), (float)Math.Cos(yaw) * cp);
        }

        public static Vector4 ColorFromHex(uint rgb, float a = 1f)
        {
            return new Vector4(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
        }

        public static Vector4 WithAlpha(Vector4 c, float a) { return new Vector4(c.X, c.Y, c.Z, a); }
    }

    /// <summary>Deterministic, seedable random (xorshift). Same seed -> same world on every PC.</summary>
    public sealed class Rng
    {
        uint _s;
        public Rng(int seed) { _s = (uint)seed * 2654435761u + 0x9E3779B9u; if (_s == 0) _s = 1; Next(); }
        public uint Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s; }
        public float NextFloat() { return (Next() & 0xFFFFFF) / 16777216f; }
        public float Range(float min, float max) { return min + (max - min) * NextFloat(); }
        public int Range(int minInclusive, int maxExclusive) { return minInclusive + (int)(Next() % (uint)Math.Max(1, maxExclusive - minInclusive)); }
        public bool Chance(float p) { return NextFloat() < p; }
        public Vector3 InsideUnitSphere()
        {
            while (true)
            {
                var v = new Vector3(Range(-1f, 1f), Range(-1f, 1f), Range(-1f, 1f));
                if (v.LengthSquared() <= 1f) return v;
            }
        }
    }

    /// <summary>Gradient (Perlin-style) noise + fBm. Deterministic for a given seed.</summary>
    public sealed class Noise
    {
        readonly int[] _p = new int[512];

        public Noise(int seed)
        {
            var r = new Rng(seed);
            var perm = new int[256];
            for (int i = 0; i < 256; i++) perm[i] = i;
            for (int i = 255; i > 0; i--) { int j = (int)(r.Next() % (uint)(i + 1)); int t = perm[i]; perm[i] = perm[j]; perm[j] = t; }
            for (int i = 0; i < 512; i++) _p[i] = perm[i & 255];
        }

        static float Fade(float t) { return t * t * t * (t * (t * 6 - 15) + 10); }
        static float Grad(int h, float x, float y)
        {
            switch (h & 7)
            {
                case 0: return x + y; case 1: return -x + y; case 2: return x - y; case 3: return -x - y;
                case 4: return x; case 5: return -x; case 6: return y; default: return -y;
            }
        }

        /// <summary>2D noise in roughly [-1, 1].</summary>
        public float Sample(float x, float y)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            float xf = x - xi, yf = y - yi;
            xi &= 255; yi &= 255;
            float u = Fade(xf), v = Fade(yf);
            int aa = _p[_p[xi] + yi], ab = _p[_p[xi] + yi + 1], ba = _p[_p[xi + 1] + yi], bb = _p[_p[xi + 1] + yi + 1];
            float x1 = MathX.Lerp(Grad(aa, xf, yf), Grad(ba, xf - 1, yf), u);
            float x2 = MathX.Lerp(Grad(ab, xf, yf - 1), Grad(bb, xf - 1, yf - 1), u);
            return MathX.Lerp(x1, x2, v) * 0.7071f * 1.4142f;
        }

        /// <summary>Fractal Brownian motion, roughly [-1, 1].</summary>
        public float Fbm(float x, float y, int octaves, float lacunarity = 2f, float gain = 0.5f)
        {
            float sum = 0, amp = 1, norm = 0, f = 1;
            for (int i = 0; i < octaves; i++) { sum += Sample(x * f, y * f) * amp; norm += amp; amp *= gain; f *= lacunarity; }
            return sum / norm;
        }

        /// <summary>Ridged multifractal in [0, 1] — good for hills.</summary>
        public float Ridged(float x, float y, int octaves)
        {
            float sum = 0, amp = 0.5f, f = 1, norm = 0;
            for (int i = 0; i < octaves; i++) { float n = 1f - Math.Abs(Sample(x * f, y * f)); sum += n * n * amp; norm += amp; amp *= 0.5f; f *= 2f; }
            return sum / norm;
        }
    }
}
