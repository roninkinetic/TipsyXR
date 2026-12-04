using System.Reflection;
using NUnit.Framework;
using TipsyXR.Domain;
using TipsyXR.Gameplay;
using UnityEngine;

namespace TipsyXR.Tests
{
    public sealed class PatronTicketTests
    {
        const BindingFlags InstanceMethod = BindingFlags.Instance | BindingFlags.NonPublic;
        const BindingFlags StaticMethod = BindingFlags.Static | BindingFlags.NonPublic;
        GameObject station;
        OrderManager orders;

        [SetUp]
        public void SetUp()
        {
            station = new GameObject("Patron ticket test station");
            orders = station.AddComponent<OrderManager>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(station);

        [Test]
        public void ServingAnotherSeatUpdatesItsTicketAndSharedCashWithoutChangingSelection()
        {
            int changed = 0, scored = 0;
            orders.OrderChanged += () => changed++;
            orders.OrderServed += _ => scored++;
            var first = CreateTicket(orders);
            var second = CreateTicket(orders);
            Display(first);
            var firstRecipe = orders.CurrentRecipe;
            var secondRecipe = RecipeCatalog.Get(Snapshot(second).recipeId);
            Assert.That(firstRecipe.Id, Is.Not.EqualTo(secondRecipe.Id));

            var secondGlass = FilledGlass(secondRecipe);
            Assert.That(Score(secondGlass, second, out var servedSecond), Is.True);
            Assert.That(Snapshot(servedSecond).completed, Is.True);
            Assert.That(orders.CurrentRecipe, Is.SameAs(firstRecipe));
            Assert.That(orders.CurrentOrderComplete, Is.False);
            Assert.That(orders.LastResult, Is.Null);
            Assert.That(orders.ServedCount, Is.EqualTo(1));
            Assert.That(orders.Cash, Is.EqualTo(15));
            Assert.That(secondGlass.Mix.TotalMl, Is.Zero);

            Assert.That(Score(FilledGlass(secondRecipe), servedSecond, out _), Is.False);
            Assert.That(Score(FilledGlass(firstRecipe), first, out var servedFirst), Is.True);
            Assert.That(Snapshot(servedFirst).completed, Is.True);
            Assert.That(orders.ServedCount, Is.EqualTo(2));
            Assert.That(orders.Cash, Is.EqualTo(30));
            Assert.That(changed, Is.Zero);
            Assert.That(scored, Is.EqualTo(2));
        }

        [Test]
        public void ASeatSnapshotAndTheSelectedOrderRestoreWithoutResettingRecipeProgression()
        {
            var first = CreateTicket(orders);
            var second = CreateTicket(orders);
            Display(first);
            var wrongGlass = FilledGlass(RecipeCatalog.Get("golden_shot"));
            Assert.That(Score(wrongGlass, second, out var rejected), Is.True, "The attempted drink should be scored.");
            Assert.That(wrongGlass.Mix.TotalMl, Is.GreaterThan(0f));
            Assert.That(orders.LastResult, Is.Null);
            Assert.That(orders.Cash, Is.Zero);

            var savedSeat = JsonUtility.FromJson<OrderManager.TicketSnapshot>(JsonUtility.ToJson(Snapshot(rejected)));
            var restoreSeat = typeof(OrderManager).GetMethod("TryRestorePatronTicket", StaticMethod);
            object[] restoreArguments = { savedSeat, null };
            Assert.That(restoreSeat.Invoke(null, restoreArguments), Is.True);
            var restoredSeat = Snapshot(restoreArguments[1]);
            Assert.That(restoredSeat.recipeId, Is.EqualTo(savedSeat.recipeId));
            Assert.That(restoredSeat.completed, Is.False);
            Assert.That(restoredSeat.feedback, Is.EqualTo(savedSeat.feedback));
            Assert.That(restoredSeat.lastResult.score, Is.EqualTo(savedSeat.lastResult.score));

            var restoredManager = Child("Resumed service").AddComponent<OrderManager>();
            Assert.That(restoredManager.TryRestoreSnapshot(orders.CaptureSnapshot()), Is.True);
            Assert.That(restoredManager.CurrentRecipe.Id, Is.EqualTo(Snapshot(first).recipeId));
            var next = Snapshot(CreateTicket(restoredManager));
            Assert.That(next.recipeId, Is.Not.EqualTo(Snapshot(first).recipeId));
            Assert.That(next.recipeId, Is.Not.EqualTo(Snapshot(second).recipeId));
        }

        [Test]
        public void AnEmptyBarStillSavesSharedProgressWithoutReturningToTheTutorial()
        {
            var seat = CreateTicket(orders);
            Display(seat);
            Assert.That(Score(FilledGlass(orders.CurrentRecipe), seat, out _), Is.True);
            Display(null);
            Assert.That(orders.CurrentRecipe, Is.Null);
            Assert.That(orders.CaptureSnapshot(), Is.Null);

            var snapshot = (OrderManager.Snapshot)typeof(OrderManager).GetMethod("CaptureShiftSnapshot", InstanceMethod)
                .Invoke(orders, null);
            Assert.That(orders.CurrentRecipe, Is.Null);
            var restored = Child("Empty resumed service").AddComponent<OrderManager>();
            Assert.That(restored.TryRestoreSnapshot(snapshot), Is.True);
            Assert.That(restored.IsGinTutorial, Is.False);
            Assert.That(restored.ServedCount, Is.EqualTo(1));
            Assert.That(restored.Cash, Is.EqualTo(15));
            Assert.That(Snapshot(CreateTicket(restored)).recipeId, Is.Not.EqualTo(Snapshot(seat).recipeId));
        }

        static object CreateTicket(OrderManager manager)
        {
            object[] arguments = { "human", null, false };
            Assert.That(typeof(OrderManager).GetMethod("TryCreatePatronTicket", InstanceMethod).Invoke(manager, arguments), Is.True);
            return arguments[1];
        }

        static OrderManager.TicketSnapshot Snapshot(object ticket) =>
            (OrderManager.TicketSnapshot)typeof(OrderManager).GetMethod("CapturePatronTicket", StaticMethod).Invoke(null, new[] { ticket });

        void Display(object ticket) =>
            typeof(OrderManager).GetMethod("DisplayPatronTicket", InstanceMethod).Invoke(orders, new[] { ticket });

        bool Score(DrinkVessel glass, object ticket, out object updated)
        {
            object[] arguments = { glass, ticket, null, null };
            bool evaluated = (bool)typeof(OrderManager).GetMethod("TryServePatronTicket", InstanceMethod).Invoke(orders, arguments);
            updated = arguments[2];
            return evaluated;
        }

        DrinkVessel FilledGlass(RecipeDefinition recipe)
        {
            var glass = Child("Serving glass").AddComponent<DrinkVessel>();
            glass.Initialize(250f, "shot");
            glass.Grab.CaptureHome();
            foreach (var ingredient in recipe.Ingredients)
                glass.Mix.AddLiquid(ingredient.Key, ingredient.Value * recipe.IdealFillRatio * glass.Mix.CapacityMl);
            foreach (string tag in recipe.ProcessingTags) glass.Mix.AddProcessing(tag);
            glass.Mix.Garnishes.AddRange(recipe.Garnishes);
            glass.Mix.HasIce = recipe.IcePreference == IcePreference.Required;
            return glass;
        }

        GameObject Child(string name)
        {
            var item = new GameObject(name);
            item.transform.SetParent(station.transform);
            return item;
        }
    }
}
