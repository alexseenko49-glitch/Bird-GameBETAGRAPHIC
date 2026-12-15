using System;
using System.Collections.Generic;

namespace BirdGame.Common
{
    /// <summary>
    /// Persistent, per-user profile (not per save slot): diamonds, owned cosmetics, achievements.
    /// Diamonds are a local, offline balance in the beta. There are no real-money purchases.
    /// </summary>
    public sealed class PlayerProfile
    {
        /// <summary>3 = 0.3 bird economy (new profiles start there; older ones are migrated by BirdEconomy.Migrate).</summary>
        public int SchemaVersion { get; set; } = 3;
        /// <summary>Starting balance so the beta shop can be tried out immediately.</summary>
        public int Diamonds { get; set; } = 150;
        public List<string> OwnedItems { get; set; } = new List<string>();
        /// <summary>Bird id -> list of equipped cosmetic item ids.</summary>
        public Dictionary<string, List<string>> Equipped { get; set; } = new Dictionary<string, List<string>>();
        public List<string> Achievements { get; set; } = new List<string>();
        public Dictionary<string, float> Stats { get; set; } = new Dictionary<string, float>();
        public string LastBird { get; set; } = "crow";

        // ---- 5x5 Ranked / Duel (0.2.1): one Elo for both modes, local and multiplayer ----
        /// <summary>Elo rating (0 = Novice). See BirdGame.Gameplay.RankTable for the ranks.</summary>
        public int Elo { get; set; }
        public int BestElo { get; set; }
        public int RankedWins { get; set; }
        public int RankedLosses { get; set; }
        public int DuelWins { get; set; }
        public int DuelLosses { get; set; }
        /// <summary>Elo change of the last finished match (shown on the Ranked screen).</summary>
        public int LastEloChange { get; set; }

        public static PlayerProfile Load()
        {
            var p = Json.ReadFileOrDefault(GamePaths.ProfileFile, () => new PlayerProfile());
            if (p.OwnedItems == null) p.OwnedItems = new List<string>();
            if (p.Equipped == null) p.Equipped = new Dictionary<string, List<string>>();
            if (p.Achievements == null) p.Achievements = new List<string>();
            if (p.Stats == null) p.Stats = new Dictionary<string, float>();
            if (p.Diamonds < 0) p.Diamonds = 0;
            if (p.Elo < 0) p.Elo = 0;
            if (p.BestElo < p.Elo) p.BestElo = p.Elo;
            return p;
        }

        public void Save() { Json.WriteFileAtomic(GamePaths.ProfileFile, this); }

        public bool Owns(string itemId) { return OwnedItems.Contains(itemId); }

        public List<string> EquippedFor(string birdId)
        {
            List<string> list;
            if (!Equipped.TryGetValue(birdId, out list)) { list = new List<string>(); Equipped[birdId] = list; }
            return list;
        }

        public void AddStat(string key, float amount)
        {
            float v; Stats.TryGetValue(key, out v); Stats[key] = v + amount;
        }

        public float GetStat(string key) { float v; return Stats.TryGetValue(key, out v) ? v : 0f; }
    }
}
