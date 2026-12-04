using System.Collections.Generic;
using Unity.XR.CoreUtils;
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
        private XROrigin origin;
        private float nextOriginCheck;

        public bool HasTrackedPose { get; private set; }
        public bool IsTracked { get; private set; }
        public bool UsesHeadset => Application.isMobilePlatform || XRSettings.isDeviceActive ||
            InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;
        public bool FloorTrackingActive { get; private set; }

        private void OnEnable()
        {
            origin = GetComponentInParent<XROrigin>();
            Application.onBeforeRender += UpdatePose;
            RequestFloorTracking();
            UpdatePose();
        }

        private void OnDisable()
        {
            Application.onBeforeRender -= UpdatePose;
            IsTracked = false;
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
            foreach (var subsystem in inputSubsystems)
            {
                if (!subsystem.running) continue;
                var supported = subsystem.GetSupportedTrackingOriginModes();
                var mode = subsystem.GetTrackingOriginMode();
                if ((supported & TrackingOriginModeFlags.Floor) != 0 && mode != TrackingOriginModeFlags.Floor)
                {
                    subsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                    mode = subsystem.GetTrackingOriginMode();
                }
                FloorTrackingActive = mode == TrackingOriginModeFlags.Floor;
                if (FloorTrackingActive) SetTrackingSpaceHeight(0f);
                else if (mode == TrackingOriginModeFlags.Device || mode == TrackingOriginModeFlags.Unbounded)
                    SetTrackingSpaceHeight(origin ? origin.CameraYOffset : DesktopEyeHeight);
                return;
            }
            FloorTrackingActive = false;
        }

        private void SetTrackingSpaceHeight(float height)
        {
            // XROrigin normally does this itself. A loader connected after startup
            // may not yet be registered for its tracking-origin update.
            if (!origin || !origin.CameraFloorOffsetObject) return;
            var space = origin.CameraFloorOffsetObject.transform;
            var localPosition = space.localPosition;
            if (Mathf.Approximately(localPosition.y, height)) return;
            localPosition.y = height;
            space.localPosition = localPosition;
        }

        private void UpdatePose()
        {
            var device = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!device.isValid)
            {
                IsTracked = false;
                // Do not snap a temporarily lost headset to the desktop preview location.
                if (!HasTrackedPose) UsePreviewHeight();
                return;
            }

            var state = TrackedPose.TrackingState(device);
            bool havePosition = device.TryGetFeatureValue(CommonUsages.centerEyePosition, out Vector3 position) ||
                                device.TryGetFeatureValue(CommonUsages.devicePosition, out position);
            bool haveRotation = device.TryGetFeatureValue(CommonUsages.centerEyeRotation, out Quaternion rotation) ||
                                device.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation);
            havePosition &= (state & InputTrackingState.Position) != 0 && TrackedPose.IsValidPosition(position);
            haveRotation &= (state & InputTrackingState.Rotation) != 0 && TrackedPose.IsValidRotation(rotation);
            IsTracked = havePosition && haveRotation;
            if (!HasTrackedPose && IsTracked) RequestFloorTracking();
            if (havePosition) transform.localPosition = position;
            else if (!HasTrackedPose) UsePreviewHeight();
            if (haveRotation) transform.localRotation = rotation;
            HasTrackedPose |= IsTracked;
        }

        private void UsePreviewHeight()
        {
            float offset = origin && transform.parent && origin.CameraFloorOffsetObject == transform.parent.gameObject
                ? transform.parent.localPosition.y : 0f;
            transform.localPosition = Vector3.up * (DesktopEyeHeight - offset);
        }
    }
}
