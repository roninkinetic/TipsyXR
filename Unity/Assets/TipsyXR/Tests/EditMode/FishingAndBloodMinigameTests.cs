using NUnit.Framework;
using TipsyXR.Gameplay.Minigames;
using UnityEngine;

namespace TipsyXR.Tests
{
    public sealed class FishingAndBloodMinigameTests
    {
        [TestCase(350f, 4f, true)]
        [TestCase(4f, 350f, true)]
        [TestCase(340f, 4f, false)]
        [TestCase(4f, 21f, true)]
        [TestCase(4f, 21.1f, false)]
        public void FishingCatchWindowWorksAcrossTheZeroDegreeBoundary(float marker, float target, bool hits)
        {
            Assert.That(FishingMinigame.IsInsideWindow(marker, target), Is.EqualTo(hits));
        }

        [Test]
        public void BloodTargetRewardsMatchingRingsAndExpires()
        {
            var marker = new GameObject("Timing target test");
            try
            {
                var target = marker.AddComponent<BloodTimingTarget>();
                Assert.That(target.Quality, Is.Zero);
                Assert.That(target.InTimingWindow, Is.False);
                Assert.That(target.Advance(1.74f), Is.True);
                Assert.That(target.Quality, Is.GreaterThan(.95f));
                Assert.That(target.InTimingWindow, Is.True);
                Assert.That(target.Advance(.6f), Is.False);
                Assert.That(target.InTimingWindow, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(marker);
            }
        }

        [Test]
        public void BloodCollectionRingAndTimingWindowUseTheSameWiderRadius()
        {
            var marker = new GameObject("Collection ring test");
            try
            {
                var target = marker.AddComponent<BloodTimingTarget>();
                target.Configure(null, null, null, null, null, null);
                var ring = marker.transform.Find("Collection window").GetComponent<LineRenderer>();
                float edge = ring.GetPosition(0).magnitude;
                Assert.That(edge, Is.GreaterThan(.04f), "This ring is wider than the previous acceptable radius.");

                Assert.That(target.Advance(.85f), Is.True);
                Assert.That(target.ApproachRadius, Is.GreaterThan(edge));
                Assert.That(target.InTimingWindow, Is.False);

                Assert.That(target.Advance(.15f), Is.True);
                Assert.That(target.ApproachRadius, Is.LessThan(edge));
                Assert.That(target.InTimingWindow, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(marker);
            }
        }
    }
}
