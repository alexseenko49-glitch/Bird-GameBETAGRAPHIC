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
        /// Canada goose (Branta canadensis): long black "stocking" ending sharply on the pale breast, white chin strap running up behind the eye,
        /// wedge-shaped head that slopes straight into a black bill with a nail and lamellae; brown back in neat pale-edged rows, white rear.
        /// Head units: 100 px of a side portrait, eye at the origin.
        /// </summary>
        public static BirdSpec CanadaGoose()
        {
            var s = new BirdSpec { Id = "wild_goose", Name = "Wild Goose", Playable = false, Swims = true, FlapHz = 3.2f, GlideTendency = 0.35f, Gait = GaitStyle.Waddle, StrideLength = 0.14f };
            s.BodyLen = 0.58f; s.BodyW = 0.132f; s.BodyTop = 0.115f; s.BodyBot = 0.13f; s.BodySuper = 2.15f; s.Posture = 10f * F.Deg;
            NeckPath(s, new Vector2(0.190f, 0.035f), new Vector2(0.285f, 0.10f), new Vector2(0.150f, 0.225f), new Vector2(0.212f, 0.292f));
            s.FlyNeck = 1.0f;
            s.Iris = L(0x1E1410);
            s.HalfSpan = 0.80f; s.ArmFrac = 0.46f; s.Chord = 0.25f; s.PrimaryLen = 0.37f; s.TipRound = 0.25f; s.Fingers = 0.3f; s.Secondaries = 16; s.Primaries = 10;
            s.ShoulderX = 0.66f; s.ShoulderY = 0.42f; s.ShoulderZ = 0.24f;
            s.TailCount = 16; s.TailLen = 0.135f; s.TailW = 0.050f; s.TailSpread = 34f * F.Deg; s.TailShape = 0.22f; s.TailDroop = 2f * F.Deg;
            s.HipHeight = 0.155f; s.HipX = 0.48f; s.HipY = -0.50f; s.HipZ = -0.04f; s.Tibia = 0.098f; s.Tarsus = 0.082f; s.LegR = 0.0085f; s.ThighR = 0.036f; s.ToeLen = 0.085f; s.ClawLen = 0.010f; s.TalonThick = 0.95f; s.Toes = ToeLayout.Webbed;
            s.TuckY = 0.05f; s.TuckZ = 1.5f; s.TuckToes = 2.4f;

            var p = s.Palette;
            p.Set("back", L(0x5E4E3E)).Set("belly", L(0xB9A78F)).Set("breast", L(0xCDBBA3)).Set("flank", L(0x8D7962)).Set("rump", L(0x26211D)).Set("undertail", L(0xF3F0E9)).Set("neck", L(0x100F10)).Set("head", L(0x100F10)).Set("chin", L(0xF1ECE2))
             .Set("covert", L(0x64533F)).Set("fringe", L(0xBFA98B)).Set("secondary", L(0x473B30)).Set("tertial", L(0x57483A)).Set("primary", L(0x2A2521)).Set("tail", L(0x171513)).Set("beak", L(0x17161A)).Set("beak_tip", L(0x232226)).Set("cere", L(0x17161A))
             .Set("legs", L(0x26252A)).Set("claw", L(0x141414)).Set("thigh", L(0x9C8870)).Set("underwing", L(0x7A6B5A));
            s.PrimarySlots = new[] { "back", "belly", "breast", "covert", "secondary", "tertial", "flank" };
            s.SecondarySlots = new[] { "neck", "head", "tail" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                Vector4 low = F.Mix(pl["belly"], pl["breast"], F.Smooth(0.55f, 0.85f, t));
                low = F.Mix(low, pl["flank"], F.Smooth(-0.75f, -0.15f, up) * F.Smooth(0.95f, 0.75f, t));
                Vector4 c = F.Mix(low, pl["back"], F.Smooth(0.05f, 0.45f, up) * F.Smooth(1.02f, 0.86f, t));
                return F.Mix(c, pl["undertail"], F.Smooth(0.34f, 0.26f, t) * F.Smooth(0.35f, 0.1f, up));
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["breast"], pl["neck"], F.Smooth(0.19f, 0.215f, t + 0.05f * up));
            s.HeadColor = (pl, n, up) => F.Mix(pl["head"], pl["chin"], F.Smooth(0.25f, 0.5f, F.Abs(n.X)) * F.Smooth(0.1f, -0.1f, n.Y) * F.Smooth(-0.75f, -0.45f, n.Z) * F.Smooth(0.5f, 0.2f, n.Z));
            s.FeatherColor = (pl, f, u, sv) =>
            {
                var c = BirdSpec.DefaultFeather(pl, f, u, sv);
                if (f.Group == FeatherGroup.GreaterCovert || f.Group == FeatherGroup.MedianCovert || f.Group == FeatherGroup.Tertial) c = F.Mix(c, pl["fringe"], F.Smooth(0.82f, 1.0f, u) * (f.Group == FeatherGroup.MedianCovert ? 0.45f : 0.8f));
                return c;
            };
            s.FeatherBands = g => g == FeatherGroup.GreaterCovert || g == FeatherGroup.MedianCovert || g == FeatherGroup.Tertial ? new[] { 0.84f } : null;
            s.BeakGape = 18f * F.Deg; s.BeakTipFrom = 0.85f; s.Beak = BeakStyle.Flat;
            s.Head = GooseHead();
            s.Body = new BirdBodyProfile
            {
                Axis = new ProfileCurve(0, 0.030f, 0.4f, 0.004f, 1f, -0.012f),
                NeckRadius = new ProfileCurve(0, 0.066f, 0.15f, 0.050f, 0.35f, 0.036f, 0.65f, 0.0265f, 0.9f, 0.0250f, 1f, 0.022f), NeckOval = 1.08f,
                BreastFeather = 0.040f, BellyFeather = 0.050f, BackFeather = 0.055f, TailCovert = 0.09f, FeatherAspect = 0.70f, Lift = 0.06f,
                HackleHead = 0.024f, HackleBase = 0.036f, HackleAspect = 0.40f, HackleLift = 0.04f, HackleEnd = 0.04f,
                EdgeLight = 0.75f, UnderTailCovert = "undertail", UpperTailCovert = "undertail", ThighFeather = 0.040f, FoldedSecondary = 76f, ClawCurve = 30f,
            };
            s.Body.MidSleek = 1f;
            Egg(s.Body, 0.134f, 0.116f, 0.130f, 0.58f, 0.75f);
            s.Finish = (m, pl, q) =>
            {
                if (q == null) return;
                NapeRows(m, pl, q, 0.65f, 0.38f); BodyRows(m, pl, q, 0.99f, 0.95f, 0.034f, 0.62f, null, 92);
                Cloak(m, q, 0.80f, 0.28f, 0.165f, 0.105f, 0.052f, 0.95f, (t, v, u, r) => F.Mix(F.Mul(pl["back"], 0.85f + 0.3f * r), pl["fringe"], 0.65f * F.Smooth(0.86f, 1f, u)));
            };
            DeriveFar(s);
            return s;
        }

        static BirdHeadProfile GooseHead()
        {
            var h = new BirdHeadProfile
            {
                Scale = 0.0256f, NeckJoint = new Vector2(-1.35f, -1.15f), ZBack = -2.55f, ZBill = 1.58f,
                Crown = new ProfileCurve(-2.55f, -0.75f, -2.35f, -0.15f, -1.92f, 0.38f, -1.22f, 0.80f, -0.32f, 0.96f, 0.38f, 0.91f, 0.98f, 0.66f, 1.58f, 0.26f),
                Throat = new ProfileCurve(-2.55f, -1.3f, -2.35f, -1.85f, -1.8f, -2.25f, -1.1f, -2.28f, -0.4f, -2.12f, 0.2f, -1.84f, 0.8f, -1.52f, 1.58f, -1.18f),
                HalfWidth = new ProfileCurve(-2.55f, 0.05f, -2.35f, 0.55f, -1.8f, 0.92f, -1.0f, 1.08f, -0.2f, 1.02f, 0.5f, 0.84f, 1.1f, 0.68f, 1.58f, 0.60f),
                WidestY = new ProfileCurve(-2.55f, -0.9f, -1f, -0.75f, 0f, -0.60f, 1f, -0.62f, 1.58f, -0.72f),
                SquareTop = new ProfileCurve(-2.5f, 2f, 0f, 2.15f, 1.58f, 2.0f), SquareBottom = new ProfileCurve(-2.5f, 2f, 0.4f, 2.2f, 1.58f, 2.8f),
                BrowY = new ProfileCurve(-2.5f, 0.30f, 1.6f, 0.28f), BrowOut = new ProfileCurve(-1.2f, 0f, -0.3f, 0.04f, 0.4f, 0.04f, 1.1f, 0f),
                MouthY = new ProfileCurve(-2.5f, -1.1f, 0.9f, -1.02f, 1.35f, -0.98f, 1.58f, -0.95f),
                GapeZ = 1.25f, LipBack = 0f, OrbitDepth = 0.10f, LoreDepth = 0.08f, CheekOut = 0.07f,
                IrisR = 0.20f, EyeballR = 0.34f, EyeForward = 18f, EyeDown = 0f, LidOpen = 1.04f, UpperLid = 0.92f, LidSlant = 0.05f, LowerLid = 0.98f,
                LidColor = L(0x2A2320), LidEdgeColor = L(0x4A3C32), LoreColorEye = L(0x141214), LoreColor = L(0x141214),
                CulmenZ = new ProfileCurve(0, 1.52f, 0.27f, 2.14f, 0.50f, 2.64f, 0.72f, 3.12f, 0.88f, 3.48f, 0.96f, 3.64f, 1f, 3.70f),
                CulmenY = new ProfileCurve(false, 0, 0.27f, 0.27f, -0.04f, 0.50f, -0.24f, 0.72f, -0.36f, 0.88f, -0.40f, 0.96f, -0.50f, 1f, -0.66f),
                TomiumZ = new ProfileCurve(0, 1.50f, 0.27f, 2.10f, 0.50f, 2.60f, 0.72f, 3.09f, 0.88f, 3.45f, 0.96f, 3.62f, 1f, 3.69f),
                TomiumY = new ProfileCurve(0, -0.95f, 0.27f, -0.90f, 0.50f, -0.86f, 0.72f, -0.80f, 0.88f, -0.77f, 0.96f, -0.78f, 1f, -0.76f),
                BillWidth = new ProfileCurve(0, 0.60f, 0.2f, 0.53f, 0.45f, 0.47f, 0.7f, 0.42f, 0.84f, 0.37f, 0.93f, 0.27f, 0.98f, 0.13f, 1f, 0.02f), BillSquare = 2.15f,
                LowerTopZ = new ProfileCurve(0, 1.40f, 1f, 3.56f), LowerTopY = new ProfileCurve(0, -0.95f, 0.5f, -0.86f, 1f, -0.77f),
                LowerBottomY = new ProfileCurve(0, -1.20f, 0.4f, -1.07f, 0.8f, -0.95f, 1f, -0.82f), LowerWidth = new ProfileCurve(0, 0.58f, 0.3f, 0.48f, 0.7f, 0.38f, 0.9f, 0.25f, 1f, 0.05f),
                BillColor = (u, d) => F.Mix(L(0x17161A), L(0x3A383C), F.Smooth(0.86f, 0.92f, u) * F.Smooth(0.5f, 0.8f, d)),
                Nostril = new Vector2(0.36f, 0.62f), NostrilLen = 0.19f, NostrilWid = 0.055f, NostrilSlant = 6f, LowerHingeZ = 1.0f,
                FeatherLen = p => F.Lerp(0.40f, 0.78f, F.Smooth(1.0f, -1.6f, p.Z)) * (1f - 0.35f * F.Exp(-(p.Y * p.Y + p.Z * p.Z) / 0.2f)),
                FeatherAspect = p => 0.40f, FeatherLift = p => 0.045f,
                Flow = p => new Vector3(0, -0.2f - 0.7f * F.Smooth(0.5f, -1.0f, p.Y) - 0.8f * F.Smooth(-1.0f, -2.2f, p.Z), -1f),
                Plumage = (pl, p) =>
                {
                    // chin strap: from under the chin up behind the eye, with a slanting upper edge and a steep rear edge
                    float n = 0.05f * F.Sin(p.Y * 17f + p.Z * 9f);
                    float a = -1.46f + (1.0f - p.Z) * 0.50f - p.Y + n, b = p.Z - (-2.02f + (-0.50f - p.Y) * 0.48f) + n, c = 1.08f - p.Z;
                    return F.Mix(pl["head"], pl["chin"], F.Smooth(-0.03f, 0.03f, a) * F.Smooth(-0.03f, 0.03f, b) * F.Smooth(-0.05f, 0.05f, c));
                },
            };
            SeatEye(h, 0.42f);
            return h;
        }
    }
}
