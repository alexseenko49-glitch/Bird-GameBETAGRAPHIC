using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// Surface ids carried in the vertex colour alpha for MaterialKind.Bird (docs/BIRD_REALISM_PLAN.md). The shader reads the id flat per
    /// triangle: never share a vertex between two regions.
    /// </summary>
    public static class BirdSurface
    {
        /// <summary>Solid plumage under the feather cards. UV in feather units: u along the feather flow, v across.</summary>
        public const float Plumage = 1.00f;
        /// <summary>Feather card: u 0 base .. 1 tip, v k .. k+1 across (whole number k = seed of the barb pattern).</summary>
        public const float Feather = 0.90f;
        /// <summary>
        /// Iridescent feather card (pigeon neck, magpie, mallard head, gorget, peafowl); UV as <see cref="Feather"/>. Vertex RGB = the colour seen
        /// face-on in good light; seen at a glancing angle the hue moves towards blue / violet (up to about 80 degrees on the colour wheel).
        /// Strength = saturation of the vertex colour: grey, black or white vertices look like ordinary plumage, so fade out by desaturating.
        /// </summary>
        public const float IridescentFeather = 0.95f;
        /// <summary>Iridescent solid plumage (under the cards, distant models); UV as <see cref="Plumage"/>, colour as <see cref="IridescentFeather"/>.</summary>
        public const float IridescentPlumage = 0.85f;
        /// <summary>Bill and claws: u 0 base .. 1 tip, v around.</summary>
        public const float Keratin = 0.75f;
        /// <summary>Bare skin: cere, lids, gape, legs.</summary>
        public const float Skin = 0.60f;
        /// <summary>Eye: u 0 centre, 0.5 pupil edge, 1 iris edge, &gt; 1 sclera; v = angle / 2 pi.</summary>
        public const float Eye = 0.50f;
        /// <summary>Plain lit surface: accessories, hats, effects.</summary>
        public const float Plain = 0.35f;

        public static Vector4 With(Vector4 c, float id) { c.W = id; return c; }

        /// <summary>Stamps one id on the vertices [from, to) of a mesh.</summary>
        public static void Set(MeshData m, float id, int from = 0, int to = int.MaxValue)
        {
            if (m == null) return;
            var col = m.Colors;
            for (int i = from; i < col.Count && i < to; i++) { var c = col[i]; c.W = id; col[i] = c; }
        }
    }
}
