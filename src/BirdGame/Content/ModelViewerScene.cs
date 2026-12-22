using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdEngine.UI;
using BirdGame.Content.Environment;
using BirdGame.Content.Geometry;
using BirdGame.Content.Models;
using BirdGame.Core;
using BirdGame.World;

namespace BirdGame.Content
{
    /// <summary>
    /// Model viewer (--scene models). Shows all 12 birds (normalized size, two rows: playable / NPC) on a turntable,
    /// or a single bird. Automation: --set species=eagle --set anim=fly --set yaw=0.6 --set lod=1 --set acc=acc_top_hat
    /// --set view=props (environment props) --set dist=2.5 --set pitch=0.3 --set real=1 (real sizes) --set spin=0.
    /// Fixed head/body cameras for before/after comparisons (exact head tracking, no look-around): --set cams=side,q34,front,back34,body,bodyfront,
    /// bodyback,play,fly,flytop,flyunder (one per second of viewer time; combine with --fixed-dt 0.1 --shots "0.9:a.png,1.9:b.png");
    /// --set sun=azimuth,elevation (degrees; 0 = from the camera side of +Z), --set bg=1 neutral studio background without the ground.
    /// Keys: 1-9/0 animation mode, Left/Right rotate, Up/Down zoom, Tab next species.
    /// </summary>
    public sealed class ModelViewerScene : Scene
    {

        BirdAction _action = BirdAction.None; float _atime; bool _face;        sealed class Entry { public string Id, Label; public BirdModelInstance Inst; public BirdAnimator Anim; public Vector3 Pos; public float Scale; public float Height; }

        readonly List<Entry> _birds = new List<Entry>();
        readonly Camera _cam = new Camera();
        readonly Lighting _light = new Lighting();
        Material _birdMat, _groundMat;
        Mesh _ground;
        EnvironmentModels _env;
        NatureKit _kit;
        float _t, _yaw = 0.5f, _dist = 6f, _pitch = 0.32f;
        bool _spin = true, _props;
        float _birdYaw;
        string _single;
        BirdLocomotion _mode = BirdLocomotion.Idle;
        int _lod;
        Vector3 _focus;
        string[] _cams; bool _plain; Material _bgMat;

        /// <summary>One fixed camera of the comparison set: yaw/pitch (radians), distance (metres) and what it looks at.</summary>
        struct CamPreset { public float Yaw, Pitch, Dist, Fov; public bool Head; public BirdLocomotion Mode; public float LookY; }

        static CamPreset Preset(string id)
        {
            const float d = F.Deg;
            switch (id)
            {
                case "front": return new CamPreset { Yaw = 0f, Pitch = 2f * d, Dist = 0.62f, Fov = 19f, Head = true };
                case "q34": return new CamPreset { Yaw = 32f * d, Pitch = 6f * d, Dist = 0.66f, Fov = 19f, Head = true };
                case "ref": return new CamPreset { Yaw = -24f * d, Pitch = 14f * d, Dist = 0.75f, Fov = 24f, Head = true }; // the user's reference photo
                case "back34": return new CamPreset { Yaw = 140f * d, Pitch = 14f * d, Dist = 0.75f, Fov = 24f, Head = true };
                case "body": return new CamPreset { Yaw = 90f * d, Pitch = 4f * d, Dist = 2.6f, Fov = 19f, LookY = 0.37f };
                case "bodyq": return new CamPreset { Yaw = 40f * d, Pitch = 8f * d, Dist = 2.6f, Fov = 19f, LookY = 0.37f };
                case "bodyfront": return new CamPreset { Yaw = 0f, Pitch = 4f * d, Dist = 2.6f, Fov = 19f, LookY = 0.37f };
                case "bodyback": return new CamPreset { Yaw = 150f * d, Pitch = 12f * d, Dist = 2.6f, Fov = 19f, LookY = 0.37f };
                case "feet": return new CamPreset { Yaw = 35f * d, Pitch = 18f * d, Dist = 0.9f, Fov = 26f, LookY = 0.13f };
                case "play": return new CamPreset { Yaw = 155f * d, Pitch = 16f * d, Dist = 3.4f, Fov = 50f, LookY = 0.6f }; // third-person gameplay distance
                case "fly": return new CamPreset { Yaw = 45f * d, Pitch = 8f * d, Dist = 4.2f, Fov = 25f, LookY = 0.55f, Mode = BirdLocomotion.Glide };
                case "flyside": return new CamPreset { Yaw = 90f * d, Pitch = 8f * d, Dist = 4.2f, Fov = 25f, LookY = 0.55f, Mode = BirdLocomotion.Fly };
                case "flytop": return new CamPreset { Yaw = 160f * d, Pitch = 50f * d, Dist = 4.6f, Fov = 25f, LookY = 0.5f, Mode = BirdLocomotion.Glide };
                case "flyunder": return new CamPreset { Yaw = 30f * d, Pitch = -7f * d, Dist = 4.6f, Fov = 25f, LookY = 0.9f, Mode = BirdLocomotion.Glide };
                default: return new CamPreset { Yaw = 90f * d, Pitch = 0f, Dist = 0.66f, Fov = 19f, Head = true }; // side
            }
        }

        public override void Enter()
        {
            var args = GameArgs.Current;
            _single = args.Get("species");
            _lod = (int)args.GetFloat("lod", 0);
            _props = args.Get("view") == "props" || args.Get("view") == "nature";
            _spin = args.GetFloat("spin", _single != null ? 1 : 0) > 0;
            _birdYaw = args.GetFloat("birdyaw", _single != null ? 0f : 0.85f);
            _yaw = args.GetFloat("yaw", _single != null ? 1.0f : 0f);
            _pitch = args.GetFloat("pitch", 0.22f);
            string anim = args.Get("anim");
            if (anim != null) { BirdLocomotion m; if (Enum.TryParse(anim, true, out m)) _mode = m; }
            string action = args.Get("action");
            if (action != null) { BirdAction ac; if (Enum.TryParse(action, true, out ac)) _action = ac; }
            _atime = args.GetFloat("atime", 0);
            _face = args.GetFloat("face", 0) > 0;
            if (args.GetFloat("hd", 0) > 0) _lod = -1;
            _cams = args.Has("cams") ? args.Get("cams").Split(',') : null;
            if (_cams != null) { _spin = false; _birdYaw = args.GetFloat("birdyaw", 0f); }
            _plain = args.GetFloat("bg", 0) > 0;
            if (args.Has("sun"))
            {
                var sp = args.Get("sun").Split(',');
                float az = float.Parse(sp[0], System.Globalization.CultureInfo.InvariantCulture) * F.Deg, el = float.Parse(sp[1], System.Globalization.CultureInfo.InvariantCulture) * F.Deg;
                _light.SunDirection = new Vector3(F.Sin(az) * F.Cos(el), F.Sin(el), F.Cos(az) * F.Cos(el));
            }
            if (args.Has("overcast"))
            {
                _light.SunIntensity = 0.35f; _light.SunColor = new Vector3(0.9f, 0.95f, 1f); _light.CloudCoverage = 1f;
                _light.AmbientSky = new Vector3(0.75f, 0.8f, 0.88f); _light.AmbientGround = new Vector3(0.35f, 0.34f, 0.32f);
            }
            _birdMat = BirdMaterials.Create(Engine);
            _groundMat = new Material { Albedo = Engine.Assets.OptionalTexture("textures/terrain/grass_albedo.png", true, false), UVScale = 1f, Roughness = 0.95f };
            var g = new MeshData();
            Vector4 gc = new Vector4(0.75f, 0.8f, 0.7f, 1);
            int a = g.AddVertex(new Vector3(-60, 0, -60), Vector3.UnitY, new Vector2(0, 0), gc), b = g.AddVertex(new Vector3(60, 0, -60), Vector3.UnitY, new Vector2(40, 0), gc);
            int c = g.AddVertex(new Vector3(60, 0, 60), Vector3.UnitY, new Vector2(40, 40), gc), d = g.AddVertex(new Vector3(-60, 0, 60), Vector3.UnitY, new Vector2(0, 40), gc);
            g.AddQuad(a, d, c, b);
            _ground = new Mesh(Engine.GL, g);

            if (_props)
            {
                if (args.Get("view") == "nature") _kit = new NatureKit(Engine); else _env = new EnvironmentModels(Engine);
                _dist = args.GetFloat("dist", 30f);
                _focus = new Vector3(0, 3f, 0);
                return;
            }

            var app = new BirdAppearance();
            string acc = args.Get("acc");
            if (acc != null) foreach (var s in acc.Split('+')) app.Accessories.Add(s);
            if (args.Has("primary")) app.PrimaryColor = F.Rgb(Convert.ToUInt32(args.Get("primary"), 16));
            if (args.Has("secondary")) app.SecondaryColor = F.Rgb(Convert.ToUInt32(args.Get("secondary"), 16));
            bool real = args.GetFloat("real", 0) > 0;
            if (args.Has("skin")) app.Skin = args.Get("skin");
            var ids = new List<string>();
            var skins = new List<string>();
            string list = args.Get("ids"); // 0.3: --set ids=crow,kiwi,phoenix,eagle:skin_eagle_acid (species[:skin], comma separated)
            if (list != null) { _single = null; foreach (var it in list.Split(',')) { var kv = it.Split(':'); ids.Add(kv[0]); skins.Add(kv.Length > 1 ? kv[1] : null); } }
            else if (_single != null) ids.Add(_single);
            else { foreach (var id in BirdModels.Playable) if (!ids.Contains(id)) ids.Add(id); foreach (var id in BirdModels.Npc) if (!ids.Contains(id)) ids.Add(id); }
            int perRow = (int)args.GetFloat("cols", 6);
            int total = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                var ap = app;
                if (i < skins.Count && skins[i] != null)
                {
                    ap = new BirdAppearance { PrimaryColor = app.PrimaryColor, SecondaryColor = app.SecondaryColor, Skin = skins[i] };
                    ap.Accessories.AddRange(app.Accessories);
                }
                var model = BirdModels.Build(ids[i], ap, _lod);
                total += model.TriangleCount;
                BirdGame.Common.Log.Info(string.Format("Bird {0}{7} lod{1}: {2} tris (rest), {3} parts, height {4:0.00} m, length {5:0.00} m, span {6:0.00} m, fluff tufts {8}",
                    ids[i], _lod, model.TriangleCount, model.Parts.Count, model.Height, model.Length, model.Wingspan, model.SkinId != null ? " [" + model.SkinId + "]" : "", model.FluffTufts));
                if (model.Realistic)
                {
                    var sb = new System.Text.StringBuilder("  parts:");
                    foreach (var pt in model.Parts) sb.Append(' ').Append(pt.Name).Append(' ').Append(pt.Mesh != null ? pt.Mesh.TriangleCount : 0).Append(pt.SurfaceTris > 0 ? "(" + pt.SurfaceTris + ")" : "");
                    BirdGame.Common.Log.Info(sb.ToString());
                    var sw = System.Diagnostics.Stopwatch.StartNew(); BirdModels.Build(ids[i], ap, _lod); BirdGame.Common.Log.Info("  build time (second run) " + sw.ElapsedMilliseconds + " ms");
                }
                var sk = model.SkinId != null ? BirdSkins.Find(model.SkinId) : null;
                var e = new Entry { Id = ids[i], Label = sk != null ? sk.Name : BirdModels.DisplayName(ids[i]), Inst = new BirdModelInstance(Engine.GL, model), Anim = new BirdAnimator(model) };
                e.Anim.Desync(i * 31 + 7);
                e.Anim.NoLookAround = args.GetFloat("face", 0) > 0;
                float norm = real ? 1f : 0.75f / Math.Max(model.Length, model.Height);
                if (_single != null) norm = real ? 1f : 1.2f / Math.Max(model.Length, model.Height);
                e.Scale = norm;
                e.Height = model.Height * norm;
                if (_cams != null) e.Anim.NoLookAround = true;
                int row = i / perRow, col = i % perRow;
                e.Pos = _single != null ? Vector3.Zero : new Vector3((col - (perRow - 1) * 0.5f) * 1.0f, 0, row * -1.25f + 0.55f);
                _birds.Add(e);
            }
            BirdGame.Common.Log.Info("Model viewer: " + _birds.Count + " birds, " + total + " triangles total");
            _dist = args.GetFloat("dist", _single != null ? 2.4f : 5.6f);
            _focus = _single != null ? new Vector3(0, 0.45f, 0) : new Vector3(0, 0.3f, 0);
            // face close-ups: dist is in head radii
            if (_face && _birds.Count > 0 && _birds[0].Inst.Model.Anchors != null)
                _dist = args.GetFloat("dist", 5f) * _birds[0].Inst.Model.Anchors.HeadRadius * _birds[0].Scale;
        }

        public override void Update(float dt)
        {
            _t += dt;
            if (_cams != null) _mode = Preset(_cams[Math.Min(_cams.Length - 1, (int)_t)]).Mode;
            var inp = Engine.Input;
            if (_spin) _yaw += dt * 0.25f;
            if (inp.IsDown(Silk.NET.Input.Key.Left)) _yaw -= dt * 1.5f;
            if (inp.IsDown(Silk.NET.Input.Key.Right)) _yaw += dt * 1.5f;
            if (inp.IsDown(Silk.NET.Input.Key.Up)) _dist *= 1 - dt;
            if (inp.IsDown(Silk.NET.Input.Key.Down)) _dist *= 1 + dt;
            for (int k = 0; k < 10; k++)
                if (inp.WasPressed(Silk.NET.Input.Key.Number1 + k)) _mode = (BirdLocomotion)Math.Min(11, k);
            if (inp.WasPressed(Silk.NET.Input.Key.Escape)) Engine.Quit();
            float speed = _mode == BirdLocomotion.Run ? 2f : _mode == BirdLocomotion.Walk ? 0.6f : 0f;
            foreach (var e in _birds)
            {
                var spec = e.Anim;
                float sp = speed * (e.Inst.Model.Spec != null ? e.Inst.Model.Spec.StrideLength * 4f : 0.3f);
                e.Anim.Update(dt, new BirdAnimParams { Mode = _mode, Speed = sp, FlapRate = 1, Bank = 0, Pitch = 0, Action = _action, Charge = 0.8f, ActionTime = _atime > 0 ? _atime : (BirdAnimator.ActionDuration(_action) > 0 ? (float)(Engine.TotalTime % BirdAnimator.ActionDuration(_action)) + 0.001f : 0f) });
            }
        }

        public override void Render(float dt)
        {
            if (_cams != null && _birds.Count > 0) { ApplyCam(Preset(_cams[Math.Min(_cams.Length - 1, (int)_t)])); }
            else if (_face && _birds.Count > 0)
            {
                // face close-up: track the head (anchors are in head-part space)
                var e0 = _birds[0]; var md = e0.Inst.Model; int hi = md.IndexOf("head");
                if (hi >= 0 && md.Anchors != null)
                {
                    var world0 = Matrix4x4.CreateScale(e0.Scale) * Matrix4x4.CreateRotationY(_birdYaw) * Matrix4x4.CreateTranslation(e0.Pos);
                    Vector3 hc = md.Anchors.HeadCenter + (md.Anchors.HeadFront - md.Anchors.HeadCenter) * 0.3f;
                    _focus = Vector3.Transform(Vector3.Transform(hc, e0.Anim.PartTransforms[hi]), world0);
                }
            }
            if (_cams == null)
            {
                _cam.Target = _focus;
                _cam.Position = _focus + new Vector3(F.Sin(_yaw) * F.Cos(_pitch), F.Sin(_pitch), F.Cos(_yaw) * F.Cos(_pitch)) * _dist;
                _cam.Near = _face ? 0.005f : 0.02f; _cam.Far = 400f; _cam.FovDegrees = 45f;
            }
            var r = Engine.Renderer;
            r.Begin(_cam, _light, _t);
            if (_plain)
            {
                // studio: a plain grey-green wall behind the bird (follows the camera)
                if (_bgMat == null) _bgMat = new Material { Kind = MaterialKind.Unlit, Albedo = Engine.Assets.OptionalTexture("textures/__none.png", true, false), CastShadows = false };
                Vector3 fwd = Vector3.Normalize(_cam.Target - _cam.Position);
                Vector3 rt = Vector3.Normalize(Vector3.Cross(fwd, Vector3.UnitY)), up = Vector3.Cross(rt, fwd);
                if (_bgWall == null)
                {
                    var wm = new MeshData(); Vector4 lo = new Vector4(0.27f, 0.30f, 0.26f, 1), hi = new Vector4(0.40f, 0.44f, 0.42f, 1);
                    int a = wm.AddVertex(new Vector3(-30, -30, 0), Vector3.UnitZ, Vector2.Zero, lo), b = wm.AddVertex(new Vector3(30, -30, 0), Vector3.UnitZ, Vector2.Zero, lo);
                    int c = wm.AddVertex(new Vector3(30, 30, 0), Vector3.UnitZ, Vector2.Zero, hi), d = wm.AddVertex(new Vector3(-30, 30, 0), Vector3.UnitZ, Vector2.Zero, hi);
                    wm.AddQuad(a, b, c, d);
                    _bgWall = new Mesh(Engine.GL, wm);
                }
                Vector3 o = _cam.Position + fwd * 20f;
                r.Draw(_bgWall, _bgMat, new Matrix4x4(rt.X, rt.Y, rt.Z, 0, up.X, up.Y, up.Z, 0, -fwd.X, -fwd.Y, -fwd.Z, 0, o.X, o.Y, o.Z, 1));
            }
            else r.Draw(_ground, _groundMat, Matrix4x4.Identity);
            bool air = _mode == BirdLocomotion.Fly || _mode == BirdLocomotion.Glide || _mode == BirdLocomotion.Dive || _mode == BirdLocomotion.Hover || _mode == BirdLocomotion.Land;
            foreach (var e in _birds)
            {
                float lift = air ? (_cams != null ? 0.29f * Math.Max(e.Inst.Model.Height, e.Inst.Model.Length) * e.Scale : 0.25f) : 0f;
                var world = Matrix4x4.CreateScale(e.Scale) * Matrix4x4.CreateRotationY(_birdYaw) * Matrix4x4.CreateTranslation(e.Pos + new Vector3(0, lift, 0));
                e.Inst.Draw(r, _birdMat, world, e.Anim);
            }
            if (_env != null) _env.DrawShowcase(r, _t);
            if (_kit != null) _kit.DrawShowcase(r, (int)BirdGame.Core.GameArgs.Current.GetFloat("lod", 0), BirdGame.Core.GameArgs.Current.Get("only", ""), BirdGame.Core.GameArgs.Current.GetFloat("row", 34f));
            r.End();

            var ui = Engine.UI;
            ui.Begin(Engine.Width, Engine.Height);
            float s = ui.Scale;
            Matrix4x4 vp = _cam.View * _cam.Projection;
            foreach (var e in _birds)
            {
                if (_cams != null) break;
                var p = Vector4.Transform(new Vector4(e.Pos + new Vector3(0, -0.02f, 0.3f), 1), vp);
                if (p.W <= 0) continue;
                float x = (p.X / p.W * 0.5f + 0.5f) * Engine.Width, y = (1 - (p.Y / p.W * 0.5f + 0.5f)) * Engine.Height;
                ui.DrawTextShadow(e.Label ?? BirdModels.DisplayName(e.Id), new Vector2(x, y), 16 * s, Vector4.One, TextAlign.Center);
            }
            ui.DrawTextShadow("MODEL VIEWER  -  mode: " + _mode + "   draw calls: " + r.DrawCalls + "   triangles: " + r.Triangles, new Vector2(12 * s, 10 * s), 16 * s, Vector4.One);
            ui.End();
        }

        Mesh _bgWall;

        void ApplyCam(CamPreset c)
        {
            var e0 = _birds[0]; var md = e0.Inst.Model;
            var world0 = Matrix4x4.CreateScale(e0.Scale) * Matrix4x4.CreateRotationY(_birdYaw) * Matrix4x4.CreateTranslation(e0.Pos);
            float k = e0.Scale; // distances are given for the real-size eagle and scale with the drawn bird
            if (c.Head)
            {
                int hi = md.IndexOf("head");
                Vector3 hc = (md.Anchors.EyeL + md.Anchors.EyeRt) * 0.5f;
                _focus = Vector3.Transform(Vector3.Transform(hc, e0.Anim.PartTransforms[hi]), world0);
                k *= md.Anchors.HeadRadius / 0.0675f * GameArgs.Current.GetFloat("camk", 1f); // camk > 1: room for long bills
            }
            else { k *= Math.Max(md.Height, md.Length) / 0.85f * GameArgs.Current.GetFloat("camb", 1f); _focus = e0.Pos + new Vector3(0, c.LookY * Math.Max(md.Height, md.Length) / 0.85f * e0.Scale, 0); if (md.Height > md.Length && c.LookY < 0.5f && c.LookY > 0.2f) { _focus.Y = md.Height * 0.50f * e0.Scale; k *= 1.2f; } }
            _cam.Target = _focus;
            _cam.Position = _focus + new Vector3(F.Sin(c.Yaw) * F.Cos(c.Pitch), F.Sin(c.Pitch), F.Cos(c.Yaw) * F.Cos(c.Pitch)) * c.Dist * k;
            _cam.Near = c.Head ? 0.01f : 0.05f; _cam.Far = 400f; _cam.FovDegrees = c.Fov;
        }

        public override void Exit()
        {
            foreach (var e in _birds) e.Inst.Dispose();
            if (_bgWall != null) _bgWall.Dispose();
            if (_ground != null) _ground.Dispose();
            if (_env != null) _env.Dispose();
            if (_kit != null) _kit.Dispose();
        }
    }
}
