using System;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Gameplay
{
    [RequireComponent(typeof(Grabbable))]
    public sealed class PourBottle : MonoBehaviour
    {
        public string IngredientId = "gin";
        public float RemainingMl = 1000f;
        public float FlowMlPerSecond = 65f;
        public float MinimumTiltDegrees = 100f;
        public float MaximumPourDistance = 1.5f;
        public Transform Spout;
        public Color StreamColor = Color.green;
        public LineRenderer Stream;
        public float SpilledMl { get; private set; }
        public bool IsPouring { get; private set; }
        public bool IsSpilling { get; private set; }
        public bool IsDraining { get; private set; }
        public DrinkVessel PourTarget { get; private set; }
        public Grabbable Grab { get; private set; }
        public event Action<DrinkVessel> PouredInto;

        readonly RaycastHit[] pourHits = new RaycastHit[16];
        float initialMl;
        float initialStreamWidth = 1f;
        bool usesTap;
        Material ownedStreamMaterial;

        void Awake() { Grab = GetComponent<Grabbable>(); }
        void Start()
        {
            if (initialMl <= 0f) initialMl = RemainingMl;
            if (!Stream)
            {
                var streamObject = new GameObject("Pour stream");
                streamObject.transform.SetParent(transform, false);
                Stream = streamObject.AddComponent<LineRenderer>();
                Stream.useWorldSpace = true;
                Stream.positionCount = 2;
                Stream.startWidth = .009f;
                Stream.endWidth = .006f;
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                if (shader)
                {
                    ownedStreamMaterial = new Material(shader);
                    ownedStreamMaterial.color = StreamColor;
                    Stream.material = ownedStreamMaterial;
                }
            }
            Stream.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Stream.receiveShadows = false;
            Stream.startColor = StreamColor;
            Stream.endColor = StreamColor;
            initialStreamWidth = Stream.widthMultiplier;
            Stream.enabled = false;
        }

        void Update()
        {
            if (usesTap) return;
            float flow = Grab.IsHeld ? TiltFlow(Vector3.Angle(transform.up, Vector3.up), MinimumTiltDegrees) : 0f;
            if (flow <= 0f || RemainingMl <= 0f || Time.deltaTime <= 0f)
            {
                StopPouring();
                return;
            }

            IsPouring = true;
            if (Stream)
            {
                Stream.enabled = true;
                Stream.widthMultiplier = initialStreamWidth * Mathf.Lerp(.16f, 1f, Mathf.Sqrt(flow));
            }

            var start = Spout ? Spout.position : transform.position + transform.up * .2f;
            var direction = Physics.gravity.sqrMagnitude > .01f ? Physics.gravity.normalized : Vector3.down;
            Vector3 end = start + direction * MaximumPourDistance;
            DrinkVessel target = null;
            if (TryFindPourImpact(transform, pourHits, start, direction, MaximumPourDistance, out var impact))
            {
                end = impact.point;
                target = impact.collider.GetComponentInParent<DrinkVessel>();
            }

            Dispense(target, FlowMlPerSecond * flow * Time.deltaTime, start, end);
        }

        internal static float TiltFlow(float angle, float minimumTilt)
        {
            float fullTilt = Mathf.Max(145f, minimumTilt + 1f);
            float tilt = Mathf.InverseLerp(minimumTilt, fullTilt, angle);
            // Ease through the first nine degrees to start and stop a small top-up.
            float opening = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(minimumTilt, Mathf.Min(minimumTilt + 9f, fullTilt), angle));
            return Mathf.Lerp(.25f, 1f, tilt) * opening;
        }

        internal void UseDraftTap() => usesTap = true;

        internal void FlowFromTap(float flow, float deltaTime, Vector3 drain, XRHand tapHand)
        {
            if (!tapHand || !Spout || flow <= 0f || deltaTime <= 0f || RemainingMl <= 0f)
            {
                StopPouring();
                return;
            }

            Vector3 start = Spout.position;
            Vector3 toDrain = drain - start;
            Vector3 end = drain;
            DrinkVessel glass = null;
            if (toDrain.sqrMagnitude > .001f &&
                TryFindPourImpact(transform, pourHits, start, toDrain.normalized, toDrain.magnitude, out var hit))
            {
                var vessel = hit.collider.GetComponentInParent<DrinkVessel>();
                if (vessel && vessel.Grab.IsHeld && vessel.Grab.Owner != tapHand)
                {
                    glass = vessel;
                    end = hit.point;
                }
            }

            IsPouring = true;
            if (Stream) Stream.enabled = true;
            Dispense(glass, FlowMlPerSecond * flow * deltaTime, start, end, drain);
        }

        void Dispense(DrinkVessel target, float requestedMl, Vector3 start, Vector3 end, Vector3? drain = null)
        {
            float amount = Mathf.Min(RemainingMl, requestedMl);
            RemainingMl -= amount;
            float accepted = 0f;
            IsDraining = false;
            PourTarget = null;
            if (target && target.TryReceivePour(IngredientId, amount, start, end, out accepted, out var entry))
            {
                PourTarget = target;
                end = entry;
            }
            else if (drain.HasValue)
            {
                IsDraining = true;
                end = drain.Value;
            }
            if (accepted > 0f) PouredInto?.Invoke(target);
            float spilled = drain.HasValue ? 0f : amount - accepted;
            IsSpilling = spilled > .0001f;
            SpilledMl += spilled;
            if (Stream)
            {
                Stream.SetPosition(0, start);
                Stream.SetPosition(1, end);
            }
        }

        internal static bool TryFindPourImpact(Transform source, RaycastHit[] hits, Vector3 start, Vector3 direction,
            float distance, out RaycastHit impact)
        {
            int count = Physics.RaycastNonAlloc(start, direction, hits, distance, ~0, QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(start, direction, distance, ~0, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            float nearest = float.PositiveInfinity;
            impact = default;
            for (int index = 0; index < count; index++)
            {
                RaycastHit hit = hits[index];
                if (hit.distance >= nearest || hit.collider.transform.IsChildOf(source)) continue;
                nearest = hit.distance;
                impact = hit;
            }
            return impact.collider != null;
        }

        public void Refill() { RemainingMl = initialMl > 0f ? initialMl : 1000f; SpilledMl = 0f; }

        public void RestoreSupply(float remaining)
        {
            if (float.IsNaN(remaining) || float.IsInfinity(remaining)) return;
            // Capture the authored capacity even when restored before Start.
            if (initialMl <= 0f) initialMl = RemainingMl;
            RemainingMl = Mathf.Clamp(remaining, 0f, initialMl);
        }
        internal void StopPouring()
        {
            IsPouring = IsSpilling = IsDraining = false;
            PourTarget = null;
            if (Stream) Stream.enabled = false;
        }
        void OnDisable() => StopPouring();
        void OnDestroy() { if (ownedStreamMaterial) Destroy(ownedStreamMaterial); }
    }
}
