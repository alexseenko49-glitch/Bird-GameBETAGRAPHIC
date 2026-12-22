using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Common ostrich (Struthio camelus), male in breeding colour, 2.2 m: heavy body carried level, bare muscular thighs, two toes; long skin-pink
        /// neck and flat head under thin hair-like down, huge eye with lashes, broad flat bill; loose black plumes, white ones in wings and tail.
        /// Head units: 100 px of a side portrait, eye at the origin.
        /// </summary>
        public static BirdSpec CommonOstrich()
        {
            var s = new BirdSpec { Id = "ostrich", Name = "Ostrich", Playable = true, CanFly = false, FlapHz = 2.5f, GlideTendency = 0f, Gait = GaitStyle.Run, StrideLength = 1.2f };
            s.BodyLen = 1.10f; s.BodyW = 0.27f; s.BodyTop = 0.27f; s.BodyBot = 0.30f; s.BodySuper = 2.05f; s.Posture = 4f * F.Deg; s.BodyEnds = 0.42f;
            NeckPath(s, new Vector2(0.44f, 0.05f), new Vector2(0.90f, -0.04f), new Vector2(0.74f, 0.52f), new Vector2(0.775f, 0.90f));
            s.Iris = L(0x3A2314);
            s.HalfSpan = 0.80f; s.ArmFrac = 0.4f; s.Chord = 0.42f; s.PrimaryLen = 0.42f; s.TipRound = 0.7f; s.Primaries = 8; s.Secondaries = 8; s.WingDroop = 0.5f; s.FeatherSoft = 0.18f;
            s.ShoulderX = 0.62f; s.ShoulderY = 0.42f; s.ShoulderZ = 0.16f;
            s.TailCount = 9; s.TailLen = 0.36f; s.TailW = 0.14f; s.TailSpread = 60f * F.Deg; s.TailShape = 0.2f; s.TailDroop = -10f * F.Deg;
            s.HipHeight = 1.02f; s.HipX = 0.52f; s.HipY = -0.30f; s.HipZ = 0.02f; s.Tibia = 0.55f; s.Tarsus = 0.50f; s.LegR = 0.030f; s.ThighR = 0.10f; s.ToeLen = 0.19f; s.ClawLen = 0.05f; s.TalonThick = 1.15f; s.Toes = ToeLayout.Didactyl;

            var p = s.Palette;
            p.Set("back", L(0x0E0C0A)).Set("belly", L(0x100E0C)).Set("rump", L(0x100E0B)).Set("undertail", L(0x231E18)).Set("covert", L(0x100E0C)).Set("secondary", L(0xE9E3D6)).Set("primary", L(0xF0EBE0)).Set("tertial", L(0x1A1713)).Set("tail", L(0xE2D8C2))
             .Set("head", L(0xC49A8C)).Set("neck", L(0xCF9F98)).Set("down", L(0xD9CFC2)).Set("beak", L(0xDDA597)).Set("beak_lower", L(0xDDA597)).Set("beak_tip", L(0x9C8E8C)).Set("cere", L(0xD98F84)).Set("legs", L(0xC99286)).Set("thigh", L(0xCF9B93)).Set("claw", L(0x4A4038)).Set("underwing", L(0xE4DED0));
            s.PrimarySlots = new[] { "back", "belly", "rump", "covert", "undertail", "tertial" };
            s.SecondarySlots = new[] { "secondary", "primary", "tail" };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["back"], pl["neck"], F.Smooth(0.28f, 0.34f, t));
            s.HeadColor = (pl, n, up) => F.Mix(pl["head"], pl["down"], 0.35f);
            s.BeakGape = 18f * F.Deg; s.BeakTipFrom = 0.8f; s.Beak = BeakStyle.Flat;
            s.Head = OstrichHead();
            FeatherMark plume = (ref CardStyle st, float t, float up, float rnd) => { st.Roll = 0.9f; st.Twist = 0.75f; st.Lift = 0.10f + 0.22f * rnd * rnd; st.Taper = 0.75f; st.Edge.W = 0; st.Tip = F.Mul(st.Tip, 0.85f + 0.5f * rnd); };
            s.Body = new BirdBodyProfile
            {
                HalfWidth = new ProfileCurve(0, 0.03f, 0.07f, 0.11f, 0.22f, 0.195f, 0.42f, 0.248f, 0.60f, 0.262f, 0.78f, 0.225f, 0.90f, 0.155f, 0.97f, 0.085f, 1f, 0.01f),
                Top = new ProfileCurve(0, 0.03f, 0.07f, 0.10f, 0.22f, 0.185f, 0.42f, 0.245f, 0.60f, 0.255f, 0.78f, 0.205f, 0.90f, 0.135f, 0.97f, 0.075f, 1f, 0.01f),
                Bottom = new ProfileCurve(0, 0.03f, 0.07f, 0.10f, 0.22f, 0.180f, 0.42f, 0.245f, 0.60f, 0.285f, 0.78f, 0.265f, 0.90f, 0.185f, 0.97f, 0.100f, 1f, 0.01f),
                Axis = new ProfileCurve(0, 0.06f, 0.5f, 0.01f, 1f, 0.0f),
                NeckRadius = new ProfileCurve(0, 0.125f, 0.14f, 0.088f, 0.3f, 0.056f, 0.6f, 0.041f, 0.88f, 0.038f, 1f, 0.036f), NeckOval = 1.1f,
                BreastFeather = 0.125f, BellyFeather = 0.14f, BackFeather = 0.15f, TailCovert = 0.16f, FeatherAspect = 0.50f, Lift = 0.2f,
                HackleHead = 0.03f, HackleBase = 0.10f, HackleAspect = 0.42f, HackleLift = 0.12f, HackleEnd = 0.05f,
                EdgeLight = 0f, Mark = plume, ClawCurve = 20f,
            };
            s.Finish = (m, pl, q) => { if (q != null) OstrichParts(m, pl, q); };
            DeriveFar(s);
            return s;
        }

        static void OstrichParts(BirdModelData model, BirdPalette pal, BirdDetail q)
        {
            var s = model.Spec; var h = s.Head;
            // ---- head: skin with sparse hairs instead of closed plumage
            Vector3 org = new Vector3(0, h.NeckJoint.Y, h.NeckJoint.X);
            SkinUnder(model, "head", p => { var u = p / h.Scale + org; return F.Mix(F.Mul(pal["head"], 0.92f), pal["cere"], F.Smooth(0.6f, 2.2f, u.Z) * 0.6f); });
            NapeRows(model, pal, q, 1.1f, 0.22f);
            // ---- neck: black plumage up to the bend, then bare pink skin under short pale hairs
            var ns = NeckSurface(s); var neck = new MeshData(); const float bare = 0.31f; int vn = q.NeckV + 4;
            MeshKit.Grid(neck, Math.Max(3, q.NeckU), vn, (u, v) => ns(F.Lerp(bare + 0.03f, -0.30f, u), v), (u, v, p) => BirdSurface.With(pal["back"], BirdSurface.Plumage), new Vector2(14, 20));
            int un = Math.Max(8, q.NeckU * 3);
            MeshKit.Grid(neck, un, vn, (u, v) => ns(F.Lerp(1.03f, bare, u), v), (u, v, p) =>
            {
                float t = F.Lerp(1.03f, bare, u), n = F.Hash((int)(v * 40), (int)(u * 60), 5);
                return BirdSurface.With(F.Mul(F.Mix(pal["neck"], pal["head"], F.Smooth(0.75f, 1f, t)), 0.92f + 0.12f * n), BirdSurface.Skin);
            }, new Vector2(16, 4));
            int st0 = neck.TriangleCount, sv0 = neck.VertexCount;
            if (q.Cards)
            {
                CardStyleFn style = (float u, float v, Vector3 p, Vector3 n, float rnd, out CardStyle st) =>
                {
                    st = new CardStyle(); float t = 1f - u; bool skin = t > bare + 0.05f * (rnd - 0.5f);
                    if (skin && rnd < 0.35f) return false;
                    st.Len = skin ? 0.018f : F.Lerp(0.15f, 0.07f, F.Smooth(0f, bare, t)); st.Width = skin ? 0.0024f : st.Len * 0.45f; st.Lift = skin ? 0.30f : 0.10f; st.Taper = skin ? 0.3f : 0.6f; st.Twist = skin ? 0.5f : 0.35f; st.Roll = 0.8f;
                    st.Flow = ns(t - 0.03f, v) - ns(t + 0.03f, v);
                    // a frill of white feathers closes the black plumage off
                    Vector4 c = skin ? F.Mix(pal["neck"], pal["down"], 0.75f) : F.Mix(pal["back"], pal["primary"], F.Smooth(bare - 0.045f, bare - 0.02f, t));
                    st.Base = F.Mul(c, 0.8f); st.Tip = F.Mul(c, 0.9f + 0.4f * rnd);
                    return true;
                };
                FeatherCards.Scatter(neck, (u, v) => ns(1f - u, v), 0.02f, 1.0f - bare, 0f, 1.25f, style, Math.Max(1.15f, q.FaceCards), 1.0f, 1.7f, 1, 71);
                FeatherCards.Scatter(neck, (u, v) => ns(1f - u, v), 1.0f - bare - 0.02f, 1.02f, 0f, 1.25f, style, q.FaceCards, 0.30f, 0.6f, q.HackleSegs, 72);
            }
            var np = model.Parts[model.IndexOf("neck")]; np.Mesh = neck; np.SurfaceTris = st0; np.SurfaceVerts = sv0;
            // ---- legs: naked thigh muscle, sinewy shank
            BareThigh(model, q, new ProfileCurve(0, 0.105f, 0.15f, 0.118f, 0.4f, 0.098f, 0.65f, 0.062f, 0.85f, 0.042f, 0.95f, 0.043f, 1f, 0.036f), 1.45f, (u, v) => F.Mix(F.Mul(pal["thigh"], 0.96f + 0.08f * F.Sin(v * 25f)), pal["legs"], F.Smooth(0.5f, 0.9f, u)));

            // ---- wings: a small black-feathered arm that carries soft white plumes
            int wl = model.IndexOf("wing_l"), tl = model.IndexOf("wing_l_tip"), wr = model.IndexOf("wing_r"), tr = model.IndexOf("wing_r_tip"); var body = model.Body; Vector3 sh = model.Parts[wl].Pivot;
            int nl = model.FoldLevels.Length, segs = q.Cards ? Math.Max(4, q.FlightSegs + 2) : 3;
            for (int lv = 0; lv < nl; lv++)
            {
                float g = F.Smooth(0f, 1f, model.FoldLevels[lv]);
                Func<float, float, Vector3> onBody = (y, z) => { float hw = body.HalfWidth(sh.Y + y, sh.Z + z); return new Vector3(Math.Max(hw, 0.1f) - sh.X, y, z); };
                Vector3 e0 = new Vector3(0.26f, -0.02f, -0.06f), w0 = new Vector3(0.52f, 0.02f, 0.02f), e1 = onBody(-0.10f, -0.20f), w1 = onBody(-0.05f, -0.42f);
                Vector3 elbow = Vector3.Lerp(e0, e1, g), wrist = Vector3.Lerp(w0, w1, g) + new Vector3(0.03f * g, 0, 0);
                var inner = new MeshData(); var tip = new MeshData();
                Func<float, Vector3> arm = t => t < 0.5f ? Vector3.Lerp(Vector3.Zero, elbow, t * 2) : Vector3.Lerp(elbow, wrist, t * 2 - 1);
                MeshKit.Tube(inner, new[] { arm(0), arm(0.25f), arm(0.5f), arm(0.75f), arm(1f) }, new[] { 0.05f, 0.06f, 0.055f, 0.045f, 0.03f }, Math.Max(5, q.LegSides), (t, v) => BirdSurface.With(pal["covert"], BirdSurface.Plumage), true, true, Vector3.UnitY, 8f, 18f);
                // rows: white flight plumes below, black coverts over them
                int nw = q.Cards ? 16 : 9, nc = !q.Cards ? 14 : q.BodyCards > 1.4f ? 34 : 60;
                for (int i = 0; i < nw + nc; i++)
                {
                    bool white = i < nw; float f = white ? (i + 0.5f) / nw : (i - nw + 0.5f) / nc, r = F.Hash(i, 11), r2 = F.Hash(i, 12), r3 = F.Hash(i, 13);
                    float t = white ? F.Lerp(0.30f, 1f, f) : f; Vector3 b = arm(t);
                    Vector3 outw = Vector3.Normalize(Vector3.Lerp(new Vector3(0.15f + 0.7f * F.Smooth(0.6f, 1f, t), -0.05f, -1f), new Vector3(0.10f, -0.30f + 0.35f * F.Smooth(0.5f, 1f, t), -1f), g));
                    outw = Vector3.Normalize(outw + new Vector3(r - 0.5f, r2 - 0.5f, 0) * 0.35f);
                    float len = white ? F.Lerp(0.30f, 0.40f, r) : F.Lerp(0.15f, 0.24f, r), w = white ? 0.050f : 0.046f;
                    if (!white) b += new Vector3(0.05f * (0.4f + 0.6f * g) + 0.02f * r3, 0.05f * (1 - g) + 0.07f * (r2 - 0.3f) * g, 0.02f - 0.05f * r3);
                    else b += new Vector3(0.012f * (i & 1), 0, 0);
                    Vector3 fall = Vector3.Normalize(new Vector3(0.05f, -1f, -0.35f)), face = Vector3.Normalize(Vector3.Lerp(Vector3.UnitY, new Vector3(1f, 0.25f, 0), 0.25f + 0.6f * g) + new Vector3(0, r3 - 0.5f, r - 0.5f) * 0.6f);
                    Vector4 c = white ? F.Mul(pal["primary"], 0.88f + 0.16f * r3) : F.Mul(pal["covert"], 0.8f + 0.6f * r3);
                    var m = white && t > 0.72f ? tip : inner; var path = Hang(b, outw, fall, len, segs, white ? 0.85f : 0.45f);
                    if (m == tip) for (int k = 0; k < path.Count; k++) path[k] -= wrist;
                    Plume(m, path, u => w * F.Lerp(0.35f, 1f, F.Smooth(0f, 0.45f, u)) * F.Lerp(1f, 0.8f, F.Smooth(0.7f, 1f, u)), face, (u, k) => BirdSurface.With(F.Mul(c, F.Lerp(0.72f, 1f, F.Smooth(0f, 0.6f, u))), BirdSurface.Feather), 2, (int)(r * 97), 0.35f);
                }
                if (tip.VertexCount == 0) MeshKit.Ellipsoid(tip, Vector3.Zero, new Vector3(0.01f), BirdSurface.With(pal["covert"], BirdSurface.Plumage), 4, 3);
                SetWing(model.Parts[wl], model.Parts[tl], lv, inner, tip, wrist, nl);
                SetWing(model.Parts[wr], model.Parts[tr], lv, MeshKit.MirrorX(inner), MeshKit.MirrorX(tip), new Vector3(-wrist.X, wrist.Y, wrist.Z), nl);
            }

            // ---- tail: a bunch of buff-white curled plumes over black ones
            var tail = new MeshData(); int nt = !q.Cards ? 14 : q.BodyCards > 1.4f ? 26 : 44;
            for (int i = 0; i < nt; i++)
            {
                float f = (i + 0.5f) / nt, r = F.Hash(i, 21), r2 = F.Hash(i, 22), r3 = F.Hash(i, 23), x = r * 2 - 1; bool black = i < nt / 3;
                Vector3 b = new Vector3(x * 0.10f, black ? 0.0f : 0.05f + 0.06f * r2, 0.10f), d = Vector3.Normalize(new Vector3(x * 0.55f, black ? 0.25f - 0.8f * r2 : 0.95f - 0.8f * r2, -1f)), fall = Vector3.Normalize(new Vector3(x * 0.9f, -0.75f, -0.35f));
                Vector4 c = black ? F.Mul(pal["rump"], 0.9f + 0.6f * r3) : F.Mul(pal["tail"], 0.72f + 0.4f * r3);
                Plume(tail, Hang(b, d, fall, (black ? 0.22f : 0.30f) + 0.10f * r2, segs, 1.1f), u => 0.055f * F.Lerp(0.4f, 1f, F.Smooth(0f, 0.5f, u)), Vector3.Normalize(new Vector3(x + 0.6f * (r3 - 0.5f), 1f, 0.2f)), (u, k) => BirdSurface.With(F.Mul(c, F.Lerp(0.7f, 1f, u)), BirdSurface.Feather), 2, (int)(r2 * 97), 0.4f);
            }
            model.Parts[model.IndexOf("tail")].Mesh = tail;
        }

        static BirdHeadProfile OstrichHead()
        {
            var h = new BirdHeadProfile
            {
                Scale = 0.0335f, NeckJoint = new Vector2(-1.05f, -1.15f), ZBack = -2.35f, ZBill = 2.28f,
                Crown = new ProfileCurve(-2.35f, -0.35f, -2.15f, 0.35f, -1.75f, 0.90f, -1.15f, 1.17f, -0.3f, 1.24f, 0.5f, 1.14f, 1.2f, 0.92f, 1.8f, 0.66f, 2.28f, 0.44f),
                Throat = new ProfileCurve(-2.35f, -0.8f, -2.15f, -1.40f, -1.6f, -1.80f, -0.9f, -1.85f, -0.1f, -1.60f, 0.6f, -1.28f, 1.3f, -1.04f, 2.28f, -0.88f),
                HalfWidth = new ProfileCurve(-2.35f, 0.05f, -2.15f, 0.70f, -1.6f, 1.08f, -0.8f, 1.22f, 0f, 1.18f, 0.7f, 0.98f, 1.4f, 0.80f, 2.28f, 0.68f),
                WidestY = new ProfileCurve(-2.35f, -0.4f, -1f, -0.35f, 0f, -0.25f, 1.2f, -0.35f, 2.28f, -0.46f),
                SquareTop = new ProfileCurve(-2.4f, 2f, 0f, 2.7f, 2.28f, 2.1f), SquareBottom = new ProfileCurve(-2.4f, 2f, 0.8f, 2.4f, 2.28f, 2.9f),
                BrowY = new ProfileCurve(-2.4f, 0.55f, 0f, 0.60f, 1.0f, 0.42f, 2.3f, 0.2f), BrowOut = new ProfileCurve(-1.2f, 0f, -0.4f, 0.12f, 0.3f, 0.12f, 1.0f, 0f),
                MouthY = new ProfileCurve(-2.4f, -0.75f, 0.2f, -0.65f, 0.9f, -0.58f, 1.8f, -0.53f, 2.28f, -0.55f),
                GapeZ = 0.22f, LipBack = 0.045f, LipFront = 0.07f, LipOut = 0.05f, OrbitDepth = 0.20f, LoreDepth = 0.10f, CheekOut = 0.06f,
                IrisR = 0.40f, EyeballR = 0.60f, EyeForward = 14f, EyeDown = 0f, LidOpen = 1.02f, UpperLid = 0.70f, LidSlant = -0.05f, LowerLid = 0.84f,
                LidColor = L(0xCBB6AA), LidEdgeColor = L(0x5A4A46), LoreColorEye = L(0xC2A093), LoreColor = L(0xD69A8C),
                CulmenZ = new ProfileCurve(0, 2.22f, 0.30f, 2.98f, 0.54f, 3.58f, 0.74f, 4.06f, 0.88f, 4.40f, 0.96f, 4.56f, 1f, 4.62f),
                CulmenY = new ProfileCurve(false, 0, 0.45f, 0.30f, 0.24f, 0.54f, 0.03f, 0.74f, -0.08f, 0.88f, -0.21f, 0.96f, -0.38f, 1f, -0.56f),
                TomiumZ = new ProfileCurve(0, 2.20f, 0.30f, 2.96f, 0.54f, 3.55f, 0.74f, 4.03f, 0.88f, 4.37f, 0.96f, 4.55f, 1f, 4.61f),
                TomiumY = new ProfileCurve(0, -0.54f, 0.32f, -0.58f, 0.76f, -0.66f, 0.92f, -0.68f, 1f, -0.66f),
                BillWidth = new ProfileCurve(0, 0.69f, 0.3f, 0.60f, 0.54f, 0.52f, 0.74f, 0.45f, 0.86f, 0.38f, 0.94f, 0.26f, 0.985f, 0.12f, 1f, 0.02f), BillSquare = 1.9f,
                LowerTopZ = new ProfileCurve(0, 2.10f, 1f, 4.48f), LowerTopY = new ProfileCurve(0, -0.56f, 0.5f, -0.62f, 1f, -0.67f), LowerBottomY = new ProfileCurve(0, -0.90f, 0.4f, -0.84f, 0.8f, -0.82f, 1f, -0.74f),
                LowerWidth = new ProfileCurve(0, 0.68f, 0.3f, 0.58f, 0.7f, 0.44f, 0.9f, 0.28f, 1f, 0.05f),
                BillColor = (u, d) => F.Mix(F.Mix(L(0xD8A596), L(0xE2B4A2), F.Smooth(0f, 0.4f, u)), L(0x8F8787), F.Smooth(0.52f, 0.86f, u) * F.Smooth(0.35f, 0.9f, d)),
                LowerColor = (u, d) => F.Mix(L(0xDFA898), L(0xC9A596), u),
                Nostril = new Vector2(0.24f, 0.55f), NostrilLen = 0.17f, NostrilWid = 0.075f, NostrilSlant = -12f, LowerHingeZ = 0.2f,
                Bristles = 0,
                FeatherLen = p => F.Lerp(0.58f, 1.58f, F.Smooth(1.4f, -0.8f, p.Z)) * (1f - 0.55f * F.Exp(-(p.Y * p.Y + (p.Z - 0.35f) * (p.Z - 0.35f)) / 0.7f)) * F.Lerp(0.6f, 1f, F.Smooth(0.0f, 1.0f, F.Abs(p.Y + 0.1f))),
                FeatherAspect = p => 0.21f, FeatherLift = p => 0.30f + 0.35f * F.Smooth(0.4f, 1.1f, p.Y),
                Flow = p => new Vector3(0, 0.55f * F.Smooth(0.5f, 1.1f, p.Y) - 0.75f * F.Smooth(0.3f, -0.8f, p.Y), -1f),
                Tint = p => { float d = F.Smooth(0.6f, 0.0f, p.Z) * 0.25f + 0.85f; return new Vector4(d, d * 0.97f, d * 0.93f, 1); },
                // eyelashes on the edge of the upper lid
                Tufts = new[] { new BirdTuft { From = new Vector2(-0.42f, 74f), To = new Vector2(0.40f, 74f), Count = 11, LenFrom = 0.30f, LenTo = 0.34f, Aspect = 0.10f, Taper = 0.2f, Dir = new Vector3(1f, -0.05f, 0.25f), Bend = new Vector3(0, -0.35f, 0), Spread = 0.18f, BaseSlot = "back", TipSlot = "back" } },
            };
            SeatEye(h, 0.38f);
            return h;
        }
    }
}
