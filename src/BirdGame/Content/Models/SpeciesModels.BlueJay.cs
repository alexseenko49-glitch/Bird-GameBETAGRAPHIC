using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Blue jay (Cyanocitta cristata): 28 cm, 41 cm span. Backswept pointed crest, strong straight bill with bristles, pale grey face in a black
        /// frame that runs from behind the crest round the throat; wings and long tail sky blue, barred black and tipped white.
        /// Head units: 45 px of a side-view photograph.
        /// </summary>
        public static BirdSpec AmericanBlueJay()
        {
            var s = new BirdSpec { Id = "blue_jay", Name = "Blue Jay", FlapHz = 7.5f, GlideTendency = 0.2f, Gait = GaitStyle.Hop, StrideLength = 0.035f };
            SmallFrame(s, 0.128f, 0.0330f, 0.0280f, 0.0360f, 27f, 0.0390f, 0.0560f);
            s.Iris = C(0x1E120C);
            s.HalfSpan = 0.205f; s.ArmFrac = 0.43f; s.Chord = 0.100f; s.PrimaryLen = 0.112f; s.Fingers = 0.3f; s.TipRound = 0.9f; s.Primaries = 10; s.Secondaries = 10;
            s.TailCount = 12; s.TailLen = 0.128f; s.TailW = 0.021f; s.TailSpread = 15f * F.Deg; s.TailShape = 0.20f; s.TailDroop = -2f * F.Deg;
            s.HipHeight = 0.060f; s.Tibia = 0.039f; s.Tarsus = 0.033f; s.LegR = 0.0019f; s.ThighR = 0.0100f; s.ToeLen = 0.021f; s.ClawLen = 0.0070f;
            var p = s.Palette;
            p.Set("back", 0x3A4A68).Set("head", 0x2E4672).Set("crown", 0x2E4672).Set("nape", 0x3A4D70).Set("face", 0x8E92A0).Set("throat", 0x8A8E9A).Set("belly", 0xA8A6A2).Set("breast", 0x6E6A6A).Set("undertail", 0xCBCBC9).Set("necklace", 0x0C0D10).Set("rump", 0x2E4A77)
             .Set("covert", 0x264779).Set("secondary", 0x1B4379).Set("tertial", 0x1E4578).Set("primary", 0x1C3E6D).Set("primary_covert", 0x1F4070).Set("bar", 0x0C0F16).Set("white", 0xD7D8D8).Set("tail", 0x1C4478).Set("beak", 0x16171A).Set("beak_lower", 0x141518).Set("beak_tip", 0x202125).Set("cere", 0x1A1A1C)
             .Set("legs", 0x26262A).Set("claw", 0x1A1A1C).Set("underwing", 0x696D72).Set("thigh", 0x72706E);
            s.PrimarySlots = new[] { "back", "head", "crown", "nape", "covert", "secondary", "tertial", "primary", "primary_covert", "tail", "rump" };
            s.SecondarySlots = new[] { "face", "throat", "belly", "breast", "undertail" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var bot = F.Mix(F.Mix(pl["undertail"], pl["belly"], F.Smooth(0.15f, 0.35f, t)), pl["breast"], F.Smooth(0.45f, 0.75f, t));
                return F.Mix(bot, F.Mix(pl["rump"], pl["back"], F.Smooth(0.25f, 0.5f, t)), F.Smooth(0.20f, 0.42f, up));
            };
            s.NeckColor = (pl, t, up, side, pos) =>
            {
                // the black necklace: high behind the cheek, low across the upper breast
                float at = F.Lerp(0.16f, 0.84f, F.Smooth(-0.9f, 0.45f, up)), band = F.Smooth(0.18f, 0.10f, F.Abs(t - at)) * F.Smooth(0.72f, 0.5f, up);
                var c = F.Mix(F.Mix(pl["breast"], pl["nape"], F.Smooth(0.05f, 0.3f, up)), F.Mix(pl["throat"], pl["nape"], F.Smooth(0.45f, 0.7f, up)), F.Smooth(-0.04f, 0.04f, t - at));
                return F.Mix(c, pl["necklace"], band);
            };
            s.FeatherBands = g => g == FeatherGroup.Secondary || g == FeatherGroup.Tertial || g == FeatherGroup.Tail ? new[] { 0.36f, 0.40f, 0.50f, 0.54f, 0.64f, 0.68f, 0.78f, 0.82f, 0.90f, 0.93f } : g == FeatherGroup.GreaterCovert ? new[] { 0.40f, 0.46f, 0.62f, 0.68f, 0.84f, 0.88f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                Func<float, float, float> bar = (a, w) => F.Smooth(a - 0.02f, a, u) * F.Smooth(a + w + 0.02f, a + w, u);
                switch (f.Group)
                {
                    case FeatherGroup.Secondary: case FeatherGroup.Tertial: case FeatherGroup.Tail:
                        {
                            float k = F.Clamp01(bar(0.38f, 0.02f) + bar(0.52f, 0.02f) + bar(0.66f, 0.02f) + bar(0.80f, 0.02f));
                            bool tail = f.Group == FeatherGroup.Tail;
                            return F.Mix(F.Mix(pl[tail ? "tail" : "secondary"], pl["bar"], k), pl["white"], F.Smooth(0.90f, 0.93f, u) * (tail ? F.Smooth(0.15f, 0.4f, f.Frac) : 1f));
                        }
                    case FeatherGroup.GreaterCovert: return F.Mix(F.Mix(pl["covert"], pl["bar"], F.Clamp01(bar(0.44f, 0.03f) + bar(0.66f, 0.03f))), pl["white"], F.Smooth(0.84f, 0.88f, u));
                    case FeatherGroup.Plume: return pl["rump"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.Beak = BeakStyle.Conical; s.BeakHook = 0.08f; s.BeakTipFrom = 0.85f; s.BeakGape = 24f * F.Deg; s.CrestCount = 6; s.CrestLen = 0.022f; s.CrestAngle = 28f * F.Deg;

            var b = s.Body = new BirdBodyProfile
            {
                NeckOval = 1.06f, BreastFeather = 0.0140f, BellyFeather = 0.0185f, BackFeather = 0.0155f, TailCovert = 0.028f, FeatherAspect = 0.42f, Lift = 0.10f,
                HackleHead = 0.0095f, HackleBase = 0.0155f, HackleAspect = 0.28f, HackleLift = 0.10f, HackleEnd = 0.12f,
                EdgeLight = 0.12f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.015f, FoldedSecondary = 81f, ClawCurve = 80f,
            };
            BodyLoft(b, 0.0330f, 0.0280f, 0.0360f, 0.62f, 0.50f, 0.006f); NeckLoft(b, 0.0295f, 0.0183f, 0.0100f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0118f, NeckJoint = new Vector2(-1.0f, -0.85f), ZBack = -2.6f, ZBill = 1.42f,
                Crown = new ProfileCurve(-2.6f, -0.4f, -2.4f, 0.28f, -2.0f, 0.88f, -1.4f, 1.30f, -0.8f, 1.48f, -0.2f, 1.45f, 0.3f, 1.27f, 0.7f, 1.00f, 1.05f, 0.68f, 1.42f, 0.40f),
                Throat = new ProfileCurve(-2.6f, -0.8f, -2.4f, -1.40f, -1.8f, -1.76f, -1.0f, -1.82f, -0.2f, -1.66f, 0.4f, -1.38f, 0.9f, -1.00f, 1.42f, -0.66f),
                HalfWidth = new ProfileCurve(-2.6f, 0.05f, -2.4f, 0.62f, -1.9f, 1.02f, -1.2f, 1.18f, -0.5f, 1.14f, 0f, 1.02f, 0.5f, 0.80f, 0.9f, 0.60f, 1.42f, 0.38f),
                WidestY = new ProfileCurve(-2.6f, -0.6f, -1.4f, -0.3f, -0.3f, -0.25f, 0.6f, -0.25f, 1.42f, -0.25f),
                BrowY = new ProfileCurve(-2.6f, 0.45f, -1.2f, 0.75f, 0.6f, 0.72f, 1.42f, 0.3f),
                MouthY = new ProfileCurve(-2.6f, -0.7f, 0f, -0.45f, 0.62f, -0.36f, 1.42f, -0.24f),
                GapeZ = 0.62f, LipBack = 0f, OrbitDepth = 0f, LoreDepth = 0.06f, CheekOut = 0.04f, Bristles = 6, BristleLen = 0.45f,
                CulmenZ = new ProfileCurve(false, 0, 1.34f, 0.25f, 1.72f, 0.5f, 2.12f, 0.75f, 2.50f, 0.9f, 2.70f, 1f, 2.82f), CulmenY = new ProfileCurve(false, 0, 0.40f, 0.25f, 0.29f, 0.5f, 0.15f, 0.75f, -0.03f, 0.9f, -0.17f, 1f, -0.29f),
                TomiumZ = new ProfileCurve(0, 1.34f, 0.4f, 1.92f, 0.75f, 2.45f, 1f, 2.81f), TomiumY = new ProfileCurve(0, -0.24f, 0.4f, -0.19f, 0.75f, -0.20f, 1f, -0.30f),
                BillWidth = new ProfileCurve(0, 0.37f, 0.25f, 0.30f, 0.5f, 0.22f, 0.75f, 0.14f, 0.92f, 0.07f, 1f, 0.01f), BillSquare = 1.9f,
                LowerTopZ = new ProfileCurve(0, 1.28f, 1f, 2.72f), LowerTopY = new ProfileCurve(0, -0.24f, 0.5f, -0.17f, 1f, -0.25f),
                LowerBottomY = new ProfileCurve(0, -0.66f, 0.35f, -0.60f, 0.7f, -0.47f, 1f, -0.30f), LowerWidth = new ProfileCurve(0, 0.35f, 0.35f, 0.26f, 0.7f, 0.14f, 1f, 0.02f),
                NostrilLen = 0f,
                Tufts = new[]
                {
                    new BirdTuft { From = new Vector2(0.1f, 6f), To = new Vector2(-1.9f, 4f), Mirror = true, Count = 16, LenFrom = 1.0f, LenTo = 1.45f, Aspect = 0.30f, Taper = 0.35f, Dir = new Vector3(0, 0.46f, -1f), Bend = new Vector3(0, -0.10f, 0), Spread = 0.02f },
                    new BirdTuft { From = new Vector2(-0.3f, 24f), To = new Vector2(-2.0f, 26f), Mirror = true, Count = 14, LenFrom = 0.9f, LenTo = 1.25f, Aspect = 0.32f, Taper = 0.35f, Dir = new Vector3(-0.16f, 0.36f, -1f), Bend = new Vector3(0, -0.10f, 0), Spread = 0.03f },
                },
            };
            RoundEye(h, 0.27f, 0.52f, 0x26221F, 0x070607, 0x6C6E74);
            HeadFeathers(h, 0.29f, 0.26f, 0.61f, 1.16f, 0.51f, 0.73f, 0.29f, 0.10f, 0.60f);
            HeadMap(s, h, (pl, q) =>
            {
                float blue = F.Smooth(0.50f, 0.66f, q.Y + 0.30f * F.Smooth(-0.6f, -1.8f, q.Z) + 0.20f * F.Smooth(0.7f, 1.3f, q.Z));
                float frame = F.Smooth(-1.62f, -1.76f, q.Z - 0.30f * q.Y) * F.Smooth(0.75f, 0.55f, q.Y);                     // black behind the cheek
                float eye = F.Smooth(0.10f, 0.03f, F.Abs(q.Y - 0.02f + 0.08f * q.Z)) * F.Smooth(-0.95f, -0.6f, q.Z) * F.Smooth(0.2f, 0f, q.Z); // thin line behind the eye
                float lore = F.Smooth(0.30f, 0.15f, F.Abs(q.Z - 0.62f - 0.55f * q.Y)) * F.Smooth(-0.30f, -0.12f, q.Y) * F.Smooth(0.85f, 0.60f, q.Y);
                float bris = F.Smooth(1.0f, 1.2f, q.Z) * F.Smooth(-0.2f, 0f, q.Y);
                var c = F.Mix(F.Mix(pl["face"], pl["crown"], blue), F.Mix(pl["face"], pl["crown"], 0.45f), bris);
                return F.Mix(c, pl["necklace"], F.Clamp01(frame + eye + lore));
            });
            s.Head = h; DeriveFar(s);
            FrontBib(s);
            s.Finish = (m, pal, q) => { BreastCap(m, s, pal, q, 0.014f, 0.42f); NeckSkirt(m, s, pal, q, 0.9f, 0.22f); Silky(m, 0.40f, "head", "neck", "body"); NasalBristles(m, s, pal, q, 0.34f, 0.45f, 34, 0.08f); EyeFeathers(m, s, pal, q, default); BillFringe(m, s, pal, q, 46, 4f, 178f, a => a < 80 ? 0.34f : a < 120 ? 0.2f : 0.32f, 0.24f); };
            return s;
        }
    }
}
