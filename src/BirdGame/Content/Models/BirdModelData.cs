using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// CONTRACT (owned by the 3D Model agent). A bird is a small hierarchy of rigid parts animated by BirdAnimator.
    /// Standard part names: "body" (root, index 0), "neck", "head", "beak", "tail", "wing_l", "wing_l_tip", "wing_r", "wing_r_tip",
    /// "leg_l", "leg_r". Accessory parts (cosmetics) are named "acc_*" and parented to head or body.
    /// Model space: +Y up, +Z forward (beak points +Z), origin on the ground between the feet. Units: metres.
    /// Vertex colors carry the plumage colors; the feather detail texture (greyscale) is multiplied on top.
    /// </summary>
    public sealed class BirdPart
    {
        public string Name;
        /// <summary>Index of the parent part, -1 for the root.</summary>
        public int Parent = -1;
        /// <summary>Pivot position in the parent's space (rest pose).</summary>
        public Vector3 Pivot;
        /// <summary>Geometry relative to the pivot.</summary>
        public MeshData Mesh;
        /// <summary>Optional alternative meshes (wing fold levels; index = round(fold * (n-1))). Null for rigid parts.</summary>
        public MeshData[] MeshVariants;
        /// <summary>Optional pivot per variant (wing tips: wrist position per fold level).</summary>
        public Vector3[] PivotVariants;

        // ---- 0.3 (plumage fluff, skins, phoenix)
        /// <summary>Triangles of the base surface (body/neck/head/leg loft) at the start of Mesh; fluff tufts are scattered on them.</summary>
        public int SurfaceTris;
        /// <summary>Vertices of the base surface (first SurfaceVerts of Mesh), and the vertex range [FluffFrom, FluffTo) of the fluff tufts.</summary>
        public int SurfaceVerts, FluffFrom = -1, FluffTo = -1;
        /// <summary>Vertex range of the eyes in the head mesh (older builder).</summary>
        public int EyeFrom, EyeTo;
        /// <summary>Additive emissive colour of this part (linear RGB; W unused). Zero = no glow. Drawn with a per-part material clone.</summary>
        public Vector3 Glow;
        /// <summary>0..1 flame flicker of the glow (pulse + noise) — phoenix.</summary>
        public float GlowFlicker;
        /// <summary>Secondary-motion sway (radians) of a rigid extra part around SwayAxis (part-local), e.g. phoenix tail streamers.</summary>
        public float SwayAmp, SwayFreq, SwayPhase;
        public Vector3 SwayAxis = Vector3.UnitX;
        /// <summary>Raise (radians about local X, scaled by the standing-posture weight) so long trailing parts clear the ground when standing.</summary>
        public float PostureLift;
    }

    public sealed class BirdModelData
    {
        public string SpeciesId;
        public readonly List<BirdPart> Parts = new List<BirdPart>();
        /// <summary>Standing height (m) — used for camera framing and nameplates.</summary>
        public float Height = 0.3f;
        /// <summary>Beak-to-tail length (m) — used for collision radius.</summary>
        public float Length = 0.35f;
        /// <summary>Wingspan (m).</summary>
        public float Wingspan = 0.5f;

        /// <summary>Recommended render scale for gameplay visibility (hummingbird/robin are tiny in reality).</summary>
        public float DisplayScale = 1f;
        /// <summary>Species wing-beat frequency (Hz) at FlapRate 1.</summary>
        public float FlapFrequency = 5f;
        public bool CanFly = true;
        /// <summary>0 = full detail, 1 = distant LOD.</summary>
        public int Lod;
        /// <summary>Rest body pitch (nose up, radians) when standing.</summary>
        public float PosturePitch;
        /// <summary>Fold value of each wing mesh variant (0 = spread, 1 = folded).</summary>
        public float[] FoldLevels;
        public BirdSpec Spec;
        public BirdPalette Palette;
        public LoftShape Body;
        public LegRig LegL, LegR;
        public BirdAnchors Anchors;

        /// <summary>Made by the realistic builder: feather cards and BirdSurface ids; false = older builder (plumage id everywhere).</summary>
        public bool Realistic;

        // ---- 0.3 skins / plumage
        /// <summary>Applied skin id (null = none).</summary>
        public string SkinId;
        /// <summary>Optional pattern texture for the skin (asset path; may not exist — then palette only).</summary>
        public string SkinTexture;
        /// <summary>Whole-bird additive emissive (skins: acid, ghost, galaxy...).</summary>
        public Vector3 SkinGlow;
        /// <summary>Whole-bird opacity (&lt; 1 = ghost skin).</summary>
        public float SkinOpacity = 1f;
        /// <summary>&gt;= 0: metallic look (robot skin) — Metallic value; roughness is lowered.</summary>
        public float SkinMetallic = -1f;
        /// <summary>Number of plumage fluff tufts added (0 on Low / distant LOD).</summary>
        public int FluffTufts;

        public int TriangleCount
        {
            get
            {
                int n = 0;
                foreach (var p in Parts) if (p.Mesh != null) n += p.Mesh.TriangleCount;
                return n;
            }
        }

        public int IndexOf(string name)
        {
            for (int i = 0; i < Parts.Count; i++) if (Parts[i].Name == name) return i;
            return -1;
        }
    }

    /// <summary>Cosmetic overrides from the shop (feather colors + accessories).</summary>
    public sealed class BirdAppearance
    {
        /// <summary>Replaces the main plumage color if set.</summary>
        public Vector4? PrimaryColor;
        /// <summary>Replaces the secondary (wing/accent) color if set.</summary>
        public Vector4? SecondaryColor;
        /// <summary>Accessory ids: acc_top_hat, acc_crown, acc_scarf, acc_sunglasses, acc_bow_tie, acc_flower, acc_headphones, acc_party_hat.</summary>
        public readonly List<string> Accessories = new List<string>();
        /// <summary>0.3: skin id (see BirdSkins.Ids, e.g. "skin_hummingbird_galaxy"); null = default look. Applied on top of the
        /// species model; feather colours and accessories still apply.</summary>
        public string Skin;
    }

    public enum BirdLocomotion { Idle, Walk, Run, TakeOff, Fly, Glide, Hover, Dive, Land, Peck, Swim, Perched, /* 0.2: */ Slide }

    /// <summary>
    /// Combat / reaction actions layered over the locomotion pose (0.2). One-shots play once (Peck 0.35 s, TalonStrike 0.6 s,
    /// Flinch 0.35 s, DodgeHop 0.45 s, BarrelRoll 0.6 s, Recover 1.0 s; see BirdAnimator.ActionDuration); continuous actions
    /// (ChargeWindup, Stunned, KnockedOut, BellySlide) are held while BirdAnimParams.Action keeps them.
    /// </summary>
    public enum BirdAction { None, Peck, TalonStrike, ChargeWindup, Flinch, Stunned, KnockedOut, Recover, DodgeHop, BarrelRoll, BellySlide }

    /// <summary>Inputs for BirdAnimator, set by gameplay every frame.</summary>
    public struct BirdAnimParams
    {
        public BirdLocomotion Mode;
        /// <summary>Horizontal speed in m/s (drives walk cycle rate).</summary>
        public float Speed;
        /// <summary>Wing-beat speed multiplier (1 = species default).</summary>
        public float FlapRate;
        /// <summary>Banking angle in radians (positive = rolling right).</summary>
        public float Bank;
        /// <summary>Body pitch in radians (positive = nose up).</summary>
        public float Pitch;
        /// <summary>0..1 alertness: raises head, tightens posture.</summary>
        public float Alert;
        /// <summary>Head yaw in radians relative to body (looking around).</summary>
        public float HeadYaw;

        // ---- 0.2 combat layer (all optional; default = no action)
        /// <summary>Current combat/reaction action. A one-shot starts when this value changes (or use BirdAnimator.Trigger);
        /// continuous actions last while set. Network sync: send Action + ActionTime.</summary>
        public BirdAction Action;
        /// <summary>Seconds since the action started (0 = let the animator time it itself). Lets remote birds play in sync.</summary>
        public float ActionTime;
        /// <summary>0..1 charge level for ChargeWindup (crouch depth, raised wings, tremble).</summary>
        public float Charge;
        /// <summary>Dodge direction: -1 = to the bird's left, +1 = right (DodgeHop / BarrelRoll).</summary>
        public float DodgeDir;
        /// <summary>0..1 lower-mandible opening (calls, eating). Added to the opening driven by actions and BirdAnimator.Call().
        /// Only the high-detail tier has a separate lower mandible; other tiers ignore it.</summary>
        public float BeakOpen;
    }
}
