using System;
using System.Numerics;
using BirdEngine.Audio;
using BirdEngine.Graphics;
using BirdGame.Gameplay;

namespace BirdGame.Scenes
{
    /// <summary>Hummingbird's Vampire Drain (E): latch onto the nearest enemy, drain ~15 HP/s for 5 s, heal by the same amount.</summary>
    public sealed partial class GameScene
    {
        VampireDrain _drain;
        float _drainFx;

        bool HasDrain { get { return _species.SecondAbility == AbilityKind.VampireDrain; } }

        /// <summary>E pressed: start draining the nearest enemy in range. False if nothing to drain (E then does its normal job).</summary>
        bool TryStartDrain()
        {
            if (!HasDrain || _player.Stats.IsDead || MatchFrozen || (InMatch && Multiplayer && !MeInRound)) return false;
            if (_drain == null) _drain = new VampireDrain();
            if (!_drain.Ability.IsReady || _drain.Active) return false;
            int id; bool isPlayer;
            if (!FindDrainTarget(out id, out isPlayer)) return false;
            if (!_drain.TryStart(id, isPlayer)) return false;
            Sfx(_drain.Ability.Def.Sound, 1f, 1.3f);
            Engine.Renderer.Particles.Burst(ParticlePreset.Feathers, _player.Position, Vector3.UnitY, 4, null);
            _ach.Add("abilities_used", 1);
            return true;
        }

        bool FindDrainTarget(out int id, out bool isPlayer)
        {
            id = VampireDrain.NoTarget; isPlayer = false;
            float best = VampireDrain.Range * VampireDrain.Range;
            var p = _player.Position;
            if (InMatch)
            {
                if (LocalNpcMatch)
                {
                    foreach (var f in _arena.Fighters)
                        if (f.Team != _meF.Team && f.Alive) { float d = Vector3.DistanceSquared(f.Body.Position, p); if (d < best) { best = d; id = f.Id; isPlayer = true; } }
                    return id != VampireDrain.NoTarget;
                }
                foreach (var rp in RemotePlayers())
                    if (TeamOfId(rp.Info.Id) != MyTeam && rp.Latest.Hp > 0) { float d = Vector3.DistanceSquared(rp.Latest.Position, p); if (d < best) { best = d; id = rp.Info.Id; isPlayer = true; } }
                return id != VampireDrain.NoTarget;
            }
            foreach (var b in _npcs.Birds)
                if (!b.KnockedOut && NpcVisibleNet(b.Index)) { float d = Vector3.DistanceSquared(b.Position, p); if (d < best) { best = d; id = b.Index; isPlayer = false; } }
            if (NetPvp)
                foreach (var rp in RemotePlayers())
                    if (rp.Latest.Hp > 0) { float d = Vector3.DistanceSquared(rp.Latest.Position, p); if (d < best) { best = d; id = rp.Info.Id; isPlayer = true; } }
            return id != VampireDrain.NoTarget;
        }

        bool DrainTargetPos(out Vector3 pos, out float radius)
        {
            pos = Vector3.Zero; radius = 0.3f;
            int id = _drain.TargetId;
            if (!_drain.TargetIsPlayer)
            {
                if (id < 0 || id >= _npcs.Birds.Count || _npcs.Birds[id].KnockedOut) return false;
                pos = _npcs.Birds[id].Position; radius = _npcs.Birds[id].Def.Radius; return true;
            }
            if (LocalNpcMatch)
            {
                var f = _arena.Get(id);
                if (f == null || !f.Alive) return false;
                pos = f.Body.Position; radius = f.Species.Radius; return true;
            }
            foreach (var rp in RemotePlayers())
                if (rp.Info.Id == id)
                {
                    var st = rp.Sample(NetNow);
                    if (st.Hp <= 0) return false;
                    pos = st.Position; radius = BirdSpecies.Get(rp.Info.Bird).Radius; return true;
                }
            return false;
        }

        /// <summary>Every frame (after the player's own movement): keep the hummingbird attached, apply damage ticks, heal.</summary>
        void UpdateDrain(float dt)
        {
            if (!HasDrain) return;
            if (_drain == null) _drain = new VampireDrain();
            if (InMatch && Engine.Input.ActionPressed("Interact") && _overlay == Overlay.None) TryStartDrain(); // matches skip HandleInteraction
            bool was = _drain.Active;
            int ticks = _drain.Update(dt);
            if (!was) return;
            Vector3 tp; float tr;
            if (_player.Stats.IsDead || _combat.Stunned || !DrainTargetPos(out tp, out tr) || (InMatch && !MatchFight)) { _drain.Stop(); return; }
            // latched: hover at the target's shoulder, facing it
            var off = tp - _player.Position; off.Y = 0;
            float yaw = off.LengthSquared() > 1e-4f ? (float)Math.Atan2(off.X, off.Z) : _player.Yaw;
            var dir = new Vector3((float)Math.Sin(yaw), 0, (float)Math.Cos(yaw));
            _player.Teleport(tp - dir * (tr + _species.Radius * 0.6f) + Vector3.UnitY * (tr * 0.9f + 0.1f), yaw);
            for (int i = 0; i < ticks; i++)
            {
                // damage goes through the normal hit path (server-authoritative in multiplayer); defense is pre-compensated (~15 HP/s)
                var a = new AttackInfo
                {
                    Kind = AttackKind.AbilityStrike, Damage = _drain.DamagePerTick / 0.9f, Range = 0.6f, ArcCos = -1f, Knockback = 0f, Stun = 0f,
                    Airborne = true, CritChance = 0f, CritMultiplier = 1f,
                };
                RouteAttack(a, tp + Vector3.UnitY * tr, dir, true);
                var st = _player.Stats;
                st.Hp = Math.Min(st.MaxHp, st.Hp + _drain.DamagePerTick); // vampire: heal what was drained
            }
            _drainFx -= dt;
            if (_drainFx <= 0f)
            {
                _drainFx = 0.2f;
                Engine.Renderer.Particles.Burst(ParticlePreset.Sparkle, tp + Vector3.UnitY * tr, (_player.Position - tp) * 2f, 3, new Vector4(0.95f, 0.15f, 0.2f, 1f));
            }
        }

        // ================= Phoenix =================
        float _phoenixFx;

        /// <summary>Fire Nova: a ring of fire hits every enemy within 4.5 m.</summary>
        void FireNova()
        {
            var d = AbilityDef.Get(AbilityKind.FireNova);
            var c = _species.Combat;
            var a = new AttackInfo
            {
                Kind = AttackKind.AbilityStrike, Damage = c.Damage * d.Power, Range = 4.5f, ArcCos = -1f, Knockback = 10f, Stun = 0.8f,
                Airborne = _player.Airborne, CritChance = c.CritChance, CritMultiplier = c.CritMultiplier,
            };
            var p = _player.Position + Vector3.UnitY * (_player.BodyHeight * 0.5f);
            var parts = Engine.Renderer.Particles;
            for (int i = 0; i < 12; i++)
            {
                float ang = i * 0.5236f;
                parts.Burst(ParticlePreset.HitSpark, p, new Vector3((float)Math.Sin(ang), 0.2f, (float)Math.Cos(ang)) * 6f, 4, new Vector4(1f, 0.45f + 0.04f * (i % 4), 0.08f, 1f));
            }
            parts.Burst(ParticlePreset.ChargeGlow, p, Vector3.UnitY, 0, new Vector4(1f, 0.55f, 0.1f, 1f));
            _shake = Math.Max(_shake, 0.35f);
            PerformAttack(a);
        }

        /// <summary>Phoenix passive (Fireborn): immune to cold (stats) and slowly heals (1.5 HP/s); embers trail behind it.</summary>
        void UpdatePhoenix(float dt)
        {
            if (_species.Passive != PassiveKind.Fireborn || _player.Stats.IsDead) return;
            var st = _player.Stats;
            if (st.Hp < st.MaxHp) st.Hp = Math.Min(st.MaxHp, st.Hp + 1.5f * dt);
            _phoenixFx -= dt;
            if (_phoenixFx <= 0f)
            {
                _phoenixFx = 0.12f;
                Engine.Renderer.Particles.Burst(ParticlePreset.Sparkle, _player.Position + Vector3.UnitY * 0.4f, -_player.Velocity * 0.15f + Vector3.UnitY * 0.5f, 2, new Vector4(1f, 0.5f + Rand(0f, 0.3f), 0.1f, 1f));
            }
        }
    }
}