using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.Rendering;

namespace BirdGame.Scenes
{
    /// <summary>
    /// The arena boundary: a thin light line that follows the ground, wooden stakes with small pennants, and three faint bands in the
    /// air that only appear on the part of the wall the player is close to.
    /// </summary>
    public sealed partial class GameScene
    {
        const int WallSectors = 48, WallFades = 4;
        const float WallNear = 20f;
        Mesh _borderLine, _borderPosts;
        Mesh[] _wall;
        Material _borderMat, _postMat;
        Material[] _wallMats;
        Vector3 _borderCenter;
        float _borderRadius;

        void DrawArenaBorder(SceneRenderer r)
        {
            if (_arena == null) return;
            if (_borderLine == null || _borderCenter != _arena.Center || _borderRadius != _arena.Radius) BuildArenaBorder();
            r.Draw(_borderLine, _borderMat, Matrix4x4.Identity);
            r.Draw(_borderPosts, _postMat, Matrix4x4.Identity);

            var p = _player.Position;
            var d = p - _borderCenter; d.Y = 0;
            if (d.Length() < _borderRadius - WallNear) return;
            for (int i = 0; i < WallSectors; i++)
            {
                float a = (i + 0.5f) * MathX.TwoPi / WallSectors;
                float dx = _borderCenter.X + (float)Math.Sin(a) * _borderRadius - p.X, dz = _borderCenter.Z + (float)Math.Cos(a) * _borderRadius - p.Z;
                float k = 1f - (float)Math.Sqrt(dx * dx + dz * dz) / WallNear;
                if (k <= 0f) continue;
                r.Draw(_wall[i], _wallMats[Math.Min(WallFades - 1, (int)(k * WallFades))], Matrix4x4.CreateTranslation(0, Math.Max(0f, p.Y - _valley.GetGroundHeight(p.X, p.Z) - 1.5f), 0));
            }
        }

        Vector3 RimPoint(float angle, float radius, float lift)
        {
            float x = _borderCenter.X + (float)Math.Sin(angle) * radius, z = _borderCenter.Z + (float)Math.Cos(angle) * radius;
            float y = _valley.GetGroundHeight(x, z), wh; bool frozen;
            if (_valley.GetWater(x, z, out wh, out frozen)) y = Math.Max(y, wh);
            return new Vector3(x, y + lift, z);
        }

        void BuildArenaBorder()
        {
            DisposeArenaBorder();
            _borderCenter = _arena.Center; _borderRadius = _arena.Radius;
            var light = new Vector4(1f, 0.96f, 0.86f, 1f);
            if (_borderMat == null)
            {
                _borderMat = new Material { Kind = MaterialKind.Unlit, Tint = light, Opacity = 0.6f, DoubleSided = true, CastShadows = false };
                _postMat = new Material { Roughness = 0.85f, DoubleSided = true };
                _wallMats = new Material[WallFades];
                for (int i = 0; i < WallFades; i++) { _wallMats[i] = _borderMat.Clone(); _wallMats[i].Opacity = 0.16f * (i + 1); }
            }
            int seg = (int)(MathX.TwoPi * _borderRadius / 1.5f);
            var line = new MeshData();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * MathX.TwoPi / seg;
                for (int s = 0; s < 2; s++) line.AddVertex(RimPoint(a, _borderRadius + 0.3f + s * 0.16f, 0.05f), Vector3.UnitY, Vector2.Zero, Vector4.One);
                if (i > 0) { int k = i * 2; line.AddQuad(k - 2, k - 1, k + 1, k); }
            }
            _borderLine = new Mesh(Engine.GL, line);

            var posts = new MeshData();
            var wood = new Vector4(0.42f, 0.31f, 0.21f, 1f);
            int n = Math.Max(16, (int)(MathX.TwoPi * _borderRadius / 14f));
            for (int i = 0; i < n; i++)
            {
                float a = i * MathX.TwoPi / n;
                var foot = RimPoint(a, _borderRadius + 0.4f, -0.15f);
                Primitives.Cylinder(posts, foot, 0.055f, 0.04f, 2.5f, wood, 7);
                // pennant along the rim; the half of the circle belongs to the team that starts there (blue -X, red +X)
                var c = TeamColors[Math.Sin(a) < 0 ? 0 : 1];
                var col = new Vector4(c.X * 0.75f + 0.1f, c.Y * 0.75f + 0.1f, c.Z * 0.75f + 0.1f, 1f);
                var t = new Vector3((float)Math.Cos(a), 0, -(float)Math.Sin(a));
                var nrm = new Vector3((float)Math.Sin(a), 0, (float)Math.Cos(a));
                var top = foot + new Vector3(0, 2.45f, 0);
                int v = posts.AddVertex(top, nrm, Vector2.Zero, col);
                posts.AddVertex(top - Vector3.UnitY * 0.45f, nrm, Vector2.Zero, col);
                posts.AddVertex(top + t * 0.85f - Vector3.UnitY * 0.25f, nrm, Vector2.Zero, col);
                posts.AddTriangle(v, v + 1, v + 2);
            }
            _borderPosts = new Mesh(Engine.GL, posts);

            _wall = new Mesh[WallSectors];
            float[] heights = { 0.6f, 1.7f, 2.8f };
            for (int i = 0; i < WallSectors; i++)
            {
                var m = new MeshData();
                foreach (float h in heights)
                    for (int k = 0; k <= 6; k++)
                    {
                        float a = (i + k / 6f) * MathX.TwoPi / WallSectors;
                        for (int s = 0; s < 2; s++) m.AddVertex(RimPoint(a, _borderRadius + 0.3f, h + s * 0.11f), Vector3.UnitY, Vector2.Zero, Vector4.One);
                        int v = m.VertexCount;
                        if (k > 0) m.AddQuad(v - 4, v - 3, v - 1, v - 2);
                    }
                _wall[i] = new Mesh(Engine.GL, m);
            }
        }

        void DisposeArenaBorder()
        {
            if (_borderLine != null) _borderLine.Dispose();
            if (_borderPosts != null) _borderPosts.Dispose();
            if (_wall != null) foreach (var m in _wall) m.Dispose();
            _borderLine = _borderPosts = null; _wall = null;
        }
    }
}
