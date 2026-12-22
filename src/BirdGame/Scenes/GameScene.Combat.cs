using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Audio;
using BirdEngine.Graphics;
using BirdEngine.Input;
using BirdEngine.MathUtil;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Gameplay;
using BirdGame.Net;

namespace BirdGame.Scenes
{
    /// <summary>
    /// Bird Attack System on the gameplay side: LMB attack / hold to charge, RMB dodge, combos, dive bonus, knockback, stun,
    /// crits, i-frames, ability strikes (Stoop Strike, Silent Swoop, Belly Slide, Beak Bash), hit feedback (particles, sounds,
    /// camera shake, damage numbers), NPC health bars and the combat HUD. In multiplayer every attack is resolved by the host.
    /// </summary>
    public sealed partial class GameScene
    {
        PlayerCombat _combat;
        readonly List<CombatTarget> _targets = new List<CombatTarget>();
        readonly List<HitResult> _hitBuf = new List<HitResult>();
        readonly List<DamageNumber> _dmgNumbers = new List<DamageNumber>();
        readonly Rng _combatRng = new Rng(Environment.TickCount);
        float _shake, _hurtFlash, _slideHitTimer, _stoopCheck;
        byte _attackSeq;
        /// <summary>Set by Silent Swoop: the next attack is a guaranteed critical hit.</summary>
        bool _swoopCrit;
        int _knockouts;
        float _attackAnim;
        float _dodgeDir = 1f;
        // automation
        float _autoHoldUntil = -1f;
        bool _autoPress, _autoDodge, _autoHeld;

        int LocalId { get { return _client != null ? _client.LocalId : 0; } }

        void InitCombat()
        {
            _combat = new PlayerCombat(_species.Combat);
            _combat.GrantIFrames(3f); // spawn protection
            var a = Args;
            if (a.Has("attack")) Timed(a.GetFloat("attack", 1f), () => _autoPress = true);
            if (a.Has("attackcharge")) Timed(a.GetFloat("attackcharge", 1f), () => { _autoPress = true; _autoHoldUntil = _time + 1.3f; });
            if (a.Has("dodge")) Timed(a.GetFloat("dodge", 1f), () => _autoDodge = true);
            if (a.Has("attackrepeat"))
            {
                // --set attackrepeat=N: one attack every N seconds (combat soak test)
                float every = Math.Max(0.3f, a.GetFloat("attackrepeat", 1f));
                for (float t = 1.5f; t < 600f; t += every) Timed(t, () => _autoPress = true);
            }
            if (a.Has("hostile"))
            {
                // --set hostile=1: the nearest aggressive NPC attacks the player (combat screenshots)
                Timed(a.GetFloat("hostile", 0.5f), () =>
                {
                    if (_npcs == null || _client != null) return;
                    NpcBird best = null; float bd = float.MaxValue;
                    foreach (var b in _npcs.Birds)
                    {
                        if (!b.Def.IsAggressive && b.Def.Aggression != NpcAggression.Defensive) continue;
                        float d = Vector3.DistanceSquared(b.Position, _player.Position);
                        if (d < bd) { bd = d; best = b; }
                    }
                    if (best != null)
                    {
                        best.Position = _player.Position + _player.Forward * 6f + Vector3.UnitY * 3f;
                        _npcs.StartAttack(best, LocalId);
                    }
                });
            }
        }

        void Timed(float t, Action a) { _timed.Add(new KeyValuePair<float, Action>(t, a)); }

        /// <summary>Before the player update: turns input into attacks / dodges.</summary>
        void UpdateCombatInput(float dt, bool control, InputManager input)
        {
            var ci = new CombatInput
            {
                AttackDown = control && input.ActionDown("Attack"),
                AttackPressed = control && input.ActionPressed("Attack"),
                AttackReleased = control && input.ActionReleased("Attack"),
                DodgePressed = control && input.ActionPressed("Dodge"),
                Airborne = _player.Airborne,
                Speed = _player.Airborne ? _player.Velocity.Length() : _player.HorizontalSpeed,
                DiveSpeed = Math.Max(0f, -_player.Velocity.Y),
                Disabled = _player.Stats.IsDead,
            };
            // automation (--set attack=T / attackcharge=T / dodge=T)
            if (_autoPress) { ci.AttackPressed = true; ci.AttackDown = true; _autoPress = false; _autoHeld = true; }
            else if (_autoHeld)
            {
                bool hold = _time < _autoHoldUntil;
                ci.AttackDown = hold; ci.AttackReleased = !hold;
                if (!hold) _autoHeld = false;
            }
            if (_autoDodge) { ci.DodgePressed = true; _autoDodge = false; }

            AttackInfo atk;
            bool fired = _combat.Update(dt, ci, out atk);
            _player.Stunned = _combat.Stunned;
            var parts = Engine.Renderer.Particles;
            var p = _player.Position + Vector3.UnitY * _player.BodyHeight * 0.5f;
            foreach (var ev in _combat.Events)
            {
                switch (ev)
                {
                    case CombatEvent.Dodge:
                        {
                            var pin = input.MoveVector();
                            float cy = _tpc.Yaw;
                            var fwd = new Vector3((float)Math.Sin(cy), 0, (float)Math.Cos(cy));
                            var right = new Vector3(-(float)Math.Cos(cy), 0, (float)Math.Sin(cy));
                            _player.Dodge(fwd * pin.Y + right * pin.X, _species.Combat.DodgeSpeed);
                            _dodgeDir = pin.X > 0.1f ? 1f : pin.X < -0.1f ? -1f : -_dodgeDir;
                            Sfx("sfx/dodge", 0.8f, Rand(0.95f, 1.1f));
                            parts.Burst(ParticlePreset.DodgeTrail, p, -_player.Velocity, 0, null);
                            _ach.Add("dodges", 1);
                            break;
                        }
                    case CombatEvent.ChargeStart: Sfx("sfx/charge_up", 0.7f); break;
                    case CombatEvent.ChargeFull: parts.Burst(ParticlePreset.ChargeGlow, p, Vector3.UnitY, 0, null); break;
                    case CombatEvent.Stunned: Sfx("sfx/stun", 0.8f); parts.Burst(ParticlePreset.StunStars, p + Vector3.UnitY * 0.4f, Vector3.UnitY, 0, null); break;
                }
            }
            if (_combat.Charging && _frame % 6 == 0) parts.Burst(ParticlePreset.ChargeGlow, p, Vector3.UnitY, 2, null);
            if (fired) PerformAttack(atk);
        }

        /// <summary>After the player update: ability contact strikes (Stoop Strike, Belly Slide) and effect timers.</summary>
        void UpdateCombatPost(float dt)
        {
            if (_attackAnim > 0) _attackAnim -= dt;
            if (_hurtFlash > 0) _hurtFlash -= dt;
            _shake = Math.Max(0f, _shake - dt * 2.5f);
            for (int i = _dmgNumbers.Count - 1; i >= 0; i--)
            {
                var d = _dmgNumbers[i];
                d.Age += dt;
                d.Position += Vector3.UnitY * dt * 1.2f;
                if (d.Age > DamageNumber.Life) _dmgNumbers.RemoveAt(i);
            }
            var k = _species.Ability;
            bool active = _player.Ability.IsActive;
            // Stoop Strike: the first bird touched during the stoop takes a devastating hit
            if (k == AbilityKind.StoopStrike && active && _player.Diving)
            {
                _stoopCheck -= dt;
                if (_stoopCheck <= 0)
                {
                    _stoopCheck = 0.08f;
                    if (AnyTargetNear(_player.Position, _species.Radius + 1.6f))
                    {
                        var a = BaseAbilityAttack(2.5f * PlayerCombat.DiveMultiplier(_player.Velocity.Length(), -_player.Velocity.Y, _species.Combat.DiveBonus), 1.3f, 12f, 1.2f);
                        a.Airborne = true; a.ArcCos = -0.2f;
                        PerformAttack(a);
                        _player.Ability.EndEffect();
                    }
                }
            }
            // Belly Slide: knocks birds over while sliding
            if (_player.Sliding)
            {
                _slideHitTimer -= dt;
                if (_slideHitTimer <= 0)
                {
                    _slideHitTimer = 0.3f;
                    if (AnyTargetNear(_player.Position, _species.Radius + 1.2f))
                    {
                        var a = BaseAbilityAttack(1.2f, 0.6f, 8f, 0.6f);
                        a.ArcCos = 0.2f;
                        PerformAttack(a);
                    }
                }
                if (_frame % 3 == 0) Engine.Renderer.Particles.Burst(_valley.GetSnowAmount(_player.Position.X, _player.Position.Z) > 0.3f ? ParticlePreset.SnowPuff : ParticlePreset.Dust, _player.Position, -_player.Velocity * 0.3f, 2, null);
            }
            // Silent Swoop: invisible to NPCs (NpcContext.PlayerVisibility), first attack crits
            if (k == AbilityKind.SilentSwoop && !active) _swoopCrit = false;
        }

        AttackInfo BaseAbilityAttack(float dmgMul, float rangeAdd, float knockback, float stun)
        {
            var c = _species.Combat;
            return new AttackInfo
            {
                Kind = AttackKind.AbilityStrike, Damage = c.Damage * dmgMul, Range = c.Range + rangeAdd, ArcCos = 0.3f, Knockback = knockback,
                Stun = stun, Airborne = _player.Airborne, CritChance = c.CritChance, CritMultiplier = c.CritMultiplier,
            };
        }

        bool AnyTargetNear(Vector3 pos, float radius)
        {
            float r2 = radius * radius;
            if (InMatch)
            {
                if (LocalNpcMatch) { foreach (var f in _arena.Fighters) if (f.Team != _meF.Team && f.Alive && Vector3.DistanceSquared(f.Body.Position, pos) < r2) return true; return false; }
                foreach (var rp in RemotePlayers()) if (TeamOfId(rp.Info.Id) != MyTeam && Vector3.DistanceSquared(rp.Latest.Position, pos) < r2) return true;
                return false;
            }
            foreach (var b in _npcs.Birds)
                if (!b.KnockedOut && NpcVisibleNet(b.Index) && Vector3.DistanceSquared(b.Position, pos) < r2) return true;
            foreach (var rp in RemotePlayers())
                if (Vector3.DistanceSquared(rp.Latest.Position, pos) < r2 && NetPvp) return true;
            return false;
        }

        /// <summary>Beak Bash (toucan): a heavy cone strike right away.</summary>
        void AbilityStrike()
        {
            var d = _player.Ability.Def;
            if (d.Kind == AbilityKind.BeakBash)
            {
                var a = BaseAbilityAttack(d.Power, 0.5f, 9f, 1.5f);
                a.ArcCos = 0.15f;
                PerformAttack(a);
            }
            else if (d.Kind == AbilityKind.SilentSwoop) _swoopCrit = true;
        }

        void PerformAttack(AttackInfo a)
        {
            if (_swoopCrit) { a.CritChance = 1f; _swoopCrit = false; }
            _attackSeq++;
            _attackAnim = a.Kind == AttackKind.Charged ? 0.55f : 0.35f;
            _combat.ForceAttack(a.Kind);
            bool heavy = a.Kind == AttackKind.Charged || a.Kind == AttackKind.PeckFinisher || a.Kind == AttackKind.DiveStrike || a.Kind == AttackKind.AbilityStrike;
            Sfx(heavy ? "sfx/attack_whoosh_heavy" : "sfx/attack_whoosh", 0.8f, Rand(0.92f, 1.08f));
            if (!_player.Airborne && !_player.Sliding) _player.Yaw = _tpc.Yaw; // ground attacks face the camera direction
            Vector3 fwd = _player.Airborne ? MathX.SafeNormalize(_player.Velocity, _player.Forward) : _player.Forward;
            Vector3 pos = _player.Position + Vector3.UnitY * (_player.BodyHeight * 0.5f);
            if (heavy) _shake = Math.Max(_shake, 0.25f);
            _ach.Add("attacks", 1);

            RouteAttack(a, pos, fwd);
        }

        /// <summary>Sends an attack to whoever resolves it: the local arena, the server (host / client) or the local NPCs.</summary>
        void RouteAttack(AttackInfo a, Vector3 pos, Vector3 fwd, bool quiet = false)
        {
            if (LocalNpcMatch)
            {
                // Local 5x5 / Duel: resolve against the enemy NPC fighters (no friendly fire)
                _hitBuf.Clear();
                if (MatchFight) _arena.Attack(_meF, a, pos, fwd, _hitBuf, quiet);
                for (int i = 0; i < _hitBuf.Count; i++) { OnHit(_hitBuf[i]); KillFeed(_hitBuf[i]); }
                return;
            }
            if (_server != null) { _server.HostAttack(a, pos, fwd, _species.Radius); return; }
            if (_client != null) { _client.SendAttack(a, pos, fwd, _species.Radius); return; }
            // Local Mode: resolve right here
            _targets.Clear(); _hitBuf.Clear();
            _npcs.GatherTargets(pos, 8f, _targets);
            CombatMath.Resolve(LocalId, pos, fwd, _species.Radius, a, _targets, _combatRng, _hitBuf);
            for (int i = 0; i < _hitBuf.Count; i++)
            {
                var h = _hitBuf[i];
                if (!h.TargetIsPlayer) h.KnockedOut = _npcs.ApplyHit(_npcs.Birds[h.TargetId], h);
                OnHit(h);
            }
        }

        /// <summary>Feedback + bookkeeping for one resolved hit (local, host or received from the host).</summary>
        void OnHit(HitResult h)
        {
            var parts = Engine.Renderer.Particles;
            parts.Burst(ParticlePreset.HitSpark, h.Position, h.Knockback, h.Crit ? 18 : 10, h.Crit ? new Vector4(1f, 0.62f, 0.18f, 1f) : (Vector4?)null);
            if (h.Crit || h.KnockedOut) parts.Burst(ParticlePreset.FeatherBurst, h.Position, Vector3.UnitY, 0, null);
            if (h.Stun > 0.3f) parts.Burst(ParticlePreset.StunStars, h.Position + Vector3.UnitY * 0.3f, Vector3.UnitY, 0, null);
            string snd = h.Crit ? "sfx/hit_critical" : h.Damage >= 14f ? "sfx/hit_heavy" : "sfx/hit_light";
            Engine.Audio.PlayAt(snd, h.Position, AudioBus.Effects, 0.9f, Rand(0.95f, 1.05f), 3f, 60f);
            if (h.Crit || h.KnockedOut || h.Damage >= 14f) Engine.Audio.DuckMusic(0.5f, 0.25f);
            bool mine = h.AttackerId == LocalId;
            bool onMe = h.TargetIsPlayer && h.TargetId == LocalId;
            if (mine || onMe) _sinceCombat = 0;
            if (!h.TargetIsPlayer && _client != null && h.TargetId >= 0 && h.TargetId < _npcs.Birds.Count) _npcs.Birds[h.TargetId].HitFlash = 0.18f;
            if (h.KnockedOut)
            {
                parts.Burst(ParticlePreset.KnockoutPuff, h.Position, Vector3.UnitY, 0, null);
                Engine.Audio.PlayAt("sfx/knockout", h.Position, AudioBus.Effects, 1f, 1f, 3f, 60f);
            }
            if (mine)
            {
                _ach.Add("hits_landed", 1);
                if (h.Crit) _ach.Add("critical_hits", 1);
                if (h.Kind == AttackKind.DiveStrike || (h.Kind == AttackKind.AbilityStrike && _player.Airborne)) _ach.Add("dive_hits", 1);
                if (h.Kind == AttackKind.PeckFinisher) _ach.Add("combo_finishers", 1);
                _shake = Math.Max(_shake, h.Crit ? 0.35f : 0.18f);
                if (h.KnockedOut)
                {
                    _knockouts++;
                    AddRun("knockouts", 1);
                    if (h.TargetIsPlayer)
                    {
                        if (InMatch) _toasts.Add(Localization.Format("hud.knocked_out_npc", FighterName(h.TargetId)), null, 2.5f, new Vector4(1f, 0.85f, 0.4f, 1));
                        if (!LocalNpcMatch) _ach.Add("pvp_knockouts", 1);
                    }
                    else
                    {
                        _ach.Add("birds_knocked_out", 1);
                        var b = _npcs.Birds[h.TargetId];
                        if (b.Def.Id == "hawk") _ach.Add("hawks_defeated", 1);
                        _toasts.Add(Localization.Format("hud.knocked_out_npc", T(b.Def.NameKey)), T("hud.knocked_out_sub"), 2.5f, new Vector4(1f, 0.85f, 0.4f, 1));
                    }
                }
            }
            if (Engine.Settings.Interface.ShowDamageNumbers && (mine || onMe))
                _dmgNumbers.Add(new DamageNumber { Position = h.Position + Vector3.UnitY * 0.3f, Value = h.Damage, Crit = h.Crit, OnPlayer = onMe });
            if (onMe) ApplyHitToMe(h);
        }

        void ApplyHitToMe(HitResult h)
        {
            if (_player.Stats.IsDead) return;
            if (!_combat.OnHit(h.Stun)) return; // i-frames (dodge / just hit)
            _player.Stats.Damage(h.Damage, DamageCause.Attack);
            _player.ApplyKnockback(h.Knockback);
            _hurtFlash = 0.35f;
            _shake = Math.Max(_shake, MathX.Clamp(h.Damage / 20f, 0.2f, 0.8f));
            Sfx("sfx/hurt", 0.7f, Rand(0.95f, 1.1f));
            Engine.Renderer.Particles.Burst(ParticlePreset.Feathers, _player.Position + Vector3.UnitY * 0.2f, h.Knockback, 4, null);
            if (h.AttackerId < 0)
            {
                int idx = -1 - h.AttackerId;
                if (idx >= 0 && idx < _npcs.Birds.Count) ShowHintOnce2("hud.attacked_by", T(_npcs.Birds[idx].Def.NameKey));
            }
            else if (InMatch) ShowHintOnce2("hud.attacked_by", FighterName(h.AttackerId));
            else
            {
                var rp = FindRemote(h.AttackerId);
                if (rp != null) ShowHintOnce2("hud.attacked_by", rp.Info.Name);
            }
            if (_player.Stats.IsDead) _koBy = h.AttackerId;
        }
        int _koBy = int.MinValue;

        void ShowHintOnce2(string key, string arg)
        {
            if (_time < _hintCooldown) return;
            _hintCooldown = _time + 3f;
            _toasts.Add(Localization.Format(key, arg), null, 2.5f, new Vector4(1f, 0.7f, 0.6f, 1));
        }

        /// <summary>NPC hits on players (from NpcManager) in Local Mode / on the host.</summary>
        void HandleNpcHits()
        {
            if (_npcs.NpcHits.Count == 0) return;
            if (_server != null) { _server.PublishHits(_npcs.NpcHits); return; } // delivered back through _server.Hits
            foreach (var h in _npcs.NpcHits) OnHit(h);
        }

        /// <summary>Camera shake (setting Interface.CameraShake 0..1).</summary>
        void ApplyCameraShake()
        {
            float amount = _shake * Engine.Settings.Interface.CameraShake;
            if (amount <= 0.001f) return;
            float t = _time * 37f;
            var off = _cam.Right * ((float)Math.Sin(t) * 0.12f) + _cam.Up * ((float)Math.Cos(t * 1.3f) * 0.08f);
            off *= amount;
            _cam.Position += off;
            _cam.Target += off * 0.6f;
        }

        // ---------------------------------------------------------------- combat HUD
        void DrawCombatHud(UIRenderer ui, float s, float W, float H)
        {
            // NPC health bars (damaged or hostile birds nearby) and remote player name tags
            float maxD = 28f;
            foreach (var b in _npcs.Birds)
            {
                if (!NpcVisibleNet(b.Index)) continue;
                bool show = b.Hp < b.MaxHp - 0.5f || b.State == NpcState.Attack || b.KnockedOut;
                if (!show) continue;
                float d = Vector3.Distance(b.Position, _cam.Position);
                if (d > maxD) continue;
                Vector2 sc;
                if (!Project(b.Position + Vector3.UnitY * (b.Def.Radius * 2.2f + 0.35f), W, H, out sc)) continue;
                float a = 1f - MathX.Clamp01((d - maxD * 0.7f) / (maxD * 0.3f));
                var r = RectF.Centered(sc, 64 * s, 8 * s);
                ui.FillRoundedRect(r.Inflate(2 * s), 5 * s, new Vector4(0, 0, 0, 0.55f * a));
                bool hostile = b.State == NpcState.Attack;
                var col = b.KnockedOut ? new Vector4(0.6f, 0.6f, 0.6f, a) : hostile ? new Vector4(0.95f, 0.25f, 0.2f, a) : new Vector4(0.95f, 0.8f, 0.25f, a);
                float f = MathX.Clamp01(b.Hp / Math.Max(1f, b.MaxHp));
                if (f > 0) ui.FillRoundedRect(new RectF(r.X, r.Y, Math.Max(r.H, r.W * f), r.H), 4 * s, col);
                string label = b.KnockedOut ? T("hud.knocked_out") : T(b.Def.NameKey);
                ui.DrawTextShadow(label, new Vector2(sc.X, r.Y - 17 * s), 12 * s, new Vector4(1, hostile ? 0.75f : 1, hostile ? 0.7f : 1, a), TextAlign.Center, true, 1f);
                if (b.StunTime > 0) ui.DrawTextShadow("★ ★", new Vector2(sc.X, r.Y - 32 * s), 13 * s, new Vector4(1f, 0.9f, 0.3f, a), TextAlign.Center, true, 1f);
            }
            DrawRemoteNameTags(ui, s, W, H);

            // damage numbers
            foreach (var dn in _dmgNumbers)
            {
                Vector2 sc;
                if (!Project(dn.Position, W, H, out sc)) continue;
                float t = dn.Age / DamageNumber.Life;
                float a = 1f - MathX.SmoothStep(0.6f, 1f, t);
                float size = (dn.Crit ? 26 : 19) * s * (1f + 0.25f * (1f - MathX.Clamp01(t * 5f)));
                var col = dn.OnPlayer ? new Vector4(1f, 0.35f, 0.3f, a) : dn.Crit ? new Vector4(1f, 0.6f, 0.15f, a) : new Vector4(1f, 0.95f, 0.6f, a);
                string txt = ((int)Math.Round(dn.Value)).ToString() + (dn.Crit ? "!" : "");
                ui.DrawTextShadow(txt, sc, size, col, TextAlign.Center, true, 2f * s);
            }

            // hurt vignette
            if (_hurtFlash > 0 || _player.Stats.Hp < _player.Stats.MaxHp * 0.25f)
            {
                float a = Math.Max(_hurtFlash / 0.35f * 0.35f, _player.Stats.Hp < _player.Stats.MaxHp * 0.25f ? 0.12f + 0.08f * (float)Math.Sin(_time * 5) : 0f);
                // soft red edges
                var c = new Vector4(0.7f, 0.02f, 0.02f, a * 1.4f); var c0 = new Vector4(0.7f, 0.02f, 0.02f, 0f);
                float e = 130 * s;
                ui.FillRectGradient(new RectF(0, 0, W, e), c, c0); ui.FillRectGradient(new RectF(0, H - e, W, e), c0, c);
                ui.FillRectGradientH(new RectF(0, 0, e, H), c, c0); ui.FillRectGradientH(new RectF(W - e, 0, e, H), c0, c);
            }

            // charge meter under the crosshair area
            if (_combat.Charging)
            {
                var r = RectF.Centered(new Vector2(W / 2, H * 0.6f), 160 * s, 12 * s);
                ui.FillRoundedRect(r.Inflate(3 * s), 8 * s, new Vector4(0, 0, 0, 0.55f));
                float f = _combat.Charge01;
                ui.FillRoundedRect(new RectF(r.X, r.Y, Math.Max(r.H, r.W * f), r.H), 6 * s, f >= 1f ? new Vector4(1f, 0.85f, 0.3f, 1) : new Vector4(1f, 0.55f, 0.2f, 1));
                ui.DrawTextShadow(T("hud.charging"), new Vector2(W / 2, r.Y - 20 * s), 14 * s, Vector4.One, TextAlign.Center, true, 1f);
            }
            if (_combat.Stunned) ui.DrawTextShadow(T("hud.stunned"), new Vector2(W / 2, H * 0.6f + 20 * s), 20 * s, new Vector4(1f, 0.9f, 0.3f, 1), TextAlign.Center, true, 2f * s);
            if (_combat.ComboStep > 0 && _combat.ComboTimer > 0)
                ui.DrawTextShadow(Localization.Format("hud.combo", _combat.ComboStep + 1), new Vector2(W / 2 + 120 * s, H * 0.6f - 8 * s), 18 * s, new Vector4(1f, 0.8f, 0.35f, MathX.Clamp01(_combat.ComboTimer * 3f)), TextAlign.Left, true, 1.5f * s);
        }

        /// <summary>Attack / dodge cooldown boxes next to the ability box (bottom-right).</summary>
        void DrawCombatButtons(UIRenderer ui, float s, float W, float H, float abilityLeft)
        {
            float size = 58 * s;
            float x = abilityLeft - 12 * s - size;
            float y = H - 16 * s - size - 22 * s;
            CombatBox(ui, s, new RectF(x - size - 10 * s, y, size, size), "attack", ShortKey("Attack"), T("hud.attack"), _combat.AttackCooldownFraction, _combat.Charging ? _combat.Charge01 : -1f);
            CombatBox(ui, s, new RectF(x, y, size, size), "dodge", ShortKey("Dodge"), T("hud.dodge"), _combat.DodgeCooldownFraction, -1f);
        }

        InputManager _input { get { return Engine.Input; } }
        readonly Dictionary<string, Texture2D> _combatIcons = new Dictionary<string, Texture2D>();

        /// <summary>Key of an action for the small key caps: "LMB" / "RMB" instead of the long names.</summary>
        string ShortKey(string action)
        {
            string k; Engine.Settings.Controls.KeyBindings.TryGetValue(action, out k);
            return k == "MouseLeft" ? T("hud.lmb") : k == "MouseRight" ? T("hud.rmb") : BirdGame.UI.SettingsPanel.KeyName(k);
        }

        void CombatBox(UIRenderer ui, float s, RectF r, string icon, string key, string label, float ready, float charge)
        {
            Texture2D tex;
            if (!_combatIcons.TryGetValue(icon, out tex)) { tex = BirdGame.Rendering.Tex.Ui(Engine.Assets, "textures/ui/combat/" + (icon == "attack" ? "attack" : "dodge") + ".png"); _combatIcons[icon] = tex; }
            ui.FillRoundedRect(r, 10 * s, Theme.Glass);
            if (tex != null) ui.DrawTexture(tex, r.Inflate(-6 * s), Vector4.One);
            else ui.DrawTextShadow(icon == "attack" ? "✖" : "↔", new Vector2(r.Center.X, r.Y + r.H * 0.2f), r.H * 0.5f, Vector4.One, TextAlign.Center, true, 1f);
            if (ready < 1f) ui.FillRect(new RectF(r.X, r.Y, r.W, r.H * (1f - ready)), new Vector4(0, 0, 0, 0.6f));
            if (charge >= 0) ui.StrokeRoundedRect(r.Inflate(2 * s), 11 * s, new Vector4(1f, 0.6f + 0.3f * charge, 0.2f, 1f));
            else ui.StrokeRoundedRect(r, 10 * s, ready >= 1f ? new Vector4(1f, 1f, 1f, 0.35f) : Theme.Line);
            var kr = new RectF(r.X - 4 * s, r.Y - 6 * s, Math.Max(22 * s, ui.MeasureText(key, 12 * s, true).X + 10 * s), 20 * s);
            ui.FillRoundedRect(kr, 5 * s, Theme.Text);
            ui.DrawText(key, new Vector2(kr.Center.X, kr.Y + 3 * s), 12 * s, new Vector4(0.08f, 0.09f, 0.1f, 1), TextAlign.Center, true);
            ui.DrawTextShadow(label, new Vector2(r.Center.X, r.Bottom + 3 * s), 12 * s, new Vector4(0.9f, 0.95f, 1f, 0.9f), TextAlign.Center, true, 1f);
        }
    }
}
