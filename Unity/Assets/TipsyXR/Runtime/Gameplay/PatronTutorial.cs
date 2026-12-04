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
        FindIngredients,
        FillShaker,
        Shake,
        PourBack,
        AddLemon,
        Serve,
        Complete
    }

    /// <summary>A first shift lesson driven by the same grabs, pours, and orders used during play.</summary>
    public sealed class PatronTutorial : MonoBehaviour
    {
        const string SeenKey = "TipsyXR.Tutorial.FirstPatron.v1";

        OrderManager orders;
        DrinkVessel glass, shaker;
        Grabbable gin, rum;
        OrderManager.Ticket? previousOrder;
        DrinkMix previousDrink;
        bool useHands;
        bool retryRequiresReset;
        string retryHint;
        bool guideDismissed;

        public event Action Changed;
        internal event Action PracticeEnding;
        public PatronStage Stage { get; private set; }
        public bool Visible => Stage != PatronStage.Hidden;
        public bool CanSkip => Visible && Stage != PatronStage.Complete;
        public string Title { get; private set; } = string.Empty;
        public string Body { get; private set; } = string.Empty;
        public string ActionLabel { get; private set; } = string.Empty;

        public void Configure(OrderManager orderManager, DrinkVessel vessel, PourBottle ginBottle, PourBottle rumBottle, bool controllerMode)
        {
            if (orders) orders.OrderServed -= OnOrderServed;
            orders = orderManager ? orderManager : throw new ArgumentNullException(nameof(orderManager));
            glass = vessel ? vessel : throw new ArgumentNullException(nameof(vessel));
            if (!ginBottle) throw new ArgumentNullException(nameof(ginBottle));
            if (!rumBottle) throw new ArgumentNullException(nameof(rumBottle));
            gin = ginBottle.GetComponent<Grabbable>();
            rum = rumBottle.GetComponent<Grabbable>();
            useHands = controllerMode;
            orders.OrderServed += OnOrderServed;

            bool resumeUnfinishedTutorial = orders.HasRestoredSnapshot && orders.IsGinTutorial && !orders.CurrentOrderComplete;
            if (orders.HasRestoredSnapshot && !resumeUnfinishedTutorial) MarkSeen();
            if (resumeUnfinishedTutorial || (!orders.HasRestoredSnapshot && orders.IsGinTutorial && !orders.CurrentOrderComplete) ||
                (!orders.HasRestoredSnapshot && PlayerPrefs.GetInt(SeenKey) == 0))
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
                    ShowFindIngredients();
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
            if (orders.IsPractice) FinishLesson();
            else
            {
                guideDismissed = true;
                Hide();
            }
        }

        public void Replay()
        {
            if (!orders || Visible) return;
            previousOrder = orders.CurrentRecipe == null || orders.IsGinTutorial ? null : orders.CaptureTicket();
            previousDrink = previousOrder.HasValue ? glass.Mix.Copy() : null;
            glass.ClearDrink();
            StartLesson(practice: true);
        }

        internal void ResumeGuide()
        {
            if (!guideDismissed || !orders.IsGinTutorial || orders.CurrentOrderComplete) return;
            guideDismissed = false;
            ShowFindIngredients();
            Synchronize();
        }

        void Update() => Synchronize();

        public void UseGlass(DrinkVessel vessel)
        {
            glass = vessel;
            Synchronize();
        }

        public void UseShaker(DrinkVessel vessel) => shaker = vessel;

        internal static bool HasReturnedShake(DrinkMix mix) => mix != null && mix.TotalMl > .1f && mix.ProcessingTags.Contains("shaken");

        internal static bool AtTutorialFill(DrinkMix mix, RecipeDefinition recipe) => mix != null &&
            mix.FillRatio >= recipe.IdealFillRatio - .02f;

        public void Synchronize()
        {
            if (!Visible || Stage == PatronStage.Complete || !orders || !glass || glass.Mix == null) return;
            if (!orders.IsGinTutorial)
            {
                Hide();
                return;
            }

            var mix = glass.Mix;
            var inShaker = shaker ? shaker.Mix : null;
            bool holdsIngredient = (gin && gin.IsHeld) || (rum && rum.IsHeld);
            float shakerMl = inShaker?.TotalMl ?? 0f;
            if (Stage == PatronStage.Greeting && !holdsIngredient && mix.TotalMl <= 0f && shakerMl <= 0f) return;

            if (retryRequiresReset)
            {
                if (mix.TotalMl > .001f || shakerMl > .001f)
                {
                    SetCard(PatronStage.FindIngredients, "RETRY / RESET DRINK",
                        "Use RESET DRINK on the tools card.\nThen pour equal parts gin and rum.");
                    return;
                }

                retryRequiresReset = false;
                retryHint = null;
            }

            var recipe = orders.CurrentRecipe;
            if (HasReturnedShake(mix) && AtTutorialFill(mix, recipe))
            {
                retryHint = null;
                if (mix.Garnishes.Contains(OrderManager.TutorialSlice))
                {
                    const string guidance = "Turn back to Shark with the glass.\nRelease it over SERVE on his pad.";
                    SetCard(PatronStage.Serve, "5 / SERVE SHARK", guidance);
                }
                else SetCard(PatronStage.AddLemon, "4 / ADD A LEMON SLICE",
                    "Use the knife to slice a lemon.\nPick up the slice from the board.\nRelease it above the shaken glass.");
                return;
            }

            if (HasReturnedShake(inShaker))
            {
                SetCard(PatronStage.PourBack, "3 / POUR INTO A GLASS", useHands
                    ? "Set an empty glass upright.\nTip the shaker over its opening."
                    : "Set an empty glass upright.\nHold T to tip the shaker into it.");
                return;
            }

            if (shakerMl > 0f && HasRecipeBlend(inShaker) && AtTutorialFill(inShaker, recipe))
            {
                SetCard(PatronStage.Shake, "2 / SHAKE THE DRINK", useHands
                    ? "Hold the shaker and move it\nback and forth in the green zone."
                    : "Drag the shaker back and forth\nor alternate Q and E in the green.");
                return;
            }

            if (HasReturnedShake(mix))
            {
                SetCard(PatronStage.PourBack, "3 / POUR INTO A GLASS", "Bring the shaken batch to the fill\nline. If it ran short, reset it.");
                return;
            }

            if (holdsIngredient || mix.TotalMl > 0f || shakerMl > 0f)
            {
                string input = useHands ? "Tilt each bottle to pour." : "Hold T to pour each bottle.";
                SetCard(PatronStage.FillShaker, "1 / FILL THE SHAKER", WithRetry(
                    $"{input}\nPour equal gin and rum to {recipe.IdealFillRatio * 100f:0}%.\nUse the shaker or tip in a glass."));
                return;
            }

            ShowFindIngredients();
        }

        internal static bool HasRecipeBlend(DrinkMix mix) => mix != null &&
            mix.Ingredients.ContainsKey("gin") && mix.Ingredients.ContainsKey("rum");

        void StartLesson(bool practice = false)
        {
            if (practice || !orders.IsGinTutorial) orders.StartGinTutorial(practice);
            retryRequiresReset = false;
            retryHint = null;
            guideDismissed = false;
            string guidance = useHands
                ? "Shaken gin and rum with lemon.\nPoint at TAKE ORDER. Touch your\nindex finger to your thumb."
                : "Shaken gin and rum with lemon.\nClick TAKE ORDER to see how.";
            SetCard(PatronStage.Greeting, "SHARK / FIRST ORDER", guidance, "TAKE ORDER");
        }

        void ShowFindIngredients()
        {
            string cue = useHands
                ? "Gin and rum are on the rear shelf.\nTouch your middle finger to your\nthumb to pick up a bottle."
                : "Gin and rum are on the rear shelf.\nClick and hold a bottle.";
            SetCard(PatronStage.FindIngredients, "1 / FIND GIN AND RUM", WithRetry(cue));
        }

        string WithRetry(string instructions) => retryHint == null ? instructions : retryHint + "\n" + instructions;

        void OnOrderServed(ScoreResult result)
        {
            if ((!CanSkip && !guideDismissed) || !orders.IsGinTutorial) return;
            if (result.IsSatisfactory)
            {
                MarkSeen();
                SetCard(PatronStage.Complete, "SHARK / ORDER SERVED", "Nice work. Check the next tickets\nfor their ratios and finishes.",
                    previousOrder == null ? "NEXT ORDER" : "RETURN TO ORDER");
                return;
            }

            retryRequiresReset = result.IngredientDeduction > .39f || result.OverflowDeduction > .10f;
            retryHint = retryRequiresReset ? null : "Check the ticket before serving.";
            if (Stage == PatronStage.Greeting) ShowFindIngredients();
            Synchronize();
        }

        void FinishLesson()
        {
            var resume = previousOrder;
            previousOrder = null;
            if (previousDrink != null) glass.Mix.CopyFrom(previousDrink);
            else glass.ClearDrink();
            previousDrink = null;
            if (orders.IsPractice) PracticeEnding?.Invoke();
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
