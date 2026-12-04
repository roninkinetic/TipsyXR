using System.Collections.Generic;
using UnityEngine;

namespace TipsyXR.Gameplay.Minigames
{
    public static class CuttingStroke
    {
        public enum FruitGuideResult { Cut, Incomplete, OffGuide }

        const float Epsilon = .0001f;
        const float MaximumSampleGap = .12f;
        const float MaximumTravel = .21f;
        const float MaximumTrackedSpeed = 4f;
        const float MinimumTravelAllowance = .10f;

        public static bool IsContinuousMotion(Vector3 from, Vector3 to, float sampleSeconds)
        {
            if (sampleSeconds <= 0f || sampleSeconds > MaximumSampleGap) return false;
            float distance = Mathf.Clamp(MaximumTrackedSpeed * sampleSeconds, MinimumTravelAllowance, MaximumTravel);
            return (to - from).sqrMagnitude <= distance * distance;
        }

        // Clip the swept blade path to the depth where the edge can touch the workpiece.
        public static bool TryProjectBoardContact(Vector3 from, Vector3 to, float minimumHeight, float maximumHeight,
            out Vector2 start, out Vector2 end)
        {
            start = end = default;
            float lift = to.y - from.y;
            if (Mathf.Abs(lift) < Epsilon)
            {
                if (from.y < minimumHeight || from.y > maximumHeight) return false;
                start = new Vector2(from.x, from.z);
                end = new Vector2(to.x, to.z);
                return true;
            }

            float low = (minimumHeight - from.y) / lift;
            float high = (maximumHeight - from.y) / lift;
            float enter = Mathf.Max(0f, Mathf.Min(low, high));
            float exit = Mathf.Min(1f, Mathf.Max(low, high));
            if (enter > exit) return false;

            Vector3 contactStart = Vector3.LerpUnclamped(from, to, enter);
            Vector3 contactEnd = Vector3.LerpUnclamped(from, to, exit);
            start = new Vector2(contactStart.x, contactStart.z);
            end = new Vector2(contactEnd.x, contactEnd.z);
            return true;
        }

        public static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 motion = end - start;
            if (motion.sqrMagnitude < Epsilon * Epsilon) return Vector2.Distance(point, start);
            float projection = Mathf.Clamp01(Vector2.Dot(point - start, motion) / motion.sqrMagnitude);
            return Vector2.Distance(point, start + motion * projection);
        }

        public static bool MatchesFruitGuide(Vector2 start, Vector2 end, Vector2 direction, float radius, float tolerance) =>
            EvaluateFruitGuide(start, end, direction, radius, tolerance) == FruitGuideResult.Cut;

        public static FruitGuideResult EvaluateFruitGuide(Vector2 start, Vector2 end, Vector2 direction, float radius, float tolerance)
        {
            direction.Normalize();
            Vector2 normal = new Vector2(direction.y, -direction.x);
            float alongStart = Vector2.Dot(start, direction);
            float alongEnd = Vector2.Dot(end, direction);
            if (Mathf.Min(alongStart, alongEnd) > -radius || Mathf.Max(alongStart, alongEnd) < radius)
                return FruitGuideResult.Incomplete;

            float acrossStart = Vector2.Dot(start, normal);
            float acrossEnd = Vector2.Dot(end, normal);
            float atNearEdge = Mathf.Lerp(acrossStart, acrossEnd, (-radius - alongStart) / (alongEnd - alongStart));
            float atFarEdge = Mathf.Lerp(acrossStart, acrossEnd, (radius - alongStart) / (alongEnd - alongStart));
            return Mathf.Abs(atNearEdge) <= tolerance && Mathf.Abs(atFarEdge) <= tolerance
                ? FruitGuideResult.Cut : FruitGuideResult.OffGuide;
        }

        public static bool CrossesIce(IReadOnlyList<Vector2> polygon, Vector2 start, Vector2 end, out float distance)
        {
            distance = 0f;
            Vector2 movement = end - start;
            float enter = 0f;
            float exit = 1f;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 vertex = polygon[i];
                Vector2 edge = polygon[(i + 1) % polygon.Count] - vertex;
                float before = Side(edge, start - vertex);
                float slope = Side(edge, movement);
                if (Mathf.Abs(slope) < Epsilon)
                {
                    if (before < 0f) return false;
                    continue;
                }

                float atEdge = -before / slope;
                if (slope > 0f) enter = Mathf.Max(enter, atEdge);
                else exit = Mathf.Min(exit, atEdge);
                if (enter > exit) return false;
            }

            distance = movement.magnitude * (exit - enter);
            return distance > .003f;
        }

        public static bool IsInsideIce(IReadOnlyList<Vector2> polygon, Vector2 point)
        {
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 start = polygon[i];
                Vector2 end = polygon[(i + 1) % polygon.Count];
                if (Side(end - start, point - start) < -Epsilon) return false;
            }
            return true;
        }

        public static List<Vector2> KeepCenterSide(IReadOnlyList<Vector2> polygon, Vector2 start, Vector2 end)
        {
            Vector2 stroke = end - start;
            float keepSign = Side(stroke, -start) < 0f ? -1f : 1f;
            var result = new List<Vector2>(polygon.Count + 1);
            Vector2 previous = polygon[polygon.Count - 1];
            float previousDistance = Side(stroke, previous - start) * keepSign;
            foreach (Vector2 vertex in polygon)
            {
                float distance = Side(stroke, vertex - start) * keepSign;
                if ((distance >= 0f) != (previousDistance >= 0f))
                    result.Add(Vector2.Lerp(previous, vertex, previousDistance / (previousDistance - distance)));
                if (distance >= 0f) result.Add(vertex);
                previous = vertex;
                previousDistance = distance;
            }
            return result;
        }

        public static float Area(IReadOnlyList<Vector2> polygon)
        {
            float area = 0f;
            for (int index = 0; index < polygon.Count; index++)
                area += Side(polygon[index], polygon[(index + 1) % polygon.Count]);
            return Mathf.Abs(area) * .5f;
        }

        static float Side(Vector2 line, Vector2 point) => line.x * point.y - line.y * point.x;
    }
}
