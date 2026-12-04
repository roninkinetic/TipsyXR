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
        internal bool IsSimulated => simulation;

        const float GripTrackingGrace = .18f;
        const float GripReleaseDelay = .045f;
        const float NearbyDrinkRetryWindow = .14f;
        const float DrinkAimTolerance = .034f;
        readonly Collider[] nearby = new Collider[32];
        readonly InteractionRay selectionRay = new InteractionRay();
        readonly TrackedHandInput handInput = new TrackedHandInput();
        Vector3 previousPosition;
        Quaternion previousRotation;
        bool lastGrip, lastTrigger, previousPoseValid;
        bool gripNeedsRelease, triggerNeedsRelease, paused, focusLost;
        Ray? trackedAim;
        Vector3? trackedGripPoint;
        bool simulation, simulatedGrip, simulatedTrigger;
        bool recoveringGrip;
        float lastGripSample, gripOpenSince = -1f, retryNearbyDrinkUntil;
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
            bool trackedPinch = false;
            trackedAim = null;
            trackedGripPoint = null;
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
                    HandleTrackingGap(Time.unscaledTime);
                    return;
                }
                if (!IsTracked && !recoveringGrip) gripNeedsRelease = triggerNeedsRelease = true;
                if (recoveringGrip)
                {
                    recoveringGrip = false;
                    triggerNeedsRelease = true;
                    if (!sample.Grip && (!HeldObject || !HeldObject.ConfirmsTrackedRelease)) InterruptInput();
                }
                trackedPinch = sample.Grip;
                grip = ConfirmGripOpening(trackedPinch, HeldObject && HeldObject.ConfirmsTrackedRelease,
                    Time.unscaledTime, ref gripOpenSince);
                trigger = sample.Select;
                gripAvailable = sample.GripAvailable;
                triggerAvailable = sample.SelectAvailable;
                if (gripAvailable && sample.Grip) lastGripSample = Time.unscaledTime;
                ApplyTrackedPose(sample);
            }

            IsTracked = true;
            UpdateVelocity();
            if (!simulation && HeldObject)
                HeldObject.UpdateTrackedGrip(Time.unscaledDeltaTime, trackedPinch, Velocity, AngularVelocity);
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
                if (!startedGrip && !simulation) retryNearbyDrinkUntil = Time.unscaledTime + NearbyDrinkRetryWindow;
            }
            else if (grip && !HeldObject && !simulation && dragTarget == null &&
                Time.unscaledTime < retryNearbyDrinkUntil && !(triggerAvailable && trigger && !lastTrigger))
            {
                startedGrip = TryGrabNearest(drinksOnly: true);
            }
            else if (!grip && lastGrip)
            {
                retryNearbyDrinkUntil = 0f;
                if (!simulation && HeldObject) HeldObject.DropFromTrackedGrip(Velocity, AngularVelocity);
                else DropHeld();
            }

            if (!triggerAvailable) triggerNeedsRelease = true;
            else if (triggerNeedsRelease) triggerNeedsRelease = trigger;
            else if (trigger && !lastTrigger && !startedGrip)
            {
                retryNearbyDrinkUntil = 0f;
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
            if (sample.GripAvailable)
                trackedGripPoint = TrackingOrigin ? TrackingOrigin.TransformPoint(sample.GripPoint) : sample.GripPoint;
            if (!TrackingOrigin)
            {
                transform.SetPositionAndRotation(palm.position, palm.rotation);
                trackedAim = sample.Aim;
                return;
            }
            transform.SetPositionAndRotation(TrackingOrigin.TransformPoint(palm.position), TrackingOrigin.rotation * palm.rotation);
            trackedAim = new Ray(TrackingOrigin.TransformPoint(sample.Aim.origin), TrackingOrigin.TransformDirection(sample.Aim.direction));
        }

        void HandleTrackingGap(float now)
        {
            EndDrag();
            gripOpenSince = -1f;
            if (HeldObject) HeldObject.CancelTrackedRelease();
            if (HeldObject && now - lastGripSample <= Mathf.Max(GripTrackingGrace, HeldObject.TrackingLossPlacementGrace))
            {
                // A covered finger can briefly lose tracking in a held pose. Keep the last safe pose.
                recoveringGrip = true;
                IsTracked = false;
                previousPoseValid = false;
                Velocity = AngularVelocity = Vector3.zero;
                if (Pointer) Pointer.enabled = false;
            }
            else if (IsTracked || HeldObject) ResetInput(afterTrackingLoss: true);
            else if (Pointer) Pointer.enabled = false;
        }

        internal static bool ConfirmGripOpening(bool pinched, bool requiresConfirmation, float now, ref float openSince)
        {
            if (pinched || !requiresConfirmation)
            {
                openSince = -1f;
                return pinched;
            }
            if (openSince < 0f) openSince = now;
            return now - openSince < GripReleaseDelay;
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

        public bool TryGrabNearest() => TryGrabNearest(drinksOnly: false);

        bool TryGrabNearest(bool drinksOnly)
        {
            if (HeldObject) return false;
            Vector3 point = trackedGripPoint ?? transform.position;
            int count = Physics.OverlapSphereNonAlloc(point, GrabRadius, nearby,
                InteractionLayers, QueryTriggerInteraction.Ignore);
            Grabbable nearest = null;
            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var candidate = nearby[i].GetComponentInParent<Grabbable>();
                if (!candidate || !candidate.isActiveAndEnabled || candidate.IsHeld || (drinksOnly && !candidate.UseDrinkGrip)) continue;
                float distance = (nearby[i].ClosestPoint(point) - point).sqrMagnitude;
                if (distance < bestDistance) { nearest = candidate; bestDistance = distance; }
            }
            return TryGrab(nearest);
        }

        public bool TryGrabRemote()
        {
            if (HeldObject || RemoteGrabDistance <= 0f) return false;
            var ray = Aim;
            bool hitDirectly = Physics.Raycast(ray, out var hit, RemoteGrabDistance, InteractionLayers, QueryTriggerInteraction.Ignore);
            if (hitDirectly && TryGrab(hit.collider.GetComponentInParent<Grabbable>(), fromDistance: true)) return true;

            // Drink sprites extend beyond their collision boxes. Keep the first solid surface blocking the grab.
            float reach = hitDirectly ? hit.distance : RemoteGrabDistance;
            if (!Physics.SphereCast(ray, DrinkAimTolerance, out hit, reach, InteractionLayers, QueryTriggerInteraction.Ignore)) return false;
            var drink = hit.collider.GetComponentInParent<Grabbable>();
            return drink && drink.UseDrinkGrip && TryGrab(drink, fromDistance: true);
        }

        public bool TryGrab(Grabbable item, bool alignToGrip = true, bool fromDistance = false)
        {
            if (HeldObject || !item || !item.TryAcquire(this, alignToGrip, fromDistance)) return false;
            HeldObject = item;
            retryNearbyDrinkUntil = 0f;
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

        internal void InterruptInput() => ResetInput(afterTrackingLoss: false);

        void ResetInput(bool afterTrackingLoss)
        {
            EndDrag();
            // Keep contents intact; input interruptions never serve or discard a drink.
            if (HeldObject)
            {
                if (afterTrackingLoss && HeldObject.TrackingLossPlacementGrace > 0f) HeldObject.PlaceAfterTrackingLoss();
                else HeldObject.ResetHome();
            }
            IsTracked = false;
            recoveringGrip = false;
            gripOpenSince = -1f;
            retryNearbyDrinkUntil = 0f;
            gripNeedsRelease = triggerNeedsRelease = true;
            previousPoseValid = false;
            Velocity = AngularVelocity = Vector3.zero;
            trackedAim = null;
            trackedGripPoint = null;
            if (Pointer) Pointer.enabled = false;
        }

        void OnApplicationPause(bool value) { paused = value; if (paused) InterruptInput(); }
        void OnApplicationFocus(bool focused) { focusLost = !focused; if (focusLost) InterruptInput(); }
        void OnDisable() => InterruptInput();
    }
}
