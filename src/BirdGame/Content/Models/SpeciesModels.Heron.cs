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
        /// Grey heron (Ardea cinerea), adult, about 0.95 m standing: slanting narrow body on stilts, long S-neck with a kink and two rows of black
        /// streaks down the front, flat narrow head running into a heavy straight dagger, black brow stripes that end in two long nape plumes,
        /// lanceolate silvery plumes over the back and the lower breast.
        /// Head units: 40 px of the side photograph.
        /// </summary>
        public static BirdSpec GreyHeron()
        {
            var s = new BirdSpec { Id = "grey_heron", Name = "Grey Heron", Playable = false, FlapHz = 2.0f, GlideTendency = 0.3f, Gait = GaitStyle.Walk, StrideLength = 0.26f };
            s.BodyLen = 0.41f; s.BodySuper = 2.05f; s.Posture = 33f * F.Deg;
            NeckPath(s, new Vector2(0.135f, 0.085f), new Vector2(0.330f, 0.215f), new Vector2(0.185f, 0.36f), new Vector2(0.262f, 0.480f));
            s.FlyNeck = 0.85f;
            s.FlyNeckPath = new[] { new Vector3(0, -0.150f, 0.310f), new Vector3(0, 0.190f, -0.130f), new Vector3(0, 0.085f, 0.125f) }; // folded back between the shoulders
            s.Iris = L(0xF2CC3C);
            s.HalfSpan = 0.88f; s.ArmFrac = 0.50f; s.Chord = 0.29f; s.PrimaryLen = 0.35f; s.TipRound = 0.55f; s.Fingers = 0.6f; s.Secondaries = 17; s.Primaries = 10;
            s.ShoulderX = 0.62f; s.ShoulderY = 0.40f; s.ShoulderZ = 0.27f;
            s.TailCount = 12; s.TailLen = 0.15f; s.TailW = 0.045f; s.TailSpread = 26f * F.Deg; s.TailShape = 0.1f; s.TailDroop = 2f * F.Deg;
            s.Tibia = 0.215f; s.Tarsus = 0.165f; s.LegR = 0.0068f; s.ThighR = 0.030f; s.ToeLen = 0.095f; s.ClawLen = 0.014f; s.TalonThick = 0.85f;
            s.TuckY = 0.10f; s.TuckZ = 1.72f; s.TuckToes = 2.6f;

            var p = s.Palette;
            p.Set("back", L(0x8E9499)).Set("belly", L(0xE8E6E1)).Set("breast", L(0xE9E7E2)).Set("rump", L(0x8E9499)).Set("undertail", L(0xDADAD6)).Set("neck", L(0xDEDBD6)).Set("throat", L(0xF4F2ED)).Set("head", L(0xF4F2EE)).Set("crest", L(0x14161B))
             .Set("covert", L(0x90969B)).Set("silver", L(0xBFC3C5)).Set("secondary", L(0x5A636C)).Set("tertial", L(0x8E9499)).Set("primary", L(0x25292F)).Set("primary_covert", L(0x2C3137)).Set("tail", L(0x7F8992)).Set("underwing", L(0x7F8890))
             .Set("beak", L(0xD79A34)).Set("beak_tip", L(0xC98E3A)).Set("beak_lower", L(0xDDA443)).Set("cere", L(0xB7AC5A)).Set("legs", L(0x8E7558)).Set("claw", L(0x2E2822)).Set("thigh", L(0xE2E1DC));
            s.PrimarySlots = new[] { "back", "covert", "rump", "tertial", "tail", "secondary" };
            s.SecondarySlots = new[] { "crest", "primary", "primary_covert" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                Vector4 c = F.Mix(F.Mix(pl["belly"], pl["breast"], t), pl["back"], F.Smooth(0.10f, 0.30f, up));
                // black band from the bend of the wing along the flank to the vent
                return F.Mix(c, pl["crest"], F.Smooth(0.16f, 0.06f, F.Abs(up + 0.16f)) * F.Smooth(0.25f, 0.4f, t));
            };
            s.NeckColor = (pl, t, up, side, pos) =>
            {
                Vector4 c = F.Mix(pl["throat"], pl["neck"], F.Smooth(-0.6f, 0.2f, up)); c = F.Mix(c, F.Mix(pl["back"], pl["neck"], 0.4f), F.Smooth(0.3f, 0.0f, t) * F.Smooth(-0.1f, 0.6f, up));
                float row = F.Smooth(0.20f, 0.10f, F.Abs(F.Abs(side) - 0.36f)) * F.Smooth(-0.2f, -0.5f, up) * F.Smooth(0.10f, 0.2f, t) * F.Smooth(0.92f, 0.82f, t);
                return F.Mix(c, pl["crest"], row * F.Smooth(-0.15f, 0.15f, F.Sin(t * 95f + (side > 0 ? 1.7f : 0f))));
            };
            s.HeadColor = (pl, n, up) => F.Mix(pl["head"], pl["crest"], F.Smooth(0.35f, 0.55f, up) * F.Smooth(0.4f, 0.0f, n.Z));
            s.FeatherColor = (pl, f, u, sv) =>
            {
                if (f.Group == FeatherGroup.Secondary) return F.Mix(pl["tertial"], pl["secondary"], F.Smooth(0.2f, 0.5f, f.Frac));
                return BirdSpec.DefaultFeather(pl, f, u, sv);
            };
            s.BeakGape = 20f * F.Deg; s.Beak = BeakStyle.Pointed;
            s.Head = HeronHead();
            s.Body = new BirdBodyProfile
            {
                Axis = new ProfileCurve(0, 0.012f, 0.5f, 0.002f, 1f, 0.006f), NeckRadius = new ProfileCurve(0, 0.058f, 0.15f, 0.045f, 0.3f, 0.034f, 0.5f, 0.0245f, 0.8f, 0.0205f, 1f, 0.0185f), NeckOval = 1.15f,
                BreastFeather = 0.044f, BellyFeather = 0.05f, BackFeather = 0.06f, TailCovert = 0.09f, FeatherAspect = 0.42f, Lift = 0.07f,
                HackleHead = 0.026f, HackleBase = 0.055f, HackleAspect = 0.30f, HackleLift = 0.05f, HackleEnd = 0.05f, EdgeLight = 0.20f, ThighFeather = 0.036f, ThighEnd = 0.50f, FoldedSecondary = 78f, ClawCurve = 45f,
            };
            Egg(s.Body, 0.068f, 0.076f, 0.082f, 0.64f, 0.8f);
            s.BodyW = 0.068f; s.BodyTop = 0.076f; s.BodyBot = 0.082f; s.HipX = 0.44f; HipAt(s, 0.035f, -0.055f, 0.345f);
            s.Finish = (m, pl, q) =>
            {
                if (q == null) return;
                Pupil(m, 0.42f); NapeRows(m, pl, q, 0.8f, 0.26f);
                Cloak(m, q, 0.80f, 0.30f, 0.17f, 0.105f, 0.034f, 0.7f, (t, v, u, r) => F.Mul(pl["back"], (0.86f + 0.22f * r) * F.Lerp(0.85f, 1.05f, u)));
                if (!q.Cards) return;
                float k = q.BodyCards > 1.4f ? 0.6f : 1f; int segs = Math.Max(3, q.FlightSegs);
                var body = m.Parts[0].Mesh; var lf = m.Body;
                int n = (int)(40 * k);
                for (int i = 0; i < n; i++)
                {
                    // scapular plumes: long silver lances lying over back and folded wing
                    float r = F.Hash(i, 31), r2 = F.Hash(i, 32), sd = (i & 1) == 0 ? 1 : -1, v = F.Lerp(0.04f, 0.155f, r); Vector3 b = lf.Eval(F.Lerp(0.72f, 0.50f, r2), sd > 0 ? v : 1 - v), o = new Vector3(b.X, b.Y * 1.2f, 0); o = Vector3.Normalize(o);
                    var path = Hang(b + o * 0.030f, Vector3.Normalize(new Vector3(sd * 0.10f, 0.10f, -1f) + o * 0.10f), Vector3.Normalize(new Vector3(sd * 0.10f, -0.30f, -1f)), F.Lerp(0.13f, 0.21f, F.Hash(i, 33)), segs, 0.9f);
                    Vector4 c = F.Mix(pl["back"], pl["silver"], 0.35f + 0.65f * r);
                    Plume(body, path, u => 0.0062f / k * F.Lerp(1f, 0.15f, F.Smooth(0.35f, 1f, u)), o, (u, f) => BirdSurface.With(F.Mul(c, F.Lerp(0.8f, 1.05f, u)), BirdSurface.Feather), 1, (int)(r * 97));
                }
                var neck = m.Parts[m.IndexOf("neck")].Mesh; var ns = NeckSurface(s); n = (int)(22 * k);
                for (int i = 0; i < n; i++)
                {
                    float r = F.Hash(i, 41), r2 = F.Hash(i, 42); Vector3 b = ns(0.05f + 0.24f * r, 0.5f + 0.20f * (r2 - 0.5f)), o = Vector3.Normalize(new Vector3(b.X * 6f, -0.3f, 1f));
                    var path = Hang(b, Vector3.Normalize(ns(0.02f, 0.5f) - ns(0.25f, 0.5f)), Vector3.Normalize(new Vector3(b.X, -1f, -0.7f)), F.Lerp(0.08f, 0.14f, r2), segs, 0.8f);
                    Plume(neck, path, u => 0.0052f / k * F.Lerp(1f, 0.12f, F.Smooth(0.3f, 1f, u)), o, (u, f) => BirdSurface.With(F.Mul(pl["throat"], F.Lerp(0.8f, 1f, u)), BirdSurface.Feather), 1, (int)(r * 97));
                }
            };
            DeriveFar(s);
            return s;
        }

        static BirdHeadProfile HeronHead()
        {
            var t = new PhotoTrace(287, 253, 40, true, -10f);
            var h = new BirdHeadProfile
            {
                Scale = 0.0295f, NeckJoint = new Vector2(-1.75f, -0.75f), ZBack = -2.75f, ZBill = 1.32f,
                Crown = t.Line(400, 262, 390, 240, 368, 213, 335, 199, 300, 197, 266, 212, 242, 231, 228, 247),
                Throat = t.Line(400, 285, 385, 302, 350, 306, 310, 296, 262, 287, 228, 283),
                HalfWidth = new ProfileCurve(-2.75f, 0.05f, -2.6f, 0.36f, -2.1f, 0.62f, -1.3f, 0.78f, -0.4f, 0.80f, 0.3f, 0.66f, 0.9f, 0.46f, 1.32f, 0.36f),
                WidestY = new ProfileCurve(-2.75f, -0.1f, -1f, -0.05f, 0f, -0.12f, 1.3f, -0.18f), SquareTop = new ProfileCurve(-2.7f, 2f, 0f, 2.6f, 1.3f, 2.1f),
                BrowY = new ProfileCurve(-2.8f, 0.42f, 0f, 0.36f, 1.4f, 0.18f), BrowOut = new ProfileCurve(-1.2f, 0f, -0.2f, 0.07f, 0.5f, 0.07f, 1.3f, 0f),
                MouthY = new ProfileCurve(-2.8f, -0.5f, 0.2f, -0.46f, 0.8f, -0.42f, 1.32f, -0.42f),
                GapeZ = 0.0f, LipBack = 0.02f, LipFront = 0.03f, LipOut = 0.015f, OrbitDepth = 0.10f, LoreDepth = 0.08f, CheekOut = 0.03f, BareLores = true, LoreColor = L(0xC9B558), LoreColorEye = L(0x9AA067),
                IrisR = 0.24f, EyeballR = 0.38f, EyeForward = 24f, EyeDown = 3f, LidOpen = 1.05f, UpperLid = 0.86f, LidSlant = 0.12f, LowerLid = 0.98f, LidColor = L(0xA9A968), LidEdgeColor = L(0x3A3A2A),
                BillWidth = new ProfileCurve(0, 0.41f, 0.2f, 0.28f, 0.45f, 0.20f, 0.7f, 0.135f, 0.9f, 0.06f, 1f, 0.012f), BillSquare = 1.8f,
                LowerWidth = new ProfileCurve(0, 0.35f, 0.25f, 0.25f, 0.5f, 0.18f, 0.8f, 0.09f, 1f, 0.015f), LowerHingeZ = 0.1f,
                BillColor = (u, d) => F.Mix(L(0xDCA03A), L(0x7D6A45), F.Smooth(0.6f, 0.95f, d) * F.Smooth(0.95f, 0.4f, u)), LowerColor = (u, d) => F.Mix(L(0xE0AC4C), L(0xD79A34), u),
                Nostril = new Vector2(0.13f, 0.72f), NostrilLen = 0.17f, NostrilWid = 0.028f, NostrilSlant = 4f,
                FeatherLen = p => F.Lerp(0.33f, 0.95f, F.Smooth(0.8f, -2.0f, p.Z)) * (1f - 0.35f * F.Exp(-(p.Y * p.Y + p.Z * p.Z) / 0.25f)), FeatherAspect = p => 0.26f, FeatherLift = p => 0.05f,
                Flow = p => new Vector3(0, -0.12f - 0.5f * F.Smooth(0.2f, -0.8f, p.Y), -1f),
                Plumage = (pl, p) =>
                {
                    // the brow stripe starts over the eye and widens backwards; a white wedge stays on forehead and centre crown
                    float low = 0.30f + 0.10f * F.Smooth(-0.8f, -2.4f, p.Z), centre = F.Lerp(0.50f, 0.0f, F.Smooth(0.2f, -1.9f, p.Z));
                    return F.Mix(pl["head"], pl["crest"], F.Smooth(low - 0.04f, low + 0.04f, p.Y) * F.Smooth(centre - 0.04f, centre + 0.04f, F.Abs(p.X)) * F.Smooth(0.55f, 0.38f, p.Z));
                },
                Tufts = new[]
                {
                    new BirdTuft { From = new Vector2(-2.1f, 24f), To = new Vector2(-2.5f, 52f), Count = 5, LenFrom = 1.1f, LenTo = 2.0f, Aspect = 0.14f, Taper = 0.2f, Dir = new Vector3(0.05f, -0.12f, -1f), Bend = new Vector3(0, -0.35f, 0), Spread = 0.06f, BaseSlot = "crest", TipSlot = "crest" },
                    new BirdTuft { From = new Vector2(-2.3f, 30f), To = new Vector2(-2.3f, 30f), Count = 1, LenFrom = 4.6f, LenTo = 4.6f, Aspect = 0.035f, Taper = 0.3f, Dir = new Vector3(0.03f, -0.22f, -1f), Bend = new Vector3(0, -0.45f, 0), Spread = 0.03f, BaseSlot = "crest", TipSlot = "crest" },
                },
            };
            t.Bill(h, new float[] { 233, 246, 200, 260, 150, 282, 110, 300, 80, 315 }, new float[] { 233, 276, 180, 291, 120, 306, 80, 316 }, new float[] { 238, 275, 180, 292, 120, 307, 83, 316 }, new float[] { 245, 289, 190, 299, 120, 313, 80, 318 });
            SeatEye(h, 0.34f);
            return h;
        }
    }
}
