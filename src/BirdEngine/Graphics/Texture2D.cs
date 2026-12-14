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

        /// <summary>Loads an image file. maxSize downsamples large textures (Low texture quality).</summary>
        public static Texture2D FromFile(GL gl, string path, bool mipmaps = true, bool repeat = true, bool srgb = false, int maxSize = 4096)
        {
            int w, h;
            byte[] data = ImageIO.LoadRgba(path, out w, out h);
            while (w > maxSize || h > maxSize) { data = Downsample(data, ref w, ref h); }
            return new Texture2D(gl, w, h, data, mipmaps, repeat, srgb);
        }

        /// <summary>1x1 solid texture.</summary>
        public static Texture2D Solid(GL gl, byte r, byte g, byte b, byte a = 255)
        {
            return new Texture2D(gl, 1, 1, new[] { r, g, b, a }, false, true);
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
