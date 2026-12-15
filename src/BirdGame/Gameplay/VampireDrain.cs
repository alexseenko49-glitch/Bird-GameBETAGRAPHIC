using System;

namespace BirdGame.Gameplay
{
    /// <summary>
    /// Hummingbird's second ability (E): latch onto an enemy within <see cref="Range"/> m and drain
    /// <c>Def.Power</c> HP per second (≈15) for <c>Def.Duration</c> s (5), healing the hummingbird by the same amount.
    /// Pure logic: the caller finds the target, keeps the bird attached and applies the returned damage.
    /// </summary>
    public sealed class VampireDrain
    {
        public const float Range = 3.2f;
        public const float TickInterval = 0.25f;
        public readonly AbilityState Ability = new AbilityState(AbilityKind.VampireDrain);
        public int TargetId = NoTarget;
        public bool TargetIsPlayer;
        public const int NoTarget = int.MinValue;
        float _tick;

        public bool Active { get { return Ability.IsActive && TargetId != NoTarget; } }
        public float DamagePerTick { get { return Ability.Def.Power * TickInterval; } }

        public bool TryStart(int targetId, bool targetIsPlayer)
        {
            if (Active || Ability.TryActivate(true) != AbilityResult.Activated) return false;
            TargetId = targetId; TargetIsPlayer = targetIsPlayer; _tick = 0f;
            return true;
        }

        public void Stop() { Ability.EndEffect(); TargetId = NoTarget; }

        /// <summary>Advances the timers; returns how many damage ticks are due this frame (each = <see cref="DamagePerTick"/>).</summary>
        public int Update(float dt)
        {
            bool was = Active;
            Ability.Update(dt);
            if (!was) return 0;
            int n = 0;
            _tick += dt;
            while (_tick >= TickInterval) { _tick -= TickInterval; n++; }
            if (!Ability.IsActive) TargetId = NoTarget;
            return n;
        }

        public void Reset() { Ability.EndEffect(); Ability.ResetCooldown(); TargetId = NoTarget; _tick = 0f; }
    }
}
