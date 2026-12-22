using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// 0.3 bird skins (shop). A skin is applied on top of the species model by <see cref="BirdModels.Build"/> when
    /// <see cref="BirdAppearance.Skin"/> is set: (1) <see cref="ApplySpec"/> overrides the palette and colour functions before
    /// building (so feather-colour overrides and accessories still work afterwards), (2) <see cref="ApplyModel"/> adds extra
    /// geometry (hats, antennae, beard, garland lights, rivets, visor, bones, glowing eyes) and sets the whole-bird material
    /// adjustments (glow, opacity, metal) plus the optional pattern texture textures/birds/skins/&lt;skinId&gt;.png
    /// (used as albedo instead of feather_detail when the file exists; multiplied with the skin's vertex colours).
    /// </summary>
    public static class BirdSkins
    {
        public sealed class SkinInfo
        {
            public string Id, Name, Species;
            public SkinInfo(string id, string name, string species) { Id = id; Name = name; Species = species; }
        }

        public static readonly SkinInfo[] All =
        {
            new SkinInfo("skin_hummingbird_galaxy", "Galaxy Night", "hummingbird"),
            new SkinInfo("skin_hummingbird_bee", "Who respects bees...", "hummingbird"),
            new SkinInfo("skin_hummingbird_rainbow", "Rainbow Hummingbird", "hummingbird"),
            new SkinInfo("skin_hummingbird_santa", "Ded Moroz (Father Frost)", "hummingbird"),
            new SkinInfo("skin_eagle_acid", "Acid", "eagle"),
            new SkinInfo("skin_eagle_newyear", "Happy New Year 2027!", "eagle"),
            new SkinInfo("skin_penguin_newyear", "Happy New Year 2027!", "penguin"),
            new SkinInfo("skin_eagle_pumpkin", "Pumpkin Eagle", "eagle"),
            new SkinInfo("skin_woodpecker_robot", "Robot", "woodpecker"),
            new SkinInfo("skin_pigeon_ghost", "Ghost Pigeon", "pigeon"),
            new SkinInfo("skin_raven_zombie", "Zombie Raven", "raven"),
            new SkinInfo("skin_crow_zombie", "Zombie Crow", "crow"),
        };

        public static bool Exists(string id) { return Find(id) != null; }

        public static SkinInfo Find(string id)
        {
            if (id == null) return null;
            foreach (var s in All) if (s.Id == id) return s;
            return null;
        }

        /// <summary>Asset path of the optional pattern texture.</summary>
        public static string TexturePath(string id) { return "textures/birds/skins/" + id + ".png"; }

        static Vector4 C(uint hex) { return F.Rgb(hex); }

        static readonly string[] Slots =
        {
            "back", "belly", "breast", "head", "crown", "face", "throat", "nape", "neck", "rump", "covert", "secondary", "tertial", "primary",
            "primary_covert", "tail", "tail_tip", "undertail", "flank", "underwing", "thigh", "lesser", "covert_green", "bar", "white", "dark",
        };

        /// <summary>Sets every common plumage slot plus the species' existing colour slots to one colour.</summary>
        static void Fill(BirdPalette p, Vector4 c)
        {
            foreach (var s in Slots) p.Set(s, c);
        }

        static Vector4 Hue(float h, float sat = 0.85f, float val = 1f)
        {
            h = h - F.Floor(h);
            float r = F.Clamp01(F.Abs(h * 6f - 3f) - 1f), g = F.Clamp01(2f - F.Abs(h * 6f - 2f)), b = F.Clamp01(2f - F.Abs(h * 6f - 4f));
            return new Vector4(F.Lerp(1f, r, sat) * val, F.Lerp(1f, g, sat) * val, F.Lerp(1f, b, sat) * val, 1f);
        }

        static float H3(Vector3 p, float k) { return F.Hash((int)Math.Floor(p.X * k), (int)Math.Floor(p.Y * k), (int)Math.Floor(p.Z * k)); }

        // =====================================================================================================  spec (palette)

        public static void ApplySpec(string id, BirdSpec s)
        {
            var p = s.Palette;
            float k = 1f / Math.Max(0.02f, s.BodyLen); // pattern frequency relative to the bird size
            switch (id)
            {
                case "skin_hummingbird_galaxy":
                    {
                        Fill(p, C(0x1C1A56));
                        p.Set("back", 0x1C1A56).Set("head", 0x241C60).Set("belly", 0x2E1F66).Set("violet", 0x6A2CB0).Set("throat", 0x7A34C8).Set("gorget_hi", 0xC070FF)
                         .Set("primary", 0x141238).Set("secondary", 0x18164A).Set("tail", 0x1A1650).Set("tail_tip", 0x7A4AD8).Set("star", 0xF4F2FF).Set("underwing", 0x2A2470)
                         .Set("beak", 0x0E0E18).Set("legs", 0x0E0E18);
                        s.PrimarySlots = new[] { "back", "head", "belly", "covert" }; s.SecondarySlots = new[] { "violet", "throat", "gorget_hi" };
                        s.BodyColor = (pl, t, up, side, pos) =>
                        {
                            float neb = 0.5f + 0.5f * F.Sin(pos.Z * k * 9f + pos.Y * k * 14f + F.Sin(pos.X * k * 12f) * 2f);
                            var c = F.Mix(pl["back"], pl["violet"], neb * 0.55f);
                            return F.Mix(c, pl["star"], F.Smooth(0.93f, 0.97f, H3(pos, k * 30f)));
                        };
                        s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["throat"], pl["back"], F.Smooth(-0.4f, 0.2f, up));
                        s.NeckColorHD = null;
                        s.HeadColor = (pl, n, up) => F.Mix(F.Mix(pl["head"], pl["violet"], F.Smooth(-0.2f, -0.6f, n.Y) * 0.8f), pl["gorget_hi"], F.Smooth(-0.35f, -0.7f, n.Y) * F.Smooth(-0.2f, 0.3f, n.Z));
                        s.FeatherColor = (pl, f, u, sv) =>
                        {
                            var c = f.Group == FeatherGroup.Primary || f.Group == FeatherGroup.Secondary ? F.Mix(pl["primary"], pl["violet"], u * 0.45f) : F.Mix(pl["back"], pl["violet"], 0.3f + 0.3f * u);
                            if (f.Group == FeatherGroup.Tail) c = F.Mix(pl["tail"], pl["tail_tip"], F.Smooth(0.6f, 1f, u));
                            float st = F.Hash(f.Index * 7 + (int)f.Group, (int)(u * 6f), sv > 0 ? 1 : 0);
                            return F.Mix(c, pl["star"], F.Smooth(0.86f, 0.94f, st) * 0.9f);
                        };
                        s.Iris = C(0x8A60FF);
                        break;
                    }
                case "skin_hummingbird_bee":
                    {
                        Fill(p, C(0x18140C));
                        p.Set("yellow", 0xF6C81A).Set("black", 0x18140C).Set("back", 0xF6C81A).Set("wing", 0xDCE2E8).Set("primary", 0xD6DDE4).Set("secondary", 0xDCE2E8)
                         .Set("covert", 0x2A2418).Set("tail", 0x18140C).Set("tail_tip", 0xF6C81A).Set("head", 0x18140C).Set("throat", 0xF6C81A).Set("gorget_hi", 0xFFD84A)
                         .Set("underwing", 0xC8D0D8).Set("beak", 0x101010).Set("legs", 0x101010);
                        s.PrimarySlots = new[] { "yellow", "back", "throat" }; s.SecondarySlots = new[] { "black", "head", "tail" };
                        s.BodyColor = (pl, t, up, side, pos) =>
                        {
                            float band = F.Smooth(-0.25f, 0.25f, F.Sin(t * F.Pi * 5.5f + 0.4f));
                            return F.Mix(pl["black"], pl["yellow"], band);
                        };
                        s.NeckColor = (pl, t, up, side, pos) => pl["yellow"];
                        s.NeckColorHD = null;
                        s.HeadColor = (pl, n, up) => F.Mix(pl["black"], pl["yellow"], F.Smooth(-0.3f, -0.6f, n.Y) * 0.8f);
                        s.FeatherColor = (pl, f, u, sv) =>
                        {
                            switch (f.Group)
                            {
                                case FeatherGroup.Primary: case FeatherGroup.Secondary: case FeatherGroup.Tertial:
                                    return F.Mix(pl["wing"], F.Mul(pl["wing"], 0.7f), (int)(u * 5) % 2 == 0 ? 0.15f : 0f);
                                case FeatherGroup.Tail: return F.Mix(pl["tail"], pl["tail_tip"], F.Smooth(0.7f, 0.85f, u));
                                default: return pl["covert"];
                            }
                        };
                        s.FluffLen *= 1.3f; s.Fluff *= 1.3f; // fuzzy bee
                        break;
                    }
                case "skin_hummingbird_rainbow":
                    {
                        Fill(p, Hue(0.0f));
                        p.Set("back", Hue(0.33f)).Set("head", Hue(0.55f)).Set("throat", Hue(0.95f));
                        s.PrimarySlots = new[] { "back" }; s.SecondarySlots = new[] { "head", "throat" };
                        s.BodyColor = (pl, t, up, side, pos) => Hue(t * 0.85f + up * 0.12f + side * 0.05f, 0.75f, 0.95f);
                        s.NeckColor = (pl, t, up, side, pos) => Hue(0.85f + t * 0.1f + up * 0.1f, 0.75f, 0.95f);
                        s.NeckColorHD = null;
                        s.HeadColor = (pl, n, up) => Hue(0.92f + n.Z * 0.12f + n.Y * 0.1f, 0.75f, 0.95f);
                        s.FeatherColor = (pl, f, u, sv) =>
                        {
                            float g = f.Group == FeatherGroup.Tail ? 0.1f : f.Group == FeatherGroup.Primary ? 0.45f : f.Group == FeatherGroup.Secondary ? 0.6f : 0.25f;
                            return Hue(g + f.Frac * 0.35f + u * 0.18f, 0.8f, 0.95f);
                        };
                        break;
                    }
                case "skin_hummingbird_santa":
                    {
                        Fill(p, C(0x2456C4));
                        p.Set("coat", 0x2456C4).Set("fur", 0xF6F7FA).Set("head", 0x2456C4).Set("throat", 0xF6F7FA).Set("gorget_hi", 0xFFFFFF).Set("face", 0xF2D6C4)
                         .Set("primary", 0x1C44A0).Set("secondary", 0x2050B4).Set("tail", 0x1C44A0).Set("tail_tip", 0xF6F7FA).Set("trim", 0xC8D8F0).Set("silver", 0xD8E4F4)
                         .Set("beak", 0x2A1E18).Set("legs", 0x2A1E18).Set("underwing", 0xE8EEF8);
                        s.PrimarySlots = new[] { "coat", "head", "primary", "secondary" }; s.SecondarySlots = new[] { "fur", "throat" };
                        s.BodyColor = (pl, t, up, side, pos) =>
                        {
                            var c = pl["coat"];
                            float hem = F.Smooth(0.24f, 0.14f, t);                                       // fur hem at the rear
                            float front = F.Smooth(0.22f, 0.08f, F.Abs(side)) * F.Smooth(0.1f, -0.3f, up); // fur strip down the front
                            float star = F.Smooth(0.9f, 0.96f, H3(pos, k * 26f)) * 0.6f;                 // frost sparkles
                            c = F.Mix(c, pl["silver"], star);
                            return F.Mix(c, pl["fur"], F.Clamp01(hem + front));
                        };
                        s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["fur"], pl["coat"], F.Smooth(-0.1f, 0.4f, up));
                        s.NeckColorHD = null;
                        s.HeadColor = (pl, n, up) =>
                        {
                            float beard = F.Smooth(-0.15f, -0.5f, n.Y) * F.Smooth(-0.3f, 0.2f, n.Z);
                            var c = F.Mix(pl["coat"], pl["face"], F.Smooth(0.1f, 0.5f, n.Z) * F.Smooth(0.5f, 0.1f, n.Y) * 0.6f);
                            return F.Mix(c, pl["fur"], beard);
                        };
                        s.FeatherColor = (pl, f, u, sv) =>
                        {
                            if (f.Group == FeatherGroup.Tail) return F.Mix(pl["tail"], pl["tail_tip"], F.Smooth(0.72f, 0.82f, u));
                            if (f.Group == FeatherGroup.Primary || f.Group == FeatherGroup.Secondary) return F.Mix(pl["primary"], pl["fur"], F.Smooth(0.78f, 0.86f, u)); // fur cuffs
                            return pl["coat"];
                        };
                        s.FeatherBands = g => g == FeatherGroup.Primary || g == FeatherGroup.Secondary ? new[] { 0.8f } : g == FeatherGroup.Tail ? new[] { 0.76f } : null;
                        break;
                    }
                case "skin_eagle_acid":
                    {
                        Fill(p, C(0x0E120C));
                        p.Set("neon", 0x7CFF1E).Set("dark", 0x0C100A).Set("head", 0x6EE81A).Set("beak", 0x101410).Set("beak_tip", 0x7CFF1E).Set("cere", 0x48A812)
                         .Set("legs", 0x5ACC18).Set("claw", 0x0A0A0A).Set("tail", 0x0E120C);
                        s.PrimarySlots = new[] { "dark", "back" }; s.SecondarySlots = new[] { "neon", "head", "legs" };
                        s.BodyColor = (pl, t, up, side, pos) =>
                        {
                            float vein = F.Abs(F.Sin(pos.X * k * 22f + F.Sin(pos.Z * k * 15f) * 2.2f + pos.Y * k * 9f));
                            float drip = F.Smooth(0.8f, 0.97f, H3(new Vector3(pos.X, 0, pos.Z), k * 18f)) * F.Smooth(0.3f, -0.3f, up);
                            return F.Mix(pl["dark"], pl["neon"], F.Clamp01(F.Smooth(0.25f, 0.05f, vein) + drip));
                        };
                        s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["dark"], pl["head"], F.Smooth(0.1f, 0.5f, t));
                        s.NeckColorHD = null;
                        s.HeadColor = (pl, n, up) => F.Mix(pl["head"], pl["dark"], F.Smooth(0.1f, 0.0f, F.Abs(n.Y + 0.02f)) * F.Smooth(-0.6f, 0.0f, n.Z) * 0.85f); // dark eye-mask stripe
                        s.FeatherColor = (pl, f, u, sv) =>
                        {
                            float stripe = F.Smooth(0.72f, 0.8f, u);
                            if (f.Group == FeatherGroup.Tail) return F.Mix(pl["dark"], pl["neon"], (int)(u * 4) % 2 == 1 ? 1f : 0f);
                            return F.Mix(pl["dark"], pl["neon"], stripe * (f.Group == FeatherGroup.Primary || f.Group == FeatherGroup.Secondary ? 1f : 0.6f));
                        };
                        s.FeatherBands = g => g == FeatherGroup.Tail ? new[] { 0.25f, 0.5f, 0.75f } : new[] { 0.74f };
                        s.Iris = C(0xB4FF3A);
                        break;
                    }
                case "skin_eagle_newyear":
                    {
                        Fill(p, C(0xC4162A));
                        p.Set("red", 0xC4162A).Set("head", 0xF7F5F0).Set("tail", 0xF7F5F0).Set("undertail", 0xF7F5F0).Set("gold", 0xF0C232).Set("covert", 0xB01224)
                         .Set("primary", 0x7A0C16).Set("secondary", 0x9A0E1C).Set("thigh", 0xF7F5F0).Set("underwing", 0xF0E8D8);
                        s.PrimarySlots = new[] { "red", "back", "belly", "covert" }; s.SecondarySlots = new[] { "gold" };
                        s.BodyColor = (pl, t, up, side, pos) =>
                        {
                            float band = F.Smooth(0.06f, 0.0f, F.Abs(t - 0.4f)) ; // golden belt
                            float snow = F.Smooth(0.9f, 0.96f, H3(pos, k * 24f)) * 0.7f;
                            return F.Mix(F.Mix(pl["red"], pl["gold"], band), pl["head"], snow);
                        };
                        s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["red"], pl["head"], F.Smooth(0.05f, 0.35f, t));
                        s.NeckColorHD = null;
                        s.FeatherColor = (pl, f, u, sv) =>
                        {
                            switch (f.Group)
                            {
                                case FeatherGroup.Tail: return F.Mix(pl["tail"], pl["gold"], F.Smooth(0.85f, 0.92f, u));
                                case FeatherGroup.Primary: case FeatherGroup.Secondary: return F.Mix(pl["primary"], pl["gold"], F.Smooth(0.86f, 0.93f, u));
                                default: return pl["covert"];
                            }
                        };
                        break;
                    }
                case "skin_penguin_newyear":
                    {
                        p.Set("back", 0xC4162A).Set("head", 0xB01224).Set("covert", 0xC4162A).Set("secondary", 0xB01224).Set("primary", 0xA0101E).Set("tail", 0xA0101E)
                         .Set("thigh", 0xC4162A).Set("ear", 0xF0C232).Set("breast", 0xFFF4DC).Set("belly", 0xFAFAF6).Set("beak_stripe", 0xF0C232).Set("gold", 0xF0C232);
                        break;
                    }
                case "skin_eagle_pumpkin":
                    {
                        Fill(p, C(0xE8761A));
                        p.Set("pumpkin", 0xE8761A).Set("rib", 0xA84A0C).Set("vine", 0x3E5A1A).Set("head", 0xF08420).Set("beak", 0x4A3412).Set("beak_tip", 0x2E2008)
                         .Set("cere", 0x5A4418).Set("legs", 0x4E6A22).Set("claw", 0x1A1408).Set("primary", 0x3E5A1A).Set("secondary", 0x56701E).Set("tail", 0xD86A16)
                         .Set("underwing", 0xC8641A);
                        s.PrimarySlots = new[] { "pumpkin", "head", "back", "belly", "covert" }; s.SecondarySlots = new[] { "vine", "primary", "secondary" };
                        s.BodyColor = (pl, t, up, side, pos) =>
                        {
                            float a = F.Atan2(side, up);
                            float rib = F.Smooth(0.6f, 1f, F.Abs(F.Sin(a * 4f)));
                            return F.Mix(pl["pumpkin"], pl["rib"], (1 - rib) * 0.75f);
                        };
                        s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["pumpkin"], pl["rib"], F.Smooth(0.6f, 1f, 1 - F.Abs(F.Sin(F.Atan2(side, up) * 3f))) * 0.6f);
                        s.NeckColorHD = null;
                        s.HeadColor = (pl, n, up) =>
                        {
                            float rib = F.Smooth(0.6f, 1f, F.Abs(F.Sin(F.Atan2(n.X, n.Y + 0.4f) * 3f)));
                            return F.Mix(pl["head"], pl["rib"], (1 - rib) * 0.6f);
                        };
                        s.FeatherColor = (pl, f, u, sv) =>
                        {
                            if (f.Group == FeatherGroup.Primary || f.Group == FeatherGroup.Secondary) return F.Mix(pl["vine"], pl["pumpkin"], F.Smooth(0.35f, 0.0f, u) * 0.6f);
                            if (f.Group == FeatherGroup.Tail) return F.Mix(pl["tail"], pl["rib"], (f.Index & 1) * 0.5f);
                            return F.Mix(pl["pumpkin"], pl["rib"], (f.Index % 3 == 0) ? 0.5f : 0.1f);
                        };
                        s.Iris = C(0xFFC030);
                        break;
                    }
                case "skin_woodpecker_robot":
                    {
                        Fill(p, C(0x9AA3AE));
                        p.Set("steel", 0x9AA3AE).Set("plate", 0x6C7580).Set("seam", 0x2A2E34).Set("crown", 0xC02428).Set("head", 0x8C96A2).Set("face", 0xAEB6C0)
                         .Set("beak", 0x5A626C).Set("beak_tip", 0x3A4048).Set("legs", 0x4A525C).Set("claw", 0x22262A).Set("undertail", 0xC02428);
                        s.PrimarySlots = new[] { "steel", "plate", "head", "face" }; s.SecondarySlots = new[] { "crown", "undertail" };
                        s.BodyColor = (pl, t, up, side, pos) =>
                        {
                            float a = F.Atan2(side, up) / F.TwoPi + 0.5f;
                            float ft = t * 6f, fa = a * 8f;
                            float seam = F.Max(F.Smooth(0.1f, 0.0f, ft - F.Floor(ft)), F.Smooth(0.08f, 0.0f, fa - F.Floor(fa)));
                            var c = ((int)F.Floor(ft) + (int)F.Floor(fa)) % 2 == 0 ? pl["steel"] : pl["plate"];
                            return F.Mix(c, pl["seam"], seam * 0.8f);
                        };
                        s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["plate"], pl["seam"], F.Smooth(0.15f, 0f, F.Abs(t - 0.5f)) * 0.7f);
                        s.NeckColorHD = null;
                        s.HeadColor = (pl, n, up) =>
                        {
                            var c = F.Mix(pl["face"], pl["head"], F.Smooth(-0.2f, 0.2f, n.Z));
                            c = F.Mix(c, pl["crown"], F.Smooth(0.35f, 0.55f, n.Y));
                            return F.Mix(c, pl["seam"], F.Smooth(0.05f, 0.0f, F.Abs(n.Y - 0.3f)) * 0.8f);
                        };
                        s.FeatherColor = (pl, f, u, sv) =>
                        {
                            var c = (f.Index & 1) == 0 ? pl["steel"] : pl["plate"];
                            if (f.Group == FeatherGroup.Tail && f.Frac < 0.3f) c = pl["plate"];
                            return F.Mix(c, pl["seam"], F.Smooth(0.06f, 0f, F.Abs(u - 0.5f)) * 0.8f);
                        };
                        s.FeatherBands = g => new[] { 0.45f, 0.55f };
                        s.Fluff = 0f; // metal has no fluff
                        s.Iris = C(0x40F0FF);
                        break;
                    }
                case "skin_pigeon_ghost":
                    {
                        Fill(p, C(0xD8E6F4));
                        p.Set("back", 0xD0E0F2).Set("head", 0xE6F0FA).Set("belly", 0xE2ECF8).Set("neck_green", 0xB8F0F4).Set("neck_purple", 0xC8D4FA).Set("bar", 0x9AB0CC)
                         .Set("primary", 0xB6C8DE).Set("tail_tip", 0x9AB0CC).Set("beak", 0xC0CCDC).Set("cere", 0xF4F8FC).Set("legs", 0xC8D6E8).Set("claw", 0xA8B8CC).Set("underwing", 0xEAF2FA);
                        s.Iris = C(0x8AE8FF); s.FluffTip = C(0xFFFFFF); s.FluffLen *= 1.4f;
                        break;
                    }
                case "skin_raven_zombie":
                case "skin_crow_zombie":
                    {
                        Fill(p, C(0x5C6A50));
                        p.Set("back", 0x56644A).Set("belly", 0x76805E).Set("head", 0x66704F).Set("rot", 0x343A28).Set("flesh", 0x8A5048).Set("bone", 0xE6DFC8)
                         .Set("primary", 0x3E4634).Set("secondary", 0x48523C).Set("tail", 0x444C38).Set("beak", 0x3A382C).Set("legs", 0x4E5040).Set("sheen", 0x6E7A40).Set("sheen2", 0x4A5634);
                        s.PrimarySlots = new[] { "back", "belly", "head", "covert" }; s.SecondarySlots = new[] { "rot", "flesh" };
                        s.BodyColor = (pl, t, up, side, pos) =>
                        {
                            var c = BirdSpec.DefaultBody(pl, t, up, side, pos);
                            float h = H3(pos, k * 14f), h2 = H3(pos + new Vector3(0.37f, 0.11f, 0.53f) / k, k * 9f);
                            c = F.Mix(c, pl["rot"], F.Smooth(0.6f, 0.85f, h) * 0.8f);
                            return F.Mix(c, pl["flesh"], F.Smooth(0.82f, 0.95f, h2) * 0.85f);
                        };
                        s.NeckColor = (pl, t, up, side, pos) => F.Mix(pl["belly"], pl["head"], F.Smooth(-0.2f, 0.3f, up));
                        s.NeckColorHD = null;
                        s.HeadColor = (pl, n, up) => F.Mix(pl["head"], pl["bone"], F.Smooth(0.25f, 0.6f, n.Z) * F.Smooth(0.0f, 0.4f, n.X) * 0.7f); // half-skull cheek
                        s.FeatherColor = (pl, f, u, sv) =>
                        {
                            var c = BirdSpec.DefaultFeather(pl, f, u, sv);
                            float h = F.Hash(f.Index, (int)f.Group, 77);
                            if (h > 0.7f) c = F.Mix(c, pl["rot"], 0.7f);
                            if (h < 0.15f && u > 0.55f) c = pl["bone"]; // bare quill tips
                            return c;
                        };
                        s.Iris = C(0x9CFF40);
                        s.Fluff *= 1.2f; s.FluffLen *= 1.35f; // ragged
                        break;
                    }
            }
        }

        // =====================================================================================================  model (extras)

        public static void ApplyModel(string id, BirdModelData model, bool low)
        {
            model.SkinId = id;
            // optional colour pattern texture (Texture agent): when present it carries the skin's colours, so the plumage
            // vertex colours are lifted towards white (keeping 30 % of the palette for regional shading); absent = palette only
            string tex = TexturePath(id);
            bool hasTex = false;
            try { var eng = BirdEngine.Core.Engine.Instance; hasTex = eng != null && eng.Assets != null && eng.Assets.Exists(tex); }
            catch (Exception) { hasTex = false; }
            model.SkinTexture = hasTex ? tex : null;
            // New Year skins keep more of their palette (penguin/eagle identity) and take the candy pattern on top
            if (hasTex) Neutralize(model, id.EndsWith("_newyear") ? 0.3f : TextureMix);
            var a = model.Anchors;
            int head = model.IndexOf("head"), neck = model.IndexOf("neck"), body = model.IndexOf("body");
            if (a == null || head < 0) return;
            float r = a.HeadRadius;
            int seg = low ? 5 : 10;
            switch (id)
            {
                case "skin_hummingbird_galaxy":
                    model.SkinGlow = new Vector3(0.015f, 0.01f, 0.05f);
                    if (!low && body >= 0)
                    {
                        var m = new MeshData();
                        var pts = new List<Vector3>(); var nrm = new List<Vector3>();
                        BirdPlumage.SamplePoints(model.Parts[body], 26, 99, pts, nrm);
                        float sz = model.Spec.BodyLen * 0.045f;
                        for (int i = 0; i < pts.Count; i++) Star(m, pts[i] + nrm[i] * sz * 0.6f, nrm[i], sz * (0.6f + 0.8f * F.Hash(i, 5)), C(0xF4F2FF));
                        Add(model, "fx_stars", body, m, new Vector3(0.9f, 0.85f, 1.3f), 0.5f);
                    }
                    break;
                case "skin_hummingbird_bee":
                    {
                        var m = new MeshData();
                        Vector4 blk = C(0x141210);
                        for (int sd = -1; sd <= 1; sd += 2)
                        {
                            Vector3 b = a.HeadTop + new Vector3(sd * r * 0.3f, -r * 0.1f, r * 0.35f);
                            var path = new[] { b, b + new Vector3(sd * r * 0.25f, r * 0.7f, r * 0.35f), b + new Vector3(sd * r * 0.55f, r * 1.2f, r * 0.75f) };
                            MeshKit.Tube(m, path, new[] { r * 0.07f, r * 0.06f, r * 0.05f }, low ? 3 : 5, (t, v) => blk, false, false, Vector3.UnitZ);
                            MeshKit.Ellipsoid(m, path[2], new Vector3(r * 0.13f), blk, seg, seg / 2 + 1);
                        }
                        Add(model, "acc_antennae", head, m, Vector3.Zero, 0);
                        break;
                    }
                case "skin_hummingbird_rainbow":
                    model.SkinMetallic = 0.25f; // iridescent sheen
                    model.SkinGlow = new Vector3(0.02f, 0.02f, 0.025f);
                    break;
                case "skin_hummingbird_santa":
                    {
                        // round blue fur hat with a white fur band and pompom
                        var m = new MeshData();
                        Vector4 blue = C(0x2456C4), fur = C(0xF6F7FA);
                        Vector3 b = a.HeadTop - new Vector3(0, r * 0.12f, r * 0.05f);
                        MeshKit.Ellipsoid(m, b + Vector3.UnitY * r * 0.2f, new Vector3(r * 0.72f, r * 0.62f, r * 0.72f), blue, seg + 2, seg / 2 + 2);
                        Ring(m, b + Vector3.UnitY * r * 0.06f, Vector3.UnitY, r * 0.74f, r * 0.17f, low ? 8 : 16, low ? 4 : 6, fur);
                        MeshKit.Ellipsoid(m, b + Vector3.UnitY * r * 0.86f, new Vector3(r * 0.16f), fur, seg, seg / 2 + 1);
                        Add(model, "acc_frost_hat", head, m, Vector3.Zero, 0);
                        // white beard tuft under the beak
                        var bd = new MeshData();
                        Vector3 chin = a.HeadFront + new Vector3(0, -r * 0.55f, -r * 0.35f);
                        for (int i = 0; i < 5; i++)
                        {
                            float x = (i - 2) / 2f;
                            Vector3 c0 = chin + new Vector3(x * r * 0.28f, 0, -F.Abs(x) * r * 0.12f);
                            var path = new[] { c0, c0 + new Vector3(x * r * 0.1f, -r * 0.35f, r * 0.08f), c0 + new Vector3(x * r * 0.15f, -r * 0.7f, r * 0.02f) };
                            MeshKit.Tube(bd, path, new[] { r * 0.16f, r * 0.12f, r * 0.02f }, low ? 4 : 6, (t, v) => F.Mix(fur, C(0xDCE4EE), t), true, false, Vector3.UnitZ);
                        }
                        Add(model, "acc_beard", head, bd, Vector3.Zero, 0);
                        break;
                    }
                case "skin_eagle_acid":
                    model.SkinGlow = new Vector3(0.01f, 0.05f, 0.0f);
                    EyeGlow(model, C(0xB4FF3A), new Vector3(0.5f, 1.6f, 0.1f), seg, 1.1f, false);
                    break;
                case "skin_eagle_newyear":
                case "skin_penguin_newyear":
                    SantaHat(model, seg, low);
                    if (!low && neck >= 0) Garland(model, seg); else EmptySlot(model, "fx_garland", neck);
                    break;
                case "skin_eagle_pumpkin":
                    {
                        // carved-pumpkin head: glowing triangular eyes (candle light) + a curly stem on top
                        var m = new MeshData();
                        Vector4 glow = C(0xFFC23A);
                        foreach (var e in new[] { a.EyeL, a.EyeRt })
                        {
                            Vector3 o = Vector3.Normalize(e - a.HeadCenter);
                            float er = a.EyeRadius * 1.9f;
                            MeshKit.Cylinder(m, e - o * er * 0.4f, e + o * er * 0.5f, er, er, 3, glow);
                        }
                        Add(model, "fx_pumpkin_eyes", head, m, new Vector3(1.5f, 0.75f, 0.12f), 0.6f);
                        var st = new MeshData();
                        Vector3 b = a.HeadTop - new Vector3(0, r * 0.1f, 0);
                        var path = new[] { b, b + new Vector3(0, r * 0.35f, -r * 0.05f), b + new Vector3(r * 0.05f, r * 0.55f, -r * 0.25f), b + new Vector3(r * 0.12f, r * 0.55f, -r * 0.42f) };
                        MeshKit.Tube(st, path, new[] { r * 0.14f, r * 0.11f, r * 0.08f, r * 0.05f }, low ? 4 : 6, (t, v) => F.Mix(C(0x4E6A22), C(0x3A4A18), t), true, true, Vector3.UnitZ);
                        Add(model, "acc_pumpkin_stem", head, st, Vector3.Zero, 0);
                        break;
                    }
                case "skin_woodpecker_robot":
                    {
                        model.SkinMetallic = 0.75f;
                        // glowing cyan visor across the eyes
                        var m = new MeshData();
                        Vector3 c = (a.EyeL + a.EyeRt) * 0.5f;
                        float hw = Math.Abs(a.EyeL.X - a.EyeRt.X) * 0.5f;
                        MeshKit.Ellipsoid(m, c + new Vector3(0, 0, r * 0.08f), new Vector3(hw + a.EyeRadius * 0.9f, a.EyeRadius * 1.25f, r * 0.62f), C(0x60F4FF), seg + 4, seg / 2 + 1);
                        Add(model, "fx_visor", head, m, new Vector3(0.15f, 1.0f, 1.25f), 0.25f);
                        if (!low && body >= 0)
                        {
                            var rv = new MeshData();
                            var pts = new List<Vector3>(); var nrm = new List<Vector3>();
                            BirdPlumage.SamplePoints(model.Parts[body], 30, 7, pts, nrm);
                            float rr = model.Spec.BodyLen * 0.018f;
                            for (int i = 0; i < pts.Count; i++) MeshKit.Ellipsoid(rv, pts[i], new Vector3(rr), C(0x4A525C), 5, 3);
                            Add(model, "acc_rivets", body, rv, Vector3.Zero, 0);
                        }
                        break;
                    }
                case "skin_pigeon_ghost":
                    model.SkinGlow = new Vector3(0.1f, 0.14f, 0.22f);
                    model.SkinOpacity = 0.72f;
                    EyeGlow(model, C(0xBFF4FF), new Vector3(0.6f, 1.1f, 1.5f), seg, 1.05f, false);
                    break;
                case "skin_raven_zombie":
                case "skin_crow_zombie":
                    {
                        EyeGlow(model, C(0xA8FF48), new Vector3(0.45f, 1.4f, 0.15f), seg, 1.15f, true);
                        if (body >= 0)
                        {
                            // exposed ribs on the left flank
                            var s = model.Spec;
                            var m = new MeshData();
                            var lf = model.Body;
                            Vector4 bone = C(0xE6DFC8);
                            int ribs = low ? 2 : 4;
                            for (int i = 0; i < ribs; i++)
                            {
                                float t = 0.42f + i * 0.08f;
                                var path = new List<Vector3>(); var radii = new List<float>();
                                for (int j = 0; j <= 4; j++)
                                {
                                    float v = 0.12f + j * 0.07f; // from the upper flank down the side (left = +X)
                                    path.Add(lf.Eval(t, v) * new Vector3(1.04f, 1.02f, 1f));
                                    radii.Add(s.BodyLen * 0.012f);
                                }
                                MeshKit.Tube(m, path, radii, low ? 3 : 5, (tt, vv) => bone, true, true, Vector3.UnitZ);
                            }
                            Add(model, "acc_bones", body, m, Vector3.Zero, 0);
                        }
                        break;
                    }
            }
        }

        // ----------------------------------------------------------------------------------------------- helpers

        /// <summary>How much the plumage vertex colours are lifted to white when a skin texture is used (0 = palette only).</summary>
        public static float TextureMix = 0.7f;

        /// <summary>Lifts the plumage vertex colours (surface + fluff of body/neck/head, all of wings/tail) towards white.</summary>
        static void Neutralize(BirdModelData model, float k)
        {
            foreach (var part in model.Parts)
            {
                if (!BirdMaterials.SkinTextured(part.Name)) continue;
                var lists = new List<MeshData>();
                if (part.MeshVariants != null) { foreach (var v in part.MeshVariants) if (v != null && !lists.Contains(v)) lists.Add(v); }
                if (part.Mesh != null && !lists.Contains(part.Mesh)) lists.Add(part.Mesh);
                bool whole = part.SurfaceVerts <= 0;
                foreach (var m in lists)
                {
                    var col = m.Colors;
                    for (int i = 0; i < col.Count; i++)
                    {
                        // realistic species: everything feathered, cards included
                        bool on = model.Realistic ? col[i].W > 0.82f : whole || i < part.SurfaceVerts || (i >= part.FluffFrom && i < part.FluffTo);
                        if (!on) continue;
                        var c = col[i];
                        // keep a little of the light/dark structure (AO, tips, dark regions), drop most of the hue
                        float shade = F.Clamp(0.55f + F.Lum(c), 0.6f, 1f);
                        col[i] = new Vector4(F.Lerp(c.X, shade, k), F.Lerp(c.Y, shade, k), F.Lerp(c.Z, shade, k), c.W);
                    }
                }
            }
        }

        /// <summary>The middle-distance model of a realistic species drops small extras but keeps their part slot (same part list as the full model).</summary>
        static void EmptySlot(BirdModelData model, string name, int parent)
        {
            if (model.Realistic && parent >= 0) model.Parts.Add(new BirdPart { Name = name, Parent = parent, Pivot = Vector3.Zero });
        }

        static void Add(BirdModelData model, string name, int parent, MeshData m, Vector3 glow, float flicker)
        {
            if (m.VertexCount == 0) return;
            BirdSurface.Set(m, BirdSurface.Plain);
            model.Parts.Add(new BirdPart { Name = name, Parent = parent, Pivot = Vector3.Zero, Mesh = m, Glow = glow, GlowFlicker = flicker });
        }

        /// <summary>Glowing eye covers (one or both eyes).</summary>
        static void EyeGlow(BirdModelData model, Vector4 color, Vector3 glow, int seg, float scale, bool leftOnly)
        {
            var a = model.Anchors;
            int head = model.IndexOf("head");
            var m = new MeshData();
            foreach (var e in leftOnly ? new[] { a.EyeL } : new[] { a.EyeL, a.EyeRt })
            {
                Vector3 o = Vector3.Normalize(e - a.HeadCenter);
                MeshKit.Ellipsoid(m, e + o * a.EyeRadius * 0.25f, new Vector3(a.EyeRadius * scale), color, seg, seg / 2 + 1);
            }
            Add(model, "fx_eye_glow", head, m, glow, 0.35f);
        }

        /// <summary>Thick torus ring (fur band) around axis.</summary>
        static void Ring(MeshData m, Vector3 center, Vector3 axis, float radius, float thick, int segs, int sides, Vector4 color)
        {
            axis = Vector3.Normalize(axis);
            Vector3 u = Vector3.Normalize(Vector3.Cross(axis, Math.Abs(axis.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX)), v = Vector3.Cross(axis, u);
            var path = new List<Vector3>(); var radii = new List<float>();
            for (int i = 0; i <= segs; i++) { float ang = i * F.TwoPi / segs; path.Add(center + (u * F.Cos(ang) + v * F.Sin(ang)) * radius); radii.Add(thick); }
            MeshKit.Tube(m, path, radii, sides, (t, vv) => color, false, false, axis);
        }

        /// <summary>A small 4-point star glint (two crossed diamonds) facing along n.</summary>
        static void Star(MeshData m, Vector3 c, Vector3 n, float size, Vector4 col)
        {
            Vector3 a = Vector3.Normalize(Vector3.Cross(n, Math.Abs(n.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX)), b = Vector3.Cross(n, a);
            foreach (var pair in new[] { new[] { a, b }, new[] { b, -a } })
            {
                Vector3 x = pair[0] * size, y = pair[1] * size * 0.22f;
                int i0 = m.AddVertex(c + x, n, new Vector2(1, 0.5f), col), i1 = m.AddVertex(c + y, n, new Vector2(0.5f, 1), col);
                int i2 = m.AddVertex(c - x, n, new Vector2(0, 0.5f), col), i3 = m.AddVertex(c - y, n, new Vector2(0.5f, 0), col);
                m.AddTriangle(i0, i1, i2); m.AddTriangle(i0, i2, i3);
                m.AddTriangle(i0, i2, i1); m.AddTriangle(i0, i3, i2);
            }
        }

        /// <summary>Red Santa hat with white fur trim and pompom, drooping backwards.</summary>
        static void SantaHat(BirdModelData model, int seg, bool low)
        {
            var a = model.Anchors;
            int head = model.IndexOf("head");
            float r = a.HeadRadius;
            var m = new MeshData();
            Vector4 red = C(0xC8142A), fur = C(0xF8F8F4);
            Vector3 b = a.HeadTop - new Vector3(0, r * 0.12f, r * 0.08f);
            var path = new List<Vector3>(); var radii = new List<float>();
            for (int i = 0; i <= 6; i++)
            {
                float t = i / 6f;
                path.Add(b + new Vector3(0, r * 1.05f * F.Sin(t * 1.4f), -r * 0.9f * t * t));
                radii.Add(r * 0.62f * (1 - t) + r * 0.03f);
            }
            MeshKit.Tube(m, path, radii, seg + 2, (t, v) => red, false, false, Vector3.UnitZ);
            Ring(m, b, Vector3.UnitY, r * 0.62f, r * 0.15f, low ? 8 : 16, low ? 4 : 6, fur);
            MeshKit.Ellipsoid(m, path[path.Count - 1], new Vector3(r * 0.18f), fur, seg, seg / 2 + 1);
            Add(model, "acc_santa_hat", head, m, Vector3.Zero, 0);
        }

        /// <summary>Garland lights around the neck (glowing, twinkling).</summary>
        static void Garland(BirdModelData model, int seg)
        {
            var a = model.Anchors;
            int neck = model.IndexOf("neck");
            var m = new MeshData();
            Vector3 nd = a.NeckDir;
            Vector3 center = a.NeckMid * (model.SpeciesId == "penguin" ? 1f : 0.5f);
            Vector3 u = Vector3.Normalize(Vector3.Cross(nd, Vector3.UnitX)), v = Vector3.Cross(nd, u);
            float rr = a.NeckRadius * 1.08f;
            var wire = new List<Vector3>(); var wr = new List<float>();
            int n = 24;
            for (int i = 0; i <= n; i++)
            {
                float ang = i * F.TwoPi / n;
                wire.Add(center + (u * F.Cos(ang) + v * F.Sin(ang)) * rr + nd * F.Sin(ang * 3f) * rr * 0.12f);
                wr.Add(rr * 0.035f);
            }
            MeshKit.Tube(m, wire, wr, 3, (t, vv) => C(0x1E4A1E), false, false, nd);
            Vector4[] cols = { C(0xFF3030), C(0xFFD030), C(0x30E060), C(0x40A0FF) };
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = wire[i * 3];
                Vector3 o = Vector3.Normalize(p - center);
                MeshKit.Ellipsoid(m, p + o * rr * 0.08f, new Vector3(rr * 0.11f), cols[i % 4], 6, 4);
            }
            Add(model, "fx_garland", neck, m, new Vector3(0.55f, 0.45f, 0.3f), 0.8f);
        }
    }
}
