using TipsyXR.Gameplay;
using TipsyXR.UI;
using UnityEngine;
using UnityEngine.XR;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        PatronTutorial patronTutorial;
        GameObject patronCard, guide, finishDrawer;
        TextMesh patronHeading, patronBody;
        WorldButton patronContinue, patronSkip;

        static bool ControllerMode => Application.isMobilePlatform || XRSettings.isDeviceActive
            || InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;

        void BuildOnboarding(Transform root)
        {
            var card = Child("Shark's first order lesson", root);
            card.localPosition = new Vector3(-.14f, 2.10f, 1.24f);
            card.localRotation = Quaternion.Euler(-7f, 5f, 0);
            Card(card, "First order paper", new Vector2(.59f, .34f), cream);
            patronCard = card.gameObject;
            patronHeading = Text("Lesson heading", card, new Vector3(0, .121f, -.016f), "", .050f, Ink);
            patronBody = Text("What Shark says", card, new Vector3(0, .031f, -.017f), "", .043f, Ink);
            patronTutorial = gameObject.AddComponent<PatronTutorial>();
            patronContinue = Button(card, "TAKE ORDER", new Vector3(-.090f, -.104f, -.02f), () => patronTutorial.Continue(), .31f, .059f);
            patronSkip = Button(card, "SKIP", new Vector3(.162f, -.104f, -.02f), () => patronTutorial.Skip(), .135f, .059f);
            guide = BuildGuide(root);
            patronTutorial.Changed += RefreshPatronCard;
            patronTutorial.Configure(Orders, Glass, ginBottle, ControllerMode);
            RefreshPatronCard();
        }

        void RefreshPatronCard()
        {
            patronCard.SetActive(patronTutorial.Visible && !guide.activeSelf && !selectedActivity.HasValue
                && (!audioCard || !audioCard.activeSelf) && (!recipeCard || !recipeCard.activeSelf));
            patronHeading.text = patronTutorial.Title;
            patronBody.text = Wrap(patronTutorial.Body, 36);
            patronContinue.gameObject.SetActive(!string.IsNullOrEmpty(patronTutorial.ActionLabel));
            patronContinue.SetLabel(patronTutorial.ActionLabel);
            patronSkip.gameObject.SetActive(patronTutorial.CanSkip);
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
                "Pour the listed ratio.\nOpen SHAKE. Stay in\ngreen, then serve.\n\nGum\nGin + rum (1:1)", .041f, Ink, TextAnchor.UpperLeft);

            Text("Ticket and pace note", sheet, new Vector3(0, -.157f, -.017f),
                "Check the ticket for ice, garnishes and target fill.\nQuick serves, long prep and retries adjust patron pace.", .035f, Ink);
            Button(sheet, "REPLAY PATRON", new Vector3(-.248f, -.229f, -.02f), ReplayPatron, .235f, .061f);
            Button(sheet, "MINIGAME LESSONS", new Vector3(.028f, -.229f, -.02f), ReplayActivityLesson, .292f, .061f);
            Button(sheet, "CLOSE", new Vector3(.289f, -.229f, -.02f), ToggleGuide, .161f, .061f);
            sheet.gameObject.SetActive(false);
            return sheet.gameObject;
        }

        void ToggleGuide()
        {
            bool open = !guide.activeSelf;
            if (open)
            {
                CancelActivity();
                activityMenu.SetActive(false);
                finishDrawer.SetActive(false);
                audioCard.SetActive(false);
                recipeCard.SetActive(false);
            }
            guide.SetActive(open);
            RefreshPatronCard();
        }

        void ReplayPatron()
        {
            guide.SetActive(false);
            replayingFirstOrder = !patronTutorial.Visible && !Orders.IsGinTutorial;
            if (replayingFirstOrder)
            {
                SaveCheckpoint();
                patronTutorial.Replay();
                CancelActivity();
                ReleaseHands();
                ReturnPropsHome();
            }
            RefreshPatronCard();
        }

        void ReplayActivityLesson()
        {
            guide.SetActive(false);
            activityMenu.SetActive(true);
            showNextActivityLesson = true;
            RefreshPatronCard();
        }
    }
}
