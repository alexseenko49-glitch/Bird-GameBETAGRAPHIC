using System;
using System.Numerics;
using BirdGame.Common;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    /// <summary>
    /// The layers of one terrain material as two texture arrays (A = albedo + height, B = normal xy + roughness + occlusion), so six PBR layers
    /// need two of the 16 texture units GL 3.3 guarantees. Packed on the GPU when the material is first drawn; block-compressed when the
    /// driver offers S3TC.
    /// </summary>
    sealed unsafe class TerrainTextures : IDisposable
    {
        public const int MaxLayers = 6;
        readonly GL _gl;
        float _aniso = 8f;
        public uint A { get; private set; }
        public uint B { get; private set; }
        public int Layers { get; private set; }
        public int Size { get; private set; }
        /// <summary>Packed with the natural mean colours of Material.LayerGrade (Super / Extreme).</summary>
        public readonly bool Graded;
        /// <summary>Mean linear albedo per layer (light bounced off the ground).</summary>
        public readonly Vector3[] MeanAlbedo = new Vector3[MaxLayers];

        public TerrainTextures(GL gl, ShaderProgram pack, uint vao, Material m, Texture2D white, Texture2D flat, int size, int quality, bool graded)
        {
            _gl = gl; Graded = graded;
            Layers = Math.Max(1, Math.Min(MaxLayers, m.Layers.Length));
            int largest = 64;
            for (int i = 0; i < Layers; i++) if (m.Layers[i] != null) largest = Math.Max(largest, Math.Max(m.Layers[i].Width, m.Layers[i].Height));
            Size = Math.Min(size, largest);
            int mips = 1; for (int s = Size; s > 1; s >>= 1) mips++;
            uint tmp = gl.GenTexture(), fbo = gl.GenFramebuffer();
            gl.ActiveTexture(TextureUnit.Texture7);
            gl.BindTexture(TextureTarget.Texture2D, tmp);
            gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)Size, (uint)Size, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.LinearMipmapLinear);
            bool compressed = GLDevice.HasS3tc;
            _aniso = size <= 512 ? 2f : quality <= 1 ? 4f : Texture2D.AnisotropyLevel;
            A = MakeArray(mips, ref compressed); B = MakeArray(mips, ref compressed);
            if (B == 0 || A == 0) { if (A != 0) gl.DeleteTexture(A); if (B != 0) gl.DeleteTexture(B); compressed = false; A = MakeArray(mips, ref compressed); B = MakeArray(mips, ref compressed); }

            gl.Disable(EnableCap.DepthTest); gl.Disable(EnableCap.Blend); gl.Disable(EnableCap.CullFace);
            pack.Use(); gl.BindVertexArray(vao);
            pack.Set("uAlbedo", 0); pack.Set("uNormalMap", 1); pack.Set("uOrm", 2);
            var buf = new byte[Size * Size * 4];
            gl.PixelStore(PixelStoreParameter.PackAlignment, 1); gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
            for (int i = 0; i < Layers; i++)
            {
                (m.Layers[i] ?? white).Bind(0);
                (m.LayerNormals != null && i < m.LayerNormals.Length && m.LayerNormals[i] != null ? m.LayerNormals[i] : flat).Bind(1);
                var orm = m.LayerOrms != null && i < m.LayerOrms.Length ? m.LayerOrms[i] : null;
                (orm ?? white).Bind(2);
                pack.Set("uHasOrm", orm != null ? 1 : 0);
                pack.Set("uDefaultRough", i == m.SnowLayer ? 0.55f : 0.92f);
                pack.Set("uGrade", graded && m.LayerGrade != null && i < m.LayerGrade.Length ? m.LayerGrade[i] : Vector4.Zero);
                for (int pass = 0; pass < 2; pass++)
                {
                    gl.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
                    gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, tmp, 0);
                    gl.Viewport(0, 0, (uint)Size, (uint)Size);
                    pack.Set("uPass", pass);
                    gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
                    gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
                    gl.ActiveTexture(TextureUnit.Texture7);
                    gl.BindTexture(TextureTarget.Texture2D, tmp);
                    gl.GenerateMipmap(TextureTarget.Texture2D);
                    gl.BindTexture(TextureTarget.Texture2DArray, pass == 0 ? A : B);
                    for (int l = 0; l < mips; l++)
                    {
                        int s = Math.Max(1, Size >> l);
                        fixed (byte* p = buf)
                        {
                            if (!Platform.Gles) gl.GetTexImage(TextureTarget.Texture2D, l, PixelFormat.Rgba, PixelType.UnsignedByte, p);
                            else
                            {
                                gl.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
                                gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, tmp, l);
                                gl.ReadPixels(0, 0, (uint)s, (uint)s, PixelFormat.Rgba, PixelType.UnsignedByte, p);
                                gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
                            }
                            gl.TexSubImage3D(TextureTarget.Texture2DArray, l, 0, 0, i, (uint)s, (uint)s, 1, PixelFormat.Rgba, PixelType.UnsignedByte, p);
                        }
                        if (l == mips - 1 && pass == 0) MeanAlbedo[i] = new Vector3(Lin(buf[0]), Lin(buf[1]), Lin(buf[2]));
                    }
                }
            }
            gl.DeleteFramebuffer(fbo); gl.DeleteTexture(tmp);
            gl.BindTexture(TextureTarget.Texture2DArray, 0);
            gl.ActiveTexture(TextureUnit.Texture0);
            gl.Enable(EnableCap.DepthTest);
            Log.Info("Terrain textures: " + Layers + " layers " + Size + "x" + Size + (compressed ? " (S3TC)" : "") + ", " + (Bytes(compressed) >> 20) + " MB");
        }

        long Bytes(bool compressed) { return (long)Size * Size * Layers * 2 * (compressed ? 1 : 4) * 4 / 3; }

        static float Lin(byte b) { return (float)Math.Pow(b / 255.0, 2.2); }

        uint MakeArray(int mips, ref bool compressed)
        {
            while (_gl.GetError() != GLEnum.NoError) { }
            uint t = _gl.GenTexture();
            _gl.BindTexture(TextureTarget.Texture2DArray, t);
            for (int l = 0; l < mips; l++)
            {
                uint s = (uint)Math.Max(1, Size >> l);
                _gl.TexImage3D(TextureTarget.Texture2DArray, l, compressed ? InternalFormat.CompressedRgbaS3TCDxt5Ext : InternalFormat.Rgba8, s, s, (uint)Layers, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null);
            }
            _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMaxLevel, mips - 1);
            _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)GLEnum.LinearMipmapLinear);
            _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
            if (GLDevice.HasAnisotropic) _gl.TexParameter(TextureTarget.Texture2DArray, (TextureParameterName)0x84FE, Math.Min(_aniso, GLDevice.MaxAnisotropy));
            if (compressed && _gl.GetError() != GLEnum.NoError) { _gl.DeleteTexture(t); return 0; }
            return t;
        }

        public void Bind(int unitA, int unitB)
        {
            _gl.ActiveTexture(TextureUnit.Texture0 + unitA); _gl.BindTexture(TextureTarget.Texture2DArray, A);
            _gl.ActiveTexture(TextureUnit.Texture0 + unitB); _gl.BindTexture(TextureTarget.Texture2DArray, B);
        }

        public void Dispose()
        {
            if (A != 0) { _gl.DeleteTexture(A); A = 0; }
            if (B != 0) { _gl.DeleteTexture(B); B = 0; }
        }
    }
}
