using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Carrion crow (Corvus corone): 0.50 m, 0.93 m span. Domed crown with a clear forehead step, straight strong bill that only bends down in the
        /// last third, nostrils under a brush of bristles, smooth tight throat, square tail. Black with a faint blue-violet gloss.
        /// Head units: 72 px of a side-view photograph; bill 5.2 cm.
        /// </summary>
        public static BirdSpec CarrionCrow()
        {
            var s = new BirdSpec { Id = "crow", Name = "Crow", Playable = true, FlapHz = 4.2f, GlideTendency = 0.3f, Gait = GaitStyle.Walk, StrideLength = 0.07f };
            s.BodyLen = 0.255f; s.BodyW = 0.062f; s.BodyTop = 0.053f; s.BodyBot = 0.064f; s.Posture = 24f * F.Deg;
            s.NeckBase = new Vector3(0, 0.016f, 0.080f); s.NeckEnd = new Vector3(0, 0.044f, 0.037f); s.NeckBend = new Vector3(0, 0.018f, 0.026f);
            s.Iris = C(0x1C130E);
            s.HalfSpan = 0.465f; s.ArmFrac = 0.43f; s.Chord = 0.205f; s.PrimaryLen = 0.255f; s.Fingers = 0.62f; s.TipRound = 0.75f; s.Primaries = 10; s.Secondaries = 12;
            s.ShoulderX = 0.68f; s.ShoulderY = 0.45f; s.ShoulderZ = 0.25f;
            s.TailCount = 12; s.TailLen = 0.185f; s.TailW = 0.036f; s.TailSpread = 20f * F.Deg; s.TailShape = 0.07f; s.TailDroop = 2f * F.Deg;
            s.HipHeight = 0.126f; s.HipX = 0.50f; s.HipY = -0.35f; s.HipZ = -0.05f; s.Tibia = 0.078f; s.Tarsus = 0.062f; s.LegR = 0.0040f; s.ThighR = 0.0215f; s.ToeLen = 0.040f; s.ClawLen = 0.013f; s.TalonThick = 1.05f;
            s.TuckY = 0f; s.TuckZ = 1.4f; s.TuckToes = 2.2f;
            CorvidBlack(s);
            s.HeadLen = 0.066f; s.HeadW = 0.021f; s.HeadTop = 0.024f; s.HeadBot = 0.024f; s.HeadCenter = new Vector3(0, 0.010f, 0.014f); s.HeadFrontTaper = 0.8f; s.NeckR0 = 0.045f; s.NeckR1 = 0.025f;
            s.EyeR = 0.0052f; s.Beak = BeakStyle.Pointed; s.BeakLen = 0.048f; s.BeakW = 0.012f; s.BeakH = 0.018f; s.BeakHook = 0.1f; s.BeakT = 0.9f; s.BeakTipFrom = 0.8f; s.BeakGape = 22f * F.Deg;

            s.Body = new BirdBodyProfile
            {
                HalfWidth = new ProfileCurve(0, 0.006f, 0.06f, 0.018f, 0.2f, 0.037f, 0.4f, 0.055f, 0.62f, 0.062f, 0.78f, 0.058f, 0.9f, 0.043f, 0.97f, 0.023f, 1f, 0.002f),
                Top = new ProfileCurve(0, 0.003f, 0.06f, 0.008f, 0.2f, 0.024f, 0.4f, 0.043f, 0.62f, 0.053f, 0.78f, 0.052f, 0.9f, 0.038f, 0.97f, 0.021f, 1f, 0.002f),
                Bottom = new ProfileCurve(0, 0.005f, 0.06f, 0.016f, 0.2f, 0.040f, 0.4f, 0.059f, 0.62f, 0.064f, 0.78f, 0.057f, 0.9f, 0.040f, 0.97f, 0.021f, 1f, 0.002f),
                Axis = new ProfileCurve(0, 0.012f, 0.4f, 0.002f, 1f, 0.004f),
                NeckOval = 1.06f,
                BreastFeather = 0.021f, BellyFeather = 0.028f, BackFeather = 0.026f, TailCovert = 0.055f, FeatherAspect = 0.62f, Lift = 0.07f,
                HackleHead = 0.013f, HackleBase = 0.030f, HackleAspect = 0.43f, HackleLift = 0.09f, HackleEnd = 0.20f,
                EdgeLight = 0.30f, UpperTailCovert = "back", UnderTailCovert = "belly", ThighFeather = 0.030f, FoldedSecondary = 82f, ClawCurve = 80f,
            };
            NeckLoft(s.Body, 0.051f, 0.0290f, 0.0165f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0165f, NeckJoint = new Vector2(-1.2f, -1.0f), ZBack = -3.05f, ZBill = 1.5f,
                Crown = new ProfileCurve(-3.05f, -0.75f, -2.8f, -0.05f, -2.4f, 0.48f, -1.8f, 0.92f, -1.1f, 1.18f, -0.5f, 1.26f, 0f, 1.24f, 0.5f, 1.11f, 1.0f, 0.86f, 1.3f, 0.66f, 1.5f, 0.53f),
                Throat = new ProfileCurve(-3.05f, -1.05f, -2.8f, -1.62f, -2.2f, -1.98f, -1.4f, -2.03f, -0.6f, -1.90f, 0.2f, -1.62f, 0.8f, -1.35f, 1.2f, -1.20f, 1.5f, -1.13f),
                HalfWidth = new ProfileCurve(-3.05f, 0.05f, -2.8f, 0.68f, -2.3f, 1.08f, -1.6f, 1.27f, -0.9f, 1.29f, -0.3f, 1.20f, 0.2f, 1.06f, 0.7f, 0.86f, 1.1f, 0.68f, 1.5f, 0.54f),
                WidestY = new ProfileCurve(-3.05f, -0.8f, -2f, -0.5f, -1f, -0.45f, 0f, -0.45f, 1f, -0.5f, 1.5f, -0.55f),
                SquareTop = new ProfileCurve(-3f, 2f, -0.5f, 2.25f, 0.6f, 2.3f, 1.5f, 2f),
                BrowY = new ProfileCurve(-3f, 0.45f, -1.2f, 0.75f, 0.6f, 0.78f, 1.5f, 0.35f), BrowOut = new ProfileCurve(-1.2f, 0f, 1.5f, 0f),
                MouthY = new ProfileCurve(-3f, -0.9f, 0f, -0.74f, 0.45f, -0.68f, 1f, -0.62f, 1.5f, -0.56f),
                GapeZ = 0.45f, LipBack = 0f, OrbitDepth = 0.02f, LoreDepth = 0.12f, CheekOut = 0.05f,
                CulmenZ = new ProfileCurve(false, 0, 1.42f, 0.2f, 2.0f, 0.4f, 2.6f, 0.6f, 3.18f, 0.78f, 3.67f, 0.9f, 3.97f, 1f, 4.17f),
                CulmenY = new ProfileCurve(false, 0, 0.52f, 0.2f, 0.36f, 0.4f, 0.16f, 0.6f, -0.11f, 0.78f, -0.42f, 0.9f, -0.70f, 1f, -0.98f),
                TomiumZ = new ProfileCurve(0, 1.42f, 0.2f, 1.95f, 0.4f, 2.5f, 0.6f, 3.05f, 0.78f, 3.55f, 0.9f, 3.87f, 1f, 4.15f),
                TomiumY = new ProfileCurve(0, -0.56f, 0.2f, -0.53f, 0.4f, -0.54f, 0.6f, -0.60f, 0.78f, -0.72f, 0.9f, -0.85f, 1f, -0.99f),
                BillWidth = new ProfileCurve(0, 0.54f, 0.2f, 0.48f, 0.4f, 0.41f, 0.6f, 0.33f, 0.78f, 0.24f, 0.9f, 0.16f, 0.97f, 0.08f, 1f, 0.015f), BillSquare = 1.95f,
                LowerTopZ = new ProfileCurve(0, 1.36f, 1f, 3.95f), LowerTopY = new ProfileCurve(0, -0.55f, 0.4f, -0.50f, 0.7f, -0.59f, 1f, -0.88f),
                LowerBottomY = new ProfileCurve(0, -1.13f, 0.3f, -1.12f, 0.55f, -1.08f, 0.8f, -1.02f, 1f, -0.95f), LowerWidth = new ProfileCurve(0, 0.52f, 0.3f, 0.45f, 0.6f, 0.33f, 0.85f, 0.18f, 1f, 0.03f),
                NostrilLen = 0f,
            };
            RoundEye(h, 0.28f, 0.52f, 0x161617, 0x050506, 0x09090A);
            HeadFeathers(h, 0.34f, 0.24f, 0.46f, 1.35f, 0.62f, 1.00f, 0.20f, 0.10f, 0.60f);
            s.Head = h;
            FrontBib(s);
            s.Finish = (m, pal, q) => { BreastCap(m, s, pal, q, 0.021f, 0.62f); NeckSkirt(m, s, pal, q, 1.05f, 0.2f); Silky(m, 0.25f, "head", "neck", "body"); NasalBristles(m, s, pal, q, 0.42f, 0.42f, 60, 0.085f); EyeFeathers(m, s, pal, q, default); BillFringe(m, s, pal, q, 60, 10f, 178f, a => a < 80 ? 0.55f : a < 125 ? 0.32f : 0.5f, 0.22f); Iridescent(m, "body", "wing_l", "wing_l_tip", "wing_r", "wing_r_tip", "tail"); };
            return s;
        }

        /// <summary>Black of the big corvids: neutral on the head and belly, a restrained blue to violet gloss on back, wings and tail.</summary>
        static void CorvidBlack(BirdSpec s)
        {
            var p = s.Palette;
            p.Set("back", 0x0E0E12).Set("belly", 0x0C0D0F).Set("breast", 0x0D0E11).Set("head", 0x0E0E11).Set("covert", 0x0E1016).Set("secondary", 0x0E0F15).Set("tertial", 0x0F1015).Set("primary", 0x0C0D10)
             .Set("tail", 0x0D0E13).Set("beak", 0x0D0D0F).Set("beak_lower", 0x0C0C0E).Set("beak_tip", 0x141416).Set("cere", 0x111011).Set("legs", 0x151517).Set("claw", 0x0D0D0E).Set("thigh", 0x0C0D0F).Set("underwing", 0x111115)
             .Set("sheen", 0x111522).Set("sheen2", 0x161321);
            s.PrimarySlots = new[] { "back", "belly", "breast", "head", "covert", "secondary", "tertial", "primary", "tail", "thigh" };
            s.SecondarySlots = new[] { "sheen", "sheen2" };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["breast"], pl["back"], F.Smooth(-0.3f, 0.3f, up)), pl["head"], F.Smooth(0.2f, 0.8f, t));
            s.HeadColor = (pl, n, up) => pl["head"];
            s.BodyColor = (pl, t, up, side, pos) => F.Mix(BirdSpec.DefaultBody(pl, t, up, side, pos), pl["sheen"], 0.45f * F.Smooth(0.0f, 0.8f, up));
            s.FeatherColor = (pl, f, u, sv) =>
            {
                float k = f.Group == FeatherGroup.Primary ? 0.25f : 0.6f;
                return F.Mix(BirdSpec.DefaultFeather(pl, f, u, sv), F.Hash(f.Index, 5, (int)f.Group) < 0.6f ? pl["sheen"] : pl["sheen2"], k * F.Smooth(0.1f, 0.7f, u));
            };
        }
    }
}
