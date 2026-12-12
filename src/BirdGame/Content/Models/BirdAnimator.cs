using System.Numerics;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// CONTRACT (owned by the 3D Model agent). Procedural animation for a BirdModelData:
    /// idle breathing/head turns, walk/run cycles, wing flaps, glide, dive tuck, peck, perch.
    /// TEMPORARY STUB: rest pose only.
    /// </summary>
    public sealed class BirdAnimator
    {
        readonly BirdModelData _model;
        /// <summary>Model-space transform of every part (same order as model.Parts), updated by Update().</summary>
        public readonly Matrix4x4[] PartTransforms;
        public float Time { get; private set; }

        public BirdAnimator(BirdModelData model)
        {
            _model = model;
            PartTransforms = new Matrix4x4[model.Parts.Count];
            Update(0, new BirdAnimParams());
        }

        public void Update(float dt, BirdAnimParams p)
        {
            Time += dt;
            for (int i = 0; i < _model.Parts.Count; i++)
            {
                var part = _model.Parts[i];
                var local = Matrix4x4.CreateTranslation(part.Pivot);
                PartTransforms[i] = part.Parent >= 0 ? local * PartTransforms[part.Parent] : local;
            }
        }
    }
}
