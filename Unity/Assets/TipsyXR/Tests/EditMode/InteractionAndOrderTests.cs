using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Tests
{
    public sealed class InteractionAndOrderTests
    {
        readonly List<GameObject> created = new List<GameObject>();

        GameObject Create(string name)
        {
            var item = new GameObject(name);
            created.Add(item);
            return item;
        }

        DrinkVessel CreateVessel(string name = "Cup")
        {
            var item = Create(name);
            var vessel = item.AddComponent<DrinkVessel>();
            // Explicit initialization supports EditMode without invoking scene lifecycle messages.
            vessel.Initialize(250f, "shot");
            vessel.Grab.CaptureHome();
            return vessel;
        }

        OrderManager CreateOrders()
        {
            var orders = Create("Orders").AddComponent<OrderManager>();
            orders.StartGinTutorial();
            return orders;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = created.Count - 1; i >= 0; i--)
                if (created[i]) Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        [Test]
        public void FingerPinchRequiresClosingAndStaysEngagedThroughSmallTrackingJitter()
        {
            var input = typeof(XRHand).Assembly.GetType("TipsyXR.Interaction.TrackedHandInput", true);
            var pinch = input.GetMethod("IsPinching", BindingFlags.Static | BindingFlags.NonPublic);
            bool Check(float metres, bool held) => (bool)pinch.Invoke(null,
                new object[] { Vector3.zero, Vector3.right * metres, held });

            Assert.That(Check(.020f, false), Is.True);
            Assert.That(Check(.032f, false), Is.False);
            Assert.That(Check(.032f, true), Is.True);
            Assert.That(Check(.045f, true), Is.False);
        }

        [Test]
        public void BottleGripWaitsForAConfirmedOpening()
        {
            var confirm = typeof(XRHand).GetMethod("ConfirmBottleGrip", BindingFlags.Static | BindingFlags.NonPublic);
            float openSince = -1f;
            bool Check(bool pinched, bool bottle, float time)
            {
                object[] args = { pinched, bottle, time, openSince };
                bool held = (bool)confirm.Invoke(null, args);
                openSince = (float)args[3];
                return held;
            }

            Assert.That(Check(false, true, 1f), Is.True);
            Assert.That(Check(false, true, 1.028f), Is.True);
            Assert.That(Check(true, true, 1.035f), Is.True);
            Assert.That(Check(false, true, 1.042f), Is.True);
            Assert.That(Check(false, true, 1.100f), Is.False);
            Assert.That(Check(false, false, 1.110f), Is.False);
        }

        [Test]
        public void NearbyAcquisitionPrefersThePropAtThePinchedFingers()
        {
            var hand = Create("Tracked hand").AddComponent<XRHand>();
            hand.transform.position = new Vector3(40f, 6f, 35f);
            var closerToPalm = Create("Near the palm").AddComponent<Grabbable>();
            closerToPalm.transform.position = hand.transform.position - Vector3.forward * .06f;
            closerToPalm.gameObject.AddComponent<BoxCollider>().size = Vector3.one * .08f;
            var atPinch = Create("At the pinch").AddComponent<Grabbable>();
            atPinch.transform.position = hand.transform.position + Vector3.forward * .13f;
            atPinch.gameObject.AddComponent<BoxCollider>().size = Vector3.one * .08f;
            typeof(XRHand).GetField("trackedGripPoint", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(hand, atPinch.transform.position);
            Physics.SyncTransforms();

            Assert.That(hand.TryGrabNearest(), Is.True);
            Assert.That(hand.HeldObject, Is.SameAs(atPinch));
        }

        [Test]
        public void BottleAimAssistCanReachSpriteEdgeAndRespectsASolidDivider()
        {
            var hand = Create("Bottle reach hand").AddComponent<XRHand>();
            hand.transform.position = new Vector3(42f, 6f, 35f);
            var bottle = Create("Bottle").AddComponent<Grabbable>();
            bottle.transform.position = hand.transform.position + new Vector3(.062f, 0f, 1f);
            bottle.gameObject.AddComponent<BoxCollider>().size = new Vector3(.086f, .28f, .086f);
            bottle.AllowRemoteGrab = true;
            typeof(Grabbable).GetProperty("UseBottleGrip", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(bottle, true);
            var divider = Create("Divider").AddComponent<BoxCollider>();
            divider.transform.position = hand.transform.position + Vector3.forward * .6f;
            divider.size = new Vector3(.4f, .4f, .06f);
            Physics.SyncTransforms();

            Assert.That(hand.TryGrabRemote(), Is.False);
            divider.enabled = false;
            Physics.SyncTransforms();
            Assert.That(hand.TryGrabRemote(), Is.True);
            Assert.That(hand.HeldObject, Is.SameAs(bottle));
        }

        [Test]
        public void TrackedBottleTiltStartsSmoothlyAndReachesFullWristMotion()
        {
            var hand = Create("Tracked hand").AddComponent<XRHand>();
            var bottle = Create("Tracked bottle").AddComponent<Grabbable>();
            typeof(Grabbable).GetProperty("UseBottleGrip", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(bottle, true);
            var update = typeof(Grabbable).GetMethod("UpdateTrackedGrip", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(hand.TryGrab(bottle), Is.True);

            var tilt = Quaternion.Euler(128f, 0f, 0f);
            hand.transform.rotation = tilt;
            update.Invoke(bottle, new object[] { .014f });
            Assert.That(Quaternion.Angle(Quaternion.identity, bottle.GetTrackedRotation()), Is.InRange(20f, 90f));
            for (int i = 0; i < 8; i++) update.Invoke(bottle, new object[] { .014f });
            Assert.That(Quaternion.Angle(tilt, bottle.GetTrackedRotation()), Is.LessThan(1f));

            hand.transform.rotation = Quaternion.identity;
            for (int i = 0; i < 9; i++) update.Invoke(bottle, new object[] { .014f });
            Assert.That(Quaternion.Angle(Quaternion.identity, bottle.GetTrackedRotation()), Is.LessThan(1f));
        }

        [Test]
        public void MirroredPalmsProvideTheSameGripOrientationForBothHands()
        {
            var input = typeof(XRHand).Assembly.GetType("TipsyXR.Interaction.TrackedHandInput", true);
            var rotation = input.GetMethod("TryPalmRotation", BindingFlags.Static | BindingFlags.NonPublic);
            Quaternion Check(bool left)
            {
                float side = left ? 1f : -1f;
                object[] args = { left, Vector3.zero, new Vector3(side * .02f, 0f, .08f),
                    new Vector3(0f, 0f, .085f), new Vector3(-side * .03f, 0f, .075f), Quaternion.identity };
                Assert.That(rotation.Invoke(null, args), Is.EqualTo(true));
                return (Quaternion)args[5];
            }

            Assert.That(Quaternion.Angle(Check(false), Quaternion.identity), Is.LessThan(.01f));
            Assert.That(Quaternion.Angle(Check(true), Quaternion.identity), Is.LessThan(.01f));
        }

        [Test]
        public void HandsHaveIndependentOwnershipAndCannotStealHeldObjects()
        {
            var left = Create("Left hand").AddComponent<XRHand>();
            var right = Create("Right hand").AddComponent<XRHand>();
            var cup = CreateVessel("Cup");
            var bottle = CreateVessel("Bottle proxy");

            Assert.That(left.TryGrab(cup.Grab), Is.True);
            Assert.That(right.TryGrab(cup.Grab), Is.False);
            Assert.That(cup.Grab.Owner, Is.SameAs(left));
            Assert.That(right.HeldObject, Is.Null);
            Assert.That(right.TryGrab(bottle.Grab), Is.True);
            Assert.That(left.HeldObject, Is.SameAs(cup.Grab));
            Assert.That(right.HeldObject, Is.SameAs(bottle.Grab));

            left.ReleaseHeld(false);
            right.ReleaseHeld(false);
            Assert.That(cup.Grab.IsHeld, Is.False);
            Assert.That(left.HeldObject, Is.Null);
            Assert.That(right.TryGrab(cup.Grab), Is.True);
            Assert.That(cup.Grab.Owner, Is.SameAs(right));
        }

        [Test]
        public void RemoteGripRequiresOptInAndPreservesDrinkAtHand()
        {
            var hand = Create("Reach test hand").AddComponent<XRHand>();
            hand.transform.position = new Vector3(40f, 8f, 40f);
            var cup = CreateVessel();
            cup.gameObject.AddComponent<BoxCollider>().size = Vector3.one * .12f;
            cup.transform.SetPositionAndRotation(hand.transform.position + Vector3.forward * 1.1f,
                Quaternion.Euler(0f, 55f, 0f));
            var initialRotation = cup.transform.rotation;
            cup.Grab.CaptureHome();
            cup.Mix.AddLiquid("gin", 80f);
            Physics.SyncTransforms();

            Assert.That(hand.TryGrabRemote(), Is.False);
            Assert.That(cup.Grab.IsHeld, Is.False);
            cup.Grab.AllowRemoteGrab = true;
            hand.RemoteGrabDistance = .8f;
            Assert.That(hand.TryGrabRemote(), Is.False);
            hand.RemoteGrabDistance = 1.55f;
            Assert.That(hand.TryGrabRemote(), Is.True);

            Assert.That(hand.HeldObject, Is.SameAs(cup.Grab));
            Assert.That(Vector3.Distance(cup.Grab.Body.position, hand.transform.position), Is.LessThan(.001f));
            Assert.That(Quaternion.Angle(cup.Grab.Body.rotation, initialRotation), Is.LessThan(.01f));
            Assert.That(cup.Mix.TotalMl, Is.EqualTo(80f));
        }

        [Test]
        public void RemoteGripCannotReachThroughSolidCollider()
        {
            var hand = Create("Obstructed reach test hand").AddComponent<XRHand>();
            hand.transform.position = new Vector3(45f, 8f, 40f);
            var cup = CreateVessel();
            cup.transform.position = hand.transform.position + Vector3.forward * 1.1f;
            cup.gameObject.AddComponent<BoxCollider>().size = Vector3.one * .12f;
            cup.Grab.AllowRemoteGrab = true;
            var divider = Create("Bar divider").AddComponent<BoxCollider>();
            divider.transform.position = hand.transform.position + Vector3.forward * .6f;
            divider.size = new Vector3(.4f, .4f, .06f);
            Physics.SyncTransforms();

            Assert.That(hand.TryGrabRemote(), Is.False);
            Assert.That(cup.Grab.IsHeld, Is.False);
        }

        [Test]
        public void SelectionPassesThroughGameplayTriggerButStopsAtSolidDivider()
        {
            var hand = Create("Pointing test hand").AddComponent<XRHand>();
            hand.transform.position = new Vector3(52f, 8f, 40f);
            var serveVolume = Create("Serving volume").AddComponent<BoxCollider>();
            serveVolume.transform.position = hand.transform.position + Vector3.forward * .6f;
            serveVolume.isTrigger = true;
            var target = Create("Selectable target").AddComponent<RaySelectionProbe>();
            target.transform.position = hand.transform.position + Vector3.forward * 1.7f;
            target.gameObject.AddComponent<BoxCollider>().isTrigger = true;
            Physics.SyncTransforms();

            hand.SelectRay();
            Assert.That(target.Selections, Is.EqualTo(1));

            serveVolume.isTrigger = false;
            Physics.SyncTransforms();
            hand.SelectRay();
            Assert.That(target.Selections, Is.EqualTo(1));
        }

        [Test]
        public void TrackingSpaceJumpDoesNotBecomeThrowVelocity()
        {
            var hand = Create("Tracking jump test hand").AddComponent<XRHand>();
            var update = typeof(XRHand).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            hand.SetSimulationPose(Vector3.zero, Quaternion.identity, false, false);
            update.Invoke(hand, null);
            hand.SetSimulationPose(Vector3.right * .02f, Quaternion.identity, false, false);
            update.Invoke(hand, null);
            Assert.That(hand.Velocity.sqrMagnitude, Is.GreaterThan(0f));

            hand.SetSimulationPose(new Vector3(2f, 0f, 0f), Quaternion.Euler(0, 120f, 0), false, false);
            update.Invoke(hand, null);

            Assert.That(hand.Velocity, Is.EqualTo(Vector3.zero));
            Assert.That(hand.AngularVelocity, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void IntentionalDropPublishesLatestHandPoseAndDetachesOwnership()
        {
            var hand = Create("Intentional drop test hand").AddComponent<XRHand>();
            var cup = CreateVessel();
            hand.SetSimulationPose(Vector3.zero, Quaternion.identity, true, false);
            Assert.That(hand.TryGrab(cup.Grab), Is.True);
            var dropPosition = new Vector3(1.2f, .9f, .7f);
            hand.SetSimulationPose(dropPosition, Quaternion.identity, false, false);
            int drops = 0;
            cup.Grab.Dropped += released =>
            {
                drops++;
                Assert.That(hand.HeldObject, Is.Null);
                Assert.That(released.IsHeld, Is.False);
                Assert.That(Vector3.Distance(released.Body.position, dropPosition), Is.LessThan(.001f));
            };

            hand.DropHeld(false);
            hand.DropHeld(false);

            Assert.That(drops, Is.EqualTo(1));
        }

        [Test]
        public void PausingReturnsHeldDrinkHomeAndRequiresFreshGrip()
        {
            var hand = Create("Paused grip test hand").AddComponent<XRHand>();
            var location = new Vector3(50f, 8f, 40f);
            hand.SetSimulationPose(location, Quaternion.identity, true, false);
            var cup = CreateVessel();
            cup.transform.position = location + Vector3.forward * .06f;
            cup.gameObject.AddComponent<BoxCollider>().size = Vector3.one * .1f;
            cup.Grab.CaptureHome();
            cup.Mix.AddLiquid("gin", 80f);
            int drops = 0;
            cup.Grab.Dropped += _ => drops++;
            Physics.SyncTransforms();
            Assert.That(hand.TryGrab(cup.Grab), Is.True);
            cup.Grab.Body.position = location + Vector3.forward * .6f;

            const BindingFlags callbacks = BindingFlags.Instance | BindingFlags.NonPublic;
            var pause = typeof(XRHand).GetMethod("OnApplicationPause", callbacks);
            var update = typeof(XRHand).GetMethod("Update", callbacks);
            pause.Invoke(hand, new object[] { true });

            Assert.That(hand.HeldObject, Is.Null);
            Assert.That(cup.Grab.IsHeld, Is.False);
            Assert.That(Vector3.Distance(cup.Grab.Body.position, location + Vector3.forward * .06f), Is.LessThan(.001f));
            Assert.That(cup.Mix.TotalMl, Is.EqualTo(80f));
            Assert.That(drops, Is.Zero);

            pause.Invoke(hand, new object[] { false });
            Physics.SyncTransforms();
            update.Invoke(hand, null);
            Assert.That(hand.HeldObject, Is.Null);

            hand.SetSimulationPose(location, Quaternion.identity, false, false);
            update.Invoke(hand, null);
            hand.SetSimulationPose(location, Quaternion.identity, true, false);
            update.Invoke(hand, null);
            Assert.That(hand.HeldObject, Is.SameAs(cup.Grab));
        }

        [Test]
        public void SuccessfulSubmissionPaysOnceClearsAndReturnsCupHome()
        {
            var orders = CreateOrders();
            var cup = CreateVessel();
            cup.Mix.AddLiquid("gin", 225f);
            cup.transform.position = new Vector3(2f, 1f, 0f);
            int notifications = 0;
            orders.OrderServed += _ => notifications++;

            Assert.That(orders.Submit(cup), Is.True);
            Assert.That(orders.LastResult.Score, Is.EqualTo(1f).Within(.0001f));
            Assert.That(orders.ServedCount, Is.EqualTo(1));
            Assert.That(orders.Cash, Is.EqualTo(15));
            Assert.That(cup.Mix.TotalMl, Is.Zero);
            Assert.That(cup.Grab.Body.position, Is.EqualTo(Vector3.zero));
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(orders.Submit(cup), Is.False);
            Assert.That(orders.Cash, Is.EqualTo(15));
            Assert.That(orders.ServedCount, Is.EqualTo(1));
            Assert.That(notifications, Is.EqualTo(1));
        }

        [Test]
        public void UnsuccessfulSubmissionKeepsDrinkForCorrectionAndDoesNotPay()
        {
            var orders = CreateOrders();
            var cup = CreateVessel();
            cup.Mix.AddLiquid("rum", 225f);

            Assert.That(orders.Submit(cup), Is.False);
            Assert.That(orders.LastResult.IsSatisfactory, Is.False);
            Assert.That(orders.Cash, Is.Zero);
            Assert.That(orders.ServedCount, Is.Zero);
            Assert.That(cup.Mix.TotalMl, Is.EqualTo(225f));
            Assert.That(cup.Mix.Ingredients.ContainsKey("rum"), Is.True);
        }

        [Test]
        public void MinorRatioErrorDoesNotHideMissingRequiredShake()
        {
            var orders = CreateOrders();
            orders.Display = Create("Order display").AddComponent<TextMesh>();
            orders.SetRecipe("gum");
            var cup = CreateVessel();
            cup.Mix.AddLiquid("gin", 116f);
            cup.Mix.AddLiquid("rum", 109f);

            Assert.That(orders.Submit(cup), Is.False);
            Assert.That(orders.Display.text, Does.Contain("Finish the shaker round."));
            Assert.That(cup.Mix.TotalMl, Is.EqualTo(225f));
        }

        [Test]
        public void ImperfectPaidServeExplainsTheMissingFinish()
        {
            var orders = CreateOrders();
            orders.Display = Create("Order display").AddComponent<TextMesh>();
            orders.SetRecipe("bishop");
            var cup = CreateVessel();
            cup.Mix.AddLiquid("spirit", 112.5f);
            cup.Mix.AddLiquid("gin", 112.5f);
            cup.Mix.AddProcessing("shaken");

            Assert.That(orders.Submit(cup), Is.True);
            Assert.That(orders.Display.text, Does.Contain("Served!"));
            Assert.That(orders.Display.text, Does.Contain("Remember the ice."));
            Assert.That(orders.Cash, Is.GreaterThan(0));
        }

        [Test]
        public void HeldCupCannotBeSubmittedUntilReleased()
        {
            var orders = CreateOrders();
            var cup = CreateVessel();
            var hand = Create("Hand").AddComponent<XRHand>();
            cup.Mix.AddLiquid("gin", 225f);
            hand.TryGrab(cup.Grab);

            Assert.That(orders.Submit(cup), Is.False);
            Assert.That(orders.LastResult, Is.Null);
            Assert.That(cup.Mix.TotalMl, Is.EqualTo(225f));
            Assert.That(orders.Cash, Is.Zero);
            hand.ReleaseHeld(false);
            Assert.That(orders.Submit(cup), Is.True);
        }

        [Test]
        public void ServeZoneRequiresAnIntentionalDrop()
        {
            var orders = CreateOrders();
            var cup = CreateVessel();
            var zone = PutInServeZone(cup, orders);
            var hand = Create("Serving hand").AddComponent<XRHand>();
            cup.Mix.AddLiquid("gin", 225f);
            TickServeZone(zone);
            Assert.That(orders.LastResult, Is.Null);

            Assert.That(hand.TryGrab(cup.Grab), Is.True);
            hand.ReleaseHeld(false);
            TickServeZone(zone);
            Assert.That(orders.LastResult, Is.Null, "A cleanup release is not a serve gesture.");

            Assert.That(hand.TryGrab(cup.Grab), Is.True);
            hand.DropHeld(false);
            TickServeZone(zone);
            Assert.That(orders.CurrentOrderComplete, Is.True);
            Assert.That(orders.Cash, Is.EqualTo(15));
        }

        [Test]
        public void ACorrectionCanBeDroppedAgainWithoutLeavingTheCoaster()
        {
            var orders = CreateOrders();
            var cup = CreateVessel();
            var zone = PutInServeZone(cup, orders);
            var hand = Create("Serving hand").AddComponent<XRHand>();
            int attempts = 0;
            orders.OrderServed += _ => attempts++;

            cup.Mix.AddLiquid("gin", 100f);
            Assert.That(hand.TryGrab(cup.Grab), Is.True);
            hand.DropHeld(false);
            TickServeZone(zone);
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(orders.CurrentOrderComplete, Is.False);

            cup.Mix.AddLiquid("gin", 125f);
            TickServeZone(zone);
            Assert.That(attempts, Is.EqualTo(1), "Topping up a resting glass should not submit it again.");

            Assert.That(hand.TryGrab(cup.Grab), Is.True);
            hand.DropHeld(false);
            TickServeZone(zone);
            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(orders.CurrentOrderComplete, Is.True);
        }

        ServeZone PutInServeZone(DrinkVessel cup, OrderManager orders)
        {
            var coaster = Create("Serve coaster");
            coaster.AddComponent<BoxCollider>();
            var zone = coaster.AddComponent<ServeZone>();
            zone.Orders = orders;
            var cupCollider = cup.gameObject.AddComponent<BoxCollider>();
            typeof(ServeZone).GetMethod("OnTriggerEnter", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(zone, new object[] { cupCollider });
            return zone;
        }

        static void TickServeZone(ServeZone zone) => typeof(ServeZone).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(zone, null);

        [Test]
        public void ResetHomeFollowsMovedRotatedBarAndPreservesCupContents()
        {
            var bar = Create("Movable bar").transform;
            bar.SetPositionAndRotation(new Vector3(1f, .5f, 3f), Quaternion.Euler(0f, 25f, 0f));
            var cup = CreateVessel();
            cup.transform.SetParent(bar, false);
            var localHome = new Vector3(.3f, .8f, -.4f);
            var localRotation = Quaternion.Euler(5f, 20f, 10f);
            cup.transform.localPosition = localHome;
            cup.transform.localRotation = localRotation;
            cup.Grab.CaptureHome();
            cup.Mix.AddLiquid("gin", 20f);

            bar.SetPositionAndRotation(new Vector3(-2f, .2f, 4f), Quaternion.Euler(0f, 117f, 0f));
            cup.Grab.Body.position = new Vector3(4f, 1.5f, -2f);
            cup.Grab.Body.rotation = Quaternion.Euler(30f, 0f, 90f);
            cup.Grab.ResetHome();

            Assert.That(Vector3.Distance(cup.Grab.Body.position, bar.TransformPoint(localHome)), Is.LessThan(.0001f));
            Assert.That(Quaternion.Angle(cup.Grab.Body.rotation, bar.rotation * localRotation), Is.LessThan(.01f));
            Assert.That(cup.transform.parent, Is.SameAs(bar));
            Assert.That(cup.Mix.TotalMl, Is.EqualTo(20f));
            Assert.That(cup.Mix.Ingredients["gin"], Is.EqualTo(20f));
        }

        [Test]
        public void PourReceiverRequiresUprightCupAndSpoutAboveMouthWithinRim()
        {
            var cup = CreateVessel();
            var mouth = Create("Cup mouth").transform;
            mouth.SetParent(cup.transform, false);
            mouth.localPosition = Vector3.up * .15f;
            cup.Mouth = mouth;
            Vector3 rim = mouth.position;

            Assert.That(cup.ReceivePour("gin", 10f, rim + Vector3.up * .3f, rim), Is.EqualTo(10f));
            Assert.That(cup.ReceivePour("gin", 10f, rim - Vector3.up * .1f, rim), Is.Zero,
                "A spout below the mouth cannot pour into the cup.");
            Assert.That(cup.ReceivePour("gin", 10f, rim + Vector3.up * .3f,
                rim + Vector3.right * (cup.MouthRadius + .02f)), Is.Zero, "A stream outside the rim misses.");
            cup.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            Assert.That(cup.ReceivePour("gin", 10f, mouth.position + Vector3.up * .3f, mouth.position), Is.Zero,
                "A sideways cup cannot retain incoming liquid.");
            Assert.That(cup.Mix.TotalMl, Is.EqualTo(10f));
        }

        [Test]
        public void PourReceiverRetainsOnlyCapacityAndRejectsNonFiniteAmounts()
        {
            var cup = CreateVessel();
            Vector3 rim = cup.transform.position + Vector3.up * .15f;
            Vector3 spout = rim + Vector3.up * .3f;
            Assert.That(cup.ReceivePour("gin", 240f, spout, rim), Is.EqualTo(240f));
            Assert.That(cup.ReceivePour("gin", 30f, spout, rim), Is.EqualTo(10f));
            Assert.That(cup.Mix.TotalMl, Is.EqualTo(250f));
            Assert.That(cup.Mix.OverflowMl, Is.EqualTo(20f));
            Assert.That(cup.ReceivePour("gin", float.NaN, spout, rim), Is.Zero);
            Assert.That(cup.ReceivePour("gin", float.PositiveInfinity, spout, rim), Is.Zero);
            Assert.That(cup.Mix.TotalMl, Is.EqualTo(250f));
            Assert.That(cup.Mix.OverflowMl, Is.EqualTo(20f));
        }
    }

    public sealed class RaySelectionProbe : MonoBehaviour, IXRSelectable
    {
        public int Selections { get; private set; }

        public void Select() => Selections++;
    }
}
