using System;
using System.Numerics;
using BirdEngine.Assets;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdGame.Content.Models;

namespace BirdGame.Rendering
{
    /// <summary>GPU model + material of one bird look (species + appearance). Share between birds of the same look.</summary>
    public sealed class BirdVisual : IDisposable
    {
        public readonly string Species;
        public readonly BirdModelData Model;
        public readonly BirdModelInstance Instance;
        /// <summary>Intermediate detail level posed by the same animator, or null if the species has none (yet).</summary>
        readonly BirdModelInstance _mid;
        /// <summary>Triangles of the full model; characteristic size (m) for level-of-detail decisions.</summary>
        public readonly int Triangles;
        public readonly float Size;
        public readonly Material Material;
        /// <summary>Same material with Opacity &lt; 1 (Raven Shadow Flight).</summary>
        public readonly Material GhostMaterial;

        public BirdVisual(Engine engine, string species, BirdAppearance appearance)
        {
            Species = species;
            Model = BirdModels.Build(species, appearance ?? new BirdAppearance());
            Instance = new BirdModelInstance(engine.GL, Model);
            Triangles = Model.TriangleCount;
            Size = BirdLodPolicy.ModelSize(Model);
            if (BirdLodPolicy.WantsMid(Model))
            {
                var mid = BirdModels.Build(species, appearance ?? new BirdAppearance(), BirdLodPolicy.MidModelLod);
                if (BirdLodPolicy.MidUsable(Model, mid)) _mid = new BirdModelInstance(engine.GL, mid);
            }
            Material = CreateMaterial(engine.Assets);
            GhostMaterial = Material.Clone();
            GhostMaterial.Opacity = 0.4f;
            GhostMaterial.CastShadows = false;
        }

        public static Material CreateMaterial(AssetManager a)
        {
            return new Material { Kind = MaterialKind.Bird, Roughness = 0.7f };
        }

        public bool HasMid { get { return _mid != null; } }

        public void Draw(SceneRenderer r, Matrix4x4 world, BirdAnimator anim, bool ghost = false, BirdLevel level = BirdLevel.Full)
        {
            (level == BirdLevel.Full || _mid == null ? Instance : _mid).Draw(r, ghost ? GhostMaterial : Material, world, anim);
        }

        /// <summary>World matrix for a bird standing at pos facing yaw, with body pitch/bank (radians).</summary>
        public static Matrix4x4 World(Vector3 pos, float yaw, float pitch = 0, float bank = 0, float scale = 1f)
        {
            return Matrix4x4.CreateScale(scale) * Matrix4x4.CreateRotationZ(bank) * Matrix4x4.CreateRotationX(-pitch) * Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(pos);
        }

        public void Dispose() { Instance.Dispose(); if (_mid != null) _mid.Dispose(); }
    }

    /// <summary>Texture loading conventions in one place.</summary>
    public static class Tex
    {
        // srgb=false: lit.frag converts albedo to linear itself (toLinear in common.glsl); sRGB sampling would darken twice.
        public static Texture2D Albedo(AssetManager a, string path) { return a.OptionalTexture(path, true, false); }
        public static Texture2D Normal(AssetManager a, string path) { return a.OptionalTexture(path, true, false); }
        public static Texture2D Ui(AssetManager a, string path) { return a.Exists(path) ? a.Texture(path, false, false) : null; }
    }
}
