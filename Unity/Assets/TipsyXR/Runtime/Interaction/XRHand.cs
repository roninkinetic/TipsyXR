using System;
using TipsyXR.XR;
using UnityEngine;
using UnityEngine.XR;
using InputController = UnityEngine.InputSystem.XR.XRController;
using InputPoseControl = UnityEngine.InputSystem.XR.PoseControl;

namespace TipsyXR.Interaction
{
    public sealed class XRHand : MonoBehaviour
    {
        public XRNode HandNode = XRNode.RightHand;
        public Transform TrackingOrigin;
        public float GrabRadius = .16f;
        public float RemoteGrabDistance = 1.55f;
        public float SelectDistance = 3f;
        public LayerMask InteractionLayers = ~0;
        public LineRenderer Pointer;
        public bool IsTracked { get; private set; }
        public Grabbable HeldObject { get; private set; }
        public Vector3 Velocity { get; private set; }
        public Vector3 AngularVelocity { get; private set; }
        public event Action<XRHand> TriggerPressed;

        readonly Collider[] nearby = new Collider[32];
        readonly InteractionRay selectionRay = new InteractionRay();
        Vector3 previousPosition;
        Quaternion previousRotation;
        InputDevice previousDevice;
        bool lastGrip, lastTrigger, previousPoseValid;
        bool gripNeedsRelease, triggerNeedsRelease, paused, focusLost;
        Ray? trackedAim;
        bool simulation, simulatedGrip, simulatedTrigger;

        Ray Aim => trackedAim ?? new Ray(transform.position, transform.forward);

        void Update()
        {
            if (paused || (focusLost && !simulation) || Time.timeScale == 0f)
            {
                InterruptInput();
                return;
            }

            bool grip, trigger;
            bool gripAvailable = true, triggerAvailable = true;
            bool tracked = simulation;
            trackedAim = null;
            if (simulation)
            {
                grip = simulatedGrip;
                trigger = simulatedTrigger;
            }
            else
            {
                var device = InputDevices.GetDeviceAtXRNode(HandNode);
                if (device.isValid && !device.Equals(previousDevice))
                {
                    InterruptInput();
                    previousDevice = device;
                }
                gripAvailable = TryReadButton(device, CommonUsages.gripButton, CommonUsages.grip,
                    lastGrip || gripNeedsRelease, out grip);
                triggerAvailable = TryReadButton(device, CommonUsages.triggerButton, CommonUsages.trigger,
                    lastTrigger || triggerNeedsRelease, out trigger);
                bool hasPosition = device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position);
                bool hasRotation = device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation);
                tracked = device.isValid && TrackedPose.Supports(device, TrackedPose.PositionAndRotation)
                    && hasPosition && hasRotation && TrackedPose.IsValid(position, rotation);
                if (tracked)
                {
                    transform.SetPositionAndRotation(
                        TrackingOrigin ? TrackingOrigin.TransformPoint(position) : position,
                        TrackingOrigin ? TrackingOrigin.rotation * rotation : rotation);
                    ReadTrackedAim();
                }
            }

            if (!tracked)
            {
                if (IsTracked || HeldObject) InterruptInput();
                else if (Pointer) Pointer.enabled = false;
                return;
            }

            IsTracked = true;
            UpdateVelocity();
            if (!gripAvailable)
            {
                gripNeedsRelease = true;
                if (HeldObject)
                {
                    HeldObject.ResetHome();
                    triggerNeedsRelease = true;
                }
            }
            else if (gripNeedsRelease) gripNeedsRelease = grip;
            else if (grip && !lastGrip)
            {
                if (!TryGrabNearest() && !simulation) TryGrabRemote();
            }
            else if (!grip && lastGrip) DropHeld();

            if (!triggerAvailable) triggerNeedsRelease = true;
            else if (triggerNeedsRelease) triggerNeedsRelease = trigger;
            else if (trigger && !lastTrigger)
            {
                if (!HeldObject) SelectRay();
                else TriggerPressed?.Invoke(this);
            }
            lastGrip = grip;
            lastTrigger = trigger;
            UpdatePointer();
        }

        static bool TryReadButton(InputDevice device, InputFeatureUsage<bool> button, InputFeatureUsage<float> axis,
            bool wasPressed, out bool pressed)
        {
            if (device.TryGetFeatureValue(button, out pressed)) return true;
            if (!device.TryGetFeatureValue(axis, out float value) || float.IsNaN(value) || float.IsInfinity(value)) return false;
            pressed = value > (wasPressed ? .5f : .65f);
            return true;
        }

        void ReadTrackedAim()
        {
            var controller = HandNode == XRNode.LeftHand ? InputController.leftHand : InputController.rightHand;
            var pointer = controller?.TryGetChildControl<InputPoseControl>("pointer");
            if (pointer == null) return;

            var aim = pointer.ReadValue();
            if (!aim.isTracked || (aim.trackingState & TrackedPose.PositionAndRotation) != TrackedPose.PositionAndRotation
                || !TrackedPose.IsValid(aim.position, aim.rotation)) return;

            Vector3 position = TrackingOrigin ? TrackingOrigin.TransformPoint(aim.position) : aim.position;
            Quaternion rotation = TrackingOrigin ? TrackingOrigin.rotation * aim.rotation : aim.rotation;
            trackedAim = new Ray(position, rotation * Vector3.forward);
        }

        void UpdateVelocity()
        {
            float dt = Mathf.Max(Time.unscaledDeltaTime, .001f);
            Vector3 displacement = transform.position - previousPosition;
            // Reference-space changes can move every tracked pose at once.
            if (previousPoseValid && displacement.sqrMagnitude < .20f)
            {
                Velocity = Vector3.ClampMagnitude(displacement / dt, 3f);
                var delta = transform.rotation * Quaternion.Inverse(previousRotation);
                delta.ToAngleAxis(out float degrees, out Vector3 axis);
                if (degrees > 180f) degrees -= 360f;
                AngularVelocity = axis.sqrMagnitude > .001f && Mathf.Abs(degrees) < 100f
                    ? Vector3.ClampMagnitude(axis.normalized * degrees * Mathf.Deg2Rad / dt, 10f)
                    : Vector3.zero;
            }
            else { Velocity = Vector3.zero; AngularVelocity = Vector3.zero; }
            previousPosition = transform.position;
            previousRotation = transform.rotation;
            previousPoseValid = true;
        }

        public bool TryGrabNearest()
        {
            if (HeldObject) return false;
            int count = Physics.OverlapSphereNonAlloc(transform.position, GrabRadius, nearby,
                InteractionLayers, QueryTriggerInteraction.Ignore);
            Grabbable nearest = null;
            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var candidate = nearby[i].GetComponentInParent<Grabbable>();
                if (!candidate || !candidate.isActiveAndEnabled || candidate.IsHeld) continue;
                float distance = (nearby[i].ClosestPoint(transform.position) - transform.position).sqrMagnitude;
                if (distance < bestDistance) { nearest = candidate; bestDistance = distance; }
            }
            return TryGrab(nearest);
        }

        public bool TryGrabRemote()
        {
            if (HeldObject || RemoteGrabDistance <= 0f ||
                !Physics.Raycast(Aim, out var hit, RemoteGrabDistance, InteractionLayers, QueryTriggerInteraction.Ignore)) return false;
            return TryGrab(hit.collider.GetComponentInParent<Grabbable>(), fromDistance: true);
        }

        public bool TryGrab(Grabbable item, bool alignToGrip = true, bool fromDistance = false)
        {
            if (HeldObject || !item || !item.TryAcquire(this, alignToGrip, fromDistance)) return false;
            HeldObject = item;
            return true;
        }

        public void ReleaseHeld(bool throwObject = true)
        {
            if (HeldObject) HeldObject.Release(throwObject ? Velocity : Vector3.zero,
                throwObject ? AngularVelocity : Vector3.zero);
        }

        public void DropHeld(bool throwObject = true)
        {
            if (HeldObject) HeldObject.Drop(throwObject ? Velocity : Vector3.zero,
                throwObject ? AngularVelocity : Vector3.zero);
        }

        internal void Detach(Grabbable item) { if (HeldObject == item) HeldObject = null; }

        public void SelectRay()
        {
            if (selectionRay.TryFind(Aim, SelectDistance, InteractionLayers, out _, out var target)) target?.Select();
        }

        void UpdatePointer()
        {
            if (!Pointer) return;
            Pointer.enabled = !HeldObject;
            if (HeldObject) return;
            var ray = Aim;
            var end = ray.GetPoint(SelectDistance);
            if (selectionRay.TryFind(ray, SelectDistance, InteractionLayers, out var hit, out _)) end = hit.point;
            Pointer.positionCount = 2;
            Pointer.SetPosition(0, ray.origin);
            Pointer.SetPosition(1, end);
        }

        public void SetSimulationPose(Vector3 position, Quaternion rotation, bool grip, bool trigger)
        {
            simulation = true;
            simulatedGrip = grip;
            simulatedTrigger = trigger;
            transform.SetPositionAndRotation(position, rotation);
        }

        public void StopSimulation()
        {
            simulation = false;
            InterruptInput();
        }

        internal void InterruptInput()
        {
            // An unexpected input loss is not a serve/drop gesture. Return the prop
            // with its contents intact before the physics step can submit it.
            if (HeldObject) HeldObject.ResetHome();
            IsTracked = false;
            gripNeedsRelease = triggerNeedsRelease = true;
            previousPoseValid = false;
            Velocity = AngularVelocity = Vector3.zero;
            trackedAim = null;
            if (Pointer) Pointer.enabled = false;
        }

        void OnApplicationPause(bool value) { paused = value; if (paused) InterruptInput(); }
        void OnApplicationFocus(bool focused) { focusLost = !focused; if (focusLost) InterruptInput(); }
        void OnDisable() => InterruptInput();
    }
}
