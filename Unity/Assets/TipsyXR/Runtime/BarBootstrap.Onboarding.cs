using TipsyXR.Domain;
using TipsyXR.Gameplay;
using TipsyXR.Presentation;
using TipsyXR.UI;
using UnityEngine;
using UnityEngine.XR;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        PatronTutorial patronTutorial;
        GameObject patronCard, prepLessonCard, guide, finishDrawer;
        TextMesh patronHeading, patronBody, patronInputHint, prepHeading, prepLessonBody;
        WorldButton patronContinue, patronSkip;

        const string FirstRegularServeGuideKey = "TipsyXR.Tutorial.FirstRegularServe.v1";
        static readonly int ToolColorId = Shader.PropertyToID("_BaseColor");
        GameObject shakerGuideIcon;
        MeshRenderer shakerGuideModel;
        Material[] shakerGuideMaterials;
        PropGuidanceGlow draftGuideGlow;
        RecipeDefinition lastGuidedRecipe;
        DrinkMix previousShaker;
        DrinkVessel previousPracticeActiveGlass;
        string[] previousCutFruit;
        float[] previousBottleStock;
        bool firstRegularServeGuided, tutorialIngredientsVisible, ingredientGuideVisible, shakerGuideVisible;

        static bool ControllerMode => Application.isMobilePlatform || XRSettings.isDeviceActive
            || InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;

        void BuildOnboarding(Transform root)
        {
            var card = Child("Shark's first order lesson", root);
            card.localPosition = new Vector3(-.14f, 2.10f, 1.24f);
            card.localRotation = Quaternion.Euler(-7f, 5f, 0);
            Card(card, "First order paper", new Vector2(.59f, .37f), cream);
            patronCard = card.gameObject;
            patronHeading = Text("Lesson heading", card, new Vector3(0, .121f, -.016f), "", .050f, Ink);
            patronBody = Text("What Shark says", card, new Vector3(0, .031f, -.017f), "", .043f, Ink);
            patronTutorial = gameObject.AddComponent<PatronTutorial>();
            patronContinue = Button(card, "TAKE ORDER", new Vector3(-.090f, -.104f, -.02f), () => patronTutorial.Continue(), .31f, .059f);
            patronSkip = Button(card, "HIDE GUIDE", new Vector3(.163f, -.104f, -.02f), () => patronTutorial.Skip(), .180f, .059f);
            patronInputHint = AddMenuInputHint(card, -.157f);

            var prepCard = Child("Shark prep lesson", prepStation);
            prepCard.localPosition = new Vector3(-.43f, 2.055f, 1.02f);
            prepCard.localRotation = Quaternion.Euler(-7f, 12f, 0);
            Card(prepCard, "Prep lesson paper", new Vector2(.55f, .245f), cream);
            prepHeading = Text("Prep lesson heading", prepCard, new Vector3(0, .074f, -.017f), "", .038f, Ink);
            prepLessonBody = Text("Prep lesson body", prepCard, new Vector3(0, -.014f, -.019f), "", .033f, Ink);
            prepLessonCard = prepCard.gameObject;
            guide = BuildGuide(root);
            firstRegularServeGuided = PlayerPrefs.GetInt(FirstRegularServeGuideKey) != 0 || Orders.ServedCount > 1;
            Orders.OrderServed += OnGuidedOrderServed;
            patronTutorial.Changed += RefreshPatronCard;
            patronTutorial.PracticeEnding += RestorePracticeTools;
            patronTutorial.Configure(Orders, Glass, ginBottle, shelfBottles.Find(bottle => bottle.IngredientId == "rum"), ControllerMode);
            RefreshPatronCard();
        }

        void RefreshPatronCard()
        {
            bool showLesson = patronTutorial.Visible && !GameMenuIsOpen && !guide.activeSelf && !selectedActivity.HasValue
                && (!audioCard || !audioCard.activeSelf) && (!recipeCard || !recipeCard.activeSelf)
                && (!menuCard || !menuCard.activeSelf);
            patronCard.SetActive(showLesson);
            prepLessonCard.SetActive(showLesson && patronTutorial.Stage is not (PatronStage.Greeting or PatronStage.Complete));
            patronHeading.text = patronTutorial.Title;
            patronBody.text = Wrap(patronTutorial.Body, 36);
            prepHeading.text = patronHeading.text;
            prepLessonBody.text = patronBody.text;
            patronContinue.gameObject.SetActive(!string.IsNullOrEmpty(patronTutorial.ActionLabel));
            patronContinue.SetLabel(patronTutorial.ActionLabel);
            patronSkip.gameObject.SetActive(patronTutorial.CanSkip);
            patronSkip.SetLabel(Orders.IsPractice ? "EXIT PRACTICE" : "HIDE GUIDE");
            patronInputHint.gameObject.SetActive(patronContinue.gameObject.activeSelf || patronTutorial.CanSkip);
        }

        void OnGuidedOrderServed(ScoreResult result)
        {
            if (firstRegularServeGuided || !result.IsSatisfactory || Orders.IsGinTutorial || Orders.IsPractice) return;
            firstRegularServeGuided = true;
            PlayerPrefs.SetInt(FirstRegularServeGuideKey, 1);
            PlayerPrefs.Save();
        }

        void LateUpdate()
        {
            if (!patronTutorial || !Orders || !shaker) return;
            var recipe = Orders.CurrentRecipe;
            bool showGuides = !GameMenuIsOpen;
            bool unfinished = showGuides && recipe != null && !Orders.CurrentOrderComplete;
            bool showTutorialIngredients = unfinished && Orders.IsGinTutorial &&
                patronTutorial.Stage is PatronStage.FindIngredients or PatronStage.FillShaker;
            bool showIngredients = unfinished && !Orders.IsGinTutorial && !firstRegularServeGuided;
            bool drinkIsShaken = Glass && Glass.Mix.ProcessingTags.Contains("shaken");
            bool showShaker = showGuides && !drinkIsShaken && (selectedActivity == Activity.Shake ||
                (unfinished && recipe.ProcessingTags.Contains("shaken")));

            if (lastGuidedRecipe != recipe || tutorialIngredientsVisible != showTutorialIngredients || ingredientGuideVisible != showIngredients)
            {
                foreach (var bottle in shelfBottles)
                {
                    string id = bottle.IngredientId;
                    bool highlight = (showTutorialIngredients || showIngredients) && recipe.Ingredients.ContainsKey(id);
                    var tint = highlight ? Color.Lerp(DrinkVessel.IngredientColor(id), Color.white, .34f) : Color.clear;
                    var pixelArt = bottle.GetComponentInChildren<PixelProp>();
                    if (pixelArt) pixelArt.SetGuidanceGlow(tint);
                    else if (id == "beer") SetDraftGuidance(bottle, tint);
                }
                lastGuidedRecipe = recipe;
                tutorialIngredientsVisible = showTutorialIngredients;
                ingredientGuideVisible = showIngredients;
            }

            if (shakerGuideVisible != showShaker)
            {
                SetShakerGuidance(showShaker);
                shakerGuideVisible = showShaker;
            }
        }

        void SetDraftGuidance(PourBottle beer, Color tint)
        {
            if (!draftGuideGlow && tint.a > 0f)
            {
                var badge = beer.transform.parent.GetComponentInChildren<SpriteRenderer>();
                if (!badge || !badge.sprite) return;
                var tile = badge.sprite.rect;
                var texture = badge.sprite.texture;
                draftGuideGlow = PropGuidanceGlow.Attach(badge.transform, badge.sprite.bounds, texture,
                    new Vector4(tile.x / texture.width, tile.y / texture.height, tile.width / texture.width, tile.height / texture.height));
            }
            if (draftGuideGlow) draftGuideGlow.Show(tint);
        }

        void SetShakerGuidance(bool active)
        {
            var amber = new Color(1f, .76f, .34f);
            if (!shakerGuideIcon && active)
            {
                var guideIcon = Child("Shaker guidance", prepStation);
                guideIcon.localPosition = ShakerHome + Vector3.up * .173f;
                shakerGuideIcon = guideIcon.gameObject;
                var icon = PixelProp.CreateGuidanceIcon(guideIcon, HeadCamera, "Garnishes/shaker", .065f);
                if (icon) icon.SetGuidanceGlow(amber);
                var model = shaker.GetComponentInChildren<StationToolArt>();
                if (model)
                {
                    shakerGuideModel = model.GetComponent<MeshRenderer>();
                    shakerGuideMaterials = shakerGuideModel.sharedMaterials;
                }
            }
            if (shakerGuideIcon) shakerGuideIcon.SetActive(active);
            if (!shakerGuideModel) return;
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < shakerGuideMaterials.Length; i++)
            {
                shakerGuideModel.GetPropertyBlock(block, i);
                Color surface = shakerGuideMaterials[i].color;
                block.SetColor(ToolColorId, active ? Color.Lerp(surface, amber, .36f) : surface);
                shakerGuideModel.SetPropertyBlock(block, i);
            }
        }

        GameObject BuildGuide(Transform root)
        {
            var sheet = Child("Bartender's guide", root);
            sheet.localPosition = new Vector3(-.37f, 1.63f, 1.09f);
            sheet.localRotation = Quaternion.Euler(0, 9, 0);
            Card(sheet, "Guide paper", new Vector2(.85f, .59f), cream);
            Text("Guide title", sheet, new Vector3(0, .242f, -.017f), "BARTENDER'S GUIDE", .066f, Ink);
            Shape("Guide rule", PrimitiveType.Cube, sheet, new Vector3(0, .193f, -.012f), new Vector3(.74f, .003f, .002f), paperEdge, false);
            Shape("Legend divider", PrimitiveType.Cube, sheet, new Vector3(0, .023f, -.012f), new Vector3(.003f, .295f, .002f), paperEdge, false);

            PixelArt(sheet, "Tequila", Art + "Bottles/tequila", new Vector3(-.302f, .105f, -.02f), .057f, .076f);
            PixelArt(sheet, "Whiskey", Art + "Bottles/whiskey", new Vector3(-.245f, .105f, -.02f), .057f, .076f);
            Text("Mixed label", sheet, new Vector3(-.113f, .113f, -.019f), "MIXED", .061f, Ink);
            Text("Mixed legend", sheet, new Vector3(-.368f, .042f, -.017f),
                "Pour to the ticket's\nratios. Serve straight\nfrom the glass.\n\nGolden Shot\nTequila + whiskey (1:1)", .041f, Ink, TextAnchor.UpperLeft);

            PixelArt(sheet, "Shaker legend", Art + "Garnishes/shaker", new Vector3(.105f, .105f, -.019f), .085f, .085f);
            Text("Shaken label", sheet, new Vector3(.250f, .113f, -.019f), "SHAKEN", .061f, Ink);
            Text("Shaken legend", sheet, new Vector3(.047f, .042f, -.017f),
                "Pour bottles or a filled\nglass into the shaker.\nShake in green. Pour into\na glass to serve.\n\nGum  /  Gin + rum (1:1)", .038f, Ink, TextAnchor.UpperLeft);

            Text("Ticket and pace note", sheet, new Vector3(0, -.157f, -.017f),
                "Check the ticket for ice, garnishes and target fill.\nQuick serves, long prep and retries adjust patron pace.", .035f, Ink);
            Button(sheet, "REPLAY PATRON", new Vector3(-.248f, -.229f, -.02f), ReplayPatron, .235f, .061f);
            Button(sheet, "MINIGAME LESSONS", new Vector3(.028f, -.229f, -.02f), ReplayActivityLesson, .292f, .061f);
            Button(sheet, "CLOSE", new Vector3(.289f, -.229f, -.02f), ToggleGuide, .161f, .061f);
            AddMenuInputHint(sheet, -.277f, movable: true);
            sheet.gameObject.SetActive(false);
            return sheet.gameObject;
        }

        void ToggleGuide()
        {
            if (TryToggleGameMenuPage(guide)) return;
            bool open = !guide.activeSelf;
            if (open)
            {
                CancelActivity();
                activityMenu.SetActive(false);
                finishDrawer.SetActive(false);
                audioCard.SetActive(false);
                recipeCard.SetActive(false);
                menuCard.SetActive(false);
            }
            guide.SetActive(open);
            RefreshPatronCard();
        }

        void ReplayPatron()
        {
            CloseGameMenu();
            guide.SetActive(false);
            replayingFirstOrder = !patronTutorial.Visible && !Orders.IsGinTutorial;
            if (replayingFirstOrder)
            {
                SaveCheckpoint();
                CancelActivity();
                ReleaseHands();
                previousShaker = shakerVessel.Mix.Copy();
                previousCutFruit = CaptureCutFruit();
                previousBottleStock = shelfBottles.ConvertAll(bottle => bottle.RemainingMl).ToArray();
                shakerVessel.ClearDrink();
                ClearCutFruit();
                previousPracticeActiveGlass = Glass;
                if (spareGlass) SelectGlass(spareGlass);
                patronTutorial.Replay();
                ReturnPropsHome();
            }
            else patronTutorial.ResumeGuide();
            RefreshPatronCard();
        }

        void RestorePracticeTools()
        {
            if (previousShaker == null) return;
            CancelActivity();
            ReleaseHands();
            shakerVessel.Mix.CopyFrom(previousShaker);
            previousShaker = null;
            ClearCutFruit();
            RestoreCutFruit(previousCutFruit);
            previousCutFruit = null;
            for (int i = 0; i < previousBottleStock.Length; i++) shelfBottles[i].RestoreSupply(previousBottleStock[i]);
            previousBottleStock = null;
            Glass = previousPracticeActiveGlass;
            previousPracticeActiveGlass = null;
            patronTutorial.UseGlass(Glass);
            ReturnPropsHome();
        }

        void ReplayActivityLesson()
        {
            CloseGameMenu();
            guide.SetActive(false);
            activityMenu.SetActive(true);
            showNextActivityLesson = true;
            FinishMessage("Turn around to the prep station for the minigame lessons.");
            RefreshPatronCard();
        }
    }
}
