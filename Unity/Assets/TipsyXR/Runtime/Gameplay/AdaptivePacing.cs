using System;

namespace TipsyXR.Gameplay
{
    public enum PaceLevel { Relaxed, Steady, Busy }

    public enum PaceChangeReason { None, FastServices, LongServices, RepeatedCorrections }

    public sealed class AdaptivePacing
    {
        const int FailedSubmissionsForAssist = 2;
        const int FastServicesToIncrease = 3;
        const int ServicesToDecrease = 2;
        const float FastServiceRatio = .65f;
        const float LongServiceRatio = 1.25f;
        const float HighScore = .90f;

        PaceChangeReason streak;
        int streakCount, failedSubmissions;

        public PaceLevel Level { get; private set; } = PaceLevel.Steady;
        public PaceChangeReason LastChangeReason { get; private set; }
        public int ServiceTarget => Timing.Target;
        public int NextPatronDelay => Timing.Arrival;

        [Serializable]
        public sealed class Snapshot
        {
            public PaceLevel level = PaceLevel.Steady;
            public PaceChangeReason streak, lastChangeReason;
            public int streakCount, failedSubmissions;
        }

        (int Target, int Arrival) Timing => Level switch
        {
            PaceLevel.Relaxed => (105, 13),
            PaceLevel.Busy => (65, 5),
            _ => (80, 8)
        };

        public Snapshot CaptureSnapshot() => new Snapshot
        {
            level = Level,
            streak = streak,
            streakCount = streakCount,
            failedSubmissions = failedSubmissions,
            lastChangeReason = LastChangeReason
        };

        public bool TryRestoreSnapshot(Snapshot snapshot)
        {
            if (snapshot == null) return false;
            Level = snapshot.level is PaceLevel.Relaxed or PaceLevel.Steady or PaceLevel.Busy ? snapshot.level : PaceLevel.Steady;
            LastChangeReason = IsEvidence(snapshot.lastChangeReason) ? snapshot.lastChangeReason : PaceChangeReason.None;
            failedSubmissions = Math.Max(0, Math.Min(snapshot.failedSubmissions, FailedSubmissionsForAssist));
            ClearStreak();
            if (failedSubmissions < FailedSubmissionsForAssist && IsEvidence(snapshot.streak) && snapshot.streakCount > 0)
            {
                streak = snapshot.streak;
                int threshold = streak == PaceChangeReason.FastServices ? FastServicesToIncrease : ServicesToDecrease;
                streakCount = Math.Min(snapshot.streakCount, threshold - 1);
            }
            return true;
        }

        static bool IsEvidence(PaceChangeReason reason) => reason is PaceChangeReason.FastServices or
            PaceChangeReason.LongServices or PaceChangeReason.RepeatedCorrections;

        public PaceChangeReason RecordFailedSubmission()
        {
            if (failedSubmissions >= FailedSubmissionsForAssist) return PaceChangeReason.None;
            failedSubmissions++;
            return failedSubmissions == FailedSubmissionsForAssist
                ? MoveLevel(PaceChangeReason.RepeatedCorrections)
                : PaceChangeReason.None;
        }

        public PaceChangeReason RecordService(float score, float activeSeconds, float serviceTarget)
        {
            int retries = failedSubmissions;
            DiscardOrder();
            if (retries >= FailedSubmissionsForAssist) return PaceChangeReason.None;
            if (retries > 0) return RecordEvidence(PaceChangeReason.RepeatedCorrections, ServicesToDecrease);

            // Evaluate against the target captured with this order. A move affects subsequent orders.
            if (activeSeconds > 0f && serviceTarget > 0f &&
                !float.IsInfinity(activeSeconds) && !float.IsInfinity(serviceTarget))
            {
                float serviceRatio = activeSeconds / serviceTarget;
                if (score >= HighScore && serviceRatio <= FastServiceRatio)
                    return RecordEvidence(PaceChangeReason.FastServices, FastServicesToIncrease);
                if (serviceRatio >= LongServiceRatio)
                    return RecordEvidence(PaceChangeReason.LongServices, ServicesToDecrease);
            }

            ClearStreak();
            return PaceChangeReason.None;
        }

        public void DiscardOrder() => failedSubmissions = 0;

        public PaceChangeReason RecordSkip()
        {
            bool neededCorrection = failedSubmissions > 0 && failedSubmissions < FailedSubmissionsForAssist;
            DiscardOrder();
            return neededCorrection ? RecordEvidence(PaceChangeReason.RepeatedCorrections, ServicesToDecrease) : PaceChangeReason.None;
        }

        PaceChangeReason RecordEvidence(PaceChangeReason reason, int threshold)
        {
            if (streak != reason)
            {
                streak = reason;
                streakCount = 0;
            }
            return ++streakCount >= threshold ? MoveLevel(reason) : PaceChangeReason.None;
        }

        PaceChangeReason MoveLevel(PaceChangeReason reason)
        {
            ClearStreak();
            int direction = reason == PaceChangeReason.FastServices ? 1 : -1;
            int nextLevel = (int)Level + direction;
            if (nextLevel < (int)PaceLevel.Relaxed || nextLevel > (int)PaceLevel.Busy)
                return PaceChangeReason.None;
            Level = (PaceLevel)nextLevel;
            LastChangeReason = reason;
            return reason;
        }

        void ClearStreak()
        {
            streak = PaceChangeReason.None;
            streakCount = 0;
        }
    }
}
