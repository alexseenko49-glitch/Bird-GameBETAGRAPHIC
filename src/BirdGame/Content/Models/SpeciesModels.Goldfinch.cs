using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// European goldfinch (Carduelis carduelis): 12.5 cm, 23 cm span. Long fine ivory bill, blood-red face with black lores, white cheeks, black
        /// crown that runs down behind them; tan back and breast sides, black wing with a broad yellow bar, notched tail with white spots.
        /// Head units: 40 px of a portrait.
        /// </summary>
        public static BirdSpec EuropeanGoldfinch()
        {
            var s = new BirdSpec { Id = "goldfinch", Name = "Goldfinch", FlapHz = 13f, Undulating = 0.5f, GlideTendency = 0.1f, Gait = GaitStyle.Hop, DisplayScale = 1.6f, StrideLength = 0.018f };
            SmallFrame(s, 0.074f, 0.0205f, 0.0170f, 0.0225f, 32f, 0.0195f, 0.0305f);
            s.Iris = C(0x0C0704);
            s.HalfSpan = 0.118f; s.ArmFrac = 0.40f; s.Chord = 0.050f; s.PrimaryLen = 0.069f; s.Fingers = 0.05f; s.TipRound = 0.25f; s.Primaries = 9; s.Secondaries = 9;
            s.TailCount = 12; s.TailLen = 0.049f; s.TailW = 0.011f; s.TailSpread = 14f * F.Deg; s.TailShape = -0.16f; s.TailDroop = 0f;
            s.HipHeight = 0.0270f; s.Tibia = 0.0180f; s.Tarsus = 0.0145f; s.LegR = 0.00095f; s.ThighR = 0.0052f; s.ToeLen = 0.0125f; s.ClawLen = 0.0042f;
            var p = s.Palette;
            p.Set("back", 0x46321F).Set("rump", 0xA89880).Set("head", 0x0C0C0F).Set("cap", 0x0C0C0F).Set("face", 0x74100C).Set("cheek", 0xCFCABF).Set("breast", 0x5C442A).Set("belly", 0xCFCABF).Set("undertail", 0xCECABF).Set("nape", 0x4C3824)
             .Set("covert", 0x0D0D10).Set("yellow", 0x9A7A08).Set("secondary", 0x0E0E11).Set("primary", 0x0D0D10).Set("tertial", 0x0E0E11).Set("primary_covert", 0x0D0D10).Set("tail", 0x0D0D10).Set("white", 0xD2CEC6)
             .Set("beak", 0x9A8A7C).Set("beak_lower", 0xA08F82).Set("beak_tip", 0x4A403A).Set("cere", 0x9A8A7C).Set("legs", 0x6A4C3C).Set("claw", 0x2A201A).Set("underwing", 0xB0A898).Set("thigh", 0xB8AC98);
            s.PrimarySlots = new[] { "back", "breast", "nape", "rump" };
            s.SecondarySlots = new[] { "face", "yellow" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                float patch = F.Smooth(-0.92f, -0.62f, up) * F.Smooth(0.48f, 0.66f, t); // tan patches on the breast sides, white between them
                var c = F.Mix(F.Mix(F.Mix(pl["undertail"], pl["belly"], F.Smooth(0.2f, 0.4f, t)), pl["breast"], F.Smooth(-0.5f, 0f, up) * 0.45f), pl["breast"], patch);
                return F.Mix(c, F.Mix(pl["rump"], pl["back"], F.Smooth(0.28f, 0.42f, t)), F.Smooth(0.05f, 0.28f, up));
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["breast"], pl["cheek"], F.Smooth(0.45f, 0.75f, t)), pl["nape"], F.Smooth(-0.1f, 0.25f, up));
            s.FeatherBands = g => g == FeatherGroup.Secondary || g == FeatherGroup.Primary ? new[] { 0.52f, 0.58f, 0.86f, 0.92f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                switch (f.Group)
                {
                    case FeatherGroup.Secondary: return F.Mix(F.Mix(pl["yellow"], pl["secondary"], F.Smooth(0.58f, 0.64f, u)), pl["white"], F.Smooth(0.88f, 0.94f, u));
                    case FeatherGroup.Primary: return F.Mix(F.Mix(pl["primary"], pl["yellow"], F.Smooth(0.50f, 0.42f, u) * F.Smooth(1f, 0.85f, f.Frac)), pl["white"], F.Smooth(0.93f, 0.97f, u));
                    case FeatherGroup.GreaterCovert: return F.Mix(pl["covert"], pl["yellow"], F.Smooth(0.10f, 0.30f, u));
                    case FeatherGroup.Tail: return F.Mix(pl["tail"], pl["white"], f.Frac < 0.35f ? F.Smooth(0.94f, 0.98f, u) : f.Frac > 0.6f ? F.Smooth(0.5f, 0.6f, u) * F.Smooth(0.85f, 0.75f, u) : 0f);
                    case FeatherGroup.Plume: return pl["rump"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.Beak = BeakStyle.Conical; s.BeakHook = 0f; s.BeakTipFrom = 0.80f; s.BeakGape = 18f * F.Deg;

            var b = s.Body = new BirdBodyProfile
            {
                NeckOval = 1.05f, BreastFeather = 0.0078f, BellyFeather = 0.0105f, BackFeather = 0.0090f, TailCovert = 0.017f, FeatherAspect = 0.36f, Lift = 0.09f,
                HackleHead = 0.0062f, HackleBase = 0.0080f, HackleAspect = 0.30f, HackleLift = 0.08f, HackleEnd = 0.10f,
                EdgeLight = 0.08f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.008f, FoldedSecondary = 82f, ClawCurve = 80f,
            };
            BodyLoft(b, 0.0205f, 0.0170f, 0.0225f, 0.62f, 0.60f, 0.003f); NeckLoft(b, 0.0185f, 0.0126f, 0.0066f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0077f, NeckJoint = new Vector2(-1.0f, -0.80f), ZBack = -2.6f, ZBill = 1.35f,
                Crown = new ProfileCurve(-2.6f, -0.5f, -2.4f, 0.12f, -2.0f, 0.70f, -1.3f, 1.18f, -0.5f, 1.42f, 0.1f, 1.40f, 0.6f, 1.22f, 1.0f, 0.88f, 1.35f, 0.36f),
                Throat = new ProfileCurve(-2.6f, -0.8f, -2.4f, -1.38f, -1.7f, -1.72f, -0.8f, -1.76f, 0f, -1.62f, 0.6f, -1.36f, 1.0f, -1.06f, 1.35f, -0.70f),
                HalfWidth = new ProfileCurve(-2.6f, 0.05f, -2.4f, 0.64f, -1.8f, 1.08f, -1.1f, 1.22f, -0.4f, 1.18f, 0.1f, 1.04f, 0.6f, 0.80f, 1.0f, 0.56f, 1.35f, 0.33f),
                WidestY = new ProfileCurve(-2.6f, -0.6f, -1.3f, -0.3f, 0f, -0.25f, 1.35f, -0.15f),
                BrowY = new ProfileCurve(-2.6f, 0.45f, -1.2f, 0.75f, 0.6f, 0.75f, 1.35f, 0.3f), MouthY = new ProfileCurve(-2.6f, -0.7f, 0f, -0.45f, 0.95f, -0.34f, 1.35f, -0.22f),
                GapeZ = 1.0f, LipBack = 0f, OrbitDepth = 0f, LoreDepth = 0.05f, CheekOut = 0.05f,
                CulmenZ = new ProfileCurve(false, 0, 1.28f, 0.25f, 1.68f, 0.5f, 2.12f, 0.75f, 2.55f, 1f, 2.98f), CulmenY = new ProfileCurve(false, 0, 0.35f, 0.25f, 0.20f, 0.5f, 0.03f, 0.75f, -0.14f, 1f, -0.32f),
                TomiumZ = new ProfileCurve(0, 1.28f, 1f, 2.97f), TomiumY = new ProfileCurve(0, -0.22f, 0.5f, -0.20f, 1f, -0.33f),
                BillWidth = new ProfileCurve(0, 0.32f, 0.25f, 0.25f, 0.5f, 0.165f, 0.75f, 0.09f, 1f, 0.01f), BillSquare = 1.9f,
                LowerTopZ = new ProfileCurve(0, 1.24f, 1f, 2.90f), LowerTopY = new ProfileCurve(0, -0.22f, 0.5f, -0.18f, 1f, -0.31f),
                LowerBottomY = new ProfileCurve(0, -0.71f, 0.3f, -0.60f, 0.65f, -0.44f, 1f, -0.34f), LowerWidth = new ProfileCurve(0, 0.31f, 0.3f, 0.22f, 0.65f, 0.11f, 1f, 0.01f),
                NostrilLen = 0f,
            };
            RoundEye(h, 0.268f, 0.52f, 0x1A1412, 0x060505, 0x0C0B0D);
            HeadFeathers(h, 0.27f, 0.23f, 0.38f, 0.85f, 0.46f, 0.56f, 0.36f, 0.08f, 0.4f);
            HeadMap(s, h, (pl, q) =>
            {
                float r = F.Sqrt(q.Y * q.Y * 0.80f + q.Z * q.Z);
                float red = F.Smooth(-0.42f, -0.30f, q.Z + 0.10f * Math.Max(0f, q.Y)) * F.Smooth(1.24f, 1.12f, q.Y + 0.1f * q.Z) * F.Smooth(-1.42f, -1.30f, q.Y) * F.Smooth(0f, 0.12f, q.Z + 0.45f + 0.35f * F.Smooth(-0.3f, -1.3f, q.Y) * -1f);
                float black = Math.Max(F.Smooth(0.34f, 0.22f, F.Abs(q.Y + 0.08f * q.Z)) * F.Smooth(-0.05f, 0.15f, q.Z), F.Smooth(0.44f, 0.36f, r));
                float cap = Math.Max(F.Smooth(1.10f, 1.22f, q.Y + 0.1f * q.Z), F.Smooth(-1.30f, -1.42f, q.Z - 0.22f * q.Y) * F.Smooth(-2.35f, -2.20f, q.Z) * F.Smooth(-1.45f, -1.25f, q.Y));
                var c = F.Mix(pl["cheek"], pl["nape"], F.Smooth(-2.1f, -2.35f, q.Z)); c = F.Mix(c, pl["face"], red);
                return F.Mix(c, pl["cap"], F.Clamp01(Math.Max(cap, black)));
            });
            s.Head = h; DeriveFar(s);
            FrontBib(s);
            s.Finish = (m, pal, q) => { BreastCap(m, s, pal, q, 0.0078f, 0.36f); NeckSkirt(m, s, pal, q, 0.78f, 0.24f); Silky(m, 0.40f, "head", "neck", "body"); EyeFeathers(m, s, pal, q, default(Vector4)); BillFringe(m, s, pal, q, 46, 4f, 178f, a => a < 80 ? 0.24f : a < 120 ? 0.14f : 0.22f, 0.26f); };
            return s;
        }
    }
}
