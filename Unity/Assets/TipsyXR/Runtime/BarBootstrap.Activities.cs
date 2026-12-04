using System;
using TipsyXR.Gameplay.Minigames;
using TipsyXR.Interaction;
using TipsyXR.UI;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        enum Activity { Shake, LemonHalf, LemonSlice, Ice, Fishing, Blood }

        Activity? selectedActivity;
        GameObject activityMenu, activityCard, cutScene, shakeScene, fishingScene, bloodScene;
        TextMesh activityTitle, activityBody;
        WorldButton activityStart;
        CuttingStation cutting;
        ShakerMinigame shaking;
        FishingMinigame fishing;
        BloodMinigame blood;
        Grabbable knife, shaker, rod;
        SpriteRenderer fishPatron;
        bool activityRunning, showNextActivityLesson, cutRewardEarned, fishOrderWaiting;
        string cuttingMessage;

        void BuildActivityStation(Transform root)
        {
            var menu = Child("Minigame menu", root);
            menu.localPosition = new Vector3(.91f, 1.80f, 1.13f);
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
            activityMenu = menu.gameObject;
            activityMenu.SetActive(false);

            var card = Child("Minigame lesson", root);
            card.localPosition = new Vector3(-.43f, 1.54f, .97f);
            card.localRotation = Quaternion.Euler(0, 14, 0);
            Card(card, "Minigame lesson paper", new Vector2(.53f, .35f), wheat);
            activityTitle = Text("Minigame lesson title", card, new Vector3(0, .129f, -.019f), "", .047f, Ink);
            activityBody = Text("Minigame instructions", card, new Vector3(0, .027f, -.019f), "", .036f, Ink);
            activityStart = Button(card, "TRY IT", new Vector3(-.084f, -.117f, -.021f), StartActivity, .25f, .060f);
            Button(card, "BACK", new Vector3(.142f, -.117f, -.021f), CancelActivity, .142f, .060f);
            activityCard = card.gameObject;
            activityCard.SetActive(false);

            cutScene = BuildCutting(root);
            shakeScene = BuildShaker(root);
            fishingScene = BuildFishing(root);
            bloodScene = BuildBlood(root);
            LeftHand.TriggerPressed += ReelWithRod;
            RightHand.TriggerPressed += ReelWithRod;
        }

        void ActivityButton(Transform menu, string title, string icon, float x, float y, Activity activity)
        {
            var button = Button(menu, title, new Vector3(x, y, -.022f), () => OpenActivity(activity), .181f, .054f);
            PixelArt(button.transform, title + " original art", Art + icon, new Vector3(-.066f, 0, -.013f), .029f, .032f);
            button.label.transform.localPosition += Vector3.right * .013f;
        }

        GameObject BuildCutting(Transform root)
        {
            var station = Child("Cutting station", root);
            var surface = Child("Cutting surface", station);
            surface.localPosition = new Vector3(-.29f, .923f, .68f);
            Shape("Cutting wood", PrimitiveType.Cube, surface, new Vector3(0, -.012f, 0),
                new Vector3(.44f, .022f, .43f), wheat, false);
            knife = MakeTool(station, "Knife", "Garnishes/knife", new Vector3(-.46f, 1.02f, .48f),
                new Vector3(.28f, .068f, .063f), new Vector2(.28f, .25f));
            var knifeArt = knife.transform.Find("Tool sprite");
            if (knifeArt) knifeArt.localRotation = Quaternion.Euler(0, 0, 90f);
            var tip = Child("Knife blade tip", knife.transform);
            tip.localPosition = new Vector3(.123f, 0, 0);
            cutting = station.gameObject.AddComponent<CuttingStation>();
            cutting.Configure(surface, knife, tip, HeadCamera, Unlit("Cutting guides", Color.white));
            cutting.StatusChanged += message =>
            {
                cuttingMessage = message;
                if (activityRunning) activityBody.text = Wrap(message, 36);
            };
            cutting.Completed += CompleteCut;
            cutting.Ended += () =>
            {
                if (!selectedActivity.HasValue) return;
                string message = cutRewardEarned ? "Finish added to the glass." : cuttingMessage;
                FinishActivity(cutRewardEarned, message);
            };
            station.gameObject.SetActive(false);
            return station.gameObject;
        }

        GameObject BuildShaker(Transform root)
        {
            var station = Child("Shaking station", root);
            shaker = MakeTool(station, "Shaker", "Garnishes/shaker", new Vector3(-.29f, 1.045f, .57f),
                new Vector3(.10f, .27f, .10f), new Vector2(.135f, .27f));
            var panel = Child("Shaker meter", station);
            panel.localPosition = new Vector3(.25f, 1.43f, 1.02f);
            Card(panel, "Shaker meter paper", new Vector2(.48f, .27f), cream);
            Text("Shaker meter label", panel, new Vector3(0, .090f, -.018f), "KEEP IN THE GOLD BAND", .038f, Ink);
            Shape("Meter track", PrimitiveType.Cube, panel, new Vector3(0, .03f, -.014f), new Vector3(.32f, .037f, .002f), dark, false);
            var meter = Shape("Shaker level", PrimitiveType.Cube, panel, new Vector3(0, .03f, -.016f), new Vector3(.001f, .024f, .002f), wheat, false).transform;
            Shape("Gold target band", PrimitiveType.Cube, panel, new Vector3(0, .049f, -.022f), new Vector3(.064f, .008f, .003f), brass, false);
            Shape("Gold target band bottom", PrimitiveType.Cube, panel, new Vector3(0, .010f, -.022f), new Vector3(.064f, .008f, .003f), brass, false);
            var readout = Text("Shaker status", panel, new Vector3(0, -.051f, -.021f), "", .039f, Ink);
            shaking = station.gameObject.AddComponent<ShakerMinigame>();
            shaking.Configure(shaker, Glass, readout, meter, won => FinishActivity(won, won ? "Shaken. Serve when ready." : "Try shaking again."));
            station.gameObject.SetActive(false);
            return station.gameObject;
        }

        GameObject BuildFishing(Transform root)
        {
            var station = Child("Fishing station", root);
            rod = MakeTool(station, "Fishing rod", "Minigames/rod", new Vector3(-.267f, 1.13f, .60f),
                new Vector3(.17f, .35f, .10f), new Vector2(.29f, .38f));
            var panel = Child("Fishing card", station);
            panel.localPosition = new Vector3(.27f, 1.48f, 1.08f);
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
                FinishActivity(won, won ? "A fish patron is waiting. Take the next order." : "The fish got away. Try again from Minigames.");
            });
            Button(panel, "REEL", new Vector3(0, -.199f, -.025f), fishing.AttemptReel, .22f, .056f);
            BuildFishPatron(root);
            station.gameObject.SetActive(false);
            return station.gameObject;
        }

        GameObject BuildBlood(Transform root)
        {
            var station = Child("Blood collection station", root);
            var panel = Child("Blood collection card", station);
            panel.localPosition = new Vector3(.29f, 1.46f, 1.06f);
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
                    blood.CollectedDrops > 0 ? "The blood bottle is already full." : "No drops collected. Try again from Minigames."));
            station.gameObject.SetActive(false);
            return station.gameObject;
        }

        Grabbable MakeTool(Transform station, string name, string path, Vector3 position, Vector3 bounds, Vector2 maximumArt)
        {
            var tool = Child(name, station);
            tool.localPosition = position;
            var collider = tool.gameObject.AddComponent<BoxCollider>();
            collider.size = bounds;
            var grab = tool.gameObject.AddComponent<Grabbable>();
            grab.Body.isKinematic = true;
            grab.Body.useGravity = false;
            grab.CaptureHome();
            grab.Released += released => released.ResetHome();
            PixelArt(tool, "Tool sprite", Art + path, Vector3.zero, maximumArt.x, maximumArt.y);
            return grab;
        }

        void ReelWithRod(XRHand hand)
        {
            if (fishing.IsRunning && hand.HeldObject == rod) fishing.AttemptReel();
        }

        void BuildFishPatron(Transform root)
        {
            var sheet = Resources.Load<Texture2D>(Art + "NPC/Fishy-Sheet");
            if (!sheet) return;
            var face = Child("Fish patron", root);
            face.localPosition = new Vector3(-.10f, 1.48f, 1.44f);
            fishPatron = face.gameObject.AddComponent<SpriteRenderer>();
            fishPatron.sharedMaterial = spriteMaterial;
            fishPatron.sprite = Sprite.Create(sheet, new Rect(0, 0, sheet.width / 6, sheet.height), new Vector2(.5f, .5f), sheet.height / .86f);
            face.gameObject.SetActive(false);
        }

        void ShowFishPatron(bool visible)
        {
            if (fishPatron) fishPatron.gameObject.SetActive(visible);
            if (scott) scott.gameObject.SetActive(!visible);
        }

        void ServeFishOrder()
        {
            fishOrderWaiting = false;
            ShowFishPatron(true);
            Orders.SetRecipe("fish_oil");
            FinishMessage("Fish patron ordered Fish Oil.");
        }

        void ToggleActivityMenu()
        {
            bool open = !activityMenu.activeSelf;
            CancelActivity();
            guide.SetActive(false);
            finishDrawer.SetActive(false);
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
            finishDrawer.SetActive(open);
            RefreshPatronCard();
        }

        void OpenActivity(Activity activity)
        {
            CancelActivity();
            activityMenu.SetActive(false);
            finishDrawer.SetActive(false);
            guide.SetActive(false);
            selectedActivity = activity;
            activityCard.SetActive(true);
            activityTitle.text = ActivityTitle(activity);
            activityBody.text = Wrap(ActivityInstructions(activity), 39);
            activityStart.gameObject.SetActive(true);
            RefreshPatronCard();
            if (!showNextActivityLesson && PlayerPrefs.GetInt(LessonKey(activity)) != 0) StartActivity();
            showNextActivityLesson = false;
        }

        void StartActivity()
        {
            if (!selectedActivity.HasValue || activityRunning) return;
            var activity = selectedActivity.Value;
            if (activity == Activity.Shake && (Glass.Mix.Ingredients.Count < 2 || Glass.Mix.ProcessingTags.Contains("shaken")))
            {
                activityBody.text = Glass.Mix.ProcessingTags.Contains("shaken")
                    ? "This drink is already shaken.\nReset the glass to practise again."
                    : "Pour two different ingredients first,\nthen select TRY IT.";
                return;
            }

            ReleaseHands();
            activityRunning = true;
            activityStart.gameObject.SetActive(false);
            switch (activity)
            {
                case Activity.Shake:
                    shakeScene.SetActive(true);
                    shaker.ResetHome();
                    shaking.Begin(!ControllerMode);
                    break;
                case Activity.Fishing:
                    fishingScene.SetActive(true);
                    rod.ResetHome();
                    fishing.Begin();
                    break;
                case Activity.Blood:
                    bloodScene.SetActive(true);
                    blood.Begin();
                    break;
                default:
                    cutRewardEarned = false;
                    cutScene.SetActive(true);
                    Physics.IgnoreCollision(knife.GetComponent<Collider>(), Glass.GetComponent<Collider>());
                    knife.ResetHome();
                    if (!cutting.Begin(activity == Activity.Ice ? CuttingTask.IceBall :
                        activity == Activity.LemonHalf ? CuttingTask.LemonHalf : CuttingTask.LemonSlice))
                        FinishActivity(false, "The cutting board could not start.");
                    break;
            }
        }

        void CompleteCut(string garnish)
        {
            cutRewardEarned = true;
            if (garnish == "ice_ball") Glass.Mix.HasIce = true;
            else AddGarnish(garnish);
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
        }

        void CancelActivity()
        {
            if (!selectedActivity.HasValue) return;
            selectedActivity = null;
            activityRunning = false;
            cutting.Cancel();
            shaking.Cancel();
            fishing.Cancel();
            blood.Cancel();
            cutScene.SetActive(false);
            shakeScene.SetActive(false);
            fishingScene.SetActive(false);
            bloodScene.SetActive(false);
            activityCard.SetActive(false);
            RefreshPatronCard();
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
                ? "Pour two ingredients. Grip the shaker and move it back and forth. Keep the meter in the gold band for three seconds."
                : "Pour two ingredients. Drag the shaker back and forth or alternate Q and E. Keep the meter in gold for three seconds.",
            Activity.LemonHalf or Activity.LemonSlice => ControllerMode
                ? "Grip the knife and draw the blade through the lemon along the dotted guide. Lift between cuts."
                : "Drag the knife through the lemon along the dotted guide. Release and grab again between cuts.",
            Activity.Ice => ControllerMode
                ? "Grip the knife. Shave away the green outer rim and leave the red core intact. Lift between strokes."
                : "Drag the knife across the green rim. Leave the red core intact and release between strokes.",
            Activity.Fishing => ControllerMode
                ? "Grip the rod. Pull the trigger as the needle enters the gold zone. Land five reels to bring in a fish patron."
                : "Press REEL when the needle enters the gold zone. While dragging the rod, Space also reels. Land five reels.",
            _ => ControllerMode
                ? "Point at a drop. Pull the trigger as the shrinking ring reaches its edge to refill the blood bottle."
                : "Click each drop as the shrinking ring reaches its edge to refill the blood bottle."
        };
    }
}
