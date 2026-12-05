using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TipsyXR.Tests
{
    public sealed class CutGarnishPickupTests
    {
        static readonly MethodInfo SpawnPickup = typeof(CutGarnishPickup).GetMethod("Spawn", BindingFlags.Static | BindingFlags.NonPublic);
        static readonly MethodInfo StockOlive = typeof(BarBootstrap).GetMethod("StockOlive", BindingFlags.Static | BindingFlags.NonPublic);
        static readonly Vector3 TrayHome = new(-.14f, .963f, .503f);
        readonly List<GameObject> objects = new();
        string feedback;

        [TearDown]
        public void Cleanup()
        {
            for (int i = objects.Count - 1; i >= 0; i--)
                if (objects[i]) Object.DestroyImmediate(objects[i]);
            objects.Clear();
            feedback = null;
        }

        [TestCase("lemon_half")]
        [TestCase("lemon_sliced")]
        public void OnlyTheGlassUnderAnIntentionalDropReceivesTheOriginalFruit(string id)
        {
            var first = Glass(new Vector3(-.18f, 1.02f, .55f));
            var chosen = Glass(new Vector3(.18f, 1.02f, .55f));
            var placed = new List<DrinkVessel>();
            var pickup = Fruit(id, new[] { first, chosen }, placed.Add);
            var hand = Hold(pickup.GetComponent<Grabbable>());
            var cupHand = Hold(chosen.Grab);
            var trackedCup = chosen.Grab.Body.position + Vector3.right * .18f;
            cupHand.SetSimulationPose(trackedCup, Quaternion.identity, true, false);

            ReleaseAt(hand, trackedCup + Vector3.up * .13f);
            hand.DropHeld(false);

            Assert.That(first.Mix.Garnishes, Is.Empty);
            Assert.That(chosen.Mix.Garnishes, Is.EqualTo(new[] { id }));
            Assert.That(placed, Is.EqualTo(new[] { chosen }));
            Assert.That(pickup.GarnishId, Is.EqualTo(id));
            Assert.That(pickup.IsConsumed, Is.True);
            Assert.That(pickup.gameObject.activeSelf, Is.False);
        }

        [TestCase(.11f, .025f, 0f)]
        [TestCase(0f, .20f, 0f)]
        [TestCase(0f, -.05f, 0f)]
        [TestCase(0f, .02f, 100f)]
        public void AReleaseOutsideTheUprightOpeningReturnsThePieceForAnotherTry(float x, float y, float glassTilt)
        {
            var glass = Glass(new Vector3(.15f, 1.02f, .61f));
            glass.transform.rotation = Quaternion.Euler(glassTilt, 0f, 0f);
            Physics.SyncTransforms();
            var pickup = Fruit("lemon_half", new[] { glass });
            var prop = pickup.GetComponent<Grabbable>();
            var hand = Hold(prop);

            ReleaseAt(hand, glass.Mouth.position + new Vector3(x, y, 0f));

            Assert.That(glass.Mix.Garnishes, Is.Empty);
            Assert.That(pickup.IsConsumed, Is.False);
            Assert.That(Vector3.Distance(prop.Body.position, TrayHome), Is.LessThan(.001f));
            Assert.That(feedback, Does.Contain("glass opening"));
            hand.SetSimulationPose(prop.Body.position, prop.Body.rotation, true, false);
            Assert.That(hand.TryGrab(prop), Is.True);
        }

        [Test]
        public void AFullTargetDoesNotRedirectTheGarnishIntoAnAdjacentGlass()
        {
            var full = Glass(new Vector3(0f, 1.02f, .61f));
            var neighbor = Glass(new Vector3(.126f, 1.02f, .61f));
            for (int i = 0; i < 10; i++) full.Mix.Garnishes.Add("cherry");
            var pickup = Fruit("lemon_sliced", new[] { neighbor, full });
            var prop = pickup.GetComponent<Grabbable>();
            var hand = Hold(prop);

            ReleaseAt(hand, full.Mouth.position + new Vector3(.060f, .034f, 0f));

            Assert.That(full.Mix.Garnishes.Count, Is.EqualTo(10));
            Assert.That(neighbor.Mix.Garnishes, Is.Empty);
            Assert.That(pickup.IsConsumed, Is.False);
            Assert.That(feedback, Does.Contain("ten garnishes"));
            hand.SetSimulationPose(prop.Body.position, prop.Body.rotation, true, false);
            Assert.That(hand.TryGrab(prop), Is.True);

            ReleaseAt(hand, neighbor.Mouth.position + Vector3.up * .04f);

            Assert.That(neighbor.Mix.Garnishes, Is.EqualTo(new[] { "lemon_sliced" }));
        }

        [Test]
        public void CancelledOrUnavailablePickupDoesNotApplyTheFruit()
        {
            bool available = true;
            var glass = Glass(new Vector3(.15f, 1.02f, .61f));
            var pickup = Fruit("lemon_half", new[] { glass }, isAvailable: () => available);
            var prop = pickup.GetComponent<Grabbable>();
            var hand = Hold(prop);
            Vector3 overGlass = glass.Mouth.position + Vector3.up * .04f;
            hand.SetSimulationPose(overGlass, Quaternion.identity, true, false);

            hand.ReleaseHeld(false);

            Assert.That(glass.Mix.Garnishes, Is.Empty);
            Assert.That(Vector3.Distance(prop.Body.position, TrayHome), Is.LessThan(.001f));
            hand.SetSimulationPose(prop.Body.position, Quaternion.identity, true, false);
            Assert.That(hand.TryGrab(prop), Is.True);
            available = false;

            ReleaseAt(hand, overGlass);

            Assert.That(glass.Mix.Garnishes, Is.Empty);
            Assert.That(pickup.IsConsumed, Is.False);
            Assert.That(Vector3.Distance(prop.Body.position, TrayHome), Is.LessThan(.001f));
        }

        [Test]
        public void AFirstOrderSliceWaitsForAnEligibleGlassAndNeverTargetsTheShaker()
        {
            var glass = Glass(new Vector3(.15f, 1.02f, .61f));
            var shaker = Glass(new Vector3(.40f, 1.02f, .61f), isShaker: true);
            var pickup = Fruit("lemon_sliced", new[] { glass, shaker },
                canPlace: vessel => vessel.Mix.ProcessingTags.Contains("shaken"));
            var prop = pickup.GetComponent<Grabbable>();
            var hand = Hold(prop);

            ReleaseAt(hand, shaker.Mouth.position + Vector3.up * .04f);
            Assert.That(shaker.Mix.Garnishes, Is.Empty);
            Assert.That(pickup.IsConsumed, Is.False);

            hand = Hold(prop);
            ReleaseAt(hand, glass.Mouth.position + Vector3.up * .04f);
            Assert.That(glass.Mix.Garnishes, Is.Empty);
            Assert.That(pickup.IsConsumed, Is.False);

            glass.Mix.AddProcessing("shaken");
            hand = Hold(prop);
            ReleaseAt(hand, glass.Mouth.position + Vector3.up * .04f);
            Assert.That(glass.Mix.Garnishes, Is.EqualTo(new[] { "lemon_sliced" }));
        }

        [Test]
        public void AnOliveReturnsToTheHolderAfterAMissAndRefillsAfterServing()
        {
            var holder = Create("Olive glass").transform;
            holder.position = TrayHome;
            Vector3 slot = new(.03f, .09f, -.01f);
            var glass = Glass(new Vector3(.15f, 1.02f, .61f));
            var shaker = Glass(new Vector3(.40f, 1.02f, .61f), isShaker: true);
            var placed = new List<DrinkVessel>();
            var olive = (CutGarnishPickup)StockOlive.Invoke(null, new object[] { holder, slot, null, new[] { glass, shaker },
                new Action<string>(message => feedback = message), new Action<DrinkVessel>(placed.Add) });
            Assert.That(olive, Is.Not.Null);

            var hand = Hold(olive.GetComponent<Grabbable>());
            ReleaseAt(hand, shaker.Mouth.position + Vector3.up * .04f);
            Assert.That(shaker.Mix.Garnishes, Is.Empty);
            Assert.That(holder.GetComponentInChildren<CutGarnishPickup>(), Is.SameAs(olive));
            Assert.That(feedback, Does.Contain("returned to the olive glass"));

            hand = Hold(olive.GetComponent<Grabbable>());
            ReleaseAt(hand, glass.Mouth.position + Vector3.up * .04f);
            Assert.That(glass.Mix.Garnishes, Is.EqualTo(new[] { "olive" }));
            Assert.That(placed, Is.EqualTo(new[] { glass }));
            Assert.That(olive.IsConsumed, Is.True);

            var stock = holder.GetComponentsInChildren<CutGarnishPickup>();
            Assert.That(stock.Length, Is.EqualTo(1));
            Assert.That(stock[0], Is.Not.SameAs(olive));
            Assert.That(stock[0].GarnishId, Is.EqualTo("olive"));
            Assert.That(stock[0].transform.localPosition, Is.EqualTo(slot));
        }

        CutGarnishPickup Fruit(string id, DrinkVessel[] glasses, Action<DrinkVessel> onPlaced = null,
            Func<bool> isAvailable = null, Func<DrinkVessel, bool> canPlace = null)
        {
            var pickup = (CutGarnishPickup)SpawnPickup.Invoke(null, new object[] { null, TrayHome, null, id,
                glasses, new Action<string>(message => feedback = message), onPlaced, isAvailable, canPlace, null });
            Assert.That(pickup, Is.Not.Null);
            objects.Add(pickup.gameObject);
            return pickup;
        }

        DrinkVessel Glass(Vector3 position, bool isShaker = false)
        {
            var item = Create("Service glass");
            item.transform.position = position;
            item.AddComponent<BoxCollider>().size = new Vector3(.116f, .20f, .116f);
            var rim = Create("Glass opening").transform;
            rim.SetParent(item.transform, false);
            rim.localPosition = Vector3.up * .10f;
            var glass = item.AddComponent<DrinkVessel>();
            glass.Initialize(250f, isShaker ? "shaker" : "shot", mouth: rim, isShaker: isShaker);
            glass.MouthRadius = .056f;
            return glass;
        }

        XRHand Hold(Grabbable prop)
        {
            Physics.SyncTransforms();
            var hand = Create("Hand").AddComponent<XRHand>();
            hand.SetSimulationPose(prop.Body.position, prop.Body.rotation, true, false);
            Assert.That(hand.TryGrab(prop, alignToGrip: false), Is.True);
            return hand;
        }

        static void ReleaseAt(XRHand hand, Vector3 position)
        {
            hand.SetSimulationPose(position, Quaternion.identity, false, false);
            hand.DropHeld(false);
        }

        GameObject Create(string label)
        {
            var item = new GameObject(label);
            objects.Add(item);
            return item;
        }
    }
}
