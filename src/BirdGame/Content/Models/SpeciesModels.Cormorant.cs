using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public static partial class SpeciesModels
    {
        /// <summary>
        /// Great cormorant (Phalacrocorax carbo), breeding adult, 0.72 m upright: long low skull on a snaking thick neck, erect body far over the feet, stiff
        /// wedge tail as a prop; hooked horn-coloured bill, bare orange-yellow face and gular pouch bordered with white, emerald eye, spiky nape crest;
        /// bronze-brown feathers with black margins on back and wings. Head units: 100 px of a close side portrait.
        /// </summary>
        public static BirdSpec GreatCormorant()
        {
            var s = new BirdSpec { Id = "cormorant", Name = "Cormorant", Playable = false, Swims = true, FlapHz = 3.8f, GlideTendency = 0.25f, Gait = GaitStyle.Waddle, StrideLength = 0.10f };
            s.BodyLen = 0.41f; s.BodySuper = 2.05f; s.Posture = 66f * F.Deg;
            NeckPath(s, new Vector2(0.040f, 0.150f), new Vector2(0.062f, 0.275f), new Vector2(-0.030f, 0.320f), new Vector2(0.040f, 0.405f));
            s.FlyNeck = 0.75f;
            s.Iris = new Vector4(0.02f, 0.30f, 0.20f, 1);
            s.HalfSpan = 0.70f; s.ArmFrac = 0.50f; s.Chord = 0.205f; s.PrimaryLen = 0.285f; s.TipRound = 0.45f; s.Fingers = 0.35f; s.Secondaries = 16; s.Primaries = 10;
            s.ShoulderX = 0.66f; s.ShoulderY = 0.42f; s.ShoulderZ = 0.27f;
            s.TailCount = 14; s.TailLen = 0.165f; s.TailW = 0.036f; s.TailSpread = 26f * F.Deg; s.TailShape = 0.45f; s.TailDroop = -14f * F.Deg;
            s.Tibia = 0.074f; s.Tarsus = 0.058f; s.LegR = 0.0085f; s.ThighR = 0.034f; s.ToeLen = 0.095f; s.ClawLen = 0.012f; s.TalonThick = 0.95f; s.Toes = ToeLayout.Webbed;
            s.TuckY = 0.05f; s.TuckZ = 1.5f; s.TuckToes = 2.4f;

            var p = s.Palette;
            p.Set("back", L(0x4F4335)).Set("belly", L(0x15181D)).Set("head", L(0x121519)).Set("white", L(0xE9E6DF)).Set("rump", L(0x191B1F)).Set("undertail", L(0x15171B)).Set("covert", L(0x574A3A)).Set("secondary", L(0x3A342C)).Set("tertial", L(0x4F4335)).Set("primary", L(0x1D1C1D)).Set("tail", L(0x232326)).Set("margin", L(0x0D0E10))
             .Set("beak", L(0xB4A78E)).Set("beak_tip", L(0x4A4238)).Set("beak_lower", L(0xD8CDB6)).Set("cere", L(0xE09A26)).Set("legs", L(0x1D1D20)).Set("claw", L(0x101012)).Set("thigh", L(0x16191D)).Set("underwing", L(0x2C2925));
            s.PrimarySlots = new[] { "back", "covert", "tertial", "secondary" };
            s.SecondarySlots = new[] { "belly", "head", "thigh", "rump" };
            s.BodyColor = (pl, t, up, side, pos) => F.Mix(pl["belly"], pl["back"], F.Smooth(0.25f, 0.45f, up) * F.Smooth(0.95f, 0.85f, t) * F.Smooth(0.18f, 0.3f, t));
            s.NeckColor = (pl, t, up, side, pos) => pl["head"];
            s.HeadColor = (pl, n, up) => F.Mix(pl["head"], pl["white"], F.Smooth(0.2f, 0.5f, F.Abs(n.X)) * F.Smooth(0.0f, -0.2f, n.Y) * F.Smooth(-0.35f, 0.0f, n.Z));
            s.FeatherColor = (pl, f, u, sv) =>
            {
                var c = BirdSpec.DefaultFeather(pl, f, u, sv);
                return f.Group == FeatherGroup.GreaterCovert || f.Group == FeatherGroup.MedianCovert || f.Group == FeatherGroup.Tertial ? F.Mix(c, pl["margin"], F.Smooth(0.82f, 0.95f, u)) : c;
            };
            s.FeatherBands = g => g == FeatherGroup.GreaterCovert || g == FeatherGroup.MedianCovert || g == FeatherGroup.Tertial ? new[] { 0.84f, 0.92f } : null;
            s.BeakGape = 20f * F.Deg; s.Beak = BeakStyle.Hooked; s.BeakHook = 0.2f;
            s.Head = CormorantHead();
            s.Body = new BirdBodyProfile
            {
                Axis = new ProfileCurve(0, 0.004f, 0.5f, 0.0f, 1f, 0.004f), NeckRadius = new ProfileCurve(0, 0.060f, 0.2f, 0.048f, 0.4f, 0.036f, 0.65f, 0.031f, 0.9f, 0.029f, 1f, 0.025f), NeckOval = 1.10f,
                BreastFeather = 0.037f, BellyFeather = 0.045f, BackFeather = 0.045f, TailCovert = 0.06f, FeatherAspect = 0.62f, Lift = 0.05f,
                HackleHead = 0.026f, HackleBase = 0.040f, HackleAspect = 0.36f, HackleLift = 0.05f, HackleEnd = 0.05f, EdgeLight = 0f, ThighFeather = 0.03f, FoldedSecondary = 76f, ClawCurve = 60f,
                Mark = (ref CardStyle st, float t, float up, float rnd) => { if (up > 0.35f && t != 0.9f) { st.Edge = F.Mul(st.Tip, 0.18f); st.Edge.W = 1; } },
            };
            s.Body.MidSleek = 1f;
            Egg(s.Body, 0.086f, 0.082f, 0.094f, 0.56f, 0.70f);
            s.BodyW = 0.086f; s.BodyTop = 0.082f; s.BodyBot = 0.094f; s.HipX = 0.44f; HipAt(s, -0.030f, -0.150f, 0.116f);
            s.Finish = (m, pl, q) =>
            {
                if (q == null) return;
                SkinEdge(m, 0.2f); NapeRows(m, pl, q, 0.8f, 0.28f);
                Cloak(m, q, 0.80f, 0.34f, 0.165f, 0.074f, 0.042f, 0.9f, (t, v, u, r) => F.Mix(F.Mul(pl["back"], 0.85f + 0.3f * r), pl["margin"], F.Smooth(0.72f, 0.95f, u)));
            };
            DeriveFar(s);
            return s;
        }

        static BirdHeadProfile CormorantHead()
        {
            var t = new PhotoTrace(398, 292, 100, true, -4f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0245f, NeckJoint = new Vector2(-2.15f, -0.75f), ZBack = -3.35f, ZBill = 1.36f,
                Crown = t.Line(735, 300, 722, 245, 690, 200, 620, 150, 520, 126, 430, 131, 350, 162, 290, 216, 262, 262, 255, 275),
                Throat = new ProfileCurve(-3.35f, -0.6f, -3.1f, -1.25f, -2.4f, -1.75f, -1.4f, -1.98f, -0.5f, -1.95f, 0.3f, -1.68f, 0.9f, -1.36f, 1.36f, -1.10f),
                HalfWidth = new ProfileCurve(-3.35f, 0.05f, -3.1f, 0.60f, -2.4f, 1.00f, -1.4f, 1.12f, -0.5f, 1.02f, 0.2f, 0.82f, 0.8f, 0.60f, 1.36f, 0.46f),
                WidestY = new ProfileCurve(-3.35f, -0.3f, -1.5f, -0.35f, 0f, -0.45f, 1.36f, -0.50f), SquareTop = new ProfileCurve(-3.4f, 2f, -0.5f, 2.5f, 1.36f, 2.2f),
                BrowY = new ProfileCurve(-3.4f, 0.45f, 0f, 0.36f, 1.4f, 0.14f), BrowOut = new ProfileCurve(-1.2f, 0f, -0.2f, 0.08f, 0.5f, 0.06f, 1.2f, 0f), MouthY = new ProfileCurve(-3.4f, -0.9f, 0f, -0.72f, 0.7f, -0.62f, 1.36f, -0.52f),
                GapeZ = 0.0f, LipBack = 0.02f, LipFront = 0.03f, LipOut = 0.015f, OrbitDepth = 0.12f, LoreDepth = 0.10f, CheekOut = 0.05f,
                IrisR = 0.24f, EyeballR = 0.38f, EyeForward = 22f, EyeDown = 4f, LidOpen = 1.04f, UpperLid = 0.84f, LidSlant = 0.10f, LowerLid = 0.98f, LidColor = L(0x2E3A3A), LidEdgeColor = L(0x5E6A5A), LoreColorEye = L(0x3A3320), LoreColor = L(0xC98A2C),
                // bare face: dark in front of the eye, orange under it, yellow gular pouch (photo pixels)
                BareSkin = p => { var x = t.Px(p); return x.Y > F.Lerp(276, 292, F.Smooth(260, 400, x.X)) && x.X < 440 + 28 * F.Smooth(300, 350, x.Y) - 52 * F.Smooth(360, 440, x.Y) && x.Y < 446; },
                BareColor = p =>
                {
                    var x = t.Px(p); var c = F.Mix(L(0xD9851E), L(0xE2B032), F.Smooth(330, 420, x.Y)); c = F.Mix(c, L(0x57471F), F.Smooth(345, 300, x.Y) * F.Smooth(395, 360, x.X));
                    return F.Mul(c, 0.90f + 0.12f * F.Sin(x.X * 0.31f) * F.Sin(x.Y * 0.43f));
                },
                BillWidth = new ProfileCurve(0, 0.49f, 0.15f, 0.37f, 0.4f, 0.27f, 0.62f, 0.22f, 0.76f, 0.215f, 0.88f, 0.15f, 1f, 0.02f), BillSquare = 2.4f,
                LowerWidth = new ProfileCurve(0, 0.48f, 0.25f, 0.33f, 0.6f, 0.22f, 0.9f, 0.16f, 1f, 0.03f), LowerHingeZ = 0.1f,
                BillColor = (u, d) => F.Mix(F.Mix(L(0xC9BB9C), L(0x8D8068), F.Smooth(0.45f, 0.85f, d)), L(0x3E382F), F.Smooth(0.66f, 0.84f, u)), LowerColor = (u, d) => F.Mix(L(0xE3D9C2), L(0xA99A7E), F.Smooth(0.5f, 1f, u)), NostrilLen = 0f,
                FeatherLen = p => F.Lerp(0.46f, 1.22f, F.Smooth(1.0f, -2.0f, p.Z)) * (1f - 0.3f * F.Exp(-(p.Y * p.Y + p.Z * p.Z) / 0.25f)), FeatherAspect = p => 0.28f, FeatherLift = p => 0.05f + 0.08f * F.Smooth(-1.4f, -2.6f, p.Z),
                Flow = p => new Vector3(0, -0.15f - 0.5f * F.Smooth(0.3f, -0.9f, p.Y) - 0.5f * F.Smooth(-1.6f, -3f, p.Z), -1f),
                Plumage = (pl, p) =>
                {
                    var x = t.Px(p); float w = F.Smooth(552, 540, x.X + 14 * F.Sin(x.Y * 0.12f) + 40 * F.Smooth(400, 480, x.Y)) * F.Smooth(292, 302, x.Y) * F.Smooth(300, 330, x.X);
                    return F.Mix(pl["head"], pl["white"], w);
                },
                Tufts = new[]
                {
                    new BirdTuft { From = new Vector2(-1.7f, 0f), To = new Vector2(-3.05f, 0f), Mirror = false, Count = 13, LenFrom = 0.75f, LenTo = 1.05f, Aspect = 0.16f, Taper = 0.15f, Dir = new Vector3(0, 0.55f, -1f), Bend = new Vector3(0, 0.10f, 0), Spread = 0.16f, BaseSlot = "head", TipSlot = "head" },
                    new BirdTuft { From = new Vector2(-1.9f, 16f), To = new Vector2(-2.95f, 40f), Count = 8, LenFrom = 0.65f, LenTo = 0.95f, Aspect = 0.16f, Taper = 0.15f, Dir = new Vector3(0.12f, 0.38f, -1f), Bend = new Vector3(0, 0.08f, 0), Spread = 0.16f, BaseSlot = "head", TipSlot = "head" },
                },
            };
            t.Bill(h, new float[] { 262, 272, 220, 296, 170, 313, 120, 313, 86, 316, 64, 333, 54, 358, 54, 388, 68, 430 }, new float[] { 266, 343, 190, 351, 125, 357, 92, 366, 78, 384, 71, 404, 67, 429 }, new float[] { 272, 344, 190, 353, 125, 359, 92, 368 }, new float[] { 275, 404, 235, 392, 190, 386, 130, 381, 90, 378 });
            SeatEye(h, 0.32f);
            return h;
        }
    }
}
