using System;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.UI
{
    public sealed class WorldSlider : MonoBehaviour, IXRDragSelectable
    {
        const float ValueTolerance = .0001f;
        const float MinimumPlaneDot = .01f;

        Transform fill, thumb;
        TextMesh readout;
        Action<float> preview;
        Action commit;
        float trackWidth, startingValue;
        int displayedPercent = -1;

        public float Value { get; private set; }
        public bool IsDragging { get; private set; }

        public void Configure(float width, Transform fillVisual, Transform thumbVisual,
            TextMesh valueLabel, float initialValue, Action<float> previewValue, Action commitValue)
        {
            trackWidth = width;
            fill = fillVisual;
            thumb = thumbVisual;
            readout = valueLabel;
            preview = previewValue;
            commit = commitValue;
            displayedPercent = -1;
            SetValue(initialValue);
        }

        public bool BeginDrag(Ray ray)
        {
            if (IsDragging || !isActiveAndEnabled || !TryReadValue(ray, out float value)) return false;
            startingValue = Value;
            IsDragging = true;
            PreviewValue(value);
            return true;
        }

        public void UpdateDrag(Ray ray)
        {
            if (IsDragging && TryReadValue(ray, out float value)) PreviewValue(value);
        }

        public void EndDrag()
        {
            if (!IsDragging) return;
            IsDragging = false;
            if (Value != startingValue) commit?.Invoke();
        }

        // The shared selector uses BeginDrag to supply the pointing ray.
        public void Select() { }

        public void SetValue(float value)
        {
            if (float.IsNaN(value)) return;
            Value = Mathf.Clamp01(value);
            if (thumb)
            {
                var position = thumb.localPosition;
                position.x = (Value - .5f) * trackWidth;
                thumb.localPosition = position;
            }
            if (fill)
            {
                float length = Value * trackWidth;
                var scale = fill.localScale;
                scale.x = length;
                fill.localScale = scale;
                var position = fill.localPosition;
                position.x = (length - trackWidth) * .5f;
                fill.localPosition = position;
                fill.gameObject.SetActive(length > 0f);
            }
            if (!readout) return;
            int percent = Mathf.RoundToInt(Value * 100f);
            if (percent == displayedPercent) return;
            displayedPercent = percent;
            readout.text = $"{percent}%";
        }

        void PreviewValue(float value)
        {
            if (Mathf.Abs(Value - value) < ValueTolerance && value > 0f && value < 1f) return;
            if (Value == value) return;
            SetValue(value);
            preview?.Invoke(Value);
        }

        bool TryReadValue(Ray ray, out float value)
        {
            value = Value;
            Vector3 normal = transform.forward;
            if (trackWidth <= 0f || Mathf.Abs(Vector3.Dot(normal, ray.direction)) < MinimumPlaneDot ||
                !new Plane(normal, transform.position).Raycast(ray, out float distance)) return false;
            float across = transform.InverseTransformPoint(ray.GetPoint(distance)).x;
            if (float.IsNaN(across) || float.IsInfinity(across)) return false;
            value = Mathf.Clamp01(.5f + across / trackWidth);
            return true;
        }

        // Closing the menu or losing the object keeps the last valid preview.
        void OnDisable() => EndDrag();
    }
}
