using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using Silk.NET.OpenGL;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// CONTRACT (owned by the 3D Model agent). GPU meshes for one BirdModelData + drawing with an animator pose.
    /// Create once per species/appearance combination and reuse across birds of that look.
    /// </summary>
    public sealed class BirdModelInstance : IDisposable
    {
        public BirdModelData Model { get; private set; }
        readonly List<Mesh> _meshes = new List<Mesh>();

        public BirdModelInstance(GL gl, BirdModelData model)
        {
            Model = model;
            foreach (var p in model.Parts) _meshes.Add(p.Mesh != null && p.Mesh.VertexCount > 0 ? new Mesh(gl, p.Mesh) : null);
        }

        /// <summary>Draw the bird. world = placement of the model origin (feet) in the world.</summary>
        public void Draw(SceneRenderer r, Material mat, Matrix4x4 world, BirdAnimator anim)
        {
            for (int i = 0; i < _meshes.Count; i++)
                if (_meshes[i] != null) r.Draw(_meshes[i], mat, anim.PartTransforms[i] * world);
        }

        public void Dispose() { foreach (var m in _meshes) if (m != null) m.Dispose(); }
    }
}
