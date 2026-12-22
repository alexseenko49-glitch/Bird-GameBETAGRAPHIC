using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Cases
{
    public enum CaseState { Idle, Hover, Shake, Unlock, Open, OpenLoop, Close }

    /// <summary>
    /// Plays the authored motions of a case. Typical opening: Play(Shake) while the server/roll answers, then Play(Unlock); Open and OpenLoop follow
    /// by themselves (AutoOpen). Deterministic for a given sequence of Update calls; Skip() jumps to OpenLoop.
    /// </summary>
    public sealed class CaseAnimator
    {
        public readonly CaseModel Model; public readonly CasePose Pose = new CasePose();
        public CaseState State { get; private set; }
        /// <summary>Seconds in the current state.</summary>
        public float StateTime { get; private set; }
        /// <summary>Continue from Unlock to Open to OpenLoop without further calls (default).</summary>
        public bool AutoOpen = true;
        /// <summary>A lock, latch or seal gave way (index of the click); the lid starts to move; the light bursts out; the opening is finished; the lid closed.</summary>
        public event Action<int> LatchClick;
        public event Action LidOpen, Burst, Opened, Closed;
        /// <summary>0..1..0 flash of the burst, for screen flash, particles, camera kick.</summary>
        public float BurstLevel { get; private set; }
        /// <summary>Progress of the reward rising out of the case, 0 inside .. 1 floating above it.</summary>
        public float RewardRise { get; private set; }

        int _click; bool _lid, _burst; float _hover, _shake, _burstT = 9f;

        public CaseAnimator(string caseId) : this(CaseModels.Get(caseId)) { }
        public CaseAnimator(CaseModel m) { Model = m; State = CaseState.Idle; }

        public bool IsOpen { get { return State == CaseState.OpenLoop; } }
        public float UnlockTime { get { return Model.UnlockTime; } }

        public void Play(CaseState s)
        {
            if (s == State && s != CaseState.Unlock) return;
            State = s; StateTime = 0;
            if (s == CaseState.Unlock) { _click = 0; _lid = _burst = false; Pose.Open = 0; Pose.Unlock = 0; }
            if (s == CaseState.Idle || s == CaseState.Hover || s == CaseState.Shake) { Pose.Unlock = 0; Pose.Open = 0; RewardRise = 0; _burst = _lid = false; }
            if (s == CaseState.Open) Pose.Unlock = 1;
            if (s == CaseState.OpenLoop) { Pose.Unlock = 1; Pose.Open = 1; }
        }

        /// <summary>Straight to the open case (events of the skipped part still fire once).</summary>
        public void Skip()
        {
            if (State == CaseState.OpenLoop) return;
            while (_click < Model.Clicks.Length) { if (LatchClick != null) LatchClick(_click); _click++; }
            if (!_lid) { _lid = true; if (LidOpen != null) LidOpen(); }
            if (!_burst) { _burst = true; _burstT = 0; if (Burst != null) Burst(); }
            Play(CaseState.OpenLoop); RewardRise = 1; if (Opened != null) Opened();
        }

        public void Update(float dt)
        {
            dt = Math.Min(dt, 0.1f); Pose.Time += dt; StateTime += dt; _burstT += dt; float t = StateTime, light = 0f;
            _hover = Approach(_hover, State == CaseState.Hover ? 1f : 0f, dt * 5f);
            // the shake swells: the thing inside wants out
            float want = State == CaseState.Shake ? F.Smooth(0f, 1.1f, t) * (0.55f + 0.45f * Pulse(t, 0.62f)) : State == CaseState.Unlock ? 0.25f * (1f - t / Model.UnlockTime) : 0f;
            _shake = Approach(_shake, want, dt * 6f);
            switch (State)
            {
                case CaseState.Idle: light = 0.03f + 0.02f * F.Sin(Pose.Time * 1.7f); break;
                case CaseState.Hover: light = 0.10f + 0.05f * F.Sin(Pose.Time * 3.1f); break;
                case CaseState.Shake: light = 0.10f + 0.30f * _shake; break;
                case CaseState.Unlock:
                    Pose.Unlock = F.Clamp01(t / Model.UnlockTime); light = 0.15f + 0.30f * Pose.Unlock;
                    while (_click < Model.Clicks.Length && Pose.Unlock >= Model.Clicks[_click]) { if (LatchClick != null) LatchClick(_click); _click++; }
                    if (Pose.Unlock >= 1f && AutoOpen) Play(CaseState.Open);
                    break;
                case CaseState.Open:
                    {
                        if (!_lid) { _lid = true; if (LidOpen != null) LidOpen(); }
                        float x = F.Clamp01(t / Model.OpenTime);
                        // sticks for a moment, flies open, settles
                        Pose.Open = x < 0.16f ? 0.035f * F.Smooth(0f, 0.16f, x) : F.Lerp(0.035f, 1f, 1f - F.Exp(-5.2f * (x - 0.16f) / 0.84f * 1.25f) * F.Cos(5.5f * (x - 0.16f)));
                        if (!_burst && x >= 0.20f) { _burst = true; _burstT = 0; if (Burst != null) Burst(); }
                        RewardRise = F.Smooth(0.30f, 1f, x); light = F.Lerp(0.45f, 1f, F.Smooth(0.1f, 0.4f, x));
                        if (x >= 1f) { State = CaseState.OpenLoop; StateTime = 0; Pose.Open = 1; if (Opened != null) Opened(); }
                        break;
                    }
                case CaseState.OpenLoop: Pose.Open = 1; Pose.Unlock = 1; RewardRise = Approach(RewardRise, 1f, dt * 2f); light = 0.80f + 0.08f * F.Sin(Pose.Time * 2.3f) + 0.05f * F.Sin(Pose.Time * 5.1f); break;
                case CaseState.Close:
                    {
                        float x = F.Clamp01(t / 0.8f), o = 1f - F.Pow(x, 1.7f); Pose.Open = Math.Min(Pose.Open, o); RewardRise = Math.Min(RewardRise, 1f - x); light = 0.7f * o;
                        if (x >= 1f) { Pose.Unlock = Math.Max(0, Pose.Unlock - dt * 2.5f); if (Pose.Unlock <= 0) { State = CaseState.Idle; StateTime = 0; if (Closed != null) Closed(); } }
                        break;
                    }
            }
            if (State != CaseState.Open && State != CaseState.OpenLoop) light = Math.Max(light, Model.IdleLight * (0.85f + 0.10f * F.Sin(Pose.Time * 2.1f) + 0.07f * F.Sin(Pose.Time * 7.7f)) + light * 0.6f);
            BurstLevel = _burst ? F.Smooth(0f, 0.10f, _burstT) * F.Exp(-Math.Max(0, _burstT - 0.10f) * 2.4f) : 0f;
            Pose.Light = Approach(Pose.Light, light, dt * 6f) + BurstLevel * 0.35f * dt * 10f; Pose.Light = Math.Min(Pose.Light, 1.6f);
            Pose.Hover = _hover; Pose.Shake = _shake;
            // whole object: breathing, lift on hover, jolts while shaking, recoil of the burst
            float k = _shake, bob = _hover * 0.022f + 0.004f * F.Sin(Pose.Time * 1.3f) * (1 - k), sq = 1f + 0.035f * BurstLevel;
            float jx = k * 0.012f * F.Sin(Pose.Time * 61f) * F.Sin(Pose.Time * 7.3f), jr = k * 2.6f * F.Sin(Pose.Time * 47f) * F.Sin(Pose.Time * 5.1f + 1f), hop = k * 0.022f * Math.Abs(F.Sin(Pose.Time * 17f));
            Pose.Root = Matrix4x4.CreateScale(sq, 2f - sq, sq) * Matrix4x4.CreateRotationZ(jr * F.Deg) * Matrix4x4.CreateRotationX(jr * 0.6f * F.Deg) * Matrix4x4.CreateTranslation(jx, bob + hop, 0);
        }

        static float Pulse(float t, float period) { float x = t / period; x -= F.Floor(x); return F.Exp(-3.2f * x); }
        static float Approach(float a, float b, float k) { return a + (b - a) * F.Clamp01(k); }

        /// <summary>Draws the case with its present pose into the studio renderer.</summary>
        public void Draw(StudioRenderer r, Silk.NET.OpenGL.GL gl, Matrix4x4 world) { Model.Draw(r, gl, Pose, world); }
        /// <summary>World position of the reward right now (rises with RewardRise).</summary>
        public Vector3 RewardPosition(Matrix4x4 world) { return Vector3.Transform(Model.RewardAnchor + new Vector3(0, 0.62f * RewardRise + 0.015f * F.Sin(Pose.Time * 2.1f) * RewardRise, 0.10f * RewardRise), world); }
    }
}
