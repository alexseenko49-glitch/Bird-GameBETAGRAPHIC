using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;

namespace BirdGame.Content.Geometry
{
    /// <summary>Float math shortcuts (net48-safe: no MathF).</summary>
    public static class F
    {
        public const float Pi = (float)Math.PI;
        public const float TwoPi = (float)(Math.PI * 2);
        public const float Deg = (float)(Math.PI / 180.0);
        public static float Sin(float a) { return (float)Math.Sin(a); }
        public static float Cos(float a) { return (float)Math.Cos(a); }
        public static float Tan(float a) { return (float)Math.Tan(a); }
        public static float Sqrt(float a) { return a <= 0 ? 0 : (float)Math.Sqrt(a); }
        public static float Pow(float a, float b) { return a <= 0 ? 0 : (float)Math.Pow(a, b); }
        public static float Abs(float a) { return a < 0 ? -a : a; }
        public static float Atan2(float y, float x) { return (float)Math.Atan2(y, x); }
        public static float Acos(float a) { return (float)Math.Acos(a < -1 ? -1 : a > 1 ? 1 : a); }
        public static float Exp(float a) { return (float)Math.Exp(a); }
        public static float Floor(float a) { return (float)Math.Floor(a); }
        public static float Min(float a, float b) { return a < b ? a : b; }
        public static float Max(float a, float b) { return a > b ? a : b; }
        public static float Clamp(float v, float a, float b) { return v < a ? a : v > b ? b : v; }
        public static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        public static float Smooth(float e0, float e1, float x) { return MathX.SmoothStep(e0, e1, x); }
        /// <summary>Signed power keeping the sign of a.</summary>
        public static float SPow(float a, float p) { return a < 0 ? -Pow(-a, p) : Pow(a, p); }
        /// <summary>Deterministic hash in [0,1).</summary>
        public static float Hash(int a, int b = 0, int c = 0)
        {
            unchecked
            {
                uint h = (uint)a * 374761393u + (uint)b * 668265263u + (uint)c * 2246822519u + 0x9E3779B9u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }
        public static Vector4 Mul(Vector4 c, float k) { return new Vector4(c.X * k, c.Y * k, c.Z * k, c.W); }
        public static Vector4 Mix(Vector4 a, Vector4 b, float t) { return Vector4.Lerp(a, b, Clamp01(t)); }
        public static Vector4 Rgb(uint hex) { return MathX.ColorFromHex(hex); }
        public static float Lum(Vector4 c) { return c.X * 0.299f + c.Y * 0.587f + c.Z * 0.114f; }
    }

    public delegate Vector3 SurfaceFn(float u, float v);
    public delegate Vector4 SurfaceColorFn(float u, float v, Vector3 p);

    /// <summary>Procedural mesh construction helpers shared by bird and environment builders.</summary>
    public static class MeshKit
    {
        /// <summary>
        /// Parametric surface. Rows follow u in [0,1] (us = custom sample positions or uniform nu+1), columns follow v in [0,1]
        /// (nv+1 columns, last one duplicates the first when wrapV so UVs can wrap). Normals come from finite differences of P,
        /// collapsed rings (poles) get the axis direction. autoOrient flips the winding if normals point inwards (closed lofts).
        /// </summary>
        public static void Grid(MeshData m, float[] us, int nv, SurfaceFn P, SurfaceColorFn color, Vector2 uvScale, bool wrapV = true, bool autoOrient = true, bool flip = false)
        {
            int nu = us.Length - 1;
            int start = m.VertexCount;
            var pos = new Vector3[us.Length, nv + 1];
            for (int i = 0; i <= nu; i++)
                for (int j = 0; j <= nv; j++)
                    pos[i, j] = P(us[i], wrapV && j == nv ? 0f : (float)j / nv);

            // orientation test on a middle row
            bool doFlip = flip;
            if (autoOrient)
            {
                int mi = nu / 2;
                Vector3 c = Vector3.Zero;
                for (int j = 0; j < nv; j++) c += pos[mi, j];
                c /= nv;
                float score = 0;
                for (int j = 0; j < nv; j++)
                {
                    Vector3 n = RawNormal(P, us[mi], (float)j / nv, wrapV);
                    score += Vector3.Dot(n, pos[mi, j] - c);
                }
                doFlip = score < 0;
                if (flip) doFlip = !doFlip;
            }

            for (int i = 0; i <= nu; i++)
            {
                // ring degenerate?
                Vector3 rc = Vector3.Zero; float spread = 0;
                for (int j = 0; j < nv; j++) rc += pos[i, j];
                rc /= Math.Max(1, nv);
                for (int j = 0; j < nv; j++) spread = Math.Max(spread, (pos[i, j] - rc).LengthSquared());
                Vector3 poleN = Vector3.Zero;
                bool pole = spread < 1e-14f;
                if (pole)
                {
                    int k = i == 0 ? 1 : i - 1;
                    Vector3 kc = Vector3.Zero;
                    for (int j = 0; j < nv; j++) kc += pos[k, j];
                    kc /= Math.Max(1, nv);
                    poleN = MathX.SafeNormalize(rc - kc, Vector3.UnitY);
                }
                for (int j = 0; j <= nv; j++)
                {
                    float u = us[i], v = wrapV && j == nv ? 1f : (float)j / nv;
                    Vector3 n = pole ? poleN : RawNormal(P, u, wrapV && j == nv ? 0f : v, wrapV);
                    if (doFlip && !pole) n = -n;
                    Vector3 p = pos[i, j];
                    Vector4 col = color != null ? color(u, v, p) : Vector4.One;
                    m.AddVertex(p, n, new Vector2(u * uvScale.X, v * uvScale.Y), col);
                }
            }
            int cols = nv + 1;
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    int a = start + i * cols + j, b = start + (i + 1) * cols + j, c = b + 1, d = a + 1;
                    if (doFlip) { m.AddTriangle(a, c, b); m.AddTriangle(a, d, c); }
                    else { m.AddTriangle(a, b, c); m.AddTriangle(a, c, d); }
                }
        }

        public static void Grid(MeshData m, int nu, int nv, SurfaceFn P, SurfaceColorFn color, Vector2 uvScale, bool wrapV = true, bool autoOrient = true, bool flip = false)
        {
            Grid(m, Uniform(nu), nv, P, color, uvScale, wrapV, autoOrient, flip);
        }

        public static float[] Uniform(int n)
        {
            var a = new float[n + 1];
            for (int i = 0; i <= n; i++) a[i] = (float)i / n;
            return a;
        }

        /// <summary>Uniform samples plus extra breakpoints (sorted, deduplicated) — for crisp color bands.</summary>
        public static float[] Samples(int n, params float[] extra)
        {
            var l = new List<float>(Uniform(n));
            if (extra != null) foreach (var e in extra) if (e > 0 && e < 1) l.Add(e);
            l.Sort();
            var r = new List<float>();
            foreach (var x in l) if (r.Count == 0 || x - r[r.Count - 1] > 1e-4f) r.Add(x);
            return r.ToArray();
        }

        static Vector3 RawNormal(SurfaceFn P, float u, float v, bool wrapV)
        {
            const float e = 1e-3f;
            float u0 = Math.Max(0f, u - e), u1 = Math.Min(1f, u + e);
            if (u1 - u0 < 1e-5f) { u0 = 0; u1 = 2 * e; }
            float v0 = v - e, v1 = v + e;
            if (!wrapV) { v0 = Math.Max(0f, v0); v1 = Math.Min(1f, v1); }
            Vector3 du = P(u1, v) - P(u0, v);
            Vector3 dv = P(u, Wrap(v1, wrapV)) - P(u, Wrap(v0, wrapV));
            if (dv.LengthSquared() < 1e-16f)
            {
                // near a pole: step inwards
                float uu = u < 0.5f ? u + 0.01f : u - 0.01f;
                dv = P(uu, Wrap(v1, wrapV)) - P(uu, Wrap(v0, wrapV));
            }
            float lu = du.Length(), lv = dv.Length();
            if (lu < 1e-20f || lv < 1e-20f) return Vector3.UnitY;
            Vector3 c = Vector3.Cross(du / lu, dv / lv);
            float lc = c.Length();
            return lc > 1e-9f ? c / lc : Vector3.UnitY;
        }

        static float Wrap(float v, bool wrap)
        {
            if (!wrap) return v;
            if (v < 0) return v + 1;
            if (v > 1) return v - 1;
            return v;
        }

        /// <summary>Tube through a polyline with per-node radii (elliptic: rx sideways, ry along the frame's up).</summary>
        public static void Tube(MeshData m, IList<Vector3> path, IList<float> radii, int sides, Func<float, float, Vector4> color,
                                bool capStart, bool capEnd, Vector3 upHint, float uvAround = 1f, float uvAlong = 1f, float ellipse = 1f)
        {
            int n = path.Count;
            if (n < 2) return;
            var tangents = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 t = i == 0 ? path[1] - path[0] : i == n - 1 ? path[n - 1] - path[n - 2] : path[i + 1] - path[i - 1];
                tangents[i] = MathX.SafeNormalize(t, Vector3.UnitZ);
            }
            // parallel transport frames
            var ups = new Vector3[n];
            Vector3 up = upHint - tangents[0] * Vector3.Dot(upHint, tangents[0]);
            if (up.LengthSquared() < 1e-8f) up = Math.Abs(tangents[0].Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
            up = Vector3.Normalize(up - tangents[0] * Vector3.Dot(up, tangents[0]));
            ups[0] = up;
            for (int i = 1; i < n; i++)
            {
                Vector3 u2 = ups[i - 1] - tangents[i] * Vector3.Dot(ups[i - 1], tangents[i]);
                ups[i] = MathX.SafeNormalize(u2, ups[i - 1]);
            }
            float total = 0;
            var lens = new float[n];
            for (int i = 1; i < n; i++) { total += Vector3.Distance(path[i], path[i - 1]); lens[i] = total; }
            if (total <= 0) total = 1;
            int start = m.VertexCount;
            for (int i = 0; i < n; i++)
            {
                Vector3 t = tangents[i], uu = ups[i], s = Vector3.Cross(t, uu);
                float r = radii[i];
                for (int j = 0; j <= sides; j++)
                {
                    float a = (float)j / sides * F.TwoPi;
                    Vector3 dir = s * F.Cos(a) + uu * F.Sin(a);
                    Vector3 off = s * F.Cos(a) * r + uu * F.Sin(a) * r * ellipse;
                    Vector3 nrm = MathX.SafeNormalize(s * F.Cos(a) * ellipse + uu * F.Sin(a), dir);
                    m.AddVertex(path[i] + off, nrm, new Vector2((float)j / sides * uvAround, lens[i] * uvAlong), color != null ? color(lens[i] / total, (float)j / sides) : Vector4.One);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = start + i * (sides + 1) + j, b = a + sides + 1;
                    m.AddTriangle(a, b + 1, a + 1); m.AddTriangle(a, b, b + 1);
                }
            if (capStart && radii[0] > 0) Cap(m, start, sides, path[0], -tangents[0], color != null ? color(0, 0) : Vector4.One, false);
            if (capEnd && radii[n - 1] > 0) Cap(m, start + (n - 1) * (sides + 1), sides, path[n - 1], tangents[n - 1], color != null ? color(1, 0) : Vector4.One, true);
        }

        static void Cap(MeshData m, int ringStart, int sides, Vector3 center, Vector3 normal, Vector4 color, bool reverse)
        {
            int c = m.AddVertex(center, normal, new Vector2(0.5f, 0.5f), color);
            int s0 = m.VertexCount;
            for (int j = 0; j < sides; j++)
                m.AddVertex(m.Positions[ringStart + j], normal, new Vector2(0.5f, 0.5f), color);
            for (int j = 0; j < sides; j++)
            {
                int a = s0 + j, b = s0 + (j + 1) % sides;
                if (reverse) m.AddTriangle(c, b, a); else m.AddTriangle(c, a, b);
            }
        }

        /// <summary>UV-sphere ellipsoid.</summary>
        public static void Ellipsoid(MeshData m, Vector3 center, Vector3 radii, Vector4 color, int seg = 12, int rings = 8)
        {
            int start = m.VertexCount;
            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings, phi = v * F.Pi;
                for (int s = 0; s <= seg; s++)
                {
                    float u = (float)s / seg, th = u * F.TwoPi;
                    var n = new Vector3(F.Sin(phi) * F.Sin(th), F.Cos(phi), F.Sin(phi) * F.Cos(th));
                    var p = center + n * radii;
                    m.AddVertex(p, Vector3.Normalize(n / radii), new Vector2(u, v), color);
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < seg; s++)
                {
                    int a = start + r * (seg + 1) + s, b = a + seg + 1;
                    m.AddTriangle(a, b, a + 1); m.AddTriangle(a + 1, b, b + 1);
                }
        }

        /// <summary>Closed cylinder/cone between two points.</summary>
        public static void Cylinder(MeshData m, Vector3 a, Vector3 b, float ra, float rb, int sides, Vector4 color, bool caps = true)
        {
            Tube(m, new[] { a, b }, new[] { ra, rb }, sides, (u, v) => color, caps, caps, Vector3.UnitY);
        }

        /// <summary>Axis-aligned-ish box given center, half extents and a rotation.</summary>
        public static void Box(MeshData m, Vector3 center, Vector3 half, Quaternion rot, Vector4 color)
        {
            Vector3[] n = { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ };
            foreach (var f in n)
            {
                Vector3 u = Math.Abs(f.Y) > 0.5f ? Vector3.UnitX : Vector3.UnitY;
                Vector3 v = Vector3.Cross(f, u);
                Func<Vector3, Vector3> T = p => center + Vector3.Transform(p * half, rot);
                Vector3 fn = Vector3.Transform(f, rot);
                int i0 = m.AddVertex(T(f - u - v), fn, Vector2.Zero, color);
                int i1 = m.AddVertex(T(f + u - v), fn, Vector2.UnitX, color);
                int i2 = m.AddVertex(T(f + u + v), fn, Vector2.One, color);
                int i3 = m.AddVertex(T(f - u + v), fn, Vector2.UnitY, color);
                m.AddQuad(i0, i1, i2, i3);
            }
        }

        /// <summary>Double-sided quad (two faces) centered at c spanning axes a (half) and b (half).</summary>
        public static void Card(MeshData m, Vector3 c, Vector3 halfA, Vector3 halfB, Vector4 colBottom, Vector4 colTop, Vector2 uv0, Vector2 uv1, Vector3? normalOverride = null)
        {
            Vector3 n = normalOverride ?? MathX.SafeNormalize(Vector3.Cross(halfA, halfB), Vector3.UnitY);
            int a = m.AddVertex(c - halfA - halfB, n, new Vector2(uv0.X, uv1.Y), colBottom);
            int b = m.AddVertex(c + halfA - halfB, n, new Vector2(uv1.X, uv1.Y), colBottom);
            int d = m.AddVertex(c + halfA + halfB, n, new Vector2(uv1.X, uv0.Y), colTop);
            int e = m.AddVertex(c - halfA + halfB, n, new Vector2(uv0.X, uv0.Y), colTop);
            m.AddQuad(a, b, d, e);
        }

        public static MeshData Transformed(MeshData src, Matrix4x4 t)
        {
            var m = new MeshData();
            m.Append(src, t);
            return m;
        }

        /// <summary>Mirror across X=0 (left part -> right part), fixing winding and normals.</summary>
        public static MeshData MirrorX(MeshData src)
        {
            var m = new MeshData();
            for (int i = 0; i < src.VertexCount; i++)
            {
                var p = src.Positions[i]; var n = src.Normals[i];
                m.AddVertex(new Vector3(-p.X, p.Y, p.Z), new Vector3(-n.X, n.Y, n.Z), src.UVs[i], src.Colors[i]);
            }
            for (int i = 0; i + 2 < src.Indices.Count; i += 3)
            {
                m.Indices.Add(src.Indices[i]); m.Indices.Add(src.Indices[i + 2]); m.Indices.Add(src.Indices[i + 1]);
            }
            return m;
        }

        /// <summary>Multiplies vertex colors by a factor in [lo, hi] driven by a value noise over position (organic variation).</summary>
        public static void ColorNoise(MeshData m, Noise noise, float freq, float lo, float hi, int from = 0)
        {
            for (int i = from; i < m.VertexCount; i++)
            {
                var p = m.Positions[i];
                float n = noise.Sample(p.X * freq + p.Y * 0.37f * freq, p.Z * freq - p.Y * 0.61f * freq) * 0.5f + 0.5f;
                float k = F.Lerp(lo, hi, n);
                m.Colors[i] = F.Mul(m.Colors[i], k);
            }
        }

        /// <summary>Area-weighted smooth normals that also work for millimetre-sized triangles (hummingbird).</summary>
        public static void RecalcNormals(MeshData m)
        {
            var acc = new Vector3[m.Positions.Count];
            for (int i = 0; i + 2 < m.Indices.Count; i += 3)
            {
                int a = (int)m.Indices[i], b = (int)m.Indices[i + 1], c = (int)m.Indices[i + 2];
                Vector3 n = Vector3.Cross(m.Positions[b] - m.Positions[a], m.Positions[c] - m.Positions[a]);
                acc[a] += n; acc[b] += n; acc[c] += n;
            }
            for (int i = 0; i < acc.Length; i++)
            {
                float l = acc[i].Length();
                if (l > 1e-24f) m.Normals[i] = acc[i] / l;
            }
        }

        /// <summary>Two-bone IK in a plane: returns the middle joint for a chain root->target with lengths a,b bending toward bendDir.</summary>
        public static Vector3 TwoBoneJoint(Vector3 root, Vector3 target, float a, float b, Vector3 bendDir)
        {
            Vector3 d = target - root;
            float len = d.Length();
            if (len < 1e-6f) return root + bendDir * a;
            Vector3 dn = d / len;
            float L = F.Clamp(len, Math.Abs(a - b) + 1e-4f, a + b - 1e-4f);
            float x = (a * a - b * b + L * L) / (2 * L);
            float h = F.Sqrt(a * a - x * x);
            Vector3 perp = bendDir - dn * Vector3.Dot(bendDir, dn);
            perp = MathX.SafeNormalize(perp, Vector3.UnitZ);
            return root + dn * x + perp * h;
        }
    }
}
