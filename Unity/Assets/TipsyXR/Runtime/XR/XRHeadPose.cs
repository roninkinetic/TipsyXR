using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace TipsyXR.XR
{
    /// <summary>Tracks the head relative to its parent rig, with an eye-height desktop preview.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class XRHeadPose : MonoBehaviour
    {
        public float DesktopEyeHeight = 1.65f;
        private readonly List<XRInputSubsystem> inputSubsystems = new List<XRInputSubsystem>();
        private float nextOriginCheck;

        public bool HasTrackedPose { get; private set; }
        public bool FloorTrackingActive { get; private set; }

        private void OnEnable()
        {
            Application.onBeforeRender += UpdatePose;
            RequestFloorTracking();
            UpdatePose();
        }

        private void OnDisable()
        {
            Application.onBeforeRender -= UpdatePose;
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextOriginCheck)
            {
                RequestFloorTracking();
                nextOriginCheck = Time.unscaledTime + 1f;
            }
            UpdatePose();
        }

        public void RequestFloorTracking()
        {
            inputSubsystems.Clear();
            SubsystemManager.GetSubsystems(inputSubsystems);
            FloorTrackingActive = false;
            foreach (var subsystem in inputSubsystems)
            {
                if (!subsystem.running) continue;
                var supported = subsystem.GetSupportedTrackingOriginModes();
                if ((supported & TrackingOriginModeFlags.Floor) != 0 &&
                    subsystem.GetTrackingOriginMode() != TrackingOriginModeFlags.Floor)
                    subsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                if (subsystem.GetTrackingOriginMode() == TrackingOriginModeFlags.Floor)
                    FloorTrackingActive = true;
            }
        }

        private void UpdatePose()
        {
            var device = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!device.isValid)
            {
                // Do not snap a temporarily lost headset to the desktop preview location.
                if (!HasTrackedPose) transform.localPosition = Vector3.up * DesktopEyeHeight;
                return;
            }
            if (device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked) return;

            bool havePosition = device.TryGetFeatureValue(CommonUsages.centerEyePosition, out Vector3 position) ||
                                device.TryGetFeatureValue(CommonUsages.devicePosition, out position);
            bool haveRotation = device.TryGetFeatureValue(CommonUsages.centerEyeRotation, out Quaternion rotation) ||
                                device.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation);
            if (!HasTrackedPose && havePosition) RequestFloorTracking();
            if (havePosition)
            {
                // Use the same tracking coordinate space as the hands. The eye-height
                // fallback belongs only to desktop preview, never to a tracked camera.
                transform.localPosition = position;
            }
            if (haveRotation) transform.localRotation = rotation;
            HasTrackedPose |= havePosition && haveRotation;
        }
    }
}
