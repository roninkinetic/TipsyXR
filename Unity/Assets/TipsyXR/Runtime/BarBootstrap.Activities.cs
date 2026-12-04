using System;
using TipsyXR.Gameplay;
using TipsyXR.Gameplay.Minigames;
using TipsyXR.Interaction;
using TipsyXR.Presentation;
using TipsyXR.UI;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        enum Activity { Shake, LemonHalf, LemonSlice, Ice, Fishing, Blood }

        Activity? selectedActivity;
        GameObject activityMenu, activityCard, shakeMeter, fishingPanel, bloodPanel;
        TextMesh activityTitle, activityBody;
        WorldButton activityStart;
        CuttingStation cutting;
        ShakerMinigame shaking;
        FishingMinigame fishing;
        BloodMinigame blood;
        Grabbable knife, iceShaver, shaker, rod;
        DrinkVessel activityGlass, shakerVessel;
        bool activityRunning, showNextActivityLesson, cutRewardEarned, fishOrderWaiting;
        string cuttingMessage;

        void BuildActivityStation(Transform root)
        {
            var menu = Child("Minigame menu", root);
            menu.localPosition = new Vector3(.66f, 2.085f, .78f);
            menu.localRotation = Quaternion.Euler(0, -19, 0);
            Card(menu, "Minigame menu paper", new Vector2(.43f, .43f), cream);
            Text("Minigame menu title", menu, new Vector3(0, .166f, -.016f), "MINIGAMES", .047f, Ink);
            ActivityButton(menu, "SHAKE", "Garnishes/shaker", -.097f, .089f, Activity.Shake);
            ActivityButton(menu, "CUT HALF", "Garnishes/lemon_half", .097f, .089f, Activity.LemonHalf);
            ActivityButton(menu, "CUT SLICE", "Garnishes/lemon_sliced", -.097f, .019f, Activity.LemonSlice);
            ActivityButton(menu, "SHAVE ICE", "Garnishes/ice_ball", .097f, .019f, Activity.Ice);
            ActivityButton(menu, "FISH", "Minigames/fish", -.097f, -.051f, Activity.Fishing);
            ActivityButton(menu, "BLOOD", "Minigames/blood", .097f, -.051f, Activity.Blood);
            Button(menu, "CLOSE", new Vector3(0, -.139f, -.02f), ToggleActivityMenu, .24f, .054f);
            AddMenuInputHint(menu, -.190f);
            activityMenu = menu.gameObject;
            activityMenu.SetActive(false);

            var card = Child("Minigame lesson", root);
            card.localPosition = new Vector3(-.43f, 1.65f, .78f);
            card.localRotation = Quaternion.Euler(0, 14, 0);
            Card(card, "Minigame lesson paper", new Vector2(.53f, .39f), wheat);
            activityTitle = Text("Minigame lesson title", card, new Vector3(0, .129f, -.019f), "", .047f, Ink);
            activityBody = Text("Minigame instructions", card, new Vector3(0, .027f, -.019f), "", .036f, Ink);
            activityStart = Button(card, "TRY IT", new Vector3(-.084f, -.117f, -.021f), StartActivity, .25f, .060f);
            Button(card, "BACK", new Vector3(.142f, -.117f, -.021f), LeaveActivity, .142f, .060f);
            AddMenuInputHint(card, -.170f);
            activityCard = card.gameObject;
            activityCard.SetActive(false);

            BuildCutting(root);
            shakeMeter = BuildShaker(root);
            patronTutorial.UseShaker(shakerVessel);
            fishingPanel = BuildFishing(root);
            bloodPanel = BuildBlood(root);
            BuildActivityEquipment(root);
            BuildCutFruitTray(root);
            audio.WatchActivities(cutting, shaking, shaker.transform, blood);
            LeftHand.TriggerPressed += ReelWithRod;
            RightHand.TriggerPressed += ReelWithRod;
        }

        void ActivityButton(Transform menu, string title, string icon, float x, float y, Activity activity)
        {
            var button = Button(menu, title, new Vector3(x, y, -.022f), () => OpenActivity(activity), .181f, .054f);
            PixelArt(button.transform, title + " original art", Art + icon, new Vector3(-.066f, 0, -.013f), .029f, .032f);
            button.label.transform.localPosition += Vector3.right * .013f;
        }

        void BuildCutting(Transform root)
        {
            var station = Child("Cutting station", root);
            var surface = Child("Cutting surface", station);
            surface.localPosition = new Vector3(-.29f, .923f, .68f);
            AddRestingSurface(Shape("Cutting wood", PrimitiveType.Cube, surface, new Vector3(0, -.012f, 0),
                new Vector3(.44f, .022f, .43f), wheat, false));
            knife = MakeTool(station, "Knife", KnifeHome,
                new Vector3(.116f, .052f, .056f), StationToolArt.KnifeGrip);
            knife.UseReleaseConfirmation = true;
            knife.ConfigureGrip(StationToolArt.KnifeGrip, Vector3.right);
            knife.Acquired += tool => audio.Play(BarAudio.Cue.KnifeDraw, tool.transform);
            knife.Acquired += _ => TryUseTool(ChooseKnifeActivity());
            StationToolArt.CreateKnife(knife.transform);
            var knifeTip = Child("Knife blade tip", knife.transform);
            knifeTip.localPosition = StationToolArt.KnifeTip;

            iceShaver = MakeTool(station, "Ice shaver", IceShaverHome,
                new Vector3(.106f, .057f, .060f), StationToolArt.ShaverGrip);
            iceShaver.UseReleaseConfirmation = true;
            iceShaver.ConfigureGrip(StationToolArt.ShaverGrip, Vector3.right);
            iceShaver.Acquired += tool => audio.Play(BarAudio.Cue.KnifeDraw, tool.transform);
            iceShaver.Acquired += _ => TryUseTool(Activity.Ice);
            StationToolArt.CreateIceShaver(iceShaver.transform);
            var shaverTip = Child("Ice shaver edge", iceShaver.transform);
            shaverTip.localPosition = StationToolArt.ShaverTip;

            cutting = station.gameObject.AddComponent<CuttingStation>();
            cutting.Configure(surface, knife, knifeTip, iceShaver, shaverTip, HeadCamera,
                Unlit("Cutting guides", Color.white), ActivityInputReady);
            cutting.StatusChanged += message =>
            {
                cuttingMessage = message;
                if (activityRunning) activityBody.text = Wrap(message, 36);
            };
            cutting.Completed += CompleteCut;
            cutting.Ended += () =>
            {
                if (!selectedActivity.HasValue) return;
                FinishActivity(cutRewardEarned, cuttingMessage);
            };
        }

        GameObject BuildShaker(Transform root)
        {
            var station = Child("Shaking station", root);
            shaker = MakeTool(station, "Shaker", ShakerHome, new Vector3(.126f, .246f, .126f), restsOnCounter: true);
            shaker.UseDrinkGrip = true;
            shaker.TrackingLossPlacementGrace = .35f;
            shaker.ConfigureRemoteGripPoint(StationToolArt.ShakerGrip);
            shaker.Acquired += _ => TryUseTool(Activity.Shake);
            StationToolArt.CreateShaker(shaker.transform);
            var mouth = Child("Shaker mouth", shaker.transform);
            mouth.localPosition = new Vector3(0f, .125f, 0f);
            Shape("Shaker opening", PrimitiveType.Cylinder, mouth, Vector3.zero,
                new Vector3(.054f, .001f, .054f), dark, false);
            shakerVessel = shaker.gameObject.AddComponent<DrinkVessel>();
            shakerVessel.Initialize(250f, "shaker", mouth: mouth, isShaker: true);
            shakerVessel.MouthRadius = .052f;
            shakerVessel.CanReceiveLiquid = () => !shaking.HasStarted;
            var panel = Child("Shaker meter", station);
            panel.localPosition = new Vector3(.18f, 1.63f, .78f);
            const float trackHeight = .250f, trackCenter = .018f, trackBottom = trackCenter - trackHeight * .5f;
            const float markerHeight = .048f, markerTravel = trackHeight - markerHeight;
            const float paceX = -.031f, holdX = .056f;
            var frame = Material("Shaker meter ink", new Color32(22, 14, 28, 255));
            var track = Material("Shaker meter brown", new Color32(54, 34, 25, 255));
            var goal = Material("Shaker meter green", new Color32(65, 139, 75, 255));
            Shape("Meter frame", PrimitiveType.Cube, panel, Vector3.zero, new Vector3(.368f, .468f, .012f), frame, false);
            Text("Meter title", panel, new Vector3(0, .193f, -.018f), "SHAKE IT!", .052f, Paper);
            Text("Pace label", panel, new Vector3(paceX, .158f, -.018f), "PACE", .024f, Paper);
            Text("Hold label", panel, new Vector3(holdX, .158f, -.018f), "HOLD", .024f, Paper);
            Shape("Pace track", PrimitiveType.Cube, panel, new Vector3(paceX, trackCenter, -.010f), new Vector3(.100f, trackHeight, .002f), track, false);
            Shape("Green target band", PrimitiveType.Cube, panel, new Vector3(paceX, trackCenter, -.014f),
                new Vector3(.100f, markerTravel * (ShakerMinigame.GoalMax - ShakerMinigame.GoalMin), .002f), goal, false);
            Shape("Hold track", PrimitiveType.Cube, panel, new Vector3(holdX, trackCenter, -.010f), new Vector3(.023f, trackHeight, .002f), track, false);
            var marker = PixelArt(panel, "Original shaker meter marker", Art + "Garnishes/shaker",
                new Vector3(paceX, trackBottom + markerHeight * .5f, -.020f), .072f, markerHeight);
            var progress = Shape("Gold hold progress", PrimitiveType.Cube, panel, new Vector3(holdX, trackBottom, -.014f),
                new Vector3(.023f, .001f, .002f), brass, false).transform;
            var readout = Text("Shaker status", panel, new Vector3(0, -.164f, -.019f), "", .033f, Paper);
            shaking = station.gameObject.AddComponent<ShakerMinigame>();
            shaking.Configure(shaker, shakerVessel, readout, marker, progress, markerTravel, trackHeight,
                won => FinishActivity(won, shaking.ResultMessage), ActivityInputReady);
            station.gameObject.AddComponent<ShakerLiquidTransfer>().Configure(shakerVessel, LeftHand, RightHand,
                ActivityInputReady, () => !shaking.IsRunning, () => TryUseTool(Activity.Shake), SelectGlass);
            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }

        GameObject BuildFishing(Transform root)
        {
            var station = Child("Fishing station", root);
            rod = MakeTool(station, "Fishing rod", FishingRodHome, new Vector3(.17f, .35f, .10f));
            rod.Acquired += _ => TryUseTool(Activity.Fishing);
            PixelArt(rod.transform, "Tool sprite", Art + "Minigames/rod", Vector3.zero, .29f, .38f);
            var panel = Child("Fishing card", station);
            panel.localPosition = new Vector3(.18f, 1.63f, .78f);
            Card(panel, "Fishing paper", new Vector2(.46f, .50f), cream);
            PixelArt(panel, "Fish icon", Art + "Minigames/fish", new Vector3(-.160f, .196f, -.020f), .047f, .051f);
            Text("Fishing title", panel, new Vector3(.018f, .195f, -.019f), "FISHING", .049f, Ink);
            var dial = Child("Reel timing dial", panel);
            dial.localPosition = new Vector3(0, .025f, -.022f);
            var readout = Text("Fishing status", panel, new Vector3(0, -.130f, -.021f), "", .037f, Ink);
            fishing = station.gameObject.AddComponent<FishingMinigame>();
            fishing.Configure(dial, readout, won =>
            {
                if (won) fishOrderWaiting = true;
                FinishActivity(won, won ? "A fish patron is waiting. Take the next order." : "The fish got away. Put the rod down and pick it up to try again.");
            }, rod, ActivityInputReady);
            Button(panel, "REEL", new Vector3(0, -.199f, -.025f), fishing.AttemptReel, .22f, .056f);
            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }

        GameObject BuildBlood(Transform root)
        {
            var station = Child("Blood collection station", root);
            var panel = Child("Blood collection card", station);
            panel.localPosition = new Vector3(.18f, 1.63f, .78f);
            Card(panel, "Blood collection paper", new Vector2(.55f, .47f), cream);
            PixelArt(panel, "Original blood icon", Art + "Minigames/blood", new Vector3(-.207f, .178f, -.022f), .048f, .054f);
            Text("Blood collection title", panel, new Vector3(.020f, .180f, -.020f), "COLLECT BLOOD", .047f, Ink);
            var targets = Child("Timing targets", panel);
            targets.localPosition = new Vector3(0, .018f, -.022f);
            var readout = Text("Blood collection status", panel, new Vector3(0, -.164f, -.021f), "", .038f, Ink);
            blood = station.gameObject.AddComponent<BloodMinigame>();
            blood.Configure(targets, readout, bloodBottle, ml =>
                FinishActivity(blood.CollectedDrops > 0,
                    ml > 0 ? $"Refilled the blood bottle by {ml:0} mL." :
                    blood.CollectedDrops > 0 ? "The blood bottle is already full." : "No drops collected. Try again from Minigames."),
                ActivityInputReady);
            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }

        Grabbable MakeTool(Transform station, string name, Vector3 position, Vector3 bounds,
            Vector3 colliderCenter = default, bool restsOnCounter = false)
        {
            var tool = Child(name, station);
            tool.localPosition = position;
            var collider = tool.gameObject.AddComponent<BoxCollider>();
            collider.size = bounds;
            collider.center = colliderCenter;
            var grab = tool.gameObject.AddComponent<Grabbable>();
            grab.AllowRemoteGrab = true;
            grab.Body.isKinematic = !restsOnCounter;
            grab.Body.useGravity = restsOnCounter;
            grab.CaptureHome();
            if (restsOnCounter)
            {
                grab.Body.interpolation = RigidbodyInterpolation.Interpolate;
                grab.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                grab.ConfigureRestingSurfaces(restingSurfaces, collider);
            }
            else grab.Released += released => released.ResetHome();
            stationProps.Add(grab);
            grab.Acquired += UpdateStationContacts;
            grab.Released += UpdateStationContacts;
            UpdateStationContacts(grab);
            return grab;
        }

        void ReelWithRod(XRHand hand)
        {
            if (fishing.IsRunning && hand.HeldObject == rod) fishing.AttemptReel();
        }

        void ToggleActivityMenu()
        {
            bool open = !activityMenu.activeSelf;
            CancelActivity();
            guide.SetActive(false);
            finishDrawer.SetActive(false);
            audioCard.SetActive(false);
            recipeCard.SetActive(false);
            menuCard.SetActive(false);
            activityMenu.SetActive(open);
            if (!open) showNextActivityLesson = false;
            RefreshPatronCard();
        }

        void ToggleFinishes()
        {
            bool open = !finishDrawer.activeSelf;
            CancelActivity();
            activityMenu.SetActive(false);
            guide.SetActive(false);
            audioCard.SetActive(false);
            recipeCard.SetActive(false);
            menuCard.SetActive(false);
            finishDrawer.SetActive(open);
            RefreshPatronCard();
        }

        void OpenActivity(Activity activity)
        {
            ShowActivity(activity);
            if (!showNextActivityLesson && PlayerPrefs.GetInt(LessonKey(activity)) != 0) StartActivity();
            showNextActivityLesson = false;
        }

        void OpenActivityAtStation(Activity activity)
        {
            if (GameMenuIsOpen || (activityRunning && selectedActivity == activity)) return;
            string blocked = ActivityBlockReason(activity);
            if (blocked != null)
            {
                FinishMessage(blocked);
                return;
            }
            ShowActivity(activity);
            showNextActivityLesson = false;
            BeginActivity(activity);
        }

        void TryUseTool(Activity activity)
        {
            // Acquired fires before the hand finishes assigning its HeldObject.
            // Starting an activity must leave the tool in the player's grip.
            if (!activityRunning && !applicationPaused) OpenActivityAtStation(activity);
        }

        Activity ChooseKnifeActivity()
        {
            if (selectedActivity is Activity.LemonHalf or Activity.LemonSlice) return selectedActivity.Value;
            var recipe = Orders.CurrentRecipe;
            return recipe != null && recipe.Garnishes.Contains("lemon_sliced") &&
                !Glass.Mix.Garnishes.Contains("lemon_sliced") ? Activity.LemonSlice : Activity.LemonHalf;
        }

        void ShowActivity(Activity activity)
        {
            CancelActivity();
            activityMenu.SetActive(false);
            finishDrawer.SetActive(false);
            guide.SetActive(false);
            audioCard.SetActive(false);
            recipeCard.SetActive(false);
            menuCard.SetActive(false);
            selectedActivity = activity;
            activityCard.SetActive(true);
            activityTitle.text = ActivityTitle(activity);
            activityBody.text = Wrap(ActivityInstructions(activity), 39);
            activityStart.gameObject.SetActive(true);
            RefreshPatronCard();
        }

        void StartActivity()
        {
            if (!selectedActivity.HasValue || activityRunning) return;
            var activity = selectedActivity.Value;
            string blocked = ActivityBlockReason(activity);
            if (blocked != null)
            {
                activityBody.text = Wrap(blocked, 39);
                return;
            }
            BeginActivity(activity);
        }

        string ActivityBlockReason(Activity activity)
        {
            if (activity == Activity.Fishing && fishOrderWaiting)
                return "A fish patron is already waiting. Take the next order to seat them.";
            if (activity == Activity.LemonHalf || activity == Activity.LemonSlice)
            {
                if (activity == Activity.LemonSlice && Orders.IsGinTutorial && !CanGarnishTutorialGlass(Glass))
                    return "Shake the drink and pour it into a glass before slicing the lemon.";
                if (FreeFruitSlot() < 0) return "Use a piece from the fruit tray before cutting more.";
            }
            if (activity != Activity.Shake) return null;
            if (shakerVessel.Mix.ProcessingTags.Contains("shaken")) return "Already shaken. Tip the shaker into a serving glass.";
            if (Orders.IsGinTutorial && (!PatronTutorial.HasRecipeBlend(shakerVessel.Mix) ||
                !PatronTutorial.AtTutorialFill(shakerVessel.Mix, Orders.CurrentRecipe)))
                return "Pour equal parts gin and rum into the shaker to the fill mark before shaking.";
            return shakerVessel.Mix.Ingredients.Count < 2
                ? "Pour two ingredients into the shaker, or tip a mixed glass into it." : null;
        }

        void BeginActivity(Activity activity)
        {
            activityGlass = activity == Activity.Shake ? shakerVessel : activity == Activity.Ice ? Glass : null;
            activityRunning = true;
            activityStart.gameObject.SetActive(false);
            shakerRouteCard.SetActive(false);
            switch (activity)
            {
                case Activity.Shake:
                    shakeMeter.SetActive(true);
                    shaking.Begin(!ControllerMode, activityGlass);
                    break;
                case Activity.Fishing:
                    fishingPanel.SetActive(true);
                    fishing.Begin(ControllerMode);
                    break;
                case Activity.Blood:
                    bloodPanel.SetActive(true);
                    blood.Begin();
                    break;
                default:
                    cutRewardEarned = false;
                    if (!cutting.Begin(activity == Activity.Ice ? CuttingTask.IceBall :
                        activity == Activity.LemonHalf ? CuttingTask.LemonHalf : CuttingTask.LemonSlice))
                        FinishActivity(false, "The cutting board could not start.");
                    break;
            }
        }

        void CompleteCut(string garnish)
        {
            if (garnish == "ice_ball")
            {
                activityGlass.Mix.HasIce = true;
                cutRewardEarned = true;
                cuttingMessage = "Ice added to the glass.";
                return;
            }

            cutRewardEarned = PutCutFruitOnTray(garnish);
            cuttingMessage = cutRewardEarned
                ? "Cut fruit is on the tray. Pick it up and release it above the glass."
                : "Use a piece from the fruit tray before cutting more.";
        }

        void FinishActivity(bool success, string message)
        {
            if (!selectedActivity.HasValue) return;
            if (success)
            {
                PlayerPrefs.SetInt(LessonKey(selectedActivity.Value), 1);
                PlayerPrefs.Save();
            }
            CancelActivity();
            FinishMessage(message);
            if (success) SaveCheckpoint();
        }

        bool ActivityInputReady() => !applicationPaused && !GameMenuIsOpen && (!ControllerMode ||
            (Application.isFocused && headsetPose.IsTracked && (LeftHand.IsTracked || RightHand.IsTracked)));

        void CancelActivity()
        {
            if (!selectedActivity.HasValue) return;
            selectedActivity = null;
            activityRunning = false;
            activityGlass = null;
            cutting.Cancel();
            shaking.Cancel();
            fishing.Cancel();
            blood.Cancel();
            shakeMeter.SetActive(false);
            fishingPanel.SetActive(false);
            bloodPanel.SetActive(false);
            activityCard.SetActive(false);
            shakerRouteCard.SetActive(true);
            RefreshPatronCard();
        }

        void LeaveActivity()
        {
            if (selectedActivity == Activity.Blood && activityRunning && blood.CollectedDrops > 0)
            {
                FinishActivity(true, blood.RefilledMl > 0f
                    ? $"Saved {blood.RefilledMl:0} mL in the blood bottle." : "Drops collected. Blood bottle already full.");
                return;
            }
            CancelActivity();
        }

        static string LessonKey(Activity activity) => "TipsyXR.Lesson." + (activity == Activity.LemonSlice ? Activity.LemonHalf : activity);

        static string ActivityTitle(Activity activity) => activity switch
        {
            Activity.Shake => "SHAKE THE DRINK",
            Activity.LemonHalf => "CUT A LEMON HALF",
            Activity.LemonSlice => "CUT A LEMON SLICE",
            Activity.Ice => "SHAVE AN ICE BALL",
            Activity.Fishing => "REEL IN A FISH",
            _ => "COLLECT BLOOD"
        };

        static string ActivityInstructions(Activity activity) => activity switch
        {
            Activity.Shake => ControllerMode
                ? "Pour into the shaker from bottles\nor tip a mixed glass into it.\nShake in green until the bar fills,\nthen tip it into a serving glass."
                : "Fill the shaker from bottles or a mixed glass. Hold T to tilt. Drag back and forth or alternate Q and E to stay in green, then pour into a serving glass.",
            Activity.LemonHalf or Activity.LemonSlice => ControllerMode
                ? "Hold the knife with a middle pinch.\nThe gold ring shows blade contact.\nCut along the dotted guide and lift\nbetween cuts."
                : "Drag the knife through the lemon along the dotted guide. Release and grab again between cuts.",
            Activity.Ice => ControllerMode
                ? "Hold the shaver with a middle pinch.\nThe gold ring shows blade contact.\nShave the green rim and keep the\nred core intact."
                : "Drag the ice shaver across the green rim. Leave the red core intact and release between strokes.",
            Activity.Fishing => ControllerMode
                ? "Hold the rod with a middle pinch.\nOn gold, pinch thumb and index.\nYou can point your free hand at\nREEL and pinch. Land five reels."
                : "Press REEL when the needle enters the gold zone. While dragging the rod, Space also reels. Land five reels.",
            _ => ControllerMode
                ? "Point at a drop and index pinch\nwhen the moving ring turns gold."
                : "Click each drop when the moving ring turns gold."
        };
    }
}
