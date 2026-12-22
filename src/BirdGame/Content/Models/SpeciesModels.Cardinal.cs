using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Northern cardinal (Cardinalis cardinalis), male: 22 cm, 28 cm span. Tall pointed crest, enormous coral-red cone bill with an angled mouth
        /// line, black mask round the bill and on the chin; red all over, greyer on the back; long rounded tail. Head units: 47 px of a portrait.
        /// </summary>
        public static BirdSpec NorthernCardinal()
        {
            var s = new BirdSpec { Id = "cardinal", Name = "Cardinal", FlapHz = 10f, Undulating = 0.3f, GlideTendency = 0.1f, Gait = GaitStyle.Hop, DisplayScale = 1.4f, StrideLength = 0.025f };
            SmallFrame(s, 0.104f, 0.0290f, 0.0245f, 0.0320f, 35f, 0.0275f, 0.0425f);
            s.Iris = C(0x0C0605);
            s.HalfSpan = 0.142f; s.ArmFrac = 0.43f; s.Chord = 0.072f; s.PrimaryLen = 0.078f; s.Fingers = 0.2f; s.TipRound = 0.95f; s.Primaries = 9; s.Secondaries = 9;
            s.TailCount = 12; s.TailLen = 0.104f; s.TailW = 0.017f; s.TailSpread = 12f * F.Deg; s.TailShape = 0.16f; s.TailDroop = 0f;
            s.HipHeight = 0.0425f; s.Tibia = 0.0270f; s.Tarsus = 0.0250f; s.LegR = 0.00145f; s.ThighR = 0.0080f; s.ToeLen = 0.0170f; s.ClawLen = 0.0055f;
            var p = s.Palette;
            p.Set("back", 0x551515).Set("mantle", 0x4B1F1D).Set("rump", 0x621211).Set("head", 0x7E0E0C).Set("crest", 0x86100D).Set("mask", 0x0E0C0E).Set("breast", 0x820E0C).Set("belly", 0x800F0D).Set("undertail", 0x7A1410)
             .Set("covert", 0x531512).Set("secondary", 0x4E1111).Set("tertial", 0x441715).Set("primary", 0x411212).Set("primary_covert", 0x4B1212).Set("tail", 0x570F0F).Set("beak", 0x9A3414).Set("beak_lower", 0x943012).Set("beak_tip", 0x8A2E16).Set("cere", 0x772715)
             .Set("legs", 0x38211D).Set("claw", 0x2C1C1A).Set("underwing", 0x6D2E2A).Set("thigh", 0x661212);
            s.PrimarySlots = new[] { "breast", "belly", "head", "crest", "undertail", "rump", "back", "mantle", "covert", "secondary", "tertial", "primary", "primary_covert", "tail", "thigh" };
            s.SecondarySlots = new[] { "mask" };
            s.BodyColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["undertail"], F.Mix(pl["belly"], pl["breast"], t), F.Smooth(0.1f, 0.35f, t)), F.Mix(pl["rump"], pl["mantle"], F.Smooth(0.3f, 0.55f, t)), F.Smooth(0.15f, 0.40f, up));
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["breast"], pl["mask"], F.Smooth(0.72f, 0.85f, t) * F.Smooth(-0.80f, -0.92f, up)), F.Mix(pl["mantle"], pl["head"], F.Smooth(0.3f, 0.8f, t)), F.Smooth(0.2f, 0.5f, up));
            s.FeatherColor = (pl, f, u, sv) => f.Group == FeatherGroup.Plume ? pl["rump"] : f.Group == FeatherGroup.Secondary || f.Group == FeatherGroup.Tertial || f.Group == FeatherGroup.Primary
                ? F.Mix(BirdSpec.DefaultFeather(pl, f, u, sv), F.Mul(pl["mantle"], 0.55f), sv < 0 ? 0.55f : 0f) : BirdSpec.DefaultFeather(pl, f, u, sv);
            s.Beak = BeakStyle.Conical; s.BeakHook = 0.1f; s.BeakTipFrom = 0.9f; s.BeakGape = 22f * F.Deg; s.CrestCount = 6; s.CrestLen = 0.024f; s.CrestAngle = 40f * F.Deg;

            var b = s.Body = new BirdBodyProfile
            {
                NeckOval = 1.05f, BreastFeather = 0.0115f, BellyFeather = 0.0150f, BackFeather = 0.0130f, TailCovert = 0.024f, FeatherAspect = 0.34f, Lift = 0.10f,
                HackleHead = 0.0095f, HackleBase = 0.0125f, HackleAspect = 0.26f, HackleLift = 0.09f, HackleEnd = 0.08f,
                EdgeLight = 0.08f, UpperTailCovert = "rump", UnderTailCovert = "undertail", ThighFeather = 0.012f, FoldedSecondary = 81f, ClawCurve = 80f,
            };
            BodyLoft(b, 0.0290f, 0.0245f, 0.0320f, 0.62f, 0.66f, 0.004f); NeckLoft(b, 0.0265f, 0.0176f, 0.0092f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0102f, NeckJoint = new Vector2(-1.0f, -0.80f), ZBack = -2.75f, ZBill = 1.45f,
                Crown = new ProfileCurve(-2.75f, -0.45f, -2.55f, 0.20f, -2.1f, 0.80f, -1.5f, 1.22f, -0.8f, 1.45f, -0.1f, 1.46f, 0.5f, 1.28f, 0.9f, 1.05f, 1.2f, 0.82f, 1.45f, 0.60f),
                Throat = new ProfileCurve(-2.75f, -0.8f, -2.55f, -1.42f, -1.8f, -1.80f, -0.9f, -1.84f, -0.1f, -1.68f, 0.5f, -1.44f, 1.0f, -1.20f, 1.45f, -1.02f),
                HalfWidth = new ProfileCurve(-2.75f, 0.05f, -2.55f, 0.68f, -2.0f, 1.10f, -1.2f, 1.28f, -0.5f, 1.25f, 0.1f, 1.10f, 0.6f, 0.92f, 1.0f, 0.76f, 1.45f, 0.62f),
                WidestY = new ProfileCurve(-2.75f, -0.6f, -1.5f, -0.35f, -0.3f, -0.3f, 0.6f, -0.3f, 1.45f, -0.25f),
                BrowY = new ProfileCurve(-2.75f, 0.45f, -1.2f, 0.75f, 0.6f, 0.75f, 1.45f, 0.45f),
                MouthY = new ProfileCurve(-2.75f, -0.9f, 0f, -0.80f, 0.70f, -0.70f, 1.0f, -0.52f, 1.45f, -0.22f),
                GapeZ = 0.78f, LipBack = 0f, OrbitDepth = 0f, LoreDepth = 0.04f, CheekOut = 0.05f, Bristles = 5, BristleLen = 0.4f,
                CulmenZ = new ProfileCurve(false, 0, 1.37f, 0.2f, 1.72f, 0.45f, 2.18f, 0.7f, 2.55f, 0.88f, 2.76f, 1f, 2.85f), CulmenY = new ProfileCurve(false, 0, 0.60f, 0.2f, 0.52f, 0.45f, 0.31f, 0.7f, 0.02f, 0.88f, -0.24f, 1f, -0.42f),
                TomiumZ = new ProfileCurve(0, 1.37f, 0.35f, 1.86f, 0.7f, 2.42f, 1f, 2.84f), TomiumY = new ProfileCurve(0, -0.24f, 0.35f, -0.10f, 0.7f, -0.23f, 1f, -0.43f),
                BillWidth = new ProfileCurve(0, 0.61f, 0.2f, 0.56f, 0.45f, 0.43f, 0.7f, 0.27f, 0.9f, 0.12f, 1f, 0.015f), BillSquare = 1.95f,
                LowerTopZ = new ProfileCurve(0, 1.32f, 1f, 2.68f), LowerTopY = new ProfileCurve(0, -0.23f, 0.4f, -0.08f, 0.7f, -0.17f, 1f, -0.36f),
                LowerBottomY = new ProfileCurve(0, -1.03f, 0.3f, -0.97f, 0.65f, -0.76f, 0.9f, -0.52f, 1f, -0.41f), LowerWidth = new ProfileCurve(0, 0.60f, 0.3f, 0.52f, 0.65f, 0.32f, 0.9f, 0.12f, 1f, 0.02f),
                NostrilLen = 0f,
                Tufts = new[]
                {
                    new BirdTuft { From = new Vector2(0.35f, 5f), To = new Vector2(-1.7f, 4f), Mirror = true, Count = 18, LenFrom = 0.85f, LenTo = 1.75f, Aspect = 0.27f, Taper = 0.25f, Dir = new Vector3(0, 0.72f, -1f), Bend = new Vector3(0, -0.12f, 0), Spread = 0.02f },
                    new BirdTuft { From = new Vector2(0.0f, 22f), To = new Vector2(-1.8f, 24f), Mirror = true, Count = 16, LenFrom = 0.75f, LenTo = 1.45f, Aspect = 0.30f, Taper = 0.25f, Dir = new Vector3(-0.24f, 0.60f, -1f), Bend = new Vector3(0, -0.12f, 0), Spread = 0.03f },
                },
            };
            RoundEye(h, 0.268f, 0.52f, 0x2A1412, 0x0A0606, 0x4A1210);
            HeadFeathers(h, 0.26f, 0.26f, 0.57f, 1.04f, 0.48f, 0.64f, 0.27f, 0.09f, 0.40f);
            HeadMap(s, h, (pl, q) =>
            {
                // mask: over the bill base, through the lores to the eye, down over chin and throat
                float edge = q.Y > -0.2f ? F.Lerp(0.20f, 1.05f, F.Smooth(0.1f, 0.95f, q.Y)) : F.Lerp(0.20f, 0.42f, F.Smooth(-0.2f, -0.9f, q.Y));
                float mask = F.Smooth(-0.06f, 0.06f, q.Z - edge) * F.Smooth(-1.75f, -1.55f, q.Y);
                return F.Mix(F.Mix(pl["head"], pl["crest"], F.Smooth(0.6f, 1.1f, q.Y)), pl["mask"], mask);
            });
            s.Head = h; DeriveFar(s);
            FrontBib(s);
            s.Finish = (m, pal, q) => { BreastCap(m, s, pal, q, 0.0115f, 0.34f); NeckSkirt(m, s, pal, q, 0.9f, 0.2f); Silky(m, 0.40f, "head", "neck", "body"); EyeFeathers(m, s, pal, q, default(Vector4)); BillFringe(m, s, pal, q, 60, 4f, 178f, a => a < 80 ? 0.26f : a < 120 ? 0.14f : 0.24f, 0.26f); };
            return s;
        }
    }
}
