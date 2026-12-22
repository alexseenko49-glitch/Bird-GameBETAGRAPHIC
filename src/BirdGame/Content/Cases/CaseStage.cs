using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Cases
{
    /// <summary>
    /// The set for the case screen: stone pedestal, soft boxes, dark backdrop, a case on it and optionally the reward above it.
    /// Per frame: stage.Update(dt); stage.Render(); then draw stage.Texture with UIRenderer.DrawTexture. Render before UI.Begin.
    /// </summary>
    public sealed class CaseStage : IDisposable
    {
        readonly Engine _e; readonly StudioRenderer _r; Mesh _pedestal, _ring; readonly StudioMaterial _stone, _metal, _glow;
        public CaseAnimator Case { get; private set; }
        public Texture2D Texture { get; private set; }
        /// <summary>Camera orbit (degrees) and distance factor; slight idle sway is added.</summary>
        public float Yaw = -24f, Pitch = 13f, Zoom = 1f; public bool Sway = true;
        /// <summary>false = transparent background (case over your own UI).</summary>
        public bool Backdrop = true; public bool Pedestal = true;
        /// <summary>Accent light (rarity colour, linear): tints the pedestal ring and the burst.</summary>
        public Vector3 Accent = new Vector3(1f, 0.75f, 0.4f);
        /// <summary>Optional: draws the won item; gets the renderer and the world matrix of a unit-size object at the reward position.</summary>
        public Action<StudioRenderer, Matrix4x4> Reward;
        float _t;

        public CaseStage(Engine e, StudioRenderer shared = null)
        {
            _e = e; _r = shared ?? new StudioRenderer(e);
            _stone = new StudioMaterial { Tex = "iron_black", Tint = new Vector3(0.10f, 0.105f, 0.12f), Metal = 0f, Saturation = 0.2f, Scale = 0.5f, Rough = 0.95f, Wear = 0.4f, WearMetal = 0f, WearTint = new Vector3(0.09f), WearRough = 0.5f, Bump = 0.6f, Coat = 0.35f };
            _metal = new StudioMaterial { Tex = "steel_worn", Tint = new Vector3(0.5f), Metal = 1f, Rough = 0.7f, Bump = 0.3f };
            _glow = new StudioMaterial { Emissive = Vector3.One, Rough = 1f };
        }

        public void SetCase(string id) { Case = new CaseAnimator(id); }

        public void Update(float dt) { _t += dt; if (Case != null) Case.Update(dt); }

        /// <summary>Renders into Texture (created or resized to w x h pixels).</summary>
        public void Render(int w, int h)
        {
            if (Texture == null || Texture.Width != w || Texture.Height != h) { if (Texture != null) Texture.Dispose(); Texture = _r.CreateTarget(w, h); }
            Render(Texture);
        }

        public void Render(Texture2D target)
        {
            if (Case == null) return;
            if (_pedestal == null) Build();
            _r.Clear(); _r.Time = _t; var m = Case.Model; float b = Case.BurstLevel; const float top = 0f;
            if (Pedestal) { _r.Add(_pedestal, _stone, Matrix4x4.CreateTranslation(0, top, 0)); _glow.Emissive = Accent * (0.9f + 2.5f * Case.Pose.Light + 4f * b); _r.Add(_ring, _glow, Matrix4x4.CreateTranslation(0, top, 0)); }
            Case.Draw(_r, _e.GL, Matrix4x4.CreateTranslation(0, top, 0));
            Vector3 rp = Case.RewardPosition(Matrix4x4.Identity);
            if (Reward != null && Case.RewardRise > 0.02f) Reward(_r, Matrix4x4.CreateScale(0.25f + 0.75f * Case.RewardRise) * Matrix4x4.CreateRotationY(_t * 0.7f) * Matrix4x4.CreateTranslation(rp));
            _r.Dim = 1f - 0.45f * Case.Pose.Shake - 0.25f * b; _r.Backdrop = Backdrop; _r.BackColor = Vector3.Lerp(new Vector3(0.050f, 0.060f, 0.080f), Accent * 0.10f, 0.35f + 0.3f * F.Clamp01(Case.Pose.Light));
            _r.Burst = b * 2.6f + (Case.IsOpen || Case.State == CaseState.Open ? 0.30f * Case.Pose.Open : 0f); _r.BurstColor = Vector3.Lerp(m.LightColor, Accent, 0.4f); _r.BurstPos = rp; _r.Glow = 1.1f;
            float yaw = (Yaw + (Sway ? 5f * F.Sin(_t * 0.35f) : 0f)) * F.Deg, p = Pitch * F.Deg, aspect = (float)target.Width / target.Height, open = F.Smooth(0f, 1f, Case.Pose.Open);
            float fit = Math.Max(1f, 1.15f / aspect), dist = (4.3f + 0.55f * open - 0.25f * Case.Pose.Shake) * fit / Zoom * Math.Max(1f, m.Radius / 0.88f); Vector3 at = new Vector3(0, m.Height * 0.5f + 0.22f * open, 0);
            Vector3 jolt = new Vector3(F.Sin(_t * 71f), F.Sin(_t * 83f + 1f), 0) * (0.018f * b);
            _r.Render(target, StudioView.Of(at + new Vector3(F.Sin(yaw) * F.Cos(p), F.Sin(p), F.Cos(yaw) * F.Cos(p)) * dist + jolt, at, 27f));
        }

        void Build()
        {
            var h = new HardSurface { AoAt = p => F.Lerp(0.55f, 1f, F.Smooth(0.0f, 0.75f, F.Sqrt(p.X * p.X + p.Z * p.Z))) };
            h.Lathe(new[] { new Vector2(0.001f, -0.002f), new Vector2(0.95f, -0.002f), new Vector2(0.985f, -0.012f), new Vector2(1.0f, -0.035f), new Vector2(1.0f, -0.10f), new Vector2(0.985f, -0.118f), new Vector2(1.10f, -0.150f), new Vector2(1.13f, -0.17f), new Vector2(1.14f, -0.20f), new Vector2(1.14f, -0.42f), new Vector2(0.9f, -0.44f) }, 96);
            _pedestal = new Mesh(_e.GL, h.M);
            var g = new HardSurface { Mask = 1f }; var ring = new List<Vector3>(); for (int i = 0; i < 128; i++) { float a = i / 128f * F.TwoPi; ring.Add(new Vector3(1.002f * F.Sin(a), -0.121f, 1.002f * F.Cos(a))); } g.Tube(ring, t => 0.006f, 8, true); _ring = new Mesh(_e.GL, g.M);
        }

        public void Dispose() { if (_pedestal != null) { _pedestal.Dispose(); _ring.Dispose(); _pedestal = null; } if (Texture != null) Texture.Dispose(); Texture = null; _r.Dispose(); }
    }
}
