using System;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    /// <summary>
    /// Small runtime-generated fallback textures used when an optional asset is missing
    /// (e.g. textures/sky/clouds.png, textures/water/water_normal.png). Deterministic, tileable.
    /// </summary>
    public static class ProceduralTextures
    {
        /// <summary>Tileable fBm value noise in [0,1], size x size.</summary>
        public static float[] TileableFbm(int size, int baseCells, int octaves, int seed, float gain = 0.5f)
        {
            var result = new float[size * size];
            float amp = 1f, norm = 0f;
            int cells = baseCells;
            for (int o = 0; o < octaves; o++)
            {
                var lattice = new float[cells * cells];
                uint s = (uint)(seed * 7919 + o * 104729 + 1);
                for (int i = 0; i < lattice.Length; i++) { s ^= s << 13; s ^= s >> 17; s ^= s << 5; lattice[i] = (s & 0xFFFF) / 65535f; }
                for (int y = 0; y < size; y++)
                {
                    float fy = (float)y / size * cells;
                    int y0 = (int)Math.Floor(fy); float ty = fy - y0; ty = ty * ty * (3 - 2 * ty);
                    int y1 = (y0 + 1) % cells; y0 %= cells;
                    for (int x = 0; x < size; x++)
                    {
                        float fx = (float)x / size * cells;
                        int x0 = (int)Math.Floor(fx); float tx = fx - x0; tx = tx * tx * (3 - 2 * tx);
                        int x1 = (x0 + 1) % cells; x0 %= cells;
                        float a = lattice[y0 * cells + x0], b = lattice[y0 * cells + x1], c = lattice[y1 * cells + x0], d = lattice[y1 * cells + x1];
                        float v = (a + (b - a) * tx) + ((c + (d - c) * tx) - (a + (b - a) * tx)) * ty;
                        result[y * size + x] += v * amp;
                    }
                }
                norm += amp; amp *= gain; cells *= 2;
            }
            for (int i = 0; i < result.Length; i++) result[i] /= norm;
            return result;
        }

        /// <summary>Greyscale cloud texture (R=G=B=density).</summary>
        public static Texture2D Clouds(GL gl, int size = 256)
        {
            var n = TileableFbm(size, 4, 5, 11, 0.55f);
            // stretch contrast
            float mn = 1, mx = 0;
            foreach (var v in n) { mn = Math.Min(mn, v); mx = Math.Max(mx, v); }
            var rgba = new byte[size * size * 4];
            for (int i = 0; i < n.Length; i++)
            {
                float v = (n[i] - mn) / Math.Max(1e-4f, mx - mn);
                byte b = (byte)(Math.Max(0f, Math.Min(1f, v)) * 255);
                rgba[i * 4] = b; rgba[i * 4 + 1] = b; rgba[i * 4 + 2] = b; rgba[i * 4 + 3] = 255;
            }
            return new Texture2D(gl, size, size, rgba, true, true);
        }

        /// <summary>Tangent-space normal map (OpenGL +Y) derived from tileable noise ripples.</summary>
        public static Texture2D WaterNormal(GL gl, int size = 256)
        {
            var h = TileableFbm(size, 8, 4, 23, 0.5f);
            var rgba = new byte[size * size * 4];
            float strength = 6f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float l = h[y * size + (x - 1 + size) % size], r = h[y * size + (x + 1) % size];
                    float u = h[((y - 1 + size) % size) * size + x], d = h[((y + 1) % size) * size + x];
                    float nx = (l - r) * strength, ny = (d - u) * strength, nz = 1f;
                    float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    int i = (y * size + x) * 4;
                    rgba[i] = (byte)((nx / len * 0.5f + 0.5f) * 255);
                    rgba[i + 1] = (byte)((ny / len * 0.5f + 0.5f) * 255);
                    rgba[i + 2] = (byte)((nz / len * 0.5f + 0.5f) * 255);
                    rgba[i + 3] = 255;
                }
            return new Texture2D(gl, size, size, rgba, true, true);
        }
    }
}
