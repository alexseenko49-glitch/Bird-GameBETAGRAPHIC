using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Scarlet macaw (Ara macao): 0.84 m, more than half of it tail; 1.05 m span. Massive head; ivory upper mandible that curls down from the
        /// forehead over a deep black chin-like lower one; bare pinkish-white face with fine lines of red feathers; pale yellow eye.
        /// Head units: 20 px of a portrait.
        /// </summary>
        public static BirdSpec ScarletMacaw()
        {
            var s = new BirdSpec { Id = "parrot", Name = "Parrot", Playable = true, FlapHz = 4.5f, GlideTendency = 0.15f, Gait = GaitStyle.Shuffle, StrideLength = 0.05f };
            s.BodyLen = 0.275f; s.BodyW = 0.066f; s.BodyTop = 0.056f; s.BodyBot = 0.069f; s.Posture = 30f * F.Deg; s.PerchPitch = 20f * F.Deg;
            s.NeckBase = new Vector3(0, 0.014f, 0.085f); s.NeckEnd = new Vector3(0, 0.044f, 0.058f); s.NeckBend = new Vector3(0, 0.016f, 0.034f);
            s.Iris = C(0xD8CF8A);
            s.HalfSpan = 0.52f; s.ArmFrac = 0.42f; s.Chord = 0.220f; s.PrimaryLen = 0.300f; s.Fingers = 0.35f; s.TipRound = 0.4f; s.Primaries = 10; s.Secondaries = 12;
            s.ShoulderX = 0.70f; s.ShoulderY = 0.45f; s.ShoulderZ = 0.25f;
            s.TailCount = 12; s.TailLen = 0.56f; s.TailW = 0.034f; s.TailSpread = 8f * F.Deg; s.TailShape = 0.78f; s.TailDroop = 1f * F.Deg; s.TailRaise = 17f * F.Deg;
            s.HipHeight = 0.094f; s.HipX = 0.46f; s.HipY = -0.42f; s.HipZ = -0.04f; s.Tibia = 0.062f; s.Tarsus = 0.036f; s.LegR = 0.0076f; s.ThighR = 0.0220f; s.ToeLen = 0.044f; s.ClawLen = 0.018f; s.Toes = ToeLayout.Zygodactyl; s.TalonThick = 1.2f;
            s.TuckY = 0f; s.TuckZ = 1.4f; s.TuckToes = 2.2f;
            var p = s.Palette;
            p.Set("back", 0x861202).Set("belly", 0x921302).Set("breast", 0x981502).Set("head", 0x961202).Set("face", 0x948074).Set("orange", 0xAA4204).Set("greater", 0x10347E).Set("rump", 0x3E74A6).Set("undertail", 0x3A6C9E)
             .Set("covert", 0xCC9A06).Set("covert_green", 0x4E7418).Set("lesser", 0x8A1202).Set("secondary", 0x0E2C78).Set("primary", 0x0C2468).Set("primary_covert", 0x10327E).Set("tertial", 0x12397E)
             .Set("tail", 0x901402).Set("tail_tip", 0x1A4688).Set("beak", 0xA89A82).Set("beak_lower", 0x17171A).Set("beak_tip", 0x151415).Set("cere", 0x8A7A72).Set("legs", 0x302E30).Set("claw", 0x17161A)
             .Set("underwing", 0x7A1A0C).Set("thigh", 0x861202);
            s.PrimarySlots = new[] { "back", "belly", "breast", "head", "orange", "lesser", "tail", "thigh" };
            s.SecondarySlots = new[] { "secondary", "greater", "primary", "tertial", "rump", "undertail", "tail_tip", "primary_covert" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var c = F.Mix(pl["undertail"], F.Mix(pl["belly"], pl["breast"], F.Smooth(0.5f, 0.9f, t)), F.Smooth(0.16f, 0.26f, t));
                return F.Mix(c, F.Mix(pl["rump"], pl["back"], F.Smooth(0.36f, 0.50f, t)), F.Smooth(0.0f, 0.3f, up));
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["breast"], pl["orange"], 0.45f * F.Smooth(-0.4f, 0.5f, up) + 0.45f * (F.Hash((int)(pos.X * 260f + 500f), (int)(pos.Y * 260f + 500f), (int)(pos.Z * 260f + 500f)) - 0.35f));
            s.FeatherBands = g => g == FeatherGroup.MedianCovert || g == FeatherGroup.GreaterCovert ? new[] { 0.72f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                switch (f.Group)
                {
                    // red shoulder, then the broad yellow band (its lowest row ends green), then blue greater coverts over the blue flight feathers
                    case FeatherGroup.MedianCovert:
                        if (f.Index < 0 || f.Count >= 22 && f.Frac < 0.38f) return pl["lesser"];
                        return F.Mix(F.Mix(F.Mul(pl["covert"], 0.82f), pl["covert"], F.Smooth(0.1f, 0.6f, u)), pl["covert_green"], f.Count <= 16 ? F.Smooth(0.72f, 0.92f, u) * 0.85f : 0f);
                    case FeatherGroup.GreaterCovert: return F.Mix(F.Mix(pl["covert"], pl["covert_green"], F.Smooth(0.30f, 0.48f, u)), pl["greater"], F.Smooth(0.46f, 0.60f, u));
                    case FeatherGroup.Tail: return F.Mix(F.Mix(pl["tail"], pl["orange"], 0.35f * F.Smooth(0.1f, 0.5f, F.Abs(sv))), pl["tail_tip"], F.Clamp01(F.Smooth(0.60f, 0.80f, f.Frac) + F.Smooth(0.90f, 1f, u) * 0.6f * F.Smooth(0.1f, 0.3f, f.Frac)));
                    case FeatherGroup.Plume: return pl["rump"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.Beak = BeakStyle.Hooked; s.BeakHook = 1.0f; s.BeakTipFrom = 0.92f; s.BeakGape = 22f * F.Deg; s.LowerBeakLen = 0.7f;

            var b = s.Body = new BirdBodyProfile
            {
                NeckOval = 1.08f, BreastFeather = 0.022f, BellyFeather = 0.029f, BackFeather = 0.026f, TailCovert = 0.075f, FeatherAspect = 0.62f, Lift = 0.10f,
                HackleHead = 0.0140f, HackleBase = 0.0240f, HackleAspect = 0.53f, HackleLift = 0.08f, HackleEnd = 0.12f,
                EdgeLight = 0.06f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.026f, FoldedSecondary = 83f, ClawCurve = 100f,
            };
            BodyLoft(b, 0.066f, 0.056f, 0.069f, 0.62f, 0.35f, 0.012f); NeckLoft(b, 0.056f, 0.0345f, 0.0200f);
            // every feather its own red: some orange, darker towards the root
            b.Mark = (ref CardStyle st, float t, float up, float rnd) =>
            {
                float k = rnd * 7.31f; k -= F.Floor(k); if (st.Tip.X < st.Tip.Z * 3f) return; // the blue tail coverts stay blue
                st.Tip = F.Mix(st.Tip, s.Palette["orange"], 0.55f * k * F.Smooth(0.2f, 0.6f, s.Palette["orange"].X)); st.Base = F.Mul(st.Base, 0.62f); st.Edge = st.Tip; st.Edge.W = 0;
            };
            var h = new BirdHeadProfile
            {
                Scale = 0.0165f, NeckJoint = new Vector2(-1.35f, -1.15f), ZBack = -3.2f, ZBill = 1.55f,
                Crown = new ProfileCurve(-3.2f, -0.75f, -2.95f, -0.05f, -2.4f, 0.55f, -1.6f, 1.02f, -0.7f, 1.28f, 0.1f, 1.33f, 0.7f, 1.22f, 1.2f, 0.98f, 1.55f, 0.66f),
                // the jaw rises towards the bill: the deep lower mandible comes out of the face below it
                Throat = new ProfileCurve(-3.2f, -1.2f, -2.95f, -1.90f, -2.2f, -2.36f, -1.2f, -2.46f, -0.3f, -2.36f, 0.4f, -2.12f, 1.0f, -1.80f, 1.55f, -1.42f),
                HalfWidth = new ProfileCurve(-3.2f, 0.05f, -2.95f, 0.72f, -2.4f, 1.18f, -1.6f, 1.42f, -0.8f, 1.45f, -0.1f, 1.33f, 0.5f, 1.17f, 1.0f, 0.99f, 1.35f, 0.82f, 1.55f, 0.66f),
                WidestY = new ProfileCurve(-3.2f, -0.95f, -1.6f, -0.65f, 0f, -0.60f, 1.55f, -0.35f),
                SquareTop = new ProfileCurve(-3f, 2f, 0f, 2.2f, 1.55f, 2.0f), SquareBottom = new ProfileCurve(-3f, 2f, 0.5f, 2.15f, 1.55f, 2.0f),
                BrowY = new ProfileCurve(-3.2f, 0.45f, -1.2f, 0.75f, 0.6f, 0.80f, 1.55f, 0.45f),
                MouthY = new ProfileCurve(-3.2f, -1.4f, 0f, -1.15f, 0.9f, -1.02f, 1.55f, -0.90f),
                GapeZ = 0.95f, LipBack = 0f, OrbitDepth = 0f, LoreDepth = 0f, CheekOut = 0.12f,
                CulmenZ = new ProfileCurve(false, 0, 1.36f, 0.10f, 1.70f, 0.22f, 2.10f, 0.36f, 2.52f, 0.50f, 2.82f, 0.64f, 2.93f, 0.78f, 2.82f, 0.90f, 2.60f, 1f, 2.36f),
                CulmenY = new ProfileCurve(false, 0, 0.62f, 0.10f, 0.62f, 0.22f, 0.50f, 0.36f, 0.19f, 0.50f, -0.32f, 0.64f, -0.90f, 0.78f, -1.47f, 0.90f, -1.94f, 1f, -2.32f),
                TomiumZ = new ProfileCurve(0, 1.36f, 0.20f, 1.66f, 0.40f, 1.98f, 0.55f, 2.14f, 0.70f, 2.21f, 0.85f, 2.27f, 1f, 2.35f),
                TomiumY = new ProfileCurve(0, -0.92f, 0.20f, -0.88f, 0.40f, -0.93f, 0.55f, -1.14f, 0.70f, -1.52f, 0.85f, -1.90f, 1f, -2.33f),
                BillWidth = new ProfileCurve(0, 0.72f, 0.12f, 0.68f, 0.30f, 0.59f, 0.50f, 0.46f, 0.68f, 0.33f, 0.83f, 0.23f, 0.94f, 0.10f, 1f, 0.012f), BillSquare = 1.72f,
                LowerTopZ = new ProfileCurve(0, 0.72f, 1f, 2.19f), LowerTopY = new ProfileCurve(0, -0.94f, 0.5f, -0.86f, 0.8f, -0.92f, 1f, -1.08f),
                LowerBottomY = new ProfileCurve(0, -2.02f, 0.25f, -2.20f, 0.5f, -2.18f, 0.75f, -1.92f, 0.92f, -1.52f, 1f, -1.24f), LowerWidth = new ProfileCurve(0, 0.80f, 0.12f, 0.90f, 0.35f, 0.88f, 0.6f, 0.66f, 0.85f, 0.42f, 1f, 0.22f),
                CereTop = 0.085f, CereSide = 0.055f, CereEdge = 0f, Nostril = new Vector2(0.075f, 0.80f), NostrilLen = 0.075f, NostrilWid = 0.05f, NostrilSlant = 50f,
            };
            RoundEye(h, 0.205f, 0.46f, 0x9A857C, 0x2A1F1C, 0x9C8A80, 20f);
            HeadFeathers(h, 0.26f, 0.27f, 0.44f, 0.95f, 0.50f, 0.68f, 0.36f, 0.09f, 0.4f);
            // the naked face: behind the eye and down to the jaw; its rear border wavers
            var rear = new ProfileCurve(-2.35f, 0.45f, -2.0f, -0.05f, -1.5f, -0.50f, -0.8f, -0.78f, -0.1f, -0.74f, 0.35f, -0.50f, 0.62f, 0.05f, 0.80f, 0.70f);
            Func<float, float> edgeZ = y => rear.At(y) + 0.05f * F.Sin(y * 9f) + 0.03f * F.Sin(y * 23f);
            var cur = s.Palette; // the palette of the bird being built (colour overrides): bill and skin follow it
            h.BareSkin = q => q.Y < 0.72f && q.Y > -2.33f && q.Z > edgeZ(q.Y) && q.Z < 1.56f && F.Abs(q.X) > 0.30f;
            h.BareColor = q =>
            {
                float edge = Math.Max(F.Smooth(0.20f, 0.05f, q.Z - edgeZ(q.Y)), F.Smooth(0.48f, 0.58f, q.Y)), pink = 0.25f + 0.45f * F.Smooth(-0.5f, -1.8f, q.Y) + 0.25f * F.Smooth(0.9f, 1.5f, q.Z);
                float mott = 0.90f + 0.18f * F.Hash((int)(q.Y * 9f + 40f), (int)(q.Z * 9f + 40f), 3);
                return F.Mix(F.Mul(F.Mix(cur["face"], new Vector4(0.55f, 0.36f, 0.30f, 1), pink * 0.55f), mott), F.Mul(cur["head"], 0.6f), edge);
            };
            HeadMap(s, h, (pl, q) =>
            {
                cur = pl; float n = F.Hash((int)(q.X * 6f + 50f), (int)(q.Y * 6f + 50f), (int)(q.Z * 6f + 50f));
                return F.Mix(pl["head"], pl["orange"], F.Clamp01(0.55f * F.Smooth(0.4f, -1.8f, q.Z) + 0.55f * (n - 0.4f)));
            });
            // horn: ivory in growth layers, worn darker towards the edge; dark triangle at the base of the cutting edge, dark hook
            h.BillColor = (u, v) =>
            {
                float lay = 0.93f + 0.05f * F.Sin(u * 46f + v * 5f) + 0.04f * F.Sin(u * 19f - v * 9f), tri = F.Smooth(0.05f, -0.05f, v - 0.42f * F.Smooth(0.42f, 0.02f, u)) * F.Smooth(0.46f, 0.36f, u);
                var c = F.Mul(F.Mix(F.Mul(cur["beak"], 0.80f), cur["beak"], F.Smooth(0.05f, 0.5f, v)), lay);
                return F.Mix(c, cur["beak_tip"], F.Clamp01(tri + F.Smooth(0.80f, 0.93f, u)));
            };
            h.LowerColor = (u, v) => F.Mul(cur["beak_lower"], 0.9f + 0.3f * F.Smooth(0.6f, 1f, v));
            s.Head = h; DeriveFar(s);
            s.HeadColor = (pl, n, up) => { var q = HeadUnits(n); return F.Mix(pl["head"], pl["face"], F.Smooth(-0.8f, -0.4f, q.Z) * F.Smooth(0.7f, 0.4f, q.Y) * F.Smooth(0.3f, 0.6f, F.Abs(q.X))); };
            FrontBib(s);
            s.Finish = (m, pal, q) =>
            {
                BreastCap(m, s, pal, q, 0.022f, 0.6f); NeckSkirt(m, s, pal, q, 0.9f, 0.3f);
                Pupil(m, 0.40f);
                if (q == null) return;
                MacawFace(m, s, pal, q, edgeZ);
                BillFringe(m, s, pal, q, 60, 2f, 50f, a => F.Lerp(0.42f, 0.16f, F.Smooth(15f, 50f, a)), 0.36f);
                var rim = new Vector2[20]; for (int i = 0; i < rim.Length; i++) { float y = F.Lerp(-2.15f, 0.62f, i / 14f); rim[i] = i < 15 ? new Vector2(edgeZ(y) + 0.08f, y) : new Vector2(0.55f + 0.22f * (i - 14), 0.64f - 0.02f * (i - 14)); }
                SkinEdge(m, s, pal, q, rim, v => v.Z > 0.35f && v.Y > 0.3f ? new Vector3(0, 0.55f, -0.8f) : new Vector3(0, -0.25f, -1f), 60, 0.34f, 0.34f);
            };
            return s;
        }

        /// <summary>Folds of the naked skin (thin ridges), wrinkled eye ring, and the rows of tiny red feathers under and behind the eye.</summary>
        static void MacawFace(BirdModelData model, BirdSpec s, BirdPalette pal, BirdDetail q, Func<float, float> edgeZ)
        {
            var h = s.Head; var m = model.Parts[model.IndexOf("head")].Mesh; Vector4 skin = pal["face"]; bool fine = q.Cards && q.FaceCards < 2.5f;
            Func<float, float, Vector3> S = (z, y) => new Vector3(h.SideX(Math.Min(z, h.ZBill), y), y, z);
            Func<float, float, Vector3> N = (z, y) => { var n = Vector3.Cross(S(z, y + 0.05f) - S(z, y - 0.05f), S(z + 0.05f, y) - S(z - 0.05f, y)); n = Vector3.Normalize(n); return n.X < 0 ? -n : n; };
            for (int side = 1; side >= -1; side -= 2)
            {
                Vector3 mir = new Vector3(side, 1, 1);
                // a ridge: two slopes over a polyline of (z, y)
                Action<Func<float, Vector2>, float, float, int> ridge = (path, width, high, segs) =>
                {
                    int start = m.VertexCount;
                    for (int i = 0; i <= segs; i++)
                    {
                        float t = (float)i / segs, k = F.Sin(F.Pi * F.Lerp(0.04f, 0.96f, t)); Vector2 a = path(t), d = Vector2.Normalize(path(Math.Min(1f, t + 0.03f)) - path(Math.Max(0f, t - 0.03f))), o = new Vector2(-d.Y, d.X) * width * (0.45f + 0.55f * k);
                        for (int j = -1; j <= 1; j++)
                        {
                            Vector2 g = a + o * j; Vector3 nn = N(g.X, g.Y), off = new Vector3(0, o.Y, o.X); var c = F.Mul(skin, j == 0 ? 1.0f : 0.80f); c.W = BirdSurface.Skin;
                            m.AddVertex(h.ToPart((S(g.X, g.Y) + nn * (j == 0 ? high * k + 0.010f : 0.003f)) * mir), Vector3.Normalize(nn + (off.LengthSquared() > 0 ? Vector3.Normalize(off) * j * 0.9f : off)) * mir, new Vector2(t * 6f, j), c);
                        }
                    }
                    for (int i = 0; i < segs; i++) for (int j = 0; j < 2; j++) { int a = start + i * 3 + j; m.AddTriangle(a, a + 3, a + 4); m.AddTriangle(a, a + 4, a + 1); }
                };
                int rings = fine ? 2 : 1, sg = fine ? 16 : 8;
                for (int r = 0; r < rings; r++) { float rr = h.IrisR * (1.22f + 0.34f * r); ridge(t => new Vector2(rr * (1.08f + 0.03f * r) * F.Cos(t * F.TwoPi), rr * F.Sin(t * F.TwoPi) * (1f - 0.04f * r) + 0.02f * r * F.Sin(t * 19f)), 0.030f, 0.026f - 0.014f * r, sg); }
                if (!fine) continue;
                // folds sweep from the gape round the cheek towards the ear
                for (int i = 0; i < 17; i++)
                {
                    float y0 = -0.40f - 0.092f * i, w0 = F.Hash(i, 3), w1 = F.Hash(i, 5);
                    ridge(t => { float z = F.Lerp(1.25f - 0.75f * w0, edgeZ(y0) + 0.20f + 0.60f * w1 * (1f - w0), t); return new Vector2(z, y0 + 0.10f * F.Sin(t * F.Pi) * (i < 8 ? -1f : 0.6f) + 0.030f * F.Sin(t * 11f + i * 2f) + 0.16f * (t - 0.5f)); }, 0.020f, 0.010f, 7);
                }
                // feather dashes between the folds
                for (int row = 0; row < 6; row++)
                {
                    float y0 = -0.36f - 0.24f * row; int n = 9 - row / 2;
                    for (int i = 0; i < n; i++)
                    {
                        float r0 = F.Hash(i, row, 7), r1 = F.Hash(i, row, 9), t = (i + 0.3f + 0.4f * r0) / n, z = F.Lerp(edgeZ(y0) + 0.12f, 0.85f, t), y = y0 + 0.05f * F.Sin(t * 9f + row) + 0.12f * (0.5f - t) + 0.04f * (r1 - 0.5f);
                        Vector3 nn = N(z, y), d = new Vector3(0, -0.30f, -1f); d = Vector3.Normalize(d - nn * Vector3.Dot(d, nn));
                        HeadCard(m, h, S(z, y) + nn * 0.045f, d, nn, 0.13f + 0.05f * r0, 0.055f, nn * 0.03f, 0.55f, F.Mul(pal["head"], 0.55f), F.Mul(pal["head"], 0.95f), 1, i * 7 + row, side);
                    }
                }
                for (int i = 0; i < 9; i++)
                {
                    float y = F.Lerp(-0.25f, 0.52f, (i + 0.5f) / 9f), z = edgeZ(y) + 0.13f + 0.10f * F.Hash(i, 13); Vector3 nn = N(z, y);
                    HeadCard(m, h, S(z, y) + nn * 0.045f, new Vector3(0, -0.15f, -1f), nn, 0.15f, 0.055f, nn * 0.03f, 0.55f, F.Mul(pal["head"], 0.55f), F.Mul(pal["head"], 0.95f), 1, i * 5, side);
                }
            }
        }
    }
}
