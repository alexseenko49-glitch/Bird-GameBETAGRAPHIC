using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.Content.Environment;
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
        Mesh _ground, _stump;
        Material _groundMat, _stumpMat;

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

            BuildScenery();
        }

        // Real scenery prefabs from the 3D Model agent's EnvironmentModels (built once, shared by all menu screens).
        static EnvironmentModels s_env;
        static Engine s_envEngine;
        readonly List<KeyValuePair<PropPart, Matrix4x4>> _props = new List<KeyValuePair<PropPart, Matrix4x4>>();

        void BuildScenery()
        {
            if (s_env == null || s_envEngine != _engine)
            {
                try { s_env = new EnvironmentModels(_engine); s_envEngine = _engine; }
                catch (Exception ex) { BirdGame.Common.Log.Error("MenuStage: scenery models failed", ex); s_env = null; return; }
            }
            var rng = new Rng(7);
            // back ring of trees (mixed forest) behind the pedestal; the camera looks towards -Z
            for (int i = 0; i < 34; i++)
            {
                float ang = i / 34f * MathX.TwoPi + rng.Range(-0.08f, 0.08f);
                float rad = rng.Range(11f, 26f);
                string set = (i % 5 == 0) ? "birch" : (i % 3 == 0) ? "oak" : "pine";
                AddProp(set, rng, new Vector3((float)Math.Sin(ang) * rad, 0, (float)Math.Cos(ang) * rad), rng.Range(0.8f, 1.15f), rad > 18f ? 1 : 0);
            }
            for (int i = 0; i < 14; i++)
            {
                float ang = rng.Range(0f, MathX.TwoPi), rad = rng.Range(3.5f, 10f);
                AddProp(i % 3 == 0 ? "bush" : i % 3 == 1 ? "mossy_rock" : "rock", rng, new Vector3((float)Math.Sin(ang) * rad, 0, (float)Math.Cos(ang) * rad), rng.Range(0.5f, 1.0f), 0);
            }
            for (int i = 0; i < 70; i++)
            {
                float ang = rng.Range(0f, MathX.TwoPi), rad = rng.Range(1.4f, 9f);
                AddProp(i % 6 == 0 ? "flowers" : "grass", rng, new Vector3((float)Math.Sin(ang) * rad, 0, (float)Math.Cos(ang) * rad), rng.Range(0.7f, 1.2f), 0);
            }
        }

        void AddProp(string set, Rng rng, Vector3 pos, float scale, int lod)
        {
            Prefab[] arr;
            if (s_env == null || !s_env.Sets.TryGetValue(set, out arr) || arr.Length == 0) return;
            var pf = arr[rng.Range(0, arr.Length)];
            var l = pf.Lods[Math.Min(lod, pf.Lods.Length - 1)];
            var m = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateRotationY(rng.Range(0f, MathX.TwoPi)) * Matrix4x4.CreateTranslation(pos);
            foreach (var part in l.Parts) if (part.Mesh != null) _props.Add(new KeyValuePair<PropPart, Matrix4x4>(part, m));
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
            foreach (var kv in _props) r.Draw(kv.Key.Mesh, kv.Key.Material, kv.Value);
            if (_bird != null)
                _bird.Draw(r, Matrix4x4.CreateScale(scale) * Matrix4x4.CreateRotationY(BirdYaw) * Matrix4x4.CreateTranslation(0, _pedestalHeight, 0), _anim);
            r.Particles.SetAmbient(BirdEngine.Graphics.AmbientEffect.Pollen, 0.3f, Camera.Position);
            r.End();
        }

        public void Dispose()
        {
            if (_bird != null) _bird.Dispose();
            foreach (var m in new[] { _ground, _stump }) if (m != null) m.Dispose();
        }
    }
}
