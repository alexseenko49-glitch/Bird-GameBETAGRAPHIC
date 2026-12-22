using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    public enum FeatherGroup { Primary, Secondary, Tertial, GreaterCovert, MedianCovert, PrimaryCovert, Tail, Crest, Hackle, Plume }
    public enum ToeLayout { Anisodactyl, Zygodactyl, Didactyl, Webbed }
    public enum GaitStyle { Walk, Hop, Waddle, Run, Shuffle }
    public enum BeakStyle { Pointed, Hooked, Needle, Flat, Chisel, Conical }

    /// <summary>Identifies one feather for color functions.</summary>
    public struct FeatherInfo
    {
        public FeatherGroup Group;
        public int Index, Count;
        /// <summary>Index / (Count-1): 0 = innermost (body side / central tail feather), 1 = outermost.</summary>
        public float Frac;
        public int Seed;
    }

    /// <summary>Named plumage colors with fallbacks; overrides recolour whole slot groups.</summary>
    public sealed class BirdPalette
    {
        readonly Dictionary<string, Vector4> _c = new Dictionary<string, Vector4>();
        static readonly Dictionary<string, string> Fallback = new Dictionary<string, string>
        {
            {"rump","back"},{"breast","belly"},{"crown","head"},{"face","head"},{"throat","face"},{"neck","back"},{"nape","neck"},
            {"covert","back"},{"secondary","covert"},{"tertial","secondary"},{"primary","secondary"},{"primary_covert","primary"},
            {"tail","back"},{"tail_tip","tail"},{"undertail","belly"},{"flank","belly"},{"head","back"},{"belly","back"},
            {"beak_tip","beak"},{"beak_lower","beak"},{"cere","beak"},{"claw","beak"},{"thigh","belly"},{"eye_ring","face"},
            {"underwing","secondary"},{"legs","beak"},
        };

        public BirdPalette Set(string name, uint hex) { _c[name] = F.Rgb(hex); return this; }
        public BirdPalette Set(string name, Vector4 c) { _c[name] = c; return this; }
        public bool Has(string name) { return _c.ContainsKey(name); }

        public Vector4 this[string name]
        {
            get
            {
                Vector4 c; string n = name;
                for (int i = 0; i < 8 && n != null; i++)
                {
                    if (_c.TryGetValue(n, out c)) return c;
                    string f; n = Fallback.TryGetValue(n, out f) ? f : null;
                }
                return new Vector4(0.5f, 0.5f, 0.5f, 1);
            }
        }

        public BirdPalette Clone()
        {
            var p = new BirdPalette();
            foreach (var kv in _c) p._c[kv.Key] = kv.Value;
            return p;
        }

        /// <summary>Recolours the slots of a group: the first slot takes the override, the others keep their brightness ratio.</summary>
        public void Recolor(string[] slots, Vector4 color)
        {
            if (slots == null || slots.Length == 0) return;
            float baseLum = Math.Max(0.04f, F.Lum(this[slots[0]]));
            foreach (var s in slots)
            {
                float k = F.Clamp(F.Lum(this[s]) / baseLum, 0.35f, 1.8f);
                var c = F.Mul(color, k);
                _c[s] = new Vector4(F.Clamp01(c.X), F.Clamp01(c.Y), F.Clamp01(c.Z), 1);
            }
        }
    }

    public delegate Vector4 BodyColorFn(BirdPalette p, float t, float up, float side, Vector3 pos);
    public delegate Vector4 HeadColorFn(BirdPalette p, Vector3 n, float up);
    public delegate Vector4 FeatherColorFn(BirdPalette p, FeatherInfo f, float u, float s);

    /// <summary>
    /// Parameters of one species for the shared parametric builder (metres, body-local frame: +Z forward, +Y up).
    /// All 12 species are defined in BirdCatalog.
    /// </summary>
    public sealed class BirdSpec
    {
        public string Id, Name;
        public bool Playable, CanFly = true, Swims;
        public float DisplayScale = 1f;
        public float FlapHz = 5f;
        /// <summary>0..1: tendency to glide between flaps (eagles high, hummingbirds 0).</summary>
        public float GlideTendency = 0.3f;
        /// <summary>Flap bursts with closed-wing glides (woodpecker, magpie): 0..1.</summary>
        public float Undulating;
        public GaitStyle Gait = GaitStyle.Walk;
        public bool HeadBob;
        public float StrideLength = 0.1f;

        // body
        public float BodyLen = 0.2f, BodyW = 0.05f, BodyTop = 0.05f, BodyBot = 0.06f, GirthPos = 0.58f;
        public float BodyEnds = 0.55f, BodySuper = 2.1f, CyRear = 0.0f, CyFront = 0.0f, Breast = 0.25f;
        public float Posture = 15f * F.Deg;
        // neck (in body space)
        public Vector3 NeckBase = new Vector3(0, 0.03f, 0.07f);
        public Vector3 NeckEnd = new Vector3(0, 0.06f, 0.02f);   // offset from base
        public Vector3 NeckBend = new Vector3(0, 0.03f, 0.03f);  // bezier control offset from base
        public float NeckR0 = 0.03f, NeckR1 = 0.02f;
        // head (head-local: origin at the neck end)
        public float HeadLen = 0.05f, HeadW = 0.021f, HeadTop = 0.022f, HeadBot = 0.02f, HeadGirth = 0.42f, HeadFrontTaper = 0.6f;
        public Vector3 HeadCenter = new Vector3(0, 0.012f, 0.012f);
        public float HeadPitch = 0f;
        public float FacialDisc; // owl
        // eyes
        public float EyeR = 0.005f, EyeT = 0.62f, EyeUp = 0.25f, EyeFront = 0f, EyePupil = 0.5f;
        /// <summary>0.3.1 realistic eye placement: distance of the eye centre behind the beak base (feather line), in eye
        /// radii (real birds: about one eye diameter or a bit more behind the bill). &lt;= 0 uses the legacy EyeT/EyeUp.</summary>
        public float EyeGap = 3.4f;
        /// <summary>Eye centre height above the beak base centre, in beak heights (gape line sits below the eye).</summary>
        public float EyeLevel = 0.3f;
        // beak
        public BeakStyle Beak = BeakStyle.Pointed;
        public float BeakLen = 0.018f, BeakW = 0.004f, BeakH = 0.005f, BeakHook = 0.1f, BeakDroop = 8f * F.Deg, BeakT = 0.9f, BeakY = -0.1f;
        // ---- 0.2 high-detail face (BirdQuality.FaceDetail only; lower tiers ignore these)
        /// <summary>Supra-orbital brow ridge (raptors' fierce look): 0..1.</summary>
        public float Brow;
        /// <summary>Serrated cutting edge on the upper mandible (toucan): 0..1.</summary>
        public float BeakSerration;
        /// <summary>Where the beak_tip colour starts along the bill (0..1).</summary>
        public float BeakTipFrom = 0.6f;
        /// <summary>Lower mandible length relative to the upper (hooked bills overhang).</summary>
        public float LowerBeakLen = 0.95f;
        /// <summary>Eyelid / orbital ring colour; W = 0 picks the surrounding head colour.</summary>
        public Vector4 EyeLidColor;
        /// <summary>Max lower-mandible opening (radians) for calls/attacks.</summary>
        public float BeakGape = 24f * F.Deg;
        // crest
        public int CrestCount; public float CrestLen; public float CrestAngle = 35f * F.Deg;
        public int HackleCount; public float HackleLen;
        // wings
        public float HalfSpan = 0.3f, ArmFrac = 0.42f, Chord = 0.1f, PrimaryLen = 0.17f, Fingers = 0f, TipRound = 0.4f;
        public int Primaries = 10, Secondaries = 11;
        public float WingDroop = 0f, FeatherSoft = 0f;
        public float ShoulderX = 0.6f, ShoulderY = 0.45f, ShoulderZ = 0.25f;
        // tail
        public int TailCount = 12; public float TailLen = 0.1f, TailW = 0.02f, TailSpread = 30f * F.Deg, TailShape = 0f, TailDroop = 8f * F.Deg;
        public float TailPlume = 0f;
        // legs
        public float HipHeight = 0.065f, Tibia = 0.045f, Tarsus = 0.03f, LegR = 0.003f, ThighR = 0.008f, HipX = 0.45f, HipY = -0.3f, HipZ = -0.05f;
        public float ToeLen = 0.028f, ClawLen = 0.006f, TalonThick = 1f, FeatheredTarsus = 0f;
        public ToeLayout Toes = ToeLayout.Anisodactyl;

        // ---- 0.3 plumage fluff (BirdPlumage)
        /// <summary>Amount of soft fluff tufts (0 = none, 1 = normal, 2+ = very fluffy).</summary>
        public float Fluff = 1f;
        /// <summary>Tuft length multiplier.</summary>
        public float FluffLen = 1f;
        /// <summary>Hair-like strands instead of feather tufts (kiwi).</summary>
        public bool HairyFluff;
        /// <summary>Optional tuft tip colour (W = 0: none) — e.g. phoenix flame tips.</summary>
        public Vector4 FluffTip;
        /// <summary>Optional second neck control point (offset from NeckBase): cubic S-curved neck (flamingo).</summary>
        public Vector3? NeckBend2;

        // ---- realistic builder (BirdBuilder.Real.cs): set both to convert a species; null = older parametric builder
        /// <summary>Skull, face and bill of the species.</summary>
        public BirdHeadProfile Head;
        /// <summary>Extra upright pitch (radians) while perched, when the tail hangs free below the branch.</summary>
        public float PerchPitch;
        /// <summary>How far the head drops forward in flight (radians): owls carry it upright when they stand and in line with the body when they fly.</summary>
        public float FlightNeck;
        /// <summary>Share of the standing body pitch that the neck joint takes back (the head takes the rest). 1 = neck and head stay level as one piece and the
        /// body turns under them (owls, see BirdBodyProfile.Cowl).</summary>
        public float NeckShare = 0.5f;
        /// <summary>Tail raised while standing (radians), so it clears the ground under an upright body.</summary>
        public float TailRaise;
        /// <summary>Legs in flight: foot below / behind the hip in tibia lengths, and how far the toes swing back (radians).</summary>
        public float TuckY = 0.35f, TuckZ = 0.9f, TuckToes = 1.1f;
        /// <summary>Body, neck and contour plumage.</summary>
        public BirdBodyProfile Body;

        /// <summary>Long necks: how far (radians) the neck is laid forward in the air, the head staying level. 0 = carried as on the ground.</summary>
        public float FlyNeck;
        /// <summary>Neck curve in the air (NeckBend, NeckBend2, NeckEnd of the level body); the near models blend to it instead of using FlyNeck.</summary>
        public Vector3[] FlyNeckPath;
        /// <summary>Species geometry the shared builder does not know (flippers, trains, plumes): called on the finished parts before the
        /// metrics are taken; the detail level is null for the distant model.</summary>
        public Action<BirdModelData, BirdPalette, BirdDetail> Finish;

        public BirdPalette Palette = new BirdPalette();
        public string[] PrimarySlots = { "back" };
        public string[] SecondarySlots = { "covert" };

        public BodyColorFn BodyColor;
        public BodyColorFn NeckColor;
        /// <summary>Optional neck colouring for the high-detail face tiers only (null = NeckColor).</summary>
        public BodyColorFn NeckColorHD;
        public HeadColorFn HeadColor;
        public FeatherColorFn FeatherColor;
        /// <summary>Extra u-breakpoints (crisp bands) per feather group.</summary>
        public Func<FeatherGroup, float[]> FeatherBands;
        /// <summary>Iris / pupil / ring colors.</summary>
        public Vector4 Iris = F.Rgb(0x3A2A1A), EyeRingColor = new Vector4(0, 0, 0, 0);

        public BirdSpec()
        {
            BodyColor = DefaultBody;
            NeckColor = DefaultNeck;
            HeadColor = DefaultHead;
            FeatherColor = DefaultFeather;
        }

        public static Vector4 DefaultBody(BirdPalette p, float t, float up, float side, Vector3 pos)
        {
            Vector4 top = F.Mix(p["rump"], p["back"], F.Smooth(0.15f, 0.5f, t));
            Vector4 bot = F.Mix(p["undertail"], F.Mix(p["belly"], p["breast"], F.Smooth(0.45f, 0.85f, t)), F.Smooth(0.05f, 0.3f, t));
            float k = F.Smooth(-0.35f, 0.25f, up);
            Vector4 c = F.Mix(bot, top, k);
            return F.Mix(c, p["flank"], (1 - F.Abs(up)) * 0.25f * (p.Has("flank") ? 1 : 0));
        }

        public static Vector4 DefaultNeck(BirdPalette p, float t, float up, float side, Vector3 pos)
        {
            Vector4 back = F.Mix(p["back"], p["nape"], F.Smooth(0.2f, 0.9f, t));
            Vector4 front = F.Mix(p["breast"], p["throat"], F.Smooth(0.3f, 0.9f, t));
            return F.Mix(front, back, F.Smooth(-0.4f, 0.3f, up));
        }

        public static Vector4 DefaultHead(BirdPalette p, Vector3 n, float up)
        {
            Vector4 c = F.Mix(p["face"], p["crown"], F.Smooth(0.15f, 0.6f, up));
            c = F.Mix(p["throat"], c, F.Smooth(-0.6f, -0.1f, up));
            return F.Mix(c, p["nape"], F.Smooth(-0.3f, -0.85f, n.Z) * F.Smooth(-0.2f, 0.3f, up));
        }

        public static Vector4 DefaultFeather(BirdPalette p, FeatherInfo f, float u, float s)
        {
            switch (f.Group)
            {
                case FeatherGroup.Primary: return p["primary"];
                case FeatherGroup.Secondary: return p["secondary"];
                case FeatherGroup.Tertial: return p["tertial"];
                case FeatherGroup.GreaterCovert: case FeatherGroup.MedianCovert: return p["covert"];
                case FeatherGroup.PrimaryCovert: return p["primary_covert"];
                case FeatherGroup.Tail: return F.Mix(p["tail"], p["tail_tip"], F.Smooth(0.8f, 0.95f, u));
                case FeatherGroup.Crest: return p["crown"];
                case FeatherGroup.Hackle: return p["throat"];
                default: return p["back"];
            }
        }
    }
}
