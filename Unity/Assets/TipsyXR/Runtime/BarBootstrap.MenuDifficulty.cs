using TipsyXR.Domain;
using TipsyXR.Gameplay;
using TipsyXR.UI;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        const string MenuDifficultyPreference = "TipsyXR.Menu.Selection";

        enum MenuSelection { Adaptive, Easy, Medium, Hard }

        static readonly MenuSelection[] MenuChoices =
            { MenuSelection.Adaptive, MenuSelection.Easy, MenuSelection.Medium, MenuSelection.Hard };
        readonly WorldButton[] menuChoiceButtons = new WorldButton[MenuChoices.Length];

        MenuSelection menuSelection;
        GameObject menuCard;
        TextMesh menuStatus, menuExplanation;

        void ReadMenuSelection()
        {
            int saved = PlayerPrefs.GetInt(MenuDifficultyPreference, (int)MenuSelection.Adaptive);
            menuSelection = saved >= (int)MenuSelection.Adaptive && saved <= (int)MenuSelection.Hard
                ? (MenuSelection)saved : MenuSelection.Adaptive;
        }

        void BuildMenuDifficulty(Transform root)
        {
            var paper = Child("Menu difficulty", root);
            paper.localPosition = new Vector3(-.42f, 1.60f, 1.08f);
            paper.localRotation = Quaternion.Euler(0, 13f, 0);
            Card(paper, "Menu difficulty paper", new Vector2(.61f, .46f), cream);
            Text("Menu heading", paper, new Vector3(0, .187f, -.019f), "MENU DIFFICULTY", .050f, Ink);
            menuStatus = Text("Current menu", paper, new Vector3(0, .130f, -.019f), "", .036f, Ink);
            menuExplanation = Text("How the menu changes", paper, new Vector3(0, .078f, -.019f), "", .032f, Ink);

            for (int i = 0; i < MenuChoices.Length; i++)
            {
                MenuSelection choice = MenuChoices[i];
                float x = i % 2 == 0 ? -.135f : .135f;
                float y = i < 2 ? .006f : -.062f;
                var button = Button(paper, MenuChoiceLabel(choice), new Vector3(x, y, -.021f),
                    () => SelectMenu(choice), .244f, .057f);
                menuChoiceButtons[i] = button;
            }
            Button(paper, "RECIPES", new Vector3(-.172f, -.155f, -.021f), ToggleRecipeBook, .175f, .055f);
            Button(paper, "AUDIO", new Vector3(0, -.155f, -.021f), ToggleAudioSettings, .142f, .055f);
            Button(paper, "CLOSE", new Vector3(.172f, -.155f, -.021f), ToggleMenuDifficulty, .150f, .055f);
            AddMenuInputHint(paper, -.205f, movable: true);
            menuCard = paper.gameObject;
            RefreshMenuDifficulty();
            menuCard.SetActive(false);
        }

        void ToggleMenuDifficulty()
        {
            if (TryToggleGameMenuPage(menuCard)) return;
            bool open = !menuCard.activeSelf;
            if (open)
            {
                CancelActivity();
                activityMenu.SetActive(false);
                finishDrawer.SetActive(false);
                guide.SetActive(false);
                recipeCard.SetActive(false);
                audioCard.SetActive(false);
                RefreshMenuDifficulty();
            }
            menuCard.SetActive(open);
            RefreshPatronCard();
        }

        void SelectMenu(MenuSelection selection)
        {
            if (menuSelection == selection) return;
            menuSelection = selection;
            if (!ApplyMenuDifficulty()) RefreshMenuDifficulty();
            PlayerPrefs.SetInt(MenuDifficultyPreference, (int)selection);
            PlayerPrefs.Save();
            SaveCheckpoint();
        }

        bool ApplyMenuDifficulty()
        {
            var difficulty = menuSelection == MenuSelection.Adaptive ? pacing.Level switch
            {
                PaceLevel.Relaxed => RecipeDifficulty.Easy,
                PaceLevel.Busy => RecipeDifficulty.Hard,
                _ => RecipeDifficulty.Medium
            } : FixedDifficulty(menuSelection);

            if (Orders.Difficulty == difficulty) return false;
            Orders.SetDifficulty(difficulty);
            if (menuCard && menuCard.activeSelf) RefreshMenuDifficulty();
            if (recipeCard && recipeCard.activeSelf) OpenOrderRecipe();
            return true;
        }

        void RefreshMenuDifficulty()
        {
            string current = DifficultyLabel(Orders.Difficulty);
            string status = menuSelection == MenuSelection.Adaptive ? $"ADAPTIVE  /  {current}" : current;
            menuStatus.text = $"{status}  /  {RecipeCatalog.ForDifficulty(Orders.Difficulty).Count} RECIPES";
            menuExplanation.text = menuSelection == MenuSelection.Adaptive
                ? "Service pace selects the menu.\nChanges apply to the next order."
                : "A fixed recipe list.\nChanges apply to the next order.";
            for (int i = 0; i < MenuChoices.Length; i++)
            {
                MenuSelection choice = MenuChoices[i];
                menuChoiceButtons[i].SetLabel((choice == menuSelection ? "> " : "") + MenuChoiceLabel(choice));
            }
        }

        static string MenuChoiceLabel(MenuSelection choice)
        {
            if (choice == MenuSelection.Adaptive) return "ADAPTIVE";
            var difficulty = FixedDifficulty(choice);
            return $"{DifficultyLabel(difficulty)}  /  {RecipeCatalog.ForDifficulty(difficulty).Count}";
        }

        static RecipeDifficulty FixedDifficulty(MenuSelection choice) => choice switch
        {
            MenuSelection.Easy => RecipeDifficulty.Easy,
            MenuSelection.Hard => RecipeDifficulty.Hard,
            _ => RecipeDifficulty.Medium
        };

        static string DifficultyLabel(RecipeDifficulty difficulty) => difficulty switch
        {
            RecipeDifficulty.Easy => "EASY",
            RecipeDifficulty.Hard => "HARD",
            _ => "MEDIUM"
        };
    }
}
