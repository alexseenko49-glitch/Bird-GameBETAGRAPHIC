using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// European robin (Erithacus rubecula): 13.5 cm, 21 cm span. Round body on long thin legs, large dark eye, fine short bill. Orange from the
        /// forehead round the eye to the breast, edged ash grey; olive-brown above, whitish below. Head units: 52 px of a side-view photograph.
        /// </summary>
        public static BirdSpec EuropeanRobin()
        {
            var s = new BirdSpec { Id = "robin", Name = "Robin", FlapHz = 13f, GlideTendency = 0.1f, Gait = GaitStyle.Hop, DisplayScale = 1.6f, StrideLength = 0.02f };
            SmallFrame(s, 0.074f, 0.0225f, 0.0185f, 0.0245f, 27f, 0.0185f, 0.0305f);
            s.Iris = C(0x0A0504);
            s.HalfSpan = 0.108f; s.ArmFrac = 0.42f; s.Chord = 0.052f; s.PrimaryLen = 0.062f; s.Fingers = 0.2f; s.TipRound = 0.7f; s.Primaries = 9; s.Secondaries = 9;
            s.TailCount = 12; s.TailLen = 0.055f; s.TailW = 0.011f; s.TailSpread = 14f * F.Deg; s.TailShape = 0.02f; s.TailDroop = -2f * F.Deg;
            s.HipHeight = 0.0405f; s.Tibia = 0.0245f; s.Tarsus = 0.0255f; s.LegR = 0.00095f; s.ThighR = 0.0058f; s.ToeLen = 0.0135f; s.ClawLen = 0.0045f;
            var p = s.Palette;
            p.Set("back", 0x423A29).Set("rump", 0x443C2C).Set("head", 0x413828).Set("face", 0x833E11).Set("breast", 0x803E13).Set("belly", 0xCDC8BE).Set("flank", 0x736955).Set("border", 0x585C5F).Set("undertail", 0x867F72)
             .Set("covert", 0x413827).Set("secondary", 0x393122).Set("tertial", 0x3C3424).Set("primary", 0x403725).Set("tail", 0x3B2E1F).Set("beak", 0x241D19).Set("beak_lower", 0x2C2420).Set("beak_tip", 0x1E1815).Set("cere", 0x241D19).Set("legs", 0x412E23).Set("claw", 0x3A2A22)
             .Set("underwing", 0x736957).Set("thigh", 0x5F5543);
            s.PrimarySlots = new[] { "back", "rump", "head", "covert", "secondary", "tertial", "primary", "tail" };
            s.SecondarySlots = new[] { "face", "breast" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                float brest = F.Smooth(0.60f, 0.68f, t) * F.Smooth(0.38f, 0.22f, up), grey = F.Smooth(0.54f, 0.64f, t) * F.Smooth(0.62f, 0.46f, up);
                var c = F.Mix(F.Mix(pl["undertail"], pl["belly"], F.Smooth(0.12f, 0.3f, t)), pl["flank"], F.Smooth(-0.55f, -0.05f, up));
                c = F.Mix(c, pl["back"], F.Smooth(0.0f, 0.30f, up));
                return F.Mix(F.Mix(c, pl["border"], grey), pl["breast"], brest);
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["breast"], pl["border"], F.Smooth(-0.05f, 0.12f, up)), pl["back"], F.Smooth(0.25f, 0.5f, up));
            s.FeatherColor = (pl, f, u, sv) => f.Group == FeatherGroup.Plume ? pl["rump"] : f.Group == FeatherGroup.GreaterCovert ? F.Mix(pl["covert"], C(0xB08A58), F.Smooth(0.88f, 0.97f, u) * 0.6f) : BirdSpec.DefaultFeather(pl, f, u, sv);
            s.Beak = BeakStyle.Pointed; s.BeakHook = 0.05f; s.BeakTipFrom = 0.8f; s.BeakGape = 24f * F.Deg;

            var b = s.Body = new BirdBodyProfile
            {
                NeckOval = 1.05f, BreastFeather = 0.0075f, BellyFeather = 0.0115f, BackFeather = 0.0100f, TailCovert = 0.016f, FeatherAspect = 0.34f, Lift = 0.10f,
                HackleHead = 0.0062f, HackleBase = 0.0078f, HackleAspect = 0.29f, HackleLift = 0.09f, HackleEnd = 0.10f,
                EdgeLight = 0.10f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.009f, FoldedSecondary = 80f, ClawCurve = 75f,
            };
            BodyLoft(b, 0.0225f, 0.0185f, 0.0245f, 0.62f, 0.70f, 0.003f); NeckLoft(b, 0.0205f, 0.0131f, 0.0068f);
            var orange = new ProfileCurve(-1.7f, -1.75f, -1.2f, -1.55f, -0.7f, -1.05f, -0.3f, -0.50f, 0.1f, -0.36f, 0.35f, -0.20f, 0.55f, 0.15f, 0.8f, 0.70f, 1.0f, 1.0f); // z of the rear edge over y
            var h = new BirdHeadProfile
            {
                Scale = 0.0080f, NeckJoint = new Vector2(-0.95f, -0.75f), ZBack = -2.7f, ZBill = 1.38f,
                Crown = new ProfileCurve(-2.7f, -0.5f, -2.5f, 0.10f, -2.1f, 0.64f, -1.5f, 1.08f, -0.8f, 1.30f, -0.2f, 1.29f, 0.3f, 1.14f, 0.7f, 0.90f, 1.0f, 0.62f, 1.2f, 0.42f, 1.38f, 0.22f),
                Throat = new ProfileCurve(-2.7f, -0.8f, -2.5f, -1.32f, -1.8f, -1.66f, -1.0f, -1.68f, -0.2f, -1.48f, 0.4f, -1.12f, 0.9f, -0.70f, 1.38f, -0.33f),
                HalfWidth = new ProfileCurve(-2.7f, 0.05f, -2.5f, 0.62f, -2.0f, 1.03f, -1.3f, 1.23f, -0.6f, 1.21f, 0f, 1.05f, 0.5f, 0.78f, 0.9f, 0.52f, 1.38f, 0.235f),
                WidestY = new ProfileCurve(-2.7f, -0.6f, -1.5f, -0.25f, -0.3f, -0.18f, 0.6f, -0.15f, 1.38f, -0.10f),
                BrowY = new ProfileCurve(-2.7f, 0.45f, -1.2f, 0.75f, 0.6f, 0.72f, 1.38f, 0.2f),
                MouthY = new ProfileCurve(-2.7f, -0.6f, 0f, -0.32f, 0.85f, -0.20f, 1.38f, -0.12f),
                GapeZ = 0.85f, LipBack = 0f, OrbitDepth = 0f, LoreDepth = 0.06f, CheekOut = 0.05f, Bristles = 5, BristleLen = 0.35f,
                CulmenZ = new ProfileCurve(false, 0, 1.32f, 0.3f, 1.66f, 0.6f, 2.02f, 0.85f, 2.32f, 1f, 2.47f), CulmenY = new ProfileCurve(false, 0, 0.215f, 0.3f, 0.145f, 0.6f, 0.06f, 0.85f, -0.04f, 1f, -0.135f),
                TomiumZ = new ProfileCurve(0, 1.32f, 0.5f, 1.88f, 0.85f, 2.29f, 1f, 2.46f), TomiumY = new ProfileCurve(0, -0.12f, 0.5f, -0.10f, 0.85f, -0.115f, 1f, -0.14f),
                BillWidth = new ProfileCurve(0, 0.23f, 0.3f, 0.165f, 0.6f, 0.11f, 0.85f, 0.065f, 1f, 0.008f), BillSquare = 1.9f,
                LowerTopZ = new ProfileCurve(0, 1.28f, 1f, 2.42f), LowerTopY = new ProfileCurve(0, -0.115f, 0.5f, -0.085f, 1f, -0.12f),
                LowerBottomY = new ProfileCurve(0, -0.325f, 0.4f, -0.265f, 0.75f, -0.205f, 1f, -0.145f), LowerWidth = new ProfileCurve(0, 0.215f, 0.4f, 0.14f, 0.8f, 0.07f, 1f, 0.01f),
                Nostril = new Vector2(0.16f, 0.40f), NostrilLen = 0.07f, NostrilWid = 0.022f, NostrilSlant = 8f,
            };
            RoundEye(h, 0.268f, 0.52f, 0x6B3A1A, 0x0E0806, 0xA04C18);
            HeadFeathers(h, 0.26f, 0.22f, 0.40f, 0.94f, 0.46f, 0.57f, 0.37f, 0.09f, 0.40f);
            HeadMap(s, h, (pl, q) =>
            {
                float d = q.Z - orange.At(q.Y), o = F.Smooth(-0.10f, 0.10f, d), g = F.Smooth(-0.75f, -0.25f, d) * F.Smooth(1.15f, 0.8f, q.Y);
                float ring = 0.4f * F.Smooth(0.55f, 0.42f, F.Sqrt(q.Y * q.Y + q.Z * q.Z));
                return F.Mix(F.Mix(F.Mix(pl["head"], pl["border"], g * 0.75f), pl["face"], o), F.Mul(pl["face"], 1.35f), ring);
            });
            s.Head = h; DeriveFar(s);
            FrontBib(s);
            s.Finish = (m, pal, q) => { BreastCap(m, s, pal, q, 0.0075f, 0.34f); NeckSkirt(m, s, pal, q, 0.75f, 0.22f); Silky(m, 0.40f, "head", "neck", "body"); EyeFeathers(m, s, pal, q, C(0xB06A34)); BillFringe(m, s, pal, q, 46, 4f, 178f, a => a < 60 ? 0.24f : a < 120 ? 0.16f : 0.22f, 0.26f); };
            return s;
        }
    }
}
