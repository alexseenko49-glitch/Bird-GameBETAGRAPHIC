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

        public static void Init(GL gl)
        {
            Gl = gl;
            HasAnisotropic = gl.IsExtensionPresent("GL_EXT_texture_filter_anisotropic") || gl.IsExtensionPresent("GL_ARB_texture_filter_anisotropic");
            if (HasAnisotropic)
            {
                float v;
                gl.GetFloat((GLEnum)0x84FF /* MAX_TEXTURE_MAX_ANISOTROPY */, &v);
                MaxAnisotropy = v;
            }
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
