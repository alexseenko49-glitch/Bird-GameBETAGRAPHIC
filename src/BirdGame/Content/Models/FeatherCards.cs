using System;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>Look of one contour feather, decided per card by a <see cref="CardStyleFn"/>.</summary>
    public struct CardStyle
    {
        /// <summary>Length and width in metres.</summary>
        public float Len, Width;
        /// <summary>Height of the tip above the surface / length.</summary>
        public float Lift;
        /// <summary>Width at the tip relative to the middle (1 = broad scale-like feather, 0.4 = lanceolate hackle).</summary>
        public float Taper;
        public Vector4 Base, Tip;
        /// <summary>Thin margin at the very tip (W = 0: none).</summary>
        public Vector4 Edge;
        /// <summary>Crisp cross band in the Tip colour before the Edge margin (needs Edge); costs two more segments near the bird.</summary>
        public bool Band;
        /// <summary>May bend over a strong curve (plumage falling over a shoulder); otherwise such cards are dropped.</summary>
        public bool Supple;
        /// <summary>Grows on the closed end of a surface, where the parameters run together: do not follow them round the pole.</summary>
        public bool Polar;
        /// <summary>Direction the feather points at (projected on the surface).</summary>
        public Vector3 Flow;
        /// <summary>Random spread of the direction (radians).</summary>
        public float Twist;
        /// <summary>Random rotation about the shaft (radians): loose plumage shows edges and gaps, and no card vanishes edge-on.</summary>
        public float Roll;
    }

    /// <summary>Returns false where no feather grows.</summary>
    public delegate bool CardStyleFn(float u, float v, Vector3 p, Vector3 n, float rnd, out CardStyle style);

    /// <summary>
    /// Layered contour plumage: rows of feather cards that start at the front of a surface and follow it backwards, each tip lying over the
    /// bases of the next row. A card bends along the surface it grows on, so it never sinks into it, and carries the surface normal.
    /// </summary>
    public static class FeatherCards
    {
        /// <param name="P">Surface: u along the flow, v 0..1 once around.</param>
        /// <param name="u0">First row (front) and last row; u0 may be larger than u1.</param>
        /// <param name="uMin">Range in which P may be followed; beyond it a card continues straight (free tips).</param>
        /// <param name="size">Scales every card; the number of cards falls with its square (detail levels).</param>
        /// <param name="rowStep">Row distance / card length, <paramref name="colStep"/> card distance / card width.</param>
        /// <returns>Number of cards.</returns>
        public static int Scatter(MeshData m, SurfaceFn P, float u0, float u1, float uMin, float uMax, CardStyleFn style, float size, float rowStep, float colStep, int segs, int seed)
        {
            float dir = u1 >= u0 ? 1f : -1f, u = u0;
            const float e = 1e-3f;
            float eu = e * Math.Max(1e-3f, uMax - uMin);
            int made = 0, row = 0;
            const int probes = 8;
            // bigger cards mostly get wider: long ones would change the silhouette from one detail level to the next
            float lenK = Math.Min(1.4f, F.Pow(size, 0.55f)), widK = size * size / lenK, liftK = F.Pow(size, -0.8f);
            Func<float, float> wrap = x => x - F.Floor(x);
            Func<float, float> clampU = x => F.Clamp(x, uMin, uMax);
            // which side is out: decided once for the whole surface (a flat, flaring row on its own cannot tell)
            float side = 0;
            for (int q = 1; q <= 5; q++)
            {
                float uq = F.Lerp(u0, u1, q / 6f); Vector3 cq = Vector3.Zero;
                for (int i = 0; i < probes; i++) cq += P(uq, (i + 0.5f) / probes) / probes;
                for (int i = 0; i < probes; i++)
                {
                    float v = (i + 0.5f) / probes; Vector3 pq = P(uq, v), n = Vector3.Cross(P(clampU(uq + eu), v) - P(clampU(uq - eu), v), P(uq, wrap(v + e)) - P(uq, wrap(v - e)));
                    float nl = n.Length(), rl = (pq - cq).Length(); if (nl > 1e-16f && rl > 1e-9f) side += Vector3.Dot(n, pq - cq) / (nl * rl);
                }
            }
            for (; row < 400 && (u1 - u) * dir > 0; row++)
            {
                // orientation, average feather length and stretch of this row
                Vector3 c = Vector3.Zero; var pp = new Vector3[probes];
                for (int i = 0; i < probes; i++) { pp[i] = P(u, (i + 0.5f) / probes); c += pp[i]; }
                c /= probes;
                float orient = side, lens = 0, stretch = 0; int cnt = 0;
                for (int i = 0; i < probes; i++)
                {
                    float v = (i + 0.5f) / probes;
                    Vector3 pu = (P(clampU(u + eu), v) - P(clampU(u - eu), v)) / (clampU(u + eu) - clampU(u - eu)), pv = (P(u, wrap(v + e)) - P(u, wrap(v - e))) / (2 * e);
                    Vector3 n = Vector3.Cross(pu, pv);
                    float nl = n.Length(); if (nl > 1e-12f) n /= nl;
                    CardStyle st;
                    if (style(u, v, pp[i], orient < 0 ? -n : n, 0.5f, out st)) { lens += st.Len; cnt++; }
                    stretch += pu.Length();
                }
                float os = orient < 0 ? -1f : 1f;
                stretch = Math.Max(1e-6f, stretch / probes);
                float len = cnt > 0 ? lens / cnt * lenK : 0f;
                float du = cnt > 0 ? len * rowStep / stretch : (uMax - uMin) * 0.02f;

                float vv = F.Hash(seed, row, 1) * 0.05f, vEnd = vv + 1f; int extra = 0, share = 1;
                for (int k = 0; k < 400 && vv < vEnd; k++)
                {
                    float r0 = F.Hash(seed, row, k * 8 + 2), r1 = F.Hash(seed, row, k * 8 + 3), r2 = F.Hash(seed, row, k * 8 + 4), r3 = F.Hash(seed, row, k * 8 + 5);
                    float cu = clampU(u + dir * du * ((extra + r0 - 0.5f) / share)), cv = wrap(vv);
                    Vector3 p = P(cu, cv);
                    float ua = clampU(cu + eu), ub = clampU(cu - eu);
                    Vector3 pu = (P(ua, cv) - P(ub, cv)) / (ua - ub), pv = (P(cu, wrap(cv + e)) - P(cu, wrap(cv - e))) / (2 * e);
                    Vector3 n = Vector3.Cross(pu, pv) * os;
                    float nl = n.Length(), pvl = pv.Length();
                    if (nl < 1e-12f || pvl < 1e-7f) { vv += 0.05f; extra = 0; share = 1; continue; }
                    n /= nl;
                    CardStyle st;
                    if (!style(cu, cv, p, n, r1, out st)) { extra = 0; share = 1; vv += Math.Max(0.004f, Math.Max(0.002f, len * 0.12f) / pvl); continue; }
                    float w = st.Width * widK, l = st.Len * lenK * (0.74f + 0.32f * r1);
                    // where feathers are much shorter than the row average, the row is filled up with extra ones
                    if (extra == 0) share = Math.Max(1, Math.Min(4, (int)(len / (st.Len * lenK) + 0.35f)));
                    if (++extra >= share) { extra = 0; share = 1; vv += F.Clamp(w * colStep * (0.8f + 0.4f * r2) / pvl, 0.0025f, 0.34f); }

                    // neighbours lean, lift and grow together: tufts with gaps between them instead of a comb
                    float ck = 0.75f / Math.Max(1e-4f, l);
                    float c1 = Noise(p * ck, seed) * 2 - 1, c2 = Noise(p * ck * 1.3f, seed + 7), c3 = Noise(p * ck * 0.8f, seed + 13);
                    l *= 0.72f + 0.62f * c3;
                    float tw = ((r3 - 0.5f) * 0.9f + c1 * 1.25f) * st.Twist;
                    Vector3 d = st.Flow - n * Vector3.Dot(st.Flow, n);
                    float dl = d.Length();
                    if (dl < 0.3f * st.Flow.Length()) { extra = 0; share = 1; vv += 0.01f; continue; } // surface facing against the flow: feathers would splay
                    d = dl > 1e-5f ? d / dl : Vector3.Normalize(pu) * dir;
                    Vector3 sd = Vector3.Cross(n, d);
                    d = d * F.Cos(tw) + sd * F.Sin(tw);
                    float lift = st.Lift * liftK * (0.45f + 0.45f * r2 * r2 + 1.1f * c2 * c2);

                    // d = a * Pu + b * Pv
                    float uu = Vector3.Dot(pu, pu), uvd = Vector3.Dot(pu, pv), vvd = Vector3.Dot(pv, pv), du1 = Vector3.Dot(d, pu), dv1 = Vector3.Dot(d, pv);
                    float det = uu * vvd - uvd * uvd;
                    float a = 0, b = 0;
                    if (Math.Abs(det) > 1e-18f) { a = (du1 * vvd - dv1 * uvd) / det; b = (dv1 * uu - du1 * uvd) / det; }
                    Card(m, P, cu, cv, a, b, eu, uMin, uMax, os, p, n, d, l, w, lift, (r2 - 0.5f) * 2f * st.Roll, st, segs, (int)(r0 * 97f), 0.93f + 0.12f * F.Hash(seed, row, k * 8 + 6));
                    made++;
                }
                u += dir * du;
            }
            return made;
        }

        /// <summary>Smooth value noise 0..1.</summary>
        static float Noise(Vector3 p, int seed)
        {
            float fx = F.Floor(p.X), fy = F.Floor(p.Y), fz = F.Floor(p.Z);
            int x = (int)fx, y = (int)fy, z = (int)fz + seed * 101;
            float a = p.X - fx, b = p.Y - fy, c = p.Z - fz;
            a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b); c = c * c * (3 - 2 * c);
            float lo = F.Lerp(F.Lerp(F.Hash(x, y, z), F.Hash(x + 1, y, z), a), F.Lerp(F.Hash(x, y + 1, z), F.Hash(x + 1, y + 1, z), a), b);
            float hi = F.Lerp(F.Lerp(F.Hash(x, y, z + 1), F.Hash(x + 1, y, z + 1), a), F.Lerp(F.Hash(x, y + 1, z + 1), F.Hash(x + 1, y + 1, z + 1), a), b);
            return F.Lerp(lo, hi, c);
        }

        static readonly float[] CoarseRows = { 0f, 0.58f, 0.88f, 1f };
        static readonly float[] BandRows = { 0f, 0.56f, 0.64f, 0.86f, 1f };

        static void Card(MeshData m, SurfaceFn P, float cu, float cv, float a, float b, float eu, float uMin, float uMax, float os, Vector3 p, Vector3 n, Vector3 d,
                         float len, float width, float lift, float roll, CardStyle st, int segs, int barbSeed, float tone)
        {
            bool band = st.Band && st.Edge.W > 0 && segs > 1;
            if (band) segs = 4;
            bool coarse = !band && st.Band && segs == 1; // marks must survive on the coarser levels, they carry the species' look
            if (coarse) segs = 3;
            int prev = -1, v0 = m.VertexCount, t0 = m.Indices.Count;
            Vector3 q = p, nq = n, dq = d;
            float used = 0;
            Vector4 cb = F.Mul(st.Base, tone), ct = F.Mul(st.Tip, tone);
            cb.W = ct.W = BirdSurface.Feather;
            for (int i = 0; i <= segs; i++)
            {
                float t = band ? BandRows[i] : coarse ? CoarseRows[i] : segs == 1 ? i : segs == 2 ? (i == 0 ? 0f : i == 1 ? (st.Edge.W > 0 ? 0.76f : 0.55f) : 1f) : (float)i / segs;
                float s = t * len;
                if (i > 0)
                {
                    float tu = cu + a * s, tv = cv + b * s;
                    if (tu > uMin && tu < uMax && Math.Abs(b * s) < (st.Polar ? 0.13f : 0.4f))
                    {
                        tv -= F.Floor(tv);
                        Vector3 q1 = P(tu, tv);
                        float ua = Math.Min(uMax, tu + eu), ub = Math.Max(uMin, tu - eu);
                        const float e = 1.5e-3f;
                        float va = tv + e, vb = tv - e; if (va >= 1) va -= 1; if (vb < 0) vb += 1;
                        Vector3 nn = Vector3.Cross(P(ua, tv) - P(ub, tv), P(tu, va) - P(tu, vb)) * os;
                        float nl = nn.Length();
                        Vector3 step = q1 - q; float sl = step.Length(), want = s - used;
                        if (sl > 1e-7f && nl > 1e-14f && sl < want * 1.7f)
                        {
                            dq = Vector3.Normalize(Vector3.Lerp(dq, step / sl, 0.9f));
                            // creases (brow, orbit) must not fold a feather: bend the normal gradually
                            nq = Vector3.Normalize(Vector3.Lerp(nq, nn / nl, 0.75f));
                            q = q1;
                        }
                        else q += dq * want;
                    }
                    else { dq = Vector3.Normalize(dq + d * 0.6f); q += dq * (s - used); } // free tip
                    used = s;
                }
                float w = width * 0.5f * (t < 0.55f ? F.Lerp(0.72f, 1f, t / 0.55f) : F.Lerp(1f, st.Taper, (t - 0.55f) / 0.45f));
                Vector3 pos = q + nq * (lift * s + len * (0.05f * t - 0.02f * (1 - t)));
                Vector3 side = Vector3.Cross(nq, dq);
                float sdl = side.Length(); side = sdl > 1e-6f ? side / sdl : Vector3.UnitX;
                if (roll != 0) side = side * F.Cos(roll * t) + nq * F.Sin(roll * t);
                Vector3 nrm = Vector3.Normalize(nq - dq * lift * 0.5f);
                Vector4 c = F.Mix(cb, ct, t); if (coarse) c = i == 0 ? cb : i < 3 ? ct : F.Mul(st.Edge, tone); else if (band) c = i < 2 ? cb : i < 4 ? ct : F.Mul(st.Edge, tone); else if (i == segs && st.Edge.W > 0) c = F.Mix(ct, F.Mul(st.Edge, tone), segs > 1 ? 1f : 0.45f); c.W = BirdSurface.Feather;
                int i0 = m.AddVertex(pos - side * w, nrm, new Vector2(t, barbSeed + 0.002f), c);
                int i1 = m.AddVertex(pos + side * w, nrm, new Vector2(t, barbSeed + 0.998f), c);
                if (prev >= 0) { m.AddTriangle(prev, prev + 1, i1); m.AddTriangle(prev, i1, i0); }
                prev = i0;
            }
            // a card that was bent far off its course by a fold in the surface would stick out like a twig
            Vector3 run = q - p; float rl = run.Length();
            if (rl > 1e-6f && Vector3.Dot(run / rl, d) < (st.Supple ? -0.2f : 0.55f))
            {
                int nv = m.VertexCount - v0;
                m.Positions.RemoveRange(v0, nv); m.Normals.RemoveRange(v0, nv); m.UVs.RemoveRange(v0, nv); m.Colors.RemoveRange(v0, nv);
                m.Indices.RemoveRange(t0, m.Indices.Count - t0);
            }
        }
    }
}
