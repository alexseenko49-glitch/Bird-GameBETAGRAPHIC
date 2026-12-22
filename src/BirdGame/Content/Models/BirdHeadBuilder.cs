using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// Turns a BirdHeadProfile into geometry: one skull surface whose grid lines follow the brow and the mouth line, running into the bill at
    /// the feather line; eyes seated in orbits behind real lids; fleshy gape; two mandibles with cere and nostrils; layered plumage.
    /// </summary>
    public static class BirdHeadBuilder
    {
        public sealed class Result
        {
            public MeshData Head = new MeshData(), Upper = new MeshData(), Lower = new MeshData();
            /// <summary>Pivots in head-part space.</summary>
            public Vector3 BillPivot, LowerPivot;
            public int SurfaceTris, SurfaceVerts;
            public BirdAnchors Anchors = new BirdAnchors();
        }

        public static Result Build(BirdSpec s, BirdPalette pal, BirdDetail q)
        {
            var h = s.Head; var r = new Result();
            r.BillPivot = h.ToPart(new Vector3(0, h.MouthY.At(h.ZBill), h.ZBill));
            r.LowerPivot = h.ToPart(new Vector3(0, h.MouthY.At(h.GapeZ), h.LowerHingeZ));
            Skull(s, pal, q, r);
            for (int side = 1; side >= -1; side -= 2)
            {
                Eye(s, pal, q, r.Head, side);
                if (h.LipBack > 0) { Lip(s, pal, q, r.Head, Vector3.Zero, side, true); Lip(s, pal, q, r.Lower, r.LowerPivot, side, false); }
            }
            UpperBill(s, pal, q, r);
            LowerBill(s, pal, q, r);
            if (q.Cards) { Plumage(s, pal, q, r.Head); Bristles(s, q, r.Head); }
            Tufts(s, pal, q, r.Head);

            float k = h.Scale;
            Vector3 eye = h.ToPart(h.FrontEyes ? new Vector3(h.EyeX, 0, h.EyeFrontZ - h.EyeballR * 0.4f) : new Vector3(h.EyeX - h.EyeballR * 0.6f, 0, 0));
            var a = r.Anchors;
            a.EyeL = eye; a.EyeRt = new Vector3(-eye.X, eye.Y, eye.Z); a.EyeRadius = h.IrisR * 1.35f * k;
            a.EyeAxisL = new Vector3(F.Cos(h.EyeForward * F.Deg), 0, F.Sin(h.EyeForward * F.Deg));
            a.HeadCenter = h.ToPart(new Vector3(0, -0.1f, -0.7f));
            a.HeadTop = h.ToPart(new Vector3(0, h.Crown.At(-0.5f) - 0.03f, -0.5f));
            a.HeadFront = h.ToPart(new Vector3(0, h.Crown.At(h.ZBill - 0.15f), h.ZBill - 0.15f));
            a.HeadBack = h.ToPart(new Vector3(0, 0, h.ZBack));
            a.HeadRadius = k * 1.18f * h.HalfWidth.At(-1f);
            return r;
        }

        static Vector4 Id(Vector4 c, float id) { return BirdSurface.With(c, id); }

        /// <summary>Plumage colour at a head-unit position.</summary>
        static Vector4 PlumageColor(BirdSpec s, BirdPalette pal, Vector3 p)
        {
            var h = s.Head;
            if (h.ColorAt != null) { var q = h.ColorAt(pal, p); q.W = 1; return q; }
            Vector3 n = new Vector3(F.Clamp(p.X / 1.5f, -1, 1), F.Clamp((p.Y + 0.3f) / 1.75f, -1, 1), F.Clamp((p.Z + 0.8f) / 2.4f, -1, 1));
            var c = h.Plumage != null ? h.Plumage(pal, p) : s.HeadColor(pal, n, n.Y);
            if (h.Tint != null) { var t = h.Tint(p); c = new Vector4(c.X * t.X, c.Y * t.Y, c.Z * t.Z, 1); }
            return c;
        }

        /// <summary>In the bare triangle between eye, gape corner and bill?</summary>
        static bool InLores(BirdHeadProfile h, float z, float y)
        {
            if (!h.BareLores || z > h.ZBill) return false;
            float yg = h.MouthY.At(z), back = F.Lerp(h.IrisR * 1.05f, h.GapeZ, F.Clamp01(y / Math.Min(-0.1f, h.MouthY.At(h.GapeZ))));
            return z > back && y > yg - 0.02f && y < h.BrowY.At(z) - 0.02f;
        }

        // ------------------------------------------------------------------ skull

        static void Skull(BirdSpec s, BirdPalette pal, BirdDetail q, Result r)
        {
            var h = s.Head; var m = r.Head;
            int nz = q.HeadRings, back = Math.Max(3, nz * 3 / 10);
            var zs = new float[nz + 1];
            float zf = -0.85f;
            for (int i = 0; i <= nz; i++)
                zs[i] = i <= back ? F.Lerp(h.ZBack, zf, F.Pow((float)i / back, 0.85f)) : F.Lerp(zf, h.ZBill, (float)(i - back) / (nz - back));
            int n1 = q.CrownCols, n2 = q.FaceCols, n3 = q.ThroatCols, half = n1 + 1 + n2 + n3, cols = half * 2;
            var pos = new Vector3[nz + 1, cols]; var nrm = new Vector3[nz + 1, cols]; var ang = new float[nz + 1, cols];
            for (int i = 0; i <= nz; i++)
            {
                float z = zs[i], top = h.Crown.At(z), bot = h.Throat.At(z);
                float yb = Math.Min(h.BrowY.At(z), top - (top - bot) * 0.12f), yg = F.Clamp(h.MouthY.At(z), bot + (top - bot) * 0.1f, yb - 0.2f);
                float ab = h.AngleAt(z, yb), au = h.AngleAt(z, yb - 0.09f), ag = h.AngleAt(z, yg);
                for (int j = 0; j <= half; j++)
                {
                    float a = j <= n1 ? ab * j / n1 : j <= n1 + 1 ? au : j <= n1 + 1 + n2 ? F.Lerp(au, ag, (float)(j - n1 - 1) / n2) : F.Lerp(ag, F.Pi, (float)(j - n1 - 1 - n2) / n3);
                    Vector3 p = h.Surface(z, a);
                    pos[i, j] = p; ang[i, j] = a;
                    if (j > 0 && j < half) { pos[i, cols - j] = new Vector3(-p.X, p.Y, p.Z); ang[i, cols - j] = F.TwoPi - a; }
                }
            }
            for (int i = 0; i < nz; i++)
                for (int j = 0; j < cols; j++)
                {
                    int j1 = (j + 1) % cols;
                    Vector3 n = Vector3.Cross(pos[i + 1, j1] - pos[i, j], pos[i, j1] - pos[i + 1, j]);
                    nrm[i, j] += n; nrm[i + 1, j] += n; nrm[i, j1] += n; nrm[i + 1, j1] += n;
                }
            var map = new Dictionary<int, int>();
            Func<int, int, bool, int> vert = (i, j, bare) =>
            {
                int key = (i * cols + j) * 2 + (bare ? 1 : 0), ix;
                if (map.TryGetValue(key, out ix)) return ix;
                Vector3 p = pos[i, j], n = nrm[i, j];
                if (Vector3.Dot(n, new Vector3(p.X, p.Y + 0.4f, 0)) < 0) n = -n;
                n = n.LengthSquared() > 1e-16f ? Vector3.Normalize(n) : -Vector3.UnitZ;
                Vector4 c;
                if (bare && h.BareColor != null && (h.BareSkin(p) || !h.BareLores)) c = Id(h.BareColor(p), BirdSurface.Skin);
                else if (bare) c = Id(LoreColor(h, p, PlumageColor(s, pal, p), pal), BirdSurface.Skin);
                else c = Id(F.Mul(PlumageColor(s, pal, p), 0.62f), BirdSurface.Plumage);
                ix = m.AddVertex(h.ToPart(p), n, new Vector2((h.ZBill - p.Z) * 3.2f, ang[i, j] / F.TwoPi * 26f), c);
                map[key] = ix;
                return ix;
            };
            for (int i = 0; i < nz; i++)
                for (int j = 0; j < cols; j++)
                {
                    int j1 = (j + 1) % cols;
                    Vector3 c = (pos[i, j] + pos[i + 1, j] + pos[i, j1] + pos[i + 1, j1]) * 0.25f;
                    bool lores = InLores(h, c.Z, c.Y) && (h.LoreBristles < 0.4f || LoreEdge(h, c.Z, c.Y) > 0.5f), bare = lores || h.BareSkin != null && h.BareSkin(c);
                    int a = vert(i, j, bare), b = vert(i + 1, j, bare), d = vert(i, j1, bare), e = vert(i + 1, j1, bare);
                    m.AddTriangle(a, b, e); m.AddTriangle(a, e, d);
                }
            // mouth cavity: closes the head behind the bill (visible when the bill opens)
            Vector4 throat = Id(new Vector4(0.45f, 0.17f, 0.15f, 1), BirdSurface.Skin);
            int cc = m.AddVertex(h.ToPart(new Vector3(0, h.MouthY.At(h.ZBill), h.ZBill - 0.35f)), Vector3.UnitZ, Vector2.Zero, Id(F.Mul(throat, 0.4f), BirdSurface.Skin)), ring = m.VertexCount;
            for (int j = 0; j < cols; j++)
            {
                Vector3 p = pos[nz, j]; float my = h.MouthY.At(h.ZBill);
                bool own = h.Warp != null; // faces that bulge around the bill: the opening is only plumage
                m.AddVertex(h.ToPart(new Vector3(p.X * 0.9f, my + (p.Y - my) * 0.85f, p.Z - (own ? 0.05f : 0.02f))), Vector3.UnitZ, Vector2.Zero, own ? Id(F.Mul(PlumageColor(s, pal, p + new Vector3(0, 0.3f, 0)), 0.85f), BirdSurface.Plain) : throat);
            }
            if (h.Warp != null)
            {
                // no cavity to show: the face closes around the bill
                Vector3 mean = Vector3.Zero; for (int j = 0; j < cols; j++) mean += m.Positions[ring + j]; m.Positions[cc] = mean / cols;
                for (int j = -1; j < cols; j++) { int k = j < 0 ? cc : ring + j; var kc = F.Mul(PlumageColor(s, pal, new Vector3(0, h.MouthY.At(h.ZBill) + 0.4f, h.ZBill)), 0.8f); kc.W = BirdSurface.Plumage; m.Colors[k] = kc; m.UVs[k] = new Vector2(m.Positions[k].Y, m.Positions[k].X) * 60f; }
            }
            for (int j = 0; j < cols; j++) m.AddTriangle(cc, ring + (j + 1) % cols, ring + j);
            r.SurfaceTris = m.TriangleCount; r.SurfaceVerts = m.VertexCount;
        }

        /// <summary>How far (head units) a point lies in front of the feathered edge of the lores.</summary>
        static float LoreEdge(BirdHeadProfile h, float z, float y)
        {
            return z - F.Lerp(h.IrisR * 1.05f, h.GapeZ, F.Clamp01(y / Math.Min(-0.1f, h.MouthY.At(h.GapeZ))));
        }

        static Vector4 LoreColor(BirdHeadProfile h, Vector3 p, Vector4 plumage, BirdPalette pal)
        {
            float t = F.Smooth(0.35f, h.ZBill, p.Z + 0.35f * F.Smooth(-0.35f, -0.75f, p.Y));
            Vector4 c = F.Mix(h.LoreColorEye, F.Mix(h.LoreColor, pal["cere"], F.Smooth(0.75f, 1f, t)), t);
            // skin turns into plumage gradually, and lies in the shade of the brow
            c = F.Mix(F.Mul(plumage, 0.66f), c, F.Smooth(0.15f, 0.75f, LoreEdge(h, p.Z, p.Y)));
            return F.Mix(c, F.Mul(h.LoreColorEye, 0.55f), 0.75f * F.Smooth(0.30f, 0.04f, h.BrowY.At(p.Z) - p.Y));
        }

        // ------------------------------------------------------------------ eye and lids

        static void Eye(BirdSpec s, BirdPalette pal, BirdDetail q, MeshData m, int side)
        {
            var h = s.Head;
            Vector4 ring = PlumageColor(s, pal, h.FrontEyes ? new Vector3(h.EyeX, h.IrisR * 1.7f, h.EyeFrontZ) : new Vector3(h.EyeX, -h.IrisR * 1.6f, 0));
            float fa = h.EyeForward * F.Deg, da = h.EyeDown * F.Deg;
            Vector3 axis = new Vector3(F.Cos(fa) * F.Cos(da), -F.Sin(da), F.Sin(fa) * F.Cos(da));
            Vector3 up = Vector3.Normalize(Vector3.UnitY - axis * axis.Y), fw = Vector3.Cross(up, axis);
            if (fw.Z < 0) fw = -fw;
            var front = h.FrontEyes ? new FrontSurface(h) : null;
            Vector3 apex = new Vector3(h.EyeX, 0, front != null ? h.EyeFrontZ : 0), centre = apex - axis * h.EyeballR;
            int seg = q.EyeSectors;
            Vector3 mir = new Vector3(side, 1, 1);
            float irisA = (float)Math.Asin(F.Clamp(h.IrisR / h.EyeballR, 0.1f, 0.98f));
            Vector4 iris = Id(s.Iris, BirdSurface.Eye);
            // cornea: rings at the pupil edge and the iris edge
            float[] us = q.HeadRings >= 20 ? new[] { 0f, 0.25f, 0.5f, 0.75f, 1f, 1.14f } : new[] { 0f, 0.5f, 1f, 1.14f };
            int start = m.VertexCount;
            for (int i = 0; i < us.Length; i++)
                for (int j = 0; j <= seg; j++)
                {
                    float th = us[i] * irisA, ph = (float)j / seg * F.TwoPi;
                    Vector3 d = axis * F.Cos(th) + (fw * F.Cos(ph) + up * F.Sin(ph)) * F.Sin(th);
                    m.AddVertex(h.ToPart((centre + d * h.EyeballR) * mir), d * mir, new Vector2(us[i], (float)j / seg), iris);
                }
            Strip(m, start, us.Length - 1, seg);

            // lids: margin on the eyeball, a rolled edge, then out to the skin of the orbit
            Func<float, float> open = ph =>
            {
                float c = F.Cos(ph), sn = F.Sin(ph), rad = h.IrisR * h.LidOpen;
                // almond corners towards bill and ear
                rad *= 1f + 0.08f * F.Pow(Math.Max(0, c), 6f) - 0.07f * F.Smooth(0f, 0.8f, -c);
                // the upper lid is a straight edge that falls towards the bill: the frown
                float den = sn + h.LidSlant * c;
                if (den > 1e-3f) { float lim = h.IrisR * h.UpperLid / den; if (lim < rad) rad = lim; else if (lim < rad * 1.25f) rad -= (rad * 1.25f - lim) * 0.10f; }
                if (-sn > 1e-3f) rad = Math.Min(rad, h.IrisR * h.LowerLid / -sn);
                return rad;
            };
            Vector4 edge = Id(h.LidEdgeColor, BirdSurface.Skin), lid = Id(h.LidColor, BirdSurface.Skin);
            Vector4 orbit = Id(F.Mul(h.LoreColorEye, 0.85f), BirdSurface.Skin);
            float[] add = { 0f, 0.012f, 0.014f, 0.075f, 0.16f, 0.36f };
            float[] raise = { 0.0f, 0.03f, 0.035f, 0.03f, 0f, 0f };
            float[] onSkin = { 0f, 0f, 0f, 0.2f, 0.7f, 1f };
            Vector4[] col = { edge, Id(F.Mix(edge, lid, 0.35f), BirdSurface.Skin), Id(F.Mix(edge, lid, 0.7f), BirdSurface.Skin), Id(F.Mix(lid, orbit, 0.6f), BirdSurface.Skin), orbit, orbit };
            for (int part = 0; part < 3; part++)
            {
                int i0 = part == 0 ? 0 : part == 1 ? 2 : 3, i1 = part == 0 ? 1 : part == 1 ? 3 : 5;
                bool feathered = part == 2 && !h.BareLores; // where the lores are feathered, plumage starts right behind the lid
                start = m.VertexCount;
                for (int i = i0; i <= i1; i++)
                    for (int j = 0; j <= seg; j++)
                    {
                        float ph = (float)j / seg * F.TwoPi, k = h.IrisR / 0.28f;
                        float rad = open(ph) + add[i] * k * (i == 1 || i == 2 ? 0.6f + 0.8f * F.Hash(j % seg, 77) : 1f);
                        // a lid that hangs over the iris lies on the eyeball until it has passed the iris
                        bool over = i >= 3 && rad < h.IrisR * 1.12f;
                        if (over) rad = h.IrisR * (i == 3 ? 1.12f : i == 4 ? 1.30f : 1.75f);
                        Vector3 dir = fw * F.Cos(ph) + up * F.Sin(ph);
                        float th = (float)Math.Asin(Math.Min(0.985f, rad / (h.EyeballR * 1.02f)));
                        Vector3 on = centre + (axis * F.Cos(th) + dir * F.Sin(th)) * (h.EyeballR + (0.004f + raise[i]) * k);
                        Vector3 flat = apex + dir * rad;
                        if (i >= 3) flat.Y = Math.Min(flat.Y, front != null ? 9f : h.BrowY.At(flat.Z) - 0.06f); // ends under the brow shelf
                        Vector3 skin = new Vector3(h.SideX(flat.Z, flat.Y) - (i == 5 ? 0.03f : -0.01f), flat.Y, flat.Z);
                        if (front != null) skin = new Vector3(flat.X, flat.Y, front.Z(flat.X, flat.Y) - (i == 5 ? 0.04f : -0.01f));
                        Vector3 p = Vector3.Lerp(on, skin, over && i == 3 ? 0f : over && i == 4 ? 0.45f : onSkin[i]);
                        // the upper lid disappears in the shade under the brow
                        Vector4 c = i == 5 ? F.Mul(orbit, 1.25f) : i >= 2 ? F.Mix(col[i], F.Mul(orbit, 0.45f), F.Smooth(0.0f, 0.5f, F.Sin(ph))) : col[i];
                        if (i == 2 || i == 3) c = F.Mix(c, orbit, 0.65f * F.Smooth(0.2f, 0.9f, F.Cos(ph))); // towards the bill the ring fades into the lores
                        if (feathered) c = F.Mul(ring, i == 3 ? 0.55f : 0.72f);
                        c.W = feathered ? BirdSurface.Plumage : BirdSurface.Skin;
                        m.AddVertex(h.ToPart(p * mir), axis * mir, new Vector2(rad * 3f, (float)j / seg * 6f), c);
                    }
                Strip(m, start, i1 - i0, seg);
                FixNormals(m, start, axis * mir, i1 - i0, seg);
            }
        }

        /// <summary>Depth of the front of the face over (x, y), for eyes that look forward.</summary>
        sealed class FrontSurface
        {
            readonly List<Vector3> _p = new List<Vector3>();
            public FrontSurface(BirdHeadProfile h)
            {
                for (int i = 0; i <= 44; i++)
                    for (int j = 0; j <= 40; j++) _p.Add(h.Surface(F.Lerp(h.ZBill - 2.4f, h.ZBill, 1f - F.Pow(1f - i / 44f, 1.6f)), F.Pi * j / 40f));
            }
            public float Z(float x, float y)
            {
                float w = 1e-6f, z = 0;
                foreach (var p in _p)
                {
                    float d = (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y);
                    if (d > 0.12f) continue;
                    float k = 1f / (d * d + 2e-5f); w += k; z += p.Z * k;
                }
                return z / w;
            }
        }

        static void Strip(MeshData m, int start, int rows, int seg)
        {
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = start + i * (seg + 1) + j, b = a + seg + 1;
                    m.AddTriangle(a, b, b + 1); m.AddTriangle(a, b + 1, a + 1);
                }
        }

        /// <summary>Smooth normals of the strip at the end of the mesh, facing along 'outward'; closes the seam.</summary>
        static void FixNormals(MeshData m, int start, Vector3 outward, int rows, int seg, bool closed = true)
        {
            int n = m.VertexCount - start; var acc = new Vector3[n];
            for (int t = m.Indices.Count - rows * seg * 6; t < m.Indices.Count; t += 3)
            {
                int a = (int)m.Indices[t] - start, b = (int)m.Indices[t + 1] - start, c = (int)m.Indices[t + 2] - start;
                Vector3 f = Vector3.Cross(m.Positions[b + start] - m.Positions[a + start], m.Positions[c + start] - m.Positions[a + start]);
                if (Vector3.Dot(f, outward) < 0) f = -f;
                acc[a] += f; acc[b] += f; acc[c] += f;
            }
            if (closed) for (int i = 0; i <= rows; i++) { int a = i * (seg + 1), b = a + seg; acc[a] += acc[b]; acc[b] = acc[a]; }
            for (int i = 0; i < n; i++) { float l = acc[i].Length(); if (l > 1e-20f) m.Normals[start + i] = acc[i] / l; }
        }

        // ------------------------------------------------------------------ gape

        /// <summary>Fleshy edge of the mouth from the gape corner to the bill. The lower one belongs to the lower mandible.</summary>
        static void Lip(BirdSpec s, BirdPalette pal, BirdDetail q, MeshData m, Vector3 pivot, int side, bool upper)
        {
            var h = s.Head;
            int nu = Math.Max(4, q.HeadRings / 3), nv = q.HeadRings >= 20 ? 5 : 3;
            Vector4 col = Id(pal["cere"], BirdSurface.Skin);
            int start = m.VertexCount;
            float z1 = h.ZBill + 0.06f;
            for (int i = 0; i <= nu; i++)
            {
                float t = (float)i / nu, z = F.Lerp(h.GapeZ - 0.08f, z1, t), my = h.MouthY.At(z), grow = F.Smooth(0f, 0.25f, t);
                float hh = F.Lerp(h.LipBack, h.LipFront, F.Smooth(0.15f, 1f, t)) * grow * (upper ? 1f : 1.25f);
                for (int j = 0; j <= nv; j++)
                {
                    float f = (float)j / nv;                       // 0 at the mouth line, 1 at the outer edge
                    // one fleshy edge: the upper lip is a thin roll that closes over a flat lower one
                    float y = upper ? my - 0.018f + hh * 2f * f : my + 0.012f - hh * 2f * f;
                    float bulge = upper ? F.Sin(F.Pi * F.Lerp(0.10f, 1f, f)) * h.LipOut * grow : F.Sin(F.Pi * f) * 0.3f * h.LipOut * grow;
                    float x = h.SideX(Math.Min(z, h.ZBill), y) + bulge + (j == nv ? -0.02f : 0.004f) + (j == 0 && !upper ? -0.02f : 0f);
                    Vector4 c = F.Mul(col, F.Lerp(upper ? 0.5f : 0.4f, 1f, F.Smooth(0f, 0.3f, f)) * F.Lerp(0.85f, 1f, t));
                    c.W = BirdSurface.Skin;
                    m.AddVertex(h.ToPart(new Vector3(x * side, y, z)) - pivot, new Vector3(side, 0, 0), new Vector2(z, y), c);
                }
            }
            Strip(m, start, nu, nv);
            FixNormals(m, start, new Vector3(side, 0, 0), nu, nv, false);
        }

        // ------------------------------------------------------------------ bill

        static void UpperBill(BirdSpec s, BirdPalette pal, BirdDetail q, Result r)
        {
            var h = s.Head; var m = r.Upper;
            Vector4 cere = Id(pal["cere"], BirdSurface.Skin), beak = pal["beak"], tip = pal["beak_tip"];
            bool hasCere = h.CereTop > 0 || h.CereSide > 0;
            int nv = q.BillV;
            Func<float, float> edge = psi =>
            {
                float hh = F.Sin(psi);
                return hh > 0.55f ? F.Lerp(h.CereSide, h.CereTop, F.Smooth(0.55f, 1f, hh)) : F.Lerp(h.CereEdge, h.CereSide, F.Smooth(0f, 0.55f, hh));
            };
            Func<float, float, float, Vector3> P = (u, psi, off) =>
            {
                Vector3 p = h.Bill(u, psi);
                p.X *= 1f - 0.09f * F.Smooth(0.07f, 0f, u); // slips under the edge of the face
                if (off == 0) return p;
                Vector3 du = h.Bill(Math.Min(1, u + 0.01f), psi) - h.Bill(Math.Max(0, u - 0.01f), psi), dv = h.Bill(u, Math.Min(F.Pi, psi + 0.02f)) - h.Bill(u, Math.Max(0, psi - 0.02f));
                Vector3 n = Vector3.Cross(du, dv); if (n.LengthSquared() < 1e-14f) return p;
                n = Vector3.Normalize(n); if (n.Y * F.Sin(psi) + n.X * F.Cos(psi) < 0) n = -n;
                return p + n * off;
            };
            int start;
            float swell = hasCere ? 0.016f : 0f;
            if (hasCere)
            {
                // the cere: swollen skin that ends in a soft step on the horn
                float[] f = q.BillU >= 12 ? new[] { 0f, 0.45f, 0.8f, 1f, 1.0f } : new[] { 0f, 0.8f, 1.0f };
                start = m.VertexCount;
                for (int i = 0; i < f.Length; i++)
                    for (int j = 0; j <= nv; j++)
                    {
                        float psi = F.Pi * j / nv, u = edge(psi) * f[i] + (i == f.Length - 1 ? 0.014f : 0f);
                        float off = i == f.Length - 1 ? 0.001f : swell * F.Smooth(0f, 0.6f, f[i]) * (0.35f + 0.65f * F.Sin(psi));
                        Vector4 c = F.Mul(cere, i == f.Length - 1 ? 0.96f : 1f); c.W = BirdSurface.Skin;
                        m.AddVertex(h.ToPart(P(u, psi, off)) - r.BillPivot, Vector3.UnitY, new Vector2(u, psi), c);
                    }
                Strip(m, start, f.Length - 1, nv);
                BillNormals(m, start, f.Length - 1, nv);
            }
            // horn
            start = m.VertexCount;
            int nk = q.BillU;
            for (int i = 0; i <= nk; i++)
                for (int j = 0; j <= nv; j++)
                {
                    float psi = F.Pi * j / nv, t = (float)i / nk, e0 = hasCere ? edge(psi) + 0.008f : 0f, u = F.Lerp(e0, 1f, 1f - F.Pow(1f - t, 1.15f));
                    Vector4 c = h.BillColor != null ? h.BillColor(u, F.Sin(psi)) : F.Mix(beak, tip, F.Smooth(s.BeakTipFrom, 1f, u));
                    if (hasCere) c = F.Mix(cere, c, F.Smooth(0f, 0.22f, u - e0)); // no colour step at the cere
                    c = F.Mul(c, F.Lerp(0.82f, 1f, F.Smooth(0f, 0.4f, F.Sin(psi)))); // the cutting edge is worn and shaded
                    c.W = BirdSurface.Keratin;
                    m.AddVertex(h.ToPart(P(u, psi, 0)) - r.BillPivot, Vector3.UnitY, new Vector2(u, psi / F.TwoPi), c);
                }
            Strip(m, start, nk, nv);
            BillNormals(m, start, nk, nv);
            // palate: concave underside, from the cutting edges up
            start = m.VertexCount;
            int np = Math.Max(4, nk * 2 / 3);
            for (int i = 0; i <= np; i++)
                for (int j = 0; j <= 4; j++)
                {
                    float u = (float)i / np, f = j / 4f * 2 - 1;
                    Vector3 e = h.Bill(u, 0), c = h.Bill(u, F.Pi * 0.5f);
                    float lift = 0.32f * (1 - f * f) * (1 - F.Smooth(0.75f, 1f, u));
                    Vector3 p = new Vector3(e.X * f * 0.985f, e.Y + (c.Y - e.Y) * lift, e.Z + (c.Z - e.Z) * lift);
                    Vector4 k = F.Mix(new Vector4(0.50f, 0.22f, 0.18f, 1), beak, F.Smooth(0.35f, 0.7f, u) * 0.6f + 0.4f * F.Pow(F.Abs(f), 3)); k = F.Mul(k, 0.75f); k.W = BirdSurface.Skin;
                    m.AddVertex(h.ToPart(p) - r.BillPivot, -Vector3.UnitY, new Vector2(u, f), k);
                }
            Strip(m, start, np, 4);
            FixNormals(m, start, -Vector3.UnitY, np, 4, false);

            for (int side = 1; side >= -1; side -= 2) Nostril(h, pal, m, r.BillPivot, side, P, hasCere, swell, q.EyeSectors);
        }

        static void BillNormals(MeshData m, int start, int rows, int seg)
        {
            int n = m.VertexCount - start; var acc = new Vector3[n];
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = i * (seg + 1) + j, b = a + seg + 1;
                    Vector3 f = Vector3.Cross(m.Positions[start + b + 1] - m.Positions[start + a], m.Positions[start + a + 1] - m.Positions[start + b]);
                    acc[a] += f; acc[b] += f; acc[a + 1] += f; acc[b + 1] += f;
                }
            // orientation from the middle of the strip (culmen side faces up)
            int mid = (rows / 2) * (seg + 1) + seg / 2;
            float sg = acc[mid].Y + acc[mid].Z >= 0 ? 1f : -1f;
            for (int i = 0; i < n; i++) { float l = acc[i].Length(); if (l > 1e-20f) m.Normals[start + i] = acc[i] * (sg / l); }
        }

        /// <summary>Slit nostril: a dark floor inside a raised rim.</summary>
        static void Nostril(BirdHeadProfile h, BirdPalette pal, MeshData m, Vector3 pivot, int side, Func<float, float, float, Vector3> P, bool hasCere, float swell, int seg)
        {
            if (h.NostrilLen <= 0) return;
            float k = F.Pow(h.Nostril.Y, h.BillSquare * 0.5f), psi = (float)Math.Asin(F.Clamp(k, 0, 1)), u = h.Nostril.X;
            Vector3 c = P(u, psi, swell), a = P(u + 0.03f, psi, swell) - P(u - 0.03f, psi, swell), b = P(u, psi + 0.08f, swell) - P(u, psi - 0.08f, swell);
            Vector3 n = Vector3.Normalize(Vector3.Cross(a, b)); if (n.X < 0) n = -n;
            Vector3 f = Vector3.Normalize(Vector3.UnitZ - n * n.Z), up = Vector3.Cross(n, f); if (up.Y < 0) up = -up;
            float sl = h.NostrilSlant * F.Deg;
            Vector3 la = f * F.Cos(sl) + up * F.Sin(sl), lb = up * F.Cos(sl) - f * F.Sin(sl);
            Vector4 dark = new Vector4(0.02f, 0.01f, 0.008f, BirdSurface.Plain), rim = Id(F.Mul(hasCere ? pal["cere"] : pal["beak"], 0.93f), BirdSurface.Skin);
            Vector3 mir = new Vector3(side, 1, 1);
            int sg = Math.Max(8, seg / 2), start = m.VertexCount;
            float[] rad = { 0f, 0.78f, 1.0f, 1.02f, 1.22f, 1.6f }, off = { 0.004f, 0.004f, 0.012f, 0.012f, 0.012f, -0.010f };
            for (int part = 0; part < 2; part++)
            {
                int i0 = part == 0 ? 0 : 3, i1 = part == 0 ? 2 : 5; start = m.VertexCount;
                for (int i = i0; i <= i1; i++)
                    for (int j = 0; j <= sg; j++)
                    {
                        float ph = F.TwoPi * j / sg, cs = F.Cos(ph), sn = F.Sin(ph);
                        float wid = h.NostrilWid * (1f + 0.35f * cs), grow = (rad[i] - 1f) * h.NostrilWid; // rounder in front; the rim keeps its width
                        Vector3 p = c + la * cs * (h.NostrilLen * Math.Min(1f, rad[i]) + Math.Max(0, grow)) + lb * sn * (wid * Math.Min(1f, rad[i]) + Math.Max(0, grow)) + n * off[i];
                        m.AddVertex(h.ToPart(p * mir) - pivot, n * mir, new Vector2(rad[i], ph), part == 0 ? (i == 2 ? BirdSurface.With(F.Mix(dark, rim, 0.3f), BirdSurface.Plain) : dark) : rim);
                    }
                Strip(m, start, i1 - i0, sg);
                FixNormals(m, start, n * mir, i1 - i0, sg);
            }
        }

        static void LowerBill(BirdSpec s, BirdPalette pal, BirdDetail q, Result r)
        {
            var h = s.Head; var m = r.Lower;
            Vector4 low = pal["beak_lower"], tip = pal["beak_tip"], cere = pal["cere"];
            int nu = Math.Max(4, q.BillU * 2 / 3), nv = Math.Max(4, q.BillV - 2), start = m.VertexCount;
            // skin at the base, horn in front (separate vertices)
            float split = h.CereEdge > 0 ? 0.30f : 0f;
            for (int part = split > 0 ? 0 : 1; part < 2; part++)
            {
                float ua = part == 0 ? 0f : split, ub = part == 0 ? split : 1f;
                int n = part == 0 ? 2 : nu; start = m.VertexCount;
                for (int i = 0; i <= n; i++)
                    for (int j = 0; j <= nv; j++)
                    {
                        float u = F.Lerp(ua, ub, (float)i / n), psi = F.Pi * j / nv;
                        float top = h.LowerTopY.At(u), bot = h.LowerBottomY.At(u), w = h.LowerWidth.At(u);
                        Vector3 p = new Vector3(w * F.SPow(F.Cos(psi), 0.85f), top - (top - bot) * F.Pow(F.Sin(psi), 0.9f), h.LowerTopZ.At(u));
                        Vector4 c = part == 0 ? Id(F.Mul(cere, 0.96f), BirdSurface.Skin) : Id(h.LowerColor != null ? h.LowerColor(u, F.Sin(psi)) : F.Mix(low, tip, F.Smooth(0.7f, 1f, u) * 0.5f), BirdSurface.Keratin);
                        m.AddVertex(h.ToPart(p) - r.LowerPivot, -Vector3.UnitY, new Vector2(u, psi / F.TwoPi), c);
                    }
                Strip(m, start, n, nv);
                FixNormals(m, start, -Vector3.UnitY, n, nv, false);
                for (int i = start; i < m.VertexCount; i++)
                {
                    // the rim rows face sideways, whatever the triangle test decided
                    Vector3 nn = m.Normals[i], pp = m.Positions[i];
                    if (nn.X * pp.X < 0) m.Normals[i] = new Vector3(-nn.X, nn.Y, nn.Z);
                }
            }
            // floor of the mouth with a tongue
            start = m.VertexCount;
            for (int i = 0; i <= nu; i++)
                for (int j = 0; j <= 6; j++)
                {
                    float u = (float)i / nu, f = j / 6f * 2 - 1, top = h.LowerTopY.At(u), bot = h.LowerBottomY.At(u);
                    float tongue = F.Smooth(0.45f, 0.1f, F.Abs(f)) * F.Smooth(0.85f, 0.6f, u) * Math.Min(0.10f, 0.35f * (top - bot));
                    float y = top - (top - bot) * 0.45f * (1 - f * f) + tongue;
                    Vector4 c = F.Mix(new Vector4(0.62f, 0.27f, 0.24f, 1), low, F.Pow(F.Abs(f), 4)); c = F.Mul(c, 0.8f); c.W = BirdSurface.Skin;
                    m.AddVertex(h.ToPart(new Vector3(h.LowerWidth.At(u) * 0.985f * f, y, h.LowerTopZ.At(u))) - r.LowerPivot, Vector3.UnitY, new Vector2(u, f), c);
                }
            Strip(m, start, nu, 6);
            FixNormals(m, start, Vector3.UnitY, nu, 6, false);
        }

        // ------------------------------------------------------------------ plumage

        static void Plumage(BirdSpec s, BirdPalette pal, BirdDetail q, MeshData m)
        {
            var h = s.Head; float k = h.Scale;
            Vector3 org = new Vector3(0, h.NeckJoint.Y, h.NeckJoint.X);
            SurfaceFn P = (u, v) => h.ToPart(h.Surface(-u, v * F.TwoPi)); // u = -z: grows along the flow
            CardStyleFn style = (float u, float v, Vector3 pp, Vector3 n, float rnd, out CardStyle st) =>
            {
                st = new CardStyle();
                Vector3 p = pp / k + org;
                float re = F.Sqrt(p.Y * p.Y * 1.1f + p.Z * p.Z);
                if (h.FrontEyes) re = p.Z < h.EyeFrontZ - 1.2f ? 9f : F.Sqrt(p.Y * p.Y + (F.Abs(p.X) - h.EyeX) * (F.Abs(p.X) - h.EyeX));
                if (re < h.IrisR * 1.42f && (h.FrontEyes || p.Y < h.BrowY.At(p.Z) - 0.05f && F.Abs(p.X) > 0.3f)) return false;
                if (h.BareSkin != null && h.BareSkin(p)) return false;
                if (!h.RoundBack && n.Z < -0.7f && p.Z < -2f) return false; // the back of the skull lies inside the neck
                float yg = h.MouthY.At(p.Z);
                if (InLores(h, p.Z, p.Y))
                {
                    // bare skin with bristles and tiny feathers that thin out towards the cere
                    float le = LoreEdge(h, p.Z, p.Y), edge = F.Smooth(0.95f, 0.25f, le);
                    if (re < h.IrisR * 1.42f || (le > 0.32f && (q.FaceCards > 1.5f || rnd > h.LoreBristles + 0.6f * edge))) return false;
                    Vector4 b = F.Mix(F.Mul(PlumageColor(s, pal, p), 0.95f), h.LoreColorEye, 0.45f * (1 - edge));
                    float dense = F.Smooth(0.42f, 0.30f, le); // still closed plumage, only very short
                    st = new CardStyle { Len = F.Lerp(0.17f, 0.22f, edge) * k, Width = F.Lerp(F.Lerp(0.03f, 0.05f, edge), 0.085f, dense) * k, Lift = 0.10f, Taper = 0.4f, Twist = 0.45f, Flow = h.Flow(p) - Vector3.UnitY * 0.25f, Base = F.Mul(b, 0.75f), Tip = b };
                    return true;
                }
                if (h.LipBack > 0 && p.Z > h.GapeZ - 0.12f && F.Abs(p.Y - yg) < Math.Max(h.LipBack * 1.6f, h.BareLores ? 0f : 0.075f)) return false;
                st.Len = h.FeatherLen(p) * k;
                if (q.FaceCards > 1.5f) st.Len = Math.Max(st.Len, (h.FrontEyes ? 0.42f : 0.34f) * k); // few cards: no tiny ones, or the skull shows
                if (h.RoundBack) { float pole = F.Smooth(h.ZBack + 1.1f, h.ZBack + 0.2f, p.Z); st.Len *= 1f - 0.5f * pole; st.Polar = pole > 0; }
                st.Width = st.Len * h.FeatherAspect(p);
                st.Lift = h.FeatherLift(p);
                st.Taper = F.Lerp(0.30f, 0.62f, F.Smooth(-1.6f, 0f, p.Z)); // pointed hackles at the back of the head
                st.Twist = 0.42f; st.Roll = 0.55f;
                st.Flow = h.Flow(p);
                // under the throat "down" has no meaning along the surface: only backwards, or the feathers would cross over to the other side
                st.Flow.Y *= 1f - 0.85f * F.Smooth(-0.25f, -0.75f, n.Y);
                Vector4 c = PlumageColor(s, pal, p);
                if (rnd < 0.05f) return false; // a few gaps
                st.Base = F.Mul(c, 0.66f); st.Tip = F.Mul(c, 0.90f + 0.12f * rnd);
                return true;
            };
            FeatherCards.Scatter(m, P, -(h.ZBill - 0.03f), -(h.ZBack + (h.FrontEyes ? 0.5f : h.RoundBack ? 0.08f : 0.6f)), -h.ZBill, -(h.ZBack + (h.RoundBack ? 0.02f : 0.2f)), style, q.FaceCards * h.CardScale, 0.36f, 0.56f, q.HackleSegs, 11);
        }

        /// <summary>Fine hairs around the gape (flycatching songbirds, nightjars...).</summary>
        static void Bristles(BirdSpec s, BirdDetail q, MeshData m)
        {
            var h = s.Head; if (h.Bristles <= 0 || q.FaceCards > 2.2f) return;
            Vector4 c = new Vector4(0.05f, 0.045f, 0.04f, BirdSurface.Skin);
            for (int side = 1; side >= -1; side -= 2)
                for (int i = 0; i < h.Bristles; i++)
                {
                    float f = (i + 0.5f) / h.Bristles, z = F.Lerp(h.GapeZ + 0.05f, h.ZBill - 0.02f, f), y = h.MouthY.At(z) + 0.05f + 0.06f * F.Hash(i, 3);
                    Vector3 b = new Vector3(h.SideX(z, y), y, z), d = Vector3.Normalize(new Vector3(0.35f + 0.3f * F.Hash(i, 5), -0.35f + 0.5f * F.Hash(i, 7), 1f));
                    float len = h.BristleLen * (0.7f + 0.6f * F.Hash(i, 9)), w = 0.012f;
                    Vector3 up = Vector3.Normalize(Vector3.Cross(d, Vector3.UnitX)), mir = new Vector3(side, 1, 1);
                    int a = m.AddVertex(h.ToPart((b + up * w) * mir), Vector3.UnitX * side, Vector2.Zero, c), e = m.AddVertex(h.ToPart((b - up * w) * mir), Vector3.UnitX * side, Vector2.UnitX, c);
                    int t = m.AddVertex(h.ToPart((b + d * len - Vector3.UnitY * len * 0.15f) * mir), Vector3.UnitX * side, Vector2.UnitY, c);
                    m.AddTriangle(a, e, t);
                }
        }

        static void Tufts(BirdSpec s, BirdPalette pal, BirdDetail q, MeshData m)
        {
            var h = s.Head; if (h.Tufts == null) return;
            int seed = 0;
            foreach (var tf in h.Tufts)
            {
                seed++;
                int n = q.FaceCards > 2.2f ? Math.Max(2, tf.Count / 2) : tf.Count, segs = q.HackleSegs + 1;
                float wide = (float)tf.Count / n;
                for (int side = 1; side >= (tf.Mirror ? -1 : 1); side -= 2)
                    for (int i = 0; i < n; i++)
                    {
                        float f = n == 1 ? 0.5f : (float)i / (n - 1), r = F.Hash(seed, i, side + 3), r2 = F.Hash(seed, i, side + 9);
                        Vector3 b = h.Surface(F.Lerp(tf.From.X, tf.To.X, f), F.Lerp(tf.From.Y, tf.To.Y, f) * F.Deg);
                        Vector3 d = Vector3.Normalize(tf.Dir + new Vector3(r - 0.5f, (r2 - 0.5f) * 0.7f, 0) * tf.Spread * 2f);
                        float len = F.Lerp(tf.LenFrom, tf.LenTo, f) * (0.88f + 0.24f * r2), w = len * tf.Aspect * wide * 0.5f;
                        Vector4 pc = PlumageColor(s, pal, b), c0 = tf.BaseSlot != null ? pal[tf.BaseSlot] : pc, c1 = tf.TipSlot != null ? pal[tf.TipSlot] : pc;
                        // the vane faces sideways and forwards alternately, so a crest has depth from every side
                        Vector3 sd = Vector3.Normalize(Vector3.Cross(d, Vector3.UnitX)); if (tf.Mirror || (i & 1) == 1) sd = Vector3.Normalize(sd + Vector3.UnitX * (tf.Mirror ? 1.1f : 0.6f) * (r > 0.5f ? 1 : -1));
                        sd = Vector3.Normalize(sd - d * Vector3.Dot(sd, d));
                        Vector3 nrm = Vector3.Normalize(Vector3.Cross(d, sd) + new Vector3(b.X * 0.4f, 0.4f, 0.2f)), p = b - d * len * 0.06f, mir = new Vector3(side, 1, 1);
                        int prev = -1, barb = (int)(r * 97);
                        for (int k = 0; k <= segs; k++)
                        {
                            float t = (float)k / segs, wk = w * (t < 0.5f ? F.Lerp(0.55f, 1f, t * 2) : F.Lerp(1f, tf.Taper, t * 2 - 1));
                            Vector3 c = p + d * len * t + tf.Bend * len * t * t;
                            Vector4 col = Id(F.Mul(F.Mix(c0, c1, F.Smooth(0.2f, 0.9f, t)), F.Lerp(0.75f, 1f, t)), BirdSurface.Feather);
                            int a = m.AddVertex(h.ToPart((c - sd * wk) * mir), nrm * mir, new Vector2(t, barb + 0.002f), col), e = m.AddVertex(h.ToPart((c + sd * wk) * mir), nrm * mir, new Vector2(t, barb + 0.998f), col);
                            if (prev >= 0) { m.AddTriangle(prev, prev + 1, e); m.AddTriangle(prev, e, a); }
                            prev = a;
                        }
                    }
            }
        }
    }
}
