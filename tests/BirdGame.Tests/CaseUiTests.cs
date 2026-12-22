using System;
using System.Collections.Generic;
using BirdGame.Content.Cases;
using BirdGame.Content.Models;
using BirdGame.Gameplay;
using BirdGame.Scenes;
using Xunit;

namespace BirdGame.Tests
{
    public class CaseUiTests
    {
        /// <summary>Every name the screens ask the icon renderer for must mean something to it.</summary>
        static bool Known(string what)
        {
            if (what.StartsWith("diamonds") || what == "random_bird" || what == "random_skin") return true;
            if (what.StartsWith("skin_")) return BirdSkins.Exists(what);
            if (what.StartsWith("acc_")) return Array.IndexOf(BirdModels.AccessoryIds, what) >= 0;
            if (what.StartsWith("color_")) return ShopCatalog.Get(what) != null;
            if (what.StartsWith("case_")) return CaseModels.Exists(what);
            return BirdSpecies.Exists(what);
        }

        [Fact]
        public void EveryDropItemAndBirdHasARenderedIcon()
        {
            var bad = new List<string>();
            foreach (var c in CaseCatalog.All)
            {
                if (!Known(c.Id)) bad.Add(c.Id);
                foreach (var d in c.Drops) if (!Known(CasesScene.IconOf(d))) bad.Add(c.Id + ": " + CasesScene.IconOf(d));
            }
            foreach (var it in ShopCatalog.Items) if (!Known(it.Id)) bad.Add(it.Id);
            foreach (var id in BirdSpecies.PlayableIds) if (!Known(id)) bad.Add(id);
            Assert.Empty(bad);
        }

        [Fact]
        public void RarityFollowsTheChanceAndHasAColourAndAName()
        {
            foreach (var c in CaseCatalog.All)
                foreach (var a in c.Drops)
                {
                    int t = CasesScene.Tier(c, a);
                    Assert.InRange(t, 0, BirdEngine.UI.Theme.Rarity.Length - 1);
                    Assert.True(BirdGame.Common.Localization.HasKey("case.rarity_" + t));
                    foreach (var b in c.Drops) if (a.Weight < b.Weight) Assert.True(t >= CasesScene.Tier(c, b), c.Id);
                }
        }

        [Fact]
        public void TheShownChancesAreTheRealOnes()
        {
            var c = CaseCatalog.Get("case_common");
            var rng = new Random(3);
            var count = new Dictionary<CaseDrop, int>();
            const int N = 60000;
            for (int i = 0; i < N; i++) { var d = CaseCatalog.Roll(c, rng); int n; count.TryGetValue(d, out n); count[d] = n + 1; }
            float sum = 0;
            foreach (var d in c.Drops)
            {
                float shown = c.Percent(d); sum += shown;
                int n; count.TryGetValue(d, out n);
                Assert.InRange(100f * n / N, shown - 0.8f, shown + 0.8f);
            }
            Assert.Equal(100f, sum, 2);
        }
    }
}
