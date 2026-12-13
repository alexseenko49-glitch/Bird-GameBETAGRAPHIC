using System.Numerics;

namespace BirdEngine.Graphics
{
    /// <summary>Particle effect presets (CONTRACT shared by Graphics and Code agents).</summary>
    public enum ParticlePreset
    {
        Feathers,      // a few drifting feathers (take-off, hits, feather pickup)
        Dust,          // ground dust puff (landing, ostrich running)
        SnowPuff,      // snow kicked up
        WaterSplash,   // drinking / touching water
        Sparkle,       // item pickup / purchase
        EchoWave,      // Parrot Echo Call ring
        SpeedLines,    // Hummingbird Quick Dash / Ostrich Power Sprint trail
        DiveTrail,     // Eagle Sky Dive streak
        ShadowSmoke,   // Raven Shadow Flight wisps
        BrakeBurst,    // Pigeon Air Brake puff
        Leaves,        // falling leaves burst (bumping a tree)
    }

    /// <summary>Ambient world particles around the camera.</summary>
    public enum AmbientEffect { None, FallingLeaves, Snowfall, Pollen, Fireflies }

    /// <summary>
    /// CONTRACT (owned by the Graphics agent): CPU-simulated, GPU-batched billboard particles,
    /// updated and drawn by SceneRenderer.End(). Gameplay code only calls Burst / SetAmbient.
    /// Implementation: Particles.Impl.cs. Call SetAmbient every frame (or whenever the region changes) with the camera/player position.
    /// </summary>
    public sealed partial class ParticleSystem
    {
        /// <summary>Spawn a one-shot effect. direction = main emission direction (may be zero). color overrides the preset tint.</summary>
        public void Burst(ParticlePreset preset, Vector3 position, Vector3 direction, int count = 0, Vector4? color = null) { BurstImpl(preset, position, direction, count, color); }

        /// <summary>Continuous ambient particles around `center` (camera/player). intensity 0..1.</summary>
        public void SetAmbient(AmbientEffect effect, float intensity, Vector3 center) { SetAmbientImpl(effect, intensity, center); }

        partial void BurstImpl(ParticlePreset preset, Vector3 position, Vector3 direction, int count, Vector4? color);
        partial void SetAmbientImpl(AmbientEffect effect, float intensity, Vector3 center);
    }
}
