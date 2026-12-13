using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// CONTRACT (owned by the 3D Model agent). Builds procedural bird models.
    /// Species ids — playable: parrot, hummingbird, eagle, raven, ostrich, pigeon.
    ///              NPC: blue_jay, woodpecker, owl, robin, wild_goose, magpie.
    /// Geometry comes from the shared parametric builder (BirdBuilder) driven by per-species BirdSpec parameters (BirdCatalog).
    /// lod 0: playable species at "Hi" quality (&lt;= 6k triangles), NPC species at "Mid" (&lt;= 2.5k); lod 1: distant LOD (&lt;= 600).
    /// Building is CPU-only (no GL calls) — safe on any thread. Cache the result (see BirdModelCache).
    /// </summary>
    public static class BirdModels
    {
        public static readonly string[] Playable = { "parrot", "hummingbird", "eagle", "raven", "ostrich", "pigeon" };
        public static readonly string[] Npc = { "blue_jay", "woodpecker", "owl", "robin", "wild_goose", "magpie" };
        public static readonly string[] AccessoryIds = { "acc_top_hat", "acc_crown", "acc_scarf", "acc_sunglasses", "acc_bow_tie", "acc_flower", "acc_headphones", "acc_party_hat" };

        public static BirdModelData Build(string speciesId, BirdAppearance appearance = null)
        {
            return Build(speciesId, appearance, 0);
        }

        public static BirdModelData Build(string speciesId, BirdAppearance appearance, int lod)
        {
            var spec = BirdCatalog.Get(speciesId);
            var pal = spec.Palette.Clone();
            if (appearance != null)
            {
                if (appearance.PrimaryColor.HasValue) pal.Recolor(spec.PrimarySlots, appearance.PrimaryColor.Value);
                if (appearance.SecondaryColor.HasValue) pal.Recolor(spec.SecondarySlots, appearance.SecondaryColor.Value);
            }
            BirdQuality q = lod >= 1 ? BirdQuality.Low : spec.Playable ? BirdQuality.Hi : BirdQuality.Mid;
            // triangle budgets: playable 6000, NPC 2500, LOD1 600 (accessories excluded)
            int budget = lod >= 1 ? 600 : spec.Playable ? 6000 : 2500;
            var model = BirdBuilder.Build(spec, pal, q, lod);
            for (int i = 0; i < 4 && model.TriangleCount > budget; i++)
            {
                q = q.Reduced();
                model = BirdBuilder.Build(spec, pal, q, lod);
            }
            if (speciesId != null && speciesId != spec.Id) model.SpeciesId = speciesId;
            if (appearance != null)
                foreach (var acc in appearance.Accessories)
                    BirdAccessories.Attach(model, acc, lod >= 1);
            return model;
        }

        /// <summary>Recommended render scale for gameplay (hummingbird 3x, robin 1.6x, others 1x).</summary>
        public static float DisplayScale(string speciesId) { return BirdCatalog.Get(speciesId).DisplayScale; }

        /// <summary>Species wing-beat frequency in Hz.</summary>
        public static float FlapFrequency(string speciesId) { return BirdCatalog.Get(speciesId).FlapHz; }

        public static bool CanFly(string speciesId) { return BirdCatalog.Get(speciesId).CanFly; }

        public static string DisplayName(string speciesId) { return BirdCatalog.Get(speciesId).Name; }

        /// <summary>Utility for model builders: UV-sphere ellipsoid.</summary>
        public static void AddEllipsoid(MeshData m, Vector3 center, Vector3 radii, Vector4 color, int seg = 12, int rings = 8)
        {
            MeshKit.Ellipsoid(m, center, radii, color, seg, rings);
        }
    }
}
