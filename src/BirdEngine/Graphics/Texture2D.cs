using System;
using BirdGame.Common;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    public sealed unsafe class Texture2D : IDisposable
    {
        readonly GL _gl;
        public uint Handle { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }

        /// <summary>Anisotropic filtering requested for new mipmapped textures (8 by default, 16 = max on Extreme texture quality).</summary>
        public static float AnisotropyLevel = 8f;

        public Texture2D(GL gl, int width, int height, byte[] rgba, bool mipmaps = true, bool repeat = true, bool srgb = false, bool linear = true)
        {
            _gl = gl; Width = width; Height = height;
            Handle = gl.GenTexture();
            gl.BindTexture(TextureTarget.Texture2D, Handle);
            gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
            var internalFmt = srgb ? InternalFormat.Srgb8Alpha8 : InternalFormat.Rgba8;
            fixed (byte* p = rgba)
                gl.TexImage2D(TextureTarget.Texture2D, 0, internalFmt, (uint)width, (uint)height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, p);
            var wrap = repeat ? GLEnum.Repeat : GLEnum.ClampToEdge;
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)wrap);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)wrap);
            if (mipmaps)
            {
                gl.GenerateMipmap(TextureTarget.Texture2D);
                gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.LinearMipmapLinear);
                gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)(linear ? GLEnum.Linear : GLEnum.Nearest));
                if (GLDevice.HasAnisotropic)
                    gl.TexParameter(TextureTarget.Texture2D, (TextureParameterName)0x84FE, Math.Min(AnisotropyLevel, GLDevice.MaxAnisotropy));
            }
            else
            {
                gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)(linear ? GLEnum.Linear : GLEnum.Nearest));
                gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)(linear ? GLEnum.Linear : GLEnum.Nearest));
            }
        }

        /// <summary>
        /// World surfaces: mip chain built here. Cut-outs keep their coverage in every mip (leaves do not thin out with distance), and the
        /// driver compresses on upload where it can: BC1 / BC3 (S3TC) for colour, BC5 (RGTC, core GL 3.0) for normals; 4-8x less memory.
        /// </summary>
        Texture2D(GL gl, int width, int height, byte[] rgba, bool repeat, bool normal)
        {
            _gl = gl; Width = width; Height = height;
            float cover = 0f;
            bool alpha = false;
            for (int i = 3; i < rgba.Length; i += 4) { if (rgba[i] < 250) alpha = true; if (rgba[i] > 107) cover++; }
            cover /= width * height;
            var plain = InternalFormat.Rgba8;
            var packed = normal ? InternalFormat.CompressedRGRgtc2 : alpha ? InternalFormat.CompressedRgbaS3TCDxt5Ext : InternalFormat.CompressedRgbS3TCDxt1Ext;
            if (!normal && !GLDevice.HasS3tc) packed = plain;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                while (gl.GetError() != GLEnum.NoError) { }
                Handle = gl.GenTexture();
                gl.ActiveTexture(TextureUnit.Texture0);
                gl.BindTexture(TextureTarget.Texture2D, Handle);
                gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
                byte[] level = rgba; int w = width, h = height, l = 0;
                while (true)
                {
                    byte[] up = alpha && l > 0 && !normal ? KeepCoverage(level, cover) : level;
                    fixed (byte* p = up) gl.TexImage2D(TextureTarget.Texture2D, l, attempt == 0 ? packed : plain, (uint)w, (uint)h, 0, PixelFormat.Rgba, PixelType.UnsignedByte, p);
                    if (w == 1 && h == 1) break;
                    level = Downsample(level, ref w, ref h);
                    l++;
                }
                gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, l);
                if (gl.GetError() == GLEnum.NoError) break;
                gl.DeleteTexture(Handle);
            }
            var wrap = repeat ? GLEnum.Repeat : GLEnum.ClampToEdge;
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)wrap);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)wrap);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.LinearMipmapLinear);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
            if (GLDevice.HasAnisotropic) gl.TexParameter(TextureTarget.Texture2D, (TextureParameterName)0x84FE, Math.Min(AnisotropyLevel, GLDevice.MaxAnisotropy));
        }

        /// <summary>Scales alpha so that as many texels pass the alpha test (0.42) as in the full image.</summary>
        static byte[] KeepCoverage(byte[] src, float cover)
        {
            var hist = new int[256];
            for (int i = 3; i < src.Length; i += 4) hist[src[i]]++;
            int want = (int)(cover * src.Length / 4), n = 0, cut = 255;
            while (cut > 1 && n + hist[cut] < want) n += hist[cut--];
            float k = 107f / Math.Max(8, cut);
            if (k < 1.02f && k > 0.98f) return src;
            var dst = (byte[])src.Clone();
            for (int i = 3; i < dst.Length; i += 4) dst[i] = (byte)Math.Min(255f, src[i] * k);
            return dst;
        }

        /// <summary>Loads an image file. maxSize downsamples large textures (Low texture quality).</summary>
        public static Texture2D FromFile(GL gl, string path, bool mipmaps = true, bool repeat = true, bool srgb = false, int maxSize = 4096)
        {
            int w, h;
            byte[] data = ImageIO.LoadRgba(path, out w, out h);
            while (w > maxSize || h > maxSize) { data = Downsample(data, ref w, ref h); }
            string name = path.Replace('\\', '/');
            if (mipmaps && !srgb && w >= 256 && h >= 256 && (name.Contains("/nature/") || name.Contains("/terrain/"))) return new Texture2D(gl, w, h, data, repeat, name.Contains("_normal"));
            return new Texture2D(gl, w, h, data, mipmaps, repeat, srgb);
        }

        /// <summary>1x1 solid texture.</summary>
        public static Texture2D Solid(GL gl, byte r, byte g, byte b, byte a = 255)
        {
            return new Texture2D(gl, 1, 1, new[] { r, g, b, a }, mipmaps: false, repeat: true); // named: the private overload for world surfaces has the same parameter types (it made "white" lose its blue)
        }

        static byte[] Downsample(byte[] src, ref int w, ref int h)
        {
            int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
            var dst = new byte[nw * nh * 4];
            for (int y = 0; y < nh; y++)
                for (int x = 0; x < nw; x++)
                    for (int c = 0; c < 4; c++)
                    {
                        int sx = Math.Min(w - 1, x * 2), sy = Math.Min(h - 1, y * 2);
                        int sx1 = Math.Min(w - 1, sx + 1), sy1 = Math.Min(h - 1, sy + 1);
                        int sum = src[(sy * w + sx) * 4 + c] + src[(sy * w + sx1) * 4 + c] + src[(sy1 * w + sx) * 4 + c] + src[(sy1 * w + sx1) * 4 + c];
                        dst[(y * nw + x) * 4 + c] = (byte)(sum / 4);
                    }
            w = nw; h = nh;
            return dst;
        }

        public void Bind(int unit)
        {
            _gl.ActiveTexture(TextureUnit.Texture0 + unit);
            _gl.BindTexture(TextureTarget.Texture2D, Handle);
        }

        public void Dispose() { if (Handle != 0) { _gl.DeleteTexture(Handle); Handle = 0; } }
    }
}
