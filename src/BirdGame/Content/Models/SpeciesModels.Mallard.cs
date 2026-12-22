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
        /// Mallard (Anas platyrhynchos), drake in breeding plumage: steep forehead and full rounded nape, glossy green head over a white ring, purple-brown
        /// breast, pale vermiculated flanks, black rear with curled feathers, flat yellow bill that widens towards the nail, orange feet, blue speculum.
        /// Head units: 100 px of an enlarged side photograph.
        /// </summary>
        public static BirdSpec MallardDrake()
        {
            var s = new BirdSpec { Id = "mallard", Name = "Mallard", Playable = false, Swims = true, FlapHz = 5.5f, GlideTendency = 0.1f, Gait = GaitStyle.Waddle, StrideLength = 0.09f };
            s.BodyLen = 0.355f; s.BodySuper = 2.15f; s.Posture = 12f * F.Deg;
            NeckPath(s, new Vector2(0.126f, 0.034f), new Vector2(0.162f, 0.072f), new Vector2(0.112f, 0.098f), new Vector2(0.128f, 0.130f));
            s.FlyNeck = 0.85f;
            s.Iris = L(0x2A1B12);
            s.HalfSpan = 0.45f; s.ArmFrac = 0.45f; s.Chord = 0.145f; s.PrimaryLen = 0.21f; s.TipRound = 0.15f; s.Secondaries = 13; s.Primaries = 10;
            s.ShoulderX = 0.68f; s.ShoulderY = 0.42f; s.ShoulderZ = 0.22f;
            s.TailCount = 18; s.TailLen = 0.082f; s.TailW = 0.030f; s.TailSpread = 40f * F.Deg; s.TailShape = 0.35f; s.TailDroop = -3f * F.Deg;
            s.Tibia = 0.062f; s.Tarsus = 0.046f; s.LegR = 0.0048f; s.ThighR = 0.021f; s.ToeLen = 0.056f; s.ClawLen = 0.007f; s.TalonThick = 0.95f; s.Toes = ToeLayout.Webbed;
            s.TuckY = 0.05f; s.TuckZ = 1.45f; s.TuckToes = 2.4f;

            var p = s.Palette;
            p.Set("head", new Vector4(0.03f, 0.27f, 0.135f, 1)).Set("ring", L(0xF4F3EF)).Set("breast", L(0x5C3527)).Set("belly", L(0xCBC7C0)).Set("flank", L(0xC2BDB5)).Set("back", L(0x7F766D)).Set("rump", L(0x121316)).Set("undertail", L(0x121316)).Set("tail", L(0xD8D3CB))
             .Set("covert", L(0x8E8780)).Set("secondary", new Vector4(0.10f, 0.13f, 0.62f, 1)).Set("tertial", L(0xA79D92)).Set("primary", L(0x5F5852)).Set("primary_covert", L(0x7A736B)).Set("underwing", L(0xDCD9D4))
             .Set("beak", L(0xD5BC3A)).Set("beak_tip", L(0x2A2620)).Set("beak_lower", L(0xC9A63A)).Set("cere", L(0xD5BC3A)).Set("legs", L(0xF2934A)).Set("claw", L(0x2A2018)).Set("thigh", L(0xCFCBC5));
            s.PrimarySlots = new[] { "back", "belly", "flank", "covert", "tertial", "thigh" };
            s.SecondarySlots = new[] { "head", "secondary" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                Vector4 c = F.Mix(pl["belly"], pl["flank"], F.Smooth(-0.7f, 0f, up)); c = F.Mix(c, pl["back"], F.Smooth(0.30f, 0.55f, up));
                c = F.Mix(c, pl["breast"], F.Smooth(0.72f, 0.76f, t + 0.06f * up)); return F.Mix(c, pl["rump"], F.Smooth(0.27f, 0.23f, t - 0.06f * F.Smooth(0.2f, 0.8f, up)));
            };
            // the head colour of the neck part starts above a narrow white collar that stays open on the nape
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["breast"], pl["ring"], F.Smooth(0.34f, 0.36f, t) * F.Smooth(0.85f, 0.7f, up)), pl["head"], F.Smooth(0.42f, 0.45f, t));
            s.HeadColor = (pl, n, up) => pl["head"];
            s.FeatherBands = g => g == FeatherGroup.Secondary ? new[] { 0.80f, 0.84f, 0.90f, 0.94f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                if (f.Group == FeatherGroup.Secondary && f.Frac > 0.62f) return pl["primary"];
                if (f.Group == FeatherGroup.Secondary) return u > 0.92f ? pl["ring"] : u > 0.82f ? L(0x0E0E12) : pl["secondary"];
                if (f.Group == FeatherGroup.GreaterCovert) return u > 0.92f ? L(0x0E0E12) : u > 0.74f ? pl["ring"] : pl["covert"];
                if (f.Group == FeatherGroup.Tail) return F.Mix(L(0x8E8880), pl["tail"], F.Smooth(0.2f, 0.6f, f.Frac));
                return BirdSpec.DefaultFeather(pl, f, u, sv);
            };
            s.BeakGape = 18f * F.Deg; s.Beak = BeakStyle.Flat;
            s.Head = MallardHead();
            s.Body = new BirdBodyProfile
            {
                Axis = new ProfileCurve(0, 0.022f, 0.4f, 0.003f, 1f, -0.008f), NeckRadius = new ProfileCurve(0, 0.050f, 0.2f, 0.040f, 0.4f, 0.033f, 0.7f, 0.0315f, 1f, 0.028f), NeckOval = 1.06f,
                BreastFeather = 0.027f, BellyFeather = 0.034f, BackFeather = 0.036f, TailCovert = 0.050f, FeatherAspect = 0.70f, Lift = 0.05f,
                HackleHead = 0.020f, HackleBase = 0.025f, HackleAspect = 0.42f, HackleLift = 0.05f, HackleEnd = 0.04f, EdgeLight = 0.12f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.024f, FoldedSecondary = 76f, ClawCurve = 35f,
                // grey flank feathers with fine wavy lines: every second row a shade darker at the tip
                Mark = (ref CardStyle st, float t, float up, float rnd) => { if (t < 0.72f && t > 0.27f && up < 0.5f) { st.Base = F.Mul(st.Tip, 0.80f); st.Edge = F.Mul(st.Tip, 0.86f + 0.10f * rnd); st.Edge.W = 1; } },
            };
            s.Body.MidSleek = 1f;
            Egg(s.Body, 0.084f, 0.076f, 0.088f, 0.57f, 0.72f);
            s.BodyW = 0.084f; s.BodyTop = 0.076f; s.BodyBot = 0.088f; s.HipX = 0.46f; HipAt(s, 0.004f, -0.054f, 0.098f);
            s.Finish = (m, pl, q) =>
            {
                if (q != null)
                {
                    NapeRows(m, pl, q, 0.8f, 0.30f); BodyRows(m, pl, q, 0.99f, 0.95f, 0.020f, 0.62f, null, 92); BillFringe(m, s, pl, q, 40, 6f, 172f, a => 0.18f, 0.3f);
                    Cloak(m, q, 0.76f, 0.34f, 0.165f, 0.075f, 0.030f, 0.8f, (t, v, u, r) => F.Mul(F.Mix(pl["back"], pl["tertial"], F.Smooth(0.35f, 1f, v)), (0.82f + 0.28f * r) * F.Lerp(0.9f, 1.05f, u)));
                    // the drake's curls: four short black feathers rolled forwards over the tail
                    var tail = m.Parts[m.IndexOf("tail")].Mesh;
                    for (int i = 0; i < 4; i++)
                    {
                        float x = ((i & 1) == 0 ? 1 : -1) * (0.004f + 0.004f * (i >> 1)); var path = new List<Vector3> { new Vector3(x, 0.012f, 0.01f) }; Vector3 at = path[0]; int n = q.Cards ? 9 : 5;
                        for (int k = 1; k <= n; k++) { float a = (-8f + 235f * F.Pow((float)k / n, 1.4f)) * F.Deg; at += new Vector3(x * 0.15f, F.Sin(a), -F.Cos(a)) * (0.062f / n); path.Add(at); }
                        Plume(tail, path, u => 0.0055f * F.Lerp(1f, 0.5f, u), Vector3.UnitY, (u, f) => BirdSurface.With(pl["rump"], BirdSurface.Feather), 1, 11 + i, 0.2f);
                    }
                }
                Iridescent(m, "head", "wing_l", "wing_r"); if (m.IndexOf("neck") >= 0) Iridescent(m, "neck");
            };
            DeriveFar(s);
            return s;
        }

        static BirdHeadProfile MallardHead()
        {
            var t = new PhotoTrace(322, 185, 100, true, -22f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0225f, NeckJoint = new Vector2(-1.55f, -1.45f), ZBack = -2.95f, ZBill = 1.02f,
                Crown = new ProfileCurve(-2.95f, -1.05f, -2.72f, -0.35f, -2.3f, 0.28f, -1.66f, 0.70f, -0.88f, 0.90f, -0.08f, 0.80f, 0.50f, 0.40f, 0.82f, 0.02f, 1.02f, -0.20f),
                Throat = new ProfileCurve(-2.95f, -1.45f, -2.7f, -2.0f, -2.0f, -2.30f, -1.1f, -2.38f, -0.3f, -2.25f, 0.4f, -1.98f, 0.75f, -1.78f, 1.02f, -1.62f),
                HalfWidth = new ProfileCurve(-2.95f, 0.05f, -2.72f, 0.62f, -2.1f, 1.08f, -1.2f, 1.26f, -0.4f, 1.18f, 0.3f, 0.86f, 0.75f, 0.60f, 1.02f, 0.46f),
                WidestY = new ProfileCurve(-2.95f, -1.2f, -1.5f, -0.95f, 0f, -0.80f, 1.02f, -0.85f), SquareBottom = new ProfileCurve(-3f, 2f, 0.3f, 2.1f, 1.02f, 2.6f),
                BrowY = new ProfileCurve(-3f, 0.30f, 1.1f, 0.0f), BrowOut = new ProfileCurve(-1f, 0f, -0.3f, 0.03f, 0.3f, 0.03f, 0.8f, 0f), MouthY = new ProfileCurve(-3f, -1.4f, 0.4f, -1.42f, 1.02f, -1.28f),
                GapeZ = 0.7f, LipBack = 0f, OrbitDepth = 0.10f, LoreDepth = 0.06f, CheekOut = 0.12f,
                IrisR = 0.215f, EyeballR = 0.34f, EyeForward = 16f, EyeDown = 0f, LidOpen = 1.03f, UpperLid = 0.90f, LidSlant = 0.05f, LowerLid = 0.96f, LidColor = L(0x1A2620), LidEdgeColor = L(0x121513), LoreColorEye = L(0x12241C), LoreColor = L(0x12241C),
                BillWidth = new ProfileCurve(0, 0.47f, 0.2f, 0.39f, 0.45f, 0.38f, 0.7f, 0.45f, 0.85f, 0.46f, 0.94f, 0.36f, 0.985f, 0.18f, 1f, 0.02f), BillSquare = 2.1f,
                LowerWidth = new ProfileCurve(0, 0.46f, 0.3f, 0.37f, 0.7f, 0.39f, 0.9f, 0.32f, 1f, 0.05f), LowerHingeZ = 0.4f,
                BillColor = (u, d) => F.Mix(F.Mix(L(0xD9BC34), L(0xC9BE58), F.Smooth(0.1f, 0.6f, u)), L(0x2B271F), F.Smooth(0.93f, 0.955f, u) * F.Smooth(0.55f, 0.8f, d)), LowerColor = (u, d) => F.Mix(L(0xCFA436), L(0xB9AE55), u),
                Nostril = new Vector2(0.22f, 0.76f), NostrilLen = 0.13f, NostrilWid = 0.045f, NostrilSlant = 10f,
                FeatherLen = p => F.Lerp(0.34f, 0.85f, F.Smooth(0.5f, -2.0f, p.Z)) * (1f - 0.5f * F.Exp(-(p.Y * p.Y + p.Z * p.Z) / 0.25f)), FeatherAspect = p => 0.30f, FeatherLift = p => 0.045f,
                Flow = p => new Vector3(0, -0.2f - 0.6f * F.Smooth(0.3f, -1.0f, p.Y) - 0.8f * F.Smooth(-1.2f, -2.6f, p.Z), -1f),
            };
            t.Bill(h, new float[] { 262, 212, 246, 236, 215, 270, 160, 312, 105, 344, 84, 362, 75, 388 }, new float[] { 290, 344, 262, 354, 200, 372, 130, 391, 88, 398, 74, 391 }, new float[] { 296, 345, 262, 356, 200, 374, 130, 393, 85, 397 }, new float[] { 300, 372, 262, 380, 200, 392, 130, 406, 82, 404 });
            SeatEye(h, 0.62f);
            return h;
        }
    }
}
