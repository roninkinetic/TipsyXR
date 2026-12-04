using System;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Gameplay.Minigames
{
    // The last tool hand distinguishes a normal release from a tracking interruption.
    sealed class MinigameInput
    {
        public const string Paused = "Paused. Restore tracking.";
        Func<bool> isAvailable;
        XRHand lastToolHand;

        public void Configure(Func<bool> inputReady) => isAvailable = inputReady;

        public void Reset() => lastToolHand = null;

        public bool IsReady(Grabbable tool = null)
        {
            if (tool && tool.Owner) lastToolHand = tool.Owner;
            return Time.timeScale > 0f && isAvailable?.Invoke() != false &&
                (!lastToolHand || lastToolHand.IsTracked);
        }
    }
}
