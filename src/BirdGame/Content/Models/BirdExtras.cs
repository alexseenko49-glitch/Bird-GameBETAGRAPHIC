using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// 0.3 species-specific extra geometry on top of the parametric builder:
    /// phoenix — glowing flame tongues on back/flanks and crest, three long fiery tail streamers (3 swaying segments each,
    /// travelling wave in BirdAnimator), glowing wings/tail with flicker (BirdPart.Glow/GlowFlicker, drawn by BirdModelInstance);
    /// kiwi — nostrils at the bill tip.
    /// Extra parts are named "fx_*" (rigid children; distant LODs get none of them).
    /// </summary>
    public static class BirdExtras
    {
        public static readonly Vector3 FlameGlow = new Vector3(1.15f, 0.45f, 0.07f);

        public static void Apply(BirdModelData model, bool low)
        {
            var s = model.Spec;
            if (s == null) return;
            switch (s.Id)
            {
                case "phoenix": Phoenix(model, low); break;
                case "kiwi": if (!model.Realistic) KiwiNostrils(model, low); break; // the realistic profile has its own nostrils
            }
        }

        static void Phoenix(BirdModelData model, bool low)
        {
            var s = model.Spec;
            // warm inner glow on the plumage itself (wing edges / feather tips are bright gold vertex colours, so they read as glowing rims)
            SetGlow(model, "body", new Vector3(0.07f, 0.025f, 0f), 0.3f);
            SetGlow(model, "head", new Vector3(0.1f, 0.05f, 0.005f), 0.3f);
            SetGlow(model, "wing_l", new Vector3(0.16f, 0.05f, 0f), 0.45f);
            SetGlow(model, "wing_r", new Vector3(0.16f, 0.05f, 0f), 0.45f);
            SetGlow(model, "wing_l_tip", new Vector3(0.3f, 0.1f, 0.01f), 0.6f);
            SetGlow(model, "wing_r_tip", new Vector3(0.3f, 0.1f, 0.01f), 0.6f);
            SetGlow(model, "tail", new Vector3(0.26f, 0.08f, 0.0f), 0.5f);
            if (low) return;

            int body = model.IndexOf("body"), head = model.IndexOf("head"), tail = model.IndexOf("tail");
            float sz = s.BodyLen;
            int sides = 5;
            // flame tongues licking up from the back and the flanks
            if (body >= 0)
            {
                var m = new MeshData();
                var pts = new List<Vector3>(); var nrm = new List<Vector3>();
                BirdPlumage.SamplePoints(model.Parts[body], 16, 4242, pts, nrm, (p, n) => n.Y > -0.1f && p.Z < s.BodyLen * 0.3f);
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector3 d = Vector3.Normalize(nrm[i] * 0.55f + Vector3.UnitY * 0.45f - Vector3.UnitZ * 0.9f);
                    float len = sz * (0.22f + 0.18f * F.Hash(i, 7));
                    Flame(m, pts[i] - nrm[i] * sz * 0.02f, d, nrm[i], len, sz * 0.035f, sides, i);
                }
                model.Parts.Add(new BirdPart { Name = "fx_flames", Parent = body, Pivot = Vector3.Zero, Mesh = m, Glow = FlameGlow, GlowFlicker = 1f });
            }
            // crest flames
            if (head >= 0 && model.Anchors != null)
            {
                var a = model.Anchors;
                var m = new MeshData();
                float r = a.HeadRadius;
                for (int i = 0; i < 5; i++)
                {
                    float fr = i / 4f;
                    Vector3 b = a.HeadTop + new Vector3((fr - 0.5f) * r * 0.5f, -r * 0.1f, -fr * r * 0.6f + r * 0.1f);
                    Vector3 d = Vector3.Normalize(new Vector3((fr - 0.5f) * 0.4f, 1f, -0.9f - fr * 0.6f));
                    Flame(m, b, d, Vector3.UnitY, r * (0.9f + 0.6f * F.Hash(i, 3)), r * 0.16f, sides, i + 40);
                }
                model.Parts.Add(new BirdPart { Name = "fx_crest", Parent = head, Pivot = Vector3.Zero, Mesh = m, Glow = FlameGlow * 0.9f, GlowFlicker = 1f });
            }
            // long flowing tail streamers: 3 streamers x 3 swaying segments (travelling wave)
            if (tail >= 0)
            {
                float droop = s.TailDroop + 6f * F.Deg;
                float segLen = s.TailLen * 0.62f;
                for (int i = 0; i < 3; i++)
                {
                    float x = i - 1;
                    float yaw = x * 13f * F.Deg;
                    Vector3 dir = Vector3.Normalize(new Vector3(F.Sin(yaw) * F.Cos(droop), -F.Sin(droop), -F.Cos(yaw) * F.Cos(droop)));
                    Vector3 up = Vector3.Normalize(Vector3.Cross(Vector3.Cross(dir, Vector3.UnitY), dir) * -1f);
                    if (up.Y < 0) up = -up;
                    Vector3 start = new Vector3(x * s.TailW * 0.6f, s.TailLen * 0.02f, 0) + dir * s.TailLen * (0.45f - 0.08f * F.Abs(x));
                    int parent = tail;
                    Vector3 pivot = start;
                    float w = s.TailW * 0.42f;
                    for (int j = 0; j < 3; j++)
                    {
                        var m = new MeshData();
                        bool last = j == 2;
                        var path = new List<Vector3>(); var radii = new List<float>();
                        int n = last ? 6 : 3;
                        for (int k = 0; k <= n; k++)
                        {
                            float t = (float)k / n;
                            path.Add(dir * segLen * t);
                            float rr;
                            if (!last) rr = w * F.Lerp(1f - 0.12f * j, 0.88f - 0.12f * j, t);
                            else rr = w * 0.64f * (t < 0.45f ? F.Lerp(1f, 2.2f, F.Smooth(0f, 0.45f, t)) : F.Lerp(2.2f, 0.05f, F.Smooth(0.45f, 1f, t))); // flame "eye" at the end
                            radii.Add(Math.Max(rr, w * 0.03f));
                        }
                        // the overlap into the next segment hides the joint gap while it sways
                        path.Insert(0, -dir * segLen * 0.06f); radii.Insert(0, radii[0] * 0.95f);
                        int jj = j;
                        MeshKit.Tube(m, path, radii, 6, (t, v) =>
                        {
                            float g = (jj + t) / 3f;
                            Vector4 c = F.Mix(F.Rgb(0xE8401A), F.Rgb(0xFF9A1E), F.Smooth(0f, 0.6f, g));
                            c = F.Mix(c, F.Rgb(0xFFE27A), F.Smooth(0.75f, 0.95f, g));
                            float edge = F.Abs(F.Sin(v * F.TwoPi));
                            return F.Mix(c, F.Rgb(0xFFF2B0), (1 - edge) * 0.35f);
                        }, false, last, up, 1f, 2f, 0.28f);
                        int idx = model.Parts.Count;
                        model.Parts.Add(new BirdPart
                        {
                            Name = "fx_streamer_" + i + "_" + j, Parent = parent, Pivot = pivot, Mesh = m,
                            Glow = new Vector3(0.85f, 0.32f, 0.05f) * (0.8f + 0.2f * j), GlowFlicker = 0.7f,
                            SwayAmp = 0.13f + 0.05f * j, SwayFreq = 0.85f, SwayPhase = -j * 1.25f - i * 0.9f,
                            SwayAxis = Vector3.Normalize(Vector3.Cross(dir, up) + up * 0.35f * x),
                            PostureLift = j == 0 ? s.Posture * 0.95f : 0f,
                        });
                        parent = idx;
                        pivot = dir * segLen;
                    }
                }
            }
        }

        /// <summary>One flame tongue: a flattened, wavy, tapering tube, white-gold at the root to red at the tip.</summary>
        public static void Flame(MeshData m, Vector3 b, Vector3 d, Vector3 n, float len, float w, int sides, int seed)
        {
            Vector3 side = Vector3.Cross(d, n);
            if (side.LengthSquared() < 1e-8f) side = Vector3.Cross(d, Vector3.UnitX);
            side = Vector3.Normalize(side);
            var path = new List<Vector3>(); var radii = new List<float>();
            float ph = F.Hash(seed, 1) * 6f;
            for (int k = 0; k <= 4; k++)
            {
                float t = k / 4f;
                path.Add(b + d * len * t + side * F.Sin(ph + t * 4.5f) * len * 0.09f * t);
                radii.Add(w * (t < 0.3f ? F.Lerp(0.7f, 1f, t / 0.3f) : F.Lerp(1f, 0.04f, (t - 0.3f) / 0.7f)));
            }
            MeshKit.Tube(m, path, radii, sides, (t, v) =>
            {
                Vector4 c = F.Mix(F.Rgb(0xFFF0A8), F.Rgb(0xFFA21E), F.Smooth(0.05f, 0.5f, t));
                return F.Mix(c, F.Rgb(0xE8361A), F.Smooth(0.55f, 1f, t));
            }, true, false, n, 1f, 1f, 0.45f);
        }

        static void SetGlow(BirdModelData model, string part, Vector3 glow, float flicker)
        {
            int i = model.IndexOf(part);
            if (i < 0) return;
            model.Parts[i].Glow = glow; model.Parts[i].GlowFlicker = flicker;
        }

        static void KiwiNostrils(BirdModelData model, bool low)
        {
            if (low) return;
            var s = model.Spec;
            int bi = model.IndexOf("beak");
            if (bi < 0) return;
            var m = model.Parts[bi].Mesh;
            float L = s.BeakLen;
            var rot = Matrix4x4.CreateRotationX(s.BeakDroop);
            Vector4 c = model.Palette != null ? model.Palette["nostril"] : F.Rgb(0x2A2018);
            for (int side = -1; side <= 1; side += 2)
            {
                float u = 0.93f;
                Vector3 p = new Vector3(side * s.BeakW * 0.16f, -s.BeakHook * L * u * u + s.BeakH * 0.12f, L * u);
                MeshKit.Ellipsoid(m, Vector3.Transform(p, rot), new Vector3(s.BeakW * 0.1f, s.BeakW * 0.08f, s.BeakW * 0.3f), c, 5, 3);
            }
        }
    }
}
