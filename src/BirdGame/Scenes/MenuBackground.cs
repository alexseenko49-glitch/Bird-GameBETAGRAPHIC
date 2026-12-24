using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Assets;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.Common;
using BirdGame.Content.Environment;
using BirdGame.Content.Models;
using BirdGame.World;

namespace BirdGame.Scenes
{
    /// <summary>
    /// Animated 3D background of the main menu: a forest lake of the Forest Valley in the early morning, low over the shore: reeds and a
    /// boulder with a resting eagle in the foreground, mist on the water, birds crossing the lake, a slow camera drift.
    /// Uses the real ForestValley map. While the map is still a flat stub (no geometry, height 0 everywhere) a small
    /// self-contained valley (terrain, lake, pines, broadleaf trees, grass, rocks) is generated instead, so the menu
    /// always has a proper backdrop. Owned by the Graphics agent.
    /// </summary>
    public sealed class MenuBackground : IDisposable
    {
        readonly Engine _engine;
        readonly ForestValley _world;
        public readonly Camera Camera = new Camera();
        public readonly Lighting Lighting = new Lighting();
        Fallback _fallback;
        bool _worldChecked;
        Vector3 _camBase, _lookBase;
        float _time;

        // birds
        sealed class FlyingBird
        {
            public BirdModelInstance Inst;
            public BirdAnimator Anim;
            public Vector3 Center;
            public float RadiusX, RadiusZ, Height, Speed, Phase, Scale, Bob;
            public bool Glide;
        }
        readonly List<FlyingBird> _birds = new List<FlyingBird>();
        readonly List<BirdModelInstance> _birdInstances = new List<BirdModelInstance>();
        Material _birdMat;
        // foreground dressing from the nature kit
        NatureKit _kit;
        struct Prop { public Prefab P; public Matrix4x4[] M; }
        readonly List<Prop> _props = new List<Prop>();
        BirdAnimator _perchedAnim; BirdModelInstance _perched; Matrix4x4 _perchedWorld;
        float _water;

        /// <summary>Alternative vantage points (0 = default) for screenshots: --set menu_cam=1.</summary>
        public int Vantage;

        public MenuBackground(Engine engine, int seed = 1337, int vantage = 0)
        {
            _engine = engine;
            Vantage = vantage;
            _world = new ForestValley(seed);
            try { _world.LoadGraphics(engine); } catch (Exception ex) { Log.Error("ForestValley.LoadGraphics failed (menu falls back to its own scenery)", ex); }
            bool stub = IsFlatStub(_world);
            if (stub) _fallback = new Fallback(engine);
            ChooseVantage();
            SetupLighting();
            CreateBirds();
            if (_fallback == null) { try { DressForeground(); } catch (Exception ex) { Log.Error("Menu foreground failed", ex); } }
            Camera.FovDegrees = 52f;
            Camera.Near = 0.2f;
        }

        static bool IsFlatStub(ForestValley w)
        {
            for (int i = 0; i < 24; i++)
            {
                float x = -ForestValley.HalfSizeX * 0.9f + i * ForestValley.HalfSizeX * 0.075f;
                float z = (i % 5 - 2) * ForestValley.HalfSizeZ * 0.3f;
                if (Math.Abs(w.GetHeight(x, z)) > 0.01f) return false;
            }
            return true;
        }

        float Height(float x, float z) { return _fallback != null ? _fallback.Height(x, z) : _world.GetHeight(x, z); }

        void ChooseVantage()
        {
            if (_fallback != null)
            {
                Vector3[] cams = { new Vector3(-6f, 0, -4f), new Vector3(40f, 0, 20f), new Vector3(-30f, 0, 60f) };
                Vector3[] looks = { new Vector3(14f, 0, 170f), new Vector3(-40f, 0, 150f), new Vector3(60f, 0, 110f) };
                int v = MathX.Clamp(Vantage, 0, cams.Length - 1);
                _camBase = cams[v]; _camBase.Y = Math.Max(Height(_camBase.X, _camBase.Z), 0.5f) + 5.2f;
                _lookBase = looks[v]; _lookBase.Y = 6f;
                return;
            }
            // real map: forest lake (left side of the map), camera on the shore looking across the water into the valley
            Lake lake = default(Lake);
            bool found = false;
            foreach (var l in _world.Lakes)
                if (!l.Frozen && (!found || l.Center.X < lake.Center.X)) { lake = l; found = true; }
            Vector3 center = found ? lake.Center : _world.PlayerSpawn;
            float radius = found ? lake.Radius : 20f;
            _water = found ? lake.WaterHeight : 0f;
            // a spot on the shore with open water in front and no trunk or bush near the lens; the menu column covers the left third,
            // so the view aims to put the far shore and the light on the right
            float best = float.MaxValue; Vector3 dir = Vector3.UnitX;
            for (int k = 0; k < 48; k++)
            {
                float a = k * MathX.TwoPi / 48f;
                var d = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a));
                float shore = radius * 0.7f;
                while (shore < radius * 1.6f && _world.GetHeight(center.X - d.X * shore, center.Z - d.Z * shore) < _water + 0.25f) shore += 0.5f;
                var cam = center - d * (shore + 2.5f);
                float score = Math.Abs(_world.GetHeight(cam.X, cam.Z) - _water - 0.6f) * 2f + (k - 1 == Vantage ? -100f : 0f);
                foreach (var p in _world.Perches) if (p.High && Vector2.Distance(new Vector2(p.Position.X, p.Position.Z), new Vector2(cam.X, cam.Z)) < 7f) score += 6f;
                var probe = cam; probe.Y = _world.GetHeight(cam.X, cam.Z) + 0.5f;
                if (_world.ResolveCollision(ref probe, 3.5f)) score += 8f;
                for (int f = 0; f < 3; f++)   // no trunk between the lens and the water
                    for (int s = -1; s <= 1; s++)
                    {
                        var q = cam + d * (3f + f * 4f) + new Vector3(-d.Z, 0, d.X) * (s * (2f + f * 2f)); q.Y = Math.Max(_world.GetHeight(q.X, q.Z), _water) + 0.6f;
                        if (_world.ResolveCollision(ref q, 1.9f)) score += 10f;
                    }
                score += 2f * Math.Abs(d.Z - 0.35f); // roughly towards the valley
                if (score < best) { best = score; dir = d; _camBase = cam; }
            }
            _camBase.Y = Math.Max(_world.GetGroundHeight(_camBase.X, _camBase.Z), _water) + 1.55f;
            _lookBase = _camBase + dir * 100f;
            _lookBase.Y = _camBase.Y + 7.5f;
        }

        void DressForeground()
        {
            if (!NatureKit.Available(_engine)) return;
            _kit = new NatureKit(_engine);
            _kit.Preload(new[] { "reeds_a", "reeds_b", "boulder_b", "stone_a", "grass_green_tall_a" });
            Vector3 view = Vector3.Normalize(new Vector3(_lookBase.X - _camBase.X, 0, _lookBase.Z - _camBase.Z)), right = new Vector3(-view.Z, 0, view.X);
            _world.ClearZones.Add(new Vector3(_camBase.X + view.X * 7f, 10f, _camBase.Z + view.Z * 7f)); // no bushes in front of the lens
            var rng = new Rng(5);
            Func<float, float, float, Vector3> at = (f, s, sink) => { var p = _camBase + view * f + right * s; p.Y = _world.GetHeight(p.X, p.Z) - sink; return p; };
            // reeds in loose stands on both sides, open in the middle
            foreach (var name in new[] { "reeds_a", "reeds_b" })
            {
                var m = new List<Matrix4x4>();
                for (int i = 0; i < 10; i++)
                {
                    bool r = i % 3 != 0;
                    var p = at(rng.Range(4.2f, 11f), r ? rng.Range(4.2f, 9f) : rng.Range(-7.5f, -3f), 0.05f);
                    if (_water - p.Y > 0.9f) continue;
                    m.Add(Matrix4x4.CreateScale(rng.Range(0.65f, 1.05f)) * Matrix4x4.CreateRotationY(rng.Range(0f, 6.28f)) * Matrix4x4.CreateTranslation(p));
                }
                AddProp(name, m);
            }
            var g = new List<Matrix4x4>();
            for (int i = 0; i < 22; i++) { var p = at(rng.Range(1.2f, 4.5f), rng.Range(-5f, 5f), 0f); if (p.Y > _water + 0.12f) g.Add(Matrix4x4.CreateScale(rng.Range(0.6f, 1.0f)) * Matrix4x4.CreateRotationY(rng.Range(0f, 6.28f)) * Matrix4x4.CreateTranslation(p)); }
            AddProp("grass_green_tall_a", g);
            // boulder at the water's edge with a resting eagle, right of the middle
            var bp = at(6.6f, 1.7f, 0.1f); bp.Y = Math.Max(bp.Y, _water - 0.55f);
            var boulder = _kit.Get("boulder_b");
            float bs = 0.62f, yaw = (float)Math.Atan2(view.X, view.Z);
            var bm = Matrix4x4.CreateScale(bs) * Matrix4x4.CreateRotationY(yaw + 0.6f) * Matrix4x4.CreateTranslation(bp);
            AddProp("boulder_b", new List<Matrix4x4> { bm });
            var st = new List<Matrix4x4>();
            for (int i = 0; i < 9; i++) st.Add(Matrix4x4.CreateScale(rng.Range(0.5f, 1.6f)) * Matrix4x4.CreateRotationY(rng.Range(0f, 6.28f)) * Matrix4x4.CreateTranslation(at(rng.Range(2.5f, 6f), rng.Range(-2.5f, 3.5f), 0.02f)));
            AddProp("stone_a", st);
            if (boulder != null && boulder.Perches.Count > 0 && _birds.Count > 0)
            {
                _perched = _birds[0].Inst; _perchedAnim = new BirdAnimator(BirdModels.Build("eagle"));
                _perchedWorld = Matrix4x4.CreateRotationY(yaw + 2.0f) * Matrix4x4.CreateTranslation(Vector3.Transform(boulder.Perches[0], bm) - new Vector3(0, 0.02f, 0));
            }
        }

        void AddProp(string name, List<Matrix4x4> m) { var p = _kit.Get(name); if (p != null && m.Count > 0) _props.Add(new Prop { P = p, M = m.ToArray() }); }

        void SetupLighting()
        {
            var L = Lighting;
            L.SetTimeOfDay(0.315f);
            // morning sun in front, right of the frame: leaves and reeds glow, the water carries the light, the menu column stays calm
            Vector3 view = _lookBase - _camBase; view.Y = 0;
            view = MathX.SafeNormalize(view, Vector3.UnitZ);
            Vector3 right = new Vector3(-view.Z, 0, view.X);
            Vector3 sunH = Vector3.Normalize(view * 0.38f + right * 0.92f);
            L.SunDirection = Vector3.Normalize(sunH * 0.90f + new Vector3(0, 0.40f, 0));
            L.SunColor = new Vector3(1.0f, 0.87f, 0.70f);
            L.SunIntensity = 3.8f;
            L.AmbientSky = new Vector3(0.58f, 0.64f, 0.72f);
            L.AmbientGround = new Vector3(0.24f, 0.23f, 0.16f);
            L.FogColor = new Vector3(0.84f, 0.84f, 0.80f);
            L.FogDensity = 0.0010f;
            // thin mist lying on the lake
            L.FogHeightDensity = 0.0075f;
            L.FogHeightFalloff = 0.22f;
            L.FogBaseHeight = _water;
            L.CloudCoverage = 0.30f;
            L.WindStrength = 0.7f;
            L.Exposure = 1.18f;
            L.BloomStrength = 0.06f;
            L.GradeGain = new Vector3(1.03f, 1.0f, 0.96f);
            L.Saturation = 1.05f;
            L.Vignette = 0.2f;
        }

        void CreateBirds()
        {
            var a = _engine.Assets;
            _birdMat = new Material { Kind = MaterialKind.Bird, Roughness = 0.7f };
            string[] species = { "eagle", "falcon", "pigeon", "pigeon", "pigeon", "raven" };
            var models = new Dictionary<string, BirdModelData>();
            var insts = new Dictionary<string, BirdModelInstance>();
            Vector3 view = Vector3.Normalize(new Vector3(_lookBase.X - _camBase.X, 0, _lookBase.Z - _camBase.Z));
            Vector3 right = new Vector3(-view.Z, 0, view.X);
            var rng = new Rng(77);
            for (int i = 0; i < species.Length; i++)
            {
                string sp = species[i];
                BirdModelInstance inst;
                BirdModelData model;
                try
                {
                    if (!models.TryGetValue(sp, out model)) { model = BirdModels.Build(sp); models[sp] = model; }
                    if (!insts.TryGetValue(sp, out inst)) { inst = new BirdModelInstance(_engine.GL, model); insts[sp] = inst; _birdInstances.Add(inst); }
                }
                catch (Exception ex) { Log.Error("Menu bird model failed: " + sp, ex); continue; }
                bool eagle = sp == "eagle";
                float dist = eagle ? 30f : 26f + i * 7f;
                var b = new FlyingBird
                {
                    Inst = inst,
                    Anim = new BirdAnimator(model),
                    Center = _camBase + view * dist + right * (eagle ? 9f : rng.Range(-4f, 20f)),
                    RadiusX = eagle ? 17f : rng.Range(14f, 24f),
                    RadiusZ = eagle ? 11f : rng.Range(8f, 14f),
                    Height = eagle ? 6.5f : rng.Range(4f, 13f),
                    Speed = eagle ? 9f : 13f,
                    Phase = rng.Range(0, 6.28f),
                    Scale = 1.0f,
                    Glide = eagle,
                    Bob = rng.Range(0, 6.28f),
                };
                b.Center.Y = _camBase.Y;
                _birds.Add(b);
            }
        }

        public void Update(float dt)
        {
            _time += dt;
            if (_perchedAnim != null) try { _perchedAnim.Update(dt, new BirdAnimParams { Mode = BirdLocomotion.Idle, FlapRate = 1f }); } catch (Exception) { }
            foreach (var b in _birds)
            {
                float circumference = (float)(Math.PI * (b.RadiusX + b.RadiusZ));
                float ang = b.Phase + _time * b.Speed / circumference * MathX.TwoPi;
                var p = new BirdAnimParams
                {
                    Mode = b.Glide ? (((int)(_time * 0.2f + b.Phase)) % 3 == 0 ? BirdLocomotion.Fly : BirdLocomotion.Glide) : BirdLocomotion.Fly,
                    Speed = b.Speed,
                    FlapRate = 1f,
                    Bank = b.Glide ? -0.35f : -0.25f,
                    Pitch = 0f,
                };
                try { b.Anim.Update(dt, p); } catch (Exception) { }
            }
        }

        int _drawn;
        public void Render(float time)
        {
            var r = _engine.Renderer;
            // a phone that cannot keep up gets a still picture behind the menu
            if (Platform.Mobile && _engine.AutoResolution.TooSlow && _drawn > 20 && r.ShowAgain()) return;
            _drawn++;
            // slow camera drift (a gentle dolly + sway), wind-like breathing
            float t = time;
            Vector3 view = Vector3.Normalize(_lookBase - _camBase);
            Vector3 right = Vector3.Normalize(new Vector3(-view.Z, 0, view.X));
            Camera.Position = _camBase + right * (float)Math.Sin(t * 0.05) * 0.45f + new Vector3(0, (float)Math.Sin(t * 0.083) * 0.10f, 0) + view * (float)Math.Sin(t * 0.037) * 0.4f;
            Camera.Target = _lookBase + right * (float)Math.Sin(t * 0.041 + 1.0) * 6f + new Vector3(0, (float)Math.Sin(t * 0.06) * 1.5f, 0);
            Camera.Up = Vector3.UnitY;

            r.Begin(Camera, Lighting, time);
            int before = r.QueuedCount;
            if (_fallback != null) _fallback.Render(r, time);
            else
            {
                try { _world.Render(r, Camera, time); } catch (Exception ex) { Log.Error("ForestValley.Render failed", ex); _fallback = new Fallback(_engine); }
                if (!_worldChecked)
                {
                    _worldChecked = true;
                    if (r.QueuedCount == before)
                    {
                        Log.Info("Menu: ForestValley rendered nothing - using the built-in menu scenery");
                        _fallback = new Fallback(_engine);
                        ChooseVantage();
                        SetupLighting();
                        _birds.Clear();
                        CreateBirds();
                    }
                }
            }
            foreach (var p in _props)
                foreach (var part in p.P.Lods[0].Parts) r.DrawInstanced(part.Mesh, part.Material, p.M, p.M.Length);
            if (_perched != null) try { _perched.Draw(r, _birdMat, _perchedWorld, _perchedAnim); } catch (Exception) { }
            DrawBirds(r, time);
            r.Particles.SetAmbient(AmbientEffect.FallingLeaves, 0.55f, Camera.Position + view * 10f + new Vector3(0, 2f, 0));
            r.End();
        }

        void DrawBirds(SceneRenderer r, float time)
        {
            foreach (var b in _birds)
            {
                float circumference = (float)(Math.PI * (b.RadiusX + b.RadiusZ));
                float ang = b.Phase + _time * b.Speed / circumference * MathX.TwoPi;
                var pos = b.Center + new Vector3((float)Math.Cos(ang) * b.RadiusX, b.Height + (float)Math.Sin(_time * 0.7f + b.Bob) * 1.2f, (float)Math.Sin(ang) * b.RadiusZ);
                // tangent of the ellipse = flight direction
                var tangent = new Vector3(-(float)Math.Sin(ang) * b.RadiusX, 0, (float)Math.Cos(ang) * b.RadiusZ);
                float yaw = (float)Math.Atan2(tangent.X, tangent.Z);
                var world = Matrix4x4.CreateScale(b.Scale) * Matrix4x4.CreateRotationZ(-0.3f) * Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(pos);
                try { b.Inst.Draw(r, _birdMat, world, b.Anim); } catch (Exception) { }
            }
        }

        public void Dispose()
        {
            foreach (var i in _birdInstances) i.Dispose();
            if (_fallback != null) _fallback.Dispose();
            if (_kit != null) _kit.Dispose();
            _world.Dispose();
        }

        // =====================================================================================
        // Built-in scenery (used only while ForestValley has no geometry yet)
        // =====================================================================================
        sealed class Fallback : IDisposable
        {
            readonly Noise _noise = new Noise(4242);
            readonly Engine _engine;
            Mesh _terrain, _water, _pineTrunk, _pineCrown, _oakTrunk, _oakCrown, _grass, _rock, _bush;
            Material _terrainMat, _waterMat, _barkMat, _needleMat, _leafMat, _grassMat, _rockMat, _bushMat;
            // instances per spatial chunk (better culling + shadow cascades)
            sealed class Chunk { public Matrix4x4[] Pines, Oaks, Grass, Rocks, Bushes; public int NPine, NOak, NGrass, NRock, NBush; }
            readonly Dictionary<int, Chunk> _chunks = new Dictionary<int, Chunk>();
            const float ChunkSize = 70f;
            static readonly Vector3 LakeCenter = new Vector3(8f, 0f, 92f);
            const float LakeA = 62f, LakeB = 40f;

            public Fallback(Engine engine)
            {
                _engine = engine;
                var gl = engine.GL;
                var a = engine.Assets;
                _terrain = new Mesh(gl, BuildTerrain());
                _water = new Mesh(gl, BuildWater());
                MeshData trunk, crown;
                BuildPine(out trunk, out crown); _pineTrunk = new Mesh(gl, trunk); _pineCrown = new Mesh(gl, crown);
                BuildOak(out trunk, out crown); _oakTrunk = new Mesh(gl, trunk); _oakCrown = new Mesh(gl, crown);
                _grass = new Mesh(gl, BuildGrass());
                _rock = new Mesh(gl, BuildRock());
                _bush = new Mesh(gl, BuildBush());

                _terrainMat = new Material { Kind = MaterialKind.Terrain };
                string[] layers = { "grass", "snow", "rock", "dirt" };
                for (int i = 0; i < 4; i++)
                {
                    _terrainMat.Layers[i] = a.OptionalTexture("textures/terrain/" + layers[i] + "_albedo.png");
                    _terrainMat.LayerNormals[i] = a.OptionalTexture("textures/terrain/" + layers[i] + "_normal.png");
                }
                _terrainMat.LayerUVScale = new[] { 0.11f, 0.07f, 0.06f, 0.1f };
                _waterMat = new Material { Kind = MaterialKind.Water, CastShadows = false };
                _barkMat = new Material { Albedo = a.OptionalTexture("textures/nature/bark_albedo.png"), Normal = a.OptionalTexture("textures/nature/bark_normal.png"), Roughness = 0.9f, Wind = 0.12f };
                _needleMat = new Material { Kind = MaterialKind.Foliage, Albedo = a.OptionalTexture("textures/nature/pine_needles_albedo.png"), AlphaCutoff = 0.42f, Wind = 0.35f, Roughness = 0.85f, Translucency = 0.35f, Tint = new Vector4(0.82f, 0.92f, 0.8f, 1f) };
                _leafMat = new Material { Kind = MaterialKind.Foliage, Albedo = a.OptionalTexture("textures/nature/leaves_albedo.png"), AlphaCutoff = 0.45f, Wind = 0.6f, Roughness = 0.75f, Translucency = 0.7f };
                _grassMat = new Material { Kind = MaterialKind.Foliage, Albedo = a.OptionalTexture("textures/nature/grass_blades_albedo.png"), AlphaCutoff = 0.4f, Wind = 2.2f, Roughness = 0.9f, Translucency = 0.6f, CastShadows = true };
                _rockMat = new Material { Albedo = a.OptionalTexture("textures/nature/rock_detail_albedo.png"), Normal = a.OptionalTexture("textures/nature/rock_detail_normal.png"), Roughness = 0.85f };
                _bushMat = new Material { Kind = MaterialKind.Foliage, Albedo = a.OptionalTexture("textures/nature/bush_albedo.png"), AlphaCutoff = 0.42f, Wind = 0.9f, Roughness = 0.8f, Translucency = 0.6f };
                Scatter();
            }

            static float Smooth(float e0, float e1, float x) { return MathX.SmoothStep(e0, e1, x); }

            float LakeE(float x, float z) { float dx = (x - LakeCenter.X) / LakeA, dz = (z - LakeCenter.Z) / LakeB; return dx * dx + dz * dz; }

            public float Height(float x, float z)
            {
                float h = _noise.Fbm(x * 0.007f, z * 0.007f, 4) * 9f + _noise.Fbm(x * 0.03f + 5f, z * 0.03f, 3) * 1.6f + 4f;
                float far = Smooth(170f, 460f, z);
                float ridge = _noise.Ridged(x * 0.0055f + 3.1f, z * 0.0055f, 5);
                h += far * (ridge * 120f + 12f);
                float side = Smooth(70f, 280f, Math.Abs(x - z * 0.1f));
                h += side * (28f + _noise.Fbm(x * 0.012f, z * 0.012f + 9f, 3) * 16f);
                float e = LakeE(x, z);
                h = MathX.Lerp(-3.2f, h, Smooth(0.55f, 1.7f, e));
                // gentle shore band
                if (e > 0.85f && e < 1.6f) h = Math.Min(h, MathX.Lerp(0.5f, h, Smooth(1.0f, 1.6f, e)));
                return h;
            }

            Vector3 NormalAt(float x, float z)
            {
                const float d = 1.5f;
                float hx = Height(x + d, z) - Height(x - d, z), hz = Height(x, z + d) - Height(x, z - d);
                return Vector3.Normalize(new Vector3(-hx, 2 * d, -hz));
            }

            MeshData BuildTerrain()
            {
                var m = new MeshData();
                float x0 = -420f, x1 = 420f, z0 = -160f, z1 = 640f;
                // denser near the camera: non-uniform grid along z and x
                var xs = new List<float>(); var zs = new List<float>();
                for (float x = x0; x <= x1 + 0.1f;) { xs.Add(x); x += Math.Abs(x) < 60f ? 2.5f : Math.Abs(x) < 160f ? 5f : 9f; }
                for (float z = z0; z <= z1 + 0.1f;) { zs.Add(z); z += (z > -40f && z < 130f) ? 2.5f : z < 260f ? 5f : 9f; }
                int nx = xs.Count, nz = zs.Count;
                for (int j = 0; j < nz; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        float x = xs[i], z = zs[j];
                        float h = Height(x, z);
                        var n = NormalAt(x, z);
                        float slope = 1f - n.Y;
                        float rock = Smooth(0.22f, 0.45f, slope);
                        float snow = Smooth(70f, 95f, h + _noise.Sample(x * 0.02f, z * 0.02f) * 12f) * (1f - rock * 0.6f);
                        float dirt = Smooth(1.4f, 0.1f, h) + Smooth(0.45f, 0.75f, _noise.Fbm(x * 0.02f + 11f, z * 0.02f, 3) * 0.5f + 0.5f) * 0.6f;
                        float grass = Math.Max(0f, 1f - rock - snow - dirt * 0.8f);
                        m.AddVertex(new Vector3(x, h, z), n, new Vector2(x, z), new Vector4(grass, snow, rock, dirt * (1f - snow)));
                    }
                for (int j = 0; j < nz - 1; j++)
                    for (int i = 0; i < nx - 1; i++)
                    {
                        int a = j * nx + i, b = a + 1, c = a + nx + 1, d = a + nx;
                        m.AddTriangle(a, c, b); m.AddTriangle(a, d, c);
                    }
                return m;
            }

            MeshData BuildWater()
            {
                var m = new MeshData();
                int seg = 64, rings = 6;
                m.AddVertex(new Vector3(LakeCenter.X, 0, LakeCenter.Z), Vector3.UnitY, Vector2.Zero, Vector4.One);
                for (int r = 1; r <= rings; r++)
                    for (int s = 0; s < seg; s++)
                    {
                        float a = s * MathX.TwoPi / seg, k = r / (float)rings * 1.35f;
                        m.AddVertex(new Vector3(LakeCenter.X + (float)Math.Cos(a) * LakeA * k, 0, LakeCenter.Z + (float)Math.Sin(a) * LakeB * k), Vector3.UnitY, Vector2.Zero, Vector4.One);
                    }
                for (int s = 0; s < seg; s++) m.AddTriangle(0, 1 + (s + 1) % seg, 1 + s);
                for (int r = 1; r < rings; r++)
                    for (int s = 0; s < seg; s++)
                    {
                        int a = 1 + (r - 1) * seg + s, b = 1 + (r - 1) * seg + (s + 1) % seg, c = 1 + r * seg + (s + 1) % seg, d = 1 + r * seg + s;
                        m.AddTriangle(a, b, c); m.AddTriangle(a, c, d);
                    }
                return m;
            }

            static void Cylinder(MeshData m, float r0, float r1, float y0, float y1, int seg, float uRepeat, float vScale)
            {
                int start = m.VertexCount;
                for (int k = 0; k <= 1; k++)
                    for (int s = 0; s <= seg; s++)
                    {
                        float a = s * MathX.TwoPi / seg;
                        float r = k == 0 ? r0 : r1, y = k == 0 ? y0 : y1;
                        var n = new Vector3((float)Math.Cos(a), 0.15f, (float)Math.Sin(a));
                        m.AddVertex(new Vector3(n.X * r, y, n.Z * r), Vector3.Normalize(n), new Vector2(s / (float)seg * uRepeat, y * vScale), new Vector4(1, 1, 1, 1));
                    }
                for (int s = 0; s < seg; s++)
                {
                    int a = start + s, b = a + 1, c = a + seg + 2, d = a + seg + 1;
                    m.AddTriangle(a, d, c); m.AddTriangle(a, c, b);
                }
            }

            static void BuildPine(out MeshData trunk, out MeshData crown)
            {
                trunk = new MeshData();
                Cylinder(trunk, 0.32f, 0.06f, -0.3f, 13.5f, 8, 2f, 0.35f);
                crown = new MeshData();
                int layers = 7, seg = 10;
                for (int i = 0; i < layers; i++)
                {
                    float t = i / (float)(layers - 1);
                    float y0 = 2.6f + i * 1.35f;
                    float r = MathX.Lerp(3.3f, 0.7f, t);
                    float hgt = MathX.Lerp(2.6f, 1.8f, t);
                    int start = crown.VertexCount;
                    // skirt: ring at the edge (drooping) -> ring near the trunk higher up
                    for (int k = 0; k < 3; k++)
                    {
                        float f = k / 2f;
                        float rr = MathX.Lerp(r, 0.15f, f);
                        float yy = y0 - 0.45f + hgt * f + (f < 0.5f ? 0f : 0.2f);
                        float shade = MathX.Lerp(1.0f, 0.62f, f); // inner needles darker (baked AO)
                        for (int s = 0; s <= seg; s++)
                        {
                            float a = s * MathX.TwoPi / seg + i * 0.7f;
                            var dir = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a));
                            var p = dir * rr + new Vector3(0, yy, 0);
                            var n = Vector3.Normalize(dir * 0.8f + new Vector3(0, 0.9f, 0));
                            crown.AddVertex(p, n, new Vector2(s / (float)seg * 3f, 1f - f), new Vector4(shade, shade, shade, 1));
                        }
                    }
                    for (int k = 0; k < 2; k++)
                        for (int s = 0; s < seg; s++)
                        {
                            int a = start + k * (seg + 1) + s, b = a + 1, c = a + seg + 2, d = a + seg + 1;
                            crown.AddTriangle(a, b, c); crown.AddTriangle(a, c, d);
                        }
                }
            }

            static void BuildOak(out MeshData trunk, out MeshData crown)
            {
                trunk = new MeshData();
                Cylinder(trunk, 0.42f, 0.2f, -0.3f, 6.5f, 8, 2f, 0.35f);
                crown = new MeshData();
                var rng = new Rng(9);
                var c = new Vector3(0, 7.6f, 0);
                for (int i = 0; i < 80; i++)
                {
                    Vector3 d = rng.InsideUnitSphere();
                    if (d.LengthSquared() < 0.05f) d = Vector3.UnitY * 0.5f;
                    var p = c + new Vector3(d.X * 3.8f, d.Y * 2.7f, d.Z * 3.8f);
                    // random card orientation
                    var u = Vector3.Normalize(rng.InsideUnitSphere() + new Vector3(0.01f, 0, 0));
                    var v = Vector3.Normalize(Vector3.Cross(u, Vector3.Normalize(rng.InsideUnitSphere() + new Vector3(0, 0.01f, 0.01f))));
                    u = Vector3.Cross(v, Vector3.Normalize(Vector3.Cross(u, v)));
                    float size = rng.Range(0.85f, 1.25f);
                    var n = Vector3.Normalize(p - c + new Vector3(0, 1.2f, 0));
                    float shade = MathX.Clamp((p.Y - c.Y) / 3f * 0.25f + 0.85f + Vector3.Dot(Vector3.Normalize(p - c + new Vector3(0, 0.01f, 0)), Vector3.UnitX) * 0.05f, 0.55f, 1.05f);
                    float depth = (p - c).Length() / 4f; shade *= MathX.Lerp(0.6f, 1f, MathX.Clamp01(depth));
                    var col = new Vector4(shade, shade, shade, 1);
                    int a0 = crown.AddVertex(p - u * size - v * size, n, new Vector2(0, 1), col);
                    int a1 = crown.AddVertex(p + u * size - v * size, n, new Vector2(1, 1), col);
                    int a2 = crown.AddVertex(p + u * size + v * size, n, new Vector2(1, 0), col);
                    int a3 = crown.AddVertex(p - u * size + v * size, n, new Vector2(0, 0), col);
                    crown.AddQuad(a0, a1, a2, a3);
                }
            }

            static MeshData BuildGrass()
            {
                var m = new MeshData();
                for (int i = 0; i < 3; i++)
                {
                    float a = i * MathX.Pi / 3f;
                    var dir = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * 0.6f;
                    var n = Vector3.UnitY;
                    int a0 = m.AddVertex(-dir, n, new Vector2(0, 1), new Vector4(0.75f, 0.75f, 0.75f, 1));
                    int a1 = m.AddVertex(dir, n, new Vector2(1, 1), new Vector4(0.75f, 0.75f, 0.75f, 1));
                    int a2 = m.AddVertex(dir + new Vector3(0, 0.75f, 0), n, new Vector2(1, 0), new Vector4(1.05f, 1.05f, 1.0f, 1));
                    int a3 = m.AddVertex(-dir + new Vector3(0, 0.75f, 0), n, new Vector2(0, 0), new Vector4(1.05f, 1.05f, 1.0f, 1));
                    m.AddQuad(a0, a1, a2, a3);
                }
                return m;
            }

            static MeshData BuildBush()
            {
                var m = new MeshData();
                var rng = new Rng(31);
                var c = new Vector3(0, 0.7f, 0);
                for (int i = 0; i < 12; i++)
                {
                    var d = rng.InsideUnitSphere();
                    var p = c + new Vector3(d.X * 0.9f, Math.Abs(d.Y) * 0.5f, d.Z * 0.9f);
                    float a = rng.Range(0, MathX.TwoPi);
                    var u = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * 0.8f;
                    var v = new Vector3(0, 0.75f, 0);
                    var n = Vector3.Normalize(p - c + Vector3.UnitY);
                    int a0 = m.AddVertex(p - u - v, n, new Vector2(0, 1), new Vector4(0.8f, 0.8f, 0.8f, 1));
                    int a1 = m.AddVertex(p + u - v, n, new Vector2(1, 1), new Vector4(0.8f, 0.8f, 0.8f, 1));
                    int a2 = m.AddVertex(p + u + v, n, new Vector2(1, 0), Vector4.One);
                    int a3 = m.AddVertex(p - u + v, n, new Vector2(0, 0), Vector4.One);
                    m.AddQuad(a0, a1, a2, a3);
                }
                return m;
            }

            MeshData BuildRock()
            {
                var m = new MeshData();
                BirdModels.AddEllipsoid(m, Vector3.Zero, new Vector3(1f, 0.65f, 0.85f), Vector4.One, 14, 10);
                for (int i = 0; i < m.VertexCount; i++)
                {
                    var p = m.Positions[i];
                    float n = _noise.Fbm(p.X * 1.3f + 7f, p.Z * 1.3f + p.Y * 0.7f, 3) * 0.35f;
                    m.Positions[i] = p * (1f + n);
                    m.UVs[i] = new Vector2(p.X + p.Z, p.Y) * 0.8f;
                }
                m.RecalculateNormals();
                return m;
            }

            Chunk ChunkAt(float x, float z)
            {
                int key = ((int)Math.Floor(x / ChunkSize) + 1000) * 4096 + ((int)Math.Floor(z / ChunkSize) + 1000);
                Chunk c;
                if (!_chunks.TryGetValue(key, out c)) { c = new Chunk { Pines = new Matrix4x4[64], Oaks = new Matrix4x4[64], Grass = new Matrix4x4[256], Rocks = new Matrix4x4[16], Bushes = new Matrix4x4[64] }; _chunks[key] = c; }
                return c;
            }

            static void Add(ref Matrix4x4[] arr, ref int n, Matrix4x4 m)
            {
                if (n >= arr.Length) Array.Resize(ref arr, arr.Length * 2);
                arr[n++] = m;
            }

            void Scatter()
            {
                var rng = new Rng(2024);
                Vector3 cam = new Vector3(-6f, 0, -4f);
                Vector3 viewDir = Vector3.Normalize(new Vector3(20f, 0, 174f));
                // trees
                for (int i = 0; i < 3000; i++)
                {
                    float x = rng.Range(-380f, 380f), z = rng.Range(-120f, 560f);
                    float e = LakeE(x, z);
                    if (e < 1.45f) continue;
                    float h = Height(x, z);
                    if (h > 78f) continue;
                    var n = NormalAt(x, z);
                    if (n.Y < 0.78f) continue;
                    var rel = new Vector3(x - cam.X, 0, z - cam.Z);
                    float dist = rel.Length();
                    float along = Vector3.Dot(rel / Math.Max(dist, 0.01f), viewDir);
                    // keep the view to the lake and valley open; dense forest frames the shot on both sides
                    if (along > 0.9f && dist < 330f) continue;
                    if (dist < 22f) continue;
                    float density = _noise.Fbm(x * 0.01f + 40f, z * 0.01f, 3) * 0.5f + 0.5f;
                    if (rng.NextFloat() > density * 1.25f) continue;
                    bool pine = rng.NextFloat() < MathX.Lerp(0.35f, 0.9f, Smooth(0f, 40f, h));
                    float s = rng.Range(0.75f, 1.3f) * (pine ? 1f : 0.95f);
                    var m = Matrix4x4.CreateScale(s * rng.Range(0.9f, 1.1f), s, s * rng.Range(0.9f, 1.1f)) * Matrix4x4.CreateRotationY(rng.Range(0, MathX.TwoPi)) * Matrix4x4.CreateTranslation(x, h - 0.2f, z);
                    var c = ChunkAt(x, z);
                    if (pine) Add(ref c.Pines, ref c.NPine, m); else Add(ref c.Oaks, ref c.NOak, m);
                }
                // foreground framing trees (left and right of the camera)
                Vector2[] framing = { new Vector2(-24f, 14f), new Vector2(-19f, 34f), new Vector2(30f, 12f), new Vector2(38f, 30f), new Vector2(-34f, 52f), new Vector2(46f, 56f) };
                for (int i = 0; i < framing.Length; i++)
                {
                    float x = framing[i].X, z = framing[i].Y;
                    var m = Matrix4x4.CreateScale(1.1f + (i % 3) * 0.12f) * Matrix4x4.CreateRotationY(i * 1.3f) * Matrix4x4.CreateTranslation(x, Height(x, z) - 0.2f, z);
                    var c = ChunkAt(x, z);
                    if (i % 2 == 0) Add(ref c.Oaks, ref c.NOak, m); else Add(ref c.Pines, ref c.NPine, m);
                }
                // grass, bushes and rocks near the camera and around the shore
                for (int i = 0; i < 9000; i++)
                {
                    float x = rng.Range(-90f, 110f), z = rng.Range(-30f, 160f);
                    float e = LakeE(x, z);
                    float h = Height(x, z);
                    if (h < 0.35f || e < 1.05f) continue;
                    var n = NormalAt(x, z);
                    if (n.Y < 0.8f) continue;
                    float dist = new Vector2(x - cam.X, z - cam.Z).Length();
                    if (rng.NextFloat() > Smooth(160f, 25f, dist)) continue;
                    var c = ChunkAt(x, z);
                    float r = rng.NextFloat();
                    if (r < 0.03f)
                        Add(ref c.Bushes, ref c.NBush, Matrix4x4.CreateScale(rng.Range(0.8f, 1.6f)) * Matrix4x4.CreateRotationY(rng.Range(0, 6.28f)) * Matrix4x4.CreateTranslation(x, h - 0.1f, z));
                    else if (r < 0.04f)
                        Add(ref c.Rocks, ref c.NRock, Matrix4x4.CreateScale(rng.Range(0.4f, 1.8f)) * Matrix4x4.CreateRotationY(rng.Range(0, 6.28f)) * Matrix4x4.CreateTranslation(x, h - 0.25f, z));
                    else
                        Add(ref c.Grass, ref c.NGrass, Matrix4x4.CreateScale(rng.Range(0.8f, 1.35f), rng.Range(0.7f, 1.3f), rng.Range(0.8f, 1.35f)) * Matrix4x4.CreateRotationY(rng.Range(0, 6.28f)) * Matrix4x4.CreateTranslation(x, h - 0.05f, z));
                }
            }

            public void Render(SceneRenderer r, float time)
            {
                r.Draw(_terrain, _terrainMat, Matrix4x4.Identity);
                r.Draw(_water, _waterMat, Matrix4x4.Identity);
                float density = r.DetailDensity;
                float grassDist = r.DetailDistance + 20f;
                var cp = r.Camera.Position;
                foreach (var c in _chunks.Values)
                {
                    if (c.NPine > 0) { r.DrawInstanced(_pineTrunk, _barkMat, c.Pines, c.NPine); r.DrawInstanced(_pineCrown, _needleMat, c.Pines, c.NPine); }
                    if (c.NOak > 0) { r.DrawInstanced(_oakTrunk, _barkMat, c.Oaks, c.NOak); r.DrawInstanced(_oakCrown, _leafMat, c.Oaks, c.NOak); }
                    if (c.NRock > 0) r.DrawInstanced(_rock, _rockMat, c.Rocks, c.NRock);
                    if (c.NBush > 0) r.DrawInstanced(_bush, _bushMat, c.Bushes, c.NBush);
                    if (c.NGrass > 0)
                    {
                        var g0 = new Vector3(c.Grass[0].M41, c.Grass[0].M42, c.Grass[0].M43);
                        if (Vector3.Distance(g0, cp) < grassDist + ChunkSize)
                            r.DrawInstanced(_grass, _grassMat, c.Grass, Math.Max(1, (int)(c.NGrass * density)));
                    }
                }
            }

            public void Dispose()
            {
                foreach (var m in new[] { _terrain, _water, _pineTrunk, _pineCrown, _oakTrunk, _oakCrown, _grass, _rock, _bush }) if (m != null) m.Dispose();
            }
        }
    }
}
