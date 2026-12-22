using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Eurasian bullfinch (Pyrrhula pyrrhula), male: 16 cm, 24 cm span. Bull-necked and round, low forehead, stubby swollen black bill as deep as
        /// long. Glossy black cap down to the eye and chin, rose-red cheeks and breast, ash-grey back, white rump and wing bar.
        /// Head units: 33 px of a portrait.
        /// </summary>
        public static BirdSpec EurasianBullfinch()
        {
            var s = new BirdSpec { Id = "bullfinch", Name = "Bullfinch", Playable = true, Gait = GaitStyle.Hop, FlapHz = 11f, Undulating = 0.35f, GlideTendency = 0.1f, DisplayScale = 1.6f, StrideLength = 0.02f };
            SmallFrame(s, 0.092f, 0.0290f, 0.0250f, 0.0325f, 30f, 0.0205f, 0.0360f);
            s.Iris = C(0x0B0705);
            s.HalfSpan = 0.128f; s.ArmFrac = 0.42f; s.Chord = 0.060f; s.PrimaryLen = 0.074f; s.Fingers = 0.2f; s.TipRound = 0.6f; s.Primaries = 9; s.Secondaries = 9;
            s.TailCount = 12; s.TailLen = 0.066f; s.TailW = 0.013f; s.TailSpread = 13f * F.Deg; s.TailShape = -0.08f; s.TailDroop = 0f;
            s.HipHeight = 0.0335f; s.Tibia = 0.0225f; s.Tarsus = 0.0180f; s.LegR = 0.00125f; s.ThighR = 0.0075f; s.ToeLen = 0.0145f; s.ClawLen = 0.0048f;
            var p = s.Palette;
            p.Set("back", 0x4A4F57).Set("rump", 0xD7D7D3).Set("head", 0x0C0D11).Set("cap", 0x0C0D11).Set("face", 0x813223).Set("breast", 0x7E3122).Set("belly", 0x80382A).Set("undertail", 0xD1D0CC).Set("nape", 0x4A4F57)
             .Set("covert", 0x121318).Set("bar", 0x737576).Set("secondary", 0x0F1118).Set("primary", 0x101116).Set("tertial", 0x111318).Set("tail", 0x0D0E14).Set("beak", 0x1C1D21).Set("beak_lower", 0x191A1D).Set("beak_tip", 0x26272B).Set("cere", 0x1C1C1F)
             .Set("legs", 0x382722).Set("claw", 0x2A1E1A).Set("underwing", 0xB4B4B4).Set("thigh", 0x7C706A);
            s.PrimarySlots = new[] { "breast", "belly", "face" };
            s.SecondarySlots = new[] { "back", "nape" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var top = F.Mix(pl["rump"], pl["back"], F.Smooth(0.24f, 0.34f, t));
                var bot = F.Mix(pl["undertail"], F.Mix(pl["belly"], pl["breast"], F.Smooth(0.4f, 0.8f, t)), F.Smooth(0.24f, 0.36f, t));
                return F.Mix(bot, top, F.Smooth(0.18f, 0.36f, up));
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["breast"], pl["nape"], F.Smooth(0.12f, 0.34f, up + 0.25f * (1 - t))), pl["cap"], F.Smooth(0.86f, 0.98f, t) * F.Smooth(0.45f, 0.7f, up));
            s.FeatherBands = g => g == FeatherGroup.GreaterCovert ? new[] { 0.60f, 0.66f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                switch (f.Group)
                {
                    case FeatherGroup.GreaterCovert: return F.Mix(pl["covert"], pl["bar"], F.Smooth(0.60f, 0.66f, u));
                    case FeatherGroup.MedianCovert: return f.Frac < 0.35f ? pl["back"] : F.Mix(pl["back"], pl["covert"], 0.8f);
                    case FeatherGroup.Plume: return pl["rump"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.Beak = BeakStyle.Conical; s.BeakHook = 0.12f; s.BeakTipFrom = 0.85f; s.BeakGape = 20f * F.Deg;

            var b = s.Body = new BirdBodyProfile
            {
                NeckOval = 1.05f, BreastFeather = 0.0100f, BellyFeather = 0.0130f, BackFeather = 0.0115f, TailCovert = 0.022f, FeatherAspect = 0.34f, Lift = 0.09f,
                HackleHead = 0.0085f, HackleBase = 0.0105f, HackleAspect = 0.28f, HackleLift = 0.07f, HackleEnd = 0.08f,
                EdgeLight = 0.12f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.010f, FoldedSecondary = 81f, ClawCurve = 80f,
            };
            BodyLoft(b, 0.0290f, 0.0250f, 0.0325f, 0.62f, 0.72f, 0.004f); NeckLoft(b, 0.0265f, 0.0154f, 0.0080f);
            // lower edge of the black cap over z: along the lower lid, then down in front of the cheek to the chin
            var cap = new ProfileCurve(-2.9f, 0.45f, -2.0f, 0.34f, -1.0f, 0.12f, -0.4f, -0.14f, 0f, -0.36f, 0.5f, -0.62f, 0.85f, -0.95f, 1.1f, -1.35f, 1.3f, -1.6f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0084f, NeckJoint = new Vector2(-1.0f, -0.80f), ZBack = -2.9f, ZBill = 1.28f,
                Crown = new ProfileCurve(-2.9f, -0.5f, -2.7f, 0.10f, -2.2f, 0.68f, -1.5f, 1.07f, -0.7f, 1.24f, 0f, 1.21f, 0.5f, 1.08f, 0.9f, 0.88f, 1.1f, 0.73f, 1.28f, 0.56f),
                Throat = new ProfileCurve(-2.9f, -0.8f, -2.7f, -1.42f, -2.0f, -1.80f, -1.0f, -1.82f, -0.1f, -1.62f, 0.5f, -1.34f, 0.9f, -1.08f, 1.28f, -0.80f),
                HalfWidth = new ProfileCurve(-2.9f, 0.05f, -2.7f, 0.72f, -2.1f, 1.20f, -1.3f, 1.38f, -0.6f, 1.33f, 0f, 1.17f, 0.5f, 0.94f, 0.9f, 0.73f, 1.28f, 0.54f),
                WidestY = new ProfileCurve(-2.9f, -0.6f, -1.5f, -0.4f, -0.3f, -0.35f, 0.6f, -0.3f, 1.28f, -0.22f),
                BrowY = new ProfileCurve(-2.9f, 0.45f, -1.2f, 0.75f, 0.6f, 0.72f, 1.28f, 0.4f),
                MouthY = new ProfileCurve(-2.9f, -0.7f, 0f, -0.55f, 0.75f, -0.42f, 1.28f, -0.24f),
                GapeZ = 0.85f, LipBack = 0f, OrbitDepth = 0f, LoreDepth = 0.05f, CheekOut = 0.08f,
                CulmenZ = new ProfileCurve(false, 0, 1.20f, 0.2f, 1.48f, 0.4f, 1.74f, 0.6f, 1.95f, 0.8f, 2.11f, 0.92f, 2.18f, 1f, 2.20f), CulmenY = new ProfileCurve(false, 0, 0.56f, 0.2f, 0.50f, 0.4f, 0.36f, 0.6f, 0.15f, 0.8f, -0.13f, 0.92f, -0.33f, 1f, -0.47f),
                TomiumZ = new ProfileCurve(0, 1.20f, 0.35f, 1.58f, 0.65f, 1.88f, 0.85f, 2.08f, 1f, 2.19f), TomiumY = new ProfileCurve(0, -0.24f, 0.35f, -0.20f, 0.65f, -0.23f, 0.85f, -0.33f, 1f, -0.48f),
                BillWidth = new ProfileCurve(0, 0.53f, 0.25f, 0.50f, 0.5f, 0.41f, 0.75f, 0.26f, 0.92f, 0.11f, 1f, 0.01f), BillSquare = 2.05f,
                LowerTopZ = new ProfileCurve(0, 1.16f, 1f, 2.09f), LowerTopY = new ProfileCurve(0, -0.24f, 0.5f, -0.18f, 1f, -0.34f),
                LowerBottomY = new ProfileCurve(0, -0.80f, 0.3f, -0.80f, 0.6f, -0.69f, 0.85f, -0.52f, 1f, -0.38f), LowerWidth = new ProfileCurve(0, 0.52f, 0.3f, 0.47f, 0.6f, 0.34f, 0.85f, 0.17f, 1f, 0.02f),
                NostrilLen = 0f,
            };
            RoundEye(h, 0.268f, 0.52f, 0x1C1C1F, 0x060607, 0x0A0A0C);
            HeadFeathers(h, 0.31f, 0.24f, 0.44f, 0.94f, 0.57f, 0.66f, 0.33f, 0.08f, 0.30f);
            HeadMap(s, h, (pl, q) =>
            {
                float black = F.Smooth(-0.05f, 0.05f, q.Y - cap.At(q.Z)), grey = F.Smooth(-1.9f, -2.4f, q.Z + 0.35f * q.Y);
                return F.Mix(F.Mix(pl["face"], pl["nape"], grey), pl["cap"], black);
            });
            s.Head = h; DeriveFar(s);
            FrontBib(s);
            s.Finish = (m, pal, q) => { BreastCap(m, s, pal, q, 0.01f, 0.34f); NeckSkirt(m, s, pal, q, 0.8f, 0.2f); Silky(m, 0.40f, "head", "neck", "body"); EyeFeathers(m, s, pal, q, default); BillFringe(m, s, pal, q, 60, 4f, 178f, a => a < 80 ? 0.30f : a < 120 ? 0.16f : 0.22f, 0.24f); };
            return s;
        }
    }
}
