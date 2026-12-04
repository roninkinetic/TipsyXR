using System;
using System.Collections.Generic;
using TipsyXR.Interaction;
using TipsyXR.Presentation;
using UnityEngine;

namespace TipsyXR.Gameplay
{
    [RequireComponent(typeof(BoxCollider), typeof(SinkDumpEffect))]
    public sealed class DrinkSink : MonoBehaviour
    {
        const float HalfOpeningWidth = .164f;
        const float HalfOpeningDepth = .115f;
        const float MaximumDropHeight = .35f;
        const float InvertedThreshold = -.17f;

        public event Action<DrinkVessel> Drained;

        readonly Dictionary<DrinkVessel, int> inside = new();
        readonly List<DrinkVessel> nearby = new();
        SinkDumpEffect dumpEffect;

        void Awake()
        {
            var trigger = GetComponent<BoxCollider>();
            dumpEffect = GetComponent<SinkDumpEffect>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, .15f, 0f);
            // A tilted glass can be mostly outside the basin while its mouth is above it.
            trigger.size = new Vector3(.66f, .57f, .54f);
        }

        void OnTriggerEnter(Collider other)
        {
            var vessel = other.GetComponentInParent<DrinkVessel>();
            if (!vessel || !vessel.Grab) return;
            inside.TryGetValue(vessel, out int count);
            if (count == 0) vessel.Grab.Dropped += OnDropped;
            inside[vessel] = count + 1;
        }

        void OnTriggerExit(Collider other)
        {
            var vessel = other.GetComponentInParent<DrinkVessel>();
            if (!vessel || !inside.TryGetValue(vessel, out int count)) return;
            if (count > 1) inside[vessel] = count - 1;
            else
            {
                if (vessel.Grab) vessel.Grab.Dropped -= OnDropped;
                inside.Remove(vessel);
            }
        }

        void FixedUpdate()
        {
            if (inside.Count == 0) return;
            nearby.Clear();
            nearby.AddRange(inside.Keys);
            foreach (var vessel in nearby)
            {
                if (!vessel) { inside.Remove(vessel); continue; }
                if (!IsTipped(vessel.Grab, transform)) continue;

                Vector3 localMouth = LocalMouth(vessel);
                if (IsOverBasin(transform.InverseTransformPoint(vessel.Grab.GetTrackedPoint(localMouth)))) Empty(vessel);
            }
            nearby.Clear();
        }

        void OnDropped(Grabbable item) => NotifyGlassReleased(item.GetComponent<DrinkVessel>());

        internal void NotifyGlassReleased(DrinkVessel vessel)
        {
            if (isActiveAndEnabled && vessel && IsOverBasin(transform.InverseTransformPoint(vessel.Grab.Body.position)))
                Empty(vessel);
        }

        internal static bool IsTipped(Grabbable glass, Transform sink) => glass && glass.IsHeld &&
            Vector3.Dot(glass.GetTrackedRotation() * Vector3.up, sink.up) <= InvertedThreshold;

        internal static bool IsOverBasin(Vector3 local) =>
            Mathf.Abs(local.x) <= HalfOpeningWidth && Mathf.Abs(local.z) <= HalfOpeningDepth &&
            local.y >= -.045f && local.y <= MaximumDropHeight;

        void Empty(DrinkVessel vessel)
        {
            if (!vessel.IsLiquidAvailable) return;
            var mix = vessel.Mix;
            if (mix == null || (mix.TotalMl <= .001f && mix.OverflowMl <= .001f && !mix.HasIce &&
                mix.Garnishes.Count == 0 && mix.ProcessingTags.Count == 0)) return;

            if (dumpEffect && mix.TotalMl > .001f)
            {
                var heldGlass = vessel.Grab.IsHeld ? vessel.Grab : null;
                var drain = transform.TransformPoint(new Vector3(0f, -.022f, .025f));
                dumpEffect.Play(drain, vessel.MixedLiquidColor(), mix.TotalMl, heldGlass, LocalMouth(vessel));
            }
            vessel.ClearDrink();
            Drained?.Invoke(vessel);
        }

        static Vector3 LocalMouth(DrinkVessel vessel) => vessel.Mouth
            ? vessel.transform.InverseTransformPoint(vessel.Mouth.position) : Vector3.up * .12f;

        void OnDisable()
        {
            foreach (var vessel in inside.Keys)
                if (vessel && vessel.Grab) vessel.Grab.Dropped -= OnDropped;
            inside.Clear();
        }
    }
}
