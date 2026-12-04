using UnityEngine;

namespace TipsyXR.Interaction
{
    internal sealed class InteractionRay
    {
        readonly RaycastHit[] hits = new RaycastHit[16];

        public bool TryFind(Ray ray, float distance, int layers, out RaycastHit hit, out IXRSelectable target)
        {
            target = null;
            if (!Physics.Raycast(ray, out hit, distance, layers, QueryTriggerInteraction.Collide)) return false;
            if (Accepts(hit, out target)) return true;

            // Gameplay-only triggers such as the serve zone are transparent to
            // pointing, but a timed target can still be selected through its trigger.
            int count = Physics.RaycastNonAlloc(ray, hits, distance, layers, QueryTriggerInteraction.Collide);
            var candidates = count == hits.Length
                ? Physics.RaycastAll(ray, distance, layers, QueryTriggerInteraction.Collide)
                : hits;
            if (candidates != hits) count = candidates.Length;

            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var candidate = candidates[i];
                if (candidate.distance >= nearest || !Accepts(candidate, out var selectable)) continue;
                hit = candidate;
                target = selectable;
                nearest = candidate.distance;
            }
            return !float.IsPositiveInfinity(nearest);
        }

        static bool Accepts(RaycastHit hit, out IXRSelectable target)
        {
            target = hit.collider.GetComponentInParent<IXRSelectable>();
            if (target is Behaviour behaviour && !behaviour.isActiveAndEnabled) target = null;
            return !hit.collider.isTrigger || target != null;
        }
    }
}
