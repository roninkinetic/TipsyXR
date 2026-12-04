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
            Button(page, "PREV", new Vector3(-.287f, -.241f, -.021f), () => PageRecipe(-1), .127f, .062f);
            Button(page, "NEXT", new Vector3(-.142f, -.241f, -.021f), () => PageRecipe(1), .127f, .062f);
            Button(page, "THIS ORDER", new Vector3(.046f, -.241f, -.021f), OpenOrderRecipe, .205f, .062f);
            Button(page, "CLOSE", new Vector3(.274f, -.241f, -.021f), ToggleRecipeBook, .172f, .062f);
            recipeCard = page.gameObject;
            recipeCard.SetActive(false);
        }

        void ToggleRecipeBook()
        {
            bool open = !recipeCard.activeSelf;
            if (open)
            {
                CancelActivity();
                guide.SetActive(false);
                finishDrawer.SetActive(false);
                activityMenu.SetActive(false);
                audioCard.SetActive(false);
                OpenOrderRecipe();
            }
            recipeCard.SetActive(open);
            RefreshPatronCard();
        }

        void OpenOrderRecipe()
        {
            var order = Orders.CurrentRecipe;
            recipePageIndex = -1;
            for (int i = 0; i < RecipeCatalog.All.Count; i++)
                if (RecipeCatalog.All[i].Id == order.Id) { recipePageIndex = i; break; }

            DrawRecipe(order);
        }

        void PageRecipe(int step)
        {
            int count = RecipeCatalog.All.Count;
            recipePageIndex = recipePageIndex < 0 ? (step > 0 ? 0 : count - 1)
                : (recipePageIndex + step + count) % count;
            DrawRecipe(RecipeCatalog.All[recipePageIndex]);
        }

        void DrawRecipe(RecipeDefinition recipe)
        {
            recipeTitle.text = recipe.DisplayName;
            bool activeOrder = Orders.CurrentRecipe.Id == recipe.Id;
            recipePage.text = recipePageIndex < 0 ? "TUTORIAL ORDER"
                : $"{(activeOrder ? "ACTIVE ORDER  /  " : "")}{recipePageIndex + 1} OF {RecipeCatalog.All.Count}";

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
