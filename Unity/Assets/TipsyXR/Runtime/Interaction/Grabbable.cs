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
        public float MaximumThrowSpeed = 3f;
        public float MaximumAngularSpeed = 10f;
        public event Action<Grabbable> Released;

        Vector3 homePosition, grabOffset;
        Quaternion homeRotation, grabRotation;
        Transform homeParent;
        bool previousKinematic, previousGravity;
        CollisionDetectionMode previousCollisionMode;
        bool hasHome;

        void Awake() { cachedBody = GetComponent<Rigidbody>(); }
        void Start() { if (!hasHome) CaptureHome(); }

        public void CaptureHome()
        {
            homeParent = transform.parent;
            homePosition = transform.localPosition;
            homeRotation = transform.localRotation;
            hasHome = true;
        }

        public bool TryAcquire(XRHand hand)
        {
            if (!isActiveAndEnabled || hand == null || Owner != null) return false;
            Owner = hand;
            grabOffset = hand.transform.InverseTransformPoint(transform.position);
            grabRotation = Quaternion.Inverse(hand.transform.rotation) * transform.rotation;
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
            return true;
        }

        void FixedUpdate()
        {
            if (Owner == null) return;
            Body.MovePosition(Owner.transform.TransformPoint(grabOffset));
            Body.MoveRotation(Owner.transform.rotation * grabRotation);
        }

        public void Release(Vector3 velocity, Vector3 angularVelocity)
        {
            if (Owner == null) return;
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
