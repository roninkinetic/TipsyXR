using System;
using UnityEngine;
using UnityEngine.XR;

namespace TipsyXR.Interaction
{
    public sealed class XRHand : MonoBehaviour
    {
        public XRNode HandNode = XRNode.RightHand;
        public Transform TrackingOrigin;
        public float GrabRadius = .16f;
        public float SelectDistance = 3f;
        public LayerMask InteractionLayers = ~0;
        public LineRenderer Pointer;
        public bool IsTracked { get; private set; }
        public Grabbable HeldObject { get; private set; }
        public Vector3 Velocity { get; private set; }
        public Vector3 AngularVelocity { get; private set; }
        public event Action<XRHand> TriggerPressed;

        readonly Collider[] nearby = new Collider[32];
        Vector3 previousPosition;
        Quaternion previousRotation;
        bool lastGrip, lastTrigger, previousPoseValid;
        bool simulation, simulatedGrip, simulatedTrigger;

        void Update()
        {
            bool grip, trigger;
            bool tracked = simulation;
            if (simulation)
            {
                grip = simulatedGrip;
                trigger = simulatedTrigger;
            }
            else
            {
                var device = InputDevices.GetDeviceAtXRNode(HandNode);
                grip = device.TryGetFeatureValue(CommonUsages.gripButton, out bool g) ? g
                    : device.TryGetFeatureValue(CommonUsages.grip, out float gripValue) && gripValue > .65f;
                trigger = device.TryGetFeatureValue(CommonUsages.triggerButton, out bool t) ? t
                    : device.TryGetFeatureValue(CommonUsages.trigger, out float triggerValue) && triggerValue > .65f;
                tracked = device.isValid
                    && device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position)
                    && device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation);
                if (device.TryGetFeatureValue(CommonUsages.isTracked, out bool explicitlyTracked))
                    tracked &= explicitlyTracked;
                if (tracked)
                {
                    device.TryGetFeatureValue(CommonUsages.devicePosition, out position);
                    device.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation);
                    transform.SetPositionAndRotation(
                        TrackingOrigin ? TrackingOrigin.TransformPoint(position) : position,
                        TrackingOrigin ? TrackingOrigin.rotation * rotation : rotation);
                }
            }

            IsTracked = tracked;
            if (!tracked || Time.timeScale == 0f)
            {
                ReleaseHeld(false);
                lastGrip = grip;
                lastTrigger = trigger;
                previousPoseValid = false;
                if (Pointer) Pointer.enabled = false;
                return;
            }

            UpdateVelocity();
            if (grip && !lastGrip) TryGrabNearest();
            if (!grip && lastGrip) ReleaseHeld();
            if (trigger && !lastTrigger)
            {
                if (!HeldObject) SelectRay();
                else TriggerPressed?.Invoke(this);
            }
            lastGrip = grip;
            lastTrigger = trigger;
            UpdatePointer();
        }

        void UpdateVelocity()
        {
            float dt = Mathf.Max(Time.unscaledDeltaTime, .001f);
            if (previousPoseValid)
            {
                Velocity = Vector3.ClampMagnitude((transform.position - previousPosition) / dt, 3f);
                var delta = transform.rotation * Quaternion.Inverse(previousRotation);
                delta.ToAngleAxis(out float degrees, out Vector3 axis);
                if (degrees > 180f) degrees -= 360f;
                AngularVelocity = axis.sqrMagnitude > .001f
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
                if (!candidate || candidate.IsHeld) continue;
                float distance = (nearby[i].ClosestPoint(transform.position) - transform.position).sqrMagnitude;
                if (distance < bestDistance) { nearest = candidate; bestDistance = distance; }
            }
            return TryGrab(nearest);
        }

        public bool TryGrab(Grabbable item, bool alignToGrip = true)
        {
            if (HeldObject || !item || !item.TryAcquire(this, alignToGrip)) return false;
            HeldObject = item;
            return true;
        }

        public void ReleaseHeld(bool throwObject = true)
        {
            if (HeldObject) HeldObject.Release(throwObject ? Velocity : Vector3.zero,
                throwObject ? AngularVelocity : Vector3.zero);
        }

        internal void Detach(Grabbable item) { if (HeldObject == item) HeldObject = null; }

        public void SelectRay()
        {
            if (!Physics.Raycast(transform.position, transform.forward, out var hit,
                SelectDistance, InteractionLayers, QueryTriggerInteraction.Collide)) return;
            foreach (var behaviour in hit.collider.GetComponentsInParent<MonoBehaviour>())
                if (behaviour is IXRSelectable selectable) { selectable.Select(); return; }
        }

        void UpdatePointer()
        {
            if (!Pointer) return;
            Pointer.enabled = !HeldObject;
            if (HeldObject) return;
            var end = transform.position + transform.forward * SelectDistance;
            if (Physics.Raycast(transform.position, transform.forward, out var hit,
                SelectDistance, InteractionLayers, QueryTriggerInteraction.Collide)) end = hit.point;
            Pointer.positionCount = 2;
            Pointer.SetPosition(0, transform.position);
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
            ReleaseHeld(false);
            previousPoseValid = false;
        }

        void OnApplicationPause(bool paused) { if (paused) ReleaseHeld(false); }
        void OnApplicationFocus(bool focused) { if (!focused) ReleaseHeld(false); }
        void OnDisable() { ReleaseHeld(false); if (Pointer) Pointer.enabled = false; }
    }
}
