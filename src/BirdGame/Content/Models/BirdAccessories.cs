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
                Vector3 side = new Vector3(r * 0.42f, a.HeadFront.Y + r * 0.02f, a.HeadFront.Z + r * 0.05f);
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
