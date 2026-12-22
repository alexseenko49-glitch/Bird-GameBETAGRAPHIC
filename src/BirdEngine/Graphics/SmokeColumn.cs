using System;
using System.Numerics;

namespace BirdEngine.Graphics
{
    /// <summary>Mesh for MaterialKind.Smoke: camera-facing puffs that rise from a vent, drift with the wind and grow. All motion is in the shader.</summary>
    public static class SmokeColumn
    {
        /// <param name="puffs">20-40 for steam, 60-90 for a tall ash plume.</param>
        /// <param name="material">Its Smoke* values decide path and size (also needed here for the bounds).</param>
        public static MeshData Build(Vector3 vent, float ventRadius, int puffs, int seed, Material material)
        {
            var m = new MeshData();
            var r = new Random(seed);
            float reach = Math.Abs(material.SmokeDrift) + material.SmokeRadius.Y;
            for (int i = 0; i < puffs; i++)
            {
                float a = (float)(r.NextDouble() * Math.PI * 2), d = ventRadius * (float)Math.Sqrt(r.NextDouble());
                Vector3 c = vent + new Vector3((float)Math.Cos(a) * d, 0, (float)Math.Sin(a) * d);
                // normal: x = start of the life cycle, y = seed, z = size factor
                var n = new Vector3((i + (float)r.NextDouble() * 0.7f) / puffs, (float)r.NextDouble(), 0.75f + 0.5f * (float)r.NextDouble());
                float tone = 0.85f + 0.3f * (float)r.NextDouble();
                var col = new Vector4(tone, tone, tone, 1f);
                int b = m.AddVertex(c, n, new Vector2(-1, -1), col);
                m.AddVertex(c, n, new Vector2(1, -1), col); m.AddVertex(c, n, new Vector2(1, 1), col); m.AddVertex(c, n, new Vector2(-1, 1), col);
                m.AddQuad(b, b + 1, b + 2, b + 3);
            }
            // two unused vertices give the culling sphere its real size
            m.AddVertex(vent - new Vector3(reach, material.SmokeRadius.X, reach), Vector3.UnitY, Vector2.Zero, Vector4.One);
            m.AddVertex(vent + new Vector3(reach, material.SmokeHeight + material.SmokeRadius.Y, reach), Vector3.UnitY, Vector2.Zero, Vector4.One);
            return m;
        }
    }
}
