using System.Collections.Generic;
using TipsyXR.Domain;
using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using TipsyXR.XR;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        const float GaugeWidth = .208f;
        static readonly Color WarningInk = new Color32(132, 48, 32, 255);
        static readonly Color ReadyInk = new Color32(39, 91, 51, 255);
        readonly List<Grabbable> stationProps = new();
        readonly List<PourBottle> shelfBottles = new();
        DrinkSink drinkSink;
        ServeZone serviceZone;
        GameObject notificationCard, prepNotificationCard, fillCard;
        TextMesh notification, prepNotification, modeStatus, fillNumbers, fillHint, serveLabel;
        Transform fillBar, targetMark;
        float notificationUntil, nextFeedbackRefresh;

        void BuildServiceFeedback(Transform root)
        {
            var updates = Child("Bar notices", root);
            updates.localPosition = new Vector3(.965f, 1.68f, 1.24f);
            updates.localRotation = Quaternion.Euler(0, 18f, 0);
            Card(updates, "Notice paper", new Vector2(.55f, .164f), cream);
            notification = Text("Notice", updates, new Vector3(0, 0, -.016f), "", .035f, Ink);
            notificationCard = updates.gameObject;
            notificationCard.SetActive(false);

            var prepUpdates = Child("Prep notices", prepStation);
            prepUpdates.localPosition = new Vector3(.39f, 1.86f, 1.02f);
            prepUpdates.localRotation = Quaternion.Euler(0, -12f, 0);
            Card(prepUpdates, "Prep notice paper", new Vector2(.55f, .16f), cream);
            prepNotification = Text("Prep notice", prepUpdates, new Vector3(0, 0, -.016f), "", .035f, Ink);
            prepNotificationCard = prepUpdates.gameObject;
            prepNotificationCard.SetActive(false);

            var gauge = Child("Fill guide", prepStation);
            gauge.localPosition = new Vector3(.294f, .947f, .537f);
            gauge.localRotation = Quaternion.Euler(61f, 0, 0);
            Card(gauge, "Fill guide paper", new Vector2(.263f, .135f), wheat, .006f);
            fillNumbers = Text("Fill and target", gauge, new Vector3(0, .037f, -.016f), "", .032f, Ink);
            fillHint = Text("Pour feedback", gauge, new Vector3(0, -.040f, -.016f), "", .024f, Ink);
            Shape("Fill track", PrimitiveType.Cube, gauge, new Vector3(0, -.002f, -.013f),
                new Vector3(GaugeWidth, .016f, .002f), paperEdge, false);
            fillBar = Shape("Fill amount", PrimitiveType.Cube, gauge, new Vector3(0, -.002f, -.016f),
                new Vector3(.001f, .012f, .002f), brass, false).transform;
            targetMark = Shape("Target tick", PrimitiveType.Cube, gauge, new Vector3(0, -.002f, -.019f),
                new Vector3(.005f, .023f, .002f), dark, false).transform;
            fillCard = gauge.gameObject;
            Modes.StatusChanged += FinishMessage;
            Modes.ModeChanged += DisplayMode;
            DisplayMode(Modes.CurrentMode);
            UpdateServiceFeedback();
        }

        void DisplayMode(ExperienceMode mode)
        {
            if (!modeStatus) return;
            string message = Modes.IsSwitching ? "STARTING PASSTHROUGH"
                : mode == ExperienceMode.Passthrough ? "PASSTHROUGH ACTIVE" : "IMMERSIVE VR ACTIVE";
            if (modeStatus.text != message) modeStatus.text = message;
        }

        void FinishMessage(string message)
        {
            if (!notificationCard || string.IsNullOrWhiteSpace(message)) return;
            notification.text = prepNotification.text = Wrap(message, 39);
            notificationUntil = Time.unscaledTime + Mathf.Clamp(2.5f + message.Length / 17f, 4f, 9f);
            notificationCard.SetActive(true);
            prepNotificationCard.SetActive(true);
        }

        void UpdateServiceFeedback()
        {
            float now = Time.unscaledTime;
            if (notificationCard.activeSelf && now >= notificationUntil)
            {
                notificationCard.SetActive(false);
                prepNotificationCard.SetActive(false);
            }
            if (now < nextFeedbackRefresh) return;
            nextFeedbackRefresh = now + .1f;
            DisplayMode(Modes.CurrentMode);

            if (Application.isFocused) RecoverDroppedProps();
            bool openTicket = Orders.CurrentRecipe != null && !Orders.CurrentOrderComplete;
            bool ready = openTicket && (HandCanServe(LeftHand) || HandCanServe(RightHand))
                && (!patronTutorial.Visible || patronTutorial.Stage != PatronStage.Greeting);
            string serveText = ready ? "RELEASE" : "SERVE";
            if (serveLabel.text != serveText)
            {
                serveLabel.text = serveText;
                serveLabel.color = ready ? ReadyInk : Ink;
            }

            bool showFill = openTicket && !activityRunning && (!patronTutorial.Visible
                || patronTutorial.Stage != PatronStage.Greeting);
            if (fillCard.activeSelf != showFill) fillCard.SetActive(showFill);
            if (!showFill) return;

            bool pouringIntoShaker = false, pouring = false, spilling = false, draining = false;
            PourBottle emptyBottle = null;
            foreach (var bottle in shelfBottles)
            {
                pouringIntoShaker |= bottle.PourTarget && bottle.PourTarget.IsShaker;
                pouring |= bottle.IsPouring && !bottle.IsDraining;
                spilling |= bottle.IsSpilling;
                draining |= bottle.IsDraining;
                if (bottle.RemainingMl <= .01f && (LeftHand.HeldObject == bottle.Grab || RightHand.HeldObject == bottle.Grab))
                    emptyBottle ??= bottle;
            }

            bool shakenTicket = Orders.CurrentRecipe.ProcessingTags.Contains("shaken");
            bool showShaker = shakerVessel && (pouringIntoShaker ||
                (shakenTicket && shakerVessel.Mix.TotalMl > .01f && !Glass.Mix.ProcessingTags.Contains("shaken")));
            var mix = showShaker ? shakerVessel.Mix : Glass.Mix;
            float fill = mix.FillRatio;
            float target = Mathf.Clamp01(Orders.CurrentRecipe.IdealFillRatio);
            string label = showShaker ? "SHAKER" : "FILL";
            string fillText = $"{label} {Mathf.RoundToInt(fill * 100f)}% / {Mathf.RoundToInt(target * 100f)}%";
            if (fillNumbers.text != fillText)
            {
                fillNumbers.text = fillText;
                var scale = fillBar.localScale;
                scale.x = Mathf.Max(.001f, fill * GaugeWidth);
                fillBar.localScale = scale;
                var position = fillBar.localPosition;
                position.x = (scale.x - GaugeWidth) * .5f;
                fillBar.localPosition = position;
                var mark = targetMark.localPosition;
                mark.x = (target - .5f) * GaugeWidth;
                targetMark.localPosition = mark;
            }

            string hint = spilling ? "SPILL / CHECK AIM" : pouringIntoShaker ? "POURING INTO SHAKER" : pouring ? "POURING INTO GLASS"
                : draining ? "TAP DRAINING"
                : emptyBottle == bloodBottle ? "COLLECT BLOOD" : emptyBottle ? "RESTOCK BOTTLE"
                : showShaker ? ShakerFillHint(mix, fill >= target - .02f, Orders.IsGinTutorial)
                : shakenTicket && mix.Ingredients.Count >= 2 && !mix.ProcessingTags.Contains("shaken") ? "TIP GLASS INTO SHAKER"
                : fill >= target - .02f ? "TARGET REACHED" : "TILT GENTLY TO TOP UP";
            if (fillHint.text != hint)
            {
                fillHint.text = hint;
                fillHint.color = spilling || emptyBottle ? WarningInk : pouring || fill >= target - .02f ? ReadyInk : Ink;
            }
        }

        static string ShakerFillHint(DrinkMix mix, bool targetReached, bool tutorial)
        {
            if (mix.ProcessingTags.Contains("shaken")) return "POUR INTO A GLASS";
            if (tutorial && !PatronTutorial.HasRecipeBlend(mix)) return "ADD GIN AND RUM";
            if (mix.Ingredients.Count < 2) return "ADD ANOTHER INGREDIENT";
            return targetReached ? "PICK UP AND SHAKE" : tutorial ? "TOP UP TO FILL MARK" : "TOP UP OR SHAKE";
        }

        bool HandCanServe(XRHand hand) => hand.HeldObject &&
            hand.HeldObject.TryGetComponent<DrinkVessel>(out var vessel) && serviceZone.CanServeAtPlacement(vessel);

        void OnGlassDropped(Grabbable item)
        {
            var vessel = item.GetComponent<DrinkVessel>();
            drinkSink.NotifyGlassReleased(vessel);
            serviceZone.NotifyGlassReleased(vessel);
        }

        void RecoverDroppedProps()
        {
            bool recovered = false;
            foreach (var prop in stationProps)
            {
                if (prop.IsHeld) continue;
                Vector3 local = BarRoot.InverseTransformPoint(prop.Body.position);
                if (local.y >= .28f && Mathf.Abs(local.x) <= 1.8f && Mathf.Abs(local.z) <= 1.65f) continue;
                prop.ResetHome();
                recovered = true;
            }
            if (recovered) FinishMessage("Dropped tools returned to the bar.");
        }

        void UpdateStationContacts(Grabbable changed)
        {
            var moving = changed.GetComponent<Collider>();
            foreach (var other in stationProps)
            {
                if (other == changed) continue;
                // Tracked props may move faster than physics can resolve. Keep the
                // work surface, pour ray, and serve trigger available during a grab.
                Physics.IgnoreCollision(moving, other.GetComponent<Collider>(), changed.IsHeld || other.IsHeld);
            }
        }

        void RestockStation()
        {
            CancelActivity();
            ReleaseHands();
            ReturnPropsHome();
            RefillHouseBottles();
            FinishMessage("House bottles restocked. Tools returned.");
            SaveCheckpoint();
        }

        void RefillHouseBottles()
        {
            foreach (var bottle in shelfBottles)
                if (bottle != bloodBottle) bottle.Refill();
        }

        void ResetDrink()
        {
            CancelActivity();
            StopPour(LeftHand);
            StopPour(RightHand);
            Glass.ClearDrink();
            Glass.Grab.ResetHome();
            bool resetShaker = shakerVessel && HasContents(shakerVessel);
            if (resetShaker) shakerVessel.ClearDrink();
            FinishMessage(resetShaker ? "Glass and shaker emptied." : "Glass emptied.");
            SaveCheckpoint();
        }

        static void StopPour(XRHand hand)
        {
            if (hand.HeldObject && hand.HeldObject.TryGetComponent<PourBottle>(out var bottle) && bottle.IsPouring)
                hand.ReleaseHeld(false);
        }
    }
}
