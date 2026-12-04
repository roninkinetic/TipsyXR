using System;
using TipsyXR.Domain;

namespace TipsyXR.Gameplay
{
    public sealed class PatronPatience
    {
        public const float DefaultDurationSeconds = 90f;

        public float DurationSeconds { get; }
        public float RemainingSeconds { get; private set; }
        public float RemainingFraction => RemainingSeconds / DurationSeconds;
        public bool Expired => RemainingSeconds <= 0f;

        public PatronPatience(float durationSeconds = DefaultDurationSeconds, float? remainingSeconds = null)
        {
            DurationSeconds = DomainMath.IsFinite(durationSeconds) && durationSeconds > 0f
                ? durationSeconds : DefaultDurationSeconds;
            RemainingSeconds = remainingSeconds is float seconds && DomainMath.IsFinite(seconds)
                ? DomainMath.Clamp(seconds, 0f, DurationSeconds) : DurationSeconds;
        }

        // The shift supplies elapsed time only while the bar is open and the patron is waiting.
        // Return true once when time runs out so the seat can turn over exactly once.
        public bool Tick(float seconds)
        {
            if (Expired || !DomainMath.IsFinite(seconds) || seconds <= 0f) return false;
            RemainingSeconds = Math.Max(0f, RemainingSeconds - seconds);
            return Expired;
        }
    }
}
