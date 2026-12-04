using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Tests
{
    public sealed class DraftBeerTapTests
    {
        const float QuarterSecondPour = 16.25f;
        const float Tolerance = .001f;
        static readonly MethodInfo TickTap = typeof(DraftBeerTap).GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic);
        readonly List<GameObject> objects = new();

        [TearDown]
        public void TearDown()
        {
            for (int i = objects.Count - 1; i >= 0; i--)
                if (objects[i]) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [Test]
        public void DraftTapPoursBeerFromTheStationaryNozzleIntoTheOtherHandsGlass()
        {
            var tap = CreateTap(out var handle, out var beer, out var nozzle, out _);
            var glass = CreateGlass(nozzle.position - Vector3.up * .25f);
            var glassHand = Grab(glass.Grab);
            float stock = beer.RemainingMl;
            var recipients = new List<DrinkVessel>();
            beer.PouredInto += recipients.Add;

            Tick(tap);
            Assert.That(glass.Mix.TotalMl, Is.Zero, "Holding a glass does not open the tap.");
            Assert.That(beer.RemainingMl, Is.EqualTo(stock));

            var tapHand = Grab(handle);
            Tick(tap);
            Assert.That(glass.Mix.TotalMl, Is.Zero, "Gripping the handle without pulling leaves the tap closed.");

            PullHandle(tapHand, handle);
            Tick(tap);

            Assert.That(glass.Mix.Ingredients["beer"], Is.EqualTo(QuarterSecondPour).Within(Tolerance));
            Assert.That(beer.RemainingMl, Is.EqualTo(stock - QuarterSecondPour).Within(Tolerance));
            Assert.That(recipients, Is.EqualTo(new[] { glass }));
            Assert.That(glass.Grab.Owner, Is.SameAs(glassHand));
            Assert.That(handle.Owner, Is.SameAs(tapHand));
            Assert.That(beer.Stream.enabled, Is.True);
            Assert.That(Vector3.Distance(beer.Stream.GetPosition(0), nozzle.position), Is.LessThan(Tolerance));
        }

        [Test]
        public void MissingTheHeldGlassDrainsBeerWithoutFillingARestingGlassOrCausingASpill()
        {
            var tap = CreateTap(out var handle, out var beer, out var nozzle, out var drain);
            var resting = CreateGlass(nozzle.position - Vector3.up * .23f);
            var held = CreateGlass(resting.transform.position + Vector3.right * .24f);
            Grab(held.Grab);
            var tapHand = Grab(handle);
            float stock = beer.RemainingMl;

            PullHandle(tapHand, handle);
            Tick(tap);

            Assert.That(held.Mix.TotalMl, Is.Zero);
            Assert.That(resting.Mix.TotalMl, Is.Zero);
            Assert.That(beer.RemainingMl, Is.EqualTo(stock - QuarterSecondPour).Within(Tolerance));
            Assert.That(beer.IsSpilling, Is.False);
            Assert.That(beer.SpilledMl, Is.Zero);
            Assert.That(Vector3.Distance(beer.Stream.GetPosition(1), drain.position), Is.LessThan(Tolerance));
        }

        [Test]
        public void RunningOutAndReleasingTheHandleStopFlowAndStockCanBeRefilled()
        {
            var tap = CreateTap(out var handle, out var beer, out var nozzle, out _);
            var glass = CreateGlass(nozzle.position - Vector3.up * .25f);
            Grab(glass.Grab);
            var tapHand = Grab(handle);
            float stock = beer.RemainingMl;
            beer.RestoreSupply(5f);
            PullHandle(tapHand, handle);

            Tick(tap);
            Tick(tap);
            Assert.That(glass.Mix.TotalMl, Is.EqualTo(5f).Within(Tolerance));
            Assert.That(beer.RemainingMl, Is.Zero);
            Assert.That(beer.Stream.enabled, Is.False);

            beer.Refill();
            Assert.That(beer.RemainingMl, Is.EqualTo(stock).Within(Tolerance));
            Tick(tap);
            Assert.That(beer.Stream.enabled, Is.True);
            float stockOnRelease = beer.RemainingMl;
            float fillOnRelease = glass.Mix.TotalMl;
            tapHand.ReleaseHeld(false);

            Assert.That(beer.Stream.enabled, Is.False, "Releasing the handle should hide the stream immediately.");
            Tick(tap);
            Assert.That(beer.RemainingMl, Is.EqualTo(stockOnRelease));
            Assert.That(glass.Mix.TotalMl, Is.EqualTo(fillOnRelease));
        }

        DraftBeerTap CreateTap(out Grabbable handle, out PourBottle beer, out Transform nozzle, out Transform drain)
        {
            Transform fixture = Create("Draft fixture").transform;
            fixture.SetPositionAndRotation(new Vector3(22f, 1.25f, -9f), Quaternion.Euler(0f, 25f, 0f));
            nozzle = CreateChild(fixture, "Nozzle", new Vector3(0f, .35f, 0f));
            drain = CreateChild(fixture, "Drain", Vector3.zero);
            var handleTransform = CreateChild(fixture, "Handle", new Vector3(.22f, .42f, .10f));
            handle = handleTransform.gameObject.AddComponent<Grabbable>();
            handle.CaptureHome();
            var tap = handleTransform.gameObject.AddComponent<DraftBeerTap>();
            beer = handle.GetComponent<PourBottle>();
            tap.Configure(handle, nozzle, drain);

            var stream = Create("Draft stream").AddComponent<LineRenderer>();
            stream.useWorldSpace = true;
            stream.positionCount = 2;
            stream.enabled = false;
            beer.Stream = stream;
            return tap;
        }

        DrinkVessel CreateGlass(Vector3 position)
        {
            var instance = Create("Glass");
            instance.transform.position = position;
            instance.AddComponent<BoxCollider>().size = new Vector3(.12f, .20f, .12f);
            Transform mouth = CreateChild(instance.transform, "Glass opening", Vector3.up * .1f);
            var glass = instance.AddComponent<DrinkVessel>();
            glass.Initialize(250f, "shot", mouth: mouth);
            return glass;
        }

        XRHand Grab(Grabbable item)
        {
            var hand = Create("Hand").AddComponent<XRHand>();
            hand.SetSimulationPose(item.transform.position, item.transform.rotation, true, false);
            Assert.That(hand.TryGrab(item, alignToGrip: false), Is.True);
            return hand;
        }

        static void PullHandle(XRHand hand, Grabbable handle)
        {
            Vector3 direction = handle.transform.parent.TransformDirection(Vector3.back);
            hand.SetSimulationPose(hand.transform.position + direction * .065f, hand.transform.rotation, true, false);
        }

        static void Tick(DraftBeerTap tap)
        {
            Physics.SyncTransforms();
            TickTap.Invoke(tap, new object[] { .25f });
        }

        Transform CreateChild(Transform parent, string name, Vector3 localPosition)
        {
            Transform child = Create(name).transform;
            child.SetParent(parent, false);
            child.localPosition = localPosition;
            return child;
        }

        GameObject Create(string name)
        {
            var instance = new GameObject(name);
            objects.Add(instance);
            return instance;
        }
    }
}
