using System;
using TipsyXR.Domain;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Gameplay
{
    public enum PatronStage
    {
        Hidden,
        Greeting,
        FindGin,
        PourGin,
        ServeGin,
        Complete
    }

    /// <summary>A first shift lesson driven by the same grabs, pours, and orders used during play.</summary>
    public sealed class PatronTutorial : MonoBehaviour
    {
        const string SeenKey = "TipsyXR.Tutorial.FirstPatron.v1";

        OrderManager orders;
        DrinkVessel glass;
        Grabbable gin;
        OrderManager.Ticket? previousOrder;
        DrinkMix previousDrink;
        bool useControllers;
        bool retryRequiresReset;
        string retryHint;
        int displayedFill = -1;

        public event Action Changed;
        public PatronStage Stage { get; private set; }
        public bool Visible => Stage != PatronStage.Hidden;
        public bool CanSkip => Visible && Stage != PatronStage.Complete;
        public string Title { get; private set; } = string.Empty;
        public string Body { get; private set; } = string.Empty;
        public string ActionLabel { get; private set; } = string.Empty;

        public void Configure(OrderManager orderManager, DrinkVessel vessel, PourBottle ginBottle, bool controllerMode)
        {
            if (orders) orders.OrderServed -= OnOrderServed;
            orders = orderManager ? orderManager : throw new ArgumentNullException(nameof(orderManager));
            glass = vessel ? vessel : throw new ArgumentNullException(nameof(vessel));
            if (!ginBottle) throw new ArgumentNullException(nameof(ginBottle));
            gin = ginBottle.GetComponent<Grabbable>();
            useControllers = controllerMode;
            orders.OrderServed += OnOrderServed;

            bool resumeUnfinishedTutorial = orders.HasRestoredSnapshot && orders.IsGinTutorial && !orders.CurrentOrderComplete;
            if (orders.HasRestoredSnapshot && !resumeUnfinishedTutorial) MarkSeen();
            if (resumeUnfinishedTutorial || PlayerPrefs.GetInt(SeenKey) == 0)
            {
                StartLesson();
                return;
            }

            Hide();
            if (orders.CurrentRecipe == null || orders.IsGinTutorial) orders.NextOrder();
        }

        public void Continue()
        {
            switch (Stage)
            {
                case PatronStage.Greeting:
                    ShowFindGin();
                    Synchronize();
                    break;
                case PatronStage.Complete:
                    FinishLesson();
                    break;
            }
        }

        public void Skip()
        {
            if (!CanSkip) return;
            MarkSeen();
            FinishLesson();
        }

        public void Replay()
        {
            if (!orders || Visible) return;
            previousOrder = orders.CurrentRecipe == null || orders.IsGinTutorial ? null : orders.CaptureTicket();
            previousDrink = previousOrder.HasValue ? glass.Mix.Copy() : null;
            glass.ClearDrink();
            StartLesson(practice: true);
        }

        void Update() => Synchronize();

        public void Synchronize()
        {
            if (!Visible || Stage == PatronStage.Complete || !orders || !glass || glass.Mix == null) return;
            if (!orders.IsGinTutorial)
            {
                Hide();
                return;
            }

            var mix = glass.Mix;
            mix.Ingredients.TryGetValue("gin", out float ginAmount);
            bool holdsGin = gin && gin.IsHeld;
            if (Stage == PatronStage.Greeting && !holdsGin && ginAmount <= 0f) return;

            if (retryRequiresReset)
            {
                if (mix.TotalMl > .001f)
                {
                    SetCard(PatronStage.FindGin, "RETRY / RESET DRINK", "Use RESET DRINK on the tools card.\nThen make a fresh pour of gin.");
                    return;
                }

                retryRequiresReset = false;
                retryHint = null;
            }

            float targetFill = orders.CurrentRecipe.IdealFillRatio;
            if (ginAmount / mix.CapacityMl >= targetFill - .02f)
            {
                retryHint = null;
                SetCard(PatronStage.ServeGin, "3 / SERVE SHARK", "Bring the bottle upright. Set the\nglass on SERVE and let go.");
                return;
            }

            if (holdsGin || ginAmount > 0f)
            {
                int fill = Mathf.FloorToInt(mix.FillRatio * 20f) * 5;
                if (Stage == PatronStage.PourGin && fill == displayedFill) return;
                displayedFill = fill;
                string input = useControllers ? "Tilt the gin over the upright glass." : "Drag gin over the glass. Hold T to pour.";
                SetCard(PatronStage.PourGin, "2 / POUR GIN", WithRetry($"{input}\nFill {fill}%   Aim for {targetFill * 100f:0}%."));
                return;
            }

            ShowFindGin();
        }

        void StartLesson(bool practice = false)
        {
            if (practice || !orders.IsGinTutorial) orders.StartGinTutorial(practice);
            retryRequiresReset = false;
            retryHint = null;
            displayedFill = -1;
            SetCard(PatronStage.Greeting, "SHARK / FIRST ORDER", "Hey! I'd like a straight gin.\nThe ticket by my seat has the recipe.", "TAKE ORDER");
        }

        void ShowFindGin()
        {
            string cue = useControllers ? "Grip the green GIN bottle." : "Click and hold the green GIN bottle.";
            SetCard(PatronStage.FindGin, "1 / PICK UP GIN", WithRetry(cue + "\nYou can leave the glass on the bar."));
        }

        string WithRetry(string instructions) => retryHint == null ? instructions : retryHint + "\n" + instructions;

        void OnOrderServed(ScoreResult result)
        {
            if (!CanSkip || !orders.IsGinTutorial) return;
            if (result.IsSatisfactory)
            {
                MarkSeen();
                SetCard(PatronStage.Complete, "SHARK / ORDER SERVED", "Nice pour! Check new tickets for\nthe ratios and any finishes.",
                    previousOrder == null ? "NEXT ORDER" : "RETURN TO ORDER");
                return;
            }

            retryRequiresReset = result.IngredientDeduction > .01f || result.OverflowDeduction > .01f
                || result.FinishDeduction > .01f;
            retryHint = retryRequiresReset ? null : "Add more gin, then serve again.";
            displayedFill = -1;
            if (Stage == PatronStage.Greeting) ShowFindGin();
            Synchronize();
        }

        void FinishLesson()
        {
            var resume = previousOrder;
            previousOrder = null;
            if (previousDrink != null) glass.Mix.CopyFrom(previousDrink);
            else glass.ClearDrink();
            previousDrink = null;
            if (resume.HasValue) orders.RestoreTicket(resume.Value);
            else if (orders.IsGinTutorial) orders.NextOrder();
            Hide();
        }

        static void MarkSeen()
        {
            PlayerPrefs.SetInt(SeenKey, 1);
            PlayerPrefs.Save();
        }

        void Hide() => SetCard(PatronStage.Hidden, string.Empty, string.Empty);

        void SetCard(PatronStage stage, string title, string body, string action = "")
        {
            if (Stage == stage && Title == title && Body == body && ActionLabel == action) return;
            Stage = stage;
            Title = title;
            Body = body;
            ActionLabel = action;
            Changed?.Invoke();
        }

        void OnDestroy()
        {
            if (orders) orders.OrderServed -= OnOrderServed;
        }
    }
}
