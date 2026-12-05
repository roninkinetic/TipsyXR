using System;
using System.Collections.Generic;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Gameplay
{
    [RequireComponent(typeof(Collider))]
    public sealed class ServeZone : MonoBehaviour
    {
        public OrderManager Orders;
        readonly Dictionary<DrinkVessel, int> inside = new Dictionary<DrinkVessel, int>();
        readonly List<DrinkVessel> candidates = new List<DrinkVessel>();
        readonly HashSet<DrinkVessel> dropped = new HashSet<DrinkVessel>();
        int placementRevision;
        Func<bool> canServe;
        Func<bool> acceptsEmpty;
        Action<DrinkVessel> serve;

        internal void RouteToSeat(Func<bool> seatHasTicket, Action<DrinkVessel> submitToSeat, Func<bool> reportEmptyGlass = null)
        {
            canServe = seatHasTicket;
            serve = submitToSeat;
            acceptsEmpty = reportEmptyGlass;
            ClearPendingDrops();
        }

        bool HasOpenTicket => canServe?.Invoke() ?? (Orders && !Orders.CurrentOrderComplete);

        void Awake() { GetComponent<Collider>().isTrigger = true; }
        void OnTriggerEnter(Collider other)
        {
            if (!isActiveAndEnabled) return;
            var vessel = other.GetComponentInParent<DrinkVessel>();
            if (!vessel || vessel.IsShaker) return;
            inside.TryGetValue(vessel, out int count);
            if (count == 0) vessel.Grab.Dropped += OnDropped;
            inside[vessel] = count + 1;
        }
        void OnTriggerExit(Collider other)
        {
            var vessel = other.GetComponentInParent<DrinkVessel>();
            if (!vessel || !inside.TryGetValue(vessel, out int count)) return;
            if (count <= 1)
            {
                vessel.Grab.Dropped -= OnDropped;
                inside.Remove(vessel);
            }
            else inside[vessel] = count - 1;
        }

        void OnDropped(Grabbable item) => NotifyGlassReleased(item.GetComponent<DrinkVessel>());

        internal void NotifyGlassReleased(DrinkVessel vessel)
        {
            if (CanServeAtPlacement(vessel)) dropped.Add(vessel);
        }

        internal void ClearPendingDrops()
        {
            dropped.Clear();
            placementRevision++;
        }

        void FixedUpdate()
        {
            if (dropped.Count == 0) return;
            int revision = placementRevision;
            candidates.Clear();
            candidates.AddRange(dropped);
            dropped.Clear();
            foreach (var vessel in candidates)
            {
                if (revision != placementRevision || !HasOpenTicket) break;
                if (!vessel || vessel.Grab.IsHeld || !vessel.IsLiquidAvailable) continue;
                if (serve != null) serve(vessel);
                else Orders.Submit(vessel);
            }
            candidates.Clear();
        }

        public bool CanServeAtPlacement(DrinkVessel vessel)
        {
            if (!isActiveAndEnabled || !HasOpenTicket || !vessel || vessel.IsShaker ||
                !vessel.IsLiquidAvailable || (vessel.Mix.TotalMl <= .1f && acceptsEmpty?.Invoke() != true))
                return false;
            var body = vessel.Grab.Body;
            Vector3 placement = transform.InverseTransformPoint(body.position);
            if (Mathf.Abs(placement.x) > .55f || Mathf.Abs(placement.z) > .55f ||
                Vector3.Dot(body.rotation * Vector3.up, transform.up) < .72f ||
                !vessel.TryGetComponent<Collider>(out var glassCollider) ||
                !TryGetComponent<Collider>(out var servingCollider)) return false;

            // The hand can release between physics steps. Test the body pose
            // against the coaster instead of relying on a previous trigger event.
            return Physics.ComputePenetration(servingCollider, transform.position, transform.rotation,
                glassCollider, body.position, body.rotation, out _, out _);
        }

        void OnDisable()
        {
            foreach (var vessel in inside.Keys)
                if (vessel && vessel.Grab) vessel.Grab.Dropped -= OnDropped;
            inside.Clear();
            ClearPendingDrops();
        }
    }
}
