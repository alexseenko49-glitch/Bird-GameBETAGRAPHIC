using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using BirdGame.Common;
using BirdGame.Gameplay;
using BirdGame.Net;
using BirdGame.World;
using Xunit;

// GamePaths.OverrideDataDirectory is process-wide: run test classes sequentially.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace BirdGame.Tests
{
    /// <summary>Flat test world: ground at y=0, one liquid lake around (50,0,0) r=10 depth 2, frozen lake around (-50,0,0).</summary>
    sealed class FlatWorld : IWorldQuery, INpcWorld
    {
        public float GroundHeight(float x, float z) { return 0f; }
        public float TerrainHeight(float x, float z) { return Vector2.Distance(new Vector2(x, z), new Vector2(50, 0)) < 10 ? -2f : 0f; }
        public bool Water(float x, float z, out float surface, out bool frozen)
        {
            surface = 0; frozen = false;
            if (Vector2.Distance(new Vector2(x, z), new Vector2(-50, 0)) < 10) { frozen = true; return true; }
            return false;
        }
        public bool ResolveCollision(ref Vector3 position, float radius) { return false; }
        public float Ceiling { get { return 220f; } }
        public Region RegionAt(float x, float z) { return x < -100 ? Region.Forest : x > 100 ? Region.Plains : Region.Winter; }
        public bool IsWater(float x, float z) { return false; }
        /// <summary>Lava pool at (0, 60), radius 10, surface 0.</summary>
        public bool IsHazard(float x, float z) { return Vector2.Distance(new Vector2(x, z), new Vector2(0, 60)) < 10; }
        public bool Hazard(float x, float z, out float y) { y = 0; return IsHazard(x, z); }
        readonly List<Perch> _perches = new List<Perch>();
        public FlatWorld() { for (int i = 0; i < 30; i++) _perches.Add(new Perch { Position = new Vector3(-300 + i * 20, 5, (i % 5) * 10), High = i % 2 == 0 }); }
        public IList<Perch> Perches { get { return _perches; } }
        public IList<Nest> Nests { get { return new List<Nest> { new Nest { Position = new Vector3(-200, 0, 0), Region = Region.Forest } }; } }
        public IList<Lake> Lakes { get { return new List<Lake>(); } }
        public float HalfSizeX { get { return 400; } }
        public float HalfSizeZ { get { return 300; } }
    }

    public class BirdStatsTests
    {
        [Fact]
        public void AllSixteenBirdsExistWithTheirStrings()
        {
            Assert.Equal(16, BirdSpecies.PlayableIds.Length);
            foreach (var id in new[] { "parrot", "hummingbird", "eagle", "raven", "ostrich", "pigeon", "falcon", "snowy_owl", "penguin", "toucan", "crow", "flamingo", "bullfinch", "woodpecker", "kiwi", "phoenix" })
                Assert.Contains(id, BirdSpecies.PlayableIds);
            foreach (var b in BirdSpecies.All)
            {
                Assert.True(b.MaxHp > 0 && b.MaxStamina > 0 && b.WalkSpeed > 0 && b.SprintSpeed > b.WalkSpeed);
                Assert.True(Localization.HasKey(b.NameKey) && Localization.HasKey(b.DescriptionKey));
                Assert.True(Localization.HasKey(b.PassiveKey) && Localization.HasKey(b.PassiveDescKey));
                Assert.True(Localization.HasKey(b.AbilityKey) && Localization.HasKey(b.AbilityDescKey), b.AbilityKey);
                Assert.NotNull(b.CallSound);
            }
        }

        [Fact]
        public void OstrichCannotFlyButRunsFastest()
        {
            var o = BirdSpecies.Get("ostrich");
            Assert.False(o.CanFly);
            Assert.Equal(0f, o.FlightStat);
            foreach (var b in BirdSpecies.All) if (b.Id != "ostrich") { Assert.Equal(b.Id != "penguin" && b.Id != "kiwi", b.CanFly); Assert.True(o.SprintSpeed > b.SprintSpeed); Assert.True(o.MaxHp > b.MaxHp); }
            var c = new PlayerController(o, new FlatWorld(), Vector3.Zero);
            c.Update(0.016f, new PlayerInput { FlyPressed = true, FlyHeld = true });
            Assert.False(c.Airborne);
            Assert.Contains(PlayerEvent.Jumped, c.Events);
            Assert.True(c.Position.Y > 0);
        }

        [Fact]
        public void SpeciesFeelDifferent()
        {
            var h = BirdSpecies.Get("hummingbird"); var e = BirdSpecies.Get("eagle"); var p = BirdSpecies.Get("pigeon");
            Assert.True(h.CanHover && h.TurnRate > e.TurnRate * 2);
            Assert.True(e.GlideSink < h.GlideSink && e.MaxFlySpeed > h.MaxFlySpeed);
            Assert.True(p.HungerRate < BirdSpecies.Get("parrot").HungerRate);
            Assert.True(h.FlapCost < BirdSpecies.Get("parrot").FlapCost);
        }
    }

    public class SurvivalTests
    {
        [Fact]
        public void HungerAtZeroDrainsHp()
        {
            var s = new SurvivalStats(BirdSpecies.Get("parrot")) { Hunger = 0, Thirst = 100, Warmth = 80 };
            float hp = s.Hp;
            for (int i = 0; i < 100; i++) s.Update(0.1f, new SurvivalContext());
            Assert.True(s.Hp < hp - 5f);
            Assert.Equal(DamageCause.Starvation, s.LastDamage);
        }

        [Fact]
        public void ThirstAtZeroDrainsHpAndCanKill()
        {
            var s = new SurvivalStats(BirdSpecies.Get("hummingbird")) { Thirst = 0 };
            for (int i = 0; i < 2000 && !s.IsDead; i++) s.Update(0.1f, new SurvivalContext());
            Assert.True(s.IsDead);
        }

        [Fact]
        public void HungerDrainsFasterWhenFlying()
        {
            var a = new SurvivalStats(BirdSpecies.Get("parrot")); var b = new SurvivalStats(BirdSpecies.Get("parrot"));
            for (int i = 0; i < 600; i++) { a.Update(0.1f, new SurvivalContext()); b.Update(0.1f, new SurvivalContext { Flying = true, Exerting = true }); }
            Assert.True(b.Hunger < a.Hunger);
            Assert.True(a.Hunger < 100f);
        }

        [Fact]
        public void WinterNightAndAltitudeAreCold()
        {
            float warm = SurvivalStats.AmbientWarmth(new SurvivalContext { Sheltered = true });
            float snow = SurvivalStats.AmbientWarmth(new SurvivalContext { Snow = 1 });
            float night = SurvivalStats.AmbientWarmth(new SurvivalContext { Night = 1 });
            float high = SurvivalStats.AmbientWarmth(new SurvivalContext { Altitude = 200 });
            Assert.True(warm > night && night > snow);
            Assert.True(high < warm);
            Assert.True(snow < SurvivalStats.ColdThreshold);
        }

        [Fact]
        public void FreezingHurtsAndColdResistanceHelps()
        {
            var hum = new SurvivalStats(BirdSpecies.Get("hummingbird"));
            var eag = new SurvivalStats(BirdSpecies.Get("eagle"));
            var ctx = new SurvivalContext { Snow = 1, Night = 1 };
            for (int i = 0; i < 700; i++) { hum.Update(0.1f, ctx); eag.Update(0.1f, ctx); }
            Assert.True(hum.Warmth < eag.Warmth);
            Assert.True(hum.IsFreezing);
            Assert.True(hum.Hp < hum.MaxHp);
            Assert.True(hum.StaminaRegenMultiplier < 1f);
        }

        [Fact]
        public void WarmthRecoversInForestFasterAfterEating()
        {
            var a = new SurvivalStats(BirdSpecies.Get("parrot")) { Warmth = 20 };
            var b = new SurvivalStats(BirdSpecies.Get("parrot")) { Warmth = 20 };
            b.Eat(10, 0, 0);
            float bw = b.Warmth;
            a.Update(2f, new SurvivalContext { Sheltered = true });
            b.Update(2f, new SurvivalContext { Sheltered = true });
            Assert.True(b.Warmth - bw > a.Warmth - 20f);
        }
    }

    public class InventoryTests
    {
        [Fact]
        public void StacksAndSlots()
        {
            var inv = new Inventory();
            Assert.Equal(25, inv.Add(ResourceKind.Berries, 25));
            Assert.Equal(25, inv.Count(ResourceKind.Berries));
            Assert.Equal(3, CountSlots(inv)); // max stack 10
            Assert.True(inv.Remove(ResourceKind.Berries, 12));
            Assert.Equal(13, inv.Count(ResourceKind.Berries));
            Assert.False(inv.Remove(ResourceKind.Acorns));
        }

        [Fact]
        public void FullInventoryRejects()
        {
            var inv = new Inventory();
            for (int i = 0; i < Inventory.SlotCount; i++) inv.Add(ResourceKind.Feathers, 99);
            Assert.False(inv.CanAdd(ResourceKind.Seeds));
            Assert.Equal(0, inv.Add(ResourceKind.Seeds));
        }

        [Fact]
        public void UsingFoodFeedsAndFeathersAreNotConsumable()
        {
            var inv = new Inventory();
            var s = new SurvivalStats(BirdSpecies.Get("parrot")) { Hunger = 50, Thirst = 50 };
            inv.Add(ResourceKind.Acorns, 1);
            inv.Add(ResourceKind.Feathers, 2);
            Assert.True(inv.UseSlot(0, s));
            Assert.True(s.Hunger > 70);
            Assert.Equal(0, inv.Count(ResourceKind.Acorns));
            Assert.False(inv.UseSlot(1, s));
            Assert.Equal(2, inv.Count(ResourceKind.Feathers));
        }

        [Fact]
        public void PassivesChangeFoodValues()
        {
            var raven = new SurvivalStats(BirdSpecies.Get("raven")) { Hunger = 0 };
            var parrot = new SurvivalStats(BirdSpecies.Get("parrot")) { Hunger = 0 };
            var pigeon = new SurvivalStats(BirdSpecies.Get("pigeon")) { Hunger = 0 };
            ItemEffects.Apply(ResourceKind.Seeds, raven); ItemEffects.Apply(ResourceKind.Seeds, parrot); ItemEffects.Apply(ResourceKind.Seeds, pigeon);
            Assert.True(raven.Hunger > parrot.Hunger);
            Assert.True(pigeon.Hunger > raven.Hunger);
        }

        [Fact]
        public void IceCrystalsGiveWaterButChill()
        {
            var s = new SurvivalStats(BirdSpecies.Get("parrot")) { Thirst = 10, Warmth = 60 };
            ItemEffects.Apply(ResourceKind.IceCrystals, s);
            Assert.True(s.Thirst > 10 && s.Warmth < 60);
        }

        [Fact]
        public void DeathPenaltyKeepsFeathers()
        {
            var inv = new Inventory();
            inv.Add(ResourceKind.Berries, 4); inv.Add(ResourceKind.Feathers, 5);
            inv.LoseFraction(0.5f);
            Assert.Equal(2, inv.Count(ResourceKind.Berries));
            Assert.Equal(5, inv.Count(ResourceKind.Feathers));
        }

        static int CountSlots(Inventory inv) { int n = 0; foreach (var s in inv.Slots) if (s != null) n++; return n; }
    }

    public class ShopTests
    {
        [Fact]
        public void PurchaseDeductsAndOwns()
        {
            var p = new PlayerProfile();
            var shop = new ShopService(p);
            Assert.Equal(150, p.Diamonds);
            Assert.Equal(PurchaseResult.Purchased, shop.Purchase("color_golden"));
            Assert.Equal(90, p.Diamonds);
            Assert.True(p.Owns("color_golden"));
            Assert.Equal(PurchaseResult.AlreadyOwned, shop.Purchase("color_golden"));
            Assert.Equal(90, p.Diamonds);
        }

        [Fact]
        public void InsufficientFundsRejected()
        {
            var p = new PlayerProfile { Diamonds = 10 };
            var shop = new ShopService(p);
            Assert.Equal(PurchaseResult.NotEnoughDiamonds, shop.Purchase("acc_crown"));
            Assert.Equal(10, p.Diamonds);
            Assert.False(p.Owns("acc_crown"));
            Assert.Equal(PurchaseResult.UnknownItem, shop.Purchase("nope"));
        }

        [Fact]
        public void EquipRulesPerBird()
        {
            var p = new PlayerProfile { Diamonds = 1000 };
            var shop = new ShopService(p);
            Assert.False(shop.Equip("parrot", "acc_scarf")); // not owned
            shop.Purchase("acc_scarf"); shop.Purchase("color_crimson"); shop.Purchase("color_emerald"); shop.Purchase("acc_crown");
            Assert.True(shop.Equip("parrot", "acc_scarf"));
            Assert.True(shop.Equip("parrot", "acc_crown"));
            Assert.True(shop.Equip("parrot", "color_crimson"));
            Assert.True(shop.Equip("parrot", "color_emerald")); // replaces crimson
            Assert.False(shop.IsEquipped("parrot", "color_crimson"));
            Assert.False(shop.IsEquipped("eagle", "acc_scarf"));
            var app = ShopService.AppearanceFor(p, "parrot");
            Assert.Equal(ShopCatalog.Get("color_emerald").Primary, app.PrimaryColor);
            Assert.Contains("acc_scarf", app.Accessories);
            Assert.Contains("acc_crown", app.Accessories);
            Assert.True(shop.Unequip("parrot", "acc_scarf"));
            Assert.DoesNotContain("acc_scarf", ShopService.AppearanceFor(p, "parrot").Accessories);
        }

        [Fact]
        public void CatalogHasEightColorsAndEightAccessoriesWithNames()
        {
            int c = 0, a = 0;
            foreach (var it in ShopCatalog.Items)
            {
                Assert.True(Localization.HasKey(it.NameKey), it.NameKey);
                if (it.Category == ShopCategory.Skin) { Assert.False(it.Buyable); Assert.True(BirdSpecies.Exists(it.Bird)); continue; } // 0.3: skins come from cases
                if (it.Category == ShopCategory.FeatherColor) c++; else a++;
                Assert.True(it.Price > 0);
            }
            Assert.Equal(8, c); Assert.Equal(8, a);
        }

        [Fact]
        public void AchievementsAwardDiamondsOnce()
        {
            var p = new PlayerProfile();
            var ach = new Achievements(p);
            ach.Add("feathers_collected", 9);
            Assert.Empty(ach.Unlocked);
            ach.Add("feathers_collected", 1);
            Assert.Single(ach.Unlocked);
            Assert.Equal(165, p.Diamonds);
            ach.Add("feathers_collected", 5);
            Assert.Equal(165, p.Diamonds);
            foreach (var d in Achievements.Defs) { Assert.True(Localization.HasKey(d.NameKey)); Assert.True(Localization.HasKey(d.DescKey)); }
        }
    }

    public class AbilityTests
    {
        [Fact]
        public void CooldownBlocksReuse()
        {
            var a = new AbilityState(AbilityKind.QuickDash);
            Assert.Equal(AbilityResult.Activated, a.TryActivate(false));
            Assert.True(a.IsActive);
            Assert.Equal(AbilityResult.OnCooldown, a.TryActivate(false));
            for (int i = 0; i < 59; i++) a.Update(0.1f);
            Assert.False(a.IsReady);
            a.Update(0.2f);
            Assert.True(a.IsReady && a.JustBecameReady);
            Assert.Equal(AbilityResult.Activated, a.TryActivate(true));
            Assert.Equal(2, a.TimesUsed);
        }

        [Fact]
        public void AirAndGroundRequirements()
        {
            Assert.Equal(AbilityResult.NeedsAir, new AbilityState(AbilityKind.SkyDive).TryActivate(false));
            Assert.Equal(AbilityResult.NeedsAir, new AbilityState(AbilityKind.AirBrake).TryActivate(false));
            Assert.Equal(AbilityResult.NeedsGround, new AbilityState(AbilityKind.PowerSprint).TryActivate(true));
            foreach (var d in AbilityDef.All) Assert.True(d.Cooldown > d.Duration);
        }

        [Fact]
        public void PowerSprintIsFasterThanSprint()
        {
            var w = new FlatWorld();
            var a = new PlayerController(BirdSpecies.Get("ostrich"), w, Vector3.Zero);
            var b = new PlayerController(BirdSpecies.Get("ostrich"), w, Vector3.Zero);
            var run = new PlayerInput { Move = new Vector2(0, 1), SprintHeld = true };
            var boost = run; boost.AbilityPressed = true;
            a.Update(0.02f, run); b.Update(0.02f, boost);
            for (int i = 0; i < 100; i++) { a.Update(0.02f, run); b.Update(0.02f, run); }
            Assert.True(b.Position.Z > a.Position.Z + 3f);
        }

        [Fact]
        public void AirBrakeStopsTheBird()
        {
            var c = new PlayerController(BirdSpecies.Get("pigeon"), new FlatWorld(), Vector3.Zero);
            c.StartFlying(30);
            var fwd = new PlayerInput { Move = new Vector2(0, 1) };
            for (int i = 0; i < 50; i++) c.Update(0.02f, fwd);
            float before = c.AirSpeed;
            var brake = fwd; brake.AbilityPressed = true; brake.CameraYaw = 1.5f;
            c.Update(0.02f, brake);
            Assert.True(c.AirSpeed < before * 0.3f);
            Assert.Equal(1.5f, c.Yaw, 2);
        }
    }

    public class FlightTests
    {
        [Fact]
        public void TakeOffFlyAndLand()
        {
            var c = new PlayerController(BirdSpecies.Get("parrot"), new FlatWorld(), Vector3.Zero);
            c.Update(0.02f, new PlayerInput { FlyPressed = true, FlyHeld = true });
            Assert.True(c.Airborne);
            Assert.Contains(PlayerEvent.TookOff, c.Events);
            for (int i = 0; i < 100; i++) c.Update(0.02f, new PlayerInput { FlyHeld = true, Move = new Vector2(0, 1) });
            Assert.True(c.Position.Y > 3f);
            Assert.True(c.Stats.Stamina < c.Stats.MaxStamina);
            bool landed = false;
            for (int i = 0; i < 3000 && !landed; i++) { c.Update(0.02f, new PlayerInput { DescendHeld = true }); landed = !c.Airborne; }
            Assert.True(landed);
            Assert.Equal(0f, c.Position.Y, 2);
        }

        [Fact]
        public void ExhaustedBirdCannotFlap()
        {
            var c = new PlayerController(BirdSpecies.Get("eagle"), new FlatWorld(), Vector3.Zero);
            c.StartFlying(50);
            c.Stats.Stamina = 0;
            float y0 = c.Position.Y;
            for (int i = 0; i < 50; i++) c.Update(0.02f, new PlayerInput { FlyHeld = true });
            Assert.True(c.Exhausted);
            Assert.False(c.Flapping);
            Assert.True(c.Position.Y < y0);
        }

        [Fact]
        public void GlidingRegeneratesStaminaAndEagleGlidesBetter()
        {
            var e = new PlayerController(BirdSpecies.Get("eagle"), new FlatWorld(), Vector3.Zero);
            var h = new PlayerController(BirdSpecies.Get("hummingbird"), new FlatWorld(), Vector3.Zero);
            e.StartFlying(100); h.StartFlying(100);
            e.Stats.Stamina = 50; h.Stats.Stamina = 50;
            var glide = new PlayerInput { Move = new Vector2(0, 1) };
            for (int i = 0; i < 250; i++) { e.Update(0.02f, glide); h.Update(0.02f, glide); }
            Assert.True(e.Stats.Stamina > 50);
            Assert.True(e.Position.Y > h.Position.Y);
        }

        [Fact]
        public void CanWalkOnFrozenLake()
        {
            var c = new PlayerController(BirdSpecies.Get("raven"), new FlatWorld(), new Vector3(-50, 0, 0));
            for (int i = 0; i < 50; i++) c.Update(0.02f, new PlayerInput { Move = new Vector2(0, 1) });
            Assert.Equal(MoveState.Ground, c.State);
            Assert.True(c.Position.Y >= -0.01f);
        }

        [Fact]
        public void CeilingIsRespected()
        {
            var c = new PlayerController(BirdSpecies.Get("pigeon"), new FlatWorld(), Vector3.Zero);
            c.StartFlying(219);
            for (int i = 0; i < 200; i++) c.Update(0.02f, new PlayerInput { FlyHeld = true });
            Assert.True(c.Position.Y <= 220.001f);
        }
    }

    public class WorldClockTests
    {
        [Fact]
        public void DayNightCycle()
        {
            var c = new WorldClock { TimeOfDay = 0.7f };
            Assert.False(c.IsNight);
            bool nightfall = false, sunrise = false;
            for (int i = 0; i < 12000 && !sunrise; i++) { c.Update(0.1f); nightfall |= c.JustNightfall; sunrise |= c.JustSunrise && nightfall; }
            Assert.True(nightfall && sunrise);
            Assert.Equal(2, c.Day);
            var day = new WorldClock { TimeOfDay = 0.5f }; var night = new WorldClock { TimeOfDay = 0.0f };
            Assert.True(day.NightFactor < 0.05f && night.NightFactor > 0.95f);
            var l1 = new BirdEngine.Graphics.Lighting(); var l2 = new BirdEngine.Graphics.Lighting();
            day.ApplyTo(l1); night.ApplyTo(l2);
            Assert.True(l1.SunIntensity > l2.SunIntensity);
            Assert.True(l1.SkyZenith.Length() > l2.SkyZenith.Length());
        }
    }

    public class SaveTests : IDisposable
    {
        readonly string _dir;
        public SaveTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "bg-test-" + Guid.NewGuid().ToString("N"));
            GamePaths.OverrideDataDirectory(_dir);
        }
        public void Dispose() { try { Directory.Delete(_dir, true); } catch (Exception) { } }

        [Fact]
        public void RoundTrip()
        {
            var inv = new Inventory();
            inv.Add(ResourceKind.Berries, 3); inv.Add(ResourceKind.Feathers, 7);
            var s = new SaveGame { Bird = "eagle", Position = new[] { 1f, 2f, 3f }, Yaw = 0.5f, Hp = 77, Hunger = 40, Thirst = 30, Warmth = 55, TimeOfDay = 0.8f, Day = 3 };
            s.CaptureInventory(inv);
            s.DiscoveredRegions.Add("Forest"); s.DiscoveredRegions.Add("Winter");
            s.Stats["distance_flown"] = 123;
            s.Save(1);
            Assert.True(SaveGame.Exists(1));
            var l = SaveGame.Load(1);
            Assert.Equal("eagle", l.Bird);
            Assert.Equal(2f, l.Position[1]);
            Assert.Equal(77f, l.Hp);
            Assert.Equal(0.8f, l.TimeOfDay);
            Assert.Equal(3, l.Day);
            Assert.Equal(2, l.DiscoveredRegions.Count);
            Assert.Equal(123f, l.Stats["distance_flown"]);
            var inv2 = new Inventory();
            l.RestoreInventory(inv2);
            Assert.Equal(3, inv2.Count(ResourceKind.Berries));
            Assert.Equal(7, inv2.Count(ResourceKind.Feathers));
            SaveGame.Delete(1);
            Assert.False(SaveGame.Exists(1));
            Assert.Null(SaveGame.Load(1));
        }
    }

    public class NpcAndChatTests
    {
        [Fact]
        public void NpcsSpawnAndReact()
        {
            var w = new FlatWorld();
            var m = new NpcManager(w, 1);
            Assert.InRange(m.Birds.Count, 90, 160); // 0.2 Beta: ~1.45x the 0.1 density
            foreach (var d in NpcSpeciesDef.All) Assert.Contains(m.Birds, b => b.Def.Id == d.Id);
            for (int i = 0; i < 200; i++) m.Update(0.05f, new NpcContext { PlayerPos = new Vector3(0, 1000, 0), PlayerVisibility = 1 });
            // a fast player right next to a bird scares it
            var bird = m.Birds[0];
            int fleeing = 0;
            for (int i = 0; i < 60; i++)
            {
                m.Update(0.05f, new NpcContext { PlayerPos = bird.Position + new Vector3(1, 0, 0), PlayerSpeed = 15, PlayerVisibility = 1 });
                if (bird.State == NpcState.Flee || bird.State == NpcState.Alert) fleeing++;
            }
            Assert.True(fleeing > 0);
        }

        [Fact]
        public void EchoCallMakesBirdsCurious()
        {
            var m = new NpcManager(new FlatWorld(), 2);
            var center = m.Birds[5].Position;
            m.Update(0.05f, new NpcContext { PlayerPos = center, PlayerVisibility = 0.1f, EchoCall = true, EchoRadius = 45 });
            Assert.True(m.CountInState(NpcState.Curious) > 0);
        }

        [Fact]
        public void LocalChatStaysLocal()
        {
            INetworkSession s = new LocalSession("Parrot");
            Assert.False(s.IsOnline);
            Assert.False(MultiplayerConfig.VoiceChatEnabled);
            s.SendChat("  hello  ", 1);
            s.SendChat("   ", 2);
            Assert.Single(s.Messages);
            Assert.Equal("hello", s.Messages[0].Text);
            s.SendChat(new string('x', 500), 3);
            Assert.Equal(LocalSession.MaxLength, s.Messages[1].Text.Length);
        }

        [Fact]
        public void AllLocalizationRowsHaveThreeLanguages()
        {
            foreach (var k in Localization.Keys)
            {
                Assert.False(string.IsNullOrEmpty(Localization.Get(k, "ru")), k);
                Assert.False(string.IsNullOrEmpty(Localization.Get(k, "uk")), k);
            }
        }
    }
}
