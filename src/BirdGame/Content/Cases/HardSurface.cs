using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Cases
{
    /// <summary>
    /// Bevelled hard-surface geometry. Vertex colour: r = edge wear (1 on bevels), g = ambient occlusion (1 = open), b = emissive/inlay mask, a = 1.
    /// Every edge has a real rounded bevel, so it catches light like a manufactured object.
    /// </summary>
    public sealed class HardSurface
    {
        public readonly MeshData M = new MeshData();
        public Matrix4x4 T = Matrix4x4.Identity;
        /// <summary>Occlusion and mask written into the next shapes.</summary>
        public float Ao = 1f, Mask;
        /// <summary>W &gt; 0: write this colour instead (accessories, painted things).</summary>
        public Vector4 Color;
        /// <summary>Optional deformation after placement (position, normal).</summary>
        public Func<Vector3, Vector3> Bend;
        /// <summary>Extra occlusion as a function of the final position (contact shadows, inside of a box).</summary>
        public Func<Vector3, float> AoAt;

        public int V(Vector3 p, Vector3 n, float edge = 0f, float ao = 1f)
        {
            Vector3 q = Vector3.Transform(p, T), m = Vector3.TransformNormal(n, T);
            if (Bend != null)
            {
                m = Vector3.Normalize(m); Vector3 a = Vector3.Normalize(Vector3.Cross(m, Math.Abs(m.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX)), b = Vector3.Cross(m, a); const float e = 1e-3f;
                Vector3 q0 = Bend(q), qa = Bend(q + a * e) - q0, qb = Bend(q + b * e) - q0; m = Vector3.Cross(qa, qb); if (Vector3.Dot(m, Bend(q + Vector3.Normalize(Vector3.TransformNormal(n, T)) * e) - q0) < 0) m = -m; q = q0;
            }
            m = m.LengthSquared() > 1e-16f ? Vector3.Normalize(m) : Vector3.UnitY;
            float o = ao * Ao; if (AoAt != null) o *= AoAt(q);
            return M.AddVertex(q, m, Vector2.Zero, Color.W > 0 ? F.Mul(Color, F.Lerp(0.6f, 1f, o)) : new Vector4(edge, o, Mask, 1));
        }

        void Quad(int a, int b, int c, int d) { M.AddTriangle(a, b, c); M.AddTriangle(a, c, d); }

        void Grid(int nu, int nv, Func<int, int, int> vert, bool wrap = false)
        {
            var id = new int[nu, nv];
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++) id[i, j] = vert(i, j);
            for (int i = 0; i + 1 < nu; i++) for (int j = 0; j + (wrap ? 0 : 1) < nv; j++) { int k = (j + 1) % nv; Quad(id[i, j], id[i + 1, j], id[i + 1, k], id[i, k]); }
        }

        /// <summary>Box with rounded edges. sub = extra cuts per side (for bending and occlusion).</summary>
        public HardSurface Box(Vector3 c, Vector3 half, float r, int seg = 3, int sub = 0)
        {
            r = Math.Min(r, Math.Min(half.X, Math.Min(half.Y, half.Z)) * 0.999f);
            for (int f = 0; f < 6; f++)
            {
                int ax = f / 2, au = (ax + 1) % 3, av = (ax + 2) % 3; float s = (f & 1) == 0 ? 1 : -1;
                float[] h = { half.X, half.Y, half.Z };
                Func<float, List<Vector3>> line = hh => // (base, tan, edge)
                {
                    var l = new List<Vector3>(); float bs = hh - r, inset = Math.Min(bs, r * 1.6f);
                    for (int i = 0; i <= seg; i++) l.Add(new Vector3(-bs, -F.Tan((1f - (float)i / seg) * 0.25f * F.Pi), 1f));
                    if (inset > 1e-5f && bs - inset > 1e-5f) l.Add(new Vector3(-bs + inset, 0, 0));
                    for (int i = 1; i <= sub; i++) l.Add(new Vector3(F.Lerp(-bs + inset, bs - inset, (float)i / (sub + 1)), 0, 0));
                    if (inset > 1e-5f && bs - inset > 1e-5f) l.Add(new Vector3(bs - inset, 0, 0));
                    for (int i = 0; i <= seg; i++) l.Add(new Vector3(bs, F.Tan((float)i / seg * 0.25f * F.Pi), 1f));
                    return l;
                };
                var lu = line(h[au]); var lv = line(h[av]);
                Grid(lu.Count, lv.Count, (i, j) =>
                {
                    Vector3 n = Vector3.Normalize(new Vector3(lu[i].Y, lv[j].Y, 1f)); float[] p = new float[3], m = new float[3];
                    p[au] = lu[i].X + n.X * r; p[av] = lv[j].X + n.Y * r; p[ax] = s * (h[ax] - r + n.Z * r); m[au] = n.X; m[av] = n.Y; m[ax] = s * n.Z;
                    return V(c + new Vector3(p[0], p[1], p[2]), new Vector3(m[0], m[1], m[2]), Math.Max(lu[i].Z, lv[j].Z));
                });
            }
            return this;
        }

        /// <summary>Outline (counter-clockwise in xy, star-shaped around its centre) extruded along z from -half to +half with rounded rims.</summary>
        public HardSurface Prism(IList<Vector2> o, float half, float r, int seg = 3, bool smooth = false, bool back = true)
        {
            int n = o.Count; Vector2 c = Vector2.Zero; foreach (var p in o) c += p; c /= n;
            var nrm = new Vector2[n]; var mit = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 a = Vector2.Normalize(o[i] - o[(i + n - 1) % n]), b = Vector2.Normalize(o[(i + 1) % n] - o[i]), na = new Vector2(a.Y, -a.X), nb = new Vector2(b.Y, -b.X), m = Vector2.Normalize(na + nb);
                nrm[i] = nb; mit[i] = m / Math.Max(0.5f, Vector2.Dot(m, nb));
            }
            // rings: back face rim -> side -> front face rim
            var ring = new List<Vector3>(); // (inset, z, normal angle)
            for (int k = 0; k <= seg; k++) { float a = (float)k / seg * 0.5f * F.Pi; ring.Add(new Vector3(r * (1 - F.Sin(a)), -half + r * (1 - F.Cos(a)), -(0.5f * F.Pi - a))); }
            for (int k = 0; k <= seg; k++) { float a = (float)k / seg * 0.5f * F.Pi; ring.Add(new Vector3(r * (1 - F.Cos(a)), half - r * (1 - F.Sin(a)), a)); }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n; Vector2 ni = smooth ? Vector2.Normalize(mit[i]) : nrm[i], nj = smooth ? Vector2.Normalize(mit[j]) : nrm[i];
                Grid(ring.Count, 2, (k, e) => { var q = ring[k]; Vector2 p = (e == 0 ? o[i] - mit[i] * q.X : o[j] - mit[j] * q.X), nn = e == 0 ? ni : nj; return V(new Vector3(p, q.Y), new Vector3(nn * F.Cos(q.Z), F.Sin(q.Z)), k == 0 || k == ring.Count - 1 ? 0.6f : 1f); });
            }
            for (int s = back ? -1 : 1; s <= 1; s += 2)
            {
                int m = V(new Vector3(c, s * half), new Vector3(0, 0, s)); int[] a = new int[n], b = new int[n];
                for (int i = 0; i < n; i++) { Vector2 p = o[i] - mit[i] * r, q = Vector2.Lerp(p, c, Math.Min(0.5f, r * 1.6f / Math.Max(1e-4f, (p - c).Length()))); a[i] = V(new Vector3(p, s * half), new Vector3(0, 0, s), 0.6f); b[i] = V(new Vector3(q, s * half), new Vector3(0, 0, s)); }
                for (int i = 0; i < n; i++) { int j = (i + 1) % n; Quad(a[i], a[j], b[j], b[i]); M.AddTriangle(b[i], b[j], m); }
            }
            return this;
        }

        /// <summary>Body of revolution around y; profile points (radius, y); hard = split normals at corners sharper than ~35 degrees. sq = superellipse exponent of the section.</summary>
        public HardSurface Lathe(IList<Vector2> prof, int seg, Func<int, float, float> scale = null, float edge = 0f, float from = 0f, float to = 1f)
        {
            int n = prof.Count; bool full = to - from > 0.999f;
            for (int i = 0; i + 1 < n; i++)
            {
                Vector2 d = prof[i + 1] - prof[i]; if (d.LengthSquared() < 1e-12f) continue; Vector2 nn = Vector2.Normalize(new Vector2(d.Y, -d.X));
                Func<int, Vector2> at = k => { Vector2 other = nn; int a = k == i ? i - 1 : i + 1; if (a >= 0 && a + 1 < n) { Vector2 e = prof[a + 1] - prof[a]; if (e.LengthSquared() > 1e-12f) { e = Vector2.Normalize(new Vector2(e.Y, -e.X)); if (Vector2.Dot(e, nn) > 0.8f) other = e; } } return Vector2.Normalize(nn + other); };
                Vector2 n0 = at(i), n1 = at(i + 1);
                Grid(2, seg + 1, (k, j) =>
                {
                    float t = F.Lerp(from, to, (float)j / seg), a = t * F.TwoPi; Vector2 p = k == 0 ? prof[i] : prof[i + 1], q = k == 0 ? n0 : n1; float s = scale != null ? scale(k == 0 ? i : i + 1, t) : 1f;
                    Vector3 m = new Vector3(F.Sin(a) * q.X, q.Y, F.Cos(a) * q.X);
                    if (scale != null) { float e = 0.004f, ds = (scale(k == 0 ? i : i + 1, t + e) - scale(k == 0 ? i : i + 1, t - e)) / (2 * e * F.TwoPi) / Math.Max(0.05f, s); m -= new Vector3(F.Cos(a), 0, -F.Sin(a)) * ds * q.X; }
                    return V(new Vector3(F.Sin(a) * p.X * s, p.Y, F.Cos(a) * p.X * s), m, edge);
                });
            }
            return this;
        }

        /// <summary>Free surface P(u, v) with numeric normals; back = second skin at that distance behind it. e = edge wear along the rim.</summary>
        public HardSurface Surface(Func<float, float, Vector3> P, int nu, int nv, float back = 0f, float e = 0f)
        {
            Func<float, float, Vector3> N = (u, v) => { const float d = 2e-3f; u = F.Clamp(u, 0.01f, 0.99f); /* off the poles */ Vector3 n = Vector3.Cross(P(Math.Min(1, u + d), v) - P(Math.Max(0, u - d), v), P(u, Math.Min(1, v + d)) - P(u, Math.Max(0, v - d))); return n.LengthSquared() > 1e-18f ? Vector3.Normalize(n) : Vector3.UnitY; };
            for (int s = 0; s < (back > 0 ? 2 : 1); s++)
            {
                int k = s; Grid(nu + 1, nv + 1, (i, j) => { float u = (float)i / nu, v = (float)j / nv; Vector3 n = N(u, v); float rim = Math.Max(F.Abs(v * 2 - 1), F.Abs(u * 2 - 1)); return V(P(u, v) - n * (k * back * (1 - F.Pow(rim, 8f))), k == 0 ? n : -n, rim > 0.9f ? e : 0f); });
            }
            return this;
        }

        public HardSurface Dome(Vector3 at, Vector3 dir, float r, float flat = 0.55f, int seg = 10)
        {
            var old = T; T = Align(dir) * Matrix4x4.CreateTranslation(at) * T; var p = new List<Vector2>();
            for (int i = 0; i <= 4; i++) { float a = i / 4f * 0.5f * F.Pi; p.Add(new Vector2(Math.Max(1e-5f, r * F.Cos(a)), r * flat * F.Sin(a))); }
            Lathe(p, seg, null, 0.7f); T = old; return this;
        }

        public HardSurface Ball(Vector3 c, Vector3 r, int seg = 20, int rings = 12)
        {
            Grid(rings + 1, seg + 1, (i, j) => { float a = (float)i / rings * F.Pi, b = (float)j / seg * F.TwoPi; Vector3 n = new Vector3(F.Sin(a) * F.Sin(b), -F.Cos(a), F.Sin(a) * F.Cos(b)); return V(c + n * r, n / r); });
            return this;
        }

        public HardSurface Cylinder(Vector3 a, Vector3 b, float r, float bevel, int seg = 16)
        {
            var old = T; Vector3 d = b - a; T = Align(d) * Matrix4x4.CreateTranslation(a) * T; float l = d.Length(); bevel = Math.Min(bevel, Math.Min(r, l * 0.5f) * 0.95f);
            var p = new List<Vector2> { new Vector2(1e-5f, 0) };
            for (int i = 0; i <= 3; i++) { float t = i / 3f * 0.5f * F.Pi; p.Add(new Vector2(r - bevel + bevel * F.Sin(t), bevel - bevel * F.Cos(t))); }
            for (int i = 0; i <= 3; i++) { float t = i / 3f * 0.5f * F.Pi; p.Add(new Vector2(r - bevel + bevel * F.Cos(t), l - bevel + bevel * F.Sin(t))); }
            p.Add(new Vector2(1e-5f, l)); Lathe(p, seg, null, 0.35f); T = old; return this;
        }

        /// <summary>Rotation that turns +y into dir.</summary>
        public static Matrix4x4 Align(Vector3 dir)
        {
            Vector3 y = Vector3.Normalize(dir), x = Math.Abs(y.Y) > 0.999f ? Vector3.UnitX : Vector3.Normalize(Vector3.Cross(Vector3.UnitY, y)), z = Vector3.Cross(x, y);
            return new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
        }

        /// <summary>Round bar along a path (radius over 0..1); closed = ring.</summary>
        public HardSurface Tube(IList<Vector3> path, Func<float, float> radius, int seg = 10, bool closed = false, float edge = 0f)
        {
            int n = path.Count; Vector3 up = Vector3.UnitY, prev = Vector3.Zero; var fr = new Vector3[n, 3];
            for (int i = 0; i < n; i++)
            {
                Vector3 t = Vector3.Normalize(path[closed ? (i + 1) % n : Math.Min(n - 1, i + 1)] - path[closed ? (i + n - 1) % n : Math.Max(0, i - 1)]);
                if (i == 0) { up = Math.Abs(t.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX; } Vector3 b = Vector3.Normalize(Vector3.Cross(t, up)); up = Vector3.Cross(b, t); fr[i, 0] = t; fr[i, 1] = b; fr[i, 2] = up;
            }
            int rows = closed ? n + 1 : n;
            Grid(rows, seg + 1, (i, j) => { int k = i % n; float a = (float)j / seg * F.TwoPi, r = radius((float)i / (rows - 1)); Vector3 m = fr[k, 1] * F.Cos(a) + fr[k, 2] * F.Sin(a); return V(path[k] + m * r, m, edge); });
            if (!closed) for (int e = 0; e < 2; e++) { int k = e == 0 ? 0 : n - 1; float r = radius(e); if (r < 0.0015f) continue; Vector3 d = fr[k, 0] * (e == 0 ? -1 : 1); Dome(path[k], d, r, 0.6f, seg); }
            return this;
        }

        /// <summary>Flat strap or ribbon along a path; up = outward direction per point; rounded edges.</summary>
        public HardSurface Strap(IList<Vector3> path, IList<Vector3> up, Func<float, float> width, float thick, bool closed = false, float crown = 0f)
        {
            int n = path.Count, rows = closed ? n + 1 : n; const int c = 14;
            Grid(rows, c, (i, j) =>
            {
                int k = i % n; float t = (float)i / (rows - 1), w = width(t) * 0.5f; Vector3 d = Vector3.Normalize(path[closed ? (k + 1) % n : Math.Min(n - 1, k + 1)] - path[closed ? (k + n - 1) % n : Math.Max(0, k - 1)]);
                Vector3 s = Vector3.Normalize(Vector3.Cross(d, up[k])), u = Vector3.Cross(s, d);
                // rounded rectangle: 14 points
                float a = (j + 0.5f) / c * F.TwoPi, ca = F.Cos(a), sa = F.Sin(a), r = thick * 0.5f, x = F.SPow(ca, 0.35f) * w, y = F.SPow(sa, 0.8f) * r + (sa > 0 ? crown * (1 - x * x / (w * w)) : 0f);
                Vector3 m = Vector3.Normalize(s * (F.SPow(ca, 5f) * 1.1f) + u * (F.Abs(sa) > 0.22f ? sa * 1.6f : sa));
                return V(path[k] + s * x + u * y, m, F.Abs(ca) > 0.75f ? 0.9f : 0f);
            }, true);
            if (!closed) for (int e = 0; e < 2; e++)
                {
                    int b = M.VertexCount; int k = e == 0 ? 0 : n - 1; Vector3 d = Vector3.Normalize(path[e == 0 ? 1 : n - 1] - path[e == 0 ? 0 : n - 2]) * (e == 0 ? -1 : 1), s = Vector3.Normalize(Vector3.Cross(d * (e == 0 ? -1 : 1), up[k])), u = Vector3.Cross(s, d * (e == 0 ? -1 : 1)); float w = width(e) * 0.5f, r = thick * 0.5f;
                    int m = V(path[k], d, 0.5f); for (int j = 0; j < c; j++) { float a = (j + 0.5f) / c * F.TwoPi; V(path[k] + s * F.SPow(F.Cos(a), 0.35f) * w + u * F.SPow(F.Sin(a), 0.8f) * r, d, 0.8f); }
                    for (int j = 0; j < c; j++) M.AddTriangle(m, b + 1 + j, b + 1 + (j + 1) % c);
                }
            return this;
        }

        public HardSurface At(Matrix4x4 t) { T = t; return this; }
        public HardSurface At(float x, float y, float z) { T = Matrix4x4.CreateTranslation(x, y, z); return this; }

        public static Vector2[] RoundRect(float hw, float hh, float r, int seg = 4)
        {
            var l = new List<Vector2>(); r = Math.Min(r, Math.Min(hw, hh) * 0.999f); Vector2[] c = { new Vector2(hw - r, -hh + r), new Vector2(hw - r, hh - r), new Vector2(-hw + r, hh - r), new Vector2(-hw + r, -hh + r) };
            for (int k = 0; k < 4; k++) for (int i = 0; i <= seg; i++) { float a = (k - 1 + (float)i / seg) * 0.5f * F.Pi; l.Add(c[k] + new Vector2(F.Cos(a), F.Sin(a)) * r); }
            return l.ToArray();
        }
    }
}
