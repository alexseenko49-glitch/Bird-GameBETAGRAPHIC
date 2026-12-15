using System;
using System.Collections.Generic;
using BirdGame.Common;
using BirdGame.Gameplay;
using Xunit;

namespace BirdGame.Tests
{
    /// <summary>0.3: bird economy, cases, hummingbird Vampire Drain, new birds.</summary>
    public class CasesTests
    {
        [Fact]
        public void EveryCaseDropPointsAtRealBirdsAndSkins()
        {
            foreach (var c in CaseCatalog.All)
            {
                Assert.True(c.Price > 0);
                Assert.InRange(c.TotalWeight, 99.9f, 110.1f);
                float sum = 0; foreach (var d in c.Drops) sum += c.Percent(d);
                Assert.InRange(sum, 99.99f, 100.01f);
                foreach (var d in c.Drops)
                {
                    if (d.Bird != null) Assert.True(BirdSpecies.Exists(d.Bird), d.Bird);
                    if (d.Skin != null) Assert.Equal(ShopCategory.Skin, ShopCatalog.Get(d.Skin).Category);
                    if (d.Choices != null) foreach (var k in d.Choices) Assert.NotNull(ShopCatalog.Get(k));
                }
            }
            Assert.Equal(0.055f, CaseCatalog.Get("case_epic").Percent(CaseCatalog.Get("case_epic").Drops[4]), 3);
        }

        [Fact]
        public void EventCasesAreOnSaleOnlyInTheirDates()
        {
            var ny = CaseCatalog.Get("case_newyear"); var hw = CaseCatalog.Get("case_halloween");
            Assert.True(ny.Available(new DateTime(2026, 12, 15)));
            Assert.True(ny.Available(new DateTime(2027, 1, 14)));
            Assert.False(ny.Available(new DateTime(2027, 1, 15)));
            Assert.False(ny.Available(new DateTime(2026, 11, 24)));
            Assert.False(hw.Available(new DateTime(2026, 12, 15)));
            Assert.True(hw.Available(new DateTime(2027, 10, 24)));
            Assert.True(hw.Available(new DateTime(2027, 11, 5)));
            Assert.False(hw.Available(new DateTime(2027, 11, 6)));
            Assert.True(CaseCatalog.Get("case_common").Available(new DateTime(2030, 1, 1)));
        }

        [Fact]
        public void RollsFollowTheTable()
        {
            var c = CaseCatalog.Get("case_epic");
            var rng = new Random(5);
            var n = new Dictionary<CaseDrop, int>();
            const int N = 200000;
            for (int i = 0; i < N; i++) { var d = CaseCatalog.Roll(c, rng); int v; n.TryGetValue(d, out v); n[d] = v + 1; }
            foreach (var d in c.Drops)
            {
                int v; n.TryGetValue(d, out v);
                float pct = v * 100f / N, want = c.Percent(d);
                Assert.InRange(pct, want * 0.85f - 0.05f, want * 1.15f + 0.05f);
            }
        }

        [Fact]
        public void OpeningCostsDiamondsGrantsAndRefundsDuplicates()
        {
            var p = new PlayerProfile { Diamonds = 1000 };
            CaseReward r;
            Assert.Equal(OpenResult.NotAvailable, CaseService.Open(p, "case_halloween", new Random(1), new DateTime(2026, 12, 15), out r));
            Assert.Equal(OpenResult.Opened, CaseService.Open(p, "case_common", new Random(1), new DateTime(2026, 12, 15), out r));
            Assert.NotNull(r);
            Assert.True(p.Diamonds <= 900 + 240);
            var poor = new PlayerProfile { Diamonds = 50 };
            Assert.Equal(OpenResult.NotEnoughDiamonds, CaseService.Open(poor, "case_common", new Random(1), DateTime.Today, out r));
            Assert.Equal(50, poor.Diamonds);
            // a bird drop: first time owned, second time refunded
            var q = new PlayerProfile { Diamonds = 0 };
            var drop = new CaseDrop { Kind = CaseDropKind.Bird, Bird = "phoenix", Weight = 1 };
            var r1 = CaseService.Grant(q, drop, new Random(2));
            Assert.False(r1.Duplicate); Assert.True(BirdEconomy.Owns(q, "phoenix")); Assert.Equal(0, q.Diamonds);
            var r2 = CaseService.Grant(q, drop, new Random(2));
            Assert.True(r2.Duplicate); Assert.Equal(1500, q.Diamonds);
            // bird + skin together
            var r3 = CaseService.Grant(q, CaseCatalog.Get("case_legendary").Drops[2], new Random(3));
            Assert.True(BirdEconomy.Owns(q, "hummingbird")); Assert.True(q.Owns("skin_hummingbird_rainbow")); Assert.False(r3.Duplicate);
            // random birds never give rare or free birds
            var pool = BirdEconomy.RandomBirdPool();
            Assert.DoesNotContain("phoenix", pool); Assert.DoesNotContain("hummingbird", pool); Assert.DoesNotContain("crow", pool);
        }

        [Fact]
        public void BirdShopFreeBirdsAndMigration()
        {
            var p = new PlayerProfile { Diamonds = 300 };
            Assert.True(BirdEconomy.Owns(p, "crow")); Assert.True(BirdEconomy.Owns(p, "flamingo"));
            Assert.False(BirdEconomy.Owns(p, "parrot"));
            Assert.Equal(PurchaseResult.UnknownItem, BirdEconomy.Buy(p, "phoenix")); // cases only
            Assert.Equal(PurchaseResult.Purchased, BirdEconomy.Buy(p, "bullfinch"));
            Assert.Equal(100, p.Diamonds);
            Assert.Equal(PurchaseResult.AlreadyOwned, BirdEconomy.Buy(p, "bullfinch"));
            Assert.Equal(PurchaseResult.NotEnoughDiamonds, BirdEconomy.Buy(p, "falcon"));
            foreach (var id in BirdSpecies.PlayableIds)
                Assert.True(BirdEconomy.IsFree(id) || BirdEconomy.IsCaseOnly(id) || BirdEconomy.PriceOf(id) > 0, id + " has no way to get it");
            var old = new PlayerProfile { SchemaVersion = 1, LastBird = "toucan" };
            BirdEconomy.Migrate(old);
            Assert.True(BirdEconomy.Owns(old, "toucan")); Assert.Equal(3, old.SchemaVersion);
            Assert.Equal(3, new PlayerProfile().SchemaVersion);
            // skins: case-only, equip only on their own bird, one skin at a time
            var shop = new ShopService(p);
            Assert.Equal(PurchaseResult.UnknownItem, shop.Purchase("skin_eagle_acid"));
            p.OwnedItems.Add("skin_eagle_acid"); p.OwnedItems.Add("skin_eagle_pumpkin");
            Assert.False(shop.Equip("parrot", "skin_eagle_acid"));
            Assert.True(shop.Equip("eagle", "skin_eagle_acid")); Assert.True(shop.Equip("eagle", "skin_eagle_pumpkin"));
            Assert.False(shop.IsEquipped("eagle", "skin_eagle_acid"));
            Assert.Equal("skin_eagle_pumpkin", ShopService.AppearanceFor(p, "eagle").Skin);
        }

        [Fact]
        public void NewBirdsAndHummingbirdBuff()
        {
            foreach (var id in new[] { "crow", "flamingo", "bullfinch", "woodpecker", "kiwi", "phoenix" })
            {
                Assert.True(BirdSpecies.Exists(id));
                Assert.Contains(id, BirdSpecies.PlayableIds);
                Assert.True(BirdSpecies.Get(id).Combat.Damage > 0);
            }
            Assert.False(BirdSpecies.Get("kiwi").CanFly);
            var h = BirdSpecies.Get("hummingbird");
            Assert.Equal(AbilityKind.VampireDrain, h.SecondAbility);
            Assert.True(h.HitRadius < h.Radius * 0.6f);
            var ph = BirdSpecies.Get("phoenix");
            foreach (var id in BirdSpecies.PlayableIds) if (id != "phoenix" && id != "ostrich") Assert.True(ph.MaxHp >= BirdSpecies.Get(id).MaxHp, id);
            foreach (var id in BirdSpecies.PlayableIds) if (id != "phoenix") Assert.True(ph.Combat.Damage >= BirdSpecies.Get(id).Combat.Damage, id);
        }

        [Fact]
        public void VampireDrainDrainsAbout15PerSecondFor5Seconds()
        {
            var d = new VampireDrain();
            Assert.True(d.TryStart(7, true));
            Assert.False(d.TryStart(8, true));
            int ticks = 0;
            for (int i = 0; i < 400; i++) ticks += d.Update(1f / 60f);
            Assert.False(d.Active);
            Assert.InRange(ticks * d.DamagePerTick, 70f, 76f);
            Assert.False(d.TryStart(7, true)); // cooldown
            for (int i = 0; i < 60 * 20; i++) d.Update(1f / 60f);
            Assert.True(d.TryStart(7, true));
        }

        [Fact]
        public void HummingbirdBotsDrainInTheArena()
        {
            var world = new FlatWorld();
            var m = new ArenaMatch(MatchMode.Duel, new System.Numerics.Vector3(200, 0, 0), (x, z) => 0f, 3);
            var hs = BirdSpecies.Get("hummingbird"); var ks = BirdSpecies.Get("kiwi");
            var a = m.Add(0, 0, "H", hs, new PlayerController(hs, world, m.Center), new PlayerCombat(hs.Combat), new ArenaBrain(0.9f, 1));
            var b = m.Add(1, 1, "K", ks, new PlayerController(ks, world, m.Center), new PlayerCombat(ks.Combat), new ArenaBrain(0.05f, 2));
            Assert.NotNull(a.Drain); Assert.Null(b.Drain);
            m.PlaceSpawns(); m.State.Start(); m.ResetRound();
            bool drained = false;
            for (int i = 0; i < 30 * 90 && !drained; i++) { m.Update(1f / 30f); if (a.Drain.Active) drained = true; }
            Assert.True(drained, "the hummingbird bot never used Vampire Drain");
        }
    }
}
