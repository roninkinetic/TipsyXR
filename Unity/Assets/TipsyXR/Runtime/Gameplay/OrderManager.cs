using System;
using System.Text;
using TipsyXR.Domain;
using UnityEngine;

namespace TipsyXR.Gameplay
{
    public sealed class OrderManager : MonoBehaviour
    {
        public TextMesh Display;
        public RecipeDefinition CurrentRecipe { get; private set; }
        public int ServedCount { get; private set; }
        public int Cash { get; private set; }
        public ScoreResult LastResult { get; private set; }
        public event Action<ScoreResult> OrderServed;
        string feedback = "Grip a bottle, tilt over the glass, then release the glass on SERVE.";

        void Start() { if (CurrentRecipe == null) StartGinTutorial(); else RefreshDisplay(); }

        public void StartGinTutorial()
        {
            var recipe = new RecipeDefinition
            {
                Id = "tutorial_gin", DisplayName = "A straight gin", IdealFillRatio = .9f
            };
            recipe.Ingredients.Add("gin", 1f);
            SetRecipe(recipe);
        }

        public void SetRecipe(RecipeDefinition recipe)
        {
            if (recipe == null) throw new ArgumentNullException(nameof(recipe));
            CurrentRecipe = recipe;
            RefreshDisplay();
        }

        public bool SetRecipe(string id)
        {
            var recipe = RecipeCatalog.Get(id);
            if (recipe == null) return false;
            SetRecipe(recipe);
            return true;
        }

        public bool Submit(DrinkVessel vessel)
        {
            if (!vessel || vessel.Grab.IsHeld || vessel.Mix.TotalMl <= .1f || CurrentRecipe == null) return false;
            LastResult = DrinkScorer.Score(vessel.Mix, CurrentRecipe);
            if (LastResult.IsSatisfactory)
            {
                ServedCount++;
                int payout = 10 + Mathf.RoundToInt(5f * LastResult.Score);
                Cash += payout;
                feedback = $"Served! Score {LastResult.Score * 100f:0}/100  +${payout}\nMake another, or choose a recipe.";
                vessel.ClearDrink();
                vessel.Grab.ResetHome();
            }
            else feedback = $"Score {LastResult.Score * 100f:0}/100: {LastResult.Summary}\nAdjust the drink and try again, or empty it.";
            RefreshDisplay();
            OrderServed?.Invoke(LastResult);
            return LastResult.IsSatisfactory;
        }

        public void RefreshDisplay()
        {
            if (!Display || CurrentRecipe == null) return;
            var text = new StringBuilder();
            text.Append("ORDER: ").Append(CurrentRecipe.DisplayName).Append('\n');
            float total = 0f;
            foreach (var ingredient in CurrentRecipe.Ingredients) total += ingredient.Value;
            foreach (var ingredient in CurrentRecipe.Ingredients)
                text.Append(ingredient.Key).Append(' ').Append(total > 0f ? (ingredient.Value / total * 100f).ToString("0") : "0").Append("%   ");
            text.Append("\nFill ").Append((CurrentRecipe.IdealFillRatio * 100f).ToString("0")).Append("%");
            if (!string.IsNullOrEmpty(CurrentRecipe.RequiredGlass)) text.Append("  Glass: ").Append(CurrentRecipe.RequiredGlass);
            foreach (var garnish in CurrentRecipe.Garnishes) text.Append("  + ").Append(garnish);
            foreach (var tag in CurrentRecipe.ProcessingTags) text.Append("  ").Append(tag);
            text.Append("\n\n").Append(feedback).Append("\nServed: ").Append(ServedCount).Append("  Cash: $").Append(Cash);
            Display.text = WrapForBoard(text.ToString(), 50);
        }

        static string WrapForBoard(string value, int columns)
        {
            var output = new StringBuilder();
            var sourceLines = value.Replace("\r", "").Split('\n');
            for (int lineIndex = 0; lineIndex < sourceLines.Length; lineIndex++)
            {
                if (lineIndex > 0) output.Append('\n');
                int used = 0;
                var words = sourceLines[lineIndex].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var word in words)
                {
                    if (used > 0 && used + 1 + word.Length > columns)
                    {
                        output.Append('\n');
                        used = 0;
                    }
                    if (used > 0) { output.Append(' '); used++; }
                    output.Append(word);
                    used += word.Length;
                }
            }
            return output.ToString();
        }

        public void NextOrder()
        {
            if (RecipeCatalog.All.Count == 0) return;
            int currentIndex = -1;
            for (int i = 0; i < RecipeCatalog.All.Count; i++)
                if (RecipeCatalog.All[i].Id == CurrentRecipe?.Id) { currentIndex = i; break; }
            feedback = "New order. Prepare the ratios shown, then release the glass on SERVE.";
            SetRecipe(RecipeCatalog.All[(currentIndex + 1) % RecipeCatalog.All.Count]);
        }
    }
}
