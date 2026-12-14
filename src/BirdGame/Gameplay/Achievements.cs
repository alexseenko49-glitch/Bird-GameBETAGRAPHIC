using System;
using System.Collections.Generic;
using BirdGame.Common;

namespace BirdGame.Gameplay
{
    public sealed class AchievementDef
    {
        public string Id;
        /// <summary>PlayerProfile.Stats key that is tracked.</summary>
        public string Stat;
        public float Target;
        /// <summary>Diamonds added to the Shop balance when unlocked.</summary>
        public int Reward;
        public string NameKey { get { return "ach." + Id; } }
        public string DescKey { get { return "ach." + Id + ".desc"; } }
    }

    /// <summary>
    /// Achievements / challenges that award diamonds. Progress lives in the PlayerProfile (shared across saves).
    /// Gameplay shows only "+N" toasts; the balance is shown only in the Shop.
    /// </summary>
    public sealed class Achievements
    {
        public static readonly List<AchievementDef> Defs = new List<AchievementDef>
        {
            new AchievementDef { Id = "first_flight", Stat = "flights", Target = 1, Reward = 5 },
            new AchievementDef { Id = "feathers_10", Stat = "feathers_collected", Target = 10, Reward = 15 },
            new AchievementDef { Id = "explorer", Stat = "regions_visited", Target = 3, Reward = 15 },
            new AchievementDef { Id = "survive_night", Stat = "nights_survived", Target = 1, Reward = 20 },
            new AchievementDef { Id = "ability_10", Stat = "abilities_used", Target = 10, Reward = 10 },
            new AchievementDef { Id = "frozen_lake_drink", Stat = "frozen_lake_drinks", Target = 1, Reward = 10 },
            new AchievementDef { Id = "forager", Stat = "food_eaten", Target = 25, Reward = 10 },
            new AchievementDef { Id = "long_flight", Stat = "distance_flown", Target = 2000, Reward = 15 },
            new AchievementDef { Id = "bird_friend", Stat = "npc_answers", Target = 5, Reward = 10 },
            new AchievementDef { Id = "high_flyer", Stat = "max_altitude", Target = 150, Reward = 10 },
            // ---- 0.2 Beta: combat ----
            new AchievementDef { Id = "first_knockout", Stat = "birds_knocked_out", Target = 1, Reward = 10 },
            new AchievementDef { Id = "knockouts_25", Stat = "birds_knocked_out", Target = 25, Reward = 25 },
            new AchievementDef { Id = "hawk_hunter", Stat = "hawks_defeated", Target = 3, Reward = 25 },
            new AchievementDef { Id = "critical_10", Stat = "critical_hits", Target = 10, Reward = 10 },
            new AchievementDef { Id = "combo_master", Stat = "combo_finishers", Target = 10, Reward = 10 },
            new AchievementDef { Id = "dive_bomber", Stat = "dive_hits", Target = 5, Reward = 15 },
            new AchievementDef { Id = "dodge_master", Stat = "dodges", Target = 25, Reward = 10 },
            new AchievementDef { Id = "pvp_first", Stat = "pvp_knockouts", Target = 1, Reward = 15 },
            // ---- 0.2.2: 5x5 Ranked / Duel ----
            new AchievementDef { Id = "ranked_first_win", Stat = "matches_won", Target = 1, Reward = 20 },
            new AchievementDef { Id = "ranked_wins_10", Stat = "matches_won", Target = 10, Reward = 50 },
            new AchievementDef { Id = "duel_first_win", Stat = "duels_won", Target = 1, Reward = 15 },
            new AchievementDef { Id = "rank_gold", Stat = "best_elo", Target = 800, Reward = 40 },
        };

        public readonly PlayerProfile Profile;
        /// <summary>Newly unlocked achievements waiting to be shown as toasts.</summary>
        public readonly Queue<AchievementDef> Unlocked = new Queue<AchievementDef>();

        public Achievements(PlayerProfile profile) { Profile = profile; }

        public bool IsUnlocked(string id) { return Profile.Achievements.Contains(id); }

        /// <summary>Adds to a counter stat.</summary>
        public void Add(string stat, float amount)
        {
            if (amount == 0) return;
            Profile.AddStat(stat, amount);
            Check(stat);
        }

        /// <summary>Raises a "best value" stat (e.g. max altitude) if higher.</summary>
        public void Max(string stat, float value)
        {
            if (value <= Profile.GetStat(stat)) return;
            Profile.Stats[stat] = value;
            Check(stat);
        }

        public float Progress(AchievementDef d) { return Math.Min(1f, Profile.GetStat(d.Stat) / d.Target); }

        void Check(string stat)
        {
            foreach (var d in Defs)
            {
                if (d.Stat != stat || IsUnlocked(d.Id)) continue;
                if (Profile.GetStat(stat) >= d.Target)
                {
                    Profile.Achievements.Add(d.Id);
                    Profile.Diamonds += d.Reward;
                    Unlocked.Enqueue(d);
                }
            }
        }
    }
}
