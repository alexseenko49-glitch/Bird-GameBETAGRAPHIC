using System;
using System.Collections.Generic;

namespace BirdGame.Gameplay
{
    /// <summary>Balancing numbers of an active ability (see docs/GAMEPLAY.md).</summary>
    public sealed class AbilityDef
    {
        public AbilityKind Kind;
        /// <summary>Seconds between uses (counted from activation).</summary>
        public float Cooldown;
        /// <summary>Seconds the effect lasts (0 = instant).</summary>
        public float Duration;
        /// <summary>Generic strength value (speed, multiplier, radius... per ability).</summary>
        public float Power;
        public bool RequiresAir;
        public bool RequiresGround;
        public string Sound;
        public string Icon;

        public string Id { get { return BirdSpecies.Snake(Kind.ToString()); } }

        static readonly Dictionary<AbilityKind, AbilityDef> _defs = new Dictionary<AbilityKind, AbilityDef>
        {
            // Power = attraction radius (m)
            { AbilityKind.EchoCall, new AbilityDef { Kind = AbilityKind.EchoCall, Cooldown = 25f, Duration = 8f, Power = 45f } },
            // Power = burst speed added (m/s)
            { AbilityKind.QuickDash, new AbilityDef { Kind = AbilityKind.QuickDash, Cooldown = 6f, Duration = 0.35f, Power = 22f } },
            // Power = dive speed (m/s); pull-up gives a speed boost for 3 s
            { AbilityKind.SkyDive, new AbilityDef { Kind = AbilityKind.SkyDive, Cooldown = 12f, Duration = 4f, Power = 42f, RequiresAir = true } },
            // Power = how noticeable the raven is (0.25 = NPCs notice it at 25 % distance)
            { AbilityKind.ShadowFlight, new AbilityDef { Kind = AbilityKind.ShadowFlight, Cooldown = 30f, Duration = 8f, Power = 0.25f } },
            // Power = run speed multiplier
            { AbilityKind.PowerSprint, new AbilityDef { Kind = AbilityKind.PowerSprint, Cooldown = 15f, Duration = 5f, Power = 1.7f, RequiresGround = true } },
            // Power = fraction of speed kept after the brake
            { AbilityKind.AirBrake, new AbilityDef { Kind = AbilityKind.AirBrake, Cooldown = 5f, Duration = 0.6f, Power = 0.1f, RequiresAir = true } },
            // Power = stoop speed (m/s); the first hit during the stoop deals 2.5x damage and stuns
            { AbilityKind.StoopStrike, new AbilityDef { Kind = AbilityKind.StoopStrike, Cooldown = 14f, Duration = 3f, Power = 50f, RequiresAir = true } },
            // Power = how noticeable the owl is; the first attack out of the swoop is a guaranteed critical hit
            { AbilityKind.SilentSwoop, new AbilityDef { Kind = AbilityKind.SilentSwoop, Cooldown = 22f, Duration = 6f, Power = 0.15f } },
            // Power = slide speed (m/s); birds hit by the slide are knocked back (damage = 1.2x base)
            { AbilityKind.BellySlide, new AbilityDef { Kind = AbilityKind.BellySlide, Cooldown = 10f, Duration = 4f, Power = 11f, RequiresGround = true } },
            // Power = damage multiplier of the bash (cone, 1.5 s stun)
            { AbilityKind.BeakBash, new AbilityDef { Kind = AbilityKind.BeakBash, Cooldown = 9f, Duration = 0.4f, Power = 3f } },
            // 0.3: hummingbird (second ability, E): latch onto an enemy and drain Power HP per second for Duration seconds
            { AbilityKind.VampireDrain, new AbilityDef { Kind = AbilityKind.VampireDrain, Cooldown = 18f, Duration = 5f, Power = 15f } },
            // 0.3: phoenix: a ring of fire around the bird (Power x base damage, 360 degrees, Range m)
            { AbilityKind.FireNova, new AbilityDef { Kind = AbilityKind.FireNova, Cooldown = 14f, Duration = 0.6f, Power = 2.2f } },
        };

        static AbilityDef()
        {
            foreach (var d in _defs.Values)
            {
                d.Sound = "sfx/ability_" + d.Id;
                d.Icon = "textures/ui/abilities/" + d.Id + ".png";
            }
            _defs[AbilityKind.VampireDrain].Sound = "sfx/ability_quick_dash";
            _defs[AbilityKind.FireNova].Sound = "sfx/ability_stoop_strike";
        }

        public static AbilityDef Get(AbilityKind k) { return _defs[k]; }
        public static IEnumerable<AbilityDef> All { get { return _defs.Values; } }
    }

    public enum AbilityResult { Activated, OnCooldown, NeedsAir, NeedsGround }

    /// <summary>Runtime state of the player's active ability: cooldown + active timer. Pure logic (unit tested).</summary>
    public sealed class AbilityState
    {
        public readonly AbilityDef Def;
        /// <summary>Seconds until the ability can be used again (0 = ready).</summary>
        public float CooldownRemaining { get; private set; }
        /// <summary>Seconds left of the active effect (0 = inactive).</summary>
        public float ActiveRemaining { get; private set; }
        public int TimesUsed { get; private set; }
        /// <summary>Set for one Update when the cooldown finishes (for the "ready" sound).</summary>
        public bool JustBecameReady { get; private set; }

        public AbilityState(AbilityKind kind) { Def = AbilityDef.Get(kind); }

        public bool IsReady { get { return CooldownRemaining <= 0f; } }
        public bool IsActive { get { return ActiveRemaining > 0f; } }
        /// <summary>0 = just used, 1 = ready.</summary>
        public float CooldownFraction { get { return Def.Cooldown <= 0 ? 1f : 1f - CooldownRemaining / Def.Cooldown; } }

        public AbilityResult TryActivate(bool airborne)
        {
            if (!IsReady) return AbilityResult.OnCooldown;
            if (Def.RequiresAir && !airborne) return AbilityResult.NeedsAir;
            if (Def.RequiresGround && airborne) return AbilityResult.NeedsGround;
            CooldownRemaining = Def.Cooldown;
            ActiveRemaining = Def.Duration;
            TimesUsed++;
            return AbilityResult.Activated;
        }

        /// <summary>Ends the active effect early (e.g. Sky Dive pull-up).</summary>
        public void EndEffect() { ActiveRemaining = 0f; }

        public void Update(float dt)
        {
            JustBecameReady = false;
            if (ActiveRemaining > 0f) ActiveRemaining = Math.Max(0f, ActiveRemaining - dt);
            if (CooldownRemaining > 0f)
            {
                CooldownRemaining = Math.Max(0f, CooldownRemaining - dt);
                if (CooldownRemaining <= 0f) JustBecameReady = true;
            }
        }

        public void ResetCooldown() { CooldownRemaining = 0f; ActiveRemaining = 0f; }
    }
}
