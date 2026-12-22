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
        /// Mute swan (Cygnus olor), cob: all white, about 1.15 m to the raised head; the thick neck rises in an S from the front of a boat-shaped body,
        /// the wings lie arched over the back, pointed tail. Bill orange-red with a black knob, black base running to the eye, black cutting edges and nail.
        /// Head units: 100 px of a close side portrait.
        /// </summary>
        public static BirdSpec MuteSwan()
        {
            var s = new BirdSpec { Id = "mute_swan", Name = "Mute Swan", Playable = false, Swims = true, FlapHz = 2.4f, GlideTendency = 0.15f, Gait = GaitStyle.Waddle, StrideLength = 0.20f };
            s.BodyLen = 0.76f; s.BodySuper = 2.1f; s.Posture = 7f * F.Deg;
            NeckPath(s, new Vector2(0.255f, 0.010f), new Vector2(0.440f, 0.120f), new Vector2(0.060f, 0.42f), new Vector2(0.268f, 0.530f));
            s.FlyNeck = 1.2f;
            s.Iris = L(0x2A1B12);
            s.HalfSpan = 1.10f; s.ArmFrac = 0.52f; s.Chord = 0.37f; s.PrimaryLen = 0.45f; s.TipRound = 0.35f; s.Fingers = 0.45f; s.Secondaries = 20; s.Primaries = 10;
            s.ShoulderX = 0.66f; s.ShoulderY = 0.45f; s.ShoulderZ = 0.22f;
            s.TailCount = 18; s.TailLen = 0.21f; s.TailW = 0.070f; s.TailSpread = 34f * F.Deg; s.TailShape = 0.55f; s.TailDroop = 2f * F.Deg;
            s.Tibia = 0.150f; s.Tarsus = 0.115f; s.LegR = 0.0125f; s.ThighR = 0.050f; s.ToeLen = 0.140f; s.ClawLen = 0.014f; s.TalonThick = 0.95f; s.Toes = ToeLayout.Webbed;
            s.TuckY = 0.05f; s.TuckZ = 1.45f; s.TuckToes = 2.4f;

            var p = s.Palette;
            p.Set("back", L(0xF4F3EF)).Set("belly", L(0xF3F1EC)).Set("head", L(0xF4F0E6)).Set("stain", L(0xEBDDBE)).Set("covert", L(0xF5F4F1)).Set("secondary", L(0xF5F4F1)).Set("primary", L(0xF3F2EF)).Set("tail", L(0xF3F2EE)).Set("underwing", L(0xF0EFEB)).Set("neck", L(0xF3F0E8))
             .Set("beak", L(0xE5622A)).Set("beak_tip", L(0x1A1717)).Set("beak_lower", L(0x241F1F)).Set("cere", L(0x121113)).Set("legs", L(0x2B2A2D)).Set("claw", L(0x161616)).Set("thigh", L(0xF2F0EB));
            s.PrimarySlots = new[] { "back", "belly", "covert", "secondary", "primary", "tail", "thigh", "neck", "head" };
            s.SecondarySlots = new[] { "stain" };
            s.BodyColor = (pl, t, up, side, pos) => F.Mix(pl["belly"], pl["back"], F.Smooth(-0.4f, 0.3f, up));
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["neck"], pl["stain"], 0.18f * F.Smooth(0.4f, 1f, t));
            s.HeadColor = (pl, n, up) => F.Mix(pl["head"], pl["stain"], 0.5f * F.Smooth(0.2f, 0.9f, up));
            s.BeakGape = 18f * F.Deg; s.Beak = BeakStyle.Flat;
            s.Head = SwanHead();
            s.Body = new BirdBodyProfile
            {
                Axis = new ProfileCurve(0, 0.050f, 0.4f, 0.006f, 1f, -0.02f), NeckRadius = new ProfileCurve(0, 0.104f, 0.12f, 0.090f, 0.28f, 0.066f, 0.5f, 0.050f, 0.8f, 0.0425f, 1f, 0.037f), NeckOval = 1.05f,
                BreastFeather = 0.060f, BellyFeather = 0.072f, BackFeather = 0.075f, TailCovert = 0.12f, FeatherAspect = 0.70f, Lift = 0.06f,
                HackleHead = 0.036f, HackleBase = 0.062f, HackleAspect = 0.52f, HackleLift = 0.06f, HackleEnd = 0.04f, EdgeLight = 0.08f, UpperTailCovert = "back", UnderTailCovert = "belly", ThighFeather = 0.055f, FoldedSecondary = 70f, ClawCurve = 25f,
            };
            s.Body.MidSleek = 1f;
            Egg(s.Body, 0.172f, 0.158f, 0.178f, 0.56f, 0.72f);
            s.BodyW = 0.172f; s.BodyTop = 0.158f; s.BodyBot = 0.178f; s.HipX = 0.46f; HipAt(s, -0.005f, -0.105f, 0.245f);
            s.Finish = (m, pl, q) => { NapeRows(m, pl, q, 0.8f, 0.24f); BodyRows(m, pl, q, 0.99f, 0.95f, 0.045f, 0.6f, null, 92); if (q == null) return; SkinEdge(m, 0.34f); };
            DeriveFar(s);
            return s;
        }

        static BirdHeadProfile SwanHead()
        {
            var t = new PhotoTrace(530, 192, 100, true, -6f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0232f, NeckJoint = new Vector2(-2.0f, -1.7f), ZBack = -3.35f, ZBill = 2.12f,
                Crown = t.Line(880, 270, 865, 190, 820, 125, 740, 80, 640, 42, 540, 33, 440, 60, 350, 120, 310, 160, 290, 190),
                Throat = new ProfileCurve(-3.35f, -1.9f, -3.1f, -2.55f, -2.4f, -3.05f, -1.4f, -3.18f, -0.4f, -3.05f, 0.6f, -2.80f, 1.4f, -2.50f, 2.12f, -2.18f),
                HalfWidth = new ProfileCurve(-3.35f, 0.05f, -3.1f, 0.75f, -2.4f, 1.25f, -1.4f, 1.48f, -0.4f, 1.42f, 0.5f, 1.12f, 1.3f, 0.82f, 2.12f, 0.66f),
                WidestY = new ProfileCurve(-3.35f, -1.2f, -1f, -1.05f, 0f, -0.90f, 1f, -1.0f, 2.12f, -1.25f), SquareBottom = new ProfileCurve(-3.4f, 2f, 1f, 2.2f, 2.12f, 2.8f),
                BrowY = new ProfileCurve(-3.4f, 0.45f, 0f, 0.42f, 2.2f, 0.45f), BrowOut = new ProfileCurve(-1.2f, 0f, -0.3f, 0.05f, 0.5f, 0.05f, 1.4f, 0f),
                MouthY = new ProfileCurve(-3.4f, -1.8f, 0.8f, -1.78f, 1.4f, -1.74f, 2.12f, -1.68f),
                GapeZ = 1.0f, LipBack = 0f, OrbitDepth = 0.12f, LoreDepth = 0.14f, CheekOut = 0.10f,
                IrisR = 0.27f, EyeballR = 0.42f, EyeForward = 20f, EyeDown = 2f, LidOpen = 1.04f, UpperLid = 0.88f, LidSlant = 0.10f, LowerLid = 0.98f, LidColor = L(0x1A1719), LidEdgeColor = L(0x0E0C0D), LoreColorEye = L(0x141316), LoreColor = L(0x141316),
                // black skin from the front of the eye to the bill, borders written in photo pixels
                BareSkin = p => { var x = t.Px(p); float back = x.Y < 225 ? 500 : F.Lerp(500, 446, F.Smooth(225, 310, x.Y)); return x.X < back && x.Y > 176 + (x.X - 300) * 0.03f && x.Y < 425; },
                BareColor = p => L(0x131215),
                BillWidth = new ProfileCurve(0, 0.73f, 0.12f, 0.62f, 0.3f, 0.60f, 0.55f, 0.54f, 0.8f, 0.48f, 0.9f, 0.40f, 0.96f, 0.26f, 0.99f, 0.12f, 1f, 0.02f), BillSquare = 1.95f,
                LowerWidth = new ProfileCurve(0, 0.66f, 0.3f, 0.56f, 0.7f, 0.44f, 0.9f, 0.30f, 1f, 0.05f), LowerHingeZ = 0.9f,
                BillColor = (u, d) =>
                {
                    float k = F.Smooth(0.27f, 0.23f, u) * F.Smooth(0.50f, 0.62f, d); k = Math.Max(k, F.Smooth(0.03f, 0.0f, u)); k = Math.Max(k, F.Smooth(0.10f, 0.05f, d)); k = Math.Max(k, F.Smooth(0.92f, 0.945f, u) * F.Smooth(0.2f, 0.45f, d));
                    k = Math.Max(k, F.Smooth(1.25f, 0.9f, F.Sqrt((u - 0.46f) * (u - 0.46f) / 0.0064f + (d - 0.62f) * (d - 0.62f) / 0.012f)));
                    return F.Mix(F.Mix(L(0xE05A26), L(0xEB7F45), F.Smooth(0.5f, 0.9f, u)), L(0x141214), k);
                },
                LowerColor = (u, d) => L(0x231E1F),
                Nostril = new Vector2(0.47f, 0.60f), NostrilLen = 0.22f, NostrilWid = 0.06f, NostrilSlant = 8f,
                FeatherLen = p => F.Lerp(0.40f, 0.95f, F.Smooth(1.4f, -2.2f, p.Z)) * (1f - 0.3f * F.Exp(-(p.Y * p.Y + p.Z * p.Z) / 0.3f)), FeatherAspect = p => 0.28f, FeatherLift = p => 0.06f,
                Flow = p => new Vector3(0, -0.15f - 0.55f * F.Smooth(0.5f, -1.2f, p.Y) - 0.8f * F.Smooth(-1.6f, -3.0f, p.Z), -1f),
                Plumage = (pl, p) => F.Mix(F.Mix(pl["head"], pl["stain"], 0.75f * F.Smooth(0.5f, 1.3f, p.Y) * F.Smooth(-3f, 0.5f, p.Z)), pl["cere"], F.Smooth(2.06f, 2.10f, p.Z)),
            };
            t.Bill(h, new float[] { 330, 168, 300, 176, 272, 194, 256, 218, 253, 244, 262, 268, 280, 285, 268, 300, 200, 350, 140, 388, 90, 415, 52, 445, 30, 486, 36, 514 },
                      new float[] { 345, 418, 300, 436, 240, 456, 190, 470, 140, 485, 85, 497, 38, 516 },
                      new float[] { 352, 416, 300, 437, 240, 458, 140, 487, 60, 506 }, new float[] { 360, 470, 300, 470, 240, 484, 140, 505, 58, 515 });
            SeatEye(h, 0.34f);
            return h;
        }
    }
}
