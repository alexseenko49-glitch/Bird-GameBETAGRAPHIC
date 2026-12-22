using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Cases
{
    public static partial class CaseModels
    {
        // ------------------------------------------------------------------ uncommon: green expedition trunk with leather straps

        static CaseModel ExpeditionTrunk()
        {
            var c = new CaseModel { Radius = 0.90f, Height = 0.86f, UnlockTime = 1.5f, Clicks = new[] { 0.16f, 0.44f, 0.80f }, LightColor = new Vector3(0.75f, 1f, 0.55f) };
            var paint = new StudioMaterial { Tex = "paint_worn", Tint = C(0x39513A), Scale = 0.8f, Wear = 0.95f, WearTint = new Vector3(0.17f, 0.115f, 0.07f), WearMetal = 0f, WearRough = 0.7f, Rough = 1.3f, Bump = 0.9f, Dirt = 1f };
            var wood = new StudioMaterial { Tex = "wood_light", Saturation = 0.65f, Tint = new Vector3(0.30f, 0.235f, 0.18f), Scale = 1.5f, Rough = 0.95f, Wear = 0.7f, WearTint = new Vector3(0.20f, 0.14f, 0.09f), WearMetal = 0f, WearRough = 0.6f, Dirt = 1f, Coat = 0.15f };
            var leather = new StudioMaterial { Tex = "leather_aged", Saturation = 0.8f, Tint = new Vector3(0.95f, 1.05f, 1.0f), Scale = 2.4f, Rough = 0.95f, Wear = 0.7f, WearTint = new Vector3(0.20f, 0.12f, 0.065f), WearMetal = 0f, WearRough = 0.65f, Bump = 1.2f };
            var brass = new StudioMaterial { Tex = "gold_aged", Tint = new Vector3(0.80f, 0.72f, 0.62f), Metal = 1f, Scale = 2.2f, Rough = 1.0f, Wear = 0.7f, WearTint = new Vector3(0.92f, 0.72f, 0.40f), WearRough = 0.22f, Bump = 0.7f, Dirt = 1f };
            const float hx = 0.70f, hz = 0.40f, y0 = 0.04f, y1 = 0.44f, arch = 0.235f; float cz = 0f;
            c.Part("body", Vector3.Zero); c.Part("lid", new Vector3(0, y1 + 0.008f, -hz));
            var b = c.On("body", paint); b.AoAt = BoxAo(hx - 0.04f, hz - 0.04f, y0, y1); Tray(b, hx, hz, y0, y1, 0.020f, 0.010f);
            // arch of the lid over z: height above the hinge line
            Func<float, float> H = z => 0.055f + (arch - 0.055f) * F.Pow(Math.Max(0f, 1f - F.Pow(F.Abs((z - cz) / hz), 2.4f)), 0.62f);
            var lt = Matrix4x4.CreateTranslation(0, -(y1 + 0.008f), hz);
            Func<float, float, List<Vector3>[]> archPath = (x, off) =>
            {
                // polyline front bottom -> over -> back bottom, with outward normals
                var pts = new List<Vector3>(); var nr = new List<Vector3>(); const int n = 40;
                var raw = new List<Vector2>(); raw.Add(new Vector2(hz, 0.0f)); for (int i = 0; i <= n; i++) { float a = i / (float)n * F.Pi, z = hz * F.SPow(F.Cos(a), 0.72f); raw.Add(new Vector2(z, i == 0 || i == n ? 0.055f : H(z))); } raw.Add(new Vector2(-hz, 0));
                for (int i = 0; i < raw.Count; i++) { Vector2 d = Vector2.Normalize(raw[Math.Min(raw.Count - 1, i + 1)] - raw[Math.Max(0, i - 1)]); Vector3 m = new Vector3(0, -d.X, d.Y); if (Vector3.Dot(m, new Vector3(0, raw[i].Y - 0.02f, raw[i].X)) < 0) m = -m; pts.Add(new Vector3(x, y1 + 0.012f + raw[i].Y, raw[i].X) + m * off); nr.Add(m); }
                return new[] { pts, nr };
            };
            // lid shell: a wide strap over the arch plus end boards
            var l = c.On("lid", paint); l.T = lt; var ap = archPath(0, -0.010f); l.Strap(ap[0], ap[1], t => hx * 2f, 0.022f);
            foreach (float s in new[] { 1f, -1f })
            {
                var o = new List<Vector2>(); o.Add(new Vector2(-hz + 0.012f, 0)); o.Add(new Vector2(hz - 0.012f, 0)); for (int i = 1; i < 24; i++) { float z = hz * F.SPow(F.Cos(i / 24f * F.Pi), 0.72f) * 0.97f; o.Add(new Vector2(z, Math.Max(0.03f, H(z) - 0.016f))); }
                l.T = Matrix4x4.CreateRotationY(-0.5f * F.Pi) * Matrix4x4.CreateTranslation(s * (hx - 0.014f), y1 + 0.012f, 0) * lt; l.Prism(o, 0.013f, 0.008f, 3, true);
            }
            l.T = lt;
            // wooden slats: along the front, over the lid
            var wb = c.On("body", wood); wb.AoAt = b.AoAt; var wl = c.On("lid", wood); wl.T = lt;
            foreach (float s in new[] { 1f, -1f }) { foreach (float y in new[] { y0 + 0.045f, y1 - 0.035f }) { wb.Box(new Vector3(0, y, s * (hz + 0.008f)), new Vector3(hx + 0.016f, 0.034f, 0.014f), 0.008f, 3, 4); wb.Box(new Vector3(s * (hx + 0.008f), y, 0), new Vector3(0.014f, 0.034f, hz + 0.016f), 0.008f, 3, 3); } wl.Box(new Vector3(0, y1 + 0.040f, s * (hz + 0.006f)), new Vector3(hx + 0.016f, 0.030f, 0.014f), 0.008f, 3, 4); wl.Box(new Vector3(s * (hx + 0.006f), y1 + 0.040f, 0), new Vector3(0.014f, 0.030f, hz + 0.014f), 0.008f, 3, 3); }
            foreach (float z in new[] { 0.24f, 0f, -0.24f }) { float y = y1 + 0.012f + H(z); float ang = F.Atan2(-(H(z + 0.01f) - H(z - 0.01f)), 0.02f); wl.T = Matrix4x4.CreateRotationX(ang) * Matrix4x4.CreateTranslation(0, y + 0.004f, z) * lt; wl.Box(Vector3.Zero, new Vector3(hx + 0.012f, 0.013f, 0.036f), 0.009f, 3, 4); } wl.T = lt;
            // brass corners and nails
            var bb = c.On("body", brass); bb.AoAt = b.AoAt; Corners(bb, hx + 0.018f, hz + 0.018f, y0, 1f, 0.095f); var bl = c.On("lid", brass); bl.T = lt;
            foreach (float s in new[] { 1f, -1f }) { for (int i = 0; i < 9; i++) { float x = F.Lerp(-hx + 0.05f, hx - 0.05f, i / 8f); if (F.Abs(F.Abs(x) - 0.36f) < 0.06f) continue; bb.Dome(new Vector3(x, y1 - 0.035f, s * (hz + 0.022f)), Vector3.UnitZ * s, 0.0085f); bl.Dome(new Vector3(x, y1 + 0.040f, s * (hz + 0.020f)), Vector3.UnitZ * s, 0.0085f); } }
            // end handles
            for (int s = -1; s <= 1; s += 2)
            {
                string n = s < 0 ? "handle_l" : "handle_r"; c.Part(n, new Vector3(s * (hx + 0.030f), 0.30f, 0)); var h = c.On(n, leather); var pp = new List<Vector3>(); var uu = new List<Vector3>();
                for (int i = 0; i <= 20; i++) { float t = i / 20f, a = t * F.Pi; pp.Add(new Vector3(s * (0.006f + 0.045f * F.Sin(a)), -0.050f * F.Sin(a), -0.13f * F.Cos(a))); uu.Add(new Vector3(s * 0.8f, 0.6f, 0)); }
                h.Strap(pp, uu, t => 0.040f + 0.016f * F.Sin(t * F.Pi), 0.016f, false, 0.006f); foreach (float z in new[] { 1f, -1f }) { bb.Box(new Vector3(s * (hx + 0.020f), 0.30f, z * 0.13f), new Vector3(0.012f, 0.032f, 0.022f), 0.007f); bb.Dome(new Vector3(s * (hx + 0.032f), 0.30f, z * 0.13f), Vector3.UnitX * s, 0.009f); }
            }
            // straps: fixed over the lid; the tongue in front carries the holes and slides out of the buckle
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 0.36f; var sp = archPath(x, 0.020f); var h = c.On("lid", leather); h.T = lt; h.Strap(sp[0], sp[1], t => 0.074f, 0.013f, false, 0.004f);
                var lb = c.On("body", leather); lb.AoAt = b.AoAt; lb.Strap(new[] { new Vector3(x, 0.02f, hz + 0.026f), new Vector3(x, 0.10f, hz + 0.027f), new Vector3(x, 0.225f, hz + 0.026f) }, new[] { Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ }, t => 0.074f, 0.013f, false, 0.004f);
                lb.Strap(new[] { new Vector3(x, 0.02f, -hz - 0.012f), new Vector3(x, 0.24f, -hz - 0.012f), new Vector3(x, y1, -hz - 0.012f) }, new[] { -Vector3.UnitZ, -Vector3.UnitZ, -Vector3.UnitZ }, t => 0.074f, 0.013f);
                // buckle frame, prong
                bb.T = Matrix4x4.CreateTranslation(x, 0.255f, hz + 0.040f); var fr = new List<Vector3>(); foreach (var q in HardSurface.RoundRect(0.050f, 0.036f, 0.012f, 4)) fr.Add(new Vector3(q, 0)); bb.Tube(fr, t => 0.0072f, 10, true); bb.T = Matrix4x4.Identity;
                string pr = s < 0 ? "prong_l" : "prong_r"; c.Part(pr, new Vector3(x, 0.221f, hz + 0.041f)); c.On(pr, brass).Tube(new[] { Vector3.Zero, new Vector3(0, 0.040f, 0.004f), new Vector3(0, 0.074f, 0.007f) }, t => 0.0048f, 8);
                // two hinged pieces of strap: from the lid edge down to the buckle, and the free end below it
                string a = s < 0 ? "tongue_l" : "tongue_r"; c.Part(a, new Vector3(0, 0, 0), "lid"); c.Parts[c.Parts.Count - 1].Pivot = new Vector3(x, 0.012f - 0.008f, hz * 2 + 0.024f);
                var ta = c.On(a, leather); ta.Strap(new[] { new Vector3(0, 0.004f, 0), new Vector3(0, -0.06f, 0.006f), new Vector3(0, -0.125f, 0.010f), new Vector3(0, -0.185f, 0.016f) }, new[] { Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ }, t => 0.070f, 0.012f, false, 0.004f);
                c.Part(a + "2", new Vector3(0, -0.185f, 0.016f), a); var tb = c.On(a + "2", leather);
                tb.Strap(new[] { new Vector3(0, 0.004f, 0), new Vector3(0, -0.05f, -0.002f), new Vector3(0, -0.105f, -0.004f), new Vector3(0, -0.135f, -0.004f) }, new[] { Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ }, t => t > 0.75f ? F.Lerp(0.070f, 0.030f, (t - 0.75f) * 4f) : 0.070f, 0.012f, false, 0.004f);
                var hole = c.On(a + "2", new StudioMaterial { Tint = new Vector3(0.01f), Rough = 1f }); for (int i = 0; i < 3; i++) hole.Dome(new Vector3(0, -0.02f - 0.028f * i, 0.0085f), Vector3.UnitZ, 0.0055f, 0.15f);
                var keep = c.On("body", leather); keep.Strap(new[] { new Vector3(x - 0.046f, 0.185f, hz + 0.030f), new Vector3(x - 0.040f, 0.185f, hz + 0.052f), new Vector3(x, 0.185f, hz + 0.056f), new Vector3(x + 0.040f, 0.185f, hz + 0.052f), new Vector3(x + 0.046f, 0.185f, hz + 0.030f) }, new[] { -Vector3.UnitX, new Vector3(-0.6f, 0, 0.8f), Vector3.UnitZ, new Vector3(0.6f, 0, 0.8f), Vector3.UnitX }, t => 0.024f, 0.007f);
            }
            // lock in the middle: plate, keyhole, hasp on the lid
            var shield = new List<Vector2>(); for (int i = 0; i < 28; i++) { float a = i / 28f * F.TwoPi; shield.Add(new Vector2(0.062f * F.SPow(F.Cos(a), 0.7f), 0.075f * F.SPow(F.Sin(a), 0.75f) - (F.Sin(a) < 0 ? 0.018f * F.Pow(-F.Sin(a), 3f) * (1 - F.Abs(F.Cos(a))) : 0))); }
            bb.T = Matrix4x4.CreateTranslation(0, y1 - 0.105f, hz + 0.026f); bb.Prism(shield, 0.008f, 0.005f, 3, true); bb.Prism(HardSurface.RoundRect(0.020f, 0.026f, 0.018f), 0.012f, 0.004f, 3, true); bb.T = Matrix4x4.Identity;
            var black = c.On("body", new StudioMaterial { Tint = new Vector3(0.006f), Rough = 1f }); black.Dome(new Vector3(0, y1 - 0.100f, hz + 0.0375f), Vector3.UnitZ, 0.0072f, 0.1f); black.Box(new Vector3(0, y1 - 0.112f, hz + 0.0375f), new Vector3(0.003f, 0.011f, 0.001f), 0.0009f, 1);
            c.Part("hasp", new Vector3(0, 0.030f, hz * 2 + 0.026f), "lid"); var hp = c.On("hasp", brass); hp.Box(new Vector3(0, -0.040f, 0.006f), new Vector3(0.026f, 0.050f, 0.005f), 0.004f); hp.Cylinder(new Vector3(-0.030f, 0.008f, 0.002f), new Vector3(0.030f, 0.008f, 0.002f), 0.008f, 0.003f); hp.Dome(new Vector3(0, -0.070f, 0.011f), Vector3.UnitZ, 0.012f);
            Lining(c, "body", hx - 0.045f, hz - 0.045f, y0 + 0.045f, 0x5A3A22);
            c.RewardAnchor = new Vector3(0, 0.36f, 0); c.LightPos = new Vector3(0, 0.36f, 0);
            c.Move = p =>
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    string t = s < 0 ? "tongue_l" : "tongue_r"; float a = s < 0 ? 0f : 0.28f;
                    float pr = CasePose.Part(p.Unlock, a, a + 0.12f), pull = CasePose.Part(p.Unlock, a + 0.08f, a + 0.24f), fall = CasePose.Snap(p.Unlock, a + 0.20f, a + 0.60f), sway = p.Shake * 6f * Hum(p.Time, 8f, s) + p.Hover * 1.5f * (1 + Hum(p.Time, 1.6f, s));
                    p.Turn(s < 0 ? "prong_l" : "prong_r", 62f * pr, 0, 0);
                    p.Turn(t, -26f * pull * (1 - fall) - 18f * fall * (1 - p.Open) - Math.Max(0, sway) * 0.3f - 20f * p.Open, 0, 0, new Vector3(0, 0.02f * pull * (1 - fall), 0)); p.Turn(t + "2", -58f * pull * (1 - fall) + 10f * fall - Math.Max(0, sway), 0, 0);
                    p.Turn(s < 0 ? "handle_l" : "handle_r", 0, 0, s * p.Shake * 10f * Math.Max(0, Hum(p.Time, 9f, s)));
                }
                p.Turn("hasp", -95f * CasePose.Snap(p.Unlock, 0.72f, 1f) - p.Shake * 4f * Math.Max(0, Hum(p.Time, 12f)), 0, 0);
                p.Turn("lid", -(102f * p.Open + p.Shake * 1.4f * Math.Max(0, Hum(p.Time, 10f)) + 0.25f * p.Hover), 0, 0);
            };
            return c;
        }
    }
}
