using NUnit.Framework;
using TipsyXR.Domain;
using TipsyXR.Gameplay;
using UnityEngine;

namespace TipsyXR.Tests
{
    public sealed class ShiftCheckpointTests
    {
        [Test]
        public void RoundTripKeepsDrinkFinishesOverflowAndBottleStock()
        {
            var original = new DrinkMix(250f);
            original.AddLiquid("spirit", 125f);
            original.AddLiquid("rum", 150f);
            original.HasIce = true;
            original.Garnishes.AddRange(new[] { "cherry", "cherry" });
            original.AddProcessing("shaken");
            var state = new ShiftCheckpoint
            {
                Version = ShiftCheckpoint.CurrentVersion,
                Order = new OrderManager.Snapshot { recipeId = "cherry_bomb" },
                Drink = ShiftCheckpoint.DrinkState.Capture(original),
                BottleStock = new[] { new ShiftCheckpoint.Amount("blood", 71f) },
                FishOrderWaiting = true
            };

            Assert.That(ShiftCheckpoint.TryDecode(JsonUtility.ToJson(state), out var restored), Is.True);
            var glass = new DrinkMix(250f) { GlassType = "shot" };
            restored.Drink.Restore(glass);
            Assert.That(glass.GlassType, Is.EqualTo("shot"));
            Assert.That(glass.TotalMl, Is.EqualTo(250f));
            Assert.That(glass.Ingredients["rum"], Is.EqualTo(125f));
            Assert.That(glass.OverflowMl, Is.EqualTo(25f));
            Assert.That(glass.Garnishes, Is.EqualTo(new[] { "cherry", "cherry" }));
            Assert.That(glass.ProcessingTags, Does.Contain("shaken"));
            Assert.That(glass.HasIce, Is.True);
            Assert.That(restored.BottleStock[0].Ml, Is.EqualTo(71f));
            Assert.That(restored.FishOrderWaiting, Is.True);
        }

        [Test]
        public void ShakerContentsCutFruitAndSeatedPatronsRoundTripWithoutReplacingTheActiveGlass()
        {
            var glass = new DrinkMix(250f);
            glass.AddLiquid("gin", 45f);
            var shaker = new DrinkMix(250f);
            shaker.AddLiquid("rum", 36f);
            shaker.AddLiquid("gin", 54f);
            shaker.AddProcessing("shaken");
            var saved = new ShiftCheckpoint
            {
                Version = ShiftCheckpoint.CurrentVersion,
                Order = new OrderManager.Snapshot { recipeId = "gum" },
                Drink = ShiftCheckpoint.DrinkState.Capture(glass),
                Shaker = ShiftCheckpoint.DrinkState.Capture(shaker),
                CutFruit = new[] { "lemon_half", "lemon_sliced" },
                PatronId = "sanji",
                SeatedPatronIds = new[] { null, "sanji", "scott", "cesti" },
                ActivePatronSeat = 1,
                WaitingPatronIn = 2.5f
            };

            Assert.That(ShiftCheckpoint.TryDecode(JsonUtility.ToJson(saved), out var restored), Is.True);
            glass.Clear();
            shaker.Clear();
            restored.Drink.Restore(glass);
            restored.Shaker.Restore(shaker);
            Assert.That(glass.TotalMl, Is.EqualTo(45f));
            Assert.That(glass.ProcessingTags, Is.Empty);
            Assert.That(shaker.TotalMl, Is.EqualTo(90f));
            Assert.That(shaker.Ingredients["rum"], Is.EqualTo(36f));
            Assert.That(shaker.ProcessingTags, Does.Contain("shaken"));
            Assert.That(restored.CutFruit, Is.EqualTo(new[] { "lemon_half", "lemon_sliced" }));
            Assert.That(restored.SeatedPatronIds[0], Is.Null.Or.Empty);
            Assert.That(restored.SeatedPatronIds[restored.ActivePatronSeat], Is.EqualTo(restored.PatronId));
            Assert.That(restored.SeatedPatronIds[3], Is.EqualTo("cesti"));
            Assert.That(restored.WaitingPatronIn, Is.EqualTo(2.5f));
        }

        [TestCase("")]
        [TestCase("broken save")]
        [TestCase("{\"Order\":{}}")]
        [TestCase("{\"Version\":999,\"Order\":{}}")]
        [TestCase("{\"Version\":1}")]
        public void MissingInvalidAndFutureCheckpointsDoNotReplaceTheCurrentShift(string json)
        {
            Assert.That(ShiftCheckpoint.TryDecode(json, out var restored), Is.False);
            Assert.That(restored, Is.Null);
        }

        [Test]
        public void RestoringPartiallyUsedSupplyDoesNotShrinkRefillCapacity()
        {
            var host = new GameObject("House bottle");
            try
            {
                var bottle = host.AddComponent<PourBottle>();
                bottle.RemainingMl = 900f;
                bottle.RestoreSupply(25f);
                Assert.That(bottle.RemainingMl, Is.EqualTo(25f));
                bottle.RestoreSupply(float.PositiveInfinity);
                Assert.That(bottle.RemainingMl, Is.EqualTo(25f));
                bottle.Refill();
                Assert.That(bottle.RemainingMl, Is.EqualTo(900f));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
