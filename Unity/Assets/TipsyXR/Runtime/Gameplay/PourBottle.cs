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

        Grabbable grab;
        float initialMl;
        Material ownedStreamMaterial;

        void Awake() { grab = GetComponent<Grabbable>(); }
        void Start()
        {
            initialMl = RemainingMl;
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
            IsPouring = grab.IsHeld && RemainingMl > 0f && Time.timeScale > 0f
                && Vector3.Angle(transform.up, Vector3.up) >= MinimumTiltDegrees;
            if (Stream) Stream.enabled = IsPouring;
            if (!IsPouring) return;

            var start = Spout ? Spout.position : transform.position + transform.up * .2f;
            var direction = Physics.gravity.sqrMagnitude > .01f ? Physics.gravity.normalized : Vector3.down;
            var hits = Physics.RaycastAll(start, direction, MaximumPourDistance, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            Vector3 end = start + direction * MaximumPourDistance;
            DrinkVessel target = null;
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                end = hit.point;
                target = hit.collider.GetComponentInParent<DrinkVessel>();
                break;
            }

            float amount = Mathf.Min(RemainingMl, FlowMlPerSecond * Time.deltaTime);
            RemainingMl -= amount;
            float accepted = target ? target.ReceivePour(IngredientId, amount, start, end) : 0f;
            SpilledMl += amount - accepted;
            if (Stream)
            {
                Stream.SetPosition(0, start);
                Stream.SetPosition(1, end);
            }
        }

        public void Refill() { RemainingMl = initialMl > 0f ? initialMl : 1000f; SpilledMl = 0f; }
        void OnDisable() { IsPouring = false; if (Stream) Stream.enabled = false; }
        void OnDestroy() { if (ownedStreamMaterial) Destroy(ownedStreamMaterial); }
    }
}
