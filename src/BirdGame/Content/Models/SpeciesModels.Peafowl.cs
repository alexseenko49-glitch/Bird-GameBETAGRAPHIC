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
        /// Indian peafowl (Pavo cristatus), cock with folded train, 1.1 m to the crest: slim S-neck in glowing blue, small head with bare white stripes above and
        /// below the eye and a fan of bare shafts with blue tips, black-and-buff barred wings with rusty primaries, scaled bronze back running into the
        /// metre-long train of loose green feathers with eye spots. Head units: 100 px of an enlarged side photograph.
        /// </summary>
        public static BirdSpec IndianPeacock()
        {
            var s = new BirdSpec { Id = "peafowl", Name = "Peafowl", Playable = false, FlapHz = 3.4f, GlideTendency = 0.25f, Gait = GaitStyle.Walk, HeadBob = true, StrideLength = 0.24f };
            s.BodyLen = 0.50f; s.BodySuper = 2.05f; s.Posture = 24f * F.Deg;
            NeckPath(s, new Vector2(0.175f, 0.090f), new Vector2(0.330f, 0.215f), new Vector2(0.170f, 0.330f), new Vector2(0.232f, 0.495f));
            s.FlyNeck = 0.95f;
            s.Iris = L(0x2E1C12);
            s.HalfSpan = 0.72f; s.ArmFrac = 0.47f; s.Chord = 0.29f; s.PrimaryLen = 0.32f; s.TipRound = 0.75f; s.Fingers = 0.6f; s.Secondaries = 16; s.Primaries = 10;
            s.ShoulderX = 0.64f; s.ShoulderY = 0.42f; s.ShoulderZ = 0.24f;
            s.TailCount = 20; s.TailLen = 0.40f; s.TailW = 0.055f; s.TailSpread = 24f * F.Deg; s.TailShape = 0.25f; s.TailDroop = 2f * F.Deg;
            s.Tibia = 0.190f; s.Tarsus = 0.145f; s.LegR = 0.0082f; s.ThighR = 0.050f; s.ToeLen = 0.088f; s.ClawLen = 0.014f; s.TalonThick = 0.9f;
            s.TuckY = 0.15f; s.TuckZ = 1.3f; s.TuckToes = 2.2f;

            var p = s.Palette;
            Vector4 blue = new Vector4(0.01f, 0.36f, 0.72f, 1), green = new Vector4(0.025f, 0.20f, 0.085f, 1);
            p.Set("neck", blue).Set("head", new Vector4(0.01f, 0.30f, 0.42f, 1)).Set("breast", new Vector4(0.01f, 0.24f, 0.50f, 1)).Set("belly", L(0x16201F)).Set("back", new Vector4(0.16f, 0.36f, 0.12f, 1)).Set("rump", green).Set("undertail", L(0x3A3128)).Set("ink", L(0x14120F))
             .Set("covert", L(0xD9CBB0)).Set("secondary", L(0x17202B)).Set("tertial", L(0xD0C1A5)).Set("primary", L(0xA5592E)).Set("primary_covert", L(0xA5592E)).Set("tail", L(0x4C4036)).Set("underwing", L(0x8A6A50)).Set("train", green).Set("bronze", new Vector4(0.20f, 0.15f, 0.04f, 1))
             .Set("beak", L(0x9A8F84)).Set("beak_tip", L(0x7C736A)).Set("beak_lower", L(0xA89E92)).Set("cere", L(0xEDEBE2)).Set("legs", L(0x8E8378)).Set("claw", L(0x4A433C)).Set("thigh", L(0xA08C70));
            s.PrimarySlots = new[] { "neck", "head", "breast" };
            s.SecondarySlots = new[] { "train", "rump", "back" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                Vector4 c = F.Mix(pl["belly"], pl["breast"], F.Smooth(0.55f, 0.82f, t)); c = F.Mix(c, pl["back"], F.Smooth(0.25f, 0.5f, up) * F.Smooth(0.98f, 0.86f, t)); return F.Mix(c, pl["neck"], F.Smooth(0.88f, 0.97f, t));
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["neck"], pl["head"], F.Smooth(0.7f, 1f, t));
            s.HeadColor = (pl, n, up) => pl["head"];
            s.FeatherBands = g => g == FeatherGroup.GreaterCovert || g == FeatherGroup.MedianCovert || g == FeatherGroup.Tertial ? new[] { 0.28f, 0.42f, 0.56f, 0.70f, 0.84f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                if (f.Group == FeatherGroup.GreaterCovert || f.Group == FeatherGroup.MedianCovert || f.Group == FeatherGroup.Tertial) return ((int)(u * 7.1f + 0.5f + 0.6f * F.Hash(f.Index, 5))) % 2 == 0 ? pl["ink"] : pl["covert"];
                return BirdSpec.DefaultFeather(pl, f, u, sv);
            };
            s.BeakGape = 18f * F.Deg; s.Beak = BeakStyle.Hooked; s.BeakHook = 0.15f;
            s.Head = PeacockHead();
            s.Body = new BirdBodyProfile
            {
                Axis = new ProfileCurve(0, 0.020f, 0.4f, 0.004f, 1f, 0.004f), NeckRadius = new ProfileCurve(0, 0.092f, 0.15f, 0.074f, 0.35f, 0.053f, 0.6f, 0.038f, 0.85f, 0.026f, 1f, 0.0165f), NeckOval = 1.12f,
                BreastFeather = 0.044f, BellyFeather = 0.055f, BackFeather = 0.042f, TailCovert = 0.09f, FeatherAspect = 0.72f, Lift = 0.05f,
                HackleHead = 0.030f, HackleBase = 0.052f, HackleAspect = 0.50f, HackleLift = 0.03f, HackleEnd = 0.04f, EdgeLight = 0f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.040f, ThighEnd = 0.82f, FoldedSecondary = 74f, ClawCurve = 40f, FlightWidth = 1.1f,
                Mark = (ref CardStyle st, float t, float up, float rnd) => { if (up > 0.4f && t < 0.88f) { st.Edge = L(0x0E1210); st.Edge.W = 1; st.Taper = 1f; } }, // bronze scales with black borders
            };
            Egg(s.Body, 0.108f, 0.105f, 0.122f, 0.60f, 0.66f);
            s.BodyW = 0.108f; s.BodyTop = 0.105f; s.BodyBot = 0.122f; s.HipX = 0.44f; HipAt(s, 0.010f, -0.088f, 0.312f);
            s.Finish = (m, pl, q) => { if (q != null) { SkinEdge(m, 0.12f); NapeRows(m, pl, q, 0.45f, 0.38f); PeacockCrest(m, pl, q); } PeacockTrain(m, pl, q); Iridescent(m, "head", "neck", "body"); };
            DeriveFar(s);
            return s;
        }

        /// <summary>Two dozen bare shafts, each with a small brush at the tip, standing in a narrow fan on the crown.</summary>
        static void PeacockCrest(BirdModelData model, BirdPalette pal, BirdDetail q)
        {
            var h = model.Spec.Head; var m = model.Parts[model.IndexOf("head")].Mesh; int n = q.Cards ? 22 : 9; Vector4 wire = L(0xD8D2C2), tip = pal["neck"];
            for (int i = 0; i < n; i++)
            {
                float f = (i + 0.5f) / n, r = F.Hash(i, 61) - 0.5f, a = F.Lerp(148f, 192f, f) * F.Deg, len = 1.95f + 0.25f * F.Sin(f * F.Pi) + 0.15f * r; // fan opens backwards
                Vector3 b = new Vector3(0.22f * r, h.Crown.At(-1.15f - 0.3f * f) - 0.05f, -1.15f - 0.3f * f), d = Vector3.Normalize(new Vector3(0.16f * r * ((i & 1) == 0 ? 1 : -1.4f), F.Sin(a) * 0.95f + 0.12f, F.Cos(a)));
                var path = new List<Vector3>(); for (int k = 0; k <= 5; k++) { float t = k < 4 ? k / 4f * 0.80f : k == 4 ? 0.88f : 1f; path.Add(h.ToPart(b + d * (len * t))); }
                float sc = h.Scale; int from = m.VertexCount;
                Plume(m, path.GetRange(0, 5), u => 0.014f * sc, Vector3.UnitX, (u, k) => BirdSurface.With(wire, BirdSurface.Skin), 1, 3);
                Plume(m, new List<Vector3> { path[3], path[4], path[5], path[5] + Vector3.Normalize(path[5] - path[4]) * 0.06f * sc }, u => (u < 0.5f ? F.Lerp(0.02f, 0.085f, u * 2) : 0.085f) * sc, Vector3.UnitX, (u, k) => BirdSurface.With(F.Mul(tip, 0.75f + 0.4f * F.Hash(i, 63)), BirdSurface.IridescentFeather), 2, 5 + i);
            }
        }

        /// <summary>The folded train: overlapping rows of loose-barbed upper tail coverts, the longest about a metre, most ending in an eye spot.</summary>
        static void PeacockTrain(BirdModelData model, BirdPalette pal, BirdDetail q)
        {
            var s = model.Spec; var m = new MeshData(); bool far = q == null; float lift = 0.12f;
            // centre line in body axes for the standing bird: falls to the ground and runs out along it
            float drop = s.Posture - lift; Vector3 root = new Vector3(0, 0.055f, -s.BodyLen * 0.24f);
            var way = new ProfileCurve(0, 0f, 0.2f, 0.065f, 0.45f, 0.190f, 0.7f, 0.310f, 0.9f, 0.365f, 1.2f, 0.375f, 1.5f, 0.375f); // depth below the root (world) over distance
            var turn = Matrix4x4.CreateRotationX(drop); // world to part
            Func<float, float, float, Vector3> at = (d, x, y) => Vector3.Transform(new Vector3(x, 0.02f - way.At(d) + y, -d), turn);
            Vector4 ink = L(0x0B1220);
            if (far)
            {
                for (int i = 0; i < 5; i++)
                {
                    int a = -1; float d = i * 0.27f, w = 0.05f + 0.15f * F.Sin(Math.Min(1f, d / 0.75f) * F.Pi * 0.55f) * F.Smooth(1.35f, 0.8f, d) + 0.02f;
                    foreach (var x in new[] { -1f, 0f, 1f }) { var c = F.Mix(pal["rump"], pal["bronze"], 0.45f * F.Smooth(0.3f, 1f, d)); c.W = BirdSurface.IridescentPlumage; int v = m.AddVertex(at(d, x * w, x == 0 ? 0.045f : 0.0f), Vector3.UnitY, new Vector2(d * 20, x * 3), F.Mul(c, x == 0 ? 1f : 0.7f)); if (a < 0) a = v; }
                    if (i > 0) { m.AddQuad(a - 3, a, a + 1, a - 2); m.AddQuad(a - 2, a + 1, a + 2, a - 1); }
                }
                MeshKit.RecalcNormals(m);
            }
            else
            {
                int n = !q.Cards || q.BodyCards > 3f ? 20 : q.BodyCards > 1.7f ? 34 : q.BodyCards > 1.4f ? 46 : q.BodyCards > 1.1f ? 54 : 66, segs = q.Cards ? Math.Max(5, q.FlightSegs + 2) : 4; float wide = F.Sqrt(110f / n);
                for (int i = 0; i < n; i++)
                {
                    float f = (float)i / (n - 1), r0 = F.Hash(i, 71), r1 = F.Hash(i, 72), r2 = F.Hash(i, 73); // long feathers first (below), short ones on top
                    float len = F.Lerp(1.22f, 0.24f, F.Pow(f, 0.8f)) * (0.93f + 0.14f * r0), x = (r1 * 2 - 1), side = x * F.Lerp(0.165f, 0.095f, f), y = 0.012f + 0.050f * f * (1 - 0.6f * x * x);
                    float start = 0.02f + 0.10f * r2; var path = new List<Vector3>();
                    for (int k = 0; k <= segs; k++) { float t = (float)k / segs, d = start + (len - start) * t, spread = F.Smooth(0f, 0.55f, d) * F.Lerp(1f, 0.75f, F.Smooth(0.8f, 1.25f, d)); path.Add(at(d, x * 0.045f + (side - x * 0.045f) * spread, y * F.Lerp(1f, 0.55f, F.Smooth(0.5f, 1.2f, d)) - 0.03f * x * x)); }
                    Vector4 c0 = F.Mul(pal["rump"], 0.75f + 0.5f * r2), c1 = F.Mix(pal["train"], pal["bronze"], 0.25f + 0.45f * r0);
                    Vector3 face = Vector3.TransformNormal(Vector3.Normalize(new Vector3(x * 0.7f, 1f, 0)), turn); float w = 0.034f * wide;
                    Plume(m, path, u => w * F.Lerp(0.45f, 1f, F.Smooth(0f, 0.35f, u)) * F.Lerp(1f, 0.8f, F.Smooth(0.85f, 1f, u)), face, (u, k) => BirdSurface.With(F.Mul(F.Mix(c0, c1, u), 0.55f + 0.45f * F.Abs(k)), BirdSurface.IridescentFeather), 2, (int)(r1 * 97), 0.25f);
                    // white-ish shaft of the long feathers
                    if (q.Cards && q.BodyCards < 1.4f && f < 0.4f) Plume(m, path, u => 0.0011f, face, (u, k) => BirdSurface.With(L(0xB9B39A), BirdSurface.Skin), 1, 1);
                    if (i % 5 == 4 && f < 0.9f || !q.Cards && i % 2 == 0) continue;
                    // eye spot: bronze disc, turquoise ring, dark blue heart
                    float er = 0.0225f * (0.85f + 0.3f * r2) * F.Lerp(1f, 0.72f, f); Vector3 tip = path[segs], back = Vector3.Normalize(path[segs - 1] - tip), sd = Vector3.Normalize(Vector3.Cross(back, face)), up = Vector3.Normalize(Vector3.Cross(sd, back)); if (Vector3.Dot(up, face) < 0) up = -up;
                    Vector3 ec = tip + back * er * 1.35f + up * 0.0035f; Vector4[] ring = { ink, new Vector4(0.02f, 0.06f, 0.45f, 1), new Vector4(0.02f, 0.06f, 0.45f, 1), new Vector4(0.03f, 0.50f, 0.50f, 1), new Vector4(0.03f, 0.50f, 0.50f, 1), new Vector4(0.34f, 0.17f, 0.05f, 1), new Vector4(0.42f, 0.28f, 0.08f, 1), new Vector4(0.12f, 0.34f, 0.10f, 1) };
                    float[] rad = { 0f, 0.30f, 0.33f, 0.36f, 0.58f, 0.62f, 0.86f, 1f }; int ns = q.Cards ? (q.BodyCards < 1.1f ? 10 : 7) : 5, i0 = m.VertexCount;
                    for (int a = 0; a < rad.Length; a++) for (int b = 0; b <= ns; b++)
                    {
                        float ph = F.TwoPi * b / ns, cs = F.Cos(ph), sn = F.Sin(ph), heart = a > 0 && a < 3 ? 1f - 0.45f * F.Smooth(0.6f, 1f, -cs) : 1f; // notch of the blue heart points to the base
                        m.AddVertex(ec + (-back * cs * 1.18f + sd * sn) * (er * rad[a] * heart) + up * (0.0012f * (1 - rad[a])), up, new Vector2(rad[a] * 1.2f, b * 0.5f), BirdSurface.With(ring[a], BirdSurface.IridescentPlumage));
                    }
                    for (int a = 0; a < rad.Length - 1; a++) for (int b = 0; b < ns; b++) { int v = i0 + a * (ns + 1) + b, w2 = v + ns + 1; m.AddTriangle(v, w2, w2 + 1); if (a > 0) m.AddTriangle(v, w2 + 1, v + 1); }
                }
            }
            model.Parts.Add(new BirdPart { Name = "train", Parent = 0, Pivot = root, Mesh = m, PostureLift = lift, SwayAmp = 0.02f, SwayFreq = 0.35f, SwayAxis = Vector3.UnitX });
        }

        static BirdHeadProfile PeacockHead()
        {
            var t = new PhotoTrace(588, 222, 100, false, 0f);
            Func<Vector3, float> stripes = p =>
            {
                float r = F.Sqrt(p.Y * p.Y + p.Z * p.Z), low = Math.Min(r - 0.40f, 0.60f - r); low = Math.Min(low, 0.04f - p.Y - 0.25f * p.Z); // crescent below and behind the eye
                float line = 0.43f - 0.42f * Math.Max(0, p.Z) - 0.12f * F.Smooth(-0.2f, -0.9f, p.Z), upper = Math.Min(0.055f - F.Abs(p.Y - line), Math.Min(p.Z + 0.80f, 0.95f - p.Z)); return Math.Max(low, upper);
            };
            var h = new BirdHeadProfile
            {
                Scale = 0.0265f, NeckJoint = new Vector2(-1.02f, -0.85f), ZBack = -1.95f, ZBill = 0.72f,
                Crown = new ProfileCurve(-1.95f, -0.35f, -1.8f, 0.05f, -1.4f, 0.44f, -0.9f, 0.66f, -0.3f, 0.70f, 0.2f, 0.52f, 0.5f, 0.32f, 0.72f, 0.18f),
                Throat = new ProfileCurve(-1.95f, -0.7f, -1.75f, -1.10f, -1.2f, -1.32f, -0.5f, -1.22f, 0.1f, -0.88f, 0.45f, -0.60f, 0.72f, -0.42f),
                HalfWidth = new ProfileCurve(-1.95f, 0.05f, -1.8f, 0.42f, -1.3f, 0.68f, -0.6f, 0.74f, 0f, 0.62f, 0.4f, 0.42f, 0.72f, 0.27f),
                WidestY = new ProfileCurve(-1.95f, -0.4f, -0.8f, -0.32f, 0.2f, -0.25f, 0.72f, -0.18f),
                BrowY = new ProfileCurve(-2f, 0.28f, 0.8f, 0.12f), BrowOut = new ProfileCurve(-1f, 0f, -0.2f, 0.03f, 0.3f, 0.03f, 0.7f, 0f), MouthY = new ProfileCurve(-2f, -0.45f, 0.3f, -0.30f, 0.72f, -0.18f),
                GapeZ = 0.4f, LipBack = 0f, OrbitDepth = 0.05f, LoreDepth = 0.02f, CheekOut = 0.04f,
                IrisR = 0.19f, EyeballR = 0.31f, EyeForward = 18f, EyeDown = 0f, LidOpen = 1.03f, UpperLid = 0.90f, LidSlant = 0.08f, LowerLid = 0.96f, LidColor = L(0x14202A), LidEdgeColor = L(0x10161A), LoreColorEye = L(0x0F1E2C), LoreColor = L(0x0F1E2C),
                BareSkin = p => F.Abs(p.X) > 0.15f && stripes(p) > 0, BareColor = p => F.Mix(new Vector4(0.03f, 0.10f, 0.22f, 1), L(0xF2F1EA), F.Smooth(-0.05f, 0.04f, stripes(p))),
                BillWidth = new ProfileCurve(0, 0.30f, 0.25f, 0.22f, 0.5f, 0.17f, 0.75f, 0.12f, 0.92f, 0.065f, 1f, 0.012f), BillSquare = 1.95f, LowerWidth = new ProfileCurve(0, 0.28f, 0.3f, 0.20f, 0.7f, 0.12f, 1f, 0.02f), LowerHingeZ = 0.3f,
                BillColor = (u, d) => F.Mix(L(0x6E675F), L(0xA79D92), F.Smooth(0.75f, 0.3f, d)), LowerColor = (u, d) => L(0xA79C90),
                Nostril = new Vector2(0.20f, 0.60f), NostrilLen = 0.13f, NostrilWid = 0.03f, NostrilSlant = -16f,
                FeatherLen = p => F.Lerp(0.28f, 0.58f, F.Smooth(0.5f, -1.4f, p.Z)) * (1f - 0.45f * F.Exp(-(p.Y * p.Y + p.Z * p.Z) / 0.25f)), FeatherAspect = p => 0.40f, FeatherLift = p => 0.05f,
                Flow = p => new Vector3(0, -0.2f - 0.6f * F.Smooth(0.2f, -0.8f, p.Y) - 0.8f * F.Smooth(-0.8f, -1.8f, p.Z), -1f),
            };
            t.Bill(h, new float[] { 654, 202, 690, 211, 730, 236, 752, 255, 761, 272 }, new float[] { 654, 240, 700, 246, 735, 257, 760, 272 }, new float[] { 650, 241, 700, 248, 742, 262 }, new float[] { 652, 263, 700, 262, 744, 266 });
            SeatEye(h, 0.40f);
            return h;
        }
    }
}
