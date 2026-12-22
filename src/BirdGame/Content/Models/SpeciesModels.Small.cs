using System;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>Building blocks for the corvid, songbird, pigeon, parrot, toucan... species files. Shapes and colours live in those files; this is only plumbing.</summary>
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Body section curves: half width, height above and below the axis (metres), girth = where the body is deepest (t), rear = how full the
        /// belly stays towards the vent (0.45 slim .. 0.75 plump), axisRear = how high the tail root sits over the axis.
        /// </summary>
        static void BodyLoft(BirdBodyProfile b, float w, float top, float bot, float girth, float rear, float axisRear)
        {
            Func<float, float, float, ProfileCurve> c = (r, k, full) => new ProfileCurve(0, r * 0.07f, 0.06f, r * 0.25f * k, 0.2f, r * F.Lerp(0.45f, 0.72f, rear) * k, 0.4f, r * F.Lerp(0.78f, 0.95f, rear) * F.Lerp(k, 1f, 0.6f), girth, r,
                F.Lerp(girth, 1f, 0.45f), r * full, F.Lerp(girth, 1f, 0.75f), r * 0.70f * full, 0.97f, r * 0.36f, 1f, r * 0.03f);
            b.HalfWidth = c(w, 1f, 0.95f); b.Top = c(top, 0.75f, 0.95f); b.Bottom = c(bot, 1.05f, 0.90f); b.Axis = new ProfileCurve(0, axisRear, 0.4f, axisRear * 0.15f, 1f, w * 0.06f);
        }

        /// <summary>
        /// Neck radius: r0 at the body, mid where it leaves the skull, r1 at the joint. The tube must stay narrower than the skull as long as it
        /// runs inside it, or its rim shows as a collar; NeckSkirt covers the step.
        /// </summary>
        static void NeckLoft(BirdBodyProfile b, float r0, float mid, float r1) { b.NeckRadius = new ProfileCurve(0, r0, 0.25f, F.Lerp(r0, mid, 0.34f), 0.52f, mid, 0.76f, F.Lerp(mid, r1, 0.6f), 1f, r1); }

        /// <summary>Feather cover of a head. Lengths in head units: around the eye, forehead (at the bill), crown, nape, cheek, throat.</summary>
        static void HeadFeathers(BirdHeadProfile h, float eye, float forehead, float crown, float nape, float cheek, float throat, float aspect, float lift, float loose = 0f)
        {
            float zb = h.ZBill, back = h.ZBack;
            h.FeatherLen = p =>
            {
                float top = p.Z > 0 ? F.Lerp(crown, forehead, F.Smooth(0.1f, zb, p.Z)) : F.Lerp(crown, nape, F.Smooth(-0.3f, back * 0.75f, p.Z));
                float side = F.Lerp(cheek, nape, F.Smooth(-1.2f, back * 0.75f, p.Z)), low = F.Lerp(throat, throat * 0.55f, F.Smooth(0.2f, zb, p.Z));
                float len = F.Lerp(side, top, F.Smooth(0.05f, 0.6f, p.Y)); len = F.Lerp(len, low, F.Smooth(-0.75f, -1.25f, p.Y));
                len = F.Lerp(len, Math.Min(len, forehead), F.Smooth(0.35f, 0.9f, p.Z) * F.Smooth(-1.1f, -0.7f, p.Y)); // short on the lores
                return F.Lerp(len, eye, F.Exp(-(p.Y * p.Y + p.Z * p.Z) / 0.22f));
            };
            h.FeatherAspect = p => aspect * F.Lerp(1f, 1.35f, F.Smooth(-0.2f, 0.6f, p.Z));
            h.FeatherLift = p => lift * (1f + loose * F.Smooth(-0.8f, -1.4f, p.Y) + 0.5f * F.Smooth(0.6f, 1.1f, p.Y)) * F.Lerp(1.5f, 1f, F.Smooth(0.35f, 0.8f, F.Sqrt(p.Y * p.Y + p.Z * p.Z)));
            h.Flow = p =>
            {
                // backwards, parting around the eye and turning down behind the bill and on the throat
                float r = F.Sqrt(p.Y * p.Y + p.Z * p.Z), front = F.Smooth(0.05f, 0.7f, p.Z) * F.Smooth(1.3f, 0.5f, r);
                float down = F.Lerp(0.02f, 0.30f, F.Smooth(0.5f, -0.6f, p.Y)) + 0.9f * F.Smooth(-0.8f, -1.4f, p.Y) - front * 0.7f * F.Smooth(-0.25f, 0.35f, p.Y) + front * 0.5f * F.Smooth(0.2f, -0.3f, p.Y);
                return new Vector3(0, -down, -1f);
            };
        }

        /// <summary>A round songbird or corvid eye: a thin lid ring, set flush in the feathers. bulge = cornea apex above the skin in iris radii (0.5 = lids level with the skin).</summary>
        static void RoundEye(BirdHeadProfile h, float irisR, float bulge, uint lid, uint edge, uint around, float forward = 18f)
        {
            h.IrisR = irisR; h.EyeballR = irisR * 1.42f; h.EyeForward = forward; h.EyeDown = 1f;
            h.LidOpen = 1.0f; h.UpperLid = 0.93f; h.LidSlant = 0.10f; h.LowerLid = 0.97f;
            h.LidColor = C(lid); h.LidEdgeColor = C(edge); h.LoreColorEye = C(around); h.LoreColor = C(around);
            SeatEye(h, bulge);
        }

        /// <summary>
        /// One feather lying on the head: root, direction and length in head units, bent towards 'bend'; used for nasal bristles and beards.
        /// </summary>
        static void HeadCard(MeshData m, BirdHeadProfile h, Vector3 root, Vector3 dir, Vector3 nrm, float len, float width, Vector3 bend, float taper, Vector4 c0, Vector4 c1, int segs, int barb, float side)
        {
            Vector3 mir = new Vector3(side, 1, 1), d = Vector3.Normalize(dir), sd = Vector3.Normalize(Vector3.Cross(nrm, d)); int prev = -1;
            nrm = Vector3.Normalize(nrm + sd * (F.Hash(barb, 41) - 0.5f) * 0.7f + d * (F.Hash(barb, 43) - 0.5f) * 0.4f); // no two feathers catch the light alike
            for (int k = 0; k <= segs; k++)
            {
                float t = (float)k / segs, w = width * 0.5f * (t < 0.4f ? F.Lerp(0.7f, 1f, t / 0.4f) : F.Lerp(1f, taper, (t - 0.4f) / 0.6f));
                Vector3 p = root + d * (len * t) + bend * (len * t * t); Vector4 c = F.Mix(c0, c1, t); c.W = BirdSurface.Feather;
                int a = m.AddVertex(h.ToPart((p - sd * w) * mir), nrm * mir, new Vector2(t, barb + 0.002f), c), b = m.AddVertex(h.ToPart((p + sd * w) * mir), nrm * mir, new Vector2(t, barb + 0.998f), c);
                if (prev >= 0) { m.AddTriangle(prev, prev + 1, b); m.AddTriangle(prev, b, a); }
                prev = a;
            }
        }

        /// <summary>The brush of stiff feathers that covers a corvid's nostrils: rooted at the forehead edge, lying forwards along the upper mandible.</summary>
        static void NasalBristles(BirdModelData model, BirdSpec s, BirdPalette pal, BirdDetail q, float reach, float low, int count, float width)
        {
            if (q == null || !q.Cards) return;
            var h = s.Head; int hi = model.IndexOf("head"); if (hi < 0) return;
            var m = model.Parts[hi].Mesh; Vector4 c = F.Mul(pal["head"], 0.95f);
            int n = Math.Max(7, (int)(count / (q.FaceCards * q.FaceCards))); float wide = width * F.Sqrt((float)count / n);
            for (int side = 1; side >= -1; side -= 2)
                for (int i = 0; i < n; i++)
                {
                    float r0 = F.Hash(i, 3, side + 5), r1 = F.Hash(i, 7, side + 5), r2 = F.Hash(i, 11, side + 5), v = (i + 0.5f) / n;
                    float hgt = F.Lerp(low, 1f, v), u = 0.02f + 0.55f * reach * r0 * F.Lerp(0.6f, 1f, v), psi = (float)Math.Asin(F.Pow(hgt, h.BillSquare * 0.5f));
                    Vector3 p = h.Bill(u, psi), e = h.Bill(Math.Min(0.9f, u + 0.10f), psi), up = h.Bill(u, Math.Min(F.Pi * 0.5f, psi + 0.06f)) - h.Bill(u, psi - 0.06f);
                    Vector3 d = Vector3.Normalize(e - p), nn = Vector3.Normalize(Vector3.Cross(up, d)); if (nn.X * 1f + nn.Y < 0) nn = -nn;
                    d = Vector3.Normalize(d + nn * (0.05f + 0.10f * r1) + new Vector3(0, -0.10f * (1 - v) + 0.10f * (r2 - 0.5f), 0));
                    float len = (reach * (h.CulmenZ.At(1) - h.CulmenZ.At(0)) * 0.62f) * (0.75f + 0.5f * r1), k = 0.8f + 0.4f * r2;
                    HeadCard(m, h, p + nn * (0.015f + 0.05f * r2) - d * 0.12f, d, nn, len, wide, -nn * 0.06f, 0.25f, F.Mul(c, 0.55f * k), F.Mul(c, 1.15f * k), Math.Max(2, q.HackleSegs), (int)(r0 * 97), side);
                }
        }

        /// <summary>
        /// Short feathers that grow over the edge of the bill base, so plumage does not end in a cut line: rooted on the skull just behind the
        /// feather line between two angles (degrees from the crown), lying forwards on the horn. len(angle) in head units.
        /// </summary>
        static void BillFringe(BirdModelData model, BirdSpec s, BirdPalette pal, BirdDetail q, int count, float from, float to, Func<float, float> len, float aspect = 0.3f, float splay = 0.12f)
        {
            if (q == null || !q.Cards) return;
            var h = s.Head; int hi = model.IndexOf("head"); if (hi < 0) return;
            var m = model.Parts[hi].Mesh; float k = 1f / q.FaceCards; int n = Math.Max(8, (int)(count * k)); float wide = (float)count / n;
            float my = h.MouthY.At(h.ZBill), am = h.AngleAt(h.ZBill, my) / F.Deg;
            for (int side = 1; side >= -1; side -= 2)
                for (int i = 0; i < n; i++)
                {
                    float r0 = F.Hash(i, 13, side + 5), r1 = F.Hash(i, 17, side + 5), r2 = F.Hash(i, 19, side + 5), ang = F.Lerp(from, to, (i + r0) / n), l = len(ang) * (0.7f + 0.6f * r1);
                    if (l < 0.03f || F.Abs(ang - am) < 3f) continue; // keep the mouth free
                    float z = h.ZBill - 0.02f - 0.35f * l * r2, a = ang * F.Deg;
                    Vector3 p = h.Surface(z, a), e = h.Surface(z - 0.12f, a), t = h.Surface(z, a + 0.05f) - h.Surface(z, a - 0.05f);
                    Vector3 d = Vector3.Normalize(p - e), nn = Vector3.Normalize(Vector3.Cross(t, d)); if (Vector3.Dot(nn, new Vector3(p.X, p.Y - my, 0)) < 0) nn = -nn;
                    float below = ang > am ? 1 : -1; d = Vector3.Normalize(d + Vector3.Normalize(t) * (0.25f * below + (r1 - 0.5f) * 0.5f) + nn * splay * (0.3f + r2));
                    Vector4 c = PlumageAt(s, pal, p); float tone = 0.8f + 0.35f * r0;
                    HeadCard(m, h, p + nn * 0.02f - d * 0.05f, d, nn, l, l * aspect * wide, -nn * 0.05f, 0.35f, F.Mul(c, 0.7f * tone), F.Mul(c, tone), Math.Max(1, q.HackleSegs), (int)(r2 * 97), side);
                }
        }

        /// <summary>Plumage colour of the head at a point in head units (same mapping as the head builder).</summary>
        static Vector4 PlumageAt(BirdSpec s, BirdPalette pal, Vector3 p)
        {
            Vector3 n = new Vector3(F.Clamp(p.X / 1.5f, -1, 1), F.Clamp((p.Y + 0.3f) / 1.75f, -1, 1), F.Clamp((p.Z + 0.8f) / 2.4f, -1, 1));
            var c = s.Head.ColorAt != null ? s.Head.ColorAt(pal, p) : s.HeadColor(pal, n, n.Y);
            if (s.Head.Tint != null) { var t = s.Head.Tint(p); c = new Vector4(c.X * t.X, c.Y * t.Y, c.Z * t.Z, 1); }
            return c;
        }

        /// <summary>
        /// Tiny feathers around the lids: they start at the eye and point away and backwards, so no bare skull shows between eye and plumage.
        /// ring (W = 0: none) colours the innermost row (pale eye rings).
        /// </summary>
        static void EyeFeathers(BirdModelData model, BirdSpec s, BirdPalette pal, BirdDetail q, Vector4 ring, float len = 0.17f, float aspect = 0.42f)
        {
            if (q == null || !q.Cards) return;
            var h = s.Head; int hi = model.IndexOf("head"); if (hi < 0) return;
            var m = model.Parts[hi].Mesh; int n = q.FaceCards > 3f ? 9 : q.FaceCards > 1.7f ? 14 : q.FaceCards > 1f ? 20 : 28;
            for (int side = 1; side >= -1; side -= 2)
                for (int row = 3; row >= 0; row--)
                    for (int i = 0; i < n; i++)
                    {
                        float r0 = F.Hash(i, row, side + 21), r1 = F.Hash(i, row, side + 31), a = F.TwoPi * (i + 0.5f * (row & 1) + 0.5f * r0) / n, rad = h.IrisR * (1.13f + 0.20f * row + 0.05f * r1);
                        float z = rad * F.Cos(a), y = rad * F.Sin(a);
                        Func<float, float, Vector3> S = (zz, yy) => new Vector3(h.SideX(zz, yy), yy, zz);
                        Vector3 p = S(z, y), nn = Vector3.Normalize(Vector3.Cross(S(z, y + 0.05f) - S(z, y - 0.05f), S(z + 0.05f, y) - S(z - 0.05f, y))); if (nn.X < 0) nn = -nn;
                        if (h.BareSkin != null && h.BareSkin(p)) continue;
                        Vector3 d = new Vector3(0, F.Sin(a), F.Cos(a) - 0.75f); if (d.LengthSquared() < 0.02f) d = -Vector3.UnitZ;
                        d = Vector3.Normalize(d - nn * Vector3.Dot(d, nn) + new Vector3(0, r1 - 0.5f, 0) * 0.4f);
                        float l = len * (0.8f + 0.4f * r0) * (1f + 0.25f * row); Vector4 c = PlumageAt(s, pal, p); if (row == 0 && ring.W > 0) c = F.Mix(c, ring, 0.85f);
                        float tone = 0.86f + 0.22f * r1;
                        HeadCard(m, h, p + nn * (0.030f - 0.004f * row), d, nn, l, Math.Max(l * aspect, F.TwoPi * rad / n * 1.25f), nn * 0.05f, 0.5f, F.Mul(c, 0.72f * tone), F.Mul(c, tone), 1, (int)(r0 * 97), side);
                    }
        }

        /// <summary>Pupil size as a fraction of the iris (the shader draws it at half the iris): shifts the rings of the cornea.</summary>
        static void Pupil(BirdModelData model, float fraction)
        {
            int hi = model.IndexOf("head"); if (hi < 0 || model.Parts[hi].Mesh == null) return;
            var m = model.Parts[hi].Mesh;
            for (int i = 0; i < m.VertexCount; i++)
            {
                if (F.Abs(m.Colors[i].W - BirdSurface.Eye) > 0.01f) continue;
                var t = m.UVs[i]; if (t.X >= 1f) continue;
                t.X = t.X < fraction ? 0.5f * t.X / fraction : 0.5f + 0.5f * (t.X - fraction) / (1f - fraction); m.UVs[i] = t;
            }
        }

        /// <summary>Position in head units from the unit direction BirdSpec.HeadColor gets (distant model, skins).</summary>
        static Vector3 HeadUnits(Vector3 n) { return new Vector3(n.X * 1.5f, n.Y * 1.75f - 0.3f, n.Z * 2.4f - 0.8f); }

        /// <summary>One colour map in head units for the near head and the distant model.</summary>
        static void HeadMap(BirdSpec s, BirdHeadProfile h, Func<BirdPalette, Vector3, Vector4> map) { h.ColorAt = map; s.HeadColor = (pl, n, up) => map(pl, HeadUnits(n)); }

        /// <summary>Frame of a small bird: a plump body with the short neck of a songbird. up / fwd = head joint above and in front of the body centre line at rest (metres, body frame).</summary>
        static void SmallFrame(BirdSpec s, float len, float w, float top, float bot, float posture, float up, float fwd)
        {
            s.BodyLen = len; s.BodyW = w; s.BodyTop = top; s.BodyBot = bot; s.Posture = posture * F.Deg;
            s.NeckBase = new Vector3(0, top * 0.25f, len * 0.27f); s.NeckEnd = new Vector3(0, up - top * 0.25f, fwd - len * 0.27f); s.NeckBend = s.NeckEnd * 0.5f + new Vector3(0, 0, len * 0.03f);
            s.ShoulderX = 0.72f; s.ShoulderY = 0.42f; s.ShoulderZ = 0.24f;
            s.HipX = 0.45f; s.HipY = -0.45f; s.HipZ = -0.04f; s.TuckY = -0.15f; s.TuckZ = 1.5f; s.TuckToes = 2.2f;
        }

        /// <summary>
        /// Loose feathers of nape, cheek and throat that hang over the top of the neck: without them the head would end in a hard collar line.
        /// len in head units; colours run from the head plumage at the root to the neck plumage at the tip.
        /// </summary>
        static void NeckSkirt(BirdModelData model, BirdSpec s, BirdPalette pal, BirdDetail q, float len, float aspect = 0.22f, int count = 20)
        {
            if (q == null || !q.Cards) return;
            var h = s.Head; int hi = model.IndexOf("head"); if (hi < 0) return;
            var m = model.Parts[hi].Mesh; float k = q.FaceCards > 1f ? F.Pow(q.FaceCards, 1.6f) : 1f; int n = Math.Max(7, (int)(count / k)); float wide = Math.Min(1.8f, F.Pow((float)count / n, 0.8f));
            for (int side = 1; side >= -1; side -= 2)
                for (int row = 4; row >= 0; row--)
                    for (int i = 0; i < n; i++)
                    {
                        float r0 = F.Hash(i, row, side + 51), r1 = F.Hash(i, row, side + 61), r2 = F.Hash(i, row, side + 71), f = (i + r0) / n;
                        // from the nape (upper row far back) round under the cheek to the throat
                        float z = F.Lerp(h.ZBack + 0.42f, 0.25f, f), ang = (F.Lerp(72f, 118f, F.Smooth(0f, 0.45f, f)) + row * F.Lerp(14f, 11f, f) + 8f * (r1 - 0.5f)) * F.Deg;
                        Vector3 p = h.Surface(z, ang), e = h.Surface(z - 0.08f, ang), t = h.Surface(z, ang + 0.05f) - h.Surface(z, ang - 0.05f);
                        if (h.BareSkin != null && h.BareSkin(p)) continue;
                        Vector3 nn = Vector3.Normalize(Vector3.Cross(t, p - e)); if (Vector3.Dot(nn, new Vector3(p.X, p.Y + 0.5f, 0)) < 0) nn = -nn;
                        Vector3 outw = Vector3.Normalize(new Vector3(p.X, 0, p.Z - h.NeckJoint.X) + new Vector3(0.001f, 0, 0));
                        Vector3 d = Vector3.Normalize(new Vector3(-0.12f * p.X, -1f, -0.55f + 0.35f * f) + outw * (0.10f + 0.16f * r2) + new Vector3(0, 0, r1 - 0.5f) * 0.25f);
                        Vector3 nr = Vector3.Normalize(nn * 0.35f + outw + Vector3.UnitY * 0.25f); nr = Vector3.Normalize(nr - d * Vector3.Dot(nr, d));
                        float l = len * (0.70f + 0.6f * r0), up = F.Clamp((h.NeckJoint.X - p.Z) / 1.3f, -1f, 1f);
                        Vector4 c = PlumageAt(s, pal, p), nc = s.NeckColor(pal, 0.86f, up, side * F.Sqrt(Math.Max(0f, 1f - up * up)), Vector3.Zero); float tone = 0.88f + 0.2f * r1;
                        HeadCard(m, h, p - nn * 0.02f, d, nr, l, l * aspect * wide, -outw * 0.10f, 0.35f, F.Mul(c, 0.85f * tone), F.Mul(F.Mix(c, nc, 0.75f), tone), Math.Max(2, q.HackleSegs), (int)(r0 * 97), side);
                    }
        }

        /// <summary>The upper breast is one colour field round the front of the body: without this the back colour would run over the front end of the loft below the throat.</summary>
        static void FrontBib(BirdSpec s)
        {
            var f = s.BodyColor; s.BodyColor = (pl, t, up, side, pos) => f(pl, t, Math.Max(-1f, up - 1.7f * F.Smooth(0.86f, 0.965f, t)), side, pos);
        }

        /// <summary>
        /// Feathers over the front end of the body, where the rows of the loft run together in a point: they fall straight down from the throat.
        /// len = feather length in metres.
        /// </summary>
        static void BreastCap(BirdModelData model, BirdSpec s, BirdPalette pal, BirdDetail q, float len, float aspect)
        {
            if (q == null || !q.Cards) return;
            var m = model.Parts[model.IndexOf("body")].Mesh; var lf = model.Body;
            float k = Math.Min(2f, Math.Max(1f, q.BodyCards)), w0 = len * aspect * k * 1.3f; Vector3 down = new Vector3(0, -F.Cos(s.Posture), -F.Sin(s.Posture));
            Vector3 hub = lf.Eval(0.995f, 0.25f); hub.X = 0;
            for (int ring = 0; ring < 9; ring++)
            {
                float u = 1f - 0.17f * F.Pow((ring + 0.5f) / 9f, 1.7f); Vector3 c = lf.Eval(u, 0.25f), top = lf.Eval(u, 0f); float r = Math.Max(F.Abs(c.X), F.Abs(top.Y - hub.Y));
                int n = Math.Max(3, (int)(F.TwoPi * r / (w0 * 0.55f)));
                for (int i = 0; i < n; i++)
                {
                    float r0 = F.Hash(i, ring, 5), r1 = F.Hash(i, ring, 6), v = (i + r0) / n; Vector3 p = lf.Eval(u, v), nn = Vector3.Normalize(p - new Vector3(0, hub.Y, hub.Z - s.BodyW * 1.1f));
                    Vector3 d = down - nn * Vector3.Dot(down, nn); if (d.LengthSquared() < 0.02f) continue; d = Vector3.Normalize(d);
                    Vector3 sd = Vector3.Normalize(Vector3.Cross(nn, d)); d = Vector3.Normalize(d + sd * (r1 - 0.5f) * 0.4f); sd = Vector3.Normalize(Vector3.Cross(nn, d));
                    float l = len * (0.8f + 0.4f * r1); Vector4 col = s.BodyColor(pal, u, F.Cos(v * F.TwoPi), F.Sin(v * F.TwoPi), p); float tone = 0.9f + 0.18f * r0; int prev = -1, barb = (int)(r0 * 97);
                    for (int j = 0; j <= 2; j++)
                    {
                        float t = j / 2f, w = w0 * 0.5f * (j == 0 ? 0.7f : j == 1 ? 1f : 0.55f); Vector3 x = p + d * (l * t) + nn * (len * (0.06f + 0.10f * t - 0.26f * t * t) + len * 0.06f * r1);
                        var cc = F.Mul(col, tone * F.Lerp(0.82f, 1f, t)); cc.W = BirdSurface.Feather;
                        int a = m.AddVertex(x - sd * w, nn, new Vector2(t, barb + 0.002f), cc), b = m.AddVertex(x + sd * w, nn, new Vector2(t, barb + 0.998f), cc);
                        if (prev >= 0) { m.AddTriangle(prev, prev + 1, b); m.AddTriangle(prev, b, a); }
                        prev = a;
                    }
                }
            }
        }

        /// <summary>Evens out the light-dark step between feather base and tip: the hair-like, silky plumage of small birds.</summary>
        static void Silky(BirdModelData model, float amount, params string[] parts)
        {
            foreach (var name in parts)
            {
                int i = model.IndexOf(name); if (i < 0 || model.Parts[i].Mesh == null) continue;
                var m = model.Parts[i].Mesh;
                for (int v = 0; v < m.VertexCount; v++)
                {
                    var c = m.Colors[v]; if (F.Abs(c.W - BirdSurface.Feather) > 0.01f) continue;
                    float k = 1f + amount * (1f - m.UVs[v].X);
                    m.Colors[v] = new Vector4(F.Clamp01(c.X * k), F.Clamp01(c.Y * k), F.Clamp01(c.Z * k), c.W);
                }
            }
        }

        /// <summary>A flat ring of bare skin around the eye (blue in the toucan, grey in the pigeon), radii in head units, lying on the head surface.</summary>
        static void SkinRing(BirdModelData model, BirdSpec s, BirdDetail q, float r0, float r1, Vector4 color)
        {
            if (q == null) return;
            var h = s.Head; int hi = model.IndexOf("head"); if (hi < 0) return;
            var m = model.Parts[hi].Mesh; int seg = Math.Max(10, q.EyeSectors); color.W = BirdSurface.Skin;
            for (int side = 1; side >= -1; side -= 2)
            {
                int start = m.VertexCount; Vector3 mir = new Vector3(side, 1, 1);
                for (int i = 0; i <= 3; i++)
                    for (int j = 0; j <= seg; j++)
                    {
                        float r = i == 0 ? r0 : i == 1 ? F.Lerp(r0, r1, 0.35f) : i == 2 ? F.Lerp(r0, r1, 0.8f) : r1, a = F.TwoPi * j / seg, z = r * F.Cos(a), y = r * F.Sin(a), lift = i == 0 ? 0.035f : i == 1 ? 0.075f : i == 2 ? 0.05f : -0.01f;
                        Func<float, float, Vector3> S = (zz, yy) => new Vector3(h.SideX(zz, yy), yy, zz);
                        Vector3 nn = Vector3.Normalize(Vector3.Cross(S(z, y + 0.05f) - S(z, y - 0.05f), S(z + 0.05f, y) - S(z - 0.05f, y))); if (nn.X < 0) nn = -nn;
                        Vector3 nr = Vector3.Normalize(nn + new Vector3(0, F.Sin(a), F.Cos(a)) * (i == 0 ? -0.5f : i == 3 ? 0.7f : 0.1f));
                        var c = F.Mul(color, i == 0 ? 0.55f : 0.92f + 0.16f * F.Hash(j % seg, i, 5)); c.W = BirdSurface.Skin;
                        m.AddVertex(h.ToPart((S(z, y) + nn * lift) * mir), nr * mir, new Vector2(r * 3f, a), c);
                    }
                for (int i = 0; i < 3; i++) for (int j = 0; j < seg; j++) { int a = start + i * (seg + 1) + j, b = a + seg + 1; m.AddTriangle(a, b, b + 1); m.AddTriangle(a, b + 1, a + 1); }
            }
        }

        /// <summary>Feathers along the border of bare skin: rooted on a line of (z, y) points, pointing along dir, so the edge is ragged instead of cut.</summary>
        static void SkinEdge(BirdModelData model, BirdSpec s, BirdPalette pal, BirdDetail q, Vector2[] line, Func<Vector3, Vector3> dir, int count, float len, float aspect, Vector4? color = null)
        {
            if (q == null || !q.Cards) return;
            var h = s.Head; int hi = model.IndexOf("head"); if (hi < 0) return;
            var m = model.Parts[hi].Mesh; int n = Math.Max(8, (int)(count / Math.Max(0.8f, q.FaceCards))); float wide = (float)count / n;
            for (int side = 1; side >= -1; side -= 2)
                for (int row = 1; row >= 0; row--)
                    for (int i = 0; i < n; i++)
                    {
                        float r0 = F.Hash(i, row, side + 81), r1 = F.Hash(i, row, side + 91), f = (i + 0.2f + 0.6f * r0) / n * (line.Length - 1); int a = Math.Min(line.Length - 2, (int)f);
                        Vector2 g = Vector2.Lerp(line[a], line[a + 1], f - a); float z = Math.Min(g.X, h.ZBill), y = g.Y;
                        Vector3 p = new Vector3(h.SideX(z, y), y, z), d = dir(p); d = Vector3.Normalize(d + new Vector3(0, r1 - 0.5f, r0 - 0.5f) * 0.4f); p -= d * (0.10f * r1); p.X = h.SideX(p.Z, p.Y) + 0.03f;
                        Vector3 nn = Vector3.Normalize(new Vector3(1f, 0.35f * (y + 0.4f), 0.2f * z));
                        Vector4 c = color ?? PlumageAt(s, pal, p + d * 0.3f); float tone = 0.82f + 0.24f * r1, l = len * (0.7f + 0.6f * r0);
                        HeadCard(m, h, p, d, nn, l, l * aspect * wide, -nn * 0.10f, 0.45f, F.Mul(c, 0.75f * tone), F.Mul(c, tone), Math.Max(1, q.HackleSegs), (int)(r0 * 97), side);
                    }
        }

        /// <summary>Turns ordinary plumage of one part into iridescent plumage where the colour is saturated enough (whole cards; solid parts by triangle island).</summary>
        static void Iridescent(BirdModelData model, params string[] parts)
        {
            foreach (var name in parts)
            {
                int i = model.IndexOf(name); if (i < 0) continue;
                var p = model.Parts[i]; Irid(p.Mesh);
                if (p.MeshVariants != null) foreach (var v in p.MeshVariants) if (v != p.Mesh) Irid(v);
            }
        }

        /// <summary>Per connected piece (one card is one piece): blue, green and purple plumage only, never orange, white or black.</summary>
        static void Irid(MeshData m)
        {
            if (m == null) return;
            int nv = m.VertexCount; var root = new int[nv]; for (int i = 0; i < nv; i++) root[i] = i;
            Func<int, int> find = null; find = x => { while (root[x] != x) { root[x] = root[root[x]]; x = root[x]; } return x; };
            for (int t = 0; t + 2 < m.Indices.Count; t += 3) { int a = find((int)m.Indices[t]), b = find((int)m.Indices[t + 1]), c = find((int)m.Indices[t + 2]); root[b] = a; root[c] = a; }
            var sum = new Vector4[nv];
            for (int i = 0; i < nv; i++) { var c = m.Colors[i]; c.W = 1; sum[find(i)] += c; }
            for (int i = 0; i < nv; i++)
            {
                var c = m.Colors[i]; bool card = F.Abs(c.W - BirdSurface.Feather) < 0.01f; if (!card && F.Abs(c.W - BirdSurface.Plumage) > 0.01f) continue;
                var a = sum[find(i)] / sum[find(i)].W; float hi = Math.Max(a.X, Math.Max(a.Y, a.Z)), lo = Math.Min(a.X, Math.Min(a.Y, a.Z));
                if (hi - lo < 0.3f * hi || a.X > a.Z && a.X > a.Y && a.Z < a.X * 0.30f) continue; // greys, and reds or oranges without blue in them
                c.W = card ? BirdSurface.IridescentFeather : BirdSurface.IridescentPlumage; m.Colors[i] = c;
            }
        }
    }
}
