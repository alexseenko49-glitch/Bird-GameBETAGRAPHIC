using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.Content.Models;
using BirdGame.Gameplay;

namespace BirdGame.Rendering
{
    /// <summary>
    /// Small 3D "photo studio" used behind the bird selection, shop and LOCAL MODE screens:
    /// a forest clearing with a tree stump pedestal and one animated bird (idle, slowly turning).
    /// </summary>
    public sealed class MenuStage : IDisposable
    {
        readonly Engine _engine;
        public readonly Camera Camera = new Camera();
        public readonly Lighting Lighting = new Lighting();
        readonly WorldClock _clock = new WorldClock { TimeOfDay = 0.6f, Paused = true };
        Mesh _ground, _stump, _pines, _rocks;
        Material _groundMat, _stumpMat, _pineMat, _rockMat;

        BirdVisual _bird;
        BirdAnimator _anim;
        public float BirdYaw = 0.6f;
        public float AutoRotateSpeed = 0.35f;
        /// <summary>Horizontal screen offset of the bird: -1 = left third, +1 = right third.</summary>
        public float ScreenOffset = 0f;
        public float Zoom = 1f;
        float _time;
        float _pedestalHeight = 0.28f;
        public BirdLocomotion Pose = BirdLocomotion.Idle;

        public MenuStage(Engine engine)
        {
            _engine = engine;
            _clock.ApplyTo(Lighting);
            var a = engine.Assets;
            var gl = engine.GL;

            var g = new MeshData();
            Primitives.Disc(g, Vector3.Zero, 60f, new Vector4(0.55f, 0.75f, 0.4f, 1), new Vector4(0.32f, 0.5f, 0.25f, 1), 64);
            _ground = new Mesh(gl, g);
            _groundMat = new Material { Albedo = Tex.Albedo(a, "textures/terrain/grass_albedo.png"), Normal = Tex.Normal(a, "textures/terrain/grass_normal.png"), UVScale = 1.2f, Roughness = 0.95f, DoubleSided = true };

            var st = new MeshData();
            Primitives.Cylinder(st, new Vector3(0, -0.05f, 0), 0.75f, 0.62f, _pedestalHeight + 0.05f, new Vector4(0.55f, 0.4f, 0.27f, 1), 20);
            Primitives.Disc(st, new Vector3(0, _pedestalHeight + 0.002f, 0), 0.6f, new Vector4(0.85f, 0.7f, 0.5f, 1), new Vector4(0.65f, 0.48f, 0.3f, 1), 20);
            _stump = new Mesh(gl, st);
            _stumpMat = new Material { Albedo = Tex.Albedo(a, "textures/nature/bark_albedo.png"), Roughness = 0.9f, DoubleSided = true };

            var rng = new Rng(7);
            var pines = new MeshData();
            for (int i = 0; i < 26; i++)
            {
                float ang = i / 26f * MathX.TwoPi + rng.Range(-0.1f, 0.1f);
                float rad = rng.Range(14f, 32f);
                var p = new Vector3((float)Math.Sin(ang) * rad, 0, (float)Math.Cos(ang) * rad);
                float h = rng.Range(7f, 13f);
                var col = new Vector4(0.12f, rng.Range(0.3f, 0.42f), 0.16f, 1);
                Primitives.Cylinder(pines, p, 0.35f, 0.25f, h * 0.35f, new Vector4(0.35f, 0.24f, 0.16f, 1), 8);
                for (int k = 0; k < 3; k++)
                    Primitives.Cylinder(pines, p + new Vector3(0, h * (0.25f + k * 0.22f), 0), h * (0.32f - k * 0.08f), 0f, h * 0.42f, col * (1f - k * 0.08f) + new Vector4(0, 0, 0, k * 0.08f), 10);
            }
            _pines = new Mesh(gl, pines);
            _pineMat = new Material { Roughness = 0.9f };

            var rocks = new MeshData();
            for (int i = 0; i < 10; i++)
            {
                float ang = rng.Range(0f, MathX.TwoPi), rad = rng.Range(4f, 12f);
                float sz = rng.Range(0.3f, 1.0f);
                Primitives.Ellipsoid(rocks, new Vector3((float)Math.Sin(ang) * rad, sz * 0.2f, (float)Math.Cos(ang) * rad), new Vector3(sz, sz * 0.6f, sz * 0.8f), new Vector4(0.5f, 0.5f, 0.48f, 1), 8, 6);
            }
            _rocks = new Mesh(gl, rocks);
            _rockMat = new Material { Albedo = Tex.Albedo(a, "textures/nature/rock_detail_albedo.png"), Roughness = 0.85f };
        }

        public BirdModelData BirdModel { get { return _bird != null ? _bird.Model : null; } }

        /// <summary>Replaces the displayed bird (rebuilds the model with the appearance).</summary>
        public void SetBird(string species, BirdAppearance appearance)
        {
            if (_bird != null) _bird.Dispose();
            _bird = new BirdVisual(_engine, species, appearance);
            _anim = new BirdAnimator(_bird.Model);
        }

        public void Update(float dt)
        {
            _time += dt;
            BirdYaw += AutoRotateSpeed * dt;
            if (_anim != null) _anim.Update(dt, new BirdAnimParams { Mode = Pose, FlapRate = 1f, HeadYaw = (float)Math.Sin(_time * 0.7f) * 0.4f });
        }

        public void Render()
        {
            float h = _bird != null ? Math.Max(0.12f, _bird.Model.Height) : 0.4f;
            float len = _bird != null ? Math.Max(_bird.Model.Length, _bird.Model.Wingspan * 0.6f) : 0.4f;
            float size = Math.Max(h, len * 0.8f);
            // scale tiny birds up so every bird fills the frame similarly
            float scale = MathX.Clamp(0.62f / size, 0.1f, 3.5f);
            float dist = 2.3f * Zoom;
            var center = new Vector3(0, _pedestalHeight + h * scale * 0.5f, 0);
            var camDir = Vector3.Normalize(new Vector3(0, 0.28f, 1f));
            var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, camDir));
            Camera.FovDegrees = 38f;
            Camera.Position = center + camDir * dist + right * (-ScreenOffset * dist * 0.42f);
            Camera.Target = center + right * (-ScreenOffset * dist * 0.42f);
            Camera.Near = 0.05f; Camera.Far = 200f;

            var r = _engine.Renderer;
            r.Begin(Camera, Lighting, _time);
            r.Draw(_ground, _groundMat, Matrix4x4.Identity);
            r.Draw(_stump, _stumpMat, Matrix4x4.Identity);
            r.Draw(_pines, _pineMat, Matrix4x4.Identity);
            r.Draw(_rocks, _rockMat, Matrix4x4.Identity);
            if (_bird != null)
                _bird.Draw(r, Matrix4x4.CreateScale(scale) * Matrix4x4.CreateRotationY(BirdYaw) * Matrix4x4.CreateTranslation(0, _pedestalHeight, 0), _anim);
            r.Particles.SetAmbient(BirdEngine.Graphics.AmbientEffect.Pollen, 0.3f, Camera.Position);
            r.End();
        }

        public void Dispose()
        {
            if (_bird != null) _bird.Dispose();
            foreach (var m in new[] { _ground, _stump, _pines, _rocks }) if (m != null) m.Dispose();
        }
    }
}
