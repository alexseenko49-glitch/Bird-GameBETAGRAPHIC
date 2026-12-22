using System;
using System.Numerics;

namespace BirdGame.Content.Models
{
    /// <summary>Changes one body feather after its colours were chosen (base, middle, tip margin): bars, spots, scallops. t = 0 tail .. 1 breast, up = 1 back .. -1 belly.</summary>
    public delegate void FeatherMark(ref CardStyle st, float t, float up, float rnd);

    /// <summary>
    /// Body, neck and contour plumage of a species built by the realistic builder (goes with BirdHeadProfile). Lengths in metres,
    /// t = 0 tail end .. 1 breast along BirdSpec.BodyLen.
    /// </summary>
    public sealed class BirdBodyProfile
    {
        /// <summary>Half width, height above / below the axis, and height of the axis.</summary>
        public ProfileCurve HalfWidth, Top, Bottom, Axis;
        /// <summary>Neck radius from the body (0) to the head joint (1), plumage-free; Oval = height / width.</summary>
        public ProfileCurve NeckRadius;
        public float NeckOval = 1.05f;
        /// <summary>
        /// No visible neck (owls): instead of a tube, plumage falls from a ring around the head to a ring around the shoulders. Head units of the head
        /// profile, x half width / y / z of the ring at the back, the side and the throat; ShoulderT = where on the body (t) it ends.
        ///  Needs BirdSpec.NeckShare = 1; build it for the standing bird with NeckEnd pointing up.
        /// </summary>
        public Vector3[] Cowl;
        public float ShoulderT = 0.55f;
        /// <summary>Slope of the folded wing tips behind the body: positive = they sink (default), negative = they are carried higher.</summary>
        public float WingTipSink = 0.10f;
        /// <summary>Contour feather length on the breast, belly, back and tail coverts; width / length.</summary>
        public float BreastFeather = 0.045f, BellyFeather = 0.055f, BackFeather = 0.055f, TailCovert = 0.09f, FeatherAspect = 0.62f;
        /// <summary>Tip lift of body feathers (loose plumage = higher).</summary>
        public float Lift = 0.10f;
        /// <summary>Neck hackles: length at the head and at the body end, width / length, lift; and where the last row starts (t).</summary>
        public float HackleHead = 0.03f, HackleBase = 0.07f, HackleAspect = 0.27f, HackleLift = 0.12f, HackleEnd = 0.22f;
        /// <summary>Paler feather margins: 0 = none.</summary>
        public float EdgeLight = 0.35f;
        /// <summary>Slots of the upper / under tail coverts.</summary>
        public string UpperTailCovert = "rump", UnderTailCovert = "undertail";
        /// <summary>Feathered leg: half depth of the thigh, hanging length of its feathers, share of the tarsus that is feathered.</summary>
        public float ThighFeather = 0.055f;
        /// <summary>Share of the tibia that is feathered (waders 0.4, flamingo 0.15), skin below.</summary>
        public float ThighEnd = 1f;
        public FeatherMark Mark, ThighMark;
        /// <summary>Tail feather length factor over -1 (right) .. 0 centre .. 1 (left); null = BirdSpec.TailShape.</summary>
        public Func<float, float> TailLength;
        /// <summary>Middle distance model only: how sleek the few large cards lie, 0 = as the full model (loose plumage) .. 1 = flat and smaller (water birds).</summary>
        public float MidSleek;
        /// <summary>Width of the flight feathers relative to a raptor's.</summary>
        public float FlightWidth = 1f;
        /// <summary>Wing: secondaries' angle to the body axis when folded (degrees, 90 = along it).</summary>
        public float FoldedSecondary = 72f;
        /// <summary>Claw curvature in degrees over its length (raptor 110, songbird 60, duck 30).</summary>
        public float ClawCurve = 110f;
    }
}
