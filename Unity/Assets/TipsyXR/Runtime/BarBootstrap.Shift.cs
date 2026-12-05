using TipsyXR.Domain;
using TipsyXR.Gameplay;
using TipsyXR.Presentation;
using TipsyXR.UI;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        readonly AdaptivePacing pacing = new AdaptivePacing();
        Transform orderBoard, paceBoard, titleSign;
        TextMesh paceReadout, paceNote;
        WorldButton nextOrderButton, skipOrderButton;
        int regularPatronIndex, fishPatronIndex;
        float nextPaceRedraw, paceNoticeUntil;
        string paceNotice;
        bool replayingFirstOrder, shiftReady;

        void BuildShift(Transform root)
        {
            paceBoard = Child("Service pace", root);
            paceBoard.localRotation = Quaternion.Euler(0, -14f, 0);
            Card(paceBoard, "Service pace paper", new Vector2(.55f, .115f), cream);
            paceReadout = Text("Pace and time", paceBoard, new Vector3(0, .024f, -.016f), "", .044f, Ink);
            paceNote = Text("Pace explanation", paceBoard, new Vector3(0, -.025f, -.016f), "", .032f, Ink);
            audio.WatchOrders(Orders, servingAudioPoint);
            Orders.OrderChanged += OnTicketChanged;
            Orders.OrderServed += OnFirstServiceResult;
            shiftReady = true;
            ResumePatronAndPacing();
        }

        void PositionServiceBoards(bool tutorial)
        {
            orderBoard.localPosition = new Vector3(tutorial ? .49f : .43f, tutorial ? 1.79f : 2.075f, 1.29f);
            paceBoard.localPosition = new Vector3(-.58f, 1.91f, 1.23f);
            if (paceBoard.gameObject.activeSelf == tutorial) paceBoard.gameObject.SetActive(!tutorial);
            if (titleSign) titleSign.localPosition = new Vector3(-.78f, tutorial ? 1.87f : 2.15f, 1.45f);
            if (notificationCard) notificationCard.transform.localPosition = new Vector3(1.01f, tutorial ? 1.74f : 1.96f, 1.24f);
        }

        void OnTicketChanged()
        {
            if (Orders.IsGinTutorial)
            {
                ShowPatronLine();
                DrawPacing();
                return;
            }

            if (replayingFirstOrder)
            {
                replayingFirstOrder = false;
                SetPreparationFocus(focusedPatronSeat);
                ShowPatronLine();
            }
            else if (Orders.CurrentRecipe != null)
            {
                int seat = FocusedOrder != null ? focusedPatronSeat : FindOpenPatronSeat();
                if (seat >= 0)
                {
                    var patron = seatedOrders[seat]?.Patron ?? TakeRegularPatron();
                    SeatPatron(seat, patron, Orders.CaptureTicket());
                    if (waitingPatronIn < 0f && FindOpenPatronSeat() >= 0) waitingPatronIn = pacing.NextPatronDelay;
                }
            }
            firstPatronHandoffIn = -1f;
            DrawPacing();
            SaveCheckpoint();
        }

        float TargetSeconds(RecipeDefinition recipe) => pacing.ServiceTarget
            + 8f * Mathf.Max(0, recipe.Ingredients.Count - 2)
            + 12f * recipe.ProcessingTags.Count + 6f * recipe.Garnishes.Count
            + (recipe.IcePreference == IcePreference.Required ? 6f : 0f);

        void OnFirstServiceResult(ScoreResult result)
        {
            if (!Orders.IsGinTutorial) return;
            if (result.IsSatisfactory && !Orders.IsPractice)
            {
                firstPatronHandoffIn = FirstPatronHandoff;
                SaveCheckpoint();
            }
            RefreshServingPads();
            DrawPacing();
        }

        bool CanServeAtSeat(int seat) => Orders.IsGinTutorial
            ? seat == SharkSeat && !Orders.CurrentOrderComplete : HasOpenTicket(seat);

        void ServePatronAtPad(int seat, DrinkVessel glass)
        {
            if (!CanServeAtSeat(seat)) return;
            servingAudioPoint.position = servingPads[seat].Zone.transform.position;
            if (Orders.IsGinTutorial)
            {
                Orders.Submit(glass);
                return;
            }

            var order = seatedOrders[seat];
            if (!Orders.TryServePatronTicket(glass, order.Ticket, out var updated, out var result)) return;
            order.Ticket = updated;
            seatArt[seat].ReactToOrder(result);
            if (result.IsSatisfactory)
            {
                finishDrawer.SetActive(false);
                float elapsed = order.Patience.DurationSeconds - order.Patience.RemainingSeconds;
                ShowPaceChange(pacing.RecordService(result.Score, elapsed, order.PrepTarget));
                FinishMessage($"Served seat {seat + 1}, {order.Patron.DisplayName}.");
            }
            else
            {
                ShowPaceChange(pacing.RecordFailedSubmission());
                FinishMessage($"SEAT {SeatCaption(seat, order.Patron.DisplayName)}\n{updated.Feedback}");
            }
            SetPreparationFocus(focusedPatronSeat);
            RefreshSeatCards();
            RefreshServingPads();
            DrawPacing();
            SaveCheckpoint();
        }

        void SkipFocusedTicket()
        {
            if (Orders.IsGinTutorial || FocusedOrder == null) return;
            ShowPaceChange(pacing.RecordSkip());
            VacateSeat(focusedPatronSeat);
            SetPreparationFocus(focusedPatronSeat);
            ShowPatronLine();
            DrawPacing();
            SaveCheckpoint();
        }

        void ShowPaceChange(PaceChangeReason reason)
        {
            if (reason == PaceChangeReason.None) return;
            paceNotice = reason switch
            {
                PaceChangeReason.FastServices => "Quick service. Patrons arrive sooner.",
                PaceChangeReason.LongServices => "More time for the next arrivals.",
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
            if (Time.unscaledTime >= nextPaceRedraw)
            {
                DrawPacing();
                if (!Orders.IsGinTutorial) RefreshPatienceMeters();
            }
            CheckpointIfDue();
        }

        void TickPacing(float dt)
        {
            if (PacingPanelOpen()) return;
            if (Orders.IsGinTutorial)
            {
                if (firstPatronHandoffIn >= 0f && Orders.CurrentOrderComplete && !Orders.IsPractice)
                {
                    firstPatronHandoffIn -= dt;
                    if (firstPatronHandoffIn <= 0f)
                    {
                        firstPatronHandoffIn = -1f;
                        patronTutorial.Continue();
                    }
                }
                return;
            }
            if (!patronTutorial.Visible) TickPatronLine(dt);
        }

        bool PacingPanelOpen() => GameMenuIsOpen || guide.activeSelf || recipeCard.activeSelf || activityMenu.activeSelf || finishDrawer.activeSelf
            || audioCard.activeSelf || menuCard.activeSelf || (activityCard.activeSelf && !activityRunning);

        void DrawPacing()
        {
            nextPaceRedraw = Time.unscaledTime + .2f;
            bool lesson = Orders.IsGinTutorial;
            bool complete = Orders.CurrentOrderComplete;
            int open = 0;
            for (int i = 0; i < PatronSeatCount; i++) if (HasOpenTicket(i)) open++;
            string buttonLabel = lesson ? (complete ? "NEXT" : "FIRST") : "TICKET";
            if (nextOrderButton.label.text != buttonLabel) nextOrderButton.SetLabel(buttonLabel);
            nextOrderButton.interactable = lesson ? complete : open > 1;
            skipOrderButton.gameObject.SetActive(!lesson);
            skipOrderButton.interactable = open > 0;

            string line;
            string note;
            if (lesson)
            {
                line = Orders.IsPractice ? "PRACTICE" : "FIRST ORDER";
                note = Orders.IsPractice ? "The bar waits during practice."
                    : complete ? "More patrons are on their way." : "Serve Shark to open the bar.";
            }
            else
            {
                line = $"{pacing.Level.ToString().ToUpperInvariant()}  /  OPEN ORDERS {open}/{PatronSeatCount}";
                note = open == 0 ? "Waiting for patrons to arrive." : "Select a card to copy its recipe.";
                if (Time.unscaledTime < paceNoticeUntil) note = paceNotice;
            }
            if (paceReadout.text != line) paceReadout.text = line;
            if (paceNote.text != note) paceNote.text = note;
        }
    }
}
