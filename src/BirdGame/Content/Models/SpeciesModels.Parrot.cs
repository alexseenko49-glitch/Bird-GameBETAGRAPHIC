using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Scarlet macaw (Ara macao): 0.84 m, more than half of it tail; 1.05 m span. Massive head; ivory upper mandible that curls down from the
        /// forehead over a deep black chin-like lower one; bare pinkish-white face with fine lines of red feathers; pale yellow eye.
        /// Head units: 20 px of a portrait.
        /// </summary>
        public static BirdSpec ScarletMacaw()
        {
            var s = new BirdSpec { Id = "parrot", Name = "Parrot", Playable = true, FlapHz = 4.5f, GlideTendency = 0.15f, Gait = GaitStyle.Shuffle, StrideLength = 0.05f };
            s.BodyLen = 0.275f; s.BodyW = 0.066f; s.BodyTop = 0.056f; s.BodyBot = 0.069f; s.Posture = 44f * F.Deg;
            s.NeckBase = new Vector3(0, 0.014f, 0.085f); s.NeckEnd = new Vector3(0, 0.044f, 0.058f); s.NeckBend = new Vector3(0, 0.016f, 0.034f);
            s.Iris = C(0xD8CF8A);
            s.HalfSpan = 0.52f; s.ArmFrac = 0.42f; s.Chord = 0.220f; s.PrimaryLen = 0.300f; s.Fingers = 0.35f; s.TipRound = 0.4f; s.Primaries = 10; s.Secondaries = 12;
            s.ShoulderX = 0.70f; s.ShoulderY = 0.45f; s.ShoulderZ = 0.25f;
            s.TailCount = 12; s.TailLen = 0.47f; s.TailW = 0.040f; s.TailSpread = 9f * F.Deg; s.TailShape = 0.72f; s.TailDroop = 4f * F.Deg;
            s.HipHeight = 0.088f; s.HipX = 0.46f; s.HipY = -0.42f; s.HipZ = -0.04f; s.Tibia = 0.062f; s.Tarsus = 0.032f; s.LegR = 0.0068f; s.ThighR = 0.0220f; s.ToeLen = 0.044f; s.ClawLen = 0.018f; s.Toes = ToeLayout.Zygodactyl; s.TalonThick = 1.0f;
            s.TuckY = 0.05f; s.TuckZ = 1.1f; s.TuckToes = 1.9f;
            var p = s.Palette;
            p.Set("back", 0xB01016).Set("belly", 0xB4121A).Set("breast", 0xBA141B).Set("head", 0xBE151A).Set("face", 0xD9C4BC).Set("rump", 0x4E8FD0).Set("undertail", 0x3E78BC)
             .Set("covert", 0xE0A818).Set("covert_green", 0x3E7E38).Set("lesser", 0xB01016).Set("secondary", 0x1C469E).Set("primary", 0x183C8C).Set("primary_covert", 0x1E55AC).Set("tertial", 0x2A66AC)
             .Set("tail", 0xB01418).Set("tail_tip", 0x3E70BA).Set("beak", 0xD8CDBA).Set("beak_lower", 0x141416).Set("beak_tip", 0x1C1B1C).Set("cere", 0xD0BFB6).Set("legs", 0x4A4648).Set("claw", 0x232122)
             .Set("underwing", 0xA02A20).Set("thigh", 0xAE1218);
            s.PrimarySlots = new[] { "back", "belly", "breast", "head", "lesser", "tail", "thigh" };
            s.SecondarySlots = new[] { "secondary", "primary", "tertial", "rump", "undertail", "tail_tip", "primary_covert" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var c = F.Mix(pl["undertail"], F.Mix(pl["belly"], pl["breast"], F.Smooth(0.5f, 0.9f, t)), F.Smooth(0.16f, 0.26f, t));
                return F.Mix(c, F.Mix(pl["rump"], pl["back"], F.Smooth(0.36f, 0.50f, t)), F.Smooth(0.0f, 0.3f, up));
            };
            s.NeckColor = (pl, t, up, side, pos) => pl["head"];
            s.FeatherBands = g => g == FeatherGroup.MedianCovert || g == FeatherGroup.GreaterCovert ? new[] { 0.72f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                switch (f.Group)
                {
                    // red shoulder, then a broad yellow band whose feathers end green, then blue
                    case FeatherGroup.MedianCovert: return f.Index < 0 || f.Count > 18 ? pl["lesser"] : F.Mix(pl["covert"], pl["covert_green"], F.Smooth(0.72f, 0.95f, u) * 0.75f);
                    case FeatherGroup.GreaterCovert: return F.Mix(F.Mix(pl["covert"], pl["covert_green"], F.Smooth(0.35f, 0.75f, u)), pl["secondary"], F.Smooth(0.75f, 1f, u) * 0.7f);
                    case FeatherGroup.Tail: return F.Mix(pl["tail"], pl["tail_tip"], F.Clamp01(F.Smooth(0.80f, 0.98f, u) * (0.35f + f.Frac) + F.Smooth(0.55f, 0.85f, f.Frac)));
                    case FeatherGroup.Plume: return pl["rump"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.Beak = BeakStyle.Hooked; s.BeakHook = 1.0f; s.BeakTipFrom = 0.92f; s.BeakGape = 22f * F.Deg; s.LowerBeakLen = 0.7f;

            var b = s.Body = new BirdBodyProfile
            {
                NeckOval = 1.08f, BreastFeather = 0.022f, BellyFeather = 0.029f, BackFeather = 0.026f, TailCovert = 0.075f, FeatherAspect = 0.60f, Lift = 0.07f,
                HackleHead = 0.0140f, HackleBase = 0.0240f, HackleAspect = 0.42f, HackleLift = 0.08f, HackleEnd = 0.12f,
                EdgeLight = 0.18f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.026f, FoldedSecondary = 83f, ClawCurve = 100f,
            };
            BodyLoft(b, 0.066f, 0.056f, 0.069f, 0.62f, 0.35f, 0.012f); NeckLoft(b, 0.056f, 0.0435f, 0.0320f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0165f, NeckJoint = new Vector2(-1.35f, -1.15f), ZBack = -3.2f, ZBill = 1.75f,
                Crown = new ProfileCurve(-3.2f, -0.75f, -2.95f, -0.05f, -2.4f, 0.55f, -1.6f, 1.05f, -0.7f, 1.32f, 0.2f, 1.40f, 0.9f, 1.32f, 1.4f, 1.14f, 1.75f, 0.92f),
                Throat = new ProfileCurve(-3.2f, -1.2f, -2.95f, -1.95f, -2.2f, -2.45f, -1.2f, -2.60f, -0.2f, -2.62f, 0.7f, -2.60f, 1.3f, -2.50f, 1.75f, -2.35f),
                HalfWidth = new ProfileCurve(-3.2f, 0.05f, -2.95f, 0.75f, -2.4f, 1.22f, -1.6f, 1.50f, -0.7f, 1.56f, 0.2f, 1.44f, 0.9f, 1.26f, 1.4f, 1.10f, 1.75f, 0.98f),
                WidestY = new ProfileCurve(-3.2f, -0.95f, -1.6f, -0.65f, 0f, -0.75f, 1.75f, -0.9f),
                SquareTop = new ProfileCurve(-3f, 2f, 0f, 2.35f, 1.75f, 2.1f), SquareBottom = new ProfileCurve(-3f, 2f, 0.5f, 2.3f, 1.75f, 2.3f),
                BrowY = new ProfileCurve(-3.2f, 0.45f, -1.2f, 0.75f, 0.6f, 0.80f, 1.75f, 0.5f),
                MouthY = new ProfileCurve(-3.2f, -1.4f, 0f, -1.30f, 0.9f, -1.22f, 1.75f, -1.12f),
                GapeZ = 1.05f, LipBack = 0f, OrbitDepth = 0f, LoreDepth = 0f, CheekOut = 0.06f,
                CulmenZ = new ProfileCurve(false, 0, 1.65f, 0.12f, 2.20f, 0.25f, 2.72f, 0.40f, 3.18f, 0.55f, 3.45f, 0.70f, 3.48f, 0.83f, 3.30f, 0.93f, 3.03f, 1f, 2.80f),
                CulmenY = new ProfileCurve(false, 0, 0.90f, 0.12f, 0.82f, 0.25f, 0.55f, 0.40f, 0.02f, 0.55f, -0.70f, 0.70f, -1.52f, 0.83f, -2.24f, 0.93f, -2.80f, 1f, -3.22f),
                TomiumZ = new ProfileCurve(0, 1.65f, 0.25f, 2.05f, 0.45f, 2.40f, 0.60f, 2.56f, 0.75f, 2.63f, 0.88f, 2.69f, 1f, 2.79f),
                TomiumY = new ProfileCurve(0, -1.14f, 0.25f, -1.10f, 0.45f, -1.20f, 0.60f, -1.52f, 0.75f, -2.05f, 0.88f, -2.62f, 1f, -3.23f),
                BillWidth = new ProfileCurve(0, 0.95f, 0.15f, 0.92f, 0.35f, 0.82f, 0.55f, 0.66f, 0.72f, 0.48f, 0.86f, 0.29f, 0.95f, 0.14f, 1f, 0.02f), BillSquare = 2.05f,
                LowerTopZ = new ProfileCurve(0, 1.45f, 1f, 2.52f), LowerTopY = new ProfileCurve(0, -1.12f, 0.4f, -1.10f, 0.75f, -1.28f, 1f, -1.52f),
                LowerBottomY = new ProfileCurve(0, -2.36f, 0.35f, -2.42f, 0.65f, -2.30f, 0.88f, -1.98f, 1f, -1.62f), LowerWidth = new ProfileCurve(0, 0.94f, 0.4f, 0.82f, 0.7f, 0.62f, 0.9f, 0.40f, 1f, 0.22f),
                NostrilLen = 0f,
            };
            RoundEye(h, 0.27f, 0.50f, 0xCDB7AE, 0x6A5550, 0xD6C2BA, 20f);
            HeadFeathers(h, 0.24f, 0.26f, 0.42f, 0.85f, 0.45f, 0.62f, 0.34f, 0.07f, 0.3f);
            // the naked face: from behind the eye to the bill, down to the lower mandible
            var rear = new ProfileCurve(-2.35f, 0.55f, -2.0f, -0.10f, -1.4f, -0.62f, -0.6f, -0.88f, 0.1f, -0.78f, 0.55f, -0.20f, 0.75f, 0.55f);
            h.BareSkin = q => q.Y < 0.72f && q.Y > -2.33f && q.Z > rear.At(q.Y) && q.Z < 1.76f && F.Abs(q.X) > 0.35f;
            h.BareColor = q =>
            {
                float fold = 0.93f + 0.07f * F.Sin(q.Y * 21f + 2.5f * F.Sin(q.Z * 3f)), pink = F.Smooth(-0.6f, -1.9f, q.Y) * 0.35f;
                return F.Mul(F.Mix(s.Palette["face"], new Vector4(0.80f, 0.58f, 0.53f, 1), pink), fold);
            };
            HeadMap(s, h, (pl, q) => pl["head"]);
            h.BillColor = (u, v) => F.Mix(F.Mix(s.Palette["beak"], F.Mul(s.Palette["beak"], 1.08f), v), s.Palette["beak_tip"], F.Clamp01(F.Smooth(0.86f, 0.97f, u) + F.Smooth(0.22f, 0.05f, v) * F.Smooth(0.0f, 0.10f, u) * 0.92f));
            h.LowerColor = (u, v) => s.Palette["beak_lower"];
            s.Head = h; DeriveFar(s);
            s.HeadColor = (pl, n, up) => { var q = HeadUnits(n); return F.Mix(pl["head"], pl["face"], F.Smooth(-0.8f, -0.4f, q.Z) * F.Smooth(0.7f, 0.4f, q.Y) * F.Smooth(0.3f, 0.6f, F.Abs(q.X))); };
            s.Finish = (m, pal, q) =>
            {
                Pupil(m, 0.42f);
                BillFringe(m, s, pal, q, 40, 2f, 66f, a => 0.34f, 0.34f);
                if (q == null || !q.Cards) return;
                // the fine rows of tiny red feathers across the white skin
                var hm = m.Parts[m.IndexOf("head")].Mesh; int per = q.FaceCards > 1.5f ? 7 : 13;
                for (int side = 1; side >= -1; side -= 2)
                    for (int row = 0; row < 4; row++)
                        for (int i = 0; i < per; i++)
                        {
                            float t = (i + 0.5f) / per, y = -0.55f - 0.34f * row - 0.10f * F.Sin(t * F.Pi) + 0.03f * F.Hash(i, row, 3), z = F.Lerp(rear.At(y) + 0.12f, 0.95f, t);
                            Vector3 a = new Vector3(h.SideX(z, y), y, z), nn = Vector3.Normalize(new Vector3(1f, 0f, 0.15f));
                            HeadCard(hm, h, a, new Vector3(0, -0.12f, -1f), nn, 0.17f, 0.05f, nn * 0.02f, 0.4f, F.Mul(pal["head"], 0.7f), F.Mul(pal["head"], 0.9f), 1, i * 5 + row, side);
                        }
            };
            return s;
        }
    }
}
