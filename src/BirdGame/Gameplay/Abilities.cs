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
        };

        static AbilityDef()
        {
            foreach (var d in _defs.Values)
            {
                d.Sound = "sfx/ability_" + d.Id;
                d.Icon = "textures/ui/abilities/" + d.Id + ".png";
            }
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
