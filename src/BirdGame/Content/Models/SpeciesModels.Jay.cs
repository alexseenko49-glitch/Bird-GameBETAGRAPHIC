using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Eurasian jay (Garrulus glandarius): 34 cm, 55 cm span. Loose vinaceous plumage, whitish forehead streaked black whose feathers can be
        /// raised, broad black moustache, pale eye, stout dark bill; barred blue wing patch, white wing flash and rump, black tail.
        /// Head units: 46 px of a portrait.
        /// </summary>
        public static BirdSpec EurasianJay()
        {
            var s = new BirdSpec { Id = "jay", Name = "Jay", FlapHz = 6f, GlideTendency = 0.2f, Gait = GaitStyle.Hop, StrideLength = 0.045f };
            SmallFrame(s, 0.158f, 0.0410f, 0.0345f, 0.0440f, 33f, 0.0460f, 0.0670f);
            s.Iris = C(0x7C8490);
            s.HalfSpan = 0.272f; s.ArmFrac = 0.43f; s.Chord = 0.128f; s.PrimaryLen = 0.148f; s.Fingers = 0.45f; s.TipRound = 0.95f; s.Primaries = 10; s.Secondaries = 10;
            s.TailCount = 12; s.TailLen = 0.148f; s.TailW = 0.027f; s.TailSpread = 14f * F.Deg; s.TailShape = 0.06f; s.TailDroop = 0f;
            s.HipHeight = 0.0760f; s.Tibia = 0.0480f; s.Tarsus = 0.0420f; s.LegR = 0.0026f; s.ThighR = 0.0130f; s.ToeLen = 0.0265f; s.ClawLen = 0.0085f;
            var p = s.Palette;
            p.Set("back", 0x4A3A34).Set("rump", 0xD2CEC8).Set("head", 0x563F37).Set("crown", 0xB0A498).Set("streak", 0x100E10).Set("throat", 0xC4BAB0).Set("breast", 0x563E36).Set("belly", 0x5C463C).Set("undertail", 0xCFCAC2)
             .Set("covert", 0x4C3A32).Set("blue", 0x2C6C9A).Set("bar", 0x0D1016).Set("white", 0xD2CFCA).Set("secondary", 0x101013).Set("tertial", 0x141214).Set("primary", 0x26262A).Set("primary_covert", 0x2C6C9A).Set("tail", 0x0E0E11)
             .Set("beak", 0x17171A).Set("beak_lower", 0x161619).Set("beak_tip", 0x222226).Set("cere", 0x17171A).Set("legs", 0x5E4236).Set("claw", 0x241A18).Set("underwing", 0x5E5852).Set("thigh", 0x584238);
            s.PrimarySlots = new[] { "back", "head", "breast", "belly", "covert", "thigh" };
            s.SecondarySlots = new[] { "blue", "primary_covert" };
            s.BodyColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["undertail"], F.Mix(pl["belly"], pl["breast"], t), F.Smooth(0.20f, 0.34f, t)), F.Mix(pl["rump"], pl["back"], F.Smooth(0.30f, 0.38f, t)), F.Smooth(0.1f, 0.35f, up));
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["breast"], pl["throat"], F.Smooth(0.45f, 0.75f, t) * F.Smooth(-0.6f, -0.85f, up)), pl["head"], F.Smooth(-0.2f, 0.4f, up));
            s.FeatherBands = g => g == FeatherGroup.PrimaryCovert || g == FeatherGroup.GreaterCovert ? new[] { 0.22f, 0.28f, 0.38f, 0.44f, 0.54f, 0.60f, 0.70f, 0.76f, 0.86f, 0.92f } : g == FeatherGroup.Secondary ? new[] { 0.55f, 0.60f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                Func<Vector4> barred = () => F.Mix(pl["blue"], pl["bar"], F.Smooth(0.2f, 0.7f, F.Sin(u * 39f)) * 0.9f);
                switch (f.Group)
                {
                    case FeatherGroup.PrimaryCovert: return barred();
                    case FeatherGroup.GreaterCovert: return f.Frac > 0.20f ? barred() : pl["bar"];
                    case FeatherGroup.MedianCovert: return f.Index >= 0 && f.Frac > 0.72f ? barred() : pl["covert"];
                    case FeatherGroup.Secondary: return f.Frac > 0.35f ? F.Mix(pl["white"], pl["secondary"], F.Smooth(0.55f, 0.60f, u)) : pl["secondary"];
                    case FeatherGroup.Primary: return F.Mix(pl["primary"], pl["white"], sv > 0.5f ? 0.35f : 0f);
                    case FeatherGroup.Plume: return pl["rump"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.Beak = BeakStyle.Pointed; s.BeakHook = 0.1f; s.BeakTipFrom = 0.85f; s.BeakGape = 24f * F.Deg;

            var b = s.Body = new BirdBodyProfile
            {
                NeckOval = 1.06f, BreastFeather = 0.0185f, BellyFeather = 0.0245f, BackFeather = 0.0195f, TailCovert = 0.036f, FeatherAspect = 0.32f, Lift = 0.11f,
                HackleHead = 0.0125f, HackleBase = 0.0200f, HackleAspect = 0.30f, HackleLift = 0.11f, HackleEnd = 0.10f,
                EdgeLight = 0.08f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.020f, FoldedSecondary = 81f, ClawCurve = 80f,
            };
            BodyLoft(b, 0.0410f, 0.0345f, 0.0440f, 0.62f, 0.52f, 0.007f); NeckLoft(b, 0.0375f, 0.0224f, 0.0120f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0138f, NeckJoint = new Vector2(-1.1f, -0.90f), ZBack = -2.8f, ZBill = 1.38f,
                Crown = new ProfileCurve(-2.8f, -0.5f, -2.6f, 0.15f, -2.1f, 0.78f, -1.4f, 1.17f, -0.7f, 1.32f, 0f, 1.24f, 0.5f, 1.02f, 0.9f, 0.76f, 1.38f, 0.38f),
                Throat = new ProfileCurve(-2.8f, -0.9f, -2.6f, -1.46f, -1.9f, -1.80f, -1.0f, -1.84f, -0.2f, -1.68f, 0.4f, -1.38f, 0.9f, -1.02f, 1.38f, -0.64f),
                HalfWidth = new ProfileCurve(-2.8f, 0.05f, -2.6f, 0.64f, -2.0f, 1.04f, -1.2f, 1.18f, -0.5f, 1.14f, 0.1f, 1.00f, 0.6f, 0.78f, 1.0f, 0.58f, 1.38f, 0.40f),
                WidestY = new ProfileCurve(-2.8f, -0.65f, -1.4f, -0.35f, 0f, -0.28f, 1.38f, -0.18f),
                BrowY = new ProfileCurve(-2.8f, 0.45f, -1.2f, 0.75f, 0.6f, 0.75f, 1.38f, 0.3f), MouthY = new ProfileCurve(-2.8f, -0.75f, 0f, -0.50f, 0.8f, -0.38f, 1.38f, -0.25f),
                GapeZ = 0.8f, LipBack = 0f, OrbitDepth = 0f, LoreDepth = 0.05f, CheekOut = 0.05f,
                CulmenZ = new ProfileCurve(false, 0, 1.30f, 0.25f, 1.74f, 0.5f, 2.20f, 0.75f, 2.66f, 0.9f, 2.93f, 1f, 3.08f), CulmenY = new ProfileCurve(false, 0, 0.37f, 0.25f, 0.27f, 0.5f, 0.13f, 0.75f, -0.06f, 0.9f, -0.23f, 1f, -0.40f),
                TomiumZ = new ProfileCurve(0, 1.30f, 0.5f, 2.12f, 0.85f, 2.78f, 1f, 3.07f), TomiumY = new ProfileCurve(0, -0.25f, 0.5f, -0.20f, 0.85f, -0.28f, 1f, -0.41f),
                BillWidth = new ProfileCurve(0, 0.39f, 0.25f, 0.33f, 0.5f, 0.26f, 0.75f, 0.17f, 0.92f, 0.08f, 1f, 0.01f), BillSquare = 1.9f,
                LowerTopZ = new ProfileCurve(0, 1.25f, 1f, 2.94f), LowerTopY = new ProfileCurve(0, -0.25f, 0.5f, -0.18f, 1f, -0.32f),
                LowerBottomY = new ProfileCurve(0, -0.64f, 0.3f, -0.60f, 0.65f, -0.52f, 1f, -0.36f), LowerWidth = new ProfileCurve(0, 0.37f, 0.3f, 0.30f, 0.65f, 0.18f, 1f, 0.02f),
                NostrilLen = 0f,
                Tufts = new[] { new BirdTuft { From = new Vector2(0.9f, 8f), To = new Vector2(-0.8f, 12f), Mirror = true, Count = 9, LenFrom = 0.45f, LenTo = 0.75f, Aspect = 0.22f, Taper = 0.35f, Dir = new Vector3(0, 0.45f, -1f), Bend = new Vector3(0, -0.15f, 0), Spread = 0.10f } },
            };
            RoundEye(h, 0.27f, 0.52f, 0x6A5C58, 0x0C0A0A, 0x7A6050);
            HeadFeathers(h, 0.27f, 0.26f, 0.56f, 1.05f, 0.56f, 0.72f, 0.31f, 0.11f, 0.6f);
            HeadMap(s, h, (pl, q) =>
            {
                float crown = F.Smooth(0.62f, 0.85f, q.Y + 0.25f * F.Smooth(0.2f, 1.0f, q.Z)) * F.Smooth(-1.5f, -0.6f, q.Z), st = F.Smooth(0.35f, 0.75f, F.Sin(q.X * 17f + 0.8f * F.Sin(q.Z * 5f))) * crown;
                float mous = F.Smooth(-0.40f, -0.52f, q.Y) * F.Smooth(-1.40f, -1.25f, q.Y) * F.Smooth(0.30f, 0.20f, F.Abs(q.Z - 0.62f - 0.35f * (q.Y + 0.8f)));
                float thr = F.Smooth(-1.05f, -1.35f, q.Y) * F.Smooth(-0.7f, -0.2f, q.Z), lore = F.Smooth(0.3f, 0.8f, q.Z) * F.Smooth(-0.35f, 0f, q.Y) * 0.6f;
                var c = F.Mix(F.Mix(pl["head"], pl["throat"], thr), pl["crown"], Math.Max(crown, lore));
                return F.Mix(c, pl["streak"], F.Clamp01(st + mous));
            });
            s.Head = h; DeriveFar(s);
            FrontBib(s);
            s.Finish = (m, pal, q) => { BreastCap(m, s, pal, q, 0.0185f, 0.32f); NeckSkirt(m, s, pal, q, 0.95f, 0.22f); Silky(m, 0.40f, "head", "neck", "body"); EyeFeathers(m, s, pal, q, default(Vector4)); NasalBristles(m, s, pal, q, 0.22f, 0.45f, 22, 0.08f); BillFringe(m, s, pal, q, 46, 4f, 178f, a => a < 80 ? 0.32f : a < 120 ? 0.18f : 0.32f, 0.24f); Pupil(m, 0.55f); };
            return s;
        }
    }
}
