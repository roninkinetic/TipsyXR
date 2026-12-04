using System.Collections.Generic;
using UnityEngine;

namespace TipsyXR.Interaction
{
    internal sealed class RestingSurfacePlacement
    {
        const float MaximumDrop = .26f;
        const float BelowSurfaceTolerance = .07f;
        const float OutsideEdgeTolerance = .020f;
        const float Clearances = .002f;
        static readonly Vector2[] NearbyOffsets =
        {
            Vector2.zero, Vector2.left, Vector2.right, Vector2.down, Vector2.up,
            new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(1f, 1f),
        };

        readonly List<BoxCollider> surfaces = new();
        readonly Dictionary<Grabbable, BoxCollider> props = new();

        internal void AddSurface(BoxCollider surface) => surfaces.Add(surface);
        internal void AddProp(Grabbable prop, BoxCollider footprint) => props.Add(prop, footprint);
        internal bool IsSurface(Collider candidate) => candidate is BoxCollider box && surfaces.Contains(box);

        internal bool TryResolve(Grabbable prop, BoxCollider footprint, Collider landing, out Pose placement)
        {
            placement = default;
            Pose released = new Pose(prop.Body.position, prop.Body.rotation);
            Vector3 scale = footprint.transform.lossyScale;
            Vector3 half = Vector3.Scale(footprint.size * .5f, scale);
            float closest = float.PositiveInfinity;

            foreach (var support in surfaces)
            {
                if (!support || !support.gameObject.activeInHierarchy || (landing && support != landing)) continue;
                Transform plane = support.transform;
                Vector3 forward = Vector3.ProjectOnPlane(released.rotation * Vector3.forward, plane.up);
                if (forward.sqrMagnitude < .001f) forward = Vector3.Cross(released.rotation * Vector3.right, plane.up);
                Quaternion upright = Quaternion.LookRotation(forward, plane.up);
                Vector3 centerOffset = upright * Vector3.Scale(footprint.center, scale);
                Vector3 local = plane.InverseTransformPoint(released.position + centerOffset) - support.center;
                Vector3 supportScale = plane.lossyScale;
                Vector3 edges = Vector3.Scale(support.size * .5f, supportScale);
                Vector3 meters = Vector3.Scale(local, supportScale);
                float gap = meters.y - edges.y - half.y;
                float tolerance = landing ? half.y + BelowSurfaceTolerance : BelowSurfaceTolerance;
                if (gap < -tolerance || gap > MaximumDrop) continue;

                Vector3 relativeRight = plane.InverseTransformDirection(upright * Vector3.right);
                float insetX = half.x * Mathf.Abs(relativeRight.x) + half.z * Mathf.Abs(relativeRight.z);
                float insetZ = half.x * Mathf.Abs(relativeRight.z) + half.z * Mathf.Abs(relativeRight.x);
                Vector2 limits = new Vector2(edges.x - insetX, edges.z - insetZ);
                if (limits.x < 0f || limits.y < 0f) continue;
                var origin = new Vector2(meters.x, meters.z);
                Vector2 surfaceEdge = ClampToSurface(origin, new Vector2(edges.x, edges.z));
                if ((surfaceEdge - origin).sqrMagnitude > OutsideEdgeTolerance * OutsideEdgeTolerance) continue;

                // Keep the upright footprint on the support once the release is close enough to its actual edge.
                Vector2 clamped = ClampToSurface(origin, limits);

                foreach (Vector2 direction in NearbyOffsets)
                {
                    Vector2 candidate = ClampToSurface(clamped + Vector2.Scale(direction,
                        new Vector2(insetX * 2f + .01f, insetZ * 2f + .01f)), limits);
                    float score = (candidate - origin).sqrMagnitude + gap * gap;
                    if (score >= closest) continue;
                    Vector3 center = support.center + new Vector3(candidate.x / supportScale.x,
                        (edges.y + half.y + Clearances) / supportScale.y, candidate.y / supportScale.z);
                    var pose = new Pose(plane.TransformPoint(center) - centerOffset, upright);
                    if (!HasRoom(prop, footprint, pose, support)) continue;
                    placement = pose;
                    closest = score;
                }
            }
            return !float.IsPositiveInfinity(closest);
        }

        static Vector2 ClampToSurface(Vector2 point, Vector2 limits) => new Vector2(
            Mathf.Clamp(point.x, -limits.x, limits.x), Mathf.Clamp(point.y, -limits.y, limits.y));

        bool HasRoom(Grabbable prop, BoxCollider footprint, Pose pose, BoxCollider support)
        {
            foreach (var other in props)
            {
                if (!other.Key || other.Key == prop || other.Key.IsHeld || !other.Key.isActiveAndEnabled) continue;
                if (Intersects(footprint, pose, other.Value, other.Key.Body.position, other.Key.Body.rotation)) return false;
            }
            foreach (var surface in surfaces)
            {
                if (!surface || surface == support || !surface.gameObject.activeInHierarchy) continue;
                Transform plane = surface.transform;
                if (Intersects(footprint, pose, surface, plane.position, plane.rotation)) return false;
            }
            return true;
        }

        static bool Intersects(BoxCollider footprint, Pose pose, BoxCollider other, Vector3 position, Quaternion rotation) =>
            Physics.ComputePenetration(footprint, pose.position, pose.rotation, other, position, rotation, out _, out float depth) &&
            depth > Clearances;
    }
}
