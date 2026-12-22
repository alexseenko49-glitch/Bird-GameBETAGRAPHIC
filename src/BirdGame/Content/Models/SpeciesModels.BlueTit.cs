using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Eurasian blue tit (Cyanistes caeruleus): 11.5 cm, 18.5 cm span, 11 g. Big round head on a ball of a body, stubby 7 mm bill. Azure cap in
        /// a white frame, dark line through the eye joining a dark collar and bib, green back, blue wings with a white bar, yellow below.
        /// Head units: 40 px of a side-view photograph.
        /// </summary>
        public static BirdSpec EurasianBlueTit()
        {
            var s = new BirdSpec { Id = "blue_tit", Name = "Blue Tit", FlapHz = 15f, Undulating = 0.3f, GlideTendency = 0.05f, Gait = GaitStyle.Hop, DisplayScale = 1.7f, StrideLength = 0.016f };
            SmallFrame(s, 0.063f, 0.0195f, 0.0165f, 0.0210f, 24f, 0.0170f, 0.0260f);
            s.Iris = C(0x0C0705);
            s.HalfSpan = 0.094f; s.ArmFrac = 0.42f; s.Chord = 0.046f; s.PrimaryLen = 0.053f; s.Fingers = 0.15f; s.TipRound = 0.8f; s.Primaries = 10; s.Secondaries = 9;
            s.TailCount = 12; s.TailLen = 0.050f; s.TailW = 0.010f; s.TailSpread = 12f * F.Deg; s.TailShape = -0.05f; s.TailDroop = 0f;
            s.HipHeight = 0.0295f; s.Tibia = 0.0185f; s.Tarsus = 0.0165f; s.LegR = 0.00105f; s.ThighR = 0.0050f; s.ToeLen = 0.0115f; s.ClawLen = 0.0045f;
            var p = s.Palette;
            p.Set("back", 0x3E4834).Set("rump", 0x4A5C38).Set("head", 0xD0D0CE).Set("cap", 0x163862).Set("line", 0x0E1A34).Set("bib", 0x0C1020).Set("breast", 0x7C6C20).Set("belly", 0x80743A).Set("undertail", 0x9A9468).Set("covert", 0x1C3C5C).Set("bar", 0xC8CCCE)
             .Set("secondary", 0x1C3A56).Set("tertial", 0x20465E).Set("primary", 0x1E3A56).Set("primary_covert", 0x1A3C66).Set("tail", 0x1C3C5C).Set("beak", 0x1C1E24).Set("beak_lower", 0x22242A).Set("beak_tip", 0x34363C).Set("cere", 0x1C1E24)
             .Set("legs", 0x34424E).Set("claw", 0x20262C).Set("underwing", 0x9A9A8A).Set("thigh", 0x8E8450);
            s.PrimarySlots = new[] { "cap", "covert", "secondary", "tertial", "primary", "primary_covert", "tail" };
            s.SecondarySlots = new[] { "breast", "belly" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                float mid = F.Smooth(-0.93f, -0.99f, up) * F.Smooth(0.35f, 0.5f, t) * F.Smooth(0.85f, 0.75f, t) * 0.7f;
                var c = F.Mix(F.Mix(pl["undertail"], F.Mix(pl["belly"], pl["breast"], F.Smooth(0.4f, 0.8f, t)), F.Smooth(0.15f, 0.35f, t)), pl["bib"], mid);
                return F.Mix(c, F.Mix(pl["rump"], pl["back"], F.Smooth(0.3f, 0.5f, t)), F.Smooth(0.10f, 0.32f, up));
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["breast"], pl["back"], F.Smooth(0.0f, 0.3f, up)), pl["line"], F.Smooth(0.42f, 0.60f, t));
            s.FeatherBands = g => g == FeatherGroup.GreaterCovert ? new[] { 0.70f, 0.78f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                switch (f.Group)
                {
                    case FeatherGroup.GreaterCovert: return F.Mix(pl["covert"], pl["bar"], F.Smooth(0.72f, 0.80f, u));
                    case FeatherGroup.Tertial: return F.Mix(pl["tertial"], pl["bar"], F.Smooth(0.88f, 0.95f, u) * 0.8f);
                    case FeatherGroup.Plume: return pl["rump"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.Beak = BeakStyle.Conical; s.BeakHook = 0.05f; s.BeakTipFrom = 0.75f; s.BeakGape = 20f * F.Deg;

            var b = s.Body = new BirdBodyProfile
            {
                NeckOval = 1.04f, BreastFeather = 0.0085f, BellyFeather = 0.0110f, BackFeather = 0.0085f, TailCovert = 0.014f, FeatherAspect = 0.30f, Lift = 0.11f,
                HackleHead = 0.0062f, HackleBase = 0.0076f, HackleAspect = 0.26f, HackleLift = 0.09f, HackleEnd = 0.08f,
                EdgeLight = 0.08f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.008f, FoldedSecondary = 80f, ClawCurve = 95f,
            };
            BodyLoft(b, 0.0195f, 0.0165f, 0.0210f, 0.60f, 0.72f, 0.003f); NeckLoft(b, 0.0180f, 0.0129f, 0.0066f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0074f, NeckJoint = new Vector2(-0.85f, -0.75f), ZBack = -2.45f, ZBill = 1.12f,
                Crown = new ProfileCurve(-2.45f, -0.4f, -2.25f, 0.30f, -1.8f, 0.95f, -1.2f, 1.38f, -0.6f, 1.56f, 0f, 1.50f, 0.45f, 1.26f, 0.8f, 0.90f, 1.0f, 0.58f, 1.12f, 0.24f),
                Throat = new ProfileCurve(-2.45f, -0.8f, -2.25f, -1.38f, -1.6f, -1.72f, -0.8f, -1.76f, 0f, -1.58f, 0.5f, -1.26f, 0.85f, -0.90f, 1.12f, -0.47f),
                HalfWidth = new ProfileCurve(-2.45f, 0.05f, -2.25f, 0.70f, -1.7f, 1.16f, -1.0f, 1.32f, -0.4f, 1.26f, 0.1f, 1.08f, 0.5f, 0.84f, 0.85f, 0.56f, 1.12f, 0.27f),
                WidestY = new ProfileCurve(-2.45f, -0.5f, -1.2f, -0.25f, 0f, -0.2f, 1.12f, -0.12f),
                BrowY = new ProfileCurve(-2.45f, 0.45f, -1.2f, 0.75f, 0.6f, 0.75f, 1.12f, 0.2f), MouthY = new ProfileCurve(-2.45f, -0.6f, 0f, -0.35f, 0.85f, -0.22f, 1.12f, -0.13f),
                GapeZ = 0.85f, LipBack = 0f, OrbitDepth = 0f, LoreDepth = 0.04f, CheekOut = 0.06f,
                CulmenZ = new ProfileCurve(false, 0, 1.05f, 0.3f, 1.30f, 0.6f, 1.56f, 0.85f, 1.77f, 1f, 1.86f), CulmenY = new ProfileCurve(false, 0, 0.23f, 0.3f, 0.17f, 0.6f, 0.05f, 0.85f, -0.09f, 1f, -0.18f),
                TomiumZ = new ProfileCurve(0, 1.05f, 1f, 1.85f), TomiumY = new ProfileCurve(0, -0.13f, 0.5f, -0.11f, 1f, -0.19f),
                BillWidth = new ProfileCurve(0, 0.26f, 0.3f, 0.21f, 0.6f, 0.145f, 0.85f, 0.08f, 1f, 0.01f), BillSquare = 1.95f,
                LowerTopZ = new ProfileCurve(0, 1.00f, 1f, 1.80f), LowerTopY = new ProfileCurve(0, -0.13f, 0.5f, -0.09f, 1f, -0.17f),
                LowerBottomY = new ProfileCurve(0, -0.47f, 0.35f, -0.42f, 0.7f, -0.30f, 1f, -0.20f), LowerWidth = new ProfileCurve(0, 0.25f, 0.35f, 0.19f, 0.7f, 0.11f, 1f, 0.02f),
                NostrilLen = 0f,
            };
            RoundEye(h, 0.268f, 0.52f, 0x14161C, 0x060608, 0x101A30);
            HeadFeathers(h, 0.27f, 0.24f, 0.42f, 0.85f, 0.46f, 0.56f, 0.27f, 0.10f, 0.4f);
            HeadMap(s, h, (pl, q) =>
            {
                float line = F.Smooth(0.19f, 0.09f, F.Abs(q.Y - 0.02f - 0.10f * Math.Max(0f, -q.Z)));
                float cap = F.Smooth(0.86f, 1.00f, q.Y + 0.28f * F.Smooth(-0.2f, -1.4f, q.Z) - 0.30f * F.Smooth(0.2f, 0.9f, q.Z));
                float frame = F.Smooth(-1.42f, -1.56f, q.Z - 0.20f * q.Y), bib = F.Smooth(-0.62f, -0.78f, q.Y + 0.55f * F.Smooth(1.0f, 0.2f, q.Z)) * F.Smooth(0.15f, 0.40f, q.Z), chin = F.Smooth(-1.32f, -1.45f, q.Y);
                var c = F.Mix(pl["head"], pl["cap"], cap);
                return F.Mix(c, F.Mix(pl["line"], pl["cap"], F.Smooth(0.2f, 0.9f, q.Y) * 0.6f), F.Clamp01(Math.Max(Math.Max(line, frame), Math.Max(bib, chin))));
            });
            s.Head = h; DeriveFar(s);
            FrontBib(s);
            s.Finish = (m, pal, q) => { BreastCap(m, s, pal, q, 0.0085f, 0.3f); NeckSkirt(m, s, pal, q, 0.78f, 0.24f); Silky(m, 0.40f, "head", "neck", "body"); EyeFeathers(m, s, pal, q, default(Vector4)); BillFringe(m, s, pal, q, 46, 4f, 178f, a => a < 60 ? 0.28f : a < 120 ? 0.18f : 0.24f, 0.26f); };
            return s;
        }
    }
}
