using System;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Gameplay
{
    public sealed class ShakerLiquidTransfer : MonoBehaviour
    {
        const float FlowMlPerSecond = 225f;
        const float MinimumTilt = 98f;
        const float PourDistance = .50f;
        const float FillQuietSeconds = .30f;

        readonly RaycastHit[] hits = new RaycastHit[16];
        DrinkVessel shaker;
        XRHand left, right;
        Func<bool> inputReady, canPourFromShaker;
        Action readyWhileHeld;
        Action<DrinkVessel> selectGlass;
        LineRenderer stream;
        Material streamMaterial;
        float streamWidth;
        bool fillPending;
        float lastFill;

        internal void Configure(DrinkVessel vessel, XRHand leftHand, XRHand rightHand, Func<bool> ready,
            Func<bool> canPourOut, Action onReadyWhileHeld, Action<DrinkVessel> onGlassFilled)
        {
            shaker = vessel;
            left = leftHand;
            right = rightHand;
            inputReady = ready;
            canPourFromShaker = canPourOut;
            readyWhileHeld = onReadyWhileHeld;
            selectGlass = onGlassFilled;
            shaker.LiquidReceived += MarkFilled;

            var streamObject = new GameObject("Shaker pour stream");
            streamObject.transform.SetParent(transform, false);
            stream = streamObject.AddComponent<LineRenderer>();
            stream.useWorldSpace = true;
            stream.positionCount = 2;
            stream.startWidth = .009f;
            stream.endWidth = .007f;
            streamWidth = stream.widthMultiplier;
            stream.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            stream.receiveShadows = false;
            stream.enabled = false;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (shader)
            {
                streamMaterial = new Material(shader);
                stream.sharedMaterial = streamMaterial;
            }
        }

        void Update()
        {
            if (!shaker || !shaker.IsLiquidAvailable || inputReady?.Invoke() == false || Time.deltaTime <= 0f)
            {
                if (stream) stream.enabled = false;
                return;
            }

            bool pouring = (canPourFromShaker?.Invoke() != false && TryPourHeld(shaker, Time.deltaTime)) ||
                TryPourHeldGlass(left, Time.deltaTime) || TryPourHeldGlass(right, Time.deltaTime);
            if (stream) stream.enabled = pouring;

            // A shaker already in the other hand can start once new ingredients settle.
            if (fillPending && Time.time - lastFill >= FillQuietSeconds)
            {
                fillPending = false;
                if (shaker.Grab.IsHeld && shaker.Mix.Ingredients.Count >= 2 && !shaker.Mix.ProcessingTags.Contains("shaken"))
                    readyWhileHeld?.Invoke();
            }
        }

        bool TryPourHeldGlass(XRHand hand, float deltaTime) => hand && hand.HeldObject &&
            hand.HeldObject.TryGetComponent<DrinkVessel>(out var glass) && !glass.IsShaker && TryPourHeld(glass, deltaTime);

        bool TryPourHeld(DrinkVessel source, float deltaTime)
        {
            if (!source.Grab.Owner || !source.Grab.Owner.IsTracked || source.Mix.TotalMl <= 0f) return false;
            float flow = PourBottle.TiltFlow(Vector3.Angle(source.transform.up, Vector3.up), MinimumTilt);
            if (flow <= 0f) return false;

            Vector3 start = source.PourOrigin;
            Vector3 down = Physics.gravity.sqrMagnitude > .01f ? Physics.gravity.normalized : Vector3.down;
            if (!PourBottle.TryFindPourImpact(source.transform, hits, start, down, PourDistance, out var hit)) return false;
            var receiver = hit.collider.GetComponentInParent<DrinkVessel>();
            Color color = source.MixedLiquidColor();
            float moved = source.TransferInto(receiver, FlowMlPerSecond * flow * deltaTime, start, hit.point, out var entry);
            if (moved <= 0f) return false;

            if (stream)
            {
                stream.widthMultiplier = streamWidth * Mathf.Lerp(.20f, 1f, Mathf.Sqrt(flow));
                stream.SetPosition(0, start);
                stream.SetPosition(1, entry);
                if (streamMaterial) streamMaterial.color = color;
            }
            if (!receiver.IsShaker) selectGlass?.Invoke(receiver);
            return true;
        }

        void MarkFilled(DrinkVessel vessel)
        {
            lastFill = Time.time;
            fillPending = true;
        }

        void OnDisable() { if (stream) stream.enabled = false; }

        void OnDestroy()
        {
            if (shaker) shaker.LiquidReceived -= MarkFilled;
            if (streamMaterial) Destroy(streamMaterial);
        }
    }
}
