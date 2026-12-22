using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Cases
{
    public static partial class CaseModels
    {
        // ------------------------------------------------------------------ new year: wooden toy box, satin ribbon, fir and baubles

        static CaseModel ToyBox()
        {
            var c = new CaseModel { Radius = 0.86f, Height = 1.0f, UnlockTime = 1.5f, Clicks = new[] { 0.12f, 0.45f, 0.80f }, LightColor = new Vector3(1f, 0.82f, 0.50f) };
            var wood = new StudioMaterial { Tex = "wood_light", Tint = new Vector3(0.42f, 0.33f, 0.25f), Scale = 1.1f, Rough = 1.1f, Bump = 1.5f, Wear = 0.5f, WearTint = new Vector3(0.24f, 0.165f, 0.105f), WearMetal = 0f, WearRough = 0.7f, Dirt = 1f, Saturation = 0.65f };
            var red = new StudioMaterial { Tex = "paint_worn", Tint = C(0x9A2A26), Scale = 0.8f, Rough = 1.2f, Bump = 0.5f, Wear = 0.8f, WearTint = new Vector3(0.20f, 0.135f, 0.085f), WearMetal = 0f, WearRough = 0.75f, Dirt = 1f };
            var satin = new StudioMaterial { Tex = "fabric_weave", Tint = C(0xB4121C) * 1.7f, Saturation = 0f, Scale = 5f, Rough = 0.42f, Bump = 0.25f, Sheen = 0.9f, Coat = 0.10f };
            var hem = new StudioMaterial { Tex = "gold_aged", Tint = new Vector3(1f, 0.86f, 0.60f), Metal = 1f, Rough = 0.8f, Scale = 3f, Bump = 0.3f };
            var needle = new StudioMaterial { VertexColor = true, Rough = 0.55f, Tint = new Vector3(1.5f) }; var bark = new StudioMaterial { Tex = "wood_dark", Tint = new Vector3(0.9f, 0.65f, 0.45f), Rough = 1.2f, Scale = 4f };
            const float hx = 0.60f, hz = 0.44f, y0 = 0.03f, y1 = 0.50f; c.Part("body", Vector3.Zero); c.Part("lid", new Vector3(0, y1 + 0.006f, -hz - 0.006f));
            var b = c.On("body", wood); b.AoAt = BoxAo(hx - 0.05f, hz - 0.05f, y0, y1); int bd = 4; float bh = (y1 - y0 - 0.02f) / bd;
            for (int i = 0; i < bd; i++) { float y = y0 + 0.01f + bh * (i + 0.5f), j = 0.003f * (F.Hash(i, 2) - 0.5f); foreach (float s in new[] { 1f, -1f }) { b.Box(new Vector3(0, y, s * (hz - 0.018f + j)), new Vector3(hx - 0.004f, bh * 0.488f, 0.017f), 0.007f, 3, 4); b.Box(new Vector3(s * (hx - 0.018f + j), y, 0), new Vector3(0.017f, bh * 0.488f, hz - 0.004f), 0.007f, 3, 3); } }
            b.Box(new Vector3(0, y0 + 0.02f, 0), new Vector3(hx - 0.03f, 0.014f, hz - 0.03f), 0.006f, 2, 2); var p2 = c.On("body", red); p2.AoAt = b.AoAt;
            foreach (float sx in new[] { 1f, -1f }) foreach (float sz in new[] { 1f, -1f }) p2.Box(new Vector3(sx * (hx - 0.030f), (y0 + y1) * 0.5f, sz * (hz - 0.030f)), new Vector3(0.050f, (y1 - y0) * 0.5f + 0.012f, 0.050f), 0.011f, 4); foreach (float s in new[] { 1f, -1f }) { p2.Box(new Vector3(0, y0 + 0.030f, s * (hz + 0.006f)), new Vector3(hx - 0.075f, 0.032f, 0.012f), 0.007f, 3, 3); p2.Box(new Vector3(s * (hx + 0.006f), y0 + 0.030f, 0), new Vector3(0.012f, 0.032f, hz - 0.075f), 0.007f, 3, 3); }
            var nails = c.On("body", new StudioMaterial { Tex = "steel_worn", Metal = 1f, Tint = new Vector3(0.75f) }); foreach (float sx in new[] { 1f, -1f }) for (int i = 0; i < bd; i++) { float y = y0 + 0.01f + bh * (i + 0.5f); nails.Dome(new Vector3(sx * (hx - 0.030f), y, hz + 0.020f), Vector3.UnitZ, 0.0085f, 0.35f); nails.Dome(new Vector3(sx * (hx + 0.020f), y, hz - 0.030f), Vector3.UnitX * sx, 0.0085f, 0.35f); }
            // lid of planks with red battens
            var lt = Matrix4x4.CreateTranslation(0, -(y1 + 0.006f), hz + 0.006f); var l = c.On("lid", wood); l.T = lt; float ly = y1 + 0.036f; for (int i = 0; i < 5; i++) { float w = (hz * 2f + 0.07f) / 5f; l.Box(new Vector3(0, ly + 0.002f * F.Hash(i, 5), -hz - 0.035f + w * (i + 0.5f)), new Vector3(hx + 0.036f, 0.018f, w * 0.488f), 0.008f, 3, 4); }
            var lr = c.On("lid", red); lr.T = lt; foreach (float s in new[] { 1f, -1f }) { lr.Box(new Vector3(0, ly - 0.012f, s * (hz + 0.040f)), new Vector3(hx + 0.042f, 0.034f, 0.012f), 0.008f, 3, 4); lr.Box(new Vector3(s * (hx + 0.040f), ly - 0.012f, 0), new Vector3(0.012f, 0.034f, hz + 0.042f), 0.008f, 3, 4); }
            // ribbon: over the lid (part of it), and front/side bands that fall away
            float rx = hx + 0.054f, rz = hz + 0.054f, ty = ly + 0.0225f; const float rw = 0.115f; var sl = c.On("lid", satin); sl.T = lt; Func<int, Vector3[]> up3 = n => { var u = new Vector3[n]; for (int i = 0; i < n; i++) u[i] = Vector3.UnitY; return u; };
            sl.Strap(new[] { new Vector3(-rx, ty, 0), new Vector3(-0.3f, ty, 0), new Vector3(0.3f, ty, 0), new Vector3(rx, ty, 0) }, up3(4), t => rw, 0.006f); sl.Strap(new[] { new Vector3(0, ty + 0.004f, -rz), new Vector3(0, ty + 0.004f, -0.2f), new Vector3(0, ty + 0.004f, 0.2f), new Vector3(0, ty + 0.004f, rz) }, up3(4), t => rw, 0.006f);
            string[] bn = { "rib_f", "rib_l", "rib_r" }; Vector3[] bp = { new Vector3(0, ty + 0.002f, rz), new Vector3(-rx, ty, 0), new Vector3(rx, ty, 0) }, bo = { Vector3.UnitZ, -Vector3.UnitX, Vector3.UnitX };
            for (int i = 0; i < 3; i++)
            {
                c.Part(bn[i], bp[i], "lid"); c.Parts[c.Parts.Count - 1].Pivot = Vector3.Transform(bp[i], lt); var r = c.On(bn[i], satin); var path = new List<Vector3>(); var ups = new List<Vector3>(); for (int k = 0; k <= 14; k++) { float t = k / 14f; path.Add(bo[i] * (0.002f + 0.004f * F.Sin(t * 7f)) - Vector3.UnitY * (t * 0.50f)); ups.Add(bo[i]); } r.Strap(path, ups, t => rw, 0.006f); var hh = c.On(bn[i], hem);
                foreach (float e in new[] { 1f, -1f }) { var q = new List<Vector3>(); Vector3 sd = Vector3.Cross(bo[i], Vector3.UnitY); foreach (var v in path) q.Add(v + sd * e * rw * 0.42f + bo[i] * 0.004f); hh.Tube(q, t => 0.0032f, 6); }
            }
            // bow
            c.Part("bow", Vector3.Transform(new Vector3(0, ty + 0.012f, 0), lt), "lid"); 
            for (int k = 0; k < 6; k++)
            {
                string n = "loop" + k; float az = k < 4 ? (k * 90f + 35f) * F.Deg : (k == 4 ? 80f : 260f) * F.Deg, size = k < 4 ? 1.35f : 1.0f, lift = k < 4 ? 0.10f : 0.42f; c.Part(n, Vector3.Zero, "bow"); var r = c.On(n, satin); r.T = Matrix4x4.CreateRotationX(-lift) * Matrix4x4.CreateRotationY(az); var path = new List<Vector3>(); var ups = new List<Vector3>();
                for (int i = 0; i <= 34; i++) { float t = i / 34f, a = t * F.TwoPi; float q = F.Sin(t * F.Pi); path.Add(new Vector3(0.016f * F.Sin(a) , size * (0.004f + 0.082f * (1f - F.Cos(a)) * 0.5f * (1f + 0.45f * F.Sin(a)) + 0.055f * F.Sin(a) * (t < 0.5f ? 1f : 0.25f) * 0.9f + 0.03f * q), size * 0.285f * q * (1f - 0.10f * q))); }
                for (int i = 0; i <= 34; i++) { Vector3 d = Vector3.Normalize(path[Math.Min(34, i + 1)] - path[Math.Max(0, i - 1)]); ups.Add(Vector3.Normalize(Vector3.Cross(d, Vector3.UnitX))); } r.Strap(path, ups, t => rw * F.Lerp(0.42f, 1.12f, F.Pow(F.Sin(t * F.Pi), 0.7f)), 0.0055f);
            }
            var kn = c.On("bow", satin); kn.T = Matrix4x4.Identity; for (int k = 0; k < 3; k++) { var path = new List<Vector3>(); var ups = new List<Vector3>(); for (int i = 0; i < 20; i++) { float a = i / 20f * F.TwoPi; Vector3 n = new Vector3(0, F.Cos(a), F.Sin(a)); path.Add(new Vector3((k - 1) * 0.020f, 0.045f, 0) + n * (0.046f - 0.004f * F.Abs(k - 1))); ups.Add(n); } kn.Strap(path, ups, t => 0.034f, 0.010f, true); }
            foreach (float s in new[] { 1f, -1f }) { var path = new List<Vector3>(); var ups = new List<Vector3>(); for (int i = 0; i <= 24; i++) { float t = i / 24f; path.Add(new Vector3(s * (0.03f + 0.30f * t), 0.030f * (1 - t) + 0.028f * F.Sin(t * 8f) * (1 - 0.4f * t) + 0.012f, 0.05f + 0.30f * t)); ups.Add(Vector3.Normalize(new Vector3(0.1f * s, 1f, -0.1f))); } kn.Strap(path, ups, t => rw * F.Lerp(0.5f, 0.92f, t), 0.0055f); }
            // fir branches under the bow, baubles, a cone
            var nd = c.On("lid", needle); nd.T = Matrix4x4.Identity; var br = c.On("lid", bark); br.T = lt;
            for (int k = 0; k < 9; k++)
            {
                float az = (k * 40f + 14f * F.Hash(k, 1)) * F.Deg, L = 0.36f + 0.10f * F.Hash(k, 2); Vector3 dir = new Vector3(F.Sin(az), 0, F.Cos(az)), side = new Vector3(dir.Z, 0, -dir.X); Func<float, Vector3> S = t => new Vector3(0, ty + 0.012f, 0) + dir * (0.05f + L * t) + side * 0.05f * F.Sin(t * 2.2f + k) + Vector3.UnitY * (0.030f * F.Sin(t * 2.6f) + 0.006f * k % 0.02f);
                var pts = new List<Vector3>(); for (int i = 0; i <= 10; i++) pts.Add(S(i / 10f)); br.Tube(pts, t => 0.0055f * (1.1f - 0.7f * t), 6);
                for (int tw = -4; tw <= 4; tw++)
                {
                    float t0 = tw == 0 ? 0 : 0.12f + 0.20f * F.Abs(tw), tl = tw == 0 ? 0 : 0.13f * (1.15f - 0.16f * F.Abs(tw)); Vector3 bs = S(t0), td = Vector3.Normalize(dir + side * Math.Sign(tw) * 0.95f + Vector3.UnitY * 0.10f); int nn = tw == 0 ? 90 : 46; if (tw != 0) br.Tube(new[] { bs, bs + td * tl }, t => 0.0030f, 5);
                    for (int i = 0; i < nn; i++)
                    {
                        float u = (i + 0.5f) / nn, h0 = F.Hash(i, tw + 9, k), h1 = F.Hash(i, tw + 29, k); Vector3 q = tw == 0 ? S(u) : bs + td * tl * u, ax = tw == 0 ? dir : td; float ang = i * 2.4f + h0; Vector3 s2 = Vector3.Normalize(Vector3.Cross(ax, Vector3.UnitY)), u2 = Vector3.Cross(s2, ax), nv = Vector3.Normalize(ax * 0.75f + s2 * F.Cos(ang) + u2 * (F.Sin(ang) * 0.75f + 0.15f)); float len = 0.044f + 0.018f * h1; Vector3 wv = Vector3.Normalize(Vector3.Cross(nv, u2)) * 0.0026f;
                        var col = F.Mix(F.Rgb(0x1E4A2A), F.Rgb(0x4C7A48), h0 * 0.8f + 0.2f * u); if (h1 > 0.93f) col = F.Rgb(0xD8E4EC); Vector3 nr = Vector3.Normalize(Vector3.Cross(nv, wv)); if (nr.Y < 0) nr = -nr; q = Vector3.Transform(q, lt); int v0 = nd.M.AddVertex(q - wv, Vector3.Normalize(nr - wv * 300f), Vector2.Zero, F.Mul(col, 0.7f)); nd.M.AddVertex(q + wv, Vector3.Normalize(nr + wv * 300f), Vector2.Zero, F.Mul(col, 0.7f)); nd.M.AddVertex(q + nv * len, nr, Vector2.Zero, col); nd.M.AddTriangle(v0, v0 + 1, v0 + 2);
                    }
                }
            }
            uint[] bc = { 0xC89020, 0xB01420, 0xC8CCD4, 0x1E6A44, 0xC89020 }; float[] ba = { 48f, 128f, 200f, 312f, 262f };
            for (int i = 0; i < 5; i++) { float a = ba[i] * F.Deg, r = 0.062f - 0.008f * (i % 3), d = 0.30f + 0.03f * (i % 2); Vector3 at = new Vector3(d * F.Sin(a), ty + r * 0.92f + 0.012f, d * F.Cos(a) * 0.86f); var gl = new StudioMaterial { Tint = C(bc[i]) * 1.3f, Metal = 0.85f, Rough = i % 2 == 0 ? 0.13f : 0.42f, Coat = 0.6f, Glitter = i % 2 == 1 ? 1.4f : 0f }; var h = c.On("lid", gl); h.T = lt; h.Ball(at, new Vector3(r), 32, 20); var cap = c.On("lid", hem); cap.T = lt; Vector3 cd = Vector3.Normalize(new Vector3(F.Sin(a + 1f), 0.9f, F.Cos(a + 1f))); cap.Cylinder(at + cd * (r - 0.004f), at + cd * (r + 0.014f), 0.015f, 0.003f, 14); var ring = new List<Vector3>(); Vector3 s2 = Vector3.Normalize(Vector3.Cross(cd, Vector3.UnitX)); for (int k = 0; k < 14; k++) { float q = k / 14f * F.TwoPi; ring.Add(at + cd * (r + 0.022f + 0.011f * F.Sin(q)) + s2 * 0.011f * F.Cos(q)); } cap.Tube(ring, t => 0.0018f, 6, true); }
            Lining(c, "body", hx - 0.05f, hz - 0.05f, y0 + 0.05f, 0x6A1A1C); c.RewardAnchor = new Vector3(0, 0.42f, 0); c.LightPos = new Vector3(0, 0.42f, 0);
            c.Move = p =>
            {
                float pull = CasePose.Part(p.Unlock, 0.04f, 0.42f), slip = CasePose.Part(p.Unlock, 0.40f, 0.78f), pop = CasePose.Snap(p.Unlock, 0.78f, 1f), sway = p.Shake * 5f + p.Hover * 2f;
                for (int k = 0; k < 6; k++) p.Turn("loop" + k, sway * Hum(p.Time, 5f, k) * 0.6f, 0, 0, Vector3.Zero, 1f - 0.72f * CasePose.Part(pull, 0.08f * k, 0.5f + 0.08f * k));
                p.Turn("bow", -30f * slip, 160f * slip, 0, new Vector3(0.75f * slip * slip, 0.62f * F.Sin(slip * 0.5f * F.Pi) , 0.35f * slip), 1f - F.Pow(slip, 3f) * 0.999f);
                float f = slip; p.Turn("rib_f", -70f * f * (1 - 0.0f), 0, 0, new Vector3(0, -0.30f * f * f, 0.10f * f), 1f - 0.999f * F.Pow(f, 4f)); p.Turn("rib_l", 0, 0, -70f * f, new Vector3(-0.10f * f, -0.30f * f * f, 0), 1f - 0.999f * F.Pow(f, 4f)); p.Turn("rib_r", 0, 0, 70f * f, new Vector3(0.10f * f, -0.30f * f * f, 0), 1f - 0.999f * F.Pow(f, 4f));
                p.Turn("lid", -(104f * p.Open + 4f * pop * (1 - p.Open) + p.Shake * 2.2f * Math.Max(0, Hum(p.Time, 9f)) + 0.3f * p.Hover), 0, 0);
            };
            return c;
        }

        // ------------------------------------------------------------------ halloween: carved pumpkin in iron bands

        static CaseModel PumpkinChest()
        {
            var c = new CaseModel { Radius = 0.80f, Height = 0.98f, UnlockTime = 1.4f, Clicks = new[] { 0.18f, 0.55f, 0.88f }, LightColor = new Vector3(1f, 0.46f, 0.10f), IdleLight = 0.45f };
            const float cy = 0.40f, R0 = 0.60f, H0 = 0.40f, cut = 0.225f; // cut: height of the lid line above the centre
            Func<float, float> rib = a => { float k = F.Abs(F.Sin(a * 5f + 0.3f * F.Sin(a * 2f))); return 1f - 0.105f * F.Pow(1f - k, 1.7f) + 0.018f * F.Sin(a * 3f + 1f); };
            Func<float, float, float, Vector3> S = (y, a, k) => { float q = F.Clamp(y / H0, -1f, 1f), r = R0 * F.Pow(Math.Max(0f, 1f - F.Pow(F.Abs(q), 2.5f)), 0.42f) * F.Lerp(rib(a), 1f, 0.35f * F.Pow(F.Abs(q), 4f)) * k; return new Vector3(r * F.Sin(a), y * F.Lerp(1f, k, 0.6f) - 0.05f * F.Smooth(0.55f, 1f, F.Abs(q)) * Math.Sign(y) * F.Smooth(0.5f, 0f, r / R0), r * F.Cos(a)); };
            var skin = new StudioMaterial { Tex = "fabric_velvet", Tint = new Vector3(3.5f, 0.98f, 0.06f), Saturation = 0f, Scale = 4f, Rough = 0.55f, Bump = 0.08f, Coat = 0.35f, Dirt = 1f, Carve = 1 };
            var cap = new StudioMaterial { Tex = "fabric_velvet", Tint = skin.Tint, Saturation = 0f, Scale = 4f, Rough = 0.55f, Bump = 0.08f, Coat = 0.35f, Dirt = 1f };
            var iron = new StudioMaterial { Tex = "iron_black", Tint = new Vector3(0.55f), Metal = 1f, Scale = 1.6f, Rough = 1.25f, Bump = 1.2f, Wear = 1f, WearTint = new Vector3(0.46f), WearRough = 0.34f, Dirt = 1f }; var stem = new StudioMaterial { Tex = "wood_dark", Tint = new Vector3(1.6f, 1.75f, 0.95f), Scale = 2.2f, Rough = 1.3f, Bump = 1.6f, Dirt = 1f };
            c.Part("body", new Vector3(0, cy, 0)); c.Part("lid", new Vector3(0, cy + cut, -0.50f)); var gro = new Func<Vector3, float>(p => { float a = F.Atan2(p.X, p.Z); return F.Lerp(0.55f, 1f, F.Smooth(0.90f, 0.985f, rib(a))) * F.Lerp(0.4f, 1f, F.Smooth(-0.40f, -0.25f, p.Y)); });
            Func<float, float> ry = u => F.Lerp(-H0 * 0.985f, cut, u);
            // rind in layers, so the cut face has depth
            for (int k = 0; k < 7; k++)
            {
                float t = k / 6f; var m = k == 0 ? skin : new StudioMaterial { Tex = "fabric_velvet", Tint = Vector3.Lerp(new Vector3(3.2f, 1.7f, 0.35f), new Vector3(3.3f, 2.2f, 0.8f), t), Saturation = 0f, Scale = 1.4f, Rough = 0.95f, Bump = 0.4f, Carve = k + 1, Emissive = new Vector3(0.9f, 0.30f, 0.03f) * (0.25f + 0.75f * t), Animated = true };
                var h = c.On("body", m); h.Mask = k == 0 ? 0f : 1f; if (k == 0) h.AoAt = gro; float kk = 1f - 0.085f * t; if (k == 0 || k == 6) h.Surface((u, v) => S(ry(u), v * F.TwoPi, kk), 56, 160); else h.Surface((u, v) => S(F.Lerp(-0.34f, 0.21f, u), (v - 0.5f) * 2.2f, kk), 30, 60);
            }
            var fire = c.On("body", new StudioMaterial { Emissive = new Vector3(6f, 1.9f, 0.18f), Animated = true, Tint = new Vector3(0.02f) }); fire.Mask = 1f; fire.Ball(new Vector3(0, -0.14f, 0), new Vector3(0.20f, 0.17f, 0.20f), 24, 14); var rimr = c.On("body", new StudioMaterial { Tex = "fabric_velvet", Tint = new Vector3(3.3f, 2.2f, 0.8f), Saturation = 0f, Rough = 0.9f, Scale = 1.4f }); rimr.Surface((u, v) => { Vector3 a = S(cut, v * F.TwoPi, 1f), e = S(cut, v * F.TwoPi, 0.90f); e.Y = a.Y; return Vector3.Lerp(a, e, u); }, 2, 160);
            // lid
            var lt = Matrix4x4.CreateTranslation(0, -cut, 0.50f); var l = c.On("lid", cap); l.T = lt; l.AoAt = p => gro(p + new Vector3(0, cut, -0.50f)); l.Surface((u, v) => S(F.Lerp(cut + 0.004f, H0 * 0.9995f, 1f - F.Pow(1f - u, 1.8f)), v * F.TwoPi, 1f), 34, 160); var li = c.On("lid", rimrMat()); li.T = lt; li.Surface((u, v) => S(F.Lerp(cut + 0.004f, H0 * 0.98f, u), v * F.TwoPi, 0.90f), 16, 100); li.Surface((u, v) => { Vector3 a = S(cut + 0.004f, v * F.TwoPi, 1f), e = S(cut + 0.004f, v * F.TwoPi, 0.90f); e.Y = a.Y; return Vector3.Lerp(a, e, u); }, 2, 160);
            var sm = c.On("lid", stem); sm.T = lt; sm.Surface((u, v) => { float a = v * F.TwoPi, tw = u * 0.9f, f = 1f + 0.16f * F.Pow(F.Abs(F.Sin(2.5f * a + tw * 2f)), 0.7f), r = (0.055f + 0.075f * F.Pow(1f - u, 4f) + 0.012f * F.Smooth(0.88f, 1f, u)) * f * (u > 0.985f ? (1f - u) / 0.015f : 1f); Vector3 ce = new Vector3(0.10f * u * u, 0.335f + 0.225f * u, -0.055f * u * u); return ce + new Vector3(r * F.Sin(a + tw), 0.03f * u * F.Sin(a), r * F.Cos(a + tw)); }, 40, 60, 0, 0.3f);
            // iron: rim band on body and lid, two bands over the lid, one under the belly, all following the ribs
            Func<float, float, Vector3> skinAt = (y, a) => S(y, a, 1f); var ib = c.On("body", iron); var il = c.On("lid", iron); il.T = lt;
            Action<HardSurface, float, float> hoop = (h, y, w) => { var pt = new List<Vector3>(); var up = new List<Vector3>(); for (int i = 0; i < 120; i++) { float a = i / 120f * F.TwoPi; Vector3 q = skinAt(y, a), n = Vector3.Normalize(new Vector3(q.X, 0, q.Z)); q = new Vector3(q.X, 0, q.Z) * F.Lerp(1f / rib(a), 1f, 0.72f) + Vector3.UnitY * q.Y; pt.Add(q + n * 0.010f); up.Add(n); } h.Strap(pt, up, t => w, 0.016f, true); for (int i = 0; i < 20; i++) { float a = (i + 0.5f) / 20f * F.TwoPi; if (F.Abs(F.Sin(a * 0.5f)) < 0.16f) continue; Vector3 q = pt[(int)((i + 0.5f) * 6)]; h.Dome(q + Vector3.Normalize(new Vector3(q.X, 0, q.Z)) * 0.008f, new Vector3(q.X, 0, q.Z), 0.0095f); } };
            hoop(ib, cut - 0.028f, 0.042f); hoop(il, cut + 0.032f, 0.042f);
            foreach (float az in new[] { 0.62f, -0.62f, F.Pi + 0.62f, F.Pi - 0.62f }) { var pt = new List<Vector3>(); var up = new List<Vector3>(); for (int i = 0; i <= 16; i++) { float y = F.Lerp(cut + 0.03f, H0 * 0.955f, i / 16f); Vector3 q = skinAt(y, az), n = Vector3.Normalize(new Vector3(q.X, 0.35f + 2.2f * F.Smooth(0.6f, 1f, y / H0), q.Z)); pt.Add(q + n * 0.012f); up.Add(n); } il.Strap(pt, up, t => 0.048f * (1f - 0.25f * t), 0.015f); for (int i = 3; i < 16; i += 4) il.Dome(pt[i] + up[i] * 0.007f, up[i], 0.009f);
                pt = new List<Vector3>(); up = new List<Vector3>(); float az2 = az * (F.Abs(az) < 1f ? 1.62f : 1f); for (int i = 0; i <= 22; i++) { float y = F.Lerp(cut - 0.03f, -H0 * 0.93f, i / 22f); Vector3 q = skinAt(y, az2), n = Vector3.Normalize(new Vector3(q.X, -0.9f * F.Smooth(0.5f, 1f, -y / H0), q.Z)); pt.Add(q + n * 0.012f); up.Add(n); } ib.Strap(pt, up, t => 0.048f, 0.015f); for (int i = 3; i < 21; i += 5) ib.Dome(pt[i] + up[i] * 0.007f, up[i], 0.009f); }
            foreach (float x in new[] { 1f, -1f }) ib.Cylinder(new Vector3(x * 0.12f - 0.05f, cut, -0.585f), new Vector3(x * 0.12f + 0.05f, cut, -0.585f), 0.017f, 0.005f);
            // hasp and padlock
            float fz = skinAt(cut, 0).Z + 0.030f; ib.Tube(new[] { new Vector3(-0.022f, cut - 0.030f, fz - 0.012f), new Vector3(-0.022f, cut - 0.030f, fz + 0.022f), new Vector3(0.022f, cut - 0.030f, fz + 0.022f), new Vector3(0.022f, cut - 0.030f, fz - 0.012f) }, t => 0.007f, 8);
            c.Part("hasp", Vector3.Transform(new Vector3(0, cut + 0.045f, fz + 0.002f), lt), "lid"); var hp = c.On("hasp", iron); hp.Box(new Vector3(0, -0.040f, 0.004f), new Vector3(0.034f, 0.052f, 0.006f), 0.005f); hp.Cylinder(new Vector3(-0.038f, 0.010f, 0), new Vector3(0.038f, 0.010f, 0), 0.011f, 0.004f);
            c.Part("lock", new Vector3(0, cy + cut - 0.040f, fz + 0.020f)); var lk = c.On("lock", iron); lk.T = Matrix4x4.CreateTranslation(0, -0.085f, 0.004f); var pad = new List<Vector2>(); for (int i = 0; i < 32; i++) { float a = i / 32f * F.TwoPi; pad.Add(new Vector2(0.058f * F.SPow(F.Cos(a), 0.75f), 0.056f * F.SPow(F.Sin(a), 0.75f))); } lk.Prism(pad, 0.022f, 0.010f, 4, true); var key = c.On("lock", new StudioMaterial { Tint = new Vector3(0.005f), Rough = 1f }); key.Dome(new Vector3(0, -0.078f, 0.0262f), Vector3.UnitZ, 0.0085f, 0.1f); key.Box(new Vector3(0, -0.094f, 0.0264f), new Vector3(0.0035f, 0.014f, 0.001f), 0.0009f, 1);
            c.Part("shackle", new Vector3(0.034f, -0.045f, 0.004f), "lock"); var sh = c.On("shackle", iron); var arc = new List<Vector3> { new Vector3(0, -0.01f, 0) }; for (int i = 0; i <= 14; i++) { float a = i / 14f * F.Pi; arc.Add(new Vector3(-0.034f + 0.034f * F.Cos(a), 0.016f + 0.034f * F.Sin(a), 0)); } arc.Add(new Vector3(-0.068f, -0.004f, 0)); sh.Tube(arc, t => 0.0085f, 10);
            c.RewardAnchor = new Vector3(0, 0.56f, 0); c.LightPos = new Vector3(0, 0.50f, 0);
            c.Move = p =>
            {
                float open = CasePose.Snap(p.Unlock, 0.10f, 0.40f), fall = CasePose.Part(p.Unlock, 0.42f, 0.72f), hs = CasePose.Snap(p.Unlock, 0.70f, 1f), sw = p.Shake * 16f * Hum(p.Time, 6f) + p.Hover * 4f * Hum(p.Time, 1.4f);
                p.Turn("shackle", 0, 100f * open, 0, new Vector3(0, 0.016f * open, 0)); p.Turn("lock", 30f * fall, 0, sw * (1 - fall) - 65f * fall, new Vector3(0.10f * fall, -0.50f * fall * fall, 0.30f * fall)); p.Turn("hasp", -80f * hs, 0, 0);
                p.Turn("lid", -(96f * p.Open + p.Shake * 3f * Math.Max(0, Hum(p.Time, 8f)) + 0.6f * p.Hover * (1 + Hum(p.Time, 1.1f))), 0, 0);
            };
            return c;
        }

        static StudioMaterial rimrMat() { return new StudioMaterial { Tex = "fabric_velvet", Tint = new Vector3(3.3f, 2.2f, 0.8f), Saturation = 0f, Rough = 0.95f, Scale = 1.4f }; }
    }
}
