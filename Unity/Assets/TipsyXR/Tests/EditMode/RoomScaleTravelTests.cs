using System.Reflection;
using NUnit.Framework;
using TipsyXR.XR;
using UnityEngine;

namespace TipsyXR.Tests
{
    public sealed class RoomScaleTravelTests
    {
        private static readonly MethodInfo ApplyHeadSample = typeof(RoomScaleTravel)
            .GetMethod("ApplyHeadSample", BindingFlags.Instance | BindingFlags.NonPublic);

        private GameObject fixture;
        private Transform trackingSpace;
        private Transform head;
        private Transform hand;
        private RoomScaleTravel travel;

        [SetUp]
        public void BuildTrackingRig()
        {
            fixture = new GameObject("Test rig");
            trackingSpace = new GameObject("Tracking space").transform;
            trackingSpace.SetParent(fixture.transform, false);
            trackingSpace.localPosition = new Vector3(0f, 1.2f, 0f);
            head = new GameObject("Head").transform;
            hand = new GameObject("Hand").transform;
            head.SetParent(trackingSpace, false);
            hand.SetParent(trackingSpace, false);
            travel = fixture.AddComponent<RoomScaleTravel>();
            travel.Configure(null, trackingSpace, null);
        }

        [TearDown]
        public void DestroyTrackingRig() => Object.DestroyImmediate(fixture);

        [Test]
        public void WalkingDoublesHorizontalTravelAndPreservesHeightAndReach()
        {
            Sample(new Vector3(.1f, .3f, -.2f));
            hand.localPosition = head.localPosition + new Vector3(.22f, -.15f, .3f);
            Vector3 initialHead = head.position;
            Vector3 initialReach = hand.position - head.position;
            Vector3 physicalStep = new Vector3(.12f, .06f, .23f);

            hand.localPosition += physicalStep;
            Sample(head.localPosition + physicalStep);

            AssertPosition(head.position - initialHead, new Vector3(.24f, .06f, .46f));
            AssertPosition(hand.position - head.position, initialReach);
            Assert.That(trackingSpace.localPosition.y, Is.EqualTo(1.2f));
        }

        [Test]
        public void PausedTravelKeepsTheOffsetAndReanchorsWhenResumed()
        {
            Sample(Vector3.zero);
            Sample(new Vector3(.1f, 0f, 0f));

            Sample(new Vector3(.25f, 0f, 0f), travelAllowed: false);
            Sample(new Vector3(.45f, 0f, 0f), travelAllowed: false);
            Sample(new Vector3(.46f, 0f, 0f));
            Assert.That(trackingSpace.localPosition.x, Is.EqualTo(.1f).Within(1e-5f));

            Sample(new Vector3(.51f, 0f, 0f));
            Assert.That(trackingSpace.localPosition.x, Is.EqualTo(.15f).Within(1e-5f));
        }

        [Test]
        public void LargeTrackingJumpAndExplicitResetDoNotMoveTheVirtualOffset()
        {
            Sample(Vector3.zero);
            Sample(new Vector3(0f, 0f, .2f));
            Sample(new Vector3(0f, 0f, 1f));
            Assert.That(trackingSpace.localPosition.z, Is.EqualTo(.2f).Within(1e-5f));

            Sample(new Vector3(0f, 0f, 1.1f));
            travel.ResetReference();
            Sample(new Vector3(0f, 0f, 1.4f));
            Assert.That(trackingSpace.localPosition.z, Is.EqualTo(.3f).Within(1e-5f));
        }

        private void Sample(Vector3 position, bool travelAllowed = true)
        {
            head.localPosition = position;
            ApplyHeadSample.Invoke(travel, new object[] { position, travelAllowed });
        }

        private static void AssertPosition(Vector3 actual, Vector3 expected)
            => Assert.That(Vector3.Distance(actual, expected), Is.LessThan(1e-5f));
    }
}
