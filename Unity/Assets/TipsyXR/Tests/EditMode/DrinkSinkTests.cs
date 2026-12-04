using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Tests
{
    public sealed class DrinkSinkTests
    {
        const BindingFlags Callback = BindingFlags.Instance | BindingFlags.NonPublic;
        readonly List<GameObject> objects = new();

        [TearDown]
        public void TearDown()
        {
            for (int i = objects.Count - 1; i >= 0; i--)
                if (objects[i]) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [Test]
        public void HoldingAnInvertedGlassOverTheBasinClearsOnlyThatGlass()
        {
            var sink = Create("Sink").AddComponent<DrinkSink>();
            var shot = CreateVessel("Shot", 250f, "shot");
            var beer = CreateVessel("Beer glass", 450f, "beer");
            Track(sink, shot);
            Track(sink, beer);
            shot.Mix.AddLiquid("gin", 60f);
            shot.Mix.HasIce = true;
            shot.Mix.Garnishes.Add("olive");
            shot.Mix.AddProcessing("shaken");
            beer.Mix.AddLiquid("beer", 150f);
            var hand = Create("Prep hand").AddComponent<XRHand>();
            Vector3 height = shot.Grab.Body.position;
            hand.SetSimulationPose(height, Quaternion.identity, true, false);
            Assert.That(hand.TryGrab(shot.Grab, alignToGrip: false), Is.True);
            var disposed = new List<DrinkVessel>();
            sink.Drained += disposed.Add;

            Tick(sink);
            Assert.That(shot.Mix.TotalMl, Is.EqualTo(60f), "An upright glass should stay full.");

            Quaternion inverted = Quaternion.Euler(180f, 0f, 0f);
            hand.SetSimulationPose(height + Vector3.right * .3f, inverted, true, false);
            Tick(sink);
            Assert.That(shot.Mix.TotalMl, Is.EqualTo(60f), "The glass mouth must be inside the basin opening.");

            hand.SetSimulationPose(height, inverted, true, false);
            Tick(sink);
            Tick(sink);
            Assert.That(disposed, Is.EqualTo(new[] { shot }));
            Assert.That(hand.HeldObject, Is.SameAs(shot.Grab));
            Assert.That(shot.Mix.TotalMl, Is.Zero);
            Assert.That(shot.Mix.HasIce, Is.False);
            Assert.That(shot.Mix.Garnishes, Is.Empty);
            Assert.That(shot.Mix.ProcessingTags, Is.Empty);
            Assert.That(shot.Mix.GlassType, Is.EqualTo("shot"));
            Assert.That(beer.Mix.TotalMl, Is.EqualTo(150f));
        }

        [Test]
        public void DeliberateDropOverBasinEmptiesASecondGlassWithoutReturningItHome()
        {
            var sink = Create("Sink").AddComponent<DrinkSink>();
            var beer = CreateVessel("Beer glass", 450f, "beer");
            Track(sink, beer);
            beer.Mix.AddLiquid("beer", 200f);
            var hand = Create("Prep hand").AddComponent<XRHand>();
            Vector3 position = beer.Grab.Body.position;
            hand.SetSimulationPose(position, Quaternion.identity, true, false);

            Tick(sink);
            Assert.That(beer.Mix.TotalMl, Is.EqualTo(200f), "A resting glass should stay full.");
            Assert.That(hand.TryGrab(beer.Grab, alignToGrip: false), Is.True);
            hand.ReleaseHeld(false);
            Assert.That(beer.Mix.TotalMl, Is.EqualTo(200f), "A forced release is not disposal.");

            Assert.That(hand.TryGrab(beer.Grab, alignToGrip: false), Is.True);
            hand.DropHeld(false);
            Assert.That(beer.Mix.TotalMl, Is.Zero);
            Assert.That(beer.Mix.GlassType, Is.EqualTo("beer"));
            Assert.That(beer.Grab.Body.position, Is.EqualTo(position));
            Assert.That(beer.Grab.IsHeld, Is.False);
            Assert.That(hand.TryGrab(beer.Grab, alignToGrip: false), Is.True, "The glass remains retrievable.");
        }

        [TestCase(.05f, .19f, true)]
        [TestCase(.25f, .19f, false)]
        [TestCase(.05f, .51f, false)]
        public void SinkUsesTheReleasePoseBeforeAnyTriggerUpdate(float x, float y, bool drains)
        {
            var sink = Create("Sink").AddComponent<DrinkSink>();
            var glass = CreateVessel("Loose glass", 250f, "shot");
            glass.transform.position = new Vector3(2f, .19f, 0f);
            Physics.SyncTransforms();
            var notify = typeof(DrinkSink).GetMethod("NotifyGlassReleased", Callback);
            glass.Grab.Dropped += _ => notify.Invoke(sink, new object[] { glass });
            var hand = Create("Prep hand").AddComponent<XRHand>();
            hand.SetSimulationPose(glass.transform.position, Quaternion.identity, true, false);
            Assert.That(hand.TryGrab(glass.Grab), Is.True);
            glass.Mix.AddLiquid("gin", 100f);

            hand.SetSimulationPose(new Vector3(x, y, 0f), Quaternion.identity, false, false);
            hand.DropHeld(false);

            Assert.That(glass.Mix.TotalMl, Is.EqualTo(drains ? 0f : 100f));
        }

        [TestCase(.0f, .14f, .0f, true)]
        [TestCase(.35f, .14f, .0f, false)]
        [TestCase(.0f, .38f, .0f, false)]
        [TestCase(.0f, .14f, 62f, false)]
        public void CoasterUsesTheReleasePoseBeforeAnyTriggerUpdate(float x, float y, float tilt, bool serves)
        {
            var coaster = Create("Coaster");
            coaster.AddComponent<BoxCollider>().size = new Vector3(.24f, .10f, .23f);
            var zone = coaster.AddComponent<ServeZone>();
            zone.Orders = Create("Orders").AddComponent<OrderManager>();
            zone.Orders.StartGinTutorial();
            var glass = CreateVessel("Loose glass", 250f, "shot");
            glass.GetComponent<BoxCollider>().size = new Vector3(.116f, .20f, .116f);
            glass.transform.position = new Vector3(2f, .19f, 0f);
            Physics.SyncTransforms();
            var notify = typeof(ServeZone).GetMethod("NotifyGlassReleased", Callback);
            glass.Grab.Dropped += _ => notify.Invoke(zone, new object[] { glass });
            var hand = Create("Serving hand").AddComponent<XRHand>();
            hand.SetSimulationPose(glass.transform.position, Quaternion.identity, true, false);
            Assert.That(hand.TryGrab(glass.Grab), Is.True);
            glass.Mix.AddLiquid("gin", 112.5f);
            glass.Mix.AddLiquid("rum", 112.5f);
            glass.Mix.AddProcessing("shaken");
            glass.Mix.Garnishes.Add("lemon_sliced");

            hand.SetSimulationPose(new Vector3(x, y, 0f), Quaternion.Euler(tilt, 0f, 0f), false, false);
            hand.DropHeld(false);
            typeof(ServeZone).GetMethod("FixedUpdate", Callback).Invoke(zone, null);

            Assert.That(zone.Orders.CurrentOrderComplete, Is.EqualTo(serves));
            Assert.That(zone.Orders.Cash, Is.EqualTo(serves ? 15 : 0));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CoasterClearsOldPlacementsWhenItsTicketChanges(bool changeDuringService)
        {
            var coaster = Create("Coaster");
            coaster.AddComponent<BoxCollider>().size = new Vector3(.24f, .10f, .23f);
            var zone = coaster.AddComponent<ServeZone>();
            var orders = Create("Orders").AddComponent<OrderManager>();
            zone.Orders = orders;
            orders.StartGinTutorial();
            var clear = typeof(ServeZone).GetMethod("ClearPendingDrops", Callback);
            orders.OrderChanged += () => clear.Invoke(zone, null);

            var drinks = new[] { CreateVessel("First glass", 250f, "shot"), CreateVessel("Second glass", 250f, "shot") };
            var notify = typeof(ServeZone).GetMethod("NotifyGlassReleased", Callback);
            for (int i = 0; i < drinks.Length; i++)
            {
                var drink = drinks[i];
                drink.GetComponent<BoxCollider>().size = new Vector3(.116f, .20f, .116f);
                drink.transform.position = new Vector3((i - .5f) * .12f, .14f, 0f);
                drink.Mix.AddLiquid("gin", 112.5f);
                drink.Mix.AddLiquid("rum", 112.5f);
                drink.Mix.AddProcessing("shaken");
                drink.Mix.Garnishes.Add("lemon_sliced");
                Physics.SyncTransforms();
                Assert.That(zone.CanServeAtPlacement(drink), Is.True);
                notify.Invoke(zone, new object[] { drink });
            }

            if (changeDuringService) orders.OrderServed += _ => orders.StartGinTutorial();
            else orders.StartGinTutorial();
            typeof(ServeZone).GetMethod("FixedUpdate", Callback).Invoke(zone, null);

            Assert.That(orders.CurrentOrderComplete, Is.False);
            Assert.That(orders.ServedCount, Is.EqualTo(changeDuringService ? 1 : 0));
            Assert.That(drinks[0].Mix.TotalMl + drinks[1].Mix.TotalMl, Is.EqualTo(changeDuringService ? 225f : 450f));
        }

        GameObject Create(string name)
        {
            var instance = new GameObject(name);
            objects.Add(instance);
            return instance;
        }

        DrinkVessel CreateVessel(string name, float capacity, string glassType)
        {
            var instance = Create(name);
            instance.transform.position = Vector3.up * .19f;
            instance.AddComponent<BoxCollider>();
            var mouth = Create(name + " rim").transform;
            mouth.SetParent(instance.transform, false);
            mouth.localPosition = Vector3.up * .1f;
            var vessel = instance.AddComponent<DrinkVessel>();
            vessel.Initialize(capacity, glassType, mouth: mouth);
            vessel.Grab.CaptureHome();
            return vessel;
        }

        static void Track(DrinkSink sink, DrinkVessel vessel) => typeof(DrinkSink).GetMethod("OnTriggerEnter", Callback)
            .Invoke(sink, new object[] { vessel.GetComponent<Collider>() });

        static void Tick(DrinkSink sink) => typeof(DrinkSink).GetMethod("FixedUpdate", Callback).Invoke(sink, null);
    }
}
