using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Eurasian magpie (Pica pica): 0.45 m, more than half of it a graduated tail; 0.56 m span. Rounded high crown, steep forehead, compact bill as
        /// long as half the head. Velvet black hood ending in a clean bib over a white belly, white shoulder braces, blue-green gloss on wing and tail.
        /// Head units: 25 px of a side-view photograph.
        /// </summary>
        public static BirdSpec EurasianMagpie()
        {
            var s = new BirdSpec { Id = "magpie", Name = "Magpie", FlapHz = 6f, Gait = GaitStyle.Hop, Undulating = 0.3f, GlideTendency = 0.2f, StrideLength = 0.05f };
            s.BodyLen = 0.168f; s.BodyW = 0.044f; s.BodyTop = 0.037f; s.BodyBot = 0.047f; s.Posture = 27f * F.Deg;
            s.NeckBase = new Vector3(0, 0.012f, 0.052f); s.NeckEnd = new Vector3(0, 0.032f, 0.026f); s.NeckBend = new Vector3(0, 0.014f, 0.016f);
            s.Iris = C(0x1A110C);
            s.HalfSpan = 0.280f; s.ArmFrac = 0.44f; s.Chord = 0.138f; s.PrimaryLen = 0.150f; s.Fingers = 0.35f; s.TipRound = 0.9f; s.Primaries = 10; s.Secondaries = 10;
            s.ShoulderX = 0.70f; s.ShoulderY = 0.45f; s.ShoulderZ = 0.24f;
            s.TailCount = 12; s.TailLen = 0.262f; s.TailW = 0.026f; s.TailSpread = 15f * F.Deg; s.TailShape = 0.62f; s.TailDroop = -2f * F.Deg;
            s.HipHeight = 0.092f; s.HipX = 0.48f; s.HipY = -0.35f; s.HipZ = -0.04f; s.Tibia = 0.058f; s.Tarsus = 0.048f; s.LegR = 0.0028f; s.ThighR = 0.0145f; s.ToeLen = 0.028f; s.ClawLen = 0.009f;
            s.TuckY = 0f; s.TuckZ = 1.4f; s.TuckToes = 2.2f;
            var p = s.Palette;
            p.Set("back", 0x0C0C0E).Set("head", 0x0B0B0D).Set("breast", 0x0B0B0D).Set("belly", 0xECEAE4).Set("white", 0xF0EEE9).Set("rump", 0x55555A).Set("undertail", 0x0C0C0E).Set("covert", 0x0D1424).Set("secondary", 0x123478).Set("tertial", 0x0C1222)
             .Set("primary", 0x0B0F14).Set("primary_covert", 0x0B1A3C).Set("tail", 0x0A3C30).Set("tail_sheen", 0x3A1A50).Set("tail_base", 0x103A60).Set("beak", 0x0C0C0E).Set("beak_lower", 0x0B0B0D).Set("beak_tip", 0x131315).Set("cere", 0x111112).Set("legs", 0x17171A).Set("claw", 0x121214)
             .Set("thigh", 0x0C0C0E).Set("underwing", 0x1A1B1E);
            s.PrimarySlots = new[] { "back", "head", "breast", "covert", "thigh" };
            s.SecondarySlots = new[] { "secondary", "tertial", "primary_covert", "tail", "tail_sheen", "tail_base" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                // bib line across the lower breast; white belly and flanks up to the folded wing; black vent
                float line = 0.80f - 0.04f * F.Smooth(-0.2f, -1f, up), belly = F.Smooth(0.42f, 0.22f, up) * F.Smooth(0.20f, 0.27f, t) * F.Smooth(line + 0.015f, line - 0.02f, t);
                float brace = F.Smooth(0.12f, 0.30f, up) * F.Smooth(0.92f, 0.80f, up) * F.Smooth(0.34f, 0.48f, t) * F.Smooth(0.86f, 0.80f, t);
                float rump = F.Smooth(0.5f, 0.8f, up) * F.Smooth(0.36f, 0.28f, t) * F.Smooth(0.16f, 0.22f, t);
                return F.Mix(F.Mix(pl["back"], pl["rump"], rump), pl["belly"], F.Clamp01(belly + brace));
            };
            s.NeckColor = (pl, t, up, side, pos) => pl["head"];
            s.HeadColor = (pl, n, up) => pl["head"];
            s.FeatherColor = (pl, f, u, sv) =>
            {
                switch (f.Group)
                {
                    case FeatherGroup.Primary: return F.Mix(pl["primary"], pl["white"], (sv < -0.1f ? 1f : 0f) * F.Smooth(0.18f, 0.30f, u) * F.Smooth(0.90f, 0.80f, u) * F.Smooth(0.05f, 0.2f, f.Frac));
                    case FeatherGroup.Tail: return F.Mix(F.Mix(pl["tail_base"], pl["tail"], F.Smooth(0.15f, 0.45f, u)), pl["tail_sheen"], F.Smooth(0.72f, 0.92f, u));
                    case FeatherGroup.MedianCovert: return f.Index >= 0 && f.Frac < 0.55f && f.Count < 24 ? pl["white"] : pl["covert"];
                    case FeatherGroup.Plume: return pl["back"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.HeadLen = 0.050f; s.HeadW = 0.0165f; s.HeadTop = 0.019f; s.HeadBot = 0.018f; s.HeadCenter = new Vector3(0, 0.010f, 0.010f); s.HeadFrontTaper = 0.75f; s.NeckR0 = 0.034f; s.NeckR1 = 0.020f;
            s.EyeR = 0.0042f; s.Beak = BeakStyle.Pointed; s.BeakLen = 0.030f; s.BeakW = 0.008f; s.BeakH = 0.012f; s.BeakHook = 0.12f; s.BeakTipFrom = 0.85f; s.BeakGape = 22f * F.Deg;

            s.Body = new BirdBodyProfile
            {
                NeckOval = 1.08f, BreastFeather = 0.018f, BellyFeather = 0.024f, BackFeather = 0.020f, TailCovert = 0.036f, FeatherAspect = 0.50f, Lift = 0.08f,
                HackleHead = 0.012f, HackleBase = 0.015f, HackleAspect = 0.33f, HackleLift = 0.09f, HackleEnd = 0.18f,
                EdgeLight = 0.12f, UpperTailCovert = "back", UnderTailCovert = "undertail", ThighFeather = 0.021f, FoldedSecondary = 81f, ClawCurve = 80f,
            };
            BodyLoft(s.Body, 0.044f, 0.037f, 0.047f, 0.62f, 0.40f, 0.009f); NeckLoft(s.Body, 0.039f, 0.0215f, 0.0130f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0140f, NeckJoint = new Vector2(-1.05f, -0.85f), ZBack = -2.8f, ZBill = 1.3f,
                Crown = new ProfileCurve(-2.8f, -0.55f, -2.6f, 0.12f, -2.2f, 0.72f, -1.6f, 1.16f, -1.0f, 1.38f, -0.4f, 1.43f, 0.1f, 1.34f, 0.6f, 1.08f, 1.0f, 0.80f, 1.3f, 0.58f),
                Throat = new ProfileCurve(-2.8f, -0.85f, -2.6f, -1.40f, -2.1f, -1.70f, -1.4f, -1.76f, -0.6f, -1.66f, 0.1f, -1.44f, 0.7f, -1.15f, 1.3f, -0.87f),
                HalfWidth = new ProfileCurve(-2.8f, 0.05f, -2.6f, 0.62f, -2.1f, 1.00f, -1.5f, 1.17f, -0.8f, 1.18f, -0.2f, 1.09f, 0.3f, 0.92f, 0.7f, 0.74f, 1.3f, 0.43f),
                WidestY = new ProfileCurve(-2.8f, -0.7f, -1.5f, -0.35f, -0.5f, -0.30f, 0.5f, -0.35f, 1.3f, -0.40f),
                BrowY = new ProfileCurve(-3f, 0.45f, -1.2f, 0.75f, 0.6f, 0.78f, 1.3f, 0.4f),
                MouthY = new ProfileCurve(-2.8f, -0.8f, 0f, -0.66f, 0.35f, -0.60f, 0.8f, -0.49f, 1.3f, -0.41f),
                GapeZ = 0.35f, LipBack = 0f, OrbitDepth = 0.02f, LoreDepth = 0.10f, CheekOut = 0.05f,
                CulmenZ = new ProfileCurve(false, 0, 1.22f, 0.2f, 1.66f, 0.4f, 2.10f, 0.6f, 2.55f, 0.78f, 2.94f, 0.9f, 3.20f, 1f, 3.38f),
                CulmenY = new ProfileCurve(false, 0, 0.59f, 0.2f, 0.45f, 0.4f, 0.27f, 0.6f, 0.05f, 0.78f, -0.20f, 0.9f, -0.42f, 1f, -0.68f),
                TomiumZ = new ProfileCurve(0, 1.22f, 0.2f, 1.62f, 0.4f, 2.03f, 0.6f, 2.45f, 0.78f, 2.86f, 0.9f, 3.13f, 1f, 3.37f),
                TomiumY = new ProfileCurve(0, -0.42f, 0.2f, -0.37f, 0.4f, -0.35f, 0.6f, -0.38f, 0.78f, -0.46f, 0.9f, -0.56f, 1f, -0.68f),
                BillWidth = new ProfileCurve(0, 0.42f, 0.2f, 0.37f, 0.4f, 0.31f, 0.6f, 0.25f, 0.78f, 0.18f, 0.9f, 0.12f, 0.97f, 0.06f, 1f, 0.01f), BillSquare = 1.9f,
                LowerTopZ = new ProfileCurve(0, 1.16f, 1f, 3.18f), LowerTopY = new ProfileCurve(0, -0.41f, 0.4f, -0.33f, 0.7f, -0.38f, 1f, -0.55f),
                LowerBottomY = new ProfileCurve(0, -0.86f, 0.3f, -0.84f, 0.6f, -0.77f, 0.85f, -0.67f, 1f, -0.60f), LowerWidth = new ProfileCurve(0, 0.40f, 0.3f, 0.34f, 0.6f, 0.24f, 0.85f, 0.13f, 1f, 0.02f),
                NostrilLen = 0f,
            };
            RoundEye(h, 0.255f, 0.52f, 0x141415, 0x050506, 0x08080A);
            HeadFeathers(h, 0.32f, 0.22f, 0.42f, 1.15f, 0.55f, 0.85f, 0.20f, 0.09f, 0.50f);
            s.Head = h;
            FrontBib(s);
            s.Finish = (m, pal, q) =>
            { BreastCap(m, s, pal, q, 0.018f, 0.5f); NeckSkirt(m, s, pal, q, 0.95f, 0.2f); Silky(m, 0.25f, "head", "neck", "body"); 
                NasalBristles(m, s, pal, q, 0.38f, 0.45f, 50, 0.075f);
                EyeFeathers(m, s, pal, q, default); BillFringe(m, s, pal, q, 60, 10f, 178f, a => a < 80 ? 0.45f : a < 125 ? 0.28f : 0.42f, 0.22f);
                Iridescent(m, "wing_l", "wing_l_tip", "wing_r", "wing_r_tip", "tail");
            };
            return s;
        }
    }
}
