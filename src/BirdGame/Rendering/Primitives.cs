using System;
using System.Numerics;
using BirdEngine.Graphics;

namespace BirdGame.Rendering
{
    /// <summary>Small procedural mesh helpers for gameplay visuals (fallback item meshes, stage props).</summary>
    public static class Primitives
    {
        public static void Ellipsoid(MeshData m, Vector3 c, Vector3 r, Vector4 color, int seg = 12, int rings = 8)
        {
            int start = m.VertexCount;
            for (int i = 0; i <= rings; i++)
            {
                float v = (float)i / rings, phi = v * (float)Math.PI;
                for (int s = 0; s <= seg; s++)
                {
                    float u = (float)s / seg, th = u * (float)Math.PI * 2;
                    var n = new Vector3((float)(Math.Sin(phi) * Math.Sin(th)), (float)Math.Cos(phi), (float)(Math.Sin(phi) * Math.Cos(th)));
                    m.AddVertex(c + n * r, Vector3.Normalize(n / r), new Vector2(u, v), color);
                }
            }
            for (int i = 0; i < rings; i++)
                for (int s = 0; s < seg; s++)
                {
                    int a = start + i * (seg + 1) + s, b = a + seg + 1;
                    m.AddTriangle(a, b, a + 1); m.AddTriangle(a + 1, b, b + 1);
                }
        }

        /// <summary>Capped cylinder / cone along +Y from y0 to y1.</summary>
        public static void Cylinder(MeshData m, Vector3 baseCenter, float r0, float r1, float height, Vector4 color, int seg = 12, bool caps = true)
        {
            int start = m.VertexCount;
            float slope = (r0 - r1) / Math.Max(1e-4f, height);
            for (int s = 0; s <= seg; s++)
            {
                float th = (float)s / seg * (float)Math.PI * 2;
                float cx = (float)Math.Sin(th), cz = (float)Math.Cos(th);
                var n = Vector3.Normalize(new Vector3(cx, slope, cz));
                m.AddVertex(baseCenter + new Vector3(cx * r0, 0, cz * r0), n, new Vector2((float)s / seg, 0), color);
                m.AddVertex(baseCenter + new Vector3(cx * r1, height, cz * r1), n, new Vector2((float)s / seg, 1), color);
            }
            for (int s = 0; s < seg; s++)
            {
                int a = start + s * 2;
                m.AddTriangle(a, a + 2, a + 1); m.AddTriangle(a + 1, a + 2, a + 3);
            }
            if (!caps) return;
            for (int cap = 0; cap < 2; cap++)
            {
                float y = cap == 0 ? 0 : height, r = cap == 0 ? r0 : r1;
                if (r <= 1e-4f) continue;
                var n = cap == 0 ? -Vector3.UnitY : Vector3.UnitY;
                int c = m.AddVertex(baseCenter + new Vector3(0, y, 0), n, new Vector2(0.5f, 0.5f), color);
                int first = m.VertexCount;
                for (int s = 0; s <= seg; s++)
                {
                    float th = (float)s / seg * (float)Math.PI * 2;
                    m.AddVertex(baseCenter + new Vector3((float)Math.Sin(th) * r, y, (float)Math.Cos(th) * r), n, new Vector2(0.5f + (float)Math.Sin(th) * 0.5f, 0.5f + (float)Math.Cos(th) * 0.5f), color);
                }
                for (int s = 0; s < seg; s++)
                {
                    if (cap == 0) m.AddTriangle(c, first + s + 1, first + s);
                    else m.AddTriangle(c, first + s, first + s + 1);
                }
            }
        }

        public static void Box(MeshData m, Vector3 center, Vector3 half, Vector4 color)
        {
            Vector3[] n = { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ };
            foreach (var f in n)
            {
                Vector3 u = Math.Abs(f.Y) > 0.5f ? Vector3.UnitX : Vector3.UnitY;
                Vector3 v = Vector3.Cross(f, u);
                Vector3 c = center + f * half;
                Vector3 uu = u * half, vv = v * half;
                int i0 = m.AddVertex(c - uu - vv, f, Vector2.Zero, color);
                int i1 = m.AddVertex(c + uu - vv, f, Vector2.UnitX, color);
                int i2 = m.AddVertex(c + uu + vv, f, Vector2.One, color);
                int i3 = m.AddVertex(c - uu + vv, f, Vector2.UnitY, color);
                m.AddQuad(i0, i1, i2, i3);
            }
        }

        /// <summary>Flat disc in the XZ plane, facing up.</summary>
        public static void Disc(MeshData m, Vector3 center, float radius, Vector4 inner, Vector4 outer, int seg = 48)
        {
            int c = m.AddVertex(center, Vector3.UnitY, new Vector2(0.5f, 0.5f), inner);
            for (int s = 0; s <= seg; s++)
            {
                float th = (float)s / seg * (float)Math.PI * 2;
                m.AddVertex(center + new Vector3((float)Math.Sin(th) * radius, 0, (float)Math.Cos(th) * radius), Vector3.UnitY,
                    new Vector2((float)Math.Sin(th) * radius * 0.25f, (float)Math.Cos(th) * radius * 0.25f), outer);
            }
            for (int s = 0; s < seg; s++) m.AddTriangle(c, c + 1 + s, c + 2 + s);
        }

        /// <summary>Thin flat ring (torus approximation) in the XZ plane — used for item highlight rings.</summary>
        public static void Ring(MeshData m, Vector3 center, float r0, float r1, Vector4 color, int seg = 32)
        {
            int start = m.VertexCount;
            for (int s = 0; s <= seg; s++)
            {
                float th = (float)s / seg * (float)Math.PI * 2;
                var d = new Vector3((float)Math.Sin(th), 0, (float)Math.Cos(th));
                m.AddVertex(center + d * r0, Vector3.UnitY, new Vector2((float)s / seg, 0), color);
                m.AddVertex(center + d * r1, Vector3.UnitY, new Vector2((float)s / seg, 1), color);
            }
            for (int s = 0; s < seg; s++) { int a = start + s * 2; m.AddTriangle(a, a + 1, a + 2); m.AddTriangle(a + 1, a + 3, a + 2); }
        }
    }
}
