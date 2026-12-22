using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Common raven (Corvus corax): 0.63 m, 1.35 m span. Long flat crown sloping without a step into a huge arched bill, nasal bristles over more
        /// than half of it, a beard of loose pointed throat hackles, long fingered wings and a wedge tail. Head units: 90 px of a side portrait.
        /// </summary>
        public static BirdSpec CommonRaven()
        {
            var s = new BirdSpec { Id = "raven", Name = "Raven", Playable = true, FlapHz = 3.6f, GlideTendency = 0.5f, Gait = GaitStyle.Walk, StrideLength = 0.09f };
            s.BodyLen = 0.325f; s.BodyW = 0.076f; s.BodyTop = 0.065f; s.BodyBot = 0.080f; s.Posture = 21f * F.Deg;
            s.NeckBase = new Vector3(0, 0.022f, 0.105f); s.NeckEnd = new Vector3(0, 0.050f, 0.054f); s.NeckBend = new Vector3(0, 0.022f, 0.032f);
            s.Iris = C(0x1E140E);
            s.HalfSpan = 0.665f; s.ArmFrac = 0.45f; s.Chord = 0.255f; s.PrimaryLen = 0.37f; s.Fingers = 0.85f; s.TipRound = 0.6f; s.Primaries = 10; s.Secondaries = 13;
            s.ShoulderX = 0.68f; s.ShoulderY = 0.45f; s.ShoulderZ = 0.25f;
            s.TailCount = 12; s.TailLen = 0.245f; s.TailW = 0.046f; s.TailSpread = 26f * F.Deg; s.TailShape = 0.34f; s.TailDroop = 2f * F.Deg;
            s.HipHeight = 0.148f; s.HipX = 0.50f; s.HipY = -0.35f; s.HipZ = -0.05f; s.Tibia = 0.094f; s.Tarsus = 0.069f; s.LegR = 0.0056f; s.ThighR = 0.031f; s.ToeLen = 0.052f; s.ClawLen = 0.019f; s.TalonThick = 1.1f; s.FeatheredTarsus = 0.15f;
            s.TuckY = 0f; s.TuckZ = 1.4f; s.TuckToes = 2.2f;
            CorvidBlack(s);
            s.Palette.Set("sheen", 0x11172B).Set("sheen2", 0x1C1530).Set("beak", 0x0B0B0D).Set("beak_lower", 0x0A0A0C);
            s.HeadLen = 0.088f; s.HeadW = 0.028f; s.HeadTop = 0.028f; s.HeadBot = 0.032f; s.HeadCenter = new Vector3(0, 0.012f, 0.020f); s.HeadFrontTaper = 0.86f; s.NeckR0 = 0.058f; s.NeckR1 = 0.034f;
            s.EyeR = 0.0062f; s.Beak = BeakStyle.Pointed; s.BeakLen = 0.066f; s.BeakW = 0.017f; s.BeakH = 0.030f; s.BeakHook = 0.2f; s.BeakT = 0.9f; s.BeakTipFrom = 0.85f; s.BeakGape = 24f * F.Deg;

            s.Body = new BirdBodyProfile
            {
                NeckOval = 1.12f, BreastFeather = 0.030f, BellyFeather = 0.040f, BackFeather = 0.035f, TailCovert = 0.075f, FeatherAspect = 0.56f, Lift = 0.10f,
                HackleHead = 0.034f, HackleBase = 0.062f, HackleAspect = 0.15f, HackleLift = 0.20f, HackleEnd = 0.16f,
                EdgeLight = 0.30f, UpperTailCovert = "back", UnderTailCovert = "belly", ThighFeather = 0.044f, FoldedSecondary = 83f, ClawCurve = 90f,
            };
            BodyLoft(s.Body, 0.076f, 0.065f, 0.080f, 0.60f, 0.35f, 0.015f); NeckLoft(s.Body, 0.066f, 0.0360f, 0.0200f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0200f, NeckJoint = new Vector2(-1.35f, -0.95f), ZBack = -3.2f, ZBill = 1.65f,
                Crown = new ProfileCurve(-3.2f, -0.6f, -2.95f, 0.02f, -2.5f, 0.46f, -1.9f, 0.82f, -1.2f, 1.06f, -0.5f, 1.17f, 0f, 1.15f, 0.6f, 1.05f, 1.1f, 0.90f, 1.65f, 0.68f),
                Throat = new ProfileCurve(-3.2f, -0.95f, -2.95f, -1.62f, -2.3f, -2.05f, -1.4f, -2.16f, -0.5f, -2.06f, 0.3f, -1.82f, 0.9f, -1.57f, 1.65f, -1.32f),
                HalfWidth = new ProfileCurve(-3.2f, 0.05f, -2.95f, 0.72f, -2.4f, 1.14f, -1.7f, 1.34f, -0.9f, 1.34f, -0.3f, 1.24f, 0.2f, 1.10f, 0.7f, 0.94f, 1.2f, 0.76f, 1.65f, 0.62f),
                WidestY = new ProfileCurve(-3.2f, -0.75f, -2f, -0.5f, -1f, -0.5f, 0f, -0.5f, 1f, -0.55f, 1.65f, -0.6f),
                SquareTop = new ProfileCurve(-3f, 2f, -0.5f, 2.45f, 0.6f, 2.4f, 1.65f, 2f),
                BrowY = new ProfileCurve(-3f, 0.45f, -1.2f, 0.75f, 0.6f, 0.78f, 1.65f, 0.4f), BrowOut = new ProfileCurve(-1.2f, 0f, 1.5f, 0f),
                MouthY = new ProfileCurve(-3.2f, -0.95f, 0f, -0.80f, 0.35f, -0.74f, 1f, -0.64f, 1.65f, -0.60f),
                GapeZ = 0.35f, LipBack = 0f, OrbitDepth = 0.03f, LoreDepth = 0.10f, CheekOut = 0.06f,
                CulmenZ = new ProfileCurve(false, 0, 1.55f, 0.2f, 2.25f, 0.4f, 2.92f, 0.6f, 3.55f, 0.76f, 4.05f, 0.88f, 4.42f, 0.95f, 4.62f, 1f, 4.74f),
                CulmenY = new ProfileCurve(false, 0, 0.69f, 0.2f, 0.53f, 0.4f, 0.33f, 0.6f, 0.07f, 0.76f, -0.22f, 0.88f, -0.55f, 0.95f, -0.86f, 1f, -1.18f),
                TomiumZ = new ProfileCurve(0, 1.55f, 0.2f, 2.15f, 0.4f, 2.75f, 0.6f, 3.35f, 0.76f, 3.85f, 0.88f, 4.28f, 0.95f, 4.50f, 1f, 4.72f),
                TomiumY = new ProfileCurve(0, -0.61f, 0.2f, -0.59f, 0.4f, -0.57f, 0.6f, -0.64f, 0.76f, -0.78f, 0.88f, -0.95f, 0.95f, -1.06f, 1f, -1.18f),
                BillWidth = new ProfileCurve(0, 0.60f, 0.2f, 0.53f, 0.4f, 0.45f, 0.6f, 0.36f, 0.76f, 0.27f, 0.88f, 0.18f, 0.95f, 0.11f, 1f, 0.015f), BillSquare = 1.85f,
                LowerTopZ = new ProfileCurve(0, 1.48f, 1f, 4.48f), LowerTopY = new ProfileCurve(0, -0.60f, 0.4f, -0.54f, 0.7f, -0.68f, 1f, -1.02f),
                LowerBottomY = new ProfileCurve(0, -1.27f, 0.3f, -1.27f, 0.6f, -1.24f, 0.85f, -1.15f, 1f, -1.07f), LowerWidth = new ProfileCurve(0, 0.58f, 0.3f, 0.50f, 0.6f, 0.36f, 0.85f, 0.20f, 1f, 0.03f),
                NostrilLen = 0f,
            };
            RoundEye(h, 0.265f, 0.52f, 0x161617, 0x050506, 0x09090A);
            HeadFeathers(h, 0.34f, 0.28f, 0.48f, 1.50f, 0.70f, 1.90f, 0.18f, 0.12f, 1.30f);
            // the beard: long pointed hackles hanging from chin and throat
            h.Tufts = new[]
            {
                new BirdTuft { From = new Vector2(1.0f, 172f), To = new Vector2(-0.9f, 158f), Count = 9, LenFrom = 0.8f, LenTo = 2.0f, Aspect = 0.15f, Taper = 0.2f, Dir = new Vector3(0.05f, -1f, -0.30f), Bend = new Vector3(0, -0.10f, -0.15f), Spread = 0.16f },
                new BirdTuft { From = new Vector2(0.7f, 150f), To = new Vector2(-1.3f, 138f), Count = 8, LenFrom = 0.7f, LenTo = 1.8f, Aspect = 0.15f, Taper = 0.2f, Dir = new Vector3(0.22f, -1f, -0.45f), Bend = new Vector3(-0.1f, -0.10f, -0.15f), Spread = 0.16f },
            };
            s.Head = h;
            FrontBib(s);
            s.Finish = (m, pal, q) =>
            { BreastCap(m, s, pal, q, 0.03f, 0.56f); NeckSkirt(m, s, pal, q, 1.3f, 0.17f); Silky(m, 0.25f, "head", "neck", "body"); 
                NasalBristles(m, s, pal, q, 0.56f, 0.38f, 110, 0.105f);
                EyeFeathers(m, s, pal, q, default); BillFringe(m, s, pal, q, 80, 3f, 178f, a => a < 80 ? 0.6f : a < 125 ? 0.32f : 0.7f, 0.20f);
                Iridescent(m, "body", "wing_l", "wing_l_tip", "wing_r", "wing_r_tip", "tail");
            };
            return s;
        }
    }
}
