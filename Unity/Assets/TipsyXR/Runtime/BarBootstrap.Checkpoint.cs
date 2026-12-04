using System;
using TipsyXR.Domain;
using TipsyXR.Gameplay;
using TipsyXR.Presentation;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        const string ShiftPreference = "TipsyXR.Shift.Checkpoint";
        const float CheckpointInterval = 8f;
        ShiftCheckpoint resumedShift;
        string lastCheckpointJson;
        float nextCheckpoint;
        bool resumedTutorial, applicationPaused;

        void ReadCheckpoint()
        {
            string json = PlayerPrefs.GetString(ShiftPreference, "");
            if (!ShiftCheckpoint.TryDecode(json, out var checkpoint) || !Orders.TryRestoreSnapshot(checkpoint.Order)) return;
            resumedShift = checkpoint;
            resumedTutorial = Orders.IsGinTutorial;
            if (!resumedTutorial) pacing.TryRestoreSnapshot(checkpoint.Pace);
            lastCheckpointJson = json;
            RestoreGlasses(checkpoint);
            if (checkpoint.BottleStock == null) return;
            foreach (var bottle in shelfBottles)
            {
                for (int i = 0; i < checkpoint.BottleStock.Length && i < shelfBottles.Count; i++)
                {
                    var stock = checkpoint.BottleStock[i];
                    if (DomainMath.IsFinite(stock.Ml) && string.Equals(stock.Id, bottle.IngredientId, StringComparison.Ordinal))
                    {
                        bottle.RestoreSupply(stock.Ml);
                        break;
                    }
                }
            }
        }

        void ResumePatronAndPacing()
        {
            if (resumedShift == null)
            {
                OnTicketChanged();
                return;
            }

            var checkpoint = resumedShift;
            fishOrderWaiting = checkpoint.FishOrderWaiting;
            regularPatronIndex = Mathf.Max(0, checkpoint.RegularPatronIndex) % PatronCatalog.Regular.Count;
            fishPatronIndex = Mathf.Max(0, checkpoint.FishPatronIndex) % PatronCatalog.Fish.Count;
            if (resumedTutorial)
            {
                OnTicketChanged();
                return;
            }

            if (checkpoint.PatronSeats?.Length == PatronSeatCount) RestoreSeatTickets(checkpoint.PatronSeats);
            else RestoreLegacyLineup(checkpoint);
            waitingPatronIn = FindOpenPatronSeat() < 0 ? -1f
                : DomainMath.IsFinite(checkpoint.WaitingPatronIn) && checkpoint.WaitingPatronIn >= 0f
                    ? Mathf.Min(pacing.NextPatronDelay, checkpoint.WaitingPatronIn) : pacing.NextPatronDelay;
            SetPreparationFocus(Mathf.Clamp(checkpoint.ActivePatronSeat, -1, PatronSeatCount - 1));
            ShowPatronLine();
            DrawPacing();
        }

        void RestoreSeatTickets(ShiftCheckpoint.PatronSeatState[] seats)
        {
            for (int i = 0; i < PatronSeatCount; i++)
            {
                var saved = seats[i];
                var patron = PatronCatalog.Get(saved?.PatronId);
                if (patron == null || patron.Role == PatronRole.Story || IsSeated(patron) ||
                    !OrderManager.TryRestorePatronTicket(saved.Ticket, out var ticket)) continue;
                if ((patron.Role == PatronRole.Fishing) != (ticket.Recipe.Id == RecipeCatalog.FishingRewardId)) continue;
                float target = ValidTime(saved.PrepTarget) ? saved.PrepTarget : TargetSeconds(ticket.Recipe);
                var patience = new PatronPatience(ValidTime(saved.Patience) ? saved.Patience : Mathf.Max(90f, target + 30f), saved.Remaining);
                if (!ticket.Complete && patience.Expired) continue;
                seatedOrders[i] = new SeatedOrder(patron, ticket, target, patience)
                {
                    DepartureIn = Mathf.Clamp(DomainMath.IsFinite(saved.DepartureIn) ? saved.DepartureIn : ServedDepartureDelay, 0f, ServedDepartureDelay)
                };
            }
        }

        static bool ValidTime(float time) => DomainMath.IsFinite(time) && time is >= 1f and <= 600f;

        void RestoreLegacyLineup(ShiftCheckpoint checkpoint)
        {
            var ids = checkpoint.SeatedPatronIds;
            int legacySeat = ids == null ? 0 : Mathf.Clamp(checkpoint.ActivePatronSeat, 0, PatronSeatCount - 1);
            if (!Orders.CurrentOrderComplete)
            {
                var ticket = Orders.CaptureTicket();
                float target = ValidTime(checkpoint.PrepTarget) ? checkpoint.PrepTarget : TargetSeconds(ticket.Recipe);
                seatedOrders[legacySeat] = new SeatedOrder(FindResumedPatron(checkpoint.PatronId), ticket, target,
                    new PatronPatience(Mathf.Max(90f, target + 30f)));
            }

            if (ids == null) return;
            for (int i = 0; i < PatronSeatCount && i < ids.Length; i++)
            {
                if (i == legacySeat) continue;
                var patron = PatronCatalog.Get(ids[i]);
                if (patron?.Role != PatronRole.Regular || IsSeated(patron) || !Orders.TryCreatePatronTicket(patron.Species, out var ticket)) continue;
                float target = TargetSeconds(ticket.Recipe);
                seatedOrders[i] = new SeatedOrder(patron, ticket, target, new PatronPatience(Mathf.Max(90f, target + 30f)));
            }
        }

        PatronProfile FindResumedPatron(string id)
        {
            var candidates = Orders.CurrentRecipe.Id == RecipeCatalog.FishingRewardId ? PatronCatalog.Fish : PatronCatalog.Regular;
            foreach (var patron in candidates)
                if (patron.Id == id) return patron;
            foreach (var patron in candidates)
                if (Orders.CurrentRecipe.AllowedSpecies.Exists(species => string.Equals(species, patron.Species, StringComparison.OrdinalIgnoreCase)))
                    return patron;
            return candidates[0];
        }

        void CheckpointIfDue()
        {
            if (!applicationPaused && Time.unscaledTime >= nextCheckpoint) SaveCheckpoint();
        }

        void RestoreShaker()
        {
            resumedShift?.Shaker?.Restore(shakerVessel.Mix);
        }

        ShiftCheckpoint.PatronSeatState[] CaptureSeatTickets()
        {
            if (Orders.IsGinTutorial) return null;
            var seats = new ShiftCheckpoint.PatronSeatState[PatronSeatCount];
            for (int i = 0; i < PatronSeatCount; i++)
            {
                var order = seatedOrders[i];
                if (order == null) continue;
                seats[i] = new ShiftCheckpoint.PatronSeatState
                {
                    PatronId = order.Patron.Id,
                    Ticket = OrderManager.CapturePatronTicket(order.Ticket),
                    Patience = order.Patience.DurationSeconds,
                    Remaining = order.Patience.RemainingSeconds,
                    PrepTarget = order.PrepTarget,
                    DepartureIn = order.DepartureIn
                };
            }
            return seats;
        }

        void SaveCheckpoint()
        {
            nextCheckpoint = Time.unscaledTime + CheckpointInterval;
            if (!shiftReady || Orders.IsPractice) return;
            var order = Orders.CaptureShiftSnapshot();
            if (order == null) return;
            var checkpoint = new ShiftCheckpoint
            {
                Version = ShiftCheckpoint.CurrentVersion,
                Order = order,
                Pace = pacing.CaptureSnapshot(),
                Drink = ShiftCheckpoint.DrinkState.Capture(Glass.Mix),
                OtherGlasses = CaptureOtherGlasses(),
                Shaker = shakerVessel && HasContents(shakerVessel) ? ShiftCheckpoint.DrinkState.Capture(shakerVessel.Mix) : null,
                CutFruit = CaptureCutFruit(),
                BottleStock = new ShiftCheckpoint.Amount[shelfBottles.Count],
                PatronId = FocusedOrder?.Patron.Id,
                PatronSeats = CaptureSeatTickets(),
                ActivePatronSeat = focusedPatronSeat,
                WaitingPatronIn = waitingPatronIn,
                RegularPatronIndex = regularPatronIndex,
                FishPatronIndex = fishPatronIndex,
                FishOrderWaiting = fishOrderWaiting
            };
            for (int i = 0; i < shelfBottles.Count; i++)
                checkpoint.BottleStock[i] = new ShiftCheckpoint.Amount(shelfBottles[i].IngredientId, shelfBottles[i].RemainingMl);
            string encoded = JsonUtility.ToJson(checkpoint);
            if (encoded == lastCheckpointJson) return;
            PlayerPrefs.SetString(ShiftPreference, encoded);
            PlayerPrefs.Save();
            lastCheckpointJson = encoded;
        }

        void OnApplicationPause(bool paused)
        {
            applicationPaused = paused;
            if (paused) SaveCheckpoint();
        }

        void OnApplicationFocus(bool hasFocus) { if (!hasFocus) SaveCheckpoint(); }
        void OnApplicationQuit() => SaveCheckpoint();
    }
}
