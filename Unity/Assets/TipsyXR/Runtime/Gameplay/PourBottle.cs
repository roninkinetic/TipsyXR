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
        public Grabbable Grab { get; private set; }
        public event Action<DrinkVessel> PouredInto;

        readonly RaycastHit[] pourHits = new RaycastHit[16];
        float initialMl;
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
            IsSpilling = false;
            float angle = Grab.IsHeld ? Vector3.Angle(transform.up, Vector3.up) : 0f;
            IsPouring = Grab.IsHeld && RemainingMl > 0f && Time.timeScale > 0f && angle >= MinimumTiltDegrees;
            if (Stream) Stream.enabled = IsPouring;
            if (!IsPouring) return;

            var start = Spout ? Spout.position : transform.position + transform.up * .2f;
            var direction = Physics.gravity.sqrMagnitude > .01f ? Physics.gravity.normalized : Vector3.down;
            Vector3 end = start + direction * MaximumPourDistance;
            DrinkVessel target = null;
            if (TryFindPourImpact(start, direction, out var impact))
            {
                end = impact.point;
                target = impact.collider.GetComponentInParent<DrinkVessel>();
            }

            // A small tilt gives the player a way to top off the glass.
            float tilt = Mathf.InverseLerp(MinimumTiltDegrees, Mathf.Max(145f, MinimumTiltDegrees + 1f), angle);
            float amount = Mathf.Min(RemainingMl, FlowMlPerSecond * Mathf.Lerp(.25f, 1f, tilt) * Time.deltaTime);
            RemainingMl -= amount;
            float accepted = target ? target.ReceivePour(IngredientId, amount, start, end) : 0f;
            if (accepted > 0f) PouredInto?.Invoke(target);
            float spilled = amount - accepted;
            IsSpilling = spilled > .0001f;
            SpilledMl += spilled;
            if (Stream)
            {
                Stream.SetPosition(0, start);
                Stream.SetPosition(1, end);
            }
        }

        bool TryFindPourImpact(Vector3 start, Vector3 direction, out RaycastHit impact)
        {
            RaycastHit[] hits = pourHits;
            int count = Physics.RaycastNonAlloc(start, direction, hits, MaximumPourDistance, ~0, QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(start, direction, MaximumPourDistance, ~0, QueryTriggerInteraction.Ignore);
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
        void OnDisable() { IsPouring = IsSpilling = false; if (Stream) Stream.enabled = false; }
        void OnDestroy() { if (ownedStreamMaterial) Destroy(ownedStreamMaterial); }
    }
}
