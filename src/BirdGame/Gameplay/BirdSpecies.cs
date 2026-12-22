using System;
using System.Collections.Generic;

namespace BirdGame.Gameplay
{
    public enum PassiveKind { Mimicry, LightweightWings, SharpSight, Cunning, PowerfulLegs, UrbanHabit, Aerodynamic, SilentWings, Waterproof, BigBeak, /* 0.3 */ Fireborn, WinterPlumage, WadingLegs }

    public enum AbilityKind { EchoCall, QuickDash, SkyDive, ShadowFlight, PowerSprint, AirBrake, StoopStrike, SilentSwoop, BellySlide, BeakBash, /* 0.3 */ VampireDrain, FireNova }

    /// <summary>
    /// Gameplay definition of a playable bird (movement, stamina, survival, sounds, abilities).
    /// All numbers are SI units (metres, seconds). The balancing table lives in docs/GAMEPLAY.md.
    /// </summary>
    public sealed class BirdSpecies
    {
        public string Id;
        public bool CanFly = true;
        /// <summary>Can hold position in the air (hummingbird).</summary>
        public bool CanHover;
        /// <summary>Lava does not burn it (phoenix).</summary>
        public bool FireProof;

        // ---- Ground ----
        public float WalkSpeed = 2.2f;
        public float SprintSpeed = 4f;
        public float JumpVelocity = 3.5f;
        /// <summary>Distance between footstep sounds (m).</summary>
        public float Stride = 0.35f;

        // ---- Flight ----
        /// <summary>Cruise speed with W held (m/s).</summary>
        public float FlySpeed = 13f;
        /// <summary>Boost (Shift) speed cap (m/s).</summary>
        public float MaxFlySpeed = 20f;
        /// <summary>Climb rate while flapping (m/s).</summary>
        public float ClimbRate = 5f;
        /// <summary>Sink rate while gliding at cruise speed (m/s). Lower = better glider ("lift").</summary>
        public float GlideSink = 1.5f;
        /// <summary>Yaw turn rate in flight (degrees / s).</summary>
        public float TurnRate = 110f;
        public float TakeOffVelocity = 5f;

        // ---- Stamina ----
        public float MaxStamina = 100f;
        /// <summary>Stamina per second while flapping (climbing / taking off).</summary>
        public float FlapCost = 7f;
        /// <summary>Stamina per second while boosting in the air.</summary>
        public float BoostCost = 14f;
        /// <summary>Stamina per second while sprinting on the ground.</summary>
        public float SprintCost = 8f;
        /// <summary>Regeneration per second when standing / perched.</summary>
        public float StaminaRegen = 12f;
        /// <summary>Regeneration per second while gliding (not flapping or boosting).</summary>
        public float GlideRegen = 2.5f;
        /// <summary>Fraction of StaminaRegen applied while walking.</summary>
        public float WalkRegenFactor = 0.6f;

        // ---- Survival ----
        public float MaxHp = 100f;
        /// <summary>Hunger drain at rest, points per minute (out of 100).</summary>
        public float HungerRate = 3.5f;
        public float ThirstRate = 4.2f;
        /// <summary>0..1: how much cold is resisted (0 = none).</summary>
        public float ColdResistance = 0.2f;

        // ---- Body ----
        /// <summary>Collision radius (m).</summary>
        public float Radius = 0.3f;
        /// <summary>Third-person camera distance (m).</summary>
        public float CameraDistance = 3.2f;
        public float CameraHeight = 0.6f;

        // ---- Audio ----
        public string CallSound;
        public string FlapSound = "sfx/wing_flap";
        public string FootstepOverride;
        /// <summary>Wing beats per second for the flap sound while climbing.</summary>
        public float FlapSoundRate = 3f;

        /// <summary>Swim speed (m/s). 0 = 55 % of the walk speed.</summary>
        public float SwimSpeed;

        // ---- Combat ----
        public CombatProfile Combat = new CombatProfile();

        // ---- Abilities ----
        public PassiveKind Passive;
        public AbilityKind Ability;
        /// <summary>Second ability on the Interact key (E). Hummingbird: Vampire Drain.</summary>
        public AbilityKind? SecondAbility;
        /// <summary>Scales the radius other birds have to hit (hummingbird: small hitbox).</summary>
        public float HitboxScale = 1f;
        public float HitRadius { get { return Radius * HitboxScale; } }
        public string SecondAbilityKey { get { return SecondAbility.HasValue ? "ability." + Snake(SecondAbility.Value.ToString()) : null; } }

        public string NameKey { get { return "bird." + Id; } }
        public string PassiveKey { get { return "passive." + Snake(Passive.ToString()); } }
        public string AbilityKey { get { return "ability." + Snake(Ability.ToString()); } }
        public string PassiveDescKey { get { return PassiveKey + ".desc"; } }
        public string AbilityDescKey { get { return AbilityKey + ".desc"; } }
        public string DescriptionKey { get { return "bird." + Id + ".desc"; } }

        // ---- 0..1 stat bars for the selection screen ----
        public float SpeedStat { get { return Clamp01(Math.Max(Math.Max(SprintSpeed, SwimSpeed) / 13f, CanFly ? MaxFlySpeed / 30f : 0f)); } }
        public float AttackStat { get { return Clamp01(Combat.Damage * (1f + Combat.CritChance) / (Combat.Cooldown + 0.3f) / 22f); } }
        public float FlightStat { get { return CanFly ? Clamp01(0.45f * FlySpeed / 17f + 0.35f * TurnRate / 200f + 0.2f * (1f - GlideSink / 3f)) : 0f; } }
        public float StaminaStat { get { return Clamp01(MaxStamina / 140f); } }
        public float ToughnessStat { get { return Clamp01(MaxHp / 200f); } }

        static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        public static string Snake(string pascal)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < pascal.Length; i++)
            {
                char c = pascal[i];
                if (char.IsUpper(c) && i > 0) sb.Append('_');
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        // ================= Registry =================
        static readonly Dictionary<string, BirdSpecies> _all = BuildAll();
        /// <summary>Order shown on the selection screen. All six are free.</summary>
        public static readonly string[] PlayableIds = { "crow", "flamingo", "parrot", "raven", "ostrich", "falcon", "snowy_owl", "bullfinch", "woodpecker", "kiwi", "eagle", "pigeon", "penguin", "toucan", "hummingbird", "phoenix" };
        /// <summary>Birds added in 0.3 (shown with a NEW badge).</summary>
        public static readonly string[] NewIds = { "crow", "flamingo", "bullfinch", "woodpecker", "kiwi", "phoenix" };

        public static IEnumerable<BirdSpecies> All { get { foreach (var id in PlayableIds) yield return _all[id]; } }

        public static BirdSpecies Get(string id)
        {
            BirdSpecies s;
            return id != null && _all.TryGetValue(id.ToLowerInvariant(), out s) ? s : _all["crow"];
        }

        public static bool Exists(string id) { return id != null && _all.ContainsKey(id.ToLowerInvariant()); }

        static Dictionary<string, BirdSpecies> BuildAll()
        {
            var d = new Dictionary<string, BirdSpecies>();
            // Balanced, social all-rounder.
            d["parrot"] = new BirdSpecies
            {
                Id = "parrot", WalkSpeed = 2.0f, SprintSpeed = 3.8f, JumpVelocity = 3.2f, Stride = 0.3f,
                FlySpeed = 13f, MaxFlySpeed = 20f, ClimbRate = 5f, GlideSink = 1.6f, TurnRate = 115f,
                MaxStamina = 100f, FlapCost = 7f, BoostCost = 14f, SprintCost = 8f, StaminaRegen = 12f, GlideRegen = 2.5f,
                MaxHp = 100f, HungerRate = 3.5f, ThirstRate = 4.2f, ColdResistance = 0.15f,
                Radius = 0.3f, CameraDistance = 3.0f, CameraHeight = 0.6f,
                CallSound = "birds/parrot", FlapSound = "sfx/wing_flap", FlapSoundRate = 3.2f,
                Passive = PassiveKind.Mimicry, Ability = AbilityKind.EchoCall,
            };
            // Tiny, very agile, hovers, cheap flight stamina but fragile and hungry.
            d["hummingbird"] = new BirdSpecies
            {
                Id = "hummingbird", CanHover = true, WalkSpeed = 1.1f, SprintSpeed = 2.0f, JumpVelocity = 3f, Stride = 0.12f,
                FlySpeed = 15f, MaxFlySpeed = 24f, ClimbRate = 7f, GlideSink = 2.6f, TurnRate = 210f, TakeOffVelocity = 6f,
                MaxStamina = 80f, FlapCost = 3.2f, BoostCost = 9f, SprintCost = 6f, StaminaRegen = 14f, GlideRegen = 3f,
                MaxHp = 55f, HungerRate = 5.0f, ThirstRate = 5.5f, ColdResistance = 0.0f,
                Radius = 0.15f, CameraDistance = 1.8f, CameraHeight = 0.35f,
                CallSound = "birds/hummingbird", FlapSound = "sfx/wing_flap_small", FlapSoundRate = 1.2f,
                Passive = PassiveKind.LightweightWings, Ability = AbilityKind.QuickDash,
            };
            // Fast, superb glider with a wide turn radius; tough, slow to climb.
            d["eagle"] = new BirdSpecies
            {
                Id = "eagle", WalkSpeed = 1.8f, SprintSpeed = 3.4f, JumpVelocity = 3.5f, Stride = 0.5f,
                FlySpeed = 17f, MaxFlySpeed = 30f, ClimbRate = 3.6f, GlideSink = 0.7f, TurnRate = 62f, TakeOffVelocity = 4.5f,
                MaxStamina = 130f, FlapCost = 9f, BoostCost = 12f, SprintCost = 9f, StaminaRegen = 11f, GlideRegen = 4f,
                MaxHp = 140f, HungerRate = 3.0f, ThirstRate = 3.4f, ColdResistance = 0.45f,
                Radius = 0.5f, CameraDistance = 4.6f, CameraHeight = 0.9f,
                CallSound = "birds/eagle", FlapSound = "sfx/wing_flap_large", FlapSoundRate = 1.8f,
                Passive = PassiveKind.SharpSight, Ability = AbilityKind.SkyDive,
            };
            // Balanced, clever, a little tougher than the parrot.
            d["raven"] = new BirdSpecies
            {
                Id = "raven", WalkSpeed = 2.3f, SprintSpeed = 4.2f, JumpVelocity = 3.4f, Stride = 0.32f,
                FlySpeed = 14f, MaxFlySpeed = 22f, ClimbRate = 5f, GlideSink = 1.3f, TurnRate = 105f,
                MaxStamina = 110f, FlapCost = 6.5f, BoostCost = 13f, SprintCost = 8f, StaminaRegen = 12f, GlideRegen = 2.8f,
                MaxHp = 110f, HungerRate = 3.2f, ThirstRate = 3.6f, ColdResistance = 0.4f,
                Radius = 0.35f, CameraDistance = 3.3f, CameraHeight = 0.65f,
                CallSound = "birds/raven", FlapSound = "sfx/wing_flap", FlapSoundRate = 2.6f,
                Passive = PassiveKind.Cunning, Ability = AbilityKind.ShadowFlight,
            };
            // Cannot fly. Very fast runner, big jump, huge HP and stamina.
            d["ostrich"] = new BirdSpecies
            {
                Id = "ostrich", CanFly = false, WalkSpeed = 4.5f, SprintSpeed = 12.5f, JumpVelocity = 6.5f, Stride = 1.4f,
                FlySpeed = 0f, MaxFlySpeed = 0f, ClimbRate = 0f, GlideSink = 0f, TurnRate = 160f,
                MaxStamina = 140f, FlapCost = 0f, BoostCost = 0f, SprintCost = 9f, StaminaRegen = 13f, GlideRegen = 0f, WalkRegenFactor = 1.0f,
                MaxHp = 200f, HungerRate = 3.8f, ThirstRate = 4.2f, ColdResistance = 0.25f,
                Radius = 0.7f, CameraDistance = 6.5f, CameraHeight = 2.0f,
                CallSound = "birds/ostrich", FlapSound = "sfx/wing_flap_large", FootstepOverride = "sfx/footstep_ostrich",
                Passive = PassiveKind.PowerfulLegs, Ability = AbilityKind.PowerSprint,
            };
            // Steady and efficient: cheap flight, slow hunger/thirst.
            d["pigeon"] = new BirdSpecies
            {
                Id = "pigeon", WalkSpeed = 2.0f, SprintSpeed = 3.6f, JumpVelocity = 3.2f, Stride = 0.28f,
                FlySpeed = 14f, MaxFlySpeed = 21f, ClimbRate = 5.2f, GlideSink = 1.5f, TurnRate = 100f,
                MaxStamina = 120f, FlapCost = 5f, BoostCost = 11f, SprintCost = 7f, StaminaRegen = 12f, GlideRegen = 2.8f,
                MaxHp = 95f, HungerRate = 2.6f, ThirstRate = 3.0f, ColdResistance = 0.3f,
                Radius = 0.3f, CameraDistance = 3.0f, CameraHeight = 0.6f,
                CallSound = "birds/pigeon", FlapSound = "sfx/wing_flap", FlapSoundRate = 3.0f,
                Passive = PassiveKind.UrbanHabit, Ability = AbilityKind.AirBrake,
            };
            // ---- 0.2 Beta birds ----
            // Fastest flier in the game; devastating dive attacks, average toughness.
            d["falcon"] = new BirdSpecies
            {
                Id = "falcon", WalkSpeed = 1.9f, SprintSpeed = 3.5f, JumpVelocity = 3.4f, Stride = 0.35f,
                FlySpeed = 18f, MaxFlySpeed = 34f, ClimbRate = 4.6f, GlideSink = 1.1f, TurnRate = 95f, TakeOffVelocity = 5f,
                MaxStamina = 110f, FlapCost = 7.5f, BoostCost = 12f, SprintCost = 8f, StaminaRegen = 12f, GlideRegen = 3.2f,
                MaxHp = 100f, HungerRate = 3.6f, ThirstRate = 3.8f, ColdResistance = 0.3f,
                Radius = 0.38f, CameraDistance = 3.6f, CameraHeight = 0.7f,
                CallSound = "birds/falcon", FlapSound = "sfx/wing_flap", FlapSoundRate = 2.4f,
                Passive = PassiveKind.Aerodynamic, Ability = AbilityKind.StoopStrike,
            };
            // Silent hunter of the snow: hard to notice, very cold resistant, strong crits.
            d["snowy_owl"] = new BirdSpecies
            {
                Id = "snowy_owl", WalkSpeed = 1.8f, SprintSpeed = 3.3f, JumpVelocity = 3.4f, Stride = 0.32f,
                FlySpeed = 13f, MaxFlySpeed = 21f, ClimbRate = 4.4f, GlideSink = 0.9f, TurnRate = 100f,
                MaxStamina = 115f, FlapCost = 6.5f, BoostCost = 12f, SprintCost = 8f, StaminaRegen = 12f, GlideRegen = 3.4f,
                MaxHp = 120f, HungerRate = 3.4f, ThirstRate = 3.2f, ColdResistance = 0.85f,
                Radius = 0.42f, CameraDistance = 3.8f, CameraHeight = 0.75f,
                CallSound = "birds/snowy_owl", FlapSound = "sfx/wing_flap", FlapSoundRate = 2f,
                Passive = PassiveKind.SilentWings, Ability = AbilityKind.SilentSwoop,
            };
            // Cannot fly. Slow waddler but a torpedo in water, belly-slides over snow, ignores most cold.
            d["penguin"] = new BirdSpecies
            {
                Id = "penguin", CanFly = false, WalkSpeed = 1.4f, SprintSpeed = 2.6f, JumpVelocity = 2.4f, Stride = 0.22f,
                FlySpeed = 0f, MaxFlySpeed = 0f, ClimbRate = 0f, GlideSink = 0f, TurnRate = 140f, SwimSpeed = 7.5f,
                MaxStamina = 120f, FlapCost = 0f, BoostCost = 0f, SprintCost = 7f, StaminaRegen = 12f, GlideRegen = 0f, WalkRegenFactor = 0.8f,
                MaxHp = 130f, HungerRate = 3.6f, ThirstRate = 2.5f, ColdResistance = 0.9f,
                Radius = 0.4f, CameraDistance = 3.6f, CameraHeight = 1.0f,
                CallSound = "birds/penguin", FlapSound = "sfx/wing_flap", FootstepOverride = "sfx/footstep_snow",
                Passive = PassiveKind.Waterproof, Ability = AbilityKind.BellySlide,
            };
            // Tropical bruiser: huge beak = strongest ground hits, dislikes the cold.
            d["toucan"] = new BirdSpecies
            {
                Id = "toucan", WalkSpeed = 2.0f, SprintSpeed = 3.7f, JumpVelocity = 3.2f, Stride = 0.3f,
                FlySpeed = 12.5f, MaxFlySpeed = 19f, ClimbRate = 4.8f, GlideSink = 1.7f, TurnRate = 105f,
                MaxStamina = 105f, FlapCost = 7f, BoostCost = 14f, SprintCost = 8f, StaminaRegen = 12f, GlideRegen = 2.4f,
                MaxHp = 110f, HungerRate = 3.6f, ThirstRate = 4.0f, ColdResistance = 0.05f,
                Radius = 0.33f, CameraDistance = 3.2f, CameraHeight = 0.62f,
                CallSound = "birds/toucan", FlapSound = "sfx/wing_flap", FlapSoundRate = 2.8f,
                Passive = PassiveKind.BigBeak, Ability = AbilityKind.BeakBash,
            };

            // ---- 0.3 birds ----
            // Free starter: clever all-rounder, finds extra food.
            d["crow"] = new BirdSpecies
            {
                Id = "crow", WalkSpeed = 2.2f, SprintSpeed = 4.0f, JumpVelocity = 3.3f, Stride = 0.3f,
                FlySpeed = 13f, MaxFlySpeed = 20f, ClimbRate = 5f, GlideSink = 1.5f, TurnRate = 115f,
                MaxStamina = 105f, FlapCost = 6.5f, BoostCost = 13f, SprintCost = 8f, StaminaRegen = 12f, GlideRegen = 2.6f,
                MaxHp = 100f, HungerRate = 3.0f, ThirstRate = 3.6f, ColdResistance = 0.35f,
                Radius = 0.28f, CameraDistance = 3.0f, CameraHeight = 0.6f,
                CallSound = "birds/crow", FlapSound = "sfx/wing_flap", FlapSoundRate = 3.0f,
                Passive = PassiveKind.Cunning, Ability = AbilityKind.QuickDash,
            };
            // Free starter: long legs wade through water, loud call.
            d["flamingo"] = new BirdSpecies
            {
                Id = "flamingo", WalkSpeed = 2.6f, SprintSpeed = 4.6f, JumpVelocity = 3.6f, Stride = 0.6f,
                FlySpeed = 13.5f, MaxFlySpeed = 20f, ClimbRate = 4.5f, GlideSink = 1.4f, TurnRate = 95f,
                MaxStamina = 110f, FlapCost = 6.5f, BoostCost = 13f, SprintCost = 7f, StaminaRegen = 12f, GlideRegen = 2.6f,
                MaxHp = 105f, HungerRate = 3.4f, ThirstRate = 3.0f, ColdResistance = 0.1f, SwimSpeed = 3.5f,
                Radius = 0.36f, CameraDistance = 3.6f, CameraHeight = 1.1f,
                CallSound = "birds/wild_goose", FlapSound = "sfx/wing_flap", FlapSoundRate = 2.6f,
                Passive = PassiveKind.WadingLegs, Ability = AbilityKind.EchoCall,
            };
            // Small, tough winter bird: cold barely matters, nimble in the air.
            d["bullfinch"] = new BirdSpecies
            {
                Id = "bullfinch", WalkSpeed = 1.5f, SprintSpeed = 2.8f, JumpVelocity = 3.2f, Stride = 0.16f,
                FlySpeed = 14f, MaxFlySpeed = 21f, ClimbRate = 6f, GlideSink = 2f, TurnRate = 170f, TakeOffVelocity = 5.5f,
                MaxStamina = 100f, FlapCost = 4.5f, BoostCost = 10f, SprintCost = 6f, StaminaRegen = 13f, GlideRegen = 2.6f,
                MaxHp = 85f, HungerRate = 3.6f, ThirstRate = 3.8f, ColdResistance = 0.8f,
                Radius = 0.18f, CameraDistance = 2.2f, CameraHeight = 0.4f,
                CallSound = "birds/snow_bunting", FlapSound = "sfx/wing_flap_small", FlapSoundRate = 1.6f,
                Passive = PassiveKind.WinterPlumage, Ability = AbilityKind.AirBrake,
            };
            // Chisel beak: hardest pecks for its size.
            d["woodpecker"] = new BirdSpecies
            {
                Id = "woodpecker", WalkSpeed = 1.6f, SprintSpeed = 3.0f, JumpVelocity = 3.3f, Stride = 0.18f,
                FlySpeed = 13f, MaxFlySpeed = 20f, ClimbRate = 5.5f, GlideSink = 1.9f, TurnRate = 140f,
                MaxStamina = 100f, FlapCost = 5.5f, BoostCost = 12f, SprintCost = 7f, StaminaRegen = 12f, GlideRegen = 2.4f,
                MaxHp = 95f, HungerRate = 3.4f, ThirstRate = 3.8f, ColdResistance = 0.4f,
                Radius = 0.22f, CameraDistance = 2.6f, CameraHeight = 0.5f,
                CallSound = "birds/woodpecker", FlapSound = "sfx/wing_flap_small", FlapSoundRate = 1.8f,
                Passive = PassiveKind.BigBeak, Ability = AbilityKind.BeakBash,
            };
            // Flightless night runner: fast legs, sturdy.
            d["kiwi"] = new BirdSpecies
            {
                Id = "kiwi", CanFly = false, WalkSpeed = 2.4f, SprintSpeed = 6.5f, JumpVelocity = 3.4f, Stride = 0.3f,
                FlySpeed = 0f, MaxFlySpeed = 0f, ClimbRate = 0f, GlideSink = 0f, TurnRate = 160f, SwimSpeed = 2.5f,
                MaxStamina = 130f, FlapCost = 0f, BoostCost = 0f, SprintCost = 6f, StaminaRegen = 14f, GlideRegen = 0f, WalkRegenFactor = 0.8f,
                MaxHp = 125f, HungerRate = 3.2f, ThirstRate = 3.4f, ColdResistance = 0.4f,
                Radius = 0.26f, CameraDistance = 2.8f, CameraHeight = 0.6f,
                CallSound = "birds/robin", FlapSound = "sfx/wing_flap_small", FootstepOverride = null,
                Passive = PassiveKind.PowerfulLegs, Ability = AbilityKind.PowerSprint,
            };
            // Mythical firebird: very rare (cases only), strongest bird; immune to cold, slowly heals.
            d["phoenix"] = new BirdSpecies
            {
                Id = "phoenix", FireProof = true, WalkSpeed = 2.0f, SprintSpeed = 3.8f, JumpVelocity = 3.8f, Stride = 0.4f,
                FlySpeed = 17f, MaxFlySpeed = 30f, ClimbRate = 7f, GlideSink = 1.0f, TurnRate = 130f, TakeOffVelocity = 6f,
                MaxStamina = 150f, FlapCost = 5f, BoostCost = 10f, SprintCost = 7f, StaminaRegen = 15f, GlideRegen = 3.5f,
                MaxHp = 150f, HungerRate = 3.0f, ThirstRate = 3.0f, ColdResistance = 1f,
                Radius = 0.42f, CameraDistance = 3.9f, CameraHeight = 0.8f,
                CallSound = "birds/falcon", FlapSound = "sfx/wing_flap", FlapSoundRate = 2.2f,
                Passive = PassiveKind.Fireborn, Ability = AbilityKind.FireNova,
            };
            // Hummingbird buff (0.3): tiny hitbox and a second ability (E): latch on and drain health
            d["hummingbird"].HitboxScale = 0.55f;
            d["hummingbird"].SecondAbility = AbilityKind.VampireDrain;

            // ---- Combat profiles (damage, reach, cooldown, crit, knockback, defense) ----
            SetCombat(d["parrot"], 8f, 1.0f, 0.45f, 0.10f, 4f, 0.05f);
            SetCombat(d["hummingbird"], 4f, 0.7f, 0.25f, 0.25f, 2f, 0f); d["hummingbird"].Combat.DodgeCooldown = 0.7f;
            SetCombat(d["eagle"], 13f, 1.3f, 0.6f, 0.12f, 6f, 0.15f); d["eagle"].Combat.DiveBonus = 1.3f;
            SetCombat(d["raven"], 9f, 1.1f, 0.45f, 0.15f, 4.5f, 0.1f);
            SetCombat(d["ostrich"], 14f, 1.4f, 0.7f, 0.08f, 8f, 0.25f);
            SetCombat(d["pigeon"], 7f, 1.0f, 0.42f, 0.08f, 3.5f, 0.08f);
            SetCombat(d["falcon"], 10f, 1.1f, 0.4f, 0.15f, 5f, 0.08f); d["falcon"].Combat.DiveBonus = 1.6f;
            SetCombat(d["snowy_owl"], 11f, 1.2f, 0.5f, 0.18f, 5f, 0.12f); d["snowy_owl"].Combat.CritMultiplier = 1.9f;
            SetCombat(d["penguin"], 9f, 1.0f, 0.5f, 0.08f, 5f, 0.25f);
            SetCombat(d["toucan"], 11.5f, 1.3f, 0.5f, 0.12f, 5.5f, 0.1f);
            SetCombat(d["crow"], 9f, 1.05f, 0.45f, 0.14f, 4.5f, 0.1f);
            SetCombat(d["flamingo"], 9.5f, 1.4f, 0.5f, 0.1f, 5f, 0.08f);
            SetCombat(d["bullfinch"], 7f, 0.9f, 0.35f, 0.18f, 3.5f, 0.08f); d["bullfinch"].Combat.DodgeCooldown = 0.8f;
            SetCombat(d["woodpecker"], 10.5f, 1.0f, 0.38f, 0.2f, 4.5f, 0.08f);
            SetCombat(d["kiwi"], 10f, 1.0f, 0.5f, 0.1f, 6f, 0.2f);
            SetCombat(d["phoenix"], 15f, 1.4f, 0.5f, 0.18f, 7f, 0.2f); d["phoenix"].Combat.DiveBonus = 1.5f;
            return d;
        }

        static void SetCombat(BirdSpecies s, float dmg, float range, float cd, float crit, float kb, float def)
        {
            s.Combat = new CombatProfile { Damage = dmg, Range = range, Cooldown = cd, CritChance = crit, Knockback = kb, Defense = def };
        }
    }
}
