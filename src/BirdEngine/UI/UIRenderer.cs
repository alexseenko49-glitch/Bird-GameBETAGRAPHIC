using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Assets;
using BirdEngine.Graphics;
using BirdGame.Common;
using Silk.NET.OpenGL;

namespace BirdEngine.UI
{
    /// <summary>
    /// Batched 2D renderer in screen pixels (origin top-left). Draw between Begin() and End().
    /// Supports solid/gradient rects, anti-aliased rounded rects and outlines, textures and text.
    /// UI layouts should be authored for a 1280x720 reference and multiplied by <see cref="Scale"/>.
    /// </summary>
    public sealed unsafe class UIRenderer : IDisposable
    {
        const int FloatsPerVertex = 12;
        const int MaxQuads = 8192;

        readonly GL _gl;
        readonly ShaderProgram _shader;
        readonly uint _vao, _vbo, _ibo;
        readonly float[] _verts = new float[MaxQuads * 4 * FloatsPerVertex];
        int _quadCount;
        Texture2D _currentTex;
        readonly Texture2D _white;
        readonly Stack<RectF> _clips = new Stack<RectF>();

        readonly Font _symbols; // arrows, hearts, ... that the text font lacks
        public Font Regular { get; private set; }
        public Font Bold { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        /// <summary>UI scale relative to a 720p reference layout.</summary>
        public float Scale { get { return Math.Max(0.5f, Height / (Platform.Mobile ? PhoneHeight : 720f)); } }
        /// <summary>Phones: the tallest panel is 640 units, so the layout can be this much larger than on a monitor.</summary>
        public const float PhoneHeight = 656f;

        /// <summary>Phones: the soft keyboard covers this many pixels; the picture slides up until the focused field is above it.</summary>
        public float Pan { get; private set; }
        float _panWanted;
        public void Reveal(float bottom) { if (Platform.KeyboardHeight > 0) _panWanted = Math.Max(0f, bottom + 12f * Scale - (Height - Platform.KeyboardHeight)); }

        /// <summary>Phones: text made for a monitor (11-16 units) is too small in the hand.</summary>
        float Readable(float size)
        {
            if (!Platform.Mobile) return size;
            float limit = 19f * Scale;
            return size < limit ? size + (limit - size) * 0.38f : size;
        }

        /// <summary>Asset manager the UI was created with (icons for widgets such as the minimap).</summary>
        public AssetManager Assets { get; private set; }

        public UIRenderer(GL gl, AssetManager assets)
        {
            _gl = gl; Assets = assets;
            _shader = new ShaderProgram(gl, "ui", assets.Text("shaders/ui.vert"), assets.Text("shaders/ui.frag"));
            _white = Texture2D.Solid(gl, 255, 255, 255);
            _symbols = new Font(gl, assets.FullPath("fonts/DejaVuSans-Bold.ttf"));
            Regular = new Font(gl, assets.FullPath("fonts/Inter-Medium.ttf"), _symbols);
            Bold = new Font(gl, assets.FullPath("fonts/Inter-Bold.ttf"), _symbols);

            _vao = gl.GenVertexArray();
            gl.BindVertexArray(_vao);
            _vbo = gl.GenBuffer();
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
            gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(_verts.Length * 4), null, BufferUsageARB.DynamicDraw);
            var idx = new uint[MaxQuads * 6];
            for (uint i = 0; i < MaxQuads; i++)
            {
                idx[i * 6] = i * 4; idx[i * 6 + 1] = i * 4 + 1; idx[i * 6 + 2] = i * 4 + 2;
                idx[i * 6 + 3] = i * 4; idx[i * 6 + 4] = i * 4 + 2; idx[i * 6 + 5] = i * 4 + 3;
            }
            _ibo = gl.GenBuffer();
            gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _ibo);
            fixed (uint* p = idx) gl.BufferData(BufferTargetARB.ElementArrayBuffer, (nuint)(idx.Length * 4), p, BufferUsageARB.StaticDraw);
            uint stride = FloatsPerVertex * 4;
            gl.EnableVertexAttribArray(0); gl.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, stride, (void*)0);
            gl.EnableVertexAttribArray(1); gl.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, stride, (void*)(2 * 4));
            gl.EnableVertexAttribArray(2); gl.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, stride, (void*)(4 * 4));
            gl.EnableVertexAttribArray(3); gl.VertexAttribPointer(3, 4, VertexAttribPointerType.Float, false, stride, (void*)(8 * 4));
            gl.BindVertexArray(0);
        }

        public void Begin(int width, int height)
        {
            Width = width; Height = height;
            Platform.PanY = Pan = _panWanted; _panWanted = 0f;
            _quadCount = 0; _currentTex = null;
            _clips.Clear();
            _gl.Disable(EnableCap.DepthTest);
            _gl.Disable(EnableCap.CullFace);
            _gl.Disable(EnableCap.ScissorTest);
            _gl.Enable(EnableCap.Blend);
            _gl.BlendFuncSeparate(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);
        }

        public void End()
        {
            Flush();
            _gl.Disable(EnableCap.ScissorTest);
            _gl.Disable(EnableCap.Blend);
            _gl.Enable(EnableCap.DepthTest);
        }

        void Flush()
        {
            if (_quadCount == 0) return;
            BirdEngine.Core.FrameTimes.CountUi(_quadCount);
            _shader.Use();
            _shader.Set("uScreen", new Vector2(Width, Height));
            if (Platform.Mobile) _shader.Set("uPan", Pan);
            _shader.Set("uTex", 0);
            (_currentTex ?? _white).Bind(0);
            _gl.BindVertexArray(_vao);
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
            nuint bytes = (nuint)(_quadCount * 4 * FloatsPerVertex * 4);
            // phone drivers copy the whole buffer when a part that is still being drawn is overwritten: hand them a new one
            fixed (float* p = _verts) if (Platform.Gles) _gl.BufferData(BufferTargetARB.ArrayBuffer, bytes, p, BufferUsageARB.StreamDraw); else _gl.BufferSubData(BufferTargetARB.ArrayBuffer, 0, bytes, p);
            _gl.DrawElements(PrimitiveType.Triangles, (uint)(_quadCount * 6), DrawElementsType.UnsignedInt, (void*)0);
            _quadCount = 0;
        }

        void SetTexture(Texture2D t)
        {
            if (t == null) t = _white;
            if (_currentTex != t) { Flush(); _currentTex = t; }
        }

        void Vertex(int i, float x, float y, float u, float v, Vector4 c, Vector4 shape)
        {
            int o = i * FloatsPerVertex;
            _verts[o] = x; _verts[o + 1] = y; _verts[o + 2] = u; _verts[o + 3] = v;
            _verts[o + 4] = c.X; _verts[o + 5] = c.Y; _verts[o + 6] = c.Z; _verts[o + 7] = c.W;
            _verts[o + 8] = shape.X; _verts[o + 9] = shape.Y; _verts[o + 10] = shape.Z; _verts[o + 11] = shape.W;
        }

        void Quad(RectF r, float u0, float v0, float u1, float v1, Vector4 cTop, Vector4 cBottom, Vector4 shape)
        {
            if (_quadCount >= MaxQuads) Flush();
            int b = _quadCount * 4;
            Vertex(b, r.X, r.Y, u0, v0, cTop, shape);
            Vertex(b + 1, r.Right, r.Y, u1, v0, cTop, shape);
            Vertex(b + 2, r.Right, r.Bottom, u1, v1, cBottom, shape);
            Vertex(b + 3, r.X, r.Bottom, u0, v1, cBottom, shape);
            _quadCount++;
        }

        /// <summary>Arbitrary textured quad (corners clockwise from top-left), e.g. rotated icons / maps. tex null = white.</summary>
        public void DrawQuad(Texture2D tex, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3, Vector4 color)
        {
            DrawQuadShape(tex, p0, p1, p2, p3, uv0, uv1, uv2, uv3, color, Vector4.Zero);
        }

        /// <summary>Textured quad masked to a circle (screen-space center/radius, anti-aliased edge). Used by the minimap.</summary>
        public void DrawQuadCircleMasked(Texture2D tex, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3, Vector4 color, Vector2 maskCenter, float maskRadius)
        {
            DrawQuadShape(tex, p0, p1, p2, p3, uv0, uv1, uv2, uv3, color, new Vector4(maskRadius, maskCenter.X, maskCenter.Y, 4f));
        }

        /// <summary>Texture rotated by `angle` radians (clockwise on screen) around `center`.</summary>
        public void DrawTextureRotated(Texture2D tex, Vector2 center, Vector2 size, float angle, Vector4 tint)
        {
            float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
            Vector2 ax = new Vector2(c, s) * (size.X * 0.5f), ay = new Vector2(-s, c) * (size.Y * 0.5f);
            DrawQuad(tex, center - ax - ay, center + ax - ay, center + ax + ay, center - ax + ay,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1), tint);
        }

        /// <summary>Filled triangle (flat color).</summary>
        public void FillTriangle(Vector2 a, Vector2 b, Vector2 c, Vector4 color)
        {
            DrawQuad(null, a, b, c, c, Vector2.Zero, Vector2.Zero, Vector2.Zero, Vector2.Zero, color);
        }

        void DrawQuadShape(Texture2D tex, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3, Vector4 color, Vector4 shape)
        {
            SetTexture(tex ?? _white);
            if (_quadCount >= MaxQuads) Flush();
            int b = _quadCount * 4;
            Vertex(b, p0.X, p0.Y, uv0.X, uv0.Y, color, shape);
            Vertex(b + 1, p1.X, p1.Y, uv1.X, uv1.Y, color, shape);
            Vertex(b + 2, p2.X, p2.Y, uv2.X, uv2.Y, color, shape);
            Vertex(b + 3, p3.X, p3.Y, uv3.X, uv3.Y, color, shape);
            _quadCount++;
        }

        // ---------------- Shapes ----------------
        public void FillRect(RectF r, Vector4 color) { SetTexture(_white); Quad(r, 0, 0, 1, 1, color, color, Vector4.Zero); }

        public void FillRectGradient(RectF r, Vector4 top, Vector4 bottom) { SetTexture(_white); Quad(r, 0, 0, 1, 1, top, bottom, Vector4.Zero); }

        /// <summary>Horizontal gradient.</summary>
        public void FillRectGradientH(RectF r, Vector4 left, Vector4 right)
        {
            SetTexture(_white);
            if (_quadCount >= MaxQuads) Flush();
            int b = _quadCount * 4;
            Vertex(b, r.X, r.Y, 0, 0, left, Vector4.Zero); Vertex(b + 1, r.Right, r.Y, 1, 0, right, Vector4.Zero);
            Vertex(b + 2, r.Right, r.Bottom, 1, 1, right, Vector4.Zero); Vertex(b + 3, r.X, r.Bottom, 0, 1, left, Vector4.Zero);
            _quadCount++;
        }

        /// <summary>Anti-aliased rounded rectangle with a vertical gradient.</summary>
        public void FillRoundedRect(RectF r, float radius, Vector4 top, Vector4 bottom)
        {
            SetTexture(_white);
            var big = r.Inflate(1f);
            Quad(big, -1f / r.W, -1f / r.H, 1f + 1f / r.W, 1f + 1f / r.H, top, bottom, new Vector4(radius, r.W, r.H, 1f));
        }

        public void FillRoundedRect(RectF r, float radius, Vector4 color) { FillRoundedRect(r, radius, color, color); }

        /// <summary>Anti-aliased ~1.5px rounded outline.</summary>
        public void StrokeRoundedRect(RectF r, float radius, Vector4 color)
        {
            SetTexture(_white);
            var big = r.Inflate(2f);
            Quad(big, -2f / r.W, -2f / r.H, 1f + 2f / r.W, 1f + 2f / r.H, color, color, new Vector4(radius, r.W, r.H, 2f));
        }

        /// <summary>Diagonal light sweep clipped to a rounded rect. position 0..1 moves the band from left to right (outside values hide it).</summary>
        public void FillSheen(RectF r, float radius, float position, Vector4 color)
        {
            if (position <= -0.249f || position >= 1.24f) return;
            SetTexture(_white);
            float enc = Math.Max(0f, Math.Min(0.999f, (position + 0.5f) / 2f));
            var big = r.Inflate(1f);
            Quad(big, -1f / r.W, -1f / r.H, 1f + 1f / r.W, 1f + 1f / r.H, color, color, new Vector4(radius, r.W, r.H, 3f + enc));
        }

        /// <summary>Soft circle (radius r) - knobs, dots.</summary>
        public void FillCircle(Vector2 c, float r, Vector4 color) { FillRoundedRect(new RectF(c.X - r, c.Y - r, 2 * r, 2 * r), r, color); }

        public void StrokeRect(RectF r, float t, Vector4 color)
        {
            FillRect(new RectF(r.X, r.Y, r.W, t), color);
            FillRect(new RectF(r.X, r.Bottom - t, r.W, t), color);
            FillRect(new RectF(r.X, r.Y + t, t, r.H - 2 * t), color);
            FillRect(new RectF(r.Right - t, r.Y + t, t, r.H - 2 * t), color);
        }

        public void DrawTexture(Texture2D tex, RectF r, Vector4 tint) { DrawTexture(tex, r, tint, new RectF(0, 0, 1, 1)); }

        public void DrawTexture(Texture2D tex, RectF r, Vector4 tint, RectF uv)
        {
            SetTexture(tex);
            Quad(r, uv.X, uv.Y, uv.Right, uv.Bottom, tint, tint, Vector4.Zero);
        }

        /// <summary>Texture with rounded corners that covers r completely (cropped, never stretched). zoom above 1 crops further.</summary>
        public void DrawImage(Texture2D tex, RectF r, float radius, float alpha = 1f, float brightness = 1f, float zoom = 1f, bool flip = false)
        {
            if (tex == null) return;
            SetTexture(tex);
            if (_quadCount >= MaxQuads) Flush();
            float ia = tex.Width / (float)Math.Max(1, tex.Height), ra = r.W / Math.Max(1f, r.H);
            float uw = (ia > ra ? ra / ia : 1f) / zoom, vh = (ia > ra ? 1f : ia / ra) / zoom;
            if (flip) { uw = -uw; vh = -vh; }
            float u0 = 0.5f - uw * 0.5f, v0 = 0.5f - vh * 0.5f, u1 = 0.5f + uw * 0.5f, v1 = 0.5f + vh * 0.5f;
            var shape = new Vector4(radius, r.W, r.H, 5f);
            int b = _quadCount * 4;
            Vertex(b, r.X, r.Y, u0, v0, new Vector4(0, 0, brightness, alpha), shape);
            Vertex(b + 1, r.Right, r.Y, u1, v0, new Vector4(1, 0, brightness, alpha), shape);
            Vertex(b + 2, r.Right, r.Bottom, u1, v1, new Vector4(1, 1, brightness, alpha), shape);
            Vertex(b + 3, r.X, r.Bottom, u0, v1, new Vector4(0, 1, brightness, alpha), shape);
            _quadCount++;
        }

        /// <summary>Draws a 2D diamond gem icon (used for the 💎 currency in the shop only).</summary>
        public void DrawDiamondIcon(Vector2 center, float size)
        {
            float s = size * 0.5f;
            var top = new Vector4(0.75f, 0.95f, 1f, 1f);
            var mid = new Vector4(0.30f, 0.75f, 1f, 1f);
            var low = new Vector4(0.10f, 0.40f, 0.90f, 1f);
            // crown (trapezoid) + pavilion (triangle), built from thin quads
            int steps = 12;
            for (int i = 0; i < steps; i++)
            {
                float t0 = (float)i / steps, t1 = (float)(i + 1) / steps;
                float y0 = center.Y - s * 0.55f + t0 * s * 0.4f, y1 = center.Y - s * 0.55f + t1 * s * 0.4f;
                float w = MathUtil.MathX.Lerp(s * 0.6f, s, t1);
                FillRectGradient(new RectF(center.X - w, y0, w * 2, y1 - y0 + 0.5f), MathUtil.MathX.Lerp(top, mid, t0), MathUtil.MathX.Lerp(top, mid, t1));
            }
            for (int i = 0; i < steps * 2; i++)
            {
                float t0 = (float)i / (steps * 2), t1 = (float)(i + 1) / (steps * 2);
                float y0 = center.Y - s * 0.15f + t0 * s * 1.05f, y1 = center.Y - s * 0.15f + t1 * s * 1.05f;
                float w = s * (1f - t0);
                FillRectGradient(new RectF(center.X - w, y0, w * 2, y1 - y0 + 0.5f), MathUtil.MathX.Lerp(mid, low, t0), MathUtil.MathX.Lerp(mid, low, t1));
            }
            FillRect(new RectF(center.X - s * 0.35f, center.Y - s * 0.45f, s * 0.25f, s * 0.12f), new Vector4(1, 1, 1, 0.8f));
        }

        // ---------------- Clipping ----------------
        public void PushClip(RectF r)
        {
            Flush();
            if (_clips.Count > 0)
            {
                var p = _clips.Peek();
                float x0 = Math.Max(p.X, r.X), y0 = Math.Max(p.Y, r.Y), x1 = Math.Min(p.Right, r.Right), y1 = Math.Min(p.Bottom, r.Bottom);
                r = new RectF(x0, y0, Math.Max(0, x1 - x0), Math.Max(0, y1 - y0));
            }
            _clips.Push(r);
            ApplyClip();
        }

        public void PopClip()
        {
            Flush();
            if (_clips.Count > 0) _clips.Pop();
            ApplyClip();
        }

        void ApplyClip()
        {
            if (_clips.Count == 0) { _gl.Disable(EnableCap.ScissorTest); return; }
            var r = _clips.Peek();
            _gl.Enable(EnableCap.ScissorTest);
            _gl.Scissor((int)r.X, (int)(Height - r.Bottom + Pan), (uint)Math.Max(0, r.W), (uint)Math.Max(0, r.H));
        }

        // ---------------- Text ----------------
        /// <summary>Draws text. pos is the top-left (or top-center/right per align) of the line box. Supports '\n'.</summary>
        public void DrawText(string text, Vector2 pos, float size, Vector4 color, TextAlign align = TextAlign.Left, bool bold = false)
        {
            DrawTextEx(text, pos, size, color, color, align, bold, 0f);
        }

        /// <summary>
        /// Text with a vertical gradient across each line box (top color -> bottom color) and extra letter spacing
        /// (tracking, in pixels). Used for logos and headings.
        /// </summary>
        public void DrawTextEx(string text, Vector2 pos, float size, Vector4 top, Vector4 bottom, TextAlign align = TextAlign.Left, bool bold = false, float tracking = 0f)
        {
            if (string.IsNullOrEmpty(text)) return;
            size = Readable(size);
            var font = bold ? Bold : Regular;
            var atlas = font.Get(size);
            float k = size / atlas.PixelSize;
            float lineH = (atlas.Ascent - atlas.Descent + atlas.LineGap) * k;
            SetTexture(atlas.Texture);
            float y = pos.Y;
            bool grad = top != bottom;
            foreach (string line in text.Split('\n'))
            {
                float w = MeasureLine(font, atlas, line) * k + tracking * Math.Max(0, line.Length - 1);
                float x = align == TextAlign.Left ? pos.X : align == TextAlign.Center ? pos.X - w * 0.5f : pos.X - w;
                x = (float)Math.Round(x);
                float baseline = (float)Math.Round(y + atlas.Ascent * k);
                int prev = -1;
                foreach (char ch in line)
                {
                    int cp = ch;
                    Font.Glyph g;
                    if (!atlas.Glyphs.TryGetValue(cp, out g) && !atlas.Glyphs.TryGetValue('?', out g)) continue;
                    if (prev >= 0) x += font.Kern(atlas, prev, cp) * k + tracking;
                    if (g.W > 0)
                    {
                        var r = new RectF(x + g.XOff * k, baseline + g.YOff * k, g.W * k, g.H * k);
                        if (_quadCount >= MaxQuads) Flush();
                        Vector4 ct = top, cb = top;
                        if (grad)
                        {
                            float t0 = MathUtil.MathX.Clamp01((r.Y - y) / lineH), t1 = MathUtil.MathX.Clamp01((r.Bottom - y) / lineH);
                            ct = Vector4.Lerp(top, bottom, t0); cb = Vector4.Lerp(top, bottom, t1);
                        }
                        Quad(r, g.U0, g.V0, g.U1, g.V1, ct, cb, Vector4.Zero);
                    }
                    x += g.Advance * k;
                    prev = cp;
                }
                y += lineH;
            }
        }

        /// <summary>Text with an outline of the given thickness (8 offset copies) and an optional soft shadow.</summary>
        public void DrawTextOutlined(string text, Vector2 pos, float size, Vector4 top, Vector4 bottom, Vector4 outline, float thickness, TextAlign align = TextAlign.Left, bool bold = true, float tracking = 0f, float shadow = 0f)
        {
            if (shadow > 0f)
            {
                var sc = new Vector4(0, 0, 0, 0.35f * outline.W);
                DrawTextEx(text, pos + new Vector2(shadow * 0.4f, shadow), size, sc, sc, align, bold, tracking);
            }
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                var o = new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * thickness;
                DrawTextEx(text, pos + o, size, outline, outline, align, bold, tracking);
            }
            DrawTextEx(text, pos, size, top, bottom, align, bold, tracking);
        }

        /// <summary>Text with a soft drop shadow (good over 3D backgrounds). The shadow is only there to separate the letters from a bright
        /// picture, so it stays short whatever offset is asked for.</summary>
        public void DrawTextShadow(string text, Vector2 pos, float size, Vector4 color, TextAlign align = TextAlign.Left, bool bold = false, float offset = 2f)
        {
            float o = Math.Min(offset, Math.Max(1f, size * 0.045f));
            DrawText(text, pos + new Vector2(0, o), size, new Vector4(0, 0, 0, color.W * 0.5f), align, bold);
            DrawText(text, pos, size, color, align, bold);
        }

        /// <summary>Text width including tracking (see DrawTextEx).</summary>
        public float MeasureTextWidth(string text, float size, bool bold, float tracking)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            return MeasureText(text, size, bold).X + tracking * Math.Max(0, text.Length - 1);
        }

        /// <summary>Current clip rectangle (or the whole screen).</summary>
        public RectF CurrentClip { get { return _clips.Count > 0 ? _clips.Peek() : new RectF(0, 0, Width, Height); } }

        public Vector2 MeasureText(string text, float size, bool bold = false)
        {
            if (string.IsNullOrEmpty(text)) return Vector2.Zero;
            size = Readable(size);
            var font = bold ? Bold : Regular;
            var atlas = font.Get(size);
            float k = size / atlas.PixelSize;
            float lineH = (atlas.Ascent - atlas.Descent + atlas.LineGap) * k;
            float maxW = 0; int lines = 0;
            foreach (string line in text.Split('\n')) { maxW = Math.Max(maxW, MeasureLine(font, atlas, line) * k); lines++; }
            return new Vector2(maxW, lines * lineH);
        }

        public float LineHeight(float size, bool bold = false)
        {
            size = Readable(size);
            var atlas = (bold ? Bold : Regular).Get(size);
            float k = size / atlas.PixelSize;
            return (atlas.Ascent - atlas.Descent + atlas.LineGap) * k;
        }

        static float MeasureLine(Font font, Font.SizedAtlas atlas, string line)
        {
            float x = 0; int prev = -1;
            foreach (char ch in line)
            {
                Font.Glyph g;
                if (!atlas.Glyphs.TryGetValue(ch, out g) && !atlas.Glyphs.TryGetValue('?', out g)) continue;
                if (prev >= 0) x += font.Kern(atlas, prev, ch);
                x += g.Advance; prev = ch;
            }
            return x;
        }

        /// <summary>Greedy word wrap to the given width.</summary>
        public string Wrap(string text, float size, float maxWidth, bool bold = false)
        {
            var sb = new System.Text.StringBuilder();
            foreach (string para in text.Split('\n'))
            {
                string line = "";
                foreach (string word in para.Split(' '))
                {
                    string test = line.Length == 0 ? word : line + " " + word;
                    if (MeasureText(test, size, bold).X > maxWidth && line.Length > 0) { sb.Append(line).Append('\n'); line = word; }
                    else line = test;
                }
                sb.Append(line).Append('\n');
            }
            return sb.ToString().TrimEnd('\n');
        }

        public void Dispose()
        {
            _shader.Dispose();
            Regular.Dispose(); Bold.Dispose(); _symbols.Dispose();
            _gl.DeleteBuffer(_vbo); _gl.DeleteBuffer(_ibo); _gl.DeleteVertexArray(_vao);
        }
    }
}
