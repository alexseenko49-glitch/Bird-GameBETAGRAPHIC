using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Audio;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Content.Models;
using BirdGame.Core;
using BirdGame.Gameplay;
using BirdGame.Net;
using BirdGame.Rendering;
using BirdGame.UI;
using BirdGame.World;

namespace BirdGame.Scenes
{
    /// <summary>
    /// 5x5 Ranked and Duel. Local Mode: the player + 4 NPC teammates against 5 NPC enemies (random birds), or the player against
    /// one NPC that adapts to the player's Elo (and to how the duel goes). Multiplayer: the host runs the rounds
    /// (GameServer.Match), every player keeps their own Elo. First team to win 3 rounds wins; a win gives 30..80 Elo, a loss
    /// takes 10..86 Elo (the local NPC duel: 75 % of that).
    /// </summary>
    public sealed partial class GameScene
    {
        MatchMode _mode;
        /// <summary>Local match: bots + rounds. Multiplayer match: only the arena bounds and the local player's Fighter.</summary>
        ArenaMatch _arena;
        bool _arenaLocal;
        Fighter _meF;
        readonly MatchState _netMatch = new MatchState(MatchMode.Ranked5v5);
        NetMatchInfo _netInfo;
        readonly Dictionary<string, BirdVisual> _fighterVis = new Dictionary<string, BirdVisual>();
        readonly Dictionary<int, BirdLevel> _fighterLevels = new Dictionary<int, BirdLevel>();
        readonly Dictionary<int, BirdAnimator> _fighterAnims = new Dictionary<int, BirdAnimator>();
        Material[] _teamRingMats;
        MatchPhase _seenPhase = MatchPhase.Waiting;
        int _seenSerial = -1, _seenRoundEnd = -1;
        bool _playedThisMatch, _matchFinished;
        Vector3? _arenaCenterPre;
        int _diamondReward;
        float _bannerTime, _fightFlash;
        string _banner, _bannerSub;
        Vector4 _bannerColor = Vector4.One;
        int _eloBefore, _eloAfter, _eloDelta;
        bool _matchWon;
        float _resultTime;
        readonly List<string> _killFeed = new List<string>();
        readonly List<float> _killFeedTime = new List<float>();
        readonly Dictionary<string, Texture2D> _rankTex = new Dictionary<string, Texture2D>();
        readonly System.Random _eloRng = new System.Random();

        bool InMatch { get { return _mode != MatchMode.FreeRoam; } }
        bool LocalNpcMatch { get { return _arena != null && _arenaLocal; } }
        MatchState MatchSt { get { return LocalNpcMatch ? _arena.State : _netMatch; } }
        bool MatchFight { get { return InMatch && MatchSt.Phase == MatchPhase.Fight; } }
        /// <summary>Movement and attacks are frozen during the countdown, between rounds and on the result screen.</summary>
        bool MatchFrozen { get { var p = MatchSt.Phase; return InMatch && (p == MatchPhase.Countdown || p == MatchPhase.RoundEnd || p == MatchPhase.MatchEnd); } }
        bool MeInRound
        {
            get
            {
                if (!InMatch) return false;
                if (LocalNpcMatch) return true;
                NetRosterEntry e;
                return _netInfo != null && _netInfo.TryGet(LocalId, out e) && e.InRound && _netInfo.Phase != MatchPhase.Waiting;
            }
        }
        int MyTeam
        {
            get
            {
                if (LocalNpcMatch) return 0;
                NetRosterEntry e;
                return _netInfo != null && _netInfo.TryGet(LocalId, out e) ? e.Team : (_server != null ? Math.Max(0, _server.TeamOf(LocalId)) : 0);
            }
        }

        int TeamOfId(int id)
        {
            if (LocalNpcMatch) { var f = _arena.Get(id); return f != null ? f.Team : -1; }
            NetRosterEntry e;
            return _netInfo != null && _netInfo.TryGet(id, out e) ? e.Team : -1;
        }

        static readonly Vector4[] TeamColors = { new Vector4(0.24f, 0.55f, 1f, 1f), new Vector4(1f, 0.28f, 0.28f, 1f) };

        // ================= setup =================
        /// <summary>A dry, fairly flat area near the map's spawn (same result on every PC: host and clients agree).</summary>
        Vector3 FindArenaCenter()
        {
            var sp = _valley.PlayerSpawn;
            float[] rings = { 0f, 25f, 50f, 80f, 120f, 170f };
            Vector3 best = sp; float bestScore = float.MaxValue;
            foreach (float ring in rings)
            {
                int dirs = ring == 0 ? 1 : 12;
                for (int d = 0; d < dirs; d++)
                {
                    float a = d * (float)Math.PI * 2f / dirs;
                    float cx = sp.X + (float)Math.Cos(a) * ring, cz = sp.Z + (float)Math.Sin(a) * ring;
                    float min = float.MaxValue, max = float.MinValue; int wet = 0;
                    for (int i = -3; i <= 3; i++)
                        for (int j = -3; j <= 3; j++)
                        {
                            float x = cx + i * 7f, z = cz + j * 7f;
                            float wh; bool frozen;
                            if (_valley.GetWater(x, z, out wh, out frozen) && !frozen) wet++;
                            float h = _valley.GetGroundHeight(x, z);
                            min = Math.Min(min, h); max = Math.Max(max, h);
                        }
                    float score = (max - min) + wet * 6f + ring * 0.04f;
                    if (score < bestScore) { bestScore = score; best = new Vector3(cx, _valley.GetGroundHeight(cx, cz), cz); }
                }
                if (bestScore < 4f) break;
            }
            return best;
        }

        void InitMatch()
        {
            if (!InMatch) return;
            var e = Engine;
            _teamRingMats = new Material[2];
            for (int t = 0; t < 2; t++)
            {
                var c = TeamColors[t];
                _teamRingMats[t] = new Material { Kind = MaterialKind.Unlit, Tint = c, DoubleSided = true, CastShadows = false, Emissive = new Vector3(c.X, c.Y, c.Z) * 0.9f };
            }
            Vector3 center = _arenaCenterPre ?? FindArenaCenter();
            int seed = Args.Has("matchseed") ? (int)Args.GetFloat("matchseed", 1) : Environment.TickCount; // matchseed: repeatable measurements
            _arena = new ArenaMatch(_mode, center, _valley.GetGroundHeight, seed);
            _arenaLocal = !Multiplayer;
            _meF = _arena.Add(LocalId, 0, GameApp.Instance.PlayerName, _species, _player, _combat, null);
            var st = _player.Stats;
            st.MaxHp = _species.MaxHp * ArenaMatch.HpScale; st.Hp = st.MaxHp;
            _hintTimer = 0f;
            _clock.TimeOfDay = Math.Max(0.32f, Math.Min(0.62f, _clock.TimeOfDay)); // matches are fought in daylight
            _clock.Speed = Args.Has("timescale") ? _clock.Speed : 0.15f;

            if (_server != null)
            {
                _server.ArenaCenter = center; _server.ArenaRadius = _arena.Radius; _server.ArenaCeiling = _arena.Ceiling;
                _server.Ground = _valley.GetGroundHeight;
                _player.Teleport(center + new Vector3(0, 0, -4f), 0f);
                _tpc.Yaw = 0f;
                if (Args.Has("matchstart")) Timed(Args.GetFloat("matchstart", 3f), () => { if (_server != null) _server.StartMatch(); });
                _session.PostSystem(T(_mode == MatchMode.Duel ? "match.lobby_duel" : "match.lobby_5v5"), 0);
            }
            if (!_arenaLocal) return;

            // ---- Local Mode: NPC teammates and enemies with random birds ----
            int elo = Profile.Elo;
            float skill = EloRules.BotSkill(elo);
            var rng = new Random(seed);
            int n = MatchState.TeamSize(_mode);
            var used = new Dictionary<string, int>();
            int id = 1;
            for (int team = 0; team < 2; team++)
            {
                int count = team == 0 ? n - 1 : n;
                for (int i = 0; i < count; i++)
                {
                    string sid = BirdSpecies.PlayableIds[rng.Next(BirdSpecies.PlayableIds.Length)];
                    var sp = BirdSpecies.Get(sid);
                    BirdVisual vis;
                    if (!_fighterVis.TryGetValue(sid, out vis))
                    {
                        try { vis = new BirdVisual(e, sid, null); }
                        catch (Exception ex) { Log.Error("Fighter model '" + sid + "' failed", ex); vis = new BirdVisual(e, "parrot", null); }
                        _fighterVis[sid] = vis;
                    }
                    var body = new PlayerController(sp, _world, center) { BodyHeight = Math.Max(0.1f, vis.Model.Height) };
                    float sk = MathX.Clamp(skill + (float)(rng.NextDouble() - 0.5) * 0.12f, 0.08f, 1f);
                    int k; used.TryGetValue(sid, out k); used[sid] = k + 1;
                    string name = T(sp.NameKey) + (k > 0 ? " " + (k + 1) : "");
                    var f = _arena.Add(id++, team, name, sp, body, new PlayerCombat(sp.Combat), new ArenaBrain(sk, seed + id * 7919));
                    f.DamageMul = ArenaBrain.DamageMulFor(sk);
                }
            }
            _arena.PlaceSpawns();
            _arena.State.Start();
            _arena.ResetRound();
            _tpc.Yaw = _player.Yaw;
            _playedThisMatch = true;
            // screenshots of the result screen: --set matchresult=win|loss [--set matchresultat=T]
            if (Args.Has("matchresult")) Timed(Args.GetFloat("matchresultat", 2f), () =>
            {
                var st = _arena.State; bool win = Args.Get("matchresult") == "win";
                st.MatchWinner = win ? 0 : 1; st.Score[0] = win ? 3 : 1; st.Score[1] = win ? 1 : 3; st.Phase = MatchPhase.MatchEnd; // MatchEvents finishes it
            });
            Log.Info("Match: local " + _mode + " at " + Fmt(center) + ", Elo " + elo + " (" + RankTable.For(elo).Id + "), bot skill " + skill.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        }

        // ================= update =================
        /// <summary>After the player's own update: NPC fighters, hits, arena wall, multiplayer match state, banners.</summary>
        void UpdateMatch(float dt)
        {
            if (!InMatch) return;
            if (_fightFlash > 0) _fightFlash -= dt;
            if (_bannerTime > 0) _bannerTime -= dt;
            for (int i = _killFeedTime.Count - 1; i >= 0; i--) { _killFeedTime[i] -= dt; if (_killFeedTime[i] <= 0) { _killFeedTime.RemoveAt(i); _killFeed.RemoveAt(i); } }
            _arena.Enforce(_meF);
            if (LocalNpcMatch)
            {
                _arena.Update(dt);
                foreach (var h in _arena.Hits) { OnHit(h); KillFeed(h); }
                foreach (var f in _arena.Swings)
                {
                    bool heavy = f.Combat.LastAttack == AttackKind.Charged || f.Combat.LastAttack == AttackKind.PeckFinisher;
                    Engine.Audio.PlayAt(heavy ? "sfx/attack_whoosh_heavy" : "sfx/attack_whoosh", f.Body.Position, AudioBus.Effects, 0.75f, Rand(0.92f, 1.08f), 3f, 50f);
                }
                foreach (var f in _arena.Dodges) Engine.Audio.PlayAt("sfx/dodge", f.Body.Position, AudioBus.Effects, 0.6f, 1f, 3f, 40f);
                foreach (var f in _arena.AbilityUses)
                {
                    // NPC abilities: the same sound and burst the player's ability makes
                    var d = f.Body.Ability.Def; var p = f.Body.Position + Vector3.UnitY * 0.3f; var parts = Engine.Renderer.Particles;
                    if (!string.IsNullOrEmpty(d.Sound)) Engine.Audio.PlayAt(d.Sound, f.Body.Position, AudioBus.Effects, 0.9f, 1f, 4f, 70f);
                    switch (d.Kind)
                    {
                        case AbilityKind.EchoCall: parts.Burst(ParticlePreset.EchoWave, p, Vector3.UnitY, 0, null); break;
                        case AbilityKind.QuickDash: case AbilityKind.PowerSprint: parts.Burst(ParticlePreset.SpeedLines, p, f.Body.Forward, 0, null); break;
                        case AbilityKind.SkyDive: case AbilityKind.StoopStrike: parts.Burst(ParticlePreset.DiveTrail, p, -Vector3.UnitY, 0, null); break;
                        case AbilityKind.ShadowFlight: case AbilityKind.SilentSwoop: parts.Burst(ParticlePreset.ShadowSmoke, p, Vector3.UnitY, 0, null); break;
                        case AbilityKind.AirBrake: parts.Burst(ParticlePreset.BrakeBurst, p, f.Body.Forward, 0, null); break;
                        case AbilityKind.BellySlide: parts.Burst(ParticlePreset.SnowPuff, f.Body.Position, -f.Body.Forward, 0, null); break;
                        case AbilityKind.BeakBash: parts.Burst(ParticlePreset.Feathers, p, f.Body.Forward, 4, null); break;
                    }
                }
                foreach (var f in _arena.Fighters)
                    if (f.IsBot && f.Alive && (f.Body.Diving || f.Body.Sliding || f.Body.Ability.IsActive && (f.Body.Ability.Def.Kind == AbilityKind.ShadowFlight || f.Body.Ability.Def.Kind == AbilityKind.SilentSwoop)) && _frame % 4 == 0)
                        Engine.Renderer.Particles.Burst(f.Body.Diving ? ParticlePreset.DiveTrail : f.Body.Sliding ? ParticlePreset.SnowPuff : ParticlePreset.ShadowSmoke, f.Body.Position + Vector3.UnitY * 0.2f, -f.Body.Velocity * 0.2f, 2, null);
                foreach (var f in _arena.Fighters)
                {
                    if (!f.IsBot) continue;
                    BirdAnimator an;
                    if (!_fighterAnims.TryGetValue(f.Id, out an)) { an = new BirdAnimator(_fighterVis[f.Species.Id].Model); _fighterAnims[f.Id] = an; }
                    an.Update(dt, FighterAnim(f));
                }
            }
            else UpdateNetMatch();
            MatchEvents();
        }

        void KillFeed(HitResult h)
        {
            if (!h.KnockedOut) return;
            string a = FighterName(h.AttackerId), b = FighterName(h.TargetId);
            _killFeed.Add(a + "  ✖  " + b);
            _killFeedTime.Add(6f);
            if (_killFeed.Count > 5) { _killFeed.RemoveAt(0); _killFeedTime.RemoveAt(0); }
        }

        string FighterName(int id)
        {
            if (id == LocalId) return GameApp.Instance.PlayerName;
            if (LocalNpcMatch) { var f = _arena.Get(id); return f != null ? f.Name : "?"; }
            var rp = FindRemote(id);
            return rp != null ? rp.Info.Name : "?";
        }

        /// <summary>Multiplayer: copy the host's match state; a new round revives and places this player.</summary>
        void UpdateNetMatch()
        {
            NetMatchInfo info = null;
            if (_server != null) info = _server.LastMatchInfo;
            else if (_client != null && _client.Match != null) info = _client.Match;
            if (info == null) return;
            if (_netInfo != info)
            {
                _netInfo = info;
                _netMatch.CopyFrom(info.Mode, info.Phase, info.Round, info.Score0, info.Score1, info.PhaseTime, info.RoundWinner, info.MatchWinner, info.Serial, info.Reason);
                if (Vector3.DistanceSquared(_arena.Center, info.ArenaCenter) > 0.01f && info.ArenaRadius > 0)
                {
                    _arena.Center = info.ArenaCenter; _arena.Radius = info.ArenaRadius; _arena.Ceiling = info.ArenaCeiling;
                }
            }
            else _netMatch.PhaseTime = Math.Max(0f, _netMatch.PhaseTime - Engine.DeltaTime);
            NetRosterEntry me;
            if (info.Phase != MatchPhase.Waiting && info.Serial != _seenSerial && info.TryGet(LocalId, out me) && me.InRound
                && (info.Phase == MatchPhase.Countdown || info.Phase == MatchPhase.Fight))
            {
                ReviveForRound(me.Spawn, me.Yaw);
                _playedThisMatch = true;
            }
            if (info.Phase == MatchPhase.Waiting) { _matchFinished = false; _playedThisMatch = false; }
        }

        void ReviveForRound(Vector3 spawn, float yaw)
        {
            var st = _player.Stats;
            st.ResetForRespawn();
            st.MaxHp = _species.MaxHp * ArenaMatch.HpScale; st.Hp = st.MaxHp; st.Hunger = 100f; st.Thirst = 100f; st.Warmth = 80f;
            _player.Teleport(spawn, yaw);
            _player.Ability.ResetCooldown();
            _combat.Reset();
            _tpc.Yaw = yaw;
            _tpc.Snap();
            if (_overlay == Overlay.Dead) _overlay = Overlay.None;
        }

        /// <summary>Banners, sounds and the end of the match, from phase changes (the same for local and multiplayer matches).</summary>
        void MatchEvents()
        {
            var m = MatchSt;
            if (m.RoundSerial != _seenSerial && (m.Phase == MatchPhase.Countdown || m.Phase == MatchPhase.Fight))
            {
                _seenSerial = m.RoundSerial;
                if (LocalNpcMatch) { _tpc.Yaw = _player.Yaw; _tpc.Snap(); }
                Banner(Localization.Format("match.round", m.Round), m.Score[0] + " : " + m.Score[1], new Vector4(1f, 0.92f, 0.6f, 1), 2.5f);
                Engine.Audio.PlayUI("ui/open");
            }
            if (m.Phase == MatchPhase.Fight && _seenPhase == MatchPhase.Countdown)
            {
                _fightFlash = 1.2f;
                Engine.Audio.Play("sfx/hit_heavy", AudioBus.UI, 0.6f, 0.8f);
            }
            if (m.Phase == MatchPhase.RoundEnd && _seenRoundEnd != m.RoundSerial)
            {
                _seenRoundEnd = m.RoundSerial;
                int my = MyTeam;
                string title = m.RoundWinner < 0 ? T("match.round_draw") : m.RoundWinner == my ? T("match.round_won") : T("match.round_lost");
                string sub = T("match.reason_" + (string.IsNullOrEmpty(m.RoundEndReason) ? "ko" : m.RoundEndReason));
                Banner(title, sub, m.RoundWinner < 0 ? new Vector4(0.85f, 0.85f, 0.9f, 1) : m.RoundWinner == my ? new Vector4(0.5f, 1f, 0.55f, 1) : new Vector4(1f, 0.45f, 0.4f, 1), MatchState.RoundEndTime);
                Engine.Audio.PlayUI(m.RoundWinner == my ? "ui/purchase" : "ui/error");
                if (LocalNpcMatch && _mode == MatchMode.Duel)
                {
                    // the duel NPC adapts: it sharpens up after losing a round and eases off after winning one
                    foreach (var f in _arena.Fighters)
                        if (f.IsBot)
                        {
                            f.Brain.Skill = MathX.Clamp(f.Brain.Skill + (m.RoundWinner == 0 ? 0.07f : m.RoundWinner == 1 ? -0.05f : 0f), 0.08f, 1f);
                            f.DamageMul = ArenaBrain.DamageMulFor(f.Brain.Skill);
                        }
                }
            }
            if (m.Phase == MatchPhase.MatchEnd && !_matchFinished)
            {
                _matchFinished = true;
                if (_playedThisMatch) FinishMatch(m.MatchWinner == MyTeam, false);
            }
            _seenPhase = m.Phase;
        }

        void Banner(string title, string sub, Vector4 color, float time)
        {
            _banner = title; _bannerSub = sub; _bannerColor = color; _bannerTime = time;
        }

        /// <summary>Applies the Elo change of a finished (or abandoned) match and opens the result screen.</summary>
        void FinishMatch(bool won, bool abandoned)
        {
            var p = Profile;
            _eloBefore = p.Elo;
            _eloDelta = EloRules.Roll(_mode, LocalNpcMatch && _mode == MatchMode.Duel, won, _eloRng);
            p.Elo = EloRules.Apply(p.Elo, _eloDelta);
            _eloDelta = p.Elo - _eloBefore;
            _eloAfter = p.Elo;
            p.BestElo = Math.Max(p.BestElo, p.Elo);
            p.LastEloChange = _eloDelta;
            if (_mode == MatchMode.Duel) { if (won) p.DuelWins++; else p.DuelLosses++; }
            else { if (won) p.RankedWins++; else p.RankedLosses++; }
            if (won) _ach.Add("matches_won", 1);
            if (won && _mode == MatchMode.Duel) _ach.Add("duels_won", 1);
            _diamondReward = won ? BirdEconomy.RollWinDiamonds(_eloRng) : 0;
            p.Diamonds += _diamondReward;
            _ach.Max("best_elo", p.BestElo);
            GameApp.Instance.SaveProfile();
            _matchWon = won;
            _resultTime = 0f;
            Log.Info("Match: " + (won ? "won" : "lost") + (abandoned ? " (left)" : "") + ", Elo " + _eloBefore + " -> " + _eloAfter + " (" + (_eloDelta >= 0 ? "+" : "") + _eloDelta + "), rank " + RankTable.For(_eloAfter).Id);
            if (!abandoned)
            {
                CloseOverlay();
                _overlay = Overlay.MatchResult;
                Engine.Audio.PlayUI(won ? "ui/purchase" : "ui/player_leave");
            }
        }

        /// <summary>Pause menu → leave. Leaving a running match counts as a loss.</summary>
        void LeaveMatch()
        {
            if (InMatch && !_matchFinished && MatchSt.Running && MeInRound) { _matchFinished = true; FinishMatch(false, true); }
            if (Multiplayer) { ShutdownNet(); GameApp.Go("servers"); }
            else GameApp.Go("ranked");
        }

        /// <summary>Who the camera follows while this player is knocked out: the nearest teammate still standing.</summary>
        bool SpectateTarget(out Vector3 pos, out float yaw, out bool air)
        {
            pos = _player.Position; yaw = _player.Yaw; air = false;
            if (!InMatch || !_player.Stats.IsDead) return false;
            float best = float.MaxValue; bool found = false;
            if (LocalNpcMatch)
            {
                foreach (var f in _arena.Fighters)
                    if (f.IsBot && f.Team == 0 && f.Alive)
                    {
                        float d = Vector3.DistanceSquared(f.Body.Position, _player.Position);
                        if (d < best) { best = d; pos = f.Body.Position; yaw = f.Body.Yaw; air = f.Body.Airborne; found = true; }
                    }
                return found;
            }
            double now = NetNow;
            foreach (var rp in RemotePlayers())
            {
                if (TeamOfId(rp.Info.Id) != MyTeam) continue;
                var s = rp.Sample(now);
                if (s.Hp <= 0 || s.Has(NetPlayerFlags.KnockedOut)) continue;
                float d = Vector3.DistanceSquared(s.Position, _player.Position);
                if (d < best) { best = d; pos = s.Position; yaw = s.Yaw; air = s.Has(NetPlayerFlags.Airborne); found = true; }
            }
            return found;
        }

        BirdAnimParams FighterAnim(Fighter f)
        {
            var b = f.Body;
            var a = new BirdAnimParams { FlapRate = 1f, Bank = b.Bank, Pitch = b.BodyPitch };
            float hs = b.HorizontalSpeed;
            if (b.Airborne)
            {
                a.Speed = b.AirSpeed;
                a.Mode = b.Hovering ? BirdLocomotion.Hover : b.Flapping ? BirdLocomotion.Fly : BirdLocomotion.Glide;
                if (b.Boosting) a.FlapRate = 1.5f;
            }
            else
            {
                a.Speed = hs;
                if (b.State == MoveState.Swim) a.Mode = BirdLocomotion.Swim;
                else if (b.Flapping) { a.Mode = BirdLocomotion.Fly; a.FlapRate = 1.3f; }
                else if (hs < 0.15f) a.Mode = BirdLocomotion.Idle;
                else a.Mode = hs <= f.Species.WalkSpeed * 1.15f ? BirdLocomotion.Walk : BirdLocomotion.Run;
            }
            ApplyCombatAnim(ref a, f.Combat.Stunned, !f.Alive, f.Combat.Charge01, f.AttackAnim, false, f.Combat.Dodging || b.RollProgress > 0, f.DodgeDir, f.HurtFlash > 0.15f);
            return a;
        }

        // ================= render =================
        void DrawFighters(SceneRenderer r)
        {
            if (!InMatch) return;
            if (LocalNpcMatch)
            {
                foreach (var f in _arena.Fighters)
                {
                    DrawTeamRing(r, f.Body.Position, f.Species.Radius, f.Team, f.Alive);
                    if (!f.IsBot) continue;
                    BirdAnimator an;
                    if (!_fighterAnims.TryGetValue(f.Id, out an)) continue;
                    if (!_cam.SphereVisible(f.Body.Position, 2f)) continue;
                    var vis = _fighterVis[f.Species.Id];
                    BirdLevel level;
                    if (!_fighterLevels.TryGetValue(f.Id, out level)) level = BirdLevel.Mid;
                    float d = Vector3.Distance(f.Body.Position, _cam.Position);
                    level = _birdLod.Choose(vis.Size, d, vis.Triangles, vis.HasMid, -1, level);
                    _fighterLevels[f.Id] = level;
                    vis.Draw(r, BirdVisual.World(f.Body.Position, f.Body.Yaw, f.Alive ? f.Body.BodyPitch : 0f, f.Alive ? f.Body.Bank : 0f), an, false, level, StandIn(vis, d, level, an));
                }
                return;
            }
            if (_netInfo == null || _netInfo.Phase == MatchPhase.Waiting) return;
            DrawTeamRing(r, _player.Position, _species.Radius, MyTeam, !_player.Stats.IsDead);
            double now = NetNow;
            foreach (var rp in RemotePlayers())
            {
                int t = TeamOfId(rp.Info.Id);
                if (t < 0) continue;
                var s = rp.Sample(now);
                DrawTeamRing(r, s.Position, BirdSpecies.Get(rp.Info.Bird).Radius, t, s.Hp > 0);
            }
        }

        void DrawTeamRing(SceneRenderer r, Vector3 p, float radius, int team, bool alive)
        {
            if (_teamRingMats == null || team < 0 || team > 1 || !alive) return;
            float g = _valley.GetGroundHeight(p.X, p.Z);
            if (p.Y - g > 6f) return; // high in the air: no ground ring
            float sc = Math.Max(0.75f, radius * 2f + 0.3f);
            r.Draw(_ringMesh, _teamRingMats[team], Matrix4x4.CreateScale(sc) * Matrix4x4.CreateTranslation(new Vector3(p.X, g + 0.04f, p.Z)));
        }

        void DisposeMatch()
        {
            foreach (var v in _fighterVis.Values) v.Dispose();
            _fighterVis.Clear();
        }

        Texture2D RankTexture(RankInfo rank)
        {
            Texture2D t;
            if (!_rankTex.TryGetValue(rank.Id, out t)) { t = Tex.Ui(Engine.Assets, "textures/ui/ranks/" + rank.Id + ".png"); _rankTex[rank.Id] = t; }
            return t;
        }

        public static string RankName(RankInfo r) { return Localization.T(r.FamilyKey) + RankTable.TierSuffix(r); }

        // ================= HUD =================
        void DrawMatchHud(UIRenderer ui, float s, float W, float H)
        {
            var m = MatchSt;
            int my = MyTeam;
            // ---- scoreboard (top centre) ----
            var sb = RectF.Centered(new Vector2(W / 2, 46 * s), 420 * s, 64 * s);
            ui.FillRoundedRect(sb, 14 * s, new Vector4(0.02f, 0.05f, 0.12f, 0.78f));
            ui.StrokeRoundedRect(sb, 14 * s, new Vector4(1f, 1f, 1f, 0.18f));
            var lc = TeamColors[0]; var rc = TeamColors[1];
            ui.FillRoundedRect(new RectF(sb.X, sb.Y, 110 * s, sb.H), 14 * s, new Vector4(lc.X, lc.Y, lc.Z, 0.35f));
            ui.FillRoundedRect(new RectF(sb.Right - 110 * s, sb.Y, 110 * s, sb.H), 14 * s, new Vector4(rc.X, rc.Y, rc.Z, 0.35f));
            ui.DrawTextShadow(m.Score[0].ToString(), new Vector2(sb.X + 55 * s, sb.Y + 8 * s), 40 * s, Vector4.One, TextAlign.Center, true, 2 * s);
            ui.DrawTextShadow(m.Score[1].ToString(), new Vector2(sb.Right - 55 * s, sb.Y + 8 * s), 40 * s, Vector4.One, TextAlign.Center, true, 2 * s);
            ui.DrawText(T(my == 0 ? "match.you_blue" : "match.blue"), new Vector2(sb.X + 55 * s, sb.Bottom + 4 * s), 12 * s, lc, TextAlign.Center, true);
            ui.DrawText(T(my == 1 ? "match.you_red" : "match.red"), new Vector2(sb.Right - 55 * s, sb.Bottom + 4 * s), 12 * s, rc, TextAlign.Center, true);
            string mid = m.Phase == MatchPhase.Waiting ? T("match.waiting") : Localization.Format("match.round", Math.Max(1, m.Round));
            ui.DrawTextShadow(mid, new Vector2(W / 2, sb.Y + 6 * s), 16 * s, new Vector4(1f, 0.92f, 0.65f, 1), TextAlign.Center, true, 1.5f * s);
            string timer = m.Phase == MatchPhase.Fight ? Clock(m.PhaseTime) : m.Phase == MatchPhase.Countdown ? Clock(m.PhaseTime) : "";
            if (timer != "") ui.DrawTextShadow(timer, new Vector2(W / 2, sb.Y + 28 * s), 22 * s, m.Phase == MatchPhase.Fight && m.PhaseTime < 20f ? new Vector4(1f, 0.5f, 0.4f, 1) : Vector4.One, TextAlign.Center, true, 1.5f * s);
            // round pips: first to 3
            for (int t = 0; t < 2; t++)
                for (int i = 0; i < MatchState.RoundsToWin; i++)
                {
                    float x = t == 0 ? sb.X + 118 * s + i * 16 * s : sb.Right - 118 * s - i * 16 * s - 12 * s;
                    var pr = new RectF(x, sb.Bottom - 18 * s, 12 * s, 12 * s);
                    bool won = m.Score[t] > i;
                    ui.FillRoundedRect(pr, 6 * s, won ? new Vector4(1f, 0.82f, 0.3f, 1) : new Vector4(0, 0, 0, 0.5f));
                    ui.StrokeRoundedRect(pr, 6 * s, new Vector4(1, 1, 1, 0.5f));
                }
            // alive markers per team
            DrawTeamMarkers(ui, s, sb);

            // ---- kill feed (top right, below the info line) ----
            float ky = 120 * s;
            for (int i = 0; i < _killFeed.Count; i++)
            {
                float a = MathX.Clamp01(_killFeedTime[i]);
                ui.DrawTextShadow(_killFeed[i], new Vector2(W - 16 * s, ky), 14 * s, new Vector4(1f, 0.9f, 0.8f, a), TextAlign.Right, true, 1f);
                ky += 20 * s;
            }

            // ---- banners ----
            if (m.Phase == MatchPhase.Countdown)
            {
                int c = (int)Math.Ceiling(Math.Max(0.01f, m.PhaseTime));
                float frac = m.PhaseTime - (float)Math.Floor(m.PhaseTime);
                ui.DrawTextShadow(c.ToString(), new Vector2(W / 2, H * 0.36f), (90 + 40 * frac) * s, new Vector4(1f, 0.95f, 0.75f, 0.4f + 0.6f * frac), TextAlign.Center, true, 3 * s);
            }
            if (_fightFlash > 0)
            {
                float a = MathX.Clamp01(_fightFlash);
                ui.DrawTextShadow(T("match.fight"), new Vector2(W / 2, H * 0.36f), 84 * s * (1.3f - 0.3f * a), new Vector4(1f, 0.6f, 0.25f, a), TextAlign.Center, true, 3 * s);
            }
            if (_bannerTime > 0 && _banner != null && m.Phase != MatchPhase.Countdown)
            {
                float a = MathX.Clamp01(_bannerTime * 1.5f);
                ui.DrawTextShadow(_banner, new Vector2(W / 2, H * 0.24f), 46 * s, new Vector4(_bannerColor.X, _bannerColor.Y, _bannerColor.Z, a), TextAlign.Center, true, 3 * s);
                if (!string.IsNullOrEmpty(_bannerSub)) ui.DrawTextShadow(_bannerSub, new Vector2(W / 2, H * 0.24f + 58 * s), 20 * s, new Vector4(1, 1, 1, a), TextAlign.Center, false, 2 * s);
            }
            else if (m.Phase == MatchPhase.Countdown && _banner != null)
                ui.DrawTextShadow(_banner, new Vector2(W / 2, H * 0.24f), 40 * s, new Vector4(1f, 0.92f, 0.6f, 1), TextAlign.Center, true, 3 * s);

            // ---- my state ----
            float blink = 0.6f + 0.4f * (float)Math.Sin(_time * 5);
            if (_player.Stats.IsDead && m.Running)
                ui.DrawTextShadow(T("match.knocked_out_spectating"), new Vector2(W / 2, H * 0.68f), 20 * s, new Vector4(1f, 0.75f, 0.7f, 1), TextAlign.Center, true, 2 * s);
            else if (_arena != null && _arena.Outside(_player.Position, 4f))
                ui.DrawTextShadow(T("match.return_to_arena"), new Vector2(W / 2, H * 0.68f), 20 * s, new Vector4(1f, 0.55f, 0.35f, blink), TextAlign.Center, true, 2 * s);
            if (!LocalNpcMatch && m.Phase == MatchPhase.Waiting)
            {
                string w = _server != null
                    ? (_server.CanStartMatch ? T("match.host_start_hint") : Localization.Format("match.need_players", _server.TeamCount(0), _server.TeamCount(1)))
                    : T("match.waiting_host");
                var sz = ui.MeasureText(w, 18 * s, true);
                var wr = RectF.Centered(new Vector2(W / 2, H * 0.74f), sz.X + 40 * s, 42 * s);
                ui.FillRoundedRect(wr, 21 * s, new Vector4(0.02f, 0.08f, 0.18f, 0.85f));
                ui.StrokeRoundedRect(wr, 21 * s, new Vector4(1f, 0.85f, 0.35f, 0.8f));
                ui.DrawTextShadow(w, new Vector2(W / 2, wr.Y + 10 * s), 18 * s, Vector4.One, TextAlign.Center, true, 1.5f * s);
            }
            if (!LocalNpcMatch && m.Running && !MeInRound)
                ui.DrawTextShadow(T("match.next_round"), new Vector2(W / 2, H * 0.62f), 18 * s, new Vector4(0.8f, 0.9f, 1f, 1), TextAlign.Center, true, 1.5f * s);
        }

        static string Clock(float t)
        {
            int sec = (int)Math.Ceiling(Math.Max(0f, t));
            return (sec / 60) + ":" + (sec % 60).ToString("00");
        }

        void DrawTeamMarkers(UIRenderer ui, float s, RectF sb)
        {
            var alive = new List<bool>[] { new List<bool>(), new List<bool>() };
            if (LocalNpcMatch) foreach (var f in _arena.Fighters) alive[f.Team].Add(f.Alive);
            else if (_netInfo != null)
            {
                double now = NetNow;
                foreach (var e in _netInfo.Roster)
                {
                    if (!e.InRound && _netInfo.Phase != MatchPhase.Waiting) continue;
                    bool up;
                    if (e.Id == LocalId) up = !_player.Stats.IsDead;
                    else { var rp = FindRemote(e.Id); up = rp != null && rp.HasState && rp.Latest.Hp > 0 && !rp.Latest.Has(NetPlayerFlags.KnockedOut); }
                    alive[e.Team].Add(up);
                }
            }
            for (int t = 0; t < 2; t++)
                for (int i = 0; i < alive[t].Count; i++)
                {
                    float x = t == 0 ? sb.X - 16 * s - i * 14 * s - 10 * s : sb.Right + 16 * s + i * 14 * s;
                    var r = new RectF(x, sb.Center.Y - 9 * s, 10 * s, 18 * s);
                    var c = TeamColors[t];
                    ui.FillRoundedRect(r, 3 * s, alive[t][i] ? c : new Vector4(0.2f, 0.2f, 0.22f, 0.8f));
                }
        }

        /// <summary>Name tags + health bars above NPC fighters (teammates blue, enemies red).</summary>
        void DrawFighterTags(UIRenderer ui, float s, float W, float H)
        {
            if (!LocalNpcMatch) return;
            foreach (var f in _arena.Fighters)
            {
                if (!f.IsBot) continue;
                float d = Vector3.Distance(f.Body.Position, _cam.Position);
                if (d > 90f) continue;
                Vector2 sc;
                float h = _fighterVis.ContainsKey(f.Species.Id) ? _fighterVis[f.Species.Id].Model.Height : 0.4f;
                if (!Project(f.Body.Position + Vector3.UnitY * (h + 0.45f), W, H, out sc)) continue;
                float a = 1f - MathX.Clamp01((d - 60f) / 30f);
                var c = TeamColors[f.Team];
                var size = ui.MeasureText(f.Name, 13 * s, true);
                var r = RectF.Centered(sc, size.X + 14 * s, 20 * s);
                ui.FillRoundedRect(r, 7 * s, new Vector4(c.X * 0.25f, c.Y * 0.25f, c.Z * 0.3f, 0.7f * a));
                ui.DrawText(f.Name, new Vector2(sc.X, r.Y + 3 * s), 13 * s, new Vector4(1f, 1f, 1f, a), TextAlign.Center, true);
                if (!f.Alive) { ui.DrawTextShadow(T("hud.knocked_out"), new Vector2(sc.X, r.Bottom + 2 * s), 12 * s, new Vector4(0.8f, 0.8f, 0.8f, a), TextAlign.Center, true, 1f); continue; }
                var hb = new RectF(r.X + 3 * s, r.Bottom + 3 * s, Math.Max(40 * s, r.W - 6 * s), 6 * s);
                ui.FillRect(hb, new Vector4(0, 0, 0, 0.55f * a));
                ui.FillRect(new RectF(hb.X, hb.Y, hb.W * f.Hp01, hb.H), new Vector4(c.X, c.Y, c.Z, a));
                if (f.Combat.Stunned) ui.DrawTextShadow("★ ★", new Vector2(sc.X, r.Y - 16 * s), 13 * s, new Vector4(1f, 0.9f, 0.3f, a), TextAlign.Center, true, 1f);
            }
        }

        /// <summary>Compact HP + stamina panel (no hunger / thirst / cold in a match).</summary>
        void DrawMatchStats(UIRenderer ui, float s, float W, float H)
        {
            var st = _player.Stats;
            var panel = new RectF(16 * s, H - 118 * s, 300 * s, 102 * s);
            ui.FillRoundedRect(panel, 10 * s, new Vector4(0.02f, 0.06f, 0.14f, 0.55f));
            var tc = TeamColors[MyTeam];
            ui.StrokeRoundedRect(panel, 10 * s, new Vector4(tc.X, tc.Y, tc.Z, 0.6f));
            float y = panel.Y + 10 * s;
            StatRow(ui, s, panel.X + 10 * s, ref y, -1, st.Hp / st.MaxHp, new Vector4(0.9f, 0.2f, 0.22f, 1), T("stat.hp"), ((int)Math.Ceiling(st.Hp)) + "/" + (int)st.MaxHp, st.Hp < st.MaxHp * 0.25f);
            StatRow(ui, s, panel.X + 10 * s, ref y, (int)ResourceKind.Feathers, st.Stamina / st.MaxStamina, _player.Exhausted ? new Vector4(0.6f, 0.6f, 0.6f, 1) : new Vector4(0.55f, 0.9f, 0.3f, 1), T("stat.stamina"), _player.Exhausted ? T("hud.tired") : ((int)st.Stamina).ToString(), _player.Exhausted);
            var rank = RankTable.For(Profile.Elo);
            var tex = RankTexture(rank);
            var er = new RectF(panel.X, panel.Y - 34 * s, 300 * s, 30 * s);
            if (tex != null) ui.DrawTexture(tex, new RectF(er.X, er.Y - 2 * s, 32 * s, 32 * s), Vector4.One);
            ui.DrawTextShadow(RankName(rank) + "  •  " + Profile.Elo + " " + T("rank.elo"), new Vector2(er.X + 38 * s, er.Y + 6 * s), 15 * s, new Vector4(rank.R, rank.G, rank.B, 1), TextAlign.Left, true, 1.5f * s);
        }

        // ================= result screen =================
        void DrawMatchResult(UIRenderer ui, float s, float W, float H, float dt)
        {
            _resultTime += dt;
            float a = MathX.Clamp01(_resultTime / 0.6f);
            ui.FillRectGradient(new RectF(0, 0, W, H), new Vector4(0.01f, 0.03f, 0.08f, 0.55f * a), new Vector4(0, 0, 0, 0.85f * a));
            var m = MatchSt;
            var col = _matchWon ? new Vector4(1f, 0.85f, 0.35f, a) : new Vector4(1f, 0.45f, 0.4f, a);
            ui.DrawTextShadow(T(_matchWon ? "match.victory" : "match.defeat"), new Vector2(W / 2, H * 0.1f), 64 * s, col, TextAlign.Center, true, 3 * s);
            ui.DrawTextShadow(T(_mode == MatchMode.Duel ? "mode.duel" : "mode.ranked5v5") + "   " + m.Score[0] + " : " + m.Score[1], new Vector2(W / 2, H * 0.1f + 78 * s), 22 * s, new Vector4(1, 1, 1, a), TextAlign.Center, true, 2 * s);

            var panel = RectF.Centered(new Vector2(W / 2, H * 0.52f), 640 * s, 300 * s);
            ui.FillRoundedRect(panel, 16 * s, new Vector4(0.03f, 0.07f, 0.16f, 0.92f * a));
            ui.StrokeRoundedRect(panel, 16 * s, new Vector4(col.X, col.Y, col.Z, 0.7f * a));
            // count-up of the Elo change
            float t = MathX.Clamp01((_resultTime - 0.5f) / 1.4f);
            int shown = (int)Math.Round(_eloBefore + (_eloAfter - _eloBefore) * MathX.SmoothStep(0f, 1f, t));
            var rank = RankTable.For(shown);
            var before = RankTable.For(_eloBefore);
            var tex = RankTexture(rank);
            var er = new RectF(panel.X + 36 * s, panel.Y + 40 * s, 170 * s, 170 * s);
            if (tex != null) ui.DrawTexture(tex, er, new Vector4(1, 1, 1, a));
            else ui.FillRoundedRect(er, 85 * s, new Vector4(rank.R, rank.G, rank.B, 0.6f * a));
            float x = er.Right + 30 * s, y = panel.Y + 40 * s;
            ui.DrawTextShadow(RankName(rank), new Vector2(x, y), 32 * s, new Vector4(rank.R, rank.G, rank.B, a), TextAlign.Left, true, 2 * s);
            y += 46 * s;
            ui.DrawTextShadow(shown + " " + T("rank.elo"), new Vector2(x, y), 26 * s, new Vector4(1, 1, 1, a), TextAlign.Left, true, 2 * s);
            string delta = (_eloDelta >= 0 ? "+" : "") + _eloDelta;
            ui.DrawTextShadow(delta, new Vector2(panel.Right - 36 * s, y), 30 * s, _eloDelta >= 0 ? new Vector4(0.45f, 1f, 0.5f, a) : new Vector4(1f, 0.45f, 0.4f, a), TextAlign.Right, true, 2 * s);
            y += 44 * s;
            // progress to the next rank
            var bar = new RectF(x, y, panel.Right - 36 * s - x, 12 * s);
            ui.FillRoundedRect(bar, 6 * s, new Vector4(0, 0, 0, 0.5f * a));
            ui.FillRoundedRect(new RectF(bar.X, bar.Y, Math.Max(bar.H, bar.W * RankTable.Progress(shown)), bar.H), 6 * s, new Vector4(rank.R, rank.G, rank.B, a));
            y += 20 * s;
            string next = rank.MaxElo == int.MaxValue ? T("rank.top") : Localization.Format("rank.to_next", rank.MaxElo - shown, RankName(RankTable.All[rank.Index + 1]));
            ui.DrawText(next, new Vector2(x, y), 14 * s, new Vector4(0.8f, 0.88f, 1f, a), TextAlign.Left, false);
            y += 30 * s;
            if (t >= 1f && rank.Index != before.Index)
                ui.DrawTextShadow(T(rank.Index > before.Index ? "rank.up" : "rank.down"), new Vector2(x, y), 22 * s,
                    rank.Index > before.Index ? new Vector4(1f, 0.85f, 0.3f, 0.6f + 0.4f * (float)Math.Sin(_time * 6)) : new Vector4(1f, 0.55f, 0.5f, 1), TextAlign.Left, true, 2 * s);
            int kos = LocalNpcMatch ? _meF.Knockouts : _knockouts;
            ui.DrawText(Localization.Format("match.your_kos", kos), new Vector2(panel.X + 36 * s, panel.Bottom - 40 * s), 15 * s, new Vector4(0.85f, 0.9f, 1f, a), TextAlign.Left, false);
            if (_diamondReward > 0)
                ui.DrawTextShadow(Localization.Format("match.diamonds_won", _diamondReward), new Vector2(panel.Right - 30 * s, panel.Bottom - 44 * s), 20 * s, new Vector4(0.55f, 0.9f, 1f, a), TextAlign.Right, true, 1.5f * s);

            if (_resultTime < 1f) return;
            float by = panel.Bottom + 30 * s;
            if (LocalNpcMatch)
            {
                if (_gui.Button(new RectF(W / 2 - 330 * s, by, 320 * s, 60 * s), T("match.play_again"), ButtonStyle.Green, true, 22)) GameApp.Go("game");
                if (_gui.Button(new RectF(W / 2 + 10 * s, by, 320 * s, 60 * s), T("match.to_ranked"), ButtonStyle.Grey, true, 20)) GameApp.Go("ranked");
            }
            else
            {
                if (_gui.Button(new RectF(W / 2 - 330 * s, by, 320 * s, 60 * s), T("match.back_to_lobby"), ButtonStyle.Green, true, 20)) CloseOverlay();
                if (_gui.Button(new RectF(W / 2 + 10 * s, by, 320 * s, 60 * s), T("match.leave_server"), ButtonStyle.Grey, true, 20)) { ShutdownNet(); GameApp.Go("servers"); }
            }
        }
    }
}
