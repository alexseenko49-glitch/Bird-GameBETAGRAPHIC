using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Cases
{
    public static partial class CaseModels
    {
        static StudioMaterial Gem(uint tint) { return new StudioMaterial { Glass = 0.93f, Tint = C(tint) * 1.2f, Rough = 0.05f }; }

        /// <summary>Faceted stone lying on a surface: girdle radius r, seen from dir.</summary>
        static void SetGem(HardSurface h, Vector3 at, Vector3 dir, float r, float depth = 0.55f, float sx = 1f)
        {
            h.M.Append(IconRenderer.Brilliant(), Matrix4x4.CreateScale(r * sx, r * depth, r) * HardSurface.Align(dir) * Matrix4x4.CreateTranslation(at) * h.T);
        }

        static readonly Matrix4x4 UpZ = Matrix4x4.CreateRotationX(-0.5f * F.Pi); // xy outline -> lies flat (z becomes up, y becomes -z)

        static Vector2[] Octagon(float hx, float hz, float c) { return new[] { new Vector2(hx - c, -hz), new Vector2(hx, -hz + c), new Vector2(hx, hz - c), new Vector2(hx - c, hz), new Vector2(-hx + c, hz), new Vector2(-hx, hz - c), new Vector2(-hx, -hz + c), new Vector2(-hx + c, -hz) }; }
        static Vector2[] HalfOctagon(float hx, float hz, float c, float s) { var o = new[] { new Vector2(0.004f, -hz), new Vector2(hx - c, -hz), new Vector2(hx, -hz + c), new Vector2(hx, hz - c), new Vector2(hx - c, hz), new Vector2(0.004f, hz) }; if (s > 0) return o; var r = new Vector2[6]; for (int i = 0; i < 6; i++) r[i] = new Vector2(-o[5 - i].X, o[5 - i].Y); return r; }

        // ------------------------------------------------------------------ epic: black lacquer casket, amethysts, crystal seal

        static CaseModel AmethystCasket()
        {
            var c = new CaseModel { Radius = 0.82f, Height = 0.86f, UnlockTime = 1.5f, Clicks = new[] { 0.10f, 0.45f, 0.62f, 0.80f }, LightColor = new Vector3(0.72f, 0.38f, 1f) };
            var lacquer = new StudioMaterial { Tex = "wood_dark", Tint = new Vector3(0.34f, 0.05f, 0.30f), Scale = 0.9f, Rough = 0.55f, Bump = 0.10f, Coat = 1f, Dirt = 0.6f, Saturation = 0.5f };
            var brass = new StudioMaterial { Tex = "gold_aged", Tint = new Vector3(0.92f, 0.80f, 0.70f), Metal = 1f, Scale = 1.6f, Rough = 0.75f, Bump = 0.35f, Wear = 0.4f, WearTint = new Vector3(1f, 0.82f, 0.55f), WearRough = 0.18f, Dirt = 1f };
            var pearl = new StudioMaterial { Tint = new Vector3(0.62f, 0.55f, 0.74f), Rough = 0.30f, Metal = 0.25f, Coat = 1f, Glitter = 0.35f };
            var gem = Gem(0xA050E8); var lit = new StudioMaterial { Emissive = c.LightColor * 5f, Animated = true, Tint = new Vector3(0.02f) };
            const float hx = 0.64f, hz = 0.44f, ch = 0.13f, y1 = 0.40f;
            c.Part("body", Vector3.Zero); var b = c.On("body", lacquer); b.AoAt = p => F.Lerp(0.5f, 1f, F.Smooth(0.05f, 0.14f, p.Y)) * (p.Y > y1 - 0.10f && F.Abs(p.X) < hx - 0.05f && F.Abs(p.Z) < hz - 0.05f ? 0.45f : 1f);
            Func<float, float, Matrix4x4> flat = (y, _) => UpZ * Matrix4x4.CreateTranslation(0, y, 0);
            b.T = flat(0.205f, 0); b.Prism(Octagon(hx - 0.03f, hz - 0.03f, ch), 0.115f, 0.02f, 4); b.T = flat(0.075f, 0); b.Prism(Octagon(hx + 0.03f, hz + 0.03f, ch + 0.01f), 0.028f, 0.018f, 4); b.T = Matrix4x4.Identity;
            // rim walls
            var o = Octagon(hx, hz, ch); for (int i = 0; i < 8; i++) { Vector2 a = o[i], e = o[(i + 1) % 8], m = (a + e) * 0.5f, d = e - a; float l = d.Length(); b.T = Matrix4x4.CreateRotationY(F.Atan2(d.Y, d.X)) * Matrix4x4.CreateTranslation(m.X * 0.972f, y1 - 0.040f, -m.Y * 0.966f); b.Box(Vector3.Zero, new Vector3(l * 0.5f + 0.004f, 0.045f, 0.018f), 0.008f, 3, 1); } b.T = Matrix4x4.Identity;
            var t = c.On("body", brass); t.AoAt = b.AoAt;
            Action<HardSurface, Vector2[], float, float> trim = (h, ol, y, r) => { var pts = new List<Vector3>(); for (int i = 0; i < ol.Length; i++) { Vector2 a = ol[i], e = ol[(i + 1) % ol.Length]; for (int k = 0; k < 6; k++) { Vector2 q = Vector2.Lerp(a, e, 0.02f + 0.96f * k / 5f); pts.Add(new Vector3(q.X, y, -q.Y)); } } h.Tube(pts, u => r, 8, true, 0.5f); };
            trim(t, Octagon(hx - 0.022f, hz - 0.022f, ch), 0.108f, 0.0085f); trim(t, Octagon(hx - 0.022f, hz - 0.022f, ch), 0.312f, 0.0065f); trim(t, Octagon(hx + 0.004f, hz + 0.004f, ch), y1 + 0.002f, 0.007f);
            foreach (float sx in new[] { 1f, -1f }) foreach (float sz in new[] { 1f, -1f }) { t.Ball(new Vector3(sx * (hx - 0.09f), 0.028f, sz * (hz - 0.09f)), new Vector3(0.042f, 0.030f, 0.042f)); t.Dome(new Vector3(sx * (hx - 0.09f), 0.045f, sz * (hz - 0.09f)), Vector3.UnitY, 0.034f, 0.4f, 16); }
            // inlaid vines of mother of pearl and set stones, front and back; one stone per chamfer
            var pe = c.On("body", pearl); var g = c.On("body", gem); 
            foreach (float s in new[] { 1f, -1f })
            {
                float zf = s * (hz - 0.029f); Vector3 n = new Vector3(0, 0, s);
                SetGem(g, new Vector3(0, 0.21f, zf + s * 0.010f), n, 0.052f, 0.6f, 1f); Bezel(t, new Vector3(0, 0.21f, zf + s * 0.006f), n, 0.057f, 0.007f);
                foreach (float d in new[] { 1f, -1f })
                {
                    SetGem(g, new Vector3(d * 0.30f, 0.21f, zf + s * 0.008f), n, 0.030f, 0.6f, 1f); Bezel(t, new Vector3(d * 0.30f, 0.21f, zf + s * 0.005f), n, 0.034f, 0.005f);
                    for (int k = 0; k < 3; k++) { var v = new List<Vector3>(); float ph = k * 1.3f; for (int i = 0; i <= 20; i++) { float u = i / 20f; v.Add(new Vector3(d * F.Lerp(0.075f, 0.45f, u), 0.21f + (k - 1) * 0.020f + 0.045f * F.Sin(u * 9f + ph) * F.Sin(u * F.Pi), zf + s * 0.0012f)); } pe.Tube(v, u => 0.0032f * F.Sin(F.Pi * F.Lerp(0.1f, 0.95f, u)), 6);
                        for (int i = 2; i < 20; i += 3) { Vector3 q = v[i]; float a = (i * 2.4f + k) % 6.28f; pe.T = Matrix4x4.CreateScale(0.021f, 0.0085f, 0.0025f) * Matrix4x4.CreateRotationZ(a) * Matrix4x4.CreateTranslation(q + new Vector3(F.Cos(a), F.Sin(a), 0) * 0.018f); pe.Ball(Vector3.Zero, Vector3.One, 10, 6); } pe.T = Matrix4x4.Identity; }
                }
                foreach (float d in new[] { 1f, -1f }) { Vector3 q = new Vector3(d * (hx - 0.03f - ch * 0.5f), 0.21f, s * (hz - 0.03f - ch * 0.5f)), nn = Vector3.Normalize(new Vector3(d, 0, s)); SetGem(g, q + nn * 0.007f, nn, 0.036f, 0.6f, 0.8f); Bezel(t, q + nn * 0.004f, nn, 0.040f, 0.0055f); }
            }
            var inner = c.On("body", new StudioMaterial { Tex = "fabric_velvet", Tint = C(0x3A1450) * 2f, Saturation = 0f, Scale = 3f, Sheen = 1f }); inner.Ao = 0.7f; inner.T = flat(0.318f, 0); inner.Prism(Octagon(hx - 0.05f, hz - 0.05f, ch - 0.02f), 0.010f, 0.009f, 2);
            var lg = c.On("body", lit); lg.Mask = 1f; lg.Ball(new Vector3(0, 0.330f, 0), new Vector3(0.38f, 0.012f, 0.24f), 24, 6);
            // two lid halves that swing out sideways
            for (int s = 1; s >= -1; s -= 2)
            {
                string n = s > 0 ? "half_r" : "half_l"; c.Part(n, new Vector3(s * (hx + 0.004f), y1 + 0.012f, 0)); var back = Matrix4x4.CreateTranslation(-s * (hx + 0.004f), -(y1 + 0.012f), 0); var h = c.On(n, lacquer); var hb = c.On(n, brass); var hg = c.On(n, gem);
                float[] w = { 0f, 0.10f, 0.20f }, y = { y1 + 0.052f, y1 + 0.118f, y1 + 0.172f }, th = { 0.040f, 0.030f, 0.026f };
                for (int k = 0; k < 3; k++) { h.T = flat(y[k], 0) * back; h.Prism(HalfOctagon(hx - w[k], hz - w[k] * 0.9f, ch * (1f - 0.15f * k), s), th[k], 0.014f, 4); hb.T = back; var ho = HalfOctagon(hx - w[k] - 0.004f, hz - w[k] * 0.9f - 0.004f, ch * (1f - 0.15f * k), s); var pts = new List<Vector3>(); for (int i = 0; i < 5; i++) for (int q = 0; q < 6; q++) { Vector2 v = Vector2.Lerp(ho[i], ho[i + 1], 0.02f + 0.96f * q / 5f); pts.Add(new Vector3(v.X, y[k] + th[k] - 0.004f, -v.Y)); } hb.Tube(pts, u => 0.0055f, 8, false, 0.5f); }
                hg.T = back; hb.T = back; foreach (float z in new[] { 0.20f, 0f, -0.20f }) { Vector3 q = new Vector3(s * 0.485f, y1 + 0.149f, z); SetGem(hg, q + new Vector3(0, 0.005f, 0), Vector3.UnitY, 0.026f); Bezel(hb, q + new Vector3(0, 0.002f, 0), Vector3.UnitY, 0.030f, 0.005f); }
                // claw half that grips the crystal
                for (int k = 0; k < 2; k++) { float a = (k == 0 ? 0.8f : -0.8f); var v = new List<Vector3>(); for (int i = 0; i <= 10; i++) { float u = i / 10f; v.Add(new Vector3(s * F.Cos(a) * (0.115f - 0.055f * u * u + 0.02f * F.Sin(u * F.Pi)), y1 + 0.195f + 0.13f * u, F.Sin(a) * (0.115f - 0.055f * u * u + 0.02f * F.Sin(u * F.Pi)))); } hb.Tube(v, u => 0.013f * (1f - 0.65f * u), 8, false, 0.4f); }
            }
            // the seal: a tall amethyst crystal in a turning brass collar
            c.Part("seal", new Vector3(0, y1 + 0.200f, 0)); var sb = c.On("seal", brass); sb.Lathe(new[] { new Vector2(0.001f, 0.0f), new Vector2(0.085f, 0f), new Vector2(0.092f, 0.006f), new Vector2(0.092f, 0.022f), new Vector2(0.080f, 0.030f), new Vector2(0.060f, 0.036f), new Vector2(0.001f, 0.036f) }, 48, null, 0.4f); for (int i = 0; i < 12; i++) { float a = i / 12f * F.TwoPi; sb.Dome(new Vector3(0.092f * F.Sin(a), 0.013f, 0.092f * F.Cos(a)), new Vector3(F.Sin(a), 0, F.Cos(a)), 0.0075f); }
            var cr = c.On("seal", gem); Crystal(cr, new Vector3(0, 0.030f, 0), 0.058f, 0.205f, 0f, 0f); for (int i = 0; i < 5; i++) { float a = i * 1.257f + 0.4f; Crystal(cr, new Vector3(0.038f * F.Sin(a), 0.030f, 0.038f * F.Cos(a)), 0.024f, 0.075f + 0.035f * F.Hash(i, 3), a, 0.36f); }
            c.RewardAnchor = new Vector3(0, 0.36f, 0); c.LightPos = new Vector3(0, 0.42f, 0);
            c.Move = p =>
            {
                float turn = CasePose.Snap(p.Unlock, 0.05f, 0.55f), rise = CasePose.Part(p.Unlock, 0.55f, 0.95f), o = p.Open;
                p.Turn("seal", 0, 180f * turn + p.Shake * 14f * Hum(p.Time, 6f) + 6f * p.Hover * Hum(p.Time, 0.5f), 0, new Vector3(0, 0.05f * rise + 0.62f * o + 0.012f * p.Hover, -0.35f * o), 1f - 0.45f * o);
                float j = p.Shake * 1.8f * Math.Max(0, Hum(p.Time, 12f)); p.Turn("half_r", 0, 0, -(112f * o + j + 3f * rise)); p.Turn("half_l", 0, 0, 112f * o + j + 3f * rise);
            };
            return c;
        }

        static void Bezel(HardSurface h, Vector3 at, Vector3 n, float r, float t)
        {
            var m = HardSurface.Align(n); var p = new List<Vector3>(); for (int i = 0; i < 28; i++) { float a = i / 28f * F.TwoPi; p.Add(at + Vector3.TransformNormal(new Vector3(F.Sin(a) * r, 0, F.Cos(a) * r), m)); }
            h.Tube(p, u => t, 8, true, 0.4f);
        }

        /// <summary>Six-sided crystal with a slanted point, flat facets.</summary>
        static void Crystal(HardSurface h, Vector3 foot, float r, float len, float az, float lean)
        {
            var T = Matrix4x4.CreateRotationX(lean) * Matrix4x4.CreateRotationY(az) * Matrix4x4.CreateTranslation(foot) * h.T; var m = h.M; Vector3 tip = new Vector3(r * 0.12f, len, 0);
            Action<Vector3, Vector3, Vector3, Vector3?> f = (a, b, c, d) => { Vector3 n = Vector3.Normalize(Vector3.Cross(b - a, c - a)); if (Vector3.Dot(n, new Vector3(a.X + b.X + c.X, 0, a.Z + b.Z + c.Z)) < 0) n = -n; n = Vector3.Normalize(Vector3.TransformNormal(n, T)); int i = m.AddVertex(Vector3.Transform(a, T), n, Vector2.Zero, Vector4.One); m.AddVertex(Vector3.Transform(b, T), n, Vector2.Zero, Vector4.One); m.AddVertex(Vector3.Transform(c, T), n, Vector2.Zero, Vector4.One); m.AddTriangle(i, i + 1, i + 2); if (d.HasValue) { m.AddVertex(Vector3.Transform(d.Value, T), n, Vector2.Zero, Vector4.One); m.AddTriangle(i, i + 2, i + 3); } };
            for (int i = 0; i < 6; i++) { float a = i / 6f * F.TwoPi, b = (i + 1) / 6f * F.TwoPi, sa = (i & 1) == 0 ? 0.62f : 0.70f, sb = (i & 1) == 0 ? 0.70f : 0.62f; Vector3 p = new Vector3(F.Sin(a), 0, F.Cos(a)) * r, q = new Vector3(F.Sin(b), 0, F.Cos(b)) * r, up = Vector3.UnitY; f(p * 0.86f, q * 0.86f, q + up * len * sb, p + up * len * sa); f(p + up * len * sa, q + up * len * sb, tip, null); }
        }

        // ------------------------------------------------------------------ mythic: black iron reliquary, glowing seams, ridge clamps

        static CaseModel IronReliquary()
        {
            var c = new CaseModel { Radius = 0.84f, Height = 1.04f, UnlockTime = 1.6f, Clicks = new[] { 0.14f, 0.38f, 0.62f, 0.9f }, LightColor = new Vector3(1.7f, 0.30f, 0.09f), IdleLight = 0.42f };
            var iron = new StudioMaterial { Tex = "iron_black", Tint = new Vector3(0.42f, 0.40f, 0.40f), Metal = 1f, Scale = 1.3f, Rough = 1.35f, Bump = 1.3f, Wear = 0.72f, WearTint = new Vector3(0.26f, 0.25f, 0.25f), WearRough = 0.34f, Dirt = 1.1f };
            var steel = new StudioMaterial { Tex = "steel_worn", Tint = new Vector3(0.42f, 0.40f, 0.40f), Metal = 1f, Scale = 2f, Rough = 1.0f, Wear = 1.0f, WearTint = new Vector3(0.62f, 0.60f, 0.58f), WearRough = 0.25f };
            var ember = new StudioMaterial { Emissive = new Vector3(3.6f, 0.05f, 0.008f), Animated = true, Ember = true, Tint = new Vector3(0.05f), Rough = 0.8f }; var gem = Gem(0xD01018);
            const float hx = 0.56f, hz = 0.37f, y0 = 0.09f, y1 = 0.47f, ry = 0.80f; float pitch = F.Atan2(ry - y1, hz);
            c.Part("body", Vector3.Zero); var b = c.On("body", iron); b.AoAt = BoxAo(hx - 0.05f, hz - 0.05f, y0, y1); Tray(b, hx, hz, y0, y1, 0.022f, 0.010f);
            b.Box(new Vector3(0, 0.050f, 0), new Vector3(hx + 0.050f, 0.040f, hz + 0.050f), 0.018f, 4, 4); b.Box(new Vector3(0, 0.098f, 0), new Vector3(hx + 0.026f, 0.014f, hz + 0.026f), 0.009f, 3, 3);
            foreach (float s in new[] { 1f, -1f }) { b.Box(new Vector3(0, y1 + 0.004f, s * hz), new Vector3(hx + 0.030f, 0.020f, 0.022f), 0.010f, 3, 3); b.Box(new Vector3(s * hx, y1 + 0.004f, 0), new Vector3(0.022f, 0.020f, hz + 0.030f), 0.010f, 3, 3); }
            var st = c.On("body", steel); st.AoAt = b.AoAt; var em = c.On("body", ember); em.Mask = 1f; var g = c.On("body", gem);
            // corner buttresses with spires
            foreach (float sx in new[] { 1f, -1f }) foreach (float sz in new[] { 1f, -1f })
                {
                    float x = sx * (hx + 0.012f), z = sz * (hz + 0.012f); b.Box(new Vector3(x, 0.30f, z), new Vector3(0.040f, 0.24f, 0.040f), 0.010f, 3); b.Box(new Vector3(x, 0.545f, z), new Vector3(0.048f, 0.014f, 0.048f), 0.007f, 3); b.Box(new Vector3(x, 0.17f, z), new Vector3(0.046f, 0.010f, 0.046f), 0.006f, 2);
                    b.T = Matrix4x4.CreateRotationY(0.25f * F.Pi) * Matrix4x4.CreateTranslation(x, 0.555f, z); b.Lathe(new[] { new Vector2(0.056f, 0f), new Vector2(0.050f, 0.012f), new Vector2(0.004f, 0.20f), new Vector2(0.0001f, 0.205f) }, 4, null, 0.6f); b.T = Matrix4x4.Identity; st.Ball(new Vector3(x, 0.765f, z), new Vector3(0.012f, 0.016f, 0.012f), 12, 8);
                }
            // pointed arch windows: glow behind iron tracery
            Action<Vector3, Vector3, float, float> window = (at, right, w, h) =>
            {
                Vector3 n = Vector3.Cross(right, Vector3.UnitY); if (Vector3.Dot(n, at) < 0) n = -n; Func<float, Vector2> arch = t => { if (t < 0.25f) return new Vector2(-w, F.Lerp(-h, 0.1f * h, t * 4f)); if (t > 0.75f) return new Vector2(w, F.Lerp(0.1f * h, -h, (t - 0.75f) * 4f)); float u = (t - 0.25f) * 2f; float a = F.Min(u, 1 - u) * 2f; float xx = w * (1f - 0.5f * a * a - 0.5f * a), yy = 0.1f * h + (h * 0.9f) * F.Sin(a * 0.5f * F.Pi); return new Vector2(u < 0.5f ? -xx : xx, yy); };
                Func<Vector2, float, Vector3> P = (q, o) => at + right * q.X + Vector3.UnitY * q.Y + n * o; var rim = new List<Vector3>(); for (int i = 0; i <= 40; i++) rim.Add(P(arch(i / 40f), 0.010f)); rim.Add(P(new Vector2(-w, -h), 0.010f)); b.Tube(rim, u => 0.0125f, 8, false, 0.7f);
                em.Surface((u, v) => { Vector2 q = arch(u); return P(Vector2.Lerp(new Vector2(0, -h * 0.2f), q, v), 0.0035f); }, 40, 3);
                b.Tube(new[] { P(new Vector2(0, -h), 0.008f), P(new Vector2(0, h * 0.98f), 0.008f) }, u => 0.0085f, 8, false, 0.7f); var ci = new List<Vector3>(); for (int i = 0; i < 20; i++) { float a = i / 20f * F.TwoPi; ci.Add(P(new Vector2(F.Cos(a) * w * 0.42f, h * 0.38f + F.Sin(a) * w * 0.42f), 0.010f)); } b.Tube(ci, u => 0.007f, 8, true, 0.7f);
                foreach (float y in new[] { -0.55f, -0.05f }) b.Tube(new[] { P(new Vector2(-w, y * h), 0.007f), P(new Vector2(w, y * h), 0.007f) }, u => 0.0062f, 8, false, 0.7f);
            };
            foreach (float s in new[] { 1f, -1f }) { foreach (float x in new[] { -0.33f, 0.33f }) window(new Vector3(x, 0.285f, s * (hz + 0.001f)), Vector3.UnitX, 0.095f, 0.135f); window(new Vector3(s * (hx + 0.001f), 0.285f, 0), Vector3.UnitZ, 0.105f, 0.135f); }
            // glowing seams along base and eaves
            foreach (float s in new[] { 1f, -1f }) { em.Box(new Vector3(0, 0.1155f, s * (hz + 0.004f)), new Vector3(hx - 0.03f, 0.0040f, 0.003f), 0.002f, 1, 2); em.Box(new Vector3(0, y1 - 0.021f, s * (hz + 0.003f)), new Vector3(hx - 0.03f, 0.0040f, 0.003f), 0.002f, 1, 2); em.Box(new Vector3(s * (hx + 0.004f), 0.1155f, 0), new Vector3(0.003f, 0.0040f, hz - 0.03f), 0.002f, 1, 2); }
            // front medallion: wing-shaped escutcheon with a ruby
            b.T = Matrix4x4.CreateTranslation(0, 0.285f, hz + 0.008f); var md = new List<Vector2>(); for (int i = 0; i < 40; i++) { float a = i / 40f * F.TwoPi, r = 0.105f * (1f + 0.16f * F.Cos(4f * a)); md.Add(new Vector2(F.Cos(a), F.Sin(a)) * r); } b.Prism(md, 0.012f, 0.007f, 3, true); b.T = Matrix4x4.Identity; Bezel(st, new Vector3(0, 0.285f, hz + 0.022f), Vector3.UnitZ, 0.052f, 0.009f); SetGem(g, new Vector3(0, 0.285f, hz + 0.024f), Vector3.UnitZ, 0.046f, 0.7f); for (int i = 0; i < 8; i++) { float a = (i + 0.5f) / 8f * F.TwoPi; st.Dome(new Vector3(0.088f * F.Cos(a), 0.285f + 0.088f * F.Sin(a), hz + 0.020f), Vector3.UnitZ, 0.0085f); }
            // gable ends
            foreach (float s in new[] { 1f, -1f }) { b.T = Matrix4x4.CreateRotationY(0.5f * F.Pi) * Matrix4x4.CreateTranslation(s * (hx - 0.012f), 0, 0); b.Prism(new[] { new Vector2(-hz + 0.01f, y1 + 0.01f), new Vector2(hz - 0.01f, y1 + 0.01f), new Vector2(0, ry - 0.022f) }, 0.014f, 0.006f, 2); b.T = Matrix4x4.Identity; Vector3 q = new Vector3(s * (hx + 0.003f), y1 + 0.12f, 0); var ci = new List<Vector3>(); for (int i = 0; i < 28; i++) { float a = i / 28f * F.TwoPi; ci.Add(q + new Vector3(0, F.Sin(a), F.Cos(a)) * 0.062f); } b.Tube(ci, u => 0.010f, 8, true, 0.7f); em.T = HardSurface.Align(new Vector3(s, 0, 0)) * Matrix4x4.CreateTranslation(q); em.Lathe(new[] { new Vector2(0.060f, 0), new Vector2(0.001f, 0.001f) }, 24); em.T = Matrix4x4.Identity; for (int k = 0; k < 4; k++) { float a = k / 4f * F.TwoPi + 0.785f; b.Tube(new[] { q, q + new Vector3(0, F.Sin(a), F.Cos(a)) * 0.062f }, u => 0.0065f, 6, false, 0.6f); } }
            // roof leaves, hinged at the eaves
            float len = F.Sqrt((ry - y1) * (ry - y1) + hz * hz) - 0.006f;
            for (int s = 1; s >= -1; s -= 2)
            {
                string n = s > 0 ? "roof_f" : "roof_b"; c.Part(n, new Vector3(0, y1 + 0.022f, s * (hz + 0.012f))); var r = c.On(n, iron); var e = c.On(n, ember); e.Mask = 1f; var rs = c.On(n, steel);
                var lean = Matrix4x4.CreateRotationX(s * -(0.5f * F.Pi - (0.5f * F.Pi - pitch)) + (s > 0 ? 0 : 0)); // panel in the xy plane leaning inwards
                lean = Matrix4x4.CreateRotationX(-s * (0.5f * F.Pi - pitch)); r.T = lean; e.T = lean; rs.T = lean; r.Box(new Vector3(0, len * 0.5f, 0), new Vector3(hx + 0.028f, len * 0.5f, 0.014f), 0.008f, 3, 4);
                // overlapping iron shingles
                for (int row = 0; row < 4; row++) for (int i = 0; i < 9; i++) { float w = (hx * 2f + 0.05f) / 9f, x = -hx - 0.025f + (i + 0.5f) * w + ((row & 1) == 0 ? 0 : w * 0.22f) * ((i & 1) == 0 ? 1 : -1) * 0.3f, y = 0.055f + row * 0.107f + 0.006f * F.Hash(i, row); r.T = Matrix4x4.CreateRotationX(s * -0.045f) * Matrix4x4.CreateTranslation(x, y, s * 0.021f) * lean; r.Box(Vector3.Zero, new Vector3(w * 0.485f, 0.058f, 0.0065f), 0.005f, 2); }
                r.T = lean; foreach (float x in new[] { -0.555f, -0.19f, 0.19f, 0.555f }) { r.Box(new Vector3(x, len * 0.5f, s * 0.034f), new Vector3(0.024f, len * 0.5f, 0.010f), 0.006f, 3, 3); for (int k = 0; k < 5; k++) rs.Dome(new Vector3(x, 0.04f + k * len * 0.225f, s * 0.044f), new Vector3(0, 0, s), 0.0095f); }
                foreach (float x in new[] { -0.372f, 0f, 0.372f }) e.Box(new Vector3(x, len * 0.5f, s * 0.0145f), new Vector3(0.150f, len * 0.46f, 0.0005f), 0.0004f, 1);
            }
            // ridge clamps: iron claws that grip over the ridge
            for (int i = 0; i < 3; i++)
            {
                string n = "claw" + i; float x = (i - 1) * 0.372f; c.Part(n, new Vector3(x, ry + 0.022f, -0.02f)); var r = c.On(n, steel); var v = new List<Vector3>(); for (int k = 0; k <= 18; k++) { float t = k / 18f; v.Add(new Vector3(0, 0.038f * F.Sin(t * F.Pi) - 0.155f * F.Pow(t, 1.5f) + 0.004f, 0.02f + 0.175f * F.Pow(t, 0.8f))); } r.Tube(v, t => 0.020f * (1f - 0.62f * t), 10, false, 0.5f); r.Cylinder(new Vector3(-0.034f, 0.004f, 0.016f), new Vector3(0.034f, 0.004f, 0.016f), 0.018f, 0.005f); SetGem(c.On(n, gem), new Vector3(0, 0.043f, 0.070f), Vector3.Normalize(new Vector3(0, 1, 0.3f)), 0.017f);
            }
            b.Cylinder(new Vector3(-hx - 0.04f, ry + 0.004f, 0), new Vector3(hx + 0.04f, ry + 0.004f, 0), 0.017f, 0.006f, 12); foreach (float s in new[] { 1f, -1f }) { b.T = Matrix4x4.CreateTranslation(s * (hx + 0.012f), ry + 0.012f, 0); b.Lathe(new[] { new Vector2(0.030f, 0f), new Vector2(0.034f, 0.014f), new Vector2(0.018f, 0.034f), new Vector2(0.024f, 0.052f), new Vector2(0.004f, 0.165f), new Vector2(0.0001f, 0.17f) }, 12, null, 0.5f); b.T = Matrix4x4.Identity; }
            em.Ball(new Vector3(0, y0 + 0.06f, 0), new Vector3(hx * 0.75f, 0.03f, hz * 0.75f), 24, 8);
            c.RewardAnchor = new Vector3(0, 0.40f, 0); c.LightPos = new Vector3(0, 0.44f, 0);
            c.Move = p =>
            {
                for (int i = 0; i < 3; i++) { int k = i == 0 ? 0 : i == 1 ? 2 : 1; float a = 0.04f + 0.24f * k; p.Turn("claw" + i, -118f * CasePose.Snap(p.Unlock, a, a + 0.34f) - p.Shake * 9f * Math.Max(0, Hum(p.Time, 9f, i * 2f)), 0, 0); }
                float crack = 5f * CasePose.Part(p.Unlock, 0.86f, 1f) + p.Shake * 2.2f * Math.Max(0, Hum(p.Time, 11f)); p.Turn("roof_f", 128f * p.Open + crack, 0, 0); p.Turn("roof_b", -(128f * p.Open + crack), 0, 0);
            };
            return c;
        }

        // ------------------------------------------------------------------ legendary: golden nest under a dome of feathers

        static CaseModel GoldenNest()
        {
            var c = new CaseModel { Radius = 0.80f, Height = 1.0f, UnlockTime = 1.5f, OpenTime = 1.3f, Clicks = new[] { 0.10f, 0.50f, 0.86f }, LightColor = new Vector3(1f, 0.72f, 0.25f) };
            var gold = new StudioMaterial { Tex = "gold_aged", Tint = new Vector3(1.22f, 1.02f, 0.80f), Metal = 1f, Scale = 1.5f, Rough = 0.80f, Bump = 0.4f, Wear = 0.5f, WearTint = new Vector3(1f, 0.80f, 0.42f), WearRough = 0.14f, Dirt = 1f };
            var pale = new StudioMaterial { Tex = "gold_aged", Tint = new Vector3(1.35f, 1.28f, 1.20f), Metal = 1f, Scale = 1.8f, Rough = 0.65f, Bump = 0.25f, Wear = 0.4f, WearTint = new Vector3(1f, 0.92f, 0.75f), WearRough = 0.12f, Saturation = 0.75f, Dirt = 1f };
            var gem = Gem(0x18B070); var lit = new StudioMaterial { Emissive = c.LightColor * 6f, Animated = true, Tint = new Vector3(0.02f) };
            c.Part("body", Vector3.Zero); var b = c.On("body", gold); var bp = c.On("body", pale);
            // foot: turned plinth with claws
            b.AoAt = p => F.Lerp(0.5f, 1f, F.Smooth(0.0f, 0.06f, p.Y)); b.Lathe(new[] { new Vector2(0.001f, 0.0f), new Vector2(0.40f, 0.0f), new Vector2(0.415f, 0.008f), new Vector2(0.415f, 0.026f), new Vector2(0.395f, 0.038f), new Vector2(0.33f, 0.046f), new Vector2(0.27f, 0.066f), new Vector2(0.245f, 0.092f), new Vector2(0.26f, 0.112f), new Vector2(0.30f, 0.122f), new Vector2(0.31f, 0.132f), new Vector2(0.30f, 0.144f) }, 72, null, 0.15f);
            for (int i = 0; i < 24; i++) { float a = i / 24f * F.TwoPi; bp.Ball(new Vector3(0.305f * F.Sin(a), 0.132f, 0.305f * F.Cos(a)), new Vector3(0.013f), 12, 8); }
            var g = c.On("body", gem); for (int i = 0; i < 8; i++) { float a = i / 8f * F.TwoPi; Vector3 d = new Vector3(F.Sin(a), 0, F.Cos(a)); SetGem(g, d * 0.418f + Vector3.UnitY * 0.017f, d, 0.016f, 0.6f, 1.6f); }
            // nest: woven golden twigs over a hidden bowl
            Func<float, float> R = y => 0.30f + 0.26f * F.Pow(F.Clamp01((y - 0.12f) / 0.30f), 0.60f); b.AoAt = null; b.Ao = 0.35f; var bowl = new List<Vector2>(); for (int i = 0; i <= 10; i++) { float y = 0.125f + 0.29f * i / 10f; bowl.Add(new Vector2(R(y) - 0.032f, y)); } b.Lathe(bowl, 48); bowl.Reverse(); var bi = new List<Vector2>(); foreach (var q in bowl) bi.Add(new Vector2(q.X - 0.02f, q.Y + 0.01f)); b.Lathe(bi, 48); b.Ao = 1f;
            b.AoAt = p => F.Lerp(0.45f, 1f, F.Smooth(R(Math.Max(0.12f, p.Y)) - 0.045f, R(Math.Max(0.12f, p.Y)) + 0.012f, F.Sqrt(p.X * p.X + p.Z * p.Z))); bp.AoAt = b.AoAt;
            for (int i = 0; i < 118; i++)
            {
                float h0 = F.Hash(i, 1), h1 = F.Hash(i, 2), h2 = F.Hash(i, 3), h3 = F.Hash(i, 4), y0 = 0.135f + 0.285f * F.Pow(h0, 0.85f), a0 = h1 * F.TwoPi, span = (0.7f + 1.3f * h2) * ((i & 1) == 0 ? 1 : -1), tilt = (h3 - 0.5f) * 0.12f; var v = new List<Vector3>();
                for (int k = 0; k <= 12; k++) { float t = k / 12f, a = a0 + span * t, y = F.Clamp(y0 + tilt * (t - 0.5f) * 2f + 0.010f * F.Sin(t * 9f + i), 0.125f, 0.445f), rr = R(y) + 0.014f * F.Sin(t * 12f + i * 1.7f) - 0.006f + 0.016f * h0 * (k == 0 || k == 12 ? 1.8f : 0.6f); v.Add(new Vector3(rr * F.Sin(a), y, rr * F.Cos(a))); }
                float r0 = 0.0065f + 0.0075f * F.Hash(i, 7); ((i % 5) == 0 ? bp : b).Tube(v, t => r0 * (0.55f + 0.45f * F.Sin(F.Pi * F.Lerp(0.12f, 0.88f, t))), 7, false, 0.25f);
            }
            var lg = c.On("body", lit); lg.Mask = 1f; lg.Ball(new Vector3(0, 0.30f, 0), new Vector3(0.36f, 0.05f, 0.36f), 28, 8);
            var egg = c.On("body", pale); egg.AoAt = null; for (int i = 0; i < 3; i++) { float a = i * 2.09f + 0.4f; egg.T = Matrix4x4.CreateRotationX(1.2f) * Matrix4x4.CreateRotationY(a) * Matrix4x4.CreateTranslation(0.17f * F.Sin(a), 0.385f, 0.17f * F.Cos(a)); egg.Ball(Vector3.Zero, new Vector3(0.085f, 0.112f, 0.085f), 24, 16); } egg.T = Matrix4x4.Identity;
            // dome of ten feathers, five inside, five outside; each hinges on the rim of the nest
            const int nf = 10; for (int i = 0; i < nf; i++)
            {
                bool outer = (i & 1) == 0; float a = i / (float)nf * F.TwoPi, rr = outer ? 0.552f : 0.528f; string n = "feather" + i; c.Part(n, new Vector3(rr * F.Sin(a), 0.420f, rr * F.Cos(a))); var f = c.On(n, outer ? gold : pale); var shaft = c.On(n, outer ? pale : gold); var T = Matrix4x4.CreateRotationY(a);
                f.T = T; shaft.T = T; float H = outer ? 0.545f : 0.52f, W = outer ? 0.222f : 0.205f;
                // spine in the plane z (outwards) / y: bulges out, then leans to the apex
                Func<float, Vector3> S = u => new Vector3(0, H * F.Sin(u * 0.5f * F.Pi * 0.97f) * F.Lerp(1f, 1.0f, u), -rr * (1f - F.Cos(u * 0.5f * F.Pi)) * 0.985f + 0.050f * F.Sin(u * F.Pi));
                Func<float, float> wd = u => W * F.Pow(F.Sin(F.Pi * F.Clamp01(0.10f + 0.86f * F.Pow(u, 0.80f))), 0.75f) * (1f - 0.42f * u);
                Func<float, float, Vector3> P = (u, v) =>
                {
                    float s = v * 2 - 1, k = F.Abs(s); float ub = F.Clamp01(u + 0.10f * k * (1 - u)); Vector3 q = S(ub), d = Vector3.Normalize(S(Math.Min(1f, ub + 0.01f)) - S(Math.Max(0f, ub - 0.01f))), nn = Vector3.Normalize(Vector3.Cross(Vector3.UnitX, d)); if (nn.Z + nn.Y < 0) nn = -nn;
                    // barbs: slanted ridges, a few splits at the edge
                    float bar = u * 58f - k * 15f, tooth = F.Abs(bar - F.Floor(bar) - 0.5f) * 2f, split = F.Smooth(0.55f, 1f, k) * F.Smooth(0.35f, 0.0f, F.Abs(F.Sin(u * 11f + i))) * 0.10f; float w = wd(u) * (1f - split);
                    Vector3 around = new Vector3(s * w, 0, 0) - new Vector3(0, 0, 0.55f * w * w * s * s / 0.55f); return q + around + nn * (0.0042f * tooth * F.Smooth(0.02f, 0.2f, k) * (1f - 0.6f * u) + 0.012f * (1 - k * k));
                };
                f.Surface(P, 170, 18, 0.007f, 0.8f);
                var sp = new List<Vector3>(); for (int k = 0; k <= 30; k++) { float u = k / 30f; sp.Add(P(u, 0.5f) + new Vector3(0, 0.002f, 0.003f)); } shaft.Tube(sp, u => 0.0125f * (1f - 0.8f * u) + 0.0015f, 8, false, 0.4f);
                shaft.T = Matrix4x4.CreateRotationY(a); shaft.Cylinder(new Vector3(-0.045f, 0.004f, 0.004f), new Vector3(0.045f, 0.004f, 0.004f), 0.015f, 0.005f, 12); if (outer) SetGem(c.On(n, gem), Vector3.Transform(new Vector3(0, 0.050f, 0.060f), T), Vector3.TransformNormal(Vector3.Normalize(new Vector3(0, 0.15f, 1f)), T), 0.026f, 0.7f, 0.75f);
            }
            // crown piece that locks the tips: a small egg in a ring of leaves
            c.Part("crown", new Vector3(0, 0.955f, 0)); var cp = c.On("crown", pale); cp.Lathe(new[] { new Vector2(0.001f, -0.03f), new Vector2(0.050f, -0.02f), new Vector2(0.074f, 0.0f), new Vector2(0.066f, 0.014f), new Vector2(0.040f, 0.022f), new Vector2(0.032f, 0.034f), new Vector2(0.040f, 0.044f), new Vector2(0.001f, 0.046f) }, 40, null, 0.2f); var cg = c.On("crown", gem); Crystal(cg, new Vector3(0, 0.040f, 0), 0.034f, 0.105f, 0, 0); for (int i = 0; i < 6; i++) { float a = i / 6f * F.TwoPi; cp.Tube(new[] { new Vector3(0.036f * F.Sin(a), 0.036f, 0.036f * F.Cos(a)), new Vector3(0.048f * F.Sin(a), 0.066f, 0.048f * F.Cos(a)), new Vector3(0.034f * F.Sin(a), 0.098f, 0.034f * F.Cos(a)) }, t => 0.008f * (1.1f - 0.8f * t), 8, false, 0.5f); }
            c.RewardAnchor = new Vector3(0, 0.46f, 0); c.LightPos = new Vector3(0, 0.50f, 0);
            c.Move = p =>
            {
                float tw = CasePose.Snap(p.Unlock, 0.04f, 0.50f), up = CasePose.Part(p.Unlock, 0.50f, 0.86f);
                p.Turn("crown", 0, 240f * tw + p.Shake * 20f * Hum(p.Time, 5f) + p.Hover * 8f * Hum(p.Time, 0.4f), 0, new Vector3(0, 0.06f * up + 0.55f * p.Open, -0.45f * p.Open), 1f - 0.6f * p.Open);
                for (int i = 0; i < nf; i++)
                {
                    float a = i / (float)nf * F.TwoPi, order = 0.10f * F.Abs(F.Sin(a * 0.5f + 0.4f)), o = F.Clamp01((p.Open - order) / (1f - order)), ripple = 4f * CasePose.Part(p.Unlock, 0.55f + 0.03f * i, 0.70f + 0.03f * i) + p.Shake * 3f * Math.Max(0, Hum(p.Time, 9f, i * 1.3f)) + p.Hover * 1.2f * (1 + Hum(p.Time, 0.7f, i));
                    float deg = (outerOpen(i) * o + ripple) * F.Deg; p.Turn("feather" + i, Quaternion.CreateFromAxisAngle(new Vector3(F.Cos(a), 0, -F.Sin(a)), deg));
                }
            };
            return c;
        }

        static float outerOpen(int i) { return (i & 1) == 0 ? 84f : 62f; }
    }
}
