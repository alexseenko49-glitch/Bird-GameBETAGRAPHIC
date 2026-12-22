using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Cases
{
    public static partial class CaseModels
    {
        // ------------------------------------------------------------------ common: worn steel field crate, two draw latches

        static CaseModel FieldCrate()
        {
            var c = new CaseModel { Radius = 0.86f, Height = 0.70f, UnlockTime = 1.1f, Clicks = new[] { 0.22f, 0.62f }, LightColor = new Vector3(1f, 0.86f, 0.62f) };
            var paint = new StudioMaterial { Tex = "paint_worn", Tint = C(0x7C8487), Scale = 0.95f, Wear = 1.15f, WearTint = new Vector3(0.50f, 0.50f, 0.50f), WearRough = 0.38f, Rough = 1.15f, Bump = 1.2f, Dirt = 1f };
            var steel = new StudioMaterial { Tex = "steel_worn", Tint = new Vector3(0.92f), Metal = 1f, Scale = 1.7f, Wear = 0.7f, WearTint = new Vector3(0.74f, 0.73f, 0.71f), WearRough = 0.28f, Rough = 1.0f, Bump = 0.8f };
            var dark = new StudioMaterial { Tex = "iron_black", Tint = new Vector3(0.8f), Metal = 1f, Scale = 1.6f, Rough = 1.3f, Wear = 0.8f, WearTint = new Vector3(0.52f), Bump = 0.8f };
            var rubber = new StudioMaterial { Tex = "leather_aged", Tint = new Vector3(0.10f), Saturation = 0f, Scale = 3f, Rough = 1.4f };
            const float hx = 0.66f, hz = 0.42f, y0 = 0.05f, y1 = 0.42f, top = 0.62f;
            c.Part("body", Vector3.Zero); c.Part("lid", new Vector3(0, y1 + 0.012f, -hz + 0.01f));
            var b = c.On("body", paint); b.AoAt = BoxAo(hx - 0.04f, hz - 0.04f, y0, y1); Tray(b, hx, hz, y0, y1, 0.016f, 0.012f);
            // pressed ribs, skids, rim
            for (int i = 0; i < 2; i++) { float y = 0.165f + 0.135f * i; foreach (float s in new[] { 1f, -1f }) { b.Box(new Vector3(0, y, s * (hz + 0.004f)), new Vector3(hx * 0.86f, 0.024f, 0.014f), 0.0135f, 4, 2); b.Box(new Vector3(s * (hx + 0.004f), y, 0), new Vector3(0.014f, 0.024f, hz * 0.80f), 0.0135f, 4, 2); } }
            var bs = c.On("body", steel); bs.AoAt = b.AoAt;
            foreach (float s in new[] { 1f, -1f }) bs.Box(new Vector3(s * hx * 0.62f, 0.028f, 0), new Vector3(0.055f, 0.028f, hz + 0.012f), 0.010f, 3, 2);
            var seal = c.On("body", rubber); foreach (float s in new[] { 1f, -1f }) { seal.Box(new Vector3(0, y1 + 0.003f, s * (hz - 0.018f)), new Vector3(hx - 0.01f, 0.007f, 0.007f), 0.006f); seal.Box(new Vector3(s * (hx - 0.018f), y1 + 0.003f, 0), new Vector3(0.007f, 0.007f, hz - 0.01f), 0.006f); }
            Corners(bs, hx, hz, y0, 1f, 0.085f); 
            // lid (its own space: pivot on the hinge line)
            var l = c.On("lid", paint); l.At(0, -(y1 + 0.012f), hz - 0.01f); l.AoAt = p => p.Y < 0.0f ? 0.5f : 1f;
            float ly = (y1 + 0.014f + top) * 0.5f, lh = (top - y1 - 0.014f) * 0.5f;
            foreach (float s in new[] { 1f, -1f }) { l.Box(new Vector3(0, ly, s * (hz - 0.010f)), new Vector3(hx + 0.006f, lh, 0.016f), 0.012f, 3, 3); l.Box(new Vector3(s * (hx - 0.010f), ly, 0), new Vector3(0.016f, lh, hz + 0.004f), 0.012f, 3, 3); }
            l.Box(new Vector3(0, top - 0.016f, 0), new Vector3(hx + 0.006f, 0.018f, hz + 0.006f), 0.016f, 4, 4);
            foreach (float s in new[] { 1f, 0f, -1f }) l.Box(new Vector3(s * hx * 0.60f, top + 0.004f, 0), new Vector3(0.050f, 0.012f, hz * 0.80f), 0.0115f, 4, 2);
            var ls = c.On("lid", steel); ls.T = l.T; Corners(ls, hx + 0.006f, hz + 0.006f, top, -1f, 0.075f);
            foreach (float s in new[] { 1f, -1f }) { ls.Box(new Vector3(0, y1 + 0.030f, s * (hz + 0.010f)), new Vector3(hx + 0.012f, 0.016f, 0.008f), 0.006f, 2, 2); ls.Box(new Vector3(s * (hx + 0.010f), y1 + 0.030f, 0), new Vector3(0.008f, 0.016f, hz + 0.012f), 0.006f, 2, 2); }
            // hinges
            var bd = c.On("body", dark); foreach (float s in new[] { 1f, -1f }) { bd.Cylinder(new Vector3(s * 0.34f - 0.07f, y1 + 0.014f, -hz - 0.016f), new Vector3(s * 0.34f + 0.07f, y1 + 0.014f, -hz - 0.016f), 0.014f, 0.004f); bd.Box(new Vector3(s * 0.34f, y1 - 0.05f, -hz - 0.008f), new Vector3(0.06f, 0.055f, 0.007f), 0.005f); }
            // stencil-free data plate and handles
            var plate = new StudioMaterial { Tex = "gold_aged", Tint = new Vector3(0.75f, 0.70f, 0.62f), Metal = 1f, Scale = 2f, Rough = 1.2f, Wear = 0.6f, Bump = 0.6f };
            var pl = c.On("body", plate); pl.Box(new Vector3(0, 0.235f, hz + 0.020f), new Vector3(0.085f, 0.050f, 0.005f), 0.004f); for (int i = 0; i < 4; i++) bs.Dome(new Vector3((i & 1) * 0.146f - 0.073f, 0.235f + ((i >> 1) * 0.078f - 0.039f), hz + 0.025f), Vector3.UnitZ, 0.007f);
            for (int s = -1; s <= 1; s += 2)
            {
                string n = s < 0 ? "handle_l" : "handle_r"; c.Part(n, new Vector3(s * (hx + 0.030f), 0.330f, 0)); var hs = c.On(n, dark);
                var path = new List<Vector3>(); for (int i = 0; i <= 24; i++) { float t = i / 24f, a = t * F.Pi; path.Add(new Vector3(s * 0.006f, -0.105f * F.Pow(F.Sin(a), 0.5f), -0.115f * F.Cos(a) * F.Lerp(1f, 1f, t))); }
                hs.Tube(path, t => 0.0095f, 12); c.On(n, rubber).Tube(new[] { new Vector3(s * 0.006f, -0.1045f, -0.062f), new Vector3(s * 0.006f, -0.106f, 0), new Vector3(s * 0.006f, -0.1045f, 0.062f) }, t => 0.0165f, 14);
                foreach (float z in new[] { 1f, -1f }) { bd.Box(new Vector3(s * (hx + 0.016f), 0.330f, z * 0.115f), new Vector3(0.014f, 0.030f, 0.026f), 0.007f); bs.Dome(new Vector3(s * (hx + 0.030f), 0.346f, z * 0.115f), Vector3.UnitX * s, 0.006f); }
            }
            Rivets(bs, hx, hz, 0.085f, 9, 5);
            // draw latches: base plate on the body, lever with a hook, keeper on the lid
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 0.36f; string n = s < 0 ? "latch_l" : "latch_r";
                bs.Box(new Vector3(x, y1 - 0.075f, hz + 0.021f), new Vector3(0.046f, 0.062f, 0.007f), 0.006f); bd.Cylinder(new Vector3(x - 0.044f, y1 - 0.118f, hz + 0.038f), new Vector3(x + 0.044f, y1 - 0.118f, hz + 0.038f), 0.0095f, 0.003f);
                ls.Box(new Vector3(x, y1 + 0.075f, hz + 0.022f), new Vector3(0.040f, 0.024f, 0.012f), 0.008f); ls.Box(new Vector3(x, y1 + 0.092f, hz + 0.036f), new Vector3(0.034f, 0.008f, 0.014f), 0.006f);
                c.Part(n, new Vector3(x, y1 - 0.118f, hz + 0.038f)); var v = c.On(n, steel);
                v.Box(new Vector3(0, 0.082f, 0.010f), new Vector3(0.035f, 0.080f, 0.0065f), 0.006f); v.Box(new Vector3(0, 0.150f, 0.019f), new Vector3(0.026f, 0.014f, 0.007f), 0.006f);
                foreach (float e in new[] { 1f, -1f }) v.Box(new Vector3(e * 0.031f, 0.070f, 0.004f), new Vector3(0.0055f, 0.070f, 0.011f), 0.004f);
                c.Part(n + "_hook", new Vector3(0, 0.105f, 0.014f), n); var k = c.On(n + "_hook", dark);
                k.Tube(new[] { new Vector3(-0.024f, 0, 0), new Vector3(-0.024f, 0.10f, -0.002f), new Vector3(-0.014f, 0.118f, -0.006f), new Vector3(0.014f, 0.118f, -0.006f), new Vector3(0.024f, 0.10f, -0.002f), new Vector3(0.024f, 0, 0) }, t => 0.0058f, 8);
            }
            Lining(c, "body", hx - 0.034f, hz - 0.034f, y0 + 0.03f, 0x2B2F31);
            c.RewardAnchor = new Vector3(0, 0.34f, 0); c.LightPos = new Vector3(0, 0.36f, 0);
            c.Move = p =>
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    string n = s < 0 ? "latch_l" : "latch_r"; float a = s < 0 ? 0f : 0.42f, pull = CasePose.Part(p.Unlock, a, a + 0.16f), flip = CasePose.Snap(p.Unlock, a + 0.10f, a + 0.52f);
                    float rattle = p.Shake * 5f * Hum(p.Time, 13f, s) + p.Hover * 1.2f * Hum(p.Time, 2f, s);
                    p.Turn(n, 8f * pull + 118f * flip + Math.Max(0, rattle), 0, 0); p.Turn(n + "_hook", -22f * pull * (1 - flip) - 38f * flip, 0, 0);
                    p.Turn(s < 0 ? "handle_l" : "handle_r", 0, 0, s * (4f + p.Shake * 12f * Math.Max(0, Hum(p.Time, 9f, s * 2f)) + 3f * p.Hover * (0.5f + 0.5f * Hum(p.Time, 1.3f))));
                }
                p.Turn("lid", -(108f * p.Open + p.Shake * 1.6f * Math.Max(0, Hum(p.Time, 11f)) + p.Hover * 0.3f), 0, 0);
            };
            return c;
        }

        /// <summary>Pressed steel corner protectors at the four corners; up = +1 protects the bottom edge, -1 the top edge.</summary>
        static void Corners(HardSurface h, float hx, float hz, float y, float up, float size)
        {
            foreach (float sx in new[] { 1f, -1f }) foreach (float sz in new[] { 1f, -1f })
                {
                    float t = 0.006f; float cy = y + up * size * 0.5f;
                    h.Box(new Vector3(sx * (hx + t - size * 0.5f), cy, sz * (hz + t)), new Vector3(size * 0.5f + t, size * 0.5f + t, t), t * 0.9f, 3);
                    h.Box(new Vector3(sx * (hx + t), cy, sz * (hz + t - size * 0.5f)), new Vector3(t, size * 0.5f + t, size * 0.5f + t), t * 0.9f, 3);
                    h.Box(new Vector3(sx * (hx + t - size * 0.5f), y - up * t, sz * (hz + t - size * 0.5f)), new Vector3(size * 0.5f + t, t, size * 0.5f + t), t * 0.9f, 3);
                    h.Dome(new Vector3(sx * (hx - size * 0.45f), cy, sz * (hz + 2 * t)), Vector3.UnitZ * sz, 0.009f); h.Dome(new Vector3(sx * (hx + 2 * t), cy, sz * (hz - size * 0.45f)), Vector3.UnitX * sx, 0.009f);
                }
        }

        static void Rivets(HardSurface h, float hx, float hz, float y, int nx, int nz)
        {
            foreach (float s in new[] { 1f, -1f }) { for (int i = 0; i < nx; i++) h.Dome(new Vector3(F.Lerp(-hx + 0.14f, hx - 0.14f, (float)i / (nx - 1)), y, s * hz), Vector3.UnitZ * s, 0.0065f); for (int i = 0; i < nz; i++) h.Dome(new Vector3(s * hx, y, F.Lerp(-hz + 0.13f, hz - 0.13f, (float)i / (nz - 1))), Vector3.UnitX * s, 0.0065f); }
        }

        /// <summary>Padded lining in the bottom, with a soft light source under it that the animation fades in.</summary>
        static void Lining(CaseModel c, string part, float hx, float hz, float y, uint color)
        {
            var m = new StudioMaterial { Tex = "fabric_velvet", Tint = C(color) * 1.6f, Saturation = 0f, Scale = 3f, Rough = 1f, Sheen = 0.8f };
            var h = c.On(part, m); h.AoAt = p => 0.75f; h.Box(new Vector3(0, y, 0), new Vector3(hx, 0.03f, hz), 0.028f, 4, 6);
            var g = new StudioMaterial { Emissive = c.LightColor * 7f, Animated = true, Rough = 1f, Tint = new Vector3(0.02f) }; var e = c.On(part, g); e.Mask = 1f; e.Ball(new Vector3(0, y + 0.02f, 0), new Vector3(hx * 0.62f, 0.022f, hz * 0.62f), 24, 8);
        }
    }
}
