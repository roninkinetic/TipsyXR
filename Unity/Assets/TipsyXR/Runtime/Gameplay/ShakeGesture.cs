using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Gameplay
{
    [RequireComponent(typeof(DrinkVessel))]
    public sealed class ShakeGesture : MonoBehaviour
    {
        public int RequiredReversals = 6;
        public float MinimumSpeed = .4f;
        public float GestureWindowSeconds = 4f;
        DrinkVessel vessel;
        Vector3 lastDirection;
        int reversals;
        float lastReversal;

        void Awake() { vessel = GetComponent<DrinkVessel>(); }
        void Update()
        {
            if (!vessel.Grab.IsHeld || vessel.Mix.TotalMl < 10f)
            {
                reversals = 0;
                lastDirection = Vector3.zero;
                return;
            }
            if (Time.time - lastReversal > GestureWindowSeconds) reversals = 0;
            var velocity = vessel.Grab.Owner.Velocity;
            if (velocity.magnitude < MinimumSpeed) return;
            var direction = velocity.normalized;
            if (lastDirection != Vector3.zero && Vector3.Dot(lastDirection, direction) < -.4f)
            {
                reversals++;
                lastReversal = Time.time;
                if (reversals >= RequiredReversals) vessel.Mix.ProcessingTags.Add("shaken");
            }
            lastDirection = direction;
        }
    }
}
