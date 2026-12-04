using System.Collections.Generic;
using TipsyXR.XR;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace TipsyXR.Interaction
{
    internal sealed class TrackedHandInput
    {
        const float PinchClose = .025f;
        const float PinchOpen = .039f;

        readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();
        XRHandSubsystem subsystem;
        float nextSubsystemCheck;

        internal struct Sample
        {
            public Pose Palm;
            public Ray Aim;
            public Vector3 GripPoint;
            public bool Grip, Select, GripAvailable, SelectAvailable;
        }

        public bool TryReadIndexTip(bool left, out Vector3 position)
        {
            position = Vector3.zero;
            if (!FindSubsystem()) return false;
            var hand = left ? subsystem.leftHand : subsystem.rightHand;
            if (!hand.isTracked || !TryPose(hand, XRHandJointID.IndexTip, out var tip)) return false;
            position = tip.position;
            return true;
        }

        public bool TryRead(bool left, bool gripping, bool selecting, out Sample sample)
        {
            sample = default;
            if (!FindSubsystem()) return false;

            var hand = left ? subsystem.leftHand : subsystem.rightHand;
            if (!hand.isTracked || !TryPose(hand, XRHandJointID.Wrist, out var wrist) ||
                !TryPose(hand, XRHandJointID.IndexProximal, out var index) ||
                !TryPose(hand, XRHandJointID.MiddleProximal, out var middle) ||
                !TryPose(hand, XRHandJointID.LittleProximal, out var little) ||
                !TryPalmRotation(left, wrist.position, index.position, middle.position, little.position, out var rotation))
                return false;

            var nativeAim = left ? MetaAimHand.left : MetaAimHand.right;
            var flags = nativeAim != null ? (MetaAimFlags)nativeAim.aimFlags.ReadValue() : MetaAimFlags.None;
            bool systemGesture = (flags & (MetaAimFlags.SystemGesture | MetaAimFlags.MenuPressed)) != 0;
            if (systemGesture && !gripping) return false;

            bool thumbTracked = TryPose(hand, XRHandJointID.ThumbTip, out var thumbTip);
            sample.GripAvailable = TryPose(hand, XRHandJointID.MiddleTip, out var middleTip) && thumbTracked;
            sample.SelectAvailable = TryPose(hand, XRHandJointID.IndexTip, out var indexTip) && thumbTracked;
            bool fingertipsTracked = sample.GripAvailable && sample.SelectAvailable;
            if (sample.GripAvailable)
            {
                sample.Grip = IsPinching(thumbTip.position, middleTip.position, gripping);
                sample.GripPoint = (thumbTip.position + middleTip.position) * .5f;
            }
            if (sample.SelectAvailable) sample.Select = IsPinching(thumbTip.position, indexTip.position, selecting);

            // The grab point stays near the fingers through opening and closing. Tool angles follow the palm.
            var palm = Vector3.Lerp(wrist.position, middle.position, .82f);
            var forward = rotation * Vector3.forward;
            sample.Palm = new Pose(palm, rotation);
            sample.Aim = new Ray(palm, forward);
            if (!systemGesture && (flags & MetaAimFlags.Valid) != 0)
            {
                var position = nativeAim.devicePosition.ReadValue();
                var orientation = nativeAim.deviceRotation.ReadValue();
                if (TrackedPose.IsValid(position, orientation))
                {
                    sample.Aim = new Ray(position, orientation * Vector3.forward);
                    sample.SelectAvailable = true;
                    sample.Select = nativeAim.indexPressed.isPressed || (selecting && sample.Select);
                }
            }
            if (systemGesture) sample.SelectAvailable = false;

            // Use the nearer finger if both meet the threshold on the initial pinch.
            if (!gripping && !selecting && sample.Grip && sample.Select && fingertipsTracked)
            {
                bool middleCloser = (thumbTip.position - middleTip.position).sqrMagnitude <
                    (thumbTip.position - indexTip.position).sqrMagnitude;
                sample.Grip = middleCloser;
                sample.Select = !middleCloser;
            }
            return true;
        }

        bool FindSubsystem()
        {
            if (subsystem != null && subsystem.running) return true;
            if (Time.unscaledTime < nextSubsystemCheck) return false;
            nextSubsystemCheck = Time.unscaledTime + .5f;
            SubsystemManager.GetSubsystems(subsystems);
            foreach (var candidate in subsystems)
            {
                if (!candidate.running) continue;
                subsystem = candidate;
                return true;
            }
            return false;
        }

        static bool TryPose(UnityEngine.XR.Hands.XRHand hand, XRHandJointID joint, out Pose pose) =>
            hand.GetJoint(joint).TryGetPose(out pose) && TrackedPose.IsValidPosition(pose.position);

        internal static bool IsPinching(Vector3 thumb, Vector3 finger, bool alreadyPinching)
        {
            float threshold = alreadyPinching ? PinchOpen : PinchClose;
            return (finger - thumb).sqrMagnitude <= threshold * threshold;
        }

        internal static bool TryPalmRotation(bool left, Vector3 wrist, Vector3 index, Vector3 middle,
            Vector3 little, out Quaternion rotation)
        {
            var forward = middle - wrist;
            var across = index - little;
            var up = left ? Vector3.Cross(forward, across) : Vector3.Cross(across, forward);
            rotation = Quaternion.identity;
            if (forward.sqrMagnitude < .0004f || up.sqrMagnitude < .000001f) return false;
            rotation = Quaternion.LookRotation(forward, up);
            return true;
        }
    }
}
