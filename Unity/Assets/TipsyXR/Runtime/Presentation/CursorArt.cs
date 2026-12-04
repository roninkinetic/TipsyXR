using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Presentation
{
    sealed class CursorArt : MonoBehaviour
    {
        XRHand hand;
        Camera viewer;
        SpriteRenderer picture;

        public void Bind(XRHand controller, Camera camera)
        {
            hand = controller;
            viewer = camera;
            picture = GetComponent<SpriteRenderer>();
        }

        void LateUpdate()
        {
            if (!viewer || !picture || !hand) return;
            picture.enabled = hand.IsTracked && !hand.HeldObject;
            transform.rotation = viewer.transform.rotation;
        }
    }
}
