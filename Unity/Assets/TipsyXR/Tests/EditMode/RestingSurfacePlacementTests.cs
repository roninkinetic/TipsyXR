using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TipsyXR.Interaction;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TipsyXR.Tests
{
    public sealed class RestingSurfacePlacementTests
    {
        const BindingFlags InstanceMethods = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly Type PlacementType = typeof(Grabbable).Assembly.GetType("TipsyXR.Interaction.RestingSurfacePlacement", true);
        static readonly MethodInfo AddSurface = PlacementType.GetMethod("AddSurface", InstanceMethods);
        static readonly MethodInfo Configure = typeof(Grabbable).GetMethod("ConfigureRestingSurfaces", InstanceMethods);
        readonly List<GameObject> objects = new();

        [TearDown]
        public void TearDown()
        {
            for (int i = objects.Count - 1; i >= 0; i--)
                if (objects[i]) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [Test]
        public void TiltedBottleRestsOnItsBottomAndKeepsItsHeading()
        {
            BoxCollider counter = Surface("Counter", top: .9f);
            var bottle = Prop(CreatePlacement(counter), out var bottleCollider);
            bottleCollider.center = new Vector3(0f, -.03f, 0f);
            bottleCollider.size = new Vector3(.086f, .28f, .086f);
            XRHand hand = Hold(bottle);
            Quaternion heading = Quaternion.Euler(0f, 60f, 0f);
            Quaternion tilted = heading * Quaternion.Euler(25f, 0f, 0f);
            Vector3 releasePosition = new Vector3(.23f, 1.16f, -.21f);
            hand.SetSimulationPose(releasePosition, tilted, grip: false, trigger: false);
            int drops = 0;
            bottle.Dropped += item =>
            {
                drops++;
                Assert.That(item.IsHeld, Is.False);
                Assert.That(Vector3.Distance(item.Body.position, releasePosition), Is.LessThan(.0001f));
                Assert.That(Quaternion.Angle(item.Body.rotation, tilted), Is.LessThan(.05f));
            };

            bottle.Drop(Vector3.right * .08f, Vector3.forward * .3f);
            Physics.SyncTransforms();

            Assert.That(drops, Is.EqualTo(1));
            Assert.That(hand.HeldObject, Is.Null);
            Assert.That(bottle.Body.isKinematic, Is.True);
            Assert.That(bottle.Body.useGravity, Is.False);
            Assert.That(bottle.Body.position.x, Is.EqualTo(releasePosition.x).Within(.0001f));
            Assert.That(bottle.Body.position.z, Is.EqualTo(releasePosition.z).Within(.0001f));
            AssertBottomOnSurface(bottleCollider, counter.bounds.max.y);
            Assert.That(Quaternion.Angle(bottle.Body.rotation, heading), Is.LessThan(.05f));
        }

        [TestCase(1.39f, 1.2f)]
        [TestCase(1.04f, .9f)]
        public void GlassUsesTheSurfaceAtItsReleaseHeight(float height, float expectedTop)
        {
            BoxCollider counter = Surface("Counter", top: .9f);
            BoxCollider shelf = Surface("Shelf", top: 1.2f);
            var glass = Prop(CreatePlacement(counter, shelf), out var glassCollider);
            XRHand hand = Hold(glass);
            hand.SetSimulationPose(Vector3.up * height, Quaternion.identity, grip: false, trigger: false);

            hand.DropHeld(throwObject: false);
            Physics.SyncTransforms();

            Assert.That(glass.Body.isKinematic, Is.True);
            AssertBottomOnSurface(glassCollider, expectedTop);
        }

        [TestCase(.898f, .447f, true)]
        [TestCase(.909f, .454f, true)]
        [TestCase(.927f, 0f, false)]
        [TestCase(.917f, .468f, false)]
        public void GlassNearTheShelfCornerClampsOnlyWithinPlacementReach(float x, float z, bool shouldPark)
        {
            BoxCollider shelf = Surface("Shelf", top: 1.2f);
            var glass = Prop(CreatePlacement(shelf), out var glassCollider);
            XRHand hand = Hold(glass);
            var releasePosition = new Vector3(x, 1.39f, z);
            hand.SetSimulationPose(releasePosition, Quaternion.Euler(0f, 45f, 0f), grip: false, trigger: false);

            hand.DropHeld(throwObject: false);
            Physics.SyncTransforms();

            Assert.That(glass.Body.isKinematic, Is.EqualTo(shouldPark));
            if (shouldPark)
            {
                AssertBottomOnSurface(glassCollider, shelf.bounds.max.y);
                Assert.That(glassCollider.bounds.max.x, Is.EqualTo(shelf.bounds.max.x).Within(.001f));
                Assert.That(glassCollider.bounds.max.z, Is.EqualTo(shelf.bounds.max.z).Within(.001f));
            }
            else
            {
                Assert.That(glass.Body.useGravity, Is.True);
                Assert.That(Vector3.Distance(glass.Body.position, releasePosition), Is.LessThan(.0001f));
            }
        }

        [Test]
        public void PlacingASecondGlassLeavesTheFirstParkedAndKeepsTheirFootprintsApart()
        {
            var placement = CreatePlacement(Surface("Counter", top: .9f));
            var first = Prop(placement, out var firstFootprint);
            var second = Prop(placement, out var secondFootprint);
            XRHand firstHand = Hold(first);
            XRHand secondHand = Hold(second);
            Vector3 releasePosition = Vector3.up * 1.08f;
            firstHand.SetSimulationPose(releasePosition, Quaternion.identity, grip: false, trigger: false);
            firstHand.DropHeld(throwObject: false);
            Vector3 parkedPosition = first.Body.position;
            secondHand.SetSimulationPose(releasePosition, Quaternion.identity, grip: false, trigger: false);

            secondHand.DropHeld(throwObject: false);
            Physics.SyncTransforms();

            Assert.That(first.Body.isKinematic, Is.True);
            Assert.That(second.Body.isKinematic, Is.True);
            Assert.That(first.Body.position, Is.EqualTo(parkedPosition));
            Assert.That(firstFootprint.bounds.Intersects(secondFootprint.bounds), Is.False);
            AssertBottomOnSurface(secondFootprint, .9f);
        }

        [Test]
        public void CrowdedSurfaceUsesAnOpenDiagonalWithoutDisturbingOtherGlasses()
        {
            const float spacing = .126f;
            BoxCollider counter = Surface("Counter", top: .9f);
            var placement = CreatePlacement(counter);
            var center = Vector3.up * 1.08f;
            var offsets = new[] { Vector3.zero, Vector3.left, Vector3.right, Vector3.back, Vector3.forward };
            var occupied = new List<(Grabbable glass, BoxCollider footprint, Vector3 position)>();
            foreach (Vector3 offset in offsets)
            {
                var glass = Prop(placement, out var footprint);
                XRHand hand = Hold(glass);
                hand.SetSimulationPose(center + offset * spacing, Quaternion.identity, grip: false, trigger: false);
                hand.DropHeld(throwObject: false);
                Assert.That(glass.Body.isKinematic, Is.True);
                occupied.Add((glass, footprint, glass.Body.position));
            }

            var newcomer = Prop(placement, out var newFootprint);
            XRHand newcomerHand = Hold(newcomer);
            newcomerHand.SetSimulationPose(center, Quaternion.identity, grip: false, trigger: false);
            newcomerHand.DropHeld(throwObject: false);
            Physics.SyncTransforms();

            Assert.That(newcomer.Body.isKinematic, Is.True);
            Assert.That(Mathf.Abs(newcomer.Body.position.x), Is.EqualTo(spacing).Within(.001f));
            Assert.That(Mathf.Abs(newcomer.Body.position.z), Is.EqualTo(spacing).Within(.001f));
            AssertBottomOnSurface(newFootprint, counter.bounds.max.y);
            foreach (var prop in occupied)
            {
                Assert.That(prop.glass.Body.position, Is.EqualTo(prop.position));
                Assert.That(prop.footprint.bounds.Intersects(newFootprint.bounds), Is.False);
            }
        }

        [TestCase(1.4f, 1.08f)]
        [TestCase(0f, 1.65f)]
        public void ParkedGlassCanBeRegrippedAndReleasedAwayFromASurface(float x, float y)
        {
            var glass = Prop(CreatePlacement(Surface("Counter", top: .9f)), out _);
            XRHand hand = Hold(glass);
            hand.SetSimulationPose(Vector3.up * 1.08f, Quaternion.identity, grip: false, trigger: false);
            hand.DropHeld(throwObject: false);
            Assert.That(glass.Body.isKinematic, Is.True);
            Physics.SyncTransforms();

            hand.SetSimulationPose(glass.Body.position, glass.Body.rotation, grip: true, trigger: false);
            Assert.That(hand.TryGrab(glass, alignToGrip: false), Is.True);
            Vector3 releasePosition = new Vector3(x, y, 0f);
            Quaternion tilted = Quaternion.Euler(30f, 0f, 0f);
            hand.SetSimulationPose(releasePosition, tilted, grip: false, trigger: false);
            var velocity = Vector3.right * .2f;
            var spin = Vector3.forward * .4f;

            glass.Drop(velocity, spin);

            Assert.That(glass.Body.isKinematic, Is.False);
            Assert.That(glass.Body.useGravity, Is.True);
            Assert.That(Vector3.Distance(glass.Body.position, releasePosition), Is.LessThan(.0001f));
            Assert.That(Quaternion.Angle(glass.Body.rotation, tilted), Is.LessThan(.05f));
            Assert.That(Vector3.Distance(glass.Body.linearVelocity, velocity), Is.LessThan(.0001f));
            Assert.That(Vector3.Distance(glass.Body.angularVelocity, spin), Is.LessThan(.0001f));
        }

        [Test]
        public void InterruptedGripDoesNotReportADropOrUseTheUnsubmittedHandPose()
        {
            var glass = Prop(CreatePlacement(Surface("Counter", top: .9f)), out _);
            XRHand hand = Hold(glass);
            Vector3 lastBodyPosition = glass.Body.position;
            int drops = 0;
            glass.Dropped += _ => drops++;
            hand.SetSimulationPose(Vector3.up * 1.08f, Quaternion.identity, grip: false, trigger: false);

            hand.ReleaseHeld(throwObject: false);

            Assert.That(drops, Is.Zero);
            Assert.That(glass.Body.isKinematic, Is.False);
            Assert.That(glass.Body.useGravity, Is.True);
            Assert.That(glass.Body.position, Is.EqualTo(lastBodyPosition));
        }

        [TestCase(.22f, true)]
        [TestCase(1.20f, false)]
        public void ShakerKeepsItsGripDuringABriefGapAndSetsDownLocallyWhenTrackingStaysLost(float x, bool onCounter)
        {
            BoxCollider counter = Surface("Counter", top: .9f);
            var shaker = Prop(CreatePlacement(counter), out var footprint);
            footprint.size = new Vector3(.126f, .246f, .126f);
            typeof(Grabbable).GetProperty("TrackingLossPlacementGrace", InstanceMethods).SetValue(shaker, .35f);
            shaker.CaptureHome();
            XRHand hand = Hold(shaker);
            var lastPose = new Vector3(x, 1.20f, .05f);
            hand.SetSimulationPose(lastPose, Quaternion.Euler(116f, 0f, 0f), grip: true, trigger: false);
            typeof(XRHand).GetField("lastGripSample", InstanceMethods).SetValue(hand, 10f);
            var gap = typeof(XRHand).GetMethod("HandleTrackingGap", InstanceMethods);
            int drops = 0;
            shaker.Dropped += _ => drops++;

            gap.Invoke(hand, new object[] { 10.25f });
            Assert.That(hand.HeldObject, Is.SameAs(shaker));
            Assert.That(shaker.IsHeld, Is.True);

            gap.Invoke(hand, new object[] { 10.40f });
            Physics.SyncTransforms();
            Assert.That(hand.HeldObject, Is.Null);
            Assert.That(shaker.IsHeld, Is.False);
            Assert.That(drops, Is.Zero);
            Assert.That(shaker.Body.position.x, Is.EqualTo(x).Within(.001f));
            Assert.That(shaker.Body.position.z, Is.EqualTo(lastPose.z).Within(.001f));
            Assert.That(shaker.Body.isKinematic, Is.EqualTo(onCounter));
            if (onCounter) AssertBottomOnSurface(footprint, counter.bounds.max.y);
            else Assert.That(shaker.Body.useGravity, Is.True);
        }

        BoxCollider Surface(string name, float top)
        {
            GameObject surface = Create(name);
            surface.transform.position = Vector3.up * (top - .05f);
            surface.transform.localScale = new Vector3(1.8f, .1f, .9f);
            surface.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            return surface.AddComponent<BoxCollider>();
        }

        static object CreatePlacement(params BoxCollider[] surfaces)
        {
            Physics.SyncTransforms();
            var placement = Activator.CreateInstance(PlacementType, nonPublic: true);
            foreach (BoxCollider surface in surfaces)
                AddSurface.Invoke(placement, new object[] { surface });
            return placement;
        }

        static void AssertBottomOnSurface(BoxCollider footprint, float surfaceTop) =>
            Assert.That(footprint.bounds.min.y, Is.InRange(surfaceTop - .0001f, surfaceTop + .003f));

        Grabbable Prop(object placement, out BoxCollider footprint)
        {
            GameObject prop = Create("Drink prop");
            prop.transform.position = Vector3.up * 2f;
            footprint = prop.AddComponent<BoxCollider>();
            footprint.size = new Vector3(.116f, .20f, .116f);
            var grab = prop.AddComponent<Grabbable>();
            Configure.Invoke(grab, new[] { placement, footprint });
            return grab;
        }

        XRHand Hold(Grabbable prop)
        {
            Physics.SyncTransforms();
            var hand = Create("Hand").AddComponent<XRHand>();
            hand.SetSimulationPose(prop.Body.position, prop.Body.rotation, grip: true, trigger: false);
            Assert.That(hand.TryGrab(prop, alignToGrip: false), Is.True);
            return hand;
        }

        GameObject Create(string name)
        {
            var item = new GameObject(name);
            objects.Add(item);
            return item;
        }
    }
}
