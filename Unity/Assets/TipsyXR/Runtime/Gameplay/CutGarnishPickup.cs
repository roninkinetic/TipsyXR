using System;
using System.Collections.Generic;
using TipsyXR.Interaction;
using TipsyXR.Presentation;
using UnityEngine;

namespace TipsyXR.Gameplay
{
    public sealed class CutGarnishPickup : MonoBehaviour
    {
        const float MaximumHeight = .12f;
        const float BelowRimTolerance = .018f;
        const float RimTolerance = .012f;
        const float MinimumUprightDot = .65f;
        const int MaximumGarnishes = 10;
        static readonly Color Ready = new(.99f, .76f, .31f, .72f);
        static readonly Color Aimed = new(.53f, 1f, .58f);
        static readonly Color Blocked = new(1f, .49f, .46f);

        IReadOnlyList<DrinkVessel> glasses;
        Action<string> feedback;
        Action<DrinkVessel> onPlaced;
        Func<bool> isAvailable;
        Grabbable grab;
        PixelProp art;
        Color displayedGlow;
        string label;

        public string GarnishId { get; private set; }
        public bool IsHeld => grab && grab.IsHeld;
        public bool IsConsumed { get; private set; }

        internal static CutGarnishPickup Spawn(Transform parent, Vector3 localPosition, Camera viewer, string garnishId,
            IReadOnlyList<DrinkVessel> glasses, Action<string> feedback, Action<DrinkVessel> onPlaced = null,
            Func<bool> isAvailable = null)
        {
            if (string.IsNullOrEmpty(garnishId) || glasses == null) return null;
            string label = garnishId == "lemon_half" ? "Lemon half" : garnishId == "lemon_sliced" ? "Lemon slice" : garnishId.Replace('_', ' ');
            var prop = new GameObject(label + " pickup");
            prop.transform.SetParent(parent, false);
            prop.transform.localPosition = localPosition;
            var collider = prop.AddComponent<BoxCollider>();
            collider.size = new Vector3(.064f, .051f, .064f);
            var grab = prop.AddComponent<Grabbable>();
            grab.AllowRemoteGrab = true;
            grab.UseReleaseConfirmation = true;
            grab.Body.isKinematic = true;
            grab.Body.useGravity = false;
            grab.Body.interpolation = RigidbodyInterpolation.Interpolate;
            grab.CaptureHome();

            var art = PixelProp.CreateGuidanceIcon(prop.transform, viewer, "Garnishes/" + garnishId, .060f);
            if (!art)
            {
                if (Application.isPlaying) Destroy(prop);
                else DestroyImmediate(prop);
                return null;
            }

            var pickup = prop.AddComponent<CutGarnishPickup>();
            pickup.GarnishId = garnishId;
            pickup.label = label;
            pickup.glasses = glasses;
            pickup.feedback = feedback;
            pickup.onPlaced = onPlaced;
            pickup.isAvailable = isAvailable;
            pickup.grab = grab;
            pickup.art = art;
            grab.Acquired += pickup.ShowPickupInstruction;
            grab.Dropped += pickup.OnDropped;
            grab.Released += pickup.ReturnIfUnused;
            grab.enabled = isAvailable?.Invoke() ?? true;
            pickup.SetGlow(grab.enabled ? Ready : Color.clear);
            return pickup;
        }

        void ShowPickupInstruction(Grabbable item) => feedback?.Invoke("Hold the garnish over a glass and release it.");

        void LateUpdate()
        {
            bool available = isAvailable?.Invoke() ?? true;
            if (grab.enabled != available) grab.enabled = available;
            if (!available) { SetGlow(Color.clear); return; }
            if (!IsHeld) { SetGlow(Ready); return; }
            var target = FindTarget(glasses, grab.GetTrackedPoint(Vector3.zero));
            SetGlow(!target ? Ready : target.Mix.Garnishes.Count < MaximumGarnishes ? Aimed : Blocked);
        }

        void SetGlow(Color color)
        {
            if (displayedGlow == color) return;
            displayedGlow = color;
            if (art) art.SetGuidanceGlow(color);
        }

        void OnDropped(Grabbable item)
        {
            if (IsConsumed || isAvailable?.Invoke() == false) return;
            var target = FindTarget(glasses, item.Body.position);
            if (!target)
            {
                feedback?.Invoke("Garnish returned to the counter. Release it over a glass opening.");
                return;
            }
            if (target.Mix.Garnishes.Count >= MaximumGarnishes)
            {
                feedback?.Invoke("That glass already has ten garnishes. Try another glass.");
                return;
            }

            IsConsumed = true;
            target.Mix.Garnishes.Add(GarnishId);
            feedback?.Invoke(label + " added to the glass.");
            onPlaced?.Invoke(target);
            gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(gameObject);
        }

        void ReturnIfUnused(Grabbable item)
        {
            if (IsConsumed) return;
            item.ResetHome();
            SetGlow(Ready);
        }

        internal static DrinkVessel FindTarget(IReadOnlyList<DrinkVessel> glasses, Vector3 releasePosition)
        {
            DrinkVessel nearest = null;
            float best = float.PositiveInfinity;
            foreach (var glass in glasses)
            {
                if (!glass || !glass.isActiveAndEnabled || !glass.Mouth || !glass.Grab || glass.Mix == null) continue;

                var body = glass.Grab.Body;
                var opening = glass.transform.InverseTransformPoint(glass.Mouth.position);
                var rotation = glass.Grab.IsHeld ? glass.Grab.GetTrackedRotation() : body.rotation;
                var up = rotation * Vector3.up;
                if (Vector3.Dot(up, Vector3.up) < MinimumUprightDot) continue;

                var rim = glass.Grab.IsHeld ? glass.Grab.GetTrackedPoint(opening) :
                    body.position + rotation * Vector3.Scale(opening, glass.transform.lossyScale);
                var delta = releasePosition - rim;
                float height = Vector3.Dot(delta, up);
                float radialDistance = (delta - up * height).sqrMagnitude;
                float radius = glass.MouthRadius + RimTolerance;
                if (height < -BelowRimTolerance || height > MaximumHeight || radialDistance > radius * radius) continue;

                float score = radialDistance + height * height * .25f;
                if (score >= best) continue;
                nearest = glass;
                best = score;
            }
            return nearest;
        }
    }
}
