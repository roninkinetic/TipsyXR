using System;
using TipsyXR.UI;
using UnityEngine;

namespace TipsyXR.Interaction
{
    internal sealed class GameMenuTouch : MonoBehaviour
    {
        const float RearmDistance = .068f;
        const float ReachBeforeFace = .013f;
        const float ReachThroughFace = .024f;

        WorldButton[] activeButtons = Array.Empty<WorldButton>();
        XRHand leftHand, rightHand;
        bool leftArmed, rightArmed;

        public void Configure(XRHand left, XRHand right)
        {
            leftHand = left;
            rightHand = right;
        }

        public void ShowPage(GameObject page)
        {
            activeButtons = page.GetComponentsInChildren<WorldButton>();
            leftArmed = rightArmed = false;
        }

        void LateUpdate()
        {
            if (!UpdateHand(leftHand, true)) UpdateHand(rightHand, false);
        }

        bool UpdateHand(XRHand hand, bool left)
        {
            if (hand && !hand.HeldObject && hand.TryGetIndexTip(out var tip)) return SampleTip(left, tip);
            if (left) leftArmed = false;
            else rightArmed = false;
            return false;
        }

        internal bool SampleTip(bool left, Vector3 worldTip)
        {
            if (!isActiveAndEnabled) return false;
            ref bool armed = ref (left ? ref leftArmed : ref rightArmed);
            float panelDepth = transform.InverseTransformPoint(worldTip).z;
            if (panelDepth < -RearmDistance)
            {
                armed = true;
                return false;
            }
            if (panelDepth > .04f) armed = false;
            if (!armed) return false;

            foreach (var button in activeButtons)
            {
                if (!button || !button.isActiveAndEnabled || !button.interactable ||
                    !button.TryGetComponent<BoxCollider>(out var face) || !TouchesFace(face, worldTip)) continue;
                armed = false;
                button.Select();
                return true;
            }
            return false;
        }

        static bool TouchesFace(BoxCollider face, Vector3 tip)
        {
            Vector3 local = face.transform.InverseTransformPoint(tip) - face.center;
            Vector3 half = face.size * .5f;
            float depth = local.z + half.z;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y &&
                depth >= -ReachBeforeFace && depth <= ReachThroughFace;
        }
    }
}
