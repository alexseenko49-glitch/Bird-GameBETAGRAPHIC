using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.Common;
using BirdGame.Gameplay;

namespace BirdGame.Net
{
    /// <summary>
    /// 5x5 Ranked / Duel on the host: team assignment (balanced on join), the round roster, spawn points, the round flow
    /// (<see cref="MatchState"/>: first to 3 rounds) and the MatchState broadcast. Attacks between teammates and attacks outside
    /// a round are ignored. Each player's Elo is updated by that player's own game when the match ends.
    /// </summary>
    public sealed partial class GameServer
    {
        /// <summary>Null in free roam.</summary>
        public MatchState Match { get; private set; }
        /// <summary>Arena (set by the host scene before the match starts).</summary>
        public Vector3 ArenaCenter;
        public float ArenaRadius = 46f, ArenaCeiling = 24f;
        public Func<float, float, float> Ground;
        /// <summary>Seconds a finished match stays on the result screen before the lobby opens again.</summary>
        public const float MatchEndHold = 12f;
        /// <summary>A full lobby starts by itself after this many seconds.</summary>
        public const float AutoStartDelay = 6f;

        readonly Dictionary<int, int> _teams = new Dictionary<int, int>();
        readonly Dictionary<int, NetRosterEntry> _roster = new Dictionary<int, NetRosterEntry>();
        float _matchBroadcast, _matchEndTimer, _autoStart;
        MatchPhase _lastPhase;
        int _lastSerial;

        public int TeamOf(int id) { int t; return _teams.TryGetValue(id, out t) ? t : -1; }
        public int TeamCount(int team) { int n = 0; foreach (var kv in _teams) if (kv.Value == team) n++; return n; }
        public bool InRound(int id) { NetRosterEntry e; return _roster.TryGetValue(id, out e) && e.InRound; }

        /// <summary>The host can start when both teams have at least one player and no match is running.</summary>
        public bool CanStartMatch { get { return Match != null && !Match.Running && TeamCount(0) > 0 && TeamCount(1) > 0; } }

        void MatchJoin(int id)
        {
            if (Match == null || _teams.ContainsKey(id)) return;
            int t = TeamCount(0) <= TeamCount(1) ? 0 : 1;
            _teams[id] = t;
            if (Match.Running) _roster[id] = new NetRosterEntry { Id = id, Team = (byte)t, InRound = false, Spawn = ArenaCenter }; // joins next round
            _matchBroadcast = 0f;
        }

        void MatchLeave(int id)
        {
            if (Match == null) return;
            _teams.Remove(id);
            _roster.Remove(id);
            _matchBroadcast = 0f;
        }

        bool MatchCanAttack(int attacker) { return Match.Phase == MatchPhase.Fight && InRound(attacker); }

        bool MatchCanHit(int attacker, int target) { return InRound(target) && TeamOf(attacker) != TeamOf(target) && TeamOf(target) >= 0; }

        /// <summary>Host: starts a match with everybody in the lobby (or restarts after one ended).</summary>
        public bool StartMatch()
        {
            if (!CanStartMatch) return false;
            Match.Start();
            BuildRoster();
            _matchBroadcast = 0f; _autoStart = 0f;
            Log.Info("Server: match started (" + Config.Mode + ", " + TeamCount(0) + " vs " + TeamCount(1) + ")");
            return true;
        }

        /// <summary>Everyone with a team fights this round; spawn points line up the teams across the arena.</summary>
        void BuildRoster()
        {
            _roster.Clear();
            for (int team = 0; team < 2; team++)
            {
                var ids = new List<int>();
                foreach (var kv in _teams) if (kv.Value == team) ids.Add(kv.Key);
                ids.Sort();
                for (int i = 0; i < ids.Count; i++)
                {
                    float yaw;
                    var sp = ArenaMatch.SpawnFor(ArenaCenter, Config.Mode, team, i, ids.Count, Ground, out yaw);
                    _roster[ids[i]] = new NetRosterEntry { Id = ids[i], Team = (byte)team, InRound = true, Spawn = sp, Yaw = yaw };
                }
            }
        }

        void TickMatch(float dt)
        {
            if (Match == null) return;
            if (Match.Phase == MatchPhase.Waiting)
            {
                // a full lobby starts by itself
                if (CanStartMatch && TeamCount(0) + TeamCount(1) >= Config.MaxPlayers) { _autoStart += dt; if (_autoStart >= AutoStartDelay) StartMatch(); }
                else _autoStart = 0f;
            }
            else if (Match.Phase == MatchPhase.MatchEnd)
            {
                _matchEndTimer += dt;
                if (_matchEndTimer >= MatchEndHold) { Match.Reset(); _roster.Clear(); _matchBroadcast = 0f; }
            }
            else
            {
                var alive = new int[2]; var present = new int[2]; var hp = new float[2]; var max = new float[2];
                foreach (var e in _roster.Values)
                {
                    if (!e.InRound) continue;
                    present[e.Team]++;
                    NetPlayerState s;
                    if (!TryGetState(e.Id, out s)) { alive[e.Team]++; continue; }
                    bool up = s.Hp > 0 && !s.Has(NetPlayerFlags.KnockedOut);
                    if (up) { alive[e.Team]++; hp[e.Team] += s.Hp; }
                    max[e.Team] += Math.Max(1f, s.MaxHp);
                }
                var frac = new[] { max[0] > 0 ? hp[0] / max[0] : 0f, max[1] > 0 ? hp[1] / max[1] : 0f };
                // a team that lost every player in this round but still has players waiting for the next round is not "gone"
                var teamPresent = new[] { Math.Max(present[0], TeamCount(0)), Math.Max(present[1], TeamCount(1)) };
                Match.Update(dt, alive, frac, teamPresent);
                if (Match.RoundStarted) BuildRoster();
                if (Match.MatchEnded) { _matchEndTimer = 0f; Log.Info("Server: match over, team " + Match.MatchWinner + " wins " + Match.Score[0] + ":" + Match.Score[1]); }
            }
            _matchBroadcast -= dt;
            if (_matchBroadcast <= 0f || Match.Phase != _lastPhase || Match.RoundSerial != _lastSerial)
            {
                _matchBroadcast = 0.25f;
                _lastPhase = Match.Phase; _lastSerial = Match.RoundSerial;
                LastMatchInfo = BuildMatchInfo();
                var info = LastMatchInfo;
                Broadcast(Wire.Frame(MsgType.MatchState, w => info.Write(w)));
            }
        }

        /// <summary>The latest broadcast state (the host's own game reads this).</summary>
        public NetMatchInfo LastMatchInfo { get; private set; }

        public NetMatchInfo BuildMatchInfo()
        {
            var m = new NetMatchInfo
            {
                Mode = Match.Mode, Phase = Match.Phase, Round = Match.Round, Score0 = Match.Score[0], Score1 = Match.Score[1],
                RoundWinner = Match.RoundWinner, MatchWinner = Match.MatchWinner, Serial = Match.RoundSerial, PhaseTime = Match.PhaseTime,
                Reason = Match.RoundEndReason, ArenaCenter = ArenaCenter, ArenaRadius = ArenaRadius, ArenaCeiling = ArenaCeiling,
            };
            foreach (var kv in _teams)
            {
                NetRosterEntry e;
                if (!_roster.TryGetValue(kv.Key, out e)) e = new NetRosterEntry { Id = kv.Key, Team = (byte)kv.Value, InRound = false, Spawn = ArenaCenter };
                m.Roster.Add(e);
            }
            return m;
        }
    }
}
