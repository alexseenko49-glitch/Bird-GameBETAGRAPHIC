using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.MathUtil;
using BirdGame.World;

namespace BirdGame.Gameplay
{
    /// <summary>World queries needed by the bird physics (implemented on top of GameWorld; tests use a flat world).</summary>
    public interface IWorldQuery
    {
        /// <summary>Walkable height (terrain or ice).</summary>
        float GroundHeight(float x, float z);
        float TerrainHeight(float x, float z);
        bool Water(float x, float z, out float surface, out bool frozen);
        bool ResolveCollision(ref Vector3 position, float radius);
        float Ceiling { get; }
        /// <summary>True over lava; surface = height of the glowing surface.</summary>
        bool Hazard(float x, float z, out float surface);
    }

    /// <summary>IWorldQuery backed by the Forest Valley map.</summary>
    public sealed class ValleyWorld : IWorldQuery
    {
        readonly GameWorld _v;
        public ValleyWorld(GameWorld v) { _v = v; }
        public float GroundHeight(float x, float z) { float g = _v.GetGroundHeight(x, z), y; return _v.GetHazard(x, z, out y) ? Math.Max(g, y - 0.03f) : g; } // birds stand on lava, they do not sink
        public float TerrainHeight(float x, float z) { return _v.GetHeight(x, z); }
        public bool Water(float x, float z, out float surface, out bool frozen) { return _v.GetWater(x, z, out surface, out frozen); }
        public bool ResolveCollision(ref Vector3 position, float radius) { return _v.ResolveCollision(ref position, radius); }
        public float Ceiling { get { return _v.FlightCeiling; } }
        public bool Hazard(float x, float z, out float surface) { return _v.GetHazard(x, z, out surface); }
    }

    public struct PlayerInput
    {
        /// <summary>X = right, Y = forward (WASD).</summary>
        public Vector2 Move;
        /// <summary>Camera yaw in radians (0 = +Z).</summary>
        public float CameraYaw;
        public bool FlyHeld, FlyPressed, DescendHeld, SprintHeld, AbilityPressed;
    }

    public enum PlayerEvent { TookOff, Landed, HardLanding, Jumped, Flap, Footstep, Splash, EnterWater, AbilityUsed, AbilityDenied, DivePullUp, Bump, Exhausted, Burned }

    public enum MoveState { Ground, Air, Swim }

    /// <summary>
    /// Third-person bird physics: walking/running, jumping, take-off, flapping, gliding with lift/drag, banking,
    /// boosting, landing, wading/swimming, stamina use and the six active abilities. Pure logic (no GL), unit tested.
    /// </summary>
    public sealed class PlayerController
    {
        public const float Gravity = 9.81f;

        public readonly BirdSpecies Species;
        public readonly SurvivalStats Stats;
        public readonly AbilityState Ability;
        readonly IWorldQuery _world;

        public Vector3 Position;
        public Vector3 Velocity;
        public float Yaw;
        public MoveState State = MoveState.Ground;
        /// <summary>Forward air speed (m/s) while flying.</summary>
        public float AirSpeed;
        public float Bank { get; private set; }
        public float BodyPitch { get; private set; }
        public bool Flapping { get; private set; }
        public bool Boosting { get; private set; }
        public bool Sprinting { get; private set; }
        public bool Hovering { get; private set; }
        public bool Diving { get { return (Ability.Def.Kind == AbilityKind.SkyDive || Ability.Def.Kind == AbilityKind.StoopStrike) && Ability.IsActive; } }
        /// <summary>Penguin belly slide in progress.</summary>
        public bool Sliding { get { return Ability.Def.Kind == AbilityKind.BellySlide && Ability.IsActive && State != MoveState.Air; } }
        /// <summary>Stunned birds cannot steer, flap or use abilities (set by the combat system).</summary>
        public bool Stunned;
        /// <summary>External velocity from knockback / dodges (decays quickly).</summary>
        public Vector3 Push { get { return _push; } }
        /// <summary>0..1 progress of the air barrel roll (0 = none).</summary>
        public float RollProgress { get { return _rollTime > 0 ? 1f - _rollTime / RollDuration : 0f; } }
        public const float RollDuration = 0.45f;
        Vector3 _push;
        float _rollTime;
        int _rollDir = 1;
        public bool Exhausted { get; private set; }
        public bool Wading { get; private set; }
        public float TimeInState { get; private set; }
        /// <summary>Standing height of the bird model (m), for water depth checks.</summary>
        public float BodyHeight = 0.3f;
        /// <summary>Events produced by the last Update (sounds, particles, achievements).</summary>
        public readonly List<PlayerEvent> Events = new List<PlayerEvent>();
        public float LastImpactSpeed { get; private set; }
        /// <summary>Distance flown during the last update (m).</summary>
        public float FlownThisFrame { get; private set; }

        float _vy;
        float _stepAccum, _flapAccum;
        float _boostTimer;     // Sky Dive pull-up boost
        float _hoverTimer;     // Air Brake hover
        Vector3 _dashDir;
        float _yawRate;

        public PlayerController(BirdSpecies species, IWorldQuery world, Vector3 spawn)
        {
            Species = species;
            _world = world;
            Stats = new SurvivalStats(species);
            Ability = new AbilityState(species.Ability);
            Position = spawn;
            Position.Y = Math.Max(Position.Y, world.GroundHeight(spawn.X, spawn.Z));
        }

        public bool Airborne { get { return State == MoveState.Air; } }
        public float HorizontalSpeed { get { return new Vector2(Velocity.X, Velocity.Z).Length(); } }
        public Vector3 Forward { get { return new Vector3((float)Math.Sin(Yaw), 0, (float)Math.Cos(Yaw)); } }

        /// <summary>Starts in the air (save games, --set fly=1).</summary>
        public void StartFlying(float height)
        {
            if (!Species.CanFly) return;
            State = MoveState.Air;
            Position.Y = Math.Max(Position.Y, _world.GroundHeight(Position.X, Position.Z) + height);
            AirSpeed = Species.FlySpeed;
            _vy = 0;
            TimeInState = 1f;
        }

        public void Teleport(Vector3 p, float yaw)
        {
            Position = p; Yaw = yaw; Velocity = Vector3.Zero; AirSpeed = 0; _vy = 0; _push = Vector3.Zero; _rollTime = 0; Stunned = false; BurnTime = 0f; OnLava = false;
            State = MoveState.Ground;
            Position.Y = Math.Max(Position.Y, _world.GroundHeight(p.X, p.Z));
        }

        float Floor(out bool liquid, out float waterDepth)
        {
            float wh; bool frozen;
            float ground = _world.GroundHeight(Position.X, Position.Z);
            liquid = false; waterDepth = 0;
            if (_world.Water(Position.X, Position.Z, out wh, out frozen) && !frozen && wh > ground)
            {
                waterDepth = wh - ground;
                liquid = true;
                if (waterDepth > BodyHeight * 0.55f) return wh - BodyHeight * 0.3f; // floating
            }
            return ground;
        }

        public void Update(float dt, PlayerInput input)
        {
            Events.Clear();
            FlownThisFrame = 0;
            if (dt <= 0) return;
            TimeInState += dt;
            Ability.Update(dt);
            if (_boostTimer > 0) _boostTimer -= dt;
            if (_hoverTimer > 0) _hoverTimer -= dt;

            if (Stats.Stamina <= 0.01f && !Exhausted) { Exhausted = true; Events.Add(PlayerEvent.Exhausted); }
            if (Exhausted && Stats.Stamina >= Stats.MaxStamina * 0.25f) Exhausted = false;
            if (Stunned) input = new PlayerInput { CameraYaw = Yaw };
            if (_rollTime > 0) _rollTime = Math.Max(0, _rollTime - dt);

            if (input.AbilityPressed) TryAbility(input);

            if (State == MoveState.Air) UpdateAir(dt, input);
            else UpdateGround(dt, input);

            // knockback / dodge impulse
            if (_push.LengthSquared() > 1e-4f)
            {
                Position += new Vector3(_push.X, 0, _push.Z) * dt;
                _push = MathX.Damp(_push, Vector3.Zero, State == MoveState.Air ? 4f : 6f, dt);
            }

            UpdateBurn(dt);

            Vector3 before = Position;
            if (_world.ResolveCollision(ref Position, Species.Radius))
            {
                float sp = State == MoveState.Air ? AirSpeed : HorizontalSpeed;
                if (sp > 12f)
                {
                    Events.Add(PlayerEvent.Bump);
                    LastImpactSpeed = sp;
                    Stats.Damage((sp - 12f) * 0.8f, DamageCause.Impact);
                    AirSpeed *= 0.4f;
                    Velocity *= 0.4f;
                }
            }
            // the moves above are horizontal: on cliffs they would leave the bird inside the rock for a frame
            float terrain = _world.TerrainHeight(Position.X, Position.Z);
            if (Position.Y < terrain && State != MoveState.Swim) Position.Y = terrain;
        }

        // =================== Lava ===================
        /// <summary>HP per second while burning, and how long the feathers keep burning after the last contact.</summary>
        public const float BurnDamage = 25f, BurnLinger = 0.6f;
        /// <summary>Phoenix: walks on lava. Also set while the bird has spawn protection.</summary>
        public bool FireProof;
        /// <summary>Seconds the bird keeps burning (0 = not burning).</summary>
        public float BurnTime { get; private set; }
        public bool OnLava { get; private set; }
        float _burnTick;

        void UpdateBurn(float dt)
        {
            float surface;
            OnLava = _world.Hazard(Position.X, Position.Z, out surface) && Position.Y <= surface + 0.12f;
            if (FireProof || Species.FireProof || Stats.IsDead) { BurnTime = 0f; return; }
            if (OnLava)
            {
                if (BurnTime <= 0f) _burnTick = 0f;
                BurnTime = BurnLinger;
                // the heat throws the bird up a little: a chance to take off
                if (State != MoveState.Air && _vy <= 0f) _vy = 3.2f;
                else if (State == MoveState.Air) _vy = Math.Max(_vy, 3.2f);
            }
            if (BurnTime <= 0f) return;
            Stats.Damage(BurnDamage * dt, DamageCause.Burn);
            BurnTime = Math.Max(0f, BurnTime - dt);
            _burnTick -= dt;
            if (_burnTick <= 0f) { _burnTick = 0.4f; Events.Add(PlayerEvent.Burned); }
        }

        /// <summary>Is there lava on the way within dist metres in this direction (or under the bird)?</summary>
        public bool LavaAhead(float yaw, float dist)
        {
            float y, sx = (float)Math.Sin(yaw), sz = (float)Math.Cos(yaw);
            for (float d = 0f; d <= dist; d += 1.5f) if (_world.Hazard(Position.X + sx * d, Position.Z + sz * d, out y)) return true;
            return false;
        }

        // =================== Combat hooks ===================
        /// <summary>Dodge: a quick hop on the ground, a barrel roll in the air. dir = desired direction (zero = backwards/sideways).</summary>
        public void Dodge(Vector3 dir, float speed)
        {
            dir.Y = 0;
            if (dir.LengthSquared() < 0.01f) dir = State == MoveState.Air ? new Vector3(-(float)Math.Cos(Yaw), 0, (float)Math.Sin(Yaw)) * _rollDir : -Forward;
            dir = Vector3.Normalize(dir);
            if (State == MoveState.Air)
            {
                _rollTime = RollDuration;
                _rollDir = -_rollDir;
                _push += dir * speed * 1.2f;
            }
            else
            {
                _push += dir * speed;
                if (State == MoveState.Ground) _vy = Math.Max(_vy, 2.2f);
            }
        }

        /// <summary>Knockback from a hit (velocity in m/s).</summary>
        public void ApplyKnockback(Vector3 v)
        {
            _push += new Vector3(v.X, 0, v.Z);
            if (State == MoveState.Air) { _vy += v.Y; AirSpeed *= 0.7f; }
            else if (State == MoveState.Ground) _vy = Math.Max(_vy, v.Y);
        }

        public void ClearPush() { _push = Vector3.Zero; _rollTime = 0; }

        // =================== Abilities ===================
        void TryAbility(PlayerInput input)
        {
            var r = Ability.TryActivate(State == MoveState.Air);
            if (r != AbilityResult.Activated) { Events.Add(PlayerEvent.AbilityDenied); return; }
            Events.Add(PlayerEvent.AbilityUsed);
            var d = Ability.Def;
            switch (d.Kind)
            {
                case AbilityKind.QuickDash:
                    {
                        Vector3 wish = WishDir(input);
                        _dashDir = wish.LengthSquared() > 0.01f ? wish : Forward;
                        if (State == MoveState.Air)
                        {
                            Yaw = (float)Math.Atan2(_dashDir.X, _dashDir.Z);
                            AirSpeed = Math.Max(AirSpeed, Species.FlySpeed) + d.Power;
                        }
                        else Velocity = new Vector3(_dashDir.X, 0, _dashDir.Z) * (d.Power * 0.6f) + new Vector3(0, Velocity.Y, 0);
                        break;
                    }
                case AbilityKind.AirBrake:
                    AirSpeed *= d.Power;
                    _vy = 0;
                    Yaw = input.CameraYaw;
                    _hoverTimer = d.Duration;
                    break;
                case AbilityKind.SkyDive:
                case AbilityKind.StoopStrike:
                    _vy = Math.Min(_vy, -4f);
                    if (d.Kind == AbilityKind.StoopStrike) Yaw = input.CameraYaw;
                    break;
                case AbilityKind.BeakBash:
                    _push += Forward * 4f;
                    break;
                case AbilityKind.BellySlide:
                    Velocity = Forward * d.Power;
                    break;
            }
        }

        void EndDive()
        {
            Ability.EndEffect();
            AirSpeed = Math.Max(AirSpeed, Species.MaxFlySpeed * 1.1f);
            _vy = 3f;
            _boostTimer = 3f;
            Events.Add(PlayerEvent.DivePullUp);
        }

        Vector3 WishDir(PlayerInput input)
        {
            float cy = input.CameraYaw;
            var fwd = new Vector3((float)Math.Sin(cy), 0, (float)Math.Cos(cy));
            var right = new Vector3(-(float)Math.Cos(cy), 0, (float)Math.Sin(cy));
            Vector3 w = fwd * input.Move.Y + right * input.Move.X;
            float l = w.Length();
            return l > 1f ? w / l : w;
        }

        // =================== Ground / water ===================
        void UpdateGround(float dt, PlayerInput input)
        {
            bool liquid; float depth;
            float floor = Floor(out liquid, out depth);
            bool swimming = liquid && depth > BodyHeight * 0.55f;
            Wading = liquid && !swimming;
            var newState = swimming ? MoveState.Swim : MoveState.Ground;
            if (newState != State) { if (newState == MoveState.Swim) Events.Add(PlayerEvent.EnterWater); State = newState; TimeInState = 0; }

            Vector3 wish = WishDir(input);
            bool moving = wish.LengthSquared() > 0.01f;
            bool powerSprint = Ability.Def.Kind == AbilityKind.PowerSprint && Ability.IsActive;
            Sprinting = moving && input.SprintHeld && !Exhausted && !swimming && Stats.Stamina > 0;
            float speed = Sprinting ? Species.SprintSpeed : Species.WalkSpeed;
            if (powerSprint) speed = Species.SprintSpeed * Ability.Def.Power;
            if (Wading) speed *= 0.6f;
            if (swimming) speed = Species.SwimSpeed > 0 ? Species.SwimSpeed * (input.SprintHeld && !Exhausted ? 1.35f : 1f) : speed * 0.55f;
            bool sliding = Sliding;
            if (sliding)
            {
                // belly slide: fast, steered slowly by the movement keys, costs no stamina
                if (moving) Yaw = MathX.DampAngle(Yaw, (float)Math.Atan2(wish.X, wish.Z), 2.2f, dt);
                wish = Forward; moving = true; Sprinting = false;
                speed = Ability.Def.Power * (swimming ? 1.2f : 1f);
            }

            Vector3 target = wish * speed;
            Vector3 hv = new Vector3(Velocity.X, 0, Velocity.Z);
            bool dashing = Ability.Def.Kind == AbilityKind.QuickDash && Ability.IsActive;
            if (!dashing)
            {
                float accel = _vy == 0 ? (moving ? 10f : 14f) : 2.5f; // less control mid-jump
                hv = MathX.Damp(hv, target, accel, dt);
            }
            if (moving && !sliding) Yaw = MathX.DampAngle(Yaw, (float)Math.Atan2(wish.X, wish.Z), Species.Id == "ostrich" ? 8f : 12f, dt);

            // stamina
            float regenMul = Stats.StaminaRegenMultiplier;
            if (Sprinting && !powerSprint) Stats.SpendStamina(Species.SprintCost * dt);
            else if (moving) Stats.RestoreStamina(Species.StaminaRegen * Species.WalkRegenFactor * regenMul * dt);
            else Stats.RestoreStamina(Species.StaminaRegen * regenMul * dt);
            if (Sprinting && powerSprint) Stats.RestoreStamina(Species.StaminaRegen * 0.5f * regenMul * dt);

            // vertical: jumping / falling / following the ground
            bool onFloor = Position.Y <= floor + 0.05f && _vy <= 0;
            if (input.FlyPressed && (onFloor || swimming))
            {
                if (Species.CanFly && !Exhausted && Stats.Stamina > 4f)
                {
                    State = MoveState.Air; TimeInState = 0;
                    _vy = Species.TakeOffVelocity;
                    AirSpeed = Math.Max(hv.Length(), 2.5f);
                    Stats.SpendStamina(5f);
                    Events.Add(PlayerEvent.TookOff);
                    if (swimming) Events.Add(PlayerEvent.Splash);
                    Velocity = hv + Vector3.UnitY * _vy;
                    Position += Velocity * dt;
                    return;
                }
                if (!Species.CanFly && !swimming && Stats.Stamina > 3f)
                {
                    _vy = Species.JumpVelocity;
                    Stats.SpendStamina(3f);
                    Events.Add(PlayerEvent.Jumped);
                    onFloor = false;
                }
            }

            if (!onFloor || _vy > 0)
            {
                _vy -= Gravity * dt;
                Position.Y += _vy * dt;
                if (Position.Y <= floor)
                {
                    if (_vy < -9f) { Events.Add(PlayerEvent.Landed); LastImpactSpeed = -_vy; }
                    Position.Y = floor; _vy = 0;
                }
            }
            else
            {
                // follow the ground; step down slopes, otherwise start falling
                if (Position.Y - floor < 0.6f || swimming) Position.Y = MathX.Damp(Position.Y, floor, 25f, dt);
                if (Position.Y < floor) Position.Y = floor;
                _vy = 0;
            }

            // climbing: the speed counts along the slope, so a cliff is slow work (never a wall: some birds cannot fly out of a canyon)
            float climb = hv.Length();
            if (climb > 0.1f && !swimming)
            {
                Vector3 d = hv / climb;
                float rise = _world.TerrainHeight(Position.X + d.X * 0.6f, Position.Z + d.Z * 0.6f) - _world.TerrainHeight(Position.X, Position.Z);
                if (rise > 0.36f) hv *= 1.166f / (float)Math.Sqrt(1f + rise * rise / 0.36f);
            }
            Position += hv * dt;
            Velocity = new Vector3(hv.X, _vy, hv.Z);

            float hs = hv.Length();
            if ((onFloor || swimming) && hs > 0.3f)
            {
                _stepAccum += hs * dt;
                float stride = swimming ? Species.Stride * 3f : Species.Stride * (Sprinting ? 1.4f : 1f);
                if (_stepAccum >= stride) { _stepAccum = 0; Events.Add(swimming || Wading ? PlayerEvent.Splash : PlayerEvent.Footstep); }
            }

            Bank = MathX.Damp(Bank, 0, 8f, dt);
            BodyPitch = MathX.Damp(BodyPitch, 0, 8f, dt);
            Flapping = false; Boosting = false; Hovering = false;
            if (!Species.CanFly && Species.Id == "ostrich" && !onFloor) Flapping = true; // flaps wings when jumping
        }

        // =================== Flight ===================
        void UpdateAir(float dt, PlayerInput input)
        {
            var s = Species;
            float regenMul = Stats.StaminaRegenMultiplier;
            Wading = false;
            bool diving = Diving;
            bool braking = _hoverTimer > 0;

            // ---- steering ----
            bool steering = input.Move.LengthSquared() > 0.01f || input.FlyHeld || diving;
            float turnRad = s.TurnRate * MathX.Deg2Rad;
            if (AirSpeed < 4f) turnRad *= 1.8f; // tight turns when slow / hovering
            float prevYaw = Yaw;
            if (steering)
            {
                float targetYaw = input.CameraYaw - input.Move.X * 0.9f;
                float delta = MathX.WrapAngle(targetYaw - Yaw);
                float maxStep = turnRad * dt;
                Yaw = MathX.WrapAngle(Yaw + MathX.Clamp(delta, -maxStep, maxStep));
            }
            _yawRate = MathX.Damp(_yawRate, MathX.WrapAngle(Yaw - prevYaw) / dt, 10f, dt);
            Bank = MathX.Damp(Bank, MathX.Clamp(-_yawRate / Math.Max(0.5f, turnRad) * 0.8f, -0.9f, 0.9f), 6f, dt);

            // ---- forward speed ----
            bool wantBoost = input.SprintHeld && input.Move.Y > 0.1f && !Exhausted && Stats.Stamina > 0;
            Boosting = wantBoost && !diving;
            float target;
            if (diving) target = Ability.Def.Power * 0.75f;
            else if (_boostTimer > 0) target = s.MaxFlySpeed * 1.1f;
            else if (Boosting) target = s.MaxFlySpeed;
            else if (input.Move.Y > 0.1f) target = s.FlySpeed;
            else if (input.Move.Y < -0.1f) target = s.CanHover ? 0f : s.FlySpeed * 0.45f;
            else target = s.CanHover && input.FlyHeld ? s.FlySpeed * 0.3f : s.FlySpeed * 0.75f; // gliding
            float accel = AirSpeed > target ? 0.8f : (braking ? 4f : 1.6f);
            AirSpeed = MathX.Damp(AirSpeed, target, accel, dt);
            if (_vy < 0) AirSpeed += -_vy * 0.18f * dt; // trading height for speed
            if (braking) AirSpeed = Math.Min(AirSpeed, s.FlySpeed * 0.5f);

            // ---- vertical ----
            bool canFlap = !Exhausted && Stats.Stamina > 0;
            Flapping = false; Hovering = false;
            float vyTarget;
            if (diving)
            {
                vyTarget = -Ability.Def.Power * 0.8f;
                if (input.FlyPressed) { EndDive(); vyTarget = 3f; }
            }
            else if (braking) { vyTarget = 0f; Hovering = true; }
            else if (input.FlyHeld && canFlap)
            {
                vyTarget = s.ClimbRate;
                Flapping = true;
                Stats.SpendStamina(s.FlapCost * dt);
            }
            else if (input.DescendHeld)
            {
                vyTarget = -Math.Max(8f, s.FlySpeed * 0.6f);
            }
            else if (s.CanHover && AirSpeed < 3.5f && canFlap)
            {
                vyTarget = 0f; Hovering = true; Flapping = true;
                Stats.SpendStamina(s.FlapCost * 0.5f * dt);
            }
            else
            {
                // gliding: lift ~ speed^2, so slow birds sink fast (stall)
                float ratio = s.FlySpeed / Math.Max(AirSpeed, 2f);
                vyTarget = -Math.Min(14f, s.GlideSink * ratio * ratio);
                if (!Boosting) Stats.RestoreStamina(s.GlideRegen * regenMul * dt);
            }
            if (Boosting) { Stats.SpendStamina(s.BoostCost * dt); Flapping = true; }
            if (_boostTimer > 0) Flapping = false;
            if (input.FlyPressed && !canFlap && !diving) Events.Add(PlayerEvent.Exhausted);
            _vy = MathX.Damp(_vy, vyTarget, diving ? 2.2f : 3.2f, dt);

            if (Flapping)
            {
                _flapAccum += dt * s.FlapSoundRate * (Boosting ? 1.4f : 1f);
                if (_flapAccum >= 1f) { _flapAccum -= 1f; Events.Add(PlayerEvent.Flap); }
            }
            else _flapAccum = 0.6f;

            // ---- integrate ----
            Vector3 fwd = Forward;
            Velocity = fwd * AirSpeed + Vector3.UnitY * _vy;
            Position += Velocity * dt;
            FlownThisFrame = AirSpeed * dt;
            BodyPitch = MathX.Damp(BodyPitch, (float)Math.Atan2(_vy, Math.Max(AirSpeed, 3f)) * 0.8f, 6f, dt);

            if (Position.Y > _world.Ceiling) { Position.Y = _world.Ceiling; if (_vy > 0) _vy = 0; }

            // ---- ground contact ----
            bool liquid; float depth;
            float floor = Floor(out liquid, out depth);
            if (diving && Position.Y - floor < 7f) EndDive(); // automatic pull-up near the ground
            if (Position.Y <= floor && TimeInState > 0.15f)
            {
                LastImpactSpeed = Math.Max(0, -_vy);
                Position.Y = floor;
                State = liquid && depth > BodyHeight * 0.55f ? MoveState.Swim : MoveState.Ground;
                TimeInState = 0;
                var hv = fwd * Math.Min(AirSpeed, s.WalkSpeed * 1.5f);
                Velocity = new Vector3(hv.X, 0, hv.Z);
                AirSpeed = 0; _vy = 0;
                Events.Add(liquid ? PlayerEvent.Splash : PlayerEvent.Landed);
                if (LastImpactSpeed > 16f)
                {
                    Events.Add(PlayerEvent.HardLanding);
                    Stats.Damage((LastImpactSpeed - 16f) * 1.5f, DamageCause.Impact);
                }
            }
            else if (Position.Y < floor) Position.Y = floor;
        }
    }
}
