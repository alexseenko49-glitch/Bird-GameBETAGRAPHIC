using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.MathUtil;

namespace BirdGame.Gameplay
{
    /// <summary>
    /// One participant of a 5x5 Ranked / Duel match: the local player (Brain == null) or an NPC fighter (Brain != null).
    /// Every fighter flies, walks and fights with the same <see cref="PlayerController"/> and <see cref="PlayerCombat"/> as the player.
    /// </summary>
    public sealed class Fighter
    {
        /// <summary>Local match: 0 = the player, 1.. = NPC fighters. Used as HitResult.TargetId / AttackerId (TargetIsPlayer = true).</summary>
        public int Id;
        /// <summary>0 = blue, 1 = red.</summary>
        public int Team;
        public string Name;
        public BirdSpecies Species;
        public PlayerController Body;
        public PlayerCombat Combat;
        public ArenaBrain Brain;
        public Vector3 SpawnPos;
        public float SpawnYaw;
        /// <summary>Bot damage scale (weaker bots at low Elo).</summary>
        public float DamageMul = 1f;
        public int Knockouts;
        public float DamageDealt;
        // visuals (bots)
        public float AttackAnim, HurtFlash, DodgeDir = 1f;
        /// <summary>Silent Swoop: the next attack is a critical hit. Stoop/slide hit timers.</summary>
        public bool SwoopCrit;
        public float StoopCheck, SlideHitTimer;
        /// <summary>Hummingbird NPCs: Vampire Drain (second ability). Null for other birds.</summary>
        public VampireDrain Drain;
        public byte AttackSeq;

        public bool Alive { get { return Body.Stats.Hp > 0f; } }
        public bool IsBot { get { return Brain != null; } }
        public float Hp01 { get { return MathX.Clamp01(Body.Stats.Hp / Math.Max(1f, Body.Stats.MaxHp)); } }
        public Vector3 Center { get { return Body.Position + Vector3.UnitY * (Body.BodyHeight * 0.5f); } }
    }

    /// <summary>Dimensions of the match arena. The only place for these numbers (scene, server and bots read them from here).</summary>
    public static class ArenaRules
    {
        public static float Radius(MatchMode m) { return m == MatchMode.Duel ? 58f : 80f; }
        /// <summary>Highest allowed height above the arena centre.</summary>
        public static float Ceiling(MatchMode m) { return m == MatchMode.Duel ? 30f : 40f; }
        /// <summary>Distance of a team's start line from the centre: grows less than the radius, so the first contact stays quick.</summary>
        public static float SpawnSide(MatchMode m) { return m == MatchMode.Duel ? 13f : 19f; }
        /// <summary>Tall grass is removed inside this radius (birds were hidden in it); the rim stays natural.</summary>
        public static float ClearRadius(MatchMode m) { return Radius(m) * 0.7f; }
    }

    /// <summary>
    /// NPC fighter AI. It produces the same inputs a player would (movement relative to a virtual camera, fly / descend / sprint,
    /// LMB tap or hold, RMB dodge). <see cref="Skill"/> (0.1..1, from the player's Elo) sets reaction time, aim, how often it
    /// dodges and charges, and whether it chases birds into the air.
    /// </summary>
    public sealed class ArenaBrain
    {
        public float Skill;
        readonly Rng _rng;
        int _target = -1;
        float _retarget, _react, _hold, _strafePhase, _strafeDir = 1f, _dodgeRoll, _aimError, _aimTimer, _chaseAir;
        // air attack runs: take off, climb above the target, then dive onto it
        float _airPlan = -1f, _runTime, _runAlt, _abilityThink;
        bool _attackRun;
        int _runAttacks;
        public bool AttackRun { get { return _attackRun; } }
        /// <summary>Set by Think: the fighter id this hummingbird wants to latch onto (Vampire Drain); -1 = none.</summary>
        public int WantsDrain = -1;
        bool _holding, _wasInRange;
        int _seenCharge = -1;
        // long ways are flown, and not in a straight line: every bot has its own side and cruising height
        float _transit, _flank, _flankTimer, _cruise = 6f;

        public ArenaBrain(float skill, int seed) { Skill = MathX.Clamp(skill, 0.05f, 1f); _rng = new Rng(seed); _strafePhase = _rng.Range(0f, 6.28f); }

        public int TargetId { get { return _target; } }

        /// <summary>Damage scale of an NPC fighter with this skill: 0.7x (Novice bots) .. 1.15x (Elite bots).</summary>
        public static float DamageMulFor(float skill) { return 0.7f + 0.45f * MathX.Clamp01(skill); }

        float Lerp(float a, float b) { return a + (b - a) * Skill; }

        public void Think(float dt, Fighter me, IList<Fighter> all, Vector3 arenaCenter, float arenaRadius, out PlayerInput pin, out CombatInput cin)
        {
            var body = me.Body;
            WantsDrain = -1;
            pin = new PlayerInput { CameraYaw = body.Yaw };
            cin = new CombatInput
            {
                Airborne = body.Airborne,
                Speed = body.Airborne ? body.Velocity.Length() : body.HorizontalSpeed,
                DiveSpeed = Math.Max(0f, -body.Velocity.Y),
                Disabled = !me.Alive,
            };
            if (!me.Alive) return;

            // ---- target: the closest enemy, weak ones preferred; re-evaluated every ~1 s ----
            _retarget -= dt;
            Fighter t = Find(all, _target);
            if (t == null || !t.Alive || t.Team == me.Team || _retarget <= 0f)
            {
                _retarget = _rng.Range(0.8f, 1.6f);
                float best = float.MaxValue; Fighter bt = null;
                foreach (var f in all)
                {
                    if (f.Team == me.Team || !f.Alive) continue;
                    float score = Vector3.Distance(f.Body.Position, body.Position) + f.Hp01 * 6f * Skill + (f.Id == _target ? -3f : 0f) + _rng.Range(0f, 2f);
                    if (score < best) { best = score; bt = f; }
                }
                t = bt;
                _target = t != null ? t.Id : -1;
            }
            if (t == null) { ReleaseHold(ref cin); return; }

            Vector3 to = t.Body.Position - body.Position;
            float flat = new Vector2(to.X, to.Z).Length();
            float dist = to.Length();
            float reach = me.Species.Radius + t.Species.Radius + me.Combat.Profile.Range + (body.Airborne ? 0.6f : 0f);

            // aim: a small wobbling error that shrinks with skill
            _aimTimer -= dt;
            if (_aimTimer <= 0f) { _aimTimer = _rng.Range(0.3f, 0.8f); _aimError = _rng.Range(-1f, 1f) * Lerp(0.45f, 0.03f); }
            float yawTo = (float)Math.Atan2(to.X, to.Z) + (flat > reach ? _aimError * 0.4f : _aimError);
            _flankTimer -= dt;
            if (_flankTimer <= 0f) { _flankTimer = _rng.Range(4f, 8f); _flank = _rng.Range(-0.75f, 0.75f); _cruise = _rng.Range(5f, 13f); }
            // approach from the side; the detour fades out near the target
            pin.CameraYaw = yawTo + _flank * MathX.Clamp01((flat - 10f) / 22f);

            // stay inside the arena
            Vector3 fromC = body.Position - arenaCenter; fromC.Y = 0;
            if (fromC.Length() > arenaRadius * 0.92f)
            {
                pin.CameraYaw = (float)Math.Atan2(-fromC.X, -fromC.Z);
                pin.Move = new Vector2(0, 1);
                pin.SprintHeld = body.Stats.Stamina > 30f;
                return;
            }

            bool targetHigh = t.Body.Airborne && t.Body.Position.Y - body.Position.Y > 2.5f;
            if (!body.Airborne)
            {
                // ---- on the ground ----
                if (targetHigh && me.Species.CanFly && Skill > 0.25f && body.Stats.Stamina > 35f)
                {
                    _chaseAir += dt;
                    if (_chaseAir > Lerp(2.5f, 0.4f)) { pin.FlyPressed = true; pin.FlyHeld = true; _chaseAir = 0f; }
                }
                else _chaseAir = 0f;
                if (_attackRun) { _runTime += dt; if (_runTime > 1f) _attackRun = false; } // landed (or never got up)
                // now and then take off for an attack run from the air (more often for better bots)
                if (me.Species.CanFly && !targetHigh)
                {
                    if (_airPlan < 0f) _airPlan = _rng.Range(Lerp(6f, 3f), Lerp(12f, 7f));
                    _airPlan -= dt;
                    if (_airPlan <= 0f)
                    {
                        _airPlan = _rng.Range(Lerp(9f, 5f), Lerp(15f, 9f));
                        if (body.Stats.Stamina > 55f && flat > 4f && flat < 45f && _rng.Chance(Lerp(0.45f, 0.85f)))
                        {
                            pin.FlyPressed = true; pin.FlyHeld = true;
                            _attackRun = true; _runTime = 0f; _runAlt = _rng.Range(6f, 11f); _runAttacks = me.Combat.Attacks;
                        }
                    }
                }
                // a long way to go: fly there
                _transit = flat > 24f && me.Species.CanFly && body.Stats.Stamina > 45f && !_attackRun ? _transit + dt : 0f;
                if (_transit > Lerp(1.2f, 0.3f)) { pin.FlyPressed = true; pin.FlyHeld = true; _transit = 0f; }
                if (flat > reach * 0.85f)
                {
                    pin.Move = new Vector2(0, 1);
                    pin.SprintHeld = flat > 6f && body.Stats.Stamina > 40f;
                }
                else if (Skill > 0.35f)
                {
                    // circle the target a little instead of standing still
                    _strafePhase += dt * Lerp(0.6f, 1.6f);
                    if (_rng.Chance(dt * 0.3f)) _strafeDir = -_strafeDir;
                    pin.Move = new Vector2(_strafeDir * 0.5f * Math.Max(0f, (float)Math.Sin(_strafePhase)), flat > reach * 0.55f ? 0.35f : -0.15f);
                }
                if (!targetHigh) body.Yaw = MathX.DampAngle(body.Yaw, yawTo, Lerp(4f, 14f), dt); // face the target while fighting
            }
            else
            {
                // ---- in the air ----
                if (_attackRun)
                {
                    _runTime += dt;
                    float above = body.Position.Y - t.Body.Position.Y;
                    bool climbing = _runTime < 3.5f && above < _runAlt && body.Stats.Stamina > 15f;
                    if (climbing)
                    {
                        // climb while circling out to a striking distance
                        pin.FlyHeld = true;
                        pin.Move = new Vector2(0, 1f);
                        if (flat < 9f) pin.CameraYaw = yawTo + 1.4f * _strafeDir;
                    }
                    else
                    {
                        // dive onto the target
                        pin.Move = new Vector2(0, 1f);
                        pin.DescendHeld = above > 0.8f;
                        pin.SprintHeld = flat > 6f && body.Stats.Stamina > 20f;
                    }
                    if (_runTime > 11f || body.Stats.Stamina < 8f || (me.Combat.Attacks != _runAttacks && !climbing)) _attackRun = false; // struck: back to normal fighting
                }
                else
                {
                pin.Move = new Vector2(0, flat > 3f ? 1f : 0.2f);
                float dy = t.Body.Position.Y + 0.3f - body.Position.Y;
                if (flat > 20f && body.Stats.Stamina > 20f) dy += _cruise; // cruise above the battlefield, come down near the target
                if (dy > 0.6f && body.Stats.Stamina > 8f) pin.FlyHeld = true;
                else if (dy < -1.5f) pin.DescendHeld = true;
                if (!t.Body.Airborne && flat < 7f) pin.DescendHeld = true; // land next to a grounded target
                pin.SprintHeld = flat > 12f && body.Stats.Stamina > 45f;
                }
            }

            // ---- attacks: tap, sometimes a charged strike ----
            bool inRange = dist <= reach + 0.1f && (!body.Airborne || Math.Abs(to.Y) < 1.6f + t.Species.Radius);
            if (inRange && !_wasInRange) _react = Lerp(0.65f, 0.08f) * _rng.Range(0.7f, 1.3f);
            _wasInRange = inRange;
            if (_react > 0f) _react -= dt;
            if (_holding)
            {
                _hold -= dt;
                cin.AttackDown = true;
                if (_hold <= 0f || (!inRange && dist > reach + 2.5f)) ReleaseHold(ref cin);
            }
            else if (inRange && _react <= 0f && me.Combat.AttackCooldown <= 0f && !me.Combat.Stunned)
            {
                cin.AttackPressed = true; cin.AttackDown = true;
                if (!body.Airborne && _rng.Chance(Lerp(0.05f, 0.38f)))
                {
                    _holding = true;
                    _hold = PlayerCombat.TapWindow + me.Combat.Profile.ChargeTime * _rng.Range(Lerp(0.3f, 0.7f), 1.05f);
                }
                _react = Lerp(0.55f, 0.04f) * _rng.Range(0.6f, 1.4f); // pause between swings
            }
            else if (!inRange && dist < reach + 1.4f && _react <= 0f && me.Combat.AttackCooldown <= 0f && _rng.Chance((1f - Skill) * 1.2f * dt))
            {
                cin.AttackPressed = true; cin.AttackDown = true; // clumsy bots swing too early
                _react = 0.6f;
            }
            if (!_holding && !cin.AttackPressed) { cin.AttackDown = false; }

            // ---- dodge: against a charged strike, and now and then in close combat ----
            if (!_holding && me.Combat.DodgeCooldownRemaining <= 0f)
            {
                foreach (var f in all)
                {
                    if (f.Team == me.Team || !f.Alive) continue;
                    float d = Vector3.Distance(f.Body.Position, body.Position);
                    if (d > f.Species.Radius + me.Species.Radius + f.Combat.Profile.Range + 1.2f) continue;
                    if (f.Combat.Charging && f.Combat.Charge01 > 0.45f && _seenCharge != f.Id * 1000 + f.Combat.Attacks)
                    {
                        _seenCharge = f.Id * 1000 + f.Combat.Attacks;
                        if (_rng.Chance(Lerp(0.05f, 0.75f))) { cin.DodgePressed = true; pin.Move = new Vector2(_strafeDir, -0.4f); }
                        break;
                    }
                }
                if (!cin.DodgePressed && inRange)
                {
                    _dodgeRoll -= dt;
                    if (_dodgeRoll <= 0f) { _dodgeRoll = 1f; if (_rng.Chance(Lerp(0.0f, 0.22f))) { cin.DodgePressed = true; pin.Move = new Vector2(_strafeDir, -0.3f); } }
                }
            }
            UseAbility(dt, me, t, to, flat, dist, reach, inRange, ref pin);
        }

        /// <summary>Uses the species ability when it helps (checked a few times a second; better bots use it more often and better).</summary>
        void UseAbility(float dt, Fighter me, Fighter t, Vector3 to, float flat, float dist, float reach, bool inRange, ref PlayerInput pin)
        {
            var body = me.Body; var ab = body.Ability;
            if (!ab.IsReady || ab.IsActive || me.Combat.Stunned) return;
            _abilityThink -= dt;
            if (_abilityThink > 0f) return;
            _abilityThink = _rng.Range(0.2f, 0.45f);
            if (!_rng.Chance(Lerp(0.35f, 0.95f))) return;
            bool air = body.Airborne, use = false;
            switch (ab.Def.Kind)
            {
                case AbilityKind.EchoCall: use = flat < 12f; break;
                case AbilityKind.QuickDash: use = flat > reach + 1.5f && flat < 12f; if (use) pin.Move = new Vector2(0, 1f); break;
                case AbilityKind.SkyDive:
                case AbilityKind.StoopStrike: use = air && to.Y < -2.5f && flat < 14f; break;
                case AbilityKind.ShadowFlight:
                case AbilityKind.SilentSwoop: use = flat < 12f && flat > reach * 0.6f; break;
                case AbilityKind.PowerSprint: use = !air && flat > 7f; if (use) pin.Move = new Vector2(0, 1f); break;
                case AbilityKind.AirBrake: use = air && flat < 3f && Math.Abs(to.Y) < 2.5f; break;
                case AbilityKind.BellySlide: use = !air && flat > 2.5f && flat < 8f; if (use) body.Yaw = (float)Math.Atan2(to.X, to.Z); break;
                case AbilityKind.BeakBash: use = !air && inRange; if (use) body.Yaw = (float)Math.Atan2(to.X, to.Z); break;
                case AbilityKind.FireNova: use = dist < 4f; break;
            }
            if (me.Drain != null && !me.Drain.Active && me.Drain.Ability.IsReady && flat < VampireDrain.Range * 0.8f && _rng.Chance(Lerp(0.3f, 0.9f))) WantsDrain = t.Id;
            if (use) pin.AbilityPressed = true;
        }

        void ReleaseHold(ref CombatInput cin)
        {
            if (_holding) { cin.AttackDown = false; cin.AttackReleased = true; }
            _holding = false; _hold = 0f;
        }

        static Fighter Find(IList<Fighter> all, int id)
        {
            if (id < 0) return null;
            foreach (var f in all) if (f.Id == id) return f;
            return null;
        }
    }

    /// <summary>
    /// A Local Mode 5x5 Ranked / Duel match: the fighters, their spawns, the arena bounds and the round flow.
    /// The player's body and combat state are owned by GameScene (they are shared with the player's Fighter);
    /// the NPC fighters are simulated here. All hits made by NPC fighters are collected in <see cref="Hits"/>.
    /// </summary>
    public sealed class ArenaMatch
    {
        public readonly MatchState State;
        public readonly List<Fighter> Fighters = new List<Fighter>();
        public Vector3 Center;
        public float Radius;
        /// <summary>Highest allowed height above the arena centre.</summary>
        public float Ceiling;
        /// <summary>Fighters have this many times their species' HP in a match (longer, more tactical rounds). Same value in multiplayer.</summary>
        public const float HpScale = 2f;
        /// <summary>Hits made by NPC fighters this frame (targets: other bots or the player).</summary>
        public readonly List<HitResult> Hits = new List<HitResult>();
        /// <summary>Fighters that started an attack this frame (sound + animation).</summary>
        public readonly List<Fighter> Swings = new List<Fighter>();
        /// <summary>Fighters that dodged this frame.</summary>
        public readonly List<Fighter> Dodges = new List<Fighter>();
        readonly Func<float, float, float> _ground;
        readonly Rng _rng;
        readonly List<CombatTarget> _targets = new List<CombatTarget>();

        public ArenaMatch(MatchMode mode, Vector3 center, Func<float, float, float> ground, int seed)
        {
            State = new MatchState(mode);
            Center = center;
            _ground = ground;
            _rng = new Rng(seed);
            Radius = ArenaRules.Radius(mode); Ceiling = ArenaRules.Ceiling(mode);
        }

        public Fighter Add(int id, int team, string name, BirdSpecies species, PlayerController body, PlayerCombat combat, ArenaBrain brain)
        {
            var f = new Fighter { Id = id, Team = team, Name = name, Species = species, Body = body, Combat = combat, Brain = brain };
            if (brain != null && species.SecondAbility == AbilityKind.VampireDrain) f.Drain = new VampireDrain();
            Fighters.Add(f);
            return f;
        }

        public Fighter Get(int id) { foreach (var f in Fighters) if (f.Id == id) return f; return null; }

        /// <summary>Start position of the index-th fighter (of count) of a team: the teams face each other across the arena centre.</summary>
        public static Vector3 SpawnFor(Vector3 center, MatchMode mode, int team, int index, int count, Func<float, float, float> ground, out float yaw)
        {
            float side = ArenaRules.SpawnSide(mode);
            float lane = (index - (count - 1) * 0.5f) * 4f;
            float x = center.X + (team == 0 ? -side : side), z = center.Z + lane;
            yaw = team == 0 ? (float)Math.PI * 0.5f : -(float)Math.PI * 0.5f; // team 0 faces +X, team 1 faces -X
            return new Vector3(x, ground != null ? ground(x, z) : center.Y, z);
        }

        public void PlaceSpawns()
        {
            for (int team = 0; team < 2; team++)
            {
                var list = Fighters.FindAll(f => f.Team == team);
                for (int i = 0; i < list.Count; i++)
                {
                    float yaw;
                    list[i].SpawnPos = SpawnFor(Center, State.Mode, team, i, list.Count, _ground, out yaw);
                    list[i].SpawnYaw = yaw;
                }
            }
        }

        /// <summary>Revives every fighter at full health on its spawn point.</summary>
        public void ResetRound()
        {
            foreach (var f in Fighters)
            {
                var st = f.Body.Stats;
                st.ResetForRespawn();
                st.MaxHp = f.Species.MaxHp * HpScale;
                st.Hp = st.MaxHp; st.Hunger = 100f; st.Thirst = 100f; st.Warmth = 80f;
                f.Body.Teleport(f.SpawnPos, f.SpawnYaw);
                f.Body.Ability.ResetCooldown();
                f.SwoopCrit = false;
                if (f.Drain != null) f.Drain.Reset();
                f.Combat.Reset();
                f.AttackAnim = 0; f.HurtFlash = 0;
            }
        }

        public int Alive(int team) { int n = 0; foreach (var f in Fighters) if (f.Team == team && f.Alive) n++; return n; }

        public float TeamHp(int team)
        {
            float hp = 0, max = 0;
            foreach (var f in Fighters) if (f.Team == team) { hp += Math.Max(0f, f.Body.Stats.Hp); max += f.Body.Stats.MaxHp; }
            return max > 0 ? hp / max : 0f;
        }

        /// <summary>Simulates the NPC fighters and the round flow. fightAllowed = false freezes everybody (countdown, round end).</summary>
        public void Update(float dt)
        {
            Hits.Clear(); Swings.Clear(); Dodges.Clear(); AbilityUses.Clear();
            bool fight = State.Phase == MatchPhase.Fight;
            foreach (var f in Fighters)
            {
                if (f.AttackAnim > 0) f.AttackAnim -= dt;
                if (f.HurtFlash > 0) f.HurtFlash -= dt;
                if (!f.IsBot) continue;
                PlayerInput pin; CombatInput cin;
                if (fight && f.Alive) f.Brain.Think(dt, f, Fighters, Center, Radius, out pin, out cin);
                else { pin = new PlayerInput { CameraYaw = f.Body.Yaw }; cin = new CombatInput { Disabled = true }; }
                AvoidLava(f, ref pin);
                AttackInfo atk;
                bool fired = f.Combat.Update(dt, cin, out atk);
                f.Body.Stunned = f.Combat.Stunned;
                foreach (var ev in f.Combat.Events)
                    if (ev == CombatEvent.Dodge)
                    {
                        var right = new Vector3(-(float)Math.Cos(pin.CameraYaw), 0, (float)Math.Sin(pin.CameraYaw));
                        var fwd = new Vector3((float)Math.Sin(pin.CameraYaw), 0, (float)Math.Cos(pin.CameraYaw));
                        f.Body.Dodge(fwd * pin.Move.Y + right * pin.Move.X, f.Species.Combat.DodgeSpeed);
                        f.DodgeDir = pin.Move.X >= 0 ? 1f : -1f;
                        Dodges.Add(f);
                    }
                if (!f.Alive) { pin = new PlayerInput { CameraYaw = f.Body.Yaw }; }
                f.Body.Update(dt, pin);
                if (fight && f.Alive) AbilityEffects(dt, f);
                if (fired && fight && f.Alive)
                {
                    if (!f.Body.Airborne) f.Body.Yaw = pin.CameraYaw;
                    atk.Damage *= f.DamageMul;
                    Vector3 fwd = f.Body.Airborne ? MathX.SafeNormalize(f.Body.Velocity, f.Body.Forward) : f.Body.Forward;
                    Attack(f, atk, f.Center, fwd, Hits);
                }
                Enforce(f);
            }
            if (State.Phase == MatchPhase.Waiting || State.Phase == MatchPhase.MatchEnd) return;
            State.Update(dt, new[] { Alive(0), Alive(1) }, new[] { TeamHp(0), TeamHp(1) }, null);
            if (State.RoundStarted) ResetRound();
        }

        /// <summary>NPC fighters walk around lava, do not land on it and jump off when they touched it.</summary>
        static void AvoidLava(Fighter f, ref PlayerInput pin)
        {
            var b = f.Body;
            if (f.Species.FireProof || !b.LavaAhead(pin.CameraYaw, b.Airborne ? 7f : 4f)) return;
            bool fly = f.Species.CanFly && b.Stats.Stamina > 5f;
            if (b.Airborne) { pin.DescendHeld = false; pin.FlyHeld = fly; return; }
            if (b.OnLava && fly) { pin.FlyPressed = true; pin.FlyHeld = true; }
            for (int i = 1; i <= 5; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    float yaw = pin.CameraYaw + side * i * 0.55f;
                    if (b.OnLava ? i < 5 && b.LavaAhead(yaw, 6f) : b.LavaAhead(yaw, 4f)) continue;
                    pin.CameraYaw = yaw; pin.Move = new Vector2(0, 1f);
                    return;
                }
        }

        /// <summary>
        /// Resolves an attack of any fighter against the enemy fighters (no friendly fire). Hits on NPC fighters are applied here;
        /// hits on the player are only reported (GameScene applies them with its own i-frames / knockback / HUD).
        /// </summary>
        /// <summary>NPC fighters that used their ability this frame (the scene plays its sound and particles).</summary>
        public readonly List<Fighter> AbilityUses = new List<Fighter>();

        /// <summary>The combat side of the abilities for NPC fighters (the player's are handled by GameScene the same way):
        /// Beak Bash strikes at once, Silent Swoop makes the next attack critical, Stoop Strike hits the first enemy touched
        /// while diving, Belly Slide knocks enemies over.</summary>
        void AbilityEffects(float dt, Fighter f)
        {
            var b = f.Body; var d = b.Ability.Def;
            foreach (var ev in b.Events)
            {
                if (ev != PlayerEvent.AbilityUsed) continue;
                AbilityUses.Add(f);
                if (d.Kind == AbilityKind.BeakBash) { var a = AbilityAttack(f, d.Power, 0.5f, 9f, 1.5f); a.ArcCos = 0.15f; Attack(f, a, f.Center, b.Forward, Hits); }
                else if (d.Kind == AbilityKind.SilentSwoop) f.SwoopCrit = true;
                else if (d.Kind == AbilityKind.FireNova) { var a = AbilityAttack(f, d.Power, 0f, 10f, 0.8f); a.Range = 4.5f; a.ArcCos = -1f; Attack(f, a, f.Center, b.Forward, Hits); }
            }
            if (f.Drain != null) UpdateDrain(dt, f);
            if (d.Kind == AbilityKind.StoopStrike && b.Ability.IsActive && b.Diving)
            {
                f.StoopCheck -= dt;
                if (f.StoopCheck <= 0f)
                {
                    f.StoopCheck = 0.08f;
                    if (EnemyNear(f, f.Species.Radius + 1.6f))
                    {
                        var a = AbilityAttack(f, 2.5f * PlayerCombat.DiveMultiplier(b.Velocity.Length(), -b.Velocity.Y, f.Species.Combat.DiveBonus), 1.3f, 12f, 1.2f);
                        a.Airborne = true; a.ArcCos = -0.2f;
                        Attack(f, a, f.Center, MathX.SafeNormalize(b.Velocity, b.Forward), Hits);
                        b.Ability.EndEffect();
                    }
                }
            }
            if (b.Sliding)
            {
                f.SlideHitTimer -= dt;
                if (f.SlideHitTimer <= 0f)
                {
                    f.SlideHitTimer = 0.3f;
                    if (EnemyNear(f, f.Species.Radius + 1.2f)) { var a = AbilityAttack(f, 1.2f, 0.6f, 8f, 0.6f); a.ArcCos = 0.2f; Attack(f, a, f.Center, b.Forward, Hits); }
                }
            }
        }

        /// <summary>Hummingbird NPC: latch onto the chosen enemy, drain HP over 5 s (damage via <see cref="Attack"/>), heal by the same amount.</summary>
        void UpdateDrain(float dt, Fighter f)
        {
            var dr = f.Drain;
            if (f.Brain != null && f.Brain.WantsDrain >= 0 && !dr.Active)
            {
                var t0 = Get(f.Brain.WantsDrain);
                if (t0 != null && t0.Alive && t0.Team != f.Team && Vector3.Distance(t0.Body.Position, f.Body.Position) < VampireDrain.Range && dr.TryStart(t0.Id, true))
                    AbilityUses.Add(f);
            }
            bool was = dr.Active;
            int ticks = dr.Update(dt);
            if (!was) return;
            var t = Get(dr.TargetId);
            if (t == null || !t.Alive || f.Combat.Stunned) { dr.Stop(); return; }
            var off = t.Body.Position - f.Body.Position; off.Y = 0;
            float yaw = off.LengthSquared() > 1e-4f ? (float)Math.Atan2(off.X, off.Z) : f.Body.Yaw;
            var dir = new Vector3((float)Math.Sin(yaw), 0, (float)Math.Cos(yaw));
            float tr = t.Species.Radius;
            f.Body.Teleport(t.Body.Position - dir * (tr + f.Species.Radius * 0.6f) + Vector3.UnitY * (tr * 0.9f + 0.1f), yaw);
            for (int i = 0; i < ticks; i++)
            {
                var a = new AttackInfo { Kind = AttackKind.AbilityStrike, Damage = dr.DamagePerTick / 0.9f * f.DamageMul, Range = 0.6f, ArcCos = -1f, Airborne = true, CritMultiplier = 1f };
                Attack(f, a, t.Center, dir, Hits, true);
                f.Body.Stats.Hp = Math.Min(f.Body.Stats.MaxHp, f.Body.Stats.Hp + dr.DamagePerTick);
            }
        }

        static AttackInfo AbilityAttack(Fighter f, float dmgMul, float rangeAdd, float knockback, float stun)
        {
            var c = f.Species.Combat;
            return new AttackInfo
            {
                Kind = AttackKind.AbilityStrike, Damage = c.Damage * dmgMul * f.DamageMul, Range = c.Range + rangeAdd, ArcCos = 0.3f, Knockback = knockback,
                Stun = stun, Airborne = f.Body.Airborne, CritChance = c.CritChance, CritMultiplier = c.CritMultiplier,
            };
        }

        bool EnemyNear(Fighter me, float radius)
        {
            float r2 = radius * radius;
            foreach (var f in Fighters) if (f.Team != me.Team && f.Alive && Vector3.DistanceSquared(f.Body.Position, me.Body.Position) < r2) return true;
            return false;
        }

        public void Attack(Fighter attacker, AttackInfo a, Vector3 pos, Vector3 fwd, List<HitResult> output, bool quiet = false)
        {
            if (attacker.SwoopCrit) { a.CritChance = 1f; attacker.SwoopCrit = false; }
            if (!quiet)
            {
                attacker.AttackSeq++;
                attacker.AttackAnim = a.Kind == AttackKind.Charged ? 0.55f : 0.35f;
                attacker.Combat.ForceAttack(a.Kind);
                Swings.Add(attacker);
            }
            _targets.Clear();
            foreach (var f in Fighters)
            {
                if (f == attacker || f.Team == attacker.Team || !f.Alive) continue;
                _targets.Add(new CombatTarget
                {
                    Id = f.Id, IsPlayer = true, Position = f.Center, Radius = Math.Max(0.1f, f.Species.HitRadius),
                    Defense = f.Species.Combat.Defense, Invulnerable = f.Combat.Invulnerable && f.Combat.Dodging,
                });
            }
            int start = output.Count;
            CombatMath.Resolve(attacker.Id, pos, fwd, attacker.Species.Radius, a, _targets, _rng, output);
            for (int i = start; i < output.Count; i++)
            {
                var h = output[i];
                var tf = Get(h.TargetId);
                if (tf == null) continue;
                attacker.DamageDealt += h.Damage;
                if (tf.IsBot)
                {
                    h.KnockedOut = ApplyToBot(tf, h);
                    output[i] = h;
                }
                if (h.KnockedOut) attacker.Knockouts++;
            }
        }

        /// <summary>Applies a hit to an NPC fighter. Returns true when it was knocked out by this hit.</summary>
        public bool ApplyToBot(Fighter f, HitResult h)
        {
            if (!f.Alive) return false;
            if (!f.Combat.OnHit(h.Stun)) return false;
            f.Body.Stats.Damage(h.Damage, DamageCause.Attack);
            f.Body.ApplyKnockback(h.Knockback);
            f.HurtFlash = 0.3f;
            return !f.Alive;
        }

        /// <summary>Keeps a fighter inside the arena cylinder (soft wall + ceiling).</summary>
        public void Enforce(Fighter f)
        {
            var p = f.Body.Position;
            Vector3 d = p - Center; d.Y = 0;
            float len = d.Length();
            if (len > Radius)
            {
                d /= len;
                p.X = Center.X + d.X * Radius; p.Z = Center.Z + d.Z * Radius;
                f.Body.ClearPush();
                if (Vector3.Dot(new Vector3(f.Body.Velocity.X, 0, f.Body.Velocity.Z), d) > 0f && f.Body.Airborne) f.Body.Yaw = MathX.WrapAngle(f.Body.Yaw + (float)Math.PI);
                if (!f.Body.Airborne && _ground != null) p.Y = Math.Max(p.Y, _ground(p.X, p.Z));
            }
            float top = Center.Y + Ceiling;
            if (p.Y > top) p.Y = top;
            f.Body.Position = p;
        }

        /// <summary>True when p is outside the arena wall (HUD warning).</summary>
        public bool Outside(Vector3 p, float margin)
        {
            Vector3 d = p - Center; d.Y = 0;
            return d.Length() > Radius - margin;
        }
    }
}
