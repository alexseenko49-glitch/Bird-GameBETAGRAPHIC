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
        public void RarityBelongsToTheReward()
        {
            Assert.Equal(4, RewardRarity.Of("phoenix"));
            Assert.Equal(4, RewardRarity.Of("hummingbird"));
            Assert.Equal(4, RewardRarity.Of("diamonds:1000"));
            Assert.True(RewardRarity.Of("pigeon") < RewardRarity.Of("eagle"));
            var rng = new Random(1);
            foreach (var c in CaseCatalog.All)
                foreach (var d in c.Drops)
                {
                    Assert.InRange(RewardRarity.Of(CasesScene.IconOf(d)), 0, BirdEngine.UI.Theme.Rarity.Length - 1);
                    var r = CaseService.Grant(new BirdGame.Common.PlayerProfile(), d, rng);
                    int t = RewardRarity.Of(r);
                    Assert.True(BirdGame.Common.Localization.HasKey("case.rarity_" + t));
                    // what the card promised is what the reward shows, unless the card stands for "something random"
                    if (d.Kind == CaseDropKind.Bird || d.Kind == CaseDropKind.Skin || d.Kind == CaseDropKind.Diamonds || d.Kind == CaseDropKind.BirdAndSkin)
                        Assert.Equal(RewardRarity.Of(CasesScene.IconOf(d)), t);
                    if (d.Bird == "hummingbird" || d.Bird == "phoenix") Assert.Equal(4, t);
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
