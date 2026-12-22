using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>Shared tools of the water, wading and ground birds (this file holds no species).</summary>
    public static partial class SpeciesModels
    {
        /// <summary>Colour picked from a photograph (sRGB) as vertex colour: near linear, a little lighter because the scene light is warmer and softer than daylight.</summary>
        static Vector4 L(uint hex) { var c = F.Rgb(hex); return new Vector4(F.Pow(c.X, 1.75f), F.Pow(c.Y, 1.75f), F.Pow(c.Z, 1.75f), 1); }

        /// <summary>
        /// Neck path from a side photo of the standing bird: points in upright world axes (y up, z forward, metres) relative to the body centre.
        /// The animator carries the neck half way with the body's posture, so the points are turned back into the frames of the parts.
        /// </summary>
        static void NeckPath(BirdSpec s, Vector2 bas, Vector2 c1, Vector2 c2, Vector2 end)
        {
            var body = Matrix4x4.CreateRotationX(s.Posture); var neck = Matrix4x4.CreateRotationX(s.Posture * 0.5f);
            Func<Vector2, Vector3> v = p => new Vector3(0, p.Y, p.X); // (z, y)
            s.NeckBase = Vector3.Transform(v(bas), body);
            s.NeckBend = Vector3.Transform(v(c1 - bas), neck); s.NeckBend2 = Vector3.Transform(v(c2 - bas), neck); s.NeckEnd = Vector3.Transform(v(end - bas), neck);
        }

        /// <summary>Seats the cornea on the sculpted surface; bulge = apex above the skin in iris radii.</summary>
        static void SeatEye(BirdHeadProfile h, float bulge = 0.45f) { h.EyeX = h.SideX(0, 0) + bulge * h.IrisR; }

        /// <summary>Head, neck and body numbers of the older parametric builder (distant model, framing), derived from the profiles.</summary>
        static void DeriveFar(BirdSpec s)
        {
            var h = s.Head; var b = s.Body; float k = h.Scale, w = 0, top = -9, bot = 9;
            for (int i = 0; i <= 20; i++) { float z = F.Lerp(h.ZBack, h.ZBill, i / 20f); w = Math.Max(w, h.HalfWidth.At(z)); top = Math.Max(top, h.Crown.At(z)); bot = Math.Min(bot, h.Throat.At(z)); }
            s.HeadLen = (h.ZBill - h.ZBack) * k; s.HeadW = w * k; s.HeadTop = s.HeadBot = (top - bot) * 0.5f * k * 0.96f;
            s.HeadCenter = h.ToPart(new Vector3(0, (top + bot) * 0.5f, (h.ZBill + h.ZBack) * 0.5f)); s.HeadFrontTaper = F.Clamp(h.HalfWidth.At(h.ZBill) / w * 1.3f, 0.45f, 0.9f);
            s.EyeR = h.IrisR * k * 1.1f; s.NeckR0 = b.NeckRadius.At(0); s.NeckR1 = b.NeckRadius.At(1);
            float mw = 0, mt = 0, mb = 0, girth = 0.5f, y0 = b.Axis.At(0.5f);
            for (int i = 0; i <= 40; i++) { float t = i / 40f; if (b.HalfWidth.At(t) > mw) { mw = b.HalfWidth.At(t); girth = t; } mt = Math.Max(mt, b.Top.At(t)); mb = Math.Max(mb, b.Bottom.At(t)); }
            s.BodyW = mw; s.BodyTop = mt; s.BodyBot = mb; s.GirthPos = F.Clamp(girth, 0.35f, 0.65f); s.CyRear = b.Axis.At(0.1f) - y0; s.CyFront = b.Axis.At(0.9f) - y0;
            Vector2 a = new Vector2(h.CulmenZ.At(0), h.CulmenY.At(0)), e = new Vector2(h.CulmenZ.At(1), h.CulmenY.At(1));
            s.BeakLen = (e - a).Length() * k; s.BeakW = h.BillWidth.At(0.1f) * k; s.BeakH = (h.CulmenY.At(0) - h.LowerBottomY.At(0)) * 0.5f * k; s.BeakT = 0.86f;
            s.BeakDroop = F.Atan2(a.Y - e.Y - (h.CulmenY.At(0) - h.MouthY.At(h.ZBill)) * 0.5f, e.X - a.X);
        }

        /// <summary>One long free feather (plume, crest wire, train feather) through a path; width and colour over u = 0 base .. 1 tip.</summary>
        static void Plume(MeshData m, IList<Vector3> path, Func<float, float> halfWidth, Vector3 face, Func<float, float, Vector4> color, int cols, int barb, float camber = 0f, float id = BirdSurface.Feather)
        {
            int n = path.Count - 1, prev = -1;
            for (int i = 0; i <= n; i++)
            {
                float u = (float)i / n; Vector3 t = Vector3.Normalize(path[Math.Min(n, i + 1)] - path[Math.Max(0, i - 1)]), sd = Vector3.Cross(face, t);
                sd = sd.LengthSquared() > 1e-8f ? Vector3.Normalize(sd) : Vector3.UnitX;
                Vector3 nr = Vector3.Normalize(Vector3.Cross(t, sd)); float w = halfWidth(u); int first = m.VertexCount;
                for (int k = 0; k <= cols; k++)
                {
                    float f = (float)k / cols * 2 - 1;
                    var c = color(u, f); if (c.W > 0.99f) c.W = id;
                    m.AddVertex(path[i] + sd * (w * f) + nr * (camber * w * (1 - f * f)), Vector3.Normalize(nr + sd * f * camber), new Vector2(u, barb + 0.002f + 0.996f * k / cols), c);
                }
                if (prev >= 0) for (int k = 0; k < cols; k++) { m.AddTriangle(prev + k, first + k, first + k + 1); m.AddTriangle(prev + k, first + k + 1, prev + k + 1); }
                prev = first;
            }
        }

        /// <summary>
        /// Satin plumage of tiny dense feathers (penguins): body and neck without cards, as finely cut surfaces with the shader's feather pattern.
        /// feather = visible feather length in metres; a ragged colour border comes from a small random shift of the colour lookup.
        /// </summary>
        static void SleekPlumage(BirdModelData model, BirdPalette pal, BirdDetail q, float feather, float ragged)
        {
            if (q == null) return;
            var s = model.Spec; var bp = s.Body; var lf = model.Body; int bi = model.IndexOf("body"), ni = model.IndexOf("neck");
            int nu = Math.Max(10, (int)(q.BodyU * (q.Cards ? 3.4f : 1.6f))), nv = Math.Max(12, (int)(q.BodyV * (q.Cards ? 3.4f : 1.6f)));
            if (q == BirdDetail.Mid) { nu = 14; nv = 18; }
            Func<Vector3, int, float> rag = (p, k) => (F.Hash((int)(p.X * 7000 + 9000), (int)(p.Y * 7000 + 9000), (int)(p.Z * 7000 + 9000) + k * 77) - 0.5f) * ragged;
            var body = new MeshData();
            // rings closer together at both ends
            MeshKit.Grid(body, nu, nv, (u, v) => lf.Eval(F.Lerp(u, 0.5f - 0.5f * F.Cos(F.Pi * u), 0.6f), v), (u, v, p) =>
            {
                float phi = v * F.TwoPi, t = F.Clamp01((p.Z - lf.Z0) / (lf.Z1 - lf.Z0)), up = F.Cos(phi) + rag(p, 0);
                return BirdSurface.With(s.BodyColor(pal, F.Clamp01(t), up, F.Sin(phi), p), BirdSurface.Plumage);
            }, new Vector2(-s.BodyLen / feather, F.Pi * (s.BodyW + s.BodyTop) / (feather * 0.7f)));
            var part = model.Parts[bi]; part.Mesh = body; part.SurfaceTris = body.TriangleCount; part.SurfaceVerts = body.VertexCount;

            float len = s.NeckEnd.Length();
            var neck = new MeshData(); int un = Math.Max(5, nu / 3), vn = nv * 3 / 4; var ns = NeckSurface(s);
            MeshKit.Grid(neck, un, vn, (u, v) => ns(1.04f - u * 1.35f, v), (u, v, p) =>
            {
                float a = v * F.TwoPi; return BirdSurface.With(s.NeckColor(pal, F.Clamp01(1.04f - u * 1.35f), F.Cos(a) + rag(p, 1), F.Sin(a), p), BirdSurface.Plumage);
            }, new Vector2(len * 1.35f / feather, F.TwoPi * bp.NeckRadius.At(0.3f) / (feather * 0.7f)));
            part = model.Parts[ni]; part.Mesh = neck; part.SurfaceTris = neck.TriangleCount; part.SurfaceVerts = neck.VertexCount;
        }

        /// <summary>Neck surface over t (0 body .. 1 head, continued on both sides) and v (0 = nape, 0.5 = throat).</summary>
        static SurfaceFn NeckSurface(BirdSpec s)
        {
            Vector3 b1 = s.NeckBend, b2 = s.NeckBend2.Value, e = s.NeckEnd; float len = e.Length(); var bp = s.Body;
            Func<float, Vector3> path = t => 3 * (1 - t) * (1 - t) * t * b1 + 3 * (1 - t) * t * t * b2 + t * t * t * e;
            return (t, v) =>
            {
                float tc = F.Clamp(t, 0.001f, 0.999f), a = v * F.TwoPi, r = bp.NeckRadius.At(tc) * (t < 0 ? 1f + t * 0.6f : 1f) * (t > 1 ? 0.5f : 1f);
                Vector3 tan = Vector3.Normalize(path(Math.Min(1, tc + 0.02f)) - path(Math.Max(0, tc - 0.02f))), c = path(tc) + tan * (t - tc) * len, up = Vector3.Normalize(Vector3.Cross(tan, Vector3.UnitX));
                return c + Vector3.UnitX * F.Sin(a) * r + up * F.Cos(a) * r * bp.NeckOval;
            };
        }

        /// <summary>Swaps the under-plumage of a part's solid surface for bare skin (thin-haired heads, necks and legs).</summary>
        static void SkinUnder(BirdModelData model, string part, Func<Vector3, Vector4> color)
        {
            var p = model.Parts[model.IndexOf(part)]; var c = p.Mesh.Colors;
            for (int i = 0; i < p.SurfaceVerts; i++) if (F.Abs(c[i].W - BirdSurface.Plumage) < 0.02f) c[i] = BirdSurface.With(color(p.Mesh.Positions[i]), BirdSurface.Skin);
        }

        /// <summary>
        /// Clean border of a bare patch on the head: the skull cells just outside of it (their feathers are rooted there and hide them) take the
        /// skin colour too, so no stair-step of the grid shows between skin and plumage.
        /// </summary>
        static void SkinEdge(BirdModelData model, float reach)
        {
            var h = model.Spec.Head; var p = model.Parts[model.IndexOf("head")]; if (h.BareSkin == null) return;
            Vector3 org = new Vector3(0, h.NeckJoint.Y, h.NeckJoint.X); var c = p.Mesh.Colors;
            for (int i = 0; i < p.SurfaceVerts; i++)
            {
                if (F.Abs(c[i].W - BirdSurface.Plumage) > 0.02f) continue;
                Vector3 u = p.Mesh.Positions[i] / h.Scale + org;
                for (int k = 0; k < 8; k++) if (h.BareSkin(u + new Vector3(0, F.Sin(k * F.Pi / 4), F.Cos(k * F.Pi / 4)) * reach)) { c[i] = BirdSurface.With(h.BareColor(u), BirdSurface.Plumage); break; }
            }
        }

        /// <summary>Bare leg above the heel: radius over 0 hip .. 1 heel (metres), depth / width.</summary>
        static void BareThigh(BirdModelData model, BirdDetail q, ProfileCurve radius, float deep, Func<float, float, Vector4> color)
        {
            if (q == null) return;
            for (int side = 0; side < 2; side++)
            {
                var rig = side == 0 ? model.LegL : model.LegR; var part = model.Parts[model.IndexOf(side == 0 ? "leg_l" : "leg_r")];
                Vector3 d = rig.HeelRest - rig.HipRest, ax = Vector3.Normalize(d), px = Vector3.UnitX, pz = Vector3.Normalize(Vector3.Cross(px, ax)); if (pz.Z < 0) pz = -pz;
                var m = new MeshData();
                MeshKit.Grid(m, Math.Max(6, q.BodyU), q.LegSides + 5, (u, v) =>
                {
                    float a = v * F.TwoPi, r = radius.At(u);
                    return d * (u * 1.03f) + px * F.Sin(a) * r + pz * F.Cos(a) * r * F.Lerp(deep, 1f, F.Smooth(0.3f, 0.9f, u));
                }, (u, v, p) => BirdSurface.With(color(u, v), BirdSurface.Skin), new Vector2(d.Length() * 14f, 4f));
                part.Mesh = m; part.SurfaceTris = m.TriangleCount; part.SurfaceVerts = m.VertexCount;
            }
        }

        /// <summary>Path of a soft hanging plume: starts along dir and bends towards 'fall'.</summary>
        static List<Vector3> Hang(Vector3 b, Vector3 dir, Vector3 fall, float len, int segs, float bend = 1f)
        {
            var l = new List<Vector3> { b }; Vector3 p = b;
            for (int i = 1; i <= segs; i++) { float t = (i - 0.5f) / segs; p += Vector3.Normalize(Vector3.Lerp(dir, fall, F.Clamp01(t * t * bend))) * (len / segs); l.Add(p); }
            return l;
        }

        /// <summary>
        /// A head traced on a photograph: pixel positions are turned into head units (eye = origin, Unit pixels = 1 U, Pitch degrees nose down) and
        /// into the curves of a BirdHeadProfile. Lists run from the back of the head to the bill tip.
        /// </summary>
        sealed class PhotoTrace
        {
            readonly float _x, _y, _u, _c, _s, _f;
            public PhotoTrace(float eyeX, float eyeY, float unit, bool facesLeft, float pitchDown) { _x = eyeX; _y = eyeY; _u = unit; _f = facesLeft ? -1 : 1; _c = F.Cos(pitchDown * F.Deg); _s = F.Sin(pitchDown * F.Deg); }
            /// <summary>Pixel to (z, y) in head units.</summary>
            public Vector2 U(float px, float py) { float z = (px - _x) / _u * _f, y = (_y - py) / _u; return new Vector2(z * _c + y * _s, -z * _s + y * _c); }
            /// <summary>Head units back to pixels: lets colour borders be written in photo coordinates.</summary>
            public Vector2 Px(Vector3 p) { float z = p.Z * _c - p.Y * _s, y = p.Z * _s + p.Y * _c; return new Vector2(_x + z * _u * _f, _y - y * _u); }
            List<Vector2> Points(float[] px) { var l = new List<Vector2>(); for (int i = 0; i + 1 < px.Length; i += 2) l.Add(U(px[i], px[i + 1])); return l; }
            /// <summary>Outline as height over z.</summary>
            public ProfileCurve Line(params float[] px)
            {
                var l = Points(px); l.Sort((a, b) => a.X.CompareTo(b.X)); var k = new List<float>();
                for (int i = 0; i < l.Count; i++) { if (i > 0 && l[i].X - l[i - 1].X < 0.02f) continue; k.Add(l[i].X); k.Add(l[i].Y); }
                return new ProfileCurve(k.ToArray());
            }
            void Param(float[] px, out ProfileCurve z, out ProfileCurve y)
            {
                var l = Points(px); var d = new float[l.Count]; for (int i = 1; i < l.Count; i++) d[i] = d[i - 1] + Vector2.Distance(l[i], l[i - 1]);
                var a = new float[l.Count * 2]; var b = new float[l.Count * 2];
                for (int i = 0; i < l.Count; i++) { a[i * 2] = b[i * 2] = d[i] / d[l.Count - 1]; a[i * 2 + 1] = l[i].X; b[i * 2 + 1] = l[i].Y; }
                z = new ProfileCurve(false, a); y = new ProfileCurve(false, b);
            }
            public void Bill(BirdHeadProfile h, float[] culmen, float[] tomium, float[] lowerTop, float[] lowerBottom)
            {
                Param(culmen, out h.CulmenZ, out h.CulmenY); Param(tomium, out h.TomiumZ, out h.TomiumY); Param(lowerTop, out h.LowerTopZ, out h.LowerTopY);
                var bottom = Line(lowerBottom); var k = new float[26];
                for (int i = 0; i <= 12; i++) { float u = i / 12f; k[i * 2] = u; k[i * 2 + 1] = Math.Min(bottom.At(h.LowerTopZ.At(u)), h.LowerTopY.At(u) - 0.02f); }
                h.LowerBottomY = new ProfileCurve(k);
            }
        }

        /// <summary>Egg-shaped body: half width, height above and below the axis, position of the greatest girth (0 tail .. 1 breast), slimness of the rear.</summary>
        static void Egg(BirdBodyProfile b, float halfWidth, float top, float bottom, float girth, float rear)
        {
            float[] ts = { 0f, 0.04f, 0.1f, 0.2f, 0.32f, 0.45f, 0.58f, 0.7f, 0.8f, 0.88f, 0.94f, 0.975f, 1f }; int n = ts.Length;
            var w = new float[n * 2]; var t = new float[n * 2]; var bo = new float[n * 2];
            for (int i = 0; i < n; i++)
            {
                float x = ts[i] < girth ? (girth - ts[i]) / girth : (ts[i] - girth) / (1 - girth), f = ts[i] < girth ? F.Pow(1 - F.Pow(x, 1.8f), rear) : F.Pow(1 - F.Pow(x, 2.2f), 0.5f);
                f = Math.Max(f, i == n - 1 ? 0.02f : 0.07f); w[i * 2] = t[i * 2] = bo[i * 2] = ts[i]; w[i * 2 + 1] = halfWidth * f; t[i * 2 + 1] = top * f; bo[i * 2 + 1] = bottom * f;
            }
            b.HalfWidth = new ProfileCurve(w); b.Top = new ProfileCurve(t); b.Bottom = new ProfileCurve(bo);
        }

        /// <summary>Hip joint from a side photo: position relative to the body centre in upright world axes (z forward, y up).</summary>
        static void HipAt(BirdSpec s, float z, float y, float height)
        {
            var v = Vector3.Transform(new Vector3(0, y, z), Matrix4x4.CreateRotationX(s.Posture)); s.HipY = v.Y / s.BodyBot; s.HipZ = v.Z / s.BodyLen; s.HipHeight = height;
        }

        /// <summary>Extra contour feathers over a part of the body the shared rows leave to the tail (birds without a covering tail), u = body t.</summary>
        static void BodyRows(BirdModelData model, BirdPalette pal, BirdDetail q, float from, float to, float len, float width, FeatherMark mark, int seed)
        {
            if (q == null || !q.Cards || q == BirdDetail.Mid && from > 0.9f) return;
            var s = model.Spec; var body = model.Body;
            CardStyleFn style = (float u, float v, Vector3 p, Vector3 n, float rnd, out CardStyle st) =>
            {
                float phi = v * F.TwoPi, up = F.Cos(phi); Vector4 c = s.BodyColor(pal, u, up, F.Sin(phi), p);
                st = new CardStyle { Len = len, Width = len * width, Lift = 0.1f, Taper = 0.7f, Twist = 0.3f, Roll = 0.3f, Flow = new Vector3(0, -0.3f, -1f), Base = F.Mul(c, 0.8f), Tip = c, Edge = new Vector4(c.X, c.Y, c.Z, 0) };
                if (mark != null) mark(ref st, u, up, rnd);
                if (from > 0.9f && up > 0.1f) { st.Len = len * 0.7f; st.Lift = 0.01f; st.Roll = 0; st.Edge.W = 0; } // flat: the standing neck covers these
                st.Flow.Z = 0.35f * st.Flow.Z; // the surface turns away from the flow here: hang down instead
                return true;
            };
            FeatherCards.Scatter(model.Parts[0].Mesh, (u, v) => body.Eval(u, v), from, to, 0.01f, 0.99f, style, q.BodyCards, 0.40f, 0.60f, q.ContourSegs, seed);
        }

        /// <summary>
        /// Scapulars: rows of long feathers from the shoulders over the back that cover the upper edge of the folded wing (without them the
        /// primaries of a resting bird show on its back). color(t of the root 0..1, side position 0..1, u along the feather, random).
        /// </summary>
        static void Cloak(BirdModelData model, BirdDetail q, float from, float to, float reach, float len, float width, float taper, Func<float, float, float, float, Vector4> color, float id = BirdSurface.Feather)
        {
            if (q == null) return;
            var s = model.Spec; var lf = model.Body; var m = model.Parts[0].Mesh; float size = q.Cards ? F.Clamp(q.BodyCards, 1f, 2.2f) : 2.2f, layer = 0.0035f * F.Pow(F.Clamp(s.HalfSpan / 0.3f, 0.12f, 3f), 0.85f);
            float w = width * size, around = F.Pi * (lf.W(0.6f) + lf.Ht(0.6f)); int rows = Math.Max(3, (int)((from - to) * s.BodyLen / (len * 0.30f * F.Sqrt(size)))), cols = Math.Max(3, (int)(reach * around / (w * 0.62f))), segs = q.Cards ? Math.Max(3, q.FlightSegs) : 2;
            for (int r = 0; r <= rows; r++)
                for (int side = 1; side >= -1; side -= 2)
                    for (int c = 0; c <= cols; c++)
                    {
                        float r0 = F.Hash(r, c, side + 51), r1 = F.Hash(r, c, side + 52), r2 = F.Hash(r, c, side + 53), t0 = F.Lerp(from, to, (r + 0.6f * (r0 - 0.5f)) / rows), v0 = reach * (c + 0.5f * (r & 1) + 0.4f * (r1 - 0.5f)) / cols, l = len * (0.85f + 0.3f * r2);
                        var path = new List<Vector3>(); Vector3 face = Vector3.UnitY, dir = -Vector3.UnitZ;
                        for (int i = 0; i <= segs; i++)
                        {
                            float d = l * i / segs, t = t0 - d / s.BodyLen, v = F.Clamp(v0 + 0.012f * i / segs, 0.002f, 0.4f); Vector3 p;
                            if (t > 0.13f)
                            {
                                p = lf.Eval(t, v); Vector3 a = lf.Eval(t, v + 0.01f) - lf.Eval(t, Math.Max(0, v - 0.01f)), n = Vector3.Normalize(new Vector3(-a.Y, a.X, 0)); if (n.Y < 0 && v < 0.24f) n = -n;
                                p += n * (layer * (F.Lerp(0.7f, 3.0f, F.Smooth(0.03f, 0.13f, v)) * F.Lerp(0.35f, 1f, F.Smooth(from + 0.02f, from - 0.16f, t0)) + 0.5f * r0 + 0.25f * r / rows) + 0.03f * d); if (i == 0) face = n;
                                if (i > 0) dir = Vector3.Normalize(p - new Vector3(Math.Abs(path[i - 1].X), path[i - 1].Y, path[i - 1].Z));
                            }
                            else p = new Vector3(Math.Abs(path[i - 1].X), path[i - 1].Y, path[i - 1].Z) + dir * (l / segs);
                            p.X *= side; path.Add(p);
                        }
                        float tt = t0, vv = v0 / reach, rr = r1; face.X *= side;
                        Plume(m, path, u => 0.5f * w * F.Lerp(0.7f, 1f, F.Smooth(0f, 0.4f, u)) * F.Lerp(1f, taper, F.Smooth(0.5f, 1f, u)), face, (u, f) => BirdSurface.With(color(tt, vv, u, rr), id), 2, (int)(r0 * 97), 0.15f);
                    }
        }

        /// <summary>Feathers on the back of the skull, which a raised neck leaves in sight (the shared plumage stops there).</summary>
        static void NapeRows(BirdModelData model, BirdPalette pal, BirdDetail q, float len, float aspect)
        {
            if (q == null || !q.Cards) return;
            var s = model.Spec; var h = s.Head; float k = h.Scale; Vector3 org = new Vector3(0, h.NeckJoint.Y, h.NeckJoint.X);
            CardStyleFn style = (float u, float v, Vector3 pp, Vector3 n, float rnd, out CardStyle st) =>
            {
                Vector3 p = pp / k + org; Vector4 c = PlumageAt(s, pal, p); st = new CardStyle { Len = len * k, Width = len * k * aspect, Lift = 0.06f, Taper = 0.5f, Twist = 0.25f, Roll = 0.4f, Flow = new Vector3(0, -1f, -0.25f), Base = F.Mul(c, 0.72f), Tip = F.Mul(c, 0.9f + 0.12f * rnd) };
                return h.BareSkin == null || !h.BareSkin(p);
            };
            FeatherCards.Scatter(model.Parts[model.IndexOf("head")].Mesh, (u, v) => h.ToPart(h.Surface(-u, v * F.TwoPi)), -(h.ZBack + 0.75f), -(h.ZBack + 0.02f), -h.ZBill, -(h.ZBack + 0.005f), style, q.FaceCards, 0.30f, 0.56f, q.HackleSegs, 77);
        }

        /// <summary>No visible wings / tail (kiwi): keeps the part and its variants with an invisible triangle.</summary>
        static void HidePart(BirdModelData model, string part)
        {
            int i = model.IndexOf(part); if (i < 0) return;
            Func<MeshData> none = () => { var m = new MeshData(); var c = new Vector4(0, 0, 0, BirdSurface.Plain); m.AddVertex(Vector3.Zero, Vector3.UnitY, Vector2.Zero, c); m.AddVertex(Vector3.Zero, Vector3.UnitY, Vector2.Zero, c); m.AddVertex(Vector3.Zero, Vector3.UnitY, Vector2.Zero, c); m.AddTriangle(0, 1, 2); return m; };
            var p = model.Parts[i]; p.Mesh = none(); if (p.MeshVariants != null) for (int k = 0; k < p.MeshVariants.Length; k++) p.MeshVariants[k] = none();
        }

        /// <summary>A coloured plate on the side of the face that belongs to the lower mandible (penguins, gape rosettes): between two curves y(z), bulging outwards.</summary>
        static void SidePlate(BirdModelData model, BirdDetail q, float z0, float z1, ProfileCurve top, ProfileCurve bottom, float bulge, Func<float, Vector4> color, float id = BirdSurface.Keratin)
        {
            int bi = model.IndexOf("beak_lower"); if (q == null || bi < 0) return;
            var h = model.Spec.Head; var m = model.Parts[bi].Mesh; Vector3 pivot = model.Parts[bi].Pivot;
            int nu = Math.Max(6, q.HeadRings / 3), nv = q.HeadRings >= 20 ? 6 : 4;
            for (int side = 1; side >= -1; side -= 2)
            {
                int sd = side;
                MeshKit.Grid(m, nu, nv, (u, v) =>
                {
                    float z = F.Lerp(z0, z1, u), y = F.Lerp(top.At(z), bottom.At(z), v), zs = Math.Min(z, h.ZBill);
                    return h.ToPart(new Vector3((h.SideX(zs, y) + bulge * F.Pow(F.Sin(F.Pi * F.Lerp(0.02f, 0.98f, v)), 0.45f) * F.Smooth(0f, 0.12f, u) - 0.01f) * sd, y, z)) - pivot;
                }, (u, v, p) => BirdSurface.With(F.Mul(color(F.Lerp(z0, z1, u)), F.Lerp(0.8f, 1f, F.Smooth(0f, 0.3f, v))), id), new Vector2(1, 1), false, false, side < 0);
            }
        }

        // ------------------------------------------------------------------ flippers (penguins)

        /// <summary>
        /// Replaces the feathered wings by flippers: a stiff flat blade without folding joints, outer face and leading edge covered with scale-like
        /// feathers. Spread it lies in the back plane; folded it turns about its long axis and hangs along the flank.
        /// </summary>
        static void Flippers(BirdModelData model, BirdPalette pal, BirdDetail q, float len, float chord, float thick)
        {
            var s = model.Spec; if (q == null) return;
            var body = model.Body;
            int wl = model.IndexOf("wing_l"), tl = model.IndexOf("wing_l_tip"), wr = model.IndexOf("wing_r"), tr = model.IndexOf("wing_r_tip");
            Vector3 sh = model.Parts[wl].Pivot;
            // straight leading edge with a slight bend at the wrist, fuller trailing edge, round tip
            var ch = new ProfileCurve(0, 0.35f, 0.05f, 0.62f, 0.14f, 0.84f, 0.35f, 1.0f, 0.6f, 0.92f, 0.85f, 0.66f, 0.95f, 0.42f, 1f, 0.08f);
            var lead = new ProfileCurve(0, 0.30f, 0.3f, 0.46f, 0.5f, 0.44f, 0.8f, 0.24f, 1f, -0.06f);
            const float cut = 0.5f; int nl = model.FoldLevels.Length;
            for (int lv = 0; lv < nl; lv++)
            {
                float f = model.FoldLevels[lv], g = F.Smooth(0f, 1f, f), wrap = F.Smooth(0.5f, 1f, f);
                // spread: blade +X, trailing edge -Z, outer face +Y; folded: blade -Z, trailing edge +Y (dorsal), outer face +X
                var qa = Quaternion.CreateFromRotationMatrix(Basis(Vector3.Normalize(new Vector3(1f, -0.12f, -0.30f)), Vector3.UnitY));
                var qb = Quaternion.CreateFromRotationMatrix(Basis(Vector3.Normalize(new Vector3(0f, -0.16f, -1f)), Vector3.UnitX));
                var rot = Quaternion.Slerp(qa, qb, g);
                SurfaceFn P = (u, v) =>
                {
                    float a = v * F.TwoPi, c = ch.At(u) * chord, xi = 0.5f - 0.5f * F.Cos(a);
                    float th = thick * (1f - 0.55f * u) * F.Sqrt(xi) * (1.02f - xi) * 2.3f * (F.Sin(a) >= 0 ? 0.6f : -0.4f) * F.Smooth(1.02f, 0.9f, u);
                    Vector3 p = Vector3.Transform(new Vector3(u * len, th, lead.At(u) * chord - xi * c), rot);
                    if (wrap > 0)
                    {
                        float hw = body.HalfWidth(sh.Y + p.Y, sh.Z + p.Z), x = Math.Max(hw, body.W(0.5f) * 0.72f) + thick * 0.55f - sh.X;
                        p.X = F.Lerp(p.X, x + th - 0.035f * F.Smooth(0.14f, 0f, u), wrap);
                    }
                    return p;
                };
                Vector3 wrist = Vector3.Lerp(P(cut, 0f), P(cut, 0.5f), 0.5f);
                var inner = new MeshData(); var tip = new MeshData();
                for (int part = 0; part < 2; part++)
                {
                    float u0 = part == 0 ? 0f : cut, u1 = part == 0 ? cut : 1f; var m = part == 0 ? inner : tip;
                    MeshKit.Grid(m, Math.Max(4, q.BodyU * 3 / 4), Math.Max(8, q.BodyV), (u, v) => P(F.Lerp(u0, u1, u), v), (u, v, p) =>
                    {
                        float xi = 0.5f - 0.5f * F.Cos(v * F.TwoPi), un = F.Lerp(u0, u1, u); bool outer = F.Sin(v * F.TwoPi) >= -0.02f;
                        Vector4 c = outer ? F.Mul(pal["covert"], F.Lerp(1.05f, 0.85f, F.Smooth(0.8f, 1f, xi))) : F.Mix(F.Mix(pal["underwing"], pal["primary"], F.Smooth(0.17f, 0.10f, xi)), pal["primary"], F.Smooth(0.88f, 0.97f, un));
                        return BirdSurface.With(c, BirdSurface.Plumage);
                    }, new Vector2((u1 - u0) * len / 0.011f, 26f));
                }
                for (int i = 0; i < tip.VertexCount; i++) tip.Positions[i] -= wrist;
                SetWing(model.Parts[wl], model.Parts[tl], lv, inner, tip, wrist, nl);
                SetWing(model.Parts[wr], model.Parts[tr], lv, MeshKit.MirrorX(inner), MeshKit.MirrorX(tip), new Vector3(-wrist.X, wrist.Y, wrist.Z), nl);
            }
        }

        static void SetWing(BirdPart arm, BirdPart tip, int lv, MeshData inner, MeshData outer, Vector3 wrist, int levels)
        {
            arm.MeshVariants[lv] = inner; tip.MeshVariants[lv] = outer; tip.PivotVariants[lv] = wrist;
            if (lv == levels - 1) { arm.Mesh = inner; tip.Mesh = outer; tip.Pivot = wrist; }
        }

        /// <summary>Rotation with local +X along 'axis' and local +Y close to 'normal'.</summary>
        static Matrix4x4 Basis(Vector3 axis, Vector3 normal)
        {
            Vector3 y = Vector3.Normalize(normal - axis * Vector3.Dot(normal, axis)), z = Vector3.Cross(axis, y);
            return new Matrix4x4(axis.X, axis.Y, axis.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
        }
    }
}
