using System;
using System.Collections.Generic;
using System.Text;
using TipsyXR.Domain;
using UnityEngine;

namespace TipsyXR.Gameplay
{
    public sealed class OrderManager : MonoBehaviour
    {
        const string GinTutorialId = "tutorial_gin";
        const string FishOilId = "fish_oil";

        public TextMesh Display;
        public TextMesh PatronDisplay;
        public RecipeDefinition CurrentRecipe { get; private set; }
        public bool IsGinTutorial => CurrentRecipe?.Id == GinTutorialId;
        public bool IsPractice { get; private set; }
        public bool CurrentOrderComplete { get; private set; }
        public int ServedCount { get; private set; }
        public int Cash { get; private set; }
        public ScoreResult LastResult { get; private set; }
        public event Action OrderChanged;
        public event Action<ScoreResult> OrderServed;
        readonly List<RecipeDefinition> deferredSpeciesRecipes = new List<RecipeDefinition>();
        string feedback, regularRecipeCursor;

        internal readonly struct Ticket
        {
            public readonly RecipeDefinition Recipe;
            public readonly bool Complete;
            public readonly bool Practice;
            public readonly ScoreResult Result;
            public readonly string Feedback;

            public Ticket(RecipeDefinition recipe, bool complete, bool practice, ScoreResult result, string feedback)
            {
                Recipe = recipe;
                Complete = complete;
                Practice = practice;
                Result = result;
                Feedback = feedback;
            }
        }

        void Start() { if (CurrentRecipe == null) StartGinTutorial(); else RefreshDisplay(); }

        public void StartGinTutorial(bool practice = false)
        {
            var recipe = new RecipeDefinition
            {
                Id = GinTutorialId, DisplayName = "A straight gin", IdealFillRatio = .9f
            };
            recipe.Ingredients.Add("gin", 1f);
            RestoreTicket(new Ticket(recipe, false, practice, null, "Tilt to pour. Release on SERVE."));
        }

        public void SetRecipe(RecipeDefinition recipe)
        {
            if (recipe == null) throw new ArgumentNullException(nameof(recipe));
            if (recipe.Id != GinTutorialId && recipe.Id != FishOilId)
            {
                regularRecipeCursor = recipe.Id;
                deferredSpeciesRecipes.Clear();
            }
            ActivateRecipe(recipe);
        }

        void ActivateRecipe(RecipeDefinition recipe)
        {
            string instructions = recipe.Id == GinTutorialId ? "Tilt to pour. Release on SERVE." : "Match the recipe. Release on SERVE.";
            RestoreTicket(new Ticket(recipe, false, false, null, instructions));
        }

        internal Ticket CaptureTicket() => new Ticket(CurrentRecipe, CurrentOrderComplete, IsPractice, LastResult, feedback);

        internal void RestoreTicket(Ticket ticket)
        {
            CurrentRecipe = ticket.Recipe;
            CurrentOrderComplete = ticket.Complete;
            IsPractice = ticket.Practice;
            LastResult = ticket.Result;
            feedback = ticket.Feedback;
            RefreshDisplay();
            OrderChanged?.Invoke();
        }

        public void NamePatron(string name)
        {
            if (PatronDisplay) PatronDisplay.text = name;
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
            if (!vessel || vessel.Grab.IsHeld || vessel.Mix.TotalMl <= .1f || CurrentRecipe == null || CurrentOrderComplete) return false;
            var result = DrinkScorer.Score(vessel.Mix, CurrentRecipe);
            LastResult = result;
            if (result.IsSatisfactory)
            {
                CurrentOrderComplete = true;
                if (IsPractice) feedback = $"Practice served! {result.Score * 100f:0}/100";
                else
                {
                    ServedCount++;
                    int payout = 10 + Mathf.RoundToInt(5f * result.Score);
                    Cash += payout;
                    feedback = $"Served! {result.Score * 100f:0}/100  +${payout}";
                }
                vessel.ClearDrink();
                vessel.Grab.ResetHome();
            }
            else feedback = $"Score {result.Score * 100f:0}/100\n{Correction(result)}";
            RefreshDisplay();
            OrderServed?.Invoke(result);
            return result.IsSatisfactory;
        }

        public void RefreshDisplay()
        {
            if (!Display || CurrentRecipe == null) return;
            var text = new StringBuilder();
            text.Append(CurrentRecipe.DisplayName).Append('\n');
            float total = 0f;
            foreach (var ingredient in CurrentRecipe.Ingredients) total += ingredient.Value;
            foreach (var ingredient in CurrentRecipe.Ingredients)
                text.Append(ingredient.Key).Append(' ').Append(total > 0f ? (ingredient.Value / total * 100f).ToString("0.#") : "0").Append("%   ");
            text.Append('\n').Append(CurrentRecipe.ProcessingTags.Contains("shaken") ? "SHAKEN" : "MIXED");
            text.Append("  /  Fill ").Append((CurrentRecipe.IdealFillRatio * 100f).ToString("0")).Append('%');
            if (!string.IsNullOrEmpty(CurrentRecipe.RequiredGlass)) text.Append("  Glass: ").Append(CurrentRecipe.RequiredGlass);
            foreach (string garnish in CurrentRecipe.Garnishes) text.Append("  + ").Append(garnish.Replace('_', ' '));
            foreach (string tag in CurrentRecipe.ProcessingTags)
                if (!string.Equals(tag, "shaken", StringComparison.OrdinalIgnoreCase)) text.Append("  + ").Append(tag.Replace('_', ' '));
            if (CurrentRecipe.IcePreference == IcePreference.Required) text.Append("  + ice");
            else if (CurrentRecipe.IcePreference == IcePreference.Forbidden) text.Append("  /  No ice");
            text.Append("\n\n").Append(feedback).Append("\nServed: ").Append(ServedCount).Append("  Cash: $").Append(Cash);
            Display.text = WrapForBoard(text.ToString(), 38);
        }

        static string Correction(ScoreResult result)
        {
            if (result.IngredientDeduction > .01f) return "Check the ingredients and ratios.";
            if (result.GlassDeduction > .01f) return "Check the glass on the ticket.";
            if (result.ProcessingDeduction > .01f) return "Complete the ticket's preparation.";
            if (result.FinishDeduction > .01f) return "Check the ice and garnishes.";
            if (result.OverflowDeduction > .01f) return "Reset the glass and pour again.";
            if (result.FillFactor < .99f) return "Pour to the fill shown above.";
            return "Check the ticket and try again.";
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

        public void NextOrder(string species = null)
        {
            if (RecipeCatalog.All.Count == 0) return;
            if (species != null)
            {
                int waiting = deferredSpeciesRecipes.FindIndex(recipe => CanOrder(recipe, species));
                if (waiting >= 0)
                {
                    var recipe = deferredSpeciesRecipes[waiting];
                    deferredSpeciesRecipes.RemoveAt(waiting);
                    ActivateRecipe(recipe);
                    return;
                }
            }

            int currentIndex = -1;
            string previous = species != null ? regularRecipeCursor : CurrentRecipe?.Id;
            for (int i = 0; i < RecipeCatalog.All.Count; i++)
                if (RecipeCatalog.All[i].Id == previous) { currentIndex = i; break; }
            for (int offset = 1; offset <= RecipeCatalog.All.Count; offset++)
            {
                var recipe = RecipeCatalog.All[(currentIndex + offset) % RecipeCatalog.All.Count];
                if (species != null && recipe.Id == FishOilId) continue;
                if (species != null && !CanOrder(recipe, species))
                {
                    if (!deferredSpeciesRecipes.Contains(recipe)) deferredSpeciesRecipes.Add(recipe);
                    continue;
                }

                if (recipe.Id != FishOilId) regularRecipeCursor = recipe.Id;
                deferredSpeciesRecipes.Remove(recipe);
                ActivateRecipe(recipe);
                return;
            }
        }

        static bool CanOrder(RecipeDefinition recipe, string species) => recipe.AllowedSpecies.Count == 0
            || recipe.AllowedSpecies.Exists(value => string.Equals(value, species, StringComparison.OrdinalIgnoreCase));
    }
}
