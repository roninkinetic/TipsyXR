using System;
using System.Collections;
using TipsyXR.Domain;
using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using TipsyXR.Presentation;
using TipsyXR.UI;
using TipsyXR.XR;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;

namespace TipsyXR
{
    /// <summary>Self-contained, meter-scale first playable. Original Godot files are reference only.</summary>
    public sealed partial class BarBootstrap : MonoBehaviour
    {
        public Camera HeadCamera { get; private set; }
        public ExperienceModeController Modes { get; private set; }
        public OrderManager Orders { get; private set; }
        public Transform BarRoot { get; private set; }
        public DrinkVessel Glass { get; private set; }
        public XRHand LeftHand { get; private set; }
        public XRHand RightHand { get; private set; }
        XRHeadPose headsetPose;
        bool built;
        PourBottle ginBottle, bloodBottle;
        Material wood, brass, dark, cream, wheat, paperEdge, spriteMaterial;

        static readonly Color Ink = new Color32(30, 26, 22, 255);
        static readonly Color Paper = new Color32(250, 245, 228, 255);
        static readonly Color Gold = new Color32(224, 179, 84, 255);
        const string Art = "Upstream/Pixel/";
        Font worldFont;
        Material worldFontMaterial;
        bool fontTextureSubscribed;

        void Awake() { BuildWorld(); }

        IEnumerator Start()
        {
            if (!ControllerMode || Modes.PreferredMode != ExperienceMode.Passthrough) yield break;
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!headsetPose.IsTracked && Time.realtimeSinceStartup < deadline) yield return null;
            Modes.ApplyPreferredMode();
        }

        public void BuildWorld()
        {
            if (built) return;
            built = true;
            Application.targetFrameRate = 72;
            QualitySettings.vSyncCount = 0;
            Physics.gravity = new Vector3(0, -9.81f, 0);
            audio = gameObject.AddComponent<BarAudio>();
            wood = Material("Original counter grain", new Color32(219, 189, 151, 255), Resources.Load<Texture2D>(Art + "Environment/Counter"));
            brass = Material("Antique brass", Gold);
            dark = Material("Ink", Ink);
            Texture2D paper = Resources.Load<Texture2D>("Upstream/Paper");
            cream = Material("Receipt paper", Paper, paper);
            wheat = Material("Kraft paper", new Color32(239, 230, 208, 255), paper);
            paperEdge = Material("Paper edge ink", new Color32(93, 66, 44, 255));

            var rig = Child("XR Origin", transform);
            rig.gameObject.SetActive(false);
            var offset = Child("Tracking space", rig);
            var cameraObject = Child("Head Camera", offset);
            cameraObject.tag = "MainCamera";
            HeadCamera = cameraObject.gameObject.AddComponent<Camera>();
            HeadCamera.nearClipPlane = .05f;
            HeadCamera.farClipPlane = 35f;
            HeadCamera.clearFlags = CameraClearFlags.SolidColor;
            HeadCamera.backgroundColor = new Color(.025f, .035f, .045f, 1);
            cameraObject.gameObject.AddComponent<AudioListener>();
            headsetPose = cameraObject.gameObject.AddComponent<XRHeadPose>();
            var origin = rig.gameObject.AddComponent<XROrigin>();
            origin.Camera = HeadCamera;
            origin.CameraFloorOffsetObject = offset.gameObject;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            origin.CameraYOffset = headsetPose.DesktopEyeHeight;
            LeftHand = Hand(offset, XRNode.LeftHand, new Color(.35f, .85f, .7f));
            RightHand = Hand(offset, XRNode.RightHand, new Color(.9f, .65f, .3f));
            var arCamera = cameraObject.gameObject.AddComponent<ARCameraManager>();
            arCamera.enabled = false;
            rig.gameObject.SetActive(true);
            var sessionHost = Child("AR Session", transform).gameObject;
            sessionHost.SetActive(false);
            sessionHost.AddComponent<ARSession>().enabled = false;
            sessionHost.SetActive(true);

            BarRoot = Child("Shared bar - survives mode switches", transform);
            var shell = Child("Immersive room only", BarRoot);
            BarEnvironment.Build(shell);
            BuildStation(BarRoot);
            ReadCheckpoint();

            Modes = gameObject.AddComponent<ExperienceModeController>();
            Modes.Configure(HeadCamera, arCamera, shell.gameObject, BarRoot);
            BuildOnboarding(BarRoot);
            BuildActivityStation(BarRoot);
            BuildMenu(BarRoot);
            BuildShift(BarRoot);
            BuildServiceFeedback(BarRoot);
            if (resumedShift != null)
            {
                FinishMessage("Shift resumed. Your order and drink are ready.");
                resumedShift = null;
            }

            // A preview adapter uses the same semantic hand and drink APIs as XR.
            var simulator = gameObject.AddComponent<DesktopBarSimulator>();
            simulator.View = HeadCamera;
            simulator.Rig = rig;
            simulator.LeftHand = LeftHand;
            simulator.RightHand = RightHand;
        }

        XRHand Hand(Transform trackingSpace, XRNode node, Color color)
        {
            var hand = Child(node.ToString(), trackingSpace);
            var pointer = Child("Pointer", hand).gameObject.AddComponent<LineRenderer>();
            pointer.positionCount = 2;
            pointer.startWidth = .0035f;
            pointer.endWidth = .001f;
            pointer.material = Unlit("Pointer", color);
            pointer.startColor = pointer.endColor = color;
            var controller = hand.gameObject.AddComponent<XRHand>();
            controller.HandNode = node;
            controller.TrackingOrigin = trackingSpace;
            controller.Pointer = pointer;
            controller.GrabRadius = .15f;
            // The authored cursor appears at the tracked hand while it points.
            var sprite = PixelArt(hand, "Tracked sprite hand", Art + "UI/Hand", new Vector3(0, -.012f, .03f), .085f, .085f);
            if (sprite)
            {
                sprite.flipX = node == XRNode.LeftHand;
                sprite.gameObject.AddComponent<CursorArt>().Bind(controller, HeadCamera);
            }
            return controller;
        }

        void BuildStation(Transform root)
        {
            Shape("Reachable counter", PrimitiveType.Cube, root, new Vector3(0, .84f, .8f), new Vector3(2.5f, .12f, .75f), wood);
            Shape("Brass counter edge", PrimitiveType.Cube, root, new Vector3(0, .90f, .45f), new Vector3(2.5f, .012f, .018f), brass);
            Shape("Left leg", PrimitiveType.Cube, root, new Vector3(-1.08f, .39f, .8f), new Vector3(.1f, .78f, .6f), dark);
            Shape("Right leg", PrimitiveType.Cube, root, new Vector3(1.08f, .39f, .8f), new Vector3(.1f, .78f, .6f), dark);

            var glassObject = Child("Glass", root);
            glassObject.localPosition = new Vector3(0, 1.02f, .64f);
            // A flat bottom keeps the prototype cup stable; a capsule would balance on a rounded end.
            var collision = glassObject.gameObject.AddComponent<BoxCollider>();
            collision.size = new Vector3(.116f, .20f, .116f);
            var grab = glassObject.gameObject.AddComponent<Grabbable>();
            grab.AllowRemoteGrab = true;
            stationProps.Add(grab);
            grab.Body.mass = .25f;
            grab.Body.interpolation = RigidbodyInterpolation.Interpolate;
            grab.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var mouth = Child("Mouth", glassObject);
            mouth.localPosition = new Vector3(0, .10f, 0);
            Glass = glassObject.gameObject.AddComponent<DrinkVessel>();
            Glass.Initialize(250, "shot", mouth: mouth);
            Glass.MouthRadius = .056f;
            if (!PixelProp.AddShotGlass(glassObject, HeadCamera, Glass, .182f, .2f, Vector3.zero))
                Debug.LogWarning("TipsyXR shot glass art is missing.");
            grab.CaptureHome();

            string[] ingredients = { "gin", "vodka", "rum", "whiskey", "tequila", "spirit", "blood", "beer" };
            for (int i = 0; i < ingredients.Length; i++)
            {
                float x = i < 4 ? -.53f - i * .15f : .53f + (i - 4) * .15f;
                Bottle(root, ingredients[i], new Vector3(x, 1.06f, .86f));
            }
            foreach (var prop in stationProps)
            {
                prop.Acquired += UpdateStationContacts;
                prop.Released += UpdateStationContacts;
            }

            var orderBoard = Child("Order ticket", root);
            orderBoard.localPosition = new Vector3(.48f, 1.49f, 1.29f);
            orderBoard.localRotation = Quaternion.Euler(0, -11, 0);
            Card(orderBoard, "Order ticket paper", new Vector2(.55f, .40f), cream);
            Text("Ticket title", orderBoard, new Vector3(-.051f, .153f, -.017f), "ORDER TICKET", .052f, Ink);
            Shape("Ticket rule", PrimitiveType.Cube, orderBoard, new Vector3(0, .118f, -.013f), new Vector3(.45f, .002f, .001f), paperEdge, false);
            PixelArt(orderBoard, "Tip coin", Art + "UI/Coin", new Vector3(.205f, -.140f, -.02f), .063f, .063f);
            Orders = gameObject.AddComponent<OrderManager>();
            Orders.Display = Text("Order", orderBoard, new Vector3(-.226f, .090f, -.019f), "", .034f, Ink, TextAnchor.UpperLeft);
            Orders.PatronDisplay = Text("Patron name", orderBoard, new Vector3(.178f, .151f, -.019f), "", .038f, Ink);
            Orders.StartGinTutorial();

            var serve = Shape("Serve zone", PrimitiveType.Cube, root, new Vector3(.38f, .94f, .64f), new Vector3(.24f, .07f, .23f), wheat);
            serve.GetComponent<Renderer>().enabled = false;
            serviceZone = serve.AddComponent<ServeZone>();
            serviceZone.Orders = Orders;
            audio.WatchGlass(grab);
            audio.WatchOrders(Orders, serve.transform);
            var coaster = Child("Serving ticket", root);
            coaster.localPosition = new Vector3(.38f, .911f, .64f);
            coaster.localRotation = Quaternion.Euler(90, 0, 0);
            Card(coaster, "Serving paper", new Vector2(.23f, .205f), wheat);
            serveLabel = Text("Serve label", coaster, new Vector3(.015f, -.065f, -.014f), "SERVE", .047f, Ink);
            PixelArt(coaster, "Serve arrow", Art + "UI/Green_Arrow", new Vector3(0, .04f, -.018f), .041f, .048f);
            BuildPatron(root);
        }

        void Bottle(Transform parent, string id, Vector3 position)
        {
            var bottle = Child(id + " bottle", parent);
            bottle.localPosition = position;
            var color = DrinkVessel.IngredientColor(id);
            var collider = bottle.gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(.086f, .28f, .086f);
            var grab = bottle.gameObject.AddComponent<Grabbable>();
            grab.AllowRemoteGrab = true;
            stationProps.Add(grab);
            grab.Body.mass = .4f;
            grab.Body.centerOfMass = new Vector3(0, -.05f, 0);
            grab.Body.interpolation = RigidbodyInterpolation.Interpolate;
            grab.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var spout = Child("Spout", bottle);
            spout.localPosition = new Vector3(0, .18f, 0);
            if (!PixelProp.AddBottle(bottle, HeadCamera, id, .135f, .29f, new Vector3(0, .01f, 0), spout))
                Debug.LogWarning("Missing TipsyXR bottle art: " + id);
            var pour = bottle.gameObject.AddComponent<PourBottle>();
            shelfBottles.Add(pour);
            pour.IngredientId = id;
            pour.Spout = spout;
            pour.StreamColor = color;
            if (id == "gin") ginBottle = pour;
            if (id == "blood")
            {
                bloodBottle = pour;
                pour.RemainingMl = 450f;
            }
            audio.WatchBottle(pour);
            grab.CaptureHome();
        }

        void BuildMenu(Transform root)
        {
            var brand = PixelArt(root, "Original title sign", Art + "UI/Game_Title_Asset",
                new Vector3(-.78f, 1.87f, 1.45f), .58f, .34f);
            if (brand) brand.transform.localRotation = Quaternion.Euler(0, 15, 0);

            var panel = Child("Shift card", root);
            panel.localPosition = new Vector3(-.74f, 1.38f, 1.19f);
            panel.localRotation = Quaternion.Euler(0, 16, 0);
            Card(panel, "Shift card paper", new Vector2(.43f, .55f), cream);
            Text("Shift label", panel, new Vector3(0, .230f, -.017f), "BAR SETUP", .045f, Ink);
            modeStatus = Text("Active mode", panel, new Vector3(0, .174f, -.017f), "", .033f, Ink);
            Button(panel, "IMMERSIVE VR", new Vector3(0, .113f, -.02f), () => Modes.SetMode(ExperienceMode.Immersive), .354f, .066f);
            Button(panel, "PASSTHROUGH", new Vector3(0, .036f, -.02f), () => Modes.SetMode(ExperienceMode.Passthrough), .354f, .066f);
            Button(panel, "PLACE BAR", new Vector3(0, -.041f, -.02f), Recenter, .354f, .066f);
            Button(panel, "LOWER", new Vector3(-.093f, -.116f, -.02f), () => AdjustHeight(-.05f), .168f, .058f);
            Button(panel, "RAISE", new Vector3(.093f, -.116f, -.02f), () => AdjustHeight(.05f), .168f, .058f);
            Button(panel, "AUDIO", new Vector3(-.093f, -.190f, -.02f), ToggleAudioSettings, .168f, .057f, BarAudio.Cue.Pause);
            Button(panel, "RESTOCK", new Vector3(.093f, -.190f, -.02f), RestockStation, .168f, .057f);
            BuildAudioSettings(root);

            var instruction = ControllerMode
                ? "Point + grip to grab  /  Tilt to pour  /  Trigger to select"
                : "Drag to grab  /  Hold T to pour  /  Click to select";
            Text("Instructions", root, new Vector3(-.24f, .895f, .417f), instruction, .026f, Paper);

            var actions = Child("Bar tools tabs", root);
            actions.localPosition = new Vector3(.92f, 1.33f, 1.13f);
            actions.localRotation = Quaternion.Euler(0, -19, 0);
            Card(actions, "Bar tools card", new Vector2(.34f, .43f), cream);
            Text("Tools title", actions, new Vector3(0, .169f, -.016f), "BAR TOOLS", .037f, Ink);
            nextOrderButton = Button(actions, "NEXT ORDER", new Vector3(0, .104f, -.02f), NextRecipe, .265f, .054f);
            Button(actions, "RESET DRINK", new Vector3(0, .040f, -.02f), ResetDrink, .265f, .054f);
            finishDrawer = BuildGarnishCard(root);
            Button(actions, "FINISHES", new Vector3(0, -.024f, -.02f), ToggleFinishes, .265f, .054f);
            Button(actions, "MINIGAMES", new Vector3(0, -.088f, -.02f), ToggleActivityMenu, .265f, .054f);
            Button(actions, "GUIDE", new Vector3(-.071f, -.152f, -.02f), ToggleGuide, .127f, .054f);
            Button(actions, "RECIPES", new Vector3(.071f, -.152f, -.02f), ToggleRecipeBook, .143f, .054f);
            BuildRecipeBook(root);
        }

        GameObject BuildGarnishCard(Transform root)
        {
            var tray = Child("Finish controls", root);
            tray.localPosition = new Vector3(.91f, 1.71f, 1.14f);
            tray.localRotation = Quaternion.Euler(0, -19, 0);
            Card(tray, "Finish card paper", new Vector2(.43f, .45f), cream);
            Text("Finish title", tray, new Vector3(0, .184f, -.018f), "DRINK FINISHES", .03f, Ink);

            Garnish(tray, "CHERRY", "cherry", 0, 0);
            Garnish(tray, "OLIVE", "olive", 1, 0);
            Garnish(tray, "HERB", "herb", 0, 1);
            Garnish(tray, "LEMON", "lemon_whole", 1, 1);
            FinishButton(tray, "CUT HALF", "lemon_half", 0, 2, () => OpenActivity(Activity.LemonHalf));
            FinishButton(tray, "CUT SLICE", "lemon_sliced", 1, 2, () => OpenActivity(Activity.LemonSlice));
            FinishButton(tray, "SHAVE ICE", "ice_ball", 0, 3, () => OpenActivity(Activity.Ice));
            FinishButton(tray, "ICE", "ice", 1, 3, () =>
            {
                Glass.Mix.HasIce = !Glass.Mix.HasIce;
                FinishMessage(Glass.Mix.HasIce ? "Ice added" : "Ice removed");
            });
            FinishButton(tray, "SHAKE", "shaker", 0, 4, () => OpenActivity(Activity.Shake));
            FinishButton(tray, "SPECTRAL", null, 1, 4, () => AddProcessing("spectral"));
            Button(tray, "CLEAR FINISHES", new Vector3(0, -.171f, -.02f), () =>
            {
                Glass.Mix.Garnishes.Clear();
                Glass.Mix.ProcessingTags.Clear();
                Glass.Mix.HasIce = false;
                FinishMessage("Finishes cleared");
            }, .37f, .048f);
            tray.gameObject.SetActive(false);
            return tray.gameObject;
        }

        void Garnish(Transform tray, string label, string id, int column, int row) =>
            FinishButton(tray, label, id, column, row, () => AddGarnish(id));

        void FinishButton(Transform tray, string label, string artName, int column, int row, Action action)
        {
            var position = new Vector3(column == 0 ? -.095f : .095f, .126f - .057f * row, -.02f);
            var button = Button(tray, label, position, action, .177f, .049f);
            if (artName == null) return;
            PixelArt(button.transform, artName, Art + "Garnishes/" + artName, new Vector3(-.066f, 0, -.011f), .032f, .032f);
            button.label.transform.localPosition += Vector3.right * .014f;
        }

        void AddGarnish(string id)
        {
            if (Glass.Mix.Garnishes.Count >= 10) { FinishMessage("Maximum 10 garnish pieces reached"); return; }
            Glass.Mix.Garnishes.Add(id);
            FinishMessage(id.Replace('_', ' ') + " added (" + Glass.Mix.Garnishes.Count + " garnish pieces)");
        }

        void AddProcessing(string tag)
        {
            Glass.Mix.ProcessingTags.Add(tag);
            FinishMessage(tag + " applied");
        }

        void NextRecipe()
        {
            if (patronTutorial.Stage == PatronStage.Complete)
            {
                patronTutorial.Continue();
                return;
            }
            if (patronTutorial.Visible)
            {
                FinishMessage("Finish Shark's lesson or select Skip.");
                return;
            }
            AdvancePatron();
        }

        void Recenter()
        {
            CancelActivity();
            ReleaseHands();
            Modes.RecenterBar();
            ReturnPropsHome();
        }

        void AdjustHeight(float amount)
        {
            CancelActivity();
            ReleaseHands();
            Modes.AdjustBarHeight(amount);
            ReturnPropsHome();
        }

        void ReleaseHands() { LeftHand.ReleaseHeld(false); RightHand.ReleaseHeld(false); }

        public void ResetStation()
        {
            CancelActivity();
            ReleaseHands();
            Glass.ClearDrink();
            ReturnPropsHome();
            RefillHouseBottles();
        }

        void ReturnPropsHome()
        {
            foreach (var item in stationProps) item.ResetHome();
        }

        WorldButton Button(Transform parent, string title, Vector3 position, Action action, float width, float height,
            BarAudio.Cue cue = BarAudio.Cue.Click)
        {
            var face = Child(title, parent);
            face.localPosition = position;
            var collider = face.gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(width, height, .016f);
            Card(face, "Button paper", new Vector2(width, height), wheat, .004f);
            var button = face.gameObject.AddComponent<WorldButton>();
            button.label = Text(title + " label", face, new Vector3(0, 0, -.013f), title, Mathf.Min(.043f, height * .73f), Ink);
            button.onSelected = () =>
            {
                audio?.Play(cue);
                action();
            };
            return button;
        }

        void Card(Transform root, string name, Vector2 size, Material paper, float border = .009f)
        {
            Shape(name + " edge", PrimitiveType.Cube, root, Vector3.zero, new Vector3(size.x, size.y, .011f), paperEdge, false);
            Shape(name, PrimitiveType.Cube, root, new Vector3(0, 0, -.006f), new Vector3(size.x - border * 2, size.y - border * 2, .002f), paper, false);
        }

        SpriteRenderer PixelArt(Transform parent, string name, string path, Vector3 position, float width, float height)
        {
            var texture = Resources.Load<Texture2D>(path);
            if (!texture) return null;
            var crop = PixelPresentation.VisibleRect(texture);
            var art = Child(name, parent);
            art.localPosition = position;
            var renderer = art.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = Sprite.Create(texture, crop, new Vector2(.5f, .5f), Mathf.Max(crop.width / width, crop.height / height));
            if (!spriteMaterial) spriteMaterial = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            renderer.sharedMaterial = spriteMaterial;
            return renderer;
        }

        static Transform Child(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static GameObject Shape(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) { var c = go.GetComponent<Collider>(); c.enabled = false; }
            return go;
        }

        TextMesh Text(string name, Transform parent, Vector3 position, string value, float size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            EnsureWorldFont();
            worldFont.RequestCharactersInTexture(value, 64, FontStyle.Normal);
            RefreshWorldFontAtlas(worldFont);
            var node = Child(name, parent);
            node.localPosition = position;
            var text = node.gameObject.AddComponent<TextMesh>();
            text.text = value;
            text.font = worldFont;
            text.fontSize = 64;
            // TextMesh glyph vertices scale with fontSize / 10. Keep the requested
            // meter-scale height independent of the 64px rasterization resolution.
            text.characterSize = size * 10f / text.fontSize;
            text.anchor = anchor;
            text.alignment = anchor == TextAnchor.UpperLeft ? TextAlignment.Left : TextAlignment.Center;
            text.color = color;
            node.GetComponent<MeshRenderer>().sharedMaterial = worldFontMaterial;
            return text;
        }

        void EnsureWorldFont()
        {
            if (!worldFont)
                worldFont = Resources.Load<Font>(Art + "Fonts/Merchant Copy") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!worldFontMaterial)
            {
                var shader = Shader.Find("TipsyXR/WorldText");
                if (!shader) throw new InvalidOperationException("TipsyXR/WorldText shader was not included in the build.");
                worldFontMaterial = new Material(shader)
                {
                    name = "TipsyXR world font atlas",
                    color = Color.white,
                    enableInstancing = true
                };
            }
            if (!fontTextureSubscribed)
            {
                Font.textureRebuilt += RefreshWorldFontAtlas;
                fontTextureSubscribed = true;
            }
        }

        void RefreshWorldFontAtlas(Font rebuiltFont)
        {
            if (rebuiltFont == worldFont && worldFontMaterial && worldFont && worldFont.material)
                worldFontMaterial.mainTexture = worldFont.material.mainTexture;
        }

        void OnDestroy()
        {
            if (fontTextureSubscribed)
            {
                Font.textureRebuilt -= RefreshWorldFontAtlas;
                fontTextureSubscribed = false;
            }
            if (worldFontMaterial)
            {
                if (Application.isPlaying) Destroy(worldFontMaterial);
                else DestroyImmediate(worldFontMaterial);
                worldFontMaterial = null;
            }
            if (spriteMaterial) Destroy(spriteMaterial);
        }

        static Material Material(string name, Color color, Texture2D texture = null)
        {
            var material = new Material(Shader.Find("TipsyXR/StationColor"));
            material.name = name;
            material.color = color;
            material.mainTexture = texture ? texture : Texture2D.whiteTexture;
            return material;
        }

        static Material Unlit(string name, Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
            material.name = name;
            material.color = color;
            material.mainTexture = Texture2D.whiteTexture;
            return material;
        }

        static string Wrap(string text, int width)
        {
            var result = new System.Text.StringBuilder();
            foreach (var line in text.Split('\n'))
            {
                if (result.Length > 0) result.Append('\n');
                int length = 0;
                foreach (var word in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (length > 0 && length + 1 + word.Length > width)
                    {
                        result.Append('\n');
                        length = 0;
                    }
                    if (length > 0) { result.Append(' '); length++; }
                    result.Append(word);
                    length += word.Length;
                }
            }
            return result.ToString();
        }
    }
}
