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
        readonly HashSet<DrinkVessel> attempted = new HashSet<DrinkVessel>();

        void Awake() { GetComponent<Collider>().isTrigger = true; }
        void OnTriggerEnter(Collider other)
        {
            var vessel = other.GetComponentInParent<DrinkVessel>();
            if (!vessel) return;
            inside.TryGetValue(vessel, out int count);
            inside[vessel] = count + 1;
        }
        void OnTriggerExit(Collider other)
        {
            var vessel = other.GetComponentInParent<DrinkVessel>();
            if (!vessel || !inside.TryGetValue(vessel, out int count)) return;
            if (count <= 1) { inside.Remove(vessel); attempted.Remove(vessel); }
            else inside[vessel] = count - 1;
        }
        void FixedUpdate()
        {
            if (!Orders) return;
            candidates.Clear();
            foreach (var entry in inside) candidates.Add(entry.Key);
            foreach (var vessel in candidates)
            {
                if (!vessel) { inside.Remove(vessel); attempted.Remove(vessel); continue; }
                if (vessel.Grab.IsHeld) { attempted.Remove(vessel); continue; }
                if (attempted.Contains(vessel) || !CanServeAtPlacement(vessel)) continue;
                attempted.Add(vessel);
                Orders.Submit(vessel);
            }
        }

        public bool CanServeAtPlacement(DrinkVessel vessel)
        {
            if (!Orders || Orders.CurrentOrderComplete || !vessel || !inside.ContainsKey(vessel) || vessel.Mix.TotalMl <= .1f)
                return false;
            Vector3 placement = transform.InverseTransformPoint(vessel.transform.position);
            return Mathf.Abs(placement.x) <= .55f && Mathf.Abs(placement.z) <= .55f
                && Vector3.Dot(vessel.transform.up, transform.up) >= .72f;
        }
        void OnDisable() { inside.Clear(); attempted.Clear(); }
    }
}
