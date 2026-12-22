using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// CONTRACT (owned by the 3D Model agent). Builds procedural bird models.
    /// Species ids — playable: parrot, hummingbird, eagle, raven, ostrich, pigeon (+0.2 falcon, snowy_owl, penguin, toucan;
    ///              +0.3 crow, woodpecker, bullfinch, kiwi, flamingo, phoenix).
    ///              NPC: blue_jay, woodpecker, owl, robin, wild_goose, magpie.
    /// Geometry comes from the shared parametric builder (BirdBuilder) driven by per-species BirdSpec parameters (BirdCatalog).
    /// lod 0: playable species at "Hi" quality (&lt;= 6k triangles), NPC species at "Mid" (&lt;= 2.5k); lod 1: distant LOD (&lt;= 600).
    /// Building is CPU-only (no GL calls) — safe on any thread. Cache the result (see BirdModelCache).
    /// </summary>
    public static class BirdModels
    {
        public static readonly string[] Playable = { "parrot", "hummingbird", "eagle", "raven", "ostrich", "pigeon", "falcon", "snowy_owl", "penguin", "toucan",
                                                     /* 0.3 */ "crow", "woodpecker", "bullfinch", "kiwi", "flamingo", "phoenix" };
        /// <summary>Models that no gameplay table uses yet.</summary>
        public static readonly string[] ModelOnly = { "golden_eagle", "barn_owl", "great_horned_owl", "kingfisher", "cardinal", "goldfinch", "blackbird", "blue_tit", "jay" };
        /// <summary>NPC species. crow and woodpecker are playable since 0.3 but NPCs keep using the same models.</summary>
        public static readonly string[] Npc = { "blue_jay", "woodpecker", "owl", "robin", "wild_goose", "magpie", "hawk", "crow", "snow_bunting",
                                                "grey_heron", "mute_swan", "puffin", "peafowl", "mallard", "cormorant", "pheasant" };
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
            string skin = appearance != null ? appearance.Skin : null;
            if (skin != null && BirdSkins.Exists(skin))
            {
                var own = spec.HeadColor;
                BirdSkins.ApplySpec(skin, spec);
                if (spec.Head != null && spec.HeadColor != own) spec.Head.ColorAt = null;
            }
            else skin = null;
            var pal = spec.Palette.Clone();
            if (appearance != null)
            {
                if (appearance.PrimaryColor.HasValue) pal.Recolor(spec.PrimarySlots, appearance.PrimaryColor.Value);
                if (appearance.SecondaryColor.HasValue) pal.Recolor(spec.SecondarySlots, appearance.SecondaryColor.Value);
            }
            if (spec.Head != null && lod != 1)
            {
                var d = lod == MidLod ? BirdDetail.Mid : DetailLevel(spec.Playable, lod < 0);
                var real = BirdBuilder.BuildReal(spec, pal, d);
                if (lod == MidLod) MergeSmallParts(real, skin == null);
                BirdExtras.Apply(real, false);
                foreach (var p in real.Parts)
                    if (p.Name.StartsWith("fx_"))
                    {
                        if (lod == MidLod && !p.Name.StartsWith("fx_streamer")) p.Mesh = null; // keep the slot, drop the small flames
                        BirdSurface.Set(p.Mesh, BirdSurface.Plain);
                    }
                if (skin != null) BirdSkins.ApplyModel(skin, real, lod == MidLod);
                if (appearance != null)
                    foreach (var acc in appearance.Accessories) BirdAccessories.Attach(real, acc, lod == MidLod);
                return real;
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
            // 0.3: soft plumage fluff (merged into body/neck/head/leg meshes; scaled by the graphics preset), species extras, skin
            float fluff = FluffDensity(spec.Playable, lod, ultra);
            if (fluff > 0) BirdPlumage.AddFluff(model, fluff);
            BirdExtras.Apply(model, lod >= 1);
            if (lod == 1 && spec.Finish != null) spec.Finish(model, pal, null);
            StampLegacy(model);
            if (skin != null) BirdSkins.ApplyModel(skin, model, lod >= 1);
            if (appearance != null)
                foreach (var acc in appearance.Accessories)
                    BirdAccessories.Attach(model, acc, lod >= 1);
            return model;
        }

        /// <summary>lod argument of the middle-distance model of realistic species (same parts and pivots as the full one, about 3k triangles).</summary>
        public const int MidLod = 2;

        /// <summary>
        /// Middle distance: fewer draw calls. Small parts are baked into their parent in rest pose and keep an empty slot, so the part list, the
        /// pivots and the wing variants still match the full model. Lost at this distance: bill opening, wing-tip flex, toe curl.
        /// </summary>
        static void MergeSmallParts(BirdModelData m, bool bill)
        {
            foreach (var name in bill ? new[] { "beak", "beak_lower", "toes_l", "toes_r" } : new[] { "toes_l", "toes_r" }) // skins texture the head part, not the bill
            {
                int i = m.IndexOf(name); if (i < 0) continue;
                var p = m.Parts[i]; m.Parts[p.Parent].Mesh.Append(p.Mesh, System.Numerics.Matrix4x4.CreateTranslation(p.Pivot));
                p.Mesh = null;
            }
            foreach (var name in new[] { "wing_l_tip", "wing_r_tip" })
            {
                int i = m.IndexOf(name); if (i < 0) continue;
                var p = m.Parts[i]; var arm = m.Parts[p.Parent];
                for (int v = 0; v < p.MeshVariants.Length; v++)
                {
                    arm.MeshVariants[v].Append(p.MeshVariants[v], System.Numerics.Matrix4x4.CreateTranslation(p.PivotVariants[v]));
                    p.MeshVariants[v] = null;
                }
                p.Mesh = null; // arm.Mesh is its rest variant and already has the tip
            }
        }

        /// <summary>Forces a detail level of the realistic builder (tools/tests); null = by graphics preset.</summary>
        public static BirdDetail DetailOverride;

        /// <summary>Detail level by graphics preset. The anatomy is the same everywhere, and NPC species use the preset's own level: BirdLodPolicy
        /// limits how many of them are drawn in full.</summary>
        public static BirdDetail DetailLevel(bool playable, bool forceHigh)
        {
            if (DetailOverride != null) return DetailOverride;
            var e = BirdEngine.Core.Engine.Instance;
            var g = e != null && e.Settings != null ? e.Settings.Graphics : null;
            int l = forceHigh ? 2 : 1;
            if (g != null)
            {
                switch (g.Preset)
                {
                    case BirdGame.Common.GraphicsPreset.Low: l = 0; break;
                    case BirdGame.Common.GraphicsPreset.Medium: l = 1; break;
                    case BirdGame.Common.GraphicsPreset.High: l = 2; break;
                    case BirdGame.Common.GraphicsPreset.Custom: l = Math.Max(0, Math.Min(3, g.EffectsQuality)); break;
                    default: l = 3; break;
                }
                if (forceHigh) l = Math.Max(l, 2);
            }
            return l == 0 ? BirdDetail.Low : l == 1 ? BirdDetail.Medium : l == 2 ? BirdDetail.High : BirdDetail.Top;
        }

        /// <summary>Surface ids for the older builder: plumage everywhere, except bills, feet and (non-feather) extras.</summary>
        static void StampLegacy(BirdModelData model)
        {
            foreach (var p in model.Parts)
            {
                if (p.Name == "beak" || p.Name == "beak_lower") BirdSurface.Set(p.Mesh, BirdSurface.Plain);
                else if (p.Name.StartsWith("toes") || p.Name.StartsWith("foot")) BirdSurface.Set(p.Mesh, BirdSurface.Skin);
                else if (p.Name == "head" && p.EyeTo > p.EyeFrom) BirdSurface.Set(p.Mesh, BirdSurface.Plain, p.EyeFrom, p.EyeTo);
                else if (p.Name.StartsWith("fx_") || p.Name.StartsWith("acc_")) BirdSurface.Set(p.Mesh, BirdSurface.Plain);
            }
        }

        /// <summary>Overrides the fluff density (null = derive from the graphics preset). Tests/tools only.</summary>
        public static float? FluffOverride;

        /// <summary>
        /// Plumage fluff density for a model build: Low preset 0.2 (~85 tufts ≈ 170 tris), Medium 0.75, High 1.2, Ultra 1.6,
        /// Super/Extreme 2.2 (Custom: by EffectsQuality); NPC species x0.6; distant LOD 0. Without an engine (tools/tests) 1.
        /// </summary>
        public static float FluffDensity(bool playable, int lod, bool ultra)
        {
            if (lod >= 1) return 0f;
            float d;
            if (FluffOverride.HasValue) d = FluffOverride.Value;
            else
            {
                var e = BirdEngine.Core.Engine.Instance;
                var g = e != null && e.Settings != null ? e.Settings.Graphics : null;
                if (g == null) d = ultra ? 1.6f : 1f;
                else
                {
                    switch (g.Preset)
                    {
                        case BirdGame.Common.GraphicsPreset.Low: d = 0.2f; break;
                        case BirdGame.Common.GraphicsPreset.Medium: d = 0.75f; break;
                        case BirdGame.Common.GraphicsPreset.High: d = 1.2f; break;
                        case BirdGame.Common.GraphicsPreset.Ultra: d = 1.6f; break;
                        case BirdGame.Common.GraphicsPreset.Super: case BirdGame.Common.GraphicsPreset.Extreme: d = 2.2f; break;
                        default:
                            int q = g.EffectsQuality;
                            d = q <= 0 ? 0.2f : q == 1 ? 0.75f : q == 2 ? 1.2f : q == 3 ? 1.8f : 2.2f; break;
                    }
                }
            }
            if (!playable) d *= 0.6f;
            return d;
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
