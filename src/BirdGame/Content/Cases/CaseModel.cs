using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;
using Silk.NET.OpenGL;

namespace BirdGame.Content.Cases
{
    /// <summary>A rigid piece of a case: turns about its pivot (parent space).</summary>
    public sealed class CasePart
    {
        public string Name; public int Parent = -1; public Vector3 Pivot;
        public readonly List<KeyValuePair<HardSurface, StudioMaterial>> Shapes = new List<KeyValuePair<HardSurface, StudioMaterial>>();
        internal Mesh[] Gpu;
    }

    /// <summary>Animated values of one frame: channels in, part transforms out.</summary>
    public sealed class CasePose
    {
        /// <summary>Seconds since start; how far the locks are undone, how far the case is open (0..1); hover 0..1; shake 0..1.</summary>
        public float Time, Unlock, Open, Hover, Shake;
        /// <summary>Strength of the light inside (0..1+).</summary>
        public float Light;
        public Matrix4x4 Root = Matrix4x4.Identity;
        internal Matrix4x4[] Local; internal CaseModel Model;

        public void Turn(string part, Quaternion q, Vector3 move = default(Vector3), float scale = 1f)
        {
            int i = Model.IndexOf(part); if (i < 0) return;
            Local[i] = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(q) * Matrix4x4.CreateTranslation(Model.Parts[i].Pivot + move);
        }
        /// <summary>Degrees about x, y, z.</summary>
        public void Turn(string part, float x, float y, float z, Vector3 move = default(Vector3), float scale = 1f)
        {
            Turn(part, Quaternion.CreateFromYawPitchRoll(y * F.Deg, x * F.Deg, z * F.Deg), move, scale);
        }
        /// <summary>Sub-range a..b of a channel as an eased 0..1.</summary>
        public static float Part(float v, float a, float b) { return F.Smooth(a, b, v); }
        /// <summary>Like Part, with a small overshoot (springy metal).</summary>
        public static float Snap(float v, float a, float b) { float t = F.Clamp01((v - a) / (b - a)); return 1f - F.Exp(-6f * t) * F.Cos(11f * t) * (1f - t); }
    }

    /// <summary>One loot case: parts, materials, how it moves. Geometry is CPU data until the first Draw.</summary>
    public sealed class CaseModel : IDisposable
    {
        public string Id;
        public readonly List<CasePart> Parts = new List<CasePart>();
        /// <summary>Where the won item appears (centre of the inside) and where the light sits.</summary>
        public Vector3 RewardAnchor = new Vector3(0, 0.45f, 0), LightPos = new Vector3(0, 0.40f, 0);
        /// <summary>Linear colour of the light from inside.</summary>
        public Vector3 LightColor = new Vector3(1f, 0.80f, 0.50f);
        /// <summary>Radius and mid height for framing.</summary>
        public float Radius = 0.85f, Height = 0.80f;
        /// <summary>Sets the parts for the channels of the pose.</summary>
        public Action<CasePose> Move;
        /// <summary>Unlock progress at which something audible clicks.</summary>
        public float[] Clicks = { 0.3f, 0.7f };
        /// <summary>Light that is always on (seams, candle).</summary>
        public float IdleLight = 0.03f;
        public float UnlockTime = 1.3f, OpenTime = 1.1f;

        public int IndexOf(string n) { for (int i = 0; i < Parts.Count; i++) if (Parts[i].Name == n) return i; return -1; }

        public CasePart Part(string name, Vector3 pivot, string parent = null)
        {
            var p = new CasePart { Name = name, Pivot = pivot, Parent = parent != null ? IndexOf(parent) : -1 }; Parts.Add(p); return p;
        }

        /// <summary>Shape collector of a part for one material.</summary>
        public HardSurface On(string part, StudioMaterial m)
        {
            var p = Parts[IndexOf(part)]; foreach (var kv in p.Shapes) if (kv.Value == m) return kv.Key;
            var h = new HardSurface(); p.Shapes.Add(new KeyValuePair<HardSurface, StudioMaterial>(h, m)); return h;
        }

        public int TriangleCount { get { int n = 0; foreach (var p in Parts) foreach (var s in p.Shapes) n += s.Key.M.TriangleCount; return n; } }

        public Matrix4x4[] Solve(CasePose pose)
        {
            pose.Model = this; if (pose.Local == null || pose.Local.Length != Parts.Count) pose.Local = new Matrix4x4[Parts.Count];
            for (int i = 0; i < Parts.Count; i++) pose.Local[i] = Matrix4x4.CreateTranslation(Parts[i].Pivot);
            if (Move != null) Move(pose);
            var w = new Matrix4x4[Parts.Count];
            for (int i = 0; i < Parts.Count; i++) w[i] = pose.Local[i] * (Parts[i].Parent >= 0 ? w[Parts[i].Parent] : pose.Root);
            return w;
        }

        public void Draw(StudioRenderer r, GL gl, CasePose pose, Matrix4x4 world)
        {
            var w = Solve(pose);
            for (int i = 0; i < Parts.Count; i++)
            {
                var p = Parts[i];
                if (p.Gpu == null) { p.Gpu = new Mesh[p.Shapes.Count]; for (int k = 0; k < p.Gpu.Length; k++) p.Gpu[k] = p.Shapes[k].Key.M.VertexCount > 0 ? new Mesh(gl, p.Shapes[k].Key.M) : null; }
                for (int k = 0; k < p.Gpu.Length; k++) r.Add(p.Gpu[k], p.Shapes[k].Value, w[i] * world, p.Shapes[k].Value.Animated ? pose.Light : 1f);
            }
            r.Inner = LightColor * pose.Light * 1.6f; r.InnerPos = Vector3.Transform(LightPos, pose.Root * world);
        }

        public void Dispose() { foreach (var p in Parts) if (p.Gpu != null) { foreach (var m in p.Gpu) if (m != null) m.Dispose(); p.Gpu = null; } }
    }

    /// <summary>The seven loot cases, built on first use.</summary>
    public static partial class CaseModels
    {
        static readonly Dictionary<string, Func<CaseModel>> Builders = new Dictionary<string, Func<CaseModel>>
        {
            { "case_common", FieldCrate }, { "case_uncommon", ExpeditionTrunk }, { "case_epic", AmethystCasket }, { "case_mythic", IronReliquary },
            { "case_legendary", GoldenNest }, { "case_newyear", ToyBox }, { "case_halloween", PumpkinChest },
        };
        static readonly Dictionary<string, CaseModel> Cache = new Dictionary<string, CaseModel>();

        public static readonly string[] Ids = { "case_common", "case_uncommon", "case_epic", "case_mythic", "case_legendary", "case_newyear", "case_halloween" };

        public static bool Exists(string id) { return id != null && Builders.ContainsKey(id); }

        /// <summary>Shared model of a case (unknown ids: the field crate). Building takes a few milliseconds.</summary>
        public static CaseModel Get(string id)
        {
            CaseModel m; if (!Exists(id)) id = "case_common";
            if (!Cache.TryGetValue(id, out m)) { m = Builders[id](); m.Id = id; Cache[id] = m; }
            return m;
        }

        /// <summary>Frees the GPU meshes (they come back on the next Draw).</summary>
        public static void ReleaseGpu() { foreach (var m in Cache.Values) m.Dispose(); }

        // ---- shared bits
        static Vector3 C(uint hex) { var c = F.Rgb(hex); return new Vector3(F.Pow(c.X, 2.2f), F.Pow(c.Y, 2.2f), F.Pow(c.Z, 2.2f)); }
        static float Hum(float t, float f, float p = 0) { return F.Sin(t * f * F.TwoPi + p); }

        /// <summary>Darkens the inside of an open box and the foot of the outside.</summary>
        static Func<Vector3, float> BoxAo(float hx, float hz, float y0, float y1)
        {
            return p =>
            {
                float foot = F.Lerp(0.45f, 1f, F.Smooth(0f, 0.10f, p.Y)); bool inside = F.Abs(p.X) < hx && F.Abs(p.Z) < hz;
                return inside ? F.Lerp(0.25f, 0.9f, F.Smooth(y0, y1, p.Y)) : foot;
            };
        }

        /// <summary>Open box from four walls and a floor.</summary>
        static void Tray(HardSurface h, float hx, float hz, float y0, float y1, float wall, float r)
        {
            float my = (y0 + y1) * 0.5f, hy = (y1 - y0) * 0.5f;
            h.Box(new Vector3(0, my, hz - wall), new Vector3(hx, hy, wall), r, 3, 4); h.Box(new Vector3(0, my, -hz + wall), new Vector3(hx, hy, wall), r, 3, 4);
            h.Box(new Vector3(hx - wall, my, 0), new Vector3(wall, hy, hz), r, 3, 4); h.Box(new Vector3(-hx + wall, my, 0), new Vector3(wall, hy, hz), r, 3, 4);
            h.Box(new Vector3(0, y0 + wall, 0), new Vector3(hx - wall * 0.5f, wall, hz - wall * 0.5f), r * 0.5f, 1, 2);
        }
    }
}
