using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;
using BirdGame.Content.Models;
using BirdGame.Core;
using BirdGame.Rendering;
using BirdGame.World;

namespace BirdGame.Content
{
    /// <summary>
    /// Camera shots for the trailer (developer scene): --scene trailer --set script=tools/trailer/shots.txt --set shot=NAME, recorded with
    /// --set record=FILE (see GameApp). Real maps, birds and animations, authored camera and flight paths. The script format is in tools/trailer/shots.txt.
    /// </summary>
    public sealed class TrailerScene : Scene
    {
        sealed class Key { public float T; public float[] V; }
        sealed class Actor
        {
            public string Species; public BirdVisual Visual; public BirdAnimator Anim; public float Yaw, Scale = 1f, Alert = 0.4f, Rate = 1f, Bank, HeadYaw;
            public readonly List<Key> Path = new List<Key>(); public readonly List<KeyValuePair<float, string>> Modes = new List<KeyValuePair<float, string>>(), Actions = new List<KeyValuePair<float, string>>();
            public Vector3 Offset; public Actor Lead; public float Wobble; public int ActionAt; public bool Ground;
        }

        readonly Camera _cam = new Camera(); readonly Lighting _light = new Lighting();
        readonly List<Actor> _actors = new List<Actor>(); readonly List<Key> _camKeys = new List<Key>(); readonly Dictionary<string, BirdVisual> _visuals = new Dictionary<string, BirdVisual>();
        GameWorld _world; string _map = "forest_valley", _ambient; float _time = 0.4f, _fov = 50f, _t, _far, _shake; bool _follow; float? _clouds, _fog;

        readonly List<KeyValuePair<float, string>> _bursts = new List<KeyValuePair<float, string>>(); int _burstAt;

        static float P(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }
        /// <summary>"12" = absolute height, "g3" = 3 m above the ground or water.</summary>
        float Y(string s, float x, float z) { return s[0] == 'g' ? _world.GetGroundHeight(x, z) + P(s.Substring(1)) : P(s); }

        public override void Enter()
        {
            var args = GameArgs.Current; string want = args.Get("shot", ""); var lines = new List<string[]>(); bool on = false;
            foreach (var raw in File.ReadAllLines(args.Get("script", "tools/trailer/shots.txt")))
            {
                int c = raw.IndexOf('#'); var f = (c >= 0 ? raw.Substring(0, c) : raw).Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length == 0) continue;
                if (f[0] == "shot") { on = f[1] == want; continue; }
                if (on) lines.Add(f);
            }
            if (lines.Count == 0) throw new InvalidDataException("No shot '" + want + "'");
            foreach (var f in lines) if (f[0] == "map") _map = f[1];
            _world = MapCatalog.Create(_map, -1); _world.LoadGraphics(Engine);
            Actor a = null;
            foreach (var f in lines) if (f[0] == "origin") // coordinates relative to the player's start of this map
                foreach (var g in lines)
                {
                    int[] at = g[0] == "cam" ? new[] { 2, 4, 5, 7 } : g[0] == "p" ? new[] { 2, 4 } : new int[0];
                    for (int i = 0; i < at.Length; i++) g[at[i]] = (P(g[at[i]]) + (i % 2 == 0 ? _world.PlayerSpawn.X : _world.PlayerSpawn.Z)).ToString(CultureInfo.InvariantCulture);
                }
            foreach (var f in lines)
                switch (f[0])
                {
                    case "time": _time = P(f[1]); break;
                    case "fov": _fov = P(f[1]); break;
                    case "far": _far = P(f[1]); break;
                    case "clouds": _clouds = P(f[1]); break;
                    case "fog": _fog = P(f[1]); break;
                    case "shake": _shake = P(f[1]); break;
                    case "ambient": _ambient = f[1]; break;
                    case "clear": var pw = _world as ProceduralWorld; if (pw != null) pw.ClearZones.Add(new Vector3(P(f[1]), P(f[3]), P(f[2]))); break; // clear X Z RADIUS: no plants there
                    case "cam": // cam T x y z lookx looky lookz
                        { float x = P(f[2]), z = P(f[4]), lx = P(f[5]), lz = P(f[7]); _camKeys.Add(new Key { T = P(f[1]), V = new[] { x, Y(f[3], x, z), z, lx, Y(f[6], lx, lz), lz } }); break; }
                    case "follow": // follow T right up forward lookright lookup lookforward (hero frame, metres)
                        _follow = true; _camKeys.Add(new Key { T = P(f[1]), V = new[] { P(f[2]), P(f[3]), P(f[4]), P(f[5]), P(f[6]), P(f[7]) } }); break;
                    case "bird": a = Add(f[1]); if (f.Length > 2) a.Scale = P(f[2]); break;
                    case "p": { float x = P(f[2]), z = P(f[4]); a.Path.Add(new Key { T = P(f[1]), V = new[] { x, Y(f[3], x, z), z } }); break; }
                    case "wing": // wing SPECIES right up forward: flies in formation with the last "bird"
                        { var b = Add(f[1]); b.Lead = a; b.Wobble = _actors.Count * 1.7f; b.Offset = new Vector3(-P(f[2]), P(f[3]), P(f[4])); break; }
                    case "burst": _bursts.Add(new KeyValuePair<float, string>(P(f[1]), f[2])); break; // burst T PRESET at the first bird
                    case "yaw": a.Yaw = P(f[1]) * F.Deg; break;
                    case "head": a.HeadYaw = P(f[1]) * F.Deg; break;
                    case "rate": a.Rate = P(f[1]); break;
                    case "mode": a.Modes.Add(new KeyValuePair<float, string>(P(f[1]), f[2])); break;
                    case "act": a.Actions.Add(new KeyValuePair<float, string>(P(f[1]), f[2])); break;
                    case "flock": // flock SPECIES COUNT SPREAD SEED: birds around the path of the last "bird"
                        {
                            var rng = new Random(int.Parse(f[4])); float s = P(f[3]);
                            for (int i = 0; i < int.Parse(f[2]); i++)
                            {
                                var b = Add(f[1]); b.Lead = a; b.Wobble = (float)rng.NextDouble() * 6.28f; b.Rate = 0.92f + 0.16f * (float)rng.NextDouble();
                                b.Offset = new Vector3(((float)rng.NextDouble() - .5f) * 2f * s, ((float)rng.NextDouble() - .5f) * .8f * s, ((float)rng.NextDouble() - .5f) * 2.4f * s);
                            }
                            break;
                        }
                    case "map": case "origin": break;
                    default: throw new InvalidDataException("Unknown trailer command " + f[0]);
                }
        }

        Actor Add(string species)
        {
            BirdVisual v; if (!_visuals.TryGetValue(species, out v)) _visuals[species] = v = new BirdVisual(Engine, species, null);
            var a = new Actor { Species = species, Visual = v, Anim = new BirdAnimator(v.Model) }; a.Anim.Desync(_actors.Count); _actors.Add(a); return a;
        }

        /// <summary>Smooth path through the keys (cubic Hermite, tangents from the neighbours); held before the first and after the last key.</summary>
        static float[] At(List<Key> k, float t)
        {
            if (k.Count == 1 || t <= k[0].T) return k[0].V;
            int n = k.Count - 1; if (t >= k[n].T) return k[n].V;
            int i = 0; while (t > k[i + 1].T) i++;
            var a = k[i]; var b = k[i + 1]; float h = b.T - a.T, u = (t - a.T) / h, u2 = u * u, u3 = u2 * u; var r = new float[a.V.Length];
            for (int c = 0; c < r.Length; c++)
            {
                float s = (b.V[c] - a.V[c]) / h, m0 = i > 0 ? (b.V[c] - k[i - 1].V[c]) / (b.T - k[i - 1].T) : s, m1 = i + 2 <= n ? (k[i + 2].V[c] - a.V[c]) / (k[i + 2].T - a.T) : s;
                r[c] = (2 * u3 - 3 * u2 + 1) * a.V[c] + (u3 - 2 * u2 + u) * h * m0 + (-2 * u3 + 3 * u2) * b.V[c] + (u3 - u2) * h * m1;
            }
            return r;
        }

        static Vector3 V3(float[] v, int o = 0) { return new Vector3(v[o], v[o + 1], v[o + 2]); }

        static Vector3 PathPos(Actor a, float t)
        {
            var k = a.Path; int n = k.Count - 1; // extrapolate, so that birds never stop dead at the ends of the shot
            if (n > 0 && t > k[n].T) return V3(k[n].V) + (V3(k[n].V) - V3(At(k, k[n].T - 0.05f))) * ((t - k[n].T) / 0.05f);
            if (n > 0 && t < k[0].T) return V3(k[0].V) + (V3(k[0].V) - V3(At(k, k[0].T + 0.05f))) * ((k[0].T - t) / 0.05f);
            return V3(At(k, t));
        }

        static float YawAt(Actor a, float t) { var d = PathPos(a, t + 0.12f) - PathPos(a, t - 0.12f); return d.X * d.X + d.Z * d.Z < 0.002f ? a.Yaw : F.Atan2(d.X, d.Z); }

        static float Wrap(float x) { while (x > Math.PI) x -= F.TwoPi; while (x < -Math.PI) x += F.TwoPi; return x; }

        void Pose(Actor a, float t, out Vector3 pos, out float yaw, out float pitch, out float bank, out float speed)
        {
            var p = a.Lead ?? a; pos = PathPos(p, t); var v = (PathPos(p, t + 0.1f) - PathPos(p, t - 0.1f)) / 0.2f; speed = v.Length(); yaw = YawAt(p, t);
            pitch = speed > 0.5f ? (float)Math.Asin(F.Clamp(v.Y / speed, -1f, 1f)) * 0.8f : 0f;
            bank = speed > 2f ? F.Clamp(-Wrap(YawAt(p, t + 0.25f) - YawAt(p, t - 0.25f)) * 2f * speed / 9.81f * 0.8f, -1.1f, 1.1f) : 0f;
            if (a.Lead != null)
            {
                var o = a.Offset + new Vector3(F.Sin(t * 0.9f + a.Wobble), 0.6f * F.Sin(t * 1.3f + a.Wobble * 2f), F.Sin(t * 0.7f + a.Wobble * 3f)) * 0.5f;
                pos += Vector3.Transform(o, Matrix4x4.CreateRotationY(yaw)); yaw += 0.08f * F.Sin(t + a.Wobble);
            }
        }

        static BirdLocomotion ModeAt(Actor a, float t)
        {
            var list = a.Modes.Count == 0 && a.Lead != null ? a.Lead.Modes : a.Modes; string m = list.Count > 0 ? list[0].Value : a.Lead != null ? "Fly" : "Idle";
            foreach (var k in list) if (t >= k.Key) m = k.Value;
            return (BirdLocomotion)Enum.Parse(typeof(BirdLocomotion), m);
        }

        public override void Update(float dt)
        {
            _t += dt;
            foreach (var a in _actors)
            {
                Vector3 pos; float yaw, pitch, bank, speed; Pose(a, _t, out pos, out yaw, out pitch, out bank, out speed);
                while (a.ActionAt < a.Actions.Count && _t >= a.Actions[a.ActionAt].Key)
                {
                    string n = a.Actions[a.ActionAt++].Value;
                    if (n == "Call") a.Anim.Call(0.7f); else a.Anim.Trigger((BirdAction)Enum.Parse(typeof(BirdAction), n));
                }
                a.Anim.Update(dt, new BirdAnimParams { Mode = ModeAt(a, _t), Speed = speed, FlapRate = a.Rate, Bank = bank, Pitch = pitch, Alert = a.Alert, HeadYaw = a.HeadYaw, Action = a.Anim.CurrentAction });
            }
        }

        public override void Render(float dt)
        {
            Vector3 eye, look; var c = At(_camKeys, _t);
            if (_follow)
            {
                Vector3 p; float yaw, b, q, s; Pose(_actors[0], _t, out p, out yaw, out q, out b, out s);
                float y = 0; for (int i = -4; i <= 4; i++) y += Wrap(YawAt(_actors[0], _t + i * 0.08f) - yaw); yaw += y / 9f; // the camera turns softer than the bird
                var m = Matrix4x4.CreateRotationY(yaw); eye = p + Vector3.Transform(new Vector3(-c[0], c[1], c[2]), m); look = p + Vector3.Transform(new Vector3(-c[3], c[4], c[5]), m);
            }
            else { eye = V3(c); look = V3(c, 3); }
            if (_shake > 0) { eye += new Vector3(F.Sin(_t * 2.3f), F.Sin(_t * 3.1f + 1f), F.Sin(_t * 1.9f + 2f)) * 0.03f * _shake; look += new Vector3(F.Sin(_t * 2.9f + 3f), F.Sin(_t * 2.1f), F.Sin(_t * 3.3f)) * 0.06f * _shake; }
            eye.Y = Math.Max(eye.Y, _world.GetGroundHeight(eye.X, eye.Z) + 0.12f);
            _cam.Position = eye; _cam.Target = look; _cam.Up = Vector3.UnitY; _cam.FovDegrees = _fov; _cam.Near = 0.08f; _cam.UseViewDistanceSetting = false; _cam.Far = _far > 0 ? _far : 2400f;
            var r = Engine.Renderer; _light.SetTimeOfDay(_time); _world.SetupAir(_light);
            if (_clouds.HasValue) _light.CloudCoverage = _clouds.Value;
            if (_fog.HasValue) { _light.FogDensity *= _fog.Value; _light.FogHeightDensity *= _fog.Value; }
            r.Begin(_cam, _light, _t); _world.Render(r, _cam, _t);
            foreach (var a in _actors)
            {
                Vector3 pos; float yaw, pitch, bank, speed; Pose(a, _t, out pos, out yaw, out pitch, out bank, out speed);
                a.Visual.Draw(r, BirdVisual.World(pos, yaw, pitch, bank, a.Scale), a.Anim);
            }
            while (_burstAt < _bursts.Count && _t >= _bursts[_burstAt].Key)
                r.Particles.Burst((ParticlePreset)Enum.Parse(typeof(ParticlePreset), _bursts[_burstAt++].Value), PathPos(_actors[0], _t) + new Vector3(0, 0.4f, 0), Vector3.UnitY, 14);
            if (_ambient != null) r.Particles.SetAmbient((AmbientEffect)Enum.Parse(typeof(AmbientEffect), _ambient), 0.7f, eye + Vector3.Normalize(look - eye) * 9f);
            r.End();
        }

        public override void Exit() { foreach (var v in _visuals.Values) v.Dispose(); if (_world != null) _world.Dispose(); }
    }
}
