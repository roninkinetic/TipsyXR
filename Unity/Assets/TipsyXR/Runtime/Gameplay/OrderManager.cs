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
        internal const string TutorialSlice = "lemon_sliced";

        public TextMesh Display;
        public TextMesh PreparationDisplay;
        public TextMesh PatronDisplay;
        public RecipeDefinition CurrentRecipe => displayedTicket.Recipe;
        public RecipeDifficulty Difficulty { get; private set; } = RecipeCatalog.DefaultDifficulty;
        public bool IsGinTutorial => CurrentRecipe?.Id == GinTutorialId;
        public bool IsPractice => displayedTicket.Practice;
        internal bool HasRestoredSnapshot { get; private set; }
        public bool CurrentOrderComplete => displayedTicket.Complete;
        public int ServedCount { get; private set; }
        public int Cash { get; private set; }
        public ScoreResult LastResult => displayedTicket.Result;
        public event Action OrderChanged;
        public event Action<ScoreResult> OrderServed;
        readonly List<RecipeDefinition> deferredSpeciesRecipes = new List<RecipeDefinition>();
        Ticket displayedTicket;
        string regularRecipeCursor;
        bool hasDisplayedTicket;

        [Serializable]
        public sealed class Snapshot
        {
            public string recipeId, feedback, regularRecipeCursor;
            public string[] deferredSpeciesRecipeIds;
            public bool completed, hasLastResult;
            public int servedCount, cash;
            public RecipeDifficulty difficulty;
            public ResultSnapshot lastResult;
        }

        [Serializable]
        public sealed class ResultSnapshot
        {
            public string summary;
            public float score, ingredientDeduction, glassDeduction, processingDeduction, finishDeduction, fillFactor, overflowDeduction;
        }

        [Serializable]
        public sealed class TicketSnapshot
        {
            public string recipeId, feedback;
            public bool completed;
            public ResultSnapshot lastResult;
        }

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

        void Start() { if (!hasDisplayedTicket) StartGinTutorial(); else RefreshDisplay(); }

        public void StartGinTutorial(bool practice = false)
            => RestoreTicket(new Ticket(GinTutorialRecipe(), false, practice, null, TutorialInstructions));

        const string TutorialInstructions = "Shake, pour into a glass, then add a lemon slice.";
        const string OrderInstructions = "Use the serving pad for this patron.";

        static RecipeDefinition GinTutorialRecipe()
        {
            var recipe = new RecipeDefinition
            {
                Id = GinTutorialId, DisplayName = "Shaken gin and rum", IdealFillRatio = .9f
            };
            recipe.Ingredients.Add("gin", .5f);
            recipe.Ingredients.Add("rum", .5f);
            recipe.ProcessingTags.Add("shaken");
            recipe.Garnishes.Add(TutorialSlice);
            return recipe;
        }

        public void SetRecipe(RecipeDefinition recipe)
        {
            if (recipe == null) throw new ArgumentNullException(nameof(recipe));
            if (IsRegularRecipe(recipe))
            {
                regularRecipeCursor = recipe.Id;
                deferredSpeciesRecipes.Clear();
            }
            ActivateRecipe(recipe);
        }

        public bool SetDifficulty(RecipeDifficulty difficulty)
        {
            if (!RecipeCatalog.IsDifficulty(difficulty)) return false;
            Difficulty = difficulty;
            return true;
        }

        void ActivateRecipe(RecipeDefinition recipe) => RestoreTicket(NewTicket(recipe));

        static Ticket NewTicket(RecipeDefinition recipe) => new Ticket(recipe, false, false, null,
            recipe.Id == GinTutorialId ? TutorialInstructions : OrderInstructions);

        internal bool TryCreatePatronTicket(string species, out Ticket ticket, bool fishingReward = false)
        {
            ticket = default;
            if (IsPractice || (IsGinTutorial && !CurrentOrderComplete)) return false;
            RecipeDefinition recipe = fishingReward ? RecipeCatalog.Get(RecipeCatalog.FishingRewardId)
                : TakeNextRecipe(species, regularRecipeCursor);
            if (recipe == null) return false;
            ticket = NewTicket(recipe);
            return true;
        }

        public Snapshot CaptureSnapshot() => CurrentRecipe == null || IsPractice ? null : CaptureSnapshot(displayedTicket);

        internal Snapshot CaptureShiftSnapshot()
        {
            if (!hasDisplayedTicket || IsPractice) return null;
            if (CurrentRecipe != null) return CaptureSnapshot(displayedTicket);

            // The lineup is saved separately. Keep a regular recipe ID for legacy shift readers.
            var fallback = RecipeCatalog.Get(regularRecipeCursor) ?? RecipeCatalog.All[0];
            return CaptureSnapshot(NewTicket(fallback));
        }

        Snapshot CaptureSnapshot(Ticket ticket) => new Snapshot
        {
            recipeId = ticket.Recipe.Id,
            completed = ticket.Complete,
            hasLastResult = ticket.Result != null,
            servedCount = ServedCount,
            cash = Cash,
            difficulty = Difficulty,
            feedback = ticket.Feedback,
            regularRecipeCursor = regularRecipeCursor,
            deferredSpeciesRecipeIds = deferredSpeciesRecipes.ConvertAll(recipe => recipe.Id).ToArray(),
            lastResult = CaptureResult(ticket.Result)
        };

        public bool TryRestoreSnapshot(Snapshot snapshot)
        {
            var recipe = FindSnapshotRecipe(snapshot?.recipeId);
            if (recipe == null) return false;

            // Older checkpoints omit this value and keep the caller's configured difficulty.
            SetDifficulty(snapshot.difficulty);

            var cursorRecipe = FindSnapshotRecipe(snapshot.regularRecipeCursor);
            regularRecipeCursor = IsRegularRecipe(cursorRecipe) ? cursorRecipe.Id : IsRegularRecipe(recipe) ? recipe.Id : null;
            deferredSpeciesRecipes.Clear();
            if (snapshot.deferredSpeciesRecipeIds != null)
                foreach (string id in snapshot.deferredSpeciesRecipeIds)
                {
                    var waiting = FindSnapshotRecipe(id);
                    if (IsRegularRecipe(waiting) && waiting != recipe && waiting.AllowedSpecies.Count > 0 &&
                        !deferredSpeciesRecipes.Contains(waiting)) deferredSpeciesRecipes.Add(waiting);
                }

            Cash = Math.Max(0, snapshot.cash);
            ServedCount = Math.Max(0, snapshot.servedCount);
            HasRestoredSnapshot = true;
            RestoreTicket(RestoreSavedTicket(recipe, snapshot.completed, snapshot.feedback,
                snapshot.hasLastResult ? snapshot.lastResult : null));
            return true;
        }

        internal static TicketSnapshot CapturePatronTicket(Ticket ticket) => ticket.Recipe == null || ticket.Recipe.Id == GinTutorialId || ticket.Practice ? null : new TicketSnapshot
        {
            recipeId = ticket.Recipe.Id,
            completed = ticket.Complete,
            feedback = ticket.Feedback,
            lastResult = CaptureResult(ticket.Result)
        };

        internal static bool TryRestorePatronTicket(TicketSnapshot snapshot, out Ticket ticket)
        {
            ticket = default;
            var recipe = FindSnapshotRecipe(snapshot?.recipeId);
            if (recipe == null || recipe.Id == GinTutorialId) return false;
            ticket = RestoreSavedTicket(recipe, snapshot.completed, snapshot.feedback, snapshot.lastResult);
            return true;
        }

        static Ticket RestoreSavedTicket(RecipeDefinition recipe, bool completed, string feedback, ResultSnapshot result)
        {
            string note = ReadText(feedback, 160);
            if (string.IsNullOrEmpty(note))
                note = completed ? "Served." : recipe.Id == GinTutorialId ? TutorialInstructions : OrderInstructions;
            return new Ticket(recipe, completed, false, RestoreResult(result, completed), note);
        }

        static ResultSnapshot CaptureResult(ScoreResult result) => result == null ? null : new ResultSnapshot
        {
            score = result.Score,
            summary = result.Summary,
            ingredientDeduction = result.IngredientDeduction,
            glassDeduction = result.GlassDeduction,
            processingDeduction = result.ProcessingDeduction,
            finishDeduction = result.FinishDeduction,
            fillFactor = result.FillFactor,
            overflowDeduction = result.OverflowDeduction
        };

        static RecipeDefinition FindSnapshotRecipe(string recipeId)
        {
            string id = DomainMath.CleanId(recipeId);
            if (id == GinTutorialId) return GinTutorialRecipe();
            var recipe = RecipeCatalog.Get(id);
            return recipe?.Id == id ? recipe : null;
        }

        static bool IsRegularRecipe(RecipeDefinition recipe) => recipe != null && recipe.Id != GinTutorialId &&
            recipe.Id != RecipeCatalog.FishingRewardId;

        static ScoreResult RestoreResult(ResultSnapshot snapshot, bool completed)
        {
            if (snapshot == null || !DomainMath.IsFinite(snapshot.score) || snapshot.score < 0f || snapshot.score > 1f ||
                (snapshot.score >= DrinkScorer.SatisfactoryThreshold) != completed) return null;
            return new ScoreResult(snapshot.score, ReadText(snapshot.summary, 240),
                ReadDeduction(snapshot.ingredientDeduction), ReadDeduction(snapshot.glassDeduction),
                ReadDeduction(snapshot.processingDeduction), ReadDeduction(snapshot.finishDeduction),
                DomainMath.IsFinite(snapshot.fillFactor) ? Mathf.Clamp01(snapshot.fillFactor) : 0f,
                ReadDeduction(snapshot.overflowDeduction));
        }

        static float ReadDeduction(float value) => DomainMath.IsFinite(value) ? Mathf.Clamp(value, 0f, 100f) : 0f;

        static string ReadText(string text, int limit)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            string bounded = text.Length <= limit ? text : text.Substring(0, limit);
            return bounded.Replace('<', '(').Replace('>', ')');
        }

        internal Ticket CaptureTicket() => displayedTicket;

        internal void RestoreTicket(Ticket ticket)
        {
            DisplayPatronTicket(ticket);
            OrderChanged?.Invoke();
        }

        internal void DisplayPatronTicket(Ticket? ticket)
        {
            displayedTicket = ticket.GetValueOrDefault();
            hasDisplayedTicket = true;
            RefreshDisplay();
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
            if (!TryServeTicket(vessel, displayedTicket, out var updated, out var result)) return false;
            DisplayPatronTicket(updated);
            OrderServed?.Invoke(result);
            return result.IsSatisfactory;
        }

        internal bool TryServePatronTicket(DrinkVessel vessel, Ticket ticket, out Ticket updated, out ScoreResult result)
        {
            updated = ticket;
            result = null;
            if (IsPractice || (IsGinTutorial && !CurrentOrderComplete) || ticket.Practice || ticket.Recipe?.Id == GinTutorialId)
                return false;
            if (!TryServeTicket(vessel, ticket, out updated, out result)) return false;
            RefreshDisplay();
            OrderServed?.Invoke(result);
            return true;
        }

        bool TryServeTicket(DrinkVessel vessel, Ticket ticket, out Ticket updated, out ScoreResult result)
        {
            updated = ticket;
            result = null;
            if (!vessel || vessel.IsShaker || !vessel.IsLiquidAvailable || vessel.Grab.IsHeld || vessel.Mix.TotalMl <= .1f ||
                ticket.Recipe == null || ticket.Complete) return false;
            var mix = vessel.Mix;
            var recipe = ticket.Recipe;
            result = DrinkScorer.Score(mix, recipe);
            string correction = recipe.Id == GinTutorialId ? MissingTutorialPreparation(mix) : null;
            if (correction != null && result.IsSatisfactory)
            {
                // Regular tickets can pass with a missing finish. Shark waits for both tutorial actions.
                result = new ScoreResult(DrinkScorer.SatisfactoryThreshold - .01f, correction, result.IngredientDeduction,
                    result.GlassDeduction, result.ProcessingDeduction, result.FinishDeduction, result.FillFactor, result.OverflowDeduction);
            }
            correction ??= result.Score < .95f ? Correction(result, mix, recipe) : null;
            string note;
            if (result.IsSatisfactory)
            {
                if (ticket.Practice) note = $"Practice served! {result.Score * 100f:0}/100";
                else
                {
                    if (ServedCount < int.MaxValue) ServedCount++;
                    int payout = 10 + Mathf.RoundToInt(5f * result.Score);
                    Cash += Math.Min(int.MaxValue - Cash, payout);
                    note = $"Served! {result.Score * 100f:0}/100  +${payout}";
                }
                if (correction != null) note += "\n" + correction;
                vessel.ClearDrink();
                vessel.Grab.ResetHome();
            }
            else note = $"Score {result.Score * 100f:0}/100\n{correction}";
            updated = new Ticket(recipe, result.IsSatisfactory, ticket.Practice, result, note);
            return true;
        }

        static string MissingTutorialPreparation(DrinkMix mix)
        {
            if (!mix.ProcessingTags.Contains("shaken")) return "Shake the drink and pour it into a glass.";
            return mix.Garnishes.Contains(TutorialSlice) ? null : "Cut a lemon slice and place it on the shaken drink.";
        }

        public void RefreshDisplay()
        {
            if (!Display && !PreparationDisplay) return;
            if (CurrentRecipe == null)
            {
                if (Display) Display.text = $"No open ticket\nServed: {ServedCount}  Cash: ${Cash}";
                if (PreparationDisplay) PreparationDisplay.text = "No open ticket";
                return;
            }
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
            if (PreparationDisplay) PreparationDisplay.text = WrapForBoard(text.ToString(), 36);
            if (!Display) return;
            text.Append("\n\n").Append(displayedTicket.Feedback).Append("\nServed: ").Append(ServedCount).Append("  Cash: $").Append(Cash);
            Display.text = WrapForBoard(text.ToString(), 38);
        }

        static string Correction(ScoreResult result, DrinkMix drink, RecipeDefinition recipe)
        {
            float beforeFill = Mathf.Clamp01(1f - result.IngredientDeduction - result.GlassDeduction -
                result.ProcessingDeduction - result.FinishDeduction);
            float fillDeduction = beforeFill * (1f - result.FillFactor);
            float largest = Mathf.Max(result.IngredientDeduction, result.GlassDeduction, result.ProcessingDeduction,
                result.FinishDeduction, result.OverflowDeduction, fillDeduction);
            if (largest <= .01f) return "Check the ticket and try again.";
            if (result.ProcessingDeduction >= largest)
                return recipe.ProcessingTags.Contains("shaken") && !drink.ProcessingTags.Contains("shaken")
                    ? "Finish the shaker round." : "Complete the ticket's preparation.";
            if (result.IngredientDeduction >= largest) return "Check the ingredients and ratios.";
            if (result.GlassDeduction >= largest) return "Check the glass on the ticket.";
            if (result.FinishDeduction >= largest)
            {
                if (recipe.IcePreference == IcePreference.Required && !drink.HasIce) return "Remember the ice.";
                if (recipe.IcePreference == IcePreference.Forbidden && drink.HasIce) return "Leave out the ice.";
                return "Check the garnish count.";
            }
            return result.OverflowDeduction >= largest ? "Stop pouring at the fill mark." : "Pour to the fill shown above.";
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
            if (IsGinTutorial && !CurrentOrderComplete) return;
            var recipe = TakeNextRecipe(species, species != null ? regularRecipeCursor : CurrentRecipe?.Id);
            if (recipe != null) ActivateRecipe(recipe);
        }

        RecipeDefinition TakeNextRecipe(string species, string previous)
        {
            if (species != null)
            {
                int waiting = deferredSpeciesRecipes.FindIndex(recipe => RecipeCatalog.Includes(recipe, Difficulty) && CanOrder(recipe, species));
                if (waiting >= 0)
                {
                    var recipe = deferredSpeciesRecipes[waiting];
                    deferredSpeciesRecipes.RemoveAt(waiting);
                    return recipe;
                }
            }

            int currentIndex = -1;
            for (int i = 0; i < RecipeCatalog.All.Count; i++)
                if (RecipeCatalog.All[i].Id == previous) { currentIndex = i; break; }
            for (int offset = 1; offset <= RecipeCatalog.All.Count; offset++)
            {
                var recipe = RecipeCatalog.All[(currentIndex + offset) % RecipeCatalog.All.Count];
                if (recipe.Id == RecipeCatalog.FishingRewardId || !RecipeCatalog.Includes(recipe, Difficulty)) continue;
                if (species != null && !CanOrder(recipe, species))
                {
                    if (!deferredSpeciesRecipes.Contains(recipe)) deferredSpeciesRecipes.Add(recipe);
                    continue;
                }

                regularRecipeCursor = recipe.Id;
                deferredSpeciesRecipes.Remove(recipe);
                return recipe;
            }
            return null;
        }

        static bool CanOrder(RecipeDefinition recipe, string species) => recipe.AllowedSpecies.Count == 0
            || recipe.AllowedSpecies.Exists(value => string.Equals(value, species, StringComparison.OrdinalIgnoreCase));
    }
}
