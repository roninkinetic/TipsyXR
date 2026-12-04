using System.Collections.Generic;
using System.Text;
using TipsyXR.Domain;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        const int RecipeRows = 7;
        readonly Dictionary<string, SpriteRenderer> recipeBottleArt = new();
        readonly TextMesh[] recipeAmounts = new TextMesh[RecipeRows];
        GameObject recipeCard;
        TextMesh recipeTitle, recipePage, recipePreparation;
        int recipePageIndex;

        void BuildRecipeBook(Transform root)
        {
            var page = Child("Recipe book", root);
            page.localPosition = new Vector3(-.37f, 1.62f, 1.09f);
            page.localRotation = Quaternion.Euler(0, 9f, 0);
            Card(page, "Recipe sheet", new Vector2(.85f, .62f), cream);
            recipeTitle = Text("Recipe title", page, new Vector3(0, .255f, -.017f), "", .062f, Ink);
            recipePage = Text("Recipe position", page, new Vector3(0, .201f, -.017f), "", .033f, Ink);
            Shape("Recipe header rule", PrimitiveType.Cube, page, new Vector3(0, .168f, -.012f), new Vector3(.72f, .003f, .002f), paperEdge, false);
            Shape("Recipe column divider", PrimitiveType.Cube, page, new Vector3(0, -.018f, -.012f), new Vector3(.003f, .278f, .002f), paperEdge, false);
            Text("Pour heading", page, new Vector3(-.197f, .131f, -.017f), "POUR", .043f, Ink);
            Text("Prep heading", page, new Vector3(.193f, .131f, -.017f), "PREP & FINISH", .043f, Ink);

            for (int row = 0; row < RecipeRows; row++)
                recipeAmounts[row] = Text($"Ingredient line {row + 1}", page,
                    new Vector3(-.309f, .092f - .039f * row, -.017f), "", .038f, Ink, TextAnchor.UpperLeft);

            foreach (var bottle in shelfBottles)
            {
                string ingredient = bottle.IngredientId;
                var art = PixelArt(page, ingredient + " recipe icon", Art + "Bottles/" + ingredient,
                    Vector3.zero, .030f, .034f);
                if (art)
                {
                    art.gameObject.SetActive(false);
                    recipeBottleArt.Add(ingredient, art);
                }
            }

            recipePreparation = Text("Preparation requirements", page, new Vector3(.040f, .092f, -.017f), "",
                .037f, Ink, TextAnchor.UpperLeft);
            Button(page, "PREV", new Vector3(-.290f, -.241f, -.021f), () => PageRecipe(-1), .118f, .062f);
            Button(page, "NEXT", new Vector3(-.154f, -.241f, -.021f), () => PageRecipe(1), .118f, .062f);
            Button(page, "THIS ORDER", new Vector3(.022f, -.241f, -.021f), OpenOrderRecipe, .198f, .062f);
            Button(page, "MENU", new Vector3(.194f, -.241f, -.021f), ToggleMenuDifficulty, .112f, .062f);
            Button(page, "CLOSE", new Vector3(.326f, -.241f, -.021f), ToggleRecipeBook, .130f, .062f);
            AddMenuInputHint(page, -.291f, movable: true);
            recipeCard = page.gameObject;
            recipeCard.SetActive(false);
        }

        void ToggleRecipeBook()
        {
            if (TryToggleGameMenuPage(recipeCard)) return;
            bool open = !recipeCard.activeSelf;
            if (open)
            {
                CancelActivity();
                guide.SetActive(false);
                finishDrawer.SetActive(false);
                activityMenu.SetActive(false);
                audioCard.SetActive(false);
                menuCard.SetActive(false);
                OpenOrderRecipe();
            }
            recipeCard.SetActive(open);
            RefreshPatronCard();
        }

        void OpenOrderRecipe()
        {
            var order = Orders.CurrentRecipe;
            var recipes = RecipeCatalog.ForDifficulty(Orders.Difficulty);
            if (order == null)
            {
                recipePageIndex = 0;
                DrawRecipe(recipes[0]);
                return;
            }
            recipePageIndex = -1;
            for (int i = 0; i < recipes.Count; i++)
                if (recipes[i].Id == order.Id) { recipePageIndex = i; break; }

            DrawRecipe(order);
        }

        void PageRecipe(int step)
        {
            var recipes = RecipeCatalog.ForDifficulty(Orders.Difficulty);
            int count = recipes.Count;
            recipePageIndex = recipePageIndex < 0 ? (step > 0 ? 0 : count - 1)
                : (recipePageIndex + step + count) % count;
            DrawRecipe(recipes[recipePageIndex]);
        }

        void DrawRecipe(RecipeDefinition recipe)
        {
            recipeTitle.text = recipe.DisplayName;
            bool activeOrder = Orders.CurrentRecipe?.Id == recipe.Id;
            string label = DifficultyLabel(Orders.Difficulty);
            recipePage.text = recipePageIndex < 0
                ? Orders.IsGinTutorial ? "TUTORIAL ORDER" : $"ACTIVE ORDER  /  OFF THE {label} MENU"
                : $"{(activeOrder ? "ACTIVE ORDER  /  " : "")}{label}  /  {recipePageIndex + 1} OF {RecipeCatalog.ForDifficulty(Orders.Difficulty).Count}";

            foreach (var art in recipeBottleArt.Values) art.gameObject.SetActive(false);
            foreach (var line in recipeAmounts) line.text = "";
            float total = 0f;
            foreach (var ingredient in recipe.Ingredients) total += ingredient.Value;
            int row = 0;
            foreach (var ingredient in recipe.Ingredients)
            {
                if (row == RecipeRows) break;
                recipeAmounts[row].text = $"{ingredient.Key.ToUpperInvariant()}   {ingredient.Value / total * 100f:0.#}%";
                if (recipeBottleArt.TryGetValue(ingredient.Key, out var art))
                {
                    art.transform.localPosition = new Vector3(-.345f, .079f - .039f * row, -.020f);
                    art.gameObject.SetActive(true);
                }
                row++;
            }

            var prep = new StringBuilder();
            prep.Append(recipe.ProcessingTags.Contains("shaken") ? "SHAKEN" : "MIXED");
            prep.Append("\nFill ").Append((recipe.IdealFillRatio * 100f).ToString("0")).Append('%');
            if (recipe.IcePreference == IcePreference.Required) prep.Append("\nAdd ice");
            if (recipe.IcePreference == IcePreference.Forbidden) prep.Append("\nSkip ice");
            foreach (string tag in recipe.ProcessingTags)
                if (tag != "shaken") prep.Append("\n").Append(tag.Replace('_', ' '));
            var garnishes = new Dictionary<string, int>();
            foreach (string garnish in recipe.Garnishes)
            {
                garnishes.TryGetValue(garnish, out int amount);
                garnishes[garnish] = amount + 1;
            }
            foreach (var garnish in garnishes)
                prep.Append("\n").Append(garnish.Value).Append(" x ").Append(garnish.Key.Replace('_', ' '));
            recipePreparation.text = Wrap(prep.ToString(), 24);
        }
    }
}
