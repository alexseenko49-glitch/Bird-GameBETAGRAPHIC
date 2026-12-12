using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Assets;
using BirdGame.Common;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    /// <summary>
    /// 3D world renderer. Usage per frame:
    ///   renderer.Begin(camera, lighting, time);
    ///   renderer.Draw(mesh, material, world);  /  renderer.DrawInstanced(mesh, material, transforms, count);
    ///   renderer.End();
    /// Draw calls are queued and executed in End(): (shadow pass) -> sky -> opaque -> water/transparent -> post.
    /// </summary>
    public sealed partial class SceneRenderer : IDisposable
    {
        struct DrawCmd
        {
            public Mesh Mesh;
            public Material Mat;
            public Matrix4x4 World;
            public Matrix4x4[] Instances;
            public int InstanceCount;
            public float SortKey;
        }

        readonly GL _gl;
        readonly AssetManager _assets;
        public GraphicsSettings Settings { get; private set; }
        readonly List<DrawCmd> _opaque = new List<DrawCmd>(2048);
        readonly List<DrawCmd> _transparent = new List<DrawCmd>(64);

        ShaderProgram _lit, _litInst, _terrain, _water, _sky, _unlit;
        uint _emptyVao;

        /// <summary>Particle effects (bursts + ambient), simulated and drawn inside End().</summary>
        public ParticleSystem Particles { get; private set; } = new ParticleSystem();
        public Camera Camera { get; private set; }
        public Lighting Lighting { get; private set; }
        public float Time { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        /// <summary>Statistics for the last frame (debug overlay).</summary>
        public int DrawCalls { get; private set; }
        public int Triangles { get; private set; }

        public SceneRenderer(GL gl, AssetManager assets, GraphicsSettings settings)
        {
            _gl = gl; _assets = assets; Settings = settings;
            _assets.TextureQuality = settings.TextureQuality;
            CompileShaders();
            _emptyVao = gl.GenVertexArray();
        }

        void CompileShaders()
        {
            string litV = _assets.Text("shaders/lit.vert"), litF = _assets.Text("shaders/lit.frag");
            _lit = new ShaderProgram(_gl, "lit", litV, litF);
            _litInst = new ShaderProgram(_gl, "lit_instanced", litV, litF, new Dictionary<string, string> { { "INSTANCED", "1" } });
            _terrain = new ShaderProgram(_gl, "terrain", litV, litF, new Dictionary<string, string> { { "TERRAIN", "1" } });
            _water = new ShaderProgram(_gl, "water", litV, litF, new Dictionary<string, string> { { "WATER", "1" } });
            _unlit = new ShaderProgram(_gl, "unlit", litV, litF, new Dictionary<string, string> { { "UNLIT", "1" } });
            _sky = new ShaderProgram(_gl, "sky", _assets.Text("shaders/sky.vert"), _assets.Text("shaders/sky.frag"));
        }

        /// <summary>Re-read GraphicsSettings (after the player changes them).</summary>
        public void ApplySettings(GraphicsSettings settings)
        {
            Settings = settings;
            _assets.TextureQuality = settings.TextureQuality;
        }

        public void Resize(int w, int h) { Width = w; Height = h; }

        public void Begin(Camera camera, Lighting lighting, float time)
        {
            Camera = camera; Lighting = lighting; Time = time;
            camera.Aspect = Height > 0 ? (float)Width / Height : 1f;
            camera.Far = Math.Max(camera.Far, 50f);
            camera.UpdateFrustum();
            _opaque.Clear(); _transparent.Clear();
            DrawCalls = 0; Triangles = 0;
        }

        public void Draw(Mesh mesh, Material mat, Matrix4x4 world)
        {
            if (mesh == null || mat == null) return;
            Vector3 c = Vector3.Transform(mesh.BoundsCenter, world);
            float scale = Math.Max(new Vector3(world.M11, world.M12, world.M13).Length(), Math.Max(new Vector3(world.M21, world.M22, world.M23).Length(), new Vector3(world.M31, world.M32, world.M33).Length()));
            if (!Camera.SphereVisible(c, mesh.BoundsRadius * scale + 0.5f)) return;
            var cmd = new DrawCmd { Mesh = mesh, Mat = mat, World = world, SortKey = Vector3.DistanceSquared(c, Camera.Position) };
            if (mat.Kind == MaterialKind.Water || mat.Opacity < 0.999f) _transparent.Add(cmd); else _opaque.Add(cmd);
        }

        /// <summary>Instanced draw. The array is read during End(), so do not modify it until then.</summary>
        public void DrawInstanced(Mesh mesh, Material mat, Matrix4x4[] transforms, int count)
        {
            if (mesh == null || mat == null || count <= 0) return;
            _opaque.Add(new DrawCmd { Mesh = mesh, Mat = mat, Instances = transforms, InstanceCount = count });
        }

        public void End()
        {
            _gl.Enable(EnableCap.DepthTest);
            _gl.DepthFunc(DepthFunction.Lequal);
            _gl.Enable(EnableCap.CullFace);
            _gl.CullFace(TriangleFace.Back);
            _gl.Disable(EnableCap.Blend);

            DrawSky();

            foreach (var cmd in _opaque) Execute(cmd);

            _transparent.Sort((a, b) => b.SortKey.CompareTo(a.SortKey));
            _gl.Enable(EnableCap.Blend);
            _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            _gl.DepthMask(false);
            foreach (var cmd in _transparent) Execute(cmd);
            _gl.DepthMask(true);
            _gl.Disable(EnableCap.Blend);
            _gl.Enable(EnableCap.CullFace);
        }

        void DrawSky()
        {
            _gl.DepthMask(false);
            _gl.Disable(EnableCap.DepthTest);
            _sky.Use();
            Matrix4x4 vp = Camera.View * Camera.Projection, inv;
            Matrix4x4.Invert(vp, out inv);
            _sky.Set("uInvViewProj", inv);
            _sky.Set("uCameraPos", Camera.Position);
            SetCommon(_sky);
            _gl.BindVertexArray(_emptyVao);
            _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
            _gl.DepthMask(true);
            _gl.Enable(EnableCap.DepthTest);
        }

        void SetCommon(ShaderProgram s)
        {
            var L = Lighting;
            s.Set("uView", Camera.View);
            s.Set("uProj", Camera.Projection);
            s.Set("uCameraPos", Camera.Position);
            s.Set("uSunDir", Vector3.Normalize(L.SunDirection));
            s.Set("uSunColor", L.SunColor * L.SunIntensity);
            s.Set("uSkyZenith", L.SkyZenith);
            s.Set("uSkyHorizon", L.SkyHorizon);
            s.Set("uAmbientSky", L.AmbientSky);
            s.Set("uAmbientGround", L.AmbientGround);
            s.Set("uFogColor", L.FogColor);
            s.Set("uFogDensity", L.FogDensity);
            s.Set("uTime", Time);
            s.Set("uExposure", L.Exposure);
        }

        void Execute(DrawCmd cmd)
        {
            var m = cmd.Mat;
            ShaderProgram s;
            switch (m.Kind)
            {
                case MaterialKind.Terrain: s = _terrain; break;
                case MaterialKind.Water: s = _water; break;
                case MaterialKind.Unlit: s = _unlit; break;
                default: s = cmd.Instances != null ? _litInst : _lit; break;
            }
            s.Use();
            SetCommon(s);
            s.Set("uModel", cmd.World);
            s.Set("uTint", m.Tint);
            s.Set("uRoughness", m.Roughness);
            s.Set("uAlphaCutoff", m.AlphaCutoff);
            s.Set("uWind", m.Wind);
            s.Set("uUVScale", m.UVScale);
            s.Set("uEmissive", m.Emissive);
            s.Set("uOpacity", m.Opacity);
            s.Set("uFrozen", m.Frozen);
            s.Set("uFoliage", m.Kind == MaterialKind.Foliage ? 1 : 0);

            (m.Albedo ?? _assets.White).Bind(0); s.Set("uAlbedo", 0);
            (m.Normal ?? _assets.FlatNormal).Bind(1); s.Set("uNormalMap", 1);
            if (m.Kind == MaterialKind.Terrain)
            {
                for (int i = 0; i < 4; i++)
                {
                    (m.Layers[i] ?? _assets.White).Bind(2 + i); s.Set("uLayer" + i, 2 + i);
                    s.Set("uLayerScale" + i, m.LayerUVScale[i]);
                }
            }

            bool doubleSided = m.DoubleSided || m.Kind == MaterialKind.Foliage;
            if (doubleSided) _gl.Disable(EnableCap.CullFace); else _gl.Enable(EnableCap.CullFace);

            if (cmd.Instances != null)
            {
                cmd.Mesh.DrawInstanced(cmd.Instances, cmd.InstanceCount);
                Triangles += cmd.Mesh.IndexCount / 3 * cmd.InstanceCount;
            }
            else
            {
                cmd.Mesh.Draw();
                Triangles += cmd.Mesh.IndexCount / 3;
            }
            DrawCalls++;
        }

        public void Dispose()
        {
            foreach (var s in new[] { _lit, _litInst, _terrain, _water, _sky, _unlit }) if (s != null) s.Dispose();
        }
    }
}
