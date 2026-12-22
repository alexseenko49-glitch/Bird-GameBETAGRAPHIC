using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// Realistic builder: species with a BirdSpec.Head profile. Same parts, pivots and rig as the older parametric builder (BirdBuilder.cs), so
    /// animator, accessories, skins and gameplay do not care which one made a bird. Everything carries a BirdSurface id.
    /// </summary>
    public static partial class BirdBuilder
    {
        internal static int StableSeed(string id) { unchecked { int h = 17; foreach (char c in id ?? "bird") h = h * 31 + c; return h & 0xffff; } }

        static Vector4 Feathered(Vector4 c, float k, float id) { return new Vector4(F.Clamp01(c.X * k), F.Clamp01(c.Y * k), F.Clamp01(c.Z * k), id); }

        /// <summary>Feather colour towards its worn, paler margin.</summary>
        static Vector4 PaleEdge(Vector4 c, float amount)
        {
            return new Vector4(F.Clamp01(c.X * (1 + amount) + 0.07f * amount), F.Clamp01(c.Y * (1 + amount) + 0.055f * amount), F.Clamp01(c.Z * (1 + amount) + 0.04f * amount), c.W);
        }

        public static BirdModelData BuildReal(BirdSpec s, BirdPalette pal, BirdDetail q)
        {
            var bp = s.Body;
            var model = new BirdModelData { SpeciesId = s.Id, Spec = s, Lod = 0, Palette = pal, Realistic = true };
            int seed = StableSeed(s.Id);
            float layer = LayerUnitBase * F.Pow(F.Clamp(s.HalfSpan / 0.3f, 0.12f, 3f), 0.85f);

            // ---------------- body ----------------
            var body = new LoftShape { Z0 = -s.BodyLen * 0.5f, Z1 = s.BodyLen * 0.5f, Super = s.BodySuper, W = bp.HalfWidth.At, Ht = bp.Top.At, Hb = bp.Bottom.At, Cy = bp.Axis.At };
            var bodyMesh = new MeshData();
            MeshKit.Grid(bodyMesh, q.BodyU, q.BodyV, (u, v) => body.Eval(u, v), (u, v, p) =>
            {
                float phi = v * F.TwoPi;
                return Feathered(BodyTone(s, pal, u, F.Cos(phi), F.Sin(phi), p), 0.8f, BirdSurface.Plumage);
            }, new Vector2(-s.BodyLen / (bp.BreastFeather * 0.45f), 26f));
            int surfTris = bodyMesh.TriangleCount, surfVerts = bodyMesh.VertexCount;
            if (q.Cards) BodyPlumage(bodyMesh, s, pal, q, body, seed);
            Matrix4x4 post = Matrix4x4.CreateRotationX(-s.Posture);
            Vector3 hipLocal = new Vector3(s.HipX * s.BodyW, s.HipY * s.BodyBot, s.HipZ * s.BodyLen), hipRot = Vector3.Transform(hipLocal, post);
            Vector3 bodyPivot = new Vector3(0, s.HipHeight - hipRot.Y, -hipRot.Z);
            model.PosturePitch = s.Posture;
            model.Parts.Add(new BirdPart { Name = "body", Parent = -1, Pivot = bodyPivot, Mesh = bodyMesh, SurfaceTris = surfTris, SurfaceVerts = surfVerts });
            model.Body = body;

            // ---------------- neck ----------------
            Vector3 nb = s.NeckBase, ne = s.NeckBase + s.NeckEnd;
            var neckMesh = BuildNeck(s, pal, q, seed, out surfTris, out surfVerts);
            int neckIdx = model.Parts.Count;
            var neckPart = new BirdPart { Name = "neck", Parent = 0, Pivot = nb, Mesh = neckMesh, SurfaceTris = surfTris, SurfaceVerts = surfVerts };
            model.Parts.Add(neckPart);
            if (s.FlyNeckPath != null && s.NeckBend2.HasValue)
            {
                // neck variants: 0 standing .. last in flight; PivotVariants = where the head sits
                const int steps = 5; Vector3 a = s.NeckBend, b = s.NeckBend2.Value, c = s.NeckEnd; int st, sv;
                neckPart.MeshVariants = new MeshData[steps]; neckPart.PivotVariants = new Vector3[steps]; neckPart.MeshVariants[0] = neckMesh; neckPart.PivotVariants[0] = c;
                for (int i = 1; i < steps; i++)
                {
                    float f = (float)i / (steps - 1); s.NeckBend = Vector3.Lerp(a, s.FlyNeckPath[0], f); s.NeckBend2 = Vector3.Lerp(b, s.FlyNeckPath[1], f); s.NeckEnd = Vector3.Lerp(c, s.FlyNeckPath[2], f);
                    neckPart.MeshVariants[i] = BuildNeck(s, pal, q, seed, out st, out sv); neckPart.PivotVariants[i] = s.NeckEnd;
                }
                s.NeckBend = a; s.NeckBend2 = b; s.NeckEnd = c;
            }

            // ---------------- head and bill ----------------
            var hd = BirdHeadBuilder.Build(s, pal, q);
            int headIdx = model.Parts.Count;
            model.Parts.Add(new BirdPart { Name = "head", Parent = neckIdx, Pivot = ne - nb, Mesh = hd.Head, SurfaceTris = hd.SurfaceTris, SurfaceVerts = hd.SurfaceVerts });
            model.Parts.Add(new BirdPart { Name = "beak", Parent = headIdx, Pivot = hd.BillPivot, Mesh = hd.Upper });
            model.Parts.Add(new BirdPart { Name = "beak_lower", Parent = headIdx, Pivot = hd.LowerPivot, Mesh = hd.Lower });

            // ---------------- tail ----------------
            Vector3 tailPivot = new Vector3(0, body.Cy(0.1f) + body.Ht(0.1f) * 0.1f, body.Z0 + s.BodyLen * 0.09f);
            model.Parts.Add(new BirdPart { Name = "tail", Parent = 0, Pivot = tailPivot, Mesh = BuildTailReal(s, pal, q, layer, seed) });

            // ---------------- wings ----------------
            Vector3 shoulder = new Vector3(s.ShoulderX * s.BodyW, s.ShoulderY * s.BodyTop, s.ShoulderZ * s.BodyLen);
            const int levels = BirdDetail.FoldLevels;
            var innerL = new MeshData[levels]; var tipL = new MeshData[levels]; var innerR = new MeshData[levels]; var tipR = new MeshData[levels];
            var wristL = new Vector3[levels]; var wristR = new Vector3[levels]; var foldVals = new float[levels];
            for (int i = 0; i < levels; i++)
            {
                foldVals[i] = (float)i / (levels - 1);
                BuildWingReal(s, pal, q, body, shoulder, foldVals[i], layer, seed, out innerL[i], out tipL[i], out wristL[i]);
                innerR[i] = MeshKit.MirrorX(innerL[i]); tipR[i] = MeshKit.MirrorX(tipL[i]); wristR[i] = new Vector3(-wristL[i].X, wristL[i].Y, wristL[i].Z);
            }
            int rest = levels - 1, wl = model.Parts.Count;
            model.Parts.Add(new BirdPart { Name = "wing_l", Parent = 0, Pivot = shoulder, Mesh = innerL[rest], MeshVariants = innerL });
            model.Parts.Add(new BirdPart { Name = "wing_l_tip", Parent = wl, Pivot = wristL[rest], Mesh = tipL[rest], MeshVariants = tipL, PivotVariants = wristL });
            int wr = model.Parts.Count;
            model.Parts.Add(new BirdPart { Name = "wing_r", Parent = 0, Pivot = new Vector3(-shoulder.X, shoulder.Y, shoulder.Z), Mesh = innerR[rest], MeshVariants = innerR });
            model.Parts.Add(new BirdPart { Name = "wing_r_tip", Parent = wr, Pivot = wristR[rest], Mesh = tipR[rest], MeshVariants = tipR, PivotVariants = wristR });
            model.FoldLevels = foldVals;

            BuildLegsReal(model, s, pal, q, hipLocal, post, bodyPivot, seed);
            if (s.Finish != null) s.Finish(model, pal, q);

            // ---------------- metrics ----------------
            var an = hd.Anchors;
            Vector3 nc = s.NeckBend;
            an.NeckMid = 0.5f * nc + 0.25f * s.NeckEnd;
            an.NeckRadius = bp.NeckRadius.At(0.5f) * 1.12f;
            an.NeckDir = Vector3.Normalize(s.NeckEnd - nc * 0.5f);
            if (s.NeckBend2.HasValue)
            {
                // S-shaped neck: the middle of the real curve, so scarves sit on it
                Func<float, Vector3> way = t => 3 * (1 - t) * (1 - t) * t * s.NeckBend + 3 * (1 - t) * t * t * s.NeckBend2.Value + t * t * t * s.NeckEnd;
                an.NeckMid = way(0.55f); an.NeckDir = Vector3.Normalize(way(0.60f) - way(0.50f)); an.NeckRadius = bp.NeckRadius.At(0.55f) * bp.NeckOval * 1.12f;
            }
            an.ChestFront = body.Eval(0.86f, 0.5f);
            model.Anchors = an;
            float reach = 0;
            foreach (var p in innerL[0].Positions) reach = Math.Max(reach, p.X);
            foreach (var p in tipL[0].Positions) reach = Math.Max(reach, p.X + wristL[0].X);
            model.Wingspan = 2 * (shoulder.X + reach);
            model.DisplayScale = s.DisplayScale; model.FlapFrequency = s.FlapHz; model.CanFly = s.CanFly;
            ComputeExtents(model);
            return model;
        }

        // ------------------------------------------------------------------ body and neck

        /// <summary>Body colour including the tail coverts at the rear end.</summary>
        static Vector4 BodyTone(BirdSpec s, BirdPalette pal, float t, float up, float side, Vector3 p)
        {
            var c = s.BodyColor(pal, t, up, side, p);
            var tc = pal[up > 0 ? s.Body.UpperTailCovert : s.Body.UnderTailCovert];
            return F.Mix(c, tc, F.Smooth(0.155f, 0.115f, t));
        }

        static void BodyPlumage(MeshData m, BirdSpec s, BirdPalette pal, BirdDetail q, LoftShape body, int seed)
        {
            var bp = s.Body;
            CardStyleFn style = (float u, float v, Vector3 p, Vector3 n, float rnd, out CardStyle st) =>
            {
                st = new CardStyle();
                float phi = v * F.TwoPi, up = F.Cos(phi);
                float lenTop = bp.BackFeather, lenBot = F.Lerp(bp.BellyFeather, bp.BreastFeather, F.Smooth(0.4f, 0.8f, u));
                float len = F.Lerp(lenBot, lenTop, F.Smooth(-0.2f, 0.5f, up));
                len *= F.Lerp(1f, 0.62f, F.Smooth(0.74f, 0.92f, u));                                        // small feathers where the hackles begin
                len *= 1f + 0.35f * F.Smooth(0.3f, 0.6f, up) * F.Smooth(0.85f, 0.6f, up) * F.Smooth(0.75f, 0.6f, u); // under the folded wing
                len = F.Lerp(len, bp.TailCovert, F.Smooth(0.16f, 0.1f, u));
                st.Len = len; st.Width = len * bp.FeatherAspect;
                st.Lift = bp.Lift * (up < -0.3f ? 1.35f : 1f) * F.Lerp(0.2f, 1f, F.Smooth(0.1f, 0.3f, u));
                st.Taper = 0.78f; st.Twist = 0.20f; st.Roll = 0.25f;
                st.Flow = new Vector3(0, 0.05f, -1f);
                // the edge of the white tail coverts is ragged, feather by feather
                Vector4 c = BodyTone(s, pal, F.Clamp01(u + (rnd - 0.5f) * 0.05f), up, F.Sin(phi), p);
                float tone = 0.88f + 0.24f * F.Hash(seed, (int)(p.X * 9000), (int)(p.Z * 9000));
                st.Base = F.Mul(c, 0.85f * tone); st.Tip = F.Mul(c, tone); st.Edge = PaleEdge(st.Tip, bp.EdgeLight * (0.5f + rnd)); st.Edge.W = 1;
                if (bp.Mark != null) bp.Mark(ref st, u, up, rnd);
                if (q.BodyCards > 2.5f) { st.Band = false; st.Lift *= 1f - 0.85f * bp.MidSleek; st.Roll *= 1f - bp.MidSleek; st.Twist *= 1f - 0.5f * bp.MidSleek; } // middle distance
                return true;
            };
            FeatherCards.Scatter(m, (u, v) => body.Eval(u, v), 0.975f, 0.19f, 0.12f, 0.996f, style, q.BodyCards * (q.BodyCards > 2.5f ? 1f - 0.2f * bp.MidSleek : 1f), 0.40f, 0.60f, q.BodyCards > 2.5f && bp.MidSleek > 0 ? 2 : q.ContourSegs, seed);
        }

        /// <summary>Plumage cape between head and shoulders, neck-local; u 0 under the head feathers .. 1 on the shoulders, v 0 back .. 0.5 throat.</summary>
        static Vector3 CowlPoint(BirdSpec s, float u, float v)
        {
            var bp = s.Body; var h = s.Head;
            float a = v * F.TwoPi, c = F.Cos(a), sn = F.Sin(a);
            Vector3 back = bp.Cowl[0], side = bp.Cowl[1], front = bp.Cowl[2], end = c >= 0 ? back : front;
            float k = F.Abs(c);
            Vector3 top = h.ToPart(new Vector3(side.X * sn, F.Lerp(side.Y, end.Y, k * k * (1.6f - 0.6f * k)), F.Lerp(side.Z, end.Z, k))) + s.NeckEnd;
            // the lower ring lies on the body as it stands
            float ts = bp.ShoulderT; const float over = 1.05f;
            Vector3 bot = new Vector3(bp.HalfWidth.At(ts) * sn * over, bp.Axis.At(ts) + (c >= 0 ? bp.Top.At(ts) : bp.Bottom.At(ts)) * c * over, (ts - 0.5f) * s.BodyLen) - s.NeckBase;
            bot = Vector3.Transform(bot, Matrix4x4.CreateRotationX(-s.Posture));
            // leaves the head in a slope and arrives along the body, so the last feathers lie on breast and back
            Vector3 mid = bot + new Vector3(0, F.Sin(s.Posture), F.Cos(s.Posture)) * ((c > 0 ? 0.5f - 0.28f * c : 0.5f) * Vector3.Distance(top, bot));
            return (1 - u) * (1 - u) * top + 2 * u * (1 - u) * mid + u * u * bot;
        }

        static MeshData BuildNeck(BirdSpec s, BirdPalette pal, BirdDetail q, int seed, out int surfTris, out int surfVerts)
        {
            var bp = s.Body; var m = new MeshData();
            Vector3 b1 = s.NeckBend, b2 = s.NeckBend2 ?? (s.NeckBend + s.NeckEnd) * 0.5f, e = s.NeckEnd;
            if (!s.NeckBend2.HasValue) { b2 = s.NeckBend + (s.NeckEnd - s.NeckBend) / 3f; b1 = s.NeckBend * (2f / 3f); }
            Func<float, Vector3> path = t => 3 * (1 - t) * (1 - t) * t * b1 + 3 * (1 - t) * t * t * b2 + t * t * t * e;
            bool sNeck = s.NeckBend2.HasValue;
            float nl0 = s.NeckEnd.Length(), inside = Math.Min(0.35f, 1.4f * bp.NeckRadius.At(0) / Math.Max(1e-4f, nl0));
            if (sNeck) { nl0 = 0; Vector3 a0 = Vector3.Zero; for (int i = 1; i <= 12; i++) { Vector3 a1 = path(i / 12f); nl0 += Vector3.Distance(a0, a1); a0 = a1; } inside = Math.Min(inside, 1.4f * bp.NeckRadius.At(0) / nl0); }
            int nu = Math.Max(q.NeckU, Math.Min(q.NeckU * 4, (int)(nl0 / Math.Max(1e-4f, bp.NeckRadius.At(0.5f)) * q.NeckU * 0.45f)));
            // u: 0 at the head joint, grows towards the body (feather flow); the tube continues straight into the body
            bool cowl = bp.Cowl != null;
            if (cowl) { inside = 0; nu = Math.Max(5, q.NeckU + 2); }
            SurfaceFn P = (u, v) =>
            {
                if (cowl) return CowlPoint(s, u, v);
                float t = 1f - u * (1f + inside);
                float tc = F.Clamp(t, 0.001f, 0.999f);
                Vector3 c = path(tc), tan = Vector3.Normalize(path(Math.Min(1, tc + 0.02f)) - path(Math.Max(0, tc - 0.02f)));
                if (t < 0) c = path(0) + tan * t * nl0;
                Vector3 side = Vector3.UnitX, up = Vector3.Normalize(Vector3.Cross(tan, side)); // turns with the neck: dorsal stays dorsal in an S
                float a = v * F.TwoPi, r = bp.NeckRadius.At(tc);
                return c + side * F.Sin(a) * r + up * F.Cos(a) * r * bp.NeckOval;
            };
            var nf = s.NeckColorHD ?? s.NeckColor;
            Func<float, float, Vector3, Vector4> colAt = (u, v, p) =>
            {
                float a = v * F.TwoPi, t = 1f - u * (1f + inside);
                return nf(pal, F.Clamp01(t), F.Cos(a), F.Sin(a), p);
            };
            float len = nl0 * (1 + inside);
            MeshKit.Grid(m, nu + 1, q.NeckV, P, (u, v, p) => Feathered(colAt(u, v, p), 0.62f, BirdSurface.Plumage), new Vector2(len / (bp.HackleBase * 0.35f), 22f));
            // close the head end inside the skull
            int c0 = m.AddVertex(s.NeckEnd * 1.02f, Vector3.Normalize(s.NeckEnd), Vector2.Zero, m.Colors[0]);
            for (int j = 0; j < q.NeckV; j++) m.AddTriangle(c0, j, j + 1);
            surfTris = m.TriangleCount; surfVerts = m.VertexCount;
            if (!q.Cards) return m;
            CardStyleFn style = (float u, float v, Vector3 p, Vector3 n, float rnd, out CardStyle st) =>
            {
                st = new CardStyle();
                float t = 1f - u * (1f + inside);
                st.Len = F.Lerp(bp.HackleBase, bp.HackleHead, F.Smooth(0.2f, 1f, t)) * (t < bp.HackleEnd + 0.25f ? 0.7f + 0.65f * rnd : 1f);
                float nape = F.Smooth(0.2f, 0.9f, F.Cos(v * F.TwoPi)) * F.Smooth(0.75f, 0.35f, t); // the lower nape lies flat on the back
                st.Len *= 1f - 0.30f * nape;
                st.Width = st.Len * bp.HackleAspect;
                st.Lift = bp.HackleLift * (1f - 0.75f * nape); st.Taper = 0.5f; st.Twist = 0.24f; st.Roll = 0.55f;
                if (cowl)
                {
                    st.Len = F.Lerp(bp.HackleHead, bp.HackleBase, F.Smooth(0f, 0.7f, u)) * (0.8f + 0.5f * rnd); st.Width = st.Len * bp.HackleAspect; st.Lift = bp.HackleLift; st.Taper = 0.6f; st.Supple = true;
                }
                st.Flow = cowl ? CowlPoint(s, Math.Min(1f, u + 0.06f), v) - CowlPoint(s, Math.Max(0f, u - 0.06f), v) : sNeck ? path(F.Clamp(t - 0.04f, 0, 0.96f)) - path(F.Clamp(t + 0.04f, 0.04f, 1f)) : -s.NeckEnd;
                Vector4 c = colAt(u, v, p);
                st.Base = F.Mul(c, 0.72f); st.Tip = c;
                if (bp.Mark != null) bp.Mark(ref st, cowl ? 0.8f : 0.9f, F.Cos(v * F.TwoPi), rnd);
                st.Band &= q.BodyCards < 2.5f;
                if (q.BodyCards > 2.5f) { st.Lift *= 1f - 0.85f * bp.MidSleek; st.Roll *= 1f - bp.MidSleek; }
                return true;
            };
            FeatherCards.Scatter(m, P, 0.0f, (1f - bp.HackleEnd) / (1f + inside), 0f, 0.98f, style, q.FaceCards, 0.27f, 0.5f, q.HackleSegs, seed + 3);
            return m;
        }

        // ------------------------------------------------------------------ flight feathers and coverts

        sealed class CardBuf
        {
            public readonly MeshData Mesh = new MeshData();
            /// <summary>Offset along the wing normal, and how much of the smooth wing normal the vertex takes (contour 0.6, flight 0.15).</summary>
            public readonly List<float> Layer = new List<float>(), Soft = new List<float>();
        }

        /// <summary>One flight feather or covert as an alpha-cut card with a cambered vane.</summary>
        static void QuillCard(CardBuf fb, BirdSpec s, BirdPalette pal, FeatherInfo info, Vector3 basePos, Vector3 dir, Vector3 side, Vector3 nrm, float len, float width,
                              int segs, int cols, float layerN, float camber, float droop, float notch, float taper, float softN, float pale, float[] bands)
        {
            var m = fb.Mesh;
            float[] us = MeshKit.Samples(Math.Max(1, segs), bands);
            if (us.Length == 2) pale *= 0.3f; // one segment: the margin colour would run over the whole feather
            float tone = info.Group == FeatherGroup.Tail ? 0.97f + 0.05f * F.Hash(info.Seed, info.Index, 3) : 0.84f + 0.30f * F.Hash(info.Seed, info.Index * 31 + (int)(len * 9000f), (int)info.Group);
            int barb = (int)(F.Hash(info.Seed + 5, info.Index, (int)info.Group) * 97f), prev = -1;
            for (int i = 0; i < us.Length; i++)
            {
                float u = us[i], w = width * 0.5f * F.Lerp(0.75f, 1f, F.Smooth(0f, 0.3f, u)) * F.Lerp(1f, taper, F.Smooth(0.6f, 1f, u));
                if (notch > 0) w *= F.Lerp(1f, 1f - 0.40f * notch, F.Smooth(0.42f, 0.62f, u));
                int first = m.VertexCount;
                for (int k = 0; k <= cols; k++)
                {
                    float sv = (float)k / cols * 2 - 1;
                    float vane = sv < 0 ? 0.8f : 1.2f;
                    float lift = camber * w * (1 - sv * sv) - droop * len * u * u;
                    Vector3 p = basePos + dir * (u * len) + side * (w * vane * sv) + nrm * lift;
                    Vector4 c = F.Mul(s.FeatherColor(pal, info, u, sv), tone);
                    c = F.Mul(PaleEdge(c, pale * F.Smooth(0.7f, 1f, u)), F.Lerp(0.85f, 1f, F.Smooth(0f, 0.4f, u)));
                    c.W = BirdSurface.Feather;
                    m.AddVertex(p, nrm, new Vector2(u, barb + 0.002f + 0.996f * k / cols), c);
                    fb.Layer.Add(layerN + lift * 0.5f); fb.Soft.Add(softN);
                }
                if (prev >= 0)
                    for (int k = 0; k < cols; k++) { m.AddTriangle(prev + k, first + k, first + k + 1); m.AddTriangle(prev + k, first + k + 1, prev + k + 1); }
                prev = first;
            }
        }

        /// <summary>
        /// Left wing at a fold level (0 spread .. 1 folded): humerus, forearm and hand in a plane that turns from horizontal to upright; flight
        /// feathers hang on the bones, coverts in rows over their bases, and the folded wing is laid onto the body.
        /// </summary>
        static void BuildWingReal(BirdSpec s, BirdPalette pal, BirdDetail q, LoftShape body, Vector3 shoulder, float fold, float layer, int seed,
                                  out MeshData inner, out MeshData tip, out Vector3 wrist3)
        {
            var bp = s.Body;
            float span = Math.Max(0.01f, s.HalfSpan - shoulder.X), A = span * s.ArmFrac, h = A * 0.42f, f = A * 0.58f;
            float hand = Math.Max(span * 0.12f, span - A - s.PrimaryLen * 0.93f), g = F.Smooth(0f, 1f, fold), gs = F.Smooth(0f, 0.85f, fold);
            float aH = F.Lerp(6f, 80f, g), aF = F.Lerp(-14f, -104f, g), aK = F.Lerp(12f, 86f, F.Smooth(0f, 0.8f, fold));
            Vector2 S0 = Vector2.Zero, E = S0 + h * Dir2(aH), W = E + f * Dir2(aF), T = W + hand * Dir2(aK);
            float rho = (82f + 8f * s.WingDroop) * F.Deg * F.Smooth(0.45f, 1f, fold) + s.WingDroop * 25f * F.Deg;
            Vector3 Sv = new Vector3(F.Cos(rho), -F.Sin(rho), 0), Cv = Vector3.UnitZ, Nv = new Vector3(F.Sin(rho), F.Cos(rho), 0);
            Func<Vector2, float, Vector3> to3 = (p, n) => Sv * p.X + Cv * p.Y + Nv * n;
            var arm = new CardBuf(); var tipB = new CardBuf();
            float Ls = s.Chord * 0.7f;
            int ns = Math.Max(4, (int)Math.Round(s.Secondaries * q.FlightCount)), np = Math.Max(6, (int)Math.Round(s.Primaries * Math.Max(0.8f, q.FlightCount)));
            Func<FeatherGroup, float[]> bands = gr => s.FeatherBands != null && q.FlightSegs > 2 ? s.FeatherBands(gr) : null;
            void put(CardBuf buf, FeatherGroup gr, int idx, int cnt, float fr, Vector2 b2, float ang, float len, float wid, int segs, float n, float camber, float droop, float notch, float taper, float soft, float pale)
            {
                Vector2 d2 = Dir2(ang);
                var info = new FeatherInfo { Group = gr, Index = idx, Count = cnt, Frac = fr, Seed = seed };
                QuillCard(buf, s, pal, info, to3(b2, n), to3(d2, 0), to3(new Vector2(-d2.Y, d2.X), 0), Nv, len, wid, segs, q.FlightCols, n, camber, droop, notch, taper, soft, pale, segs > 1 ? bands(gr) : null);
            }
            float fsec = bp.FoldedSecondary;

            for (int i = 0; i < ns; i++)
            {
                float fr = (float)i / (ns - 1), ang = F.Lerp(F.Lerp(97f, 82f, fr), F.Lerp(fsec + 4f, fsec - 8f, fr), g);
                float len = Ls * (1.0f + 0.10f * F.Sin(fr * F.Pi) - 0.05f * fr) * (0.97f + 0.06f * F.Hash(seed, i, 4));
                put(arm, FeatherGroup.Secondary, i, ns, fr, Vector2.Lerp(E, W, (i + 0.5f) / ns), ang, len, Math.Max(f / ns * 2.6f, len * 0.24f), q.FlightSegs, -layer * 0.12f * i, 0.10f, 0.04f * (1 - g), 0f, 0.95f, 0.2f, 0.25f);
            }
            int nt = q.FlightCount >= 1f ? 6 : 4;
            for (int i = 0; i < nt; i++)
            {
                float fr = (float)i / (nt - 1), ang = F.Lerp(F.Lerp(98f, 104f, fr), F.Lerp(fsec + 6f, fsec + 14f, fr), g), len = Ls * (0.99f - 0.14f * fr);
                put(arm, FeatherGroup.Tertial, i, nt, fr, Vector2.Lerp(E, E * -0.12f, fr), ang, len, len * 0.34f, Math.Max(1, q.FlightSegs - 1), layer * (0.15f + 0.12f * i), 0.10f, 0.02f, 0f, 0.95f, 0.3f, 0.3f);
            }
            for (int j = 0; j < np; j++)
            {
                float fr = (float)j / (np - 1), sa = F.Lerp(82f, 8f + 8f * s.TipRound, F.Pow(fr, 0.82f));
                float ang = F.Lerp(sa, F.Lerp(80f, 87f, fr), gs);
                float lf = F.Lerp(Ls * 1.02f / s.PrimaryLen, 1f, F.Smooth(0f, 0.65f, fr)) * (1f - s.TipRound * 0.24f * F.Smooth(0.72f, 1f, fr));
                float len = s.PrimaryLen * lf, notch = s.Fingers * F.Smooth(0.35f, 0.6f, fr);
                put(tipB, FeatherGroup.Primary, j, np, fr, Vector2.Lerp(W, T, 0.06f + 0.92f * fr), ang, len, len * F.Lerp(0.30f, 0.195f, fr) * bp.FlightWidth, q.FlightSegs, -layer * (0.12f * ns + 0.1f + 0.12f * j), 0.08f,
                    0.05f * (1 - g) * (0.4f + fr) - 0.03f * notch * (1 - g), notch, 0.8f, 0.15f, 0.1f);
            }

            // ---- coverts: rows over the bases of the flight feathers, from the greater coverts up to the small scales on the leading edge
            int rows = q.CovertRows;
            float cs = q.CovertCards, armLen = h + f;
            for (int r = 0; r < rows; r++)
            {
                float fr = rows == 1 ? 0 : (float)r / (rows - 1);          // 0 greater coverts .. 1 marginal coverts
                float len = Ls * F.Lerp(0.42f, 0.15f, F.Pow(fr, 0.75f)) * (r == 0 ? 1f : Math.Min(1.35f, 0.75f + 0.25f * cs)) * Math.Max(1f, 4f / rows);
                float off = Ls * F.Lerp(0.03f, 0.40f, fr) * F.Lerp(1f, 0.62f, g);
                float wid = len * F.Lerp(0.42f, 0.70f, fr) * Math.Max(1f, cs * 0.9f);
                int n = Math.Max(5, (int)(armLen / (wid * 0.52f)));
                var gr = r == 0 ? FeatherGroup.GreaterCovert : FeatherGroup.MedianCovert;
                for (int i = 0; i < n; i++)
                {
                    float x = (i + 0.5f * (r & 1) + 0.25f + 0.4f * (F.Hash(seed, r, i) - 0.5f)) / n, d = x * armLen;
                    if (x > 1f) continue;
                    Vector2 b2 = d < h ? Vector2.Lerp(S0, E, d / h) : Vector2.Lerp(E, W, (d - h) / f);
                    float ang = F.Lerp(F.Lerp(104f, 84f, x), F.Lerp(fsec + 12f, fsec - 6f, x), g) + 18f * (F.Hash(seed + 1, r, i) - 0.5f);
                    b2 -= Dir2(ang) * (off + len * 0.35f * (F.Hash(seed + 6, r, i) - 0.5f));
                    if (g > 0.5f && d < h) b2.X = F.Lerp(b2.X, Math.Max(b2.X, 0f), g);
                    put(arm, gr, i, n, x, b2, ang, len * (0.88f + 0.24f * F.Hash(seed + 2, r, i)), wid, fr < 0.4f && q.FlightSegs > 2 ? 2 : 1, layer * (0.45f + 2.3f * F.Pow(fr, 0.8f) - 0.25f * x), 0.12f, 0.03f, 0f, 0.9f, 0.55f, bp.EdgeLight * (0.8f + 0.5f * F.Hash(seed + 3, r, i)));
                }
            }
            // primary coverts and the scales on the hand
            int hr = Math.Max(1, rows - 2);
            for (int r = 0; r < hr; r++)
            {
                float fr = hr == 1 ? 0 : (float)r / (hr - 1), len = s.PrimaryLen * F.Lerp(0.34f, 0.13f, fr), wid = len * F.Lerp(0.30f, 0.6f, fr) * Math.Max(1f, cs * 0.9f);
                int n = Math.Max(4, (int)((hand + wid) / (wid * 0.5f)));
                for (int j = 0; j < n; j++)
                {
                    float x = (j + 0.25f) / n, ang = F.Lerp(F.Lerp(82f, 26f, x), 85f, gs) + 6f * (F.Hash(seed + 4, r, j) - 0.5f);
                    Vector2 b2 = Vector2.Lerp(W, T, x * 0.95f) - Dir2(ang) * (Ls * 0.22f * fr * F.Lerp(1f, 0.6f, g));
                    put(tipB, r == 0 ? FeatherGroup.PrimaryCovert : FeatherGroup.MedianCovert, j, n, x, b2, ang, len * (0.9f + 0.2f * F.Hash(seed, r, j)), wid, 1, layer * (0.4f + 1.3f * fr - 0.2f * x), 0.12f, 0.02f, 0f, 0.85f, 0.5f, bp.EdgeLight * 0.7f);
                }
            }

            // ---- the arm itself: a thin aerofoil under the coverts
            float pc = Ls * 0.60f * F.Lerp(1f, 0.55f, g), pt = s.Chord * 0.075f * F.Lerp(1f, 0.6f, g);
            int cols = Math.Max(6, q.BodyV - 4);
            if (fold < 0.999f) ArmPanel(arm, s, pal, Vector2.Lerp(S0, W, F.Lerp(-0.04f, 0.1f, g)), W, pc, pc * F.Lerp(0.72f, 0.4f, g), pt, to3, Math.Max(3, q.BodyU / 2), cols, layer);
            if (fold < 0.999f) ArmPanel(tipB, s, pal, W, Vector2.Lerp(W, T, 0.9f), pc * F.Lerp(0.62f, 0.35f, g), pc * 0.14f, pt * 0.75f, to3, Math.Max(2, q.BodyU / 4), cols, layer);

            // ---- lay the folded wing on the body
            float wrap = F.Smooth(0.6f, 1f, fold);
            Vector3 wrist = to3(W, 0);
            MeshKit.RecalcNormals(arm.Mesh); MeshKit.RecalcNormals(tipB.Mesh);
            if (wrap > 0)
            {
                WrapReal(arm, body, shoulder, Sv, wrap, s, layer); WrapReal(tipB, body, shoulder, Sv, wrap, s, layer);
                Vector3 wn, wq = OnFlank(body, shoulder, Vector3.Dot(wrist, Sv), shoulder.Z + wrist.Z, s, out wn);
                wrist = Vector3.Lerp(wrist, wq - shoulder, wrap);
                MeshKit.RecalcNormals(arm.Mesh); MeshKit.RecalcNormals(tipB.Mesh);
            }
            SoftenNormals(arm, body, shoulder, Sv, Nv, wrap, s); SoftenNormals(tipB, body, shoulder, Sv, Nv, wrap, s);
            inner = arm.Mesh;
            tip = new MeshData();
            tip.Append(tipB.Mesh, Matrix4x4.CreateTranslation(-wrist));
            wrist3 = wrist;
        }

        /// <summary>
        /// Lays the folded wing on the body: distance down the wing plane becomes distance around the body section (so the upper edge lies on the
        /// back instead of standing up like a plate), and past the flank the feathers hang straight down. Behind the body the wing tips converge
        /// over the tail.
        /// </summary>
        static void WrapReal(CardBuf fb, LoftShape body, Vector3 shoulder, Vector3 Sv, float w, BirdSpec s, float layer)
        {
            var m = fb.Mesh;
            for (int i = 0; i < m.VertexCount; i++)
            {
                Vector3 p = m.Positions[i], b = p + shoulder;
                Vector3 n; Vector3 q = OnFlank(body, shoulder, Vector3.Dot(p, Sv), b.Z, s, out n);
                q += n * (layer * 0.9f + (fb.Layer[i] + layer * 1.8f) * 0.62f);
                m.Positions[i] = Vector3.Lerp(b, q, w) - shoulder;
            }
        }

        static Vector3 OnFlank(LoftShape body, Vector3 shoulder, float down, float z, BirdSpec s, out Vector3 n)
        {
            const float start = 0.18f, hang = 0.31f; // fraction of the full circle from the top: shoulder line, and where the wing leaves the flank
            float len = body.Z1 - body.Z0, zc = Math.Max(z, body.Z0 + len * 0.22f), t = F.Clamp((zc - body.Z0) / len, 0.05f, s.Body.Cowl != null ? 0.68f : 0.93f);
            float shrink = F.Lerp(1f, 0.55f, F.Smooth(body.Z0 + len * 0.25f, body.Z0 - s.BodyLen * 0.45f, z));
            float around = F.Pi * (body.W(t) + (body.Ht(t) + body.Hb(t)) * 0.5f), v = Math.Max(F.Lerp(0.035f, 0.11f, F.Smooth(0.6f, 0.85f, t)), start + down * 1.1f / around);
            // the front edge of the wing stops at the shoulder of the breast, it does not reach forward beside the neck
            float zl = body.Z0 + len * (s.Body.Cowl != null ? 0.66f : 0.80f); if (z > zl) z = zl + (z - zl) * 0.25f;
            Vector3 q = body.Eval(t, Math.Min(v, hang)), a = body.Eval(t, Math.Min(v, hang) + 0.01f), c = body.Eval(t, Math.Min(v, hang) - 0.01f);
            Vector3 d = Vector3.Normalize(a - c);
            if (v > hang) { d = Vector3.Normalize(new Vector3(-0.06f, -1f, 0)); q += d * (v - hang) * around; }
            q.X *= shrink; q.Z = z;
            // the back slopes down to the tail: keep the tips riding on it
            if (z < zc) q.Y += (z - zc) * s.Body.WingTipSink;
            n = Vector3.Normalize(new Vector3(-d.Y, d.X, 0)); if (n.X < 0) n = -n;
            return q;
        }

        /// <summary>Coverts take most of the smooth normal of the wing, flight feathers keep their own.</summary>
        static void SoftenNormals(CardBuf fb, LoftShape body, Vector3 shoulder, Vector3 Sv, Vector3 Nv, float wrap, BirdSpec s)
        {
            var m = fb.Mesh;
            for (int i = 0; i < m.VertexCount; i++)
            {
                Vector3 n = m.Normals[i], smooth = Nv;
                if (wrap > 0)
                {
                    Vector3 bn, b = m.Positions[i] + shoulder;
                    OnFlank(body, shoulder, Vector3.Dot(m.Positions[i], Sv), b.Z, s, out bn);
                    smooth = Vector3.Normalize(Vector3.Lerp(Nv, bn, wrap));
                }
                if (fb.Soft[i] < 0) continue; // the arm keeps its own closed surface
                if (Vector3.Dot(n, smooth) < 0) n = -n;
                m.Normals[i] = Vector3.Normalize(Vector3.Lerp(n, smooth, fb.Soft[i]));
            }
        }

        static void ArmPanel(CardBuf fb, BirdSpec s, BirdPalette pal, Vector2 a, Vector2 b, float chordA, float chordB, float thick, Func<Vector2, float, Vector3> to3, int nu, int nv, float layer)
        {
            Vector2 seg = b - a; float sl = seg.Length(); if (sl < 1e-5f) return;
            Vector2 along = seg / sl, back = new Vector2(along.Y, -along.X); if (back.Y > 0) back = -back;
            back = Vector2.Normalize(Vector2.Lerp(back, new Vector2(0, -1), 0.5f));
            int start = fb.Mesh.VertexCount;
            var info = new FeatherInfo { Group = FeatherGroup.MedianCovert, Index = -1, Count = 1, Seed = -1 };
            MeshKit.Grid(fb.Mesh, nu, nv, (u, v) =>
            {
                float taper = F.Lerp(0.75f, 1f, F.Smooth(0f, 0.15f, u)) * F.Lerp(1f, 0.5f, F.Smooth(0.8f, 1f, u)), chord = F.Lerp(chordA, chordB, u) * taper;
                float xi = (1 - F.Cos(v * F.TwoPi)) * 0.5f, side = F.Sin(v * F.TwoPi) >= 0 ? 0.12f : -0.8f; // nearly flat on top: the coverts give the upper side its shape
                return to3(a + seg * u - back * chord * 0.30f + back * chord * xi, layer * 0.2f + thick * taper * F.Sqrt(xi) * (1 - xi) * 2.2f * side);
            }, (u, v, p) =>
            {
                float xi = (1 - F.Cos(v * F.TwoPi)) * 0.5f;
                var c = s.FeatherColor(pal, info, 0.3f + 0.6f * xi, 0);
                if (F.Sin(v * F.TwoPi) < 0) c = F.Mix(c, pal["underwing"], 0.5f);
                return Feathered(c, 0.85f, BirdSurface.Plumage);
            }, new Vector2(sl / (s.Chord * 0.05f), 8f), true, false);
            for (int i = start; i < fb.Mesh.VertexCount; i++) { fb.Layer.Add(layer * 0.4f); fb.Soft.Add(-1f); }
        }

        // ------------------------------------------------------------------ tail

        /// <summary>Tail fan, origin at the tail root.</summary>
        static MeshData BuildTailReal(BirdSpec s, BirdPalette pal, BirdDetail q, float layer, int seed)
        {
            var fb = new CardBuf();
            int n = Math.Max(6, (int)Math.Round(s.TailCount * q.FlightCount));
            float droop = s.TailDroop;
            float[] bands = s.FeatherBands != null ? s.FeatherBands(FeatherGroup.Tail) : null;
            for (int i = 0; i < n; i++)
            {
                float x = (float)i / (n - 1) * 2 - 1, ax = F.Abs(x), ang = x * s.TailSpread * 0.5f;
                droop = s.TailDroop + 0.07f * ax * ax; // shallow roof: the outer feathers hang lower
                Vector3 dir = new Vector3(F.Sin(ang) * F.Cos(droop), -F.Sin(droop), -F.Cos(ang) * F.Cos(droop));
                Vector3 side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, dir)); side = Vector3.Normalize(side - Vector3.UnitY * 0.14f * x / Math.Max(0.1f, s.TailSpread * 0.5f) * Math.Sign(side.X));
                Vector3 nrm = Vector3.Normalize(Vector3.Cross(dir, side));
                if (nrm.Y < 0) nrm = -nrm;
                float len = s.TailShape >= 0 ? s.TailLen * (1f - s.TailShape * F.Pow(ax, 1.6f)) : s.TailLen * (1f + s.TailShape * (1 - F.Pow(ax, 1.4f)));
                if (s.Body.TailLength != null) len = s.TailLen * s.Body.TailLength(x);
                len *= 0.98f + 0.04f * F.Hash(seed, i, 7);
                float off = layer * (0.9f - 1.5f * ax) - layer * 0.03f * i;
                var info = new FeatherInfo { Group = FeatherGroup.Tail, Index = i, Count = n, Frac = ax, Seed = seed };
                QuillCard(fb, s, pal, info, new Vector3(x * s.TailW * 0.5f, off, 0), dir, x < 0 ? -side : side, nrm, len, Math.Max(s.TailW, len * 0.13f) * (12f / n), q.FlightSegs, q.FlightCols, off, 0.06f, 0.02f, 0f, 1f, 0.45f, 0.02f, bands);
            }
            // upper and under tail coverts: soft feathers that hide the root of the tail
            int nc = q.Cards ? 9 : 4;
            for (int side = 1; side >= -1; side -= 2)
                for (int i = 0; i < nc; i++)
                {
                    float x = (float)i / (nc - 1) * 2 - 1, len = s.Body.TailCovert * (1.35f - 0.35f * x * x) * (0.9f + 0.2f * F.Hash(seed, i, side + 5));
                    Vector3 dir = Vector3.Normalize(new Vector3(x * 0.30f, -0.05f * side - 0.03f, -1f)), sd = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, dir)), nrm = Vector3.UnitY * side;
                    var c = pal[side > 0 ? s.Body.UpperTailCovert : s.Body.UnderTailCovert];
                    var info = new FeatherInfo { Group = FeatherGroup.Plume, Index = i, Count = nc, Frac = F.Abs(x), Seed = seed + side };
                    int from = fb.Mesh.VertexCount;
                    QuillCard(fb, s, pal, info, new Vector3(x * s.TailW * 0.55f, side * (s.BodyTop * 0.17f * (1 - 0.6f * x * x) + layer * 0.12f * (i & 1)), s.BodyLen * 0.09f), dir, sd, nrm, len, len * 0.42f, 2, 1, 0, 0.1f, 0.06f, 0f, 0.7f, 0.8f, 0, null);
                    for (int k = from; k < fb.Mesh.VertexCount; k++) fb.Mesh.Colors[k] = Feathered(c, F.Lerp(0.8f, 1f, fb.Mesh.UVs[k].X), BirdSurface.Feather);
                }
            MeshKit.RecalcNormals(fb.Mesh);
            for (int i = 0; i < fb.Mesh.VertexCount; i++)
            {
                Vector3 nn = fb.Mesh.Normals[i]; if (nn.Y < 0) nn = -nn;
                fb.Mesh.Normals[i] = Vector3.Normalize(Vector3.Lerp(nn, Vector3.UnitY, 0.4f));
            }
            return fb.Mesh;
        }

        // ------------------------------------------------------------------ legs

        static void BuildLegsReal(BirdModelData model, BirdSpec s, BirdPalette pal, BirdDetail q, Vector3 hipLocal, Matrix4x4 post, Vector3 bodyPivot, int seed)
        {
            var bp = s.Body;
            Vector4 legC = BirdSurface.With(pal["legs"], BirdSurface.Skin), thighC = pal["thigh"];
            float toeR = s.LegR * 0.8f * s.TalonThick;
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? 1 : -1;
                Vector3 hl = new Vector3(hipLocal.X * sx, hipLocal.Y, hipLocal.Z), hip = bodyPivot + Vector3.Transform(hl, post);
                Vector3 ankle = new Vector3(hip.X, toeR * 1.3f, 0f), heel = MeshKit.TwoBoneJoint(hip, ankle, s.Tibia, s.Tarsus, -Vector3.UnitZ);
                // thigh: a feathered cone ("trousers") hanging over the heel
                var leg = new MeshData(); Vector3 d = heel - hip;
                Vector3 ax = Vector3.Normalize(d), px = Vector3.UnitX, pz = Vector3.Normalize(Vector3.Cross(ax, px));
                SurfaceFn P = (u, v) =>
                {
                    float a = v * F.TwoPi, t = (u * 1.1f - 0.1f) * bp.ThighEnd, r = F.Lerp(s.ThighR, s.LegR * 1.75f, F.Pow(F.Clamp01(t / bp.ThighEnd), 1.35f)) * (u < 0.08f ? F.Lerp(0.6f, 1f, u / 0.08f) : 1f);
                    return d * t + px * F.Sin(a) * r * 0.85f + pz * F.Cos(a) * r * 1.12f;
                };
                MeshKit.Grid(leg, Math.Max(3, q.BodyU / 2), q.LegSides + 2, P, (u, v, p) => Feathered(thighC, 0.8f, BirdSurface.Plumage), new Vector2(d.Length() / (bp.ThighFeather * 0.4f), 10f));
                int st0 = leg.TriangleCount, sv0 = leg.VertexCount;
                CardStyleFn style = (float u, float v, Vector3 p, Vector3 n, float rnd, out CardStyle st) =>
                {
                    st = new CardStyle { Len = bp.ThighFeather * F.Lerp(1f, 0.85f, u), Lift = 0.13f, Taper = 0.6f, Twist = 0.2f, Roll = 0.35f, Flow = ax };
                    st.Width = st.Len * bp.FeatherAspect * 0.72f;
                    float tone = 0.88f + 0.24f * rnd;
                    st.Base = F.Mul(thighC, 0.85f * tone); st.Tip = F.Mul(thighC, tone); st.Edge = PaleEdge(st.Tip, bp.EdgeLight * 0.6f); st.Edge.W = 1;
                    if (bp.ThighMark != null) bp.ThighMark(ref st, u, 0, rnd);
                    return true;
                };
                if (bp.ThighEnd < 0.98f)
                    MeshKit.Tube(leg, new[] { d * (bp.ThighEnd * 0.9f), d * 0.97f, d * 1.02f }, new[] { s.LegR * 0.95f, s.LegR * 1.0f, s.LegR * 1.3f }, q.LegSides, (t, v) => legC, false, true, Vector3.UnitZ, 1f, 8f);
                if (q.Cards) FeatherCards.Scatter(leg, P, 0.05f, 0.97f, 0f, 1f, style, q.BodyCards, 0.36f, 0.6f, q.ContourSegs, seed + 21);

                // tarsus: feathered at the top, then bare, thick and scaled
                var foot = new MeshData(); Vector3 e = ankle - heel; float fr = s.FeatheredTarsus;
                var path = new List<Vector3>(); var radii = new List<float>();
                for (int i = 0; i <= 5; i++) { float t = i / 5f; path.Add(e * (t * 1.04f - 0.04f)); radii.Add(s.LegR * (1.12f - 0.22f * F.Sin(t * F.Pi) + (i == 5 ? 0.12f : 0))); }
                MeshKit.Tube(foot, path, radii, q.LegSides, (t, v) => legC, true, true, Vector3.UnitZ, 1f, 8f);
                if (fr > 0)
                {
                    Vector3 fa = Vector3.Normalize(e), fz = Vector3.Normalize(Vector3.Cross(fa, px));
                    SurfaceFn C = (u, v) =>
                    {
                        float a = v * F.TwoPi, r = s.LegR * F.Lerp(1.75f, 1.2f, u);
                        return e * (u * fr * 1.05f - 0.05f) + (px * F.Sin(a) + fz * F.Cos(a)) * r;
                    };
                    MeshKit.Grid(foot, 2, q.LegSides, C, (u, v, p) => Feathered(thighC, 0.8f, BirdSurface.Plumage), new Vector2(3f, 8f));
                    CardStyleFn cuff = (float u, float v, Vector3 p, Vector3 n, float rnd, out CardStyle st) =>
                    {
                        st = new CardStyle { Len = bp.ThighFeather * 0.62f, Lift = 0.12f, Taper = 0.55f, Twist = 0.25f, Roll = 0.4f, Flow = fa };
                        st.Width = st.Len * 0.42f; float tone = 0.85f + 0.28f * rnd;
                        st.Base = F.Mul(thighC, 0.8f * tone); st.Tip = PaleEdge(F.Mul(thighC, tone), bp.EdgeLight * 0.5f);
                        return true;
                    };
                    if (q.Cards) FeatherCards.Scatter(foot, C, 0.02f, 0.98f, 0f, 1f, cuff, q.BodyCards, 0.4f, 0.6f, 1, seed + 31);
                }
                var toes = new MeshData();
                BuildToesReal(toes, s, pal, q, toeR, legC, sx);

                int li = model.Parts.Count;
                model.Parts.Add(new BirdPart { Name = side == 0 ? "leg_l" : "leg_r", Parent = 0, Pivot = hl, Mesh = leg, SurfaceTris = st0, SurfaceVerts = sv0 });
                model.Parts.Add(new BirdPart { Name = side == 0 ? "foot_l" : "foot_r", Parent = li, Pivot = heel - hip, Mesh = foot });
                model.Parts.Add(new BirdPart { Name = side == 0 ? "toes_l" : "toes_r", Parent = li + 1, Pivot = ankle - heel, Mesh = toes });
                var rig = new LegRig { HipLocal = hl, Tibia = s.Tibia, Tarsus = s.Tarsus, HipRest = hip, HeelRest = heel, AnkleRest = ankle, ToeLen = s.ToeLen };
                if (side == 0) model.LegL = rig; else model.LegR = rig;
            }
        }

        static void BuildToesReal(MeshData m, BirdSpec s, BirdPalette pal, BirdDetail q, float toeR, Vector4 legC, float sx)
        {
            // angle (degrees, + = outward), length, claw size
            Vector3[] toes = s.Toes == ToeLayout.Zygodactyl
                ? new[] { new Vector3(-14, 1f, 1f), new Vector3(16, 0.9f, 0.9f), new Vector3(158, 0.8f, 0.9f), new Vector3(-165, 0.65f, 1f) }
                : s.Toes == ToeLayout.Didactyl ? new[] { new Vector3(-4, 1f, 1.2f), new Vector3(28, 0.55f, 0.5f) }
                : s.Toes == ToeLayout.Webbed ? new[] { new Vector3(-26, 0.88f, 1f), new Vector3(0, 1f, 1f), new Vector3(26, 0.9f, 1f), new Vector3(175, 0.25f, 0.8f) }
                : new[] { new Vector3(-30, 0.80f, 1.1f), new Vector3(0, 1f, 1f), new Vector3(30, 0.82f, 0.85f), new Vector3(178, 0.55f, 1.25f) };
            Vector4 claw = pal["claw"], pad = F.Mul(legC, 0.72f); pad.W = BirdSurface.Skin;
            int segs = q.ToeSegs, sides = Math.Max(4, q.LegSides - 1);
            MeshKit.Ellipsoid(m, new Vector3(0, -toeR * 0.05f, toeR * 0.2f), new Vector3(toeR * 1.35f, toeR * 1.15f, toeR * 1.5f), legC, sides + 2, Math.Max(4, sides - 2));
            foreach (var tv in toes)
            {
                float a = tv.X * F.Deg * sx, len = s.ToeLen * tv.Y;
                Vector3 dir = new Vector3(F.Sin(a), 0, F.Cos(a));
                var path = new List<Vector3>(); var radii = new List<float>();
                for (int i = 0; i <= segs; i++)
                {
                    float t = (float)i / segs, rad = toeR * F.Lerp(1.12f, 0.82f, t) * (1f + (segs > 3 ? 0.10f * ((i & 1) == 0 ? 1 : -1) : 0)); // joints and pads
                    float y = rad * 0.95f - toeR * 1.3f + toeR * 0.75f * F.Sin(F.Clamp01(t * 1.15f) * F.Pi) * (1 - t * 0.6f) + toeR * 0.25f * t * t;
                    path.Add(dir * len * t + new Vector3(0, y, 0)); radii.Add(rad);
                }
                int from = m.VertexCount;
                MeshKit.Tube(m, path, radii, sides, (t, v) => legC, false, true, Vector3.UnitY, 1f, 4f);
                for (int i = from; i < m.VertexCount; i++) if (m.Normals[i].Y < -0.5f) m.Colors[i] = pad;
                // talon: an arc that rises off the toe and hooks down to the ground
                float cl = s.ClawLen * tv.Z, ang = 28f * F.Deg, turn = -s.Body.ClawCurve * F.Deg;
                int cn = Math.Max(2, q.ClawSegs * 2);
                Vector3 cp = path[segs] - dir * toeR * 0.35f + new Vector3(0, toeR * 0.18f, 0);
                var cpath = new List<Vector3> { cp }; var crad = new List<float> { toeR * 0.66f };
                for (int i = 1; i <= cn; i++)
                {
                    float t = (i - 0.5f) / cn, aa = ang + turn * t;
                    cp += (dir * F.Cos(aa) + Vector3.UnitY * F.Sin(aa)) * (cl / cn); cpath.Add(cp);
                    crad.Add(toeR * 0.66f * F.Pow(1 - (float)i / cn, 0.62f) + 0.0003f);
                }
                int cs = Math.Max(4, sides - 1); from = m.VertexCount;
                MeshKit.Tube(m, cpath, crad, cs, (t, v) => { var c = F.Mul(claw, F.Lerp(1.25f, 0.9f, t)); c.W = BirdSurface.Keratin; return c; }, false, false, Vector3.UnitY);
                for (int i = 0; i <= cn; i++) for (int j = 0; j <= cs; j++) m.UVs[from + i * (cs + 1) + j] = new Vector2((float)i / cn, (float)j / cs);
            }
            if (s.Toes == ToeLayout.Webbed)
                for (int i = 0; i < 2; i++)
                {
                    // web: a fan that sags back between two toes
                    Vector4 web = F.Mul(legC, 0.88f); web.W = BirdSurface.Skin; float up = -toeR * 0.55f;
                    Func<int, float, Vector3> on = (k, t) => { float a = toes[k].X * F.Deg * sx; return new Vector3(F.Sin(a), 0, F.Cos(a)) * s.ToeLen * toes[k].Y * t + Vector3.UnitY * up; };
                    int c = m.AddVertex(new Vector3(0, up * 0.3f, 0), Vector3.UnitY, Vector2.Zero, web), prev = -1;
                    for (int j = 0; j <= 4; j++)
                    {
                        float f = j / 4f, t = 0.94f - 0.16f * F.Sin(f * F.Pi);
                        int v = m.AddVertex(Vector3.Lerp(on(i, t), on(i + 1, t), f), Vector3.UnitY, new Vector2(f, 1), web);
                        if (prev >= 0) m.AddTriangle(c, prev, v);
                        prev = v;
                    }
                }
        }
    }
}
