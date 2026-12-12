using System;
using System.Numerics;
using BirdEngine.Graphics;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// CONTRACT (owned by the 3D Model agent). Builds procedural bird models.
    /// Species ids — playable: parrot, hummingbird, eagle, raven, ostrich, pigeon.
    ///              NPC: blue_jay, woodpecker, owl, robin, wild_goose, magpie.
    /// TEMPORARY STUB: returns a simple placeholder until the Model agent implements real models.
    /// </summary>
    public static class BirdModels
    {
        public static readonly string[] Playable = { "parrot", "hummingbird", "eagle", "raven", "ostrich", "pigeon" };
        public static readonly string[] Npc = { "blue_jay", "woodpecker", "owl", "robin", "wild_goose", "magpie" };

        public static BirdModelData Build(string speciesId, BirdAppearance appearance = null)
        {
            var m = new BirdModelData { SpeciesId = speciesId };
            var body = new MeshData();
            AddEllipsoid(body, Vector3.Zero, new Vector3(0.1f, 0.1f, 0.16f), new Vector4(0.6f, 0.6f, 0.6f, 1));
            m.Parts.Add(new BirdPart { Name = "body", Parent = -1, Pivot = new Vector3(0, 0.15f, 0), Mesh = body });
            var head = new MeshData();
            AddEllipsoid(head, Vector3.Zero, new Vector3(0.06f, 0.06f, 0.06f), new Vector4(0.6f, 0.6f, 0.6f, 1));
            m.Parts.Add(new BirdPart { Name = "head", Parent = 0, Pivot = new Vector3(0, 0.08f, 0.13f), Mesh = head });
            return m;
        }

        /// <summary>Utility for model builders: UV-sphere ellipsoid.</summary>
        public static void AddEllipsoid(MeshData m, Vector3 center, Vector3 radii, Vector4 color, int seg = 12, int rings = 8)
        {
            int start = m.VertexCount;
            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings, phi = v * (float)Math.PI;
                for (int s = 0; s <= seg; s++)
                {
                    float u = (float)s / seg, th = u * (float)Math.PI * 2;
                    var n = new Vector3((float)(Math.Sin(phi) * Math.Sin(th)), (float)Math.Cos(phi), (float)(Math.Sin(phi) * Math.Cos(th)));
                    var p = center + n * radii;
                    m.AddVertex(p, Vector3.Normalize(n / radii), new Vector2(u, v), color);
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < seg; s++)
                {
                    int a = start + r * (seg + 1) + s, b = a + seg + 1;
                    m.AddTriangle(a, b, a + 1); m.AddTriangle(a + 1, b, b + 1);
                }
        }
    }
}
