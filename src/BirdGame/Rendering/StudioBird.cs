using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdGame.Content.Cases;
using BirdGame.Content.Models;

namespace BirdGame.Rendering
{
    /// <summary>An animated bird for StudioRenderer pictures (menus, case rewards). Models are built on a worker thread at full detail.</summary>
    public sealed class StudioBird : IDisposable
    {
        sealed class Part { public Mesh Mesh; public Mesh[] Variants; public Material Material; }

        readonly Engine _engine;
        readonly List<Part> _parts = new List<Part>();
        BirdAnimator _anim;
        Task<BirdModelData> _loading;

        public BirdModelData Model { get; private set; }

        public StudioBird(Engine engine) { _engine = engine; }

        /// <summary>The previous bird stays until the new one is ready.</summary>
        public void Set(string species, BirdAppearance appearance)
        {
            var app = appearance ?? new BirdAppearance();
            _loading = Task.Run(() => BirdModels.Build(species, app, BirdGame.Common.Platform.Mobile ? 0 : -1));
        }

        /// <summary>Scale that brings any species to the same visible size.</summary>
        public float FitScale(float size) { return Model == null ? 1f : size / Math.Max(Model.Height, Model.Length * 0.72f); }

        public void Update(float dt, BirdAnimParams pose)
        {
            if (_loading != null && _loading.IsCompleted)
            {
                var t = _loading; _loading = null;
                if (t.IsFaulted) BirdGame.Common.Log.Error("Menu bird failed", t.Exception);
                else Upload(t.Result);
            }
            if (_anim != null) _anim.Update(dt, pose);
        }

        void Upload(BirdModelData model)
        {
            Clear();
            Model = model;
            _anim = new BirdAnimator(model);
            var baseMat = BirdMaterials.Create(_engine);
            Material skin = BirdMaterials.ForSkin(baseMat, model), plain = BirdMaterials.ForSkin(baseMat, model, false);
            foreach (var p in model.Parts)
            {
                var part = new Part { Mesh = Make(p.Mesh), Material = BirdMaterials.SkinTextured(p.Name) ? skin : plain };
                if (p.MeshVariants != null)
                {
                    part.Variants = new Mesh[p.MeshVariants.Length];
                    for (int i = 0; i < part.Variants.Length; i++) part.Variants[i] = p.MeshVariants[i] == p.Mesh ? part.Mesh : Make(p.MeshVariants[i]);
                }
                if (p.Glow != Vector3.Zero) { part.Material = part.Material.Clone(); part.Material.Emissive += p.Glow; }
                _parts.Add(part);
            }
        }

        Mesh Make(MeshData d) { return d != null && d.VertexCount > 0 ? new Mesh(_engine.GL, d) : null; }

        /// <summary>Adds the bird to the picture; world places the origin between its feet.</summary>
        public void Draw(StudioRenderer r, Matrix4x4 world)
        {
            for (int i = 0; i < _parts.Count; i++)
            {
                var p = _parts[i]; var m = p.Mesh; int v = _anim.PartVariant[i];
                if (v >= 0 && p.Variants != null && v < p.Variants.Length) m = p.Variants[v];
                if (m != null) r.AddBird(m, p.Material, _anim.PartTransforms[i] * world);
            }
        }

        void Clear()
        {
            var done = new HashSet<Mesh>();
            foreach (var p in _parts)
            {
                if (p.Mesh != null && done.Add(p.Mesh)) p.Mesh.Dispose();
                if (p.Variants != null) foreach (var m in p.Variants) if (m != null && done.Add(m)) m.Dispose();
            }
            _parts.Clear();
        }

        public void Dispose() { Clear(); }
    }
}
