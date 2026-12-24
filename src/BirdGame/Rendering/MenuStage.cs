using System;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Content.Cases;
using BirdGame.Content.Models;

namespace BirdGame.Rendering
{
    /// <summary>
    /// Photo studio behind the menus: one animated bird on a stone plinth in front of a dark backdrop, lit by soft boxes
    /// (StudioRenderer, so it looks the same in every graphics preset).
    /// Per frame: Update(dt); Render() before UIRenderer.Begin; Draw(ui) as the first thing after it.
    /// </summary>
    public sealed class MenuStage : IDisposable
    {
        readonly Engine _engine;
        readonly StudioRenderer _studio;
        Mesh _plinth;
        readonly StudioMaterial _stone;
        Texture2D _texture;

        readonly StudioBird _bird;

        public float BirdYaw = -0.6f;
        public float AutoRotateSpeed = 0.35f;
        /// <summary>Where the bird stands on the screen: -1 = left edge, 0 = centre, 1 = right edge.</summary>
        public float ScreenOffset = 0f;
        /// <summary>Moves the bird up (+) or down on the screen, same unit as ScreenOffset.</summary>
        public float ScreenRise = 0f;
        /// <summary>Above 1 = closer.</summary>
        public float Zoom = 1f;
        public BirdLocomotion Pose = BirdLocomotion.Idle;
        float _time;

        public MenuStage(Engine engine)
        {
            _engine = engine;
            _studio = new StudioRenderer(engine);
            _bird = new StudioBird(engine);
            _stone = new StudioMaterial { Tex = "iron_black", Tint = new Vector3(0.10f, 0.105f, 0.12f), Metal = 0f, Saturation = 0.2f, Scale = 0.5f, Rough = 0.95f, Wear = 0.4f, WearMetal = 0f, WearTint = new Vector3(0.09f), WearRough = 0.5f, Bump = 0.6f, Coat = 0.35f };
        }

        public BirdModelData BirdModel { get { return _bird.Model; } }

        /// <summary>Replaces the displayed bird. The model is built on a worker thread; the previous bird stays until it is ready.</summary>
        public void SetBird(string species, BirdAppearance appearance) { _bird.Set(species, appearance); }

        public void Update(float dt)
        {
            _time += dt;
            BirdYaw += AutoRotateSpeed * dt;
            _bird.Update(dt, new BirdAnimParams { Mode = Pose, FlapRate = 1f, HeadYaw = (float)Math.Sin(_time * 0.7f) * 0.4f });
        }

        BirdModelData _shown; float _still; int _turn;
        /// <summary>Phones: one picture is enough, the bird hardly shows behind the panel (settings).</summary>
        public bool Still;
        public void Render()
        {
            int w = Math.Max(16, _engine.Width), h = Math.Max(16, _engine.Height);
            // a phone that cannot keep up: the picture stands still, it is only made again for another bird or place
            if (Platform.Mobile && (Still || _engine.AutoResolution.TooSlow))
            {
                float key = ScreenOffset * 7f + ScreenRise * 31f + Zoom * 101f + (float)Pose * 1009f;
                if (_texture != null && _texture.Width == w && _texture.Height == h && _shown == _bird.Model && _still == key) return;
                _still = key; _shown = _bird.Model;
            }
            else if (Platform.Mobile && (_turn++ & 1) == 1 && _texture != null && _texture.Width == w && _texture.Height == h) return;     // every other frame is enough here
            if (_texture == null || _texture.Width != w || _texture.Height != h)
            {
                if (_texture != null) _texture.Dispose();
                _texture = _studio.CreateTarget(w, h);
            }
            if (_plinth == null)
            {
                var hs = new HardSurface();
                hs.Lathe(new[] { new Vector2(0.001f, 0f), new Vector2(0.445f, 0f), new Vector2(0.47f, -0.007f), new Vector2(0.48f, -0.022f), new Vector2(0.48f, -0.6f), new Vector2(0.4f, -0.62f) }, 96);
                _plinth = new Mesh(_engine.GL, hs.M);
            }
            // every bird is shown at about the same size
            float scale = _bird.FitScale(0.66f), height = _bird.Model != null ? _bird.Model.Height * scale : 0.62f;
            _studio.Clear();
            _studio.Time = _time;
            _studio.Backdrop = true;
            _studio.BackColor = new Vector3(0.060f, 0.068f, 0.076f);
            _studio.Exposure = 1.05f; _studio.Glow = 0.8f;
            _studio.Add(_plinth, _stone, Matrix4x4.Identity);
            _bird.Draw(_studio, Matrix4x4.CreateScale(scale) * Matrix4x4.CreateRotationY(BirdYaw));
            const float fov = 24f;
            float aspect = (float)w / h, dist = 2.75f / Zoom, half = (float)Math.Tan(fov * MathX.Deg2Rad * 0.5f) * dist;
            var dir = Vector3.Normalize(new Vector3(0, 0.17f, 1f));
            var at = new Vector3(0, height * 0.5f - 0.03f, 0) + new Vector3(-ScreenOffset * half * aspect, -ScreenRise * half, 0);
            _studio.Render(_texture, StudioView.Of(at + dir * dist, at, fov));
        }

        public void Draw(UIRenderer ui)
        {
            if (_texture != null) ui.DrawTexture(_texture, new RectF(0, 0, ui.Width, ui.Height), Vector4.One);
        }

        public void Dispose()
        {
            _bird.Dispose();
            if (_plinth != null) _plinth.Dispose();
            if (_texture != null) _texture.Dispose();
            _studio.Dispose();
        }
    }
}
