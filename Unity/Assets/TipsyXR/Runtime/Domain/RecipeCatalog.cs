using System;
using System.Collections.Generic;

namespace TipsyXR.Domain
{
    public static class RecipeCatalog
    {
        // Ported verbatim in content/order from Player/Drink/drink_definitions.gd
        // at upstream c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc. Ratios are normalized by the scorer.
        private static readonly IReadOnlyList<RecipeDefinition> Recipes = Build().AsReadOnly();
        public static IReadOnlyList<RecipeDefinition> All => Recipes;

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
                Recipe("gum", "Gum", new[] { "gin", "rum" }, shaken: true),
                Recipe("luigi_weggy", "Luigi Weggy", new[] { "blood", "spirit", "gin" }),
                Recipe("golden_shot", "Golden Shot", new[] { "tequila", "whiskey" }),
                Recipe("silver_bullet", "Silver Bullet", new[] { "vodka", "whiskey" }),
                Recipe("brownie", "Brownie", new[] { "beer", "rum" }, shaken: true),
                Recipe("exorcist", "Exorcist", new[] { "spirit", "vodka" }),
                Recipe("benny_drown", "Benny Drown", new[] { "blood", "gin" }, species: "vampire"),
                Recipe("charlie_charlie", "Charlie Charlie", new[] { "blood", "spirit" }, shaken: true, species: "vampire"),
                Recipe("ginger", "Ginger", new[] { "beer", "gin" }),
                Recipe("the_old_man", "The Old Man", new[] { "whiskey", "spirit" }),
                Recipe("martini", "Martini", new[] { "gin", "vodka" }, shaken: true),
                Recipe("fish_oil", "\"Fish Oil\"", new[] { "tequila", "whiskey" }, garnishes: new[] { "olive" }),
                Recipe("the_king_slime", "The King Slime", new[] { "gin", "spirit", "beer", "vodka", "rum", "whiskey", "tequila" }),
                Recipe("the_king", "The King", new[] { "rum", "vodka", "tequila" }, shaken: true),
                Recipe("cherry_bomb", "Cherry Bomb", new[] { "spirit", "rum" }, shaken: true, garnishes: new[] { "cherry", "cherry" }),
                Recipe("the_queen", "The Queen", new[] { "gin", "whiskey", "tequila" }),
                Recipe("bishop", "Bishop", new[] { "spirit", "gin" }, shaken: true, ice: IcePreference.Required),
                Recipe("rook", "Rook", new[] { "spirit" }, garnishes: new[] { "lemon_half" }),
                Recipe("the_knight", "The knight", new[] { "beer", "vodka", "tequila" }, shaken: true, garnishes: new[] { "olive" }, ice: IcePreference.Required),
                Recipe("pawn", "Pawn", new[] { "gin" }, garnishes: new[] { "olive" }),
                Recipe("bloody_mary", "Bloody Mary", new[] { "blood", "vodka" }, shaken: true, garnishes: new[] { "olive" }),
                Recipe("gege", "GeGe", new[] { "beer", "gin" }, shaken: true),
                Recipe("pot_of_greed", "Pot of Greed", new[] { "gin", "spirit" }, shaken: true),
                Recipe("blue_baby", "Blue Baby", new[] { "spirit", "beer" }),
                Recipe("bingo", "BINGO", new[] { "rum", "whiskey", "gin", "vodka" }, shaken: true, ice: IcePreference.Required),
                Recipe("pirate_token", "Pirate Token", new[] { "rum", "tequila" }, shaken: true)
            };
        }

        private static RecipeDefinition Recipe(string id, string name, string[] ingredients, bool shaken = false,
            string[] garnishes = null, IcePreference ice = IcePreference.DontCare, string species = null)
        {
            var recipe = new RecipeDefinition { Id = id, DisplayName = name, IcePreference = ice };
            foreach (string ingredient in ingredients) recipe.Ingredients.Add(ingredient, 1f / ingredients.Length);
            if (shaken) recipe.ProcessingTags.Add("shaken");
            if (garnishes != null) recipe.Garnishes.AddRange(garnishes);
            if (species != null) recipe.AllowedSpecies.Add(species);
            return recipe;
        }
    }
}
