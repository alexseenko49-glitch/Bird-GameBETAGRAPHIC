using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// Species built with the realistic builder. Each one: a BirdSpec (size, wings, legs, palette, colour functions) plus its own
    /// BirdHeadProfile and BirdBodyProfile, in a file of its own. Register it in BirdCatalog.Factories.
    /// </summary>
    public static partial class SpeciesModels
    {
        static Vector4 C(uint hex) { return F.Rgb(hex); }

        /// <summary>
        /// Bald eagle (Haliaeetus leucocephalus), adult: 0.85 m long, 2.1 m span. Long low skull whose forehead runs almost straight into a
        /// massive deep yellow bill; bony brow over a pale, forward-looking eye; loose white hackles over dark brown, pale-edged plumage.
        /// Head units: 100 px of a side-view photograph, eye at the origin.
        /// </summary>
        public static BirdSpec BaldEagle()
        {
            var s = new BirdSpec { Id = "eagle", Name = "Eagle", Playable = true, FlapHz = 2.1f, GlideTendency = 0.85f, Gait = GaitStyle.Walk, StrideLength = 0.16f };
            // body: deep chest, broad back; upright when perched
            s.BodyLen = 0.47f; s.BodyW = 0.135f; s.BodyTop = 0.115f; s.BodyBot = 0.14f; s.BodySuper = 2.15f; s.PerchPitch = 14f * F.Deg; s.Posture = 36f * F.Deg;
            s.NeckBase = new Vector3(0, 0.035f, 0.155f); s.NeckEnd = new Vector3(0, 0.055f, 0.105f); s.NeckBend = new Vector3(0, 0.022f, 0.06f);
            s.Iris = C(0xE6DDA6);
            // wings: long, broad, "plank" shape with seven deep fingers
            s.HalfSpan = 1.03f; s.ArmFrac = 0.48f; s.Chord = 0.48f; s.PrimaryLen = 0.54f; s.Fingers = 0.95f; s.TipRound = 0.55f; s.Primaries = 10; s.Secondaries = 16;
            s.ShoulderX = 0.66f; s.ShoulderY = 0.50f; s.ShoulderZ = 0.24f;
            s.TailCount = 12; s.TailLen = 0.30f; s.TailW = 0.062f; s.TailSpread = 30f * F.Deg; s.TailShape = 0.14f; s.TailDroop = 1f * F.Deg;
            // legs: big feathered thighs, short bare tarsus, heavy feet
            s.HipHeight = 0.235f; s.HipX = 0.52f; s.HipY = -0.35f; s.HipZ = -0.07f; s.Tibia = 0.165f; s.Tarsus = 0.105f; s.LegR = 0.0125f; s.ThighR = 0.056f; s.ToeLen = 0.080f; s.ClawLen = 0.036f; s.TalonThick = 1.05f; s.FeatheredTarsus = 0.45f;
            s.TuckY = -0.02f; s.TuckZ = 1.5f; s.TuckToes = 2.3f; // feet stretched back under the tail in flight

            var p = s.Palette;
            p.Set("back", 0x221A15).Set("belly", 0x1E1713).Set("head", 0xF3F0E9).Set("covert", 0x211914).Set("secondary", 0x1F1814).Set("tertial", 0x241B16).Set("primary", 0x171412).Set("primary_covert", 0x1E1713)
             .Set("tail", 0xF1EEE6).Set("undertail", 0xEAE6DC).Set("rump", 0x221A15).Set("beak", 0xE9950F).Set("beak_tip", 0xDB9A38).Set("cere", 0xE8A316)
             .Set("legs", 0xE9B02C).Set("claw", 0x1B1816).Set("thigh", 0x1E1612).Set("underwing", 0x221A15);
            s.PrimarySlots = new[] { "back", "belly", "covert", "secondary", "thigh", "tertial" };
            s.SecondarySlots = new[] { "head", "tail" };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["back"], pl["head"], F.Smooth(0.10f, 0.20f, t));
            s.HeadColor = (pl, n, up) => pl["head"];
            s.BeakTipFrom = 0.75f; s.BeakGape = 24f * F.Deg;

            // proportions used by the distant model and by gameplay framing
            s.HeadLen = 0.115f; s.HeadW = 0.037f; s.HeadTop = 0.036f; s.HeadBot = 0.036f; s.HeadCenter = new Vector3(0, 0.012f, 0.022f); s.HeadFrontTaper = 0.6f; s.NeckR0 = 0.08f; s.NeckR1 = 0.042f;
            s.EyeR = 0.0085f; s.Beak = BeakStyle.Hooked; s.BeakLen = 0.05f; s.BeakW = 0.026f; s.BeakH = 0.032f; s.BeakHook = 0.55f; s.BeakT = 0.85f;

            s.Head = BaldEagleHead(); s.Body = BaldEagleBody();
            return s;
        }

        static BirdBodyProfile BaldEagleBody()
        {
            return new BirdBodyProfile
            {
                HalfWidth = new ProfileCurve(0, 0.012f, 0.06f, 0.036f, 0.2f, 0.076f, 0.4f, 0.104f, 0.62f, 0.125f, 0.78f, 0.122f, 0.9f, 0.092f, 0.97f, 0.05f, 1f, 0.004f),
                Top = new ProfileCurve(0, 0.006f, 0.06f, 0.015f, 0.2f, 0.047f, 0.4f, 0.086f, 0.62f, 0.108f, 0.78f, 0.108f, 0.9f, 0.082f, 0.97f, 0.045f, 1f, 0.004f),
                Bottom = new ProfileCurve(0, 0.010f, 0.06f, 0.024f, 0.2f, 0.050f, 0.4f, 0.076f, 0.62f, 0.102f, 0.78f, 0.108f, 0.9f, 0.082f, 0.97f, 0.045f, 1f, 0.004f),
                Axis = new ProfileCurve(0, 0.022f, 0.4f, 0.004f, 1f, 0.006f),
                NeckRadius = new ProfileCurve(0, 0.084f, 0.35f, 0.069f, 0.7f, 0.055f, 0.88f, 0.046f, 1f, 0.035f),
                NeckOval = 1.08f,
                BreastFeather = 0.035f, BellyFeather = 0.044f, BackFeather = 0.043f, TailCovert = 0.10f, FeatherAspect = 0.66f, Lift = 0.10f,
                HackleHead = 0.034f, HackleBase = 0.072f, HackleAspect = 0.20f, HackleLift = 0.20f, HackleEnd = 0.24f,
                EdgeLight = 0.65f, UpperTailCovert = "tail", UnderTailCovert = "undertail", ThighFeather = 0.055f, FoldedSecondary = 83f, ClawCurve = 115f,
            };
        }

        static BirdHeadProfile BaldEagleHead()
        {
            return new BirdHeadProfile
            {
                Scale = 0.0235f, NeckJoint = new Vector2(-1.75f, -0.75f), ZBack = -3.3f, ZBill = 1.6f,
                // side view: flat crown, forehead almost in line with the culmen; heavy loose throat
                Crown = new ProfileCurve(-3.3f, -0.55f, -3.0f, 0.15f, -2.5f, 0.68f, -1.9f, 0.96f, -1.2f, 1.07f, -0.5f, 1.09f, 0.1f, 1.03f, 0.6f, 0.90f, 1.0f, 0.73f, 1.3f, 0.53f, 1.6f, 0.27f),
                Throat = new ProfileCurve(-3.3f, -0.85f, -3.0f, -1.45f, -2.4f, -1.90f, -1.6f, -1.94f, -0.8f, -1.78f, 0f, -1.56f, 0.6f, -1.40f, 1.2f, -1.27f, 1.6f, -1.19f),
                // top view: wide behind the eyes, narrowing to the bill
                HalfWidth = new ProfileCurve(-3.3f, 0.05f, -3.0f, 0.75f, -2.5f, 1.20f, -1.9f, 1.46f, -1.2f, 1.54f, -0.5f, 1.45f, 0f, 1.30f, 0.5f, 1.07f, 1.0f, 0.83f, 1.3f, 0.69f, 1.6f, 0.57f),
                WidestY = new ProfileCurve(-3.3f, -0.7f, -2f, -0.5f, -1f, -0.6f, 0f, -0.65f, 1f, -0.72f, 1.6f, -0.74f),
                SquareTop = new ProfileCurve(-3.3f, 2f, -1.4f, 2.7f, 0.2f, 3.1f, 1f, 2.6f, 1.6f, 2.1f),
                BrowY = new ProfileCurve(-3.3f, 0.0f, -1.2f, 0.18f, -0.6f, 0.20f, -0.1f, 0.21f, 0.3f, 0.16f, 0.8f, 0.10f, 1.2f, 0.12f, 1.6f, 0.14f),
                BrowOut = new ProfileCurve(-2.4f, 0f, -1.3f, 0.05f, -0.7f, 0.11f, -0.2f, 0.17f, 0.25f, 0.21f, 0.7f, 0.18f, 1.2f, 0.07f, 1.6f, 0f),
                MouthY = new ProfileCurve(-3.3f, -1.1f, -1f, -1.05f, -0.22f, -0.87f, 0.0f, -0.80f, 0.4f, -0.75f, 0.9f, -0.78f, 1.6f, -0.91f),
                GapeZ = -0.18f, LipBack = 0.024f, LipFront = 0.045f, LipOut = 0.026f,
                OrbitDepth = 0.42f, LoreDepth = 0.25f, CheekOut = 0.10f,
                BareLores = true, LoreColor = C(0xB8963F), LoreColorEye = C(0x7F7559),
                EyeX = 1.12f, IrisR = 0.235f, EyeballR = 0.36f, EyeForward = 31f, EyeDown = 3f,
                LidOpen = 0.93f, UpperLid = 0.50f, LidSlant = 0.36f, LowerLid = 0.86f, LidColor = C(0xA98A45), LidEdgeColor = C(0x2A2018),
                CulmenZ = new ProfileCurve(false, 0, 1.50f, 0.15f, 1.90f, 0.30f, 2.24f, 0.50f, 2.63f, 0.70f, 2.94f, 0.85f, 3.06f, 0.93f, 3.01f, 1f, 2.88f),
                CulmenY = new ProfileCurve(false, 0, 0.30f, 0.15f, 0.27f, 0.30f, 0.16f, 0.50f, -0.12f, 0.70f, -0.53f, 0.85f, -1.02f, 0.93f, -1.42f, 1f, -1.86f),
                TomiumZ = new ProfileCurve(0, 1.45f, 0.15f, 1.72f, 0.30f, 1.99f, 0.50f, 2.32f, 0.70f, 2.57f, 0.85f, 2.68f, 0.93f, 2.735f, 1f, 2.86f),
                TomiumY = new ProfileCurve(0, -0.89f, 0.15f, -0.94f, 0.30f, -0.97f, 0.50f, -1.03f, 0.70f, -1.15f, 0.85f, -1.36f, 0.93f, -1.58f, 1f, -1.85f),
                BillWidth = new ProfileCurve(0, 0.575f, 0.15f, 0.53f, 0.30f, 0.46f, 0.50f, 0.36f, 0.70f, 0.275f, 0.85f, 0.195f, 0.93f, 0.135f, 1f, 0.02f),
                BillSquare = 1.95f,
                LowerTopZ = new ProfileCurve(0, 1.35f, 1f, 2.62f),
                LowerTopY = new ProfileCurve(0, -0.90f, 0.4f, -0.95f, 0.75f, -1.02f, 1f, -1.16f),
                LowerBottomY = new ProfileCurve(0, -1.20f, 0.4f, -1.24f, 0.7f, -1.31f, 0.9f, -1.31f, 1f, -1.20f),
                LowerWidth = new ProfileCurve(0, 0.56f, 0.3f, 0.48f, 0.6f, 0.35f, 0.85f, 0.20f, 1f, 0.05f),
                CereTop = 0.20f, CereSide = 0.085f, CereEdge = 0.13f,
                Nostril = new Vector2(0.075f, 0.66f), NostrilLen = 0.115f, NostrilWid = 0.05f, NostrilSlant = 38f,
                FeatherLen = p =>
                {
                    float back = F.Smooth(1.5f, -2.4f, p.Z);
                    float len = F.Lerp(0.25f, 1.55f, F.Pow(back, 1.1f));
                    float face = F.Smooth(0.55f, 0.15f, p.Y) * F.Smooth(-1.1f, -0.2f, p.Y) * F.Smooth(-1.1f, -0.1f, p.Z); // short velvet around the eye
                    float eye = F.Exp(-(p.Y * p.Y + p.Z * p.Z) / 0.32f) * F.Smooth(0.5f, 0.2f, p.Y);
                    len = F.Lerp(len, 0.22f, eye);
                    float throat = F.Smooth(-0.95f, -1.4f, p.Y) * F.Smooth(-2.3f, -1.2f, p.Z);
                    float drape = F.Smooth(-0.8f, -2.0f, p.Z) * F.Smooth(0.8f, 0.0f, p.Y); // cheek and ear feathers fall over the neck
                    return len * (1f + 0.35f * drape) * (1f - 0.4f * face) * (1f + 0.95f * throat);
                },
                FeatherAspect = p => F.Lerp(0.20f, 0.31f, F.Smooth(-0.6f, 0.4f, p.Y)),
                FeatherLift = p => 0.15f + 0.22f * F.Smooth(-1.0f, -1.5f, p.Y) + 0.12f * F.Smooth(0.5f, 1.1f, p.Y) + 0.05f * F.Smooth(-0.9f, -2.2f, p.Z),
                Flow = p =>
                {
                    float down = F.Lerp(0.04f, 0.62f, F.Smooth(0.7f, -0.7f, p.Y)) + 1.6f * F.Smooth(-0.9f, -1.5f, p.Y);
                    return new Vector3(0, -down, -1f);
                },
                Tint = p =>
                {
                    // grey, slightly soiled ear coverts behind the eye; everything else clean white
                    float g = F.Exp(-((p.Z + 0.9f) * (p.Z + 0.9f) / 0.7f + (p.Y + 0.25f) * (p.Y + 0.25f) / 0.22f)) * 0.22f;
                    float lore = F.Smooth(0.2f, 0.9f, p.Z) * F.Smooth(0.25f, -0.05f, p.Y) * 0.25f;
                    float k = 1f - Math.Max(g, lore);
                    return new Vector4(k, k * F.Lerp(1f, 0.975f, g * 4f), k * F.Lerp(1f, 0.93f, g * 4f), 1);
                },
            };
        }
    }
}
