using NUnit.Framework;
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
        DrinkVessel glass;
        PourBottle gin;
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
            lesson = scene.AddComponent<PatronTutorial>();
            lesson.Configure(orders, glass, gin, controllerMode: true);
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
        public void FirstOrderFollowsTheRealGrabPourAndServeStates()
        {
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.Greeting));
            Assert.That(orders.IsGinTutorial, Is.True);
            lesson.Continue();
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.FindGin));

            var hand = Child("Hand").AddComponent<XRHand>();
            Assert.That(hand.TryGrab(gin.GetComponent<Grabbable>()), Is.True);
            lesson.Synchronize();
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.PourGin));

            Vector3 rim = glass.transform.position + Vector3.up * .15f;
            Assert.That(glass.ReceivePour("gin", 225f, rim + Vector3.up * .2f, rim), Is.EqualTo(225f));
            lesson.Synchronize();
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.ServeGin));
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
        public void UnsuitableDrinkOffersRetryWithoutMarkingTheLessonSeen()
        {
            lesson.Continue();
            glass.Mix.AddLiquid("rum", 225f);
            Assert.That(orders.Submit(glass), Is.False);
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.FindGin));
            Assert.That(lesson.Body, Does.Contain("RESET DRINK"));
            Assert.That(PlayerPrefs.HasKey(SeenKey), Is.False);

            glass.ClearDrink();
            lesson.Synchronize();
            Assert.That(lesson.Body, Does.Not.Contain("RESET DRINK"));
            glass.Mix.AddLiquid("gin", 225f);
            Assert.That(orders.Submit(glass), Is.True);
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.Complete));
        }

        [Test]
        public void SkippedLessonStaysHiddenAndReplayReturnsToTheActiveRecipe()
        {
            lesson.Skip();
            Assert.That(PlayerPrefs.GetInt(SeenKey), Is.EqualTo(1));
            Assert.That(lesson.Visible, Is.False);
            orders.StartGinTutorial();
            lesson.Configure(orders, glass, gin, controllerMode: true);
            Assert.That(lesson.Visible, Is.False);
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("gum"));

            Assert.That(orders.SetRecipe("golden_shot"), Is.True);
            lesson.Replay();
            Assert.That(orders.IsGinTutorial, Is.True);
            Assert.That(lesson.Stage, Is.EqualTo(PatronStage.Greeting));
            lesson.Skip();
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("golden_shot"));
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
            lesson.Skip();
            orders.SetRecipe("golden_shot");
            glass.Mix.AddLiquid("tequila", 112.5f);
            glass.Mix.AddLiquid("whiskey", 112.5f);
            Assert.That(orders.Submit(glass), Is.True);
            int payout = orders.Cash;

            lesson.Replay();
            lesson.Skip();
            Assert.That(orders.CurrentRecipe.Id, Is.EqualTo("golden_shot"));
            Assert.That(orders.CurrentOrderComplete, Is.True);

            glass.Mix.AddLiquid("tequila", 112.5f);
            glass.Mix.AddLiquid("whiskey", 112.5f);
            Assert.That(orders.Submit(glass), Is.False);
            Assert.That(orders.Cash, Is.EqualTo(payout));
        }

        [Test]
        public void RegularServiceRespectsSpeciesAndResumesAfterAFishingOrder()
        {
            lesson.Skip();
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

        GameObject Child(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(scene.transform);
            return child;
        }
    }
}
