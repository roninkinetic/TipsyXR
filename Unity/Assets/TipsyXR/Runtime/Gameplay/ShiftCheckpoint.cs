using System;
using TipsyXR.Domain;
using UnityEngine;

namespace TipsyXR.Gameplay
{
    [Serializable]
    public sealed class ShiftCheckpoint
    {
        public const int CurrentVersion = 1;
        const int MaximumJsonLength = 65536;

        public int Version;
        public OrderManager.Snapshot Order;
        public AdaptivePacing.Snapshot Pace;
        public DrinkState Drink;
        public DrinkState[] OtherGlasses;
        public DrinkState Shaker;
        public string[] CutFruit;
        public Amount[] BottleStock;
        public string PatronId;
        public string[] SeatedPatronIds;
        public PatronSeatState[] PatronSeats;
        public int ActivePatronSeat;
        public float WaitingPatronIn;
        public int RegularPatronIndex, FishPatronIndex;
        public bool FishOrderWaiting;
        public float PrepTarget, PrepElapsed, NextPatronIn;
        public PaceLevel TicketPace;

        [Serializable]
        public sealed class PatronSeatState
        {
            public string PatronId;
            public OrderManager.TicketSnapshot Ticket;
            public float Patience, Remaining, PrepTarget, DepartureIn;
        }

        public static bool TryDecode(string json, out ShiftCheckpoint checkpoint)
        {
            checkpoint = null;
            if (string.IsNullOrWhiteSpace(json) || json.Length > MaximumJsonLength) return false;
            try
            {
                var candidate = JsonUtility.FromJson<ShiftCheckpoint>(json);
                if (candidate == null || candidate.Version != CurrentVersion
                    || string.IsNullOrWhiteSpace(candidate.Order?.recipeId)) return false;
                checkpoint = candidate;
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        [Serializable]
        public struct Amount
        {
            public string Id;
            public float Ml;

            public Amount(string id, float ml)
            {
                Id = id;
                Ml = ml;
            }
        }

        [Serializable]
        public sealed class DrinkState
        {
            public Amount[] Ingredients;
            public string[] Garnishes;
            public string[] Processing;
            public bool Ice;
            public float Overflow;

            public static DrinkState Capture(DrinkMix mix)
            {
                var state = new DrinkState
                {
                    Ingredients = new Amount[mix.Ingredients.Count],
                    Garnishes = mix.Garnishes.ToArray(),
                    Processing = new string[mix.ProcessingTags.Count],
                    Ice = mix.HasIce,
                    Overflow = mix.OverflowMl
                };
                int index = 0;
                foreach (var ingredient in mix.Ingredients)
                    state.Ingredients[index++] = new Amount(ingredient.Key, ingredient.Value);
                mix.ProcessingTags.CopyTo(state.Processing);
                return state;
            }

            public void Restore(DrinkMix mix)
            {
                mix.Clear();
                if (Ingredients != null)
                    for (int i = 0; i < Ingredients.Length && i < 8; i++)
                    {
                        Amount ingredient = Ingredients[i];
                        if (ValidId(ingredient.Id) && DomainMath.IsFinite(ingredient.Ml))
                            mix.AddLiquid(ingredient.Id, Mathf.Clamp(ingredient.Ml, 0f, mix.CapacityMl - mix.TotalMl));
                    }
                if (Garnishes != null)
                    for (int i = 0; i < Garnishes.Length && i < 10; i++)
                        if (ValidId(Garnishes[i])) mix.Garnishes.Add(Garnishes[i]);
                if (Processing != null)
                    for (int i = 0; i < Processing.Length && i < 4; i++)
                        if (ValidId(Processing[i])) mix.AddProcessing(Processing[i]);
                mix.HasIce = Ice;
                mix.RestoreOverflow(Overflow);
            }

            static bool ValidId(string id)
            {
                if (string.IsNullOrEmpty(id) || id.Length > 32) return false;
                foreach (char letter in id)
                    if (!(letter >= 'a' && letter <= 'z') && !(letter >= '0' && letter <= '9') && letter != '_') return false;
                return true;
            }
        }
    }
}
