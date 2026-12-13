using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.MathUtil;

namespace BirdGame.Gameplay
{
    /// <summary>Kind of a single attack (drives damage, animation, sound and particles).</summary>
    public enum AttackKind : byte { Peck = 0, Peck2 = 1, PeckFinisher = 2, TalonStrike = 3, Charged = 4, DiveStrike = 5, AbilityStrike = 6, NpcStrike = 7 }

    /// <summary>Combat numbers of one bird (player species or NPC). The balancing table is in docs/GAMEPLAY.md.</summary>
    public sealed class CombatProfile
    {
        /// <summary>Damage of a basic peck.</summary>
        public float Damage = 8f;
        /// <summary>Reach in metres measured from the body surface.</summary>
        public float Range = 1.1f;
        /// <summary>Seconds between quick attacks.</summary>
        public float Cooldown = 0.45f;
        /// <summary>Seconds of holding LMB (after the 0.25 s tap window) for a full charge.</summary>
        public float ChargeTime = 0.9f;
        public float CritChance = 0.1f;
        public float CritMultiplier = 1.6f;
        /// <summary>Knockback speed (m/s) of a basic hit.</summary>
        public float Knockback = 4f;
        /// <summary>0..0.6 fraction of incoming damage ignored.</summary>
        public float Defense = 0f;
        public float DodgeCooldown = 1.2f;
        /// <summary>Speed of the dodge hop / barrel roll (m/s).</summary>
        public float DodgeSpeed = 9f;
        /// <summary>Multiplier for the dive-speed bonus of air attacks (1 = normal).</summary>
        public float DiveBonus = 1f;
    }

    /// <summary>One attack produced by <see cref="PlayerCombat"/> (before it is resolved against targets).</summary>
    public struct AttackInfo
    {
        public AttackKind Kind;
        /// <summary>Damage before crits and defense.</summary>
        public float Damage;
        public float Range;
        /// <summary>Cosine of the half-angle of the hit cone (0.3 ≈ 145° wide cone).</summary>
        public float ArcCos;
        public float Knockback;
        public float Stun;
        public bool Airborne;
        /// <summary>0..1 charge of a charged attack.</summary>
        public float Charge;
        /// <summary>0..2 index inside the ground combo.</summary>
        public int Combo;
        public float CritChance, CritMultiplier;
    }

    public struct CombatInput
    {
        public bool AttackDown, AttackPressed, AttackReleased, DodgePressed;
        public bool Airborne;
        /// <summary>Total speed (m/s), used for the dive bonus.</summary>
        public float Speed;
        /// <summary>Downward speed (m/s, positive when diving).</summary>
        public float DiveSpeed;
        /// <summary>Movement is not possible (knocked out, menu open...).</summary>
        public bool Disabled;
    }

    public enum CombatEvent { Attack, ChargeStart, ChargeFull, Dodge, Stunned, StunEnd }

    /// <summary>
    /// Attack / charge / combo / dodge / stun / i-frame state of the local player. Pure logic (unit tested).
    /// LMB tap = quick attack (ground combo peck-peck-finisher, talon strike in the air), hold LMB = charged attack,
    /// RMB = dodge (hop on the ground, barrel roll in the air) with invulnerability frames.
    /// </summary>
    public sealed class PlayerCombat
    {
        public const float TapWindow = 0.25f;
        public const float ComboWindow = 0.9f;
        public const float DodgeDuration = 0.35f;
        public const float DodgeIFrames = 0.4f;
        public const float HitIFrames = 0.25f;

        public readonly CombatProfile Profile;
        public float AttackCooldown { get; private set; }
        public float DodgeCooldownRemaining { get; private set; }
        public float DodgeTime { get; private set; }
        public float StunTime { get; private set; }
        public float IFrames { get; private set; }
        public int ComboStep { get; private set; }
        public float ComboTimer { get; private set; }
        public bool Holding { get; private set; }
        public float HoldTime { get; private set; }
        /// <summary>Seconds since the last attack (for the animation).</summary>
        public float SinceAttack { get; private set; }
        public AttackKind LastAttack { get; private set; }
        public int Attacks { get; private set; }
        public readonly List<CombatEvent> Events = new List<CombatEvent>();
        bool _chargeFullSent;

        public PlayerCombat(CombatProfile profile) { Profile = profile ?? new CombatProfile(); SinceAttack = 99f; }

        public bool Charging { get { return Holding && HoldTime > TapWindow; } }
        public float Charge01 { get { return Charging ? MathX.Clamp01((HoldTime - TapWindow) / Math.Max(0.05f, Profile.ChargeTime)) : 0f; } }
        public bool Dodging { get { return DodgeTime > 0f; } }
        public bool Stunned { get { return StunTime > 0f; } }
        public bool Invulnerable { get { return IFrames > 0f; } }
        public float AttackCooldownFraction { get { return Profile.Cooldown <= 0 ? 1f : 1f - MathX.Clamp01(AttackCooldown / Profile.Cooldown); } }
        public float DodgeCooldownFraction { get { return Profile.DodgeCooldown <= 0 ? 1f : 1f - MathX.Clamp01(DodgeCooldownRemaining / Profile.DodgeCooldown); } }

        /// <summary>Advances timers and turns input into at most one attack. Returns true when an attack was released.</summary>
        public bool Update(float dt, CombatInput input, out AttackInfo attack)
        {
            Events.Clear();
            attack = default(AttackInfo);
            SinceAttack += dt;
            if (AttackCooldown > 0) AttackCooldown = Math.Max(0, AttackCooldown - dt);
            if (DodgeCooldownRemaining > 0) DodgeCooldownRemaining = Math.Max(0, DodgeCooldownRemaining - dt);
            if (DodgeTime > 0) DodgeTime = Math.Max(0, DodgeTime - dt);
            if (IFrames > 0) IFrames = Math.Max(0, IFrames - dt);
            if (ComboTimer > 0) { ComboTimer -= dt; if (ComboTimer <= 0) { ComboTimer = 0; ComboStep = 0; } }
            if (StunTime > 0)
            {
                StunTime = Math.Max(0, StunTime - dt);
                if (StunTime <= 0) Events.Add(CombatEvent.StunEnd);
            }
            if (Stunned || input.Disabled) { Holding = false; HoldTime = 0; return false; }

            if (input.DodgePressed && DodgeCooldownRemaining <= 0 && !Holding)
            {
                DodgeTime = DodgeDuration;
                IFrames = Math.Max(IFrames, DodgeIFrames);
                DodgeCooldownRemaining = Profile.DodgeCooldown;
                Events.Add(CombatEvent.Dodge);
                return false;
            }

            if (input.AttackPressed && !Holding) { Holding = true; HoldTime = 0; _chargeFullSent = false; }
            if (Holding)
            {
                float before = HoldTime;
                if (input.AttackDown) HoldTime += dt;
                if (before <= TapWindow && HoldTime > TapWindow) Events.Add(CombatEvent.ChargeStart);
                if (Charging && Charge01 >= 1f && !_chargeFullSent) { _chargeFullSent = true; Events.Add(CombatEvent.ChargeFull); }
                bool released = input.AttackReleased || !input.AttackDown;
                if (released)
                {
                    bool charged = Charging && Charge01 >= 0.25f;
                    float charge = Charge01;
                    Holding = false; HoldTime = 0;
                    if (charged) { attack = BuildCharged(input, charge); Fire(attack); return true; }
                    if (AttackCooldown <= 0) { attack = BuildQuick(input); Fire(attack); return true; }
                }
            }
            return false;
        }

        void Fire(AttackInfo a)
        {
            LastAttack = a.Kind;
            SinceAttack = 0;
            Attacks++;
            AttackCooldown = a.Kind == AttackKind.Charged ? Profile.Cooldown * 1.6f : a.Kind == AttackKind.PeckFinisher ? Profile.Cooldown * 1.4f : Profile.Cooldown;
            Events.Add(CombatEvent.Attack);
        }

        AttackInfo BuildQuick(CombatInput input)
        {
            var a = Base(input);
            if (input.Airborne)
            {
                float bonus = DiveMultiplier(input.Speed, input.DiveSpeed, Profile.DiveBonus);
                a.Kind = bonus > 1.25f ? AttackKind.DiveStrike : AttackKind.TalonStrike;
                a.Damage *= 1.2f * bonus;
                a.Range += 0.6f;
                a.Knockback *= 1.2f * Math.Min(bonus, 1.8f);
                a.Stun = bonus > 1.6f ? 0.5f : 0f;
                ComboStep = 0; ComboTimer = 0;
                return a;
            }
            int step = ComboTimer > 0 ? (ComboStep + 1) % 3 : 0;
            ComboStep = step;
            ComboTimer = ComboWindow;
            a.Combo = step;
            if (step == 0) a.Kind = AttackKind.Peck;
            else if (step == 1) { a.Kind = AttackKind.Peck2; a.Damage *= 1.15f; }
            else { a.Kind = AttackKind.PeckFinisher; a.Damage *= 1.6f; a.Knockback *= 1.8f; a.Stun = 0.6f; }
            return a;
        }

        AttackInfo BuildCharged(CombatInput input, float charge)
        {
            var a = Base(input);
            a.Kind = AttackKind.Charged;
            a.Charge = charge;
            float bonus = input.Airborne ? DiveMultiplier(input.Speed, input.DiveSpeed, Profile.DiveBonus) : 1f;
            a.Damage *= (1f + 1.5f * charge) * bonus;
            a.Range += 0.4f * charge + (input.Airborne ? 0.6f : 0f);
            a.Knockback *= 1.5f + 1.5f * charge;
            a.Stun = 0.4f + 0.9f * charge;
            a.ArcCos = 0.1f;
            ComboStep = 0; ComboTimer = 0;
            return a;
        }

        AttackInfo Base(CombatInput input)
        {
            return new AttackInfo
            {
                Damage = Profile.Damage, Range = Profile.Range, ArcCos = 0.3f, Knockback = Profile.Knockback,
                Airborne = input.Airborne, CritChance = Profile.CritChance, CritMultiplier = Profile.CritMultiplier,
            };
        }

        /// <summary>Air attack bonus: 1 at cruise speed, up to 2.5× in a fast dive.</summary>
        public static float DiveMultiplier(float speed, float diveSpeed, float diveBonus)
        {
            float s = Math.Max(0f, speed - 14f) / 22f + Math.Max(0f, diveSpeed - 4f) / 30f;
            return 1f + MathX.Clamp(s * diveBonus, 0f, 1.5f);
        }

        /// <summary>Called when this bird is hit. Returns false if the hit was ignored (i-frames).</summary>
        public bool OnHit(float stun)
        {
            if (Invulnerable) return false;
            IFrames = HitIFrames;
            if (stun > 0 && stun > StunTime) { if (!Stunned) Events.Add(CombatEvent.Stunned); StunTime = stun; Holding = false; HoldTime = 0; }
            return true;
        }

        /// <summary>Starts an attack that comes from an ability (Stoop Strike, Beak Bash...).</summary>
        public void ForceAttack(AttackKind kind) { LastAttack = kind; SinceAttack = 0; Attacks++; }

        public void Reset()
        {
            AttackCooldown = 0; DodgeCooldownRemaining = 0; DodgeTime = 0; StunTime = 0; IFrames = 0;
            ComboStep = 0; ComboTimer = 0; Holding = false; HoldTime = 0; SinceAttack = 99f;
        }

        /// <summary>Grants invulnerability (respawn protection, Silent Swoop...).</summary>
        public void GrantIFrames(float seconds) { IFrames = Math.Max(IFrames, seconds); }
    }

    /// <summary>A potential target of an attack.</summary>
    public struct CombatTarget
    {
        /// <summary>Player id (players) or NPC index (NPCs).</summary>
        public int Id;
        public bool IsPlayer;
        public Vector3 Position;
        public float Radius;
        public float Defense;
        public bool Invulnerable;
    }

    /// <summary>Resolved hit (server-authoritative in multiplayer).</summary>
    public struct HitResult
    {
        public int TargetId;
        public bool TargetIsPlayer;
        /// <summary>Attacker player id, or -1 - npcIndex for NPC attackers.</summary>
        public int AttackerId;
        public AttackKind Kind;
        public float Damage;
        public bool Crit;
        public Vector3 Knockback;
        public float Stun;
        public Vector3 Position;
        /// <summary>The target dropped to 0 HP (knocked out — no gore, it recovers and flies away).</summary>
        public bool KnockedOut;
    }

    public static class CombatMath
    {
        /// <summary>True if the target is inside the attack cone (sphere-vs-cone test, ±2 m vertically for ground attacks).</summary>
        public static bool InReach(Vector3 attackerPos, Vector3 forward, float attackerRadius, AttackInfo a, Vector3 targetPos, float targetRadius)
        {
            Vector3 to = targetPos - attackerPos;
            float dist = to.Length();
            float reach = attackerRadius + targetRadius + a.Range;
            if (dist > reach) return false;
            if (dist < attackerRadius + targetRadius + 0.15f) return true; // overlapping
            if (!a.Airborne && Math.Abs(to.Y) > 1.2f + targetRadius) return false;
            Vector3 f = forward;
            if (!a.Airborne) { f.Y = 0; to.Y = 0; }
            f = MathX.SafeNormalize(f, Vector3.UnitZ);
            Vector3 dir = MathX.SafeNormalize(to, f);
            return Vector3.Dot(f, dir) >= a.ArcCos;
        }

        /// <summary>Final damage: crit roll (roll01 &lt; chance), then defense. Never below 1.</summary>
        public static float Damage(AttackInfo a, float defense, float roll01, out bool crit)
        {
            crit = roll01 < a.CritChance;
            float d = a.Damage * (crit ? a.CritMultiplier : 1f);
            d *= 1f - MathX.Clamp(defense, 0f, 0.6f);
            return Math.Max(1f, d);
        }

        /// <summary>Knockback velocity pushed away from the attacker, with a small upward component.</summary>
        public static Vector3 KnockbackVector(Vector3 attackerPos, Vector3 targetPos, float strength)
        {
            Vector3 d = targetPos - attackerPos; d.Y = 0;
            d = MathX.SafeNormalize(d, Vector3.UnitZ);
            return d * strength + Vector3.UnitY * (strength * 0.35f);
        }

        /// <summary>Resolves one attack against a list of targets (each target is hit at most once). Charged/finisher attacks hit up to 3 targets, others 1 (the closest).</summary>
        public static void Resolve(int attackerId, Vector3 pos, Vector3 forward, float radius, AttackInfo a, IList<CombatTarget> targets, Rng rng, List<HitResult> output)
        {
            int maxTargets = a.Kind == AttackKind.Charged || a.Kind == AttackKind.PeckFinisher || a.Kind == AttackKind.AbilityStrike ? 3 : 1;
            var cand = new List<KeyValuePair<float, int>>();
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t.IsPlayer && t.Id == attackerId) continue;
                if (!InReach(pos, forward, radius, a, t.Position, t.Radius)) continue;
                cand.Add(new KeyValuePair<float, int>(Vector3.DistanceSquared(pos, t.Position), i));
            }
            cand.Sort((x, y) => x.Key.CompareTo(y.Key));
            for (int k = 0; k < cand.Count && k < maxTargets; k++)
            {
                var t = targets[cand[k].Value];
                if (t.Invulnerable) continue;
                bool crit;
                float dmg = Damage(a, t.Defense, rng.NextFloat(), out crit);
                output.Add(new HitResult
                {
                    TargetId = t.Id, TargetIsPlayer = t.IsPlayer, AttackerId = attackerId, Kind = a.Kind, Damage = dmg, Crit = crit,
                    Knockback = KnockbackVector(pos, t.Position, a.Knockback * (crit ? 1.25f : 1f)),
                    Stun = a.Stun + (crit ? 0.3f : 0f), Position = t.Position + Vector3.UnitY * t.Radius,
                });
            }
        }
    }

    /// <summary>Floating damage number (drawn by the HUD when Interface.ShowDamageNumbers is on).</summary>
    public sealed class DamageNumber
    {
        public Vector3 Position;
        public float Value;
        public bool Crit, OnPlayer;
        public float Age;
        public const float Life = 1.1f;
    }
}
