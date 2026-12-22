using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>Mesh resolution tier. Hi = playable birds (&lt;= 6k tris), Mid = NPC (&lt;= 2.5k), Low = distant LOD (&lt;= 600).</summary>
    public sealed class BirdQuality
    {
        public int BodyU = 16, BodyV = 18, HeadU = 11, HeadV = 14, NeckU = 5, NeckV = 10, BeakU = 6, BeakV = 9, EyeV = 9;
        public bool EyeRings = true, Highlight = true;
        public int FeatherAlong = 4, CovertAlong = 2;
        public float FeatherCount = 1f;
        public bool Median = true, Greater = true, PrimaryCoverts = true, Tertials = true, TailCoverts = true;
        public int PanelU = 9, PanelV = 8, LegSides = 6, ToeSegs = 3;
        public bool Claws = true;
        public int FoldLevels = 7;
        /// <summary>Wings and tail as closed sheets (distant model), see BirdBuilder.Far.cs.</summary>
        public bool SolidWings;
        /// <summary>Split feathers at colour bands (wing bars). Off for distant LODs.</summary>
        public bool Bands = true;
        /// <summary>High-detail face (Ultra): sculpted head, eyeballs with lids and brow, two-part modelled beak.</summary>
        public bool FaceDetail;
        public int MinPrimaries = 0, MaxPrimaries = 99, MaxSecondaries = 99, MaxTail = 99;

        public BirdQuality Clone() { return (BirdQuality)MemberwiseClone(); }

        /// <summary>A cheaper copy (used when a species exceeds its triangle budget).</summary>
        public BirdQuality Reduced()
        {
            var q = Clone();
            q.FeatherCount *= 0.8f;
            q.FeatherAlong = Math.Max(1, q.FeatherAlong - 1);
            q.BodyU = Math.Max(6, q.BodyU - 2); q.BodyV = Math.Max(6, q.BodyV - 2);
            q.HeadU = Math.Max(5, q.HeadU - 1); q.HeadV = Math.Max(5, q.HeadV - 2);
            q.PanelU = Math.Max(3, q.PanelU - 2); q.PanelV = Math.Max(3, q.PanelV - 2);
            q.MaxPrimaries = Math.Min(q.MaxPrimaries, 9); q.MaxSecondaries = Math.Min(q.MaxSecondaries, 9); q.MaxTail = Math.Min(q.MaxTail, 10);
            if (FeatherAlong <= 1)
            {
                // already at the coarsest level: trim counts and rings further
                q.BodyU = Math.Max(5, BodyU - 1); q.BodyV = Math.Max(5, BodyV - 1); q.HeadU = Math.Max(4, HeadU - 1); q.HeadV = Math.Max(4, HeadV - 1);
                q.PanelU = Math.Max(2, PanelU - 1); q.PanelV = Math.Max(2, PanelV - 1); q.EyeV = Math.Max(3, EyeV - 1);
                q.MaxPrimaries = Math.Max(2, MaxPrimaries - 1); q.MaxTail = Math.Max(3, MaxTail - 1); q.LegSides = 3; q.ToeSegs = 1;
            }
            return q;
        }

        /// <summary>High/Super tier (BirdModels.HighDetail): ~2x the triangles of Hi.</summary>
        public static readonly BirdQuality Ultra = new BirdQuality
        {
            BodyU = 22, BodyV = 24, HeadU = 20, HeadV = 26, NeckU = 7, NeckV = 14, BeakU = 16, BeakV = 20, EyeV = 20,
            FeatherAlong = 5, CovertAlong = 3, FeatherCount = 1.2f, PanelU = 12, PanelV = 10, LegSides = 8, ToeSegs = 4, FoldLevels = 9,
            FaceDetail = true,
        };
        /// <summary>NPC high-detail tier: Hi body/feathers plus the Ultra face pass.</summary>
        public static readonly BirdQuality HiFace = new BirdQuality { HeadU = 16, HeadV = 22, NeckV = 12, BeakU = 12, BeakV = 16, EyeV = 16, FaceDetail = true };
        public static readonly BirdQuality Hi = new BirdQuality();
        public static readonly BirdQuality Mid = new BirdQuality
        {
            BodyU = 11, BodyV = 12, HeadU = 8, HeadV = 10, NeckU = 3, NeckV = 8, BeakU = 4, BeakV = 6, EyeV = 7,
            FeatherAlong = 2, CovertAlong = 1, FeatherCount = 0.7f, Median = false, PrimaryCoverts = false, TailCoverts = false,
            PanelU = 6, PanelV = 6, LegSides = 4, ToeSegs = 2, FoldLevels = 5, MaxPrimaries = 8, MaxSecondaries = 8, MaxTail = 8,
        };
        public static readonly BirdQuality Low = new BirdQuality
        {
            BodyU = 7, BodyV = 8, HeadU = 5, HeadV = 6, NeckU = 2, NeckV = 5, BeakU = 2, BeakV = 4, EyeV = 4, EyeRings = false, Highlight = false,
            FeatherAlong = 1, CovertAlong = 1, FeatherCount = 0.35f, Median = false, Greater = false, PrimaryCoverts = false, Tertials = false, TailCoverts = false,
            PanelU = 4, PanelV = 4, LegSides = 3, ToeSegs = 1, Claws = false, FoldLevels = 3, MaxPrimaries = 4, MaxSecondaries = 3, MaxTail = 4, Bands = false, SolidWings = true,
        };
    }

    /// <summary>Analytic loft along Z (asymmetric superellipse sections). Used for body and head, and for wrapping folded wings.</summary>
    public sealed class LoftShape
    {
        public float Z0, Z1, Super = 2f;
        public Func<float, float> W, Ht, Hb, Cy;

        public Vector3 Eval(float t, float v)
        {
            float phi = v * F.TwoPi, s = F.Sin(phi), c = F.Cos(phi), e = 2f / Super;
            float x = F.SPow(s, e) * W(t);
            float y = Cy(t) + (c >= 0 ? Ht(t) : Hb(t)) * F.SPow(c, e);
            return new Vector3(x, y, F.Lerp(Z0, Z1, t));
        }

        /// <summary>Half width of the cross-section at height y and depth z (0 outside).</summary>
        public float HalfWidth(float y, float z)
        {
            float t = (z - Z0) / (Z1 - Z0);
            if (t <= 0 || t >= 1) return 0;
            float dy = y - Cy(t);
            float h = dy >= 0 ? Ht(t) : Hb(t);
            if (h <= 1e-6f) return 0;
            float ny = F.Abs(dy) / h;
            if (ny >= 1) return 0;
            return W(t) * F.Pow(1 - F.Pow(ny, Super), 1f / Super);
        }

        public float TopAt(float z)
        {
            float t = (z - Z0) / (Z1 - Z0);
            if (t <= 0 || t >= 1) return Cy(F.Clamp01(t));
            return Cy(t) + Ht(t);
        }
    }

    /// <summary>Wing kinematics data the animator needs (per fold level).</summary>
    public sealed class WingRig
    {
        public float[] FoldLevels;
    }

    /// <summary>Leg rig (model space, rest posture) for the IK walk cycle.</summary>
    public sealed class LegRig
    {
        public Vector3 HipLocal;       // body-local
        public float Tibia, Tarsus;
        public Vector3 HipRest, HeelRest, AnkleRest; // model space, rest
        public float ToeLen;
    }

    /// <summary>Anchor points used to fit accessories (head-local / neck-local).</summary>
    public sealed class BirdAnchors
    {
        /// <summary>Direction the left eye looks at (realistic species).</summary>
        public Vector3 EyeAxisL = Vector3.UnitX;
        public Vector3 HeadTop, HeadFront, HeadBack, EyeL, EyeRt, HeadCenter;
        public float HeadRadius, EyeRadius;
        public Vector3 NeckMid; public float NeckRadius; public Vector3 NeckDir;
        public Vector3 ChestFront; // body-local
    }

    /// <summary>The shared parametric bird builder. All species go through here with their BirdSpec.</summary>
    public static partial class BirdBuilder
    {
        const float LayerUnitBase = 0.0035f;

        public static BirdModelData Build(BirdSpec s, BirdPalette pal, BirdQuality q, int lod)
        {
            var model = new BirdModelData { SpeciesId = s.Id, Spec = s, Lod = lod, Palette = pal };
            float size = F.Clamp(s.HalfSpan / 0.3f, 0.12f, 3f);
            float layer = LayerUnitBase * F.Pow(size, 0.85f);

            // ---------------- body ----------------
            var body = MakeBodyShape(s);
            var bodyMesh = new MeshData();
            MeshKit.Grid(bodyMesh, q.BodyU, q.BodyV, (u, v) => body.Eval(u, v), (u, v, p) =>
            {
                float phi = v * F.TwoPi;
                return Shade(s.BodyColor(pal, u, F.Cos(phi), F.Sin(phi), p), 1f);
            }, new Vector2(4f, 6f));
            AddBodyAO(bodyMesh, body);
            int bodySurfTris = bodyMesh.TriangleCount;

            // posture & pivots
            Matrix4x4 post = Matrix4x4.CreateRotationX(-s.Posture);
            Vector3 hipLocal = new Vector3(s.HipX * s.BodyW, s.HipY * s.BodyBot, s.HipZ * s.BodyLen);
            Vector3 hipRot = Vector3.Transform(hipLocal, post);
            Vector3 bodyPivot = new Vector3(0, s.HipHeight - hipRot.Y, -hipRot.Z);
            model.PosturePitch = s.Posture;
            model.Parts.Add(new BirdPart { Name = "body", Parent = -1, Pivot = bodyPivot, Mesh = bodyMesh, SurfaceTris = bodySurfTris, SurfaceVerts = bodyMesh.VertexCount });
            model.Body = body;

            // ---------------- neck ----------------
            var neckMesh = new MeshData();
            Vector3 nb = s.NeckBase, ne = s.NeckBase + s.NeckEnd, nc = s.NeckBase + s.NeckBend;
            var path = new List<Vector3>(); var radii = new List<float>();
            int nseg = Math.Max(2, s.NeckBend2.HasValue ? Math.Max(q.NeckU, 6) : q.NeckU);
            Vector3 back = nb + Vector3.Normalize(nb - nc) * s.NeckR0 * 0.6f; // start inside the body
            path.Add(back - nb); radii.Add(s.NeckR0 * 0.95f);
            for (int i = 0; i <= nseg; i++)
            {
                float t = (float)i / nseg;
                Vector3 p = (1 - t) * (1 - t) * nb + 2 * (1 - t) * t * nc + t * t * ne;
                if (s.NeckBend2.HasValue)
                {
                    Vector3 c2 = s.NeckBase + s.NeckBend2.Value;
                    p = (1 - t) * (1 - t) * (1 - t) * nb + 3 * (1 - t) * (1 - t) * t * nc + 3 * (1 - t) * t * t * c2 + t * t * t * ne;
                }
                path.Add(p - nb);
                radii.Add(F.Lerp(s.NeckR0, s.NeckR1, F.Smooth(0, 1, t)));
            }
            Vector3 neckDir = s.NeckBend2.HasValue ? Vector3.Normalize(ne - (s.NeckBase + s.NeckBend2.Value)) : Vector3.Normalize(ne - (nb + nc) * 0.5f);
            if (q.FaceDetail && s.FacialDisc > 0)
            {
                // owls: keep the neck cap behind the facial disc (it used to bulge in front of the face and hide the beak)
                path[path.Count - 1] = path[path.Count - 1] - neckDir * s.NeckR1 * 0.35f; radii[radii.Count - 1] *= 0.8f;
                path.Add(ne - nb - neckDir * s.NeckR1 * 0.1f); radii.Add(s.NeckR1 * 0.45f);
            }
            else if (q.FaceDetail)
            {
                // HD: end the neck just past the head pivot (always inside the head, whatever its turn), so no open tube end
                // shows behind the head (penguin)
                float re = Math.Min(s.HeadW, s.HeadBot) * 0.9f;
                radii[radii.Count - 1] = Math.Min(radii[radii.Count - 1], re * 0.85f);
                path.Add(ne - nb + neckDir * s.NeckR1 * 0.15f); radii.Add(re * 0.55f);
            }
            else { path.Add(ne - nb + neckDir * s.NeckR1 * 0.7f); radii.Add(s.NeckR1 * 0.8f); }
            if (q.FaceDetail)
            {
                // the neck tapers from the body to no wider than the head where it enters it (penguin: no flat neck wall
                // behind the head; owls: no ring at the head/neck join)
                float tb = F.Clamp01((nb.Z - body.Z0) / Math.Max(1e-4f, body.Z1 - body.Z0));
                float bw = Math.Min(body.W(tb), 0.5f * (body.Ht(tb) + body.Hb(tb)));
                float rmax = Math.Min(s.HeadW, s.HeadBot) * 0.9f, r0 = Math.Max(rmax, Math.Min(s.NeckR0, bw * 0.95f));
                for (int i = 0; i < radii.Count; i++)
                {
                    float t = radii.Count > 1 ? (float)i / (radii.Count - 1) : 1f;
                    radii[i] = Math.Min(radii[i], F.Lerp(r0, rmax, F.Smooth(0.2f, 0.9f, t)));
                }
            }
            MeshKit.Tube(neckMesh, path, radii, q.NeckV, (t, v) =>
            {
                float a = v * F.TwoPi;
                var nf = q.FaceDetail && s.NeckColorHD != null ? s.NeckColorHD : s.NeckColor;
                return Shade(nf(pal, t, F.Sin(a), F.Cos(a), Vector3.Zero), 1f);
            }, false, false, new Vector3(0, 0.3f, -1f), 2f, 6f / Math.Max(0.05f, s.NeckEnd.Length() + 0.05f), 1.0f);
            int neckIdx = model.Parts.Count;
            model.Parts.Add(new BirdPart { Name = "neck", Parent = 0, Pivot = nb, Mesh = neckMesh, SurfaceTris = neckMesh.TriangleCount, SurfaceVerts = neckMesh.VertexCount });

            // ---------------- head ----------------
            var head = MakeHeadShape(s);
            var headMesh = new MeshData();
            Vector3 hc = s.HeadCenter;
            Vector3 beakBase = head.Eval(s.BeakT, 0.5f) * new Vector3(0, 0, 1) + new Vector3(0, hc.Y + s.BeakY * s.HeadBot, 0);
            beakBase.Z = F.Lerp(head.Z0, head.Z1, s.BeakT);
            BeakProf bp = null;
            if (q.FaceDetail)
            {
                bp = MakeBeakProf(s, head, pal);
                if (bp.BaseZ.HasValue) beakBase.Z = bp.BaseZ.Value;
                if (bp.BaseY.HasValue) beakBase.Y = bp.BaseY.Value;
            }
            Vector3 bb = beakBase; BeakProf bpc = bp; bool hasCere = pal.Has("cere");
            SurfaceFn headSurf = q.FaceDetail ? (SurfaceFn)((u, v) => SnoutBlend(s, bpc, bb, hasCere, u, v, SculptHead(s, head.Eval(u, v)))) : (u, v) => head.Eval(u, v);
            if (q.FaceDetail && s.FacialDisc > 0)
            {
                // owls: the beak sits on the dished face, not in front of where the undished head would be
                float fz = FrontZ(headSurf, 0f, beakBase.Y, s.HeadW * 0.08f);
                if (fz > float.MinValue) beakBase.Z = fz - bp.L * 0.12f;
            }
            MeshKit.Grid(headMesh, q.HeadU, q.HeadV, headSurf, (u, v, p) =>
            {
                Vector3 n = new Vector3((p.X - hc.X) / s.HeadW, (p.Y - hc.Y) / Math.Max(s.HeadTop, s.HeadBot), (p.Z - hc.Z) / (s.HeadLen * 0.5f));
                var hcol = s.HeadColor(pal, n, F.Cos(v * F.TwoPi));
                if (q.FaceDetail && s.FacialDisc > 0)
                {
                    // carved facial disc: face colour inside, darker rim, head colour around
                    float r = DiscR(s, p);
                    float front = F.Smooth(-0.1f, 0.3f, n.Z);
                    // soft gradients: face -> rim -> head, so the disc reads as part of a round head, not a hood edge
                    hcol = F.Mix(hcol, pal["face"], front * F.Smooth(1.0f, 0.7f, r) * 0.6f);
                    hcol = F.Mix(hcol, pal["disc_rim"], front * F.Smooth(0.62f, 0.88f, r) * F.Smooth(1.2f, 0.92f, r) * 0.7f);
                }
                return Shade(hcol, 1f);
            }, new Vector2(2f, 3f));
            int headSurfTris = headMesh.TriangleCount, headSurfVerts = headMesh.VertexCount;
            var anchors = new BirdAnchors();
            anchors.HeadCenter = hc;
            anchors.HeadTop = head.Eval(0.45f, 0f);
            anchors.HeadFront = head.Eval(0.97f, 0f);
            anchors.HeadBack = head.Eval(0.03f, 0.5f);
            anchors.HeadRadius = Math.Max(s.HeadW, Math.Max(s.HeadTop, s.HeadLen * 0.45f));
            if (s.FacialDisc > 0 && !q.FaceDetail) AddFacialDisc(headMesh, s, pal, head, q); // HD: the disc is carved into the head (SculptHead)
            // eyes
            Vector3 eyeL, eyeR; int eyeFrom = headMesh.VertexCount; AddEyes(headMesh, s, pal, head, headSurf, q, beakBase, out eyeL, out eyeR);
            int eyeTo = headMesh.VertexCount;
            anchors.EyeL = eyeL; anchors.EyeRt = eyeR; anchors.EyeRadius = s.EyeR;
            // crest / hackles
            if (s.CrestCount > 0) AddCrest(headMesh, s, pal, head, q, layer);
            if (s.HackleCount > 0) AddHackles(neckMesh, s, pal, q, layer, ne - nb);
            model.Parts.Add(new BirdPart { Name = "head", Parent = neckIdx, Pivot = ne - nb, Mesh = headMesh, SurfaceTris = headSurfTris, SurfaceVerts = headSurfVerts, EyeFrom = eyeFrom, EyeTo = eyeTo });
            int headIdx = model.Parts.Count - 1;

            // ---------------- beak ----------------
            if (q.FaceDetail)
            {
                MeshData upper, lower; Vector3 gape;
                BuildBeakHD(s, pal, q, bp, out upper, out lower, out gape);
                model.Parts.Add(new BirdPart { Name = "beak", Parent = headIdx, Pivot = beakBase, Mesh = upper });
                model.Parts.Add(new BirdPart { Name = "beak_lower", Parent = headIdx, Pivot = beakBase + gape, Mesh = lower });
                AddFaceExtras(headMesh, s, pal, head, beakBase, bp, q);
            }
            else
            {
                var beakMesh = BuildBeak(s, pal, q);
                model.Parts.Add(new BirdPart { Name = "beak", Parent = headIdx, Pivot = beakBase, Mesh = beakMesh });
            }

            // ---------------- tail ----------------
            Vector3 tailPivot = new Vector3(0, body.Cy(0.12f) + body.Ht(0.12f) * 0.15f, body.Z0 + s.BodyLen * 0.1f);
            var tailMesh = BuildTail(s, pal, q, layer);
            model.Parts.Add(new BirdPart { Name = "tail", Parent = 0, Pivot = tailPivot, Mesh = tailMesh });

            // ---------------- wings ----------------
            Vector3 shoulder = new Vector3(s.ShoulderX * s.BodyW, s.ShoulderY * s.BodyTop, s.ShoulderZ * s.BodyLen);
            int levels = Math.Max(2, q.FoldLevels);
            var innerL = new MeshData[levels]; var tipL = new MeshData[levels]; var innerR = new MeshData[levels]; var tipR = new MeshData[levels];
            var wristL = new Vector3[levels]; var wristR = new Vector3[levels];
            var foldVals = new float[levels];
            for (int i = 0; i < levels; i++)
            {
                float f = (float)i / (levels - 1);
                foldVals[i] = f;
                MeshData inner, tip; Vector3 wrist;
                BuildWing(s, pal, q, body, shoulder, f, layer, out inner, out tip, out wrist);
                innerL[i] = inner; tipL[i] = tip; wristL[i] = wrist;
                innerR[i] = MeshKit.MirrorX(inner); tipR[i] = MeshKit.MirrorX(tip); wristR[i] = new Vector3(-wrist.X, wrist.Y, wrist.Z);
            }
            int rest = levels - 1;
            int wl = model.Parts.Count;
            model.Parts.Add(new BirdPart { Name = "wing_l", Parent = 0, Pivot = shoulder, Mesh = innerL[rest], MeshVariants = innerL });
            model.Parts.Add(new BirdPart { Name = "wing_l_tip", Parent = wl, Pivot = wristL[rest], Mesh = tipL[rest], MeshVariants = tipL, PivotVariants = wristL });
            int wr = model.Parts.Count;
            var shoulderR = new Vector3(-shoulder.X, shoulder.Y, shoulder.Z);
            model.Parts.Add(new BirdPart { Name = "wing_r", Parent = 0, Pivot = shoulderR, Mesh = innerR[rest], MeshVariants = innerR });
            model.Parts.Add(new BirdPart { Name = "wing_r_tip", Parent = wr, Pivot = wristR[rest], Mesh = tipR[rest], MeshVariants = tipR, PivotVariants = wristR });
            model.FoldLevels = foldVals;

            // ---------------- legs ----------------
            BuildLegs(model, s, pal, q, hipLocal, post, bodyPivot);

            // ---------------- metrics ----------------
            anchors.NeckMid = (path[path.Count / 2]);
            anchors.NeckRadius = (s.NeckR0 + s.NeckR1) * 0.5f;
            anchors.NeckDir = neckDir;
            anchors.ChestFront = body.Eval(0.86f, 0.5f);
            model.Anchors = anchors;

            float spreadReach = 0;
            foreach (var p in innerL[0].Positions) spreadReach = Math.Max(spreadReach, p.X);
            foreach (var p in tipL[0].Positions) spreadReach = Math.Max(spreadReach, p.X + wristL[0].X);
            model.Wingspan = 2 * (shoulder.X + spreadReach);
            model.DisplayScale = s.DisplayScale;
            model.FlapFrequency = s.FlapHz;
            model.CanFly = s.CanFly;
            ComputeExtents(model);
            return model;
        }

        // ------------------------------------------------------------------ shapes

        public static LoftShape MakeBodyShape(BirdSpec s)
        {
            float k = (float)(Math.Log(0.5) / Math.Log(F.Clamp(s.GirthPos, 0.2f, 0.85f)));
            Func<float, float> prof = t => F.Pow(F.Sin(F.Pi * F.Pow(F.Clamp01(t), k)), s.BodyEnds);
            return new LoftShape
            {
                Z0 = -s.BodyLen * 0.5f, Z1 = s.BodyLen * 0.5f, Super = s.BodySuper,
                W = t => s.BodyW * prof(t),
                Ht = t => s.BodyTop * F.Pow(prof(t), 0.85f),
                Hb = t => s.BodyBot * prof(t) * (1f + s.Breast * (t - 0.5f)),
                Cy = t => F.Lerp(s.CyRear, s.CyFront, t),
            };
        }

        public static LoftShape MakeHeadShape(BirdSpec s)
        {
            float k = (float)(Math.Log(0.5) / Math.Log(F.Clamp(s.HeadGirth, 0.2f, 0.8f)));
            Func<float, float> prof = t =>
            {
                float b = F.Pow(F.Sin(F.Pi * F.Pow(F.Clamp01(t), k)), 0.5f);
                return b * F.Lerp(1f, s.HeadFrontTaper, F.Smooth(0.5f, 1f, t));
            };
            Vector3 c = s.HeadCenter;
            return new LoftShape
            {
                Z0 = c.Z - s.HeadLen * 0.5f, Z1 = c.Z + s.HeadLen * 0.5f, Super = 2f,
                W = t => s.HeadW * prof(t),
                Ht = t => s.HeadTop * prof(t),
                Hb = t => s.HeadBot * prof(t),
                Cy = t => c.Y + (t - 0.5f) * s.HeadPitch * s.HeadLen,
            };
        }

        static Vector4 Shade(Vector4 c, float k) { return new Vector4(c.X * k, c.Y * k, c.Z * k, 1); }

        /// <summary>Darkens the underside slightly (cheap baked ambient occlusion).</summary>
        static void AddBodyAO(MeshData m, LoftShape b)
        {
            for (int i = 0; i < m.VertexCount; i++)
            {
                float ny = m.Normals[i].Y;
                float k = F.Lerp(0.78f, 1f, F.Smooth(-0.9f, 0.1f, ny));
                m.Colors[i] = F.Mul(m.Colors[i], k);
            }
        }

        // ------------------------------------------------------------------ feathers

        /// <summary>Per-vertex layer values (n offset) for feathers built into a temp mesh — used to stack folded wings.</summary>
        sealed class FeatherBuf
        {
            public readonly MeshData Mesh = new MeshData();
            public readonly List<float> Layer = new List<float>();
        }

        /// <summary>
        /// One feather as a thin double-sided cambered blade. dir = rachis direction, side = vane direction, nrm = up.
        /// U runs along the feather (base 0 -> tip 1).
        /// </summary>
        static void Feather(FeatherBuf fb, BirdSpec s, BirdPalette pal, FeatherInfo info, Vector3 basePos, Vector3 dir, Vector3 side, Vector3 nrm,
                            float len, float width, int along, float layerN, float thick, float camber, float droop, float notch, float tipRound, float soft, float[] bands)
        {
            var m = fb.Mesh;
            float[] us = MeshKit.Samples(Math.Max(1, along), bands);
            float jitter = 0.94f + 0.12f * F.Hash(info.Seed, info.Index, (int)info.Group);
            int[] top = new int[us.Length * 3], bot = new int[us.Length * 3];
            for (int i = 0; i < us.Length; i++)
            {
                float u = us[i];
                float w = width * 0.5f * (0.3f + 0.7f * F.Smooth(0f, 0.22f, u));
                float tr = F.Clamp(tipRound, 0.05f, 0.6f);
                if (u > 1 - tr)
                {
                    float x = (u - (1 - tr)) / tr;
                    w *= tipRound > 0.3f ? F.Sqrt(1 - x * x) : (1 - x * 0.92f);
                }
                if (notch > 0) w *= F.Lerp(1f, 1f - 0.5f * notch, F.Smooth(0.45f, 0.62f, u));
                for (int k = 0; k < 3; k++)
                {
                    float sv = k - 1;
                    float vane = sv < 0 ? 0.8f : 1.2f; // slightly asymmetric vanes
                    float sw = w * vane * sv;
                    float lift = camber * w * (1 - sv * sv) - droop * len * u * u - soft * len * u * u * u * (1 + 0.4f * sv * sv);
                    Vector3 p = basePos + dir * (u * len) + side * sw + nrm * lift;
                    Vector4 c = s.FeatherColor(pal, info, u, sv);
                    float shade = F.Lerp(0.72f, 1f, F.Smooth(0f, 0.35f, u)) * (k == 1 ? 1.05f : 0.96f) * jitter;
                    c = Shade(c, shade);
                    Vector2 uv = new Vector2(u, (sv + 1) * 0.25f + 0.5f * (info.Index & 1));
                    top[i * 3 + k] = m.AddVertex(p + nrm * thick * 0.5f, nrm, uv, c); fb.Layer.Add(layerN + thick * 0.5f);
                    bot[i * 3 + k] = m.AddVertex(p - nrm * thick * 0.5f, -nrm, uv, Shade(c, 0.92f)); fb.Layer.Add(layerN - thick * 0.5f);
                }
            }
            // orientation: (dir x side) should be along nrm for CCW from above
            bool flip = Vector3.Dot(Vector3.Cross(dir, side), nrm) < 0;
            for (int i = 0; i < us.Length - 1; i++)
                for (int k = 0; k < 2; k++)
                {
                    int a = i * 3 + k, b = (i + 1) * 3 + k, c = (i + 1) * 3 + k + 1, d = i * 3 + k + 1;
                    // top face: normal +nrm.  quad a(u0,s0) b(u1,s0) c(u1,s1) d(u0,s1): cross(dir, side) orientation
                    if (!flip) { m.AddTriangle(top[a], top[d], top[c]); m.AddTriangle(top[a], top[c], top[b]); m.AddTriangle(bot[a], bot[c], bot[d]); m.AddTriangle(bot[a], bot[b], bot[c]); }
                    else { m.AddTriangle(top[a], top[c], top[d]); m.AddTriangle(top[a], top[b], top[c]); m.AddTriangle(bot[a], bot[d], bot[c]); m.AddTriangle(bot[a], bot[c], bot[b]); }
                }
        }

        // ------------------------------------------------------------------ wings

        static Vector2 Dir2(float aDeg) { float a = aDeg * F.Deg; return new Vector2(F.Cos(a), -F.Sin(a)); }

        /// <summary>
        /// Builds the left wing at a fold level (0 = fully spread, 1 = folded against the body).
        /// The wing is laid out in a 2D plane (s = outward along span, c = forward) driven by a 3-bone skeleton
        /// (humerus, forearm, hand); feathers interpolate their angles between spread and folded, the plane rotates
        /// from horizontal to vertical, and when folded the vertices are shrink-wrapped onto the body surface.
        /// </summary>
        static void BuildWing(BirdSpec s, BirdPalette pal, BirdQuality q, LoftShape body, Vector3 shoulder, float fold, float layer,
                              out MeshData inner, out MeshData tip, out Vector3 wrist3)
        {
            if (q.SolidWings) { BuildWingFar(s, pal, q, body, shoulder, fold, layer, out inner, out tip, out wrist3); return; }
            float span = Math.Max(0.01f, s.HalfSpan - shoulder.X);
            float A = span * s.ArmFrac, h = A * 0.42f, f = A * 0.58f;
            float k = Math.Max(span * 0.12f, span - A - s.PrimaryLen * 0.93f);
            float g = F.Smooth(0f, 1f, fold);
            float aH = F.Lerp(4f, 78f, g), aF = F.Lerp(-10f, -100f, g), aK = F.Lerp(10f, 84f + 6f * s.WingDroop, F.Smooth(0f, 0.8f, fold));
            Vector2 S0 = Vector2.Zero, E = S0 + h * Dir2(aH), W = E + f * Dir2(aF), T = W + k * Dir2(aK);
            float rho = (80f + 10f * s.WingDroop) * F.Deg * F.Smooth(0.45f, 1f, fold) + s.WingDroop * 25f * F.Deg;
            Vector3 Sv = new Vector3(F.Cos(rho), -F.Sin(rho), 0), Cv = Vector3.UnitZ, Nv = new Vector3(F.Sin(rho), F.Cos(rho), 0);
            Func<Vector2, float, Vector3> to3 = (p, n) => Sv * p.X + Cv * p.Y + Nv * n;

            var bufIn = new FeatherBuf(); var bufTip = new FeatherBuf();
            int seed = StableSeed(s.Id);
            float Ls = s.Chord * 0.68f;
            int ns = Math.Max(2, Math.Min(q.MaxSecondaries, (int)Math.Round(s.Secondaries * q.FeatherCount)));
            int np = Math.Max(2, Math.Min(q.MaxPrimaries, (int)Math.Round(s.Primaries * Math.Max(0.6f, q.FeatherCount))));
            float thick = layer * 0.35f;
            float[] bandsS = s.FeatherBands != null && q.Bands ? s.FeatherBands(FeatherGroup.Secondary) : null;
            float[] bandsP = s.FeatherBands != null && q.Bands ? s.FeatherBands(FeatherGroup.Primary) : null;
            float[] bandsG = s.FeatherBands != null && q.Bands ? s.FeatherBands(FeatherGroup.GreaterCovert) : null;
            float soft = s.FeatherSoft;

            // secondaries (along forearm E -> W)
            for (int i = 0; i < ns; i++)
            {
                float fr = ns == 1 ? 0 : (float)i / (ns - 1);
                Vector2 b2 = Vector2.Lerp(E, W, (i + 0.5f) / ns);
                float ang = F.Lerp(F.Lerp(98f, 84f, fr), F.Lerp(58f, 46f, fr), g);
                Vector2 d2 = Dir2(ang);
                float len = Ls * (1.04f - 0.08f * fr);
                float wid = Math.Max(f / ns * 2.1f, len * 0.22f);
                float n = -layer * 0.12f * i;
                var info = new FeatherInfo { Group = FeatherGroup.Secondary, Index = i, Count = ns, Frac = fr, Seed = seed };
                Feather(bufIn, s, pal, info, to3(b2, n), to3(d2, 0), to3(new Vector2(-d2.Y, d2.X), 0), Nv, len, wid, q.FeatherAlong, n, thick, 0.12f, 0.03f * (1 - g), 0, 0.45f, soft, bandsS);
            }
            // tertials (near the elbow, pointing back/inwards)
            if (q.Tertials)
            {
                int nt = 3;
                for (int i = 0; i < nt; i++)
                {
                    float fr = (float)i / (nt - 1);
                    Vector2 b2 = Vector2.Lerp(E, E * 0.55f, fr) + Dir2(F.Lerp(100f, 70f, g)) * 0.0f;
                    float ang = F.Lerp(F.Lerp(104f, 118f, fr), F.Lerp(76f, 84f, fr), g);
                    Vector2 d2 = Dir2(ang);
                    float len = Ls * (0.95f - 0.12f * fr);
                    float wid = len * 0.3f;
                    float n = layer * (0.15f + 0.12f * i);
                    var info = new FeatherInfo { Group = FeatherGroup.Tertial, Index = i, Count = nt, Frac = fr, Seed = seed };
                    Feather(bufIn, s, pal, info, to3(b2, n), to3(d2, 0), to3(new Vector2(-d2.Y, d2.X), 0), Nv, len, wid, Math.Max(1, q.FeatherAlong - 1), n, thick, 0.1f, 0.02f, 0, 0.45f, soft, bandsS);
                }
            }
            // greater coverts over the secondaries
            if (q.Greater)
            {
                for (int i = 0; i < ns; i++)
                {
                    float fr = ns == 1 ? 0 : (float)i / (ns - 1);
                    float ang = F.Lerp(F.Lerp(98f, 84f, fr), F.Lerp(62f, 50f, fr), g);
                    Vector2 d2 = Dir2(ang);
                    Vector2 b2 = Vector2.Lerp(E, W, (i + 0.5f) / ns) - d2 * Ls * 0.04f;
                    float len = Ls * 0.42f;
                    float wid = Math.Max(f / ns * 2.2f, len * 0.4f);
                    float n = layer * (0.55f - 0.05f * i);
                    var info = new FeatherInfo { Group = FeatherGroup.GreaterCovert, Index = i, Count = ns, Frac = fr, Seed = seed };
                    Feather(bufIn, s, pal, info, to3(b2, n), to3(d2, 0), to3(new Vector2(-d2.Y, d2.X), 0), Nv, len, wid, q.CovertAlong, n, thick, 0.15f, 0.0f, 0, 0.5f, soft, bandsG);
                }
            }
            if (q.Median)
            {
                int nm = Math.Max(3, ns - 2);
                for (int i = 0; i < nm; i++)
                {
                    float fr = (float)i / (nm - 1);
                    float ang = F.Lerp(F.Lerp(96f, 84f, fr), F.Lerp(64f, 54f, fr), g);
                    Vector2 d2 = Dir2(ang);
                    Vector2 b2 = Vector2.Lerp(E, W, (i + 0.5f) / nm) - d2 * Ls * 0.1f;
                    float len = Ls * 0.27f;
                    float wid = Math.Max(f / nm * 2.2f, len * 0.5f);
                    float n = layer * (0.95f - 0.03f * i);
                    var info = new FeatherInfo { Group = FeatherGroup.MedianCovert, Index = i, Count = nm, Frac = fr, Seed = seed };
                    Feather(bufIn, s, pal, info, to3(b2, n), to3(d2, 0), to3(new Vector2(-d2.Y, d2.X), 0), Nv, len, wid, 1, n, thick, 0.15f, 0f, 0, 0.5f, soft, null);
                }
            }

            // primaries (along hand W -> T), in the tip part
            for (int j = 0; j < np; j++)
            {
                float fr = np == 1 ? 1 : (float)j / (np - 1);
                Vector2 b2 = Vector2.Lerp(W, T, 0.08f + 0.9f * fr);
                float spreadAng = F.Lerp(84f, 10f + 6f * s.TipRound, F.Pow(fr, 0.85f));
                if (s.Fingers > 0 && fr > 0.45f) spreadAng -= s.Fingers * 8f * (fr - 0.45f) / 0.55f * F.Sin(fr * 9f) * 0.5f;
                float ang = F.Lerp(spreadAng, F.Lerp(78f, 86f, fr), F.Smooth(0f, 0.85f, fold));
                Vector2 d2 = Dir2(ang);
                float lf = F.Lerp(Ls * 1.05f / s.PrimaryLen, 1f, F.Smooth(0f, 0.7f, fr));
                lf *= 1f - s.TipRound * 0.22f * F.Smooth(0.7f, 1f, fr);
                float len = s.PrimaryLen * lf;
                float wid = len * F.Lerp(0.22f, 0.16f, fr);
                float notch = fr > 0.4f ? s.Fingers : 0f;
                float n = -layer * (0.12f * ns + 0.1f + 0.12f * j);
                var info = new FeatherInfo { Group = FeatherGroup.Primary, Index = j, Count = np, Frac = fr, Seed = seed };
                Feather(bufTip, s, pal, info, to3(b2, n), to3(d2, 0), to3(new Vector2(-d2.Y, d2.X), 0), Nv, len, wid, q.FeatherAlong, n, thick, 0.1f, 0.05f * (1 - g) * (0.5f + fr), notch, 0.32f, soft, bandsP);
            }
            if (q.PrimaryCoverts)
            {
                int npc = Math.Max(3, np - 3);
                for (int j = 0; j < npc; j++)
                {
                    float fr = (float)j / (npc - 1);
                    Vector2 b2 = Vector2.Lerp(W, T, 0.05f + 0.75f * fr);
                    float ang = F.Lerp(F.Lerp(82f, 30f, fr), 86f, F.Smooth(0f, 0.85f, fold));
                    Vector2 d2 = Dir2(ang);
                    float len = s.PrimaryLen * 0.3f;
                    float wid = len * 0.42f;
                    float n = layer * (0.5f - 0.04f * j);
                    var info = new FeatherInfo { Group = FeatherGroup.PrimaryCovert, Index = j, Count = npc, Frac = fr, Seed = seed };
                    Feather(bufTip, s, pal, info, to3(b2, n), to3(d2, 0), to3(new Vector2(-d2.Y, d2.X), 0), Nv, len, wid, 1, n, thick, 0.15f, 0f, 0, 0.5f, soft, null);
                }
            }

            // leading-edge covert panel (patagium + lesser coverts): shoulder -> wrist (inner part), wrist -> hand end (tip part)
            // folded: the patagium/lesser-covert panel tucks in (shorter chord, thinner, starts behind the shoulder) so it
            // does not stick out as a wedge in front of the folded wing
            float panelChord = (Ls * 0.62f + s.Chord * 0.05f) * F.Lerp(1f, 0.62f, g);
            float panelThick = Math.Max(layer * 1.4f, s.Chord * 0.07f) * F.Lerp(1f, 0.55f, g);
            AddPanel(bufIn, s, pal, S0 + (W - S0) * F.Lerp(-0.05f, 0.15f, g), W, panelChord, panelChord * F.Lerp(0.75f, 0.35f, g), panelThick, Nv, to3, q.PanelU, q.PanelV, 0f, 0.75f, g, layer);
            AddPanel(bufTip, s, pal, W, Vector2.Lerp(W, T, 0.92f), panelChord * F.Lerp(0.6f, 0.3f, g), panelChord * 0.15f, panelThick * 0.8f, Nv, to3, Math.Max(2, q.PanelU / 2), q.PanelV, 0.75f, 1f, g, layer);

            // shrink-wrap onto the body when folded
            float wrapW = F.Smooth(0.6f, 1f, fold);
            Vector3 wrist = to3(W, 0);
            if (wrapW > 0)
            {
                Wrap(bufIn, body, shoulder, wrapW, s, layer);
                Wrap(bufTip, body, shoulder, wrapW, s, layer);
                // keep the wrist pivot consistent with the wrapped geometry
                float wq = body.HalfWidth(shoulder.Y + wrist.Y, shoulder.Z + wrist.Z);
                wrist.X = F.Lerp(wrist.X, Math.Max(wq, s.BodyW * 0.25f) + layer - shoulder.X, wrapW);
            }
            MeshKit.RecalcNormals(bufIn.Mesh);
            MeshKit.RecalcNormals(bufTip.Mesh);
            inner = bufIn.Mesh;
            tip = new MeshData();
            tip.Append(bufTip.Mesh, Matrix4x4.CreateTranslation(-wrist));
            wrist3 = wrist;
        }

        static void Wrap(FeatherBuf fb, LoftShape body, Vector3 shoulder, float w, BirdSpec s, float layer)
        {
            var m = fb.Mesh;
            float minX = s.BodyW * 0.18f;
            float gap = layer * 0.6f;
            for (int i = 0; i < m.VertexCount; i++)
            {
                Vector3 p = m.Positions[i];
                Vector3 qb = p + shoulder;
                float hw = body.HalfWidth(qb.Y, qb.Z);
                // behind the body the folded primaries rest on the tail coverts: converge towards the midline
                float tx = Math.Max(hw, minX) + gap + (fb.Layer[i] + layer * 2.5f) * 0.9f;
                // keep wing-tip feathers slightly above the rump
                float top = body.TopAt(qb.Z);
                if (qb.Z < body.Z0 + s.BodyLen * 0.2f && qb.Y < top) qb.Y = F.Lerp(qb.Y, top + layer, 0.35f * w);
                qb.X = F.Lerp(qb.X, tx, w);
                m.Positions[i] = qb - shoulder;
            }
        }

        /// <summary>Airfoil-section strip along a 2D segment a->b (covert panel). t0..t1 = color coordinate along the whole wing.</summary>
        static void AddPanel(FeatherBuf fb, BirdSpec s, BirdPalette pal, Vector2 a, Vector2 b, float chordA, float chordB, float thick, Vector3 Nv,
                             Func<Vector2, float, Vector3> to3, int nu, int nv, float t0, float t1, float g, float layer)
        {
            Vector2 seg = b - a;
            float segLen = seg.Length();
            if (segLen < 1e-5f) return;
            Vector2 along = seg / segLen;
            // chord direction: perpendicular to the segment, pointing back (-c)
            Vector2 back = new Vector2(along.Y, -along.X);
            if (back.Y > 0) back = -back;
            back = Vector2.Normalize(Vector2.Lerp(back, new Vector2(0, -1), 0.5f));
            float nBase = layer * 1.1f;
            var info = new FeatherInfo { Group = FeatherGroup.GreaterCovert, Index = 0, Count = 1, Frac = 0, Seed = 0 };
            int start = fb.Mesh.VertexCount;
            SurfaceFn P = (u, v) =>
            {
                float taper = F.Lerp(1f, 0.35f, F.Smooth(0.6f, 1f, u)) * F.Lerp(0.7f, 1f, F.Smooth(0f, 0.15f, u));
                float chord = F.Lerp(chordA, chordB, u) * taper;
                Vector2 c2 = a + seg * u;
                float th = F.Cos(v * F.TwoPi);
                float xi = (1 - th) * 0.5f;            // 0 leading edge -> 1 trailing edge
                float side = F.Sin(v * F.TwoPi) >= 0 ? 1f : -0.45f;
                float tk = thick * taper * F.Sqrt(xi) * (1 - xi) * 2.2f * side;
                Vector2 p2 = c2 - back * chord * 0.18f + back * chord * xi;
                return to3(p2, nBase + tk);
            };
            MeshKit.Grid(fb.Mesh, nu, nv, P, (u, v, p) =>
            {
                float tt = F.Lerp(t0, t1, u);
                float xi = (1 - F.Cos(v * F.TwoPi)) * 0.5f;
                var c = s.FeatherColor(pal, new FeatherInfo { Group = FeatherGroup.MedianCovert, Index = -1, Count = 1, Frac = tt, Seed = -1 }, 0.3f + 0.6f * xi, 0);
                bool under = F.Sin(v * F.TwoPi) < 0;
                if (under) c = F.Mix(c, pal["underwing"], 0.5f);
                return Shade(c, F.Lerp(1.02f, 0.9f, xi));
            }, new Vector2(2f, 1f), true, false);
            for (int i = start; i < fb.Mesh.VertexCount; i++) fb.Layer.Add(layer * 1.3f);
            // the grid generated normals via finite differences; RecalculateNormals later unifies everything
        }

        // ------------------------------------------------------------------ tail

        static MeshData BuildTail(BirdSpec s, BirdPalette pal, BirdQuality q, float layer)
        {
            if (q.SolidWings) return BuildTailFar(s, pal, layer);
            var fb = new FeatherBuf();
            int n = Math.Max(2, Math.Min(q.MaxTail, (int)Math.Round(s.TailCount * Math.Max(0.5f, q.FeatherCount))));
            int seed = StableSeed(s.Id) ^ 77;
            float droop = s.TailDroop;
            float[] bands = s.FeatherBands != null && q.Bands ? s.FeatherBands(FeatherGroup.Tail) : null;
            for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? 0 : (float)i / (n - 1) * 2 - 1; // -1..1 across
                float ang = x * s.TailSpread * 0.5f;
                Vector3 dir = new Vector3(F.Sin(ang) * F.Cos(droop), -F.Sin(droop), -F.Cos(ang) * F.Cos(droop));
                Vector3 nrm = Vector3.Normalize(Vector3.Cross(Vector3.Cross(dir, Vector3.UnitY), dir) * -1f);
                if (nrm.Y < 0) nrm = -nrm;
                Vector3 side = Vector3.Normalize(Vector3.Cross(nrm, dir));
                float ax = F.Abs(x);
                float len = s.TailLen * (1f - s.TailShape * F.Pow(ax, 1.4f));
                if (s.TailShape < 0) len = s.TailLen * (1f + s.TailShape * (1 - F.Pow(ax, 1.4f)));
                float wid = Math.Max(s.TailW, len * 0.12f);
                float nOff = layer * (0.6f - 0.6f * ax) - layer * 0.02f * i;
                Vector3 basePos = new Vector3(x * s.TailW * 0.5f * Math.Min(n, 6) * 0.3f, 0, 0) + nrm * nOff;
                var info = new FeatherInfo { Group = FeatherGroup.Tail, Index = i, Count = n, Frac = ax, Seed = seed };
                Feather(fb, s, pal, info, basePos, dir, side, nrm, len, wid, Math.Max(1, q.FeatherAlong), nOff, layer * 0.35f, 0.08f, 0.02f, 0, s.TailShape > 0.4f ? 0.25f : 0.45f, s.TailPlume, bands);
            }
            if (q.TailCoverts)
            {
                for (int i = 0; i < 3; i++)
                {
                    float x = i - 1;
                    float ang = x * 0.25f;
                    Vector3 dir = Vector3.Normalize(new Vector3(F.Sin(ang), -F.Sin(droop * 0.6f), -1f));
                    var info = new FeatherInfo { Group = FeatherGroup.Plume, Index = i, Count = 3, Frac = 0, Seed = seed + 5 };
                    float len = Math.Min(s.TailLen * 0.45f, s.BodyLen * 0.4f);
                    Vector3 nrm = Vector3.UnitY;
                    Vector3 side = Vector3.Normalize(Vector3.Cross(nrm, dir));
                    Feather(fb, s, pal, info, new Vector3(x * s.BodyW * 0.18f, layer * 2.5f, s.BodyLen * 0.04f), dir, side, nrm, len, len * 0.55f, 1, layer * 2.5f, layer * 0.3f, 0.2f, 0f, 0, 0.5f, 0, null);
                }
            }
            MeshKit.RecalcNormals(fb.Mesh);
            return fb.Mesh;
        }

        // ------------------------------------------------------------------ head details

        static void AddEyes(MeshData m, BirdSpec s, BirdPalette pal, LoftShape head, SurfaceFn surfFn, BirdQuality q, Vector3 beakBase, out Vector3 eyeL, out Vector3 eyeR)
        {
            // eye position on the head surface: angle around from top: 90deg = side; EyeUp raises it
            float v = 0.25f - s.EyeUp * 0.25f, eu = s.EyeT;
            Vector3 surf = surfFn(s.EyeT, v);
            if (s.EyeGap > 0 && s.FacialDisc <= 0)
            {
                // 0.3.1: like a real bird, the eye sits on the side of the head close behind the beak base, a little above
                // the gape line: find the side-surface point nearest to that spot (works for every head/beak shape)
                float zt = beakBase.Z - s.EyeGap * s.EyeR, yt = beakBase.Y + Math.Max(s.EyeLevel * s.BeakH, s.EyeR * 0.6f);
                float bestD = float.MaxValue;
                for (int i = 0; i <= 90; i++)
                    for (int j = 0; j <= 40; j++)
                    {
                        float uu = 0.25f + 0.73f * i / 90f, vv = 0.03f + 0.44f * j / 40f;
                        Vector3 p = surfFn(uu, vv);
                        if (p.X <= 0) continue;
                        float d = (p.Z - zt) * (p.Z - zt) + (p.Y - yt) * (p.Y - yt);
                        if (d < bestD) { bestD = d; surf = p; eu = uu; v = vv; }
                    }
            }
            Vector3 surfIn = surf;
            Vector3 c0 = new Vector3(0, head.Cy(eu), surf.Z);
            Vector3 outward = Vector3.Normalize(new Vector3(surf.X - c0.X, (surf.Y - c0.Y) * 0.6f, 0));
            Vector3 axis = Vector3.Normalize(Vector3.Lerp(outward, Vector3.UnitZ, s.EyeFront));
            float r = s.EyeR;
            Vector3 center = surfIn - outward * r * (0.55f - 0.25f * s.EyeFront) + axis * r * 0.05f;
            if (s.FacialDisc > 0) center = surfIn + axis * r * 0.1f;
            if (s.FacialDisc > 0 && q.FaceDetail)
            {
                // owls (HD): the eyes look straight forward, set into the dished facial disc
                float tx = s.HeadW * 0.42f, ty = surf.Y, tol = s.HeadW * 0.06f, bestZ = float.MinValue, bestD = float.MaxValue;
                Vector3 best = surf, bestAny = surf;
                for (int i = 0; i <= 80; i++)
                    for (int j = 0; j <= 60; j++)
                    {
                        Vector3 p = surfFn(0.4f + 0.6f * i / 80f, 0.02f + 0.46f * j / 60f);
                        float d = (p.X - tx) * (p.X - tx) + (p.Y - ty) * (p.Y - ty);
                        if (d < bestD) { bestD = d; bestAny = p; }
                        if (d < tol * tol && p.Z > bestZ) { bestZ = p.Z; best = p; }
                    }
                if (bestZ == float.MinValue) best = bestAny;
                axis = Vector3.Normalize(new Vector3(0.22f, 0.02f, 1f));
                center = best - axis * r * 0.8f;
            }
            eyeL = center;
            eyeR = new Vector3(-center.X, center.Y, center.Z);
            for (int side = 0; side < 2; side++)
            {
                Vector3 c = side == 0 ? center : new Vector3(-center.X, center.Y, center.Z);
                Vector3 ax = side == 0 ? axis : new Vector3(-axis.X, axis.Y, axis.Z);
                if (q.FaceDetail) BuildEyeHD(m, s, pal, c, ax, r, q); else BuildEye(m, s, c, ax, r, q);
            }
        }

        static void BuildEye(MeshData m, BirdSpec s, Vector3 c, Vector3 axis, float r, BirdQuality q)
        {
            Vector3 up0 = Vector3.Normalize(Vector3.UnitY - axis * Vector3.Dot(Vector3.UnitY, axis));
            Vector3 side = Vector3.Cross(axis, up0);
            float pupilA = 0.18f + 0.2f * s.EyePupil, irisA = 0.46f;
            bool hasIris = s.Iris.W > 0 && q.EyeRings;
            float[] us = q.EyeRings ? MeshKit.Samples(4, pupilA / F.Pi - 0.01f, pupilA / F.Pi + 0.01f, irisA / F.Pi, irisA / F.Pi + 0.02f) : MeshKit.Uniform(3);
            Vector4 dark = new Vector4(0.03f, 0.03f, 0.035f, 1);
            Vector4 iris = s.Iris;
            MeshKit.Grid(m, us, q.EyeV, (u, v) =>
            {
                float th = u * F.Pi, ph = v * F.TwoPi;
                Vector3 d = axis * F.Cos(th) + (up0 * F.Cos(ph) + side * F.Sin(ph)) * F.Sin(th);
                return c + d * r;
            }, (u, v, p) =>
            {
                float th = u * F.Pi;
                if (!hasIris) return dark;
                if (th < pupilA) return dark;
                if (th < irisA + 0.01f) return iris;
                if (s.EyeRingColor.W > 0 && th < irisA + 0.35f) return s.EyeRingColor;
                return new Vector4(0.08f, 0.07f, 0.06f, 1);
            }, new Vector2(0.01f, 0.01f));
            if (q.Highlight)
            {
                // tiny specular highlight: a small bright disc just in front of the cornea, upper front
                Vector3 hd = Vector3.Normalize(axis * 0.8f + up0 * 0.45f + Vector3.UnitZ * 0.25f);
                Vector3 hc = c + hd * r * 1.02f;
                Vector3 a1 = Vector3.Normalize(Vector3.Cross(hd, Vector3.UnitY + new Vector3(0.01f, 0, 0))) * r * 0.16f;
                Vector3 a2 = Vector3.Normalize(Vector3.Cross(hd, a1)) * r * 0.16f;
                int ci = m.AddVertex(hc, hd, Vector2.Zero, new Vector4(1.6f, 1.6f, 1.6f, 1));
                int seg = 6, s0 = m.VertexCount;
                for (int i = 0; i < seg; i++)
                {
                    float a = i * F.TwoPi / seg;
                    m.AddVertex(hc + a1 * F.Cos(a) + a2 * F.Sin(a) - hd * r * 0.03f, hd, Vector2.Zero, new Vector4(1.3f, 1.3f, 1.3f, 1));
                }
                for (int i = 0; i < seg; i++)
                {
                    int a = s0 + i, b = s0 + (i + 1) % seg;
                    Vector3 fn = Vector3.Cross(m.Positions[a] - hc, m.Positions[b] - hc);
                    if (Vector3.Dot(fn, hd) > 0) m.AddTriangle(ci, a, b); else m.AddTriangle(ci, b, a);
                }
            }
        }

        static void AddFacialDisc(MeshData m, BirdSpec s, BirdPalette pal, LoftShape head, BirdQuality q)
        {
            // owl facial disc: a shallow forward-facing dish with a darker rim, slightly heart shaped
            Vector3 c = new Vector3(0, s.HeadCenter.Y - s.HeadBot * 0.05f, head.Z1 - s.HeadLen * 0.16f);
            float rx = s.HeadW * 0.98f, ry = s.HeadTop * 0.95f;
            MeshKit.Grid(m, Math.Max(3, q.HeadU / 2), q.HeadV + 4, (u, v) =>
            {
                float a = v * F.TwoPi;
                float heart = 1f - 0.12f * F.Pow(F.Abs(F.Cos(a)), 6) * (F.Cos(a) > 0 ? 1 : 0); // notch at the top
                float x = F.Sin(a) * rx * u * heart, y = F.Cos(a) * ry * u * heart * 0.95f;
                float z = -s.HeadLen * 0.1f * (1 - u * u) * s.FacialDisc + s.HeadLen * 0.06f * u * u * u;
                return c + new Vector3(x, y, z);
            }, (u, v, p) =>
            {
                Vector4 inner = pal["face"], rim = pal["disc_rim"];
                return F.Mix(inner, rim, F.Smooth(0.78f, 0.95f, u));
            }, new Vector2(1f, 2f), true, false, true);
        }

        static void AddCrest(MeshData m, BirdSpec s, BirdPalette pal, LoftShape head, BirdQuality q, float layer)
        {
            var fb = new FeatherBuf();
            int n = Math.Max(2, (int)Math.Round(s.CrestCount * Math.Max(0.5f, q.FeatherCount)));
            for (int i = 0; i < n; i++)
            {
                float fr = n == 1 ? 0 : (float)i / (n - 1);
                float t = F.Lerp(0.75f, 0.3f, fr);
                Vector3 bp = head.Eval(t, 0f) - new Vector3(0, s.HeadTop * 0.08f, 0);
                float ang = s.CrestAngle + fr * 0.35f;
                Vector3 dir = Vector3.Normalize(new Vector3(0, F.Sin(ang), -F.Cos(ang)));
                Vector3 side = Vector3.UnitX;
                Vector3 nrm = Vector3.Cross(side, dir);
                if (nrm.Y < 0) nrm = -nrm;
                float len = s.CrestLen * F.Lerp(0.55f, 1f, fr);
                var info = new FeatherInfo { Group = FeatherGroup.Crest, Index = i, Count = n, Frac = fr, Seed = 3 };
                Feather(fb, s, pal, info, bp, dir, side, nrm, len, len * 0.45f, 2, 0, layer * 0.3f, 0.25f, 0.05f, 0, 0.3f, 0, null);
            }
            MeshKit.RecalcNormals(fb.Mesh);
            m.Append(fb.Mesh);
        }

        static void AddHackles(MeshData neck, BirdSpec s, BirdPalette pal, BirdQuality q, float layer, Vector3 headPos)
        {
            var fb = new FeatherBuf();
            int n = Math.Max(3, (int)Math.Round(s.HackleCount * Math.Max(0.5f, q.FeatherCount)));
            for (int i = 0; i < n; i++)
            {
                float fr = (float)i / (n - 1);
                float sx = (fr - 0.5f) * 2f;
                Vector3 bp = headPos + new Vector3(sx * s.NeckR1 * 0.8f, -s.NeckR1 * 0.7f, s.NeckR1 * 0.6f - F.Abs(sx) * s.NeckR1 * 0.3f);
                Vector3 dir = Vector3.Normalize(new Vector3(sx * 0.25f, -1f, -0.35f + 0.1f * F.Hash(i, 9)));
                Vector3 nrm = Vector3.Normalize(new Vector3(sx * 0.6f, 0.0f, 1f));
                Vector3 side = Vector3.Normalize(Vector3.Cross(nrm, dir));
                float len = s.HackleLen * (0.75f + 0.25f * F.Hash(i, 3));
                var info = new FeatherInfo { Group = FeatherGroup.Hackle, Index = i, Count = n, Frac = fr, Seed = 11 };
                Feather(fb, s, pal, info, bp, dir, side, nrm, len, len * 0.3f, 2, 0, layer * 0.3f, 0.1f, -0.1f, 0, 0.1f, 0, null);
            }
            MeshKit.RecalcNormals(fb.Mesh);
            neck.Append(fb.Mesh);
        }

        // ------------------------------------------------------------------ beak

        static MeshData BuildBeak(BirdSpec s, BirdPalette pal, BirdQuality q)
        {
            var m = new MeshData();
            float L = s.BeakLen, W = s.BeakW, H = s.BeakH, hook = s.BeakHook;
            BeakStyle st = s.Beak;
            Func<float, float> wf, htf, hbf, cyf;
            switch (st)
            {
                case BeakStyle.Hooked:
                    wf = u => W * 0.5f * F.Pow(1 - u, 0.75f);
                    htf = u => H * 0.55f * F.Pow(1 - u, 0.6f);
                    hbf = u => H * 0.45f * F.Pow(1 - u, 0.9f) * (1 - F.Smooth(0.45f, 0.85f, u) * 0.85f);
                    cyf = u => -hook * L * F.Pow(u, 2.2f) + H * 0.05f * u;
                    break;
                case BeakStyle.Needle:
                    wf = u => W * 0.5f * F.Lerp(1f, 0.35f, u) * F.Pow(1 - F.Pow(u, 6), 0.5f);
                    htf = u => H * 0.5f * F.Lerp(1f, 0.35f, u) * F.Pow(1 - F.Pow(u, 6), 0.5f);
                    hbf = htf;
                    cyf = u => -hook * L * u * u;
                    break;
                case BeakStyle.Flat:
                    wf = u => W * 0.5f * F.Lerp(1f, 0.8f, u) * F.Pow(1 - F.Pow(u, 4), 0.5f);
                    htf = u => H * 0.55f * F.Lerp(1f, 0.45f, F.Pow(u, 0.7f)) * F.Pow(1 - F.Pow(u, 6), 0.4f);
                    hbf = u => H * 0.4f * F.Lerp(1f, 0.5f, u) * F.Pow(1 - F.Pow(u, 6), 0.4f);
                    cyf = u => -hook * L * F.Pow(u, 3f);
                    break;
                case BeakStyle.Chisel:
                    wf = u => W * 0.5f * F.Pow(1 - u, 0.5f);
                    htf = u => H * 0.5f * F.Pow(1 - u, 0.7f);
                    hbf = u => H * 0.45f * F.Pow(1 - u, 0.7f);
                    cyf = u => 0f;
                    break;
                case BeakStyle.Conical:
                    wf = u => W * 0.5f * F.Pow(1 - u, 1.1f);
                    htf = u => H * 0.55f * F.Pow(1 - u, 1.0f);
                    hbf = u => H * 0.45f * F.Pow(1 - u, 1.2f);
                    cyf = u => -hook * L * u * u;
                    break;
                default:
                    wf = u => W * 0.5f * F.Pow(1 - u, 0.85f);
                    htf = u => H * 0.52f * F.Pow(1 - u, 0.8f);
                    hbf = u => H * 0.45f * F.Pow(1 - u, 1.0f);
                    cyf = u => -hook * L * F.Pow(u, 2.5f);
                    break;
            }
            float droop = s.BeakDroop;
            Matrix4x4 rot = Matrix4x4.CreateRotationX(droop);
            float back = Math.Min(L * 0.25f, s.HeadLen * 0.15f);
            SurfaceFn P = (u, v) =>
            {
                float phi = v * F.TwoPi, sn = F.Sin(phi), cs = F.Cos(phi);
                float uu = F.Clamp01(u);
                float x = sn * wf(uu);
                float y = cyf(uu) + (cs >= 0 ? htf(uu) : hbf(uu)) * cs;
                float z = -back + (L + back) * uu;
                return Vector3.Transform(new Vector3(x, y, z), rot);
            };
            Vector4 upper = pal["beak"], lower = pal["beak_lower"], tip = pal["beak_tip"], cere = pal["cere"];
            MeshKit.Grid(m, MeshKit.Samples(Math.Max(2, q.BeakU), 0.15f, 0.2f), q.BeakV, P, (u, v, p) =>
            {
                float cs = F.Cos(v * F.TwoPi);
                Vector4 c = cs >= -0.05f ? upper : lower;
                c = F.Mix(c, tip, F.Smooth(0.6f, 1f, u));
                if (u < 0.18f && cs > 0.2f && pal.Has("cere")) c = cere;
                // mouth line
                if (F.Abs(cs + 0.05f) < 0.12f && u < 0.85f) c = F.Mul(c, 0.55f);
                return Shade(c, 1f);
            }, new Vector2(0.05f, 0.05f), true, true);
            return m;
        }

        // ------------------------------------------------------------------ legs

        static void BuildLegs(BirdModelData model, BirdSpec s, BirdPalette pal, BirdQuality q, Vector3 hipLocal, Matrix4x4 post, Vector3 bodyPivot)
        {
            Vector4 legC = pal["legs"], thighC = pal["thigh"], claw = pal["claw"];
            float toeR = s.LegR * (s.Toes == ToeLayout.Didactyl ? 1.1f : 0.8f) * s.TalonThick;
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? 1 : -1;
                Vector3 hl = new Vector3(hipLocal.X * sx, hipLocal.Y, hipLocal.Z);
                Vector3 hip = bodyPivot + Vector3.Transform(hl, post);
                Vector3 ankle = new Vector3(hip.X * 1.0f, toeR * 1.3f, 0f);
                Vector3 heel = MeshKit.TwoBoneJoint(hip, ankle, s.Tibia, s.Tarsus, -Vector3.UnitZ);

                // tibia (drumstick) – feathered "trousers" at the top, bare below for long-legged birds
                var leg = new MeshData();
                Vector3 d = heel - hip;
                int n = 4;
                var path = new List<Vector3>(); var radii = new List<float>();
                for (int i = 0; i <= n; i++)
                {
                    float t = (float)i / n;
                    path.Add(d * t);
                    radii.Add(F.Lerp(s.ThighR, s.LegR * 1.25f, F.Pow(t, 1.4f)));
                }
                path.Insert(0, -d * 0.12f); radii.Insert(0, s.ThighR * 0.8f);
                float bare = s.Head != null ? 1.1f : s.Id == "ostrich" ? 0.0f : 0.75f; // realistic species: the distant leg is feathered to the heel
                MeshKit.Tube(leg, path, radii, q.LegSides, (t, v) => t < bare ? Shade(thighC, 0.95f) : legC, true, true, Vector3.UnitZ, 1f, 8f);
                // tarsus (foot part)
                var foot = new MeshData();
                Vector3 e = ankle - heel;
                var fpath = new List<Vector3> { -e * 0.05f, e * 0.5f, e * 1.0f };
                float fr = s.FeatheredTarsus;
                var fradii = new List<float> { s.LegR * 1.25f * (1 + fr * 0.8f), s.LegR * 1.05f * (1 + fr * 0.6f), s.LegR * (1 + fr * 0.3f) };
                MeshKit.Tube(foot, fpath, fradii, q.LegSides, (t, v) => t < fr ? thighC : legC, true, true, Vector3.UnitZ, 1f, 8f);
                // toes (toes part, origin at the ankle)
                var toes = new MeshData();
                BuildToes(toes, s, q, toeR, legC, claw, sx);

                int li = model.Parts.Count;
                model.Parts.Add(new BirdPart { Name = side == 0 ? "leg_l" : "leg_r", Parent = 0, Pivot = hl, Mesh = leg, SurfaceTris = leg.TriangleCount, SurfaceVerts = leg.VertexCount });
                model.Parts.Add(new BirdPart { Name = side == 0 ? "foot_l" : "foot_r", Parent = li, Pivot = heel - hip, Mesh = foot });
                model.Parts.Add(new BirdPart { Name = side == 0 ? "toes_l" : "toes_r", Parent = li + 1, Pivot = ankle - heel, Mesh = toes });
                var rig = new LegRig { HipLocal = hl, Tibia = s.Tibia, Tarsus = s.Tarsus, HipRest = hip, HeelRest = heel, AnkleRest = ankle, ToeLen = s.ToeLen };
                if (side == 0) model.LegL = rig; else model.LegR = rig;
            }
        }

        static void BuildToes(MeshData m, BirdSpec s, BirdQuality q, float toeR, Vector4 legC, Vector4 claw, float sx)
        {
            var toes = new List<KeyValuePair<float, float>>(); // angle (deg, 0 = forward, + = outward), length factor
            switch (s.Toes)
            {
                case ToeLayout.Zygodactyl: toes.Add(Kv(-14, 1f)); toes.Add(Kv(16, 0.9f)); toes.Add(Kv(160, 0.8f)); toes.Add(Kv(-165, 0.65f)); break;
                case ToeLayout.Didactyl: toes.Add(Kv(-4, 1f)); toes.Add(Kv(28, 0.55f)); break;
                case ToeLayout.Webbed: toes.Add(Kv(-28, 0.9f)); toes.Add(Kv(0, 1f)); toes.Add(Kv(28, 0.9f)); toes.Add(Kv(175, 0.25f)); break;
                default: toes.Add(Kv(-25, 0.85f)); toes.Add(Kv(0, 1f)); toes.Add(Kv(25, 0.85f)); toes.Add(Kv(178, 0.6f)); break;
            }
            int segs = Math.Max(1, q.ToeSegs);
            var tips = new List<Vector3>();
            foreach (var kv in toes)
            {
                float a = kv.Key * F.Deg * sx * -1f; // outward = +X for the left foot
                Vector3 dir = new Vector3(-F.Sin(a), 0, F.Cos(a));
                float len = s.ToeLen * kv.Value;
                var path = new List<Vector3>(); var radii = new List<float>();
                for (int i = 0; i <= segs; i++)
                {
                    float t = (float)i / segs;
                    Vector3 p = dir * len * t + new Vector3(0, -toeR * 0.3f * t + toeR * 0.35f * F.Sin(t * F.Pi), 0);
                    path.Add(p);
                    radii.Add(toeR * F.Lerp(1.15f, 0.7f, t));
                }
                tips.Add(path[path.Count - 1]);
                MeshKit.Tube(m, path, radii, Math.Max(3, q.LegSides - 1), (t, v) => Shade(legC, F.Lerp(0.85f, 1f, t)), false, !q.Claws, Vector3.UnitY, 1f, 4f);
                if (q.Claws)
                {
                    float cl = s.ClawLen * (kv.Value > 0.7f ? 1f : 0.8f);
                    Vector3 tp = path[path.Count - 1];
                    var cp = new List<Vector3> { tp - dir * toeR * 0.3f, tp + dir * cl * 0.55f + new Vector3(0, -toeR * 0.1f, 0), tp + dir * cl * 0.9f + new Vector3(0, -toeR * 0.9f, 0) };
                    MeshKit.Tube(m, cp, new[] { toeR * 0.75f * s.TalonThick, toeR * 0.45f * s.TalonThick, 0.0002f }, 4, (t, v) => claw, true, false, Vector3.UnitY);
                }
            }
            if (s.Toes == ToeLayout.Webbed && tips.Count >= 3)
            {
                // webbing between the three front toes (double-sided)
                Vector4 web = F.Mul(legC, 0.85f);
                for (int i = 0; i < 2; i++)
                {
                    Vector3 a = Vector3.Zero, b = tips[i] * 0.95f, c = tips[i + 1] * 0.95f;
                    b.Y = c.Y = toeR * 0.2f; a.Y = toeR * 0.5f;
                    int i0 = m.AddVertex(a, Vector3.UnitY, Vector2.Zero, web), i1 = m.AddVertex(b, Vector3.UnitY, Vector2.UnitX, web), i2 = m.AddVertex(c, Vector3.UnitY, Vector2.One, web);
                    if (Vector3.Cross(b - a, c - a).Y > 0) m.AddTriangle(i0, i1, i2); else m.AddTriangle(i0, i2, i1);
                    int j0 = m.AddVertex(a - Vector3.UnitY * toeR * 0.1f, -Vector3.UnitY, Vector2.Zero, web), j1 = m.AddVertex(b - Vector3.UnitY * toeR * 0.1f, -Vector3.UnitY, Vector2.UnitX, web), j2 = m.AddVertex(c - Vector3.UnitY * toeR * 0.1f, -Vector3.UnitY, Vector2.One, web);
                    if (Vector3.Cross(b - a, c - a).Y > 0) m.AddTriangle(j0, j2, j1); else m.AddTriangle(j0, j1, j2);
                }
            }
        }

        static KeyValuePair<float, float> Kv(float a, float b) { return new KeyValuePair<float, float>(a, b); }

        // ------------------------------------------------------------------ metrics

        static void ComputeExtents(BirdModelData model)
        {
            var anim = new BirdAnimator(model);
            float maxY = 0, minZ = float.MaxValue, maxZ = float.MinValue;
            for (int i = 0; i < model.Parts.Count; i++)
            {
                var part = model.Parts[i];
                if (part.Mesh == null || part.Name.StartsWith("wing")) continue;
                foreach (var p in part.Mesh.Positions)
                {
                    var w = Vector3.Transform(p, anim.PartTransforms[i]);
                    maxY = Math.Max(maxY, w.Y); minZ = Math.Min(minZ, w.Z); maxZ = Math.Max(maxZ, w.Z);
                }
            }
            model.Height = maxY;
            model.Length = maxZ - minZ;
        }
    }
}
