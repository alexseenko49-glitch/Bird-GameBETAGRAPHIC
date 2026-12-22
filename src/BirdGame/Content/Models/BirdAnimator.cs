using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// CONTRACT (owned by the 3D Model agent). Procedural animation for a BirdModelData.
    /// Every BirdLocomotion mode produces a pose (a vector of joint parameters); poses are blended with smoothly
    /// damped weights so mode changes never pop. Legs use two-bone IK (feet planted on the ground while walking,
    /// tucked against the body in flight). Wings switch between pre-built fold-level meshes (realistic folding)
    /// plus rigid flap / sweep / twist / tip-flex rotations.
    /// Model space: origin between the feet, +Z forward. Bank/Pitch params rotate the body about its pivot.
    /// Swim: place the model origin at the water surface — the body is lowered so the belly floats in the water.
    /// </summary>
    public sealed class BirdAnimator
    {
        readonly BirdModelData _model;
        /// <summary>Model-space transform of every part (same order as model.Parts), updated by Update().</summary>
        public readonly Matrix4x4[] PartTransforms;
        /// <summary>Disables the idle look-around saccades (preview close-ups).</summary>
        public bool NoLookAround;
        readonly int _beakLow;
        float _callT, _callDur = 1f;

        /// <summary>Opens the beak for a call/screech of the given length (seconds). Only visible on models with a separate
        /// lower mandible (Ultra / high-detail tier); harmless otherwise.</summary>
        public void Call(float duration = 0.35f) { _callDur = Math.Max(0.05f, duration); _callT = _callDur; }
        /// <summary>Mesh variant to draw per part (-1 = part.Mesh). Wings use fold-level variants.</summary>
        public readonly int[] PartVariant;
        public float Time { get; private set; }
        /// <summary>Current wing fold (0 spread .. 1 folded) after blending.</summary>
        public float WingFold { get; private set; }
        /// <summary>Wing-beat phase 0..1 (0 = top of the upstroke). Useful to sync flap sounds: a downstroke starts at 0.</summary>
        public float FlapPhase { get; private set; }
        /// <summary>Increments every completed wing beat (play sfx/wing_flap when it changes).</summary>
        public int FlapCount { get; private set; }
        /// <summary>Increments on every footstep (play footstep sfx when it changes).</summary>
        public int StepCount { get; private set; }
        /// <summary>Mode with the highest blend weight.</summary>
        public BirdLocomotion DominantMode { get; private set; }
        /// <summary>Species wing-beat frequency (Hz) at FlapRate 1.</summary>
        public float FlapFrequency { get { return _model.FlapFrequency; } }
        /// <summary>Index of the closest pre-baked pose for distant LOD rendering (see BirdModelCache.DrawLod).</summary>
        public int LodFrame { get; private set; }

        // pose channels
        const int BX = 0, BY = 1, BZ = 2, BP = 3, BR = 4, BYW = 5, NP = 6, NY = 7, HP = 8, HY = 9, HR = 10, HF = 11,
                  TP = 12, TYW = 13, TS = 14, WF = 15, WS = 16, WT = 17, WK = 18, WFO = 19,
                  FLX = 20, FLY = 21, FLZ = 22, FRX = 23, FRY = 24, FRZ = 25, TCL = 26, TCR = 27, TUCK = 28, POST = 29,
                  TKY = 30, TKZL = 31, TKZR = 32, BEAK = 33, NCH = 34;
        const int ModeCount = 13;

        readonly float[] _w = new float[ModeCount];
        readonly float[] _pose = new float[NCH];
        readonly float[] _tmp = new float[NCH];
        readonly int _body, _neck, _head, _beak, _tail, _wl, _wlt, _wr, _wrt, _legL, _footL, _toesL, _legR, _footR, _toesR;
        readonly BirdSpec _spec;
        readonly float _size;
        float _walkPhase, _flapPhase, _modeTime, _peckPhase;
        float _lookYaw, _lookPitch, _lookTargetYaw, _lookTargetPitch, _lookTimer, _flick, _flickTimer, _ruffle;
        float _undTimer, _undGlide;
        float _smoothSpeed;
        BirdLocomotion _mode = BirdLocomotion.Idle;
        uint _rng = 12345;
        bool _first = true;
        // combat layer
        BirdAction _act, _paramAct, _shownAct;
        float _actT, _actW, _shownT;

        /// <summary>Length in seconds of a one-shot action (0 for continuous ones).</summary>
        public static float ActionDuration(BirdAction a)
        {
            switch (a)
            {
                case BirdAction.Peck: return 0.35f;
                case BirdAction.TalonStrike: return 0.6f;
                case BirdAction.Flinch: return 0.35f;
                case BirdAction.DodgeHop: return 0.45f;
                case BirdAction.BarrelRoll: return 0.6f;
                case BirdAction.Recover: return 1.0f;
                default: return 0f;
            }
        }

        /// <summary>Currently playing action (None when idle).</summary>
        public BirdAction CurrentAction { get { return _act; } }

        /// <summary>Starts a one-shot action now (alternative to setting BirdAnimParams.Action).</summary>
        public void Trigger(BirdAction a) { _act = a; _actT = 0; }

        public BirdAnimator(BirdModelData model)
        {
            _model = model;
            _spec = model.Spec;
            PartTransforms = new Matrix4x4[model.Parts.Count];
            PartVariant = new int[model.Parts.Count];
            for (int i = 0; i < PartVariant.Length; i++) PartVariant[i] = -1;
            _beakLow = model.IndexOf("beak_lower");
            _body = model.IndexOf("body"); _neck = model.IndexOf("neck"); _head = model.IndexOf("head"); _beak = model.IndexOf("beak"); _tail = model.IndexOf("tail");
            _wl = model.IndexOf("wing_l"); _wlt = model.IndexOf("wing_l_tip"); _wr = model.IndexOf("wing_r"); _wrt = model.IndexOf("wing_r_tip");
            _legL = model.IndexOf("leg_l"); _footL = model.IndexOf("foot_l"); _toesL = model.IndexOf("toes_l");
            _legR = model.IndexOf("leg_r"); _footR = model.IndexOf("foot_r"); _toesR = model.IndexOf("toes_r");
            _size = _spec != null ? Math.Max(0.02f, _spec.HipHeight + _spec.BodyTop + _spec.BodyBot) : 0.2f;
            _rng = (uint)(model.SpeciesId != null ? BirdBuilder.StableSeed(model.SpeciesId) : 7) | 1u;
            _w[(int)BirdLocomotion.Idle] = 1;
            Update(0, new BirdAnimParams { Mode = BirdLocomotion.Idle, FlapRate = 1 });
        }

        float Rand() { _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5; return (_rng & 0xFFFFFF) / 16777216f; }

        /// <summary>Randomise phases so a flock does not move in lockstep.</summary>
        public void Desync(int seed)
        {
            _rng = (uint)seed * 2654435761u | 1u;
            _walkPhase = Rand(); _flapPhase = Rand(); _lookTimer = Rand() * 2; _flickTimer = Rand() * 4; Time = Rand() * 10;
        }

        public void Update(float dt, BirdAnimParams p)
        {
            if (_spec == null) { RestPose(); return; }
            Time += dt;
            if (p.FlapRate <= 0) p.FlapRate = 1;
            if (p.Mode != _mode) { _mode = p.Mode; _modeTime = 0; }
            _modeTime += dt;
            _smoothSpeed = MathXDamp(_smoothSpeed, Math.Abs(p.Speed), 6f, dt);

            // mode weights
            float sharp = _first ? 1000f : 7f;
            _first = false;
            float sum = 0, best = 0;
            for (int i = 0; i < ModeCount; i++)
            {
                float target = i == (int)p.Mode ? 1f : 0f;
                _w[i] = MathXDamp(_w[i], target, sharp, dt);
                if (_w[i] < 0.002f) _w[i] = 0;
                sum += _w[i];
                if (_w[i] > best) { best = _w[i]; DominantMode = (BirdLocomotion)i; }
            }
            if (sum <= 0) { _w[(int)p.Mode] = 1; sum = 1; }

            AdvanceClocks(dt, p);

            Array.Clear(_pose, 0, NCH);
            for (int i = 0; i < ModeCount; i++)
            {
                if (_w[i] <= 0) continue;
                Array.Clear(_tmp, 0, NCH);
                ModePose((BirdLocomotion)i, p, _tmp);
                float w = _w[i] / sum;
                for (int c = 0; c < NCH; c++) _pose[c] += _tmp[c] * w;
            }
            _air = 0;
            if (_spec.FlyNeck != 0)
            {
                float air = _air = (_w[(int)BirdLocomotion.Fly] + _w[(int)BirdLocomotion.Glide] + _w[(int)BirdLocomotion.Dive] + 0.6f * _w[(int)BirdLocomotion.TakeOff] + 0.4f * _w[(int)BirdLocomotion.Land] + 0.5f * _w[(int)BirdLocomotion.Hover]) / sum;
                if (!NeckBlends) { _pose[NP] -= _spec.FlyNeck * air; _pose[HP] += _spec.FlyNeck * air; }
            }
            // direct params
            if (_spec.FlightNeck != 0) { float air = 1f - F.Clamp01(_pose[POST]); _pose[NP] -= _spec.FlightNeck * air; _pose[HP] += _spec.FlightNeck * air; }
            _pose[TP] += _spec.TailRaise * F.Clamp01(_pose[POST]);
            _pose[BP] += p.Pitch;
            _pose[BR] += p.Bank;
            float maxYaw = _spec.Id == "owl" ? 2.6f : 1.6f;
            _pose[HY] += F.Clamp(p.HeadYaw, -maxYaw, maxYaw) * 0.65f;
            _pose[NY] += F.Clamp(p.HeadYaw, -maxYaw, maxYaw) * 0.35f;
            _pose[NP] += p.Alert * 0.2f;
            _pose[HP] -= p.Alert * 0.1f;

            // beak: explicit opening + call envelope (actions add their own in UpdateAction)
            if (_callT > 0) _callT -= dt;
            float call = _callT > 0 ? F.Sin(F.Pi * (1f - _callT / _callDur)) : 0f;
            _pose[BEAK] += F.Clamp01(p.BeakOpen) + call * 0.9f;

            UpdateAction(dt, p);
            Apply();
        }

        /// <summary>Poses the model in one of the LOD frames (0 idle, 1-2 walk, 3 glide, 4-7 flap, 8 dive, 9 swim) without blending.</summary>
        public void BakePose(int frame)
        {
            if (_spec == null) { RestPose(); return; }
            BirdLocomotion m = frame == 1 || frame == 2 ? BirdLocomotion.Walk : frame == 3 ? BirdLocomotion.Glide : frame >= 4 && frame <= 7 ? BirdLocomotion.Fly
                : frame == 8 ? BirdLocomotion.Dive : frame == 9 ? BirdLocomotion.Swim : BirdLocomotion.Idle;
            Array.Clear(_w, 0, ModeCount);
            _w[(int)m] = 1;
            _mode = m; DominantMode = m;
            _walkPhase = frame == 2 ? 0.75f : 0.25f;
            _smoothSpeed = _spec.StrideLength * 2f;
            _flapPhase = frame >= 4 && frame <= 7 ? (frame - 4) * 0.25f : 0f;
            FlapPhase = _flapPhase;
            _undGlide = 0; _lookYaw = 0; _lookPitch = 0; _flick = 0; _ruffle = 0; Time = 0;
            Array.Clear(_pose, 0, NCH);
            ModePose(m, new BirdAnimParams { Mode = m, FlapRate = 1, Speed = _smoothSpeed }, _pose);
            _air = _spec.FlyNeck != 0 && (m == BirdLocomotion.Glide || m == BirdLocomotion.Fly || m == BirdLocomotion.Dive) ? 1f : 0f;
            if (_air > 0 && !NeckBlends) { _pose[NP] -= _spec.FlyNeck; _pose[HP] += _spec.FlyNeck; }
            if (_spec.FlightNeck != 0) { float air = 1f - F.Clamp01(_pose[POST]); _pose[NP] -= _spec.FlightNeck * air; _pose[HP] += _spec.FlightNeck * air; }
            _pose[TP] += _spec.TailRaise * F.Clamp01(_pose[POST]);
            Apply();
        }

        static float MathXDamp(float c, float t, float k, float dt) { return c + (t - c) * (1f - F.Exp(-k * dt)); }

        void AdvanceClocks(float dt, BirdAnimParams p)
        {
            var s = _spec;
            // walk cycle (one cycle = two steps)
            float stride = Math.Max(0.005f, s.StrideLength);
            float sp = Math.Max(_smoothSpeed, 0.0f);
            float walkW = _w[(int)BirdLocomotion.Walk] + _w[(int)BirdLocomotion.Run];
            float freq = s.Gait == GaitStyle.Hop ? F.Clamp(sp / (stride * 1.6f), 1.2f, 4.5f) : sp / (2f * stride);
            if (walkW > 0.01f && sp > 0.01f)
            {
                float before = _walkPhase;
                _walkPhase += Math.Min(freq, 6f) * dt;
                int stepsBefore = (int)Math.Floor(before * (s.Gait == GaitStyle.Hop ? 1 : 2));
                int stepsAfter = (int)Math.Floor(_walkPhase * (s.Gait == GaitStyle.Hop ? 1 : 2));
                if (stepsAfter != stepsBefore) StepCount++;
                if (_walkPhase > 1000f) _walkPhase -= 1000f;
            }
            // flapping
            float hz = s.FlapHz * p.FlapRate;
            float flyW = _w[(int)BirdLocomotion.Fly] + _w[(int)BirdLocomotion.TakeOff] + _w[(int)BirdLocomotion.Hover] + _w[(int)BirdLocomotion.Land];
            if (_mode == BirdLocomotion.TakeOff) hz *= 1.25f;
            if (_mode == BirdLocomotion.Hover && s.Id != "hummingbird") hz *= 1.3f;
            if (flyW > 0.01f)
            {
                float before = _flapPhase;
                if (hz > 16f)
                {
                    // too fast to display at 60 fps: fast cycle + per-frame jitter reads as a blurred buzz
                    _flapPhase += 16f * dt + Rand() * 0.5f;
                }
                else _flapPhase += hz * dt;
                if ((int)Math.Floor(_flapPhase) != (int)Math.Floor(before)) FlapCount++;
                if (_flapPhase > 1000f) _flapPhase -= 1000f;
            }
            FlapPhase = _flapPhase - F.Floor(_flapPhase);
            // undulating flight bursts
            if (s.Undulating > 0 && _mode == BirdLocomotion.Fly)
            {
                _undTimer += dt;
                float period = 0.6f + 0.45f * s.Undulating;
                float glideT = 0.32f * s.Undulating;
                float ph = _undTimer % period;
                _undGlide = MathXDamp(_undGlide, ph > period - glideT ? 1f : 0f, 14f, dt);
            }
            else _undGlide = MathXDamp(_undGlide, 0, 10f, dt);
            // idle look-around (saccades)
            _lookTimer -= dt;
            if (_lookTimer <= 0)
            {
                _lookTimer = 0.6f + Rand() * 2.4f;
                _lookTargetYaw = (Rand() * 2 - 1) * (s.Id == "owl" ? 1.4f : 0.75f);
                _lookTargetPitch = (Rand() * 2 - 1) * 0.18f;
                if (Rand() < 0.3f) { _lookTargetYaw *= 0.2f; }
            }
            if (NoLookAround) { _lookTargetYaw = 0; _lookTargetPitch = 0; }
            _lookYaw = MathXDamp(_lookYaw, _lookTargetYaw, 16f, dt);
            _lookPitch = MathXDamp(_lookPitch, _lookTargetPitch, 16f, dt);
            _flickTimer -= dt;
            if (_flickTimer <= 0) { _flickTimer = 2f + Rand() * 5f; _flick = 1f; if (Rand() < 0.25f) _ruffle = 1f; }
            _flick = MathXDamp(_flick, 0, 9f, dt);
            _ruffle = MathXDamp(_ruffle, 0, 3f, dt);
            _peckPhase += dt * 1.6f;
        }

        void ModePose(BirdLocomotion m, BirdAnimParams p, float[] o)
        {
            var s = _spec;
            float t = Time;
            float sz = _size;
            float breathe = F.Sin(t * 2.2f) * 0.012f * sz;
            float stride = s.StrideLength;
            // defaults: standing, wings folded
            o[POST] = 1; o[WFO] = 1; o[TUCK] = 0; o[TS] = 0;
            o[TKY] = -s.Tibia * s.TuckY; o[TKZL] = o[TKZR] = -s.Tibia * s.TuckZ;
            float twoPi = F.TwoPi;
            float flapAmp = F.Lerp(52f, 42f, F.Clamp01((s.HalfSpan - 0.2f) / 0.8f)) * F.Deg;
            switch (m)
            {
                case BirdLocomotion.Idle:
                case BirdLocomotion.Perched:
                    {
                        bool perch = m == BirdLocomotion.Perched;
                        o[BY] = breathe - (perch ? s.HipHeight * 0.22f : 0);
                        o[HY] = _lookYaw; o[HP] = _lookPitch + (perch ? 0.1f : 0);
                        if (perch) o[BP] = s.PerchPitch;
                        o[NP] = perch ? -0.12f : 0.02f * F.Sin(t * 0.7f);
                        o[TP] = _flick * 0.35f + (perch ? -0.15f : 0);
                        o[TYW] = _flick * 0.1f * F.Sin(t * 30f);
                        o[TS] = _flick * 0.25f;
                        o[TCL] = o[TCR] = perch ? 0.55f : 0;
                        o[WFO] = 1; o[WF] = _ruffle * 0.08f * F.Sin(t * 25f);
                        o[BR] = _ruffle * 0.03f * F.Sin(t * 30f);
                        if (s.Id == "ostrich") { o[WFO] = 0.92f; }
                        break;
                    }
                case BirdLocomotion.Walk:
                case BirdLocomotion.Run:
                    {
                        bool run = m == BirdLocomotion.Run;
                        float ph = _walkPhase;
                        if (s.Gait == GaitStyle.Hop)
                        {
                            float h = ph - F.Floor(ph);
                            float air = F.Smooth(0.0f, 0.15f, h) * F.Smooth(0.75f, 0.6f, h);
                            float jump = F.Sin(F.Clamp01((h - 0.05f) / 0.65f) * F.Pi) * stride * (run ? 0.7f : 0.45f);
                            o[BY] = jump - (1 - air) * s.HipHeight * 0.12f;
                            o[BP] = -0.08f * air;
                            o[FLY] = o[FRY] = jump * 0.6f;
                            o[FLZ] = o[FRZ] = (h < 0.6f ? F.Lerp(-0.4f, 0.5f, F.Smooth(0.05f, 0.6f, h)) : F.Lerp(0.5f, -0.4f, F.Smooth(0.6f, 1f, h))) * stride * 0.6f * F.Clamp01(_smoothSpeed * 4);
                            o[TP] = 0.25f * air; o[TS] = 0.2f * air;
                            o[WFO] = 1f - 0.12f * air; o[WF] = 0.05f * air;
                            o[HP] = 0.08f * air;
                        }
                        else
                        {
                            float S = stride * (run ? 1.6f : 1f) * F.Clamp01(_smoothSpeed * 3f + 0.2f);
                            float lift = stride * (run ? 0.5f : 0.3f);
                            float zl, yl, zr, yr;
                            FootCycle(ph, S, lift, out zl, out yl);
                            FootCycle(ph + 0.5f, S, lift, out zr, out yr);
                            o[FLZ] = zl; o[FLY] = yl; o[FRZ] = zr; o[FRY] = yr;
                            float step = F.Cos(ph * twoPi * 2);
                            o[BY] = -step * stride * (run ? 0.1f : 0.06f) + breathe * 0.5f;
                            float sway = F.Sin(ph * twoPi);
                            float waddle = s.Gait == GaitStyle.Waddle ? 0.12f : s.Gait == GaitStyle.Shuffle ? 0.08f : 0.035f;
                            o[BR] = sway * waddle;
                            o[BYW] = sway * waddle * 0.5f;
                            o[BX] = sway * s.BodyW * (s.Gait == GaitStyle.Waddle ? 0.15f : 0.05f);
                            o[TYW] = -sway * 0.08f;
                            o[TCL] = F.Smooth(0.0f, 0.5f, yl / Math.Max(1e-4f, lift)) * 0.6f;
                            o[TCR] = F.Smooth(0.0f, 0.5f, yr / Math.Max(1e-4f, lift)) * 0.6f;
                            if (s.HeadBob)
                            {
                                // pigeon head bob: thrust forward quickly, then hold still in the world
                                float hp = ph * 2 - F.Floor(ph * 2);
                                float saw = hp < 0.3f ? F.Smooth(0, 1, hp / 0.3f) : 1f - (hp - 0.3f) / 0.7f;
                                o[HF] = (saw - 0.5f) * S * 0.9f;
                                o[NP] = (saw - 0.5f) * 0.15f;
                            }
                            else o[HP] = -step * 0.03f;
                            if (run)
                            {
                                o[BP] = -0.12f; o[NP] -= 0.25f; o[HP] += 0.2f;
                                if (s.Id == "ostrich") { o[WFO] = 0.55f; o[WF] = -0.25f + 0.05f * sway; o[BP] = -0.18f; o[NP] -= 0.25f; o[HP] += 0.2f; o[TP] = 0.2f; }
                            }
                        }
                        break;
                    }
                case BirdLocomotion.Peck:
                    {
                        float c = _peckPhase - F.Floor(_peckPhase);
                        float pk = c < 0.18f ? F.Smooth(0, 1, c / 0.18f) : c < 0.35f ? 1f : 1f - F.Smooth(0.35f, 0.6f, c);
                        o[BP] = -0.3f - 0.2f * pk;
                        o[NP] = -0.5f - 0.55f * pk; o[HP] = -0.3f - 0.4f * pk;
                        o[TP] = 0.25f + 0.1f * pk;
                        o[BY] = -s.HipHeight * 0.1f;
                        o[HY] = (1 - pk) * _lookYaw * 0.3f;
                        break;
                    }
                case BirdLocomotion.Fly:
                case BirdLocomotion.TakeOff:
                case BirdLocomotion.Land:
                    {
                        float ph = _flapPhase * twoPi;
                        float sn = F.Cos(ph);           // +1 at the top of the stroke (phase 0), -1 at the bottom
                        float amp = flapAmp * (m == BirdLocomotion.TakeOff ? 1.2f : m == BirdLocomotion.Land ? 0.8f : 1f);
                        if (!s.CanFly) amp *= 0.8f;
                        float gl = _undGlide;
                        o[POST] = m == BirdLocomotion.TakeOff ? 0.35f : 0f;
                        o[TUCK] = m == BirdLocomotion.Fly ? 1f : m == BirdLocomotion.TakeOff ? F.Smooth(0.15f, 0.8f, _modeTime) * 0.8f : 0.15f;
                        // the downstroke ends ~25% shallower than the upstroke peak, and the hand flexes less, so the wings
                        // never hang straight down below the body (0.1 "pigeon flap" looked broken at the bottom of the stroke)
                        o[WF] = ((sn > 0 ? sn : sn * 0.6f) * amp + 0.14f) * (1 - gl);
                        o[WK] = F.Cos(ph - 0.9f) * amp * 0.25f * (1 - gl);
                        o[WS] = F.Sin(ph) * 0.12f - 0.03f;
                        o[WT] = -F.Sin(ph) * 0.15f;
                        float upFold = s.HalfSpan < 0.4f ? 0.26f : s.HalfSpan < 0.7f ? 0.2f : 0.12f;
                        o[WFO] = F.Lerp(upFold * F.Pow(F.Max(0, -F.Sin(ph)), 1.5f), 1f, gl);
                        o[BY] = -sn * 0.04f * sz * (1 - gl);
                        o[TS] = 0.3f; o[TP] = 0.05f;
                        o[NP] = -0.1f; o[HP] = 0.12f;
                        if (m == BirdLocomotion.TakeOff)
                        {
                            float crouch = 1 - F.Smooth(0.0f, 0.18f, _modeTime);
                            o[BY] -= crouch * s.HipHeight * 0.35f;
                            o[BP] += 0.35f; o[TS] = 0.8f; o[TP] = -0.1f;
                            o[TKY] = -s.Tibia * 1.1f; o[TKZL] = o[TKZR] = -s.Tibia * 0.3f;
                        }
                        if (m == BirdLocomotion.Land)
                        {
                            o[BP] += 0.6f; o[WS] -= 0.35f; o[WF] += 0.25f; o[WT] += 0.25f;
                            o[TS] = 1f; o[TP] = -0.35f;
                            o[TUCK] = 1f; o[TKY] = -(s.Tibia + s.Tarsus) * 0.9f; o[TKZL] = o[TKZR] = s.Tibia * 0.5f;
                            o[TCL] = o[TCR] = -0.3f;
                        }
                        else { o[TCL] = o[TCR] = 0.8f; }
                        break;
                    }
                case BirdLocomotion.Glide:
                    {
                        o[POST] = 0; o[TUCK] = 1; o[WFO] = 0;
                        o[WF] = 0.07f + 0.03f * F.Sin(t * 1.3f);
                        o[WK] = (s.Fingers > 0.5f ? 0.14f : 0.05f) + 0.03f * F.Sin(t * 1.7f + 1f);
                        o[WS] = 0.02f; o[WT] = 0.03f;
                        o[TS] = 0.45f; o[TP] = 0.03f;
                        o[NP] = -0.1f; o[HP] = 0.12f;
                        o[TCL] = o[TCR] = 0.8f;
                        if (!s.CanFly) { o[WFO] = 0.5f; }
                        break;
                    }
                case BirdLocomotion.Hover:
                    {
                        float ph = _flapPhase * twoPi;
                        o[POST] = 0; o[TUCK] = 0.7f; o[WFO] = 0.05f;
                        if (s.Id == "hummingbird")
                        {
                            o[BP] = 0.75f;
                            o[WS] = F.Cos(ph) * 0.9f;           // figure-of-eight: wings sweep forward/back
                            o[WF] = 0.15f + F.Sin(ph * 2) * 0.2f;
                            o[WT] = F.Cos(ph + 1.57f) * 0.7f;
                            o[TS] = 0.7f; o[TP] = -0.2f;
                        }
                        else
                        {
                            o[BP] = 0.55f;
                            o[WF] = F.Cos(ph) * flapAmp * 1.1f + 0.2f;
                            o[WS] = -0.25f; o[WT] = 0.3f;
                            o[WFO] = 0.2f * F.Max(0, -F.Sin(ph));
                            o[TS] = 1f; o[TP] = -0.3f;
                        }
                        o[NP] = -0.25f; o[HP] = -0.3f;
                        o[TKY] = -s.Tibia * 1.0f; o[TKZL] = o[TKZR] = -s.Tibia * 0.2f;
                        break;
                    }
                case BirdLocomotion.Dive:
                    {
                        o[POST] = 0; o[TUCK] = 1; o[WFO] = 0.55f;
                        o[WF] = 0.05f + 0.02f * F.Sin(t * 9f); o[WS] = 0.1f; o[WK] = -0.05f;
                        o[TS] = 0; o[TP] = 0.05f;
                        o[NP] = -0.15f; o[HP] = 0.2f;
                        o[TCL] = o[TCR] = 0.9f;
                        break;
                    }
                case BirdLocomotion.Slide:
                    SlidePose(o, 1f);
                    break;
                case BirdLocomotion.Swim:
                    {
                        float H0 = _model.Parts[_body].Pivot.Y;
                        o[BY] = -H0 + s.BodyBot * 0.55f + F.Sin(t * 1.4f) * 0.004f * sz;
                        o[POST] = 0.2f; o[TUCK] = 1; o[WFO] = 1;
                        float pd = F.Sin(t * 3f) * s.Tibia * 0.5f;
                        o[TKY] = -s.Tibia * 0.6f; o[TKZL] = -s.Tibia * 0.4f + pd; o[TKZR] = -s.Tibia * 0.4f - pd;
                        o[TP] = 0.2f; o[NP] = 0.08f; o[HY] = _lookYaw * 0.6f; o[HP] = _lookPitch;
                        o[BR] = F.Sin(t * 1.1f) * 0.02f;
                        break;
                    }
            }
        }

        // ------------------------------------------------------------------ combat layer
        void UpdateAction(float dt, BirdAnimParams p)
        {
            if (p.Action != _paramAct)
            {
                _paramAct = p.Action;
                if (p.Action != BirdAction.None) { _act = p.Action; _actT = 0; }
            }
            if (p.Action != BirdAction.None && p.ActionTime > 0 && p.Action == _act) _actT = p.ActionTime;
            else _actT += dt;
            float dur = ActionDuration(_act);
            if (_act != BirdAction.None)
            {
                if (dur > 0 && _actT >= dur) _act = BirdAction.None;
                else if (dur <= 0 && p.Action != _act) _act = BirdAction.None; // continuous action released
            }
            if (_act != BirdAction.None) { _shownAct = _act; _shownT = _actT; }
            float target = _act != BirdAction.None ? 1f : 0f;
            float sharp = _shownAct == BirdAction.KnockedOut || _shownAct == BirdAction.Recover ? 6f : 16f;
            _actW = MathXDamp(_actW, target, sharp, dt);
            if (_actW < 0.003f) { _actW = 0; _shownAct = BirdAction.None; return; }
            ActionPose(_shownAct, _shownT, p, _actW);
            float d2 = ActionDuration(_shownAct), ph2 = d2 > 0 ? F.Clamp01(_shownT / d2) : 0f;
            _pose[BEAK] += _actW * ActionBeak(_shownAct, ph2, _shownT);
        }

        /// <summary>Lower-mandible opening (0..1) per combat action.</summary>
        static float ActionBeak(BirdAction a, float ph, float t)
        {
            switch (a)
            {
                case BirdAction.Peck: return Bump(ph, 0.05f, 0.25f, 0.45f) * 0.7f;          // opens on the wind-up, snaps shut on the hit
                case BirdAction.TalonStrike: return Bump(ph, 0.1f, 0.4f, 0.9f) * 0.85f;   // screech
                case BirdAction.ChargeWindup: return 0.45f + 0.15f * F.Sin(t * 9f);
                case BirdAction.Flinch: return Bump(ph, 0f, 0.3f, 1f) * 0.55f;
                case BirdAction.Stunned: return 0.25f + 0.05f * F.Sin(t * 3f);
                case BirdAction.KnockedOut: return 0.35f;
                case BirdAction.Recover: return 0.3f * (1f - ph);
                default: return 0f;
            }
        }

        static float Bump(float x, float a, float b, float c) { return x < b ? F.Smooth(a, b, x) : 1f - F.Smooth(b, c, x); }

        void ActionPose(BirdAction a, float t, BirdAnimParams p, float w)
        {
            var o = _pose;
            var s = _spec;
            float dur = ActionDuration(a);
            float ph = dur > 0 ? F.Clamp01(t / dur) : 0f;
            float dir = p.DodgeDir < 0 ? -1f : 1f;
            bool air = DominantMode == BirdLocomotion.Fly || DominantMode == BirdLocomotion.Glide || DominantMode == BirdLocomotion.Hover || DominantMode == BirdLocomotion.Dive
                || DominantMode == BirdLocomotion.TakeOff || DominantMode == BirdLocomotion.Land;
            switch (a)
            {
                case BirdAction.Peck:
                    {
                        // wind-up (head back), fast strike forward/down, recover
                        float back = Bump(ph, 0f, 0.22f, 0.35f), strike = Bump(ph, 0.25f, 0.42f, 0.85f);
                        o[NP] += w * (0.35f * back - 1.05f * strike);
                        o[HP] += w * (0.15f * back - 0.45f * strike);
                        o[HF] += w * strike * s.HeadLen * 0.35f;
                        o[BP] += w * (0.08f * back - 0.32f * strike);
                        o[BZ] += w * strike * s.BodyLen * 0.12f;
                        o[WFO] -= w * 0.25f * strike; o[WF] += w * 0.25f * strike;
                        o[TP] += w * 0.3f * strike; o[TS] += w * 0.4f * strike;
                        break;
                    }
                case BirdAction.TalonStrike:
                    {
                        // throw legs forward, wings back-swept braking, body pitches up at the strike, toes snap shut
                        float reach = Bump(ph, 0.05f, 0.45f, 0.95f), snap = F.Smooth(0.38f, 0.48f, ph) * (1f - F.Smooth(0.75f, 1f, ph));
                        o[TUCK] = F.Lerp(o[TUCK], 0f, w * reach);
                        float fz = (s.Tibia + s.Tarsus) * 0.9f * reach, fy = -(s.Tibia + s.Tarsus) * 0.2f * reach;
                        o[FLZ] += w * fz; o[FRZ] += w * fz; o[FLY] += w * fy; o[FRY] += w * fy;
                        o[TCL] = F.Lerp(o[TCL], snap, w); o[TCR] = F.Lerp(o[TCR], snap, w);
                        o[BP] += w * 0.55f * reach;
                        o[WFO] = F.Lerp(o[WFO], 0.15f, w * reach); o[WF] = F.Lerp(o[WF], 0.55f, w * reach); o[WS] += w * -0.35f * reach;
                        o[TS] += w * 0.9f * reach; o[TP] += w * -0.25f * reach;
                        o[NP] += w * -0.35f * reach; o[HP] += w * -0.3f * reach;
                        break;
                    }
                case BirdAction.ChargeWindup:
                    {
                        float c = F.Clamp01(p.Charge <= 0 ? Math.Min(1f, t / 1.2f) : p.Charge);
                        float tremble = F.Sin(Time * 47f) * 0.025f * c;
                        if (!air) o[BY] += w * -s.HipHeight * 0.28f * c;
                        o[BP] += w * (-0.12f * c + tremble);
                        o[NP] += w * 0.4f * c; o[HP] += w * -0.2f * c;
                        o[WFO] = F.Lerp(o[WFO], air ? o[WFO] : 0.55f, w * c); o[WF] += w * 0.45f * c * (air ? 0.4f : 1f);
                        o[TS] += w * c; o[TP] += w * 0.2f * c;
                        o[BR] += w * tremble * 0.6f;
                        break;
                    }
                case BirdAction.Flinch:
                    {
                        float k = Bump(ph, 0f, 0.15f, 1f);
                        o[BP] += w * 0.3f * k; o[NP] += w * 0.45f * k; o[HP] += w * 0.3f * k; o[HR] += w * 0.25f * k * dir;
                        o[BX] += w * -dir * s.BodyW * 0.4f * k; o[BR] += w * -dir * 0.2f * k;
                        o[WFO] -= w * 0.35f * k; o[WF] += w * 0.3f * k; o[TS] += w * 0.7f * k;
                        break;
                    }
                case BirdAction.Stunned:
                    {
                        float tt = Time;
                        o[HY] += w * 0.45f * F.Sin(tt * 4.6f); o[HR] += w * 0.35f * F.Cos(tt * 4.6f);
                        o[NP] += w * (0.15f * F.Sin(tt * 3.1f) - 0.2f); o[BR] += w * 0.14f * F.Sin(tt * 2.3f);
                        o[BX] += w * F.Sin(tt * 2.3f) * s.BodyW * 0.25f;
                        o[WFO] = F.Lerp(o[WFO], 0.72f, w); o[WF] += w * -0.3f;
                        o[TP] += w * -0.15f;
                        break;
                    }
                case BirdAction.KnockedOut:
                case BirdAction.Recover:
                    {
                        // lying on its side, legs up, head limp; Recover = get up and shake
                        float k = a == BirdAction.KnockedOut ? 1f : 1f - F.Smooth(0.05f, 0.65f, ph);
                        float shake = a == BirdAction.Recover ? Bump(ph, 0.6f, 0.75f, 1f) : 0f;
                        float H0 = _model.Parts[_body].Pivot.Y;
                        o[BR] = F.Lerp(o[BR], 1.35f, w * k);
                        o[POST] = F.Lerp(o[POST], 0.2f, w * k);
                        o[BY] = F.Lerp(o[BY], -H0 + s.BodyW * 0.95f, w * k);
                        o[BP] = F.Lerp(o[BP], -0.1f, w * k);
                        o[TUCK] = F.Lerp(o[TUCK], 0.6f, w * k);
                        o[TCL] = F.Lerp(o[TCL], 1f, w * k); o[TCR] = F.Lerp(o[TCR], 1f, w * k);
                        o[NP] += w * k * -0.55f; o[HR] += w * k * 0.6f; o[HP] += w * k * -0.3f;
                        o[WFO] = F.Lerp(o[WFO], 0.6f, w * k); o[WF] += w * k * -0.2f;
                        o[TS] += w * k * 0.3f;
                        if (shake > 0) { o[BR] += shake * 0.12f * F.Sin(Time * 40f); o[WF] += shake * 0.12f * F.Sin(Time * 40f); o[WFO] -= shake * 0.2f; o[TS] += shake * 0.5f; }
                        break;
                    }
                case BirdAction.DodgeHop:
                    {
                        float hop = F.Sin(F.Clamp01((ph - 0.12f) / 0.75f) * F.Pi);
                        float crouch = Bump(ph, 0f, 0.1f, 0.2f) + Bump(ph, 0.8f, 0.9f, 1f);
                        o[BY] += w * (hop * Math.Max(s.HipHeight * 0.9f, s.StrideLength * 0.8f) - crouch * s.HipHeight * 0.2f);
                        o[BR] += w * -dir * 0.35f * hop;
                        o[TUCK] = F.Lerp(o[TUCK], 0.7f, w * hop);
                        o[WFO] -= w * 0.55f * hop; o[WF] += w * 0.45f * hop;
                        o[TS] += w * 0.6f * hop; o[NP] += w * 0.2f * hop;
                        break;
                    }
                case BirdAction.BarrelRoll:
                    {
                        float r = F.Smooth(0.05f, 0.9f, ph);
                        o[BR] += w * dir * F.TwoPi * r;
                        o[WFO] = F.Lerp(o[WFO], 0.05f, w); o[WF] = F.Lerp(o[WF], 0.05f, w);
                        o[TS] += w * 0.5f; o[NP] += w * -0.1f;
                        break;
                    }
                case BirdAction.BellySlide:
                    SlidePose(o, w);
                    break;
            }
        }

        /// <summary>Penguin-style belly slide: body flat on the belly, flippers out, feet trailing, head up.</summary>
        void SlidePose(float[] o, float w)
        {
            var s = _spec;
            float H0 = _model.Parts[_body].Pivot.Y;
            float t = Time;
            o[POST] = F.Lerp(o[POST], 0f, w);
            o[BP] = F.Lerp(o[BP], 0.05f, w);
            o[BY] = F.Lerp(o[BY], -H0 + s.BodyBot * 0.85f, w);
            o[TUCK] = F.Lerp(o[TUCK], 1f, w);
            o[TKZL] = F.Lerp(o[TKZL], -s.Tibia * 1.6f, w); o[TKZR] = F.Lerp(o[TKZR], -s.Tibia * 1.6f + F.Sin(t * 6f) * s.Tibia * 0.2f, w);
            o[WFO] = F.Lerp(o[WFO], 0.45f, w); o[WF] = F.Lerp(o[WF], -0.15f + 0.08f * F.Sin(t * 5f), w);
            o[NP] = F.Lerp(o[NP], 0.45f, w); o[HP] = F.Lerp(o[HP], -0.25f, w);
            o[BR] += w * 0.04f * F.Sin(t * 3f);
            o[TP] = F.Lerp(o[TP], 0.1f, w);
        }

        static void FootCycle(float ph, float S, float lift, out float z, out float y)
        {
            float h = ph - F.Floor(ph);
            if (h < 0.5f) { z = F.Lerp(S * 0.5f, -S * 0.5f, h / 0.5f); y = 0; }
            else
            {
                float k = (h - 0.5f) / 0.5f;
                z = F.Lerp(-S * 0.5f, S * 0.5f, F.Smooth(0, 1, k));
                y = F.Sin(k * F.Pi) * lift;
            }
        }

        void RestPose()
        {
            for (int i = 0; i < _model.Parts.Count; i++)
            {
                var part = _model.Parts[i];
                var local = Matrix4x4.CreateTranslation(part.Pivot);
                PartTransforms[i] = part.Parent >= 0 ? local * PartTransforms[part.Parent] : local;
            }
        }

        static Matrix4x4 FromTo(Vector3 a, Vector3 b)
        {
            a = Vector3.Normalize(a); b = Vector3.Normalize(b);
            float d = Vector3.Dot(a, b);
            if (d > 0.99999f) return Matrix4x4.Identity;
            Vector3 axis = Vector3.Cross(a, b);
            if (axis.LengthSquared() < 1e-10f) axis = Vector3.UnitX;
            return Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), F.Acos(d));
        }

        float _air;
        /// <summary>The neck mesh has variants that bend it for flight (near models of some long-necked birds).</summary>
        bool NeckBlends { get { return _neck >= 0 && _model.Parts[_neck].MeshVariants != null; } }

        void Apply()
        {
            var o = _pose;
            var s = _spec;
            var parts = _model.Parts;
            // body
            float pitch = o[BP] + o[POST] * _model.PosturePitch;
            Matrix4x4 bodyRot = Matrix4x4.CreateRotationY(o[BYW]) * Matrix4x4.CreateRotationX(-pitch) * Matrix4x4.CreateRotationZ(o[BR]);
            Vector3 pivot = parts[_body].Pivot + new Vector3(o[BX], o[BY], o[BZ]);
            Matrix4x4 bodyT = bodyRot * Matrix4x4.CreateTranslation(pivot);
            PartTransforms[_body] = bodyT;
            // neck & head (compensate part of the body pitch so the head stays level)
            float comp = -(o[BP] * 0.6f + o[POST] * _model.PosturePitch);
            if (_neck >= 0)
            {
                Matrix4x4 nT = Matrix4x4.CreateRotationX(-(o[NP] + comp * s.NeckShare)) * Matrix4x4.CreateRotationY(o[NY]) * Matrix4x4.CreateTranslation(parts[_neck].Pivot) * bodyT;
                PartTransforms[_neck] = nT;
                Vector3 headPivot = parts[_head >= 0 ? _head : _neck].Pivot;
                if (NeckBlends) { int nv = (int)Math.Round(F.Clamp01(_air) * (parts[_neck].MeshVariants.Length - 1)); PartVariant[_neck] = nv; headPivot = parts[_neck].PivotVariants[nv]; }
                if (_head >= 0)
                {
                    Matrix4x4 hT = Matrix4x4.CreateRotationZ(o[HR]) * Matrix4x4.CreateRotationX(-(o[HP] + comp * (1f - s.NeckShare))) * Matrix4x4.CreateRotationY(o[HY])
                                   * Matrix4x4.CreateTranslation(headPivot + new Vector3(0, 0, o[HF])) * nT;
                    PartTransforms[_head] = hT;
                }
            }
            if (_tail >= 0)
            {
                float spread = 1f + o[TS] * 0.55f;
                PartTransforms[_tail] = Matrix4x4.CreateScale(spread, 1, 1) * Matrix4x4.CreateRotationX(o[TP]) * Matrix4x4.CreateRotationY(o[TYW]) * Matrix4x4.CreateTranslation(parts[_tail].Pivot) * bodyT;
            }
            // wings
            float fold = F.Clamp01(o[WFO]);
            WingFold = fold;
            var fl = _model.FoldLevels;
            int vi = fl != null && fl.Length > 1 ? (int)Math.Round(fold * (fl.Length - 1)) : -1;
            float flapScale = F.Smooth(1f, 0.6f, fold); // folded wings do not flap
            float wf = o[WF] * F.Lerp(1, 0.3f, F.Smooth(0.6f, 1f, fold)), ws = o[WS] * flapScale, wt = o[WT] * flapScale, wk = o[WK] * flapScale;
            for (int side = 0; side < 2; side++)
            {
                int wi = side == 0 ? _wl : _wr, ti = side == 0 ? _wlt : _wrt;
                if (wi < 0) continue;
                float sg = side == 0 ? 1 : -1;
                Matrix4x4 wT = Matrix4x4.CreateRotationX(-wt) * Matrix4x4.CreateRotationY(ws * sg) * Matrix4x4.CreateRotationZ(wf * sg) * Matrix4x4.CreateTranslation(parts[wi].Pivot) * bodyT;
                PartTransforms[wi] = wT;
                PartVariant[wi] = parts[wi].MeshVariants != null ? Math.Min(vi, parts[wi].MeshVariants.Length - 1) : -1;
                if (ti >= 0)
                {
                    var tp = parts[ti];
                    int v2 = tp.MeshVariants != null ? Math.Min(vi, tp.MeshVariants.Length - 1) : -1;
                    PartVariant[ti] = v2;
                    Vector3 wrist = tp.PivotVariants != null && v2 >= 0 ? tp.PivotVariants[v2] : tp.Pivot;
                    PartTransforms[ti] = Matrix4x4.CreateRotationZ(wk * sg) * Matrix4x4.CreateTranslation(wrist) * wT;
                }
            }
            // legs (IK in model space)
            LegIK(_legL, _footL, _toesL, _model.LegL, new Vector3(o[FLX], o[FLY], o[FLZ]), o[TCL], o[TKZL], bodyT, bodyRot);
            LegIK(_legR, _footR, _toesR, _model.LegR, new Vector3(o[FRX], o[FRY], o[FRZ]), o[TCR], o[TKZR], bodyT, bodyRot);
            // lower mandible: hinged at the mouth corner
            if (_beakLow >= 0)
            {
                var bl = parts[_beakLow];
                float open = F.Clamp01(o[BEAK]) * _spec.BeakGape;
                PartTransforms[_beakLow] = Matrix4x4.CreateRotationX(open) * Matrix4x4.CreateTranslation(bl.Pivot) * PartTransforms[bl.Parent];
            }
            // anything else (beak, accessories, extra parts): rigid child of its parent
            for (int i = 0; i < parts.Count; i++)
            {
                if (i == _body || i == _neck || i == _head || i == _tail || i == _wl || i == _wr || i == _wlt || i == _wrt
                    || i == _legL || i == _legR || i == _footL || i == _footR || i == _toesL || i == _toesR || i == _beakLow) continue;
                var part = parts[i];
                var local = Matrix4x4.CreateTranslation(part.Pivot);
                if (part.SwayAmp > 0)
                {
                    // 0.3 secondary motion (phoenix streamers): a travelling wave, stronger in flight
                    bool air = DominantMode == BirdLocomotion.Fly || DominantMode == BirdLocomotion.Glide || DominantMode == BirdLocomotion.Hover
                               || DominantMode == BirdLocomotion.Dive || DominantMode == BirdLocomotion.TakeOff;
                    float amp = part.SwayAmp * (air ? 1.6f : 1f);
                    float ang = amp * F.Sin(Time * part.SwayFreq * F.TwoPi + part.SwayPhase);
                    local = Matrix4x4.CreateFromAxisAngle(part.SwayAxis, ang) * local;
                }
                if (part.PostureLift != 0) local = Matrix4x4.CreateRotationX(part.PostureLift * F.Clamp01(_pose[POST])) * local;
                PartTransforms[i] = part.Parent >= 0 ? local * PartTransforms[part.Parent] : local;
            }
            // LOD frame: 0 idle, 1 walk A, 2 walk B, 3 glide, 4..7 flap, 8 dive, 9 swim
            int lf;
            switch (DominantMode)
            {
                case BirdLocomotion.Walk: case BirdLocomotion.Run: lf = (_walkPhase - F.Floor(_walkPhase)) < 0.5f ? 1 : 2; break;
                case BirdLocomotion.Glide: lf = 3; break;
                case BirdLocomotion.Fly: case BirdLocomotion.TakeOff: case BirdLocomotion.Hover: case BirdLocomotion.Land:
                    lf = 4 + ((int)(FlapPhase * 4) & 3); break;
                case BirdLocomotion.Dive: lf = 8; break;
                case BirdLocomotion.Swim: lf = 9; break;
                default: lf = 0; break;
            }
            LodFrame = lf;
        }

        void LegIK(int leg, int foot, int toes, LegRig rig, Vector3 offset, float curl, float tuckZ, Matrix4x4 bodyT, Matrix4x4 bodyRot)
        {
            if (leg < 0 || rig == null) return;
            var o = _pose;
            var s = _spec;
            Vector3 hip = Vector3.Transform(rig.HipLocal, bodyT);
            Vector3 ground = rig.AnkleRest + offset;
            Vector3 tucked = Vector3.Transform(rig.HipLocal + new Vector3(0, o[TKY], tuckZ), bodyT);
            float tk = F.Clamp01(o[TUCK]);
            Vector3 target = Vector3.Lerp(ground, tucked, tk);
            // keep reachable
            Vector3 d = target - hip;
            float maxL = (rig.Tibia + rig.Tarsus) * 0.995f;
            if (d.Length() > maxL) target = hip + Vector3.Normalize(d) * maxL;
            Vector3 back = Vector3.Normalize(Vector3.Lerp(-Vector3.UnitZ, Vector3.TransformNormal(new Vector3(0, 0.6f, -1f), bodyRot), tk));
            Vector3 heel = MeshKit.TwoBoneJoint(hip, target, rig.Tibia, rig.Tarsus, back);
            PartTransforms[leg] = FromTo(rig.HeelRest - rig.HipRest, heel - hip) * Matrix4x4.CreateTranslation(hip);
            if (foot >= 0) PartTransforms[foot] = FromTo(rig.AnkleRest - rig.HeelRest, target - heel) * Matrix4x4.CreateTranslation(heel);
            if (toes >= 0)
            {
                Matrix4x4 groundRot = Matrix4x4.CreateRotationX(curl * 0.9f);
                Quaternion qa = Quaternion.CreateFromRotationMatrix(groundRot);
                Quaternion qb = Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateRotationX(s.TuckToes + curl * 0.4f) * bodyRot);
                Quaternion qq = Quaternion.Slerp(qa, qb, tk);
                PartTransforms[toes] = Matrix4x4.CreateFromQuaternion(qq) * Matrix4x4.CreateTranslation(target);
            }
        }
    }
}
