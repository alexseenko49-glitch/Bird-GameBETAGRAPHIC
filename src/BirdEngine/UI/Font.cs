using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using BirdEngine.Graphics;
using Silk.NET.OpenGL;
using StbTrueTypeSharp;

namespace BirdEngine.UI
{
    /// <summary>
    /// TrueType font rendered to texture atlases with stb_truetype. One atlas per pixel size (created on demand).
    /// Characters the font lacks come from the fallback font. Glyph set: Latin, Latin-1, Cyrillic (Russian + Ukrainian) and a few symbols (◆ ✓ • … arrows).
    /// </summary>
    public sealed unsafe class Font : IDisposable
    {
        public sealed class Glyph
        {
            public float U0, V0, U1, V1;
            public float XOff, YOff, W, H, Advance;
        }

        public sealed class SizedAtlas
        {
            public int PixelSize;
            public Texture2D Texture;
            public float Ascent, Descent, LineGap;
            public float Scale;
            public readonly Dictionary<int, Glyph> Glyphs = new Dictionary<int, Glyph>();
        }

        static readonly int[][] Ranges =
        {
            new[] { 0x20, 0x7E }, new[] { 0xA0, 0xFF }, new[] { 0x400, 0x45F }, new[] { 0x490, 0x491 },
            new[] { 0x2013, 0x2014 }, new[] { 0x2018, 0x201E }, new[] { 0x2022, 0x2022 }, new[] { 0x2026, 0x2026 },
            new[] { 0x2190, 0x2193 }, new[] { 0x25B2, 0x25BC }, new[] { 0x25C6, 0x25C7 }, new[] { 0x2605, 0x2606 },
            new[] { 0x2713, 0x2714 }, new[] { 0x2716, 0x2716 }, new[] { 0x2665, 0x2665 }, new[] { 0x2116, 0x2116 },
        };

        readonly GL _gl;
        readonly IntPtr _data;
        readonly Font _fallback;
        readonly Dictionary<long, float> _kern = new Dictionary<long, float>();
        readonly StbTrueType.stbtt_fontinfo _info;
        readonly Dictionary<int, SizedAtlas> _atlases = new Dictionary<int, SizedAtlas>();
        public string Name { get; private set; }

        public Font(GL gl, string path, Font fallback = null)
        {
            _fallback = fallback;
            _gl = gl;
            Name = Path.GetFileNameWithoutExtension(path);
            byte[] bytes = File.ReadAllBytes(path);
            _data = Marshal.AllocHGlobal(bytes.Length);
            Marshal.Copy(bytes, 0, _data, bytes.Length);
            _info = new StbTrueType.stbtt_fontinfo();
            if (StbTrueType.stbtt_InitFont(_info, (byte*)_data, 0) == 0) throw new Exception("Bad font: " + path);
        }

        /// <summary>Returns the atlas for the closest baked size (sizes are bucketed to limit memory).</summary>
        public SizedAtlas Get(float pixelSize)
        {
            int size = Bucket(pixelSize);
            SizedAtlas a;
            if (!_atlases.TryGetValue(size, out a)) { a = Bake(size); _atlases[size] = a; }
            return a;
        }

        static int Bucket(float px)
        {
            int[] sizes = { 12, 14, 16, 18, 20, 24, 28, 32, 40, 48, 56, 64, 80, 96, 128, 160 };
            foreach (int s in sizes) if (px <= s * 1.04f) return s;
            return 160;
        }

        SizedAtlas Bake(int pixelSize)
        {
            var a = new SizedAtlas { PixelSize = pixelSize };
            a.Scale = StbTrueType.stbtt_ScaleForPixelHeight(_info, pixelSize) * 1.06f; // Inter has a tall line box: letters a little larger
            int asc, desc, gap;
            StbTrueType.stbtt_GetFontVMetrics(_info, &asc, &desc, &gap);
            a.Ascent = asc * a.Scale; a.Descent = desc * a.Scale; a.LineGap = gap * a.Scale;

            int atlasW = pixelSize <= 32 ? 512 : pixelSize <= 64 ? 1024 : 2048;
            int atlasH = atlasW;
            var alpha = new byte[atlasW * atlasH];
            int penX = 1, penY = 1, rowH = 0;
            // the fallback's letters are scaled to the same em size
            foreach (var r in Ranges)
            {
                for (int cp = r[0]; cp <= r[1]; cp++)
                {
                    var info = _info; float scale = a.Scale;
                    if (StbTrueType.stbtt_FindGlyphIndex(_info, cp) == 0 && cp != 0x20)
                    {
                        if (_fallback == null || StbTrueType.stbtt_FindGlyphIndex(_fallback._info, cp) == 0) continue;
                        info = _fallback._info; scale = StbTrueType.stbtt_ScaleForPixelHeight(info, pixelSize) * 0.95f;
                    }
                    int x0, y0, x1, y1, adv, lsb;
                    StbTrueType.stbtt_GetCodepointBitmapBox(info, cp, scale, scale, &x0, &y0, &x1, &y1);
                    StbTrueType.stbtt_GetCodepointHMetrics(info, cp, &adv, &lsb);
                    int gw = x1 - x0, gh = y1 - y0;
                    if (penX + gw + 2 >= atlasW) { penX = 1; penY += rowH + 2; rowH = 0; }
                    if (penY + gh + 2 >= atlasH) break; // atlas full: remaining glyphs are skipped
                    if (gw > 0 && gh > 0)
                    {
                        fixed (byte* p = alpha)
                            StbTrueType.stbtt_MakeCodepointBitmap(info, p + penY * atlasW + penX, gw, gh, atlasW, scale, scale, cp);
                    }
                    a.Glyphs[cp] = new Glyph
                    {
                        U0 = (float)penX / atlasW, V0 = (float)penY / atlasH,
                        U1 = (float)(penX + gw) / atlasW, V1 = (float)(penY + gh) / atlasH,
                        XOff = x0, YOff = y0, W = gw, H = gh, Advance = adv * scale,
                    };
                    penX += gw + 2;
                    rowH = Math.Max(rowH, gh);
                }
            }
            var rgba = new byte[atlasW * atlasH * 4];
            for (int i = 0; i < alpha.Length; i++) { rgba[i * 4] = 255; rgba[i * 4 + 1] = 255; rgba[i * 4 + 2] = 255; rgba[i * 4 + 3] = alpha[i]; }
            a.Texture = new Texture2D(_gl, atlasW, atlasH, rgba, false, false, false, true);
            return a;
        }

        public float Kern(SizedAtlas a, int cp1, int cp2)
        {
            long key = ((long)cp1 << 32) | (uint)cp2; float k;
            if (!_kern.TryGetValue(key, out k)) { k = StbTrueType.stbtt_GetCodepointKernAdvance(_info, cp1, cp2); _kern[key] = k; }
            return k * a.Scale;
        }

        public void Dispose()
        {
            foreach (var a in _atlases.Values) a.Texture.Dispose();
            _atlases.Clear();
            Marshal.FreeHGlobal(_data);
        }
    }
}
