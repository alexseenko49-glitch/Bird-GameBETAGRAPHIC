using System;
using System.Collections.Generic;
using System.IO;
using BirdGame.Common;
using BirdGame.World;

namespace BirdGame.Gameplay
{
    public sealed class SavedItem
    {
        public ResourceKind Kind { get; set; }
        public int Count { get; set; }
        public int Slot { get; set; }
    }

    /// <summary>One local save slot (JSON in GamePaths.SaveSlotFile). Everything stays on this PC.</summary>
    public sealed class SaveGame
    {
        public const int CurrentVersion = 1;
        public int Version { get; set; } = CurrentVersion;
        public string SavedAt { get; set; }
        public string Bird { get; set; } = "parrot";
        /// <summary>Map id (MapCatalog). Saves from 0.1 have none and load Forest Valley.</summary>
        public string Map { get; set; } = "forest_valley";
        public float[] Position { get; set; } = new float[3];
        public float Yaw { get; set; }
        public bool Flying { get; set; }
        public float Hp { get; set; }
        public float Hunger { get; set; } = 100;
        public float Thirst { get; set; } = 100;
        public float Stamina { get; set; }
        public float Warmth { get; set; } = 80;
        public float AbilityCooldown { get; set; }
        public List<SavedItem> Inventory { get; set; } = new List<SavedItem>();
        public float TimeOfDay { get; set; } = 0.3f;
        public int Day { get; set; } = 1;
        public List<string> DiscoveredRegions { get; set; } = new List<string>();
        /// <summary>Per-save statistics (distance flown, items eaten...).</summary>
        public Dictionary<string, float> Stats { get; set; } = new Dictionary<string, float>();
        public float PlayTimeSeconds { get; set; }

        public static string PathFor(int slot) { return GamePaths.SaveSlotFile(slot); }

        public static bool Exists(int slot = 1) { return File.Exists(PathFor(slot)); }

        public static SaveGame Load(int slot = 1)
        {
            if (!Exists(slot) && !File.Exists(PathFor(slot) + ".bak")) return null;
            var s = Json.ReadFileOrDefault<SaveGame>(PathFor(slot), () => null);
            if (s == null) return null;
            if (s.Position == null || s.Position.Length != 3) s.Position = new float[3];
            if (s.Inventory == null) s.Inventory = new List<SavedItem>();
            if (s.DiscoveredRegions == null) s.DiscoveredRegions = new List<string>();
            if (s.Stats == null) s.Stats = new Dictionary<string, float>();
            if (!BirdSpecies.Exists(s.Bird)) s.Bird = "parrot";
            return s;
        }

        public void Save(int slot = 1)
        {
            SavedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            Json.WriteFileAtomic(PathFor(slot), this);
        }

        public static void Delete(int slot = 1)
        {
            foreach (var p in new[] { PathFor(slot), PathFor(slot) + ".bak" })
                if (File.Exists(p)) File.Delete(p);
        }

        public void CaptureInventory(Inventory inv)
        {
            Inventory.Clear();
            for (int i = 0; i < Gameplay.Inventory.SlotCount; i++)
            {
                var s = inv.Slots[i];
                if (s != null) Inventory.Add(new SavedItem { Kind = s.Kind, Count = s.Count, Slot = i });
            }
        }

        public void RestoreInventory(Inventory inv)
        {
            inv.Clear();
            foreach (var it in Inventory)
            {
                if (it.Count <= 0) continue;
                if (it.Slot >= 0 && it.Slot < Gameplay.Inventory.SlotCount && inv.Slots[it.Slot] == null)
                    inv.Slots[it.Slot] = new InventorySlot { Kind = it.Kind, Count = Math.Min(it.Count, ItemDef.Get(it.Kind).MaxStack) };
                else inv.Add(it.Kind, it.Count);
            }
        }
    }
}
