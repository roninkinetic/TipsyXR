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
        public Grabbable Grab { get; private set; }
        public event Action<DrinkVessel> PouredInto;

        readonly RaycastHit[] pourHits = new RaycastHit[16];
        float initialMl;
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
            Stream.enabled = false;
        }

        void Update()
        {
            if (usesTap) return;
            IsSpilling = false;
            float angle = Grab.IsHeld ? Vector3.Angle(transform.up, Vector3.up) : 0f;
            IsPouring = Grab.IsHeld && RemainingMl > 0f && Time.timeScale > 0f && angle >= MinimumTiltDegrees;
            if (Stream) Stream.enabled = IsPouring;
            if (!IsPouring) return;

            var start = Spout ? Spout.position : transform.position + transform.up * .2f;
            var direction = Physics.gravity.sqrMagnitude > .01f ? Physics.gravity.normalized : Vector3.down;
            Vector3 end = start + direction * MaximumPourDistance;
            DrinkVessel target = null;
            if (TryFindPourImpact(start, direction, MaximumPourDistance, out var impact))
            {
                end = impact.point;
                target = impact.collider.GetComponentInParent<DrinkVessel>();
            }

            // A small tilt gives the player a way to top off the glass.
            float tilt = Mathf.InverseLerp(MinimumTiltDegrees, Mathf.Max(145f, MinimumTiltDegrees + 1f), angle);
            Dispense(target, FlowMlPerSecond * Mathf.Lerp(.25f, 1f, tilt) * Time.deltaTime, start, end, hasDrain: false);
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
                TryFindPourImpact(start, toDrain.normalized, toDrain.magnitude, out var hit))
            {
                var vessel = hit.collider.GetComponentInParent<DrinkVessel>();
                if (vessel && vessel.Grab.IsHeld && vessel.Grab.Owner != tapHand)
                {
                    glass = vessel;
                    end = hit.point;
                }
            }

            IsPouring = true;
            IsDraining = !glass;
            if (Stream) Stream.enabled = true;
            Dispense(glass, FlowMlPerSecond * flow * deltaTime, start, end, hasDrain: true);
        }

        void Dispense(DrinkVessel target, float requestedMl, Vector3 start, Vector3 end, bool hasDrain)
        {
            float amount = Mathf.Min(RemainingMl, requestedMl);
            RemainingMl -= amount;
            float accepted = target ? target.ReceivePour(IngredientId, amount, start, end) : 0f;
            if (accepted > 0f) PouredInto?.Invoke(target);
            float spilled = hasDrain ? 0f : amount - accepted;
            IsSpilling = spilled > .0001f;
            SpilledMl += spilled;
            if (Stream)
            {
                Stream.SetPosition(0, start);
                Stream.SetPosition(1, end);
            }
        }

        bool TryFindPourImpact(Vector3 start, Vector3 direction, float distance, out RaycastHit impact)
        {
            RaycastHit[] hits = pourHits;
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
                if (hit.distance >= nearest || hit.collider.transform.IsChildOf(transform)) continue;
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
        internal void StopPouring() { IsPouring = IsSpilling = IsDraining = false; if (Stream) Stream.enabled = false; }
        void OnDisable() => StopPouring();
        void OnDestroy() { if (ownedStreamMaterial) Destroy(ownedStreamMaterial); }
    }
}
