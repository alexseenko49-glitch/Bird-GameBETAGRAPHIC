using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// Wings and tail of the distant model (BirdQuality.Low), all species: closed sheets with the outline of the species' wing instead of a few
    /// separate feathers, so distant birds and the shadows drawn from this model keep their full wing area. One layer (the bird material is
    /// double-sided); broad-winged species get splayed finger tips.
    /// </summary>
    public static partial class BirdBuilder
    {
        static int SheetVertex(FeatherBuf fb, Vector3 p, Vector3 n, Vector4 c, float u, float v, float layerN)
        {
            c.W = BirdSurface.Plumage; fb.Layer.Add(layerN);
            return fb.Mesh.AddVertex(p, n, new Vector2(u, v), c);
        }

        static void BuildWingFar(BirdSpec s, BirdPalette pal, BirdQuality q, LoftShape body, Vector3 shoulder, float fold, float layer, out MeshData inner, out MeshData tip, out Vector3 wrist3)
        {
            float span = Math.Max(0.01f, s.HalfSpan - shoulder.X), A = span * s.ArmFrac, h = A * 0.42f, f = A * 0.58f;
            float k = Math.Max(span * 0.12f, span - A - s.PrimaryLen * 0.93f), g = F.Smooth(0f, 1f, fold), gs = F.Smooth(0f, 0.85f, fold);
            Vector2 S0 = Vector2.Zero, E = S0 + h * Dir2(F.Lerp(4f, 78f, g)), W = E + f * Dir2(F.Lerp(-10f, -100f, g)), T = W + k * Dir2(F.Lerp(10f, 84f + 6f * s.WingDroop, F.Smooth(0f, 0.8f, fold)));
            float rho = (80f + 10f * s.WingDroop) * F.Deg * F.Smooth(0.45f, 1f, fold) + s.WingDroop * 25f * F.Deg;
            Vector3 Sv = new Vector3(F.Cos(rho), -F.Sin(rho), 0), Cv = Vector3.UnitZ, Nv = new Vector3(F.Sin(rho), F.Cos(rho), 0);
            Func<Vector2, float, Vector3> to3 = (p, n) => Sv * p.X + Cv * p.Y + Nv * n;
            float Ls = s.Chord * 0.68f, sag = 0.04f * (1 - g) + s.FeatherSoft;
            var arm = new FeatherBuf(); var hand = new FeatherBuf();
            int seed = StableSeed(s.Id);

            // ---- arm: leading edge, covert line and trailing edge from the body to the wrist
            Vector2[] root = { S0, E, Vector2.Lerp(E, W, 0.5f), W };
            float[] a0 = { 100f, 97f, 91f, 84f }, a1 = { 84f, 62f, 56f, 48f }, lens = { 0.92f, 1.02f, 1f, 0.97f };
            int prev = -1;
            for (int i = 0; i < 4; i++)
            {
                Vector2 d = Dir2(F.Lerp(a0[i], a1[i], g)); float len = Ls * lens[i], fr = i / 3f;
                var cov = new FeatherInfo { Group = FeatherGroup.GreaterCovert, Index = i, Count = 4, Frac = fr, Seed = seed };
                var sec = new FeatherInfo { Group = i == 0 ? FeatherGroup.Tertial : FeatherGroup.Secondary, Index = i, Count = 4, Frac = fr, Seed = seed };
                Vector2 lead = root[i] - d * Ls * 0.16f * (1 - g);
                int a = SheetVertex(arm, to3(lead, 0), Nv, s.FeatherColor(pal, cov, 0.2f, 0), 0, i * 3, 0);
                SheetVertex(arm, to3(root[i] + d * len * 0.38f, layer), Nv, F.Mul(s.FeatherColor(pal, cov, 0.8f, 0), 0.97f), 2, i * 3, layer);
                SheetVertex(arm, to3(root[i] + d * len, -sag * len), Nv, s.FeatherColor(pal, sec, 0.9f, 0), 5, i * 3, 0);
                if (prev >= 0) { arm.Mesh.AddQuad(prev, prev + 1, a + 1, a); arm.Mesh.AddQuad(prev + 1, prev + 2, a + 2, a + 1); }
                prev = a;
            }

            // ---- hand: primaries fan out from the wrist; between neighbours the sheet reaches out to the notch, beyond it each finger is free
            int np = s.Fingers > 0.5f ? 7 : 6;
            var bas = new Vector2[np]; var dir = new Vector2[np]; var ln = new float[np]; var ang = new float[np];
            for (int j = 0; j < np; j++)
            {
                float fr = (float)j / (np - 1);
                ang[j] = F.Lerp(F.Lerp(84f, 10f + 6f * s.TipRound, F.Pow(fr, 0.85f)), F.Lerp(78f, 86f, fr), gs);
                bas[j] = Vector2.Lerp(W, T, fr); dir[j] = Dir2(ang[j]);
                ln[j] = s.PrimaryLen * F.Lerp(Ls * 1.0f / s.PrimaryLen, 1f, F.Smooth(0f, 0.7f, fr)) * (1f - s.TipRound * 0.22f * F.Smooth(0.7f, 1f, fr));
            }
            Func<int, FeatherGroup, float, Vector4> col = (j, gr, u) => s.FeatherColor(pal, new FeatherInfo { Group = gr, Index = j, Count = np, Frac = (float)j / (np - 1), Seed = seed }, u, 0);
            int pb = -1; float nl = -layer * 0.4f;
            for (int j = 0; j < np; j++)
            {
                float fr = (float)j / (np - 1), notch = s.Fingers * F.Smooth(0.25f, 0.55f, fr) * 0.42f;
                int b = SheetVertex(hand, to3(bas[j] - dir[j] * Ls * 0.10f * (1 - fr), nl), Nv, col(j, FeatherGroup.PrimaryCovert, 0.5f), 0, j * 2, nl);
                float web = ln[j] * (1f - notch);
                Vector2 sd = new Vector2(-dir[j].Y, dir[j].X);
                int mid = SheetVertex(hand, to3(bas[j] + dir[j] * web, nl - sag * web * 0.6f), Nv, col(j, FeatherGroup.Primary, 0.7f), 4, j * 2, nl);
                if (pb >= 0) { hand.Mesh.AddQuad(pb, pb + 1, mid, b); }
                pb = b;
                if (notch < 0.05f) continue;
                // free finger: a kite as broad as the feather
                float wd = ln[j] * 0.075f; Vector2 tp = bas[j] + dir[j] * ln[j], md = bas[j] + dir[j] * F.Lerp(web, ln[j], 0.45f);
                Vector4 ct = col(j, FeatherGroup.Primary, 1f);
                int l = SheetVertex(hand, to3(md + sd * wd, nl - sag * ln[j] * 0.8f), Nv, ct, 5, j * 2, nl), r = SheetVertex(hand, to3(md - sd * wd, nl - sag * ln[j] * 0.8f), Nv, ct, 5, j * 2 + 1, nl);
                int t = SheetVertex(hand, to3(tp, nl - sag * ln[j]), Nv, ct, 6, j * 2, nl);
                int w0 = SheetVertex(hand, to3(bas[j] + dir[j] * web * 0.92f + sd * wd, nl - sag * web * 0.6f), Nv, ct, 4, j * 2, nl), w1 = SheetVertex(hand, to3(bas[j] + dir[j] * web * 0.92f - sd * wd, nl - sag * web * 0.6f), Nv, ct, 4, j * 2 + 1, nl);
                hand.Mesh.AddQuad(w0, l, r, w1); hand.Mesh.AddTriangle(l, t, r);
            }

            // a thin body for the arm, so the wing does not vanish edge-on
            float pc = (Ls * 0.62f + s.Chord * 0.05f) * F.Lerp(1f, 0.62f, g), pt = Math.Max(layer * 1.4f, s.Chord * 0.07f) * F.Lerp(1f, 0.55f, g);
            AddPanel(arm, s, pal, S0 + (W - S0) * F.Lerp(-0.05f, 0.15f, g), W, pc, pc * F.Lerp(0.75f, 0.35f, g), pt, Nv, to3, Math.Max(2, q.PanelU - 1), Math.Max(3, q.PanelV), 0f, 0.75f, g, layer);

            float wrap = F.Smooth(0.6f, 1f, fold);
            Vector3 wrist = to3(W, 0);
            if (wrap > 0)
            {
                Wrap(arm, body, shoulder, wrap, s, layer); Wrap(hand, body, shoulder, wrap, s, layer);
                float wq = body.HalfWidth(shoulder.Y + wrist.Y, shoulder.Z + wrist.Z);
                wrist.X = F.Lerp(wrist.X, Math.Max(wq, s.BodyW * 0.25f) + layer - shoulder.X, wrap);
            }
            MeshKit.RecalcNormals(arm.Mesh); MeshKit.RecalcNormals(hand.Mesh);
            Vector3 outward = Vector3.Normalize(Vector3.Lerp(Nv, Vector3.UnitX, wrap));
            for (int i = 0; i < 12; i++) if (Vector3.Dot(arm.Mesh.Normals[i], outward) < 0) arm.Mesh.Normals[i] = -arm.Mesh.Normals[i];
            for (int i = 0; i < hand.Mesh.VertexCount; i++) if (Vector3.Dot(hand.Mesh.Normals[i], outward) < 0) hand.Mesh.Normals[i] = -hand.Mesh.Normals[i];
            inner = arm.Mesh;
            tip = new MeshData(); tip.Append(hand.Mesh, Matrix4x4.CreateTranslation(-wrist));
            wrist3 = wrist;
        }

        static MeshData BuildTailFar(BirdSpec s, BirdPalette pal, float layer)
        {
            var fb = new FeatherBuf(); const int n = 6; int prev = -1, seed = StableSeed(s.Id) ^ 77;
            float edge = Math.Max(s.TailW, s.TailLen * 0.12f) * 0.5f; // half a feather beyond the outermost shafts
            for (int i = 0; i < n; i++)
            {
                float x = (float)i / (n - 1) * 2 - 1, ax = F.Abs(x), a = x * s.TailSpread * 0.5f, dr = s.TailDroop + 0.05f * ax * ax;
                Vector3 d = new Vector3(F.Sin(a) * F.Cos(dr), -F.Sin(dr), -F.Cos(a) * F.Cos(dr));
                float len = s.TailShape >= 0 ? s.TailLen * (1f - s.TailShape * F.Pow(ax, 1.4f)) : s.TailLen * (1f + s.TailShape * (1 - F.Pow(ax, 1.4f)));
                var info = new FeatherInfo { Group = FeatherGroup.Tail, Index = i, Count = n, Frac = ax, Seed = seed };
                Vector3 b = new Vector3(x * (s.TailW * 0.45f + edge * 0.6f), layer * 0.6f * (1 - ax), 0), e = Vector3.UnitX * x * edge;
                int v = SheetVertex(fb, b, Vector3.UnitY, F.Mul(s.FeatherColor(pal, info, 0.2f, 0), 0.92f), 0, i * 2, 0);
                SheetVertex(fb, b + d * len * 0.76f + e * 0.8f, Vector3.UnitY, s.FeatherColor(pal, info, 0.74f, 0), 4, i * 2, 0);
                SheetVertex(fb, b + d * len + e * 0.55f, Vector3.UnitY, s.FeatherColor(pal, info, 1f, 0), 5, i * 2, 0);
                if (prev >= 0) { fb.Mesh.AddQuad(prev, prev + 1, v + 1, v); fb.Mesh.AddQuad(prev + 1, prev + 2, v + 2, v + 1); }
                prev = v;
            }
            return fb.Mesh;
        }
    }
}
