using System;

namespace BirdGame.Gameplay
{
    /// <summary>What the bird is doing / where it is, fed into SurvivalStats.Update every frame.</summary>
    public struct SurvivalContext
    {
        /// <summary>0..1 snow coverage under the bird (Winter region).</summary>
        public float Snow;
        /// <summary>Metres above the local ground / sea level used for the altitude chill.</summary>
        public float Altitude;
        /// <summary>0 = full day, 1 = deep night.</summary>
        public float Night;
        /// <summary>True in the forest (sheltered, warmer).</summary>
        public bool Sheltered;
        public bool Flying;
        public bool Exerting;   // sprinting / boosting / flapping
        public bool InWater;    // wading or swimming (cold!)
        /// <summary>Per-region temperature offset (see SurvivalStats.RegionOffset): snowy forests block the wind, open snowfields do not.</summary>
        public float RegionOffset;
    }

    public enum DamageCause { None, Starvation, Dehydration, Cold, Impact, Attack }

    /// <summary>
    /// HP, hunger, thirst, stamina and body temperature with the survival rules. Pure logic, unit tested.
    /// Hunger/Thirst: 100 = full, 0 = starving/dehydrated. Warmth: 0..100 (100 = cosy, below 25 cold, below 10 freezing).
    /// </summary>
    public sealed class SurvivalStats
    {
        public const float MaxValue = 100f;
        public const float ColdThreshold = 25f;
        public const float FreezingThreshold = 10f;

        // HP loss per second
        public const float StarveDamage = 0.8f;
        public const float DehydrateDamage = 1.0f;
        public const float FreezeDamage = 0.7f;
        public const float HpRegen = 0.5f;

        public float Hp;
        public float MaxHp;
        public float Hunger = MaxValue;
        public float Thirst = MaxValue;
        public float Stamina;
        public float MaxStamina;
        public float Warmth = 80f;
        /// <summary>Seconds of "warm meal" bonus left (faster warming).</summary>
        public float MealWarmth;
        /// <summary>Last reason HP was lost.</summary>
        public DamageCause LastDamage;
        /// <summary>Ambient warmth the body is moving towards (for the HUD arrow).</summary>
        public float TargetWarmth { get; private set; }

        readonly BirdSpecies _species;
        public BirdSpecies Species { get { return _species; } }

        public SurvivalStats(BirdSpecies species)
        {
            _species = species;
            MaxHp = species.MaxHp; Hp = MaxHp;
            MaxStamina = species.MaxStamina; Stamina = MaxStamina;
            TargetWarmth = Warmth;
        }

        public bool IsDead { get { return Hp <= 0f; } }
        public bool IsCold { get { return Warmth < ColdThreshold; } }
        public bool IsFreezing { get { return Warmth < FreezingThreshold; } }
        public bool IsStarving { get { return Hunger <= 0f; } }
        public bool IsDehydrated { get { return Thirst <= 0f; } }

        /// <summary>Stamina regeneration multiplier from body temperature (cold birds recover slower).</summary>
        public float StaminaRegenMultiplier { get { return IsFreezing ? 0.35f : IsCold ? 0.6f : 1f; } }

        /// <summary>Ambient temperature target for the given conditions (0..100).</summary>
        public static float AmbientWarmth(SurvivalContext c)
        {
            float t = 78f;
            t -= 70f * Clamp01(c.Snow);
            t -= 18f * Clamp01(c.Night);
            t -= Math.Max(0f, c.Altitude - 50f) * 0.22f;
            if (c.Sheltered) t += 6f;
            if (c.InWater) t -= 15f;
            t += c.RegionOffset;
            return Math.Max(0f, Math.Min(100f, t));
        }

        /// <summary>Temperature offset per map region (added to the snow/night/altitude formula).</summary>
        public static float RegionOffset(BirdGame.World.Region r)
        {
            switch (r)
            {
                case BirdGame.World.Region.SnowyForest: return 14f;  // snowy, but the trees block the wind: chilly by day, cold at night
                case BirdGame.World.Region.SnowyPlains: return 4f;   // open, windy snowfields: cold, find warmth (berries/acorns) or shelter
                case BirdGame.World.Region.DeepForest: return -3f;   // shady old forest, a little cooler than the valley forest
                default: return 0f;
            }
        }

        /// <summary>Regions with tree cover (sheltered bonus).</summary>
        public static bool IsSheltered(BirdGame.World.Region r)
        {
            return r == BirdGame.World.Region.Forest || r == BirdGame.World.Region.DeepForest || r == BirdGame.World.Region.SnowyForest;
        }

        public void Update(float dt, SurvivalContext c)
        {
            if (IsDead) return;
            // ---- hunger / thirst ----
            float activity = 1f + (c.Flying ? 0.5f : 0f) + (c.Exerting ? 0.5f : 0f);
            float coldFactor = IsCold ? 1.3f : 1f; // burning energy to keep warm
            Hunger = Math.Max(0f, Hunger - _species.HungerRate / 60f * activity * coldFactor * dt);
            Thirst = Math.Max(0f, Thirst - _species.ThirstRate / 60f * activity * dt);

            // ---- temperature ----
            TargetWarmth = AmbientWarmth(c);
            if (Warmth > TargetWarmth)
            {
                // cooling: resisted by the species
                float rate = 1.6f * (1f - _species.ColdResistance * 0.75f);
                Warmth = Math.Max(TargetWarmth, Warmth - rate * dt);
            }
            else
            {
                float rate = 2.5f * (MealWarmth > 0f ? 2.5f : 1f);
                Warmth = Math.Min(TargetWarmth, Warmth + rate * dt);
            }
            if (MealWarmth > 0f) MealWarmth = Math.Max(0f, MealWarmth - dt);

            // ---- damage / regen ----
            float dmg = 0f;
            if (IsStarving) { dmg += StarveDamage; LastDamage = DamageCause.Starvation; }
            if (IsDehydrated) { dmg += DehydrateDamage; LastDamage = DamageCause.Dehydration; }
            if (IsFreezing) { dmg += FreezeDamage * (1f - _species.ColdResistance * 0.5f); LastDamage = DamageCause.Cold; }
            if (dmg > 0f) Hp = Math.Max(0f, Hp - dmg * dt);
            else if (Hunger > 50f && Thirst > 50f && Warmth > 40f) Hp = Math.Min(MaxHp, Hp + HpRegen * dt);
        }

        public void Damage(float amount, DamageCause cause)
        {
            if (amount <= 0) return;
            Hp = Math.Max(0f, Hp - amount);
            LastDamage = cause;
        }

        public void Eat(float food, float water, float warmth)
        {
            Hunger = Math.Min(MaxValue, Hunger + food);
            Thirst = Math.Max(0f, Math.Min(MaxValue, Thirst + water));
            Warmth = Math.Max(0f, Math.Min(MaxValue, Warmth + warmth));
            if (food > 0) MealWarmth = 20f;
        }

        public void SpendStamina(float amount) { Stamina = Math.Max(0f, Stamina - amount); }
        public void RestoreStamina(float amount) { Stamina = Math.Min(MaxStamina, Stamina + amount); }

        public void ResetForRespawn()
        {
            Hp = MaxHp * 0.6f; Hunger = 60f; Thirst = 60f; Stamina = MaxStamina; Warmth = 70f; MealWarmth = 0f;
            LastDamage = DamageCause.None;
        }

        static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
    }
}
