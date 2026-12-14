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
        public static readonly string[] Playable = { "parrot", "hummingbird", "eagle", "raven", "ostrich", "pigeon", "falcon", "snowy_owl", "penguin", "toucan" };
        public static readonly string[] Npc = { "blue_jay", "woodpecker", "owl", "robin", "wild_goose", "magpie", "hawk", "crow", "snow_bunting" };
        public static readonly string[] AccessoryIds = { "acc_top_hat", "acc_crown", "acc_scarf", "acc_sunglasses", "acc_bow_tie", "acc_flower", "acc_headphones", "acc_party_hat" };

        /// <summary>
        /// High-detail tier for the High/Super quality presets: when true, <c>Build(id, app, 0)</c> builds the Ultra
        /// geometry (denser bodies, more feather segments, smoother beaks/eyes/toes; ~2x triangles) and the bird
        /// material uses feather_detail_hi/feather_normal_hi when present. Set it before building models
        /// (GameScene/Settings: true for High and Super). <c>lod = -1</c> forces the Ultra tier regardless.
        /// </summary>
        public static bool HighDetail;

        /// <summary>True when the running engine's SceneRenderer.SuperDetail is set (Super preset); also selects the Ultra tier.</summary>
        public static bool SuperDetail
        {
            get { var e = BirdEngine.Core.Engine.Instance; return e != null && e.Renderer != null && e.Renderer.SuperDetail; }
        }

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
            // lod -1 = the High/Super detail tier (also used for lod 0 when HighDetail is set)
            bool ultra = lod < 0 || (lod == 0 && (HighDetail || SuperDetail));
            if (lod < 0) lod = 0;
            BirdQuality q = lod >= 1 ? BirdQuality.Low : ultra ? (spec.Playable ? BirdQuality.Ultra : BirdQuality.HiFace) : spec.Playable ? BirdQuality.Hi : BirdQuality.Mid;
            // triangle budgets (accessories excluded): playable 6000 (Ultra 16000), NPC 2500 (Ultra 8000), LOD1 600
            int budget = lod >= 1 ? 600 : spec.Playable ? (ultra ? 16000 : 6000) : (ultra ? 8000 : 2500);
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
