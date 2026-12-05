using UnityEngine;

namespace TipsyXR.XR
{
    [DefaultExecutionOrder(-75)]
    public sealed class RoomScaleTravel : MonoBehaviour
    {
        private const string DoubleWalkKey = "TipsyXR.DoubleWalk";
        private const float MaximumPlanarStep = .5f;

        private XRHeadPose head;
        private Transform trackingSpace;
        private ExperienceModeController modes;
        private Vector2 previousHeadPosition;
        private bool hasHeadSample;

        public bool DoubleWalk { get; private set; } = true;

        public void Configure(XRHeadPose head, Transform trackingSpace, ExperienceModeController modes)
        {
            this.head = head;
            this.trackingSpace = trackingSpace;
            this.modes = modes;
            DoubleWalk = PlayerPrefs.GetInt(DoubleWalkKey, 1) != 0;
            ResetReference();
        }

        public void SetDoubleWalk(bool value)
        {
            if (DoubleWalk == value) return;
            DoubleWalk = value;
            PlayerPrefs.SetInt(DoubleWalkKey, value ? 1 : 0);
            PlayerPrefs.Save();
            ResetReference();
        }

        public void ResetReference() => hasHeadSample = false;

        private void OnDisable() => ResetReference();

        private void OnApplicationFocus(bool focused) => ResetReference();

        private void OnApplicationPause(bool paused) => ResetReference();

        private void Update()
        {
            if (!head || !trackingSpace || !modes) return;
            bool travelAllowed = DoubleWalk && Application.isFocused && head.IsTracked
                && modes.CurrentMode == ExperienceMode.Immersive && !modes.IsSwitching;
            ApplyHeadSample(head.transform.localPosition, travelAllowed);
        }

        private void ApplyHeadSample(Vector3 localHeadPosition, bool travelAllowed)
        {
            if (!travelAllowed || !TrackedPose.IsValidPosition(localHeadPosition))
            {
                ResetReference();
                return;
            }

            Vector2 currentHeadPosition = new Vector2(localHeadPosition.x, localHeadPosition.z);
            Vector2 step = currentHeadPosition - previousHeadPosition;
            if (hasHeadSample && step.sqrMagnitude <= MaximumPlanarStep * MaximumPlanarStep)
            {
                // Tracking already applies the physical step. Translate the whole rig by one extra step.
                Vector3 movement = trackingSpace.localRotation * new Vector3(step.x, 0f, step.y);
                Vector3 offset = trackingSpace.localPosition;
                offset.x += movement.x;
                offset.z += movement.z;
                trackingSpace.localPosition = offset;
            }

            previousHeadPosition = currentHeadPosition;
            hasHeadSample = true;
        }
    }
}
