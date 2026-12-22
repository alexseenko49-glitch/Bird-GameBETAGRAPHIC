using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>Day raptors: peregrine, red-tailed hawk, golden eagle, and the phoenix. Head units: measured from side-view photographs, eye at the origin.</summary>
    public static partial class SpeciesModels
    {
        /// <summary>Body profile from half width / height above / height below; front 0..1 = how blunt the breast is, rear 0..1 = how full the rump is.</summary>
        static BirdBodyProfile Hull(float w, float top, float bot, float front, float rear, float axisRear = 0.02f)
        {
            Func<float, ProfileCurve> c = k => new ProfileCurve(0, k * 0.08f, 0.06f, k * F.Lerp(0.20f, 0.34f, rear), 0.2f, k * F.Lerp(0.45f, 0.66f, rear), 0.4f, k * F.Lerp(0.74f, 0.90f, rear), 0.62f, k,
                0.78f, k * F.Lerp(0.92f, 1f, front), 0.9f, k * F.Lerp(0.64f, 0.88f, front), 0.97f, k * F.Lerp(0.33f, 0.58f, front), 1f, k * 0.03f);
            return new BirdBodyProfile { HalfWidth = c(w), Top = c(top), Bottom = c(bot), Axis = new ProfileCurve(0, axisRear, 0.4f, axisRear * 0.2f, 1f, axisRear * 0.25f) };
        }

        /// <summary>Darkens palette slots (colours are picked from photos, the game sun is bright).</summary>
        static void Tone(BirdPalette p, float k, params string[] slots) { foreach (var n in slots) p.Set(n, BirdSurface.With(F.Mul(p[n], k), 1)); }

        static float G(float x, float c, float w) { float d = (x - c) / w; return F.Exp(-d * d); }

        /// <summary>Raptor head plumage: short velvet round the eye, longer towards the nape.</summary>
        static Func<Vector3, float> RaptorLen(float front, float nape, float eyeLen)
        {
            return p =>
            {
                float len = F.Lerp(front, nape, F.Pow(F.Smooth(1.4f, -2.4f, p.Z), 1.1f));
                len = F.Lerp(len, eyeLen, F.Exp(-(p.Y * p.Y + p.Z * p.Z) / 0.32f) * F.Smooth(0.5f, 0.2f, p.Y));
                return len * (1f + 0.5f * F.Smooth(-1.0f, -1.5f, p.Y));
            };
        }

        static Vector3 RaptorFlow(Vector3 p)
        {
            return new Vector3(0, -(F.Lerp(0.04f, 0.62f, F.Smooth(0.7f, -0.7f, p.Y)) + 1.2f * F.Smooth(-0.9f, -1.6f, p.Y)), -1f);
        }

        // ------------------------------------------------------------------ peregrine

        /// <summary>Peregrine: compact, big round head without a real brow, huge dark eye in a yellow ring, stubby bill bent down from the base; pointed wings.</summary>
        public static BirdSpec Peregrine()
        {
            var s = new BirdSpec { Id = "falcon", Name = "Peregrine Falcon", Playable = true, FlapHz = 4.6f, GlideTendency = 0.55f, Gait = GaitStyle.Walk, StrideLength = 0.07f };
            s.BodyLen = 0.215f; s.BodyW = 0.062f; s.BodyTop = 0.054f; s.BodyBot = 0.058f; s.BodySuper = 2.1f; s.Posture = 33f * F.Deg; s.PerchPitch = 30f * F.Deg;
            s.NeckBase = new Vector3(0, 0.014f, 0.072f); s.NeckEnd = new Vector3(0, 0.026f, 0.034f); s.NeckBend = new Vector3(0, 0.011f, 0.021f);
            s.Iris = C(0x1C1310);
            s.HalfSpan = 0.53f; s.ArmFrac = 0.37f; s.Chord = 0.165f; s.PrimaryLen = 0.315f; s.Fingers = 0f; s.TipRound = 0f; s.Primaries = 10; s.Secondaries = 13;
            s.ShoulderX = 0.68f; s.ShoulderY = 0.5f; s.ShoulderZ = 0.24f;
            s.TailCount = 12; s.TailLen = 0.155f; s.TailW = 0.026f; s.TailSpread = 14f * F.Deg; s.TailShape = 0.12f; s.TailDroop = 2f * F.Deg;
            s.HipHeight = 0.116f; s.TailRaise = 8f * F.Deg; s.HipX = 0.5f; s.HipY = -0.55f; s.HipZ = -0.06f; s.Tibia = 0.082f; s.Tarsus = 0.050f; s.LegR = 0.0056f; s.ThighR = 0.025f; s.ToeLen = 0.043f; s.ClawLen = 0.015f; s.TalonThick = 1f; s.FeatheredTarsus = 0.15f;
            s.TuckY = 0f; s.TuckZ = 1.4f; s.TuckToes = 2.3f;
            var p = s.Palette;
            p.Set("back", 0x353D47).Set("rump", 0x4E5862).Set("covert", 0x333B44).Set("secondary", 0x2D343B).Set("tertial", 0x323A42).Set("primary", 0x1B1E22).Set("primary_covert", 0x30363D).Set("tail", 0x4A535C).Set("head", 0x191C21)
             .Set("belly", 0xEDE6DA).Set("breast", 0xF1E9DB).Set("bar", 0x2B2A2C).Set("face", 0xF0EADF).Set("beak", 0x55636F).Set("beak_tip", 0x15171B).Set("cere", 0xE9B41C)
             .Set("legs", 0xE9B220).Set("claw", 0x141312).Set("thigh", 0xE8E0D2).Set("underwing", 0xBDB4A6).Set("undertail", 0xE9E1D4);
            s.PrimarySlots = new[] { "back", "covert", "secondary", "tail" }; s.SecondarySlots = new[] { "belly", "breast", "thigh" };
            s.BodyColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["belly"], pl["breast"], F.Smooth(0.55f, 0.8f, t)), F.Mix(pl["rump"], pl["back"], F.Smooth(0.2f, 0.45f, t)), F.Smooth(-0.1f, 0.1f, up));
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["breast"], F.Mix(pl["back"], pl["head"], F.Smooth(0.2f, 0.7f, t)), F.Smooth(-0.15f, 0.1f, up));
            s.FeatherColor = (pl, f, u, sv) =>
            {
                var c = BirdSpec.DefaultFeather(pl, f, u, sv);
                if (f.Group == FeatherGroup.Tail || f.Group == FeatherGroup.Secondary) c = F.Mix(c, F.Mul(c, 0.5f), F.Smooth(0.35f, 0.65f, F.Sin(u * 34f) * 0.5f + 0.5f) * 0.75f);
                return c;
            };
            s.FeatherBands = g => g == FeatherGroup.Tail ? new[] { 0.15f, 0.32f, 0.42f, 0.51f, 0.6f, 0.69f, 0.79f, 0.88f } : null;
            s.BeakTipFrom = 0.25f; s.BeakGape = 26f * F.Deg;
            s.HeadLen = 0.056f; s.HeadW = 0.025f; s.HeadTop = 0.024f; s.HeadBot = 0.025f; s.HeadCenter = new Vector3(0, 0.012f, 0.008f); s.NeckR0 = 0.042f; s.NeckR1 = 0.026f; s.BeakLen = 0.02f; s.BeakW = 0.012f; s.BeakH = 0.016f; s.BeakHook = 0.7f; s.Beak = BeakStyle.Hooked;
            var b = s.Body = Hull(0.062f, 0.054f, 0.058f, 0.75f, 0.2f, 0.010f);
            b.NeckRadius = new ProfileCurve(0, 0.042f, 0.5f, 0.034f, 0.85f, 0.029f, 1f, 0.021f); b.NeckOval = 1.05f;
            b.BreastFeather = 0.017f; b.BellyFeather = 0.020f; b.BackFeather = 0.020f; b.TailCovert = 0.05f; b.FeatherAspect = 0.72f; b.Lift = 0.07f;
            b.HackleHead = 0.011f; b.HackleBase = 0.018f; b.HackleAspect = 0.42f; b.HackleLift = 0.08f; b.HackleEnd = 0.1f; b.EdgeLight = 0.45f; b.UpperTailCovert = "rump"; b.UnderTailCovert = "undertail";
            b.ThighFeather = 0.026f; b.FoldedSecondary = 86f; b.ClawCurve = 100f; b.FlightWidth = 0.92f; b.WingTipSink = -0.14f;
            // underparts: fine black bars, one across every feather; the breast stays clean
            b.Mark = (ref CardStyle st, float t, float up, float rnd) =>
            {
                float under = F.Smooth(0.0f, -0.2f, up) * F.Smooth(0.90f, 0.76f, t);
                if (under > 0.3f) { st.Tip = F.Mix(st.Tip, s.Palette["bar"], 0.95f * under); st.Edge = s.Palette["belly"]; st.Edge.W = 1; st.Band = true; }
                else if (up < -0.05f && rnd > 0.8f) st.Tip = F.Mix(st.Tip, s.Palette["bar"], 0.5f);
            };
            b.ThighMark = (ref CardStyle st, float t, float up, float rnd) => { st.Tip = F.Mix(st.Tip, s.Palette["bar"], 0.7f); st.Edge = s.Palette["thigh"]; st.Edge.W = 1; };

            s.Head = new BirdHeadProfile
            {
                RoundBack = true, Scale = 0.0128f, NeckJoint = new Vector2(-1.5f, -1.4f), ZBack = -3.3f, ZBill = 0.95f,
                Crown = new ProfileCurve(-3.3f, -0.6f, -3.0f, 0.10f, -2.4f, 0.78f, -1.6f, 1.12f, -0.8f, 1.20f, -0.1f, 1.08f, 0.4f, 0.78f, 0.75f, 0.36f, 0.95f, 0.04f),
                Throat = new ProfileCurve(-3.3f, -1.0f, -3.0f, -1.7f, -2.2f, -2.25f, -1.2f, -2.35f, -0.3f, -2.20f, 0.4f, -1.95f, 0.95f, -1.62f),
                HalfWidth = new ProfileCurve(-3.3f, 0.05f, -3.0f, 0.95f, -2.3f, 1.55f, -1.4f, 1.78f, -0.6f, 1.68f, 0f, 1.42f, 0.5f, 1.02f, 0.95f, 0.60f),
                WidestY = new ProfileCurve(-3.3f, -0.8f, -1f, -0.7f, 0.95f, -0.85f),
                SquareTop = new ProfileCurve(-3f, 2f, 0f, 2.2f, 1f, 2.1f),
                BrowY = new ProfileCurve(-3.3f, 0.35f, -0.8f, 0.50f, 0f, 0.50f, 0.95f, 0.05f), BrowOut = new ProfileCurve(-1.2f, 0f, -0.2f, 0.07f, 0.4f, 0.08f, 0.9f, 0f),
                MouthY = new ProfileCurve(-3.3f, -1.5f, -0.2f, -1.42f, 0.2f, -1.32f, 0.95f, -1.30f), GapeZ = 0.28f, LipBack = 0f, LipFront = 0f, LipOut = 0f,
                OrbitDepth = 0.30f, LoreDepth = 0.06f, CheekOut = 0.05f, BareLores = false, LoreColor = C(0xE9B41C), LoreColorEye = C(0x33302C),
                EyeX = 1.235f, IrisR = 0.295f, EyeballR = 0.46f, EyeForward = 25f, EyeDown = 3f, LidOpen = 0.98f, UpperLid = 0.86f, LidSlant = 0.12f, LowerLid = 0.96f, LidColor = C(0xE9B41C), LidEdgeColor = C(0x2A200C),
                CulmenZ = new ProfileCurve(false, 0, 0.85f, 0.15f, 1.12f, 0.35f, 1.50f, 0.6f, 1.86f, 0.8f, 1.98f, 0.92f, 1.95f, 1f, 1.84f),
                CulmenY = new ProfileCurve(false, 0, 0.08f, 0.15f, 0.04f, 0.35f, -0.13f, 0.6f, -0.55f, 0.8f, -1.10f, 0.92f, -1.55f, 1f, -1.88f),
                TomiumZ = new ProfileCurve(0, 0.80f, 0.35f, 1.22f, 0.6f, 1.50f, 0.72f, 1.60f, 0.78f, 1.60f, 0.9f, 1.72f, 1f, 1.82f),
                TomiumY = new ProfileCurve(false, 0, -1.30f, 0.35f, -1.32f, 0.6f, -1.36f, 0.70f, -1.52f, 0.78f, -1.44f, 0.9f, -1.68f, 1f, -1.87f), // the tomial tooth
                BillWidth = new ProfileCurve(0, 0.60f, 0.3f, 0.50f, 0.6f, 0.34f, 0.85f, 0.17f, 1f, 0.02f), BillSquare = 2.1f,
                LowerTopZ = new ProfileCurve(0, 0.75f, 1f, 1.58f), LowerTopY = new ProfileCurve(0, -1.28f, 1f, -1.38f), LowerBottomY = new ProfileCurve(0, -1.62f, 0.5f, -1.68f, 0.9f, -1.62f, 1f, -1.50f),
                LowerWidth = new ProfileCurve(0, 0.58f, 0.5f, 0.42f, 0.85f, 0.24f, 1f, 0.05f),
                CereTop = 0.24f, CereSide = 0.20f, CereEdge = 0.20f, Nostril = new Vector2(0.12f, 0.70f), NostrilLen = 0.075f, NostrilWid = 0.07f, NostrilSlant = 10f, // round, with a cone inside
                FeatherLen = RaptorLen(0.30f, 0.95f, 0.26f), FeatherAspect = p => 0.40f, FeatherLift = p => 0.09f, Flow = p => RaptorFlow(p) - Vector3.UnitY * 1.5f * F.Smooth(-2.0f, -3.0f, p.Z),
                ColorAt = (pl, q) =>
                {
                    // black hood that runs down in a broad moustache; white cheek behind it, white throat
                    float ay = q.Y;
                    float moust = F.Smooth(-0.50f, -0.30f, q.Z + 0.10f * (ay + 1f)) * F.Smooth(0.78f, 0.58f, q.Z) * F.Smooth(-2.15f, -1.9f, ay);
                    float cheek = F.Smooth(-0.50f, -0.68f, ay) * F.Smooth(-0.30f, -0.45f, q.Z) * F.Smooth(-2.35f, -2.05f, q.Z);
                    float throat = F.Smooth(-1.38f, -1.55f, ay) * F.Smooth(-2.6f, -2.2f, q.Z);
                    float white = Math.Max(cheek, throat) * (1f - moust);
                    return F.Mix(pl["head"], pl["face"], white);
                },
            };
            return s;
        }

        // ------------------------------------------------------------------ red-tailed hawk

        /// <summary>Red-tailed hawk: stocky, broad-winged buteo; rounded head, medium bill, pale line over the eye, streaked belly band, brick-red tail, bare yellow legs.</summary>
        public static BirdSpec RedTailedHawk()
        {
            var s = new BirdSpec { Id = "hawk", Name = "Hawk", Playable = false, FlapHz = 3.2f, GlideTendency = 0.8f, Gait = GaitStyle.Walk, StrideLength = 0.09f };
            s.BodyLen = 0.27f; s.BodyW = 0.086f; s.BodyTop = 0.072f; s.BodyBot = 0.080f; s.BodySuper = 2.15f; s.Posture = 34f * F.Deg; s.PerchPitch = 28f * F.Deg;
            s.NeckBase = new Vector3(0, 0.020f, 0.088f); s.NeckEnd = new Vector3(0, 0.034f, 0.050f); s.NeckBend = new Vector3(0, 0.014f, 0.03f);
            s.Iris = C(0x9A5A30);
            s.HalfSpan = 0.62f; s.ArmFrac = 0.46f; s.Chord = 0.30f; s.PrimaryLen = 0.33f; s.Fingers = 0.6f; s.TipRound = 0.75f; s.Primaries = 10; s.Secondaries = 14;
            s.ShoulderX = 0.66f; s.ShoulderY = 0.5f; s.ShoulderZ = 0.24f;
            s.TailCount = 12; s.TailLen = 0.205f; s.TailW = 0.045f; s.TailSpread = 34f * F.Deg; s.TailShape = 0.10f; s.TailDroop = 2f * F.Deg;
            s.HipHeight = 0.135f; s.HipX = 0.5f; s.HipY = -0.55f; s.HipZ = -0.06f; s.Tibia = 0.098f; s.Tarsus = 0.075f; s.LegR = 0.0072f; s.ThighR = 0.034f; s.ToeLen = 0.045f; s.ClawLen = 0.021f; s.TalonThick = 1f; s.FeatheredTarsus = 0.22f;
            s.TuckY = 0f; s.TuckZ = 1.45f; s.TuckToes = 2.3f;
            var p = s.Palette;
            p.Set("back", 0x35271C).Set("rump", 0x4A3626).Set("covert", 0x37291D).Set("secondary", 0x2E231A).Set("tertial", 0x35271C).Set("primary", 0x2A211B).Set("primary_covert", 0x33271E).Set("tail", 0x7A361B).Set("tail_tip", 0xCF9268)
             .Set("head", 0x3C291C).Set("face", 0x4E3726).Set("pale", 0xAE9676).Set("belly", 0xE9DFCB).Set("breast", 0xE8DAC2).Set("band", 0x33231A).Set("undertail", 0xEBE2D0).Set("beak", 0x4A5058).Set("beak_tip", 0x17181A).Set("cere", 0xB9B66A)
             .Set("legs", 0xE3B73E).Set("claw", 0x161412).Set("thigh", 0xDCC9A8).Set("underwing", 0xD9CAB0);
            s.PrimarySlots = new[] { "back", "covert", "secondary", "head" }; s.SecondarySlots = new[] { "belly", "tail" };
            s.BodyColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["belly"], pl["breast"], F.Smooth(0.6f, 0.8f, t)), F.Mix(pl["rump"], pl["back"], F.Smooth(0.2f, 0.45f, t)), F.Smooth(-0.15f, 0.15f, up));
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["breast"], pl["head"], F.Smooth(-0.55f, -0.25f, up));
            s.FeatherColor = (pl, f, u, sv) =>
            {
                var c = BirdSpec.DefaultFeather(pl, f, u, sv);
                if (f.Group == FeatherGroup.Tail) return F.Mix(pl["tail"], u > 0.94f ? pl["tail_tip"] : pl["band"], u > 0.94f ? 1f : F.Smooth(0.86f, 0.885f, u) * 0.8f);
                if (f.Group == FeatherGroup.Secondary || f.Group == FeatherGroup.Primary) c = F.Mix(c, F.Mul(c, 1.55f), F.Smooth(0.4f, 0.7f, F.Sin(u * 26f + 1f) * 0.5f + 0.5f) * 0.5f);
                if (f.Group == FeatherGroup.MedianCovert && F.Hash(f.Index, 5, f.Count) > 0.62f) c = F.Mix(c, pl["pale"], F.Smooth(0.4f, 0.9f, u) * 0.55f);
                return c;
            };
            s.FeatherBands = g => g == FeatherGroup.Tail ? new[] { 0.84f, 0.88f, 0.93f, 0.95f } : null;
            s.BeakTipFrom = 0.35f; s.BeakGape = 24f * F.Deg;
            s.HeadLen = 0.072f; s.HeadW = 0.028f; s.HeadTop = 0.026f; s.HeadBot = 0.026f; s.HeadCenter = new Vector3(0, 0.012f, 0.014f); s.NeckR0 = 0.055f; s.NeckR1 = 0.032f; s.BeakLen = 0.03f; s.BeakW = 0.014f; s.BeakH = 0.018f; s.BeakHook = 0.6f; s.Beak = BeakStyle.Hooked;
            var b = s.Body = Hull(0.086f, 0.072f, 0.080f, 0.7f, 0.35f, 0.012f);
            b.NeckRadius = new ProfileCurve(0, 0.058f, 0.4f, 0.047f, 0.8f, 0.036f, 1f, 0.026f); b.NeckOval = 1.05f;
            b.BreastFeather = 0.024f; b.BellyFeather = 0.030f; b.BackFeather = 0.029f; b.TailCovert = 0.065f; b.FeatherAspect = 0.62f; b.Lift = 0.10f;
            b.HackleHead = 0.017f; b.HackleBase = 0.031f; b.HackleAspect = 0.30f; b.HackleLift = 0.12f; b.HackleEnd = 0.12f; b.EdgeLight = 0.6f; b.UpperTailCovert = "rump"; b.UnderTailCovert = "undertail";
            b.ThighFeather = 0.036f; b.FoldedSecondary = 81f; b.ClawCurve = 110f;
            // belly band: dark teardrop streaks on cream, between a clean breast and clean under-tail
            b.Mark = (ref CardStyle st, float t, float up, float rnd) =>
            {
                float under = F.Smooth(0.05f, -0.2f, up), band = under * F.Smooth(0.34f, 0.44f, t) * F.Smooth(0.68f, 0.58f, t);
                float sides = under * F.Smooth(-0.95f, -0.6f, up) * F.Smooth(0.6f, 0.75f, t);
                if (rnd < band * 0.72f + sides * 0.45f) { st.Base = F.Mul(s.Palette["band"], 0.9f); st.Tip = s.Palette["band"]; st.Edge = F.Mix(s.Palette["band"], s.Palette["belly"], 0.45f); st.Edge.W = 1; st.Taper = 0.45f; }
                else if (up > 0.1f && rnd > 0.72f) { st.Edge = s.Palette["pale"]; st.Edge.W = 1; }
            };
            s.Head = new BirdHeadProfile
            {
                Scale = 0.0165f, NeckJoint = new Vector2(-1.6f, -1.05f), ZBack = -3.2f, ZBill = 1.32f,
                Crown = new ProfileCurve(-3.2f, -0.5f, -2.9f, 0.25f, -2.3f, 0.86f, -1.5f, 1.14f, -0.7f, 1.17f, 0f, 1.08f, 0.5f, 0.92f, 0.95f, 0.66f, 1.32f, 0.27f),
                Throat = new ProfileCurve(-3.2f, -0.8f, -2.9f, -1.5f, -2.2f, -2.0f, -1.2f, -2.12f, -0.3f, -1.88f, 0.4f, -1.62f, 0.9f, -1.38f, 1.32f, -1.10f),
                HalfWidth = new ProfileCurve(-3.2f, 0.05f, -2.9f, 0.85f, -2.2f, 1.42f, -1.3f, 1.66f, -0.6f, 1.60f, 0f, 1.40f, 0.5f, 1.05f, 0.95f, 0.70f, 1.32f, 0.46f),
                WidestY = new ProfileCurve(-3.2f, -0.6f, -1f, -0.55f, 0.6f, -0.55f, 1.32f, -0.52f),
                SquareTop = new ProfileCurve(-3f, 2f, -0.5f, 2.3f, 1.3f, 2.1f),
                BrowY = new ProfileCurve(-3.2f, 0.1f, -1f, 0.34f, -0.2f, 0.38f, 0.4f, 0.32f, 0.9f, 0.26f, 1.32f, 0.12f), BrowOut = new ProfileCurve(-1.6f, 0f, -0.5f, 0.10f, 0.25f, 0.17f, 0.8f, 0.10f, 1.25f, 0f),
                MouthY = new ProfileCurve(-3.2f, -1.2f, -0.2f, -1.0f, 0.1f, -0.90f, 0.6f, -0.84f, 1.32f, -0.86f), GapeZ = 0.10f, LipBack = 0.022f, LipFront = 0.035f, LipOut = 0.022f,
                OrbitDepth = 0.36f, LoreDepth = 0.14f, CheekOut = 0.06f, BareLores = true, LoreBristles = 0.6f, LoreColor = C(0x8D8A72), LoreColorEye = C(0x77705F),
                EyeX = 1.22f, IrisR = 0.29f, EyeballR = 0.44f, EyeForward = 31f, EyeDown = 3f, LidOpen = 0.95f, UpperLid = 0.66f, LidSlant = 0.26f, LowerLid = 0.92f, LidColor = C(0x8F8560), LidEdgeColor = C(0x221A14),
                CulmenZ = new ProfileCurve(false, 0, 1.22f, 0.15f, 1.52f, 0.35f, 1.88f, 0.6f, 2.24f, 0.8f, 2.38f, 0.92f, 2.33f, 1f, 2.20f),
                CulmenY = new ProfileCurve(false, 0, 0.30f, 0.15f, 0.25f, 0.35f, 0.08f, 0.6f, -0.33f, 0.8f, -0.80f, 0.92f, -1.14f, 1f, -1.42f),
                TomiumZ = new ProfileCurve(0, 1.18f, 0.35f, 1.62f, 0.6f, 1.88f, 0.8f, 2.04f, 0.92f, 2.10f, 1f, 2.18f), TomiumY = new ProfileCurve(0, -0.86f, 0.35f, -0.88f, 0.6f, -0.92f, 0.8f, -1.05f, 0.92f, -1.24f, 1f, -1.41f),
                BillWidth = new ProfileCurve(0, 0.47f, 0.3f, 0.39f, 0.6f, 0.26f, 0.85f, 0.14f, 1f, 0.015f), BillSquare = 1.95f,
                LowerTopZ = new ProfileCurve(0, 1.12f, 1f, 2.02f), LowerTopY = new ProfileCurve(0, -0.83f, 0.6f, -0.86f, 1f, -0.98f), LowerBottomY = new ProfileCurve(0, -1.10f, 0.5f, -1.13f, 0.9f, -1.10f, 1f, -1.03f), LowerWidth = new ProfileCurve(0, 0.46f, 0.5f, 0.32f, 0.85f, 0.18f, 1f, 0.04f),
                CereTop = 0.26f, CereSide = 0.15f, CereEdge = 0.15f, Nostril = new Vector2(0.10f, 0.66f), NostrilLen = 0.085f, NostrilWid = 0.042f, NostrilSlant = 30f,
                FeatherLen = RaptorLen(0.26f, 1.15f, 0.22f), FeatherAspect = p => 0.32f, FeatherLift = p => 0.13f + 0.06f * F.Smooth(-1f, -1.5f, p.Y), Flow = RaptorFlow,
                ColorAt = (pl, q) =>
                {
                    float n = F.Hash((int)(q.X * 7 + 90), (int)(q.Y * 9 + 90), (int)(q.Z * 5 + 90));
                    Vector4 c = F.Mix(pl["head"], pl["face"], F.Smooth(0.2f, -0.6f, q.Y) * 0.7f);
                    float brow = G(q.Y, 0.52f - 0.05f * q.Z, 0.17f) * F.Smooth(1.3f, 0.9f, q.Z) * F.Smooth(-1.7f, -0.9f, q.Z);   // pale supercilium
                    float throat = F.Smooth(-1.25f, -1.6f, q.Y) * F.Smooth(-1.4f, -0.2f, q.Z);
                    c = F.Mix(c, pl["pale"], F.Clamp01(brow * 0.8f + throat + (n > 0.66f ? 0.38f : 0f)));
                    return F.Mix(c, F.Mul(pl["head"], 0.7f), G(q.Z, 0.15f, 0.5f) * G(q.Y, -1.45f, 0.35f) * 0.6f); // malar streak
                },
            };
            return s;
        }

        // ------------------------------------------------------------------ golden eagle

        /// <summary>Golden eagle: flat dark crown running into a smaller two-tone bill, golden lanceolate nape, heavy brow, legs feathered to the toes.</summary>
        public static BirdSpec GoldenEagle()
        {
            var s = new BirdSpec { Id = "golden_eagle", Name = "Golden Eagle", Playable = false, FlapHz = 2.3f, GlideTendency = 0.85f, Gait = GaitStyle.Walk, StrideLength = 0.15f };
            s.BodyLen = 0.44f; s.BodyW = 0.120f; s.BodyTop = 0.104f; s.BodyBot = 0.104f; s.BodySuper = 2.15f; s.Posture = 31f * F.Deg; s.PerchPitch = 20f * F.Deg;
            s.NeckBase = new Vector3(0, 0.032f, 0.145f); s.NeckEnd = new Vector3(0, 0.070f, 0.095f); s.NeckBend = new Vector3(0, 0.026f, 0.056f);
            s.Iris = C(0xB8772C);
            s.HalfSpan = 1.05f; s.ArmFrac = 0.47f; s.Chord = 0.45f; s.PrimaryLen = 0.56f; s.Fingers = 1f; s.TipRound = 0.62f; s.Primaries = 10; s.Secondaries = 16;
            s.ShoulderX = 0.66f; s.ShoulderY = 0.50f; s.ShoulderZ = 0.24f;
            s.TailCount = 12; s.TailLen = 0.32f; s.TailW = 0.058f; s.TailSpread = 26f * F.Deg; s.TailShape = 0.10f; s.TailDroop = 1f * F.Deg;
            s.HipHeight = 0.245f; s.HipX = 0.52f; s.HipY = -0.35f; s.HipZ = -0.07f; s.Tibia = 0.17f; s.Tarsus = 0.115f; s.LegR = 0.0115f; s.ThighR = 0.060f; s.ToeLen = 0.074f; s.ClawLen = 0.040f; s.TalonThick = 1f; s.FeatheredTarsus = 0.93f;
            s.TuckY = -0.02f; s.TuckZ = 1.5f; s.TuckToes = 2.3f;
            var p = s.Palette;
            p.Set("back", 0x261C15).Set("rump", 0x2E2219).Set("belly", 0x231913).Set("breast", 0x241A14).Set("covert", 0x33261B).Set("secondary", 0x241B15).Set("tertial", 0x2F2218).Set("primary", 0x1D1815).Set("primary_covert", 0x2A2019)
             .Set("tail", 0x352B23).Set("bar", 0x15110E).Set("undertail", 0x4A3626).Set("head", 0x271C14).Set("nape", 0x7A4C22).Set("beak", 0x8FA0AE).Set("beak_tip", 0x1C1E22).Set("cere", 0xE2BC3A)
             .Set("legs", 0xE4B62C).Set("claw", 0x161412).Set("thigh", 0x33251A).Set("underwing", 0x2E2219);
            s.PrimarySlots = new[] { "back", "belly", "covert", "secondary", "thigh", "tertial" }; s.SecondarySlots = new[] { "nape", "tail" };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["breast"], F.Mix(pl["back"], pl["nape"], F.Smooth(0.15f, 0.5f, t)), F.Smooth(-0.35f, 0.25f, up));
            s.FeatherColor = (pl, f, u, sv) =>
            {
                var c = BirdSpec.DefaultFeather(pl, f, u, sv);
                if (f.Group == FeatherGroup.Tail) return F.Mix(pl["tail"], pl["bar"], Math.Max(F.Smooth(0.78f, 0.82f, u), F.Smooth(0.45f, 0.6f, F.Sin(u * 30f) * 0.5f + 0.5f) * 0.6f));
                if (f.Group == FeatherGroup.MedianCovert && F.Hash(f.Index, 3, f.Count) > 0.55f) c = F.Mix(c, C(0x6B5038), 0.5f * F.Smooth(0.1f, 0.6f, u)); // faded old coverts: the pale wing panel
                return c;
            };
            s.FeatherBands = g => g == FeatherGroup.Tail ? new[] { 0.78f, 0.82f } : null;
            s.BeakTipFrom = 0.34f; s.BeakGape = 24f * F.Deg;
            s.HeadLen = 0.108f; s.HeadW = 0.034f; s.HeadTop = 0.030f; s.HeadBot = 0.034f; s.HeadCenter = new Vector3(0, 0.010f, 0.022f); s.NeckR0 = 0.078f; s.NeckR1 = 0.040f; s.BeakLen = 0.044f; s.BeakW = 0.02f; s.BeakH = 0.027f; s.BeakHook = 0.55f; s.Beak = BeakStyle.Hooked;
            var b = s.Body = Hull(0.120f, 0.104f, 0.104f, 0.6f, 0.4f, 0.020f);
            b.NeckRadius = new ProfileCurve(0, 0.078f, 0.35f, 0.060f, 0.7f, 0.047f, 0.88f, 0.040f, 1f, 0.031f); b.NeckOval = 1.12f;
            b.BreastFeather = 0.040f; b.BellyFeather = 0.046f; b.BackFeather = 0.046f; b.TailCovert = 0.09f; b.FeatherAspect = 0.58f; b.Lift = 0.11f;
            b.HackleHead = 0.036f; b.HackleBase = 0.070f; b.HackleAspect = 0.17f; b.HackleLift = 0.17f; b.HackleEnd = 0.18f; b.EdgeLight = 0.7f; b.UpperTailCovert = "rump"; b.UnderTailCovert = "undertail";
            b.ThighFeather = 0.058f; b.FoldedSecondary = 83f; b.ClawCurve = 115f;
            s.Head = new BirdHeadProfile
            {
                Scale = 0.0245f, NeckJoint = new Vector2(-1.75f, -0.85f), ZBack = -3.2f, ZBill = 1.2f,
                // lower and longer than the bald eagle: crown almost level, bill top at eye height
                Crown = new ProfileCurve(-3.2f, -0.45f, -2.9f, 0.08f, -2.2f, 0.58f, -1.4f, 0.80f, -0.6f, 0.82f, 0.1f, 0.70f, 0.6f, 0.50f, 0.95f, 0.28f, 1.2f, 0.06f),
                Throat = new ProfileCurve(-3.2f, -0.8f, -2.9f, -1.35f, -2.2f, -1.72f, -1.3f, -1.80f, -0.5f, -1.66f, 0.2f, -1.42f, 0.8f, -1.22f, 1.2f, -1.10f),
                HalfWidth = new ProfileCurve(-3.2f, 0.05f, -2.9f, 0.72f, -2.2f, 1.18f, -1.3f, 1.38f, -0.6f, 1.34f, 0f, 1.20f, 0.5f, 0.92f, 0.9f, 0.66f, 1.2f, 0.45f),
                WidestY = new ProfileCurve(-3.2f, -0.6f, -1f, -0.55f, 1.2f, -0.55f), SquareTop = new ProfileCurve(-3.2f, 2f, -1.2f, 2.6f, 0.2f, 3f, 1.2f, 2.2f),
                BrowY = new ProfileCurve(-3.2f, 0f, -1.1f, 0.14f, -0.5f, 0.21f, 0f, 0.20f, 0.4f, 0.12f, 0.9f, 0.02f, 1.2f, -0.05f), BrowOut = new ProfileCurve(-1.8f, 0f, -0.6f, 0.14f, 0.2f, 0.24f, 0.6f, 0.19f, 1.1f, 0.03f),
                MouthY = new ProfileCurve(-3.2f, -1.0f, -0.3f, -0.86f, 0.1f, -0.78f, 0.6f, -0.78f, 1.2f, -0.86f), GapeZ = -0.05f, LipBack = 0.030f, LipFront = 0.05f, LipOut = 0.028f,
                OrbitDepth = 0.38f, LoreDepth = 0.17f, CheekOut = 0.05f, BareLores = true, LoreBristles = 0.8f, LoreColor = C(0x6E6848), LoreColorEye = C(0x332C24),
                EyeX = 1.05f, IrisR = 0.235f, EyeballR = 0.36f, EyeForward = 32f, EyeDown = 3f, LidOpen = 0.95f, UpperLid = 0.52f, LidSlant = 0.38f, LowerLid = 0.88f, LidColor = C(0x5E4E30), LidEdgeColor = C(0x1C1510),
                CulmenZ = new ProfileCurve(false, 0, 1.10f, 0.15f, 1.42f, 0.32f, 1.74f, 0.52f, 2.12f, 0.72f, 2.42f, 0.86f, 2.52f, 0.94f, 2.47f, 1f, 2.34f), CulmenY = new ProfileCurve(false, 0, 0.09f, 0.15f, 0.06f, 0.32f, -0.05f, 0.52f, -0.30f, 0.72f, -0.70f, 0.86f, -1.14f, 0.94f, -1.45f, 1f, -1.74f),
                TomiumZ = new ProfileCurve(0, 1.05f, 0.32f, 1.52f, 0.52f, 1.82f, 0.72f, 2.06f, 0.86f, 2.18f, 0.94f, 2.23f, 1f, 2.32f), TomiumY = new ProfileCurve(0, -0.86f, 0.32f, -0.93f, 0.52f, -0.98f, 0.72f, -1.10f, 0.86f, -1.30f, 0.94f, -1.52f, 1f, -1.73f),
                BillWidth = new ProfileCurve(0, 0.46f, 0.3f, 0.38f, 0.55f, 0.27f, 0.8f, 0.17f, 0.93f, 0.10f, 1f, 0.015f), BillSquare = 1.95f,
                LowerTopZ = new ProfileCurve(0, 1.0f, 1f, 2.10f), LowerTopY = new ProfileCurve(0, -0.86f, 0.6f, -0.95f, 1f, -1.08f), LowerBottomY = new ProfileCurve(0, -1.10f, 0.5f, -1.17f, 0.9f, -1.20f, 1f, -1.11f), LowerWidth = new ProfileCurve(0, 0.45f, 0.5f, 0.33f, 0.85f, 0.19f, 1f, 0.04f),
                CereTop = 0.25f, CereSide = 0.14f, CereEdge = 0.17f, Nostril = new Vector2(0.09f, 0.66f), NostrilLen = 0.10f, NostrilWid = 0.04f, NostrilSlant = 55f,
                FeatherLen = RaptorLen(0.25f, 1.55f, 0.22f), FeatherAspect = p => F.Lerp(0.18f, 0.28f, F.Smooth(-1.4f, 0.3f, p.Z)), FeatherLift = p => 0.13f + 0.12f * F.Smooth(-0.8f, -2.2f, p.Z), Flow = RaptorFlow,
                ColorAt = (pl, q) =>
                {
                    float n = F.Hash((int)(q.X * 6 + 90), (int)(q.Y * 6 + 90), (int)(q.Z * 3 + 90));
                    float gold = F.Smooth(-0.1f, -1.5f, q.Z + 0.45f * F.Smooth(0.2f, -0.9f, q.Y)) * F.Smooth(-1.5f, -0.7f, q.Y);
                    return F.Mul(F.Mix(pl["head"], pl["nape"], F.Clamp01(gold * (0.75f + 0.5f * n))), 0.85f + 0.3f * n);
                },
            };
            return s;
        }

        // ------------------------------------------------------------------ phoenix

        /// <summary>
        /// Phoenix: a fantasy bird on believable anatomy. Slim, long-necked eagle with a narrow fine bill, swept-back crest and flame-coloured plumage that
        /// lightens towards every feather tip. Glow, flames and tail streamers come from BirdExtras.
        /// </summary>
        public static BirdSpec Phoenix()
        {
            var s = new BirdSpec { Id = "phoenix", Name = "Phoenix", Playable = true, FlapHz = 2.4f, GlideTendency = 0.75f, Gait = GaitStyle.Walk, StrideLength = 0.14f };
            s.BodyLen = 0.40f; s.BodyW = 0.098f; s.BodyTop = 0.088f; s.BodyBot = 0.092f; s.BodySuper = 2.1f; s.Posture = 34f * F.Deg; s.PerchPitch = 16f * F.Deg;
            s.NeckBase = new Vector3(0, 0.030f, 0.135f); s.NeckEnd = new Vector3(0, 0.120f, 0.085f); s.NeckBend = new Vector3(0, 0.040f, 0.075f);
            s.Iris = C(0xFFC23A);
            s.HalfSpan = 0.95f; s.ArmFrac = 0.44f; s.Chord = 0.40f; s.PrimaryLen = 0.54f; s.Fingers = 0.8f; s.TipRound = 0.35f; s.Primaries = 10; s.Secondaries = 15; s.FeatherSoft = 0.03f;
            s.ShoulderX = 0.66f; s.ShoulderY = 0.50f; s.ShoulderZ = 0.24f;
            s.TailCount = 12; s.TailLen = 0.40f; s.TailW = 0.045f; s.TailSpread = 30f * F.Deg; s.TailShape = 0.5f; s.TailDroop = 6f * F.Deg;
            s.HipHeight = 0.235f; s.HipX = 0.5f; s.HipY = -0.33f; s.HipZ = -0.06f; s.Tibia = 0.16f; s.Tarsus = 0.115f; s.LegR = 0.0088f; s.ThighR = 0.045f; s.ToeLen = 0.062f; s.ClawLen = 0.030f; s.TalonThick = 1f; s.FeatheredTarsus = 0.3f;
            s.TuckY = -0.02f; s.TuckZ = 1.5f; s.TuckToes = 2.3f;
            var p = s.Palette;
            p.Set("back", 0x6E130C).Set("rump", 0x8F240C).Set("belly", 0x8E2A0A).Set("breast", 0xA83E0A).Set("head", 0x8F220A).Set("crown", 0x6A110B).Set("face", 0xC4600F).Set("throat", 0xB8530E).Set("nape", 0x7A180B)
             .Set("covert", 0x7E1C0B).Set("secondary", 0x70160A).Set("primary", 0x560E08).Set("primary_covert", 0x661409).Set("tertial", 0x82200B).Set("tail", 0x781A09).Set("tail_tip", 0xF0A22A).Set("flame", 0xE98A1E)
             .Set("beak", 0x4A2E22).Set("beak_tip", 0x1E1410).Set("cere", 0xD98A26).Set("legs", 0x7A3A1C).Set("claw", 0x20140F).Set("thigh", 0x85280B).Set("underwing", 0xE08A22).Set("undertail", 0xD8701A);
            s.PrimarySlots = new[] { "back", "covert", "secondary", "primary", "tertial", "tail" }; s.SecondarySlots = new[] { "head", "belly", "breast", "throat", "nape" };
            s.BodyColor = (pl, t, up, side, pos) => BirdSpec.DefaultBody(pl, t, up, side, pos);
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["breast"], pl["throat"], t), F.Mix(pl["back"], pl["nape"], t), F.Smooth(-0.3f, 0.4f, up));
            s.FeatherColor = (pl, f, u, sv) =>
            {
                var c = BirdSpec.DefaultFeather(pl, f, u, sv);
                if (f.Group == FeatherGroup.Tail) c = F.Mix(pl["tail"], pl["back"], f.Frac * 0.4f);
                return F.Mix(c, pl["flame"], F.Smooth(0.62f, 1f, u) * (f.Group == FeatherGroup.Tail ? 0.9f : 0.62f)); // embers along the edges
            };
            s.BeakTipFrom = 0.4f; s.BeakGape = 24f * F.Deg;
            s.HeadLen = 0.096f; s.HeadW = 0.029f; s.HeadTop = 0.028f; s.HeadBot = 0.028f; s.HeadCenter = new Vector3(0, 0.010f, 0.022f); s.NeckR0 = 0.062f; s.NeckR1 = 0.034f; s.BeakLen = 0.042f; s.BeakW = 0.017f; s.BeakH = 0.022f; s.BeakHook = 0.5f; s.Beak = BeakStyle.Hooked;
            s.CrestCount = 5; s.CrestLen = 0.11f; s.CrestAngle = 30f * F.Deg;
            var b = s.Body = Hull(0.098f, 0.088f, 0.092f, 0.6f, 0.35f, 0.018f);
            b.NeckRadius = new ProfileCurve(0, 0.064f, 0.35f, 0.047f, 0.7f, 0.036f, 0.9f, 0.031f, 1f, 0.025f); b.NeckOval = 1.08f;
            b.BreastFeather = 0.036f; b.BellyFeather = 0.044f; b.BackFeather = 0.044f; b.TailCovert = 0.10f; b.FeatherAspect = 0.5f; b.Lift = 0.13f;
            b.HackleHead = 0.030f; b.HackleBase = 0.070f; b.HackleAspect = 0.18f; b.HackleLift = 0.20f; b.HackleEnd = 0.12f; b.EdgeLight = 0f; b.UpperTailCovert = "rump"; b.UnderTailCovert = "undertail"; b.ThighFeather = 0.055f; b.FoldedSecondary = 82f; b.ClawCurve = 110f;
            b.Mark = (ref CardStyle st, float t, float up, float rnd) => { st.Edge = F.Mix(st.Tip, s.Palette["flame"], 0.15f + 0.55f * rnd * rnd); st.Edge.W = 1; };
            s.Head = new BirdHeadProfile
            {
                Scale = 0.0215f, NeckJoint = new Vector2(-1.7f, -0.9f), ZBack = -3.1f, ZBill = 1.25f,
                Crown = new ProfileCurve(-3.1f, -0.5f, -2.8f, 0.15f, -2.1f, 0.72f, -1.3f, 0.96f, -0.5f, 0.98f, 0.2f, 0.84f, 0.7f, 0.60f, 1.0f, 0.38f, 1.25f, 0.18f),
                Throat = new ProfileCurve(-3.1f, -0.8f, -2.8f, -1.35f, -2.1f, -1.72f, -1.2f, -1.74f, -0.4f, -1.52f, 0.3f, -1.26f, 0.85f, -1.06f, 1.25f, -0.94f),
                HalfWidth = new ProfileCurve(-3.1f, 0.05f, -2.8f, 0.70f, -2.1f, 1.15f, -1.2f, 1.32f, -0.5f, 1.24f, 0f, 1.10f, 0.5f, 0.82f, 0.95f, 0.54f, 1.25f, 0.38f),
                WidestY = new ProfileCurve(-3.1f, -0.6f, 0f, -0.5f, 1.25f, -0.4f), SquareTop = new ProfileCurve(-3f, 2f, 0f, 2.4f, 1.2f, 2.1f),
                BrowY = new ProfileCurve(-3.1f, 0.1f, -1.2f, 0.30f, -0.4f, 0.32f, 0.2f, 0.24f, 0.7f, 0.18f, 1.25f, 0.05f), BrowOut = new ProfileCurve(-1.8f, 0f, -0.7f, 0.12f, 0.15f, 0.17f, 0.7f, 0.10f, 1.15f, 0f),
                MouthY = new ProfileCurve(-3.1f, -0.95f, -0.3f, -0.80f, 0.2f, -0.70f, 1.25f, -0.70f), GapeZ = -0.05f, LipBack = 0.024f, LipFront = 0.04f, LipOut = 0.022f,
                OrbitDepth = 0.34f, LoreDepth = 0.14f, CheekOut = 0.04f, BareLores = true, LoreBristles = 0.75f, LoreColor = C(0x7A3412), LoreColorEye = C(0x3A150A),
                EyeX = 0.98f, IrisR = 0.24f, EyeballR = 0.37f, EyeForward = 30f, EyeDown = 2f, LidOpen = 0.95f, UpperLid = 0.60f, LidSlant = 0.34f, LowerLid = 0.88f, LidColor = C(0xB8641C), LidEdgeColor = C(0x1C0E08),
                CulmenZ = new ProfileCurve(false, 0, 1.15f, 0.2f, 1.58f, 0.4f, 1.98f, 0.62f, 2.36f, 0.82f, 2.58f, 0.93f, 2.54f, 1f, 2.42f), CulmenY = new ProfileCurve(false, 0, 0.21f, 0.2f, 0.16f, 0.4f, 0.02f, 0.62f, -0.28f, 0.82f, -0.72f, 0.93f, -1.08f, 1f, -1.36f),
                TomiumZ = new ProfileCurve(0, 1.10f, 0.4f, 1.78f, 0.62f, 2.08f, 0.82f, 2.26f, 0.93f, 2.32f, 1f, 2.40f), TomiumY = new ProfileCurve(0, -0.70f, 0.4f, -0.73f, 0.62f, -0.78f, 0.82f, -0.94f, 0.93f, -1.15f, 1f, -1.35f),
                BillWidth = new ProfileCurve(0, 0.38f, 0.35f, 0.30f, 0.6f, 0.21f, 0.85f, 0.12f, 1f, 0.012f), BillSquare = 1.9f,
                LowerTopZ = new ProfileCurve(0, 1.05f, 1f, 2.22f), LowerTopY = new ProfileCurve(0, -0.69f, 0.7f, -0.74f, 1f, -0.84f), LowerBottomY = new ProfileCurve(0, -0.92f, 0.6f, -0.97f, 0.9f, -0.97f, 1f, -0.91f), LowerWidth = new ProfileCurve(0, 0.37f, 0.5f, 0.25f, 0.85f, 0.14f, 1f, 0.03f),
                CereTop = 0.20f, CereSide = 0.12f, CereEdge = 0.14f, Nostril = new Vector2(0.09f, 0.66f), NostrilLen = 0.10f, NostrilWid = 0.035f, NostrilSlant = 30f,
                FeatherLen = RaptorLen(0.26f, 1.5f, 0.24f), FeatherAspect = p => 0.22f, FeatherLift = p => 0.14f + 0.16f * F.Smooth(-0.8f, -2.2f, p.Z), Flow = RaptorFlow,
                ColorAt = (pl, q) => F.Mix(F.Mix(pl["face"], pl["head"], F.Smooth(-0.9f, 0.1f, q.Y)), pl["crown"], F.Smooth(0.4f, 0.8f, q.Y)),
                Tufts = new[]
                {
                    new BirdTuft { From = new Vector2(0.55f, 0f), To = new Vector2(-1.9f, 0f), Mirror = false, Count = 9, LenFrom = 1.1f, LenTo = 3.2f, Aspect = 0.17f, Taper = 0.3f, Dir = new Vector3(0, 0.62f, -1f), Bend = new Vector3(0, 0.22f, 0.05f), Spread = 0.10f, BaseSlot = "crown", TipSlot = "flame" },
                    new BirdTuft { From = new Vector2(0.2f, 22f), To = new Vector2(-1.7f, 34f), Count = 5, LenFrom = 0.9f, LenTo = 2.4f, Aspect = 0.16f, Taper = 0.3f, Dir = new Vector3(0.16f, 0.45f, -1f), Bend = new Vector3(0, 0.15f, 0), Spread = 0.12f, BaseSlot = "crown", TipSlot = "flame" },
                },
            };
            return s;
        }
    }
}
