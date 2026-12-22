using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.MathUtil;
using BirdGame.Common;
using BirdGame.Gameplay;
using BirdGame.World;
using Xunit;

namespace BirdGame.Tests
{
    public class CombatTests
    {
        static CombatInput Tap() { return new CombatInput { AttackPressed = true, AttackDown = true }; }
        static CombatInput Release() { return new CombatInput { AttackReleased = true }; }

        static AttackInfo TapAttack(PlayerCombat c)
        {
            AttackInfo a;
            c.Update(0.016f, Tap(), out a);
            Assert.True(c.Update(0.016f, Release(), out a));
            return a;
        }

        [Fact]
        public void GroundComboPeckPeckFinisher()
        {
            var c = new PlayerCombat(new CombatProfile { Damage = 10, Cooldown = 0.2f });
            var a1 = TapAttack(c);
            Assert.Equal(AttackKind.Peck, a1.Kind);
            AttackInfo none;
            c.Update(0.25f, new CombatInput(), out none);
            var a2 = TapAttack(c);
            Assert.Equal(AttackKind.Peck2, a2.Kind);
            c.Update(0.3f, new CombatInput(), out none);
            var a3 = TapAttack(c);
            Assert.Equal(AttackKind.PeckFinisher, a3.Kind);
            Assert.Equal(16f, a3.Damage, 3);
            Assert.True(a3.Stun > 0 && a3.Knockback > a1.Knockback);
            // the combo resets after the window
            c.Update(2f, new CombatInput(), out none);
            Assert.Equal(AttackKind.Peck, TapAttack(c).Kind);
        }

        [Fact]
        public void CooldownBlocksSpam()
        {
            var c = new PlayerCombat(new CombatProfile { Cooldown = 0.5f });
            TapAttack(c);
            AttackInfo a;
            c.Update(0.016f, Tap(), out a);
            Assert.False(c.Update(0.016f, Release(), out a));
        }

        [Fact]
        public void HoldingChargesAStrongerAttack()
        {
            var c = new PlayerCombat(new CombatProfile { Damage = 10, ChargeTime = 0.8f });
            AttackInfo a;
            c.Update(0.016f, Tap(), out a);
            for (int i = 0; i < 80; i++) Assert.False(c.Update(0.016f, new CombatInput { AttackDown = true }, out a));
            Assert.True(c.Charging);
            Assert.Equal(1f, c.Charge01, 3);
            Assert.True(c.Update(0.016f, Release(), out a));
            Assert.Equal(AttackKind.Charged, a.Kind);
            Assert.True(a.Damage >= 24f, "charged damage " + a.Damage);
            Assert.True(a.Stun >= 1f);
        }

        [Fact]
        public void AirAttackGetsDiveBonus()
        {
            Assert.Equal(1f, PlayerCombat.DiveMultiplier(10f, 0f, 1f), 3);
            Assert.True(PlayerCombat.DiveMultiplier(40f, 20f, 1f) > 1.8f);
            Assert.Equal(2.5f, PlayerCombat.DiveMultiplier(200f, 100f, 2f), 3);
            var c = new PlayerCombat(new CombatProfile { Damage = 10 });
            AttackInfo a;
            c.Update(0.016f, new CombatInput { AttackPressed = true, AttackDown = true, Airborne = true, Speed = 45f, DiveSpeed = 25f }, out a);
            Assert.True(c.Update(0.016f, new CombatInput { AttackReleased = true, Airborne = true, Speed = 45f, DiveSpeed = 25f }, out a));
            Assert.Equal(AttackKind.DiveStrike, a.Kind);
            Assert.True(a.Damage > 25f);
        }

        [Fact]
        public void DodgeGivesIFramesAndHasCooldown()
        {
            var c = new PlayerCombat(new CombatProfile { DodgeCooldown = 1f });
            AttackInfo a;
            c.Update(0.016f, new CombatInput { DodgePressed = true }, out a);
            Assert.Contains(CombatEvent.Dodge, c.Events);
            Assert.True(c.Invulnerable);
            Assert.False(c.OnHit(1f));            // ignored during the dodge
            c.Update(0.2f, new CombatInput { DodgePressed = true }, out a);
            Assert.DoesNotContain(CombatEvent.Dodge, c.Events); // cooldown
            c.Update(0.5f, new CombatInput(), out a);
            Assert.False(c.Invulnerable);
            Assert.True(c.OnHit(0.8f));
            Assert.True(c.Stunned);
            Assert.False(c.OnHit(0.8f));          // hit i-frames
            c.Update(0.016f, Tap(), out a);
            Assert.False(c.Holding);              // stunned birds cannot attack
        }

        [Fact]
        public void ResolveHitsOnlyTargetsInFront()
        {
            var a = new AttackInfo { Kind = AttackKind.Peck, Damage = 10, Range = 1f, ArcCos = 0.3f, Knockback = 4, CritChance = 0, CritMultiplier = 2 };
            var targets = new List<CombatTarget>
            {
                new CombatTarget { Id = 1, Position = new Vector3(0, 0, 1.2f), Radius = 0.3f },
                new CombatTarget { Id = 2, Position = new Vector3(0, 0, -1.2f), Radius = 0.3f },
            };
            var hits = new List<HitResult>();
            CombatMath.Resolve(0, Vector3.Zero, Vector3.UnitZ, 0.3f, a, targets, new Rng(1), hits);
            Assert.Single(hits);
            Assert.Equal(1, hits[0].TargetId);
            Assert.True(hits[0].Knockback.Z > 0);
            bool crit;
            Assert.Equal(20f, CombatMath.Damage(new AttackInfo { Damage = 10, CritChance = 1, CritMultiplier = 2 }, 0f, 0.5f, out crit), 3);
            Assert.True(crit);
            Assert.Equal(5f, CombatMath.Damage(new AttackInfo { Damage = 10 }, 0.5f, 0.5f, out crit), 3);
        }

        [Fact]
        public void NpcIsKnockedOutThenRecoversAndFliesAway()
        {
            var m = new NpcManager(new FlatWorld(), 3);
            var b = m.Birds.Find(x => x.Def.Aggression == NpcAggression.Passive);
            var hit = new HitResult { TargetId = b.Index, AttackerId = 0, Damage = b.MaxHp + 5, Position = b.Position };
            Assert.True(m.ApplyHit(b, hit));
            Assert.Equal(NpcState.KnockedOut, b.State);
            Assert.False(m.ApplyHit(b, hit)); // no hitting a knocked-out bird
            var ctx = new NpcContext { PlayerPos = new Vector3(0, 500, 0), PlayerVisibility = 1 };
            for (int i = 0; i < 120; i++) m.Update(0.05f, ctx);
            Assert.NotEqual(NpcState.KnockedOut, b.State);
            Assert.True(b.Hp > 0);
        }

        [Fact]
        public void HawkAttacksPlayerAndGooseOnlyDefendsItsTerritory()
        {
            var m = new NpcManager(new FlatWorld(), 4);
            var hawk = m.Birds.Find(x => x.Def.Id == "hawk");
            Assert.NotNull(hawk);
            Vector3 player = hawk.Position + new Vector3(4, 0, 0);
            int hits = 0;
            for (int i = 0; i < 400 && hits == 0; i++)
            {
                m.Update(0.05f, new NpcContext { PlayerPos = player, PlayerVisibility = 1 });
                foreach (var h in m.NpcHits) if (h.TargetIsPlayer && h.TargetId == 0) hits++;
            }
            Assert.True(hits > 0, "hawk never attacked, state " + hawk.State);

            var goose = m.Birds.Find(x => x.Def.Id == "wild_goose");
            Assert.True(goose.Def.Aggression == NpcAggression.Territorial);
            var far = goose.Anchor + new Vector3(60, 0, 0);
            var m2 = new NpcManager(new FlatWorld(), 4);
            var g2 = m2.Birds[goose.Index];
            for (int i = 0; i < 100; i++) m2.Update(0.05f, new NpcContext { PlayerPos = g2.Anchor + new Vector3(60, 0, 0), PlayerVisibility = 1, Targets = new List<NpcTarget> { new NpcTarget { Id = 0, Position = g2.Anchor + new Vector3(60, 0, 0), Alive = true, Visibility = 1, Radius = 0.3f } } });
            Assert.NotEqual(NpcState.Attack, g2.State);
        }

        [Fact]
        public void PassiveBirdFleesAndDefensiveBirdFightsBack()
        {
            var m = new NpcManager(new FlatWorld(), 5);
            m.Update(0.05f, new NpcContext { PlayerPos = new Vector3(0, 500, 0), PlayerVisibility = 1 });
            var robin = m.Birds.Find(x => x.Def.Id == "robin");
            m.ApplyHit(robin, new HitResult { TargetId = robin.Index, AttackerId = 0, Damage = 3, Position = robin.Position });
            Assert.Equal(NpcState.Flee, robin.State);
            var magpie = m.Birds.Find(x => x.Def.Id == "magpie");
            m.ApplyHit(magpie, new HitResult { TargetId = magpie.Index, AttackerId = 0, Damage = 3, Position = magpie.Position });
            Assert.Equal(NpcState.Attack, magpie.State);
            Assert.Equal(0, magpie.TargetId);
        }

        [Fact]
        public void DodgeAndKnockbackMoveThePlayer()
        {
            var c = new PlayerController(BirdSpecies.Get("parrot"), new FlatWorld(), Vector3.Zero);
            c.Dodge(Vector3.UnitX, 9f);
            for (int i = 0; i < 20; i++) c.Update(0.016f, new PlayerInput());
            Assert.True(c.Position.X > 0.5f);
            c.ApplyKnockback(new Vector3(0, 2, -8));
            for (int i = 0; i < 20; i++) c.Update(0.016f, new PlayerInput());
            Assert.True(c.Position.Z < -0.5f);
            c.Stunned = true;
            c.Update(0.1f, new PlayerInput { Move = new Vector2(0, 1), FlyPressed = true, FlyHeld = true });
            Assert.False(c.Airborne);
        }
    }

    public class NewBirdTests
    {
        [Fact]
        public void NewBirdsAreBalanced()
        {
            var falcon = BirdSpecies.Get("falcon");
            foreach (var b in BirdSpecies.All) if (b.Id != "falcon") Assert.True(falcon.MaxFlySpeed > b.MaxFlySpeed, b.Id);
            Assert.True(falcon.Combat.DiveBonus > 1.5f);

            var penguin = BirdSpecies.Get("penguin");
            Assert.False(penguin.CanFly);
            Assert.True(penguin.SwimSpeed > penguin.WalkSpeed * 3f);
            Assert.True(penguin.ColdResistance >= 0.9f);
            var owl = BirdSpecies.Get("snowy_owl");
            foreach (var b in BirdSpecies.All) if (b.CanFly && b.Id != "snowy_owl" && b.Id != "phoenix") Assert.True(owl.ColdResistance > b.ColdResistance, b.Id);
            var toucan = BirdSpecies.Get("toucan");
            foreach (var b in BirdSpecies.All) if (b.CanFly && b.Id != "toucan" && b.Id != "eagle" && b.Id != "phoenix") Assert.True(toucan.Combat.Damage >= b.Combat.Damage, b.Id);
            foreach (var b in BirdSpecies.All) { Assert.InRange(b.AttackStat, 0.05f, 1f); Assert.True(Localization.HasKey(b.NameKey) && Localization.HasKey(b.DescriptionKey), b.Id); }
        }

        [Fact]
        public void NewAbilitiesExist()
        {
            Assert.Equal("stoop_strike", AbilityDef.Get(AbilityKind.StoopStrike).Id);
            Assert.True(AbilityDef.Get(AbilityKind.StoopStrike).RequiresAir);
            Assert.True(AbilityDef.Get(AbilityKind.BellySlide).RequiresGround);
            foreach (var d in AbilityDef.All)
            {
                if (d.Kind != AbilityKind.VampireDrain && d.Kind != AbilityKind.FireNova) Assert.Equal("sfx/ability_" + d.Id, d.Sound); // 0.3 abilities reuse existing sounds
                Assert.True(Localization.HasKey("ability." + d.Id + ".desc"), d.Id);
            }
        }

        [Fact]
        public void PenguinSwimsFastAndSlides()
        {
            var w = new LakeWorld();
            var p = new PlayerController(BirdSpecies.Get("penguin"), w, new Vector3(0, -1.5f, 0)) { BodyHeight = 0.5f };
            for (int i = 0; i < 60; i++) p.Update(0.016f, new PlayerInput { Move = new Vector2(0, 1) });
            Assert.Equal(MoveState.Swim, p.State);
            Assert.True(p.HorizontalSpeed > 5f, "swim speed " + p.HorizontalSpeed);
            var q = new PlayerController(BirdSpecies.Get("penguin"), new FlatWorld(), Vector3.Zero);
            q.Update(0.016f, new PlayerInput { AbilityPressed = true });
            Assert.True(q.Sliding);
            for (int i = 0; i < 30; i++) q.Update(0.016f, new PlayerInput());
            Assert.True(q.HorizontalSpeed > 8f);
        }

        [Fact]
        public void SnowyRegionsAreColderInTheOpen()
        {
            var forest = new SurvivalContext { Snow = 1, RegionOffset = SurvivalStats.RegionOffset(Region.SnowyForest), Sheltered = SurvivalStats.IsSheltered(Region.SnowyForest) };
            var plains = new SurvivalContext { Snow = 1, RegionOffset = SurvivalStats.RegionOffset(Region.SnowyPlains), Sheltered = SurvivalStats.IsSheltered(Region.SnowyPlains) };
            Assert.True(SurvivalStats.AmbientWarmth(forest) > SurvivalStats.AmbientWarmth(plains) + 10);
            Assert.True(SurvivalStats.AmbientWarmth(forest) >= SurvivalStats.ColdThreshold);
            Assert.True(SurvivalStats.AmbientWarmth(plains) < SurvivalStats.ColdThreshold);
            Assert.True(SurvivalStats.AmbientWarmth(new SurvivalContext { RegionOffset = SurvivalStats.RegionOffset(Region.DeepForest) }) < SurvivalStats.AmbientWarmth(new SurvivalContext()));
        }

        [Fact]
        public void MapSpeciesFilterAndNewNpcs()
        {
            var m = new NpcManager(new FlatWorld(), 6, 1f, new Dictionary<string, int> { { "snow_bunting", 10 }, { "crow", 10 }, { "hawk", 10 } });
            Assert.All(m.Birds, b => Assert.Contains(b.Def.Id, new[] { "snow_bunting", "crow", "hawk" }));
            Assert.Contains(m.Birds, b => b.Def.Id == "snow_bunting");
            Assert.Equal(NpcAggression.GroupHostile, NpcSpeciesDef.Get("crow").Aggression);
            Assert.Equal(NpcAggression.Hostile, NpcSpeciesDef.Get("hawk").Aggression);
            Assert.Equal(NpcAggression.Passive, NpcSpeciesDef.Get("snow_bunting").Aggression);
        }
    }

    /// <summary>Deep lake everywhere (surface y=0, bottom y=-2).</summary>
    sealed class LakeWorld : IWorldQuery
    {
        public float GroundHeight(float x, float z) { return -2f; }
        public bool Hazard(float x, float z, out float y) { y = 0; return false; }
        public float TerrainHeight(float x, float z) { return -2f; }
        public bool Water(float x, float z, out float surface, out bool frozen) { surface = 0; frozen = false; return true; }
        public bool ResolveCollision(ref Vector3 position, float radius) { return false; }
        public float Ceiling { get { return 220f; } }
    }
}
