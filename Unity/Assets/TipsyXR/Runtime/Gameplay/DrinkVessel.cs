using System;
using TipsyXR.Domain;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Gameplay
{
    [RequireComponent(typeof(Grabbable))]
    public sealed class DrinkVessel : MonoBehaviour
    {
        const float MouthEntryTolerance = .02f;

        public float CapacityMl = 250f;
        public string GlassType = "shot";
        public Transform Mouth;
        public float MouthRadius = .065f;
        public Transform FillVisual;
        public Color LiquidColor = new Color(.7f, .85f, .35f);
        public DrinkMix Mix { get; private set; }
        public Grabbable Grab { get; private set; }
        public bool IsShaker { get; private set; }
        public bool IsLiquidAvailable => LiquidIsAvailable?.Invoke() != false;
        internal Func<bool> LiquidIsAvailable;
        internal Func<bool> CanReceiveLiquid;
        internal event Action<DrinkVessel> LiquidReceived;

        Vector3 fillScale, fillPosition;
        Renderer fillRenderer;
        bool visualCaptured;
        MaterialPropertyBlock fillProperties;

        void Awake()
        {
            Grab = GetComponent<Grabbable>();
            Mix = new DrinkMix(CapacityMl) { GlassType = GlassType };
            if (fillProperties == null) fillProperties = new MaterialPropertyBlock();
        }

        public void Initialize(float capacityMl, string glassType, Transform fillVisual = null, Transform mouth = null, bool isShaker = false)
        {
            Grab = GetComponent<Grabbable>();
            CapacityMl = Mathf.Max(1f, capacityMl);
            GlassType = glassType;
            IsShaker = isShaker;
            Mix = new DrinkMix(CapacityMl) { GlassType = glassType };
            if (fillVisual) FillVisual = fillVisual;
            if (mouth) Mouth = mouth;
            visualCaptured = false;
            UpdateVisual();
        }

        public float ReceivePour(string ingredient, float amountMl, Vector3 spoutPosition, Vector3 impactPosition)
        {
            TryReceivePour(ingredient, amountMl, spoutPosition, impactPosition, out float accepted, out _);
            return accepted;
        }

        internal bool TryReceivePour(string ingredient, float amountMl, Vector3 spoutPosition, Vector3 impactPosition,
            out float accepted, out Vector3 entry)
        {
            accepted = 0f;
            if (!TryFindPourEntry(spoutPosition, impactPosition, out entry)) return false;
            accepted = Mix.AddLiquid(ingredient, amountMl);
            if (accepted > 0f)
            {
                Mix.ProcessingTags.Remove("shaken");
                LiquidReceived?.Invoke(this);
            }
            return true;
        }

        internal Vector3 PourOrigin => Mouth ? Mouth.position : transform.position + transform.up * .15f;

        internal float TransferInto(DrinkVessel destination, float requestedMl, Vector3 start, Vector3 impact, out Vector3 entry)
        {
            entry = impact;
            if (!IsLiquidAvailable || !destination || destination == this || destination.IsShaker == IsShaker ||
                (destination.IsShaker && Mix.Garnishes.Contains(OrderManager.TutorialSlice)) ||
                !destination.TryFindPourEntry(start, impact, out entry)) return 0f;
            float received = Mix.TransferLiquidTo(destination.Mix, requestedMl);
            if (received > 0f) destination.LiquidReceived?.Invoke(destination);
            return received;
        }

        bool TryFindPourEntry(Vector3 spoutPosition, Vector3 impactPosition, out Vector3 entry)
        {
            entry = impactPosition;
            if (!IsLiquidAvailable || CanReceiveLiquid?.Invoke() == false) return false;
            var rim = PourOrigin;
            Vector3 up = transform.up;
            if (Vector3.Dot(up, Vector3.up) < .6f) return false;

            // The collider finds the cup. The stream must also cross its angled opening.
            Vector3 path = impactPosition - spoutPosition;
            float pathLength = path.magnitude;
            if (pathLength < .0001f) return false;
            Vector3 direction = path / pathLength;
            float incidence = Vector3.Dot(direction, up);
            if (incidence >= -.0001f) return false;
            float distanceToRim = Vector3.Dot(rim - spoutPosition, up) / incidence;
            if (distanceToRim < -MouthEntryTolerance || distanceToRim > pathLength + MouthEntryTolerance) return false;
            Vector3 crossing = spoutPosition + direction * distanceToRim;
            if ((crossing - rim).sqrMagnitude > MouthRadius * MouthRadius) return false;

            if (distanceToRim > 0f) entry = crossing;
            return true;
        }

        public void ClearDrink() { Mix.Clear(); UpdateVisual(); }

        void LateUpdate() { UpdateVisual(); }

        void UpdateVisual()
        {
            if (!FillVisual || Mix == null) return;
            if (!visualCaptured)
            {
                fillScale = FillVisual.localScale;
                fillPosition = FillVisual.localPosition;
                fillRenderer = FillVisual.GetComponent<Renderer>();
                visualCaptured = true;
            }
            float fraction = Mathf.Clamp01(Mix.TotalMl / Mix.CapacityMl);
            FillVisual.gameObject.SetActive(fraction > .001f);
            FillVisual.localScale = new Vector3(fillScale.x, Mathf.Max(.001f, fillScale.y * fraction), fillScale.z);
            FillVisual.localPosition = fillPosition - Vector3.up * fillScale.y * (1f - fraction);
            if (!fillRenderer || fraction == 0f) return;
            if (fillProperties == null) fillProperties = new MaterialPropertyBlock();
            var color = MixedLiquidColor();
            fillProperties.SetColor("_BaseColor", color);
            fillProperties.SetColor("_Color", color);
            fillRenderer.SetPropertyBlock(fillProperties);
        }

        internal Color MixedLiquidColor()
        {
            if (Mix == null || Mix.TotalMl <= 0f) return LiquidColor;
            var color = Color.clear;
            foreach (var ingredient in Mix.Ingredients)
                color += IngredientColor(ingredient.Key) * (ingredient.Value / Mix.TotalMl);
            color.a = 1f;
            return color;
        }

        public static Color IngredientColor(string ingredient)
        {
            switch (ingredient)
            {
                case "gin": return new Color(.3f, .9f, .45f);
                case "rum": return new Color(.5f, .18f, .07f);
                case "whiskey": return new Color(.9f, .5f, .08f);
                case "vodka": return new Color(.6f, .8f, 1f);
                case "tequila": return new Color(.95f, .8f, .2f);
                case "blood": return new Color(.65f, .03f, .07f);
                case "beer": return new Color(1f, .6f, .1f);
                case "spirit": return new Color(.65f, .4f, .95f);
                default: return new Color(.7f, .85f, .9f);
            }
        }
    }
}
