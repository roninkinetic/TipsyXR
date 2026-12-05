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

        [Test]
        public void MissingOliveOnAnOtherwisePassingDrinkLeavesTheGlassForCorrection()
        {
            Assert.That(orders.SetRecipe("pawn"), Is.True);
            var seat = typeof(OrderManager).GetMethod("CaptureTicket", InstanceMethod).Invoke(orders, null);
            var glass = FilledGlass(orders.CurrentRecipe);
            glass.Mix.Garnishes.Clear();
            Assert.That(DrinkScorer.Score(glass.Mix, orders.CurrentRecipe).IsSatisfactory, Is.True);

            Assert.That(Score(glass, seat, out var rejected), Is.True);
            var rejection = Snapshot(rejected);
            Assert.That(rejection.completed, Is.False);
            Assert.That(rejection.feedback, Does.Contain("Missing 1 olive."));
            Assert.That(glass.Mix.TotalMl, Is.EqualTo(225f));
            Assert.That(orders.Cash, Is.Zero);

            glass.Mix.Garnishes.Add("olive");
            Assert.That(Score(glass, rejected, out var corrected), Is.True);
            Assert.That(Snapshot(corrected).completed, Is.True);
            Assert.That(orders.Cash, Is.EqualTo(15));
            Assert.That(glass.Mix.TotalMl, Is.Zero);
        }

        [Test]
        public void WrongContentsReportMissingAndExtraIngredientsAndGarnishCountsTogether()
        {
            Assert.That(orders.SetRecipe("cherry_bomb"), Is.True);
            var seat = typeof(OrderManager).GetMethod("CaptureTicket", InstanceMethod).Invoke(orders, null);
            var glass = FilledGlass(orders.CurrentRecipe);
            glass.ClearDrink();
            glass.Mix.AddLiquid("spirit", 112.5f);
            glass.Mix.AddLiquid("vodka", 112.5f);
            glass.Mix.Garnishes.AddRange(new[] { "lemon_sliced", "lemon_sliced" });

            Assert.That(Score(glass, seat, out var rejected), Is.True);
            var rejection = Snapshot(rejected);
            Assert.That(rejection.completed, Is.False);
            Assert.That(rejection.feedback, Does.Contain("Missing rum, 2 cherries."));
            Assert.That(rejection.feedback, Does.Contain("Extra vodka, 2 lemon slices."));
            Assert.That(rejection.feedback, Does.Contain("Finish the shaker round."));
            Assert.That(glass.Mix.TotalMl, Is.EqualTo(225f));
        }

        [Test]
        public void AnEmptyGlassAndWrongFillGetSpecificFeedback()
        {
            Assert.That(orders.SetRecipe("golden_shot"), Is.True);
            var seat = typeof(OrderManager).GetMethod("CaptureTicket", InstanceMethod).Invoke(orders, null);
            var glass = FilledGlass(orders.CurrentRecipe);
            glass.ClearDrink();
            Assert.That(Score(glass, seat, out var empty), Is.True);
            Assert.That(Snapshot(empty).completed, Is.False);
            Assert.That(Snapshot(empty).feedback, Does.Contain("The glass is empty."));

            glass.Mix.AddLiquid("tequila", 90f);
            glass.Mix.AddLiquid("whiskey", 35f);
            Assert.That(Score(glass, empty, out var underfilled), Is.True);
            var rejection = Snapshot(underfilled);
            Assert.That(rejection.completed, Is.False);
            Assert.That(rejection.feedback, Does.Contain("tequila 72% (aim 50%)"));
            Assert.That(rejection.feedback, Does.Contain("Fill is 50%. Aim for 90%."));
            Assert.That(orders.Cash, Is.Zero);
        }

        [Test]
        public void WrongGlassAndUnexpectedFinishesBlockASeatWhileOptionalGarnishesAndRatiosCanPass()
        {
            var recipe = new RecipeDefinition { Id = "seat_test", RequiredGlass = "coupe", IcePreference = IcePreference.Forbidden };
            recipe.Ingredients.Add("gin", .5f);
            recipe.Ingredients.Add("rum", .5f);
            recipe.ProcessingTags.Add("spectral");
            recipe.AcceptedGarnishes.Add("olive");
            orders.SetRecipe(recipe);
            var seat = typeof(OrderManager).GetMethod("CaptureTicket", InstanceMethod).Invoke(orders, null);
            var glass = FilledGlass(recipe);
            glass.ClearDrink();
            glass.Mix.AddLiquid("gin", 117f);
            glass.Mix.AddLiquid("rum", 108f);
            glass.Mix.HasIce = true;
            glass.Mix.Garnishes.Add("olive");
            glass.Mix.AddProcessing("shaken");

            Assert.That(Score(glass, seat, out var rejected), Is.True);
            var rejection = Snapshot(rejected);
            Assert.That(rejection.completed, Is.False);
            Assert.That(rejection.feedback, Does.Contain("Use a coupe glass."));
            Assert.That(rejection.feedback, Does.Contain("Extra ice."));
            Assert.That(rejection.feedback, Does.Contain("Missing the spectral finish."));
            Assert.That(rejection.feedback, Does.Contain("Serve this drink mixed."));
            Assert.That(rejection.feedback, Does.Not.Contain("Extra 1 olive"));

            glass.Mix.GlassType = "coupe";
            glass.Mix.HasIce = false;
            glass.Mix.ProcessingTags.Clear();
            glass.Mix.AddProcessing("spectral");
            Assert.That(Score(glass, rejected, out var corrected), Is.True);
            Assert.That(Snapshot(corrected).completed, Is.True);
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
