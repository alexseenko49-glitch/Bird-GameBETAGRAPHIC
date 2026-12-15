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
        float _t, _yaw = 0.5f, _dist = 6f, _pitch = 0.32f;
        bool _spin = true, _props;
        float _birdYaw;
        string _single;
        BirdLocomotion _mode = BirdLocomotion.Idle;
        int _lod;
        Vector3 _focus;

        public override void Enter()
        {
            var args = GameArgs.Current;
            _single = args.Get("species");
            _lod = (int)args.GetFloat("lod", 0);
            _props = args.Get("view") == "props";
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
                _env = new EnvironmentModels(Engine);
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
                var sk = model.SkinId != null ? BirdSkins.Find(model.SkinId) : null;
                var e = new Entry { Id = ids[i], Label = sk != null ? sk.Name : BirdModels.DisplayName(ids[i]), Inst = new BirdModelInstance(Engine.GL, model), Anim = new BirdAnimator(model) };
                e.Anim.Desync(i * 31 + 7);
                e.Anim.NoLookAround = args.GetFloat("face", 0) > 0;
                float norm = real ? 1f : 0.75f / Math.Max(model.Length, model.Height);
                if (_single != null) norm = real ? 1f : 1.2f / Math.Max(model.Length, model.Height);
                e.Scale = norm;
                e.Height = model.Height * norm;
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
            if (_face && _birds.Count > 0)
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
            _cam.Target = _focus;
            _cam.Position = _focus + new Vector3(F.Sin(_yaw) * F.Cos(_pitch), F.Sin(_pitch), F.Cos(_yaw) * F.Cos(_pitch)) * _dist;
            _cam.Near = _face ? 0.005f : 0.02f; _cam.Far = 400f; _cam.FovDegrees = 45f;
            var r = Engine.Renderer;
            r.Begin(_cam, _light, _t);
            r.Draw(_ground, _groundMat, Matrix4x4.Identity);
            bool air = _mode == BirdLocomotion.Fly || _mode == BirdLocomotion.Glide || _mode == BirdLocomotion.Dive || _mode == BirdLocomotion.Hover || _mode == BirdLocomotion.Land;
            foreach (var e in _birds)
            {
                float lift = air ? 0.25f : 0f;
                var world = Matrix4x4.CreateScale(e.Scale) * Matrix4x4.CreateRotationY(_birdYaw) * Matrix4x4.CreateTranslation(e.Pos + new Vector3(0, lift, 0));
                e.Inst.Draw(r, _birdMat, world, e.Anim);
            }
            if (_env != null) _env.DrawShowcase(r, _t);
            r.End();

            var ui = Engine.UI;
            ui.Begin(Engine.Width, Engine.Height);
            float s = ui.Scale;
            Matrix4x4 vp = _cam.View * _cam.Projection;
            foreach (var e in _birds)
            {
                var p = Vector4.Transform(new Vector4(e.Pos + new Vector3(0, -0.02f, 0.3f), 1), vp);
                if (p.W <= 0) continue;
                float x = (p.X / p.W * 0.5f + 0.5f) * Engine.Width, y = (1 - (p.Y / p.W * 0.5f + 0.5f)) * Engine.Height;
                ui.DrawTextShadow(e.Label ?? BirdModels.DisplayName(e.Id), new Vector2(x, y), 16 * s, Vector4.One, TextAlign.Center);
            }
            ui.DrawTextShadow("MODEL VIEWER  -  mode: " + _mode + "   draw calls: " + r.DrawCalls + "   triangles: " + r.Triangles, new Vector2(12 * s, 10 * s), 16 * s, Vector4.One);
            ui.End();
        }

        public override void Exit()
        {
            foreach (var e in _birds) e.Inst.Dispose();
            if (_ground != null) _ground.Dispose();
            if (_env != null) _env.Dispose();
        }
    }
}
