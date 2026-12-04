using System;
using System.Collections.Generic;

namespace TipsyXR.Domain
{
    public enum IcePreference { DontCare, Required, Forbidden }
    public enum RecipeDifficulty { Easy = 1, Medium, Hard }

    /// <summary>Recipe ratios and serving requirements; independent of scene objects and XR input.</summary>
    public sealed class RecipeDefinition
    {
        public string Id { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public RecipeDifficulty MinimumDifficulty { get; internal set; } = RecipeDifficulty.Easy;
        public Dictionary<string, float> Ingredients { get; } = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        public List<string> Garnishes { get; } = new List<string>();
        public HashSet<string> ProcessingTags { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> AcceptedGarnishes { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public string RequiredGlass { get; set; } = string.Empty;
        public IcePreference IcePreference { get; set; } = IcePreference.DontCare;
        public float IdealFillRatio { get; set; } = 0.9f;
        public float UnderfillExponent { get; set; } = 3f;
        public float ProportionTolerance { get; set; } = 0.12f;
        public float PenaltyScale { get; set; } = 1f;
        public bool RequireIngredientMatch { get; set; } = true;
        public List<string> AllowedSpecies { get; } = new List<string>();
    }
}
