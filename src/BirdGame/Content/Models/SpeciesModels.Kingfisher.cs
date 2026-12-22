using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Common kingfisher (Alcedo atthis), male: 16.5 cm with a 4 cm dagger bill, 25 cm span. Huge long head on a neckless body, stub tail, tiny
        /// red feet. Crown blue-green with pale turquoise bars, orange lores and ear patch, white neck flash, electric blue back stripe, orange
        /// underparts. Head units: 42 px of a side-view photograph.
        /// </summary>
        public static BirdSpec CommonKingfisher()
        {
            var s = new BirdSpec { Id = "kingfisher", Name = "Kingfisher", FlapHz = 14f, GlideTendency = 0.05f, Gait = GaitStyle.Shuffle, DisplayScale = 1.6f, StrideLength = 0.012f };
            SmallFrame(s, 0.080f, 0.0240f, 0.0200f, 0.0250f, 50f, 0.0220f, 0.0360f);
            s.Iris = C(0x0B0705);
            s.HalfSpan = 0.126f; s.ArmFrac = 0.42f; s.Chord = 0.060f; s.PrimaryLen = 0.066f; s.Fingers = 0.05f; s.TipRound = 0.5f; s.Primaries = 10; s.Secondaries = 10;
            s.TailCount = 12; s.TailLen = 0.034f; s.TailW = 0.013f; s.TailSpread = 14f * F.Deg; s.TailShape = 0.18f; s.TailDroop = 6f * F.Deg;
            s.HipHeight = 0.0210f; s.Tibia = 0.0150f; s.Tarsus = 0.0100f; s.LegR = 0.00125f; s.ThighR = 0.0050f; s.ToeLen = 0.0120f; s.ClawLen = 0.0042f;
            var p = s.Palette;
            p.Set("back", 0x07363E).Set("stripe", 0x0A6689).Set("rump", 0x0C5E86).Set("head", 0x08343C).Set("crown", 0x08343C).Set("spot", 0x156675).Set("face", 0x7C3F19).Set("white", 0xD8D4CD).Set("throat", 0xD7D1C6).Set("breast", 0x7C411D).Set("belly", 0x7F461F).Set("undertail", 0x7C411D)
             .Set("covert", 0x09353E).Set("secondary", 0x09353E).Set("tertial", 0x09353E).Set("primary", 0x1C3440).Set("primary_covert", 0x0C2C38).Set("tail", 0x0C3B68).Set("beak", 0x141416).Set("beak_lower", 0x161517).Set("beak_tip", 0x202022).Set("cere", 0x141416)
             .Set("legs", 0x722315).Set("claw", 0x2A1814).Set("underwing", 0x774B2C).Set("thigh", 0x79401C);
            s.PrimarySlots = new[] { "back", "stripe", "rump", "head", "crown", "spot", "covert", "secondary", "tertial", "tail", "primary_covert" };
            s.SecondarySlots = new[] { "face", "breast", "belly", "undertail", "thigh" };
            s.BodyColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["belly"], pl["breast"], t), F.Mix(pl["back"], pl["stripe"], F.Smooth(0.72f, 0.9f, up)), F.Smooth(0.10f, 0.28f, up));
            s.NeckColor = (pl, t, up, side, pos) =>
            {
                float white = F.Smooth(0.22f, 0.32f, up) * F.Smooth(0.72f, 0.60f, up) * F.Smooth(0.45f, 0.65f, t), teal = F.Smooth(-0.35f, -0.22f, up);
                return F.Mix(F.Mix(F.Mix(pl["breast"], pl["throat"], F.Smooth(0.45f, 0.65f, t)), pl["back"], teal), pl["white"], white);
            };
            s.FeatherBands = g => g == FeatherGroup.MedianCovert || g == FeatherGroup.GreaterCovert ? new[] { 0.78f, 0.84f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                switch (f.Group)
                {
                    // each covert ends in a small turquoise spot
                    case FeatherGroup.MedianCovert: case FeatherGroup.GreaterCovert: return F.Mix(pl["covert"], pl["spot"], F.Smooth(0.78f, 0.86f, u) * F.Smooth(0.75f, 0.35f, F.Abs(sv)));
                    case FeatherGroup.Plume: return pl["rump"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.Beak = BeakStyle.Pointed; s.BeakHook = 0f; s.BeakTipFrom = 0.9f; s.BeakGape = 16f * F.Deg;

            var b = s.Body = new BirdBodyProfile
            {
                NeckOval = 1.08f, BreastFeather = 0.0085f, BellyFeather = 0.0110f, BackFeather = 0.0090f, TailCovert = 0.018f, FeatherAspect = 0.42f, Lift = 0.07f,
                HackleHead = 0.0075f, HackleBase = 0.0090f, HackleAspect = 0.30f, HackleLift = 0.07f, HackleEnd = 0.08f,
                EdgeLight = 0.08f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.007f, FoldedSecondary = 81f, ClawCurve = 80f,
            };
            BodyLoft(b, 0.0240f, 0.0200f, 0.0250f, 0.62f, 0.62f, 0.004f); NeckLoft(b, 0.0225f, 0.0160f, 0.0088f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0103f, NeckJoint = new Vector2(-1.35f, -0.75f), ZBack = -3.3f, ZBill = 1.5f,
                Crown = new ProfileCurve(-3.3f, -0.5f, -3.1f, 0.05f, -2.6f, 0.52f, -1.9f, 0.86f, -1.1f, 1.04f, -0.4f, 1.03f, 0.2f, 0.90f, 0.8f, 0.64f, 1.2f, 0.42f, 1.5f, 0.27f),
                Throat = new ProfileCurve(-3.3f, -0.8f, -3.1f, -1.30f, -2.4f, -1.64f, -1.4f, -1.68f, -0.4f, -1.46f, 0.3f, -1.14f, 0.9f, -0.82f, 1.5f, -0.56f),
                HalfWidth = new ProfileCurve(-3.3f, 0.05f, -3.1f, 0.58f, -2.6f, 0.94f, -1.8f, 1.10f, -0.9f, 1.10f, -0.2f, 1.00f, 0.4f, 0.80f, 0.9f, 0.58f, 1.5f, 0.345f),
                WidestY = new ProfileCurve(-3.3f, -0.6f, -1.8f, -0.4f, -0.3f, -0.35f, 0.6f, -0.25f, 1.5f, -0.15f),
                BrowY = new ProfileCurve(-3.3f, 0.45f, -1.2f, 0.65f, 0.6f, 0.60f, 1.5f, 0.2f),
                MouthY = new ProfileCurve(-3.3f, -0.7f, 0f, -0.45f, 0.7f, -0.34f, 1.5f, -0.21f),
                GapeZ = 0.75f, LipBack = 0f, OrbitDepth = 0f, LoreDepth = 0.05f, CheekOut = 0.05f,
                CulmenZ = new ProfileCurve(false, 0, 1.42f, 0.3f, 2.45f, 0.6f, 3.60f, 0.85f, 4.60f, 1f, 5.20f), CulmenY = new ProfileCurve(false, 0, 0.26f, 0.3f, 0.15f, 0.6f, 0.02f, 0.85f, -0.13f, 1f, -0.24f),
                TomiumZ = new ProfileCurve(0, 1.42f, 1f, 5.19f), TomiumY = new ProfileCurve(0, -0.21f, 0.5f, -0.22f, 1f, -0.245f),
                BillWidth = new ProfileCurve(0, 0.335f, 0.25f, 0.27f, 0.5f, 0.20f, 0.75f, 0.12f, 0.93f, 0.05f, 1f, 0.01f), BillSquare = 1.75f,
                LowerTopZ = new ProfileCurve(0, 1.38f, 1f, 5.10f), LowerTopY = new ProfileCurve(0, -0.21f, 0.5f, -0.215f, 1f, -0.24f),
                LowerBottomY = new ProfileCurve(0, -0.57f, 0.3f, -0.53f, 0.6f, -0.43f, 0.85f, -0.32f, 1f, -0.25f), LowerWidth = new ProfileCurve(0, 0.32f, 0.3f, 0.25f, 0.6f, 0.16f, 0.9f, 0.05f, 1f, 0.01f),
                NostrilLen = 0f,
            };
            RoundEye(h, 0.275f, 0.52f, 0x1A1614, 0x070606, 0x5A2C14);
            HeadFeathers(h, 0.26f, 0.24f, 0.40f, 0.79f, 0.46f, 0.57f, 0.33f, 0.07f, 0.30f);
            HeadMap(s, h, (pl, q) =>
            {
                // loral stripe: orange above the gape line, black below it to the bill; behind the eye an orange patch, then a white flash
                float low = F.Lerp(-0.30f, -0.62f, F.Smooth(0.2f, -1.6f, q.Z)), topL = F.Lerp(0.02f, 0.40f, F.Smooth(-0.4f, 0.9f, q.Z));
                float band = F.Smooth(low - 0.05f, low + 0.05f, q.Y) * F.Smooth(topL + 0.05f, topL - 0.05f, q.Y), front = F.Smooth(0.25f, 0.4f, q.Z), rear = F.Smooth(-0.2f, -0.35f, q.Z) * F.Smooth(-1.75f, -1.60f, q.Z);
                float white = band * F.Smooth(-1.60f, -1.75f, q.Z) * F.Smooth(-3.1f, -2.9f, q.Z), malar = F.Smooth(low + 0.02f, low - 0.06f, q.Y) * F.Smooth(F.Lerp(-1.25f, -0.62f, F.Smooth(-1.2f, 1.2f, q.Z)) - 0.05f, F.Lerp(-1.25f, -0.62f, F.Smooth(-1.2f, 1.2f, q.Z)) + 0.05f, q.Y);
                // fine pale bars across the crown feathers
                float bar = F.Smooth(0.15f, 0.7f, F.Sin(q.Z * 21f + 1.6f * F.Sin(q.X * 9f))) * F.Smooth(0.05f, 0.30f, q.Y) * 0.65f;
                var crown = F.Mix(pl["crown"], pl["spot"], bar); var c = F.Mix(pl["throat"], crown, F.Smooth(-0.1f, 0.05f, q.Y));
                c = F.Mix(c, F.Mix(pl["head"], pl["spot"], 0.18f), malar);
                c = F.Mix(c, pl["face"], band * F.Clamp01(front + rear)); c = F.Mix(c, F.Mul(pl["head"], 0.3f), F.Smooth(0.10f, 0.04f, F.Abs(q.Y - 0.05f)) * F.Smooth(0.25f, 0.4f, q.Z) * F.Smooth(0.9f, 0.6f, q.Z));
                return F.Mix(c, pl["white"], white);
            });
            s.Head = h; DeriveFar(s);
            FrontBib(s);
            s.Finish = (m, pal, q) => { BreastCap(m, s, pal, q, 0.0085f, 0.42f); NeckSkirt(m, s, pal, q, 0.75f, 0.24f); Silky(m, 0.40f, "head", "neck", "body"); EyeFeathers(m, s, pal, q, default(Vector4)); BillFringe(m, s, pal, q, 46, 4f, 178f, a => a < 60 ? 0.26f : a < 120 ? 0.18f : 0.24f, 0.26f); Iridescent(m, "body"); };
            return s;
        }
    }
}
