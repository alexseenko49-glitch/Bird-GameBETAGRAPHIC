using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Emperor penguin (Aptenodytes forsteri), adult: a smooth spindle standing almost upright, no visible neck, small head with a long, slim,
        /// down-curved bill and a pink-lilac plate on the lower mandible. Satin plumage of tiny dense feathers; stiff flippers; black scaly feet.
        /// Head units: 100 px of a side portrait, eye at the origin.
        /// </summary>
        public static BirdSpec EmperorPenguin()
        {
            var s = new BirdSpec { Id = "penguin", Name = "Penguin", Playable = true, CanFly = false, Swims = true, FlapHz = 3f, GlideTendency = 0f, Gait = GaitStyle.Waddle, StrideLength = 0.09f };
            s.BodyLen = 0.80f; s.BodyW = 0.172f; s.BodyTop = 0.18f; s.BodyBot = 0.195f; s.BodySuper = 2.05f; s.Posture = 80f * F.Deg; s.BodyEnds = 0.5f; s.Breast = 0.3f;
            NeckPath(s, new Vector2(0.045f, 0.215f), new Vector2(0.075f, 0.30f), new Vector2(0.085f, 0.37f), new Vector2(0.110f, 0.415f));
            s.Iris = C(0x24160E);
            s.HalfSpan = 0.46f; s.ArmFrac = 0.6f; s.Chord = 0.13f; s.PrimaryLen = 0.10f; s.Primaries = 5; s.Secondaries = 6; s.TipRound = 0.9f; s.WingDroop = 0.6f;
            s.ShoulderX = 0.74f; s.ShoulderY = 0.30f; s.ShoulderZ = 0.385f;
            s.TailCount = 12; s.TailLen = 0.17f; s.TailW = 0.045f; s.TailSpread = 40f * F.Deg; s.TailShape = 0.35f; s.TailDroop = -52f * F.Deg;
            s.HipHeight = 0.085f; s.HipX = 0.46f; s.HipY = -0.10f; s.HipZ = -0.41f; s.Tibia = 0.055f; s.Tarsus = 0.045f; s.LegR = 0.017f; s.ThighR = 0.062f; s.ToeLen = 0.095f; s.ClawLen = 0.022f; s.TalonThick = 1.0f; s.FeatheredTarsus = 0.8f; s.Toes = ToeLayout.Webbed;
            s.TuckY = 0.1f; s.TuckZ = 1.2f; s.TuckToes = 2.2f;

            var p = s.Palette;
            p.Set("back", 0x383D44).Set("edge", 0x0E1014).Set("head", 0x0D0E11).Set("belly", 0xF1EDE2).Set("breast", 0xF7E39A).Set("ear", 0xF39A12).Set("covert", 0x2B2F35).Set("secondary", 0x2B2F35).Set("primary", 0x1B1E23)
             .Set("tail", 0x17191D).Set("rump", 0x383D44).Set("undertail", 0xE9E5DA).Set("beak", 0x17171B).Set("beak_tip", 0x2A2A30).Set("beak_lower", 0x17171B).Set("beak_stripe", 0xE4689A).Set("cere", 0x16161A)
             .Set("legs", 0x1D1D20).Set("claw", 0x121214).Set("thigh", 0xE6E1D4).Set("underwing", 0xE9E6DE);
            s.PrimarySlots = new[] { "back", "head", "covert", "secondary", "primary", "tail", "edge", "rump" };
            s.SecondarySlots = new[] { "ear", "breast" };
            // the dark back ends on the flank; the border climbs towards the tail and is drawn with a nearly black line
            var border = new ProfileCurve(0, 0.55f, 0.12f, 0.72f, 0.3f, 0.70f, 0.55f, 0.58f, 0.78f, 0.47f, 0.9f, 0.34f, 1f, 0.12f);
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                float d = up - border.At(t), yellow = F.Smooth(0.72f, 1.0f, t) * F.Smooth(0.9f, -0.4f, up);
                Vector4 white = F.Mix(pl["belly"], pl["breast"], yellow * 0.42f), back = F.Mix(pl["edge"], pl["back"], F.Smooth(0.10f, 0.32f, d));
                return F.Mix(white, back, F.Smooth(-0.02f, 0.02f, d));
            };
            s.NeckColor = (pl, t, up, side, pos) =>
            {
                float d = up - F.Lerp(0.30f, 0.72f, F.Smooth(0.1f, 0.9f, t)), low = F.Smooth(0.25f, -0.45f, up);
                Vector4 c = F.Mix(F.Mix(pl["belly"], pl["breast"], F.Lerp(0.36f * F.Smooth(0.9f, -0.4f, up), 0.85f, F.Smooth(0.25f, 0.95f, t))), pl["ear"], F.Smooth(0.40f, 0.9f, t) * (1 - low));
                return F.Mix(c, F.Mix(pl["edge"], pl["back"], F.Smooth(0.35f, 0.0f, t)), F.Smooth(-0.03f, 0.03f, d));
            };
            s.HeadColor = (pl, n, up) => F.Mix(pl["head"], pl["ear"], F.Smooth(0.45f, 0.75f, F.Abs(n.X)) * F.Smooth(-0.2f, -0.6f, n.Z) * F.Smooth(0.35f, 0.05f, n.Y));
            s.FeatherColor = (pl, f, u, sv) => f.Group == FeatherGroup.Tail ? pl["tail"] : sv < 0 && f.Group != FeatherGroup.MedianCovert ? pl["underwing"] : pl["covert"];
            s.BeakGape = 16f * F.Deg; s.Beak = BeakStyle.Pointed; s.BeakHook = 0.25f;
            s.Head = PenguinHead(); s.Body = PenguinBody();
            s.Finish = (m, pl, q) =>
            {
                SleekPlumage(m, pl, q, 0.014f, 0.03f);
                Flippers(m, pl, q, 0.43f, 0.115f, 0.022f);
                // the coloured plate of the lower mandible runs back along the cheek to the gape
                if (q != null) SidePlate(m, q, 1.32f, 2.56f, new ProfileCurve(1.3f, -0.20f, 1.8f, -0.14f, 2.6f, -0.10f), new ProfileCurve(1.3f, -0.21f, 1.7f, -0.29f, 2.2f, -0.38f, 2.6f, -0.37f), 0.05f * Math.Max(1f, q.FaceCards), z => F.Mix(C(0xDE7FA8), C(0xE070A0), F.Smooth(1.4f, 2.4f, z)));
            };
            DeriveFar(s);
            return s;
        }

        static BirdBodyProfile PenguinBody()
        {
            return new BirdBodyProfile
            {
                HalfWidth = new ProfileCurve(0, 0.055f, 0.05f, 0.118f, 0.14f, 0.146f, 0.28f, 0.160f, 0.45f, 0.168f, 0.62f, 0.164f, 0.78f, 0.143f, 0.90f, 0.108f, 0.97f, 0.072f, 1f, 0.004f),
                Top = new ProfileCurve(0, 0.035f, 0.05f, 0.105f, 0.14f, 0.146f, 0.28f, 0.166f, 0.45f, 0.182f, 0.62f, 0.176f, 0.78f, 0.148f, 0.90f, 0.106f, 0.97f, 0.066f, 1f, 0.004f),
                Bottom = new ProfileCurve(0, 0.055f, 0.05f, 0.125f, 0.14f, 0.157f, 0.28f, 0.180f, 0.45f, 0.192f, 0.62f, 0.182f, 0.78f, 0.158f, 0.90f, 0.120f, 0.97f, 0.078f, 1f, 0.004f),
                Axis = new ProfileCurve(0, 0.0f, 0.5f, 0.0f, 1f, 0.010f),
                NeckRadius = new ProfileCurve(0, 0.118f, 0.3f, 0.096f, 0.6f, 0.074f, 0.85f, 0.058f, 1f, 0.044f), NeckOval = 1.12f,
                BreastFeather = 0.044f, BellyFeather = 0.050f, BackFeather = 0.046f, TailCovert = 0.05f, FeatherAspect = 0.62f, Lift = 0.018f,
                HackleHead = 0.030f, HackleBase = 0.044f, HackleAspect = 0.55f, HackleLift = 0.03f, HackleEnd = 0.05f,
                EdgeLight = 0.10f, ThighFeather = 0.035f, ClawCurve = 40f,
            };
        }

        static BirdHeadProfile PenguinHead()
        {
            var h = new BirdHeadProfile
            {
                Scale = 0.0385f, NeckJoint = new Vector2(-1.15f, -0.75f), ZBack = -2.5f, ZBill = 2.5f,
                Crown = new ProfileCurve(-2.5f, -0.15f, -2.3f, 0.40f, -1.8f, 0.95f, -1.1f, 1.32f, -0.4f, 1.50f, 0.3f, 1.54f, 0.9f, 1.40f, 1.5f, 1.12f, 2.1f, 0.70f, 2.5f, 0.42f),
                Throat = new ProfileCurve(-2.5f, -0.5f, -2.3f, -1.10f, -1.6f, -1.62f, -0.6f, -1.75f, 0.4f, -1.62f, 1.2f, -1.28f, 1.9f, -0.86f, 2.5f, -0.48f),
                HalfWidth = new ProfileCurve(-2.5f, 0.05f, -2.3f, 0.62f, -1.7f, 1.05f, -0.9f, 1.24f, 0f, 1.17f, 0.7f, 0.98f, 1.4f, 0.70f, 2.0f, 0.44f, 2.5f, 0.28f),
                WidestY = new ProfileCurve(-2.5f, -0.3f, -1.5f, -0.35f, 0f, -0.42f, 1.4f, -0.30f, 2.5f, -0.08f),
                BrowY = new ProfileCurve(-2.5f, 0.35f, -0.5f, 0.32f, 0f, 0.26f, 0.6f, 0.16f, 1.4f, 0.10f, 2.5f, 0.08f), BrowOut = new ProfileCurve(-1.2f, 0f, -0.3f, 0.05f, 0.4f, 0.05f, 1.2f, 0f),
                MouthY = new ProfileCurve(-2.5f, -0.6f, 0.8f, -0.36f, 1.45f, -0.20f, 2.5f, -0.10f),
                GapeZ = 1.35f, LipBack = 0f, LipFront = 0f, OrbitDepth = 0.16f, LoreDepth = 0.06f, CheekOut = 0.05f,
                IrisR = 0.19f, EyeballR = 0.34f, EyeForward = 20f, EyeDown = 2f, LidOpen = 1.02f, UpperLid = 0.62f, LidSlant = 0.10f, LowerLid = 0.80f,
                LidColor = C(0x1C1D21), LidEdgeColor = C(0x08080A), LoreColor = C(0x0D0E11), LoreColorEye = C(0x0D0E11),
                // long slim bill, evenly bent down; the culmen is feathered far forward, the plate below runs back to the gape
                CulmenZ = new ProfileCurve(0, 2.42f, 0.2f, 2.78f, 0.4f, 3.12f, 0.6f, 3.46f, 0.8f, 3.80f, 1f, 4.12f),
                CulmenY = new ProfileCurve(0, 0.42f, 0.2f, 0.32f, 0.4f, 0.22f, 0.6f, 0.08f, 0.8f, -0.13f, 1f, -0.42f),
                TomiumZ = new ProfileCurve(0, 2.40f, 0.2f, 2.74f, 0.4f, 3.08f, 0.6f, 3.42f, 0.8f, 3.76f, 1f, 4.11f),
                TomiumY = new ProfileCurve(0, -0.09f, 0.2f, -0.08f, 0.4f, -0.09f, 0.6f, -0.15f, 0.8f, -0.27f, 1f, -0.43f),
                BillWidth = new ProfileCurve(0, 0.285f, 0.2f, 0.225f, 0.4f, 0.175f, 0.6f, 0.135f, 0.8f, 0.095f, 0.94f, 0.055f, 1f, 0.012f), BillSquare = 2.0f,
                LowerTopZ = new ProfileCurve(0, 2.35f, 1f, 3.96f), LowerTopY = new ProfileCurve(0, -0.10f, 0.4f, -0.09f, 0.7f, -0.17f, 1f, -0.34f),
                LowerBottomY = new ProfileCurve(0, -0.48f, 0.25f, -0.36f, 0.5f, -0.29f, 0.8f, -0.31f, 1f, -0.38f),
                LowerWidth = new ProfileCurve(0, 0.295f, 0.25f, 0.215f, 0.5f, 0.155f, 0.8f, 0.09f, 1f, 0.02f),
                NostrilLen = 0f, LowerHingeZ = 1.2f,
                Bristles = 0,
                FeatherLen = p => F.Lerp(0.40f, 0.74f, F.Smooth(1.2f, -1.8f, p.Z)) * (1f - 0.35f * F.Exp(-(p.Y * p.Y + p.Z * p.Z) / 0.3f)),
                FeatherAspect = p => 0.50f, FeatherLift = p => 0.035f,
                Flow = p => new Vector3(0, -0.15f - 0.5f * F.Smooth(0.6f, -0.8f, p.Y), -1f),
                Plumage = (pl, p) =>
                {
                    // the ear patch starts with a crisp vertical edge behind the cheek and fades into the neck
                    float edge = F.Smooth(-1.62f, -1.72f, p.Z + 0.18f * p.Y * p.Y) * F.Smooth(0.62f, 0.45f, p.Y) * F.Smooth(0.35f, 0.55f, F.Abs(p.X));
                    return F.Mix(pl["head"], F.Mix(pl["ear"], pl["breast"], F.Smooth(-0.5f, -1.3f, p.Y)), edge);
                },
                LowerColor = (u, d) => F.Mix(F.Mix(C(0xE070A0), C(0x9A62B4), F.Smooth(0.25f, 0.48f, u)), C(0x17171B), Math.Max(F.Smooth(0.46f, 0.56f, u), F.Smooth(0.75f, 0.92f, d))),
            };
            SeatEye(h, 0.10f);
            return h;
        }
    }
}
