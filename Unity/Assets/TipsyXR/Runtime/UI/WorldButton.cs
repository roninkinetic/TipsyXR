using System;
using System.Collections;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.UI
{
    /// <summary>A collider-backed button shared by XR pointer and desktop selection.</summary>
    public sealed class WorldButton : MonoBehaviour, IXRSelectable
    {
        public Action onSelected;
        public TextMesh label;
        public bool interactable = true;

        private Vector3 originalScale;
        private Color originalLabelColor;
        private bool initialized;
        private Coroutine feedback;

        private void Initialize()
        {
            if (initialized) return;
            originalScale = transform.localScale;
            if (label == null) label = GetComponentInChildren<TextMesh>();
            if (label != null) originalLabelColor = label.color;
            initialized = true;
        }

        public void SetLabel(string text)
        {
            if (label == null) label = GetComponentInChildren<TextMesh>();
            if (label != null) label.text = text;
        }

        public void Select()
        {
            if (!interactable || !isActiveAndEnabled) return;
            Initialize();
            if (feedback != null) StopCoroutine(feedback);
            RestoreAppearance();
            feedback = StartCoroutine(ClickFeedback());
            onSelected?.Invoke();
        }

        private IEnumerator ClickFeedback()
        {
            transform.localScale = originalScale * 0.94f;
            if (label != null) label.color = new Color(0.55f, 1f, 0.82f, originalLabelColor.a);
            yield return new WaitForSecondsRealtime(0.12f);
            RestoreAppearance();
            feedback = null;
        }

        private void RestoreAppearance()
        {
            transform.localScale = originalScale;
            if (label != null) label.color = originalLabelColor;
        }

        private void OnDisable()
        {
            if (feedback != null) StopCoroutine(feedback);
            feedback = null;
            if (initialized) RestoreAppearance();
        }
    }
}
