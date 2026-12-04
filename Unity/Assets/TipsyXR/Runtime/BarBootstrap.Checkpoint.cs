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
            if (resumedShift == null || resumedTutorial)
            {
                OnTicketChanged();
                return;
            }

            var checkpoint = resumedShift;
            fishOrderWaiting = checkpoint.FishOrderWaiting;
            regularPatronIndex = Mathf.Max(0, checkpoint.RegularPatronIndex) % PatronCatalog.Regular.Count;
            fishPatronIndex = Mathf.Max(0, checkpoint.FishPatronIndex) % PatronCatalog.Fish.Count;
            currentServicePatron = FindResumedPatron(checkpoint.PatronId);
            RestorePatronLine(checkpoint);
            ticketPace = Enum.IsDefined(typeof(PaceLevel), checkpoint.TicketPace) ? checkpoint.TicketPace : pacing.Level;
            prepTarget = DomainMath.IsFinite(checkpoint.PrepTarget) && checkpoint.PrepTarget is >= 1f and <= 600f
                ? checkpoint.PrepTarget : TargetSeconds(Orders.CurrentRecipe);
            prepElapsed = DomainMath.IsFinite(checkpoint.PrepElapsed) ? Mathf.Clamp(checkpoint.PrepElapsed, 0f, 86400f) : 0f;
            nextPatronIn = Orders.CurrentOrderComplete
                ? DomainMath.IsFinite(checkpoint.NextPatronIn) && checkpoint.NextPatronIn >= 0f
                    ? Mathf.Min(pacing.NextPatronDelay, checkpoint.NextPatronIn) : pacing.NextPatronDelay
                : -1f;
            ShowPatronLine();
            DrawPacing();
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

        void SaveCheckpoint()
        {
            nextCheckpoint = Time.unscaledTime + CheckpointInterval;
            if (!shiftReady || Orders.IsPractice) return;
            var order = Orders.CaptureSnapshot();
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
                PatronId = currentServicePatron?.Id,
                SeatedPatronIds = CapturePatronLine(),
                ActivePatronSeat = activePatronSeat,
                WaitingPatronIn = waitingPatronIn,
                RegularPatronIndex = regularPatronIndex,
                FishPatronIndex = fishPatronIndex,
                FishOrderWaiting = fishOrderWaiting,
                PrepTarget = prepTarget,
                PrepElapsed = prepElapsed,
                NextPatronIn = nextPatronIn,
                TicketPace = ticketPace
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
