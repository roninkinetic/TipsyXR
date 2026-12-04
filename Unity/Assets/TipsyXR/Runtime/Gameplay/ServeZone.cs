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

        void Awake() { GetComponent<Collider>().isTrigger = true; }
        void OnTriggerEnter(Collider other)
        {
            var vessel = other.GetComponentInParent<DrinkVessel>();
            if (!vessel) return;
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
                dropped.Remove(vessel);
            }
            else inside[vessel] = count - 1;
        }

        void OnDropped(Grabbable item)
        {
            var vessel = item.GetComponent<DrinkVessel>();
            if (CanServeAtPlacement(vessel)) dropped.Add(vessel);
        }

        void FixedUpdate()
        {
            if (dropped.Count == 0) return;
            candidates.Clear();
            candidates.AddRange(dropped);
            dropped.Clear();
            foreach (var vessel in candidates)
                if (CanServeAtPlacement(vessel) && !vessel.Grab.IsHeld) Orders.Submit(vessel);
            candidates.Clear();
        }

        public bool CanServeAtPlacement(DrinkVessel vessel)
        {
            if (!Orders || Orders.CurrentOrderComplete || !vessel || !inside.ContainsKey(vessel) || vessel.Mix.TotalMl <= .1f)
                return false;
            var body = vessel.Grab.Body;
            Vector3 placement = transform.InverseTransformPoint(body.position);
            return Mathf.Abs(placement.x) <= .55f && Mathf.Abs(placement.z) <= .55f
                && Vector3.Dot(body.rotation * Vector3.up, transform.up) >= .72f;
        }

        void OnDisable()
        {
            foreach (var vessel in inside.Keys)
                if (vessel && vessel.Grab) vessel.Grab.Dropped -= OnDropped;
            inside.Clear();
            dropped.Clear();
        }
    }
}
