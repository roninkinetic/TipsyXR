using System;
using System.Collections.Generic;
using System.Globalization;

namespace TipsyXR.Domain
{
    public sealed class ScoreResult
    {
        public float Score { get; }
        public bool IsSatisfactory => Score >= DrinkScorer.SatisfactoryThreshold;
        public string Summary { get; }
        public float IngredientDeduction { get; }
        public float GlassDeduction { get; }
        public float ProcessingDeduction { get; }
        public float FinishDeduction { get; }
        public float FillFactor { get; }
        public float OverflowDeduction { get; }

        internal ScoreResult(float score, string summary, float ingredients = 0f, float glass = 0f,
            float processing = 0f, float finish = 0f, float fillFactor = 1f, float overflow = 0f)
        {
            Score = DomainMath.Clamp(score, 0f, 1f);
            Summary = summary;
            IngredientDeduction = ingredients;
            GlassDeduction = glass;
            ProcessingDeduction = processing;
            FinishDeduction = finish;
            FillFactor = fillFactor;
            OverflowDeduction = overflow;
        }
    }

    public static class DrinkScorer
    {
        public const float SatisfactoryThreshold = 0.6f;

        // Base formulas ported from Player/Drink/drink_scorer.gd at upstream c2a7cf2.
        // Amounts are now ml, but ratios/spill percentages and deductions are unchanged.
        // Character/species scoring hooks remain outside this base scorer for the later NPC port.
        public static ScoreResult Score(DrinkMix served, RecipeDefinition wanted)
        {
            if (wanted == null) return new ScoreResult(0f, "No recipe selected.");
            if (served == null || served.TotalMl <= 0.001f) return new ScoreResult(0f, "The cup is empty.");
            Dictionary<string, float> have = DomainMath.Normalize(served.Ingredients);
            Dictionary<string, float> want = DomainMath.Normalize(wanted.Ingredients);
            if (have.Count == 0 || (wanted.RequireIngredientMatch && want.Count == 0))
                return new ScoreResult(0f, "No valid ingredients to score.");

            float scale = FiniteOrDefault(wanted.PenaltyScale, 1f, 0f);
            float tolerance = FiniteOrDefault(wanted.ProportionTolerance, 0.12f, 0f);
            float idealFill = FiniteOrDefault(wanted.IdealFillRatio, 0.9f, 0f);
            float underfillExponent = FiniteOrDefault(wanted.UnderfillExponent, 3f, 0f);
            float ingredientDeduction = 0f;
            int matched = 0;

            if (wanted.RequireIngredientMatch)
            {
                float count = Math.Max(1, want.Count);
                float missingPenalty = Math.Max(0.45f, 1f / count);
                foreach (var requested in want)
                {
                    if (have.TryGetValue(requested.Key, out float actual))
                    {
                        matched++;
                        float difference = Math.Abs(requested.Value - actual);
                        float penalty;
                        if (difference <= tolerance)
                            penalty = 0.25f * difference / Math.Max(tolerance, 0.0001f);
                        else
                        {
                            float excess = (difference - tolerance) / Math.Max(requested.Value * 0.65f, 0.25f);
                            penalty = 0.25f + 0.75f * DomainMath.Clamp(excess, 0f, 1f);
                        }
                        ingredientDeduction += penalty / count * scale;
                    }
                    else ingredientDeduction += missingPenalty * scale;
                }
                foreach (var actual in have)
                    if (!want.ContainsKey(actual.Key)) ingredientDeduction += (0.4f + 0.6f * actual.Value) * scale;
            }

            float baseScore = wanted.RequireIngredientMatch && matched == 0 ? 0f : 1f - ingredientDeduction;
            float glassDeduction = 0f;
            string wantedGlass = DomainMath.CleanId(wanted.RequiredGlass);
            string servedGlass = DomainMath.CleanId(served.GlassType);
            // Like upstream, an unspecified glass is not penalized.
            if (wantedGlass.Length > 0 && servedGlass.Length > 0 && wantedGlass != servedGlass)
                glassDeduction = 0.3f * scale;

            var processing = CleanSet(served.ProcessingTags);
            float processingDeduction = 0f;
            foreach (string tag in CleanSet(wanted.ProcessingTags))
                if (!processing.Contains(tag)) processingDeduction += 0.45f;
            // Upstream intentionally does not multiply the processing deduction by penalty_scale.

            Dictionary<string, int> wantedGarnishes = CountGarnishes(wanted.Garnishes);
            Dictionary<string, int> servedGarnishes = CountGarnishes(served.Garnishes);
            HashSet<string> acceptedGarnishes = CleanSet(wanted.AcceptedGarnishes);
            float garnishDeduction = 0f;
            foreach (var garnish in wantedGarnishes)
            {
                servedGarnishes.TryGetValue(garnish.Key, out int actual);
                garnishDeduction += Math.Max(0, garnish.Value - actual) * 0.15f;
            }
            foreach (var garnish in servedGarnishes)
            {
                wantedGarnishes.TryGetValue(garnish.Key, out int required);
                if (!acceptedGarnishes.Contains(garnish.Key))
                    garnishDeduction += Math.Max(0, garnish.Value - required) * 0.15f;
            }
            bool iceMismatch = (wanted.IcePreference == IcePreference.Required && !served.HasIce) ||
                               (wanted.IcePreference == IcePreference.Forbidden && served.HasIce);
            float finishDeduction = Math.Min((garnishDeduction + (iceMismatch ? 0.1f : 0f)) * scale, 0.35f);
            float preFillScore = DomainMath.Clamp(baseScore - glassDeduction - processingDeduction - finishDeduction, 0f, 1f);
            float fillFactor = 1f;
            if (idealFill > 0.0001f && served.FillRatio < idealFill)
                fillFactor = (float)Math.Pow(DomainMath.Clamp(served.FillRatio / idealFill, 0f, 1f), underfillExponent);
            float overflowDeduction = served.OverfillPercent * 0.012f * scale;
            float score = DomainMath.Clamp(preFillScore * fillFactor - overflowDeduction, 0f, 1f);

            string summary = string.Format(CultureInfo.InvariantCulture,
                "{0}: {1:0}% — {2}. Fill {3:0}%; ingredient −{4:0.##}, processing −{5:0.##}, finish −{6:0.##}, spill −{7:0.##}.",
                string.IsNullOrEmpty(wanted.DisplayName) ? wanted.Id : wanted.DisplayName, score * 100f,
                score >= SatisfactoryThreshold ? "satisfactory" : "needs improvement", served.FillRatio * 100f,
                ingredientDeduction, processingDeduction, finishDeduction, overflowDeduction);
            return new ScoreResult(score, summary, ingredientDeduction, glassDeduction,
                processingDeduction, finishDeduction, fillFactor, overflowDeduction);
        }

        private static float FiniteOrDefault(float value, float fallback, float minimum)
            => DomainMath.IsFinite(value) && value >= minimum ? value : fallback;

        internal static (string Message, bool RequiresCorrection) DescribeCorrections(DrinkMix served, RecipeDefinition wanted)
        {
            var corrections = new List<string>();
            var missing = new List<string>();
            var extra = new List<string>();
            Dictionary<string, float> have = DomainMath.Normalize(served.Ingredients);
            Dictionary<string, float> want = DomainMath.Normalize(wanted.Ingredients);
            if (wanted.RequireIngredientMatch)
            {
                foreach (string ingredient in want.Keys)
                    if (!have.ContainsKey(ingredient)) missing.Add(DrinkName(ingredient));
                foreach (string ingredient in have.Keys)
                    if (!want.ContainsKey(ingredient)) extra.Add(DrinkName(ingredient));
            }
            bool correctIngredients = missing.Count == 0 && extra.Count == 0;

            var wantedGarnishes = CountGarnishes(wanted.Garnishes);
            var servedGarnishes = CountGarnishes(served.Garnishes);
            var acceptedGarnishes = CleanSet(wanted.AcceptedGarnishes);
            foreach (var garnish in wantedGarnishes)
            {
                servedGarnishes.TryGetValue(garnish.Key, out int amount);
                if (amount < garnish.Value) missing.Add(GarnishCount(garnish.Key, garnish.Value - amount));
            }
            foreach (var garnish in servedGarnishes)
            {
                wantedGarnishes.TryGetValue(garnish.Key, out int amount);
                if (garnish.Value > amount && !acceptedGarnishes.Contains(garnish.Key))
                    extra.Add(GarnishCount(garnish.Key, garnish.Value - amount));
            }
            if (missing.Count > 0) corrections.Add($"Missing {string.Join(", ", missing)}.");
            if (extra.Count > 0) corrections.Add($"Extra {string.Join(", ", extra)}.");

            string glass = DomainMath.CleanId(wanted.RequiredGlass);
            if (glass.Length > 0 && glass != DomainMath.CleanId(served.GlassType))
                corrections.Add($"Use a {DrinkName(glass)} glass.");
            if (wanted.IcePreference == IcePreference.Required && !served.HasIce) corrections.Add("Remember the ice.");
            if (wanted.IcePreference == IcePreference.Forbidden && served.HasIce) corrections.Add("Extra ice. Serve without ice.");

            var wantedPreparation = CleanSet(wanted.ProcessingTags);
            var servedPreparation = CleanSet(served.ProcessingTags);
            foreach (string tag in wantedPreparation)
                if (!servedPreparation.Contains(tag))
                    corrections.Add(tag == "shaken" ? "Finish the shaker round." : $"Missing the {DrinkName(tag)} finish.");
            foreach (string tag in servedPreparation)
                if (!wantedPreparation.Contains(tag))
                    corrections.Add(tag == "shaken" ? "Serve this drink mixed." : $"Extra {DrinkName(tag)} finish.");

            bool requiresCorrection = corrections.Count > 0;
            if (wanted.RequireIngredientMatch && correctIngredients)
            {
                var ratios = new List<string>();
                foreach (var ingredient in want)
                    if (have.TryGetValue(ingredient.Key, out float actual) && Math.Abs(ingredient.Value - actual) >= .025f)
                        ratios.Add($"{DrinkName(ingredient.Key)} {Percent(actual)} (aim {Percent(ingredient.Value)})");
                if (ratios.Count > 0) corrections.Add($"Adjust {string.Join(", ", ratios)}.");
            }

            float idealFill = FiniteOrDefault(wanted.IdealFillRatio, .9f, 0f);
            if (served.OverflowMl > .1f) corrections.Add($"The glass overflowed. Pour to the {Percent(idealFill)} mark.");
            else if (served.FillRatio < idealFill - .02f)
                corrections.Add($"Fill is {Percent(served.FillRatio)}. Aim for {Percent(idealFill)}.");
            return (corrections.Count == 0 ? null : string.Join("\n", corrections), requiresCorrection);
        }

        private static string Percent(float ratio) => (ratio * 100f).ToString("0", CultureInfo.InvariantCulture) + "%";

        private static string DrinkName(string id) => id switch
        {
            "lemon_sliced" => "lemon slice",
            "lemon_half" => "lemon half",
            _ => id.Replace('_', ' ')
        };

        private static string GarnishCount(string id, int count)
        {
            string name = DrinkName(id);
            if (count != 1) name = name switch
            {
                "cherry" => "cherries",
                "lemon half" => "lemon halves",
                _ => name + "s"
            };
            return $"{count} {name}";
        }

        private static HashSet<string> CleanSet(IEnumerable<string> values)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string value in values)
            {
                string id = DomainMath.CleanId(value);
                if (id.Length > 0) result.Add(id);
            }
            return result;
        }

        private static Dictionary<string, int> CountGarnishes(IEnumerable<string> values)
        {
            var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string value in values)
            {
                string id = DomainMath.CleanId(value);
                if (id.Length == 0) continue;
                result.TryGetValue(id, out int previous);
                result[id] = previous + 1;
            }
            return result;
        }
    }
}
