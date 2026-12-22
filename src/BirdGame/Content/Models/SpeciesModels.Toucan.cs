using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Toco toucan (Ramphastos toco): 0.60 m with a 19 cm bill, 1.1 m span. The bill is as deep as the head and as long as the body: thin-walled,
        /// flat-sided, arched, orange with a red ridge and cutting edge, a black oval at the tip and a black band at the base. Bare orange skin and a
        /// cobalt eye ring; white bib, black body, white rump, red vent. Head units: 27 px of a side-view photograph.
        /// </summary>
        public static BirdSpec TocoToucan()
        {
            var s = new BirdSpec { Id = "toucan", Name = "Toucan", Playable = true, FlapHz = 5f, GlideTendency = 0.25f, Gait = GaitStyle.Hop, Undulating = 0.35f, StrideLength = 0.07f };
            s.BodyLen = 0.265f; s.BodyW = 0.063f; s.BodyTop = 0.053f; s.BodyBot = 0.066f; s.Posture = 34f * F.Deg;
            s.NeckBase = new Vector3(0, 0.014f, 0.080f); s.NeckEnd = new Vector3(0, 0.054f, 0.046f); s.NeckBend = new Vector3(0, 0.020f, 0.032f);
            s.Iris = C(0x3A2214);
            s.HalfSpan = 0.44f; s.ArmFrac = 0.44f; s.Chord = 0.205f; s.PrimaryLen = 0.215f; s.Fingers = 0.35f; s.TipRound = 0.95f; s.Primaries = 10; s.Secondaries = 12;
            s.ShoulderX = 0.70f; s.ShoulderY = 0.45f; s.ShoulderZ = 0.25f;
            s.TailCount = 10; s.TailLen = 0.155f; s.TailW = 0.040f; s.TailSpread = 11f * F.Deg; s.TailShape = 0.06f; s.TailDroop = 2f * F.Deg;
            s.HipHeight = 0.098f; s.HipX = 0.46f; s.HipY = -0.42f; s.HipZ = -0.04f; s.Tibia = 0.062f; s.Tarsus = 0.050f; s.LegR = 0.0052f; s.ThighR = 0.0210f; s.ToeLen = 0.042f; s.ClawLen = 0.013f; s.Toes = ToeLayout.Zygodactyl;
            s.TuckY = 0.05f; s.TuckZ = 1.1f; s.TuckToes = 1.9f;
            var p = s.Palette;
            p.Set("back", 0x0C0C0F).Set("belly", 0x0D0D10).Set("breast", 0x0D0D10).Set("head", 0x0B0B0E).Set("bib", 0xEFE9DA).Set("bib_edge", 0xE8C860).Set("covert", 0x0D0D11).Set("secondary", 0x0C0C10).Set("tertial", 0x0D0D11).Set("primary", 0x0D0D10)
             .Set("tail", 0x0C0C0F).Set("undertail", 0xB8161C).Set("rump", 0xE9E7E1).Set("eyering", 0x2A46B4).Set("face", 0xE07A16)
             .Set("beak", 0xE8790F).Set("beak_lower", 0xDA5A12).Set("beak_tip", 0x111113).Set("beak_ridge", 0xB4281C).Set("beak_base", 0xEFA81A).Set("cere", 0x121214).Set("legs", 0x5C7898).Set("claw", 0x1C1C1E).Set("underwing", 0x141417).Set("thigh", 0x0D0D10);
            s.PrimarySlots = new[] { "back", "head", "belly", "breast", "covert", "secondary", "tertial", "primary", "tail", "thigh" };
            s.SecondarySlots = new[] { "beak", "beak_lower", "beak_base" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                float bib = F.Smooth(0.80f, 0.86f, t) * F.Smooth(0.35f, 0.18f, up), edge = F.Smooth(0.755f, 0.79f, t) * F.Smooth(0.30f, 0.1f, up);
                var c = F.Mix(F.Mix(pl["back"], pl["undertail"], edge), pl["bib"], bib);
                c = F.Mix(c, pl["undertail"], F.Smooth(0.25f, 0.19f, t) * F.Smooth(0.05f, -0.2f, up));
                return F.Mix(c, pl["rump"], F.Smooth(0.27f, 0.21f, t) * F.Smooth(0.2f, 0.45f, up));
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["bib"], pl["bib_edge"], F.Smooth(0.35f, 0.05f, t) * 0.35f), pl["head"], F.Smooth(0.30f, 0.44f, up));
            s.FeatherColor = (pl, f, u, sv) => f.Group == FeatherGroup.Tail ? pl["tail"] : f.Group == FeatherGroup.Plume ? pl["rump"] : BirdSpec.DefaultFeather(pl, f, u, sv);
            s.Beak = BeakStyle.Pointed; s.BeakHook = 0.15f; s.BeakTipFrom = 0.82f; s.BeakGape = 14f * F.Deg; s.EyeRingColor = p["eyering"];

            var b = s.Body = new BirdBodyProfile
            {
                NeckOval = 1.10f, BreastFeather = 0.020f, BellyFeather = 0.027f, BackFeather = 0.024f, TailCovert = 0.050f, FeatherAspect = 0.48f, Lift = 0.06f,
                HackleHead = 0.0120f, HackleBase = 0.0220f, HackleAspect = 0.26f, HackleLift = 0.06f, HackleEnd = 0.10f,
                EdgeLight = 0.08f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.025f, FoldedSecondary = 82f, ClawCurve = 80f,
            };
            BodyLoft(b, 0.063f, 0.053f, 0.066f, 0.62f, 0.42f, 0.012f); NeckLoft(b, 0.053f, 0.0375f, 0.0270f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0172f, NeckJoint = new Vector2(-1.25f, -1.10f), ZBack = -3.0f, ZBill = 1.05f,
                Crown = new ProfileCurve(-3.0f, -0.9f, -2.8f, -0.30f, -2.3f, 0.25f, -1.6f, 0.72f, -0.9f, 1.05f, -0.2f, 1.28f, 0.4f, 1.40f, 0.8f, 1.45f, 1.05f, 1.45f),
                Throat = new ProfileCurve(-3.0f, -1.3f, -2.8f, -1.85f, -2.0f, -2.25f, -1.0f, -2.35f, -0.1f, -2.25f, 0.6f, -2.02f, 1.05f, -1.82f),
                HalfWidth = new ProfileCurve(-3.0f, 0.05f, -2.8f, 0.65f, -2.3f, 1.05f, -1.5f, 1.28f, -0.7f, 1.30f, 0f, 1.20f, 0.5f, 1.12f, 1.05f, 1.06f),
                WidestY = new ProfileCurve(-3.0f, -1.05f, -1.5f, -0.75f, 0f, -0.45f, 1.05f, -0.2f),
                SquareTop = new ProfileCurve(-3f, 2f, 1.05f, 2.15f), SquareBottom = new ProfileCurve(-3f, 2f, 1.05f, 2.15f),
                BrowY = new ProfileCurve(-3.0f, 0.45f, -1.2f, 0.75f, 1.05f, 0.80f),
                MouthY = new ProfileCurve(-3.0f, -1.2f, 0f, -0.95f, 0.75f, -0.75f, 1.05f, -0.66f),
                GapeZ = 0.80f, LipBack = 0f, OrbitDepth = 0f, LoreDepth = 0f, CheekOut = 0f,
                CulmenZ = new ProfileCurve(false, 0, 0.95f, 0.15f, 2.45f, 0.32f, 4.25f, 0.5f, 6.15f, 0.68f, 7.95f, 0.82f, 9.25f, 0.92f, 9.98f, 0.97f, 10.22f, 1f, 10.28f),
                CulmenY = new ProfileCurve(false, 0, 1.44f, 0.15f, 1.86f, 0.32f, 2.02f, 0.5f, 1.88f, 0.68f, 1.42f, 0.82f, 0.72f, 0.92f, -0.10f, 0.97f, -0.78f, 1f, -1.38f),
                TomiumZ = new ProfileCurve(0, 0.95f, 0.32f, 4.0f, 0.6f, 6.8f, 0.8f, 8.8f, 0.93f, 9.85f, 1f, 10.25f), TomiumY = new ProfileCurve(0, -0.66f, 0.32f, -0.42f, 0.6f, -0.32f, 0.8f, -0.48f, 0.93f, -0.88f, 1f, -1.40f),
                BillWidth = new ProfileCurve(0, 1.02f, 0.2f, 0.96f, 0.5f, 0.80f, 0.75f, 0.58f, 0.9f, 0.36f, 0.97f, 0.18f, 1f, 0.02f), BillSquare = 2.5f,
                LowerTopZ = new ProfileCurve(0, 0.90f, 1f, 9.9f), LowerTopY = new ProfileCurve(0, -0.64f, 0.34f, -0.40f, 0.65f, -0.30f, 0.85f, -0.46f, 1f, -0.92f),
                LowerBottomY = new ProfileCurve(0, -1.80f, 0.17f, -1.92f, 0.4f, -1.66f, 0.7f, -1.22f, 0.9f, -1.08f, 1f, -1.06f), LowerWidth = new ProfileCurve(0, 1.00f, 0.2f, 0.90f, 0.5f, 0.68f, 0.8f, 0.42f, 0.95f, 0.20f, 1f, 0.04f),
                NostrilLen = 0f,
            };
            RoundEye(h, 0.285f, 0.50f, 0x2A46B4, 0x14205A, 0x2A46B4, 16f);
            HeadFeathers(h, 0.24f, 0.24f, 0.36f, 0.80f, 0.40f, 0.60f, 0.24f, 0.06f, 0.3f);
            // bare skin: an orange patch round the eye that reaches the bill
            h.BareSkin = q => F.Abs(q.X) > 0.4f && q.Z < 1.06f && (q.Y * q.Y / 0.92f + F.Pow(Math.Min(0f, q.Z - 0.25f), 2f) / 0.80f) < 1f;
            h.BareColor = q =>
            {
                float r = F.Sqrt(q.Y * q.Y + q.Z * q.Z);
                return F.Mix(s.Palette["eyering"], F.Mul(s.Palette["face"], 0.94f + 0.06f * F.Sin(q.Y * 24f + q.Z * 9f)), F.Smooth(0.50f, 0.58f, r));
            };
            HeadMap(s, h, (pl, q) => F.Mix(pl["bib"], pl["head"], F.Smooth(-0.05f, 0.05f, q.Y - F.Lerp(-0.80f, 0.10f, F.Smooth(0.1f, -1.0f, q.Z)) + 1.5f * F.Smooth(-1.2f, -2.4f, q.Z))));
            h.BillColor = (u, v) =>
            {
                var c = F.Mix(F.Mix(s.Palette["beak_ridge"], s.Palette["beak"], F.Smooth(0.02f, 0.30f, v)), s.Palette["beak_base"], F.Smooth(0.35f, 0.70f, v) * F.Smooth(0.95f, 0.55f, u) * 0.85f);
                c = F.Mix(c, s.Palette["beak_ridge"], F.Smooth(0.93f, 0.985f, v) * 0.85f);
                // black oval on the side of the tip, reaching the very point
                float du = (u - 0.90f) / 0.155f, dv = (v - 0.50f) / 0.60f, oval = F.Smooth(1.08f, 0.94f, F.Sqrt(du * du + dv * dv));
                return F.Mix(c, s.Palette["beak_tip"], F.Clamp01(Math.Max(oval, F.Smooth(0.965f, 0.98f, u)) + F.Smooth(0.042f, 0.034f, u)));
            };
            h.LowerColor = (u, v) => F.Mix(F.Mix(s.Palette["beak_lower"], s.Palette["beak_ridge"], F.Smooth(0.25f, 0.9f, u) * 0.75f), s.Palette["beak_tip"], F.Smooth(0.02f, -0.02f, u - 0.05f - 0.17f * v * v));
            s.Head = h; DeriveFar(s);
            s.Finish = (m, pal, q) => { BillFringe(m, s, pal, q, 60, 2f, 52f, a => 0.22f, 0.3f); BillFringe(m, s, pal, q, 40, 128f, 178f, a => 0.24f, 0.3f); };
            return s;
        }
    }
}
