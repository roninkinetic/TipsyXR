using System.Collections.Generic;
using NUnit.Framework;
using TipsyXR.Domain;
using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Tests
{
    public sealed class PatronTutorialTests
    {
        const string SeenKey = "TipsyXR.Tutorial.FirstPatron.v1";
        GameObject scene;
        OrderManager orders;
        DrinkVessel glass, shaker;
        PourBottle gin, rum;
        PatronTutorial lesson;
        bool hadOverride;
        int seenOverride;

        [SetUp]
        public void SetUp()
        {
            hadOverride = PlayerPrefs.HasKey(SeenKey);
            seenOverride = PlayerPrefs.GetInt(SeenKey);
            PlayerPrefs.DeleteKey(SeenKey);
            scene = new GameObject("Practice bar");
            orders = scene.AddComponent<OrderManager>();
            glass = Child("Glass").AddComponent<DrinkVessel>();
            glass.Initialize(250f, "shot");
            glass.Grab.CaptureHome();
            gin = Child("Gin").AddComponent<PourBottle>();
            rum = Child("Rum").AddComponent<PourBottle>();
            shaker = Child("Shaker").AddComponent<DrinkVessel>();
            shaker.Initialize(250f, "shaker", isShaker: true);
            lesson = scene.AddComponent<PatronTutorial>();
            lesson.Configure(orders, glass, gin, rum, controllerMode: true);
            lesson.UseShaker(shaker);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(scene);
            if (hadOverride) PlayerPrefs.SetInt(SeenKey, seenOverride);
            else PlayerPrefs.DeleteKey(SeenKey);
            PlayerPrefs.Save();
        }

        [Test]
        public void FirstOrderGuidesFillingShakingReturningGarnishingAndServing()
        {
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.Greeting));
            Assert.That(orders.IsGinTutorial, Is.True);
            Assert.That(lesson.Body, Does.Contain("index finger"));
            lesson.Continue();
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.FindIngredients));
            Assert.That(lesson.Body, Does.Contain("middle finger"));

            var hand = Child("Hand").AddComponent<XRHand>();
            Assert.That(hand.TryGrab(gin.GetComponent<Grabbable>()), Is.True);
            lesson.Synchronize();
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.FillShaker));

            FillBlend(shaker);
            lesson.Synchronize();
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.Shake));
            Assert.That(lesson.Body, Does.Contain("green zone"));
            shaker.Mix.AddProcessing("shaken");
            lesson.Synchronize();
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.PourBack));

            shaker.ClearDrink();
            FillBlend(glass);
            glass.Mix.AddProcessing("shaken");
            lesson.Synchronize();
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.AddLemon));
            Assert.That(lesson.Body, Does.Contain("from the board"));
            glass.Mix.Garnishes.Add("lemon_sliced");
            lesson.Synchronize();
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.Serve));
            Assert.That(lesson.Body, Does.Contain("over SERVE"));
            Assert.That(PlayerPrefs.HasKey(SeenKey), Is.False, "Pouring alone does not finish the lesson.");

            Assert.That(orders.Submit(glass), Is.True);
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.Complete));
            Assert.That(orders.Cash, Is.EqualTo(15));
            Assert.That(PlayerPrefs.GetInt(SeenKey), Is.EqualTo(1));
            lesson.Continue();
            Assert.That(lesson.Visible, Is.False);
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("gum"));
        }

        [Test]
        public void DesktopLessonTeachesMouseGrabAndKeyboardPour()
        {
            lesson.Configure(orders, glass, gin, rum, controllerMode: false);
            lesson.Continue();
            Assert.That(lesson.Body, Does.Contain("Click and hold"));

            var hand = Child("Desktop hand").AddComponent<XRHand>();
            Assert.That(hand.TryGrab(gin.GetComponent<Grabbable>()), Is.True);
            lesson.Synchronize();
            Assert.That(lesson.Body, Does.Contain("Hold T to pour"));
        }

        [Test]
        public void UnsuitableDrinkOffersRetryWithoutMarkingTheLessonSeen()
        {
            lesson.Continue();
            glass.Mix.AddLiquid("rum", 225f);
            Assert.That(orders.Submit(glass), Is.False);
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.FindIngredients));
            Assert.That(lesson.Body, Does.Contain("RESET DRINK"));
            Assert.That(PlayerPrefs.HasKey(SeenKey), Is.False);

            glass.ClearDrink();
            lesson.Synchronize();
            Assert.That(lesson.Body, Does.Not.Contain("RESET DRINK"));
            FinishFirstDrink(glass);
            Assert.That(orders.Submit(glass), Is.True);
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.Complete));
        }

        [Test]
        public void HidingTheGuideKeepsTheMandatoryFirstTicketAndReplayCanBeExited()
        {
            lesson.Skip();
            Assert.That(lesson.Visible, Is.False);
            Assert.That(PlayerPrefs.HasKey(SeenKey), Is.False);
            orders.NextOrder();
            Assert.That(orders.IsGinTutorial, Is.True);
            FinishFirstDrink(glass);
            Assert.That(orders.Submit(glass), Is.True);
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.Complete));
            lesson.Continue();
            Assert.That(lesson.Visible, Is.False);
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("gum"));

            Assert.That(orders.SetRecipe("golden_shot"), Is.True);
            lesson.Replay();
            Assert.That(orders.IsGinTutorial, Is.True);
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.Greeting));
            lesson.Skip();
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("golden_shot"));
        }

        [TestCase(false, true, "Shake the drink")]
        [TestCase(true, false, "Cut a lemon slice")]
        public void FirstTicketCannotPassWithoutBothRequiredActions(bool shaken, bool sliced, string instruction)
        {
            orders.Display = Child("Ticket").AddComponent<TextMesh>();
            orders.RefreshDisplay();
            FillBlend(glass);
            if (shaken) glass.Mix.AddProcessing("shaken");
            if (sliced) glass.Mix.Garnishes.Add("lemon_sliced");
            Assert.That(orders.Display.text, Does.Contain("SHAKEN"));
            Assert.That(orders.Display.text, Does.Contain("lemon sliced"));
            Assert.That(orders.Submit(glass), Is.False);
            Assert.That(orders.LastResult.IsSatisfactory, Is.False);
            Assert.That(orders.Display.text, Does.Contain(instruction));
            Assert.That(orders.Cash, Is.Zero);
        }

        [Test]
        public void OrderTicketClassifiesRecipesAndCallsOutRequiredIce()
        {
            orders.Display = Child("Ticket").AddComponent<TextMesh>();
            Assert.That(orders.SetRecipe("golden_shot"), Is.True);
            Assert.That(orders.Display.text, Does.Contain("MIXED"));
            Assert.That(orders.Display.text, Does.Not.Contain("SHAKEN"));

            Assert.That(orders.SetRecipe("bishop"), Is.True);
            Assert.That(orders.Display.text, Does.Contain("SHAKEN"));
            Assert.That(orders.Display.text, Does.Contain("+ ice"));
        }

        [Test]
        public void ReplayRestoresACompletedReceiptWithoutAnotherPayout()
        {
            StartRegularService();
            orders.SetRecipe("golden_shot");
            glass.Mix.AddLiquid("tequila", 112.5f);
            glass.Mix.AddLiquid("whiskey", 112.5f);
            Assert.That(orders.Submit(glass), Is.True);
            int payout = orders.Cash;

            lesson.Replay();
            Assert.That(orders.IsPractice, Is.True);
            Assert.That(orders.CaptureSnapshot(), Is.Null);
            FinishFirstDrink(glass);
            Assert.That(orders.Submit(glass), Is.True);
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.Complete));
            Assert.That(orders.Cash, Is.EqualTo(payout));
            Assert.That(orders.ServedCount, Is.EqualTo(1));
            lesson.Continue();
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("golden_shot"));
            Assert.That(orders.CurrentOrderComplete, Is.True);
            Assert.That(orders.IsPractice, Is.False);

            glass.Mix.AddLiquid("tequila", 112.5f);
            glass.Mix.AddLiquid("whiskey", 112.5f);
            Assert.That(orders.Submit(glass), Is.False);
            Assert.That(orders.Cash, Is.EqualTo(payout));
        }

        [Test]
        public void ReplayKeepsTheLiveDrinkAndItsFinishesWhenReturningToTheTicket()
        {
            StartRegularService();
            orders.SetRecipe("cherry_bomb");
            glass.Mix.AddLiquid("spirit", 150f);
            glass.Mix.AddLiquid("rum", 105f);
            glass.Mix.AddProcessing("shaken");
            glass.Mix.Garnishes.Add("cherry");
            glass.Mix.Garnishes.Add("cherry");
            glass.Mix.HasIce = true;

            lesson.Replay();
            Assert.That(glass.Mix.TotalMl, Is.Zero);
            Assert.That(glass.Mix.Garnishes, Is.Empty);
            glass.Mix.AddLiquid("gin", 110f);
            lesson.Skip();

            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("cherry_bomb"));
            Assert.That(orders.CurrentOrderComplete, Is.False);
            Assert.That(glass.Mix.Ingredients.Keys, Is.EqualTo(new[] { "spirit", "rum" }));
            Assert.That(glass.Mix.Ingredients["spirit"], Is.EqualTo(150f));
            Assert.That(glass.Mix.Ingredients["rum"], Is.EqualTo(100f));
            Assert.That(glass.Mix.OverflowMl, Is.EqualTo(5f));
            Assert.That(glass.Mix.ProcessingTags, Does.Contain("shaken"));
            Assert.That(glass.Mix.Garnishes, Is.EqualTo(new[] { "cherry", "cherry" }));
            Assert.That(glass.Mix.HasIce, Is.True);
        }

        [Test]
        public void HidingTheGuideKeepsTheFirstDrinkInProgress()
        {
            glass.Mix.AddLiquid("gin", 30f);
            lesson.Skip();

            Assert.That(orders.IsGinTutorial, Is.True);
            Assert.That(glass.Mix.TotalMl, Is.EqualTo(30f));
        }

        [Test]
        public void RegularServiceRespectsSpeciesAndResumesAfterAFishingOrder()
        {
            StartRegularService();
            orders.SetRecipe("exorcist");
            orders.NextOrder("human");
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("ginger"));
            orders.SetRecipe("fish_oil");
            orders.NextOrder("Human");
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("the_old_man"));
            orders.SetRecipe("exorcist");
            orders.NextOrder("Vampire");
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("benny_drown"));
        }

        [Test]
        public void DeferredSpeciesOrdersSurviveFishingAndResumeTheRegularCatalog()
        {
            StartRegularService();
            orders.SetRecipe("exorcist");
            orders.NextOrder("human");
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("ginger"));

            orders.SetRecipe("fish_oil");
            orders.NextOrder("vampire");
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("benny_drown"));
            orders.NextOrder("human");
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("the_old_man"));
            orders.NextOrder("vampire");
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("charlie_charlie"));
            orders.NextOrder("vampire");
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("martini"));
        }

        [Test]
        public void DifficultyDefersPreviouslyQueuedSpeciesRecipesUntilTheyAreEligible()
        {
            StartRegularService();
            orders.SetRecipe("exorcist");
            orders.NextOrder("human");
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("ginger"));

            Assert.That(orders.SetDifficulty(RecipeDifficulty.Easy), Is.True);
            orders.NextOrder("vampire");
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("the_old_man"));
            orders.SetDifficulty(RecipeDifficulty.Medium);
            orders.NextOrder("vampire");
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("benny_drown"));
            orders.NextOrder("vampire");
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("martini"));

            orders.SetDifficulty(RecipeDifficulty.Hard);
            orders.NextOrder("vampire");
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("charlie_charlie"));
        }

        [Test]
        public void EasyRotationKeepsFishOilAsARewardAndResumesAfterIt()
        {
            orders.SetDifficulty(RecipeDifficulty.Easy);
            StartRegularService();
            var regularIds = new HashSet<string>();
            for (int index = 0; index < 8; index++)
            {
                Assert.That(regularIds.Add(orders.CurrentRecipe.Id), Is.True);
                Assert.That(orders.CurrentRecipe.MinimumDifficulty, Is.EqualTo(RecipeDifficulty.Easy));
                if (index < 7) orders.NextOrder("human");
            }
            Assert.That(regularIds, Does.Not.Contain(RecipeCatalog.FishingRewardId));
            Assert.That(orders.SetRecipe(RecipeCatalog.FishingRewardId), Is.True);
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo(RecipeCatalog.FishingRewardId));
            orders.NextOrder("human");
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("gum"));
        }

        [Test]
        public void ChangedDifficultyKeepsTheCurrentTicketThroughSaveAndAppliesToTheNextOne()
        {
            StartRegularService();
            Assert.That(orders.SetRecipe("bingo"), Is.True);
            Assert.That(orders.SetDifficulty(RecipeDifficulty.Easy), Is.True);
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("bingo"));
            var snapshot = JsonUtility.FromJson<OrderManager.Snapshot>(JsonUtility.ToJson(orders.CaptureSnapshot()));
            var restored = Child("Restored order").AddComponent<OrderManager>();

            Assert.That(restored.TryRestoreSnapshot(snapshot), Is.True);
            Assert.That(restored.Difficulty, Is.EqualTo(RecipeDifficulty.Easy));
            Assert.That(restored.CurrentRecipe.Id, Is.EqualTo("bingo"));
            restored.NextOrder("human");
            Assert.That(restored.CurrentRecipe.Id, Is.EqualTo("gum"));
            Assert.That(restored.TryRestoreSnapshot(new OrderManager.Snapshot { recipeId = "bingo" }), Is.True);
            Assert.That(restored.Difficulty, Is.EqualTo(RecipeDifficulty.Easy));
        }

        [Test]
        public void SavedReceiptAndDeferredOrdersResumeAcrossJsonRoundTrip()
        {
            StartRegularService();
            orders.SetRecipe("exorcist");
            orders.NextOrder("human");
            orders.SetRecipe("fish_oil");
            glass.Mix.AddLiquid("tequila", 112.5f);
            glass.Mix.AddLiquid("whiskey", 112.5f);
            glass.Mix.Garnishes.Add("olive");
            Assert.That(orders.Submit(glass), Is.True);

            var restored = Child("Restored orders").AddComponent<OrderManager>();
            restored.Display = Child("Receipt").AddComponent<TextMesh>();
            var snapshot = JsonUtility.FromJson<OrderManager.Snapshot>(JsonUtility.ToJson(orders.CaptureSnapshot()));
            Assert.That(restored.TryRestoreSnapshot(snapshot), Is.True);
            Assert.That(restored.CurrentRecipe.Id, Is.EqualTo("fish_oil"));
            Assert.That(restored.CurrentOrderComplete, Is.True);
            Assert.That(restored.LastResult.Score, Is.EqualTo(1f));
            Assert.That(restored.Cash, Is.EqualTo(15));
            Assert.That(restored.ServedCount, Is.EqualTo(1));
            Assert.That(restored.Display.text, Does.Contain("+$15"));
            glass.Mix.AddLiquid("tequila", 100f);
            Assert.That(restored.Submit(glass), Is.False);

            restored.NextOrder("vampire");
            Assert.That(restored.CurrentRecipe.Id, Is.EqualTo("benny_drown"));
            restored.NextOrder("human");
            Assert.That(restored.CurrentRecipe.Id, Is.EqualTo("the_old_man"));
        }

        [Test]
        public void SavedCompletedTutorialContinuesToServiceWithoutDependingOnPrefs()
        {
            FinishFirstDrink(glass);
            Assert.That(orders.Submit(glass), Is.True);
            var snapshot = orders.CaptureSnapshot();
            PlayerPrefs.DeleteKey(SeenKey);

            Assert.That(orders.TryRestoreSnapshot(snapshot), Is.True);
            lesson.Configure(orders, glass, gin, rum, controllerMode: true);

            Assert.That(lesson.Visible, Is.False);
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("gum"));
            Assert.That(orders.Cash, Is.EqualTo(15));
            Assert.That(orders.ServedCount, Is.EqualTo(1));
        }

        [Test]
        public void SavedRegularTicketDoesNotRestartFirstPatronWithMissingPrefs()
        {
            Assert.That(PlayerPrefs.HasKey(SeenKey), Is.False);
            OrderManager.Snapshot snapshot = new OrderManager.Snapshot { recipeId = "bishop", servedCount = 3, cash = 41 };
            Assert.That(orders.TryRestoreSnapshot(snapshot), Is.True);

            lesson.Configure(orders, glass, gin, rum, controllerMode: true);

            Assert.That(lesson.Visible, Is.False);
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("bishop"));
            Assert.That(orders.LastResult, Is.Null);
            Assert.That(orders.Cash, Is.EqualTo(41));
        }

        void StartRegularService()
        {
            orders.SetRecipe("gum");
            lesson.Synchronize();
        }

        static void FillBlend(DrinkVessel vessel)
        {
            vessel.Mix.AddLiquid("gin", 112.5f);
            vessel.Mix.AddLiquid("rum", 112.5f);
        }

        static void FinishFirstDrink(DrinkVessel vessel)
        {
            FillBlend(vessel);
            vessel.Mix.AddProcessing("shaken");
            vessel.Mix.Garnishes.Add("lemon_sliced");
        }

        GameObject Child(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(scene.transform);
            return child;
        }
    }
}
