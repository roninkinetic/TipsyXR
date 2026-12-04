using UnityEngine;

namespace TipsyXR.Interaction
{
    public interface IXRDragSelectable : IXRSelectable
    {
        bool BeginDrag(Ray ray);
        void UpdateDrag(Ray ray);
        void EndDrag();
    }
}
