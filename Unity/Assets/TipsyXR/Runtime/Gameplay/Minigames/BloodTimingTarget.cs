using System;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Gameplay.Minigames
{
    public sealed class BloodTimingTarget : MonoBehaviour, IXRSelectable
    {
        const float Duration = 2.25f;
        const float HitRadius = .024f;
        const float OuterRadius = .065f;
        const float FinalRadius = .012f;
        const float QualityFalloff = .024f;
        const float MinimumCollectQuality = .18f;
        const float CollectionTolerance = QualityFalloff * (1f - MinimumCollectQuality);
        const float CollectionOuterRadius = HitRadius + CollectionTolerance;
        const float CollectionInnerRadius = HitRadius - CollectionTolerance;

        public float ApproachRadius => Mathf.Lerp(OuterRadius, FinalRadius, age / Duration);
        public float Quality => TimingQuality(ApproachRadius);
        public bool InTimingWindow => age < Duration &&
            ApproachRadius >= CollectionInnerRadius && ApproachRadius <= CollectionOuterRadius;

        Action<BloodTimingTarget> selected;
        LineRenderer approach;
        Material normal, ready;
        float age;

        public void Configure(Material ringInk, Material bloodInk, Material hitInk,
            Sprite dropArt, Material spriteMaterial, Action<BloodTimingTarget> onSelected)
        {
            selected = onSelected;
            normal = bloodInk;
            ready = hitInk;

            var collider = gameObject.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.radius = CollectionOuterRadius + .004f;

            var collectionRing = MinigameDialArt.MakeLine(transform, "Collection window", ringInk, .0025f, -.004f, 32);
            collectionRing.loop = true;
            MinigameDialArt.Arc(collectionRing, 0f, 360f - 360f / collectionRing.positionCount, CollectionOuterRadius);

            var hitRing = MinigameDialArt.MakeLine(transform, "Timing circle", ringInk, .003f, -.004f, 32);
            hitRing.loop = true;
            MinigameDialArt.Arc(hitRing, 0f, 360f - 360f / hitRing.positionCount, HitRadius);

            if (dropArt)
            {
                var picture = new GameObject("Original blood drop sprite");
                picture.transform.SetParent(transform, false);
                picture.transform.localPosition = new Vector3(0f, 0f, -.009f);
                var renderer = picture.AddComponent<SpriteRenderer>();
                renderer.sprite = dropArt;
                renderer.sharedMaterial = spriteMaterial;
            }
            else
            {
                var centre = MinigameDialArt.MakeLine(transform, "Drop", bloodInk, .013f, -.009f, 2);
                centre.numCapVertices = 5;
                centre.SetPosition(0, new Vector3(0, -.007f));
                centre.SetPosition(1, new Vector3(0, .007f));
            }

            approach = MinigameDialArt.MakeLine(transform, "Shrinking approach ring", normal, .0045f, -.008f, 32);
            approach.loop = true;
            DrawApproach();
        }

        public bool Advance(float deltaTime)
        {
            age += deltaTime;
            if (age >= Duration) return false;
            DrawApproach();
            return true;
        }

        void DrawApproach()
        {
            if (!approach) return;
            bool inWindow = InTimingWindow;
            approach.sharedMaterial = inWindow ? ready : normal;
            approach.widthMultiplier = inWindow ? .0065f : .0045f;
            MinigameDialArt.Arc(approach, 0, 360 - 360f / approach.positionCount, ApproachRadius);
        }

        public void Select()
        {
            if (isActiveAndEnabled) selected?.Invoke(this);
        }

        public static float TimingQuality(float radius) =>
            Mathf.Clamp01(1f - Mathf.Abs(radius - HitRadius) / QualityFalloff);
    }
}
