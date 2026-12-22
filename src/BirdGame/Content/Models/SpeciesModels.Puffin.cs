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
        /// Atlantic puffin (Fratercula arctica) in summer: 20 cm, upright on orange webbed feet; black collar, cap and back, white front; pale flat
        /// face with a crease behind a red-ringed eye under a small horn triangle; bill as deep as the head but narrow, slate, cream and orange-red
        /// with grooves; yellow rosette at the gape. Head units: 100 px of the side portrait.
        /// </summary>
        public static BirdSpec AtlanticPuffin()
        {
            var s = new BirdSpec { Id = "puffin", Name = "Puffin", Playable = false, Swims = true, FlapHz = 7f, GlideTendency = 0.05f, Gait = GaitStyle.Waddle, StrideLength = 0.05f };
            s.BodyLen = 0.150f; s.BodySuper = 2.1f; s.Posture = 44f * F.Deg;
            NeckPath(s, new Vector2(0.036f, 0.034f), new Vector2(0.046f, 0.052f), new Vector2(0.040f, 0.070f), new Vector2(0.041f, 0.086f));
            s.FlyNeck = 0.3f;
            s.Iris = L(0x4A3A34);
            s.HalfSpan = 0.275f; s.ArmFrac = 0.44f; s.Chord = 0.064f; s.PrimaryLen = 0.125f; s.TipRound = 0.1f; s.Secondaries = 14; s.Primaries = 10;
            s.ShoulderX = 0.66f; s.ShoulderY = 0.40f; s.ShoulderZ = 0.24f;
            s.TailCount = 14; s.TailLen = 0.046f; s.TailW = 0.016f; s.TailSpread = 26f * F.Deg; s.TailShape = 0.15f; s.TailDroop = 0f;
            s.Tibia = 0.029f; s.Tarsus = 0.027f; s.LegR = 0.0036f; s.ThighR = 0.012f; s.ToeLen = 0.040f; s.ClawLen = 0.007f; s.TalonThick = 1.0f; s.Toes = ToeLayout.Webbed;
            s.TuckY = 0.05f; s.TuckZ = 1.5f; s.TuckToes = 2.4f;

            var p = s.Palette;
            p.Set("back", L(0x1C1C20)).Set("belly", L(0xF3F2EE)).Set("head", L(0x1B1B1F)).Set("face", L(0xDEDEDC)).Set("covert", L(0x1D1C20)).Set("secondary", L(0x1E1D20)).Set("primary", L(0x1A191B)).Set("tail", L(0x19191B)).Set("rump", L(0x1B1B1E)).Set("undertail", L(0xECEAE5)).Set("underwing", L(0x6C6A6A))
             .Set("beak", L(0xE4491E)).Set("beak_tip", L(0xE4491E)).Set("cere", L(0xE8D9A0)).Set("rosette", L(0xF0AE1C)).Set("legs", L(0xF07A1C)).Set("claw", L(0x1A1818)).Set("thigh", L(0xCFCDC8));
            s.PrimarySlots = new[] { "back", "head", "covert", "secondary", "primary", "tail", "rump" };
            s.SecondarySlots = new[] { "beak", "legs", "rosette" };
            var border = new ProfileCurve(0, 0.10f, 0.25f, 0.20f, 0.5f, 0.42f, 0.75f, 0.30f, 0.86f, 0.0f, 0.93f, -0.55f, 1f, -1.1f);
            s.BodyColor = (pl, t, up, side, pos) => F.Mix(pl["belly"], pl["back"], F.Smooth(-0.03f, 0.03f, up - border.At(t)));
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["belly"], pl["head"], F.Smooth(-0.04f, 0.04f, t - 0.52f * F.Smooth(0.25f, -0.35f, up)));
            s.HeadColor = (pl, n, up) => F.Mix(pl["head"], pl["face"], F.Smooth(0.25f, 0.5f, F.Abs(n.X)) * F.Smooth(0.45f, 0.25f, n.Y) * F.Smooth(-0.8f, -0.5f, n.Z));
            s.BeakGape = 16f * F.Deg; s.Beak = BeakStyle.Hooked;
            s.Head = PuffinHead();
            s.Body = new BirdBodyProfile
            {
                Axis = new ProfileCurve(0, 0.006f, 0.5f, 0.0f, 1f, 0.0f), NeckRadius = new ProfileCurve(0, 0.0365f, 0.35f, 0.0305f, 0.7f, 0.0235f, 1f, 0.0150f), NeckOval = 1.08f,
                BreastFeather = 0.0125f, BellyFeather = 0.015f, BackFeather = 0.017f, TailCovert = 0.028f, FeatherAspect = 0.62f, Lift = 0.05f,
                HackleHead = 0.0125f, HackleBase = 0.017f, HackleAspect = 0.45f, HackleLift = 0.05f, HackleEnd = 0.05f, EdgeLight = 0.10f, ThighFeather = 0.012f, ThighEnd = 0.85f, FoldedSecondary = 76f, ClawCurve = 60f,
            };
            s.Body.MidSleek = 1f;
            Egg(s.Body, 0.042f, 0.041f, 0.050f, 0.60f, 0.76f);
            s.BodyW = 0.041f; s.BodyTop = 0.041f; s.BodyBot = 0.050f; s.HipX = 0.42f; HipAt(s, -0.010f, -0.042f, 0.047f);
            s.Finish = (m, pl, q) =>
            {
                if (q == null) return;
                NapeRows(m, pl, q, 0.6f, 0.34f);
                // corrugated yellow skin at the mouth corner
                SidePlate(m, q, 0.28f, 0.98f, new ProfileCurve(0.28f, -1.28f, 0.45f, -1.05f, 0.75f, -1.00f, 0.98f, -1.18f), new ProfileCurve(0.28f, -1.30f, 0.45f, -1.50f, 0.75f, -1.55f, 0.98f, -1.42f), 0.10f, z => F.Mul(pl["rosette"], 0.82f + 0.25f * F.Sin(z * 26f)), BirdSurface.Skin);
                EyeFeathers(m, s, pl, q, default); BillFringe(m, s, pl, q, 40, 6f, 170f, a => 0.16f, 0.3f);
                // small horny plates over and under the eye
                var h = s.Head; var hm = m.Parts[m.IndexOf("head")].Mesh; Vector4 slate = BirdSurface.With(L(0x6B7278), BirdSurface.Keratin);
                for (int side = 1; side >= -1; side -= 2)
                {
                    foreach (var tri in new[] { new[] { new Vector2(-0.10f, 0.23f), new Vector2(0.16f, 0.24f), new Vector2(0.10f, 0.52f) }, new[] { new Vector2(-0.42f, -0.17f), new Vector2(0.10f, -0.25f), new Vector2(0.02f, -0.40f) } })
                    {
                        int i0 = hm.VertexCount; Vector3 mir = new Vector3(side, 1, 1), c = Vector3.Zero;
                        foreach (var v in tri) { var w = new Vector3(h.SideX(v.X, v.Y) + 0.035f, v.Y, v.X); c += w / 3; hm.AddVertex(h.ToPart(w * mir), Vector3.UnitX * side, new Vector2(v.X, v.Y), slate); }
                        hm.AddVertex(h.ToPart((c + new Vector3(0.045f, 0, 0)) * mir), Vector3.UnitX * side, new Vector2(0.5f, 0.5f), F.Mul(slate, 1f));
                        hm.AddTriangle(i0, i0 + 1, i0 + 3); hm.AddTriangle(i0 + 1, i0 + 2, i0 + 3); hm.AddTriangle(i0 + 2, i0, i0 + 3);
                    }
                }
            };
            DeriveFar(s);
            return s;
        }

        static BirdHeadProfile PuffinHead()
        {
            var t = new PhotoTrace(462, 218, 100, true, -6f);
            // bands follow the bill: cream rim, slate plate, cream line, orange-red with darker grooves
            Func<float, float, Vector4> bands = (u, d) =>
            {
                float g = u + 0.05f * (1 - d); Vector4 c = F.Mix(L(0xE9DDA8), L(0x59646E), F.Smooth(0.07f, 0.09f, g)); c = F.Mix(c, L(0xEFDDA6), F.Smooth(0.33f, 0.36f, g)); c = F.Mix(c, L(0xE24A1C), F.Smooth(0.41f, 0.45f, g));
                float gr = Math.Max(F.Smooth(0.022f, 0.008f, F.Abs(g - 0.58f)), F.Smooth(0.022f, 0.008f, F.Abs(g - 0.73f))); return F.Mix(c, L(0xF0B07A), gr * 0.7f);
            };
            var h = new BirdHeadProfile
            {
                Scale = 0.0178f, NeckJoint = new Vector2(-0.70f, -0.85f), ZBack = -2.35f, ZBill = 1.24f,
                Crown = t.Line(695, 290, 690, 250, 650, 205, 590, 147, 520, 114, 450, 114, 390, 141, 350, 178, 333, 210),
                Throat = new ProfileCurve(-2.35f, -1.1f, -2.1f, -1.65f, -1.5f, -2.0f, -0.6f, -2.08f, 0.2f, -1.98f, 0.55f, -1.86f, 0.85f, -1.45f, 1.05f, -0.95f, 1.24f, -0.30f),
                HalfWidth = new ProfileCurve(-2.35f, 0.05f, -2.15f, 0.62f, -1.6f, 1.00f, -0.8f, 1.12f, 0f, 1.02f, 0.5f, 0.82f, 0.9f, 0.52f, 1.24f, 0.20f),
                WidestY = new ProfileCurve(-2.35f, -0.6f, -1f, -0.70f, 0f, -0.72f, 0.7f, -0.7f, 1.24f, -0.12f),
                BrowY = new ProfileCurve(-2.4f, 0.36f, 0f, 0.42f, 1.3f, 0.12f), BrowOut = new ProfileCurve(-1f, 0f, -0.3f, 0.03f, 0.3f, 0.03f, 1f, 0f), MouthY = new ProfileCurve(-2.4f, -1.2f, 0.3f, -1.28f, 0.95f, -1.15f, 1.24f, -0.20f),
                GapeZ = 0.6f, LipBack = 0f, OrbitDepth = 0.06f, LoreDepth = 0.03f, CheekOut = 0.10f,
                IrisR = 0.175f, EyeballR = 0.29f, EyeForward = 18f, EyeDown = 0f, LidOpen = 1.06f, UpperLid = 0.92f, LidSlant = 0.12f, LowerLid = 0.94f, LidColor = L(0xD8401C), LidEdgeColor = L(0xE0451C), LoreColorEye = L(0xD9481F), LoreColor = L(0xDEDEDC),
                BillWidth = new ProfileCurve(0, 0.42f, 0.2f, 0.37f, 0.45f, 0.29f, 0.7f, 0.20f, 0.9f, 0.11f, 1f, 0.015f), BillSquare = 1.55f, LowerWidth = new ProfileCurve(0, 0.42f, 0.25f, 0.36f, 0.5f, 0.27f, 0.8f, 0.14f, 1f, 0.015f), LowerHingeZ = 0.4f,
                BillColor = bands, LowerColor = (u, d) => bands(u * 0.95f + 0.02f, d * 0.4f), NostrilLen = 0f,
                FeatherLen = p => F.Lerp(0.31f, 0.72f, F.Smooth(0.9f, -1.6f, p.Z)) * (1f - 0.3f * F.Exp(-(p.Y * p.Y + p.Z * p.Z) / 0.2f)), FeatherAspect = p => 0.34f, FeatherLift = p => 0.04f,
                Flow = p => new Vector3(0, -0.2f - 0.5f * F.Smooth(0.3f, -1.0f, p.Y) - 0.6f * F.Smooth(-1f, -2.2f, p.Z), -1f),
                Plumage = (pl, p) =>
                {
                    var x = t.Px(p);
                    // face disc in photo pixels: upper edge rises from the bill over the eye and falls to the nape
                    float top = x.X < 480 ? F.Lerp(222, 158, F.Smooth(335, 480, x.X)) : F.Lerp(158, 240, F.Pow(F.Clamp01((x.X - 480) / 180f), 1.6f)), low = F.Lerp(404, 250, F.Pow(F.Clamp01((x.X - 480) / 180f), 1.7f));
                    float face = F.Smooth(-5, 5, x.Y - top) * F.Smooth(-5, 5, low - x.Y) * F.Smooth(664, 652, x.X);
                    Vector4 f = F.Mix(pl["face"], F.Mul(pl["face"], 0.55f), 0.7f * F.Exp(-((x.X - 470) * (x.X - 470) / 2600f + (x.Y - 382) * (x.Y - 382) / 500f)));
                    f = F.Mix(f, F.Mul(pl["head"], 1.3f), 0.8f * F.Smooth(6, 2, F.Abs(x.Y - (228 + (x.X - 490) * 0.05f))) * F.Smooth(488, 505, x.X) * F.Smooth(625, 590, x.X)); // crease behind the eye
                    return F.Mix(pl["head"], f, face);
                },
            };
            t.Bill(h, new float[] { 336, 206, 320, 226, 295, 262, 262, 320, 241, 385, 234, 438, 245, 472 }, new float[] { 392, 345, 372, 352, 340, 378, 300, 417, 247, 471 }, new float[] { 402, 344, 372, 354, 340, 380, 300, 419, 249, 470 }, new float[] { 425, 398, 400, 412, 360, 432, 300, 456, 246, 474 });
            SeatEye(h, 0.40f);
            return h;
        }
    }
}
