using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>Smooth curve through key points (monotone cubic by default: never overshoots), baked to a table for fast evaluation.</summary>
    public sealed class ProfileCurve
    {
        const int N = 128;
        readonly float _x0, _inv;
        readonly float[] _t = new float[N + 1];

        /// <param name="keys">x0, y0, x1, y1, ... with growing x.</param>
        public ProfileCurve(params float[] keys) : this(true, keys) { }

        public ProfileCurve(bool monotone, params float[] keys)
        {
            int n = keys.Length / 2;
            var x = new float[n]; var y = new float[n]; var m = new float[n];
            for (int i = 0; i < n; i++) { x[i] = keys[i * 2]; y[i] = keys[i * 2 + 1]; }
            var d = new float[Math.Max(1, n - 1)];
            for (int i = 0; i < n - 1; i++) d[i] = (y[i + 1] - y[i]) / (x[i + 1] - x[i]);
            for (int i = 0; i < n; i++)
            {
                if (i == 0) m[i] = d[0];
                else if (i == n - 1) m[i] = d[n - 2];
                else
                {
                    float h0 = x[i] - x[i - 1], h1 = x[i + 1] - x[i];
                    m[i] = (d[i - 1] * h1 + d[i] * h0) / (h0 + h1);
                    if (monotone)
                    {
                        if (d[i - 1] * d[i] <= 0) m[i] = 0;
                        else { float lim = 3f * Math.Min(Math.Abs(d[i - 1]), Math.Abs(d[i])); m[i] = F.Clamp(m[i], -lim, lim); }
                    }
                }
            }
            _x0 = x[0]; float x1 = x[n - 1];
            _inv = x1 > _x0 ? N / (x1 - _x0) : 0;
            int k = 0;
            for (int i = 0; i <= N; i++)
            {
                float v = _x0 + (x1 - _x0) * i / N;
                while (k < n - 2 && v > x[k + 1]) k++;
                if (n < 2) { _t[i] = y[0]; continue; }
                float h = x[k + 1] - x[k], t = (v - x[k]) / h, t2 = t * t, t3 = t2 * t;
                _t[i] = (2 * t3 - 3 * t2 + 1) * y[k] + (t3 - 2 * t2 + t) * h * m[k] + (-2 * t3 + 3 * t2) * y[k + 1] + (t3 - t2) * h * m[k + 1];
            }
        }

        public float At(float x)
        {
            float f = (x - _x0) * _inv;
            if (f <= 0) return _t[0];
            if (f >= N) return _t[N];
            int i = (int)f; f -= i;
            return _t[i] + (_t[i + 1] - _t[i]) * f;
        }
    }

    /// <summary>A group of long feathers standing out of the head plumage: crest, ear tufts, eyebrow plumes. Positions in head units.</summary>
    public sealed class BirdTuft
    {
        /// <summary>Roots run from (z, angle) From to To; angle in degrees from the crown (0) to the left side (90). Mirror repeats them on the right.</summary>
        public Vector2 From, To;
        public bool Mirror = true;
        public int Count = 5;
        /// <summary>Length at the first and last feather, width / length.</summary>
        public float LenFrom = 1f, LenTo = 1f, Aspect = 0.25f, Taper = 0.35f;
        /// <summary>Direction of the feathers (head units), random spread (radians) and how much they bend towards Bend over their length.</summary>
        public Vector3 Dir = new Vector3(0, 0.6f, -1f), Bend = new Vector3(0, -0.3f, 0);
        public float Spread = 0.15f;
        /// <summary>Palette slots at the base and the tip; null = plumage colour of the head there.</summary>
        public string BaseSlot, TipSlot;
    }

    /// <summary>
    /// The skull, face and bill of one species, written down from side, top and front photographs. This is what makes a species' head its own;
    /// BirdHeadBuilder turns it into geometry. Assign it to BirdSpec.Head to convert a species to the realistic builder.
    ///
    /// Frame: "head units" U (Scale metres each, so any photo grid can be used), origin on the line between the eyes, z forward (towards the
    /// bill tip), y up, x to the bird's left. A practical grid: 1 U = the width of 3.5 pupils, or simply 100 px of the reference photo.
    /// All curves describe the plumage-free surface; the feather cards add their own thickness.
    ///
    /// How to get the common shapes (everything not mentioned may stay at its default):
    ///  * Small songbird (round head, no brow): leave BrowY/BrowOut alone (no ledge), UpperLid = LowerLid = 1, LidSlant = 0 (round eye), dark Iris,
    ///    LipBack = 0.02 or 0 (no fleshy gape), CereTop = CereSide = CereEdge = 0 (no cere), Bristles = 5..8 (fine hairs at the gape).
    ///  * Long S-shaped neck: BirdSpec.NeckEnd + NeckBend + NeckBend2 (two control points, offsets from NeckBase), radius in
    ///    BirdBodyProfile.NeckRadius; hackles follow the curve. Give short HackleHead/HackleBase lengths.
    ///  * Owl: EyeForward &gt;= 50 switches to eyes that sit in the FRONT of the face; EyeX is then the sideways position and EyeFrontZ the z of the
    ///    cornea. Put the dish, rim and bill ridge into Warp, the radial feather pattern into Flow. See SpeciesModels.Owls.cs.
    ///  * Flat or spatulate bill: low CulmenY over TomiumY, wide BillWidth, BillSquare 2.6+. BillWidth must run to about 0 at u = 1 (let it drop
    ///    between 0.95 and 1 for a blunt tip): the tip is not capped.
    ///  * Huge bill or casque: just draw it in CulmenZ/CulmenY; bands and patches with BillColor / LowerColor (u, h) -&gt; colour.
    ///  * Knob, comb, wattle, bump: Warp (moves surface points, head units); bare coloured skin anywhere: BareSkin + BareColor.
    ///  * Crest, ear tufts, eyebrow plumes: Tufts.
    ///  * Leg with a bare tibia: BirdBodyProfile.ThighEnd; webbed or two-toed feet: BirdSpec.Toes. Tail outline: TailShape or BirdBodyProfile.TailLength.
    ///  * Marks on single body feathers (bars, spots, scallops): BirdBodyProfile.Mark.
    /// </summary>
    public sealed class BirdHeadProfile
    {
        /// <summary>Metres per head unit.</summary>
        public float Scale = 0.02f;
        /// <summary>Where the neck joint sits in head units (part-local origin of the head).</summary>
        public Vector2 NeckJoint = new Vector2(-1.7f, -0.8f);   // (z, y)

        // ---- skull: functions of z (head units)
        /// <summary>z of the closed back of the head and of the feather line where the bill begins.</summary>
        public float ZBack = -3.3f, ZBill = 1.6f;
        /// <summary>Crown line, throat line, half width, and height of the widest point.</summary>
        public ProfileCurve Crown, Throat, HalfWidth, WidestY;
        /// <summary>Superellipse exponents of the upper / lower half of the section (2 = ellipse, higher = flatter top and squarer temples).</summary>
        public ProfileCurve SquareTop = new ProfileCurve(0, 2.1f, 1, 2.1f), SquareBottom = new ProfileCurve(0, 2f, 1, 2f);

        // ---- face
        /// <summary>Lower edge of the brow (y over z) and how far it overhangs the eye (raptors ~0.15, songbirds ~0.02).</summary>
        public ProfileCurve BrowY = new ProfileCurve(-3f, 0.45f, 3f, 0.45f), BrowOut = new ProfileCurve(-3f, 0f, 3f, 0f);
        /// <summary>Mouth line on the side of the head from the gape corner to the bill.</summary>
        public ProfileCurve MouthY;
        /// <summary>z of the gape corner (behind 0 = reaches back under the eye).</summary>
        public float GapeZ = -0.2f;
        /// <summary>Half height of the fleshy lips at the gape corner and at the bill; 0 = none.</summary>
        public float LipBack = 0.05f, LipFront = 0.13f, LipOut = 0.06f;
        /// <summary>Depth of the orbit, depth of the hollow in front of the eye, bulge of the cheek.</summary>
        public float OrbitDepth = 0.3f, LoreDepth = 0.15f, CheekOut = 0.08f;
        /// <summary>Skin between eye and bill is bare (raptors, herons, parrots...).</summary>
        public bool BareLores;
        public Vector4 LoreColor, LoreColorEye;
        /// <summary>How densely bristles cover bare lores (0.25 = bald eagle, 0.8 = nearly closed).</summary>
        public float LoreBristles = 0.25f;

        /// <summary>Bare skin besides the lores: true where no feathers grow (head units), with its colour.</summary>
        public Func<Vector3, bool> BareSkin;
        public Func<Vector3, Vector4> BareColor;
        /// <summary>Last step of the head shape: moves surface points (head units). Knobs, combs, facial discs. Must be symmetrical in x.</summary>
        public Func<Vector3, Vector3> Warp;
        /// <summary>Hair-like bristles at each gape corner; length in head units.</summary>
        public int Bristles;
        public float BristleLen = 0.6f;
        /// <summary>Crests, ear tufts, plumes.</summary>
        public BirdTuft[] Tufts;

        // ---- eye
        /// <summary>Forward-facing eyes (EyeForward &gt;= 50): z of the cornea apex. The y of the eye stays 0.</summary>
        public float EyeFrontZ = 0f;
        public bool FrontEyes { get { return EyeForward >= 50f; } }
        /// <summary>x of the cornea apex; the eye sits at y = z = 0.</summary>
        public float EyeX = 1.18f;
        /// <summary>Iris radius, eyeball radius, pupil as a fraction of the iris is fixed by the shader (0.5).</summary>
        public float IrisR = 0.28f, EyeballR = 0.42f;
        /// <summary>How far the eye looks forward (0 = sideways, 90 = straight ahead) and down, degrees.</summary>
        public float EyeForward = 36f, EyeDown = 4f;
        /// <summary>Lid opening in iris radii; the upper lid is a line at UpperLid (iris radii above the centre) falling towards the bill by LidSlant.</summary>
        public float LidOpen = 1.16f, UpperLid = 0.78f, LidSlant = 0.28f, LowerLid = 1.05f;
        public Vector4 LidColor, LidEdgeColor;

        // ---- bill: functions of u (0 base .. 1 tip); z and y in head units
        public ProfileCurve CulmenZ, CulmenY, TomiumZ, TomiumY, BillWidth;
        /// <summary>Section of the upper mandible: 2 = round, below 2 = ridged culmen.</summary>
        public float BillSquare = 2.1f;
        public ProfileCurve LowerTopZ, LowerTopY, LowerBottomY, LowerWidth;
        /// <summary>Colour of the horn at (u base..tip, h 0 cutting edge .. 1 ridge); null = palette beak / beak_lower / beak_tip. W is ignored.</summary>
        public Func<float, float, Vector4> BillColor, LowerColor;
        /// <summary>Cere: u of its front edge at the culmen, on the side and at the cutting edge (0 = no cere).</summary>
        public float CereTop, CereSide, CereEdge;
        /// <summary>Nostril centre (u, height 0..1 between cutting edge and culmen), half length / half width in head units, slant in degrees.</summary>
        public Vector2 Nostril = new Vector2(0.09f, 0.68f);
        public float NostrilLen = 0.1f, NostrilWid = 0.04f, NostrilSlant = 40f;
        /// <summary>Hinge opening limit is BirdSpec.BeakGape.</summary>
        public float LowerHingeZ = -0.1f;

        // ---- plumage of the head
        /// <summary>The back of the head stands free above the neck (owls, falcons, small birds): feather it all the way round. Flow must point down there.</summary>
        public bool RoundBack;
        /// <summary>Card size on the head: above 1 = fewer, larger cards (big fluffy heads, to stay within the triangle budget).</summary>
        public float CardScale = 1f;
        /// <summary>Card length (head units) at a point of the head surface; width / length; tip lift (radians-ish).</summary>
        public Func<Vector3, float> FeatherLen, FeatherAspect, FeatherLift;
        /// <summary>Direction the feathers point at (head units, need not be tangent or normalised).</summary>
        public Func<Vector3, Vector3> Flow;
        /// <summary>Plumage colour at a point in head units; replaces BirdSpec.HeadColor (which keeps colouring the distant model).</summary>
        public Func<BirdPalette, Vector3, Vector4> Plumage;
        /// <summary>Plumage colour at a point of the head (head units). Set it instead of BirdSpec.HeadColor when the pattern follows the anatomy;
        /// a skin that brings its own HeadColor switches it off.</summary>
        public Func<BirdPalette, Vector3, Vector4> ColorAt;
        /// <summary>Extra tint of the plumage (grey ear coverts...), multiplied with BirdSpec.HeadColor.</summary>
        public Func<Vector3, Vector4> Tint;

        // ---- surface ------------------------------------------------------------------------------------------------------------------

        static float Sq(float x) { return x * x; }

        float Sculpt(float z, float y)
        {
            float d = 0;
            float yb = BrowY.At(z), a = BrowOut.At(z);
            if (a > 0) d += a * (y >= yb ? Sq(F.Smooth(yb + 0.85f, yb, y)) : 1f - F.Smooth(yb, yb - 0.09f, y));
            float r = F.Sqrt(Sq(z / 1.1f) + Sq(y / 0.95f)) / Math.Max(0.1f, IrisR);
            if (!FrontEyes) d -= OrbitDepth * F.Smooth(3.0f, 1.4f, r) * F.Smooth(yb + 0.06f, yb - 0.08f, y); // the brow roofs the orbit
            d -= LoreDepth * F.Exp(-Sq((z - 0.95f) / 0.36f) - Sq((y + 0.24f) / 0.36f));
            d += CheekOut * F.Exp(-Sq((z + 1.0f) / 0.75f) - Sq((y + 0.95f) / 0.55f));
            return d;
        }

        /// <summary>Point of the head surface (head units). a = angle from the top: 0 crown, 90 deg = left side, 180 deg = throat, up to 360.</summary>
        public Vector3 Surface(float z, float a)
        {
            float s = F.Sin(a), c = F.Cos(a), Y = WidestY.At(z), W = HalfWidth.At(z);
            bool up = c >= 0;
            float e = 2f / (up ? SquareTop.At(z) : SquareBottom.At(z));
            float y = up ? Y + (Crown.At(z) - Y) * F.Pow(c, e) : Y - (Y - Throat.At(z)) * F.Pow(-c, e);
            float x = W * F.Pow(F.Abs(s), e);
            x += Sculpt(z, y) * F.Clamp01(x / (0.45f * W + 1e-4f));
            if (x < 0) x = 0;
            var p = new Vector3(s < 0 ? -x : x, y, z);
            return Warp != null ? Warp(p) : p;
        }

        /// <summary>Angle (left side) at which the surface reaches height y.</summary>
        public float AngleAt(float z, float y)
        {
            float Y = WidestY.At(z);
            bool up = y >= Y;
            float h = up ? Crown.At(z) - Y : Y - Throat.At(z);
            float k = F.Clamp01(F.Abs(y - Y) / Math.Max(1e-4f, h));
            float c = F.Pow(k, (up ? SquareTop.At(z) : SquareBottom.At(z)) * 0.5f);
            return up ? F.Acos(c) : F.Acos(-c);
        }

        /// <summary>Half width of the head at (z, y), sculpted.</summary>
        public float SideX(float z, float y) { return Surface(z, AngleAt(z, y)).X; }

        /// <summary>Upper mandible point: u base..tip, h 0 = cutting edge .. 1 = culmen, side = +1 left / -1 right.</summary>
        public Vector3 Bill(float u, float psi)
        {
            float cs = F.Cos(psi), h = F.Pow(F.Sin(psi), 2f / BillSquare);
            float x = BillWidth.At(u) * F.SPow(cs, 2f / BillSquare) * (1f + 0.10f * F.Sin(F.Pi * h));
            Vector3 t = new Vector3(0, TomiumY.At(u), TomiumZ.At(u)), c = new Vector3(0, CulmenY.At(u), CulmenZ.At(u));
            Vector3 p = t + (c - t) * h;
            p.X = x;
            return p;
        }

        /// <summary>Head units to head-part space (metres, origin at the neck joint).</summary>
        public Vector3 ToPart(Vector3 p) { return new Vector3(p.X, p.Y - NeckJoint.Y, p.Z - NeckJoint.X) * Scale; }
    }
}
