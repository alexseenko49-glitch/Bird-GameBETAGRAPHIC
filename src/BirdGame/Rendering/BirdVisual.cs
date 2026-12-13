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
        public readonly Material Material;
        /// <summary>Same material with Opacity &lt; 1 (Raven Shadow Flight).</summary>
        public readonly Material GhostMaterial;

        public BirdVisual(Engine engine, string species, BirdAppearance appearance)
        {
            Species = species;
            Model = BirdModels.Build(species, appearance ?? new BirdAppearance());
            Instance = new BirdModelInstance(engine.GL, Model);
            Material = CreateMaterial(engine.Assets);
            GhostMaterial = Material.Clone();
            GhostMaterial.Opacity = 0.4f;
            GhostMaterial.CastShadows = false;
        }

        public static Material CreateMaterial(AssetManager a)
        {
            return new Material
            {
                Kind = MaterialKind.Lit,
                Albedo = Tex.Albedo(a, "textures/birds/feather_detail.png"),
                Normal = Tex.Normal(a, "textures/birds/feather_normal.png"),
                Roughness = 0.78f,
                UVScale = 1f,
            };
        }

        public void Draw(SceneRenderer r, Matrix4x4 world, BirdAnimator anim, bool ghost = false)
        {
            Instance.Draw(r, ghost ? GhostMaterial : Material, world, anim);
        }

        /// <summary>World matrix for a bird standing at pos facing yaw, with body pitch/bank (radians).</summary>
        public static Matrix4x4 World(Vector3 pos, float yaw, float pitch = 0, float bank = 0, float scale = 1f)
        {
            return Matrix4x4.CreateScale(scale) * Matrix4x4.CreateRotationZ(bank) * Matrix4x4.CreateRotationX(-pitch) * Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(pos);
        }

        public void Dispose() { Instance.Dispose(); }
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
