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
        public float MaximumThrowSpeed = 3f;
        public float MaximumAngularSpeed = 10f;
        public event Action<Grabbable> Acquired;
        public event Action<Grabbable> Released;
        public event Action<Grabbable> Dropped;

        Vector3 homePosition, grabOffset;
        Quaternion homeRotation, grabRotation;
        Vector3 gripPosition;
        Quaternion gripRotation;
        Transform homeParent;
        bool previousKinematic, previousGravity;
        CollisionDetectionMode previousCollisionMode;
        bool hasHome, hasGripPose;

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

        public bool TryAcquire(XRHand hand, bool alignToGrip = true, bool fromDistance = false)
        {
            if (!isActiveAndEnabled || hand == null || Owner != null || (fromDistance && !AllowRemoteGrab)) return false;
            Owner = hand;
            grabOffset = fromDistance ? Vector3.zero : hand.transform.InverseTransformPoint(transform.position);
            grabRotation = Quaternion.Inverse(hand.transform.rotation) * transform.rotation;
            if (hasGripPose && alignToGrip)
            {
                grabRotation = gripRotation;
                grabOffset = -(grabRotation * Vector3.Scale(gripPosition, transform.lossyScale));
            }
            previousKinematic = Body.isKinematic;
            previousGravity = Body.useGravity;
            previousCollisionMode = Body.collisionDetectionMode;
            if (!previousKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            Body.isKinematic = true;
            Body.useGravity = false;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            if (fromDistance)
            {
                Body.position = GetTrackedPoint(Vector3.zero);
                Body.rotation = GetTrackedRotation();
            }
            Acquired?.Invoke(this);
            return true;
        }

        void FixedUpdate()
        {
            if (Owner == null) return;
            Body.MovePosition(GetTrackedPoint(Vector3.zero));
            Body.MoveRotation(GetTrackedRotation());
        }

        public Quaternion GetTrackedRotation() => Owner ? Owner.transform.rotation * grabRotation : transform.rotation;

        public Vector3 GetTrackedPoint(Vector3 localPoint) => Owner
            ? Owner.transform.TransformPoint(grabOffset) + GetTrackedRotation() * Vector3.Scale(localPoint, transform.lossyScale)
            : transform.TransformPoint(localPoint);

        public void Release(Vector3 velocity, Vector3 angularVelocity) => Release(velocity, angularVelocity, false);

        public void Drop(Vector3 velocity, Vector3 angularVelocity) => Release(velocity, angularVelocity, true);

        void Release(Vector3 velocity, Vector3 angularVelocity, bool drop)
        {
            if (Owner == null) return;
            if (drop)
            {
                // The release can occur between physics steps. Use the pose from
                // the input sample that actually released the prop.
                Body.position = GetTrackedPoint(Vector3.zero);
                Body.rotation = GetTrackedRotation();
            }
            var oldOwner = Owner;
            Owner = null;
            oldOwner.Detach(this);
            Body.isKinematic = previousKinematic;
            Body.useGravity = previousGravity;
            Body.collisionDetectionMode = previousCollisionMode;
            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.ClampMagnitude(velocity, MaximumThrowSpeed);
                Body.angularVelocity = Vector3.ClampMagnitude(angularVelocity, MaximumAngularSpeed);
            }
            if (drop) Dropped?.Invoke(this);
            Released?.Invoke(this);
        }

        public void ResetHome()
        {
            if (!hasHome) CaptureHome();
            if (IsHeld) Release(Vector3.zero, Vector3.zero);
            Body.position = homeParent ? homeParent.TransformPoint(homePosition) : homePosition;
            Body.rotation = homeParent ? homeParent.rotation * homeRotation : homeRotation;
            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
        }

        void OnDisable() { if (IsHeld) Release(Vector3.zero, Vector3.zero); }
    }
}
