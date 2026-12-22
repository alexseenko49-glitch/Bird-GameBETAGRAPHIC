using System;
using System.Collections.Generic;
using BirdGame.Common;

namespace BirdGame.Gameplay
{
    /// <summary>
    /// 0.3 bird economy: which birds are free, which are sold for diamonds, which come only from cases.
    /// Owned birds are stored in <see cref="PlayerProfile.OwnedItems"/> as "bird_&lt;id&gt;".
    /// </summary>
    public static class BirdEconomy
    {
        /// <summary>Always owned.</summary>
        public static readonly string[] FreeBirds = { "crow", "flamingo" };
        /// <summary>Only from cases (never sold).</summary>
        public static readonly string[] CaseOnlyBirds = { "hummingbird", "eagle", "pigeon", "penguin", "toucan", "phoenix" };
        /// <summary>Rare birds: excluded from the "random bird" drops.</summary>
        public static readonly string[] RareBirds = { "hummingbird", "phoenix" };
        /// <summary>Shop prices (diamonds): the new 0.3 birds and half of the earlier ones.</summary>
        public static readonly Dictionary<string, int> Prices = new Dictionary<string, int>
        {
            { "parrot", 150 }, { "raven", 180 }, { "ostrich", 250 }, { "falcon", 300 }, { "snowy_owl", 300 },
            { "bullfinch", 200 }, { "woodpecker", 280 }, { "kiwi", 260 },
        };

        public static string ItemId(string bird) { return "bird_" + bird; }
        public static bool IsFree(string bird) { return Array.IndexOf(FreeBirds, bird) >= 0; }
        public static bool IsCaseOnly(string bird) { return Array.IndexOf(CaseOnlyBirds, bird) >= 0; }
        public static bool IsRare(string bird) { return Array.IndexOf(RareBirds, bird) >= 0; }
        public static int PriceOf(string bird) { int p; return Prices.TryGetValue(bird, out p) ? p : 0; }

        public static bool Owns(PlayerProfile p, string bird) { return IsFree(bird) || (p != null && p.Owns(ItemId(bird))); }

        public static void Grant(PlayerProfile p, string bird) { if (!Owns(p, bird)) p.OwnedItems.Add(ItemId(bird)); }

        public static PurchaseResult Buy(PlayerProfile p, string bird)
        {
            if (Owns(p, bird)) return PurchaseResult.AlreadyOwned;
            int price = PriceOf(bird);
            if (price <= 0 || !BirdSpecies.Exists(bird)) return PurchaseResult.UnknownItem;
            if (p.Diamonds < price) return PurchaseResult.NotEnoughDiamonds;
            p.Diamonds -= price;
            Grant(p, bird);
            return PurchaseResult.Purchased;
        }

        /// <summary>Diamonds paid back when a case drops a bird the player already has.</summary>
        public static int DuplicateRefund(string bird)
        {
            if (bird == "phoenix") return 1500;
            if (bird == "hummingbird") return 400;
            int price = PriceOf(bird);
            return price > 0 ? price / 2 : 120;
        }

        /// <summary>Non-free, non-rare birds (the "random bird" case drop pool).</summary>
        public static List<string> RandomBirdPool()
        {
            var l = new List<string>();
            foreach (var id in BirdSpecies.PlayableIds) if (!IsFree(id) && !IsRare(id)) l.Add(id);
            return l;
        }

        /// <summary>Profiles from before 0.3 (when every bird was free) keep the bird they played last; the default bird becomes the crow.</summary>
        public static void Migrate(PlayerProfile p)
        {
            if (p.SchemaVersion >= 3) return;
            if (BirdSpecies.Exists(p.LastBird) && !IsFree(p.LastBird)) Grant(p, p.LastBird);
            p.SchemaVersion = 3;
        }

        /// <summary>Ranked / Duel: diamonds for a won match (5..50).</summary>
        public static int RollWinDiamonds(Random rng) { return rng.Next(5, 51); }
    }

    /// <summary>
    /// Rarity shown for a reward (label, colour, light): 0 common, 1 uncommon, 2 rare, 3 epic, 4 legendary. It belongs to the thing itself and is
    /// the same in every case; the chance is always shown as a number next to it.
    /// </summary>
    public static class RewardRarity
    {
        static readonly Dictionary<string, int> Fixed = new Dictionary<string, int>
        {
            { "pigeon", 1 }, { "penguin", 2 }, { "eagle", 3 }, { "toucan", 3 },
            { "skin_eagle_acid", 2 }, { "skin_eagle_newyear", 2 }, { "skin_penguin_newyear", 2 }, { "skin_pigeon_ghost", 2 },
            { "skin_crow_zombie", 3 }, { "skin_woodpecker_robot", 3 }, { "skin_eagle_pumpkin", 3 },
        };

        /// <param name="id">Bird, skin, colour or accessory id, "diamonds:N", "random_bird" or "random_skin".</param>
        public static int Of(string id)
        {
            int t;
            if (Fixed.TryGetValue(id, out t)) return t;
            if (id == "random_skin") return 0;
            if (id == "random_bird") return 2;
            if (id.StartsWith("diamonds")) { int n; return id.Length > 9 && int.TryParse(id.Substring(9), out n) && n >= 1000 ? 4 : 2; }
            if (BirdEconomy.IsRare(id)) return 4;
            var it = ShopCatalog.Get(id);
            if (it != null)
            {
                if (it.Category == ShopCategory.Skin) return BirdEconomy.IsRare(it.Bird) ? 4 : 3;
                return it.Price >= 60 ? 4 : it.Price >= 45 ? 3 : it.Price >= 30 ? 2 : 0;
            }
            return BirdEconomy.PriceOf(id) >= 250 ? 2 : BirdEconomy.IsFree(id) ? 0 : 1;
        }

        public static int Of(CaseReward r) { return Of(r.ItemId ?? r.Bird ?? "diamonds:" + r.Drop.Diamonds); }
    }

    public enum CaseDropKind { RandomCosmetic, Skin, Bird, Diamonds, RandomBird, BirdAndSkin, SkinChoice }

    public sealed class CaseDrop
    {
        public float Weight;
        public CaseDropKind Kind;
        /// <summary>Bird id / skin id; for SkinChoice: one of these skins at random; for BirdAndSkin: Bird + Skin.</summary>
        public string Bird, Skin;
        public string[] Choices;
        public int Diamonds;
    }

    public sealed class CaseDef
    {
        public string Id;
        public int Price;
        /// <summary>Event cases: on sale only in [From, To] (inclusive, local date). Null = always.</summary>
        public DateTime? From, To;
        public readonly List<CaseDrop> Drops = new List<CaseDrop>();
        public string NameKey { get { return "case." + Id; } }
        public string Icon { get { return "textures/ui/cases/" + Id + ".png"; } }
        public bool IsEvent { get { return From.HasValue; } }
        public bool Available(DateTime today) { return !From.HasValue || (today.Date >= From.Value.Date && today.Date <= To.Value.Date); }
        public float TotalWeight { get { float t = 0; foreach (var d in Drops) t += d.Weight; return t; } }
        /// <summary>Chance of a drop in % (weights are normalised, so tables that add up to more than 100 % still work).</summary>
        public float Percent(CaseDrop d) { return d.Weight / TotalWeight * 100f; }
    }

    public sealed class CaseReward
    {
        public CaseDropKind Kind;
        public string Bird, ItemId;
        public int Diamonds;
        /// <summary>The bird/item was already owned: Diamonds holds the refund.</summary>
        public bool Duplicate;
        public CaseDrop Drop;
    }

    public static class CaseCatalog
    {
        static CaseDrop Cos(float w) { return new CaseDrop { Weight = w, Kind = CaseDropKind.RandomCosmetic }; }
        static CaseDrop Bird(float w, string b) { return new CaseDrop { Weight = w, Kind = CaseDropKind.Bird, Bird = b }; }
        static CaseDrop SkinD(float w, string s) { return new CaseDrop { Weight = w, Kind = CaseDropKind.Skin, Skin = s }; }
        static CaseDrop Dia(float w, int n) { return new CaseDrop { Weight = w, Kind = CaseDropKind.Diamonds, Diamonds = n }; }
        static CaseDrop RandBird(float w) { return new CaseDrop { Weight = w, Kind = CaseDropKind.RandomBird }; }
        static CaseDef Case(string id, int price, params CaseDrop[] drops) { var c = new CaseDef { Id = id, Price = price }; c.Drops.AddRange(drops); return c; }

        public static readonly List<CaseDef> All = new List<CaseDef>
        {
            Case("case_common", 100, Cos(72f), Bird(4f, "eagle"), Bird(23f, "pigeon"), SkinD(1f, "skin_hummingbird_galaxy"), Dia(0.7f, 240), Bird(0.3f, "hummingbird")),
            Case("case_uncommon", 200, Cos(43f), SkinD(34f, "skin_eagle_acid"), Bird(32.5f, "penguin"), Bird(0.5f, "hummingbird")),
            Case("case_epic", 400, Bird(50f, "penguin"), Bird(45f, "eagle"), SkinD(4f, "skin_woodpecker_robot"), Bird(0.945f, "hummingbird"), Bird(0.055f, "phoenix")),
            Case("case_mythic", 800, RandBird(85f), SkinD(10f, "skin_hummingbird_bee"), Bird(4.7f, "hummingbird"), Bird(0.3f, "phoenix")),
            Case("case_legendary", 1500, RandBird(75f), Bird(10f, "hummingbird"),
                new CaseDrop { Weight = 5f, Kind = CaseDropKind.BirdAndSkin, Bird = "hummingbird", Skin = "skin_hummingbird_rainbow" }, Dia(9f, 1000), Bird(1f, "phoenix")),
            Event(Case("case_newyear", 500,
                new CaseDrop { Weight = 70f, Kind = CaseDropKind.SkinChoice, Choices = new[] { "skin_eagle_newyear", "skin_penguin_newyear" } },
                SkinD(20f, "skin_hummingbird_santa"), Bird(8.5f, "hummingbird"), Bird(1.5f, "phoenix")), new DateTime(2026, 11, 25), new DateTime(2027, 1, 14)),
            Event(Case("case_halloween", 500, SkinD(45f, "skin_pigeon_ghost"), Bird(20f, "hummingbird"), Bird(5f, "phoenix"),
                SkinD(27.5f, "skin_crow_zombie"), SkinD(2.5f, "skin_eagle_pumpkin")), new DateTime(2027, 10, 24), new DateTime(2027, 11, 5)),
        };

        static CaseDef Event(CaseDef c, DateTime from, DateTime to) { c.From = from; c.To = to; return c; }

        public static CaseDef Get(string id) { foreach (var c in All) if (c.Id == id) return c; return null; }

        /// <summary>Picks a drop by weight (pure, for tests).</summary>
        public static CaseDrop Roll(CaseDef c, Random rng)
        {
            double x = rng.NextDouble() * c.TotalWeight;
            foreach (var d in c.Drops) { x -= d.Weight; if (x < 0) return d; }
            return c.Drops[c.Drops.Count - 1];
        }
    }

    public enum OpenResult { Opened, NotEnoughDiamonds, NotAvailable, UnknownCase }

    /// <summary>Buying and opening cases on the local profile.</summary>
    public static class CaseService
    {
        public const int SkinDuplicateRefund = 40;
        public const int CosmeticDuplicateRefund = 20;

        public static OpenResult Open(PlayerProfile p, string caseId, Random rng, DateTime today, out CaseReward reward)
        {
            reward = null;
            var c = CaseCatalog.Get(caseId);
            if (c == null) return OpenResult.UnknownCase;
            if (!c.Available(today)) return OpenResult.NotAvailable;
            if (p.Diamonds < c.Price) return OpenResult.NotEnoughDiamonds;
            p.Diamonds -= c.Price;
            reward = Grant(p, CaseCatalog.Roll(c, rng), rng);
            p.AddStat("cases_opened", 1);
            return OpenResult.Opened;
        }

        /// <summary>Gives the player one drop (duplicates are paid back in diamonds).</summary>
        public static CaseReward Grant(PlayerProfile p, CaseDrop d, Random rng)
        {
            var r = new CaseReward { Kind = d.Kind, Drop = d };
            switch (d.Kind)
            {
                case CaseDropKind.Diamonds: r.Diamonds = d.Diamonds; break;
                case CaseDropKind.Bird: GiveBird(p, d.Bird, r); break;
                case CaseDropKind.RandomBird:
                    {
                        var pool = BirdEconomy.RandomBirdPool();
                        var notOwned = pool.FindAll(b => !BirdEconomy.Owns(p, b));
                        var from = notOwned.Count > 0 && rng.NextDouble() < 0.6 ? notOwned : pool; // a fair chance of something new
                        GiveBird(p, from[rng.Next(from.Count)], r);
                        break;
                    }
                case CaseDropKind.Skin: GiveItem(p, d.Skin, r, SkinDuplicateRefund); break;
                case CaseDropKind.SkinChoice: GiveItem(p, d.Choices[rng.Next(d.Choices.Length)], r, SkinDuplicateRefund); break;
                case CaseDropKind.BirdAndSkin:
                    {
                        GiveBird(p, d.Bird, r);
                        int refund = r.Diamonds; bool dup = r.Duplicate;
                        GiveItem(p, d.Skin, r, SkinDuplicateRefund);
                        r.Bird = d.Bird; r.Diamonds += refund; r.Duplicate = dup && r.Duplicate;
                        break;
                    }
                default:
                    {
                        // a random feather color / accessory the player does not have yet (else a small refund)
                        var pool = new List<ShopItem>();
                        foreach (var it in ShopCatalog.Items) if (it.Category != ShopCategory.Skin && !p.Owns(it.Id)) pool.Add(it);
                        if (pool.Count == 0) { r.Duplicate = true; r.Diamonds = CosmeticDuplicateRefund; r.ItemId = ShopCatalog.Items[rng.Next(16)].Id; }
                        else GiveItem(p, pool[rng.Next(pool.Count)].Id, r, CosmeticDuplicateRefund);
                        break;
                    }
            }
            p.Diamonds += r.Diamonds;
            return r;
        }

        static void GiveBird(PlayerProfile p, string bird, CaseReward r)
        {
            r.Bird = bird;
            if (BirdEconomy.Owns(p, bird)) { r.Duplicate = true; r.Diamonds = BirdEconomy.DuplicateRefund(bird); }
            else BirdEconomy.Grant(p, bird);
        }

        static void GiveItem(PlayerProfile p, string id, CaseReward r, int refund)
        {
            r.ItemId = id;
            var it = ShopCatalog.Get(id);
            if (it != null && it.Bird != null) r.Bird = it.Bird;
            if (p.Owns(id)) { r.Duplicate = true; r.Diamonds = refund; }
            else p.OwnedItems.Add(id);
        }
    }
}
