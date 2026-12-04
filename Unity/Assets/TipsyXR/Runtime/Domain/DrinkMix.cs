using System;
using System.Collections.Generic;

namespace TipsyXR.Domain
{
    /// <summary>Contents and cumulative spill history of one cup, expressed in millilitres.</summary>
    public sealed class DrinkMix
    {
        public float CapacityMl { get; }
        public string GlassType { get; set; } = string.Empty;
        public Dictionary<string, float> Ingredients { get; } = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        // A list preserves repeated garnishes, for example Cherry Bomb's two cherries.
        public List<string> Garnishes { get; } = new List<string>();
        public HashSet<string> ProcessingTags { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool HasIce { get; set; }
        public float OverflowMl { get; private set; }
        public float OverfillPercent => OverflowMl / CapacityMl * 100f;
        public float FillRatio => DomainMath.Clamp(TotalMl / CapacityMl, 0f, 1f);

        public float TotalMl
        {
            get
            {
                float total = 0f;
                foreach (float amount in Ingredients.Values)
                    if (DomainMath.IsFinite(amount) && amount > 0f) total += amount;
                return total;
            }
        }

        public DrinkMix(float capacityMl = 250f)
        {
            if (!DomainMath.IsFinite(capacityMl) || capacityMl <= 0f)
                throw new ArgumentOutOfRangeException(nameof(capacityMl), "Cup capacity must be positive and finite.");
            CapacityMl = capacityMl;
        }

        /// <returns>The volume retained in the cup; excess is recorded as cumulative overflow.</returns>
        public float AddLiquid(string ingredientId, float amountMl)
        {
            string id = DomainMath.CleanId(ingredientId);
            if (id.Length == 0 || !DomainMath.IsFinite(amountMl) || amountMl <= 0f) return 0f;
            float accepted = Math.Min(amountMl, Math.Max(0f, CapacityMl - TotalMl));
            OverflowMl += amountMl - accepted;
            if (accepted > 0f)
            {
                Ingredients.TryGetValue(id, out float existing);
                Ingredients[id] = existing + accepted;
            }
            return accepted;
        }

        public void AddProcessing(string tag)
        {
            string id = DomainMath.CleanId(tag);
            if (id.Length > 0) ProcessingTags.Add(id);
        }

        internal void RestoreOverflow(float amount) =>
            OverflowMl = DomainMath.IsFinite(amount) ? DomainMath.Clamp(amount, 0f, 10000f) : 0f;

        internal DrinkMix Copy()
        {
            var copy = new DrinkMix(CapacityMl);
            copy.CopyFrom(this);
            return copy;
        }

        internal void CopyFrom(DrinkMix source)
        {
            Clear();
            GlassType = source.GlassType;
            foreach (var ingredient in source.Ingredients) Ingredients.Add(ingredient.Key, ingredient.Value);
            Garnishes.AddRange(source.Garnishes);
            ProcessingTags.UnionWith(source.ProcessingTags);
            HasIce = source.HasIce;
            OverflowMl = source.OverflowMl;
        }

        /// <summary>Empty and wash the cup. Physical capacity and glass type remain unchanged.</summary>
        public void Clear()
        {
            Ingredients.Clear();
            Garnishes.Clear();
            ProcessingTags.Clear();
            HasIce = false;
            OverflowMl = 0f;
        }
    }

    internal static class DomainMath
    {
        internal static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        internal static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
        internal static string CleanId(string id) => (id ?? string.Empty).Trim().ToLowerInvariant();

        internal static Dictionary<string, float> Normalize(Dictionary<string, float> source)
        {
            var amounts = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            float total = 0f;
            foreach (var pair in source)
            {
                string id = CleanId(pair.Key);
                if (id.Length == 0 || !IsFinite(pair.Value) || pair.Value <= 0.001f) continue;
                amounts.TryGetValue(id, out float previous);
                amounts[id] = previous + pair.Value;
                total += pair.Value;
            }
            var result = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            if (total <= 0.001f) return result;
            foreach (var pair in amounts) result[pair.Key] = pair.Value / total;
            return result;
        }
    }
}
