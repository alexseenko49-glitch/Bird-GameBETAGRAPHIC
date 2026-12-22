using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Ruby-throated hummingbird (Archilochus colubris), male: 8.5 cm, 10.5 cm span, 3 g. Low flat head running straight into a needle bill
        /// longer than the skull, black chin and lores, ruby gorget of scale feathers, white collar, metallic green back, long sabre wings that
        /// are almost all hand, forked dark tail, tiny feet. Head units: 67 px of a portrait.
        /// </summary>
        public static BirdSpec RubyThroat()
        {
            var s = new BirdSpec { Id = "hummingbird", Name = "Hummingbird", Playable = true, FlapHz = 45f, GlideTendency = 0f, Gait = GaitStyle.Hop, DisplayScale = 3f, StrideLength = 0.012f };
            SmallFrame(s, 0.0440f, 0.0108f, 0.0090f, 0.0115f, 34f, 0.0125f, 0.0200f);
            s.Iris = C(0x120C0A);
            s.HalfSpan = 0.0530f; s.ArmFrac = 0.20f; s.Chord = 0.0170f; s.PrimaryLen = 0.0420f; s.Fingers = 0f; s.TipRound = 0.02f; s.Primaries = 10; s.Secondaries = 6;
            s.TailCount = 10; s.TailLen = 0.0260f; s.TailW = 0.0060f; s.TailSpread = 24f * F.Deg; s.TailShape = -0.28f; s.TailDroop = 2f * F.Deg;
            s.HipHeight = 0.0088f; s.Tibia = 0.0062f; s.Tarsus = 0.0042f; s.LegR = 0.00042f; s.ThighR = 0.0017f; s.ToeLen = 0.0045f; s.ClawLen = 0.0018f;
            var p = s.Palette;
            p.Set("back", 0x3A7A34).Set("rump", 0x3A7A34).Set("head", 0x346B34).Set("crown", 0x346B34).Set("dark", 0x0C0C0E).Set("belly", 0xC9C6BE).Set("flank", 0x6E7A5C).Set("breast", 0xE4E1DB).Set("collar", 0xE8E6E1).Set("undertail", 0xD6D3CB).Set("throat", 0xB01A16).Set("gorget_hi", 0xD03A1C)
             .Set("covert", 0x36702F).Set("secondary", 0x2C2A2C).Set("tertial", 0x2E302E).Set("primary", 0x262428).Set("primary_covert", 0x2C332C).Set("tail", 0x1C1A22).Set("tail_mid", 0x2E5C2E).Set("tail_tip", 0x18161C)
             .Set("beak", 0x101012).Set("beak_lower", 0x0F0F11).Set("beak_tip", 0x18181A).Set("cere", 0x101012).Set("legs", 0x1E1C1C).Set("claw", 0x151515).Set("underwing", 0x3E3C3E).Set("thigh", 0xC4C1B8);
            s.PrimarySlots = new[] { "back", "head", "crown", "covert", "rump", "flank" };
            s.SecondarySlots = new[] { "throat", "gorget_hi" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var bot = F.Mix(F.Mix(pl["undertail"], pl["belly"], F.Smooth(0.15f, 0.35f, t)), pl["breast"], F.Smooth(0.66f, 0.80f, t));
                bot = F.Mix(bot, pl["flank"], F.Smooth(-0.75f, -0.2f, up) * F.Smooth(0.82f, 0.66f, t) * 0.8f);
                return F.Mix(bot, pl["back"], F.Smooth(0.05f, 0.35f, up));
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["collar"], pl["throat"], F.Smooth(0.62f, 0.80f, t)), pl["back"], F.Smooth(0.0f, 0.25f, up));
            s.FeatherBands = g => null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                switch (f.Group)
                {
                    case FeatherGroup.Tail: return f.Frac < 0.3f ? pl["tail_mid"] : F.Mix(pl["tail"], pl["tail_tip"], F.Smooth(0.75f, 0.95f, u));
                    case FeatherGroup.MedianCovert: case FeatherGroup.GreaterCovert: case FeatherGroup.Plume: return pl["covert"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.Beak = BeakStyle.Needle; s.BeakHook = 0.02f; s.BeakTipFrom = 0.9f; s.BeakGape = 9f * F.Deg; s.LowerBeakLen = 0.98f;

            var b = s.Body = new BirdBodyProfile
            {
                NeckOval = 1.05f, BreastFeather = 0.0042f, BellyFeather = 0.0054f, BackFeather = 0.0044f, TailCovert = 0.0080f, FeatherAspect = 0.55f, Lift = 0.08f,
                HackleHead = 0.0030f, HackleBase = 0.0044f, HackleAspect = 0.55f, HackleLift = 0.07f, HackleEnd = 0.10f,
                EdgeLight = 0.12f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.0035f, FoldedSecondary = 84f, ClawCurve = 90f, FlightWidth = 1.15f,
            };
            BodyLoft(b, 0.0108f, 0.0090f, 0.0115f, 0.64f, 0.45f, 0.0016f); NeckLoft(b, 0.0092f, 0.0070f, 0.0056f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0058f, NeckJoint = new Vector2(-0.80f, -0.70f), ZBack = -2.1f, ZBill = 1.62f,
                Crown = new ProfileCurve(-2.1f, -0.45f, -1.95f, 0.02f, -1.6f, 0.36f, -1.1f, 0.62f, -0.5f, 0.76f, 0.1f, 0.74f, 0.6f, 0.60f, 1.1f, 0.38f, 1.62f, 0.165f),
                Throat = new ProfileCurve(-2.1f, -0.7f, -1.95f, -1.08f, -1.4f, -1.32f, -0.7f, -1.34f, 0f, -1.12f, 0.6f, -0.74f, 1.1f, -0.42f, 1.62f, -0.165f),
                HalfWidth = new ProfileCurve(-2.1f, 0.05f, -1.95f, 0.48f, -1.5f, 0.74f, -0.9f, 0.84f, -0.3f, 0.82f, 0.2f, 0.70f, 0.7f, 0.47f, 1.1f, 0.29f, 1.62f, 0.135f),
                WidestY = new ProfileCurve(-2.1f, -0.55f, -1f, -0.25f, 0f, -0.15f, 1.62f, 0f),
                BrowY = new ProfileCurve(-2.1f, 0.30f, -1.2f, 0.50f, 0.5f, 0.45f, 1.62f, 0.1f),
                MouthY = new ProfileCurve(-2.1f, -0.4f, 0f, -0.20f, 1.1f, -0.06f, 1.62f, -0.01f),
                GapeZ = 1.15f, LipBack = 0f, OrbitDepth = 0f, LoreDepth = 0f, CheekOut = 0.02f,
                CulmenZ = new ProfileCurve(false, 0, 1.55f, 0.15f, 2.02f, 0.5f, 3.18f, 0.85f, 4.32f, 1f, 4.80f), CulmenY = new ProfileCurve(false, 0, 0.16f, 0.15f, 0.105f, 0.5f, 0.085f, 0.85f, 0.055f, 1f, 0.015f),
                TomiumZ = new ProfileCurve(0, 1.55f, 1f, 4.79f), TomiumY = new ProfileCurve(0, -0.01f, 0.5f, 0.005f, 1f, 0.005f),
                BillWidth = new ProfileCurve(0, 0.130f, 0.15f, 0.095f, 0.5f, 0.072f, 0.85f, 0.055f, 1f, 0.012f), BillSquare = 1.95f,
                LowerTopZ = new ProfileCurve(0, 1.52f, 1f, 4.72f), LowerTopY = new ProfileCurve(0, -0.01f, 0.5f, 0.008f, 1f, 0.008f),
                LowerBottomY = new ProfileCurve(0, -0.165f, 0.15f, -0.105f, 0.5f, -0.070f, 0.9f, -0.035f, 1f, -0.008f), LowerWidth = new ProfileCurve(0, 0.125f, 0.15f, 0.090f, 0.5f, 0.066f, 0.9f, 0.045f, 1f, 0.01f),
                NostrilLen = 0f,
            };
            RoundEye(h, 0.265f, 0.52f, 0x2A2A2A, 0x080808, 0x5A6250, 20f);
            HeadFeathers(h, 0.20f, 0.15f, 0.27f, 0.42f, 0.28f, 0.34f, 0.62f, 0.06f, 0.1f);
            HeadMap(s, h, (pl, q) =>
            {
                float gor = F.Smooth(0.05f, -0.06f, q.Y - F.Lerp(-0.72f, -0.10f, F.Smooth(-1.5f, 1.2f, q.Z))), lore = F.Smooth(0.18f, 0.06f, F.Abs(q.Y + 0.10f - 0.05f * q.Z)) * F.Smooth(0.1f, 0.4f, q.Z);
                float chin = F.Smooth(0.75f, 1.15f, q.Z + 0.4f * q.Y), spot = F.Exp(-((q.Z + 0.46f) * (q.Z + 0.46f) + (q.Y - 0.02f) * (q.Y - 0.02f)) / 0.012f) * 0.8f;
                var g = F.Mix(pl["throat"], pl["gorget_hi"], F.Smooth(-0.6f, -1.2f, q.Y));
                var c = F.Mix(pl["crown"], F.Mul(pl["head"], 0.75f), F.Smooth(0.2f, -0.2f, q.Y));
                c = F.Mix(F.Mix(c, g, gor), pl["dark"], F.Clamp01(lore + chin * F.Smooth(0.25f, 0.05f, q.Y)));
                return F.Mix(c, pl["collar"], spot);
            });
            s.Head = h; DeriveFar(s);
            s.Finish = (m, pal, q) => { EyeFeathers(m, s, pal, q, C(0xC4C2BA)); BillFringe(m, s, pal, q, 24, 4f, 178f, a => 0.18f, 0.34f); Iridescent(m, "head", "neck", "body"); };
            return s;
        }
    }
}
