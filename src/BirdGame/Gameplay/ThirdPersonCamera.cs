using System;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;

namespace BirdGame.Gameplay
{
    /// <summary>
    /// Third-person orbit camera behind the bird: mouse orbit, smooth follow, wheel zoom, terrain collision,
    /// optional auto-align behind the bird in flight when the mouse is idle.
    /// </summary>
    public sealed class ThirdPersonCamera
    {
        /// <summary>Free way from a point along a direction (GameWorld.SphereCast).</summary>
        public delegate float CastFn(Vector3 from, Vector3 dir, float maxDist, float radius, out bool thick);
        /// <summary>Optional: solid objects between bird and camera.</summary>
        public CastFn Cast;
        /// <summary>Size of the camera; how long a trunk may cover the bird before the camera moves in; how long the way must be free before it moves out.</summary>
        public const float CastRadius = 0.25f, TrunkGrace = 0.25f, ReleaseDelay = 0.3f;
        float _blocked, _free, _objectDist = float.MaxValue;

        public float Yaw;
        public float Pitch = 0.25f;          // radians, positive = looking down at the bird
        public float Distance = 3f;
        public float MinDistance = 1f, MaxDistance = 12f;
        public float Height = 0.6f;
        public Vector3 Position { get; private set; }
        public Vector3 Target { get; private set; }
        Vector3 _smoothTarget;
        float _currentDist;
        float _idle;
        bool _init;

        public void Configure(float baseDistance, float height)
        {
            Distance = baseDistance;
            MinDistance = Math.Max(0.8f, baseDistance * 0.4f);
            MaxDistance = baseDistance * 3f;
            Height = height;
        }

        /// <summary>mouse = pixel delta (already sensitivity-scaled radians), scroll = wheel steps.</summary>
        public void Update(float dt, Vector2 mouse, float scroll, Vector3 birdPos, float birdYaw, bool flying, float speed, Func<float, float, float> groundHeight)
        {
            if (mouse.LengthSquared() > 1e-8f) _idle = 0; else _idle += dt;
            Yaw = MathX.WrapAngle(Yaw - mouse.X);
            Pitch = MathX.Clamp(Pitch + mouse.Y, -0.7f, 1.25f);
            if (Math.Abs(scroll) > 0.01f) Distance = MathX.Clamp(Distance * (float)Math.Pow(0.88, scroll), MinDistance, MaxDistance);
            // in flight, swing behind the bird when the player isn't looking around
            if (flying && _idle > 1.2f) Yaw = MathX.DampAngle(Yaw, birdYaw, 1.2f, dt);

            Vector3 target = birdPos + new Vector3(0, Height, 0);
            if (!_init) { _smoothTarget = target; _currentDist = Distance; _init = true; }
            _smoothTarget = MathX.Damp(_smoothTarget, target, flying ? 14f : 18f, dt);
            float wantDist = Distance * (1f + Math.Min(speed, 30f) / 60f);

            // direction from target to camera
            Vector3 back = -MathX.DirectionFromYawPitch(Yaw, -Pitch);
            // terrain collision: pull the camera in if the ground blocks the view
            float allowed = wantDist;
            for (int i = 1; i <= 8; i++)
            {
                float t = wantDist * i / 8f;
                Vector3 p = _smoothTarget + back * t;
                if (p.Y < groundHeight(p.X, p.Z) + 0.3f) { allowed = Math.Max(MinDistance * 0.5f, t - wantDist / 8f); break; }
            }
            float limit = ObjectLimit(back, wantDist, dt);
            if (allowed < _currentDist) _currentDist = allowed; // the ground: at once
            if (limit < _currentDist) _currentDist = MathX.Damp(_currentDist, limit, 14f, dt);
            else if (Math.Min(limit, allowed) > _currentDist) _currentDist = MathX.Damp(_currentDist, Math.Min(limit, allowed), 4f, dt);
            Vector3 pos = _smoothTarget + back * _currentDist;
            float gh = groundHeight(pos.X, pos.Z) + 0.35f;
            if (pos.Y < gh) pos.Y = gh;
            Position = pos;
            Target = _smoothTarget;
        }

        /// <summary>Largest distance the objects allow. Passing trunks are ignored for a moment and the limit is kept a little after the way is free,
        /// so the camera does not pump in and out while flying through a forest.</summary>
        float ObjectLimit(Vector3 back, float wantDist, float dt)
        {
            if (Cast == null) return float.MaxValue;
            bool thick;
            float d = Cast(_smoothTarget, back, wantDist, CastRadius, out thick);
            if (d < wantDist - 1e-3f)
            {
                _blocked += dt; _free = 0f;
                if (thick || _blocked >= TrunkGrace) _objectDist = Math.Max(0.35f, d);
            }
            else
            {
                _free += dt; _blocked = 0f;
                if (_free >= ReleaseDelay) _objectDist = float.MaxValue;
            }
            return _objectDist;
        }

        public void Snap() { _init = false; _blocked = 0f; _objectDist = float.MaxValue; }

        public void ApplyTo(Camera cam)
        {
            cam.Position = Position;
            cam.Target = Target;
            cam.Up = Vector3.UnitY;
        }

        /// <summary>Horizontal forward direction of the camera.</summary>
        public Vector3 Forward { get { return new Vector3((float)Math.Sin(Yaw), 0, (float)Math.Cos(Yaw)); } }
    }
}
