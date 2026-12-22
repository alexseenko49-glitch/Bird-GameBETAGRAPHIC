using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Great spotted woodpecker (Dendrocopos major), male: 23 cm, 36 cm span. Straight chisel bill nearly as long as the head, flat forehead,
        /// thin neck. Black crown and moustache, white cheek, crimson nape patch and vent, big white shoulder oval, wedge of stiff tail spines,
        /// two toes forward and two back. Head units: 30 px of a side-view photograph.
        /// </summary>
        public static BirdSpec GreatSpottedWoodpecker()
        {
            var s = new BirdSpec { Id = "woodpecker", Name = "Woodpecker", Playable = true, FlapHz = 9f, Gait = GaitStyle.Hop, Undulating = 0.6f, GlideTendency = 0.25f, StrideLength = 0.03f };
            SmallFrame(s, 0.118f, 0.0300f, 0.0250f, 0.0320f, 40f, 0.0360f, 0.0520f);
            s.Iris = C(0x2A0F0A);
            s.HalfSpan = 0.182f; s.ArmFrac = 0.42f; s.Chord = 0.088f; s.PrimaryLen = 0.104f; s.Fingers = 0.35f; s.TipRound = 0.7f; s.Primaries = 10; s.Secondaries = 10;
            s.TailCount = 10; s.TailLen = 0.088f; s.TailW = 0.017f; s.TailSpread = 16f * F.Deg; s.TailShape = 0.48f; s.TailDroop = 10f * F.Deg;
            s.HipHeight = 0.0385f; s.Tibia = 0.026f; s.Tarsus = 0.022f; s.LegR = 0.0019f; s.ThighR = 0.0085f; s.ToeLen = 0.021f; s.ClawLen = 0.0090f; s.Toes = ToeLayout.Zygodactyl;
            var p = s.Palette;
            p.Set("back", 0x0C0E13).Set("white", 0xD4D3CF).Set("belly", 0x7F7668).Set("breast", 0x796D5D).Set("head", 0x0C0E13).Set("face", 0xD5D3CD).Set("buff", 0x7C6C52).Set("throat", 0x7F7564).Set("crown", 0x720D11)
             .Set("covert", 0x0D0F14).Set("secondary", 0x0F1115).Set("tertial", 0x0E1014).Set("primary", 0x101215).Set("tail", 0x0C0D11).Set("rump", 0x0C0E13).Set("beak", 0x1B1D20).Set("beak_lower", 0x191A1D).Set("beak_tip", 0x141518).Set("cere", 0x3A3C40)
             .Set("legs", 0x3E403E).Set("claw", 0x2A2A2C).Set("undertail", 0x761317).Set("underwing", 0x585857).Set("thigh", 0x776E5F);
            s.PrimarySlots = new[] { "back", "head", "covert", "secondary", "tertial", "primary", "tail", "rump" };
            s.SecondarySlots = new[] { "crown", "undertail" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var bot = F.Mix(pl["undertail"], F.Mix(pl["belly"], pl["breast"], F.Smooth(0.5f, 0.9f, t)), F.Smooth(0.34f, 0.42f, t));
                return F.Mix(bot, pl["back"], F.Smooth(0.10f, 0.26f, up));
            };
            s.NeckColor = (pl, t, up, side, pos) =>
            {
                float black = F.Smooth(-0.22f, -0.06f, up) * F.Smooth(0.50f, 0.40f, up * F.Smooth(0.35f, 0.65f, t)); // black bar down the side of the neck, white patch behind it
                float back = F.Smooth(0.78f, 0.90f, up), low = F.Smooth(0.45f, 0.30f, t) * F.Smooth(-0.1f, 0.1f, up);
                return F.Mix(F.Mix(F.Mix(pl["breast"], pl["throat"], t), pl["white"], F.Smooth(0.3f, 0.5f, up)), pl["back"], F.Clamp01(black + back + low));
            };
            s.FeatherBands = g => g == FeatherGroup.Primary || g == FeatherGroup.Secondary || g == FeatherGroup.Tertial ? new[] { 0.28f, 0.32f, 0.40f, 0.44f, 0.54f, 0.58f, 0.66f, 0.70f, 0.80f, 0.84f, 0.90f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                float spot = F.Clamp01(F.Smooth(0.28f, 0.32f, u) * F.Smooth(0.44f, 0.40f, u) + F.Smooth(0.54f, 0.58f, u) * F.Smooth(0.70f, 0.66f, u) + F.Smooth(0.80f, 0.84f, u) * F.Smooth(0.93f, 0.90f, u));
                switch (f.Group)
                {
                    case FeatherGroup.Primary: case FeatherGroup.Secondary: return F.Mix(pl["primary"], pl["white"], spot * F.Smooth(0.25f, 0.6f, F.Abs(sv)));
                    case FeatherGroup.Tail: return f.Frac > 0.72f ? F.Mix(pl["tail"], pl["white"], F.Smooth(0.35f, 0.5f, u) * (1 - 0.8f * F.Smooth(0.66f, 0.70f, u) * F.Smooth(0.80f, 0.76f, u))) : pl["tail"];
                    // the big white oval on the shoulder: inner coverts next to the back
                    case FeatherGroup.MedianCovert: return f.Index >= 0 && f.Frac < 0.46f ? pl["white"] : pl["covert"];
                    case FeatherGroup.Plume: return pl["back"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.Beak = BeakStyle.Chisel; s.BeakHook = 0f; s.BeakTipFrom = 0.8f; s.BeakGape = 14f * F.Deg; s.Fluff = 0.8f;

            var b = s.Body = new BirdBodyProfile
            {
                NeckOval = 1.05f, BreastFeather = 0.0120f, BellyFeather = 0.0155f, BackFeather = 0.0130f, TailCovert = 0.024f, FeatherAspect = 0.40f, Lift = 0.08f,
                HackleHead = 0.0085f, HackleBase = 0.0120f, HackleAspect = 0.28f, HackleLift = 0.08f, HackleEnd = 0.12f,
                EdgeLight = 0.08f, UpperTailCovert = "back", UnderTailCovert = "undertail", ThighFeather = 0.012f, FoldedSecondary = 81f, ClawCurve = 105f,
            };
            BodyLoft(b, 0.0300f, 0.0250f, 0.0320f, 0.60f, 0.50f, 0.004f); NeckLoft(b, 0.0245f, 0.0125f, 0.0083f);
            var crown = new ProfileCurve(-2.5f, 0.62f, -1.6f, 0.60f, -0.8f, 0.48f, -0.2f, 0.34f, 0.35f, 0.34f, 0.7f, 0.50f, 1.05f, 0.80f, 1.3f, 1.0f); // lower edge of the black cap
            var h = new BirdHeadProfile
            {
                Scale = 0.0104f, NeckJoint = new Vector2(-1.15f, -0.95f), ZBack = -2.6f, ZBill = 1.75f,
                Crown = new ProfileCurve(-2.6f, -0.6f, -2.45f, -0.05f, -2.1f, 0.42f, -1.6f, 0.86f, -1.0f, 1.17f, -0.4f, 1.30f, 0.2f, 1.28f, 0.7f, 1.12f, 1.1f, 0.88f, 1.45f, 0.56f, 1.75f, 0.30f),
                Throat = new ProfileCurve(-2.6f, -1.0f, -2.4f, -1.50f, -1.8f, -1.80f, -1.0f, -1.84f, -0.2f, -1.70f, 0.5f, -1.42f, 1.1f, -1.05f, 1.75f, -0.72f),
                HalfWidth = new ProfileCurve(-2.6f, 0.05f, -2.4f, 0.60f, -1.9f, 0.96f, -1.2f, 1.12f, -0.5f, 1.10f, 0.1f, 1.00f, 0.6f, 0.84f, 1.1f, 0.65f, 1.75f, 0.42f),
                WidestY = new ProfileCurve(-2.6f, -0.7f, -1.4f, -0.4f, -0.3f, -0.35f, 0.8f, -0.3f, 1.75f, -0.3f),
                BrowY = new ProfileCurve(-2.6f, 0.45f, -1.2f, 0.75f, 0.6f, 0.72f, 1.75f, 0.25f),
                MouthY = new ProfileCurve(-2.6f, -0.8f, 0f, -0.62f, 1.1f, -0.48f, 1.75f, -0.35f),
                GapeZ = 1.15f, LipBack = 0f, OrbitDepth = 0f, LoreDepth = 0.05f, CheekOut = 0.03f,
                CulmenZ = new ProfileCurve(false, 0, 1.68f, 0.25f, 2.25f, 0.5f, 2.90f, 0.75f, 3.55f, 0.92f, 4.00f, 1f, 4.18f), CulmenY = new ProfileCurve(false, 0, 0.29f, 0.25f, 0.19f, 0.5f, 0.06f, 0.75f, -0.08f, 0.92f, -0.19f, 1f, -0.27f),
                TomiumZ = new ProfileCurve(0, 1.68f, 0.5f, 2.90f, 1f, 4.17f), TomiumY = new ProfileCurve(0, -0.35f, 0.5f, -0.32f, 1f, -0.32f),
                BillWidth = new ProfileCurve(0, 0.41f, 0.25f, 0.35f, 0.5f, 0.28f, 0.75f, 0.20f, 0.95f, 0.13f, 0.99f, 0.09f, 1f, 0.02f), BillSquare = 1.7f,
                LowerTopZ = new ProfileCurve(0, 1.62f, 1f, 4.10f), LowerTopY = new ProfileCurve(0, -0.35f, 0.5f, -0.31f, 1f, -0.32f),
                LowerBottomY = new ProfileCurve(0, -0.73f, 0.35f, -0.65f, 0.7f, -0.50f, 1f, -0.36f), LowerWidth = new ProfileCurve(0, 0.39f, 0.35f, 0.30f, 0.7f, 0.20f, 0.95f, 0.11f, 1f, 0.02f),
                NostrilLen = 0f,
            };
            RoundEye(h, 0.265f, 0.52f, 0x33363C, 0x0A0A0C, 0x4A4C50);
            HeadFeathers(h, 0.31f, 0.26f, 0.44f, 0.83f, 0.53f, 0.62f, 0.37f, 0.07f, 0.40f);
            HeadMap(s, h, (pl, q) =>
            {
                float cap = F.Smooth(-0.05f, 0.05f, q.Y - crown.At(q.Z));
                // moustache: from the bill down along the cheek, meeting a bar that climbs to the nape behind the white cheek
                float mid = F.Lerp(-0.95f, -0.62f, F.Smooth(-0.9f, 1.5f, q.Z)), half = F.Lerp(0.26f, 0.15f, F.Smooth(-0.8f, 1.4f, q.Z));
                float mous = F.Smooth(half + 0.05f, half - 0.04f, F.Abs(q.Y - mid)) * F.Smooth(-2.2f, -1.9f, q.Z);
                float bar = F.Smooth(-1.42f, -1.54f, q.Z - 0.25f * q.Y) * F.Smooth(0.40f, 0.30f, q.Y);
                float nape = F.Smooth(-1.30f, -1.44f, q.Z) * F.Smooth(0.30f, 0.42f, q.Y);
                float buff = F.Smooth(0.8f, 1.2f, q.Z) * F.Smooth(-0.3f, 0f, q.Y) * 0.8f, low = F.Smooth(-0.95f, -1.15f, q.Y);
                float skin = F.Smooth(0.30f, 0.15f, F.Abs(q.Y + 0.05f)) * F.Smooth(0.30f, 0.45f, q.Z) * F.Smooth(0.75f, 0.55f, q.Z) * 0.6f;
                var c = F.Mix(F.Mix(pl["face"], pl["buff"], buff), pl["throat"], low);
                return F.Mix(F.Mix(c, pl["head"], F.Clamp01(cap + mous + bar + skin)), pl["crown"], nape);
            });
            s.Head = h; DeriveFar(s);
            FrontBib(s);
            s.Finish = (m, pal, q) => { BreastCap(m, s, pal, q, 0.012f, 0.4f); NeckSkirt(m, s, pal, q, 0.75f, 0.22f); Silky(m, 0.40f, "head", "neck", "body"); NasalBristles(m, s, pal, q, 0.24f, 0.45f, 26, 0.07f); EyeFeathers(m, s, pal, q, default); BillFringe(m, s, pal, q, 50, 4f, 178f, a => a < 80 ? 0.26f : a < 120 ? 0.18f : 0.30f, 0.24f); Pupil(m, 0.55f); };
            return s;
        }
    }
}
