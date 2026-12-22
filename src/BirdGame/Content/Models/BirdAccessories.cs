using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>Cosmetic accessory meshes (shop items), fitted to each species' head/neck via BirdAnchors.</summary>
    public static class BirdAccessories
    {
        public static void Attach(BirdModelData model, string id, bool low)
        {
            var a = model.Anchors;
            if (a == null) return;
            int head = model.IndexOf("head"), neck = model.IndexOf("neck");
            if (head < 0 || neck < 0) return;
            float r = a.HeadRadius;
            bool real = model.Realistic; // feather cards, brow shelf and hackles need more clearance
            int seg = low ? 6 : 14;
            var m = new MeshData();
            int parent = head;
            if (!low && Fine(m, a, id, r, real, ref parent, neck)) { BirdSurface.Set(m, BirdSurface.Plain); model.Parts.Add(new BirdPart { Name = id, Parent = parent, Pivot = Vector3.Zero, Mesh = m }); return; }
            switch (id)
            {
                case "acc_top_hat":
                    {
                        Vector3 b = a.HeadTop - new Vector3(0, r * 0.08f, r * 0.1f);
                        Vector4 black = F.Rgb(0x1A1A1E), band = F.Rgb(0xB0202A);
                        MeshKit.Cylinder(m, b, b + Vector3.UnitY * r * 0.06f, r * 1.05f, r * 1.05f, seg, black);
                        MeshKit.Cylinder(m, b, b + Vector3.UnitY * r * 0.25f, r * 0.62f, r * 0.62f, seg, band);
                        MeshKit.Cylinder(m, b + Vector3.UnitY * r * 0.25f, b + Vector3.UnitY * r * 1.05f, r * 0.62f, r * 0.66f, seg, black);
                        Tilt(m, b, -10f);
                        break;
                    }
                case "acc_crown":
                    {
                        Vector3 b = a.HeadTop - new Vector3(0, r * 0.05f, r * 0.05f);
                        Vector4 gold = F.Rgb(0xF2C232), gem = F.Rgb(0xD0203A), gem2 = F.Rgb(0x2A60E0);
                        float cr = r * 0.62f;
                        MeshKit.Tube(m, new[] { b, b + Vector3.UnitY * r * 0.22f }, new[] { cr, cr * 1.05f }, seg, (t, v) => gold, true, true, Vector3.UnitZ);
                        int spikes = 5;
                        for (int i = 0; i < spikes; i++)
                        {
                            float ang = i * F.TwoPi / spikes;
                            Vector3 p = b + new Vector3(F.Sin(ang) * cr, r * 0.2f, F.Cos(ang) * cr);
                            MeshKit.Cylinder(m, p, p + Vector3.UnitY * r * 0.32f, r * 0.13f, r * 0.01f, low ? 3 : 5, gold);
                            MeshKit.Ellipsoid(m, p + Vector3.UnitY * r * 0.36f, new Vector3(r * 0.06f), gold, 5, 3);
                            MeshKit.Ellipsoid(m, b + new Vector3(F.Sin(ang) * cr * 1.04f, r * 0.11f, F.Cos(ang) * cr * 1.04f), new Vector3(r * 0.07f), i % 2 == 0 ? gem : gem2, 5, 3);
                        }
                        break;
                    }
                case "acc_party_hat":
                    {
                        Vector3 b = a.HeadTop - new Vector3(0, r * 0.08f, 0);
                        Vector4 c1 = F.Rgb(0x2A9AE0), c2 = F.Rgb(0xF4D020);
                        var path = new List<Vector3>(); var radii = new List<float>();
                        for (int i = 0; i <= 6; i++) { float t = i / 6f; path.Add(b + Vector3.UnitY * r * 1.3f * t); radii.Add(r * 0.55f * (1 - t) + 0.0005f); }
                        MeshKit.Tube(m, path, radii, seg, (t, v) => ((int)(t * 6 + v * 0) % 2 == 0) ? c1 : c2, true, false, Vector3.UnitZ);
                        MeshKit.Ellipsoid(m, b + Vector3.UnitY * r * 1.33f, new Vector3(r * 0.16f), F.Rgb(0xE83A8A), 7, 5);
                        Tilt(m, b, 12f);
                        break;
                    }
                case "acc_sunglasses":
                    {
                        Vector4 lens = F.Rgb(0x101018), frame = F.Rgb(0x202024);
                        if (real) { RealGlasses(m, a, r, seg, lens, frame); break; }
                        float er = Math.Max(a.EyeRadius * 1.7f, r * 0.18f);
                        for (int s = 0; s < 2; s++)
                        {
                            Vector3 e = s == 0 ? a.EyeL : a.EyeRt;
                            Vector3 outw = Vector3.Normalize(new Vector3(e.X, 0, 0) + Vector3.UnitZ * 0.5f);
                            Vector3 c = e + outw * (a.EyeRadius * 1.05f);
                            MeshKit.Cylinder(m, c - outw * er * 0.1f, c + outw * er * 0.12f, er, er, seg, lens);
                        }
                        Vector3 mid = new Vector3(0, (a.EyeL.Y + a.HeadTop.Y) * 0.5f, Math.Max(a.EyeL.Z, a.HeadFront.Z - r * 0.2f) + er * 0.4f);
                        Vector3 fl = a.EyeL + new Vector3(er * 0.2f, er * 0.6f, er * 0.6f), fr = a.EyeRt + new Vector3(-er * 0.2f, er * 0.6f, er * 0.6f);
                        MeshKit.Tube(m, new[] { fl, mid, fr }, new[] { er * 0.12f, er * 0.12f, er * 0.12f }, 4, (t, v) => frame, true, true, Vector3.UnitY);
                        break;
                    }
                case "acc_headphones":
                    {
                        Vector4 band = F.Rgb(0x2A2A30), cup = F.Rgb(0xE0303A);
                        Vector3 cL = new Vector3(a.EyeL.X + r * 0.15f, a.EyeL.Y, a.EyeL.Z - r * 0.45f);
                        if (real) cL = new Vector3(r * 0.86f, a.EyeL.Y, a.EyeL.Z - r * 0.72f);
                        Vector3 cR = new Vector3(-cL.X, cL.Y, cL.Z);
                        var path = new List<Vector3>(); var radii = new List<float>();
                        for (int i = 0; i <= 10; i++)
                        {
                            float t = i / 10f, ang = (t - 0.5f) * F.Pi;
                            path.Add(new Vector3(F.Sin(ang) * cL.X, cL.Y + F.Cos(ang) * (a.HeadTop.Y - cL.Y + r * (real ? 0.24f : 0.12f)), cL.Z));
                            radii.Add(r * 0.07f);
                        }
                        MeshKit.Tube(m, path, radii, 5, (t, v) => band, true, true, Vector3.UnitZ);
                        MeshKit.Cylinder(m, cL, cL + Vector3.UnitX * r * 0.22f, r * 0.3f, r * 0.26f, seg, cup);
                        MeshKit.Cylinder(m, cR, cR - Vector3.UnitX * r * 0.22f, r * 0.3f, r * 0.26f, seg, cup);
                        break;
                    }
                case "acc_flower":
                    {
                        Vector3 c = a.HeadTop + new Vector3(r * 0.45f, -r * 0.1f, -r * 0.05f);
                        Vector4 petal = F.Rgb(0xF07AB0), mid = F.Rgb(0xF6D030);
                        Vector3 n = Vector3.Normalize(new Vector3(0.7f, 0.7f, 0.1f));
                        if (real) c += n * r * 0.14f;
                        Vector3 t1 = Vector3.Normalize(Vector3.Cross(n, Vector3.UnitZ)), t2 = Vector3.Cross(n, t1);
                        for (int i = 0; i < 5; i++)
                        {
                            float ang = i * F.TwoPi / 5;
                            Vector3 d = t1 * F.Cos(ang) + t2 * F.Sin(ang);
                            var pm = new MeshData();
                            MeshKit.Ellipsoid(pm, Vector3.Zero, new Vector3(r * 0.2f, r * 0.05f, r * 0.12f), petal, low ? 5 : 8, low ? 3 : 5);
                            Matrix4x4 basis = new Matrix4x4(t2.X * 0 + Vector3.Cross(d, n).X, Vector3.Cross(d, n).Y, Vector3.Cross(d, n).Z, 0, n.X, n.Y, n.Z, 0, d.X, d.Y, d.Z, 0, 0, 0, 0, 1);
                            m.Append(pm, basis * Matrix4x4.CreateTranslation(c + d * r * 0.18f));
                        }
                        MeshKit.Ellipsoid(m, c + n * r * 0.03f, new Vector3(r * 0.09f), mid, 6, 4);
                        break;
                    }
                case "acc_scarf":
                    {
                        parent = neck;
                        Vector4 c1 = F.Rgb(0xC8202A), c2 = F.Rgb(0xF2F0EA);
                        Vector3 center = a.NeckMid * 0.55f;
                        Vector3 nd = a.NeckDir;
                        Vector3 u = Vector3.Normalize(Vector3.Cross(nd, Vector3.UnitX)), v = Vector3.Cross(u, nd);
                        float rr = a.NeckRadius * 1.08f;
                        var path = new List<Vector3>(); var radii = new List<float>();
                        for (int i = 0; i <= 16; i++) { float ang = i * F.TwoPi / 16; path.Add(center + (u * F.Cos(ang) + v * F.Sin(ang)) * rr); radii.Add(rr * 0.28f); }
                        MeshKit.Tube(m, path, radii, low ? 4 : 7, (t, vv) => ((int)(t * 8) % 2 == 0) ? c1 : c2, false, false, nd);
                        // hanging end at the front
                        Vector3 front = Vector3.Normalize(Vector3.UnitZ - nd * Vector3.Dot(Vector3.UnitZ, nd));
                        Vector3 s0 = center + front * rr * 1.1f + Vector3.UnitX * rr * 0.3f;
                        var tail = new List<Vector3> { s0, s0 + new Vector3(rr * 0.15f, -rr * 0.9f, rr * 0.25f), s0 + new Vector3(rr * 0.2f, -rr * 1.8f, rr * 0.3f) };
                        MeshKit.Tube(m, tail, new[] { rr * 0.25f, rr * 0.25f, rr * 0.22f }, low ? 4 : 6, (t, vv) => ((int)(t * 4) % 2 == 0) ? c1 : c2, true, true, front, 1f, 1f, 0.35f);
                        break;
                    }
                case "acc_bow_tie":
                    {
                        parent = neck;
                        Vector4 c1 = F.Rgb(0xB0182A);
                        Vector3 nd = a.NeckDir;
                        Vector3 front = Vector3.Normalize(Vector3.UnitZ - nd * Vector3.Dot(Vector3.UnitZ, nd));
                        Vector3 c = a.NeckMid * (real ? 0.75f : 0.35f) + front * a.NeckRadius * (real ? 1.42f : 1.05f);
                        float w = a.NeckRadius * 0.9f;
                        MeshKit.Ellipsoid(m, c, new Vector3(w * 0.22f, w * 0.22f, w * 0.18f), c1, 6, 4);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            var path = new[] { c, c + new Vector3(s * w * 0.6f, w * 0.05f, 0), c + new Vector3(s * w, 0, 0) };
                            MeshKit.Tube(m, path, new[] { w * 0.15f, w * 0.38f, w * 0.42f }, low ? 4 : 6, (t, v) => F.Mul(c1, 0.9f + 0.1f * t), false, true, front, 1f, 1f, 0.35f);
                        }
                        break;
                    }
                default: return;
            }
            BirdSurface.Set(m, BirdSurface.Plain);
            model.Parts.Add(new BirdPart { Name = id, Parent = parent, Pivot = Vector3.Zero, Mesh = m });
        }

        static Vector4 Col(uint hex) { return F.Rgb(hex); }

        /// <summary>Sunglasses folded out as on a shop shelf: both lenses face forward (on a bird they sit at the sides of the head).</summary>
        public static MeshData DisplayGlasses()
        {
            var m = new MeshData(); int p = 0; var a = new BirdAnchors { HeadRadius = 1f, EyeRadius = 0.2f, EyeL = new Vector3(0.42f, 0, 0.75f), EyeRt = new Vector3(-0.42f, 0, 0.75f), EyeAxisL = Vector3.Normalize(new Vector3(0.16f, 0, 1f)), HeadFront = new Vector3(0, 0.02f, 0.98f), HeadTop = Vector3.UnitY };
            Fine(m, a, "acc_sunglasses", 1f, true, ref p, 0); return m;
        }

        /// <summary>Near-view versions: turned, sewn and folded instead of plain cylinders (also used for the item icons). Same places and colours as the simple ones.</summary>
        static bool Fine(MeshData m, BirdAnchors a, string id, float r, bool real, ref int parent, int neck)
        {
            var h = new BirdGame.Content.Cases.HardSurface();
            switch (id)
            {
                case "acc_top_hat":
                    {
                        Vector3 b = a.HeadTop - new Vector3(0, r * 0.08f, r * 0.1f); h.T = Matrix4x4.CreateScale(r) * Matrix4x4.CreateRotationX(-10f * F.Deg) * Matrix4x4.CreateTranslation(b);
                        h.Color = Col(0x1C1C21); Func<int, float, float> curl = (k, t) => 1f;
                        var brim = new List<Vector2>(); for (int i = 0; i <= 10; i++) { float t = i / 10f; brim.Add(new Vector2(F.Lerp(0.58f, 1.06f, t), 0.02f + 0.10f * F.Pow(t, 3f))); } for (int i = 0; i <= 6; i++) { float q = i / 6f * F.Pi; brim.Add(new Vector2(1.06f + 0.022f * F.Sin(q), 0.142f - 0.022f * F.Cos(q))); } for (int i = 10; i >= 0; i--) { float t = i / 10f; brim.Add(new Vector2(F.Lerp(0.58f, 1.06f, t), 0.062f + 0.10f * F.Pow(t, 3f))); } h.Lathe(brim, 56);
                        h.Lathe(new[] { new Vector2(0.615f, 0.05f), new Vector2(0.605f, 0.30f), new Vector2(0.61f, 0.60f), new Vector2(0.645f, 0.92f), new Vector2(0.66f, 1.02f), new Vector2(0.650f, 1.045f), new Vector2(0.62f, 1.055f), new Vector2(0.3f, 1.045f), new Vector2(0.001f, 1.04f) }, 56);
                        h.Color = Col(0xA81C26); h.Lathe(new[] { new Vector2(0.612f, 0.070f), new Vector2(0.632f, 0.080f), new Vector2(0.628f, 0.275f), new Vector2(0.606f, 0.285f) }, 56);
                        foreach (float s in new[] { 1f, -1f }) h.Surface((u, v) => { float w = 0.035f + 0.055f * F.Sin(u * 2.2f), ang = 1.571f + s * (0.02f + 0.32f * u), y = 0.177f + (v * 2 - 1) * w, rr = 0.640f + 0.045f * F.Sin(u * F.Pi) * (1 - 0.4f * (v * 2 - 1) * (v * 2 - 1)); return new Vector3(rr * F.Sin(ang), y, rr * F.Cos(ang)); }, 12, 8, 0.012f);
                        h.Box(new Vector3(0.650f, 0.177f, 0), new Vector3(0.022f, 0.046f, 0.030f), 0.018f); break;
                    }
                case "acc_crown":
                    {
                        Vector3 b = a.HeadTop - new Vector3(0, r * 0.05f, r * 0.05f); h.T = Matrix4x4.CreateScale(r) * Matrix4x4.CreateTranslation(b); Vector4 gold = Col(0xE8B62E); h.Color = gold;
                        h.Lathe(new[] { new Vector2(0.600f, 0f), new Vector2(0.640f, 0.0f), new Vector2(0.650f, 0.012f), new Vector2(0.650f, 0.040f), new Vector2(0.632f, 0.052f), new Vector2(0.632f, 0.165f), new Vector2(0.650f, 0.178f), new Vector2(0.650f, 0.205f), new Vector2(0.638f, 0.216f), new Vector2(0.600f, 0.216f), new Vector2(0.600f, 0f) }, 64);
                        for (int i = 0; i < 8; i++)
                        {
                            float g = i * F.TwoPi / 8; var T0 = h.T; bool big = (i & 1) == 0; float hh = big ? 0.36f : 0.24f; h.T = Matrix4x4.CreateRotationY(g) * T0; h.Color = gold;
                            h.Surface((u, v) => { float x = (v * 2 - 1), w = 0.235f * F.Pow(1f - u, 0.75f) * (1f + 0.35f * F.Sin(u * F.Pi)) + 0.018f; float t = x * w / 0.62f; float rr = 0.622f + 0.055f * u; return new Vector3(rr * F.Sin(t), 0.205f + hh * u, rr * F.Cos(t)); }, 14, 10, 0.028f);
                            h.Ball(new Vector3(0, 0.215f + hh + 0.030f, 0.680f), new Vector3(big ? 0.050f : 0.038f), 18, 12); h.Color = big ? Col(0xC01A34) : Col(0x2458D0); h.Ball(new Vector3(0, 0.108f, 0.632f), new Vector3(big ? 0.052f : 0.040f, 0.044f, 0.030f), 18, 12); h.Color = gold; var ring = new List<Vector3>(); for (int k = 0; k < 20; k++) { float q = k / 20f * F.TwoPi; ring.Add(new Vector3((big ? 0.056f : 0.044f) * F.Cos(q), 0.108f + 0.048f * F.Sin(q), 0.634f)); } h.Tube(ring, t => 0.009f, 6, true);
                            foreach (float x in new[] { 0.19f, -0.19f }) h.Ball(new Vector3(0.632f * F.Sin(x), 0.108f, 0.632f * F.Cos(x)), new Vector3(0.018f), 10, 7); h.T = T0;
                        }
                        break;
                    }
                case "acc_party_hat":
                    {
                        Vector3 b = a.HeadTop - new Vector3(0, r * 0.08f, 0); h.T = Matrix4x4.CreateScale(r) * Matrix4x4.CreateRotationX(12f * F.Deg) * Matrix4x4.CreateTranslation(b);
                        for (int i = 0; i < 6; i++) { h.Color = (i & 1) == 0 ? Col(0x2486CC) : Col(0xF0C41C); float t0 = i / 6f, t1 = (i + 1) / 6f; h.Lathe(new[] { new Vector2(0.56f * (1 - t0) + 0.002f, 1.3f * t0), new Vector2(0.56f * (1 - t1) + 0.002f, 1.3f * t1) }, 48); }
                        h.Color = Col(0xF4F0E8); for (int i = 0; i < 22; i++) { float q = i / 22f * F.TwoPi; h.Ball(new Vector3(0.565f * F.Sin(q), 0.012f + 0.01f * (i & 1), 0.565f * F.Cos(q)), new Vector3(0.060f, 0.050f, 0.060f), 10, 7); }
                        for (int i = 0; i < 260; i++) { float y = 1 - 2 * (i + 0.5f) / 260f, q = i * 2.39996f, s = F.Sqrt(1 - y * y); Vector3 d = new Vector3(s * F.Cos(q), y, s * F.Sin(q)), o = new Vector3(0, 1.34f, 0); h.Color = F.Mul(Col(0xD8347E), 0.75f + 0.4f * F.Hash(i, 3)); h.Tube(new[] { o + d * 0.03f, o + d * (0.17f + 0.03f * F.Hash(i, 5)) }, t => 0.016f * (1.1f - 0.7f * t), 4); }
                        break;
                    }
                case "acc_sunglasses":
                    {
                        if (!real) return false; Vector4 lens = Col(0x15171E), frame = Col(0x1A1A1E); float er = r * 0.30f, w = r * 0.030f; Vector3 n0 = a.EyeAxisL; var bridge = new List<Vector3>();
                        for (int s = 1; s >= -1; s -= 2)
                        {
                            Vector3 mir = new Vector3(s, 1, 1), n = n0, c = a.EyeL + n * r * 0.42f, f = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, n)); if (f.Z < 0) f = -f; Vector3 up = Vector3.Cross(n, f); if (up.Y < 0) up = -up;
                            Func<float, Vector2> rim = t => { float q = t * F.TwoPi, cx = F.Cos(q), sy = F.Sin(q); return new Vector2(1.10f * F.SPow(cx, 0.80f), 0.92f * F.SPow(sy, 0.80f) - (sy < 0 ? 0.10f * cx : 0f)); };
                            h.Color = lens; for (int k = 0; k < 2; k++) { int sd = k; h.Surface((u, v) => { Vector2 q = rim(sd == 0 ? v : 1 - v) * u; return (c + (f * q.X + up * q.Y) * er * 0.97f + n * (er * 0.16f * (1 - u * u) - sd * r * 0.012f)) * mir; }, 8, 36); }; h.Color = frame; var pts = new List<Vector3>(); for (int i = 0; i < 40; i++) { Vector2 q = rim(i / 40f); pts.Add((c + (f * q.X + up * q.Y) * er) * mir); } h.Tube(pts, t => w, 10, true);
                            Vector3 rear = c - f * er * 1.05f + up * er * 0.40f; h.Tube(new[] { rear * mir, new Vector3((r * 0.95f) * s, rear.Y, a.EyeL.Z - r * 0.28f), new Vector3(r * 0.96f * s, rear.Y - r * 0.02f, a.EyeL.Z - r * 0.62f), new Vector3(r * 0.94f * s, rear.Y - r * 0.16f, a.EyeL.Z - r * 0.92f) }, t => w * (0.95f + 0.35f * t), 8);
                            h.Color = Col(0xB8BAC0); h.Ball((rear + n * w * 0.6f) * mir, new Vector3(w * 0.55f), 8, 6); h.Color = frame; Vector3 front = c + f * er * 1.05f + up * er * 0.30f, side = new Vector3(Math.Min(r * 0.42f, front.X * 0.55f), a.HeadFront.Y + r * 0.02f, a.HeadFront.Z + r * 0.05f);
                            if (s > 0) { bridge.Add(front); bridge.Add(side); bridge.Add(new Vector3(0, a.HeadFront.Y + r * 0.10f, a.HeadFront.Z + r * 0.16f)); } else { bridge.Add(side * mir); bridge.Add(front * mir); }
                        }
                        h.Tube(Smooth(bridge, 6), t => w, 10); break;
                    }
                case "acc_headphones":
                    {
                        Vector3 cL = real ? new Vector3(r * 0.86f, a.EyeL.Y, a.EyeL.Z - r * 0.72f) : new Vector3(a.EyeL.X + r * 0.15f, a.EyeL.Y, a.EyeL.Z - r * 0.45f); float top = a.HeadTop.Y - cL.Y + r * (real ? 0.26f : 0.14f);
                        Func<float, float, List<Vector3>> arc = (o, from) => { var l = new List<Vector3>(); for (int i = 0; i <= 28; i++) { float g = F.Lerp(-from, from, i / 28f) * 0.5f * F.Pi; l.Add(new Vector3(F.Sin(g) * (cL.X + r * 0.10f + o), cL.Y + F.Cos(g) * (top + o), cL.Z)); } return l; }; Func<List<Vector3>, List<Vector3>> outw = l => { var u = new List<Vector3>(); foreach (var q in l) u.Add(Vector3.Normalize(new Vector3(q.X, q.Y - cL.Y + 1e-4f, 0))); return u; };
                        h.Color = Col(0x24242A); var a0 = arc(0, 1f); h.Strap(a0, outw(a0), t => r * 0.20f, r * 0.045f); h.Color = Col(0x3A3A42); var a1 = arc(-r * 0.055f, 0.62f); h.Strap(a1, outw(a1), t => r * 0.24f, r * 0.10f, false, r * 0.02f);
                        foreach (float s in new[] { 1f, -1f })
                        {
                            h.T = Matrix4x4.CreateScale(r) * BirdGame.Content.Cases.HardSurface.Align(Vector3.UnitX * s) * Matrix4x4.CreateTranslation(new Vector3(cL.X * s, cL.Y, cL.Z)); h.Color = Col(0x1E1E22); var cu = new List<Vector2>(); for (int i = 0; i <= 14; i++) { float q = i / 14f * F.TwoPi; cu.Add(new Vector2(0.235f + 0.075f * F.Cos(q), -0.005f + 0.060f * F.Sin(q))); } h.Lathe(cu, 40);
                            h.Color = Col(0xC4242E); h.Lathe(new[] { new Vector2(0.300f, 0.030f), new Vector2(0.318f, 0.050f), new Vector2(0.318f, 0.120f), new Vector2(0.300f, 0.160f), new Vector2(0.255f, 0.185f), new Vector2(0.190f, 0.192f) }, 40); h.Color = Col(0xB9BBC2); h.Lathe(new[] { new Vector2(0.192f, 0.186f), new Vector2(0.196f, 0.204f), new Vector2(0.178f, 0.210f), new Vector2(0.168f, 0.200f) }, 40); h.Color = Col(0x2A2A30); h.Lathe(new[] { new Vector2(0.170f, 0.196f), new Vector2(0.10f, 0.206f), new Vector2(0.001f, 0.210f) }, 32); h.T = Matrix4x4.Identity;
                        }
                        break;
                    }
                case "acc_flower":
                    {
                        Vector3 n = Vector3.Normalize(new Vector3(0.7f, 0.7f, 0.1f)), c = a.HeadTop + new Vector3(r * 0.45f, -r * 0.1f, -r * 0.05f) + (real ? n * r * 0.14f : Vector3.Zero); h.T = Matrix4x4.CreateScale(r * 0.44f) * BirdGame.Content.Cases.HardSurface.Align(n) * Matrix4x4.CreateTranslation(c); var T0 = h.T;
                        for (int ring = 0; ring < 2; ring++) for (int i = 0; i < 6; i++) { float g = (i + 0.5f * ring) / 6f * F.TwoPi, k = ring == 0 ? 1f : 0.74f; h.T = Matrix4x4.CreateRotationY(g) * T0; h.Color = F.Mix(Col(0xF08AB8), Col(0xD84A90), 0.25f + 0.35f * ring + 0.15f * F.Hash(i, ring)); h.Surface((u, v) => { float x = v * 2 - 1, w = 0.40f * k * F.Pow(F.Sin(F.Pi * F.Clamp01(0.06f + 0.80f * u)), 0.7f) * (1f - 0.12f * F.Smooth(0.85f, 1f, u) * F.Smooth(0.5f, 0f, F.Abs(x))); return new Vector3(x * w, 0.05f + 0.06f * ring + (0.10f + 0.20f * ring) * u + 0.10f * F.Sin(u * 3f) - 0.16f * u * u * (1 - ring) + 0.13f * x * x * w * 2f + 0.012f * F.Sin(x * 14f) * u, k * (0.06f + 0.92f * u)); }, 14, 12, 0.02f); }
                        h.T = T0; h.Color = Col(0xD89A1A); h.Ball(new Vector3(0, 0.13f, 0), new Vector3(0.17f, 0.10f, 0.17f), 16, 10); for (int i = 0; i < 40; i++) { float q = i * 2.39996f, d = 0.16f * F.Sqrt((i + 0.5f) / 40f); h.Color = F.Mix(Col(0xF4CE3A), Col(0xC87E12), F.Hash(i, 2)); h.Ball(new Vector3(d * F.Cos(q), 0.215f - 1.6f * d * d, d * F.Sin(q)), new Vector3(0.022f), 7, 5); } break;
                    }
                case "acc_scarf":
                    {
                        parent = neck; Vector4 c1 = Col(0xB01C26), c2 = Col(0xEAE6DC); Vector3 center = a.NeckMid * 0.55f, nd = a.NeckDir, u0 = Vector3.Normalize(Vector3.Cross(nd, Vector3.UnitX)), v0 = Vector3.Cross(u0, nd); float rr = a.NeckRadius * 1.08f;
                        // two wraps of a knitted band; ribs run along it
                        for (int k = 0; k < 2; k++) for (int st = 0; st < 12; st++) { h.Color = (st & 1) == 0 ? c1 : c2; int s = st; float o = k == 0 ? -0.12f : 0.17f, big = k == 0 ? 1.04f : 0.95f; h.Surface((u, v) => { float g = (s + u) / 12f * F.TwoPi, q = v * F.TwoPi, rib = 0.018f * F.Sin(q * 11f), pr = 0.19f + rib; Vector3 dir = u0 * F.Cos(g) + v0 * F.Sin(g); return center + (dir * (big + pr * 0.85f * F.Cos(q)) + nd * (o + 0.035f * F.Sin(g * 2f + k) + pr * 1.05f * F.Sin(q))) * rr; }, 6, 44); }
                        Vector3 front = Vector3.Normalize(Vector3.UnitZ - nd * Vector3.Dot(Vector3.UnitZ, nd)); for (int e = 0; e < 2; e++) { Vector3 s0 = center + front * rr * 1.12f + Vector3.UnitX * rr * (0.32f - 0.10f * e); float L = e == 0 ? 1.75f : 1.25f, dx = e == 0 ? 0.24f : -0.12f; Func<float, Vector3> S = t => s0 + new Vector3(dx * t + 0.03f * F.Sin(t * 5f), -L * t, 0.20f * F.Sin(t * 1.8f) + 0.06f * (1 - e)) * rr; for (int st = 0; st < 7; st++) { h.Color = ((st + e) & 1) == 0 ? c1 : c2; int s = st; h.Surface((u, v) => { float x = v * 2 - 1; return S((s + u) / 7f) + new Vector3(x * 0.26f, 0, 0.05f * (1 - x * x) + 0.016f * F.Sin(x * 20f)) * rr; }, 5, 30, rr * 0.05f); } h.Color = c2; for (int i = 0; i < 9; i++) { Vector3 q = S(1f) + new Vector3((i - 4) * 0.060f, 0.01f, 0.02f) * rr; h.Tube(new[] { q, q + new Vector3(0.01f * (i - 4), -0.10f, 0.01f) * rr, q + new Vector3(0.018f * (i - 4), -0.20f - 0.02f * F.Hash(i, e), 0) * rr }, t => rr * 0.018f, 6); } }
                        h.Color = c1; h.Ball(center + front * rr * 1.20f + Vector3.UnitX * rr * 0.27f, new Vector3(0.27f, 0.22f, 0.17f) * rr, 20, 12); break;
                    }
                case "acc_bow_tie":
                    {
                        parent = neck; Vector3 nd = a.NeckDir, front = Vector3.Normalize(Vector3.UnitZ - nd * Vector3.Dot(Vector3.UnitZ, nd)), c = a.NeckMid * (real ? 0.75f : 0.35f) + front * a.NeckRadius * (real ? 1.42f : 1.05f), up = Vector3.Normalize(Vector3.Cross(front, Vector3.UnitX)); if (up.Y < 0) up = -up; float w = a.NeckRadius * 0.95f; h.Color = Col(0xA81626);
                        for (int layer = 0; layer < 2; layer++) foreach (float s in new[] { 1f, -1f }) { float l = layer; h.Color = F.Mul(Col(0xA81626), layer == 0 ? 0.78f : 1f); h.Surface((u, v) => { float y = v * 2 - 1, hh = F.Lerp(0.13f, 0.44f, F.Smooth(0f, 0.85f, u)) * (1f + 0.10f * l), fold = 0.050f * F.Sin(y * 7f + 1f) * (1f - 0.75f * u) + 0.13f * F.Sin(u * F.Pi) * (1 - 0.6f * y * y); return c + Vector3.UnitX * s * w * (0.05f + (1.02f - 0.06f * l) * u - 0.05f * (1 - y * y) * F.Smooth(0.8f, 1f, u)) + up * w * (y * hh + (l == 0 ? 0.05f : -0.02f) * u) + front * w * (fold + (l == 0 ? -0.10f : 0.02f)); }, 20, 18, w * 0.03f); }
                        h.Color = Col(0x9A1422); h.Surface((u, v) => { float q = u * F.TwoPi, y = v * 2 - 1; return c + (Vector3.UnitX * (0.15f + 0.02f * y * y) * F.Cos(q) + front * (0.05f + 0.15f * F.Sin(q)) + up * y * 0.18f) * w + Vector3.UnitX * w * 0.012f * F.Sin(y * 9f); }, 28, 10); break;
                    }
                default: return false;
            }
            m.Append(h.M); return true;
        }

        /// <summary>Catmull-Rom subdivision of a polyline.</summary>
        static List<Vector3> Smooth(List<Vector3> p, int n)
        {
            var o = new List<Vector3>(); for (int i = 0; i + 1 < p.Count; i++) for (int k = 0; k < n; k++) o.Add(CatmullRom(p[Math.Max(0, i - 1)], p[i], p[i + 1], p[Math.Min(p.Count - 1, i + 2)], (float)k / n)); o.Add(p[p.Count - 1]); return o;
        }
        static Vector3 CatmullRom(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) { return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t); }

        /// <summary>Glasses that clear the brow shelf: lenses square to the line of sight, bridge over the root of the bill, arms to the ear coverts.</summary>
        static void RealGlasses(MeshData m, BirdAnchors a, float r, int seg, Vector4 lens, Vector4 frame)
        {
            var bridge = new List<Vector3>(); var rad = new List<float>();
            float er = r * 0.30f, w = r * 0.035f;
            for (int s = 1; s >= -1; s -= 2)
            {
                Vector3 mir = new Vector3(s, 1, 1), n = a.EyeAxisL, c = a.EyeL + n * r * 0.42f, f = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, n));
                if (f.Z < 0) f = -f;
                MeshKit.Cylinder(m, (c - n * w * 0.4f) * mir, (c + n * w * 0.4f) * mir, er, er, seg, lens);
                Vector3 front = c + f * er * 0.95f + Vector3.UnitY * er * 0.25f, rear = c - f * er * 0.95f + Vector3.UnitY * er * 0.25f;
                MeshKit.Tube(m, new[] { rear * mir, new Vector3(r * 0.92f * s, rear.Y, a.EyeL.Z - r * 0.35f), new Vector3(r * 0.95f * s, rear.Y - r * 0.05f, a.EyeL.Z - r * 0.85f) }, new[] { w, w, w * 0.8f }, 5, (t, v) => frame, true, true, Vector3.UnitY);
                Vector3 side = new Vector3(Math.Min(r * 0.42f, front.X * 0.55f), a.HeadFront.Y + r * 0.02f, a.HeadFront.Z + r * 0.05f);
                if (s > 0) { bridge.Add(front); bridge.Add(side); bridge.Add(new Vector3(0, a.HeadFront.Y + r * 0.10f, a.HeadFront.Z + r * 0.16f)); }
                else { bridge.Add(side * mir); bridge.Add(front * mir); }
            }
            for (int i = 0; i < bridge.Count; i++) rad.Add(w);
            MeshKit.Tube(m, bridge, rad, 5, (t, v) => frame, true, true, Vector3.UnitY);
        }

        static void Tilt(MeshData m, Vector3 pivot, float deg)
        {
            var t = Matrix4x4.CreateTranslation(-pivot) * Matrix4x4.CreateRotationX(deg * F.Deg) * Matrix4x4.CreateTranslation(pivot);
            var copy = MeshKit.Transformed(m, t);
            m.Positions.Clear(); m.Normals.Clear(); m.UVs.Clear(); m.Colors.Clear(); m.Indices.Clear();
            m.Append(copy);
        }
    }
}
