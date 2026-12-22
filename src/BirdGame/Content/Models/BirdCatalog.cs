using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>Species parameter sets (real-world proportions in metres) for all playable and NPC birds.</summary>
    public static class BirdCatalog
    {
        static readonly Dictionary<string, Func<BirdSpec>> Factories = new Dictionary<string, Func<BirdSpec>>
        {
            { "parrot", SpeciesModels.ScarletMacaw }, { "hummingbird", SpeciesModels.RubyThroat }, { "eagle", SpeciesModels.BaldEagle }, { "raven", SpeciesModels.CommonRaven }, { "ostrich", SpeciesModels.CommonOstrich }, { "pigeon", SpeciesModels.RockDove },
            { "blue_jay", SpeciesModels.AmericanBlueJay }, { "woodpecker", SpeciesModels.GreatSpottedWoodpecker }, { "owl", SpeciesModels.TawnyOwl }, { "barn_owl", SpeciesModels.BarnOwl }, { "great_horned_owl", SpeciesModels.GreatHornedOwl }, { "robin", SpeciesModels.EuropeanRobin }, { "wild_goose", SpeciesModels.CanadaGoose }, { "magpie", SpeciesModels.EurasianMagpie },
            // 0.2
            { "falcon", SpeciesModels.Peregrine }, { "snowy_owl", SpeciesModels.SnowyOwl }, { "penguin", SpeciesModels.EmperorPenguin }, { "toucan", SpeciesModels.TocoToucan },
            { "hawk", SpeciesModels.RedTailedHawk }, { "golden_eagle", SpeciesModels.GoldenEagle }, { "crow", SpeciesModels.CarrionCrow }, { "snow_bunting", SpeciesModels.SnowBunting }, { "kingfisher", SpeciesModels.CommonKingfisher }, { "cardinal", SpeciesModels.NorthernCardinal }, { "goldfinch", SpeciesModels.EuropeanGoldfinch }, { "blackbird", SpeciesModels.CommonBlackbird }, { "blue_tit", SpeciesModels.EurasianBlueTit }, { "jay", SpeciesModels.EurasianJay },
            { "grey_heron", SpeciesModels.GreyHeron }, { "mute_swan", SpeciesModels.MuteSwan }, { "puffin", SpeciesModels.AtlanticPuffin },
            { "peafowl", SpeciesModels.IndianPeacock }, { "mallard", SpeciesModels.MallardDrake }, { "cormorant", SpeciesModels.GreatCormorant }, { "pheasant", SpeciesModels.PheasantCock },
            // 0.3
            { "bullfinch", SpeciesModels.EurasianBullfinch }, { "kiwi", SpeciesModels.NorthIslandKiwi }, { "flamingo", SpeciesModels.CaribbeanFlamingo }, { "phoenix", SpeciesModels.Phoenix },
        };

        public static bool Exists(string id) { return id != null && Factories.ContainsKey(id); }

        public static BirdSpec Get(string id)
        {
            Func<BirdSpec> f;
            if (id == null || !Factories.TryGetValue(id, out f)) f = SpeciesModels.RockDove;
            return f();
        }

        static Vector4 C(uint hex) { return F.Rgb(hex); }

        /// <summary>Scales all linear dimensions of a spec (used to derive proportions from a template).</summary>
        static void Scale(BirdSpec s, float k)
        {
            s.BodyLen *= k; s.BodyW *= k; s.BodyTop *= k; s.BodyBot *= k; s.CyRear *= k; s.CyFront *= k;
            s.NeckBase *= k; s.NeckEnd *= k; s.NeckBend *= k; s.NeckR0 *= k; s.NeckR1 *= k;
            s.HeadLen *= k; s.HeadW *= k; s.HeadTop *= k; s.HeadBot *= k; s.HeadCenter *= k;
            s.EyeR *= k; s.BeakLen *= k; s.BeakW *= k; s.BeakH *= k; s.CrestLen *= k; s.HackleLen *= k;
            s.HalfSpan *= k; s.Chord *= k; s.PrimaryLen *= k;
            s.TailLen *= k; s.TailW *= k;
            s.HipHeight *= k; s.Tibia *= k; s.Tarsus *= k; s.LegR *= k; s.ThighR *= k; s.ToeLen *= k; s.ClawLen *= k;
            s.StrideLength *= k;
        }

        // ------------------------------------------------------------------ PLAYABLE

        /// <summary>Rock dove: blue-grey, iridescent neck, two black wing bars, pink feet. ~32 cm, wingspan 65 cm.</summary>
        public static BirdSpec Pigeon()
        {
            var s = new BirdSpec { Id = "pigeon", Name = "Pigeon", Playable = true, FlapHz = 6.5f, GlideTendency = 0.25f, Gait = GaitStyle.Walk, HeadBob = true, StrideLength = 0.05f };
            s.BodyLen = 0.2f; s.BodyW = 0.052f; s.BodyTop = 0.046f; s.BodyBot = 0.058f; s.GirthPos = 0.6f; s.Posture = 14f * F.Deg; s.CyFront = 0.01f;
            s.NeckBase = new Vector3(0, 0.022f, 0.07f); s.NeckEnd = new Vector3(0, 0.05f, 0.03f); s.NeckBend = new Vector3(0, 0.03f, 0.024f); s.NeckR0 = 0.03f; s.NeckR1 = 0.019f;
            s.HeadLen = 0.046f; s.HeadW = 0.0185f; s.HeadTop = 0.02f; s.HeadBot = 0.017f; s.HeadCenter = new Vector3(0, 0.01f, 0.012f); s.HeadFrontTaper = 0.55f;
            s.EyeR = 0.0048f; s.EyeT = 0.63f; s.EyeUp = 0.3f; s.Iris = C(0xE8761C); s.EyePupil = 0.35f;
            s.Beak = BeakStyle.Pointed; s.BeakLen = 0.017f; s.BeakW = 0.0045f; s.BeakH = 0.0052f; s.BeakHook = 0.08f; s.BeakT = 0.93f; s.BeakY = -0.05f;
            s.HalfSpan = 0.33f; s.ArmFrac = 0.4f; s.Chord = 0.11f; s.PrimaryLen = 0.175f; s.TipRound = 0.2f;
            s.TailCount = 12; s.TailLen = 0.11f; s.TailW = 0.024f; s.TailSpread = 24f * F.Deg; s.TailDroop = 10f * F.Deg;
            s.HipHeight = 0.06f; s.Tibia = 0.042f; s.Tarsus = 0.03f; s.LegR = 0.0032f; s.ThighR = 0.011f; s.ToeLen = 0.032f; s.ClawLen = 0.006f;
            var p = s.Palette;
            p.Set("back", 0x8B94A4).Set("belly", 0x98A0AF).Set("breast", 0x9C8FA8).Set("rump", 0xC4CAD3).Set("head", 0x5F6878)
             .Set("covert", 0xA8B0BC).Set("secondary", 0x9CA4B0).Set("primary", 0x3E434C).Set("bar", 0x1F2228).Set("tail", 0x7C8594).Set("tail_tip", 0x2A2D34)
             .Set("beak", 0x2C2626).Set("cere", 0xEDE7E1).Set("legs", 0xC0525C).Set("claw", 0x2A2424).Set("neck_green", 0x3F8F5C).Set("neck_purple", 0x7E4C8E).Set("underwing", 0xC2C8D0);
            s.PrimarySlots = new[] { "back", "belly", "breast", "rump", "head", "tail", "covert", "secondary" };
            s.SecondarySlots = new[] { "neck_green", "neck_purple" };
            s.NeckColor = (pl, t, up, side, pos) =>
            {
                Vector4 irid = F.Mix(pl["neck_purple"], pl["neck_green"], F.Smooth(-0.5f, 0.6f, F.Abs(side) * 0.8f + up * 0.6f));
                Vector4 c = F.Mix(irid, pl["head"], F.Smooth(0.72f, 0.98f, t));
                return F.Mix(F.Mix(pl["breast"], pl["back"], F.Smooth(-0.3f, 0.3f, up)), c, F.Smooth(0.0f, 0.3f, t));
            };
            s.FeatherBands = g => g == FeatherGroup.Secondary || g == FeatherGroup.GreaterCovert || g == FeatherGroup.Tertial ? new[] { 0.6f, 0.64f, 0.82f, 0.86f } : g == FeatherGroup.Tail ? new[] { 0.8f, 0.84f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                if ((f.Group == FeatherGroup.Secondary || f.Group == FeatherGroup.Tertial) && u > 0.62f && u < 0.84f && f.Frac < 0.85f) return pl["bar"];
                if (f.Group == FeatherGroup.GreaterCovert && u > 0.62f && u < 0.84f && f.Frac < 0.85f) return pl["bar"];
                if (f.Group == FeatherGroup.Plume) return pl["rump"];
                return BirdSpec.DefaultFeather(pl, f, u, sv);
            };
            // 0.2 high-detail face
            s.EyeLidColor = C(0xC9B8B0);
            return s;
        }

        /// <summary>Scarlet macaw: red body, yellow/green coverts, blue flight feathers, long red tail, white face, horn/black hooked beak.</summary>
        public static BirdSpec Parrot()
        {
            var s = new BirdSpec { Id = "parrot", Name = "Parrot", Playable = true, FlapHz = 4.5f, GlideTendency = 0.15f, Gait = GaitStyle.Shuffle, StrideLength = 0.05f };
            s.BodyLen = 0.27f; s.BodyW = 0.07f; s.BodyTop = 0.066f; s.BodyBot = 0.078f; s.GirthPos = 0.62f; s.Posture = 38f * F.Deg; s.CyFront = 0.012f;
            s.NeckBase = new Vector3(0, 0.03f, 0.1f); s.NeckEnd = new Vector3(0, 0.05f, 0.03f); s.NeckBend = new Vector3(0, 0.03f, 0.025f); s.NeckR0 = 0.048f; s.NeckR1 = 0.036f;
            s.HeadLen = 0.085f; s.HeadW = 0.034f; s.HeadTop = 0.038f; s.HeadBot = 0.032f; s.HeadCenter = new Vector3(0, 0.022f, 0.018f); s.HeadFrontTaper = 0.8f; s.HeadGirth = 0.45f;
            s.EyeR = 0.0075f; s.EyeT = 0.6f; s.EyeUp = 0.35f; s.Iris = C(0xE9DC9A); s.EyePupil = 0.25f;
            s.Beak = BeakStyle.Hooked; s.BeakLen = 0.054f; s.BeakW = 0.03f; s.BeakH = 0.054f; s.BeakHook = 1.0f; s.BeakDroop = 36f * F.Deg; s.BeakT = 0.86f; s.BeakY = 0.0f;
            s.HalfSpan = 0.5f; s.ArmFrac = 0.42f; s.Chord = 0.17f; s.PrimaryLen = 0.28f; s.TipRound = 0.35f;
            s.TailCount = 12; s.TailLen = 0.5f; s.TailW = 0.032f; s.TailSpread = 14f * F.Deg; s.TailShape = 0.65f; s.TailDroop = 16f * F.Deg;
            s.HipHeight = 0.075f; s.Tibia = 0.05f; s.Tarsus = 0.035f; s.LegR = 0.0065f; s.ThighR = 0.018f; s.ToeLen = 0.04f; s.ClawLen = 0.012f; s.Toes = ToeLayout.Zygodactyl;
            var p = s.Palette;
            p.Set("back", 0xC8141E).Set("belly", 0xC0121C).Set("head", 0xD0161F).Set("face", 0xF2ECE6).Set("rump", 0x3A78C8).Set("undertail", 0x3561B0)
             .Set("covert", 0xF0C21C).Set("covert_green", 0x4E9A3A).Set("lesser", 0xC8141E).Set("secondary", 0x1E50B8).Set("primary", 0x1A3F9E).Set("tertial", 0x2F86C8)
             .Set("tail", 0xC0121C).Set("tail_tip", 0x2453B4).Set("beak", 0xE7DCC8).Set("beak_lower", 0x1C1A1A).Set("beak_tip", 0xD9CBB2).Set("legs", 0x5A5458).Set("claw", 0x2A2627)
             .Set("underwing", 0xB0261E);
            s.PrimarySlots = new[] { "back", "belly", "head", "lesser", "tail" };
            s.SecondarySlots = new[] { "secondary", "primary", "tertial", "rump", "undertail", "tail_tip" };
            s.HeadColor = (pl, n, up) =>
            {
                Vector4 c = pl["head"];
                // bare white facial patch from the eye down to the beak base
                float face = F.Smooth(0.15f, 0.45f, n.Z) * F.Smooth(0.55f, 0.2f, n.Y + 0.15f) * F.Smooth(0.15f, 0.5f, F.Abs(n.X));
                return F.Mix(c, pl["face"], face);
            };
            s.FeatherColor = (pl, f, u, sv) =>
            {
                switch (f.Group)
                {
                    case FeatherGroup.MedianCovert:
                        if (f.Index < 0) return F.Mix(pl["lesser"], pl["covert"], F.Smooth(0.25f, 0.45f, f.Frac));
                        return F.Mix(pl["covert"], pl["covert_green"], F.Smooth(0.55f, 0.95f, u));
                    case FeatherGroup.GreaterCovert: return F.Mix(F.Mix(pl["covert"], pl["covert_green"], F.Smooth(0.3f, 0.9f, u)), pl["secondary"], F.Smooth(0.6f, 1f, f.Frac));
                    case FeatherGroup.Tail: return F.Mix(pl["tail"], pl["tail_tip"], F.Smooth(0.55f, 0.85f, u) * (1 - 0.6f * (1 - f.Frac)) + F.Smooth(0.4f, 0.8f, f.Frac) * 0.6f);
                    case FeatherGroup.Plume: return pl["rump"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            // 0.2 high-detail face
            s.EyeLidColor = C(0xF2ECE6); s.LowerBeakLen = 0.85f; s.BeakGape = 20f * F.Deg;
            return s;
        }

        /// <summary>Ruby-throated hummingbird: iridescent green back, ruby gorget, needle beak, long narrow wings. ~9 cm.</summary>
        public static BirdSpec Hummingbird()
        {
            var s = new BirdSpec { Id = "hummingbird", Name = "Hummingbird", Playable = true, FlapHz = 45f, GlideTendency = 0f, Gait = GaitStyle.Hop, DisplayScale = 3f, StrideLength = 0.012f };
            s.BodyLen = 0.042f; s.BodyW = 0.0115f; s.BodyTop = 0.0105f; s.BodyBot = 0.0125f; s.GirthPos = 0.62f; s.Posture = 30f * F.Deg;
            s.NeckBase = new Vector3(0, 0.005f, 0.015f); s.NeckEnd = new Vector3(0, 0.008f, 0.006f); s.NeckBend = new Vector3(0, 0.005f, 0.005f); s.NeckR0 = 0.0075f; s.NeckR1 = 0.0062f;
            s.HeadLen = 0.016f; s.HeadW = 0.0068f; s.HeadTop = 0.007f; s.HeadBot = 0.0062f; s.HeadCenter = new Vector3(0, 0.003f, 0.004f); s.HeadFrontTaper = 0.5f;
            s.EyeR = 0.0019f; s.EyeT = 0.62f; s.EyeUp = 0.25f; s.Iris = new Vector4(0, 0, 0, 0);
            s.Beak = BeakStyle.Needle; s.BeakLen = 0.019f; s.BeakW = 0.0014f; s.BeakH = 0.0013f; s.BeakHook = 0.03f; s.BeakDroop = 4f * F.Deg; s.BeakT = 0.92f; s.BeakY = -0.05f;
            s.HalfSpan = 0.052f; s.ArmFrac = 0.2f; s.Chord = 0.011f; s.PrimaryLen = 0.04f; s.TipRound = 0.05f; s.Secondaries = 6;
            s.TailCount = 10; s.TailLen = 0.024f; s.TailW = 0.004f; s.TailSpread = 34f * F.Deg; s.TailShape = -0.35f; s.TailDroop = 12f * F.Deg;
            s.HipHeight = 0.0075f; s.Tibia = 0.006f; s.Tarsus = 0.004f; s.LegR = 0.0006f; s.ThighR = 0.0018f; s.ToeLen = 0.004f; s.ClawLen = 0.0012f;
            var p = s.Palette;
            p.Set("back", 0x2E8B3E).Set("head", 0x2F7D3A).Set("belly", 0xD6D9CF).Set("flank", 0x7E9E72).Set("throat", 0xC0102E).Set("gorget_hi", 0xFF3A58)
             .Set("covert", 0x2A7A36).Set("secondary", 0x3A3B3A).Set("primary", 0x343436).Set("tail", 0x2A3A2A).Set("tail_tip", 0x1A1A1C)
             .Set("beak", 0x121212).Set("legs", 0x222222).Set("underwing", 0x4A4A48);
            s.PrimarySlots = new[] { "back", "head", "covert", "flank" };
            s.SecondarySlots = new[] { "throat", "gorget_hi" };
            s.HeadColor = (pl, n, up) =>
            {
                Vector4 c = F.Mix(pl["head"], F.Mul(pl["head"], 0.7f), F.Smooth(0.2f, -0.4f, up));
                float throat = F.Smooth(-0.1f, -0.45f, n.Y) * F.Smooth(-0.3f, 0.2f, n.Z);
                Vector4 gor = F.Mix(pl["throat"], pl["gorget_hi"], F.Smooth(0.3f, 0.9f, n.Z));
                return F.Mix(c, gor, throat);
            };
            s.NeckColor = (pl, t, up, side, pos) =>
            {
                Vector4 gor = F.Mix(pl["throat"], pl["gorget_hi"], t);
                return F.Mix(gor, pl["back"], F.Smooth(-0.6f, 0.0f, up));
            };
            s.FeatherColor = (pl, f, u, sv) =>
            {
                if (f.Group == FeatherGroup.Tail) return f.Frac > 0.4f ? F.Mix(pl["tail"], new Vector4(0.9f, 0.9f, 0.88f, 1), F.Smooth(0.82f, 0.9f, u)) : pl["tail"];
                if (f.Group == FeatherGroup.MedianCovert || f.Group == FeatherGroup.GreaterCovert || f.Group == FeatherGroup.Plume) return pl["covert"];
                return BirdSpec.DefaultFeather(pl, f, u, sv);
            };
            s.FeatherBands = g => g == FeatherGroup.Tail ? new[] { 0.84f, 0.88f } : null;
            // 0.2 high-detail face
            s.LowerBeakLen = 0.98f; s.BeakGape = 10f * F.Deg; s.BeakTipFrom = 0.9f;
            return s;
        }

        /// <summary>Older eagle parameters, still the template of hawk, falcon and phoenix (the eagle itself: SpeciesModels.BaldEagle). Dark brown body, white head and tail, big yellow hooked beak, broad fingered wings, yellow talons.</summary>
        internal static BirdSpec EagleTemplate()
        {
            var s = new BirdSpec { Id = "eagle", Name = "Eagle", Playable = true, FlapHz = 2.1f, GlideTendency = 0.85f, Gait = GaitStyle.Walk, StrideLength = 0.16f };
            s.BodyLen = 0.46f; s.BodyW = 0.125f; s.BodyTop = 0.115f; s.BodyBot = 0.14f; s.GirthPos = 0.6f; s.Posture = 42f * F.Deg; s.CyFront = 0.02f;
            s.NeckBase = new Vector3(0, 0.05f, 0.17f); s.NeckEnd = new Vector3(0, 0.08f, 0.06f); s.NeckBend = new Vector3(0, 0.05f, 0.04f); s.NeckR0 = 0.085f; s.NeckR1 = 0.06f;
            s.HeadLen = 0.15f; s.HeadW = 0.052f; s.HeadTop = 0.056f; s.HeadBot = 0.05f; s.HeadCenter = new Vector3(0, 0.03f, 0.035f); s.HeadFrontTaper = 0.6f; s.HeadPitch = -0.15f;
            s.EyeR = 0.0105f; s.EyeT = 0.66f; s.EyeUp = 0.22f; s.EyeFront = 0.18f; s.EyeGap = 4.4f; s.EyeLevel = 0.42f; s.Iris = C(0xEFE08A); s.EyePupil = 0.3f;
            s.Beak = BeakStyle.Hooked; s.BeakLen = 0.075f; s.BeakW = 0.03f; s.BeakH = 0.045f; s.BeakHook = 0.5f; s.BeakDroop = 6f * F.Deg; s.BeakT = 0.82f; s.BeakY = -0.05f;
            s.HalfSpan = 1.0f; s.ArmFrac = 0.47f; s.Chord = 0.42f; s.PrimaryLen = 0.5f; s.Fingers = 0.9f; s.TipRound = 0.55f; s.Secondaries = 14;
            s.TailCount = 12; s.TailLen = 0.32f; s.TailW = 0.06f; s.TailSpread = 28f * F.Deg; s.TailShape = 0.12f; s.TailDroop = 14f * F.Deg;
            s.HipHeight = 0.2f; s.Tibia = 0.15f; s.Tarsus = 0.1f; s.LegR = 0.013f; s.ThighR = 0.05f; s.ToeLen = 0.07f; s.ClawLen = 0.035f; s.TalonThick = 1.3f; s.FeatheredTarsus = 0.3f;
            var p = s.Palette;
            p.Set("back", 0x3B2717).Set("belly", 0x34241A).Set("head", 0xF4F1EA).Set("covert", 0x4A3220).Set("secondary", 0x2E2119).Set("primary", 0x1C1612)
             .Set("tail", 0xF2EFE8).Set("beak", 0xF2C02A).Set("beak_tip", 0xE3AA1A).Set("cere", 0xF5CF4C).Set("legs", 0xF0C22E).Set("claw", 0x141210).Set("thigh", 0x3A2818).Set("underwing", 0x2C2018)
             .Set("undertail", 0xEAE6DC);
            s.PrimarySlots = new[] { "back", "belly", "covert", "secondary", "thigh" };
            s.SecondarySlots = new[] { "head", "tail" };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["back"], pl["head"], F.Smooth(0.05f, 0.35f, t));
            s.HeadColor = (pl, n, up) => F.Mix(pl["head"], F.Mul(pl["head"], 0.92f), F.Smooth(0f, -0.8f, up));
            // 0.2 high-detail face
            s.Brow = 1f; s.EyeLidColor = C(0xE8C860); s.BeakTipFrom = 0.72f;
            return s;
        }

        /// <summary>Common raven: glossy blue-black, heavy beak, wedge tail, shaggy throat.</summary>
        public static BirdSpec Raven()
        {
            var s = new BirdSpec { Id = "raven", Name = "Raven", Playable = true, FlapHz = 3.6f, GlideTendency = 0.5f, Gait = GaitStyle.Walk, StrideLength = 0.09f };
            s.BodyLen = 0.31f; s.BodyW = 0.08f; s.BodyTop = 0.072f; s.BodyBot = 0.086f; s.GirthPos = 0.6f; s.Posture = 24f * F.Deg; s.CyFront = 0.012f;
            s.NeckBase = new Vector3(0, 0.03f, 0.115f); s.NeckEnd = new Vector3(0, 0.055f, 0.05f); s.NeckBend = new Vector3(0, 0.035f, 0.035f); s.NeckR0 = 0.05f; s.NeckR1 = 0.036f;
            // 0.3.1 (photo reference): flatter, shorter head with a full face; the deep bill base continues the forehead line;
            // eye close behind the nasal bristles, just above the gape line
            s.HeadLen = 0.082f; s.HeadW = 0.031f; s.HeadTop = 0.03f; s.HeadBot = 0.029f; s.HeadCenter = new Vector3(0, 0.015f, 0.022f); s.HeadFrontTaper = 0.86f;
            s.EyeR = 0.0068f; s.EyeT = 0.62f; s.EyeUp = 0.3f; s.Iris = C(0x2A1F18); s.EyeGap = 3.7f; s.EyeLevel = 0.32f;
            s.Beak = BeakStyle.Pointed; s.BeakLen = 0.072f; s.BeakW = 0.02f; s.BeakH = 0.031f; s.BeakHook = 0.16f; s.BeakT = 0.9f; s.BeakY = 0.14f;
            s.HackleCount = 7; s.HackleLen = 0.05f;
            s.HalfSpan = 0.6f; s.ArmFrac = 0.44f; s.Chord = 0.23f; s.PrimaryLen = 0.33f; s.Fingers = 0.55f; s.TipRound = 0.45f;
            s.TailCount = 12; s.TailLen = 0.24f; s.TailW = 0.04f; s.TailSpread = 26f * F.Deg; s.TailShape = 0.35f; s.TailDroop = 9f * F.Deg;
            s.HipHeight = 0.1f; s.Tibia = 0.07f; s.Tarsus = 0.065f; s.LegR = 0.0058f; s.ThighR = 0.022f; s.ToeLen = 0.05f; s.ClawLen = 0.014f;
            var p = s.Palette;
            p.Set("back", 0x121522).Set("belly", 0x0E1018).Set("head", 0x13151F).Set("covert", 0x171B2E).Set("secondary", 0x141829).Set("primary", 0x101320)
             .Set("tail", 0x121626).Set("beak", 0x101012).Set("legs", 0x111113).Set("sheen", 0x2A3A6A).Set("sheen2", 0x3A2A5A);
            s.PrimarySlots = new[] { "back", "belly", "head", "covert", "secondary", "primary", "tail" };
            s.SecondarySlots = new[] { "sheen", "sheen2" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var c = BirdSpec.DefaultBody(pl, t, up, side, pos);
                return F.Mix(c, pl["sheen"], 0.25f * F.Smooth(0.2f, 0.9f, up));
            };
            s.FeatherColor = (pl, f, u, sv) =>
            {
                var c = BirdSpec.DefaultFeather(pl, f, u, sv);
                return F.Mix(c, f.Index % 2 == 0 ? pl["sheen"] : pl["sheen2"], 0.18f * F.Smooth(0.2f, 0.8f, u));
            };
            // 0.2 high-detail face
            s.BeakTipFrom = 1.1f;
            return s;
        }

        /// <summary>Ostrich (male): ~2.3 m, black body plumes, white wing and tail plumes, bare pink-grey neck and thighs, two toes. Cannot fly.</summary>
        public static BirdSpec Ostrich()
        {
            var s = new BirdSpec { Id = "ostrich", Name = "Ostrich", Playable = true, CanFly = false, FlapHz = 2.5f, GlideTendency = 0f, Gait = GaitStyle.Run, StrideLength = 1.2f };
            s.BodyLen = 1.05f; s.BodyW = 0.33f; s.BodyTop = 0.32f; s.BodyBot = 0.34f; s.GirthPos = 0.55f; s.Posture = 6f * F.Deg; s.BodyEnds = 0.42f; s.CyRear = 0.03f;
            s.NeckBase = new Vector3(0, 0.2f, 0.4f); s.NeckEnd = new Vector3(0, 0.95f, 0.2f); s.NeckBend = new Vector3(0, 0.35f, 0.3f); s.NeckR0 = 0.085f; s.NeckR1 = 0.038f;
            s.HeadLen = 0.15f; s.HeadW = 0.045f; s.HeadTop = 0.05f; s.HeadBot = 0.04f; s.HeadCenter = new Vector3(0, 0.03f, 0.04f); s.HeadFrontTaper = 0.75f; s.HeadGirth = 0.38f;
            s.EyeR = 0.022f; s.EyeT = 0.48f; s.EyeUp = 0.2f; s.Iris = C(0x3A2514);
            s.Beak = BeakStyle.Flat; s.BeakLen = 0.1f; s.BeakW = 0.045f; s.BeakH = 0.026f; s.BeakHook = 0.05f; s.BeakDroop = 6f * F.Deg; s.BeakT = 0.8f; s.BeakY = -0.15f;
            s.HalfSpan = 0.8f; s.ArmFrac = 0.4f; s.Chord = 0.42f; s.PrimaryLen = 0.42f; s.TipRound = 0.7f; s.Primaries = 8; s.Secondaries = 8; s.WingDroop = 0.5f; s.FeatherSoft = 0.18f;
            s.ShoulderX = 0.7f; s.ShoulderY = 0.55f; s.ShoulderZ = 0.2f;
            s.TailCount = 9; s.TailLen = 0.42f; s.TailW = 0.1f; s.TailSpread = 60f * F.Deg; s.TailShape = 0.2f; s.TailDroop = 30f * F.Deg; s.TailPlume = 0.25f;
            s.HipHeight = 1.0f; s.HipX = 0.4f; s.HipY = -0.25f; s.HipZ = -0.04f; s.Tibia = 0.6f; s.Tarsus = 0.55f; s.LegR = 0.032f; s.ThighR = 0.11f;
            s.ToeLen = 0.17f; s.ClawLen = 0.05f; s.Toes = ToeLayout.Didactyl;
            var p = s.Palette;
            p.Set("back", 0x17161A).Set("belly", 0x1C1A1E).Set("rump", 0x1A181C).Set("covert", 0x1E1C20).Set("secondary", 0xEDEAE4).Set("primary", 0xF2EFEA).Set("tertial", 0xE8E4DC)
             .Set("tail", 0xF0ECE4).Set("head", 0xA08C88).Set("neck", 0xB49A94).Set("beak", 0xC9A88C).Set("beak_tip", 0xAA8A70).Set("legs", 0xC79A90).Set("thigh", 0xC4948A).Set("claw", 0x3A3230)
             .Set("underwing", 0xEDEAE4);
            s.PrimarySlots = new[] { "back", "belly", "rump", "covert" };
            s.SecondarySlots = new[] { "secondary", "primary", "tertial", "tail" };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["back"], pl["neck"], F.Smooth(0.0f, 0.12f, t));
            s.HeadColor = (pl, n, up) => F.Mix(pl["head"], F.Mul(pl["head"], 0.85f), F.Smooth(0.2f, 0.9f, up));
            // 0.2 high-detail face
            s.BeakGape = 18f * F.Deg; s.LowerBeakLen = 0.97f;
            return s;
        }

        // ------------------------------------------------------------------ NPC

        /// <summary>Blue jay: blue crest/back/wings with black bars and white patches, white face and belly, black necklace.</summary>
        public static BirdSpec BlueJay()
        {
            var s = Pigeon();
            s.Id = "blue_jay"; s.Name = "Blue Jay"; s.Playable = false; s.HeadBob = false; s.Gait = GaitStyle.Hop; s.FlapHz = 7.5f; s.GlideTendency = 0.2f;
            Scale(s, 0.62f);
            s.BodyW *= 0.95f; s.Posture = 24f * F.Deg;
            s.HeadLen *= 1.05f; s.HeadW *= 1.05f; s.EyeR *= 0.9f; s.Iris = C(0x1A1410);
            s.Beak = BeakStyle.Conical; s.BeakLen = 0.022f; s.BeakW = 0.0065f; s.BeakH = 0.0075f; s.BeakHook = 0.08f;
            s.CrestCount = 6; s.CrestLen = 0.026f; s.CrestAngle = 32f * F.Deg;
            s.HalfSpan = 0.19f; s.Chord = 0.07f; s.PrimaryLen = 0.1f; s.TipRound = 0.5f;
            s.TailLen = 0.12f; s.TailW = 0.018f; s.TailShape = 0.18f; s.TailSpread = 22f * F.Deg;
            s.HipHeight = 0.042f; s.Tibia = 0.03f; s.Tarsus = 0.033f; s.LegR = 0.0022f; s.ToeLen = 0.022f;
            var p = new BirdPalette();
            p.Set("back", 0x4D79B8).Set("head", 0x5A86C4).Set("crown", 0x5A86C4).Set("face", 0xEEF0F2).Set("throat", 0xF2F3F4).Set("belly", 0xE6E8EA).Set("breast", 0xD8DCE0)
             .Set("necklace", 0x111216).Set("covert", 0x3F7BD0).Set("secondary", 0x2F6CC6).Set("primary", 0x2A5FB4).Set("bar", 0x0F1218).Set("white", 0xF4F5F6)
             .Set("tail", 0x3A6CC0).Set("beak", 0x141416).Set("legs", 0x2A2C30).Set("underwing", 0xBFC6CE);
            s.Palette = p;
            s.PrimarySlots = new[] { "back", "head", "crown", "covert", "secondary", "primary", "tail" };
            s.SecondarySlots = new[] { "face", "throat", "belly", "breast" };
            s.NeckColor = (pl, t, up, side, pos) =>
            {
                var c = F.Mix(pl["throat"], pl["back"], F.Smooth(-0.1f, 0.35f, up));
                float collar = F.Smooth(0.25f, 0.4f, t) * F.Smooth(0.75f, 0.6f, t) * F.Smooth(0.3f, -0.1f, up);
                return F.Mix(c, pl["necklace"], collar);
            };
            s.HeadColor = (pl, n, up) =>
            {
                var c = F.Mix(pl["face"], pl["crown"], F.Smooth(0.2f, 0.5f, n.Y + 0.2f * n.Z));
                float stripe = F.Smooth(0.08f, 0.0f, F.Abs(n.Y + 0.05f - 0.3f * (n.Z - 0.3f))) * F.Smooth(-0.2f, 0.2f, n.Z);
                return F.Mix(c, pl["necklace"], stripe * 0.9f);
            };
            s.FeatherBands = g => g == FeatherGroup.Secondary || g == FeatherGroup.Tail || g == FeatherGroup.GreaterCovert ? new[] { 0.3f, 0.36f, 0.55f, 0.61f, 0.8f, 0.86f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                bool bar = (u > 0.3f && u < 0.36f) || (u > 0.55f && u < 0.61f) || (u > 0.8f && u < 0.86f);
                switch (f.Group)
                {
                    case FeatherGroup.Secondary: if (u > 0.86f) return pl["white"]; return bar ? pl["bar"] : pl["secondary"];
                    case FeatherGroup.GreaterCovert: return bar ? pl["bar"] : pl["covert"];
                    case FeatherGroup.Tail: if (u > 0.86f && f.Frac > 0.3f) return pl["white"]; return bar ? pl["bar"] : pl["tail"];
                    case FeatherGroup.Crest: return pl["crown"];
                    case FeatherGroup.Plume: return pl["back"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            return s;
        }

        /// <summary>Woodpecker (hairy/great-spotted type): black back with white patch, white underparts, barred wings, red crown, stiff tail.</summary>
        public static BirdSpec Woodpecker()
        {
            var s = Pigeon();
            s.Id = "woodpecker"; s.Name = "Woodpecker"; s.Playable = true; /* 0.3: playable (NPCs share the model) */ s.HeadBob = false; s.Gait = GaitStyle.Hop; s.FlapHz = 9f; s.Undulating = 0.6f;
            Scale(s, 0.58f);
            s.Posture = 36f * F.Deg; s.BodyLen *= 1.05f;
            s.HeadLen *= 1.1f; s.EyeR *= 1.05f; s.Iris = C(0x3A2214);
            s.Beak = BeakStyle.Chisel; s.BeakLen = 0.028f; s.BeakW = 0.0055f; s.BeakH = 0.0065f; s.BeakHook = 0f; s.BeakDroop = 0f;
            s.HalfSpan = 0.19f; s.Chord = 0.065f; s.PrimaryLen = 0.095f; s.TipRound = 0.5f;
            s.TailCount = 10; s.TailLen = 0.085f; s.TailW = 0.014f; s.TailShape = 0.5f; s.TailSpread = 18f * F.Deg; s.TailDroop = 25f * F.Deg;
            s.HipHeight = 0.032f; s.Tibia = 0.024f; s.Tarsus = 0.02f; s.LegR = 0.0022f; s.ToeLen = 0.02f; s.ClawLen = 0.006f; s.Toes = ToeLayout.Zygodactyl;
            var p = new BirdPalette();
            p.Set("back", 0x141416).Set("white", 0xF1F1EE).Set("belly", 0xEDECE8).Set("head", 0x151517).Set("face", 0xF1F1EE).Set("crown", 0xD3202A)
             .Set("covert", 0x151517).Set("secondary", 0x18181A).Set("primary", 0x18181A).Set("tail", 0x141416).Set("beak", 0x3A3A3E).Set("legs", 0x5A5C60).Set("undertail", 0xE0505A).Set("underwing", 0x9A9A9A);
            s.Palette = p;
            s.PrimarySlots = new[] { "back", "head", "covert", "secondary", "primary", "tail" };
            s.SecondarySlots = new[] { "crown", "undertail" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var c = BirdSpec.DefaultBody(pl, t, up, side, pos);
                float patch = F.Smooth(0.25f, 0.6f, up) * F.Smooth(0.3f, 0.45f, t) * F.Smooth(0.75f, 0.6f, t) * F.Smooth(0.5f, 0.15f, F.Abs(side));
                return F.Mix(c, pl["white"], patch);
            };
            s.HeadColor = (pl, n, up) =>
            {
                Vector4 c = pl["face"];
                float cap = F.Smooth(0.25f, 0.45f, n.Y);
                float stripe = F.Smooth(0.12f, 0.0f, F.Abs(n.Y + 0.05f)) * F.Smooth(-0.6f, -0.2f, n.Z); // black eye/cheek stripe behind the eye
                float mous = F.Smooth(0.1f, 0.0f, F.Abs(n.Y + 0.5f)) * F.Smooth(-0.3f, 0.3f, n.Z);
                c = F.Mix(c, pl["head"], F.Clamp01(stripe + mous));
                // 0.3.1 (photo reference, great spotted male): black crown, white forehead, red patch only on the nape
                c = F.Mix(c, pl["head"], cap * F.Smooth(0.75f, 0.5f, n.Z));
                float nape = F.Smooth(-0.3f, -0.6f, n.Z) * F.Smooth(-0.1f, 0.2f, n.Y) * F.Smooth(1.0f, 0.65f, n.Y);
                return F.Mix(c, pl["crown"], nape);
            };
            s.FeatherBands = g => g == FeatherGroup.Primary || g == FeatherGroup.Secondary ? new[] { 0.25f, 0.33f, 0.5f, 0.58f, 0.75f, 0.83f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                bool spot = sv != 0 && ((u > 0.25f && u < 0.33f) || (u > 0.5f && u < 0.58f) || (u > 0.75f && u < 0.83f));
                switch (f.Group)
                {
                    case FeatherGroup.Primary: case FeatherGroup.Secondary: return spot ? pl["white"] : pl["primary"];
                    case FeatherGroup.Tail: return f.Frac > 0.7f ? F.Mix(pl["tail"], pl["white"], 0.6f) : pl["tail"];
                    case FeatherGroup.Plume: return pl["back"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["white"], pl["back"], F.Smooth(-0.05f, 0.4f, up)), pl["head"], F.Smooth(0.85f, 1f, t) * F.Smooth(0.2f, 0.6f, up));
            s.NeckColorHD = null;
            // 0.3 playable: stiff pointed prop tail, HD face, short fluff
            s.FeatherSoft = 0f; s.TailPlume = 0f; s.Fluff = 0.8f;
            s.EyeLidColor = C(0x2A2A2C); s.LowerBeakLen = 0.97f; s.BeakGape = 14f * F.Deg; s.BeakTipFrom = 0.8f;
            s.Palette.Set("beak_tip", 0x26262A);
            return s;
        }

        /// <summary>Tawny-type owl: big round head with facial disc, large forward eyes, mottled brown plumage, feathered legs.</summary>
        public static BirdSpec Owl()
        {
            var s = new BirdSpec { Id = "owl", Name = "Owl", Playable = false, FlapHz = 2.8f, GlideTendency = 0.6f, Gait = GaitStyle.Hop, StrideLength = 0.06f };
            s.BodyLen = 0.24f; s.BodyW = 0.095f; s.BodyTop = 0.085f; s.BodyBot = 0.1f; s.GirthPos = 0.55f; s.Posture = 62f * F.Deg; s.BodyEnds = 0.45f; s.CyFront = 0.01f;
            s.NeckBase = new Vector3(0, 0.03f, 0.08f); s.NeckEnd = new Vector3(0, 0.035f, 0.02f); s.NeckBend = new Vector3(0, 0.02f, 0.012f); s.NeckR0 = 0.07f; s.NeckR1 = 0.065f;
            s.HeadLen = 0.11f; s.HeadW = 0.066f; s.HeadTop = 0.064f; s.HeadBot = 0.058f; s.HeadCenter = new Vector3(0, 0.028f, -0.005f); s.HeadFrontTaper = 0.95f; s.HeadGirth = 0.5f;
            s.FacialDisc = 1f; s.HeadPitch = 0f;
            s.EyeR = 0.0155f; s.EyeT = 0.86f; s.EyeUp = 0.32f; s.EyeFront = 0.82f; s.Iris = C(0xF2A818); s.EyePupil = 0.75f;
            s.Beak = BeakStyle.Hooked; s.BeakLen = 0.024f; s.BeakW = 0.011f; s.BeakH = 0.016f; s.BeakHook = 0.6f; s.BeakDroop = 40f * F.Deg; s.BeakT = 0.9f; s.BeakY = -0.05f;
            s.HalfSpan = 0.5f; s.ArmFrac = 0.46f; s.Chord = 0.22f; s.PrimaryLen = 0.26f; s.TipRound = 0.75f; s.Fingers = 0.25f;
            s.TailCount = 12; s.TailLen = 0.15f; s.TailW = 0.035f; s.TailSpread = 26f * F.Deg; s.TailShape = 0.1f; s.TailDroop = 16f * F.Deg;
            s.HipHeight = 0.075f; s.Tibia = 0.06f; s.Tarsus = 0.045f; s.LegR = 0.008f; s.ThighR = 0.03f; s.ToeLen = 0.032f; s.ClawLen = 0.016f; s.FeatheredTarsus = 1f; s.Toes = ToeLayout.Zygodactyl; s.TalonThick = 1.2f;
            var p = s.Palette;
            p.Set("back", 0x6E4B2E).Set("belly", 0xB38A5E).Set("breast", 0xA87E52).Set("head", 0x7A5434).Set("face", 0xC9A57A).Set("disc_rim", 0x4A2E1A)
             .Set("covert", 0x6A4628).Set("secondary", 0x7A5634).Set("primary", 0x6E4E30).Set("tail", 0x6E4E30).Set("beak", 0xD8C48A).Set("legs", 0xC9A57A).Set("thigh", 0xC9A57A).Set("claw", 0x2A2420)
             .Set("dark", 0x3A2414).Set("underwing", 0xC8A880);
            s.PrimarySlots = new[] { "back", "head", "covert", "secondary", "primary", "tail" };
            s.SecondarySlots = new[] { "belly", "breast", "face", "thigh", "legs" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var c = BirdSpec.DefaultBody(pl, t, up, side, pos);
                // mottling / vertical streaks
                float streak = F.Smooth(0.55f, 0.9f, F.Sin(pos.X * 160f + F.Sin(pos.Z * 90f) * 2f) * 0.5f + 0.5f) * F.Smooth(0.2f, -0.4f, up);
                float mott = F.Hash((int)(pos.X * 140), (int)(pos.Y * 140), (int)(pos.Z * 140));
                return F.Mix(F.Mul(c, 0.85f + 0.3f * mott), pl["dark"], streak * 0.55f);
            };
            s.HeadColor = (pl, n, up) =>
            {
                float m = F.Hash((int)(n.X * 9), (int)(n.Y * 9), (int)(n.Z * 9));
                return F.Mul(F.Mix(pl["head"], pl["face"], F.Smooth(0.3f, 0.8f, n.Z) * 0.5f), 0.82f + 0.3f * m);
            };
            s.FeatherColor = (pl, f, u, sv) =>
            {
                var c = BirdSpec.DefaultFeather(pl, f, u, sv);
                if (f.Group == FeatherGroup.Primary || f.Group == FeatherGroup.Secondary || f.Group == FeatherGroup.Tail)
                {
                    float bar = F.Smooth(0.2f, 0.6f, F.Sin(u * 22f + f.Index) * 0.5f + 0.5f);
                    c = F.Mix(c, pl["dark"], bar * 0.45f);
                }
                if (f.Group == FeatherGroup.GreaterCovert || f.Group == FeatherGroup.MedianCovert) c = F.Mix(c, pl["belly"], F.Smooth(0.75f, 0.95f, u) * 0.6f);
                return c;
            };
            // 0.2 high-detail face
            s.EyeLidColor = C(0x1C1814); s.BeakGape = 18f * F.Deg;
            return s;
        }

        /// <summary>European robin: orange face and breast bordered grey, olive-brown back, white belly, thin legs.</summary>
        public static BirdSpec Robin()
        {
            var s = Pigeon();
            s.Id = "robin"; s.Name = "Robin"; s.Playable = false; s.HeadBob = false; s.Gait = GaitStyle.Hop; s.FlapHz = 13f; s.GlideTendency = 0.1f; s.DisplayScale = 1.6f;
            Scale(s, 0.4f);
            s.BodyW *= 1.12f; s.BodyBot *= 1.15f; s.BodyTop *= 1.05f; s.Posture = 26f * F.Deg; s.GirthPos = 0.62f;
            s.NeckEnd *= 0.8f; s.HeadLen *= 1.12f; s.HeadW *= 1.15f; s.HeadTop *= 1.12f; s.HeadBot *= 1.1f;
            s.EyeR *= 1.12f; s.Iris = C(0x18120E); // 0.3.1: was 1.5 (cartoonish)
            s.Beak = BeakStyle.Pointed; s.BeakLen = 0.011f; s.BeakW = 0.0028f; s.BeakH = 0.0028f; s.BeakHook = 0.05f;
            s.HalfSpan = 0.112f; s.Chord = 0.038f; s.PrimaryLen = 0.058f; s.TipRound = 0.45f;
            s.TailLen = 0.058f; s.TailW = 0.01f; s.TailShape = 0f; s.TailSpread = 22f * F.Deg; s.TailDroop = 4f * F.Deg;
            s.HipHeight = 0.03f; s.Tibia = 0.02f; s.Tarsus = 0.025f; s.LegR = 0.0012f; s.ToeLen = 0.014f; s.ClawLen = 0.0035f;
            var p = new BirdPalette();
            p.Set("back", 0x7A6646).Set("head", 0x7A6646).Set("face", 0xE06A26).Set("breast", 0xE36A24).Set("belly", 0xEDE9E1).Set("border", 0x9AA2A8)
             .Set("covert", 0x7A6646).Set("secondary", 0x6E5B3E).Set("primary", 0x5E4E36).Set("tail", 0x6A5638).Set("beak", 0x1C1814).Set("legs", 0x7A5C46).Set("underwing", 0xC8B48A).Set("undertail", 0xE8E2D6);
            s.Palette = p;
            s.FeatherBands = null;
            s.PrimarySlots = new[] { "back", "head", "covert", "secondary", "primary", "tail" };
            s.SecondarySlots = new[] { "face", "breast" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var c = BirdSpec.DefaultBody(pl, t, up, side, pos);
                float orange = F.Smooth(0.55f, 0.75f, t) * F.Smooth(0.3f, -0.1f, up);
                c = F.Mix(c, pl["breast"], orange);
                float border = F.Smooth(0.55f, 0.75f, t) * F.Smooth(0.0f, 0.15f, up) * F.Smooth(0.5f, 0.3f, up);
                return F.Mix(c, pl["border"], border * 0.8f);
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["breast"], pl["back"], F.Smooth(0.05f, 0.45f, up));
            s.HeadColor = (pl, n, up) =>
            {
                float face = F.Smooth(-0.2f, 0.3f, n.Z) * F.Smooth(0.45f, 0.2f, n.Y);
                var c = F.Mix(pl["head"], pl["face"], face);
                float border = F.Smooth(0.2f, 0.32f, n.Y) * F.Smooth(0.5f, 0.38f, n.Y) * F.Smooth(-0.4f, 0.2f, n.Z);
                return F.Mix(c, pl["border"], border * 0.6f);
            };
            s.FeatherColor = (pl, f, u, sv) => f.Group == FeatherGroup.Plume ? pl["back"] : BirdSpec.DefaultFeather(pl, f, u, sv);
            return s;
        }

        /// <summary>Canada goose: long black neck, white chinstrap, brown-grey barred body, white undertail, black webbed feet.</summary>
        public static BirdSpec WildGoose()
        {
            var s = new BirdSpec { Id = "wild_goose", Name = "Wild Goose", Playable = false, Swims = true, FlapHz = 3.2f, GlideTendency = 0.35f, Gait = GaitStyle.Waddle, StrideLength = 0.14f };
            s.BodyLen = 0.56f; s.BodyW = 0.15f; s.BodyTop = 0.12f; s.BodyBot = 0.14f; s.GirthPos = 0.52f; s.Posture = 8f * F.Deg; s.BodyEnds = 0.5f; s.CyRear = 0.02f;
            s.NeckBase = new Vector3(0, 0.05f, 0.22f); s.NeckEnd = new Vector3(0, 0.32f, 0.13f); s.NeckBend = new Vector3(0, 0.12f, 0.16f); s.NeckR0 = 0.055f; s.NeckR1 = 0.03f;
            s.HeadLen = 0.1f; s.HeadW = 0.03f; s.HeadTop = 0.034f; s.HeadBot = 0.03f; s.HeadCenter = new Vector3(0, 0.015f, 0.03f); s.HeadFrontTaper = 0.8f;
            s.EyeR = 0.0065f; s.EyeT = 0.56f; s.EyeUp = 0.3f; s.Iris = C(0x1E1612);
            s.Beak = BeakStyle.Flat; s.BeakLen = 0.055f; s.BeakW = 0.024f; s.BeakH = 0.02f; s.BeakHook = 0.08f; s.BeakDroop = 8f * F.Deg; s.BeakT = 0.86f; s.BeakY = -0.1f;
            s.HalfSpan = 0.8f; s.ArmFrac = 0.45f; s.Chord = 0.27f; s.PrimaryLen = 0.37f; s.TipRound = 0.25f;
            s.TailCount = 14; s.TailLen = 0.14f; s.TailW = 0.035f; s.TailSpread = 34f * F.Deg; s.TailShape = 0.15f; s.TailDroop = 2f * F.Deg;
            s.HipHeight = 0.13f; s.HipZ = -0.08f; s.Tibia = 0.1f; s.Tarsus = 0.085f; s.LegR = 0.008f; s.ThighR = 0.03f; s.ToeLen = 0.07f; s.ClawLen = 0.01f; s.Toes = ToeLayout.Webbed;
            var p = s.Palette;
            p.Set("back", 0x6E604E).Set("belly", 0xB8AA94).Set("breast", 0xC4B7A2).Set("rump", 0x2A2622).Set("undertail", 0xF2F0EA).Set("neck", 0x141414).Set("head", 0x141414).Set("chin", 0xF4F2EE)
             .Set("covert", 0x6A5C4A).Set("fringe", 0xBDB09A).Set("secondary", 0x4E4436).Set("primary", 0x2E2A26).Set("tail", 0x1A1816).Set("beak", 0x161616).Set("legs", 0x1E1E1E).Set("underwing", 0x7A6E5E);
            s.PrimarySlots = new[] { "back", "belly", "breast", "covert", "secondary" };
            s.SecondarySlots = new[] { "neck", "head", "tail" };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["breast"], pl["neck"], F.Smooth(0.08f, 0.2f, t));
            s.HeadColor = (pl, n, up) =>
            {
                float strap = F.Smooth(0.3f, 0.6f, F.Abs(n.X)) * F.Smooth(0.15f, -0.15f, n.Y) * F.Smooth(-0.6f, -0.2f, n.Z) * F.Smooth(0.6f, 0.3f, n.Z);
                strap = F.Max(strap, F.Smooth(-0.55f, -0.8f, n.Y) * F.Smooth(-0.5f, -0.1f, n.Z) * F.Smooth(0.5f, 0.2f, n.Z));
                return F.Mix(pl["head"], pl["chin"], F.Clamp01(strap * 1.6f));
            };
            s.FeatherColor = (pl, f, u, sv) =>
            {
                var c = BirdSpec.DefaultFeather(pl, f, u, sv);
                if (f.Group == FeatherGroup.GreaterCovert || f.Group == FeatherGroup.MedianCovert || f.Group == FeatherGroup.Tertial) c = F.Mix(c, pl["fringe"], F.Smooth(0.78f, 0.95f, u));
                if (f.Group == FeatherGroup.Plume) return pl["undertail"];
                return c;
            };
            return s;
        }

        /// <summary>Eurasian magpie: black and white, glossy blue-green wings, long graduated iridescent tail.</summary>
        public static BirdSpec Magpie()
        {
            var s = Raven();
            s.Id = "magpie"; s.Name = "Magpie"; s.Playable = false; s.FlapHz = 6f; s.Gait = GaitStyle.Hop; s.Undulating = 0.3f; s.GlideTendency = 0.2f;
            Scale(s, 0.5f);
            s.HackleCount = 0;
            s.Beak = BeakStyle.Pointed; s.BeakLen = 0.03f; s.BeakW = 0.009f; s.BeakH = 0.011f; s.BeakHook = 0.12f;
            s.HalfSpan = 0.28f; s.Chord = 0.1f; s.PrimaryLen = 0.14f; s.TipRound = 0.6f; s.Fingers = 0.3f;
            s.TailCount = 12; s.TailLen = 0.25f; s.TailW = 0.022f; s.TailShape = 0.55f; s.TailSpread = 18f * F.Deg; s.TailDroop = 6f * F.Deg;
            s.HipHeight = 0.055f; s.Tibia = 0.04f; s.Tarsus = 0.045f; s.LegR = 0.003f; s.ToeLen = 0.028f;
            var p = new BirdPalette();
            p.Set("back", 0x111216).Set("head", 0x0E0F12).Set("belly", 0xF2F2F0).Set("breast", 0x101114).Set("white", 0xF4F4F2).Set("rump", 0x8A8C90)
             .Set("covert", 0x152238).Set("secondary", 0x1A3A5A).Set("primary", 0x14202E).Set("tail", 0x1E3A2E).Set("tail_sheen", 0x5A2E6A).Set("beak", 0x101012).Set("legs", 0x141416).Set("underwing", 0x3A3C40);
            s.Palette = p;
            s.PrimarySlots = new[] { "back", "head", "breast", "covert" };
            s.SecondarySlots = new[] { "secondary", "primary", "tail", "tail_sheen" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                float belly = F.Smooth(0.05f, -0.25f, up) * F.Smooth(0.15f, 0.3f, t) * F.Smooth(0.82f, 0.68f, t);
                float scap = F.Smooth(0.15f, 0.45f, up) * F.Smooth(0.5f, 0.7f, F.Abs(side)) * F.Smooth(0.45f, 0.6f, t) * F.Smooth(0.85f, 0.7f, t);
                var c = F.Mix(pl["back"], pl["belly"], F.Clamp01(belly + scap));
                return c;
            };
            s.NeckColor = (pl, t, up, side, pos) => pl["head"];
            s.HeadColor = (pl, n, up) => pl["head"];
            s.FeatherColor = (pl, f, u, sv) =>
            {
                switch (f.Group)
                {
                    case FeatherGroup.Primary: return sv < 0 && u > 0.15f && u < 0.85f ? pl["white"] : pl["primary"];
                    case FeatherGroup.Tail: return F.Mix(pl["tail"], pl["tail_sheen"], F.Smooth(0.3f, 0.9f, u));
                    case FeatherGroup.Tertial: return pl["secondary"];
                    case FeatherGroup.Plume: return pl["rump"];
                    case FeatherGroup.MedianCovert: if (f.Index < 0 && f.Frac < 0.35f) return pl["white"]; return pl["covert"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            return s;
        }

        // ------------------------------------------------------------------ 0.2 PLAYABLE

        /// <summary>Peregrine falcon: slate-blue back, dark "helmet" and moustache, barred cream underparts, long pointed wings, yellow cere/feet.</summary>
        public static BirdSpec Falcon()
        {
            var s = EagleTemplate();
            s.Id = "falcon"; s.Name = "Peregrine Falcon"; s.Playable = true; s.FlapHz = 4.6f; s.GlideTendency = 0.55f; s.StrideLength = 0.07f;
            Scale(s, 0.48f);
            s.BodyW *= 1.05f; s.Posture = 38f * F.Deg;
            s.HeadLen *= 0.85f; s.HeadW *= 1.12f; s.HeadTop *= 1.08f; s.HeadPitch = 0f; s.HeadFrontTaper = 0.72f;
            s.EyeR *= 1.45f; s.Iris = C(0x1E1410); s.EyePupil = 0.7f; s.EyeGap = 3.3f; s.EyeLevel = 0.38f; // 0.3.1: big eye close behind the cere
            s.Beak = BeakStyle.Hooked; s.BeakLen = 0.022f; s.BeakW = 0.012f; s.BeakH = 0.017f; s.BeakHook = 0.75f; s.BeakDroop = 18f * F.Deg;
            s.HalfSpan = 0.53f; s.ArmFrac = 0.38f; s.Chord = 0.14f; s.PrimaryLen = 0.3f; s.Fingers = 0f; s.TipRound = 0.12f; s.Secondaries = 12;
            s.TailLen = 0.15f; s.TailW = 0.026f; s.TailShape = 0.05f; s.TailSpread = 20f * F.Deg;
            s.FeatheredTarsus = 0.2f; s.TalonThick = 1.15f;
            var p = new BirdPalette();
            p.Set("back", 0x4E5A68).Set("covert", 0x56636F).Set("secondary", 0x46505C).Set("primary", 0x2C323A).Set("tail", 0x4A5560).Set("head", 0x1F242B)
             .Set("belly", 0xE8DCC6).Set("breast", 0xF2E9D8).Set("bar", 0x3C3A3C).Set("face", 0xF4EEE2).Set("beak", 0x5A6670).Set("beak_tip", 0x1A1C20).Set("cere", 0xF0C030)
             .Set("legs", 0xF2C42E).Set("claw", 0x141210).Set("thigh", 0xE0D2BA).Set("underwing", 0xD8CCB6).Set("undertail", 0xE6DCC8);
            s.Palette = p;
            s.PrimarySlots = new[] { "back", "covert", "secondary", "tail" };
            s.SecondarySlots = new[] { "belly", "breast", "thigh" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var c = BirdSpec.DefaultBody(pl, t, up, side, pos);
                float under = F.Smooth(0.1f, -0.35f, up);
                float bars = F.Smooth(0.55f, 0.85f, F.Sin(pos.Y * 520f + F.Sin(pos.X * 300f)) * 0.5f + 0.5f) * under * F.Smooth(0.78f, 0.6f, t);
                c = F.Mix(c, pl["bar"], bars * 0.6f);
                // pale breast
                return F.Mix(c, pl["breast"], under * F.Smooth(0.6f, 0.8f, t) * 0.8f);
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["breast"], pl["head"], F.Smooth(-0.1f, 0.3f, up));
            s.HeadColor = (pl, n, up) =>
            {
                // dark helmet with a moustache stripe below the eye, white cheeks and throat
                float cheek = F.Smooth(0.05f, -0.25f, n.Y) * F.Smooth(0.2f, 0.6f, F.Abs(n.X)) * F.Smooth(-0.3f, 0.1f, n.Z);
                float throat = F.Smooth(-0.3f, -0.6f, n.Y);
                float moustache = F.Smooth(0.25f, 0.45f, n.Z) * F.Smooth(0.1f, -0.2f, n.Y) * F.Smooth(-0.75f, -0.45f, n.Y);
                var c = F.Mix(pl["head"], pl["face"], F.Clamp01(cheek + throat));
                return F.Mix(c, pl["head"], moustache);
            };
            s.FeatherColor = (pl, f, u, sv) =>
            {
                var c = BirdSpec.DefaultFeather(pl, f, u, sv);
                if (f.Group == FeatherGroup.Tail || f.Group == FeatherGroup.Secondary || f.Group == FeatherGroup.GreaterCovert)
                    c = F.Mix(c, F.Mul(c, 0.6f), F.Smooth(0.45f, 0.7f, F.Sin(u * 30f + f.Index * 0.5f) * 0.5f + 0.5f) * 0.6f);
                return c;
            };
            s.FeatherBands = null;
            // 0.2 high-detail face
            s.Brow = 0.9f; s.EyeLidColor = C(0xF0C030); s.BeakTipFrom = 0.7f;
            return s;
        }

        /// <summary>Snowy owl: white with dark spots/bars (more on the wings), round head without ear tufts, yellow eyes, heavily feathered feet.</summary>
        public static BirdSpec SnowyOwl()
        {
            var s = Owl();
            s.Id = "snowy_owl"; s.Name = "Snowy Owl"; s.Playable = true; s.FlapHz = 2.6f; s.GlideTendency = 0.55f;
            Scale(s, 1.4f);
            s.BodyW *= 1.06f; s.Posture = 55f * F.Deg;
            s.FacialDisc = 0.45f;
            s.Iris = C(0xF7D21E); s.EyePupil = 0.6f; s.EyeR *= 0.92f;
            s.BeakLen *= 0.8f; s.FeatheredTarsus = 1f; s.ToeLen *= 1.05f;
            var p = new BirdPalette();
            p.Set("back", 0xF2F1EC).Set("belly", 0xF8F8F4).Set("breast", 0xF6F5F0).Set("head", 0xF7F6F1).Set("face", 0xFBFBF8).Set("disc_rim", 0xE6E4DC)
             .Set("covert", 0xEDEBE4).Set("secondary", 0xEEECE6).Set("primary", 0xECEAE2).Set("tail", 0xF0EEE8).Set("beak", 0x2A2826).Set("legs", 0xF6F5F0).Set("thigh", 0xF6F5F0)
             .Set("claw", 0x1C1A18).Set("dark", 0x3A3632).Set("underwing", 0xF8F8F4);
            s.Palette = p;
            s.PrimarySlots = new[] { "back", "belly", "breast", "head", "covert", "secondary", "primary", "tail" };
            s.SecondarySlots = new[] { "dark" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var c = BirdSpec.DefaultBody(pl, t, up, side, pos);
                float spot = F.Hash((int)(pos.X * 70), (int)(pos.Y * 70), (int)(pos.Z * 70));
                float amount = F.Lerp(0.08f, 0.3f, F.Smooth(-0.4f, 0.6f, up)) * F.Smooth(0.85f, 0.65f, t);
                return F.Mix(c, pl["dark"], spot < amount ? 0.75f : 0f);
            };
            s.HeadColor = (pl, n, up) =>
            {
                float spot = F.Hash((int)(n.X * 14 + 50), (int)(n.Y * 14), (int)(n.Z * 14));
                return F.Mix(pl["head"], pl["dark"], spot < 0.08f * F.Smooth(0.2f, 0.7f, n.Y) * F.Smooth(0.3f, -0.4f, n.Z) ? 0.7f : 0f);
            };
            s.FeatherColor = (pl, f, u, sv) =>
            {
                var c = BirdSpec.DefaultFeather(pl, f, u, sv);
                if (sv < 0 && f.Group != FeatherGroup.Tail) return c;
                float bar = F.Smooth(0.62f, 0.85f, F.Sin(u * 20f + f.Index * 1.3f) * 0.5f + 0.5f);
                float density = f.Group == FeatherGroup.Primary || f.Group == FeatherGroup.Secondary ? 0.7f : f.Group == FeatherGroup.Tail ? 0.5f : 0.45f;
                return F.Mix(c, pl["dark"], bar * density);
            };
            // 0.2 high-detail face
            s.EyeLidColor = C(0x1C1814);
            return s;
        }

        /// <summary>King-penguin-like: upright, black back/head, white belly, orange ear patch and breast blush, flipper wings, webbed feet. Cannot fly; slides and swims.</summary>
        public static BirdSpec Penguin()
        {
            var s = WildGoose();
            s.Id = "penguin"; s.Name = "Penguin"; s.Playable = true; s.CanFly = false; s.Swims = true; s.FlapHz = 3f; s.GlideTendency = 0f;
            s.Gait = GaitStyle.Waddle; s.StrideLength = 0.09f; s.HeadBob = false; s.Undulating = 0f;
            s.BodyLen = 0.62f; s.BodyW = 0.17f; s.BodyTop = 0.15f; s.BodyBot = 0.19f; s.GirthPos = 0.42f; s.BodyEnds = 0.5f; s.Posture = 78f * F.Deg; s.CyFront = 0.01f; s.Breast = 0.35f;
            s.NeckBase = new Vector3(0, 0.02f, 0.27f); s.NeckEnd = new Vector3(0, 0.05f, 0.05f); s.NeckBend = new Vector3(0, 0.03f, 0.03f); s.NeckR0 = 0.12f; s.NeckR1 = 0.075f;
            s.HeadLen = 0.13f; s.HeadW = 0.055f; s.HeadTop = 0.058f; s.HeadBot = 0.052f; s.HeadCenter = new Vector3(0, 0.02f, 0.03f); s.HeadFrontTaper = 0.55f; s.HeadPitch = 0.25f;
            s.EyeR = 0.0085f; s.EyeT = 0.55f; s.EyeUp = 0.28f; s.EyeFront = 0f; s.Iris = C(0x2A1E16); s.EyePupil = 0.6f;
            s.Beak = BeakStyle.Pointed; s.BeakLen = 0.11f; s.BeakW = 0.016f; s.BeakH = 0.02f; s.BeakHook = 0.12f; s.BeakDroop = 10f * F.Deg; s.BeakT = 0.86f; s.BeakY = -0.05f;
            s.HalfSpan = 0.33f; s.ArmFrac = 0.6f; s.Chord = 0.11f; s.PrimaryLen = 0.08f; s.Primaries = 5; s.Secondaries = 6; s.Fingers = 0f; s.TipRound = 0.9f; s.WingDroop = 0.6f; s.FeatherSoft = 0f;
            s.TailCount = 8; s.TailLen = 0.06f; s.TailW = 0.02f; s.TailSpread = 30f * F.Deg; s.TailShape = 0.3f; s.TailDroop = 30f * F.Deg;
            s.HipHeight = 0.07f; s.HipZ = -0.04f; s.Tibia = 0.05f; s.Tarsus = 0.035f; s.LegR = 0.014f; s.ThighR = 0.05f; s.ToeLen = 0.07f; s.ClawLen = 0.012f; s.Toes = ToeLayout.Webbed;
            s.DisplayScale = 1f;
            var p = new BirdPalette();
            p.Set("back", 0x1C2026).Set("head", 0x121418).Set("belly", 0xF4F2EC).Set("breast", 0xF6E7B8).Set("ear", 0xF29A1C).Set("covert", 0x1E232A).Set("secondary", 0x1E232A)
             .Set("primary", 0x1A1E24).Set("tail", 0x16181C).Set("beak", 0x1A1A1C).Set("beak_lower", 0xF07C2A).Set("beak_tip", 0x18181A).Set("legs", 0x2A2A2C).Set("claw", 0x141414)
             .Set("web", 0x2A2A2C).Set("underwing", 0xF0EEE8).Set("undertail", 0xF0EEE8).Set("thigh", 0x1C2026);
            s.Palette = p;
            s.FeatherBands = null;
            s.PrimarySlots = new[] { "back", "head", "covert", "secondary", "primary", "tail" };
            s.SecondarySlots = new[] { "ear", "breast" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                // white front, black back with a sharp border on the flanks, golden blush high on the breast
                float front = F.Smooth(0.12f, -0.12f, up + F.Abs(side) * 0.35f);
                var c = F.Mix(pl["back"], pl["belly"], front);
                return F.Mix(c, pl["breast"], front * F.Smooth(0.65f, 0.85f, t) * 0.8f);
            };
            s.NeckColor = (pl, t, up, side, pos) =>
            {
                float front = F.Smooth(0.05f, -0.2f, up + F.Abs(side) * 0.3f);
                var c = F.Mix(pl["head"], pl["breast"], front * F.Smooth(0.6f, 0.1f, t));
                float ear = F.Smooth(0.45f, 0.8f, t) * F.Smooth(0.3f, 0.7f, F.Abs(side)) * F.Smooth(-0.5f, 0.1f, up);
                return F.Mix(c, pl["ear"], ear);
            };
            s.HeadColor = (pl, n, up) =>
            {
                float ear = F.Smooth(0.45f, 0.75f, F.Abs(n.X)) * F.Smooth(0.2f, -0.35f, n.Z) * F.Smooth(-0.6f, -0.2f, n.Y) * F.Smooth(0.35f, 0.05f, n.Y);
                return F.Mix(pl["head"], pl["ear"], ear);
            };
            s.FeatherColor = (pl, f, u, sv) => sv < 0 ? pl["underwing"] : pl["back"];
            // 0.2 high-detail face
            s.Palette.Set("beak_stripe", 0xF59A3C); s.LowerBeakLen = 0.97f; s.BeakGape = 16f * F.Deg; s.BeakTipFrom = 0.92f;
            s.NeckColorHD = (pl, t, up, side, pos) =>
            {
                // HD: the ear patch lives on the head; on the neck only a narrow stripe runs down the side to the breast blush
                float front = F.Smooth(0.05f, -0.2f, up + F.Abs(side) * 0.3f);
                var c = F.Mix(pl["head"], pl["breast"], front * F.Smooth(0.6f, 0.1f, t));
                float stripe = F.Smooth(0.15f, 0.6f, t) * F.Smooth(0.98f, 0.7f, t) * F.Smooth(0.55f, 0.8f, F.Abs(side)) * F.Smooth(-0.55f, -0.25f, up) * F.Smooth(0.15f, -0.1f, up);
                return F.Mix(c, pl["ear"], stripe);
            };
            return s;
        }

        /// <summary>Toco toucan: black body, white throat/bib, huge orange beak with a black tip, blue eye ring, red undertail.</summary>
        public static BirdSpec Toucan()
        {
            var s = Raven();
            s.Id = "toucan"; s.Name = "Toucan"; s.Playable = true; s.FlapHz = 5f; s.GlideTendency = 0.25f; s.Gait = GaitStyle.Hop; s.Undulating = 0.35f; s.StrideLength = 0.07f;
            Scale(s, 0.95f);
            s.HackleCount = 0; s.Posture = 34f * F.Deg;
            s.HeadLen *= 1.05f; s.HeadW *= 1.1f; s.HeadTop *= 1.1f;
            s.EyeR *= 1.1f; s.Iris = C(0x3A2A18);
            s.Beak = BeakStyle.Pointed; s.BeakLen = 0.19f; s.BeakW = 0.034f; s.BeakH = 0.062f; s.BeakHook = 0.09f; s.BeakDroop = 4f * F.Deg; s.BeakT = 0.88f; s.BeakY = 0.02f;
            s.HalfSpan = 0.38f; s.Chord = 0.15f; s.PrimaryLen = 0.17f; s.TipRound = 0.8f; s.Fingers = 0.2f;
            s.TailCount = 10; s.TailLen = 0.18f; s.TailW = 0.035f; s.TailShape = 0.05f; s.TailSpread = 16f * F.Deg; s.TailDroop = 18f * F.Deg;
            s.Toes = ToeLayout.Zygodactyl; s.LegR *= 1.2f;
            var p = new BirdPalette();
            p.Set("back", 0x0C0C0E).Set("head", 0x0E0E10).Set("belly", 0x101012).Set("bib", 0xF8F4EA).Set("bib_edge", 0xF2D24A).Set("covert", 0x111114).Set("secondary", 0x0E0E11)
             .Set("primary", 0x0C0C0E).Set("tail", 0x0C0C0E).Set("undertail", 0xD8202A).Set("rump", 0xF0F0EC).Set("eyering", 0x3A7FD8).Set("face", 0x3A7FD8)
             .Set("beak", 0xF47A18).Set("beak_lower", 0xEE6A12).Set("beak_tip", 0x101010).Set("beak_base", 0xF5B21E).Set("legs", 0x4A6EB8).Set("claw", 0x1A1A1C).Set("underwing", 0x141416);
            s.Palette = p;
            s.EyeRingColor = p["eyering"];
            s.FeatherBands = null;
            s.PrimarySlots = new[] { "back", "head", "belly", "covert", "secondary", "primary", "tail" };
            s.SecondarySlots = new[] { "beak", "beak_lower", "beak_base" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var c = pl["back"];
                float bib = F.Smooth(0.72f, 0.86f, t) * F.Smooth(0.15f, -0.2f, up);
                c = F.Mix(c, pl["bib"], bib);
                c = F.Mix(c, pl["bib_edge"], bib * F.Smooth(0.82f, 0.74f, t) * 0.7f);
                return F.Mix(c, pl["undertail"], F.Smooth(0.12f, 0.02f, t) * F.Smooth(0.0f, -0.4f, up));
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["head"], pl["bib"], F.Smooth(0.0f, -0.35f, up));
            s.HeadColor = (pl, n, up) =>
            {
                float face = F.Smooth(0.3f, 0.6f, F.Abs(n.X)) * F.Smooth(-0.2f, 0.4f, n.Z) * F.Smooth(-0.3f, 0.1f, n.Y) * F.Smooth(0.55f, 0.25f, n.Y);
                float throat = F.Smooth(-0.35f, -0.7f, n.Y) * F.Smooth(-0.3f, 0.2f, n.Z);
                return F.Mix(F.Mix(pl["head"], pl["bib"], throat), pl["face"], face * 0.85f);
            };
            s.FeatherColor = (pl, f, u, sv) => f.Group == FeatherGroup.Tail ? pl["tail"] : BirdSpec.DefaultFeather(pl, f, u, sv);
            // 0.2 high-detail face
            s.BeakSerration = 1f; s.BeakTipFrom = 0.86f; s.Palette.Set("beak_ridge", 0xE2401E); s.LowerBeakLen = 0.97f; s.BeakGape = 14f * F.Deg;
            return s;
        }

        // ------------------------------------------------------------------ 0.2 NPC

        /// <summary>Red-tailed hawk: brown back, pale belly with a streaked belly band, rufous tail, broad wings. Predator.</summary>
        public static BirdSpec Hawk()
        {
            var s = EagleTemplate();
            s.Id = "hawk"; s.Name = "Hawk"; s.Playable = false; s.FlapHz = 3.2f; s.GlideTendency = 0.8f; s.StrideLength = 0.09f;
            Scale(s, 0.6f);
            s.HeadPitch = -0.05f; s.HeadLen *= 0.9f; s.HeadW *= 1.08f;
            s.Iris = C(0x7A4A22); s.EyeR *= 1.2f;
            s.Beak = BeakStyle.Hooked; s.BeakLen = 0.032f; s.BeakW = 0.015f; s.BeakH = 0.022f; s.BeakHook = 0.7f; s.BeakDroop = 14f * F.Deg;
            s.Fingers = 0.6f; s.TipRound = 0.6f;
            s.TailShape = 0.05f; s.TailSpread = 32f * F.Deg;
            s.FeatheredTarsus = 0f;
            var p = new BirdPalette();
            p.Set("back", 0x5A3A22).Set("covert", 0x6A4628).Set("secondary", 0x5A3E28).Set("primary", 0x2E2218).Set("head", 0x5E3E26).Set("belly", 0xEDE2CC)
             .Set("band", 0x5A3A22).Set("tail", 0xB9542A).Set("undertail", 0xEDE2CC).Set("beak", 0x3A3A3C).Set("beak_tip", 0x1A1A1C).Set("cere", 0xE8C860)
             .Set("legs", 0xEAC044).Set("claw", 0x141210).Set("thigh", 0xE6D8BE).Set("underwing", 0xEADFCB);
            s.Palette = p;
            s.PrimarySlots = new[] { "back", "covert", "secondary", "head" };
            s.SecondarySlots = new[] { "belly", "tail" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var c = BirdSpec.DefaultBody(pl, t, up, side, pos);
                float under = F.Smooth(0.05f, -0.3f, up);
                float band = under * F.Smooth(0.35f, 0.45f, t) * F.Smooth(0.6f, 0.5f, t);
                float streak = F.Smooth(0.6f, 0.9f, F.Hash((int)(pos.X * 220), (int)(pos.Y * 60), (int)(pos.Z * 220)));
                c = F.Mix(c, pl["belly"], under * 0.9f);
                return F.Mix(c, pl["band"], band * streak * 0.85f);
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["belly"], pl["head"], F.Smooth(-0.2f, 0.3f, up));
            s.HeadColor = (pl, n, up) => F.Mix(pl["head"], pl["belly"], F.Smooth(-0.35f, -0.65f, n.Y) * 0.8f);
            // 0.2 high-detail face
            s.Brow = 0.9f; s.EyeLidColor = C(0xE8C860); s.BeakTipFrom = 0.7f;
            return s;
        }

        /// <summary>Carrion crow: all black with a slight sheen, square tail, smaller and slimmer than the raven, no shaggy throat.</summary>
        public static BirdSpec Crow()
        {
            var s = Raven();
            s.Id = "crow"; s.Name = "Crow"; s.Playable = true; /* 0.3: playable (NPC crows share the model) */ s.FlapHz = 4.2f; s.GlideTendency = 0.3f; s.Gait = GaitStyle.Walk; s.StrideLength = 0.07f;
            Scale(s, 0.78f);
            s.HackleCount = 0;
            s.BeakLen *= 0.85f; s.BeakH *= 0.9f; s.BeakHook = 0.1f; s.EyeR *= 1.08f;
            s.TailShape = 0.04f; s.TailSpread = 20f * F.Deg;
            s.Palette.Set("sheen", 0x22304E).Set("sheen2", 0x2A2440);
            s.Iris = C(0x1E1610); s.EyeLidColor = C(0x15161C); s.LowerBeakLen = 0.95f; s.BeakGape = 22f * F.Deg;
            return s;
        }

        // ------------------------------------------------------------------ 0.3 PLAYABLE

        /// <summary>Eurasian bullfinch (male): plump, bright red-orange breast, black cap/chin, wings and tail, grey back,
        /// white rump and wing bar, stubby black conical beak. ~16 cm.</summary>
        public static BirdSpec Bullfinch()
        {
            var s = Robin();
            s.Id = "bullfinch"; s.Name = "Bullfinch"; s.Playable = true; s.Gait = GaitStyle.Hop; s.FlapHz = 11f; s.Undulating = 0.35f; s.GlideTendency = 0.1f; s.DisplayScale = 1.6f;
            s.BodyW *= 1.12f; s.BodyBot *= 1.1f; s.BodyTop *= 1.05f; s.Posture = 22f * F.Deg; s.Breast = 0.35f;
            s.NeckR0 *= 1.15f; s.NeckR1 *= 1.12f; s.NeckEnd *= 0.85f;
            s.HeadW *= 1.08f; s.HeadTop *= 1.05f;
            s.Beak = BeakStyle.Conical; s.BeakLen = 0.0088f; s.BeakW = 0.0068f; s.BeakH = 0.0072f; s.BeakHook = 0.12f; s.BeakDroop = 6f * F.Deg; s.BeakT = 0.93f;
            s.TailLen = 0.062f; s.TailShape = -0.1f;
            s.Iris = C(0x120C0A); s.EyeLidColor = C(0x141416); s.LowerBeakLen = 0.9f; s.BeakGape = 18f * F.Deg; s.BeakTipFrom = 0.9f;
            s.Fluff = 1.5f; s.FluffLen = 1.1f;
            var p = new BirdPalette();
            p.Set("back", 0x8C9099).Set("rump", 0xF4F4F1).Set("head", 0x141416).Set("cap", 0x141416).Set("face", 0xE0532F).Set("breast", 0xE45A32).Set("belly", 0xE0603A)
             .Set("undertail", 0xF2F2EE).Set("nape", 0x8C9099).Set("covert", 0x1A1A1C).Set("bar", 0xC9C9C6).Set("secondary", 0x161618).Set("primary", 0x121214)
             .Set("tertial", 0x1A1A1C).Set("tail", 0x101012).Set("beak", 0x141416).Set("legs", 0x5E4A48).Set("claw", 0x1A1414).Set("underwing", 0xD8D6D2).Set("thigh", 0x6A6E76);
            s.Palette = p;
            s.PrimarySlots = new[] { "breast", "belly", "face" };
            s.SecondarySlots = new[] { "back", "nape" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var top = F.Mix(pl["rump"], pl["back"], F.Smooth(0.16f, 0.3f, t));
                var bot = F.Mix(pl["undertail"], pl["breast"], F.Smooth(0.18f, 0.4f, t));
                return F.Mix(bot, top, F.Smooth(-0.15f, 0.3f, up));
            };
            s.NeckColor = (pl, t, up, side, pos) =>
            {
                var c = F.Mix(pl["breast"], pl["nape"], F.Smooth(-0.1f, 0.35f, up));
                return F.Mix(c, pl["cap"], F.Smooth(0.75f, 0.98f, t) * F.Smooth(0.3f, 0.7f, up));
            };
            s.HeadColor = (pl, n, up) =>
            {
                // black cap over crown + forehead + around the beak base and chin; red cheeks; grey nape
                float cap = F.Smooth(-0.22f, 0.0f, n.Y + n.Z * 0.35f); // 0.3.1: the black cap reaches down to the eye (photo reference)
                float chin = F.Smooth(0.25f, 0.6f, n.Z) * F.Smooth(0.0f, -0.35f, n.Y);
                var c = F.Mix(pl["face"], pl["nape"], F.Smooth(-0.15f, -0.6f, n.Z) * F.Smooth(-0.3f, 0.1f, n.Y));
                return F.Mix(c, pl["cap"], F.Clamp01(cap + chin));
            };
            s.FeatherBands = g => g == FeatherGroup.GreaterCovert ? new[] { 0.55f, 0.6f } : null;
            s.FeatherColor = (pl, f, u, sv) =>
            {
                switch (f.Group)
                {
                    case FeatherGroup.GreaterCovert: return u > 0.58f ? pl["bar"] : pl["covert"];
                    case FeatherGroup.Plume: return pl["rump"];
                    case FeatherGroup.Tail: return pl["tail"];
                    default: return sv < 0 && f.Group != FeatherGroup.Primary ? pl["underwing"] : BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            return s;
        }

        /// <summary>North Island brown kiwi: flightless, round pear-shaped body covered in hair-like brown feathers, no visible
        /// wings or tail, long thin slightly curved beak with nostrils at the tip, strong thick legs, small eyes. ~45 cm.</summary>
        public static BirdSpec Kiwi()
        {
            var s = Pigeon();
            s.Id = "kiwi"; s.Name = "Kiwi"; s.Playable = true; s.CanFly = false; s.FlapHz = 6f; s.GlideTendency = 0f; s.Undulating = 0f;
            s.Gait = GaitStyle.Run; s.HeadBob = false; s.StrideLength = 0.11f; s.DisplayScale = 1f;
            s.BodyLen = 0.38f; s.BodyW = 0.125f; s.BodyTop = 0.115f; s.BodyBot = 0.125f; s.GirthPos = 0.4f; s.BodyEnds = 0.4f; s.BodySuper = 2.0f;
            s.Posture = 9f * F.Deg; s.CyFront = -0.01f; s.CyRear = 0.01f; s.Breast = 0f;
            s.NeckBase = new Vector3(0, 0.0f, 0.15f); s.NeckEnd = new Vector3(0, 0.035f, 0.065f); s.NeckBend = new Vector3(0, 0.025f, 0.03f); s.NeckR0 = 0.07f; s.NeckR1 = 0.038f;
            s.HeadLen = 0.075f; s.HeadW = 0.032f; s.HeadTop = 0.032f; s.HeadBot = 0.029f; s.HeadCenter = new Vector3(0, 0.008f, 0.014f); s.HeadFrontTaper = 0.5f; s.HeadGirth = 0.42f; s.HeadPitch = -0.1f;
            s.EyeR = 0.0042f; s.EyeT = 0.6f; s.EyeUp = 0.25f; s.Iris = C(0x0E0A08); s.EyePupil = 0.7f;
            s.Beak = BeakStyle.Needle; s.BeakLen = 0.13f; s.BeakW = 0.0085f; s.BeakH = 0.0085f; s.BeakHook = 0.06f; s.BeakDroop = 9f * F.Deg; s.BeakT = 0.93f; s.BeakY = -0.1f;
            s.HalfSpan = 0.035f; s.ArmFrac = 0.5f; s.Chord = 0.03f; s.PrimaryLen = 0.022f; s.Primaries = 3; s.Secondaries = 3; s.TipRound = 0.9f; s.WingDroop = 0.2f; s.Fingers = 0f;
            s.ShoulderX = 0.5f; s.ShoulderY = 0.3f; s.ShoulderZ = 0.15f;
            s.TailCount = 2; s.TailLen = 0.012f; s.TailW = 0.01f; s.TailSpread = 20f * F.Deg; s.TailDroop = 30f * F.Deg; s.TailShape = 0f;
            s.HipHeight = 0.13f; s.HipX = 0.42f; s.HipY = -0.35f; s.HipZ = 0.02f; s.Tibia = 0.085f; s.Tarsus = 0.07f; s.LegR = 0.011f; s.ThighR = 0.036f;
            s.ToeLen = 0.05f; s.ClawLen = 0.013f; s.TalonThick = 1.25f; s.Toes = ToeLayout.Anisodactyl; s.FeatheredTarsus = 0f;
            s.HairyFluff = true; s.Fluff = 2.2f; s.FluffLen = 1.6f;
            var p = new BirdPalette();
            p.Set("back", 0x6A4E33).Set("belly", 0x7C5E40).Set("head", 0x5E4630).Set("face", 0x6A5038).Set("streak", 0x3C2A1A).Set("light", 0x9A7A54)
             .Set("covert", 0x6A4E33).Set("secondary", 0x5E4630).Set("primary", 0x5A422C).Set("tail", 0x5E4630).Set("beak", 0xD9CBAA).Set("beak_tip", 0xBFAF8C)
             .Set("legs", 0xB8AA98).Set("claw", 0x5A4E44).Set("thigh", 0x6A4E33).Set("underwing", 0x6A4E33).Set("undertail", 0x6A4E33).Set("nostril", 0x2A2018);
            s.Palette = p;
            s.FeatherBands = null;
            s.PrimarySlots = new[] { "back", "belly", "head", "face", "covert", "thigh" };
            s.SecondarySlots = new[] { "streak", "light" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var c = F.Mix(pl["belly"], pl["back"], F.Smooth(-0.3f, 0.3f, up));
                float h = F.Hash((int)(pos.X * 260), (int)(pos.Y * 90), (int)(pos.Z * 260));
                c = F.Mix(c, pl["streak"], F.Smooth(0.55f, 0.9f, h) * 0.6f);
                return F.Mix(c, pl["light"], F.Smooth(0.2f, 0.0f, h) * 0.5f);
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["belly"], pl["head"], F.Smooth(-0.3f, 0.3f, up));
            s.HeadColor = (pl, n, up) => F.Mix(pl["head"], pl["face"], F.Smooth(0.0f, 0.6f, n.Z));
            s.FeatherColor = (pl, f, u, sv) => pl["back"];
            s.EyeLidColor = C(0x3A2C20); s.LowerBeakLen = 0.98f; s.BeakGape = 8f * F.Deg; s.BeakTipFrom = 0.8f;
            return s;
        }

        /// <summary>Greater flamingo: pink, very long thin legs with the backward-bending heel ("knee"), long S-curved neck,
        /// bent pale-pink beak with a black tip, black flight feathers. ~1.3 m tall.</summary>
        public static BirdSpec Flamingo()
        {
            var s = Pigeon();
            s.Id = "flamingo"; s.Name = "Flamingo"; s.Playable = true; s.FlapHz = 3f; s.GlideTendency = 0.45f; s.Undulating = 0f;
            s.Gait = GaitStyle.Walk; s.HeadBob = false; s.StrideLength = 0.32f; s.DisplayScale = 1f; s.Swims = false;
            s.BodyLen = 0.44f; s.BodyW = 0.11f; s.BodyTop = 0.1f; s.BodyBot = 0.115f; s.GirthPos = 0.55f; s.BodyEnds = 0.5f; s.Posture = 6f * F.Deg; s.CyFront = 0.015f; s.Breast = 0.2f;
            s.NeckBase = new Vector3(0, 0.035f, 0.19f);
            s.NeckBend = new Vector3(0, 0.2f, 0.2f);
            s.NeckBend2 = new Vector3(0, 0.52f, -0.13f);
            s.NeckEnd = new Vector3(0, 0.6f, 0.05f);
            s.NeckR0 = 0.042f; s.NeckR1 = 0.02f;
            s.HeadLen = 0.07f; s.HeadW = 0.022f; s.HeadTop = 0.024f; s.HeadBot = 0.02f; s.HeadCenter = new Vector3(0, 0.006f, 0.014f); s.HeadFrontTaper = 0.75f;
            s.EyeR = 0.0052f; s.EyeT = 0.55f; s.EyeUp = 0.3f; s.Iris = C(0xEED24A); s.EyePupil = 0.3f;
            s.Beak = BeakStyle.Hooked; s.BeakLen = 0.105f; s.BeakW = 0.019f; s.BeakH = 0.026f; s.BeakHook = 0.42f; s.BeakDroop = 26f * F.Deg; s.BeakT = 0.93f; s.BeakY = -0.12f;
            s.HalfSpan = 0.75f; s.ArmFrac = 0.45f; s.Chord = 0.24f; s.PrimaryLen = 0.3f; s.TipRound = 0.45f; s.Fingers = 0.2f; s.Secondaries = 13;
            s.TailCount = 12; s.TailLen = 0.12f; s.TailW = 0.035f; s.TailSpread = 26f * F.Deg; s.TailShape = 0.1f; s.TailDroop = 12f * F.Deg;
            s.HipHeight = 0.74f; s.HipX = 0.38f; s.HipY = -0.3f; s.HipZ = 0.0f; s.Tibia = 0.4f; s.Tarsus = 0.42f; s.LegR = 0.0085f; s.ThighR = 0.03f;
            s.ToeLen = 0.07f; s.ClawLen = 0.008f; s.Toes = ToeLayout.Webbed; s.FeatheredTarsus = 0f;
            s.Fluff = 1.1f;
            var p = new BirdPalette();
            p.Set("back", 0xF29AAE).Set("belly", 0xF5A8B8).Set("breast", 0xF7B0C0).Set("head", 0xF4A4B6).Set("neck", 0xF3A2B4).Set("face", 0xF8C2CE)
             .Set("covert", 0xEE5E7E).Set("lesser", 0xF4889E).Set("secondary", 0x141214).Set("primary", 0x0E0C0E).Set("tertial", 0xF08AA2).Set("tail", 0xF09AAE)
             .Set("beak", 0xF2D6D0).Set("beak_lower", 0xEACAC4).Set("beak_tip", 0x141214).Set("legs", 0xE97E96).Set("thigh", 0xE97E96).Set("claw", 0x5A3A40)
             .Set("web", 0xE07490).Set("underwing", 0xEE5E7E).Set("undertail", 0xF2A6B6);
            s.Palette = p;
            s.FeatherBands = null;
            s.PrimarySlots = new[] { "back", "belly", "breast", "head", "neck", "face", "tail", "tertial", "lesser" };
            s.SecondarySlots = new[] { "covert", "underwing" };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["neck"], pl["head"], F.Smooth(0.6f, 1f, t));
            s.HeadColor = (pl, n, up) => F.Mix(pl["head"], pl["face"], F.Smooth(0.1f, 0.6f, n.Z) * 0.6f);
            s.FeatherColor = (pl, f, u, sv) =>
            {
                switch (f.Group)
                {
                    case FeatherGroup.Primary: case FeatherGroup.Secondary: return sv < 0 ? F.Mul(pl["primary"], 1.2f) : pl["primary"];
                    case FeatherGroup.GreaterCovert: case FeatherGroup.MedianCovert: case FeatherGroup.PrimaryCovert:
                        return F.Mix(pl["covert"], pl["lesser"], F.Smooth(0.6f, 0.0f, u) * 0.5f);
                    case FeatherGroup.Tertial: return pl["tertial"];
                    case FeatherGroup.Plume: return pl["back"];
                    default: return BirdSpec.DefaultFeather(pl, f, u, sv);
                }
            };
            s.EyeLidColor = C(0xF2B8C4); s.LowerBeakLen = 1.0f; s.BeakGape = 14f * F.Deg; s.BeakTipFrom = 0.55f;
            return s;
        }

        /// <summary>Phoenix — mythical firebird (the rarest bird): gold/red/orange flame plumage, glowing crest, wing edges and
        /// long flowing fiery tail streamers (BirdExtras adds the glowing flame tongues and streamers; the animator flickers them).</summary>
        public static BirdSpec Phoenix()
        {
            var s = EagleTemplate();
            s.Id = "phoenix"; s.Name = "Phoenix"; s.Playable = true; s.FlapHz = 2.4f; s.GlideTendency = 0.75f; s.StrideLength = 0.14f;
            Scale(s, 0.9f);
            s.Posture = 34f * F.Deg; s.BodyW *= 0.92f; s.BodyTop *= 0.95f;
            s.NeckEnd *= 1.25f; s.NeckR1 *= 0.9f;
            s.HeadPitch = -0.08f; s.HeadLen *= 0.92f; s.EyeR *= 1.1f; s.Iris = C(0xFFD54A); s.EyePupil = 0.32f;
            s.Beak = BeakStyle.Hooked; s.BeakLen *= 0.8f; s.BeakH *= 0.85f; s.BeakHook = 0.45f;
            s.CrestCount = 7; s.CrestLen = 0.13f; s.CrestAngle = 50f * F.Deg;
            s.Fingers = 0.75f; s.TipRound = 0.5f; s.FeatherSoft = 0.06f;
            s.TailCount = 12; s.TailLen = 0.42f; s.TailW = 0.05f; s.TailSpread = 34f * F.Deg; s.TailShape = 0.45f; s.TailDroop = 16f * F.Deg; s.TailPlume = 0.12f;
            s.FeatheredTarsus = 0.25f;
            s.Fluff = 1.2f; s.FluffLen = 1.15f; s.FluffTip = C(0xFFD040);
            var p = new BirdPalette();
            p.Set("back", 0xC8261A).Set("rump", 0xE0501A).Set("belly", 0xE4581A).Set("breast", 0xF08A1E).Set("head", 0xF2A02A).Set("crown", 0xE8401A).Set("face", 0xF8C84A)
             .Set("throat", 0xF4A82A).Set("nape", 0xE0601C).Set("covert", 0xEA6A1C).Set("secondary", 0xD83A16).Set("primary", 0xC42612).Set("tertial", 0xE45A18)
             .Set("tail", 0xE44A14).Set("tail_tip", 0xFFD448).Set("flame", 0xFFE070).Set("beak", 0xEAC052).Set("beak_tip", 0xC8902A).Set("cere", 0xF2C84A)
             .Set("legs", 0x8E3A18).Set("claw", 0x2A1A10).Set("thigh", 0xEC7E20).Set("underwing", 0xF6B02A).Set("undertail", 0xF2A022);
            s.Palette = p;
            s.FeatherBands = null;
            s.PrimarySlots = new[] { "back", "covert", "secondary", "primary", "tertial", "tail" };
            s.SecondarySlots = new[] { "head", "belly", "breast", "throat", "nape" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var c = BirdSpec.DefaultBody(pl, t, up, side, pos);
                float h = F.Hash((int)(pos.X * 90), (int)(pos.Y * 40), (int)(pos.Z * 90));
                return F.Mix(c, pl["flame"], F.Smooth(0.75f, 0.98f, h) * 0.45f);
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(F.Mix(pl["breast"], pl["back"], F.Smooth(-0.2f, 0.4f, up)), pl["head"], F.Smooth(0.2f, 0.8f, t));
            s.HeadColor = (pl, n, up) => F.Mix(F.Mix(pl["face"], pl["head"], F.Smooth(-0.2f, 0.4f, up)), pl["crown"], F.Smooth(0.45f, 0.85f, n.Y) * 0.7f);
            s.FeatherColor = (pl, f, u, sv) =>
            {
                Vector4 c;
                switch (f.Group)
                {
                    case FeatherGroup.Primary: c = pl["primary"]; break;
                    case FeatherGroup.Secondary: c = pl["secondary"]; break;
                    case FeatherGroup.Tertial: c = pl["tertial"]; break;
                    case FeatherGroup.Tail: c = F.Mix(pl["tail"], pl["back"], f.Frac * 0.4f); break;
                    case FeatherGroup.Crest: return F.Mix(pl["crown"], pl["flame"], F.Smooth(0.3f, 1f, u));
                    case FeatherGroup.Plume: c = pl["rump"]; break;
                    default: c = pl["covert"]; break;
                }
                if (sv < 0 && f.Group != FeatherGroup.Tail) c = F.Mix(c, pl["underwing"], 0.5f);
                // glowing golden edges / flame tips
                return F.Mix(c, pl["flame"], F.Smooth(0.62f, 0.98f, u) * 0.85f + 0.15f * F.Abs(sv));
            };
            s.Brow = 0.5f; s.EyeLidColor = C(0xE89A2A); s.BeakTipFrom = 0.7f;
            return s;
        }

        /// <summary>Snow bunting (winter): white underparts and head with buff patches, black-and-white wings, buff-streaked back. Passive, Snowy Fall.</summary>
        public static BirdSpec SnowBunting()
        {
            var s = Robin();
            s.Id = "snow_bunting"; s.Name = "Snow Bunting"; s.FlapHz = 12f; s.Undulating = 0.4f; s.DisplayScale = 1.6f;
            s.Beak = BeakStyle.Conical; s.BeakLen = 0.0095f; s.BeakW = 0.0045f; s.BeakH = 0.0048f; s.BeakHook = 0.05f;
            s.TailShape = 0.25f;
            var p = new BirdPalette();
            p.Set("back", 0xB89870).Set("head", 0xF2EEE6).Set("cap", 0xC79A62).Set("face", 0xF4F0E8).Set("breast", 0xF4F0E8).Set("belly", 0xFAF8F4).Set("border", 0xD8B686)
             .Set("covert", 0xF6F4F0).Set("secondary", 0xF2F0EC).Set("primary", 0x1A1A1C).Set("tail", 0x1E1E20).Set("beak", 0xE0A85A).Set("legs", 0x1C1A1A)
             .Set("underwing", 0xF6F4F0).Set("undertail", 0xF6F4F0).Set("streak", 0x3A2A1C);
            s.Palette = p;
            s.PrimarySlots = new[] { "back", "cap", "border" };
            s.SecondarySlots = new[] { "primary", "tail" };
            s.BodyColor = (pl, t, up, side, pos) =>
            {
                var c = F.Mix(pl["belly"], pl["back"], F.Smooth(-0.05f, 0.35f, up));
                float streak = F.Smooth(0.55f, 0.85f, F.Hash((int)(pos.X * 600), (int)(pos.Y * 200), (int)(pos.Z * 600))) * F.Smooth(0.2f, 0.5f, up);
                c = F.Mix(c, pl["streak"], streak * 0.6f);
                return F.Mix(c, pl["border"], F.Smooth(0.6f, 0.8f, t) * F.Smooth(0.3f, 0.6f, F.Abs(side)) * F.Smooth(0.3f, -0.1f, up) * 0.7f);
            };
            s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["breast"], pl["cap"], F.Smooth(0.2f, 0.6f, up) * 0.6f);
            s.HeadColor = (pl, n, up) =>
            {
                float cap = F.Smooth(0.45f, 0.75f, n.Y);
                float ear = F.Smooth(0.55f, 0.8f, F.Abs(n.X)) * F.Smooth(0.3f, -0.2f, n.Z) * F.Smooth(0.3f, 0f, n.Y);
                return F.Mix(F.Mix(pl["head"], pl["cap"], cap), pl["border"], ear * 0.8f);
            };
            s.FeatherColor = (pl, f, u, sv) =>
            {
                switch (f.Group)
                {
                    case FeatherGroup.Primary: return F.Mix(pl["primary"], pl["secondary"], F.Smooth(0.2f, 0.05f, u) * 0.8f);
                    case FeatherGroup.Tail: return f.Index < 3 || f.Index > 8 ? pl["covert"] : pl["tail"];
                    case FeatherGroup.Tertial: return pl["streak"];
                    default: return sv < 0 ? pl["underwing"] : pl["covert"];
                }
            };
            return s;
        }
    }
}
