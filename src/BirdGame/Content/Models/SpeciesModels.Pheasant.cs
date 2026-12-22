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
        /// Common pheasant (Phasianus colchicus), ring-necked cock: hen-like deep body carried level, half of the length is the pointed barred tail; small head with
        /// a scarlet, velvety wattle around the eye, glossy green-violet neck with a white ring, ear tufts, copper breast with black-edged scales.
        /// Head units: 100 px of an enlarged side photograph.
        /// </summary>
        public static BirdSpec PheasantCock()
        {
            var s = new BirdSpec { Id = "pheasant", Name = "Pheasant", Playable = false, FlapHz = 6f, GlideTendency = 0.35f, Gait = GaitStyle.Walk, HeadBob = true, StrideLength = 0.13f };
            s.BodyLen = 0.345f; s.BodySuper = 2.1f; s.Posture = 11f * F.Deg;
            NeckPath(s, new Vector2(0.115f, 0.040f), new Vector2(0.175f, 0.085f), new Vector2(0.105f, 0.120f), new Vector2(0.128f, 0.168f));
            s.FlyNeck = 0.75f;
            s.Iris = L(0xE08A2A);
            s.HalfSpan = 0.39f; s.ArmFrac = 0.46f; s.Chord = 0.17f; s.PrimaryLen = 0.18f; s.TipRound = 0.75f; s.Fingers = 0.5f; s.Secondaries = 14; s.Primaries = 10;
            s.ShoulderX = 0.66f; s.ShoulderY = 0.42f; s.ShoulderZ = 0.22f;
            s.TailCount = 12; s.TailLen = 0.50f; s.TailW = 0.036f; s.TailSpread = 13f * F.Deg; s.TailDroop = -9f * F.Deg;
            s.Tibia = 0.094f; s.Tarsus = 0.072f; s.LegR = 0.0052f; s.ThighR = 0.034f; s.ToeLen = 0.056f; s.ClawLen = 0.010f; s.TalonThick = 0.9f;
            s.TuckY = 0.15f; s.TuckZ = 1.2f; s.TuckToes = 2.0f;

            var p = s.Palette;
            p.Set("head", new Vector4(0.03f, 0.20f, 0.13f, 1)).Set("neck", new Vector4(0.05f, 0.09f, 0.42f, 1)).Set("violet", new Vector4(0.24f, 0.05f, 0.26f, 1)).Set("ring", L(0xF5F3EE)).Set("breast", L(0x97513A)).Set("copper", L(0xB47C4C)).Set("belly", L(0x33211A)).Set("back", L(0xA37C55)).Set("rump", L(0x8F5E3E)).Set("undertail", L(0x4A2A1C))
             .Set("ink", L(0x17110E)).Set("cream", L(0xE4D2AC)).Set("covert", L(0xB98A54)).Set("secondary", L(0x8F7350)).Set("tertial", L(0x9A5F35)).Set("primary", L(0x7C6A55)).Set("primary_covert", L(0x8F7350)).Set("tail", L(0xB09A78)).Set("underwing", L(0xBCAE98))
             .Set("beak", L(0xDCD8C4)).Set("beak_tip", L(0xE4E0CE)).Set("cere", L(0xC61A17)).Set("legs", L(0x8E8C88)).Set("claw", L(0x4A4642)).Set("thigh", L(0x5C3A26));
            s.PrimarySlots = new[] { "back", "breast", "copper", "rump", "tertial", "covert", "tail" };
            s.SecondarySlots = new[] { "head", "neck", "violet" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                Vector4 c = F.Mix(pl["copper"], pl["breast"], F.Smooth(0.62f, 0.85f, t)); c = F.Mix(pl["belly"], c, F.Smooth(-0.95f, -0.65f, up + 0.5f * F.Smooth(0.45f, 0.8f, t)));
                c = F.Mix(c, pl["back"], F.Smooth(0.25f, 0.5f, up)); return F.Mix(c, pl["rump"], F.Smooth(0.38f, 0.25f, t) * F.Smooth(-0.2f, 0.2f, up));
            };
            s.NeckColor = (pl, t, up, side, pos) =>
            {
                Vector4 gloss = F.Mix(pl["violet"], pl["neck"], F.Smooth(-0.5f, 0.3f, up)); gloss = F.Mix(gloss, pl["head"], F.Smooth(0.7f, 1f, t));
                float edge = 0.02f * F.Sin(side * 9f + up * 5f); Vector4 c = F.Mix(F.Mix(pl["breast"], pl["violet"], 0.35f), pl["ring"], F.Smooth(0.27f, 0.29f, t + edge) * F.Smooth(-0.97f, -0.85f, up));
                return F.Mix(c, gloss, F.Smooth(0.43f, 0.45f, t + edge));
            };
            s.HeadColor = (pl, n, up) => F.Mix(pl["head"], pl["cere"], F.Smooth(0.35f, 0.6f, F.Abs(n.X)) * F.Smooth(-0.35f, -0.1f, n.Z) * F.Smooth(0.7f, 0.4f, n.Z) * F.Smooth(0.6f, 0.35f, F.Abs(n.Y)));
            var bars = new List<float>(); for (int i = 0; i < 12; i++) { float a = 0.12f + i * 0.068f; bars.Add(a); bars.Add(a + 0.004f); bars.Add(a + 0.017f); bars.Add(a + 0.021f); }
            s.FeatherBands = g => g == FeatherGroup.Tail ? bars.ToArray() : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                float n = F.Hash(f.Seed, f.Index * 7 + (int)f.Group, (int)(u * 12));
                switch (f.Group)
                {
                    case FeatherGroup.Tail:
                        float k = (u - 0.12f) / 0.068f; k = (k - F.Floor(k)) * 0.068f; Vector4 c = F.Mix(pl["tail"], F.Mix(pl["tail"], pl["breast"], 0.45f), F.Smooth(0.3f, 1f, F.Abs(sv)));
                        return k > 0.003f && k < 0.0185f && u < 0.95f && u > 0.12f ? F.Mix(F.Mul(pl["ink"], 1.6f), c, 0.35f * F.Abs(sv)) : c;
                    case FeatherGroup.Primary: case FeatherGroup.Secondary: return F.Mix(pl["secondary"], pl["cream"], (int)(u * 9 + f.Index) % 2 == 0 ? 0.45f : 0f);
                    case FeatherGroup.GreaterCovert: case FeatherGroup.MedianCovert: return F.Mix(F.Mix(pl["covert"], pl["cream"], 0.55f * n), pl["breast"], F.Smooth(0.75f, 1f, u) * 0.8f);
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.BeakGape = 18f * F.Deg; s.Beak = BeakStyle.Hooked; s.BeakHook = 0.2f;
            s.Head = PheasantHead();
            s.Body = new BirdBodyProfile
            {
                Axis = new ProfileCurve(0, 0.030f, 0.4f, 0.004f, 1f, -0.010f), NeckRadius = new ProfileCurve(0, 0.062f, 0.2f, 0.048f, 0.45f, 0.035f, 0.75f, 0.0285f, 1f, 0.024f), NeckOval = 1.10f,
                BreastFeather = 0.024f, BellyFeather = 0.032f, BackFeather = 0.036f, TailCovert = 0.085f, FeatherAspect = 0.74f, Lift = 0.06f,
                HackleHead = 0.019f, HackleBase = 0.028f, HackleAspect = 0.45f, HackleLift = 0.05f, HackleEnd = 0.03f, EdgeLight = 0f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.028f, ThighEnd = 0.92f, FoldedSecondary = 72f, ClawCurve = 40f, FlightWidth = 1.15f,
                TailLength = x => { float a = F.Abs(x); return a < 0.09f ? 1f : F.Lerp(0.72f, 0.17f, F.Pow(a, 0.55f)); },
                // copper scales with a black edge, spots on the flanks, cream chevrons on the back
                Mark = (ref CardStyle st, float t, float up, float rnd) =>
                {
                    if (t == 0.9f) return; // the neck asks with a fixed t
                    if (up < 0.35f && up > -0.75f && t > 0.25f) { st.Tip = F.Mul(st.Tip, 1.1f); st.Edge = F.Mul(st.Tip, 0.10f); st.Edge.W = t > 0.65f || rnd > 0.35f ? 1 : 0; }
                    else if (up >= 0.35f && t > 0.33f) { st.Base = F.Mul(st.Tip, 0.35f); st.Edge = rnd > 0.5f ? L(0xE4D2AC) : F.Mul(st.Tip, 0.3f); st.Edge.W = 1; }
                    if (t < 0.33f && up > -0.1f) { st.Taper = 0.3f; st.Len *= 1.5f; st.Width *= 0.7f; st.Edge.W = 0; } // loose hair-like rump
                },
            };
            Egg(s.Body, 0.094f, 0.092f, 0.112f, 0.60f, 0.62f);
            s.BodyW = 0.094f; s.BodyTop = 0.092f; s.BodyBot = 0.112f; s.HipX = 0.44f; HipAt(s, -0.004f, -0.070f, 0.152f);
            s.Finish = (m, pl, q) =>
            {
                if (q != null)
                {
                    SkinEdge(m, 0.2f); NapeRows(m, pl, q, 0.7f, 0.32f);
                    BodyRows(m, pl, q, 0.99f, 0.95f, 0.020f, 0.72f, s.Body.Mark, 92);
                    Cloak(m, q, 0.80f, 0.42f, 0.16f, 0.062f, 0.034f, 0.95f, (t, v, u, r) => u > 0.93f ? F.Mul(pl["breast"], 0.9f) : u > 0.6f ? F.Mix(pl["cream"], pl["back"], r) : F.Mix(pl["ink"], pl["back"], 0.35f + 0.4f * r));
                }
                Iridescent(m, "neck", "head");
            };
            DeriveFar(s);
            return s;
        }

        static BirdHeadProfile PheasantHead()
        {
            var t = new PhotoTrace(500, 265, 100, false, -4f);
            Func<Vector2, float> wattle = x =>
            {
                float a = 1f - F.Sqrt((x.X - 512) * (x.X - 512) / (138f * 138f) + (x.Y - 262) * (x.Y - 262) / (88f * 88f)), b = 1f - F.Sqrt((x.X - 527) * (x.X - 527) / (82f * 82f) + (x.Y - 388) * (x.Y - 388) / (96f * 96f));
                return Math.Max(a, b);
            };
            var h = new BirdHeadProfile
            {
                Scale = 0.0190f, NeckJoint = new Vector2(-1.15f, -1.35f), ZBack = -2.15f, ZBill = 1.66f,
                Crown = t.Line(286, 330, 296, 285, 330, 245, 365, 208, 430, 173, 500, 157, 580, 157, 632, 178, 672, 214, 690, 240),
                Throat = new ProfileCurve(-2.15f, -1.2f, -1.9f, -1.85f, -1.3f, -2.25f, -0.5f, -2.42f, 0.3f, -2.35f, 0.9f, -2.10f, 1.35f, -1.72f, 1.66f, -1.05f),
                HalfWidth = new ProfileCurve(-2.15f, 0.05f, -1.95f, 0.60f, -1.4f, 0.98f, -0.6f, 1.12f, 0.2f, 1.02f, 0.8f, 0.78f, 1.3f, 0.52f, 1.66f, 0.38f),
                WidestY = new ProfileCurve(-2.15f, -0.7f, -0.8f, -0.65f, 0.4f, -0.70f, 1.66f, -0.35f),
                BrowY = new ProfileCurve(-2.2f, 0.45f, 1.7f, 0.25f), BrowOut = new ProfileCurve(-1f, 0f, -0.2f, 0.04f, 0.4f, 0.04f, 1f, 0f), MouthY = new ProfileCurve(-2.2f, -0.8f, 0.9f, -0.72f, 1.3f, -0.66f, 1.66f, -0.58f),
                GapeZ = 1.15f, LipBack = 0f, OrbitDepth = 0.05f, LoreDepth = 0.02f, CheekOut = 0.10f,
                IrisR = 0.27f, EyeballR = 0.42f, EyeForward = 18f, EyeDown = 0f, LidOpen = 1.06f, UpperLid = 0.98f, LidSlant = 0f, LowerLid = 1.02f, LidColor = L(0xD8A79A), LidEdgeColor = L(0x5A3630), LoreColorEye = L(0xC9201B), LoreColor = L(0xC9201B),
                Warp = p => { float k = F.Smooth(0f, 0.25f, wattle(t.Px(p))) * F.Smooth(0.35f, 0.6f, F.Abs(p.X)); if (k > 0) p.X += (p.X > 0 ? 1 : -1) * k * (0.09f + 0.012f * F.Sin(p.Z * 34f) * F.Sin(p.Y * 31f)); return p; }, // swollen skin
                BareSkin = p => F.Abs(p.X) > 0.3f && wattle(t.Px(p)) > 0,
                BareColor = p => { var x = t.Px(p); var c = F.Mul(L(0xB81C18), 0.70f + 0.60f * F.Hash((int)(x.X / 7), (int)(x.Y / 7), 3)); return F.Mix(c, L(0x101820), F.Smooth(1.1f, 0.6f, F.Sqrt((x.X - 455) * (x.X - 455) / 1700f + (x.Y - 312) * (x.Y - 312) / 160f))); },
                BillWidth = new ProfileCurve(0, 0.47f, 0.25f, 0.34f, 0.5f, 0.25f, 0.75f, 0.17f, 0.92f, 0.09f, 1f, 0.015f), BillSquare = 1.95f, LowerWidth = new ProfileCurve(0, 0.40f, 0.3f, 0.30f, 0.7f, 0.18f, 1f, 0.03f), LowerHingeZ = 0.9f,
                BillColor = (u, d) => F.Mix(L(0xC9C5B0), L(0xE8E4D2), F.Smooth(0f, 0.4f, u)), LowerColor = (u, d) => L(0xD6D2BE),
                Nostril = new Vector2(0.16f, 0.62f), NostrilLen = 0.16f, NostrilWid = 0.04f, NostrilSlant = -20f,
                FeatherLen = p => F.Lerp(0.28f, 0.72f, F.Smooth(1.2f, -1.4f, p.Z)), FeatherAspect = p => 0.32f, FeatherLift = p => 0.05f,
                Flow = p => new Vector3(0, -0.15f - 0.6f * F.Smooth(0.3f, -1.0f, p.Y) - 0.7f * F.Smooth(-0.8f, -1.9f, p.Z), -1f),
                Plumage = (pl, p) => pl["head"],
                Tufts = new[] { new BirdTuft { From = new Vector2(-1.25f, 40f), To = new Vector2(-1.55f, 62f), Count = 6, LenFrom = 0.9f, LenTo = 1.15f, Aspect = 0.24f, Taper = 0.35f, Dir = new Vector3(0.10f, 0.02f, -1f), Bend = new Vector3(0, 0.05f, 0), Spread = 0.08f, BaseSlot = "head", TipSlot = "head" } },
            };
            t.Bill(h, new float[] { 676, 228, 700, 236, 745, 257, 800, 290, 826, 320, 838, 352 }, new float[] { 655, 334, 720, 322, 785, 330, 820, 344, 837, 353 }, new float[] { 650, 336, 720, 325, 785, 333, 818, 344 }, new float[] { 660, 366, 700, 356, 750, 348, 818, 348 });
            SeatEye(h, 0.40f);
            return h;
        }
    }
}
