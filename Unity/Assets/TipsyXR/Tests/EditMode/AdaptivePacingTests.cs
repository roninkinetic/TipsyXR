using NUnit.Framework;
using TipsyXR.Gameplay;
using UnityEngine;

namespace TipsyXR.Tests
{
    public sealed class AdaptivePacingTests
    {
        [Test]
        public void ThreeQuickFirstPassServicesSpeedUpFuturePatrons()
        {
            var pacing = new AdaptivePacing();
            float capturedTarget = pacing.ServiceTarget;

            Assert.That(pacing.Level, Is.EqualTo(PaceLevel.Steady));
            Assert.That(pacing.RecordService(.96f, 42f, capturedTarget), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.RecordService(.98f, 45f, capturedTarget), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.RecordService(.99f, 36f, capturedTarget), Is.EqualTo(PaceChangeReason.FastServices));

            Assert.That(pacing.Level, Is.EqualTo(PaceLevel.Busy));
            Assert.That(pacing.ServiceTarget, Is.LessThan(capturedTarget));
            Assert.That(pacing.NextPatronDelay, Is.EqualTo(5));
            for (int count = 0; count < 3; count++)
                Assert.That(pacing.RecordService(1f, 20f, pacing.ServiceTarget), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.Level, Is.EqualTo(PaceLevel.Busy));
        }

        [Test]
        public void LongServicesUseTheirOwnCapturedComplexityAdjustedTargets()
        {
            var pacing = new AdaptivePacing();

            Assert.That(pacing.RecordService(.96f, 108f, 100f), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.RecordService(.88f, 105f, 80f), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.RecordService(.91f, 130f, 100f), Is.EqualTo(PaceChangeReason.LongServices));
            Assert.That(pacing.Level, Is.EqualTo(PaceLevel.Relaxed));
            Assert.That(pacing.ServiceTarget, Is.EqualTo(105));
            Assert.That(pacing.NextPatronDelay, Is.EqualTo(13));
        }

        [Test]
        public void MissingActivityTimeDoesNotEarnAQuickServiceStreak()
        {
            var pacing = new AdaptivePacing();
            for (int count = 0; count < 4; count++)
                Assert.That(pacing.RecordService(1f, 0f, 80f), Is.EqualTo(PaceChangeReason.None));

            Assert.That(pacing.RecordService(1f, 38f, 80f), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.RecordService(1f, 38f, 80f), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.RecordService(1f, float.PositiveInfinity, 80f), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.RecordService(1f, 38f, 80f), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.Level, Is.EqualTo(PaceLevel.Steady));
        }

        [Test]
        public void FailedAttemptsOnOneOrderAssistOnceAndKeepThePaceBounded()
        {
            var pacing = new AdaptivePacing();
            for (int count = 0; count < 3; count++) pacing.RecordService(1f, 30f, 80f);

            Assert.That(pacing.RecordFailedSubmission(), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.RecordFailedSubmission(), Is.EqualTo(PaceChangeReason.RepeatedCorrections));
            Assert.That(pacing.Level, Is.EqualTo(PaceLevel.Steady));
            Assert.That(pacing.RecordFailedSubmission(), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.RecordService(.85f, 115f, 65f), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.Level, Is.EqualTo(PaceLevel.Steady));

            pacing.RecordFailedSubmission();
            Assert.That(pacing.RecordFailedSubmission(), Is.EqualTo(PaceChangeReason.RepeatedCorrections));
            Assert.That(pacing.Level, Is.EqualTo(PaceLevel.Relaxed));
            pacing.DiscardOrder();
            pacing.RecordFailedSubmission();
            Assert.That(pacing.RecordFailedSubmission(), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.Level, Is.EqualTo(PaceLevel.Relaxed));
        }

        [Test]
        public void CorrectionsAcrossTwoCompletedOrdersSlowPaceAndSkippingClearsCurrentRetries()
        {
            var pacing = new AdaptivePacing();
            pacing.RecordFailedSubmission();
            pacing.DiscardOrder();
            Assert.That(pacing.RecordFailedSubmission(), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.RecordService(.95f, 25f, 80f), Is.EqualTo(PaceChangeReason.None));

            Assert.That(pacing.RecordFailedSubmission(), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.RecordService(.99f, 29f, 80f), Is.EqualTo(PaceChangeReason.RepeatedCorrections));
            Assert.That(pacing.Level, Is.EqualTo(PaceLevel.Relaxed));
        }

        [Test]
        public void SnapshotRestoresPaceReasonAndPartialServiceEvidence()
        {
            var pacing = new AdaptivePacing();
            pacing.RecordService(.95f, 30f, 80f);
            pacing.RecordService(.95f, 30f, 80f);
            var restored = new AdaptivePacing();
            var snapshot = JsonUtility.FromJson<AdaptivePacing.Snapshot>(JsonUtility.ToJson(pacing.CaptureSnapshot()));

            Assert.That(restored.TryRestoreSnapshot(snapshot), Is.True);
            Assert.That(restored.RecordService(.95f, 30f, 80f), Is.EqualTo(PaceChangeReason.FastServices));
            restored.RecordFailedSubmission();
            snapshot = JsonUtility.FromJson<AdaptivePacing.Snapshot>(JsonUtility.ToJson(restored.CaptureSnapshot()));
            Assert.That(pacing.TryRestoreSnapshot(snapshot), Is.True);
            Assert.That(pacing.Level, Is.EqualTo(PaceLevel.Busy));
            Assert.That(pacing.LastChangeReason, Is.EqualTo(PaceChangeReason.FastServices));
            Assert.That(pacing.RecordFailedSubmission(), Is.EqualTo(PaceChangeReason.RepeatedCorrections));
        }

        [Test]
        public void UntouchedSkipsAreNeutralButRepeatedFailedTicketsSlowFuturePatrons()
        {
            var pacing = new AdaptivePacing();
            Assert.That(pacing.RecordSkip(), Is.EqualTo(PaceChangeReason.None));
            pacing.RecordFailedSubmission();
            Assert.That(pacing.RecordSkip(), Is.EqualTo(PaceChangeReason.None));
            Assert.That(pacing.RecordSkip(), Is.EqualTo(PaceChangeReason.None));
            pacing.RecordFailedSubmission();
            Assert.That(pacing.RecordSkip(), Is.EqualTo(PaceChangeReason.RepeatedCorrections));
            Assert.That(pacing.Level, Is.EqualTo(PaceLevel.Relaxed));
        }
    }
}
