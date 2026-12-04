using System;
using System.Linq;
using NUnit.Framework;
using TipsyXR.Domain;

namespace TipsyXR.Tests
{
    public sealed class DrinkDomainTests
    {
        private static RecipeDefinition GinOrder() => new RecipeDefinition
        {
            Id = "tutorial_gin", DisplayName = "Straight gin", Ingredients = { { "gin", 1f } }
        };

        private static DrinkMix PerfectMix(RecipeDefinition recipe, float capacity = 250f)
        {
            var mix = new DrinkMix(capacity);
            float sum = recipe.Ingredients.Values.Sum();
            foreach (var ingredient in recipe.Ingredients)
                mix.AddLiquid(ingredient.Key, capacity * 0.9f * ingredient.Value / sum);
            mix.Garnishes.AddRange(recipe.Garnishes);
            mix.ProcessingTags.UnionWith(recipe.ProcessingTags);
            mix.HasIce = recipe.IcePreference == IcePreference.Required;
            return mix;
        }

        [Test]
        public void EveryOriginalRecipeHasAUniqueIdAndCanScorePerfectly()
        {
            Assert.That(RecipeCatalog.All.Count, Is.EqualTo(26));
            Assert.That(RecipeCatalog.All.Select(r => r.Id).Distinct().Count(), Is.EqualTo(26));
            foreach (var recipe in RecipeCatalog.All)
                Assert.That(DrinkScorer.Score(PerfectMix(recipe), recipe).Score, Is.EqualTo(1f).Within(0.0001f), recipe.Id);
            Assert.That(RecipeCatalog.Get("  GUM "), Is.SameAs(RecipeCatalog.Get("Gum")));
            Assert.That(RecipeCatalog.Get("unknown"), Is.Null);
        }

        [Test]
        public void DifficultyPoolsAreNestedAndCountOnlyOriginalRecipes()
        {
            var easy = RecipeCatalog.ForDifficulty(RecipeDifficulty.Easy);
            var medium = RecipeCatalog.ForDifficulty(RecipeDifficulty.Medium);
            var hard = RecipeCatalog.ForDifficulty(RecipeDifficulty.Hard);
            var fishOil = RecipeCatalog.Get(RecipeCatalog.FishingRewardId);

            Assert.That(easy, Has.Count.EqualTo(9));
            Assert.That(medium, Has.Count.EqualTo(18));
            Assert.That(hard, Is.SameAs(RecipeCatalog.All));
            Assert.That(hard, Has.Count.EqualTo(26));
            Assert.That(easy, Is.SubsetOf(medium));
            Assert.That(medium, Is.SubsetOf(hard));
            Assert.That(easy, Does.Contain(fishOil));
            Assert.That(easy.All(recipe => recipe.Ingredients.Count <= 2 && !recipe.Ingredients.ContainsKey("blood")), Is.True);
            Assert.That(medium, Does.Contain(RecipeCatalog.Get("rook")));
            Assert.That(medium, Does.Contain(RecipeCatalog.Get("benny_drown")));
            Assert.That(medium, Has.None.EqualTo(RecipeCatalog.Get("the_king_slime")));
        }

        [Test]
        public void ProportionsUseUpstreamToleranceAndExcessFormula()
        {
            var order = RecipeCatalog.Get("golden_shot");
            var withinTolerance = new DrinkMix(250f);
            withinTolerance.AddLiquid("tequila", 126f); // 56% / 44% at 90% fill
            withinTolerance.AddLiquid("whiskey", 99f);
            Assert.That(DrinkScorer.Score(withinTolerance, order).Score, Is.EqualTo(0.875f).Within(0.0001f));

            var outsideTolerance = new DrinkMix(250f);
            outsideTolerance.AddLiquid("tequila", 157.5f); // 70% / 30%
            outsideTolerance.AddLiquid("whiskey", 67.5f);
            float expected = 1f - (0.25f + 0.75f * (0.2f - 0.12f) / (0.5f * 0.65f));
            Assert.That(DrinkScorer.Score(outsideTolerance, order).Score, Is.EqualTo(expected).Within(0.0001f));
        }

        [Test]
        public void HalfOfIdealFillHasOneEighthScore()
        {
            var mix = new DrinkMix(250f);
            mix.AddLiquid("gin", 112.5f);
            var result = DrinkScorer.Score(mix, GinOrder());
            Assert.That(result.FillFactor, Is.EqualTo(0.125f).Within(0.0001f));
            Assert.That(result.Score, Is.EqualTo(0.125f).Within(0.0001f));
            Assert.That(result.IsSatisfactory, Is.False);
        }

        [Test]
        public void MissingProcessingUsesOriginalPenaltyAndSatisfactionThreshold()
        {
            var order = RecipeCatalog.Get("gum");
            var mix = PerfectMix(order);
            mix.ProcessingTags.Clear();
            var result = DrinkScorer.Score(mix, order);
            Assert.That(result.Score, Is.EqualTo(0.55f).Within(0.0001f));
            Assert.That(result.IsSatisfactory, Is.False);
            mix.AddProcessing(" SHAKEN ");
            Assert.That(DrinkScorer.Score(mix, order).Score, Is.EqualTo(1f).Within(0.0001f));
        }

        [Test]
        public void OverflowIsCumulativeAndPenalizedAsCapacityPercentage()
        {
            var mix = new DrinkMix(250f);
            Assert.That(mix.AddLiquid("gin", 275f), Is.EqualTo(250f));
            Assert.That(mix.AddLiquid("gin", 25f), Is.Zero);
            Assert.That(mix.TotalMl, Is.EqualTo(250f));
            Assert.That(mix.OverflowMl, Is.EqualTo(50f));
            Assert.That(mix.OverfillPercent, Is.EqualTo(20f));
            Assert.That(DrinkScorer.Score(mix, GinOrder()).Score, Is.EqualTo(0.76f).Within(0.0001f));
        }

        [Test]
        public void DuplicateGarnishesAndIceAreScoredAndFinishDeductionIsCapped()
        {
            var order = RecipeCatalog.Get("cherry_bomb");
            var mix = PerfectMix(order);
            mix.Garnishes.RemoveAt(0);
            Assert.That(DrinkScorer.Score(mix, order).Score, Is.EqualTo(0.85f).Within(0.0001f));
            mix.Garnishes.AddRange(new[] { "olive", "olive", "olive" });
            Assert.That(DrinkScorer.Score(mix, order).FinishDeduction, Is.EqualTo(0.35f).Within(0.0001f));

            var bishop = RecipeCatalog.Get("bishop");
            var noIce = PerfectMix(bishop);
            noIce.HasIce = false;
            Assert.That(DrinkScorer.Score(noIce, bishop).Score, Is.EqualTo(0.9f).Within(0.0001f));
        }

        [Test]
        public void WrongIngredientsCannotProduceSatisfactoryEmptyOrUnrelatedDrink()
        {
            Assert.That(DrinkScorer.Score(new DrinkMix(), GinOrder()).Score, Is.Zero);
            var mix = new DrinkMix();
            mix.AddLiquid("rum", 225f);
            Assert.That(DrinkScorer.Score(mix, GinOrder()).Score, Is.Zero);
        }

        [Test]
        public void ClearResetsContentsAndSpillsAndRetainsPhysicalCup()
        {
            var mix = new DrinkMix(100f) { GlassType = "shot", HasIce = true };
            mix.AddLiquid("gin", 120f);
            mix.Garnishes.Add("olive");
            mix.AddProcessing("shaken");
            mix.Clear();
            Assert.That(mix.TotalMl, Is.Zero);
            Assert.That(mix.OverflowMl, Is.Zero);
            Assert.That(mix.Garnishes, Is.Empty);
            Assert.That(mix.ProcessingTags, Is.Empty);
            Assert.That(mix.HasIce, Is.False);
            Assert.That(mix.CapacityMl, Is.EqualTo(100f));
            Assert.That(mix.GlassType, Is.EqualTo("shot"));
        }

        [Test]
        public void InvalidVolumesCannotCorruptComposition()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new DrinkMix(float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DrinkMix(0f));
            var mix = new DrinkMix();
            Assert.That(mix.AddLiquid("gin", float.NaN), Is.Zero);
            Assert.That(mix.AddLiquid("gin", float.PositiveInfinity), Is.Zero);
            Assert.That(mix.AddLiquid("gin", -1f), Is.Zero);
            Assert.That(mix.AddLiquid(" ", 20f), Is.Zero);
            Assert.That(mix.TotalMl, Is.Zero);
            Assert.That(mix.OverflowMl, Is.Zero);
        }
    }
}
