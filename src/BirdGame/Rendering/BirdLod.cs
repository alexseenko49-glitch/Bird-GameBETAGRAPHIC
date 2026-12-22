using System;
using BirdGame.Content.Models;

namespace BirdGame.Rendering
{
    /// <summary>Detail level a bird is drawn with.</summary>
    public enum BirdLevel { Full = 0, Mid = 1, Far = 2 }

    /// <summary>
    /// Chooses the detail level of every bird except the local player's (always Full). Pure logic, no GL (unit-tested).
    /// Species whose model has an intermediate level (BirdModels.Build(id, app, <see cref="MidModelLod"/>)) switch by their size on
    /// screen, with hysteresis, and share a per-frame triangle budget for Full models. Species without one keep the
    /// distance rule of the older, lighter models. See docs/BIRD_PERF.md.
    /// </summary>
    public sealed class BirdLodPolicy
    {
        /// <summary>lod argument that requests the intermediate model. Species that are not converted answer with the distant model, which <see cref="MidUsable"/> rejects.</summary>
        public const int MidModelLod = BirdModels.MidLod;
        /// <summary>A level is kept until the bird is this much smaller than the size at which it was chosen.</summary>
        public const float Hysteresis = 0.85f;
        const int MidWorthTriangles = 5000, FarModelTriangles = 600;

        /// <summary>Minimum size on screen (pixels) for the Full / Mid model.</summary>
        public float FullPixels, MidPixels;
        /// <summary>At most this many NPCs use Full or Mid models (each costs up to 30 draw calls).</summary>
        public int MaxNear;
        /// <summary>Distance rule for species without an intermediate model.</summary>
        public float LegacyFullDistance;
        /// <summary>Triangles per frame for Full models with an intermediate level, one pass, player's bird excluded.</summary>
        public int FullTriangleBudget;

        float _pixelsPerRadian = 1f;
        int _spent;

        public int FullTrianglesUsed { get { return _spent; } }

        public void Configure(int effectsQuality)
        {
            int q = Math.Max(0, Math.Min(4, effectsQuality));
            FullPixels = new[] { 120f, 100f, 90f, 75f, 65f }[q];
            MidPixels = new[] { 14f, 12f, 11f, 10f, 9f }[q];
            MaxNear = new[] { 12, 20, 32, 44, 44 }[q];
            LegacyFullDistance = new[] { 40f, 40f, 50f, 60f, 60f }[q];
            FullTriangleBudget = new[] { 24000, 60000, 140000, 280000, 350000 }[q]; // 4, 5, 7, 8, 10 birds at the planned model budgets
        }

        /// <summary>Call once per frame, then <see cref="Choose"/> for fighters/players first and NPCs nearest first.</summary>
        public void BeginFrame(float fovDegrees, int screenHeight)
        {
            _spent = 0;
            // clamped: a tiny window must not degrade the birds, a 4K one must not multiply the vertex load
            float h = Math.Max(720, Math.Min(1440, screenHeight));
            _pixelsPerRadian = h / (2f * (float)Math.Tan(fovDegrees * Math.PI / 360.0));
        }

        public float PixelSize(float size, float distance) { return size * _pixelsPerRadian / Math.Max(0.1f, distance); }

        /// <param name="size">Characteristic size of the model (m), see <see cref="ModelSize"/>.</param>
        /// <param name="hasMid">The species has a usable intermediate model.</param>
        /// <param name="npcRank">0 = nearest visible NPC; -1 = a fighter or another player, which never drops to the posed distant model
        /// (it cannot show combat actions).</param>
        public BirdLevel Choose(float size, float distance, int fullTriangles, bool hasMid, int npcRank, BirdLevel previous)
        {
            bool npc = npcRank >= 0;
            if (npc && npcRank >= MaxNear) return BirdLevel.Far;
            if (!hasMid) return !npc || distance < LegacyFullDistance ? BirdLevel.Full : BirdLevel.Far;

            float px = PixelSize(size, distance);
            if (npc && px < MidPixels * (previous <= BirdLevel.Mid ? Hysteresis : 1f)) return BirdLevel.Far;
            bool wasFull = previous == BirdLevel.Full;
            if (px < FullPixels * (wasFull ? Hysteresis : 1f)) return BirdLevel.Mid;
            // fighters and players are visited in no particular order: one right in front of the camera is Full whatever the others used
            if (!npc && px >= FullPixels * 2f) { _spent += fullTriangles; return BirdLevel.Full; }
            // newcomers may only fill part of the budget, so two birds at its edge do not swap every frame
            if (_spent + fullTriangles > (wasFull ? FullTriangleBudget : FullTriangleBudget * Hysteresis)) return BirdLevel.Mid;
            _spent += fullTriangles;
            return BirdLevel.Full;
        }

        /// <summary>
        /// True if the bird casts the shadow of its own model (about 15 draws per cascade); otherwise the instanced distant model casts it
        /// (<see cref="BirdShadows"/>). The distant model has no combat poses, so a bird in action keeps its own.
        /// </summary>
        public bool OwnShadow(float size, float distance, BirdLevel level, BirdAction action)
        {
            if (action != BirdAction.None) return true;
            // the size test only matters for species without an intermediate model: they are Full at any size
            return level == BirdLevel.Full && PixelSize(size, distance) >= FullPixels * Hysteresis;
        }

        public static float ModelSize(BirdModelData m) { return Math.Max(Math.Max(m.Height, m.Length), m.Wingspan * 0.5f); }

        /// <summary>Is the Full model heavy enough for an intermediate level to pay off?</summary>
        public static bool WantsMid(BirdModelData full) { return full.TriangleCount >= MidWorthTriangles; }

        /// <summary>
        /// True if mid is a real intermediate level (between the distant model and half of full) and can be posed by the animator of
        /// full: same parts in the same order, same pivots, same wing variants. Its parts may have no mesh.
        /// </summary>
        public static bool MidUsable(BirdModelData full, BirdModelData mid)
        {
            if (full == null || mid == null || mid.Parts.Count != full.Parts.Count) return false;
            int tris = mid.TriangleCount;
            if (tris <= FarModelTriangles || tris * 2 > full.TriangleCount) return false;
            for (int i = 0; i < full.Parts.Count; i++)
            {
                BirdPart a = full.Parts[i], b = mid.Parts[i];
                if (a.Name != b.Name || (a.Pivot - b.Pivot).LengthSquared() > 1e-6f) return false;
                if ((a.MeshVariants == null ? 0 : a.MeshVariants.Length) != (b.MeshVariants == null ? 0 : b.MeshVariants.Length)) return false;
            }
            return true;
        }
    }
}
