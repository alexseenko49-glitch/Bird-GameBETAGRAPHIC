using System;
using System.Collections.Generic;
using BirdEngine.MathUtil;

namespace BirdGame.Gameplay
{
    /// <summary>How a game session is played. FreeRoam is the 0.1/0.2 survival sandbox; the other two are team fights.</summary>
    public enum MatchMode : byte { FreeRoam = 0, Ranked5v5 = 1, Duel = 2 }

    /// <summary>One rank of the Elo ladder (e.g. Silver II = 500..699 Elo).</summary>
    public sealed class RankInfo
    {
        /// <summary>Stable id, also the emblem file name: textures/ui/ranks/&lt;Id&gt;.png.</summary>
        public string Id;
        /// <summary>Localization key of the family ("rank.silver").</summary>
        public string FamilyKey;
        /// <summary>1..3 (Elite League has a single tier).</summary>
        public int Tier;
        public int MinElo;
        /// <summary>Exclusive upper bound; int.MaxValue for the last rank.</summary>
        public int MaxElo;
        /// <summary>Index in <see cref="RankTable.All"/> (0 = Novice).</summary>
        public int Index;
        /// <summary>Display color (RGB 0..1) of the family.</summary>
        public float R, G, B;
    }

    /// <summary>
    /// The Elo ladder: 0-100 Novice, 100-200 Novice II, 200-300 Novice III, 300-500 Silver, 500-700 Silver II, 700-800 Silver III,
    /// 800-1000 Gold, 1000-1300 Gold II, 1300-1600 Gold III, 1600-2000 Pro League, 2000-2500 Pro League II, 2500-3000 Pro League III,
    /// 3000-5000 Grandmaster, 5000-7000 Grandmaster II, 7000-10000 Grandmaster III, 10000+ Elite League. Lower bounds are inclusive.
    /// </summary>
    public static class RankTable
    {
        public static readonly RankInfo[] All = Build();

        static RankInfo[] Build()
        {
            int[] mins = { 0, 100, 200, 300, 500, 700, 800, 1000, 1300, 1600, 2000, 2500, 3000, 5000, 7000, 10000 };
            string[] fam = { "novice", "silver", "gold", "pro", "grandmaster" };
            float[][] col =
            {
                new[] { 0.80f, 0.56f, 0.36f }, // novice: bronze
                new[] { 0.80f, 0.85f, 0.92f }, // silver
                new[] { 1.00f, 0.80f, 0.25f }, // gold
                new[] { 0.62f, 0.50f, 1.00f }, // pro league: violet/sapphire
                new[] { 1.00f, 0.32f, 0.32f }, // grandmaster: crimson
                new[] { 0.45f, 1.00f, 0.95f }, // elite: prismatic cyan
            };
            var list = new List<RankInfo>();
            for (int i = 0; i < mins.Length; i++)
            {
                bool elite = i == mins.Length - 1;
                int f = elite ? 5 : i / 3;
                var r = new RankInfo
                {
                    Index = i,
                    Id = elite ? "elite" : fam[f] + "_" + (i % 3 + 1),
                    FamilyKey = "rank." + (elite ? "elite" : fam[f]),
                    Tier = elite ? 1 : i % 3 + 1,
                    MinElo = mins[i],
                    MaxElo = elite ? int.MaxValue : mins[i + 1],
                    R = col[f][0], G = col[f][1], B = col[f][2],
                };
                list.Add(r);
            }
            return list.ToArray();
        }

        /// <summary>The rank for an Elo value (negative values count as 0).</summary>
        public static RankInfo For(int elo)
        {
            if (elo < 0) elo = 0;
            for (int i = All.Length - 1; i >= 0; i--) if (elo >= All[i].MinElo) return All[i];
            return All[0];
        }

        /// <summary>0..1 progress from the current rank's minimum to the next rank (1 for Elite League).</summary>
        public static float Progress(int elo)
        {
            var r = For(elo);
            if (r.MaxElo == int.MaxValue) return 1f;
            return MathX.Clamp01((Math.Max(0, elo) - r.MinElo) / (float)(r.MaxElo - r.MinElo));
        }

        /// <summary>"II" / "III" suffix (empty for tier 1, as in "Silver", "Silver II", "Silver III").</summary>
        public static string TierSuffix(RankInfo r) { return r.Tier == 2 ? " II" : r.Tier == 3 ? " III" : ""; }
    }

    /// <summary>
    /// Elo rewards. A won match gives a random 30..80 Elo, a lost one takes a random 10..86 Elo (both inclusive).
    /// The Duel against the local NPC gives a bit less (75 %): 23..60 for a win, 8..65 for a loss. Elo never drops below 0.
    /// </summary>
    public static class EloRules
    {
        public const int WinMin = 30, WinMax = 80, LossMin = 10, LossMax = 86;
        public const float LocalDuelFactor = 0.75f;

        public static void Range(MatchMode mode, bool localNpcDuel, bool win, out int min, out int max)
        {
            min = win ? WinMin : LossMin;
            max = win ? WinMax : LossMax;
            if (mode == MatchMode.Duel && localNpcDuel)
            {
                min = (int)Math.Round(min * LocalDuelFactor, MidpointRounding.AwayFromZero);
                max = (int)Math.Round(max * LocalDuelFactor, MidpointRounding.AwayFromZero);
            }
        }

        /// <summary>The Elo change of one finished match: positive for a win, negative for a loss.</summary>
        public static int Roll(MatchMode mode, bool localNpcDuel, bool win, Random rng)
        {
            int min, max;
            Range(mode, localNpcDuel, win, out min, out max);
            int v = rng.Next(min, max + 1);
            return win ? v : -v;
        }

        /// <summary>New Elo after a change (clamped at 0).</summary>
        public static int Apply(int elo, int delta) { long v = (long)Math.Max(0, elo) + delta; return (int)Math.Max(0, Math.Min(int.MaxValue, v)); }

        /// <summary>
        /// NPC skill 0.12..1 for a player's Elo: Novice bots are slow and clumsy, Grandmaster bots react fast, dodge and charge.
        /// </summary>
        public static float BotSkill(int elo)
        {
            float e = Math.Max(0, elo);
            float s = e < 3000f ? 0.12f + 0.68f * (e / 3000f) : 0.8f + 0.2f * MathX.Clamp01((e - 3000f) / 7000f);
            return MathX.Clamp(s, 0.12f, 1f);
        }
    }

    public enum MatchPhase : byte { Waiting = 0, Countdown = 1, Fight = 2, RoundEnd = 3, MatchEnd = 4 }

    /// <summary>
    /// Round flow of 5x5 Ranked and Duel: Countdown → Fight → RoundEnd → (next round | MatchEnd). The first team to win
    /// <see cref="RoundsToWin"/> rounds wins the match. A round is won when the other team has nobody left standing; after
    /// <see cref="RoundTimeLimit"/> seconds the team with more total HP (in % of max) wins it, an exact tie replays the round.
    /// Pure logic (unit tested); used by the Local Mode match and by the multiplayer host.
    /// </summary>
    public sealed class MatchState
    {
        public const int RoundsToWin = 3;
        public const float CountdownTime = 4f, RoundEndTime = 4f, RoundTimeLimit = 150f;

        public MatchMode Mode;
        public MatchPhase Phase = MatchPhase.Waiting;
        /// <summary>1-based number of the current round (0 before the first one).</summary>
        public int Round;
        public readonly int[] Score = new int[2];
        /// <summary>Seconds left in the current phase (Fight: until the time limit).</summary>
        public float PhaseTime;
        /// <summary>Team that won the last round (-1 = replayed tie).</summary>
        public int RoundWinner = -1;
        /// <summary>Team that won the match (-1 while it runs).</summary>
        public int MatchWinner = -1;
        /// <summary>Incremented every time a new round starts (clients revive and teleport when it changes).</summary>
        public int RoundSerial;
        /// <summary>Why the last round ended: "ko" (team knocked out), "time", "tie", "forfeit".</summary>
        public string RoundEndReason = "";

        public MatchState(MatchMode mode) { Mode = mode; }

        public static int TeamSize(MatchMode mode) { return mode == MatchMode.Duel ? 1 : 5; }

        public bool Running { get { return Phase == MatchPhase.Countdown || Phase == MatchPhase.Fight || Phase == MatchPhase.RoundEnd; } }

        public void Start()
        {
            Score[0] = Score[1] = 0;
            Round = 0; MatchWinner = -1; RoundWinner = -1;
            NextRound();
        }

        void NextRound()
        {
            Round++;
            RoundSerial++;
            Phase = MatchPhase.Countdown;
            PhaseTime = CountdownTime;
            RoundEndReason = "";
        }

        /// <summary>Events of the last <see cref="Update"/> call.</summary>
        public bool RoundStarted, FightStarted, RoundEnded, MatchEnded;

        /// <summary>
        /// Advances the match. alive[t] = fighters of team t still standing, hp[t] = their HP as a fraction of the team's max HP,
        /// present[t] = fighters of team t in the match at all (0 = the team left: the other team wins by forfeit).
        /// </summary>
        public void Update(float dt, int[] alive, float[] hp, int[] present)
        {
            RoundStarted = FightStarted = RoundEnded = MatchEnded = false;
            if (Phase == MatchPhase.Waiting || Phase == MatchPhase.MatchEnd) return;
            if (present != null && Phase != MatchPhase.RoundEnd)
            {
                bool gone0 = present[0] <= 0, gone1 = present[1] <= 0;
                if (gone0 != gone1)
                {
                    // a whole team left: the other team wins the match
                    int w = gone0 ? 1 : 0;
                    Score[w] = Math.Max(Score[w], RoundsToWin);
                    RoundWinner = w; MatchWinner = w; RoundEndReason = "forfeit";
                    Phase = MatchPhase.MatchEnd; PhaseTime = 0;
                    RoundEnded = MatchEnded = true;
                    return;
                }
            }
            PhaseTime -= dt;
            switch (Phase)
            {
                case MatchPhase.Countdown:
                    if (PhaseTime <= 0f) { Phase = MatchPhase.Fight; PhaseTime = RoundTimeLimit; FightStarted = true; }
                    break;
                case MatchPhase.Fight:
                    {
                        bool out0 = alive[0] <= 0, out1 = alive[1] <= 0;
                        if (out0 || out1)
                        {
                            if (out0 && out1) EndRound(hp[0] > hp[1] + 1e-4f ? 0 : hp[1] > hp[0] + 1e-4f ? 1 : -1, "tie");
                            else EndRound(out0 ? 1 : 0, "ko");
                        }
                        else if (PhaseTime <= 0f)
                        {
                            float d = hp[0] - hp[1];
                            EndRound(d > 1e-4f ? 0 : d < -1e-4f ? 1 : -1, d == 0 ? "tie" : "time");
                        }
                        break;
                    }
                case MatchPhase.RoundEnd:
                    if (PhaseTime <= 0f)
                    {
                        if (MatchWinner >= 0) { Phase = MatchPhase.MatchEnd; PhaseTime = 0; MatchEnded = true; }
                        else { NextRound(); RoundStarted = true; }
                    }
                    break;
            }
        }

        void EndRound(int winner, string reason)
        {
            RoundWinner = winner;
            RoundEndReason = winner < 0 ? "tie" : reason;
            if (winner >= 0)
            {
                Score[winner]++;
                if (Score[winner] >= RoundsToWin) MatchWinner = winner;
            }
            Phase = MatchPhase.RoundEnd;
            PhaseTime = RoundEndTime;
            RoundEnded = true;
        }

        /// <summary>Back to the lobby (multiplayer host after a match).</summary>
        public void Reset()
        {
            Phase = MatchPhase.Waiting; Round = 0; Score[0] = Score[1] = 0; MatchWinner = -1; RoundWinner = -1; PhaseTime = 0; RoundEndReason = "";
        }

        /// <summary>Forces a phase (clients copy the host's state).</summary>
        public void CopyFrom(MatchMode mode, MatchPhase phase, int round, int s0, int s1, float phaseTime, int roundWinner, int matchWinner, int serial, string reason)
        {
            Mode = mode; Phase = phase; Round = round; Score[0] = s0; Score[1] = s1; PhaseTime = phaseTime;
            RoundWinner = roundWinner; MatchWinner = matchWinner; RoundSerial = serial; RoundEndReason = reason ?? "";
        }
    }
}
