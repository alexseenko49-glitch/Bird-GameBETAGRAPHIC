using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.Common;
using BirdGame.Content.Models;

namespace BirdGame.Gameplay
{
    public enum ShopCategory { FeatherColor, Accessory, /* 0.3 */ Skin }

    /// <summary>A cosmetic item. Cosmetic only — no gameplay effect.</summary>
    public sealed class ShopItem
    {
        public string Id;
        public ShopCategory Category;
        public int Price;
        public Vector4 Primary;
        public Vector4 Secondary;
        /// <summary>Skins: the bird they belong to. Skins come only from cases (Price = 0, not buyable).</summary>
        public string Bird;
        public bool Buyable = true;
        public string NameKey { get { return "shop.item." + Id; } }
    }

    public static class ShopCatalog
    {
        static Vector4 C(uint hex) { return new Vector4(((hex >> 16) & 0xFF) / 255f, ((hex >> 8) & 0xFF) / 255f, (hex & 0xFF) / 255f, 1f); }

        public static readonly List<ShopItem> Items = new List<ShopItem>
        {
            new ShopItem { Id = "color_golden", Category = ShopCategory.FeatherColor, Price = 60, Primary = C(0xE8B830), Secondary = C(0xB07A10) },
            new ShopItem { Id = "color_arctic_white", Category = ShopCategory.FeatherColor, Price = 40, Primary = C(0xF2F5F8), Secondary = C(0xBFCAD6) },
            new ShopItem { Id = "color_midnight", Category = ShopCategory.FeatherColor, Price = 45, Primary = C(0x1C2140), Secondary = C(0x3A3F78) },
            new ShopItem { Id = "color_crimson", Category = ShopCategory.FeatherColor, Price = 35, Primary = C(0xB0182A), Secondary = C(0x6A0C18) },
            new ShopItem { Id = "color_emerald", Category = ShopCategory.FeatherColor, Price = 35, Primary = C(0x1E9E5A), Secondary = C(0x0E5E34) },
            new ShopItem { Id = "color_sunset", Category = ShopCategory.FeatherColor, Price = 50, Primary = C(0xF08A30), Secondary = C(0xC83E5A) },
            new ShopItem { Id = "color_ocean_blue", Category = ShopCategory.FeatherColor, Price = 40, Primary = C(0x1E6FD0), Secondary = C(0x0E3C80) },
            new ShopItem { Id = "color_rose", Category = ShopCategory.FeatherColor, Price = 30, Primary = C(0xF0A0B8), Secondary = C(0xC86A8A) },
            new ShopItem { Id = "acc_top_hat", Category = ShopCategory.Accessory, Price = 55 },
            new ShopItem { Id = "acc_crown", Category = ShopCategory.Accessory, Price = 90 },
            new ShopItem { Id = "acc_scarf", Category = ShopCategory.Accessory, Price = 30 },
            new ShopItem { Id = "acc_sunglasses", Category = ShopCategory.Accessory, Price = 40 },
            new ShopItem { Id = "acc_bow_tie", Category = ShopCategory.Accessory, Price = 25 },
            new ShopItem { Id = "acc_flower", Category = ShopCategory.Accessory, Price = 20 },
            new ShopItem { Id = "acc_headphones", Category = ShopCategory.Accessory, Price = 45 },
            new ShopItem { Id = "acc_party_hat", Category = ShopCategory.Accessory, Price = 25 },
            // ---- 0.3 skins (cases only) ----
            Skin("skin_hummingbird_galaxy", "hummingbird"), Skin("skin_hummingbird_bee", "hummingbird"), Skin("skin_hummingbird_rainbow", "hummingbird"),
            Skin("skin_hummingbird_santa", "hummingbird"), Skin("skin_eagle_acid", "eagle"), Skin("skin_eagle_newyear", "eagle"),
            Skin("skin_penguin_newyear", "penguin"), Skin("skin_eagle_pumpkin", "eagle"), Skin("skin_woodpecker_robot", "woodpecker"),
            Skin("skin_pigeon_ghost", "pigeon"), Skin("skin_crow_zombie", "crow"),
        };

        static ShopItem Skin(string id, string bird) { return new ShopItem { Id = id, Category = ShopCategory.Skin, Bird = bird, Buyable = false }; }

        public static ShopItem Get(string id)
        {
            foreach (var i in Items) if (i.Id == id) return i;
            return null;
        }
    }

    public enum PurchaseResult { Purchased, AlreadyOwned, NotEnoughDiamonds, UnknownItem }

    /// <summary>Purchase / equip rules on top of the local PlayerProfile. Pure logic (unit tested).</summary>
    public sealed class ShopService
    {
        public readonly PlayerProfile Profile;
        public ShopService(PlayerProfile profile) { Profile = profile; }

        public bool CanAfford(string itemId)
        {
            var it = ShopCatalog.Get(itemId);
            return it != null && Profile.Diamonds >= it.Price;
        }

        public PurchaseResult Purchase(string itemId)
        {
            var it = ShopCatalog.Get(itemId);
            if (it == null) return PurchaseResult.UnknownItem;
            if (Profile.Owns(itemId)) return PurchaseResult.AlreadyOwned;
            if (!it.Buyable) return PurchaseResult.UnknownItem;
            if (Profile.Diamonds < it.Price) return PurchaseResult.NotEnoughDiamonds;
            Profile.Diamonds -= it.Price;
            Profile.OwnedItems.Add(itemId);
            return PurchaseResult.Purchased;
        }

        public bool IsEquipped(string birdId, string itemId) { return Profile.EquippedFor(birdId).Contains(itemId); }

        /// <summary>Equips an owned item on a bird. Only one feather color per bird; equipping a color replaces the previous one.</summary>
        public bool Equip(string birdId, string itemId)
        {
            var it = ShopCatalog.Get(itemId);
            if (it == null || !Profile.Owns(itemId)) return false;
            var list = Profile.EquippedFor(birdId);
            if (list.Contains(itemId)) return true;
            if (it.Category == ShopCategory.Skin && it.Bird != birdId) return false;
            if (it.Category == ShopCategory.FeatherColor || it.Category == ShopCategory.Skin)
                list.RemoveAll(id => { var o = ShopCatalog.Get(id); return o != null && o.Category == it.Category; });
            list.Add(itemId);
            return true;
        }

        public bool Unequip(string birdId, string itemId) { return Profile.EquippedFor(birdId).Remove(itemId); }

        /// <summary>Builds the BirdAppearance (colors + accessories) for a bird from the profile.</summary>
        public static BirdAppearance AppearanceFor(PlayerProfile profile, string birdId)
        {
            var a = new BirdAppearance();
            if (profile == null) return a;
            List<string> list;
            if (!profile.Equipped.TryGetValue(birdId, out list)) return a;
            foreach (var id in list) Apply(a, id);
            return a;
        }

        /// <summary>Adds one item to an appearance (used for shop previews too).</summary>
        public static void Apply(BirdAppearance a, string itemId)
        {
            var it = ShopCatalog.Get(itemId);
            if (it == null) return;
            if (it.Category == ShopCategory.FeatherColor) { a.PrimaryColor = it.Primary; a.SecondaryColor = it.Secondary; }
            else if (it.Category == ShopCategory.Skin) a.Skin = it.Id;
            else if (!a.Accessories.Contains(it.Id)) a.Accessories.Add(it.Id);
        }
    }
}
