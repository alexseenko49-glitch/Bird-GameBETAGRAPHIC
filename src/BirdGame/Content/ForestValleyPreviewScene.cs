using System;
using System.Diagnostics;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdEngine.UI;
using BirdGame.Content.Geometry;
using BirdGame.Content.Models;
using BirdGame.Core;
using BirdGame.World;

namespace BirdGame.Content
{
    /// <summary>
    /// Forest Valley preview (developer scene). Fly-through camera (WASD + mouse drag, Shift fast) or preset views:
    /// --set view=overview|forest|winter|plains|lake|spawn|ground  --set cam=x,y,z --set look=x,y,z --set time=0.42
    /// Shows generation time, draw calls and triangles. A few NPC birds are drawn to check scale.
    /// </summary>
    public sealed class ForestValleyPreviewScene : Scene
    {
        GameWorld _valley;
        float _far;
        readonly Camera _cam = new Camera();
        readonly Lighting _light = new Lighting();
        float _t, _yaw, _pitch;
        Vector3 _pos;
        double _genMs, _gpuMs;
        BirdModelCache _birds;
        BirdAnimator[] _anims;
        Material _birdMat;

        public override void Enter()
        {
            var args = GameArgs.Current;
            var sw = Stopwatch.StartNew();
            _valley = MapCatalog.Create(args.Get("map", MapCatalog.DefaultMapId), (int)args.GetFloat("seed", -1));
            _genMs = sw.Elapsed.TotalMilliseconds;
            sw.Restart();
            _valley.LoadGraphics(Engine);
            _gpuMs = sw.Elapsed.TotalMilliseconds;
            BirdGame.Common.Log.Info(string.Format(_valley.MapId + ": generate {0:0} ms, LoadGraphics {1:0} ms, {2} perches, {3} nests, {4} lakes, {5} resource spawns",
                _genMs, _gpuMs, _valley.Perches.Count, _valley.Nests.Count, _valley.Lakes.Count, _valley.ResourceSpawns.Count));
            _light.TimeOfDay = args.GetFloat("time", 0.42f);
            string view = args.Get("view", "overview"); _noHud = args.Get("hud", "1") == "0";
            _far = args.GetFloat("far", view == "overview" ? 2400f : 0f);
            Vector3 look;
            switch (view)
            {
                case "forest": _pos = new Vector3(-380, 0, -60); look = new Vector3(-300, 0, 20); _pos.Y = _valley.GetHeight(_pos.X, _pos.Z) + 28; look.Y = _valley.GetHeight(look.X, look.Z) + 8; break;
                case "winter": _pos = new Vector3(-60, 0, -170); look = new Vector3(10, 0, -20); _pos.Y = _valley.GetHeight(_pos.X, _pos.Z) + 35; look.Y = _valley.GetHeight(look.X, look.Z); break;
                case "plains": _pos = new Vector3(260, 0, -120); look = new Vector3(400, 0, 40); _pos.Y = _valley.GetHeight(_pos.X, _pos.Z) + 14; look.Y = _valley.GetHeight(look.X, look.Z) + 3; break;
                case "lake":
                    {
                        var l = _valley.Lakes[Math.Min(_valley.Lakes.Count - 1, (int)args.GetFloat("lake", 0))];
                        _pos = l.Center + new Vector3(l.Radius * 1.6f, 0, l.Radius * 1.2f);
                        if (_valley.MapId != ForestValley.Id) _pos = ClearLakeView(l); // FV keeps its 0.1 framing
                        _pos.Y = _valley.GetHeight(_pos.X, _pos.Z) + 9; look = l.Center + new Vector3(0, 1, 0); break;
                    }
                case "spawn": _pos = _valley.PlayerSpawn + new Vector3(4, 2.5f, -5); look = _valley.PlayerSpawn + new Vector3(0, 0.6f, 0); break;
                case "ground": _pos = new Vector3(-330, 0, 40); _pos.Y = _valley.GetHeight(_pos.X, _pos.Z) + 1.8f; look = _pos + new Vector3(30, 2, 10); break;
                default: _pos = new Vector3(0, 720, 760); look = new Vector3(0, 0, 0); break;
            }
            if (view == "overview" || args.Has("fog")) { _light.FogDensity = args.GetFloat("fog", 0.0004f); _light.FogHeightDensity = _light.FogDensity * 0.5f; }
            if (args.Has("cam")) _pos = ParseV(args.Get("cam"), _pos);
            if (args.Has("look")) look = ParseV(args.Get("look"), look);
            // camg/lookg = "x,h,z" with h above the terrain (map-independent views)
            if (args.Has("camg")) { _pos = ParseV(args.Get("camg"), _pos); _pos.Y += _valley.GetHeight(_pos.X, _pos.Z); }
            if (args.Has("lookg")) { look = ParseV(args.Get("lookg"), look); look.Y += _valley.GetHeight(look.X, look.Z); }
            Vector3 d = Vector3.Normalize(look - _pos);
            _yaw = F.Atan2(d.X, d.Z); _pitch = (float)Math.Asin(d.Y);
            _birdMat = BirdMaterials.Create(Engine);
            _birds = new BirdModelCache(Engine.GL);
            _anims = new BirdAnimator[12];
        }

        /// <summary>Camera spot on the lake shore with the fewest branches (perches) between it and the water.</summary>
        Vector3 ClearLakeView(BirdGame.World.Lake l)
        {
            Vector3 best = l.Center + new Vector3(l.Radius * 1.6f, 0, l.Radius * 1.2f);
            float bestScore = float.MaxValue;
            for (int k = 0; k < 24; k++)
            {
                float a = k * 6.2831853f / 24f;
                var dir = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a));
                Vector3 cam = l.Center + dir * (l.Radius * 1.45f + 8f);
                if (Math.Abs(cam.X) > _valley.HalfSizeX - 20 || Math.Abs(cam.Z) > _valley.HalfSizeZ - 20) continue;
                float score = 0;
                for (int i = 0; i <= 8; i++)
                {
                    Vector3 p = Vector3.Lerp(cam, l.Center + dir * l.Radius, i / 8f);
                    foreach (var pr in _valley.Perches)
                    {
                        float dx = pr.Position.X - p.X, dz = pr.Position.Z - p.Z;
                        if (dx * dx + dz * dz < 36f) score += 1f;
                    }
                }
                score += Math.Max(0, _valley.GetHeight(cam.X, cam.Z) - l.WaterHeight - 6f) * 2f; // avoid steep banks
                if (score < bestScore) { bestScore = score; best = cam; }
            }
            return best;
        }

        static Vector3 ParseV(string s, Vector3 def)
        {
            var p = s.Split(',');
            if (p.Length != 3) return def;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            return new Vector3(float.Parse(p[0], ci), float.Parse(p[1], ci), float.Parse(p[2], ci));
        }

        public override void Update(float dt)
        {
            _t += dt;
            var inp = Engine.Input;
            if (inp.MouseDown(1) || inp.MouseDown(0)) { _yaw -= inp.MouseDelta.X * 0.004f; _pitch = F.Clamp(_pitch - inp.MouseDelta.Y * 0.004f, -1.5f, 1.5f); }
            Vector3 fwd = new Vector3(F.Sin(_yaw) * F.Cos(_pitch), F.Sin(_pitch), F.Cos(_yaw) * F.Cos(_pitch));
            Vector3 right = Vector3.Normalize(Vector3.Cross(fwd, Vector3.UnitY));
            float sp = inp.IsDown(Silk.NET.Input.Key.ShiftLeft) ? 120f : 25f;
            if (inp.IsDown(Silk.NET.Input.Key.W)) _pos += fwd * sp * dt;
            if (inp.IsDown(Silk.NET.Input.Key.S)) _pos -= fwd * sp * dt;
            if (inp.IsDown(Silk.NET.Input.Key.D)) _pos += right * sp * dt;
            if (inp.IsDown(Silk.NET.Input.Key.A)) _pos -= right * sp * dt;
            if (inp.WasPressed(Silk.NET.Input.Key.Escape)) Engine.Quit();
            for (int i = 0; i < _anims.Length; i++)
                if (_anims[i] != null) _anims[i].Update(dt, new BirdAnimParams { Mode = BirdLocomotion.Idle, FlapRate = 1 });
        }

        public override void Render(float dt)
        {
            Vector3 fwd = new Vector3(F.Sin(_yaw) * F.Cos(_pitch), F.Sin(_pitch), F.Cos(_yaw) * F.Cos(_pitch));
            _cam.Position = _pos; _cam.Target = _pos + fwd;
            _cam.Near = 0.1f; _cam.Far = Math.Max(400f, Engine.Settings.Graphics.ViewDistance);
            if (_far > 0) { _cam.UseViewDistanceSetting = false; _cam.Far = _far; } _cam.FovDegrees = 65f;
            var r = Engine.Renderer;
            if (!(_valley is ForestValley)) { _light.SetTimeOfDay(_light.TimeOfDay); _valley.SetupAir(_light); }
            r.Begin(_cam, _light, _t);
            _valley.Render(r, _cam, _t);
            // a few birds around the spawn nest to check scale
            string[] ids = { "robin", "blue_jay", "pigeon", "parrot", "raven", "eagle" };
            for (int i = 0; i < ids.Length; i++)
            {
                var inst = _birds.Get(ids[i]);
                if (_anims[i] == null) { _anims[i] = new BirdAnimator(inst.Model); _anims[i].Desync(i); }
                Vector3 p = _valley.PlayerSpawn + new Vector3(-2.5f + i * 1.0f, 0, 2f);
                p.Y = _valley.GetGroundHeight(p.X, p.Z);
                inst.Draw(r, _birdMat, Matrix4x4.CreateScale(inst.Model.DisplayScale) * Matrix4x4.CreateRotationY(2.6f) * Matrix4x4.CreateTranslation(p), _anims[i]);
            }
            r.End();
            if (_noHud) return; // --set hud=0: clean pictures for the map cards
            var ui = Engine.UI;
            ui.Begin(Engine.Width, Engine.Height);
            float s = ui.Scale;
            ui.DrawTextShadow(string.Format("FOREST VALLEY PREVIEW  gen {0:0} ms + gpu {1:0} ms   draws {2}  tris {3:0.0}k   region {4}   pos {5:0},{6:0},{7:0}",
                _genMs, _gpuMs, r.DrawCalls, r.Triangles / 1000f, _valley.GetRegion(_pos.X, _pos.Z), _pos.X, _pos.Y, _pos.Z), new Vector2(12 * s, 10 * s), 15 * s, Vector4.One);
            ui.End();
            if (Engine.FrameCount % 120 == 30) BirdGame.Common.Log.Info("Valley frame: draws " + r.DrawCalls + " (shadow " + r.ShadowDrawCalls + "), tris " + r.Triangles + "; valley main pass: draws " + _valley.LastDraws + ", tris " + _valley.LastTriangles + ", prop instances " + _valley.LastPropInstances);
        }

        bool _noHud;
        public override void Exit()
        {
            if (_valley != null) _valley.Dispose();
            if (_birds != null) _birds.Dispose();
        }
    }
}
