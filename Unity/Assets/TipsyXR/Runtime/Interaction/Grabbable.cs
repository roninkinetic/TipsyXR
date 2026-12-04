using System;
using UnityEngine;

namespace TipsyXR.Interaction
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Grabbable : MonoBehaviour
    {
        Rigidbody cachedBody;
        public Rigidbody Body
        {
            get
            {
                if (!cachedBody) cachedBody = GetComponent<Rigidbody>();
                return cachedBody;
            }
        }
        public XRHand Owner { get; private set; }
        public bool IsHeld => Owner != null;
        public bool AllowRemoteGrab;
        internal bool UseBottleGrip { get; set; }
        public float MaximumThrowSpeed = 3f;
        public float MaximumAngularSpeed = 10f;
        public event Action<Grabbable> Acquired;
        public event Action<Grabbable> Released;
        public event Action<Grabbable> Dropped;

        Vector3 homePosition, grabOffset;
        Quaternion homeRotation, grabRotation;
        Vector3 gripPosition;
        Quaternion gripRotation, filteredHandRotation;
        Transform homeParent;
        Func<Pose, Pose> heldPoseConstraint;
        RestingSurfacePlacement restingSurfaces;
        BoxCollider restingFootprint;
        bool previousKinematic, previousGravity;
        CollisionDetectionMode previousCollisionMode;
        bool hasHome, hasGripPose, parked, trackedBottleGrip;

        void Awake() { cachedBody = GetComponent<Rigidbody>(); }
        void Start() { if (!hasHome) CaptureHome(); }

        public void CaptureHome()
        {
            SetHome(transform.parent, transform.localPosition, transform.localRotation);
        }

        public void SetHome(Transform parent, Vector3 localPosition, Quaternion localRotation)
        {
            homeParent = parent;
            homePosition = localPosition;
            homeRotation = localRotation;
            hasHome = true;
        }

        public void ConfigureGrip(Vector3 localPosition, Vector3 localForward)
        {
            gripPosition = localPosition;
            gripRotation = Quaternion.Inverse(Quaternion.LookRotation(localForward, Vector3.up));
            hasGripPose = true;
        }

        internal void ConstrainHeldPose(Func<Pose, Pose> constrain) => heldPoseConstraint = constrain;

        internal void ConfigureRestingSurfaces(RestingSurfacePlacement placement, BoxCollider footprint)
        {
            restingSurfaces = placement;
            restingFootprint = footprint;
            restingSurfaces.AddProp(this, footprint);
            RememberBodySettings();
            RestOnSurface();
        }

        public bool TryAcquire(XRHand hand, bool alignToGrip = true, bool fromDistance = false)
        {
            if (!isActiveAndEnabled || hand == null || Owner != null || (fromDistance && !AllowRemoteGrab)) return false;
            Owner = hand;
            trackedBottleGrip = UseBottleGrip && !hand.IsSimulated;
            filteredHandRotation = hand.transform.rotation;
            // A placement may have moved the body before the next interpolation update.
            Vector3 position = parked ? Body.position : transform.position;
            Quaternion rotation = parked ? Body.rotation : transform.rotation;
            grabOffset = fromDistance ? Vector3.zero : hand.transform.InverseTransformPoint(position);
            grabRotation = Quaternion.Inverse(hand.transform.rotation) * rotation;
            if (hasGripPose && alignToGrip)
            {
                grabRotation = gripRotation;
                grabOffset = -(grabRotation * Vector3.Scale(gripPosition, transform.lossyScale));
            }
            if (!parked) RememberBodySettings();
            parked = false;
            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Body.isKinematic = true;
            Body.useGravity = false;
            if (fromDistance)
            {
                Pose pose = GetHeldBodyPose();
                Body.position = pose.position;
                Body.rotation = pose.rotation;
            }
            Acquired?.Invoke(this);
            return true;
        }

        void FixedUpdate()
        {
            if (Owner == null) return;
            Pose pose = GetHeldBodyPose();
            Body.MovePosition(pose.position);
            Body.MoveRotation(pose.rotation);
        }

        Pose GetHeldBodyPose()
        {
            var pose = new Pose(GetTrackedPoint(Vector3.zero), GetTrackedRotation());
            return heldPoseConstraint != null ? heldPoseConstraint(pose) : pose;
        }

        internal void UpdateTrackedGrip(float deltaTime)
        {
            if (trackedBottleGrip)
                filteredHandRotation = Quaternion.Slerp(filteredHandRotation, Owner.transform.rotation,
                    1f - Mathf.Exp(-deltaTime / .025f));
        }

        public Quaternion GetTrackedRotation() => Owner
            ? (trackedBottleGrip ? filteredHandRotation : Owner.transform.rotation) * grabRotation
            : transform.rotation;

        public Vector3 GetTrackedPoint(Vector3 localPoint)
        {
            if (!Owner) return transform.TransformPoint(localPoint);
            var hand = Owner.transform;
            Vector3 origin = trackedBottleGrip
                ? hand.position + filteredHandRotation * Vector3.Scale(grabOffset, hand.lossyScale)
                : hand.TransformPoint(grabOffset);
            return origin + GetTrackedRotation() * Vector3.Scale(localPoint, transform.lossyScale);
        }

        public void Release(Vector3 velocity, Vector3 angularVelocity) => Release(velocity, angularVelocity, false);

        public void Drop(Vector3 velocity, Vector3 angularVelocity) => Release(velocity, angularVelocity, true);

        void Release(Vector3 velocity, Vector3 angularVelocity, bool drop)
        {
            if (Owner == null) return;
            if (drop)
            {
                // The release can occur between physics steps. Use the pose from
                // the input sample that actually released the prop.
                Pose pose = GetHeldBodyPose();
                Body.position = pose.position;
                Body.rotation = pose.rotation;
            }
            var oldOwner = Owner;
            Owner = null;
            oldOwner.Detach(this);
            RestoreBodySettings();
            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.ClampMagnitude(velocity, MaximumThrowSpeed);
                Body.angularVelocity = Vector3.ClampMagnitude(angularVelocity, MaximumAngularSpeed);
            }
            if (drop)
            {
                // Serving and disposal inspect the tracked release pose before placement adjusts it.
                Dropped?.Invoke(this);
                if (!IsHeld && isActiveAndEnabled) RestOnSurface();
            }
            Released?.Invoke(this);
        }

        public void ResetHome()
        {
            if (!hasHome) CaptureHome();
            if (IsHeld) Release(Vector3.zero, Vector3.zero);
            if (parked)
            {
                parked = false;
                RestoreBodySettings();
            }
            Body.position = homeParent ? homeParent.TransformPoint(homePosition) : homePosition;
            Body.rotation = homeParent ? homeParent.rotation * homeRotation : homeRotation;
            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            RestOnSurface();
        }

        void OnCollisionEnter(Collision collision)
        {
            if (IsHeld || parked || restingSurfaces == null || !restingSurfaces.IsSurface(collision.collider)) return;
            for (int i = 0; i < collision.contactCount; i++)
                if (Vector3.Dot(collision.GetContact(i).normal, collision.collider.transform.up) > .7f)
                {
                    RestOnSurface(collision.collider);
                    return;
                }
        }

        void RestOnSurface(Collider landing = null)
        {
            if (restingSurfaces == null || !restingSurfaces.TryResolve(this, restingFootprint, landing, out Pose pose)) return;
            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Body.isKinematic = true;
            Body.useGravity = false;
            Body.position = pose.position;
            Body.rotation = pose.rotation;
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            parked = true;
        }

        void RememberBodySettings()
        {
            previousKinematic = Body.isKinematic;
            previousGravity = Body.useGravity;
            previousCollisionMode = Body.collisionDetectionMode;
        }

        void RestoreBodySettings()
        {
            Body.isKinematic = previousKinematic;
            Body.useGravity = previousGravity;
            Body.collisionDetectionMode = previousCollisionMode;
        }

        void OnDisable() { if (IsHeld) Release(Vector3.zero, Vector3.zero); }
    }
}
