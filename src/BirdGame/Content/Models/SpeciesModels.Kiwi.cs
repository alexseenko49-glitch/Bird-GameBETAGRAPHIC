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
        /// North Island brown kiwi (Apteryx mantelli): pear-shaped body without visible wings or tail under coarse, hair-like, dark-streaked feathers;
        /// small head low in front, tiny eyes, cat-like bristles, long slightly curved ivory bill with the nostrils at its tip; thick scaly legs.
        /// Head units: 26 mm, eye at the origin.
        /// </summary>
        public static BirdSpec NorthIslandKiwi()
        {
            var s = new BirdSpec { Id = "kiwi", Name = "Kiwi", Playable = true, CanFly = false, FlapHz = 6f, GlideTendency = 0f, Gait = GaitStyle.Run, StrideLength = 0.11f };
            s.BodyLen = 0.325f; s.BodyW = 0.105f; s.BodyTop = 0.10f; s.BodyBot = 0.105f; s.BodySuper = 2.0f; s.Posture = 4f * F.Deg; s.BodyEnds = 0.4f;
            NeckPath(s, new Vector2(0.095f, 0.012f), new Vector2(0.140f, 0.040f), new Vector2(0.165f, 0.052f), new Vector2(0.196f, 0.054f));
            s.Iris = L(0x120C08);
            s.HalfSpan = 0.035f + 0.06f; s.ArmFrac = 0.5f; s.Chord = 0.03f; s.PrimaryLen = 0.022f; s.Primaries = 3; s.Secondaries = 3; s.TipRound = 0.9f;
            s.ShoulderX = 0.5f; s.ShoulderY = 0.3f; s.ShoulderZ = 0.15f;
            s.TailCount = 2; s.TailLen = 0.012f; s.TailW = 0.01f; s.TailSpread = 20f * F.Deg; s.TailDroop = 30f * F.Deg;
            s.HipHeight = 0.158f; s.HipX = 0.44f; s.HipY = -0.50f; s.HipZ = 0.03f; s.Tibia = 0.098f; s.Tarsus = 0.080f; s.LegR = 0.0098f; s.ThighR = 0.044f; s.ToeLen = 0.066f; s.ClawLen = 0.018f; s.TalonThick = 1.05f;

            var p = s.Palette;
            p.Set("back", L(0x4A3422)).Set("belly", L(0x6E5841)).Set("head", L(0x6B5A49)).Set("face", L(0x94836F)).Set("streak", L(0x2B1D12)).Set("light", L(0xA98458)).Set("neck", L(0x55432F))
             .Set("covert", L(0x4A3422)).Set("tail", L(0x4A3422)).Set("beak", L(0xDCC8AC)).Set("beak_tip", L(0xD3B79B)).Set("cere", L(0xD9BBA0)).Set("legs", L(0x8D7F72)).Set("claw", L(0x3A322C)).Set("thigh", L(0x614C36)).Set("underwing", L(0x4A3422)).Set("undertail", L(0x5E4A36)).Set("rump", L(0x4A3422));
            s.PrimarySlots = new[] { "back", "belly", "head", "face", "covert", "thigh", "rump", "undertail", "neck" };
            s.SecondarySlots = new[] { "streak", "light" };
            s.BodyColor = (pl, t, up, side, pos) => F.Mix(pl["belly"], pl["back"], F.Smooth(-0.6f, 0.2f, up));
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["belly"], pl["neck"], F.Smooth(-0.5f, 0.2f, up)), pl["head"], F.Smooth(0.5f, 1f, t));
            s.HeadColor = (pl, n, up) => F.Mix(pl["head"], pl["face"], F.Smooth(-0.1f, 0.5f, n.Z) * 0.6f);
            s.FeatherColor = (pl, f, u, sv) => pl["back"];
            s.BeakGape = 9f * F.Deg; s.BeakTipFrom = 0.8f; s.Beak = BeakStyle.Needle;
            s.Head = KiwiHead();
            FeatherMark hair = (ref CardStyle st, float t, float up, float rnd) =>
            {
                // hair-like body feather: loose barbs without barbules, drooping, dark with a rufous-buff streak on every second one
                st.Width = st.Len * 0.115f; st.Taper = 0.10f; st.Roll = 0.9f; st.Twist = 0.30f; st.Lift = 0.10f + 0.10f * rnd; st.Edge.W = 0;
                st.Flow = new Vector3(0, -0.42f - 0.5f * F.Smooth(0.7f, -0.2f, up), -1f);
                float l = F.Smooth(0.45f, 0.85f, rnd); Vector4 dark = F.Mul(st.Tip, 0.55f), light = F.Mix(st.Tip, L(0xA98458), 0.62f);
                st.Base = F.Mix(dark, st.Tip, 0.35f); st.Tip = F.Mix(dark, light, l);
            };
            s.Body = new BirdBodyProfile
            {
                HalfWidth = new ProfileCurve(0, 0.012f, 0.05f, 0.044f, 0.16f, 0.077f, 0.34f, 0.100f, 0.52f, 0.103f, 0.70f, 0.088f, 0.86f, 0.062f, 0.95f, 0.040f, 1f, 0.004f),
                Top = new ProfileCurve(0, 0.012f, 0.05f, 0.046f, 0.16f, 0.078f, 0.34f, 0.100f, 0.52f, 0.099f, 0.70f, 0.080f, 0.86f, 0.054f, 0.95f, 0.034f, 1f, 0.004f),
                Bottom = new ProfileCurve(0, 0.014f, 0.05f, 0.050f, 0.16f, 0.080f, 0.34f, 0.098f, 0.52f, 0.100f, 0.70f, 0.088f, 0.86f, 0.064f, 0.95f, 0.040f, 1f, 0.004f),
                Axis = new ProfileCurve(0, 0.0f, 0.5f, 0.004f, 1f, 0.002f),
                NeckRadius = new ProfileCurve(0, 0.056f, 0.4f, 0.044f, 0.75f, 0.034f, 1f, 0.027f), NeckOval = 1.05f,
                BreastFeather = 0.050f, BellyFeather = 0.062f, BackFeather = 0.064f, TailCovert = 0.055f, FeatherAspect = 0.3f, Lift = 0.12f,
                HackleHead = 0.026f, HackleBase = 0.044f, HackleAspect = 0.16f, HackleLift = 0.16f, HackleEnd = 0.05f,
                EdgeLight = 0f, ThighFeather = 0.060f, ThighEnd = 0.92f, Mark = hair, ThighMark = hair, UnderTailCovert = "undertail", ClawCurve = 45f,
            };
            s.Finish = (m, pl, q) =>
            {
                BodyRows(m, pl, q, 0.24f, 0.03f, 0.060f, 0.12f, hair, 91);
                foreach (var part in new[] { "wing_l", "wing_l_tip", "wing_r", "wing_r_tip", "tail" }) if (q != null) HidePart(m, part);
            };
            DeriveFar(s);
            return s;
        }

        static BirdHeadProfile KiwiHead()
        {
            var h = new BirdHeadProfile
            {
                Scale = 0.0262f, NeckJoint = new Vector2(-1.25f, -0.10f), ZBack = -2.2f, ZBill = 0.92f,
                Crown = new ProfileCurve(-2.2f, 0.35f, -2.0f, 0.85f, -1.5f, 1.22f, -0.9f, 1.25f, -0.3f, 1.02f, 0.2f, 0.66f, 0.6f, 0.27f, 0.92f, -0.08f),
                Throat = new ProfileCurve(-2.2f, -0.2f, -2.0f, -0.72f, -1.4f, -1.02f, -0.7f, -1.08f, 0f, -1.00f, 0.5f, -0.86f, 0.92f, -0.70f),
                HalfWidth = new ProfileCurve(-2.2f, 0.05f, -2.0f, 0.55f, -1.4f, 0.92f, -0.7f, 0.95f, 0f, 0.74f, 0.5f, 0.50f, 0.92f, 0.32f),
                WidestY = new ProfileCurve(-2.2f, 0.1f, -1f, 0.0f, 0f, -0.15f, 0.92f, -0.36f),
                BrowY = new ProfileCurve(-2.2f, 0.22f, 1f, 0.05f), BrowOut = new ProfileCurve(-1f, 0f, -0.2f, 0.02f, 0.4f, 0f),
                MouthY = new ProfileCurve(-2.2f, -0.5f, 0.3f, -0.50f, 0.92f, -0.46f),
                GapeZ = 0.5f, LipBack = 0f, OrbitDepth = 0.05f, LoreDepth = 0.04f, CheekOut = 0.06f,
                IrisR = 0.135f, EyeballR = 0.25f, EyeForward = 24f, EyeDown = 4f, LidOpen = 1.05f, UpperLid = 0.85f, LidSlant = 0f, LowerLid = 0.95f,
                LidColor = L(0x4A3D32), LidEdgeColor = L(0x221A14), LoreColorEye = L(0x5A4C40), LoreColor = L(0x7A6A5A),
                CulmenZ = new ProfileCurve(0, 0.86f, 0.08f, 1.16f, 0.25f, 1.86f, 0.5f, 2.90f, 0.75f, 3.92f, 0.94f, 4.68f, 0.98f, 4.84f, 1f, 4.88f),
                CulmenY = new ProfileCurve(0, -0.09f, 0.08f, -0.28f, 0.25f, -0.62f, 0.5f, -1.16f, 0.75f, -1.82f, 0.94f, -2.42f, 0.98f, -2.58f, 1f, -2.68f),
                TomiumZ = new ProfileCurve(0, 0.84f, 0.08f, 1.08f, 0.25f, 1.76f, 0.5f, 2.80f, 0.75f, 3.82f, 0.94f, 4.57f, 0.98f, 4.74f, 1f, 4.82f),
                TomiumY = new ProfileCurve(0, -0.47f, 0.08f, -0.55f, 0.25f, -0.83f, 0.5f, -1.35f, 0.75f, -1.99f, 0.94f, -2.60f, 0.98f, -2.72f, 1f, -2.74f),
                BillWidth = new ProfileCurve(0, 0.31f, 0.08f, 0.22f, 0.25f, 0.155f, 0.5f, 0.13f, 0.75f, 0.12f, 0.92f, 0.125f, 0.97f, 0.10f, 1f, 0.02f), BillSquare = 2.1f,
                LowerTopZ = new ProfileCurve(0, 0.78f, 0.25f, 1.70f, 0.5f, 2.70f, 0.75f, 3.70f, 1f, 4.62f), LowerTopY = new ProfileCurve(0, -0.48f, 0.25f, -0.82f, 0.5f, -1.31f, 0.75f, -1.93f, 1f, -2.62f),
                LowerBottomY = new ProfileCurve(0, -0.74f, 0.25f, -0.99f, 0.5f, -1.45f, 0.75f, -2.06f, 1f, -2.68f), LowerWidth = new ProfileCurve(0, 0.29f, 0.25f, 0.165f, 0.5f, 0.13f, 0.75f, 0.105f, 0.95f, 0.08f, 1f, 0.02f),
                BillColor = (u, d) => F.Mix(F.Mix(L(0xB8A08C), L(0xE0CCB2), F.Smooth(0f, 0.12f, u)), L(0xD2AE98), F.Smooth(0.6f, 1f, u)),
                Nostril = new Vector2(0.93f, 0.40f), NostrilLen = 0.07f, NostrilWid = 0.018f, NostrilSlant = -34f, LowerHingeZ = 0.4f,
                Bristles = 9, BristleLen = 1.7f,
                FeatherLen = p => F.Lerp(0.40f, 1.05f, F.Smooth(0.5f, -1.4f, p.Z)) * (1f - 0.62f * F.Exp(-(p.Y * p.Y + (p.Z - 0.3f) * (p.Z - 0.3f)) / 0.2f)), FeatherAspect = p => 0.13f, FeatherLift = p => 0.12f + 0.10f * F.Smooth(-0.2f, -1.5f, p.Z),
                Flow = p => new Vector3(0, -0.2f - 0.8f * F.Smooth(0.6f, -0.8f, p.Y), -1f),
                Tint = p =>
                {
                    // grey-white around the ear opening behind the eye
                    float g = F.Exp(-((p.Z + 0.75f) * (p.Z + 0.75f) / 0.10f + (p.Y + 0.05f) * (p.Y + 0.05f) / 0.16f)) * 0.75f, n = 0.85f + 0.3f * F.Hash((int)(p.X * 60 + 500), (int)(p.Y * 60 + 500), (int)(p.Z * 30 + 500));
                    return new Vector4((1 + g) * n, (1 + g * 1.05f) * n, (1 + g * 1.15f) * n, 1);
                },
            };
            SeatEye(h, 0.25f);
            return h;
        }
    }
}
