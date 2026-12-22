using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Snow bunting (Plectrophenax nivalis), winter: 16.5 cm, 35 cm span. Low rounded head, small pointed yellow bill, rusty crown, ear patch and
        /// breast side on white; back of black feathers with broad buff edges; long wings white inside, black tips; short black legs with a long
        /// hind claw. Head units: 47 px of a side-view photograph.
        /// </summary>
        public static BirdSpec SnowBunting()
        {
            var s = new BirdSpec { Id = "snow_bunting", Name = "Snow Bunting", FlapHz = 12f, Undulating = 0.4f, GlideTendency = 0.1f, Gait = GaitStyle.Run, DisplayScale = 1.6f, StrideLength = 0.022f };
            SmallFrame(s, 0.098f, 0.0265f, 0.0220f, 0.0290f, 20f, 0.0250f, 0.0415f);
            s.Iris = C(0x0B0705);
            s.HalfSpan = 0.166f; s.ArmFrac = 0.40f; s.Chord = 0.064f; s.PrimaryLen = 0.098f; s.Fingers = 0.05f; s.TipRound = 0.15f; s.Primaries = 9; s.Secondaries = 9;
            s.TailCount = 12; s.TailLen = 0.062f; s.TailW = 0.013f; s.TailSpread = 14f * F.Deg; s.TailShape = -0.14f; s.TailDroop = 1f * F.Deg;
            s.HipHeight = 0.0375f; s.Tibia = 0.0230f; s.Tarsus = 0.0215f; s.LegR = 0.00115f; s.ThighR = 0.0068f; s.ToeLen = 0.0140f; s.ClawLen = 0.0058f;
            var p = s.Palette;
            p.Set("back", 0x684E31).Set("streak", 0x1E1916).Set("rump", 0x7C684F).Set("head", 0xD5CFC6).Set("cap", 0x6A4220).Set("cap_dark", 0x3E291C).Set("face", 0xD7D2C9).Set("ear", 0x7A5028).Set("breast", 0xD8D4CC).Set("belly", 0xDBD9D4).Set("border", 0x704926).Set("undertail", 0xD9D8D2)
             .Set("covert", 0xD8D6D0).Set("secondary", 0xD7D5CF).Set("tertial", 0x231D1A).Set("primary", 0x17161A).Set("primary_covert", 0x26242A).Set("tail", 0x1A191D).Set("beak", 0xA8660C).Set("beak_lower", 0xAA6C12).Set("beak_tip", 0x382818).Set("cere", 0x7C5718).Set("legs", 0x1E1C1D).Set("claw", 0x171516)
             .Set("underwing", 0xD9D8D4).Set("thigh", 0xD8D4CD);
            s.PrimarySlots = new[] { "back", "cap", "border", "ear", "rump" };
            s.SecondarySlots = new[] { "primary", "tail", "tertial" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var bot = F.Mix(pl["belly"], pl["border"], 0.85f * F.Smooth(0.10f, 0.05f, F.Abs(t - 0.84f + 0.10f * F.Smooth(-0.3f, -1f, up))) * F.Smooth(-0.95f, -0.45f, up));
                bot = F.Mix(bot, F.Mix(pl["belly"], pl["border"], 0.45f), F.Smooth(-0.5f, 0f, up) * F.Smooth(0.35f, 0.55f, t) * F.Smooth(0.75f, 0.6f, t) * 0.7f);
                return F.Mix(bot, F.Mix(pl["rump"], pl["back"], F.Smooth(0.25f, 0.45f, t)), F.Smooth(0.12f, 0.32f, up));
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["breast"], F.Mix(pl["back"], pl["head"], F.Smooth(0.3f, 0.8f, t)), F.Smooth(0.25f, 0.55f, up));
            s.FeatherColor = (pl, f, u, sv) =>
            {
                switch (f.Group)
                {
                    case FeatherGroup.Primary: return F.Mix(pl["secondary"], pl["primary"], F.Smooth(0.10f, 0.30f, u));
                    case FeatherGroup.Tertial: return F.Mix(pl["tertial"], pl["back"], F.Smooth(0.45f, 0.95f, F.Abs(sv)) * 0.9f);
                    case FeatherGroup.Tail: return f.Frac > 0.55f ? F.Mix(pl["covert"], pl["tail"], F.Smooth(0.80f, 0.92f, u) * 0.8f) : pl["tail"];
                    case FeatherGroup.Plume: return pl["rump"];
                    case FeatherGroup.MedianCovert: return f.Index >= 0 && f.Frac < 0.30f ? F.Mix(pl["streak"], pl["back"], F.Smooth(0.35f, 0.75f, u)) : pl["covert"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.Beak = BeakStyle.Conical; s.BeakHook = 0.05f; s.BeakTipFrom = 0.78f; s.BeakGape = 20f * F.Deg;

            var b = s.Body = new BirdBodyProfile
            {
                NeckOval = 1.05f, BreastFeather = 0.0100f, BellyFeather = 0.0135f, BackFeather = 0.0125f, TailCovert = 0.021f, FeatherAspect = 0.42f, Lift = 0.09f,
                HackleHead = 0.0080f, HackleBase = 0.0105f, HackleAspect = 0.28f, HackleLift = 0.08f, HackleEnd = 0.10f,
                EdgeLight = 0.10f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.010f, FoldedSecondary = 82f, ClawCurve = 50f,
            };
            // back: black centres, broad buff margins
            b.Mark = (ref CardStyle st, float t, float up, float rnd) =>
            {
                if (up < 0.30f || t > 0.88f) return;
                float k = F.Smooth(0.30f, 0.50f, up); Vector4 dark = s.Palette["streak"];
                st.Edge = st.Tip; st.Edge.W = 1; st.Base = F.Mix(st.Base, dark, k); st.Tip = F.Mix(st.Tip, dark, k * (rnd < 0.75f ? 0.92f : 0.3f)); st.Band = false;
            };
            BodyLoft(b, 0.0265f, 0.0220f, 0.0290f, 0.62f, 0.60f, 0.004f); NeckLoft(b, 0.0235f, 0.0144f, 0.0076f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0086f, NeckJoint = new Vector2(-1.0f, -0.80f), ZBack = -2.75f, ZBill = 1.55f,
                Crown = new ProfileCurve(-2.75f, -0.5f, -2.55f, 0.08f, -2.1f, 0.60f, -1.4f, 1.03f, -0.6f, 1.25f, 0.1f, 1.26f, 0.7f, 1.10f, 1.1f, 0.86f, 1.55f, 0.46f),
                Throat = new ProfileCurve(-2.75f, -0.8f, -2.55f, -1.34f, -1.8f, -1.68f, -0.9f, -1.68f, 0f, -1.46f, 0.6f, -1.16f, 1.1f, -0.85f, 1.55f, -0.56f),
                HalfWidth = new ProfileCurve(-2.75f, 0.05f, -2.55f, 0.64f, -2.0f, 1.05f, -1.2f, 1.22f, -0.5f, 1.18f, 0.1f, 1.03f, 0.6f, 0.82f, 1.1f, 0.58f, 1.55f, 0.36f),
                WidestY = new ProfileCurve(-2.75f, -0.6f, -1.5f, -0.35f, -0.3f, -0.28f, 0.6f, -0.2f, 1.55f, -0.08f),
                BrowY = new ProfileCurve(-2.75f, 0.45f, -1.2f, 0.75f, 0.6f, 0.75f, 1.55f, 0.35f),
                MouthY = new ProfileCurve(-2.75f, -0.7f, 0f, -0.48f, 1.05f, -0.34f, 1.55f, -0.12f),
                GapeZ = 1.1f, LipBack = 0f, OrbitDepth = 0f, LoreDepth = 0.05f, CheekOut = 0.05f,
                CulmenZ = new ProfileCurve(false, 0, 1.48f, 0.3f, 1.84f, 0.6f, 2.22f, 0.85f, 2.52f, 1f, 2.68f), CulmenY = new ProfileCurve(false, 0, 0.45f, 0.3f, 0.31f, 0.6f, 0.13f, 0.85f, -0.05f, 1f, -0.17f),
                TomiumZ = new ProfileCurve(0, 1.48f, 0.4f, 1.92f, 0.8f, 2.44f, 1f, 2.67f), TomiumY = new ProfileCurve(0, -0.13f, 0.4f, -0.05f, 0.8f, -0.11f, 1f, -0.18f),
                BillWidth = new ProfileCurve(0, 0.35f, 0.3f, 0.29f, 0.6f, 0.19f, 0.85f, 0.09f, 1f, 0.01f), BillSquare = 1.9f,
                LowerTopZ = new ProfileCurve(0, 1.42f, 1f, 2.58f), LowerTopY = new ProfileCurve(0, -0.13f, 0.5f, -0.03f, 1f, -0.14f),
                LowerBottomY = new ProfileCurve(0, -0.57f, 0.3f, -0.53f, 0.7f, -0.35f, 1f, -0.18f), LowerWidth = new ProfileCurve(0, 0.34f, 0.35f, 0.27f, 0.7f, 0.15f, 1f, 0.02f),
                NostrilLen = 0f,
            };
            RoundEye(h, 0.268f, 0.52f, 0x4A3A2C, 0x100A08, 0xA08A70);
            HeadFeathers(h, 0.26f, 0.24f, 0.40f, 0.90f, 0.46f, 0.57f, 0.29f, 0.09f, 0.40f);
            HeadMap(s, h, (pl, q) =>
            {
                float cap = F.Smooth(0.72f, 0.95f, q.Y - 0.25f * F.Smooth(-0.4f, -1.4f, q.Z)), dark = cap * F.Smooth(0.95f, 1.15f, q.Y);
                float ear = F.Exp(-((q.Z + 1.1f) * (q.Z + 1.1f) / 0.34f + (q.Y + 0.35f) * (q.Y + 0.35f) / 0.24f)), lore = F.Smooth(0.45f, 1.1f, q.Z) * F.Smooth(-0.55f, -0.1f, q.Y) * 0.55f;
                float nape = F.Smooth(-1.3f, -2.2f, q.Z) * F.Smooth(-0.6f, 0.1f, q.Y) * 0.6f;
                var c = F.Mix(F.Mix(pl["face"], pl["ear"], F.Clamp01(ear * 1.1f)), pl["ear"], Math.Max(lore, nape));
                return F.Mix(F.Mix(c, pl["cap"], cap), pl["cap_dark"], dark * 0.7f);
            });
            s.Head = h; DeriveFar(s);
            FrontBib(s);
            s.Finish = (m, pal, q) => { BreastCap(m, s, pal, q, 0.01f, 0.42f); NeckSkirt(m, s, pal, q, 0.8f, 0.2f); Silky(m, 0.40f, "head", "neck", "body"); EyeFeathers(m, s, pal, q, C(0xE8DFCF)); BillFringe(m, s, pal, q, 46, 4f, 178f, a => a < 60 ? 0.24f : a < 120 ? 0.14f : 0.2f, 0.26f); };
            return s;
        }
    }
}
