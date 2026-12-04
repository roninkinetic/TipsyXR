using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Gameplay
{
    [RequireComponent(typeof(PourBottle))]
    public sealed class DraftBeerTap : MonoBehaviour
    {
        const float PullStart = .014f;
        const float FullPull = .058f;
        const float OpenAngle = 31f;

        PourBottle source;
        Grabbable handle;
        Transform fixture, drain;
        Vector3 closedPosition;
        Quaternion closedRotation;

        public void Configure(Grabbable tapHandle, Transform nozzle, Transform dripTray)
        {
            handle = tapHandle;
            fixture = handle.transform.parent;
            drain = dripTray;
            closedPosition = handle.transform.localPosition;
            closedRotation = handle.transform.localRotation;
            handle.AllowRemoteGrab = false;
            handle.Body.isKinematic = true;
            handle.Body.useGravity = false;
            handle.CaptureHome();
            handle.ConstrainHeldPose(PivotHandle);
            handle.Released += CloseValve;

            source = GetComponent<PourBottle>();
            source.IngredientId = "beer";
            source.Spout = nozzle;
            source.StreamColor = DrinkVessel.IngredientColor("beer");
            source.UseDraftTap();
        }

        void Update() => Tick(Time.deltaTime);

        internal void Tick(float deltaTime)
        {
            if (!handle || !drain || !source) return;
            float opening = handle.IsHeld ? OpeningAt(handle.GetTrackedPoint(Vector3.zero)) : 0f;
            source.FlowFromTap(opening, deltaTime, drain.position, handle.Owner);
        }

        float OpeningAt(Vector3 suggestedPosition)
        {
            float pulled = closedPosition.z - fixture.InverseTransformPoint(suggestedPosition).z;
            return Mathf.InverseLerp(PullStart, FullPull, pulled);
        }

        Pose PivotHandle(Pose suggested) => new Pose(fixture.TransformPoint(closedPosition),
            fixture.rotation * Quaternion.AngleAxis(-OpenAngle * OpeningAt(suggested.position), Vector3.right) * closedRotation);

        void CloseValve(Grabbable released)
        {
            if (source) source.StopPouring();
            released.Body.position = fixture.TransformPoint(closedPosition);
            released.Body.rotation = fixture.rotation * closedRotation;
        }

        void OnDisable()
        {
            if (source) source.StopPouring();
        }

        void OnDestroy()
        {
            if (!handle) return;
            handle.Released -= CloseValve;
            handle.ConstrainHeldPose(null);
        }
    }
}
