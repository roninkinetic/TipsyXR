using TipsyXR.Domain;
using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using TipsyXR.Presentation;
using TipsyXR.UI;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        const float PrepHandoffSeconds = 4f;

        readonly AdaptivePacing pacing = new AdaptivePacing();
        PatronArt patronArt;
        PatronProfile currentServicePatron, nextServicePatron;
        TextMesh paceReadout, paceNote;
        WorldButton nextOrderButton;
        int regularPatronIndex, fishPatronIndex;
        float prepTarget, prepElapsed, prepHandoff, nextPatronIn = -1f;
        float nextPaceRedraw, paceNoticeUntil;
        string paceNotice;
        PaceLevel ticketPace;
        bool replayingFirstOrder, shiftReady;

        void BuildPatron(Transform root, Transform serviceCounter)
        {
            var actor = Child("Bar patron", root);
            // The authored sheets end at the torso. Seat the atlas baseline
            // behind the far worktop edge so the counter covers that cut.
            Vector3 farRim = serviceCounter.TransformPoint(new Vector3(-.04f, .5f, .5f));
            actor.localPosition = root.InverseTransformPoint(farRim) + new Vector3(0f, -.054f, .018f);
            var picture = actor.gameObject.AddComponent<SpriteRenderer>();
            if (!spriteMaterial) spriteMaterial = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            picture.sharedMaterial = spriteMaterial;
            patronArt = actor.gameObject.AddComponent<PatronArt>();
            patronArt.Bind(picture, Orders);
        }

        void BuildShift(Transform root)
        {
            var plate = Child("Service pace", root);
            plate.localPosition = new Vector3(.46f, 1.218f, 1.23f);
            plate.localRotation = Quaternion.Euler(0, -11, 0);
            Card(plate, "Service pace paper", new Vector2(.55f, .115f), cream);
            paceReadout = Text("Pace and time", plate, new Vector3(0, .024f, -.016f), "", .044f, Ink);
            paceNote = Text("Pace explanation", plate, new Vector3(0, -.025f, -.016f), "", .032f, Ink);
            Orders.OrderChanged += OnTicketChanged;
            Orders.OrderServed += OnServiceResult;
            shiftReady = true;
            ResumePatronAndPacing();
        }

        void OnTicketChanged()
        {
            if (Orders.IsGinTutorial)
            {
                ShowPatron(PatronCatalog.Get(PatronCatalog.SharkId));
                DrawPacing();
                return;
            }

            if (!replayingFirstOrder)
            {
                pacing.DiscardOrder();
                prepElapsed = prepHandoff = 0f;
                nextPatronIn = -1f;
                ticketPace = pacing.Level;
                prepTarget = TargetSeconds(Orders.CurrentRecipe);
                currentServicePatron = nextServicePatron ?? TakeRegularPatron();
            }

            nextServicePatron = null;
            replayingFirstOrder = false;
            ShowPatron(currentServicePatron);
            DrawPacing();
            SaveCheckpoint();
        }

        float TargetSeconds(RecipeDefinition recipe) => pacing.ServiceTarget
            + 8f * Mathf.Max(0, recipe.Ingredients.Count - 2)
            + 12f * recipe.ProcessingTags.Count + 6f * recipe.Garnishes.Count
            + (recipe.IcePreference == IcePreference.Required ? 6f : 0f);

        PatronProfile TakeRegularPatron()
        {
            var regulars = PatronCatalog.Regular;
            return regulars[regularPatronIndex++ % regulars.Count];
        }

        void ShowPatron(PatronProfile patron)
        {
            patronArt.Show(patron.Id);
            Orders.NamePatron(patron.DisplayName);
            audio?.Play(BarAudio.Cue.Entrance, patronArt.transform);
        }

        void OnServiceResult(ScoreResult result)
        {
            if (Orders.IsGinTutorial)
            {
                if (result.IsSatisfactory) SaveCheckpoint();
                return;
            }
            if (!result.IsSatisfactory) ShowPaceChange(pacing.RecordFailedSubmission());
            else
            {
                finishDrawer.SetActive(false);
                ShowPaceChange(pacing.RecordService(result.Score, prepElapsed, prepTarget));
                nextPatronIn = pacing.NextPatronDelay;
            }
            DrawPacing();
            SaveCheckpoint();
        }

        void ShowPaceChange(PaceChangeReason reason)
        {
            if (reason == PaceChangeReason.None) return;
            paceNotice = reason switch
            {
                PaceChangeReason.FastServices => "Quick service. Patrons arrive sooner.",
                PaceChangeReason.LongServices => "More prep time for the next patron.",
                _ => $"Next pace: {pacing.Level} after retries."
            };
            if (ApplyMenuDifficulty())
            {
                string timing = reason == PaceChangeReason.FastServices ? "Quick service" : "More time";
                paceNotice = $"{timing}. Next menu: {DifficultyLabel(Orders.Difficulty)} ({RecipeCatalog.ForDifficulty(Orders.Difficulty).Count}).";
            }
            paceNoticeUntil = Time.unscaledTime + 11f;
        }

        void Update()
        {
            if (!shiftReady) return;
            RefillGlassShelf();
            UpdateServiceFeedback();
            if (Application.isFocused && ActivityInputReady()) TickPacing(Mathf.Min(Time.unscaledDeltaTime, .25f));
            if (Time.unscaledTime >= nextPaceRedraw) DrawPacing();
            CheckpointIfDue();
        }

        void TickPacing(float dt)
        {
            if (patronTutorial.Visible || Orders.IsGinTutorial || PacingPanelOpen()) return;
            if (Orders.CurrentOrderComplete)
            {
                if (!activityRunning && !LeftHand.HeldObject && !RightHand.HeldObject && nextPatronIn >= 0f)
                {
                    nextPatronIn -= dt;
                    if (nextPatronIn <= 0f) AdvancePatron();
                }
                return;
            }

            if (IsPreparingDrink()) prepHandoff = PrepHandoffSeconds;
            float activeTime = Mathf.Min(dt, prepHandoff);
            prepHandoff -= activeTime;
            prepElapsed += activeTime;
        }

        bool PacingPanelOpen() => GameMenuIsOpen || guide.activeSelf || recipeCard.activeSelf || activityMenu.activeSelf || finishDrawer.activeSelf
            || audioCard.activeSelf || menuCard.activeSelf || (activityCard.activeSelf && !activityRunning);

        bool IsPreparingDrink() => IsDrinkTool(LeftHand.HeldObject) || IsDrinkTool(RightHand.HeldObject)
            || (activityRunning && selectedActivity == Activity.Blood && Orders.CurrentRecipe.Ingredients.ContainsKey("blood"));

        bool IsDrinkTool(Grabbable item) => item && (item.TryGetComponent<DrinkVessel>(out _) || item == knife || item == iceShaver
            || item == shaker || item.TryGetComponent<PourBottle>(out _));

        void AdvancePatron()
        {
            CancelActivity();
            if (!Orders.CurrentOrderComplete)
            {
                ShowPaceChange(pacing.RecordSkip());
                ReleaseHands();
                Glass.ClearDrink();
                Glass.Grab.ResetHome();
                if (shakerVessel && !Orders.IsPractice) shakerVessel.ClearDrink();
            }
            ApplyMenuDifficulty();

            if (fishOrderWaiting)
            {
                fishOrderWaiting = false;
                var fish = PatronCatalog.Fish;
                nextServicePatron = fish[fishPatronIndex++ % fish.Count];
                Orders.SetRecipe(RecipeCatalog.FishingRewardId);
                FinishMessage(currentServicePatron.DisplayName + " ordered Fish Oil.");
                return;
            }

            nextServicePatron = TakeRegularPatron();
            Orders.NextOrder(nextServicePatron.Species);
        }

        void DrawPacing()
        {
            nextPaceRedraw = Time.unscaledTime + .2f;
            bool lesson = Orders.IsGinTutorial;
            bool complete = Orders.CurrentOrderComplete;
            string buttonLabel = complete || lesson ? "NEXT ORDER" : "SKIP ORDER";
            if (nextOrderButton.label.text != buttonLabel) nextOrderButton.SetLabel(buttonLabel);

            if (lesson)
            {
                paceReadout.text = "PRACTICE";
                paceNote.text = Orders.IsPractice ? "Your active order waits during practice." : "Adaptive pace starts after the lesson.";
                return;
            }

            string note = "Orders stay open past the prep goal.";
            string line;
            if (complete)
            {
                int seconds = Mathf.Max(0, Mathf.CeilToInt(nextPatronIn));
                line = $"{pacing.Level.ToString().ToUpperInvariant()}  /  NEXT PATRON {seconds}s";
                note = PacingPanelOpen() || activityRunning || LeftHand.HeldObject || RightHand.HeldObject
                    ? "Next patron waits while you're busy." : "Use NEXT ORDER to seat them now.";
            }
            else
            {
                int goalLeft = Mathf.Max(0, Mathf.CeilToInt(prepTarget - prepElapsed));
                line = goalLeft == 0 ? $"{ticketPace.ToString().ToUpperInvariant()}  /  ORDER STILL OPEN"
                    : $"{ticketPace.ToString().ToUpperInvariant()}  /  PREP GOAL {goalLeft / 60}:{goalLeft % 60:00}";
                if (goalLeft == 0) note = "Take your time.";
            }

            if (Time.unscaledTime < paceNoticeUntil) note = paceNotice;
            if (paceReadout.text != line) paceReadout.text = line;
            if (paceNote.text != note) paceNote.text = note;
        }
    }
}
