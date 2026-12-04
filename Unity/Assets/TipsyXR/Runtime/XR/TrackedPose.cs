using UnityEngine;
using UnityEngine.XR;

namespace TipsyXR.XR
{
    internal static class TrackedPose
    {
        internal const InputTrackingState PositionAndRotation = InputTrackingState.Position | InputTrackingState.Rotation;

        internal static bool Supports(InputDevice device, InputTrackingState required)
            => (TrackingState(device) & required) == required;

        internal static InputTrackingState TrackingState(InputDevice device)
        {
            if (device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked) return InputTrackingState.None;
            return device.TryGetFeatureValue(CommonUsages.trackingState, out var state) ? state : PositionAndRotation;
        }

        internal static bool IsValid(Vector3 position, Quaternion rotation) => IsValidPosition(position) && IsValidRotation(rotation);

        internal static bool IsValidPosition(Vector3 position) => IsFinite(position.sqrMagnitude);

        internal static bool IsValidRotation(Quaternion rotation)
        {
            float length = Quaternion.Dot(rotation, rotation);
            return IsFinite(length) && length > .01f;
        }

        static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
