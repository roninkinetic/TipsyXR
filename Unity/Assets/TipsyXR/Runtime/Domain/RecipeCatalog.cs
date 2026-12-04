using System;
using System.Collections.Generic;

namespace TipsyXR.Domain
{
    public static class RecipeCatalog
    {
        public const RecipeDifficulty DefaultDifficulty = RecipeDifficulty.Hard;
        public const string FishingRewardId = "fish_oil";

        // Ported verbatim in content/order from Player/Drink/drink_definitions.gd
        // at upstream c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc. Ratios are normalized by the scorer.
        private static readonly IReadOnlyList<RecipeDefinition> Recipes = Build().AsReadOnly();
        private static readonly IReadOnlyList<RecipeDefinition> EasyRecipes = BuildPool(RecipeDifficulty.Easy);
        private static readonly IReadOnlyList<RecipeDefinition> MediumRecipes = BuildPool(RecipeDifficulty.Medium);
        public static IReadOnlyList<RecipeDefinition> All => Recipes;

        public static bool IsDifficulty(RecipeDifficulty difficulty) => difficulty is RecipeDifficulty.Easy or
            RecipeDifficulty.Medium or RecipeDifficulty.Hard;

        public static IReadOnlyList<RecipeDefinition> ForDifficulty(RecipeDifficulty difficulty) => difficulty switch
        {
            RecipeDifficulty.Easy => EasyRecipes,
            RecipeDifficulty.Medium => MediumRecipes,
            _ => Recipes
        };

        public static bool Includes(RecipeDefinition recipe, RecipeDifficulty difficulty) => recipe != null &&
            (int)recipe.MinimumDifficulty <= (int)(IsDifficulty(difficulty) ? difficulty : DefaultDifficulty);

        private static IReadOnlyList<RecipeDefinition> BuildPool(RecipeDifficulty difficulty)
        {
            var pool = new List<RecipeDefinition>();
            foreach (var recipe in Recipes)
                if (Includes(recipe, difficulty)) pool.Add(recipe);
            return pool.AsReadOnly();
        }

        public static RecipeDefinition Get(string idOrName)
        {
            string key = DomainMath.CleanId(idOrName);
            if (key.Length == 0) return null;
            foreach (RecipeDefinition recipe in Recipes)
                if (string.Equals(recipe.Id, key, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(recipe.DisplayName, key, StringComparison.OrdinalIgnoreCase)) return recipe;
            return null;
        }

        private static List<RecipeDefinition> Build()
        {
            return new List<RecipeDefinition>
            {
                Recipe("gum", "Gum", new[] { "gin", "rum" }, shaken: true, difficulty: RecipeDifficulty.Easy),
                Recipe("luigi_weggy", "Luigi Weggy", new[] { "blood", "spirit", "gin" }, difficulty: RecipeDifficulty.Medium),
                Recipe("golden_shot", "Golden Shot", new[] { "tequila", "whiskey" }, difficulty: RecipeDifficulty.Easy),
                Recipe("silver_bullet", "Silver Bullet", new[] { "vodka", "whiskey" }, difficulty: RecipeDifficulty.Easy),
                Recipe("brownie", "Brownie", new[] { "beer", "rum" }, shaken: true, difficulty: RecipeDifficulty.Medium),
                Recipe("exorcist", "Exorcist", new[] { "spirit", "vodka" }, difficulty: RecipeDifficulty.Easy),
                Recipe("benny_drown", "Benny Drown", new[] { "blood", "gin" }, species: "vampire", difficulty: RecipeDifficulty.Medium),
                Recipe("charlie_charlie", "Charlie Charlie", new[] { "blood", "spirit" }, shaken: true, species: "vampire"),
                Recipe("ginger", "Ginger", new[] { "beer", "gin" }, difficulty: RecipeDifficulty.Easy),
                Recipe("the_old_man", "The Old Man", new[] { "whiskey", "spirit" }, difficulty: RecipeDifficulty.Easy),
                Recipe("martini", "Martini", new[] { "gin", "vodka" }, shaken: true, difficulty: RecipeDifficulty.Medium),
                Recipe(FishingRewardId, "\"Fish Oil\"", new[] { "tequila", "whiskey" }, garnishes: new[] { "olive" }, difficulty: RecipeDifficulty.Easy),
                Recipe("the_king_slime", "The King Slime", new[] { "gin", "spirit", "beer", "vodka", "rum", "whiskey", "tequila" }),
                Recipe("the_king", "The King", new[] { "rum", "vodka", "tequila" }, shaken: true),
                Recipe("cherry_bomb", "Cherry Bomb", new[] { "spirit", "rum" }, shaken: true, garnishes: new[] { "cherry", "cherry" }),
                Recipe("the_queen", "The Queen", new[] { "gin", "whiskey", "tequila" }, difficulty: RecipeDifficulty.Medium),
                Recipe("bishop", "Bishop", new[] { "spirit", "gin" }, shaken: true, ice: IcePreference.Required),
                Recipe("rook", "Rook", new[] { "spirit" }, garnishes: new[] { "lemon_half" }, difficulty: RecipeDifficulty.Medium),
                Recipe("the_knight", "The knight", new[] { "beer", "vodka", "tequila" }, shaken: true, garnishes: new[] { "olive" }, ice: IcePreference.Required),
                Recipe("pawn", "Pawn", new[] { "gin" }, garnishes: new[] { "olive" }, difficulty: RecipeDifficulty.Easy),
                Recipe("bloody_mary", "Bloody Mary", new[] { "blood", "vodka" }, shaken: true, garnishes: new[] { "olive" }),
                Recipe("gege", "GeGe", new[] { "beer", "gin" }, shaken: true, difficulty: RecipeDifficulty.Medium),
                Recipe("pot_of_greed", "Pot of Greed", new[] { "gin", "spirit" }, shaken: true, difficulty: RecipeDifficulty.Medium),
                Recipe("blue_baby", "Blue Baby", new[] { "spirit", "beer" }, difficulty: RecipeDifficulty.Easy),
                Recipe("bingo", "BINGO", new[] { "rum", "whiskey", "gin", "vodka" }, shaken: true, ice: IcePreference.Required),
                Recipe("pirate_token", "Pirate Token", new[] { "rum", "tequila" }, shaken: true, difficulty: RecipeDifficulty.Medium)
            };
        }

        private static RecipeDefinition Recipe(string id, string name, string[] ingredients, bool shaken = false,
            string[] garnishes = null, IcePreference ice = IcePreference.DontCare, string species = null,
            RecipeDifficulty difficulty = RecipeDifficulty.Hard)
        {
            var recipe = new RecipeDefinition { Id = id, DisplayName = name, IcePreference = ice, MinimumDifficulty = difficulty };
            foreach (string ingredient in ingredients) recipe.Ingredients.Add(ingredient, 1f / ingredients.Length);
            if (shaken) recipe.ProcessingTags.Add("shaken");
            if (garnishes != null) recipe.Garnishes.AddRange(garnishes);
            if (species != null) recipe.AllowedSpecies.Add(species);
            return recipe;
        }
    }
}
