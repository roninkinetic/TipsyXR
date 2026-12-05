using System.Collections.Generic;
using TipsyXR.Interaction;
using TipsyXR.UI;
using TipsyXR.XR;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        const float GameMenuDistance = .50f;
        const float GameMenuScale = GameMenuDistance / .66f;
        static readonly Vector2 GameMenuSize = new Vector2(.59f, .55f);
        static readonly Vector2 AudioCardSize = new Vector2(.55f, .48f);
        readonly Dictionary<GameObject, TextMesh> movableMenuHints = new();
        Transform gameMenuAnchor;
        GameObject gameMenuMain, centeredGamePage;
        BoxCollider gameMenuBacking;
        TextMesh gameMenuMode;
        WorldButton gameMenuWalk;
        RoomScaleTravel roomScaleTravel;
        GameMenuTouch gameMenuTouch;
        CounterCardPose centeredGamePagePose;

        public bool GameMenuIsOpen => gameMenuAnchor && gameMenuAnchor.gameObject.activeSelf;

        void BuildGameMenu()
        {
            gameMenuAnchor = Child("Centered game menu", transform);
            gameMenuAnchor.localScale = Vector3.one * GameMenuScale;
            gameMenuTouch = gameMenuAnchor.gameObject.AddComponent<GameMenuTouch>();
            gameMenuTouch.Configure(LeftHand, RightHand);
            var paper = Child("Game menu", gameMenuAnchor);
            Card(paper, "Game menu paper", GameMenuSize, cream);
            Text("Game menu heading", paper, new Vector3(0, .221f, -.018f), "GAME MENU", .055f, Ink);
            gameMenuMode = Text("Game menu mode", paper, new Vector3(0, .157f, -.018f), "", .032f, Ink);

            Button(paper, "IMMERSIVE VR", new Vector3(-.135f, .087f, -.02f),
                () => SetGameMenuMode(ExperienceMode.Immersive), .246f, .062f);
            Button(paper, "PASSTHROUGH", new Vector3(.135f, .087f, -.02f),
                () => SetGameMenuMode(ExperienceMode.Passthrough), .246f, .062f);
            Button(paper, "AUDIO", new Vector3(-.135f, .007f, -.02f), ToggleAudioSettings, .246f, .062f);
            var difficulty = Button(paper, "MENU DIFFICULTY", new Vector3(.135f, .007f, -.02f),
                ToggleMenuDifficulty, .246f, .062f);
            difficulty.label.characterSize *= .90f;
            Button(paper, "PLACE BAR", new Vector3(-.135f, -.073f, -.02f), () =>
            {
                CloseGameMenu();
                Recenter();
            }, .246f, .062f);
            gameMenuWalk = Button(paper, "VR WALK", new Vector3(.135f, -.073f, -.02f), ToggleRoomScaleWalk, .246f, .062f);
            Button(paper, "GUIDE", new Vector3(-.135f, -.153f, -.02f), ToggleGuide, .246f, .062f);
            Button(paper, "CLOSE", new Vector3(.135f, -.153f, -.02f), CloseGameMenu, .246f, .062f);
            Text("Game menu input", paper, new Vector3(0f, -.228f, -.018f),
                MenuInputLabel(touch: true), .033f, Ink);

            gameMenuMain = paper.gameObject;
            gameMenuBacking = gameMenuAnchor.gameObject.AddComponent<BoxCollider>();
            gameMenuBacking.isTrigger = true;
            gameMenuBacking.center = new Vector3(0f, 0f, .012f);
            // Stop pointing rays at blank paper without creating a physical wall in the aisle.
            gameMenuAnchor.gameObject.AddComponent<WorldButton>().interactable = false;
            SetGameMenuBacking(GameMenuSize);
            gameMenuAnchor.gameObject.SetActive(false);
            Modes.StatusChanged += OnGameMenuModeStatusChanged;
        }

        public void ToggleGameMenu()
        {
            if (!gameMenuAnchor || !HeadCamera) return;
            if (GameMenuIsOpen)
            {
                CloseGameMenu();
                return;
            }

            activityMenu.SetActive(false);
            finishDrawer.SetActive(false);
            guide.SetActive(false);
            audioCard.SetActive(false);
            menuCard.SetActive(false);
            recipeCard.SetActive(false);

            var head = HeadCamera.transform;
            Vector3 forward = head.forward;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, forward);
            if (up.sqrMagnitude < .02f) up = head.up;
            gameMenuAnchor.SetPositionAndRotation(head.position + forward * GameMenuDistance,
                Quaternion.LookRotation(forward, up));
            SetGameMenuBacking(GameMenuSize);
            gameMenuAnchor.gameObject.SetActive(true);
            gameMenuMain.SetActive(true);
            gameMenuTouch.ShowPage(gameMenuMain);
            SetGameMenuHandInput(pointSelection: false, pointerVisible: false);
            RefreshGameMenuMode();
            RefreshPatronCard();
            Physics.SyncTransforms();
        }

        void CloseGameMenu()
        {
            if (!GameMenuIsOpen) return;
            RestoreCenteredGamePage();
            gameMenuAnchor.gameObject.SetActive(false);
            SetGameMenuHandInput(pointSelection: true, pointerVisible: true);
            RefreshPatronCard();
        }

        bool TryToggleGameMenuPage(GameObject page)
        {
            if (!GameMenuIsOpen || !page) return false;
            bool back = centeredGamePage == page;
            RestoreCenteredGamePage();
            gameMenuMain.SetActive(back);

            if (back)
            {
                SetGameMenuBacking(GameMenuSize);
                gameMenuTouch.ShowPage(gameMenuMain);
                RefreshGameMenuMode();
            }
            else
            {
                centeredGamePagePose = new CounterCardPose(page.transform);
                centeredGamePage = page;
                page.transform.SetParent(gameMenuAnchor, false);
                page.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                if (movableMenuHints.TryGetValue(page, out var hint)) hint.text = MenuInputLabel(touch: true);
                page.SetActive(true);
                gameMenuTouch.ShowPage(page);
                SetGameMenuBacking(CenteredPageSize(page));
                if (page == audioCard) RefreshAudioSettings();
                else if (page == menuCard) RefreshMenuDifficulty();
                else if (page == recipeCard) OpenOrderRecipe();
            }

            SetGameMenuHandInput(pointSelection: false, pointerVisible: centeredGamePage == audioCard);
            RefreshPatronCard();
            Physics.SyncTransforms();
            return true;
        }

        void RestoreCenteredGamePage()
        {
            if (!centeredGamePage) return;
            centeredGamePage.SetActive(false);
            if (movableMenuHints.TryGetValue(centeredGamePage, out var hint)) hint.text = MenuInputLabel();
            centeredGamePagePose.Restore(centeredGamePage.transform);
            centeredGamePage = null;
        }

        TextMesh AddMenuInputHint(Transform card, float y, float size = .030f, bool movable = false)
        {
            var hint = Text("Menu input hint", card, new Vector3(0f, y, -.018f), MenuInputLabel(), size, Ink);
            if (movable) movableMenuHints.Add(card.gameObject, hint);
            return hint;
        }

        static string MenuInputLabel(bool touch = false)
        {
            if (!ControllerMode) return "Click a Button";
            return touch ? "Touch to Click" : "Point & Pinch to Click";
        }

        Vector2 CenteredPageSize(GameObject page)
        {
            if (page == audioCard) return AudioCardSize;
            if (page == menuCard) return new Vector2(.61f, .46f);
            if (page == guide) return new Vector2(.85f, .59f);
            return new Vector2(.85f, .62f);
        }

        void SetGameMenuBacking(Vector2 size) => gameMenuBacking.size = new Vector3(size.x, size.y, .004f);

        void SetGameMenuHandInput(bool pointSelection, bool pointerVisible)
        {
            LeftHand.PointSelectionEnabled = RightHand.PointSelectionEnabled = pointSelection;
            LeftHand.PointerVisible = RightHand.PointerVisible = pointerVisible;
        }

        void SetGameMenuMode(ExperienceMode mode)
        {
            CloseGameMenu();
            Modes.SetMode(mode);
        }

        void ToggleRoomScaleWalk()
        {
            roomScaleTravel.SetDoubleWalk(!roomScaleTravel.DoubleWalk);
            RefreshGameMenuMode();
        }

        void RefreshGameMenuMode()
        {
            if (gameMenuWalk) gameMenuWalk.SetLabel(roomScaleTravel.DoubleWalk ? "VR WALK 2X" : "VR WALK 1X");
            gameMenuMode.text = Modes.IsSwitching ? "STARTING PASSTHROUGH" :
                Modes.CurrentMode == ExperienceMode.Passthrough ? "PASSTHROUGH ACTIVE" : "IMMERSIVE VR ACTIVE";
        }

        void OnGameMenuModeStatusChanged(string _)
        {
            if (GameMenuIsOpen) RefreshGameMenuMode();
        }

        readonly struct CounterCardPose
        {
            readonly Transform parent;
            readonly int sibling;
            readonly Vector3 position, scale;
            readonly Quaternion rotation;

            public CounterCardPose(Transform card)
            {
                parent = card.parent;
                sibling = card.GetSiblingIndex();
                position = card.localPosition;
                scale = card.localScale;
                rotation = card.localRotation;
            }

            public void Restore(Transform card)
            {
                card.SetParent(parent, false);
                card.SetSiblingIndex(sibling);
                card.SetLocalPositionAndRotation(position, rotation);
                card.localScale = scale;
            }
        }
    }
}
