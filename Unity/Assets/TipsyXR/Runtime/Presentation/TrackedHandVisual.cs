using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

namespace TipsyXR.Presentation
{
    internal sealed class TrackedHandVisual : MonoBehaviour
    {
        const string ResourceFolder = "TipsyXRHands/";
        XRHandMeshController meshController;
        bool paused;
        bool focused = true;

        internal static void Attach(Transform trackingSpace, XRNode node)
        {
            string side = node == XRNode.LeftHand ? "Left" : "Right";
            var prefab = Resources.Load<GameObject>(ResourceFolder + side + " Hand Tracking");
            if (!prefab) return;

            // The official skeleton expects poses relative to the XR tracking space,
            // independent of the gameplay hand transform used to move held tools.
            var model = Instantiate(prefab, trackingSpace, false);
            model.name = side + " articulated hand";
            var visual = model.AddComponent<TrackedHandVisual>();
            visual.meshController = model.GetComponentInChildren<XRHandMeshController>();
            visual.RefreshVisibility();
        }

        void LateUpdate() => RefreshVisibility();

        void OnApplicationPause(bool value)
        {
            paused = value;
            RefreshVisibility();
        }

        void OnApplicationFocus(bool value)
        {
            focused = value;
            RefreshVisibility();
        }

        void RefreshVisibility()
        {
            if (!meshController || !meshController.handMeshRenderer) return;
            var tracking = meshController.handTrackingEvents;
            meshController.handMeshRenderer.forceRenderingOff = paused || !focused ||
                !tracking || !tracking.handIsTracked;
        }
    }
}
