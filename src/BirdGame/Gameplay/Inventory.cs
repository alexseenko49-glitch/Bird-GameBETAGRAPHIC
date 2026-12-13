using System;
using System.Collections.Generic;
using BirdGame.World;

namespace BirdGame.Gameplay
{
    /// <summary>Static data of a collectible item kind (see docs/GAMEPLAY.md "Item effects").</summary>
    public sealed class ItemDef
    {
        public ResourceKind Kind;
        public string Id;
        public float Food, Water, Warmth;
        public bool Consumable = true;
        public int MaxStack = 10;
        /// <summary>Respawn time of a world spawn point after pickup (s).</summary>
        public float Respawn = 90f;
        public string Sound = "sfx/eat";

        public string NameKey { get { return "item." + Id; } }
        public string Icon { get { return "textures/ui/items/" + Id + ".png"; } }

        static readonly Dictionary<ResourceKind, ItemDef> _defs = new Dictionary<ResourceKind, ItemDef>
        {
            { ResourceKind.Berries, new ItemDef { Kind = ResourceKind.Berries, Id = "berries", Food = 16, Water = 6, Warmth = 2, Respawn = 90 } },
            { ResourceKind.Water, new ItemDef { Kind = ResourceKind.Water, Id = "water", Food = 0, Water = 30, Warmth = 0, Respawn = 60, MaxStack = 5, Sound = "sfx/drink" } },
            { ResourceKind.Seeds, new ItemDef { Kind = ResourceKind.Seeds, Id = "seeds", Food = 12, Water = 0, Warmth = 2, Respawn = 70, MaxStack = 15 } },
            { ResourceKind.Acorns, new ItemDef { Kind = ResourceKind.Acorns, Id = "acorns", Food = 26, Water = -2, Warmth = 6, Respawn = 120 } },
            { ResourceKind.IceCrystals, new ItemDef { Kind = ResourceKind.IceCrystals, Id = "ice_crystals", Food = 0, Water = 18, Warmth = -5, Respawn = 100, Sound = "sfx/ice_crack" } },
            { ResourceKind.Feathers, new ItemDef { Kind = ResourceKind.Feathers, Id = "feathers", Consumable = false, MaxStack = 99, Respawn = 240, Sound = "sfx/pickup" } },
        };

        public static ItemDef Get(ResourceKind k) { return _defs[k]; }
        public static IEnumerable<ItemDef> All { get { return _defs.Values; } }
    }

    public sealed class InventorySlot
    {
        public ResourceKind Kind;
        public int Count;
    }

    /// <summary>Grid inventory with stacking. Pure logic (unit tested).</summary>
    public sealed class Inventory
    {
        public const int SlotCount = 12;
        public readonly InventorySlot[] Slots = new InventorySlot[SlotCount];

        /// <summary>Adds items; returns how many were actually added (inventory may be full).</summary>
        public int Add(ResourceKind kind, int count = 1)
        {
            int max = ItemDef.Get(kind).MaxStack, added = 0;
            for (int i = 0; i < SlotCount && count > 0; i++)
            {
                var s = Slots[i];
                if (s != null && s.Kind == kind && s.Count < max)
                {
                    int n = Math.Min(count, max - s.Count);
                    s.Count += n; count -= n; added += n;
                }
            }
            for (int i = 0; i < SlotCount && count > 0; i++)
            {
                if (Slots[i] == null)
                {
                    int n = Math.Min(count, max);
                    Slots[i] = new InventorySlot { Kind = kind, Count = n };
                    count -= n; added += n;
                }
            }
            return added;
        }

        public bool CanAdd(ResourceKind kind)
        {
            int max = ItemDef.Get(kind).MaxStack;
            foreach (var s in Slots) if (s == null || (s.Kind == kind && s.Count < max)) return true;
            return false;
        }

        public int Count(ResourceKind kind)
        {
            int n = 0;
            foreach (var s in Slots) if (s != null && s.Kind == kind) n += s.Count;
            return n;
        }

        public int TotalItems { get { int n = 0; foreach (var s in Slots) if (s != null) n += s.Count; return n; } }

        public bool Remove(ResourceKind kind, int count = 1)
        {
            if (Count(kind) < count) return false;
            for (int i = SlotCount - 1; i >= 0 && count > 0; i--)
            {
                var s = Slots[i];
                if (s == null || s.Kind != kind) continue;
                int n = Math.Min(count, s.Count);
                s.Count -= n; count -= n;
                if (s.Count <= 0) Slots[i] = null;
            }
            return true;
        }

        public void Clear() { for (int i = 0; i < SlotCount; i++) Slots[i] = null; }

        /// <summary>Loses about `fraction` of every stack (death penalty). Feathers are kept. Returns items lost.</summary>
        public int LoseFraction(float fraction)
        {
            int lost = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                var s = Slots[i];
                if (s == null || s.Kind == ResourceKind.Feathers) continue;
                int n = (int)Math.Ceiling(s.Count * fraction);
                s.Count -= n; lost += n;
                if (s.Count <= 0) Slots[i] = null;
            }
            return lost;
        }

        /// <summary>Uses (eats/drinks) one item of the given slot. Returns false if not consumable or empty.</summary>
        public bool UseSlot(int index, SurvivalStats stats)
        {
            if (index < 0 || index >= SlotCount || Slots[index] == null) return false;
            var kind = Slots[index].Kind;
            if (!ItemEffects.CanConsume(kind)) return false;
            ItemEffects.Apply(kind, stats);
            Slots[index].Count--;
            if (Slots[index].Count <= 0) Slots[index] = null;
            return true;
        }
    }

    /// <summary>Food/drink effects including bird passives (Raven Cunning, Pigeon Urban Habit).</summary>
    public static class ItemEffects
    {
        /// <summary>Raven Cunning: food values +25 %.</summary>
        public const float CunningFoodBonus = 1.25f;
        /// <summary>Pigeon Urban Habit: seeds +50 %.</summary>
        public const float UrbanSeedBonus = 1.5f;

        public static bool CanConsume(ResourceKind kind) { return ItemDef.Get(kind).Consumable; }

        public static void Apply(ResourceKind kind, SurvivalStats stats)
        {
            var d = ItemDef.Get(kind);
            float food = d.Food, water = d.Water, warmth = d.Warmth;
            var p = stats.Species.Passive;
            if (p == PassiveKind.Cunning) { food *= CunningFoodBonus; if (water > 0) water *= CunningFoodBonus; }
            if (p == PassiveKind.UrbanHabit && kind == ResourceKind.Seeds) food *= UrbanSeedBonus;
            stats.Eat(food, water, warmth);
        }

        /// <summary>Thirst restored by one sip from a lake.</summary>
        public const float LakeSip = 25f;
    }
}
