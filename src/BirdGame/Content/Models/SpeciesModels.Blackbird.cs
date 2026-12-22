using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Common blackbird (Turdus merula), male: 25 cm, 37 cm span. Long low head, slim orange bill with the gape under the eye, yellow eye ring,
        /// long legs and a long tail; matt black. Head units: 90 px of a portrait.
        /// </summary>
        public static BirdSpec CommonBlackbird()
        {
            var s = new BirdSpec { Id = "blackbird", Name = "Blackbird", FlapHz = 9f, GlideTendency = 0.15f, Gait = GaitStyle.Run, DisplayScale = 1.2f, StrideLength = 0.035f };
            SmallFrame(s, 0.122f, 0.0320f, 0.0265f, 0.0340f, 23f, 0.0370f, 0.0535f);
            s.Iris = C(0x160D08);
            s.HalfSpan = 0.186f; s.ArmFrac = 0.42f; s.Chord = 0.084f; s.PrimaryLen = 0.106f; s.Fingers = 0.15f; s.TipRound = 0.45f; s.Primaries = 10; s.Secondaries = 9;
            s.TailCount = 12; s.TailLen = 0.108f; s.TailW = 0.019f; s.TailSpread = 15f * F.Deg; s.TailShape = 0.08f; s.TailDroop = -4f * F.Deg;
            s.HipHeight = 0.0600f; s.Tibia = 0.0370f; s.Tarsus = 0.0345f; s.LegR = 0.00165f; s.ThighR = 0.0092f; s.ToeLen = 0.0205f; s.ClawLen = 0.0060f;
            var p = s.Palette;
            p.Set("back", 0x0E0E11).Set("belly", 0x0F0F12).Set("breast", 0x0E0E11).Set("head", 0x0D0D10).Set("covert", 0x0F0F12).Set("secondary", 0x0F0F12).Set("tertial", 0x101013).Set("primary", 0x121215).Set("tail", 0x0D0D10).Set("undertail", 0x101013)
             .Set("beak", 0xA85A08).Set("beak_lower", 0xAC5E0A).Set("beak_tip", 0x8E6014).Set("cere", 0xA85A08).Set("legs", 0x2A1E1A).Set("claw", 0x151112).Set("underwing", 0x1A1A1D).Set("thigh", 0x0F0F12).Set("ring", 0xA87408);
            s.PrimarySlots = new[] { "back", "belly", "breast", "head", "covert", "secondary", "tertial", "primary", "tail", "undertail", "thigh" };
            s.SecondarySlots = new[] { "beak", "beak_lower", "beak_tip", "ring" };
            s.NeckColor = (pl, t, up, side, pos) => pl["head"]; s.HeadColor = (pl, n, up) => pl["head"];
            s.FeatherColor = (pl, f, u, sv) => f.Group == FeatherGroup.Plume ? pl["back"] : BirdSpec.DefaultFeather(pl, f, u, sv);
            s.Beak = BeakStyle.Pointed; s.BeakHook = 0.05f; s.BeakTipFrom = 0.7f; s.BeakGape = 24f * F.Deg;

            var b = s.Body = new BirdBodyProfile
            {
                NeckOval = 1.06f, BreastFeather = 0.0125f, BellyFeather = 0.0165f, BackFeather = 0.0145f, TailCovert = 0.026f, FeatherAspect = 0.38f, Lift = 0.08f,
                HackleHead = 0.0090f, HackleBase = 0.0130f, HackleAspect = 0.28f, HackleLift = 0.08f, HackleEnd = 0.10f,
                EdgeLight = 0.10f, UpperTailCovert = "back", UnderTailCovert = "undertail", ThighFeather = 0.013f, FoldedSecondary = 81f, ClawCurve = 75f,
            };
            BodyLoft(b, 0.0320f, 0.0265f, 0.0340f, 0.62f, 0.55f, 0.005f); NeckLoft(b, 0.0285f, 0.0201f, 0.0108f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0132f, NeckJoint = new Vector2(-1.0f, -0.85f), ZBack = -2.6f, ZBill = 1.42f,
                Crown = new ProfileCurve(-2.6f, -0.6f, -2.45f, -0.10f, -2.0f, 0.42f, -1.4f, 0.74f, -0.7f, 0.92f, 0f, 0.90f, 0.5f, 0.75f, 1.0f, 0.51f, 1.42f, 0.27f),
                Throat = new ProfileCurve(-2.6f, -0.9f, -2.4f, -1.42f, -1.7f, -1.72f, -0.8f, -1.74f, 0f, -1.50f, 0.6f, -1.14f, 1.0f, -0.84f, 1.42f, -0.52f),
                HalfWidth = new ProfileCurve(-2.6f, 0.05f, -2.4f, 0.60f, -1.9f, 0.94f, -1.1f, 1.06f, -0.4f, 1.02f, 0.1f, 0.90f, 0.6f, 0.68f, 1.0f, 0.48f, 1.42f, 0.29f),
                WidestY = new ProfileCurve(-2.6f, -0.7f, -1.3f, -0.40f, 0f, -0.30f, 1.42f, -0.12f),
                BrowY = new ProfileCurve(-2.6f, 0.35f, -1.2f, 0.65f, 0.6f, 0.62f, 1.42f, 0.2f), MouthY = new ProfileCurve(-2.6f, -0.6f, 0f, -0.44f, 0.8f, -0.32f, 1.42f, -0.16f),
                GapeZ = 0.72f, LipBack = 0.03f, LipFront = 0.05f, LipOut = 0.02f, OrbitDepth = 0f, LoreDepth = 0.06f, CheekOut = 0.04f, Bristles = 6, BristleLen = 0.35f,
                CulmenZ = new ProfileCurve(false, 0, 1.35f, 0.25f, 1.80f, 0.5f, 2.30f, 0.75f, 2.80f, 0.92f, 3.10f, 1f, 3.22f), CulmenY = new ProfileCurve(false, 0, 0.27f, 0.25f, 0.20f, 0.5f, 0.10f, 0.75f, -0.03f, 0.92f, -0.17f, 1f, -0.26f),
                TomiumZ = new ProfileCurve(0, 1.35f, 0.5f, 2.22f, 1f, 3.21f), TomiumY = new ProfileCurve(0, -0.16f, 0.5f, -0.13f, 0.85f, -0.19f, 1f, -0.27f),
                BillWidth = new ProfileCurve(0, 0.28f, 0.25f, 0.215f, 0.5f, 0.16f, 0.75f, 0.10f, 0.93f, 0.05f, 1f, 0.01f), BillSquare = 1.9f,
                LowerTopZ = new ProfileCurve(0, 1.30f, 1f, 3.12f), LowerTopY = new ProfileCurve(0, -0.16f, 0.5f, -0.115f, 1f, -0.235f),
                LowerBottomY = new ProfileCurve(0, -0.52f, 0.3f, -0.46f, 0.65f, -0.37f, 1f, -0.27f), LowerWidth = new ProfileCurve(0, 0.27f, 0.3f, 0.20f, 0.65f, 0.12f, 1f, 0.02f),
                Nostril = new Vector2(0.20f, 0.45f), NostrilLen = 0.09f, NostrilWid = 0.025f, NostrilSlant = 8f,
            };
            RoundEye(h, 0.27f, 0.52f, 0xA87408, 0x1A1208, 0x0E0E10);
            HeadFeathers(h, 0.27f, 0.22f, 0.38f, 0.80f, 0.46f, 0.56f, 0.26f, 0.08f, 0.3f);
            s.Head = h; DeriveFar(s);
            FrontBib(s);
            s.Finish = (m, pal, q) => { BreastCap(m, s, pal, q, 0.0125f, 0.38f); NeckSkirt(m, s, pal, q, 0.85f, 0.22f); Silky(m, 0.25f, "head", "neck", "body"); SkinRing(m, s, q, 0.27f, 0.35f, pal["ring"]); EyeFeathers(m, s, pal, q, default(Vector4)); BillFringe(m, s, pal, q, 46, 4f, 178f, a => a < 60 ? 0.24f : a < 120 ? 0.10f : 0.24f, 0.26f); };
            return s;
        }
    }
}
