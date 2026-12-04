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
        public float RemoteGrabDistance = 1.55f;
        public float SelectDistance = 3f;
        public LayerMask InteractionLayers = ~0;
        public LineRenderer Pointer;
        public bool PointSelectionEnabled { get; set; } = true;
        public bool PointerVisible { get; set; } = true;
        public bool IsTracked { get; private set; }
        public Grabbable HeldObject { get; private set; }
        public Vector3 Velocity { get; private set; }
        public Vector3 AngularVelocity { get; private set; }
        public event Action<XRHand> TriggerPressed;

        const float GripTrackingGrace = .18f;
        readonly Collider[] nearby = new Collider[32];
        readonly InteractionRay selectionRay = new InteractionRay();
        readonly TrackedHandInput handInput = new TrackedHandInput();
        Vector3 previousPosition;
        Quaternion previousRotation;
        bool lastGrip, lastTrigger, previousPoseValid;
        bool gripNeedsRelease, triggerNeedsRelease, paused, focusLost;
        Ray? trackedAim;
        bool simulation, simulatedGrip, simulatedTrigger;
        bool recoveringGrip;
        float lastGripSample;
        IXRDragSelectable dragTarget;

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
            trackedAim = null;
            if (simulation)
            {
                grip = simulatedGrip;
                trigger = simulatedTrigger;
            }
            else
            {
                if (!handInput.TryRead(HandNode == XRNode.LeftHand, lastGrip, lastTrigger, out var sample) ||
                    (!sample.GripAvailable && HeldObject))
                {
                    HandleTrackingGap();
                    return;
                }
                if (!IsTracked && !recoveringGrip) gripNeedsRelease = triggerNeedsRelease = true;
                if (recoveringGrip)
                {
                    recoveringGrip = false;
                    triggerNeedsRelease = true;
                    if (!sample.Grip) InterruptInput();
                }
                grip = sample.Grip;
                trigger = sample.Select;
                gripAvailable = sample.GripAvailable;
                triggerAvailable = sample.SelectAvailable;
                if (gripAvailable && grip) lastGripSample = Time.unscaledTime;
                ApplyTrackedPose(sample);
            }

            IsTracked = true;
            UpdateVelocity();
            if (dragTarget != null)
            {
                if (triggerAvailable && trigger) dragTarget.UpdateDrag(Aim);
                else EndDrag();
            }
            bool startedGrip = false;
            if (!gripAvailable)
            {
                gripNeedsRelease = true;
            }
            else if (gripNeedsRelease) gripNeedsRelease = grip;
            else if (grip && !lastGrip && dragTarget == null)
            {
                startedGrip = TryGrabNearest() || (!simulation && TryGrabRemote());
            }
            else if (!grip && lastGrip) DropHeld();

            if (!triggerAvailable) triggerNeedsRelease = true;
            else if (triggerNeedsRelease) triggerNeedsRelease = trigger;
            else if (trigger && !lastTrigger && !startedGrip)
            {
                if (!HeldObject) SelectRay(beginDrag: true);
                else TriggerPressed?.Invoke(this);
            }
            lastGrip = grip;
            lastTrigger = trigger;
            UpdatePointer();
        }

        void ApplyTrackedPose(TrackedHandInput.Sample sample)
        {
            var palm = sample.Palm;
            if (!TrackingOrigin)
            {
                transform.SetPositionAndRotation(palm.position, palm.rotation);
                trackedAim = sample.Aim;
                return;
            }
            transform.SetPositionAndRotation(TrackingOrigin.TransformPoint(palm.position), TrackingOrigin.rotation * palm.rotation);
            trackedAim = new Ray(TrackingOrigin.TransformPoint(sample.Aim.origin), TrackingOrigin.TransformDirection(sample.Aim.direction));
        }

        void HandleTrackingGap()
        {
            EndDrag();
            if (HeldObject && Time.unscaledTime - lastGripSample <= GripTrackingGrace)
            {
                // A covered finger can briefly lose tracking in a held pose. Keep the last safe pose.
                recoveringGrip = true;
                IsTracked = false;
                previousPoseValid = false;
                Velocity = AngularVelocity = Vector3.zero;
                if (Pointer) Pointer.enabled = false;
            }
            else if (IsTracked || HeldObject) InterruptInput();
            else if (Pointer) Pointer.enabled = false;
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

        public void SelectRay() => SelectRay(beginDrag: false);

        public bool TryGetIndexTip(out Vector3 position)
        {
            position = Vector3.zero;
            if (!IsTracked || simulation || !handInput.TryReadIndexTip(HandNode == XRNode.LeftHand, out var localTip)) return false;
            position = TrackingOrigin ? TrackingOrigin.TransformPoint(localTip) : localTip;
            return true;
        }

        void SelectRay(bool beginDrag)
        {
            var aim = Aim;
            if (!selectionRay.TryFind(aim, SelectDistance, InteractionLayers, out _, out var target)) return;
            if (beginDrag && target is IXRDragSelectable draggable)
            {
                if (draggable.BeginDrag(aim)) dragTarget = draggable;
                return;
            }
            if (!beginDrag || PointSelectionEnabled) target?.Select();
        }

        void EndDrag()
        {
            dragTarget?.EndDrag();
            dragTarget = null;
        }

        void UpdatePointer()
        {
            if (!Pointer) return;
            Pointer.enabled = PointerVisible && !HeldObject;
            if (!Pointer.enabled) return;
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
            EndDrag();
            // An unexpected input loss is not a serve/drop gesture. Return the prop
            // with its contents intact before the physics step can submit it.
            if (HeldObject) HeldObject.ResetHome();
            IsTracked = false;
            recoveringGrip = false;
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
