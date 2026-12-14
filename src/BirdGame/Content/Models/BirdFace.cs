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
            // owls: the facial disc is a shallow concave dish carved into a round head; a fuller lower head hides the neck join
            if (s.FacialDisc > 0)
            {
                float r = DiscR(s, p);
                float dish = s.FacialDisc * s.HeadLen * 0.15f * Sq(Math.Max(0f, 1f - r * r)) * F.Smooth(-0.1f, 0.45f, nz);
                p.Z -= dish;
                // raised rim of stiff disc feathers (hides the eyes a little from the side, like a real owl)
                p.Z += s.FacialDisc * s.HeadLen * 0.06f * F.Exp(-Sq((r - 0.95f) / 0.16f)) * F.Smooth(-0.2f, 0.35f, nz);
                float lowFull = F.Smooth(-0.1f, -0.8f, ny) * F.Smooth(0.6f, -0.4f, nz);
                p.X += (p.X - hc.X) * 0.12f * lowFull;
                p.Y -= s.HeadBot * 0.12f * lowFull;
            }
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

        /// <summary>Normalised radius of a head point within the owl facial disc (0 centre, 1 rim), measured in X/Y.</summary>
        static float DiscR(BirdSpec s, Vector3 p)
        {
            Vector3 hc = s.HeadCenter;
            float dx = (p.X - hc.X) / (s.HeadW * 0.95f), dy = (p.Y - hc.Y + s.HeadBot * 0.05f) / (Math.Max(s.HeadTop, s.HeadBot) * 0.92f);
            return F.Sqrt(dx * dx + dy * dy);
        }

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
            if (s.FacialDisc > 0) bare = 0.85f; // owls: thin dark lid rims, the eye sits deep in the disc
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
        /// Side profile + width profile of a beak (pass 2). z is 0..1 along the upper mandible (x L); all functions return
        /// metres in beak space (+Y up, +Z forward, before the droop rotation). Edge = cutting edge / gape line shared by
        /// both mandibles (so they close with no gap), T = upper mandible thickness above the edge (culmen = Edge + T),
        /// LBot = underside of the lower mandible (z &lt; LowerLen), W / WL = half widths.
        /// </summary>
        sealed class BeakProf
        {
            public float L, Back, Droop, LowerLen;
            public Func<float, float> Edge, T, LBot, W, WL;
            public float? BaseZ, BaseY;
            public Vector4? Tip; public float TipFrom = -1f;
            public bool Bristles;
            public float GapeLine;
        }

        /// <summary>
        /// Blends the front of the head into the beak base outline, so the face flows into the bill with no step or gap
        /// (the head's front cap becomes a ring that coincides with the beak's base section). Not for owls (disc face).
        /// </summary>
        static Vector3 SnoutBlend(BirdSpec s, BeakProf bp, Vector3 beakBase, bool cere, float t, float v, Vector3 p)
        {
            if (bp == null || s.FacialDisc > 0) return p;
            float t0 = Math.Max(0.68f, s.EyeT + 0.08f);
            float w = F.Smooth(t0, 1f, t);
            if (w <= 0f) return p;
            float e0 = bp.Edge(0), top0 = e0 + bp.T(0) * (cere ? 1.15f : 1f), bot0 = bp.LBot(0);
            float w0 = Math.Max(bp.W(0) * (cere ? 1.12f : 1f), bp.WL(0));
            float cy = (top0 + bot0) * 0.5f;
            float phi = v * F.TwoPi, sn = F.Sin(phi), cs = F.Cos(phi);
            // head feathers overlap the beak base slightly; the last ring tucks in onto the beak (no see-through edge)
            float lip = F.Smooth(0.97f, 1f, t), k = F.Lerp(1.07f, 0.97f, lip);
            float x = F.SPow(sn, 0.85f) * w0 * k;
            float y = cy + (cs >= 0 ? top0 - cy : cy - bot0) * F.SPow(cs, 0.85f) * k;
            Vector3 target = beakBase + Vector3.Transform(new Vector3(x, y, F.Lerp(0.025f, 0.01f, lip) * bp.L), Matrix4x4.CreateRotationX(bp.Droop));
            return Vector3.Lerp(p, target, w);
        }

        /// <summary>Front-most z of a head surface near (x, y) (float.MinValue when nothing is within tol).</summary>
        static float FrontZ(SurfaceFn surf, float x, float y, float tol)
        {
            float best = float.MinValue;
            for (int i = 0; i <= 60; i++)
                for (int j = 0; j <= 60; j++)
                {
                    Vector3 p = surf(0.5f + 0.5f * i / 60f, j / 60f);
                    if ((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y) < tol * tol && p.Z > best) best = p.Z;
                }
            return best;
        }

        static float TriBump(float x, float a, float b, float c) { return x < b ? F.Smooth(a, b, x) : 1f - F.Smooth(b, c, x); }

        static BeakProf MakeBeakProf(BirdSpec s, LoftShape head, BirdPalette pal)
        {
            float Hh = s.HeadTop + s.HeadBot;
            Vector3 hc = s.HeadCenter;
            var p = new BeakProf { L = s.BeakLen, Droop = s.BeakDroop, LowerLen = s.Beak == BeakStyle.Hooked ? Math.Min(s.LowerBeakLen, 0.8f) : s.LowerBeakLen };
            p.Back = Math.Min(p.L * 0.25f, s.HeadLen * 0.15f);
            string shape = s.Id == "hawk" ? "eagle" : s.Id == "crow" ? "raven" : s.Id;
            Func<float, float, float, Func<float, float>> lowerOf = (Hl, Ll, e) => z => p.Edge(z) - Hl * F.Sqrt(Math.Max(0f, 1f - F.Pow(Math.Min(1f, z / Ll), e)));
            switch (shape)
            {
                case "parrot":
                    {
                        // scarlet macaw: short, deep, near-semicircular upper mandible ending in a hook below the deep rounded lower
                        float Hu = 0.38f * Hh, Hl = 0.3f * Hh, tipY = -0.5f * Hh, wb = 0.27f * Hh;
                        p.L = 0.56f * Hh; p.Droop = 4f * F.Deg; p.LowerLen = 0.62f; p.Back = 0.1f * p.L;
                        // culmen: quarter ellipse from the base straight down into the hook; tomium: concave quarter circle
                        // that meets the culmen at the sharp tip below the lower mandible
                        p.Edge = z => z < 0.3f ? 0f : tipY * (1f - F.Sqrt(Math.Max(0f, 1f - Sq((z - 0.3f) / 0.7f))));
                        p.T = z => Math.Max(0f, tipY + (Hu - tipY) * F.Sqrt(Math.Max(0f, 1f - z * z)) - p.Edge(z));
                        p.LBot = z => p.Edge(z) - Hl * F.Sqrt(Math.Max(0f, 1f - Sq(Math.Min(1f, z / 0.62f))));
                        p.W = z => wb * F.Pow(Math.Max(0f, 1f - z), 0.5f);
                        p.WL = z => wb * 0.95f * F.Pow(Math.Max(0f, 1f - Sq(Math.Min(1f, z / 0.62f))), 0.35f);
                        p.BaseZ = head.Z1 - p.L * 0.12f; p.BaseY = hc.Y - 0.24f * Hh;
                        p.Tip = new Vector4(0.16f, 0.15f, 0.14f, 1); p.TipFrom = 0.78f;
                        return p;
                    }
                case "eagle":
                    {
                        // bald eagle / hawk: massive deep, broad base under a big cere, straight gape, strong hook
                        float Hu = 0.38f * Hh, Hl = 0.2f * Hh, tipY = -(Hl + 0.08f * Hh), wb = 0.2f * Hh;
                        p.L = 0.75f * Hh; p.Droop = 3f * F.Deg; p.LowerLen = 0.76f; p.Back = 0.12f * p.L;
                        Func<float, float> hook = z => z < 0.62f ? 0f : 1f - F.Sqrt(Math.Max(0f, 1f - Sq((z - 0.62f) / 0.38f)));
                        p.Edge = z => -0.04f * Hh * z + (tipY + 0.04f * Hh) * hook(z);
                        // convex culmen that rolls over into the hook
                        p.T = z => Math.Max(0f, Hu - (Hu - tipY) * (1f - F.Sqrt(Math.Max(0f, 1f - z * z * z))) - p.Edge(z));
                        p.LBot = lowerOf(Hl, 0.78f, 2.5f);
                        p.W = z => wb * F.Pow(Math.Max(0f, 1f - z), 0.45f);
                        p.WL = z => wb * 0.95f * F.Pow(Math.Max(0f, 1f - Sq(Math.Min(1f, z / 0.78f))), 0.5f);
                        p.BaseZ = head.Z1 - p.L * 0.14f; p.BaseY = hc.Y - 0.1f * Hh;
                        return p;
                    }
                case "falcon":
                    {
                        // short, deep, hooked, with the tomial tooth just before the hook
                        float Hu = 0.25f * Hh, Hl = 0.15f * Hh, tipY = -(Hl + 0.06f * Hh), wb = 0.14f * Hh;
                        p.L = 0.6f * Hh; p.Droop = 4f * F.Deg; p.LowerLen = 0.75f; p.Back = 0.12f * p.L;
                        p.Edge = z => -0.03f * Hh * z - 0.05f * Hh * TriBump(z, 0.6f, 0.71f, 0.79f) + (tipY + 0.03f * Hh) * F.Pow(F.Smooth(0.72f, 1f, z), 1.4f);
                        p.T = z => Math.Max(0f, Hu - (Hu - tipY) * (1f - F.Sqrt(Math.Max(0f, 1f - z * z * z))) - p.Edge(z));
                        p.LBot = lowerOf(Hl, 0.75f, 2.5f);
                        p.W = z => wb * F.Pow(Math.Max(0f, 1f - z), 0.45f);
                        p.WL = z => wb * 0.95f * F.Pow(Math.Max(0f, 1f - Sq(Math.Min(1f, z / 0.75f))), 0.5f);
                        p.BaseZ = head.Z1 - p.L * 0.14f; p.BaseY = hc.Y - 0.14f * Hh;
                        return p;
                    }
                case "raven":
                    {
                        // thick deep base, gently arched culmen, slight hook, nasal bristles
                        float Hu = 0.27f * Hh, Hl = 0.2f * Hh, wb = 0.13f * Hh;
                        p.Droop = Math.Min(p.Droop, 6f * F.Deg); p.LowerLen = 0.96f; p.Bristles = true;
                        p.Edge = z => -0.03f * Hh * z - 0.06f * Hh * F.Pow(F.Smooth(0.72f, 1f, z), 2f);
                        p.T = z => Hu * F.Pow(Math.Max(0f, 1f - z), 0.8f) * (1f + 0.15f * F.Sin(F.Pi * z));
                        p.LBot = lowerOf(Hl, 0.96f, 3f);
                        p.W = z => wb * F.Pow(Math.Max(0f, 1f - z), 0.6f);
                        p.WL = z => wb * 0.95f * F.Pow(Math.Max(0f, 1f - F.Pow(Math.Min(1f, z / 0.96f), 3f)), 0.5f) * F.Pow(Math.Max(0f, 1f - z), 0.3f);
                        p.BaseZ = head.Z1 - p.L * 0.08f; p.BaseY = hc.Y - 0.08f * Hh;
                        return p;
                    }
                case "ostrich":
                    {
                        // broad, flat, rounded duck-like bill as wide as the face; the gape runs back under the eye
                        float Hu = 0.12f * Hh, Hl = 0.1f * Hh, wb = 0.85f * s.HeadW;
                        p.Droop = 4f * F.Deg; p.LowerLen = 0.97f; p.Back = 0.3f * s.HeadLen; p.GapeLine = 0.35f;
                        p.Edge = z => -0.01f * Hh * z;
                        p.T = z => Hu * (1f - 0.35f * z) * F.Pow(Math.Max(0f, 1f - F.Pow(z, 6f)), 0.5f);
                        p.LBot = lowerOf(Hl, 0.97f, 6f);
                        p.W = z => wb * (1f - 0.2f * z) * F.Pow(Math.Max(0f, 1f - F.Pow(z, 5f)), 0.5f);
                        p.WL = z => wb * 0.95f * (1f - 0.2f * z) * F.Pow(Math.Max(0f, 1f - F.Pow(Math.Min(1f, z / 0.97f), 5f)), 0.5f);
                        p.BaseZ = head.Z1 - p.L * 0.05f; p.BaseY = hc.Y - 0.12f * Hh;
                        return p;
                    }
                case "toucan":
                    {
                        // huge bill: base as tall as the face, curving slightly down along its whole length, serrated edge
                        float Hu = 0.55f * Hh, Hl = 0.38f * Hh, wb = 0.21f * Hh, L = p.L;
                        p.Droop = 3f * F.Deg; p.LowerLen = 0.97f; p.Back = 0.06f * L;
                        p.Edge = z => -0.13f * L * z * z - Serr(s, Hh * 0.6f, z);
                        p.T = z => Hu * F.Pow(Math.Max(0f, 1f - z), 0.75f) * (1f + 0.08f * F.Sin(F.Pi * z));
                        p.LBot = z => p.Edge(z) - Hl * F.Pow(Math.Max(0f, 1f - Math.Min(1f, z / 0.97f)), 0.8f);
                        p.W = z => wb * F.Pow(Math.Max(0f, 1f - z), 0.6f);
                        p.WL = z => wb * 0.95f * F.Pow(Math.Max(0f, 1f - Math.Min(1f, z / 0.97f)), 0.6f);
                        p.BaseZ = head.Z1 - L * 0.04f; p.BaseY = hc.Y - 0.04f * Hh;
                        return p;
                    }
                case "penguin":
                    {
                        // king penguin: long, slender, slightly down-curved
                        float Hu = 0.13f * Hh, Hl = 0.11f * Hh, wb = 0.09f * Hh, L = p.L;
                        p.Droop = 6f * F.Deg; p.LowerLen = 0.97f;
                        p.Edge = z => -0.08f * L * z * z;
                        p.T = z => Hu * F.Pow(Math.Max(0f, 1f - z), 0.8f);
                        p.LBot = z => p.Edge(z) - Hl * F.Pow(Math.Max(0f, 1f - Math.Min(1f, z / 0.97f)), 0.85f);
                        p.W = z => wb * F.Pow(Math.Max(0f, 1f - z), 0.7f);
                        p.WL = z => wb * 0.95f * F.Pow(Math.Max(0f, 1f - Math.Min(1f, z / 0.97f)), 0.7f);
                        return p;
                    }
            }
            // generic (pigeon, hummingbird, owls, small NPCs): the 0.1 style profiles, mandibles sharing one edge
            Func<float, float> wf, htf, hbf, cyf;
            BeakProfile(s, out wf, out htf, out hbf, out cyf);
            float Lg = p.LowerLen, H = s.BeakH;
            p.Edge = z => cyf(z) - hbf(z) * 0.22f - Serr(s, H, z);
            p.T = z => htf(z) + hbf(z) * 0.22f;
            Func<float, float> taperL = z => F.Pow(Math.Max(0f, 1f - F.Pow(Math.Min(1f, z / Lg), 4f)), 0.5f);
            p.LBot = z => p.Edge(z) - Math.Max(hbf(z), H * 0.14f * (1f - z)) * taperL(z) * 1.05f;
            p.W = wf;
            p.WL = z => wf(z) * 0.95f * taperL(z);
            if (s.FacialDisc > 0)
            {
                // owls: the beak emerges from the middle of the facial disc
                p.BaseZ = head.Z1 - s.BeakLen * 0.1f; p.BaseY = hc.Y - s.HeadBot * 0.12f;
            }
            return p;
        }

        static float Serr(BirdSpec s, float H, float z)
        {
            if (s.BeakSerration <= 0) return 0f;
            float x = z * 16f; x -= F.Floor(x);
            return s.BeakSerration * H * 0.07f * (x < 0.5f ? x * 2 : (1 - x) * 2) * F.Smooth(0.12f, 0.25f, z) * F.Smooth(0.95f, 0.8f, z);
        }

        /// <summary>
        /// Two-part beak from a <see cref="BeakProf"/>. upper/lower are in beak-part space (pivot = beak base); the lower
        /// mandible is relative to its own pivot <paramref name="gape"/> (offset from the beak base, at the mouth corner).
        /// At rest both mandibles share the same cutting edge, so the bill is fully closed.
        /// </summary>
        static void BuildBeakHD(BirdSpec s, BirdPalette pal, BirdQuality q, BeakProf bp, out MeshData upper, out MeshData lower, out Vector3 gape)
        {
            float L = bp.L, back = bp.Back;
            Matrix4x4 rot = Matrix4x4.CreateRotationX(bp.Droop);
            bool cere = pal.Has("cere");
            float Ll = bp.LowerLen;
            Func<float, float> cereB = z => cere ? F.Smooth(0.24f, 0.04f, z) : 0f;
            SurfaceFn PU = (u, v) =>
            {
                float zz = -back + (L + back) * F.Clamp01(u), z = Math.Max(0f, zz / L);
                float cb = cereB(z), sc = zz < 0 ? F.Lerp(1f, 0.82f, -zz / Math.Max(1e-5f, back)) : 1f; // base tucks inside the head
                float w = bp.W(z) * (1 + 0.12f * cb) * sc, edge = bp.Edge(z), top = edge + bp.T(z) * (1 + 0.15f * cb) * sc;
                float x, y;
                if (v < TopV)
                {
                    float a = F.Lerp(-F.Pi * 0.5f, F.Pi * 0.5f, v / TopV);
                    x = F.Sin(a) * w;
                    y = edge + (top - edge) * F.Pow(Math.Max(0f, F.Cos(a)), 0.8f);
                }
                else
                {
                    float t = (v - TopV) / (1 - TopV);
                    x = w * F.Cos(F.Pi * t);
                    y = edge + (top - edge) * 0.3f * F.Sin(F.Pi * t);
                }
                return Vector3.Transform(new Vector3(x, y, zz), rot);
            };
            Vector4 cU = pal["beak"], cL = pal["beak_lower"], cTip = bp.Tip ?? pal["beak_tip"], cCere = pal["cere"];
            Vector4 mouth = pal.Has("mouth") ? pal["mouth"] : new Vector4(0.42f, 0.17f, 0.18f, 1);
            float tf = bp.TipFrom >= 0 ? bp.TipFrom : s.BeakTipFrom;
            float tip0 = tf, tip1 = Math.Min(1f, tf + (tf > 0.75f ? 0.08f : 0.35f));
            Func<Vector4, float, Vector4> bands = (c, z) =>
            {
                if (pal.Has("beak_base")) { c = F.Mix(pal["beak_base"], c, F.Smooth(0.06f, 0.4f, z)); if (z < 0.018f) c = new Vector4(0.05f, 0.05f, 0.05f, 1); }
                return F.Mix(c, cTip, F.Smooth(tip0, tip1, z));
            };
            int nu = Math.Max(4, q.BeakU), nv = Math.Max(8, q.BeakV);
            float zu0 = back / (L + back);
            Func<float, float> zOfU = u => Math.Max(0f, (-back + (L + back) * u) / L);
            upper = new MeshData();
            Func<float, float> rvU = RemapTopV(nv);
            MeshKit.Grid(upper, MeshKit.Samples(nu, zu0, zu0 + 0.03f, 0.92f, 0.96f, 0.985f), nv, (u, vv) => PU(u, rvU(vv)), (u, vv, pp) =>
            {
                float v = rvU(vv);

                float z = zOfU(u);
                if (v >= TopV + 0.03f && v <= 0.985f) return F.Mix(F.Mul(bands(cU, z), 0.45f), mouth, F.Smooth(0.1f, 0.3f, F.Sin(F.Pi * (v - TopV) / (1 - TopV))));
                Vector4 c = bands(cU, z);
                if (cere && z < 0.2f && v < TopV) c = cCere;
                if (pal.Has("beak_ridge") && F.Abs(v - TopV * 0.5f) < 0.03f && z > 0.05f && z < tip0) c = pal["beak_ridge"];
                float ed = Math.Min(F.Abs(v - TopV), Math.Min(v, 1 - v));
                if (ed < 0.03f) c = F.Mul(c, 0.6f); // dark cutting edge = visible gape line
                return Shade(c, 1f);
            }, new Vector2(0.05f, 0.05f), true, true);
            // nostrils (nares)
            if (s.Beak != BeakStyle.Needle || s.BeakW > 0.003f)
            {
                bool hookedNoCere = s.Beak == BeakStyle.Hooked && !cere;
                float zn = hookedNoCere ? 0.06f : cere ? 0.12f : Math.Min(0.18f, bp.W(0) * 1.2f / L + 0.04f);
                float un = (zn * L + back) / (L + back);
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    float a = sd * (hookedNoCere ? 0.45f : 0.8f);
                    float vn = (a + F.Pi * 0.5f) / F.Pi * TopV;
                    Vector3 pt = PU(un, vn);
                    Vector3 du = PU(un + 0.02f, vn) - PU(un - 0.02f, vn), dv = PU(un, vn + 0.02f) - PU(un, vn - 0.02f);
                    Vector3 n = Vector3.Normalize(Vector3.Cross(du, dv));
                    if (Vector3.Dot(n, new Vector3(sd, 0.6f, 0)) < 0) n = -n;
                    float mw = Math.Min(bp.W(zn), bp.T(zn));
                    Vector3 t1 = Vector3.Normalize(du) * Math.Min(L * 0.04f, mw * 0.28f), t2 = Vector3.Normalize(Vector3.Cross(n, du)) * mw * 0.11f;
                    Disc(upper, pt + n * mw * 0.02f, n, t1, t2, new Vector4(0.03f, 0.025f, 0.025f, 1), 8);
                    if (bp.Bristles)
                    {
                        // nasal bristles: a tuft of small dark feathers lying forward over the nostril
                        Vector4 bc = F.Mul(pal["head"], 0.55f);
                        for (int k = 0; k < 5; k++)
                        {
                            float ak = sd * (0.25f + 0.22f * k);
                            float vk = (ak + F.Pi * 0.5f) / F.Pi * TopV;
                            Vector3 b0 = PU(zu0 + 0.02f, vk), b1 = PU((0.26f * L + back) / (L + back), vk);
                            Vector3 bcn = Vector3.Lerp(b0, b1, 0.45f) + Vector3.Normalize(b0 - new Vector3(0, b0.Y - mw, b0.Z)) * 0f;
                            float len = (b1 - b0).Length() * 0.55f;
                            MeshKit.Ellipsoid(upper, bcn + new Vector3(0, mw * 0.08f, 0), new Vector3(mw * 0.1f, mw * 0.05f, len), bc, 6, 4);
                        }
                    }
                }
            }

            // lower mandible
            Vector3 gapeLocal = Vector3.Transform(new Vector3(0, bp.Edge(0), -back * 0.9f), rot);
            SurfaceFn PL = (u, v) =>
            {
                float zz = -back + (L * Ll + back) * F.Clamp01(u), z = Math.Max(0f, zz / L);
                float sc = zz < 0 ? F.Lerp(1f, 0.82f, -zz / Math.Max(1e-5f, back)) : 1f;
                float w = bp.WL(z) * sc, top = bp.Edge(z), bot = top - (top - bp.LBot(z)) * sc;
                // at the cutting edge the lower is as wide as the upper (closed bill shows no slit), narrowing below
                float wEdge = Math.Max(w, bp.W(z) * sc * (1f + 0.12f * (cere ? F.Smooth(0.24f, 0.04f, z) : 0f)) * 0.995f);
                float x, y;
                if (v < TopV)
                {
                    float a = F.Lerp(F.Pi * 0.5f, F.Pi * 1.5f, v / TopV);
                    float dep = F.Pow(Math.Max(0f, -F.Cos(a)), 0.8f);
                    x = F.Sin(a) * F.Lerp(wEdge, w, F.Smooth(0f, 0.35f, dep));
                    y = top - (top - bot) * dep;
                }
                else
                {
                    float t = (v - TopV) / (1 - TopV);
                    x = -wEdge * F.Cos(F.Pi * t);
                    y = top - (top - bot) * 0.3f * F.Sin(F.Pi * t);
                }
                return Vector3.Transform(new Vector3(x, y, zz), rot) - gapeLocal;
            };
            float zl0 = back / (L * Ll + back);
            lower = new MeshData();
            int nvL = Math.Max(8, nv - 4);
            Func<float, float> rvL = RemapTopV(nvL);
            MeshKit.Grid(lower, MeshKit.Samples(Math.Max(4, nu - 4), zl0, zl0 + 0.03f, 0.95f), nvL, (u, vv) => PL(u, rvL(vv)), (u, vv, pp) =>
            {
                float v = rvL(vv);

                float z = Math.Max(0f, (-back + (L * Ll + back) * u) / L);
                if (v >= TopV + 0.03f && v <= 0.985f) return F.Mix(F.Mul(bands(cL, z), 0.45f), F.Mul(mouth, 1.1f), F.Smooth(0.1f, 0.3f, F.Sin(F.Pi * (v - TopV) / (1 - TopV))));
                Vector4 c = bands(cL, z);
                if (pal.Has("beak_stripe"))
                {
                    float a = F.Lerp(F.Pi * 0.5f, F.Pi * 1.5f, Math.Min(v, TopV) / TopV);
                    if (F.Abs(F.Sin(a)) > 0.45f && z > 0.08f && z < 0.85f) c = pal["beak_stripe"];
                }
                float ed = Math.Min(F.Abs(v - TopV), Math.Min(v, 1 - v));
                if (ed < 0.03f) c = F.Mul(c, 0.6f);
                return Shade(c, 0.95f);
            }, new Vector2(0.05f, 0.05f), true, true);
            gape = gapeLocal;
        }

        /// <summary>Maps uniform grid columns so that one column lands exactly on TopV (the cutting edge), keeping the closed
        /// bill sealed: without it the edge fell between columns and both mandibles stopped short of it (visible slit).</summary>
        static Func<float, float> RemapTopV(int nv)
        {
            int jt = Math.Max(1, Math.Min(nv - 1, (int)Math.Round(TopV * nv)));
            return vv =>
            {
                float j = vv * nv;
                return j <= jt ? j / jt * TopV : TopV + (j - jt) / (nv - jt) * (1f - TopV);
            };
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

        /// <summary>
        /// Face geometry around the beak, in head-part space: a feathered collar that overlaps the beak base (no step
        /// between face and bill), owl rictal bristles, the ostrich gape line running back under the eye.
        /// </summary>
        static void AddFaceExtras(MeshData head, BirdSpec s, BirdPalette pal, LoftShape shape, Vector3 beakBase, BeakProf bp, BirdQuality q)
        {
            Matrix4x4 rot = Matrix4x4.CreateRotationX(bp.Droop);
            bool cere = pal.Has("cere");
            float L = bp.L;
            float e0 = bp.Edge(0), top0 = e0 + bp.T(0) * (cere ? 1.15f : 1f), bot0 = bp.LBot(0);
            float w0 = Math.Max(bp.W(0) * (cere ? 1.12f : 1f), bp.WL(0));
            float cy = (top0 + bot0) * 0.5f;
            if (s.FacialDisc > 0)
            {
                Vector4 fc = pal["face"];
                float W = s.BeakW, H = s.BeakH;
                for (int sd = -1; sd <= 1; sd += 2)
                    MeshKit.Ellipsoid(head, beakBase + new Vector3(sd * W * 0.35f, H * 0.3f, -L * 0.1f), new Vector3(W * 0.45f, H * 0.38f, L * 0.32f), F.Mul(fc, 0.97f), 12, 8);
            }
            if (bp.GapeLine > 0)
            {
                // ostrich: the gape line continues back along the side of the head to below the eye
                Vector3 g0 = beakBase + Vector3.Transform(new Vector3(0, e0, 0), rot);
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    float zc = g0.Z - s.HeadLen * bp.GapeLine * 0.5f;
                    float hw = shape.HalfWidth(g0.Y, zc);
                    float x = Math.Max(hw, w0 * 0.8f) * 1.0f;
                    MeshKit.Ellipsoid(head, new Vector3(sd * x, g0.Y, zc), new Vector3(Math.Max(s.HeadW * 0.06f, 0.001f), (s.HeadTop + s.HeadBot) * 0.03f, s.HeadLen * bp.GapeLine * 0.5f),
                        new Vector4(0.32f, 0.22f, 0.22f, 1), 12, 6);
                }
            }
        }
    }
}
