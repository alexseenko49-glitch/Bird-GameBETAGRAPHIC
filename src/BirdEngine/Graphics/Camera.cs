using System;
using System.Numerics;

namespace BirdEngine.Graphics
{
    public sealed class Camera
    {
        public Vector3 Position;
        public Vector3 Target = new Vector3(0, 0, 1);
        public Vector3 Up = Vector3.UnitY;
        public float FovDegrees = 70f;
        public float Near = 0.1f;
        public float Far = 600f;
        public float Aspect = 16f / 9f;
        /// <summary>If true (default), SceneRenderer.Begin sets Far from GraphicsSettings.ViewDistance (player setting).
        /// Set false for special cameras (e.g. close-up previews) that manage Far themselves.</summary>
        public bool UseViewDistanceSetting = true;
        /// <summary>Right vector (world space).</summary>
        public Vector3 Right { get { var r = Vector3.Cross(Forward, Up); return r.LengthSquared() > 1e-8f ? Vector3.Normalize(r) : Vector3.UnitX; } }

        public Matrix4x4 View { get { return Matrix4x4.CreateLookAt(Position, Target, Up); } }
        public Matrix4x4 Projection { get { return Matrix4x4.CreatePerspectiveFieldOfView(FovDegrees * (float)Math.PI / 180f, Aspect, Near, DrawFar); } }
        /// <summary>Ground, sea, sky-line landmarks and smoke are drawn up to here; everything else ends at <see cref="Far"/> (view distance setting).
        /// Set by SceneRenderer.Begin.</summary>
        public float BackdropFar;
        /// <summary>Distance of the far clipping plane.</summary>
        public float DrawFar { get { return Math.Max(Far, BackdropFar); } }
        public Vector3 Forward { get { return Vector3.Normalize(Target - Position); } }

        readonly Vector4[] _planes = new Vector4[6];

        /// <summary>Call once per frame before culling.</summary>
        public void UpdateFrustum()
        {
            Matrix4x4 m = View * Projection;
            // Gribb/Hartmann extraction for row-vector matrices.
            _planes[0] = new Vector4(m.M14 + m.M11, m.M24 + m.M21, m.M34 + m.M31, m.M44 + m.M41);
            _planes[1] = new Vector4(m.M14 - m.M11, m.M24 - m.M21, m.M34 - m.M31, m.M44 - m.M41);
            _planes[2] = new Vector4(m.M14 + m.M12, m.M24 + m.M22, m.M34 + m.M32, m.M44 + m.M42);
            _planes[3] = new Vector4(m.M14 - m.M12, m.M24 - m.M22, m.M34 - m.M32, m.M44 - m.M42);
            _planes[4] = new Vector4(m.M13, m.M23, m.M33, m.M43);
            _planes[5] = new Vector4(m.M14 - m.M13, m.M24 - m.M23, m.M34 - m.M33, m.M44 - m.M43);
            for (int i = 0; i < 6; i++)
            {
                var p = _planes[i];
                float l = new Vector3(p.X, p.Y, p.Z).Length();
                _planes[i] = p / l;
            }
        }

        public bool SphereVisible(Vector3 center, float radius)
        {
            for (int i = 0; i < 6; i++)
            {
                var p = _planes[i];
                if (p.X * center.X + p.Y * center.Y + p.Z * center.Z + p.W < -radius) return false;
            }
            return true;
        }
    }
}
