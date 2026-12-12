using System.Numerics;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdEngine.UI;
using BirdGame.Common;

namespace BirdGame.Scenes
{
    /// <summary>Milestone 1 smoke-test scene: proves window, GL, 3D pipeline, fonts (incl. Cyrillic) and widgets work.</summary>
    public sealed class TestScene : Scene
    {
        Camera _cam = new Camera();
        Lighting _light = new Lighting();
        Mesh _ground, _cube;
        Material _groundMat, _cubeMat;
        Gui _gui;
        float _t;

        public override void Enter()
        {
            var gl = Engine.GL;
            var g = new MeshData();
            int a = g.AddVertex(new Vector3(-50, 0, -50), Vector3.UnitY, new Vector2(0, 0), new Vector4(0.35f, 0.55f, 0.25f, 1));
            int b = g.AddVertex(new Vector3(50, 0, -50), Vector3.UnitY, new Vector2(10, 0), new Vector4(0.35f, 0.55f, 0.25f, 1));
            int c = g.AddVertex(new Vector3(50, 0, 50), Vector3.UnitY, new Vector2(10, 10), new Vector4(0.35f, 0.55f, 0.25f, 1));
            int d = g.AddVertex(new Vector3(-50, 0, 50), Vector3.UnitY, new Vector2(0, 10), new Vector4(0.35f, 0.55f, 0.25f, 1));
            g.AddQuad(a, d, c, b);
            _ground = new Mesh(gl, g);
            _cube = new Mesh(gl, Box(new Vector4(0.2f, 0.45f, 0.9f, 1)));
            _groundMat = new Material();
            _cubeMat = new Material { Roughness = 0.4f };
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
        }

        static MeshData Box(Vector4 color)
        {
            var m = new MeshData();
            Vector3[] n = { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ };
            foreach (var f in n)
            {
                Vector3 u = System.Math.Abs(f.Y) > 0.5f ? Vector3.UnitX : Vector3.UnitY;
                Vector3 v = Vector3.Cross(f, u);
                int i0 = m.AddVertex(f - u - v, f, Vector2.Zero, color);
                int i1 = m.AddVertex(f + u - v, f, Vector2.UnitX, color);
                int i2 = m.AddVertex(f + u + v, f, Vector2.One, color);
                int i3 = m.AddVertex(f - u + v, f, Vector2.UnitY, color);
                m.AddQuad(i0, i1, i2, i3);
            }
            return m;
        }

        public override void Update(float dt) { _t += dt; }

        public override void Render(float dt)
        {
            _cam.Position = new Vector3((float)System.Math.Sin(_t * 0.3) * 8, 4, (float)System.Math.Cos(_t * 0.3) * 8);
            _cam.Target = new Vector3(0, 1, 0);
            var r = Engine.Renderer;
            r.Begin(_cam, _light, _t);
            r.Draw(_ground, _groundMat, Matrix4x4.Identity);
            r.Draw(_cube, _cubeMat, Matrix4x4.CreateRotationY(_t) * Matrix4x4.CreateTranslation(0, 1, 0));
            r.End();

            var ui = Engine.UI;
            ui.Begin(Engine.Width, Engine.Height);
            _gui.Begin(dt);
            float s = ui.Scale;
            ui.DrawTextShadow("BIRD GAME", new Vector2(Engine.Width / 2f, 40 * s), 72 * s, Vector4.One, TextAlign.Center, true, 3 * s);
            ui.DrawTextShadow("BETA GRAPHICS — Лесная долина — Лісова долина", new Vector2(Engine.Width / 2f, 125 * s), 24 * s, Vector4.One, TextAlign.Center, false);
            _gui.Button(RectF.Centered(new Vector2(Engine.Width / 2f, 330 * s), 300 * s, 56 * s), "PLAY");
            _gui.Button(RectF.Centered(new Vector2(Engine.Width / 2f, 400 * s), 300 * s, 56 * s), "ИГРАТЬ");
            ui.DrawDiamondIcon(new Vector2(Engine.Width / 2f, 480 * s), 40 * s);
            ui.DrawText(GameInfo.VersionLabel + "   " + Engine.GpuRenderer, new Vector2(12 * s, Engine.Height - 30 * s), 16 * s, Vector4.One);
            _gui.End();
            ui.End();
        }
    }
}
