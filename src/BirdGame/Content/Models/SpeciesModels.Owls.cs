using System;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// Owls. Head units: half the width of the head = 2.5 U, eyes on the line y = 0, z = 0 in the middle of the skull, face at z = 1.2 .. 1.9.
    /// The face is a dish of radiating feathers around forward-looking eyes; its outline, depth, rim and the ridge above the bill are per species.
    /// </summary>
    public static partial class SpeciesModels
    {
        /// <summary>What distinguishes one owl's face from another's.</summary>
        sealed class OwlFace
        {
            /// <summary>True heart: two lobes with a deep V between them and a narrow chin (barn owls).</summary>
            public bool HeartShape;
            public float RidgeLow = -0.3f;                           // how far down the ridge between the eyes reaches
            public float Radius = 2.0f, Tall = 1f, CentreY = -0.35f; // disc half width, height / width
            public float Heart;       // 0 round .. 1 heart: notch at the top, pointed chin
            public float Dish = 0.35f, Rim = 0.12f, Ridge = 0.25f;   // depth at the eyes, raised edge, ridge between the eyes
            public float EyeX = 0.8f, Brow;                          // brow: V-shaped ledge over the eyes
            public string Disc = "face", RimSlot = "disc_rim";
            public float RimWidth = 0.13f;

            /// <summary>Distance from the disc centre, 1 = rim.</summary>
            public float R(Vector3 p)
            {
                float x = F.Abs(p.X), y = p.Y - CentreY, a = Radius;
                if (HeartShape)
                {
                    const float ly = 0.30f, lx = 1.06f, lr = 1.22f;
                    if (p.Y > ly) return F.Lerp(x / (lx + lr), F.Sqrt((x - lx) * (x - lx) + (p.Y - ly) * (p.Y - ly)) / lr, F.Smooth(ly, ly + 0.25f, p.Y));
                    float f = F.Clamp01((ly - p.Y) / 2.95f), w = (lx + lr) * F.Sqrt(Math.Max(0f, 1f - F.Pow(f, 1.75f))) + 0.02f;
                    return Math.Max(x / w, f > 0.97f ? 1.2f : 0f);
                }
                if (Heart > 0)
                {
                    a *= 1f - Heart * 0.34f * F.Smooth(0.2f, 1f, y / (Radius * Tall)) * F.Smooth(0.9f, 0f, x / (Radius * 0.5f)); // notch
                    a *= 1f - Heart * 0.22f * F.Smooth(0.1f, -1f, y / (Radius * Tall)) * F.Smooth(0.05f, 0.8f, x / Radius);     // narrow chin
                }
                return F.Sqrt(x * x + y * y / (Tall * Tall)) / a;
            }

            public Vector3 Warp(Vector3 p)
            {
                float front = F.Smooth(-0.1f, 0.7f, p.Z); if (front <= 0) return p;
                float r = R(p), x = F.Abs(p.X);
                float eye = G(x, EyeX, 0.62f) * G(p.Y, -0.02f, 0.62f);
                p.Z += front * (-Dish * eye - 0.10f * Dish * F.Smooth(1f, 0.4f, r) + Ridge * G(x, 0f, 0.28f) * F.Smooth(1.3f, 0.2f, p.Y) * F.Smooth(RidgeLow - 0.7f, RidgeLow, p.Y) + Rim * G(r, 1.0f, 0.13f));
                if (Brow > 0) p.Z += front * Brow * G(p.Y, 0.42f + 0.38f * F.Smooth(0.15f, 1.6f, x), 0.24f) * F.Smooth(2.1f, 1.2f, x);
                return p;
            }

            public Vector3 Flow(Vector3 p)
            {
                float r = R(p), x = F.Abs(p.X), s = p.X < 0 ? -1f : 1f;
                Vector3 radial = Vector3.Normalize(new Vector3((x - 0.18f) * s, p.Y + 0.42f, 0) + new Vector3(0, 0.001f, 0)), away = new Vector3(0.0f, -0.9f * F.Smooth(0.8f, -0.6f, p.Y) - 1.8f * F.Smooth(-1.0f, -2.2f, p.Z), -1f);
                float inside = F.Smooth(1.18f, 0.95f, r) * F.Smooth(0.0f, 0.6f, p.Z);
                return Vector3.Normalize(Vector3.Lerp(away, radial + new Vector3(0, 0, -0.25f), inside));
            }

            public bool Inside(Vector3 p) { return p.Z > 0.35f && R(p) < 1f; }
        }

        static BirdHeadProfile OwlHead(OwlFace f, float scale, float top, float width, float irisR)
        {
            float k = width / 2.5f, o = f.Ridge * 0.6f; // the bill rides on the ridge
            return new BirdHeadProfile
            {
                Scale = scale, RoundBack = true, NeckJoint = new Vector2(-0.35f, -0.9f), ZBack = -2.6f, ZBill = 1.95f,
                Crown = new ProfileCurve(-2.6f, -0.6f, -2.3f, top * 0.40f, -1.5f, top * 0.86f, -0.5f, top, 0.5f, top * 0.95f, 1.0f, top * 0.78f, 1.35f, top * 0.50f, 1.6f, top * 0.18f, 1.8f, -0.12f, 1.95f, -0.36f),
                Throat = new ProfileCurve(-2.6f, -0.9f, -2.3f, -1.8f, -1.5f, -2.35f, -0.4f, -2.6f, 0.5f, -2.55f, 1.0f, -2.30f, 1.35f, -1.95f, 1.6f, -1.60f, 1.8f, -1.30f, 1.95f, -1.02f),
                HalfWidth = new ProfileCurve(-2.6f, 0.08f, -2.3f, 1.15f * k, -1.5f, 2.05f * k, -0.4f, 2.5f * k, 0.5f, 2.48f * k, 1.0f, 2.22f * k, 1.35f, 1.72f * k, 1.6f, 1.15f * k, 1.8f, 0.62f * k, 1.95f, 0.27f),
                WidestY = new ProfileCurve(-2.6f, -0.7f, 0.5f, -0.35f, 1.4f, -0.45f, 1.95f, -0.68f),
                SquareTop = new ProfileCurve(-2f, 2.1f, 0.8f, 2.25f, 1.9f, 2f),
                MouthY = new ProfileCurve(-2.6f, -1.6f, 0.5f, -1.4f, 1.3f, -1.05f, 1.95f, -0.86f), GapeZ = 1.5f, LipBack = 0f, BareLores = false,
                OrbitDepth = 0, LoreDepth = 0, CheekOut = 0, Warp = f.Warp, Flow = f.Flow,
                EyeForward = 74f, EyeX = f.EyeX, EyeFrontZ = 1.62f, EyeDown = 0f, IrisR = irisR, EyeballR = irisR * 1.42f, LidOpen = 0.95f, UpperLid = 0.80f, LidSlant = 0.12f, LowerLid = 0.92f,
                LidColor = C(0x3A2E26), LidEdgeColor = C(0x14100D), LoreColorEye = C(0x5A4A3C), LoreColor = C(0x5A4A3C),
                // short, strongly bent, half buried in bristles
                CulmenZ = new ProfileCurve(false, 0, 1.75f + o, 0.2f, 2.00f + o, 0.45f, 2.16f + o, 0.7f, 2.20f + o, 0.88f, 2.12f + o, 1f, 1.99f + o), CulmenY = new ProfileCurve(false, 0, -0.34f, 0.2f, -0.44f, 0.45f, -0.74f, 0.7f, -1.14f, 0.88f, -1.45f, 1f, -1.66f),
                TomiumZ = new ProfileCurve(0, 1.70f, 0.4f, 1.80f + o, 0.7f, 1.88f + o, 1f, 1.97f + o), TomiumY = new ProfileCurve(0, -0.92f, 0.4f, -1.02f, 0.7f, -1.26f, 1f, -1.65f),
                BillWidth = new ProfileCurve(0, 0.27f, 0.4f, 0.24f, 0.7f, 0.16f, 0.9f, 0.08f, 1f, 0.012f), BillSquare = 2f,
                LowerTopZ = new ProfileCurve(0, 1.65f, 1f, 1.86f + o), LowerTopY = new ProfileCurve(0, -0.95f, 1f, -1.22f), LowerBottomY = new ProfileCurve(0, -1.12f, 0.7f, -1.28f, 1f, -1.25f), LowerWidth = new ProfileCurve(0, 0.24f, 0.6f, 0.16f, 1f, 0.03f),
                NostrilLen = 0.05f, NostrilWid = 0.03f, Nostril = new Vector2(0.14f, 0.7f),
                FeatherLen = p => f.Inside(p) ? F.Lerp(0.26f, 0.44f, F.Smooth(0.3f, 0.95f, f.R(p))) : F.Lerp(0.42f, 0.85f, F.Smooth(1.0f, -1.8f, p.Z)) * (1f + 1.0f * F.Smooth(-0.4f, -1.6f, p.Y)),
                FeatherAspect = p => f.Inside(p) ? 0.18f : 0.36f, FeatherLift = p => f.Inside(p) ? 0.10f : 0.12f,
            };
        }

        /// <summary>Feathers every owl has around the face: bristles that bury the base of the bill, and a beard that hangs from the chin over the breast.</summary>
        static BirdTuft[] OwlFringe(float bill, float beard, params BirdTuft[] more)
        {
            var l = new System.Collections.Generic.List<BirdTuft>
            {
                new BirdTuft { From = new Vector2(1.94f, 2f), To = new Vector2(1.76f, 72f), Count = 11, LenFrom = bill, LenTo = bill * 1.1f, Aspect = 0.24f, Taper = 0.4f, Dir = new Vector3(0.04f, -1f, 0.34f), Bend = new Vector3(0.06f, 0, -0.22f), Spread = 0.10f },
                new BirdTuft { From = new Vector2(1.15f, 138f), To = new Vector2(1.12f, 179f), Count = 10, LenFrom = beard * 0.8f, LenTo = beard, Aspect = 0.42f, Taper = 0.55f, Dir = new Vector3(0.10f, -1f, 0.30f), Bend = new Vector3(0, 0, -0.18f), Spread = 0.12f },
                new BirdTuft { From = new Vector2(0.75f, 128f), To = new Vector2(0.80f, 178f), Count = 10, LenFrom = beard, LenTo = beard * 1.25f, Aspect = 0.42f, Taper = 0.55f, Dir = new Vector3(0.14f, -1f, 0.34f), Bend = new Vector3(0, 0, -0.10f), Spread = 0.14f },
            };
            l.AddRange(more);
            return l.ToArray();
        }

        static BirdSpec OwlBase(string id, string name, float len, float w, float top, float bot, float posture, float headR)
        {
            var s = new BirdSpec { Id = id, Name = name, Playable = false, FlapHz = 2.8f, GlideTendency = 0.6f, Gait = GaitStyle.Hop, StrideLength = 0.06f, Toes = ToeLayout.Zygodactyl };
            s.BodyLen = len; s.BodyW = w; s.BodyTop = top; s.BodyBot = bot; s.BodySuper = 2.1f; s.Posture = posture * F.Deg; s.PerchPitch = 6f * F.Deg; s.FlightNeck = 0.6f;
            s.NeckBase = new Vector3(0, 0, len * 0.27f); s.NeckEnd = new Vector3(0, headR * 0.80f, headR * 0.02f); s.NeckBend = s.NeckEnd * 0.5f; s.NeckShare = 1f;
            s.ShoulderX = 0.66f; s.ShoulderY = 0.5f; s.ShoulderZ = 0.22f;
            s.HipX = 0.45f; s.HipY = -0.45f; s.HipZ = -0.27f; s.FeatheredTarsus = 1f;
            s.TuckY = 0.02f; s.TuckZ = 1.35f; s.TuckToes = 2.2f; s.BeakGape = 28f * F.Deg;
            // distant model
            s.HeadLen = headR * 1.8f; s.HeadW = headR; s.HeadTop = headR * 0.95f; s.HeadBot = headR * 0.95f; s.HeadCenter = new Vector3(0, headR * 0.72f, headR * 0.2f); s.HeadFrontTaper = 0.95f; s.HeadGirth = 0.5f;
            s.NeckR0 = Math.Min(w, headR * 1.1f) * 0.95f; s.NeckR1 = headR * 0.85f; s.EyeR = headR * 0.17f; s.EyeT = 0.88f; s.EyeUp = 0.4f; s.EyeFront = 0.82f; s.EyeGap = 0f; s.EyePupil = 0.6f;
            s.Beak = BeakStyle.Hooked; s.BeakLen = headR * 0.4f; s.BeakW = headR * 0.2f; s.BeakH = headR * 0.3f; s.BeakHook = 0.6f; s.BeakDroop = 40f * F.Deg; s.BeakT = 0.92f;
            var b = s.Body = Hull(w, top, bot, -0.9f, 0.88f, 0.004f);
            b.Cowl = new[] { new Vector3(0, 0.50f, -1.95f), new Vector3(2.26f, -0.80f, -0.25f), new Vector3(0, -1.55f, 0.95f) }; b.ShoulderT = 0.63f;
            b.NeckRadius = new ProfileCurve(0, Math.Min(w * 0.93f, headR * 1.15f), 0.6f, headR * 1.0f, 1f, headR * 0.80f); b.NeckOval = 1.0f; b.HackleEnd = 0.02f;
            b.FeatherAspect = 0.62f; b.Lift = 0.15f; b.HackleAspect = 0.42f; b.HackleLift = 0.14f; b.EdgeLight = 0.4f; b.FoldedSecondary = 82f; b.ClawCurve = 105f; b.FlightWidth = 1.2f;
            return s;
        }

        static void OwlLengths(BirdBodyProfile b, float u)
        {
            b.BreastFeather = u; b.BellyFeather = u * 1.2f; b.BackFeather = u * 1.1f; b.TailCovert = u * 1.8f; b.HackleHead = u * 0.85f; b.HackleBase = u * 1.15f; b.ThighFeather = u * 1.3f;
        }

        static float Cell(Vector3 q, float k) { return F.Hash((int)F.Floor(q.X * k + 500), (int)F.Floor(q.Y * k + 500), (int)F.Floor(q.Z * k + 500)); }

        // ------------------------------------------------------------------ tawny owl

        /// <summary>Tawny owl: large round head without tufts, big black eyes, grey-buff disc with a thin dark rim, two pale stripes on the crown; bark-coloured, streaked.</summary>
        public static BirdSpec TawnyOwl()
        {
            var s = OwlBase("owl", "Owl", 0.205f, 0.080f, 0.072f, 0.074f, 67f, 0.057f);
            s.Iris = C(0x0E0A08);
            s.HalfSpan = 0.49f; s.ArmFrac = 0.47f; s.Chord = 0.255f; s.PrimaryLen = 0.255f; s.Fingers = 0.3f; s.TipRound = 0.9f; s.Primaries = 10; s.Secondaries = 13;
            s.TailCount = 12; s.TailLen = 0.145f; s.TailW = 0.036f; s.TailSpread = 26f * F.Deg; s.TailShape = 0.12f; s.TailRaise = 13f * F.Deg; s.TailDroop = 1f * F.Deg;
            s.HipHeight = 0.142f; s.Tibia = 0.092f; s.Tarsus = 0.056f; s.LegR = 0.0068f; s.ThighR = 0.038f; s.ToeLen = 0.034f; s.ClawLen = 0.016f; s.TalonThick = 1.1f;
            var p = s.Palette;
            p.Set("back", 0x412F21).Set("rump", 0x4C3828).Set("belly", 0xAA9679).Set("breast", 0x8C7355).Set("head", 0x4A3525).Set("face", 0x94836E).Set("disc_rim", 0x3A271A).Set("pale", 0xC7B89E).Set("dark", 0x21170F)
             .Set("covert", 0x3F2E20).Set("secondary", 0x4B3828).Set("primary", 0x423124).Set("tertial", 0x3F2E20).Set("tail", 0x4B3828).Set("beak", 0xC9BC7C).Set("beak_tip", 0xDDD3A4).Set("legs", 0xBBA488).Set("thigh", 0xC4AE90).Set("claw", 0x2A2420).Set("underwing", 0xC2AA8A).Set("undertail", 0xCDB899);
            s.PrimarySlots = new[] { "back", "head", "covert", "secondary", "primary", "tail", "tertial" }; s.SecondarySlots = new[] { "belly", "breast", "face", "thigh", "legs" };
            s.BodyColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["belly"], pl["breast"], F.Smooth(0.5f, 0.85f, t)), pl["back"], F.Smooth(-0.2f, 0.2f, up));
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["breast"], F.Mix(pl["back"], pl["head"], t), F.Smooth(-0.45f, 0.1f, up));
            s.FeatherColor = (pl, f, u, sv) => OwlBars(pl, f, u, 24f, 0.55f, "dark", "pale");
            var b = s.Body; OwlLengths(b, 0.031f);
            b.Mark = (ref CardStyle st, float t, float up, float rnd) =>
            {
                // dark shaft streaks below, mottled bark above with a row of pale shoulder spots
                if (up < 0.1f) { if (rnd < 0.55f) { st.Base = s.Palette["dark"]; st.Tip = F.Mix(s.Palette["dark"], st.Tip, 0.25f); st.Taper = 0.4f; st.Width *= 0.8f; } else st.Tip = F.Mix(st.Tip, s.Palette["pale"], 0.4f); }
                else if (up < 0.62f && rnd > 0.72f) { st.Tip = s.Palette["pale"]; st.Edge = s.Palette["dark"]; st.Edge.W = 1; }
                else st.Tip = F.Mix(st.Tip, s.Palette[rnd < 0.4f ? "dark" : "pale"], 0.35f);
            };
            var f0 = new OwlFace { Radius = 2.05f, Tall = 0.98f, CentreY = -0.30f, Heart = 0.18f, Dish = 0.34f, Rim = 0.10f, Ridge = 0.24f, EyeX = 0.82f };
            var h = s.Head = OwlHead(f0, 0.0228f, 2.15f, 2.5f, 0.36f);
            h.Tufts = OwlFringe(0.42f, 0.95f); h.CardScale = 1.16f;
            h.LidColor = C(0x8A6E62); h.UpperLid = 0.86f; h.LidSlant = 0.05f;
            h.ColorAt = (pl, q) =>
            {
                float r = f0.R(q), n = Cell(q, 6f), x = F.Abs(q.X);
                if (q.Z > 0.35f && r < 1.16f)
                {
                    // concentric faint rings, pale inner "commas" beside the bill and over the eyes, dark wedge from the crown
                    Vector4 c = F.Mix(pl["face"], pl["back"], (F.Sin(r * 26f) * 0.5f + 0.5f) * 0.16f + 0.10f * n);
                    c = F.Mix(c, pl["pale"], Math.Max(G(x, 0.34f, 0.16f) * F.Smooth(-0.9f, -0.2f, q.Y) * F.Smooth(1.5f, 0.7f, q.Y), G(q.Y, -1.25f, 0.3f) * G(x, 0.3f, 0.6f)) * 0.85f);
                    c = F.Mix(c, pl["dark"], G(x, 0f, 0.13f) * F.Smooth(0.2f, 0.9f, q.Y) * 0.9f);
                    return F.Mix(c, pl["disc_rim"], G(r, 1.03f, 0.11f) * 0.95f);
                }
                Vector4 k = F.Mix(pl["head"], pl[n > 0.6f ? "dark" : "pale"], n > 0.6f ? 0.6f : n < 0.28f ? 0.45f : 0f);
                k = F.Mix(k, pl["dark"], G(x, 0f, 0.35f) * F.Smooth(0.9f, 1.5f, q.Y) * 0.6f);
                return F.Mix(k, pl["pale"], G(x, 0.62f, 0.14f) * F.Smooth(0.9f, 1.3f, q.Y) * F.Smooth(-0.9f, 0.2f, q.Z) * 0.8f);
            };
            return s;
        }

        static Vector4 OwlBars(BirdPalette pl, FeatherInfo f, float u, float freq, float depth, string dark, string pale)
        {
            var c = BirdSpec.DefaultFeather(pl, f, u, 0);
            if (f.Group == FeatherGroup.Primary || f.Group == FeatherGroup.Secondary || f.Group == FeatherGroup.Tail || f.Group == FeatherGroup.Tertial)
            {
                float b = F.Smooth(0.35f, 0.65f, F.Sin(u * freq) * 0.5f + 0.5f);
                return F.Mix(F.Mix(c, pl[pale], 0.35f * (1 - b)), pl[dark], b * depth);
            }
            float h = F.Hash(f.Index, 7, f.Count);
            if (h > 0.7f) c = F.Mix(c, pl[pale], F.Smooth(0.5f, 1f, u) * 0.75f); else if (h < 0.35f) c = F.Mix(c, pl[dark], 0.35f);
            return c;
        }

        // ------------------------------------------------------------------ barn owl

        /// <summary>Barn owl: heart-shaped white face with a sharp ridge and small dark eyes, slim pale body on long knock-kneed legs, golden back dusted with grey.</summary>
        public static BirdSpec BarnOwl()
        {
            var s = OwlBase("barn_owl", "Barn Owl", 0.175f, 0.054f, 0.049f, 0.053f, 68f, 0.046f);
            s.Iris = C(0x0C0908); s.FlapHz = 3.0f; s.GlideTendency = 0.5f;
            s.HalfSpan = 0.44f; s.ArmFrac = 0.44f; s.Chord = 0.195f; s.PrimaryLen = 0.255f; s.Fingers = 0f; s.TipRound = 0.45f; s.Primaries = 10; s.Secondaries = 13;
            s.TailCount = 12; s.TailLen = 0.105f; s.TailW = 0.028f; s.TailSpread = 22f * F.Deg; s.TailShape = -0.04f; s.TailRaise = 13f * F.Deg; s.TailDroop = 1f * F.Deg;
            s.HipHeight = 0.146f; s.HipX = 0.42f; s.HipZ = -0.24f; s.Tibia = 0.090f; s.Tarsus = 0.068f; s.LegR = 0.0044f; s.ThighR = 0.023f; s.ToeLen = 0.032f; s.ClawLen = 0.014f; s.TalonThick = 1f; s.FeatheredTarsus = 0.75f;
            var p = s.Palette;
            p.Set("back", 0x8C7355).Set("rump", 0x988064).Set("belly", 0xF4EFE5).Set("breast", 0xF3EADB).Set("head", 0x86745C).Set("face", 0xF5F1E9).Set("disc_rim", 0x553A26).Set("grey", 0x6E6C6C).Set("dark", 0x3B332D).Set("pale", 0xF3E9D8)
             .Set("covert", 0x877052).Set("secondary", 0x9A8263).Set("primary", 0x967E60).Set("tertial", 0x8C7355).Set("tail", 0x9A8466).Set("beak", 0xE3D2BC).Set("beak_tip", 0xEBDDCB).Set("legs", 0xC9B39C).Set("thigh", 0xF2ECE1).Set("claw", 0x4A423C).Set("underwing", 0xF6F2EA).Set("undertail", 0xF4EFE5);
            s.PrimarySlots = new[] { "back", "head", "covert", "secondary", "primary", "tail", "tertial" }; s.SecondarySlots = new[] { "belly", "breast", "face", "thigh" };
            s.BodyColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["belly"], pl["breast"], F.Smooth(0.5f, 0.85f, t)), pl["back"], F.Smooth(0.0f, 0.3f, up));
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["breast"], pl["head"], F.Smooth(-0.1f, 0.25f, up));
            s.FeatherColor = (pl, f, u, sv) => F.Mix(OwlBars(pl, f, u, 17f, 0.28f, "dark", "pale"), pl["grey"], f.Group == FeatherGroup.MedianCovert && F.Hash(f.Index, 9, f.Count) > 0.45f ? 0.55f : 0.08f);
            var b = s.Body; OwlLengths(b, 0.023f); b.Lift = 0.11f; b.EdgeLight = 0.15f;
            b.Mark = (ref CardStyle st, float t, float up, float rnd) =>
            {
                if (up > 0.15f) { if (rnd > 0.45f) { st.Base = F.Mix(st.Base, s.Palette["grey"], 0.7f); st.Tip = F.Mix(st.Tip, s.Palette["grey"], 0.6f); } if (rnd > 0.8f) { st.Tip = s.Palette["dark"]; st.Edge = s.Palette["pale"]; st.Edge.W = 1; } }
                else if (rnd > 0.93f) { st.Tip = s.Palette["dark"]; st.Edge = st.Base; st.Edge.W = 1; } // a few fine dots on the flanks
            };
            var f0 = new OwlFace { HeartShape = true, CentreY = -0.6f, Dish = 0.40f, Rim = 0.22f, Ridge = 0.46f, RidgeLow = -1.0f, EyeX = 0.76f };
            var h = s.Head = OwlHead(f0, 0.0184f, 2.12f, 2.42f, 0.205f);
            // taller, narrower head with a long chin; the bill hangs low and is almost hidden
            h.Throat = new ProfileCurve(-2.6f, -0.9f, -2.3f, -1.9f, -1.5f, -2.6f, -0.4f, -2.95f, 0.5f, -2.95f, 1.0f, -2.75f, 1.35f, -2.35f, 1.6f, -1.90f, 1.8f, -1.55f, 1.95f, -1.30f);
            h.CulmenY = new ProfileCurve(false, 0, -0.60f, 0.2f, -0.74f, 0.45f, -0.95f, 0.7f, -1.36f, 0.88f, -1.64f, 1f, -1.82f); h.TomiumY = new ProfileCurve(0, -1.12f, 0.4f, -1.22f, 0.7f, -1.45f, 1f, -1.81f);
            h.LowerTopY = new ProfileCurve(0, -1.15f, 1f, -1.42f); h.LowerBottomY = new ProfileCurve(0, -1.30f, 0.7f, -1.47f, 1f, -1.44f); h.BillWidth = new ProfileCurve(0, 0.17f, 0.4f, 0.16f, 0.7f, 0.12f, 0.9f, 0.065f, 1f, 0.012f);
            h.CulmenZ = new ProfileCurve(false, 0, 1.70f, 0.2f, 1.90f, 0.45f, 2.06f, 0.7f, 2.13f, 0.88f, 2.09f, 1f, 2.0f); h.TomiumZ = new ProfileCurve(0, 1.68f, 0.4f, 1.78f, 0.7f, 1.88f, 1f, 1.98f); h.LowerTopZ = new ProfileCurve(0, 1.62f, 1f, 1.86f); h.NostrilLen = 0;
            h.HalfWidth = new ProfileCurve(-2.6f, 0.08f, -2.3f, 1.12f, -1.5f, 1.98f, -0.4f, 2.42f, 0.5f, 2.40f, 1.0f, 2.14f, 1.35f, 1.66f, 1.6f, 1.08f, 1.8f, 0.50f, 1.95f, 0.17f);
            h.WidestY = new ProfileCurve(-2.6f, -0.7f, -0.5f, -0.2f, 0.5f, 0.05f, 1.4f, 0.0f, 1.95f, -0.8f); h.SquareBottom = new ProfileCurve(-2f, 2f, 0.2f, 1.85f, 1.2f, 1.6f, 1.9f, 1.9f);
            h.Tufts = OwlFringe(0.72f, 0.85f); h.CardScale = 1.38f;
            h.EyeFrontZ = 1.47f; h.UpperLid = 0.62f; h.LidSlant = 0.42f; h.LowerLid = 0.80f; h.LidColor = C(0x6E5646); h.LoreColorEye = C(0x9A7C62);
            h.ColorAt = (pl, q) =>
            {
                float r = f0.R(q), n = Cell(q, 8f), x = F.Abs(q.X);
                if (q.Z > 0.3f && r < 1.10f)
                {
                    float tear = G(x, 0.50f, 0.13f) * G(q.Y, -0.36f, 0.24f);                       // rusty smudge at the inner corner of the eye
                    return F.Mix(F.Mix(pl["face"], pl["disc_rim"], tear * 0.75f), pl["disc_rim"], G(r, 1.03f, 0.075f));
                }
                if (q.Y < -1.5f && q.Z > -0.6f) return pl["breast"];
                return F.Mix(F.Mix(pl["head"], pl["grey"], n > 0.55f ? 0.5f : 0f), pl["dark"], n > 0.93f ? 0.6f : 0f);
            };
            return s;
        }

        // ------------------------------------------------------------------ great horned owl

        /// <summary>Great horned owl: wide ear tufts, rusty disc in a black frame, pale V over glaring yellow eyes, white bib, barred barrel body, huge feathered feet.</summary>
        public static BirdSpec GreatHornedOwl()
        {
            var s = OwlBase("great_horned_owl", "Great Horned Owl", 0.30f, 0.108f, 0.096f, 0.100f, 66f, 0.071f);
            s.Iris = C(0xF0C420); s.FlapHz = 2.6f; s.GlideTendency = 0.5f; s.StrideLength = 0.08f;
            s.HalfSpan = 0.62f; s.ArmFrac = 0.47f; s.Chord = 0.31f; s.PrimaryLen = 0.32f; s.Fingers = 0.45f; s.TipRound = 0.8f; s.Primaries = 10; s.Secondaries = 14;
            s.TailCount = 12; s.TailLen = 0.20f; s.TailW = 0.045f; s.TailSpread = 26f * F.Deg; s.TailShape = 0.08f; s.TailRaise = 13f * F.Deg; s.TailDroop = 1f * F.Deg;
            s.HipHeight = 0.186f; s.Tibia = 0.122f; s.Tarsus = 0.076f; s.LegR = 0.0105f; s.ThighR = 0.050f; s.ToeLen = 0.050f; s.ClawLen = 0.030f; s.TalonThick = 1.1f;
            var p = s.Palette;
            p.Set("back", 0x3A2E26).Set("rump", 0x4C3E30).Set("belly", 0xA8946F).Set("breast", 0x82633F).Set("head", 0x3E3026).Set("face", 0x6B4A30).Set("disc_rim", 0x17120F).Set("pale", 0xE4D8C4).Set("dark", 0x1B1511).Set("bar", 0x2B2019).Set("bib", 0xF0EADD)
             .Set("covert", 0x3B2F26).Set("secondary", 0x493B2E).Set("primary", 0x413428).Set("tertial", 0x3F3328).Set("tail", 0x554331).Set("beak", 0x3A3B3E).Set("beak_tip", 0x17171A).Set("legs", 0xC2AB8B).Set("thigh", 0xBFA680).Set("claw", 0x18181A).Set("underwing", 0xB89C78).Set("undertail", 0xCDB898);
            s.PrimarySlots = new[] { "back", "head", "covert", "secondary", "primary", "tail", "tertial" }; s.SecondarySlots = new[] { "belly", "breast", "face", "thigh", "legs" };
            s.BodyColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["belly"], pl["breast"], F.Smooth(0.6f, 0.8f, t)), pl["back"], F.Smooth(-0.1f, 0.25f, up));
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["breast"], pl["bib"], F.Smooth(-0.72f, -0.86f, up) * F.Smooth(0.58f, 0.70f, t)), F.Mix(pl["back"], pl["head"], t), F.Smooth(-0.4f, 0.1f, up));
            s.FeatherColor = (pl, f, u, sv) => OwlBars(pl, f, u, 28f, 0.6f, "dark", "breast");
            var b = s.Body; OwlLengths(b, 0.040f); b.FeatherAspect = 0.72f;
            b.Mark = (ref CardStyle st, float t, float up, float rnd) =>
            {
                if (up < 0.15f)
                {
                    if (up < -0.6f && F.Lum(st.Tip) > 0.72f) return; // white bib
                    if (t > 0.78f && rnd > 0.45f) { st.Tip = s.Palette["dark"]; st.Taper = 0.45f; }       // blotches on the upper breast
                    else { st.Tip = s.Palette["bar"]; st.Edge = F.Mix(s.Palette["belly"], s.Palette["pale"], rnd); st.Edge.W = 1; st.Band = true; } // close cross-bars
                }
                else st.Tip = F.Mix(st.Tip, s.Palette[rnd < 0.45f ? "dark" : rnd > 0.75f ? "breast" : "back"], 0.55f);
            };
            b.ThighMark = (ref CardStyle st, float t, float up, float rnd) => { if (rnd > 0.6f) st.Tip = F.Mix(st.Tip, s.Palette["bar"], 0.4f); };
            var f0 = new OwlFace { Radius = 2.15f, Tall = 0.86f, CentreY = -0.32f, Heart = 0.25f, Dish = 0.30f, Rim = 0.12f, Ridge = 0.30f, EyeX = 1.02f, Brow = 0.30f };
            var h = s.Head = OwlHead(f0, 0.0285f, 1.62f, 2.5f, 0.42f);  // broad, flat, cat-like
            h.EyeFrontZ = 1.60f; h.UpperLid = 0.60f; h.LidSlant = 0.34f; h.LidColor = C(0x2A211B);
            h.BillWidth = new ProfileCurve(0, 0.30f, 0.4f, 0.27f, 0.7f, 0.18f, 0.9f, 0.09f, 1f, 0.012f);
            h.CardScale = 1.20f;
            h.Tufts = OwlFringe(0.40f, 1.05f,
                new BirdTuft { From = new Vector2(1.0f, 44f), To = new Vector2(0.10f, 60f), Count = 9, LenFrom = 1.4f, LenTo = 2.2f, Aspect = 0.50f, Taper = 0.35f, Dir = new Vector3(0.50f, 1f, -0.16f), Bend = new Vector3(0.10f, 0, -0.10f), Spread = 0.10f, BaseSlot = "dark", TipSlot = "dark" },
                new BirdTuft { From = new Vector2(1.1f, 36f), To = new Vector2(0.6f, 50f), Count = 6, LenFrom = 0.9f, LenTo = 1.6f, Aspect = 0.42f, Taper = 0.35f, Dir = new Vector3(0.40f, 1f, 0.02f), Bend = new Vector3(0.08f, 0, -0.10f), Spread = 0.12f, BaseSlot = "face", TipSlot = "face" });
            h.ColorAt = (pl, q) =>
            {
                float r = f0.R(q), n = Cell(q, 7f), x = F.Abs(q.X);
                if (q.Z > 0.35f && r < 1.2f)
                {
                    float vee = G(q.Y, 0.40f + 0.42f * (x - 0.3f), 0.17f) * F.Smooth(0.05f, 0.3f, x) * F.Smooth(2.0f, 1.5f, x);  // white V over the eyes
                    float inner = G(x, 0.42f, 0.34f) * F.Smooth(0.35f, -0.2f, q.Y) * F.Smooth(-1.5f, -0.8f, q.Y);                 // grey-white beside the bill
                    Vector4 c = F.Mix(pl["face"], pl["head"], 0.25f * n);
                    c = F.Mix(c, pl["pale"], F.Clamp01(Math.Max(vee, inner * 0.8f)));
                    c = F.Mix(c, pl["head"], F.Smooth(0.75f, 1.05f, q.Y - 0.35f * x) * 0.9f);
                    return F.Mix(c, pl["disc_rim"], G(r, 1.02f, 0.14f) * F.Smooth(0.7f, 1.3f, x) * 0.95f);
                }
                if (q.Y < -1.65f && q.Z > 0.1f) return pl["bib"];
                return F.Mix(pl["head"], pl[n > 0.5f ? "dark" : "breast"], n > 0.5f ? 0.6f : 0.4f);
            };
            return s;
        }

        // ------------------------------------------------------------------ snowy owl

        /// <summary>Snowy owl: small-looking smooth white head on a heavy body, narrow yellow eyes, bill sunk in bristles, black flecks, feet like fur boots.</summary>
        public static BirdSpec SnowyOwl()
        {
            var s = OwlBase("snowy_owl", "Snowy Owl", 0.335f, 0.120f, 0.106f, 0.112f, 62f, 0.068f);
            s.Playable = true; s.Iris = C(0xF0C61C); s.FlapHz = 2.6f; s.GlideTendency = 0.55f; s.Gait = GaitStyle.Walk; s.StrideLength = 0.084f;
            s.HalfSpan = 0.72f; s.ArmFrac = 0.46f; s.Chord = 0.31f; s.PrimaryLen = 0.38f; s.Fingers = 0.4f; s.TipRound = 0.45f; s.Primaries = 10; s.Secondaries = 15;
            s.TailCount = 12; s.TailLen = 0.19f; s.TailW = 0.048f; s.TailSpread = 26f * F.Deg; s.TailShape = 0.14f; s.TailRaise = 13f * F.Deg; s.TailDroop = 1f * F.Deg;
            s.HipHeight = 0.186f; s.Tibia = 0.124f; s.Tarsus = 0.074f; s.LegR = 0.0125f; s.ThighR = 0.060f; s.ToeLen = 0.044f; s.ClawLen = 0.027f; s.TalonThick = 1.15f;
            var p = s.Palette;
            p.Set("back", 0xF1EFE9).Set("rump", 0xF3F1EC).Set("belly", 0xF5F3EE).Set("breast", 0xF5F3EE).Set("head", 0xF4F2EC).Set("face", 0xF8F6F2).Set("disc_rim", 0xE6E2DA).Set("dark", 0x35302C)
             .Set("covert", 0xEFEDE6).Set("secondary", 0xF0EEE7).Set("primary", 0xEEEBE4).Set("tertial", 0xF0EEE7).Set("tail", 0xF2F0EA).Set("beak", 0x26262A).Set("beak_tip", 0x141416).Set("legs", 0xEFEBE2).Set("thigh", 0xF4F2EC).Set("claw", 0x18171A).Set("underwing", 0xF6F4F0).Set("undertail", 0xF5F3EE);
            s.PrimarySlots = new[] { "back", "belly", "breast", "head", "covert", "secondary", "primary", "tail" }; s.SecondarySlots = new[] { "dark" };
            s.BodyColor = (pl, t, up, side, pos) => F.Mix(pl["belly"], pl["back"], F.Smooth(-0.1f, 0.3f, up));
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["breast"], pl["back"], F.Smooth(-0.1f, 0.3f, up));
            s.FeatherColor = (pl, f, u, sv) =>
            {
                var c = BirdSpec.DefaultFeather(pl, f, u, sv);
                bool quill = f.Group == FeatherGroup.Primary || f.Group == FeatherGroup.Secondary || f.Group == FeatherGroup.Tail || f.Group == FeatherGroup.Tertial;
                float bar = quill ? F.Smooth(0.72f, 0.86f, F.Sin(u * 19f + f.Index * 0.4f) * 0.5f + 0.5f) * 0.65f : F.Hash(f.Index, 4, f.Count) > 0.55f ? G(u, 0.8f, 0.16f) * 0.85f : 0f;
                return F.Mix(c, pl["dark"], bar);
            };
            s.FeatherBands = g => g == FeatherGroup.GreaterCovert || g == FeatherGroup.MedianCovert ? new[] { 0.66f, 0.8f, 0.92f } : null;
            var b = s.Body; OwlLengths(b, 0.043f); b.FeatherAspect = 0.7f; b.EdgeLight = 0f; b.FoldedSecondary = 82f;
            b.Mark = (ref CardStyle st, float t, float up, float rnd) =>
            {
                float amount = F.Lerp(0.16f, 0.45f, F.Smooth(-0.6f, 0.4f, up)) * F.Smooth(0.92f, 0.72f, t);
                if (rnd < amount) { st.Tip = s.Palette["dark"]; st.Edge = s.Palette["back"]; st.Edge.W = 1; st.Band = true; st.Taper = 0.6f; }
            };
            var f0 = new OwlFace { Radius = 1.95f, Tall = 1.0f, CentreY = -0.45f, Heart = 0f, Dish = 0.16f, Rim = 0f, Ridge = 0.34f, EyeX = 0.92f, Brow = 0.26f };
            var h = s.Head = OwlHead(f0, 0.0272f, 1.98f, 2.38f, 0.33f);
            h.Tufts = OwlFringe(0.55f, 1.0f); h.CardScale = 1.14f;
            h.EyeFrontZ = 1.70f; h.EyeForward = 68f; h.UpperLid = 0.42f; h.LidSlant = 0.22f; h.LowerLid = 0.66f; h.LidColor = C(0x1C1816); h.LidEdgeColor = C(0x0C0A09); h.LoreColorEye = C(0x8F887E); // half-closed slits rimmed with black
            h.FeatherLen = q => f0.Inside(q) ? F.Lerp(0.45f, 0.75f, F.Smooth(0.3f, 0.95f, f0.R(q))) : F.Lerp(0.6f, 1.05f, F.Smooth(1.0f, -1.8f, q.Z)); h.FeatherAspect = q => f0.Inside(q) ? 0.17f : 0.36f;
            h.ColorAt = (pl, q) => F.Mix(f0.Inside(q) ? pl["face"] : pl["head"], pl["dark"], !f0.Inside(q) && Cell(q, 5.5f) > 0.80f && q.Y > 0.4f ? 0.6f : 0f);
            return s;
        }
    }
}
