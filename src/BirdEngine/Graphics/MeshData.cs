using System;
using System.Collections.Generic;
using System.Numerics;

namespace BirdEngine.Graphics
{
    /// <summary>
    /// CPU-side triangle mesh. Vertex layout (shared by every shader): position, normal, uv, color (RGBA, linear 0..1).
    /// Vertex color is multiplied with the material albedo; for terrain it carries splat weights instead (see SceneRenderer).
    /// Procedural model generators (birds, trees, rocks, terrain) produce MeshData; Mesh uploads it to the GPU.
    /// </summary>
    public sealed class MeshData
    {
        public readonly List<Vector3> Positions = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector2> UVs = new List<Vector2>();
        public readonly List<Vector4> Colors = new List<Vector4>();
        public readonly List<uint> Indices = new List<uint>();

        public int VertexCount { get { return Positions.Count; } }
        public int TriangleCount { get { return Indices.Count / 3; } }

        public int AddVertex(Vector3 p, Vector3 n, Vector2 uv, Vector4 c)
        {
            Positions.Add(p); Normals.Add(n); UVs.Add(uv); Colors.Add(c);
            return Positions.Count - 1;
        }

        public void AddTriangle(int a, int b, int c) { Indices.Add((uint)a); Indices.Add((uint)b); Indices.Add((uint)c); }
        public void AddQuad(int a, int b, int c, int d) { AddTriangle(a, b, c); AddTriangle(a, c, d); }

        /// <summary>Appends another mesh transformed by m (normals transformed by the inverse-transpose).</summary>
        public void Append(MeshData other, Matrix4x4 m)
        {
            uint baseIndex = (uint)Positions.Count;
            Matrix4x4 inv;
            Matrix4x4 nm = Matrix4x4.Invert(m, out inv) ? Matrix4x4.Transpose(inv) : m;
            for (int i = 0; i < other.Positions.Count; i++)
            {
                Positions.Add(Vector3.Transform(other.Positions[i], m));
                Vector3 n = Vector3.TransformNormal(other.Normals[i], nm);
                float l = n.Length();
                Normals.Add(l > 1e-6f ? n / l : Vector3.UnitY);
                UVs.Add(other.UVs[i]);
                Colors.Add(other.Colors[i]);
            }
            foreach (uint idx in other.Indices) Indices.Add(idx + baseIndex);
        }

        public void Append(MeshData other) { Append(other, Matrix4x4.Identity); }

        /// <summary>Smooth normals from triangle areas.</summary>
        public void RecalculateNormals()
        {
            var acc = new Vector3[Positions.Count];
            for (int i = 0; i + 2 < Indices.Count; i += 3)
            {
                int a = (int)Indices[i], b = (int)Indices[i + 1], c = (int)Indices[i + 2];
                Vector3 n = Vector3.Cross(Positions[b] - Positions[a], Positions[c] - Positions[a]);
                acc[a] += n; acc[b] += n; acc[c] += n;
            }
            for (int i = 0; i < acc.Length; i++)
            {
                float l = acc[i].Length();
                Normals[i] = l > 1e-8f ? acc[i] / l : Vector3.UnitY;
            }
        }

        public void SetColor(Vector4 c) { for (int i = 0; i < Colors.Count; i++) Colors[i] = c; }

        public void ComputeBounds(out Vector3 min, out Vector3 max)
        {
            min = new Vector3(float.MaxValue); max = new Vector3(float.MinValue);
            foreach (var p in Positions) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            if (Positions.Count == 0) { min = max = Vector3.Zero; }
        }

        /// <summary>Converts the list form into the interleaved float array used by Mesh (12 floats per vertex).</summary>
        public float[] Interleave()
        {
            var v = new float[Positions.Count * 12];
            for (int i = 0; i < Positions.Count; i++)
            {
                int o = i * 12;
                var p = Positions[i]; var n = Normals[i]; var uv = UVs[i]; var c = Colors[i];
                v[o] = p.X; v[o + 1] = p.Y; v[o + 2] = p.Z;
                v[o + 3] = n.X; v[o + 4] = n.Y; v[o + 5] = n.Z;
                v[o + 6] = uv.X; v[o + 7] = uv.Y;
                v[o + 8] = c.X; v[o + 9] = c.Y; v[o + 10] = c.Z; v[o + 11] = c.W;
            }
            return v;
        }

        /// <summary>Writes Wavefront OBJ (positions, uvs, normals) — for inspecting generated models in other tools.</summary>
        public string ToObj(string name)
        {
            var sb = new System.Text.StringBuilder();
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            sb.AppendLine("o " + name);
            foreach (var p in Positions) sb.AppendLine(string.Format(ci, "v {0} {1} {2}", p.X, p.Y, p.Z));
            foreach (var t in UVs) sb.AppendLine(string.Format(ci, "vt {0} {1}", t.X, t.Y));
            foreach (var n in Normals) sb.AppendLine(string.Format(ci, "vn {0} {1} {2}", n.X, n.Y, n.Z));
            for (int i = 0; i + 2 < Indices.Count; i += 3)
            {
                uint a = Indices[i] + 1, b = Indices[i + 1] + 1, c = Indices[i + 2] + 1;
                sb.AppendLine(string.Format("f {0}/{0}/{0} {1}/{1}/{1} {2}/{2}/{2}", a, b, c));
            }
            return sb.ToString();
        }
    }
}
