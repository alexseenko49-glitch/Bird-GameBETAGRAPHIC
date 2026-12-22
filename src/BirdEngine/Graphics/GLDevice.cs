using System;
using BirdGame.Common;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    /// <summary>Global OpenGL access + capability info. Target: OpenGL 3.3 core (Windows 7 era DX10-class GPUs and newer).</summary>
    public static unsafe class GLDevice
    {
        public static GL Gl { get; private set; }
        public static float MaxAnisotropy { get; private set; }
        public static bool HasAnisotropic { get; private set; }
        /// <summary>BC1/BC3 textures (driver compresses on upload). Everything works without them, with 4-8x the texture memory.</summary>
        public static bool HasS3tc { get; private set; }
        public static int MaxTextureSize { get; private set; } = 2048;
        public static int MaxSamples { get; private set; }
        public static int MaxTextureUnits { get; private set; } = 16;
        public static int MaxArrayLayers { get; private set; } = 256;
        public static string Renderer { get; private set; } = "";
        /// <summary>True for software rasterizers (Mesa llvmpipe/softpipe, Microsoft GDI Generic) — used for cheaper defaults.</summary>
        public static bool IsSoftware { get; private set; }

        public static void Init(GL gl)
        {
            Gl = gl;
            HasAnisotropic = gl.IsExtensionPresent("GL_EXT_texture_filter_anisotropic") || gl.IsExtensionPresent("GL_ARB_texture_filter_anisotropic");
            HasS3tc = gl.IsExtensionPresent("GL_EXT_texture_compression_s3tc");
            if (HasAnisotropic)
            {
                float v;
                gl.GetFloat((GLEnum)0x84FF /* MAX_TEXTURE_MAX_ANISOTROPY */, &v);
                MaxAnisotropy = v;
            }
            int iv;
            gl.GetInteger(GLEnum.MaxTextureSize, &iv); MaxTextureSize = iv > 0 ? iv : 2048;
            iv = 0; gl.GetInteger(GLEnum.MaxSamples, &iv); MaxSamples = iv;
            iv = 0; gl.GetInteger(GLEnum.MaxTextureImageUnits, &iv); MaxTextureUnits = iv > 0 ? iv : 16;
            iv = 0; gl.GetInteger(GLEnum.MaxArrayTextureLayers, &iv); MaxArrayLayers = iv > 0 ? iv : 256;
            gl.GetError();
            try { Renderer = gl.GetStringS(StringName.Renderer) ?? ""; } catch (Exception) { Renderer = ""; }
            string r = Renderer.ToLowerInvariant();
            // hardware samples BC1-BC5 for free; software renderers decode every texel (measured: twice the frame time)
            IsSoftware = r.Contains("llvmpipe") || r.Contains("softpipe") || r.Contains("gdi generic") || r.Contains("swrast");
            if (IsSoftware) HasS3tc = false;
        }

        public static void CheckError(string where)
        {
            var e = Gl.GetError();
            if (e != GLEnum.NoError) Log.Warn("GL error " + e + " at " + where);
        }

        /// <summary>Reads the default framebuffer as RGBA8 (bottom-up rows).</summary>
        public static byte[] ReadBackBuffer(int w, int h)
        {
            var data = new byte[w * h * 4];
            Gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, 0);
            Gl.PixelStore(PixelStoreParameter.PackAlignment, 1);
            fixed (byte* p = data) Gl.ReadPixels(0, 0, (uint)w, (uint)h, PixelFormat.Rgba, PixelType.UnsignedByte, p);
            return data;
        }
    }
}
