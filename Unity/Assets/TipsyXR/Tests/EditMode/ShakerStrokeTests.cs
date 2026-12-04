using NUnit.Framework;
using TipsyXR.Gameplay.Minigames;
using UnityEngine;

namespace TipsyXR.Tests
{
    public sealed class ShakerStrokeTests
    {
        const float Frame = 1f / 90f;

        [TestCase(.5f, .45f, true)]
        [TestCase(.5f, .65f, false)]
        [TestCase(.3f, .1f, true)]
        [TestCase(.7f, .1f, true)]
        [TestCase(.29f, .1f, false)]
        [TestCase(.71f, .1f, false)]
        public void HoldProgressRequiresTheGreenBandAndRecentPhysicalMovement(float level, float seconds, bool buildsProgress)
        {
            Assert.That(ShakerMinigame.IsHoldingPace(level, seconds), Is.EqualTo(buildsProgress));
        }

        [Test]
        public void DeliberateReversalsPumpOncePerStroke()
        {
            var motion = new ShakerStroke();
            motion.Reset(Vector3.zero);
            var far = Vector3.right * .16f;

            Assert.That(Move(motion, Vector3.zero, far, .25f), Is.Zero, "The first stroke establishes the axis.");
            Assert.That(Move(motion, far, Vector3.zero, .42f), Is.EqualTo(1));
            Assert.That(Move(motion, Vector3.zero, far, .42f), Is.EqualTo(1));
        }

        [Test]
        public void SlowOrShortMovementsDoNotPump()
        {
            var motion = new ShakerStroke();
            motion.Reset(Vector3.zero);
            var far = Vector3.up * .16f;
            int pumps = Move(motion, Vector3.zero, far, .22f);
            pumps += Move(motion, far, Vector3.zero, 1.8f);
            pumps += Move(motion, Vector3.zero, Vector3.up * .02f, .05f);
            pumps += Move(motion, Vector3.up * .02f, Vector3.zero, .05f);

            Assert.That(pumps, Is.Zero);
        }

        [Test]
        public void ShakeAxisCanChangeAfterLiftingTheTool()
        {
            var motion = new ShakerStroke();
            motion.Reset(Vector3.zero);
            var high = Vector3.up * .20f;
            var near = high + Vector3.right * .16f;

            Assert.That(Move(motion, Vector3.zero, high, .30f), Is.Zero);
            Assert.That(Move(motion, high, near, .30f), Is.Zero);
            Assert.That(Move(motion, near, high, .30f), Is.EqualTo(1));
        }

        [Test]
        public void TrackingDiscontinuityCannotActAsAReversal()
        {
            var motion = new ShakerStroke();
            motion.Reset(Vector3.zero);
            var far = Vector3.right * .24f;

            Assert.That(Move(motion, Vector3.zero, far, .34f), Is.Zero);
            Assert.That(motion.Sample(Vector3.zero, Frame), Is.False);
            Assert.That(Move(motion, Vector3.zero, far, .34f), Is.Zero);
            Assert.That(motion.Sample(Vector3.zero, .15f), Is.False);
        }

        static int Move(ShakerStroke motion, Vector3 start, Vector3 end, float duration)
        {
            int steps = Mathf.CeilToInt(duration / Frame);
            int pumps = 0;
            for (int i = 1; i <= steps; i++)
                if (motion.Sample(Vector3.Lerp(start, end, (float)i / steps), duration / steps)) pumps++;
            return pumps;
        }
    }
}
