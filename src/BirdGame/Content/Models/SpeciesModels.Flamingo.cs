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
        /// Flamingo, about 1.25 m, in the saturated coral of the Caribbean flamingo (Phoenicopterus ruber): small oval body on stilts, neck as long as the legs in a slim S, tiny head
        /// that is mostly bill: a deep, trough-like lower mandible under a thin lid, both sharply bent down in the middle and black beyond the bend.
        /// Head units: 100 px of a side portrait turned 25 degrees nose down, eye at the origin.
        /// </summary>
        public static BirdSpec CaribbeanFlamingo()
        {
            var s = new BirdSpec { Id = "flamingo", Name = "Flamingo", Playable = true, FlapHz = 3f, GlideTendency = 0.45f, Gait = GaitStyle.Walk, StrideLength = 0.32f };
            s.BodyLen = 0.40f; s.BodyW = 0.095f; s.BodyTop = 0.10f; s.BodyBot = 0.105f; s.BodySuper = 2.05f; s.Posture = 14f * F.Deg;
            NeckPath(s, new Vector2(0.115f, -0.030f), new Vector2(0.385f, 0.010f), new Vector2(0.020f, 0.26f), new Vector2(0.150f, 0.375f));
            s.FlyNeck = 0.95f;
            s.FlyNeckPath = new[] { new Vector3(0, 0.012f, 0.170f), new Vector3(0, 0.020f, 0.330f), new Vector3(0, 0.055f, 0.490f) };
            s.Iris = L(0xF0D44A);
            s.HalfSpan = 0.75f; s.ArmFrac = 0.48f; s.Chord = 0.21f; s.PrimaryLen = 0.29f; s.TipRound = 0.45f; s.Fingers = 0.25f; s.Secondaries = 14; s.Primaries = 10;
            s.ShoulderX = 0.62f; s.ShoulderY = 0.35f; s.ShoulderZ = 0.20f;
            s.TailCount = 12; s.TailLen = 0.10f; s.TailW = 0.036f; s.TailSpread = 26f * F.Deg; s.TailShape = 0.2f; s.TailDroop = 6f * F.Deg;
            s.HipHeight = 0.655f; s.HipX = 0.40f; s.HipY = -0.45f; s.HipZ = 0.0f; s.Tibia = 0.355f; s.Tarsus = 0.325f; s.LegR = 0.0070f; s.ThighR = 0.026f; s.ToeLen = 0.078f; s.ClawLen = 0.008f; s.TalonThick = 0.85f; s.Toes = ToeLayout.Webbed;
            s.TuckY = 0.05f; s.TuckZ = 1.88f; s.TuckToes = 2.6f;

            var p = s.Palette;
            p.Set("back", L(0xEE8F94)).Set("belly", L(0xF09FA4)).Set("breast", L(0xEE8B92)).Set("head", L(0xEF858A)).Set("neck", L(0xEB7A82)).Set("rump", L(0xEE8F94)).Set("undertail", L(0xF2ABAE)).Set("tail", L(0xF0969B))
             .Set("covert", L(0xE86C78)).Set("crimson", L(0xDC4253)).Set("tertial", L(0xF09BA0)).Set("secondary", L(0x141113)).Set("primary", L(0x100E10)).Set("primary_covert", L(0xDC4253)).Set("underwing", L(0xD84A58))
             .Set("beak", L(0xEC93A6)).Set("beak_lower", L(0xEC93A6)).Set("beak_tip", L(0x121013)).Set("cere", L(0xEFA5B2)).Set("legs", L(0xE2808A)).Set("thigh", L(0xEE9399)).Set("claw", L(0x4A3238));
            s.PrimarySlots = new[] { "back", "belly", "breast", "head", "neck", "rump", "undertail", "tail", "tertial", "covert", "thigh" };
            s.SecondarySlots = new[] { "crimson", "underwing", "primary_covert" };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["breast"], F.Mix(pl["neck"], pl["head"], F.Smooth(0.6f, 1f, t)), F.Smooth(0f, 0.3f, t));
            s.HeadColor = (pl, n, up) => pl["head"];
            s.FeatherColor = (pl, f, u, sv) =>
            {
                switch (f.Group)
                {
                    case FeatherGroup.Primary: return pl["primary"];
                    case FeatherGroup.Secondary: return f.Frac < 0.45f ? pl["tertial"] : pl["primary"];
                    case FeatherGroup.PrimaryCovert: return pl["crimson"];
                    case FeatherGroup.GreaterCovert: return F.Mix(pl["crimson"], pl["covert"], 0.25f + 0.65f * F.Smooth(0.2f, 0.7f, u));
                    case FeatherGroup.MedianCovert: return F.Mix(pl["crimson"], pl["tertial"], 0.45f + 0.55f * F.Smooth(0.0f, 0.3f, u));
                    case FeatherGroup.Tertial: return pl["tertial"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.BeakGape = 12f * F.Deg; s.BeakTipFrom = 0.45f; s.Beak = BeakStyle.Hooked; s.BeakHook = 0.42f;
            s.Head = FlamingoHead();
            s.Body = new BirdBodyProfile
            {
                HalfWidth = new ProfileCurve(0, 0.010f, 0.08f, 0.030f, 0.25f, 0.062f, 0.45f, 0.086f, 0.65f, 0.094f, 0.82f, 0.084f, 0.93f, 0.058f, 1f, 0.004f),
                Top = new ProfileCurve(0, 0.010f, 0.08f, 0.026f, 0.25f, 0.060f, 0.45f, 0.088f, 0.65f, 0.098f, 0.82f, 0.086f, 0.93f, 0.056f, 1f, 0.004f),
                Bottom = new ProfileCurve(0, 0.008f, 0.08f, 0.026f, 0.25f, 0.062f, 0.45f, 0.092f, 0.65f, 0.104f, 0.82f, 0.094f, 0.93f, 0.062f, 1f, 0.004f),
                Axis = new ProfileCurve(0, 0.020f, 0.5f, 0.004f, 1f, -0.010f),
                NeckRadius = new ProfileCurve(0, 0.048f, 0.12f, 0.034f, 0.3f, 0.0245f, 0.6f, 0.0195f, 0.9f, 0.0175f, 1f, 0.016f), NeckOval = 1.10f,
                BreastFeather = 0.034f, BellyFeather = 0.042f, BackFeather = 0.046f, TailCovert = 0.07f, FeatherAspect = 0.55f, Lift = 0.07f,
                HackleHead = 0.021f, HackleBase = 0.040f, HackleAspect = 0.42f, HackleLift = 0.05f, HackleEnd = 0.05f,
                EdgeLight = 0.12f, ThighFeather = 0.030f, ThighEnd = 0.28f, FoldedSecondary = 74f, ClawCurve = 30f,
            };
            s.Finish = (m, pl, q) => { if (q == null) return; SkinEdge(m, 0.2f); BodyRows(m, pl, q, 0.99f, 0.95f, 0.028f, 0.6f, null, 92); NapeRows(m, pl, q, 0.55f, 0.32f); Cloak(m, q, 0.80f, 0.24f, 0.17f, 0.095f, 0.034f, 0.75f, (t, v, u, r) => F.Mul(F.Mix(pl["back"], pl["covert"], 0.45f * v * r), F.Lerp(0.88f, 1.02f, u))); Pupil(m, 0.30f); };
            DeriveFar(s);
            return s;
        }

        static BirdHeadProfile FlamingoHead()
        {
            // the horn starts at the white skin; everything beyond the bend is black
            Func<float, Vector4> horn = u => F.Mix(F.Mix(L(0xF3C6CB), L(0xEC8CA2), F.Smooth(0f, 0.18f, u)), L(0x131114), F.Smooth(0.52f, 0.56f, u));
            var h = new BirdHeadProfile
            {
                Scale = 0.0268f, NeckJoint = new Vector2(-1.15f, -0.85f), ZBack = -2.15f, ZBill = 1.42f,
                Crown = new ProfileCurve(-2.15f, -0.45f, -2.0f, -0.05f, -1.65f, 0.36f, -1.19f, 0.66f, -0.54f, 0.76f, -0.03f, 0.70f, 0.5f, 0.56f, 0.98f, 0.50f, 1.42f, 0.50f),
                Throat = new ProfileCurve(-2.15f, -0.75f, -2.0f, -1.30f, -1.5f, -1.72f, -0.9f, -1.80f, -0.3f, -1.66f, 0.3f, -1.45f, 0.9f, -1.22f, 1.42f, -1.08f),
                HalfWidth = new ProfileCurve(-2.15f, 0.05f, -2.0f, 0.42f, -1.5f, 0.68f, -0.8f, 0.78f, 0f, 0.72f, 0.5f, 0.60f, 1.0f, 0.51f, 1.42f, 0.47f),
                WidestY = new ProfileCurve(-2.15f, -0.6f, -1f, -0.55f, 0f, -0.40f, 1.42f, -0.35f),
                BrowY = new ProfileCurve(-2.2f, 0.28f, 1.5f, 0.28f), BrowOut = new ProfileCurve(-1.2f, 0f, -0.3f, 0.02f, 0.4f, 0.02f, 1.0f, 0f),
                MouthY = new ProfileCurve(-2.2f, -0.6f, 0.5f, -0.42f, 0.95f, -0.32f, 1.42f, -0.20f),
                GapeZ = 0.95f, LipBack = 0f, OrbitDepth = 0.06f, LoreDepth = 0.05f, CheekOut = 0.05f,
                IrisR = 0.155f, EyeballR = 0.30f, EyeForward = 16f, EyeDown = 0f, LidOpen = 1.10f, UpperLid = 1.02f, LidSlant = 0f, LowerLid = 1.05f,
                LidColor = L(0xF0B9C2), LidEdgeColor = L(0xC98A93), LoreColorEye = L(0xF3D3D2), LoreColor = L(0xF0B4BE),
                BareSkin = p => p.Z > 0.44f + 0.22f * (F.Hash((int)(p.Y * 40 + 900), (int)(p.Z * 40 + 900)) - 0.5f) + 0.85f * F.Smooth(-0.3f, -1.1f, p.Y) + 0.35f * F.Smooth(0.2f, 0.5f, p.Y),
                BareColor = p => F.Mix(L(0xF7E8E2), L(0xF4CFC8), F.Smooth(0.75f, 1.45f, p.Z)),
                CulmenZ = new ProfileCurve(false, 0, 1.36f, 0.09f, 1.80f, 0.26f, 2.62f, 0.36f, 3.07f, 0.48f, 3.49f, 0.66f, 3.94f, 0.81f, 4.25f, 0.92f, 4.36f, 1f, 4.30f),
                CulmenY = new ProfileCurve(false, 0, 0.51f, 0.09f, 0.50f, 0.26f, 0.35f, 0.36f, 0.16f, 0.48f, -0.27f, 0.66f, -0.98f, 0.81f, -1.64f, 0.92f, -2.13f, 1f, -2.50f),
                TomiumZ = new ProfileCurve(0, 1.36f, 0.09f, 1.72f, 0.26f, 2.38f, 0.36f, 2.82f, 0.48f, 3.24f, 0.66f, 3.68f, 0.81f, 3.98f, 0.92f, 4.14f, 1f, 4.24f),
                TomiumY = new ProfileCurve(false, 0, -0.20f, 0.09f, -0.09f, 0.26f, -0.03f, 0.36f, -0.12f, 0.48f, -0.46f, 0.66f, -1.10f, 0.81f, -1.72f, 0.92f, -2.18f, 1f, -2.50f),
                BillWidth = new ProfileCurve(0, 0.53f, 0.09f, 0.45f, 0.26f, 0.33f, 0.36f, 0.31f, 0.48f, 0.31f, 0.66f, 0.28f, 0.81f, 0.225f, 0.92f, 0.15f, 1f, 0.02f), BillSquare = 2.3f,
                LowerTopZ = new ProfileCurve(0, 1.28f, 0.2f, 1.95f, 0.4f, 2.62f, 0.55f, 3.10f, 0.7f, 3.50f, 0.85f, 3.86f, 1f, 4.16f),
                LowerTopY = new ProfileCurve(false, 0, -0.18f, 0.2f, -0.03f, 0.4f, 0.0f, 0.55f, -0.27f, 0.7f, -0.77f, 0.85f, -1.42f, 1f, -2.22f),
                LowerBottomY = new ProfileCurve(false, 0, -1.10f, 0.12f, -1.26f, 0.25f, -1.32f, 0.4f, -1.33f, 0.55f, -1.55f, 0.7f, -1.88f, 0.85f, -2.22f, 1f, -2.46f),
                LowerWidth = new ProfileCurve(0, 0.50f, 0.2f, 0.45f, 0.4f, 0.40f, 0.55f, 0.36f, 0.7f, 0.30f, 0.85f, 0.21f, 1f, 0.05f),
                BillColor = (u, d) => horn(u), LowerColor = (u, d) => horn(u * 0.98f),
                Nostril = new Vector2(0.13f, 0.35f), NostrilLen = 0.20f, NostrilWid = 0.03f, NostrilSlant = 4f, LowerHingeZ = 0.8f,
                // the coral fades to white only at the edge of the bare face
                Plumage = (pl, p) => F.Mix(pl["head"], L(0xF7E4DD), 0.8f * F.Smooth(0.30f, 0.62f, p.Z - 0.85f * F.Smooth(-0.3f, -1.1f, p.Y))),
                FeatherLen = p => F.Lerp(0.31f, 0.64f, F.Smooth(0.6f, -1.6f, p.Z)) * (1f - 0.3f * F.Exp(-(p.Y * p.Y + p.Z * p.Z) / 0.15f)),
                FeatherAspect = p => 0.32f, FeatherLift = p => 0.05f,
                Flow = p => new Vector3(0, -0.25f - 0.8f * F.Smooth(0.6f, -0.8f, p.Y) - 0.8f * F.Smooth(-0.8f, -1.8f, p.Z), -1f),
            };
            SeatEye(h, 0.30f);
            return h;
        }
    }
}
