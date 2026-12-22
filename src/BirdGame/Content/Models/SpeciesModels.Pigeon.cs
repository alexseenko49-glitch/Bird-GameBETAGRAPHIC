using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Rock dove (Columba livia): 0.32 m, 0.66 m span. Small round head with a steep forehead, thin soft-based bill with a swollen white cere,
        /// staring orange eye in a grey orbital ring; full breast, two black wing bars, dark tail band, red feet. Neck glosses green over purple.
        /// Head units: 30 px of a side-view photograph.
        /// </summary>
        public static BirdSpec RockDove()
        {
            var s = new BirdSpec { Id = "pigeon", Name = "Pigeon", Playable = true, FlapHz = 6.5f, GlideTendency = 0.25f, Gait = GaitStyle.Walk, HeadBob = true, StrideLength = 0.05f };
            s.BodyLen = 0.200f; s.BodyW = 0.053f; s.BodyTop = 0.043f; s.BodyBot = 0.058f; s.Posture = 20f * F.Deg;
            s.NeckBase = new Vector3(0, 0.014f, 0.064f); s.NeckEnd = new Vector3(0, 0.053f, 0.031f); s.NeckBend = new Vector3(0, 0.020f, 0.022f);
            s.Iris = C(0xE0561A);
            s.HalfSpan = 0.330f; s.ArmFrac = 0.40f; s.Chord = 0.140f; s.PrimaryLen = 0.198f; s.Fingers = 0.15f; s.TipRound = 0.12f; s.Primaries = 10; s.Secondaries = 11;
            s.ShoulderX = 0.70f; s.ShoulderY = 0.45f; s.ShoulderZ = 0.25f;
            s.TailCount = 12; s.TailLen = 0.118f; s.TailW = 0.030f; s.TailSpread = 20f * F.Deg; s.TailShape = 0.08f; s.TailDroop = 4f * F.Deg;
            s.HipHeight = 0.070f; s.HipX = 0.46f; s.HipY = -0.42f; s.HipZ = -0.02f; s.Tibia = 0.047f; s.Tarsus = 0.032f; s.LegR = 0.0032f; s.ThighR = 0.0150f; s.ToeLen = 0.031f; s.ClawLen = 0.007f; s.TalonThick = 1.0f; s.FeatheredTarsus = 0.2f;
            s.TuckY = 0f; s.TuckZ = 1.4f; s.TuckToes = 2.2f;
            var p = s.Palette;
            p.Set("back", 0x575C63).Set("belly", 0x565B63).Set("breast", 0x47494E).Set("rump", 0xA8ACB0).Set("undertail", 0x52575F).Set("head", 0x2E3138).Set("throat", 0x2E3138)
             .Set("covert", 0x666A70).Set("secondary", 0x61656B).Set("tertial", 0x5D6167).Set("primary", 0x3F3F43).Set("primary_covert", 0x505358).Set("bar", 0x17181B).Set("tail", 0x464A52).Set("tail_tip", 0x1D1F23)
             .Set("beak", 0x1E1B1C).Set("beak_lower", 0x201D1E).Set("beak_tip", 0x3A3536).Set("cere", 0xC6C0BB).Set("legs", 0x722B30).Set("claw", 0x2C2526).Set("neck_green", 0x115538).Set("neck_purple", 0x52224A).Set("underwing", 0xB3B6B9).Set("thigh", 0x52575F);
            s.PrimarySlots = new[] { "back", "belly", "breast", "rump", "undertail", "head", "throat", "tail", "covert", "secondary", "tertial", "primary_covert", "thigh" };
            s.SecondarySlots = new[] { "neck_green", "neck_purple" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var c = BirdSpec.DefaultBody(pl, t, up, side, pos);
                return F.Mix(c, pl["neck_purple"], 0.18f * F.Smooth(0.84f, 0.95f, t)); // the purple gloss runs out on the upper breast
            };
            s.NeckColor = (pl, t, up, side, pos) =>
            {
                Vector4 irid = F.Mix(pl["neck_purple"], pl["neck_green"], F.Smooth(0.28f, 0.50f, t + 0.06f * up));
                irid = F.Mix(F.Mix(pl["breast"], pl["back"], F.Smooth(-0.1f, 0.6f, up)), irid, F.Smooth(-0.02f, 0.14f, t + 0.10f * (1 - up)));
                return F.Mix(irid, F.Mul(pl["head"], F.Lerp(1f, 0.7f, F.Smooth(0.8f, 1f, t))), F.Smooth(0.72f, 0.92f, t));
            };
            s.HeadColor = (pl, n, up) => pl["head"];
            s.FeatherBands = g => g == FeatherGroup.Secondary || g == FeatherGroup.GreaterCovert || g == FeatherGroup.Tertial ? new[] { 0.66f, 0.70f, 0.90f, 0.94f } : g == FeatherGroup.Tail ? new[] { 0.78f, 0.82f, 0.95f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                float bar = F.Smooth(0.66f, 0.70f, u) * F.Smooth(0.94f, 0.90f, u);
                switch (f.Group)
                {
                    case FeatherGroup.Secondary: case FeatherGroup.Tertial: return F.Mix(BirdSpec.DefaultFeather(pl, f, u, sv), pl["bar"], bar * F.Smooth(1.0f, 0.85f, f.Frac));
                    case FeatherGroup.GreaterCovert: return F.Mix(pl["covert"], pl["bar"], F.Smooth(0.66f, 0.70f, u) * F.Smooth(1f, 0.85f, f.Frac));
                    case FeatherGroup.Primary: return F.Mix(pl["covert"], pl["primary"], F.Clamp01(F.Smooth(0.25f, 0.7f, u) + 0.4f * f.Frac + (sv > 0 ? 0.25f : 0f)));
                    case FeatherGroup.Tail: return F.Mix(pl["tail"], pl["tail_tip"], F.Smooth(0.78f, 0.82f, u) * F.Smooth(1.05f, 0.95f, u));
                    case FeatherGroup.Plume: return pl["rump"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.HeadLen = 0.040f; s.HeadW = 0.0130f; s.HeadTop = 0.0155f; s.HeadBot = 0.0150f; s.HeadCenter = new Vector3(0, 0.010f, 0.011f); s.HeadFrontTaper = 0.55f; s.NeckR0 = 0.036f; s.NeckR1 = 0.0155f;
            s.EyeR = 0.0040f; s.Beak = BeakStyle.Pointed; s.BeakLen = 0.020f; s.BeakW = 0.0040f; s.BeakH = 0.0052f; s.BeakHook = 0.12f; s.BeakTipFrom = 0.75f; s.BeakGape = 18f * F.Deg;

            s.Body = new BirdBodyProfile
            {
                NeckOval = 1.05f, BreastFeather = 0.017f, BellyFeather = 0.022f, BackFeather = 0.020f, TailCovert = 0.042f, FeatherAspect = 0.72f, Lift = 0.05f,
                HackleHead = 0.0072f, HackleBase = 0.0130f, HackleAspect = 0.69f, HackleLift = 0.07f, HackleEnd = 0.10f,
                EdgeLight = 0.12f, UpperTailCovert = "back", UnderTailCovert = "undertail", ThighFeather = 0.020f, FoldedSecondary = 82f, ClawCurve = 60f,
            };
            BodyLoft(s.Body, 0.053f, 0.043f, 0.058f, 0.66f, 0.40f, 0.012f); NeckLoft(s.Body, 0.043f, 0.0152f, 0.0098f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0136f, NeckJoint = new Vector2(-0.85f, -0.80f), ZBack = -2.4f, ZBill = 1.55f,
                Crown = new ProfileCurve(-2.4f, -0.72f, -2.2f, -0.22f, -1.85f, 0.25f, -1.4f, 0.64f, -0.85f, 0.97f, -0.25f, 1.15f, 0.25f, 1.15f, 0.75f, 0.99f, 1.1f, 0.77f, 1.35f, 0.56f, 1.55f, 0.33f),
                Throat = new ProfileCurve(-2.4f, -1.0f, -2.2f, -1.36f, -1.6f, -1.55f, -0.9f, -1.54f, -0.1f, -1.42f, 0.5f, -1.22f, 1.0f, -0.95f, 1.55f, -0.70f),
                HalfWidth = new ProfileCurve(-2.4f, 0.05f, -2.2f, 0.52f, -1.7f, 0.82f, -1.0f, 0.94f, -0.4f, 0.94f, 0.1f, 0.86f, 0.6f, 0.70f, 1.0f, 0.51f, 1.3f, 0.37f, 1.55f, 0.25f),
                WidestY = new ProfileCurve(-2.4f, -0.8f, -1.4f, -0.25f, -0.4f, -0.15f, 0.6f, -0.15f, 1.55f, -0.2f),
                BrowY = new ProfileCurve(-2.4f, 0.45f, -1.2f, 0.75f, 0.6f, 0.75f, 1.55f, 0.3f),
                MouthY = new ProfileCurve(-2.4f, -0.6f, 0f, -0.48f, 0.9f, -0.36f, 1.55f, -0.27f),
                GapeZ = 0.92f, LipBack = 0f, OrbitDepth = 0f, LoreDepth = 0.05f, CheekOut = 0.02f,
                // the swollen operculum over the nostril, then a waist, then the hard decurved tip
                CulmenZ = new ProfileCurve(false, 0, 1.47f, 0.12f, 1.66f, 0.25f, 1.86f, 0.38f, 2.08f, 0.50f, 2.28f, 0.65f, 2.52f, 0.80f, 2.77f, 0.92f, 2.98f, 1f, 3.09f),
                CulmenY = new ProfileCurve(false, 0, 0.33f, 0.12f, 0.33f, 0.25f, 0.26f, 0.38f, 0.13f, 0.50f, 0.04f, 0.65f, -0.01f, 0.80f, -0.11f, 0.92f, -0.28f, 1f, -0.48f),
                TomiumZ = new ProfileCurve(0, 1.47f, 0.25f, 1.84f, 0.5f, 2.23f, 0.65f, 2.47f, 0.8f, 2.72f, 0.92f, 2.93f, 1f, 3.08f),
                TomiumY = new ProfileCurve(0, -0.27f, 0.25f, -0.25f, 0.5f, -0.25f, 0.65f, -0.27f, 0.8f, -0.32f, 0.92f, -0.40f, 1f, -0.49f),
                BillWidth = new ProfileCurve(0, 0.235f, 0.12f, 0.265f, 0.25f, 0.255f, 0.40f, 0.185f, 0.55f, 0.155f, 0.75f, 0.13f, 0.90f, 0.095f, 0.97f, 0.05f, 1f, 0.01f), BillSquare = 2.05f,
                LowerTopZ = new ProfileCurve(0, 1.42f, 1f, 2.97f), LowerTopY = new ProfileCurve(0, -0.27f, 0.4f, -0.23f, 0.7f, -0.25f, 1f, -0.38f),
                LowerBottomY = new ProfileCurve(0, -0.69f, 0.3f, -0.60f, 0.6f, -0.53f, 0.85f, -0.51f, 1f, -0.44f), LowerWidth = new ProfileCurve(0, 0.24f, 0.3f, 0.19f, 0.6f, 0.145f, 0.85f, 0.095f, 1f, 0.02f),
                CereTop = 0.34f, CereSide = 0.16f, CereEdge = 0f,
                Nostril = new Vector2(0.36f, 0.42f), NostrilLen = 0.11f, NostrilWid = 0.022f, NostrilSlant = 12f,
            };
            RoundEye(h, 0.255f, 0.52f, 0x8C8583, 0x3A2A28, 0x50555F, 14f);
            HeadFeathers(h, 0.24f, 0.19f, 0.33f, 1.04f, 0.46f, 0.68f, 0.51f, 0.06f, 0.20f);
            s.Head = h;
            FrontBib(s);
            s.Finish = (m, pal, q) => { BreastCap(m, s, pal, q, 0.017f, 0.72f); NeckSkirt(m, s, pal, q, 0.6f, 0.32f); Silky(m, 0.25f, "head", "neck", "body"); SkinRing(m, s, q, 0.258f, 0.315f, C(0x4C4746)); EyeFeathers(m, s, pal, q, default); BillFringe(m, s, pal, q, 44, 5f, 178f, a => a < 60 ? 0.18f : 0.20f, 0.35f); Iridescent(m, "neck"); Pupil(m, 0.42f); };
            return s;
        }
    }
}
