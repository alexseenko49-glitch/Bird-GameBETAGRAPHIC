using System;
using BirdGame.Common;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    public enum TargetFormat { Rgba8, Rgba16F, R11G11B10F }

    /// <summary>
    /// Off-screen framebuffer (GL 3.3 core): one optional color attachment and an optional depth attachment.
    /// Non-multisampled targets use textures (sampleable); multisampled targets use renderbuffers (resolve with Blit).
    /// Creation never throws: check <see cref="Valid"/> and fall back if the driver rejects a format.
    /// </summary>
    public sealed unsafe class RenderTarget : IDisposable
    {
        readonly GL _gl;
        public uint Fbo { get; private set; }
        public uint ColorTex { get; private set; }
        public uint DepthTex { get; private set; }
        uint _colorRb, _depthRb;
        public int Width { get; private set; }
        public int Height { get; private set; }
        public int Samples { get; private set; }
        public bool Valid { get; private set; }
        public TargetFormat Format { get; private set; }
        public bool HasColor { get; private set; }
        public bool HasDepth { get; private set; }

        public RenderTarget(GL gl, int width, int height, TargetFormat format, bool color, bool depth, int samples = 0, bool linearFilter = true)
        {
            _gl = gl;
            Width = Math.Max(1, width); Height = Math.Max(1, height);
            Samples = samples; Format = format; HasColor = color; HasDepth = depth;
            while (gl.GetError() != GLEnum.NoError) { }
            Fbo = gl.GenFramebuffer();
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, Fbo);
            InternalFormat ifmt = format == TargetFormat.Rgba16F ? InternalFormat.Rgba16f : format == TargetFormat.R11G11B10F ? InternalFormat.R11fG11fB10f : InternalFormat.Rgba8;
            if (color)
            {
                if (samples > 0)
                {
                    _colorRb = gl.GenRenderbuffer();
                    gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _colorRb);
                    gl.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, (uint)samples, ifmt, (uint)Width, (uint)Height);
                    gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, RenderbufferTarget.Renderbuffer, _colorRb);
                }
                else
                {
                    ColorTex = gl.GenTexture();
                    gl.BindTexture(TextureTarget.Texture2D, ColorTex);
                    PixelType type = format == TargetFormat.Rgba8 ? PixelType.UnsignedByte : PixelType.Float;
                    gl.TexImage2D(TextureTarget.Texture2D, 0, ifmt, (uint)Width, (uint)Height, 0, PixelFormat.Rgba, type, null);
                    int filter = (int)(linearFilter ? GLEnum.Linear : GLEnum.Nearest);
                    gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, filter);
                    gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, filter);
                    gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
                    gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);
                    gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, ColorTex, 0);
                }
            }
            else
            {
                var none = DrawBufferMode.None;
                gl.DrawBuffers(1, &none); // glDrawBuffer does not exist in OpenGL ES
                gl.ReadBuffer(ReadBufferMode.None);
            }
            if (depth)
            {
                if (samples > 0)
                {
                    _depthRb = gl.GenRenderbuffer();
                    gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _depthRb);
                    gl.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, (uint)samples, InternalFormat.DepthComponent24, (uint)Width, (uint)Height);
                    gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, _depthRb);
                }
                else
                {
                    DepthTex = gl.GenTexture();
                    gl.BindTexture(TextureTarget.Texture2D, DepthTex);
                    gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.DepthComponent24, (uint)Width, (uint)Height, 0, PixelFormat.DepthComponent, PixelType.UnsignedInt, null);
                    gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.Nearest);
                    gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Nearest);
                    gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
                    gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);
                    gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, TextureTarget.Texture2D, DepthTex, 0);
                }
            }
            var status = gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
            Valid = status == GLEnum.FramebufferComplete && gl.GetError() == GLEnum.NoError;
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, 0);
            if (!Valid) Log.Warn("RenderTarget " + Width + "x" + Height + " " + format + " samples=" + samples + " not supported (" + status + ")");
        }

        /// <summary>Additional colour textures (attachments 1..n) for motion vectors and albedo. False if the driver refuses.</summary>
        public bool AttachExtra(params InternalFormat[] formats)
        {
            ExtraTex = new uint[formats.Length];
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, Fbo);
            for (int i = 0; i < formats.Length; i++)
            {
                ExtraTex[i] = _gl.GenTexture();
                _gl.BindTexture(TextureTarget.Texture2D, ExtraTex[i]);
                bool f = formats[i] == InternalFormat.RG16f;
                _gl.TexImage2D(TextureTarget.Texture2D, 0, formats[i], (uint)Width, (uint)Height, 0, f ? PixelFormat.RG : PixelFormat.Rgba, f ? PixelType.Float : PixelType.UnsignedByte, null);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.Nearest);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Nearest);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);
                _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment1 + i, TextureTarget.Texture2D, ExtraTex[i], 0);
            }
            DrawBuffers(formats.Length + 1);
            bool ok = _gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer) == GLEnum.FramebufferComplete && _gl.GetError() == GLEnum.NoError;
            DrawBuffers(1);
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            return ok;
        }
        public uint[] ExtraTex = new uint[0];

        /// <summary>How many of the colour attachments the next draws write (the target must be bound).</summary>
        public void DrawBuffers(int n)
        {
            var b = stackalloc DrawBufferMode[4];
            n = Math.Min(n, ExtraTex.Length + 1);
            for (int i = 0; i < n; i++) b[i] = DrawBufferMode.ColorAttachment0 + i;
            _gl.DrawBuffers((uint)n, b);
        }

        public void BindExtra(int index, int unit)
        {
            _gl.ActiveTexture(TextureUnit.Texture0 + unit);
            _gl.BindTexture(TextureTarget.Texture2D, ExtraTex[index]);
        }

        public void Bind()
        {
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, Fbo);
            _gl.Viewport(0, 0, (uint)Width, (uint)Height);
        }

        public void BindColor(int unit)
        {
            _gl.ActiveTexture(TextureUnit.Texture0 + unit);
            _gl.BindTexture(TextureTarget.Texture2D, ColorTex);
        }

        public void BindDepth(int unit)
        {
            _gl.ActiveTexture(TextureUnit.Texture0 + unit);
            _gl.BindTexture(TextureTarget.Texture2D, DepthTex);
        }

        /// <summary>Copies (and resolves MSAA) color and/or depth into another target of the same size.</summary>
        public void BlitTo(RenderTarget dst, bool color, bool depth)
        {
            _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, Fbo);
            _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, dst.Fbo);
            ClearBufferMask mask = 0;
            if (color && HasColor && dst.HasColor) mask |= ClearBufferMask.ColorBufferBit;
            if (depth && HasDepth && dst.HasDepth) mask |= ClearBufferMask.DepthBufferBit;
            if (mask != 0)
                _gl.BlitFramebuffer(0, 0, Width, Height, 0, 0, dst.Width, dst.Height, mask, BlitFramebufferFilter.Nearest);
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        }

        public void Dispose()
        {
            if (Fbo != 0) { _gl.DeleteFramebuffer(Fbo); Fbo = 0; }
            if (ColorTex != 0) { _gl.DeleteTexture(ColorTex); ColorTex = 0; }
            foreach (uint t in ExtraTex) if (t != 0) _gl.DeleteTexture(t);
            ExtraTex = new uint[0];
            if (DepthTex != 0) { _gl.DeleteTexture(DepthTex); DepthTex = 0; }
            if (_colorRb != 0) { _gl.DeleteRenderbuffer(_colorRb); _colorRb = 0; }
            if (_depthRb != 0) { _gl.DeleteRenderbuffer(_depthRb); _depthRb = 0; }
        }
    }
}
