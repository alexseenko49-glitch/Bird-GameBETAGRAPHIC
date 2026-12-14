using System;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// 0.2 high-detail face (BirdQuality.FaceDetail = Ultra tier only; lower tiers use the 0.1 code paths unchanged):
    /// sculpted head (forehead slope, cheeks, chin/throat, raptor brow), eyeballs with a bulging cornea, graded iris,
    /// pupil, highlights and an eyelid/orbital ring, and a two-part modelled beak (upper + separately animated lower
    /// mandible, gape line, mouth corners, nostrils, cere, palate/mouth interior, serrated edge, colour bands).
    /// </summary>
    public static partial class BirdBuilder
    {
        // ------------------------------------------------------------------ head sculpt

        /// <summary>Deforms a point of the analytic head loft (head-part space, +Z forward, +Y up).</summary>
        static Vector3 SculptHead(BirdSpec s, Vector3 p)
        {
            Vector3 hc = s.HeadCenter;
            float nx = (p.X - hc.X) / s.HeadW, ny = (p.Y - hc.Y) / Math.Max(s.HeadTop, s.HeadBot), nz = (p.Z - hc.Z) / (s.HeadLen * 0.5f);
            float owl = F.Clamp01(s.FacialDisc * 2f);
            // fuller cheeks below/behind the eye
            float cheek = F.Exp(-Sq((ny + 0.3f) / 0.42f)) * F.Smooth(-0.75f, 0.0f, nz) * F.Smooth(1.0f, 0.5f, nz);
            p.X += (p.X - hc.X) * 0.09f * cheek;
            // forehead slopes down into the culmen (not for the round owl face)
            float fh = F.Smooth(0.1f, 0.85f, nz) * F.Smooth(0.0f, 0.65f, ny) * (1f - owl);
            p.Y -= s.HeadTop * 0.11f * fh;
            // domed crown a little behind the eyes
            float cr = F.Smooth(0.35f, 0.9f, ny) * F.Exp(-Sq((nz + 0.15f) / 0.45f));
            p.Y += s.HeadTop * 0.05f * cr;
            // chin / throat flowing into the neck
            float ch = F.Smooth(-0.3f, -0.9f, ny) * F.Smooth(0.75f, -0.15f, nz);
            p.Y -= s.HeadBot * 0.1f * ch;
            p.Z -= s.HeadLen * 0.04f * ch;
            // raptor brow: a ledge above the eye
            if (s.Brow > 0)
            {
                float br = s.Brow * F.Exp(-Sq((ny - 0.38f) / 0.22f)) * F.Exp(-Sq((nz - (s.EyeT - 0.5f) * 2f - 0.1f) / 0.35f)) * F.Smooth(0.3f, 0.75f, F.Abs(nx));
                p.X += Math.Sign(nx) * s.HeadW * 0.07f * br;
                p.Y += s.HeadTop * 0.035f * br;
            }
            return p;
        }

        static float Sq(float x) { return x * x; }

        static Vector4 HeadColorAt(BirdSpec s, BirdPalette pal, Vector3 p)
        {
            Vector3 hc = s.HeadCenter;
            Vector3 n = new Vector3((p.X - hc.X) / s.HeadW, (p.Y - hc.Y) / Math.Max(s.HeadTop, s.HeadBot), (p.Z - hc.Z) / (s.HeadLen * 0.5f));
            return s.HeadColor(pal, n, F.Clamp(n.Y, -1f, 1f));
        }

        // ------------------------------------------------------------------ eyes

        static void BuildEyeHD(MeshData m, BirdSpec s, BirdPalette pal, Vector3 c, Vector3 axis, float r, BirdQuality q)
        {
            Vector3 up0 = Vector3.Normalize(Vector3.UnitY - axis * Vector3.Dot(Vector3.UnitY, axis));
            Vector3 side = Vector3.Cross(axis, up0);
            float pupilA = 0.17f + 0.2f * s.EyePupil, irisA = 0.52f;
            bool hasIris = s.Iris.W > 0;
            Vector4 iris = hasIris ? s.Iris : new Vector4(0.16f, 0.1f, 0.06f, 1);
            Vector4 dark = new Vector4(0.015f, 0.015f, 0.02f, 1);
            Vector4 ball = new Vector4(0.07f, 0.06f, 0.055f, 1);
            int nv = Math.Max(12, q.EyeV);
            float[] us = MeshKit.Samples(10, pupilA / F.Pi - 0.006f, pupilA / F.Pi + 0.006f, irisA / F.Pi - 0.008f, irisA / F.Pi + 0.006f, 0.03f, 0.08f);
            // eyeball with a bulging cornea over the iris
            Func<float, float> bulge = th => 1f + 0.11f * F.Smooth(irisA + 0.12f, 0f, th) - 0.03f * F.Smooth(irisA, irisA + 0.15f, th) * F.Smooth(irisA + 0.6f, irisA + 0.15f, th);
            MeshKit.Grid(m, us, nv, (u, v) =>
            {
                float th = u * F.Pi, ph = v * F.TwoPi;
                Vector3 d = axis * F.Cos(th) + (up0 * F.Cos(ph) + side * F.Sin(ph)) * F.Sin(th);
                return c + d * r * bulge(th);
            }, (u, v, p) =>
            {
                float th = u * F.Pi;
                if (th < pupilA) return dark;
                if (th < irisA)
                {
                    float t = (th - pupilA) / (irisA - pupilA);
                    // graded iris: dark pupil collar, brighter middle, dark limbal ring; faint radial streaks
                    float k = F.Lerp(0.7f, 1.18f, F.Smooth(0f, 0.25f, t)) * F.Lerp(1f, 0.5f, F.Smooth(0.72f, 1f, t));
                    k *= 0.9f + 0.2f * F.Hash((int)(v * nv), 17);
                    return new Vector4(iris.X * k, iris.Y * k, iris.Z * k, 1);
                }
                return ball;
            }, new Vector2(0.01f, 0.01f));
            // specular highlights (cornea): a main one upper-front and a small secondary one
            AddHighlight(m, c, axis, up0, r, bulge(0.25f), 0.17f, 0.55f, 0.3f);
            AddHighlight(m, c, axis, up0, r, bulge(0.3f), 0.07f, -0.35f, -0.25f);
            // eyelid / orbital ring: a soft torus around the eye, thicker on top (upper lid)
            Vector4 lid = s.EyeLidColor.W > 0 ? s.EyeLidColor : s.EyeRingColor.W > 0 ? s.EyeRingColor : F.Mul(HeadColorAt(s, pal, c + axis * r), 0.82f);
            float thL = irisA + 0.36f;
            float ringR = r * F.Sin(thL) * 1.03f, ringOff = r * F.Cos(thL) * 1.0f;
            float bare = s.EyeLidColor.W > 0 || s.EyeRingColor.W > 0 ? 1.35f : 1f;
            MeshKit.Grid(m, MeshKit.Uniform(20), 6, (u, v) =>
            {
                float ph = u * F.TwoPi, a = v * F.TwoPi;
                Vector3 e = up0 * F.Cos(ph) + side * F.Sin(ph);
                float top = F.Max(0f, F.Cos(ph));
                float tr = r * (0.1f + 0.08f * top) * bare;
                Vector3 rc = c + axis * (ringOff - r * 0.04f * top) + e * (ringR - r * 0.05f * top);
                return rc + (e * F.Cos(a) + axis * F.Sin(a)) * tr;
            }, (u, v, p) => lid, new Vector2(1f, 0.25f), true, true);
            // raptor brow shelf: overhangs the upper lid
            if (s.Brow > 0)
            {
                Vector4 bc = HeadColorAt(s, pal, c + up0 * r * 1.3f);
                Vector3 bcen = c + up0 * r * (0.9f + 0.1f * s.Brow) + axis * r * 0.28f + Vector3.UnitZ * r * 0.15f;
                MeshKit.Ellipsoid(m, bcen, new Vector3(r * 0.5f, r * 0.3f * (0.7f + 0.3f * s.Brow), r * 1.3f), bc, 10, 6);
            }
        }

        static void AddHighlight(MeshData m, Vector3 c, Vector3 axis, Vector3 up0, float r, float rad, float size, float upK, float fwdK)
        {
            Vector3 hd = Vector3.Normalize(axis * 0.85f + up0 * upK + Vector3.UnitZ * fwdK);
            Vector3 hc = c + hd * r * rad * 1.01f;
            Vector3 a1 = Vector3.Normalize(Vector3.Cross(hd, Vector3.UnitY + new Vector3(0.01f, 0, 0))) * r * size;
            Vector3 a2 = Vector3.Normalize(Vector3.Cross(hd, a1)) * r * size * 0.8f;
            int ci = m.AddVertex(hc, hd, Vector2.Zero, new Vector4(1.8f, 1.8f, 1.8f, 1));
            int seg = 8, s0 = m.VertexCount;
            for (int i = 0; i < seg; i++)
            {
                float a = i * F.TwoPi / seg;
                m.AddVertex(hc + a1 * F.Cos(a) + a2 * F.Sin(a) - hd * r * 0.02f, hd, Vector2.Zero, new Vector4(1.2f, 1.2f, 1.25f, 1));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = s0 + i, b = s0 + (i + 1) % seg;
                Vector3 fn = Vector3.Cross(m.Positions[a] - hc, m.Positions[b] - hc);
                if (Vector3.Dot(fn, hd) > 0) m.AddTriangle(ci, a, b); else m.AddTriangle(ci, b, a);
            }
        }

        // ------------------------------------------------------------------ beak

        static void BeakProfile(BirdSpec s, out Func<float, float> wf, out Func<float, float> htf, out Func<float, float> hbf, out Func<float, float> cyf)
        {
            float L = s.BeakLen, W = s.BeakW, H = s.BeakH, hook = s.BeakHook;
            switch (s.Beak)
            {
                case BeakStyle.Hooked:
                    wf = u => W * 0.5f * F.Pow(1 - u, 0.75f);
                    htf = u => H * 0.55f * F.Pow(1 - u, 0.6f);
                    hbf = u => H * 0.45f * F.Pow(1 - u, 0.9f) * (1 - F.Smooth(0.45f, 0.85f, u) * 0.85f);
                    cyf = u => -hook * L * F.Pow(u, 2.2f) + H * 0.05f * u;
                    break;
                case BeakStyle.Needle:
                    wf = u => W * 0.5f * F.Lerp(1f, 0.35f, u) * F.Pow(1 - F.Pow(u, 6), 0.5f);
                    htf = u => H * 0.5f * F.Lerp(1f, 0.35f, u) * F.Pow(1 - F.Pow(u, 6), 0.5f);
                    hbf = htf;
                    cyf = u => -hook * L * u * u;
                    break;
                case BeakStyle.Flat:
                    wf = u => W * 0.5f * F.Lerp(1f, 0.8f, u) * F.Pow(1 - F.Pow(u, 4), 0.5f);
                    htf = u => H * 0.55f * F.Lerp(1f, 0.45f, F.Pow(u, 0.7f)) * F.Pow(1 - F.Pow(u, 6), 0.4f);
                    hbf = u => H * 0.4f * F.Lerp(1f, 0.5f, u) * F.Pow(1 - F.Pow(u, 6), 0.4f);
                    cyf = u => -hook * L * F.Pow(u, 3f);
                    break;
                case BeakStyle.Chisel:
                    wf = u => W * 0.5f * F.Pow(1 - u, 0.5f);
                    htf = u => H * 0.5f * F.Pow(1 - u, 0.7f);
                    hbf = u => H * 0.45f * F.Pow(1 - u, 0.7f);
                    cyf = u => 0f;
                    break;
                case BeakStyle.Conical:
                    wf = u => W * 0.5f * F.Pow(1 - u, 1.1f);
                    htf = u => H * 0.55f * F.Pow(1 - u, 1.0f);
                    hbf = u => H * 0.45f * F.Pow(1 - u, 1.2f);
                    cyf = u => -hook * L * u * u;
                    break;
                default:
                    wf = u => W * 0.5f * F.Pow(1 - u, 0.85f);
                    htf = u => H * 0.52f * F.Pow(1 - u, 0.8f);
                    hbf = u => H * 0.45f * F.Pow(1 - u, 1.0f);
                    cyf = u => -hook * L * F.Pow(u, 2.5f);
                    break;
            }
        }

        const float TopV = 0.62f; // section split: v < TopV = outer arc, v >= TopV = palate / mouth floor

        /// <summary>
        /// Two-part beak. upper/lower are in beak-part space (pivot = beak base); the lower mandible is returned relative
        /// to its own pivot <paramref name="gape"/> (offset from the beak base, at the mouth corner) so the animator can
        /// rotate it open.
        /// </summary>
        static void BuildBeakHD(BirdSpec s, BirdPalette pal, BirdQuality q, out MeshData upper, out MeshData lower, out Vector3 gape)
        {
            Func<float, float> wf, htf, hbf, cyf;
            BeakProfile(s, out wf, out htf, out hbf, out cyf);
            float L = s.BeakLen, W = s.BeakW, H = s.BeakH;
            Matrix4x4 rot = Matrix4x4.CreateRotationX(s.BeakDroop);
            float back = Math.Min(L * 0.25f, s.HeadLen * 0.15f);
            bool cere = pal.Has("cere");
            bool hooked = s.Beak == BeakStyle.Hooked;
            float lowerLen = hooked ? Math.Min(s.LowerBeakLen, 0.8f) : s.LowerBeakLen;
            float gap = H * 0.012f;
            Func<float, float> lip = u => hbf(u) * 0.22f;
            Func<float, float> serr = u =>
            {
                if (s.BeakSerration <= 0) return 0f;
                float x = u * 16f; x -= F.Floor(x);
                return s.BeakSerration * H * 0.07f * (x < 0.5f ? x * 2 : (1 - x) * 2) * F.Smooth(0.12f, 0.25f, u) * F.Smooth(0.95f, 0.8f, u);
            };
            SurfaceFn PU = (u, v) =>
            {
                float uu = F.Clamp01(u);
                float w = wf(uu), ht = htf(uu), cy = cyf(uu);
                if (cere) { float b = F.Smooth(0.24f, 0.04f, uu); w *= 1 + 0.14f * b; ht *= 1 + 0.2f * b; }
                float edge = cy - lip(uu) - serr(uu);
                float x, y;
                if (v < TopV)
                {
                    float a = F.Lerp(-F.Pi * 0.5f, F.Pi * 0.5f, v / TopV);
                    float ca = F.Cos(a);
                    x = F.Sin(a) * w;
                    y = edge + (cy + ht - edge) * F.Pow(Math.Max(0f, ca), 0.85f);
                }
                else
                {
                    float t = (v - TopV) / (1 - TopV);
                    x = w * 0.96f * F.Cos(F.Pi * t);
                    y = edge + ht * 0.35f * F.Sin(F.Pi * t);
                }
                float z = -back + (L + back) * uu;
                return Vector3.Transform(new Vector3(x, y, z), rot);
            };
            Vector4 cU = pal["beak"], cL = pal["beak_lower"], cTip = pal["beak_tip"], cCere = pal["cere"];
            Vector4 mouth = pal.Has("mouth") ? pal["mouth"] : new Vector4(0.42f, 0.17f, 0.18f, 1);
            float tip0 = s.BeakTipFrom, tip1 = Math.Min(1f, s.BeakTipFrom + (s.BeakTipFrom > 0.75f ? 0.06f : 0.35f));
            Func<Vector4, float, Vector4> bands = (c, u) =>
            {
                if (pal.Has("beak_base")) { c = F.Mix(pal["beak_base"], c, F.Smooth(0.06f, 0.4f, u)); if (u < 0.035f) c = new Vector4(0.05f, 0.05f, 0.05f, 1); }
                return F.Mix(c, cTip, F.Smooth(tip0, tip1, u));
            };
            upper = new MeshData();
            int nu = Math.Max(4, q.BeakU), nv = Math.Max(8, q.BeakV);
            float[] usU = MeshKit.Samples(nu, 0.03f, 0.06f, 0.15f, 0.2f, 0.25f);
            MeshKit.Grid(upper, usU, nv, PU, (u, v, p) =>
            {
                if (v >= TopV + 0.03f && v <= 0.985f) return mouth;
                Vector4 c = bands(cU, u);
                if (cere && u < 0.2f && v < TopV) c = cCere;
                if (pal.Has("beak_ridge") && F.Abs(v - TopV * 0.5f) < 0.03f && u > 0.05f && u < tip0) c = pal["beak_ridge"];
                float ed = Math.Min(F.Abs(v - TopV), Math.Min(v, 1 - v));
                if (ed < 0.035f) c = F.Mul(c, 0.62f); // tomium: dark cutting edge = visible gape line
                return Shade(c, 1f);
            }, new Vector2(0.05f, 0.05f), true, true);
            // nostrils (nares) at the base of the upper mandible, in the cere when there is one
            if (s.Beak != BeakStyle.Needle || W > 0.003f)
            {
                float un = hooked && !cere ? 0.05f : Math.Min(cere ? 0.12f : 0.18f, W * 0.6f / L + 0.04f); // parrots: nares high at the base
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    float a = sd * (hooked && !cere ? 0.45f : 0.8f);
                    float vn = (a + F.Pi * 0.5f) / F.Pi * TopV;
                    Vector3 p = PU(un, vn);
                    Vector3 du = PU(un + 0.02f, vn) - PU(un - 0.02f, vn), dv = PU(un, vn + 0.02f) - PU(un, vn - 0.02f);
                    Vector3 n = Vector3.Normalize(Vector3.Cross(du, dv));
                    Vector3 outDir = new Vector3(Math.Sign(p.X) == 0 ? sd : Math.Sign(p.X), 0.5f, 0);
                    if (Vector3.Dot(n, outDir) < 0) n = -n;
                    float mw = Math.Min(W, H);
                    Vector3 t1 = Vector3.Normalize(du) * Math.Min(L * 0.04f, mw * 0.13f), t2 = Vector3.Normalize(Vector3.Cross(n, du)) * mw * 0.055f;
                    Disc(upper, p + n * W * 0.015f, n, t1, t2, new Vector4(0.03f, 0.025f, 0.025f, 1), 8);
                }
            }
            // mouth corners (rictus): fleshy gape flanges at the base
            {
                Vector4 gc = pal.Has("gape") ? pal["gape"] : cere ? cCere : F.Mul(F.Mix(cL, new Vector4(0.85f, 0.75f, 0.5f, 1), 0.4f), 0.85f);
                float gy = cyf(0) - lip(0) - gap * 0.5f;
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    Vector3 gp = Vector3.Transform(new Vector3(sd * wf(0) * 0.92f, gy, -back * 0.55f + L * 0.04f), rot);
                    float mw = Math.Min(W, H);
                    MeshKit.Ellipsoid(upper, gp, new Vector3(mw * 0.075f, mw * 0.075f, Math.Min(L * 0.06f, mw * 0.22f)), gc, 10, 6);
                }
            }

            // lower mandible
            float gz = -back * 0.9f;
            Vector3 gapeLocal = Vector3.Transform(new Vector3(0, cyf(0) - lip(0) - gap, gz), rot);
            SurfaceFn PL = (u, v) =>
            {
                float uu = F.Clamp01(u);
                float u2 = uu * lowerLen;
                float tl = F.Pow(1 - F.Pow(uu, 4), 0.5f);
                float w = wf(u2) * 0.93f * tl;
                float top = cyf(u2) - lip(u2) - serr(u2) - gap;
                float depth = Math.Max(hbf(u2), H * 0.14f * (1 - u2)) * tl * 1.05f;
                float x, y;
                if (v < TopV)
                {
                    float a = F.Lerp(F.Pi * 0.5f, F.Pi * 1.5f, v / TopV);
                    x = F.Sin(a) * w;
                    y = top - depth * F.Pow(Math.Max(0f, -F.Cos(a)), 0.85f);
                }
                else
                {
                    float t = (v - TopV) / (1 - TopV);
                    x = -w * 0.95f * F.Cos(F.Pi * t);
                    y = top - depth * 0.3f * F.Sin(F.Pi * t);
                }
                float z = -back + (L + back) * u2;
                return Vector3.Transform(new Vector3(x, y, z), rot) - gapeLocal;
            };
            lower = new MeshData();
            MeshKit.Grid(lower, MeshKit.Samples(Math.Max(4, nu - 4), 0.04f, 0.1f), Math.Max(8, nv - 4), PL, (u, v, p) =>
            {
                if (v >= TopV + 0.03f && v <= 0.985f) return F.Mul(mouth, 1.1f);
                float u2 = u * lowerLen;
                Vector4 c = bands(cL, u2);
                if (pal.Has("beak_stripe"))
                {
                    float a = F.Lerp(F.Pi * 0.5f, F.Pi * 1.5f, Math.Min(v, TopV) / TopV);
                    if (F.Abs(F.Sin(a)) > 0.45f && u > 0.08f && u < 0.85f) c = pal["beak_stripe"];
                }
                float ed = Math.Min(F.Abs(v - TopV), Math.Min(v, 1 - v));
                if (ed < 0.035f) c = F.Mul(c, 0.62f);
                return Shade(c, 0.95f);
            }, new Vector2(0.05f, 0.05f), true, true);
            gape = gapeLocal;
        }

        static void Disc(MeshData m, Vector3 c, Vector3 n, Vector3 a1, Vector3 a2, Vector4 col, int seg)
        {
            int ci = m.AddVertex(c, n, Vector2.Zero, col);
            int s0 = m.VertexCount;
            for (int i = 0; i < seg; i++)
            {
                float a = i * F.TwoPi / seg;
                m.AddVertex(c + a1 * F.Cos(a) + a2 * F.Sin(a), n, Vector2.Zero, col);
            }
            for (int i = 0; i < seg; i++)
            {
                int a = s0 + i, b = s0 + (i + 1) % seg;
                Vector3 fn = Vector3.Cross(m.Positions[a] - c, m.Positions[b] - c);
                if (Vector3.Dot(fn, n) > 0) m.AddTriangle(ci, a, b); else m.AddTriangle(ci, b, a);
            }
        }

        /// <summary>Extra head geometry around the beak (owl rictal bristles hiding the beak base).</summary>
        static void AddFaceExtras(MeshData head, BirdSpec s, BirdPalette pal, LoftShape shape, Vector3 beakBase, Vector3 eyeL)
        {
            if (s.FacialDisc > 0)
            {
                Vector4 fc = pal["face"];
                float L = s.BeakLen, W = s.BeakW, H = s.BeakH;
                for (int sd = -1; sd <= 1; sd += 2)
                    MeshKit.Ellipsoid(head, beakBase + new Vector3(sd * W * 0.35f, H * 0.3f, -L * 0.1f), new Vector3(W * 0.45f, H * 0.38f, L * 0.32f), F.Mul(fc, 0.97f), 12, 8);
                MeshKit.Ellipsoid(head, beakBase + new Vector3(0, H * 0.5f, -L * 0.12f), new Vector3(W * 0.5f, H * 0.32f, L * 0.32f), fc, 12, 8);
            }
        }
    }
}
