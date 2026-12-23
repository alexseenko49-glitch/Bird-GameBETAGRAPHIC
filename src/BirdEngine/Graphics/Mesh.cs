using System;
using System.Numerics;
using BirdGame.Common;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    /// <summary>
    /// GPU mesh (VAO + VBO + IBO). Attribute locations: 0 position, 1 normal, 2 uv, 3 color,
    /// 4..7 per-instance model matrix (only bound when drawing instanced).
    /// </summary>
    public sealed unsafe class Mesh : IDisposable
    {
        readonly GL _gl;
        uint _vao, _vbo, _ibo, _instanceVbo;
        int _instanceCapacity;
        // Upload cache: the same transform array drawn several times in one frame (shadow cascades + main pass) is uploaded once.
        Matrix4x4[] _lastInstances;
        int _lastInstanceCount;
        long _lastInstanceFrame = -1;
        /// <summary>Frame counter advanced by SceneRenderer.Begin (invalidates instance upload caches).</summary>
        public static long FrameStamp;
        /// <summary>Lit meshes in front of the followed bird (SceneRenderer.FocusRadius): -1 = always drawn, 0 = may dissolve, r = all but the
        /// upright core of this radius around the origin (a tree keeps its trunk and loses its twigs). Foliage always may.</summary>
        public float FadeCore = -1f;
        public int IndexCount { get; private set; }
        public int VertexCount { get; private set; }
        /// <summary>Mean vertex colour (terrain: mean splat weights).</summary>
        public Vector4 AverageColor { get; private set; }
        /// <summary>Mean UV (terrain with more than 4 layers: mean weights of layers 4, 5).</summary>
        public Vector2 AverageUV { get; private set; }
        /// <summary>Local-space bounding sphere (for frustum culling).</summary>
        public Vector3 BoundsCenter { get; private set; }
        public float BoundsRadius { get; private set; }
        public Vector3 BoundsMin { get; private set; }
        public Vector3 BoundsMax { get; private set; }

        public Mesh(GL gl, MeshData data)
        {
            _gl = gl;
            _vao = gl.GenVertexArray();
            gl.BindVertexArray(_vao);
            _vbo = gl.GenBuffer();
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
            float[] verts = data.Interleave();
            fixed (float* p = verts) gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(verts.Length * 4), p, BufferUsageARB.StaticDraw);
            _ibo = gl.GenBuffer();
            gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _ibo);
            uint[] idx = data.Indices.ToArray();
            fixed (uint* p = idx) gl.BufferData(BufferTargetARB.ElementArrayBuffer, (nuint)(idx.Length * 4), p, BufferUsageARB.StaticDraw);
            uint stride = 12 * 4;
            gl.EnableVertexAttribArray(0); gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, (void*)0);
            gl.EnableVertexAttribArray(1); gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, (void*)(3 * 4));
            gl.EnableVertexAttribArray(2); gl.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride, (void*)(6 * 4));
            gl.EnableVertexAttribArray(3); gl.VertexAttribPointer(3, 4, VertexAttribPointerType.Float, false, stride, (void*)(8 * 4));
            gl.BindVertexArray(0);
            IndexCount = idx.Length;
            VertexCount = data.VertexCount;
            Vector3 mn, mx; data.ComputeBounds(out mn, out mx);
            Vector4 sum = Vector4.Zero;
            for (int i = 0; i < data.Colors.Count; i++) sum += data.Colors[i];
            AverageColor = data.Colors.Count > 0 ? sum / data.Colors.Count : Vector4.One;
            Vector2 uvSum = Vector2.Zero;
            for (int i = 0; i < data.UVs.Count; i++) uvSum += data.UVs[i];
            AverageUV = data.UVs.Count > 0 ? uvSum / data.UVs.Count : Vector2.Zero;
            BoundsMin = mn; BoundsMax = mx;
            BoundsCenter = (mn + mx) * 0.5f;
            BoundsRadius = (mx - mn).Length() * 0.5f;
        }

        // World matrices of the last two frames in submission order: motion vectors for the temporal pass.
        System.Collections.Generic.List<Matrix4x4> _moveNow, _moveLast;
        long _moveFrame = -1;

        /// <summary>Where this draw was one frame ago (the n-th draw of a mesh is taken to be the same object in both frames).</summary>
        internal Matrix4x4 PreviousWorld(ref Matrix4x4 world)
        {
            if (_moveFrame != FrameStamp)
            {
                if (_moveNow == null) { _moveNow = new System.Collections.Generic.List<Matrix4x4>(2); _moveLast = new System.Collections.Generic.List<Matrix4x4>(2); }
                var t = _moveLast; _moveLast = _moveNow; _moveNow = t; _moveNow.Clear();
                if (_moveFrame != FrameStamp - 1) _moveLast.Clear();
                _moveFrame = FrameStamp;
            }
            int i = _moveNow.Count;
            _moveNow.Add(world);
            if (i >= _moveLast.Count) return world;
            var p = _moveLast[i];
            float dx = p.M41 - world.M41, dy = p.M42 - world.M42, dz = p.M43 - world.M43;
            return dx * dx + dy * dy + dz * dz < 16f ? p : world; // farther: another object, or a teleport
        }

        public void Draw()
        {
            _gl.BindVertexArray(_vao);
            _gl.DrawElements(PrimitiveType.Triangles, (uint)IndexCount, DrawElementsType.UnsignedInt, (void*)0);
        }

        /// <summary>Draws `count` instances; transforms are uploaded to attributes 4..7.</summary>
        public void DrawInstanced(Matrix4x4[] transforms, int count)
        {
            if (count <= 0) return;
            if (transforms == null) return;
            count = Math.Min(count, transforms.Length);
            _gl.BindVertexArray(_vao);
            if (_instanceVbo != 0 && ReferenceEquals(transforms, _lastInstances) && count == _lastInstanceCount && _lastInstanceFrame == FrameStamp)
            {
                _gl.DrawElementsInstanced(PrimitiveType.Triangles, (uint)IndexCount, DrawElementsType.UnsignedInt, (void*)0, (uint)count);
                return;
            }
            _lastInstances = transforms; _lastInstanceCount = count; _lastInstanceFrame = FrameStamp;
            if (_instanceVbo == 0)
            {
                _instanceVbo = _gl.GenBuffer();
                _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _instanceVbo);
                for (uint i = 0; i < 4; i++)
                {
                    _gl.EnableVertexAttribArray(4 + i);
                    _gl.VertexAttribPointer(4 + i, 4, VertexAttribPointerType.Float, false, 64, (void*)(i * 16));
                    _gl.VertexAttribDivisor(4 + i, 1);
                }
            }
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _instanceVbo);
            fixed (Matrix4x4* p = transforms)
            {
                if (count > _instanceCapacity)
                {
                    _instanceCapacity = Math.Max(count, _instanceCapacity * 2);
                    _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(_instanceCapacity * 64), null, BufferUsageARB.DynamicDraw);
                }
                if (Platform.Gles) _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(count * 64), p, BufferUsageARB.StreamDraw); // see UIRenderer.Flush
                else _gl.BufferSubData(BufferTargetARB.ArrayBuffer, 0, (nuint)(count * 64), p);
            }
            _gl.DrawElementsInstanced(PrimitiveType.Triangles, (uint)IndexCount, DrawElementsType.UnsignedInt, (void*)0, (uint)count);
        }

        public void Dispose()
        {
            if (_vao != 0) { _gl.DeleteVertexArray(_vao); _gl.DeleteBuffer(_vbo); _gl.DeleteBuffer(_ibo); if (_instanceVbo != 0) _gl.DeleteBuffer(_instanceVbo); _vao = 0; }
        }
    }
}
