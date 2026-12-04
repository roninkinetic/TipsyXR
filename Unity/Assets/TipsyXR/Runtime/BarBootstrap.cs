using System;
using TipsyXR.Domain;
using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using TipsyXR.UI;
using TipsyXR.XR;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;

namespace TipsyXR
{
    /// <summary>Self-contained, meter-scale first playable. Original Godot files are reference only.</summary>
    public sealed class BarBootstrap : MonoBehaviour
    {
        public Camera HeadCamera { get; private set; }
        public ExperienceModeController Modes { get; private set; }
        public OrderManager Orders { get; private set; }
        public Transform BarRoot { get; private set; }
        public DrinkVessel Glass { get; private set; }
        public XRHand LeftHand { get; private set; }
        public XRHand RightHand { get; private set; }
        bool built;
        TextMesh status;
        int recipeIndex = -1;
        Material wood, brass, dark, mint, cream;
        Font worldFont;
        Material worldFontMaterial;
        bool fontTextureSubscribed;

        void Awake() { BuildWorld(); }

        public void BuildWorld()
        {
            if (built) return;
            built = true;
            Application.targetFrameRate = 72;
            QualitySettings.vSyncCount = 0;
            Physics.gravity = new Vector3(0, -9.81f, 0);
            wood = Material("Oiled walnut", new Color(.17f, .075f, .035f));
            brass = Material("Brass", new Color(.65f, .42f, .12f), .65f);
            dark = Material("Ink", new Color(.025f, .045f, .05f));
            mint = Material("Mint", new Color(.28f, .8f, .62f));
            cream = Material("Paper", new Color(.95f, .89f, .72f));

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
            cameraObject.gameObject.AddComponent<XRHeadPose>();
            var origin = rig.gameObject.AddComponent<XROrigin>();
            origin.Camera = HeadCamera;
            origin.CameraFloorOffsetObject = offset.gameObject;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            origin.CameraYOffset = 0;
            LeftHand = Hand(offset, XRNode.LeftHand, new Color(.35f, .85f, .7f));
            RightHand = Hand(offset, XRNode.RightHand, new Color(.9f, .65f, .3f));
            var arCamera = cameraObject.gameObject.AddComponent<ARCameraManager>();
            arCamera.enabled = false;
            rig.gameObject.SetActive(true);
            var session = Child("AR Session", transform).gameObject.AddComponent<ARSession>();
            session.enabled = Application.isMobilePlatform || XRSettings.isDeviceActive;

            BarRoot = Child("Shared bar - survives mode switches", transform);
            var shell = Child("Immersive room only", BarRoot);
            BuildRoom(shell);
            BuildStation(BarRoot);

            Modes = gameObject.AddComponent<ExperienceModeController>();
            Modes.Configure(HeadCamera, arCamera, shell.gameObject, BarRoot);
            BuildMenu(BarRoot);
            Modes.StatusChanged += message => status.text = Wrap(message, 62);
            status.text = "Choose your experience below.\n" +
                (Modes.PreferredMode == ExperienceMode.Passthrough ? "Last choice: Mixed Reality" : "Last choice: Immersive VR");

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
            var visual = Shape("Controller", PrimitiveType.Sphere, hand, Vector3.zero,
                Vector3.one * .07f, Material(node + " tint", color), false);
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
            return controller;
        }

        void BuildRoom(Transform shell)
        {
            var upstream = Resources.Load<GameObject>("Upstream/bar");
            if (upstream != null)
            {
                var room = Instantiate(upstream, shell);
                room.name = "Original bar art (static conversion)";
                room.transform.localPosition = Vector3.zero;
                room.transform.localScale = Vector3.one * .72f;
                foreach (var renderer in room.GetComponentsInChildren<Renderer>())
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        var old = materials[i];
                        var replacement = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                        replacement.name = old ? old.name : "Bar";
                        replacement.color = old ? old.color : Color.gray;
                        replacement.mainTexture = Texture2D.whiteTexture;
                        if (old && old.mainTexture) replacement.mainTexture = old.mainTexture;
                        materials[i] = replacement;
                    }
                    renderer.sharedMaterials = materials;
                }
            }
            Shape("Floor", PrimitiveType.Cube, shell, new Vector3(0, -.06f, 1), new Vector3(8, .1f, 8), dark);
            Shape("Back wall", PrimitiveType.Cube, shell, new Vector3(0, 1.8f, 4.6f), new Vector3(8, 3.6f, .15f), wood);
            var light = Child("Warm room light", shell).gameObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1, .87f, .68f);
            light.intensity = 1.2f;
            light.transform.localRotation = Quaternion.Euler(45, -25, 0);
            light.shadows = LightShadows.None;
            // Shared task lighting stays on when the room is hidden in passthrough.
            var taskLight = Child("Bar task light", BarRoot).gameObject.AddComponent<Light>();
            taskLight.type = LightType.Directional;
            taskLight.color = new Color(.75f, .9f, 1);
            taskLight.intensity = .6f;
            taskLight.transform.localRotation = Quaternion.Euler(65, 150, 0);
            RenderSettings.ambientLight = new Color(.35f, .35f, .35f);
        }

        void BuildStation(Transform root)
        {
            Shape("Reachable counter", PrimitiveType.Cube, root, new Vector3(0, .84f, .8f), new Vector3(2.5f, .12f, .75f), wood);
            Shape("Brass counter edge", PrimitiveType.Cube, root, new Vector3(0, .90f, .45f), new Vector3(2.5f, .012f, .018f), brass);
            Shape("Left leg", PrimitiveType.Cube, root, new Vector3(-1.08f, .39f, .8f), new Vector3(.1f, .78f, .6f), dark);
            Shape("Right leg", PrimitiveType.Cube, root, new Vector3(1.08f, .39f, .8f), new Vector3(.1f, .78f, .6f), dark);
            Shape("Work mat", PrimitiveType.Cube, root, new Vector3(0, .907f, .7f), new Vector3(.68f, .015f, .4f), dark);

            var glassObject = Child("Glass", root);
            glassObject.localPosition = new Vector3(0, 1.02f, .64f);
            // A flat bottom keeps the prototype cup stable; a capsule would balance on a rounded end.
            var collision = glassObject.gameObject.AddComponent<BoxCollider>();
            collision.size = new Vector3(.116f, .20f, .116f);
            var grab = glassObject.gameObject.AddComponent<Grabbable>();
            grab.Body.mass = .25f;
            grab.Body.interpolation = RigidbodyInterpolation.Interpolate;
            grab.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Shape("Glass base", PrimitiveType.Cylinder, glassObject, new Vector3(0, -.09f, 0), new Vector3(.12f, .012f, .12f), brass, false);
            // Open-top ring mesh provides real depth rather than a camera-facing sprite.
            var walls = Child("Glass walls", glassObject).gameObject;
            walls.AddComponent<MeshFilter>().sharedMesh = CupMesh(.06f, .052f, .2f);
            walls.AddComponent<MeshRenderer>().sharedMaterial = Material("Ceramic", new Color(.7f, .86f, .83f));
            var fill = Shape("Liquid", PrimitiveType.Cylinder, glassObject, new Vector3(0, -.005f, 0), new Vector3(.101f, .083f, .101f), mint, false);
            var mouth = Child("Mouth", glassObject);
            mouth.localPosition = new Vector3(0, .10f, 0);
            Glass = glassObject.gameObject.AddComponent<DrinkVessel>();
            Glass.Initialize(250, "shot", fill.transform, mouth);
            Glass.MouthRadius = .056f;
            glassObject.gameObject.AddComponent<ShakeGesture>();
            grab.CaptureHome();

            string[] ingredients = { "gin", "vodka", "rum", "whiskey", "tequila", "spirit", "blood", "beer" };
            for (int i = 0; i < ingredients.Length; i++)
            {
                float x = i < 4 ? -.53f - i * .15f : .53f + (i - 4) * .15f;
                Bottle(root, ingredients[i], new Vector3(x, 1.06f, .86f));
            }

            var orderBoard = Child("Order board", root);
            orderBoard.localPosition = new Vector3(0, 1.5f, 1.35f);
            Shape("Paper", PrimitiveType.Cube, orderBoard, Vector3.zero, new Vector3(1.2f, .55f, .03f), cream, false);
            Orders = gameObject.AddComponent<OrderManager>();
            Orders.Display = Text("Order", orderBoard, new Vector3(-.55f, .22f, -.025f), "", .027f, new Color(.04f, .075f, .08f), TextAnchor.UpperLeft);
            Orders.StartGinTutorial();

            var serve = Shape("Serve zone", PrimitiveType.Cube, root, new Vector3(.38f, .94f, .64f), new Vector3(.24f, .07f, .23f), mint);
            var zone = serve.AddComponent<ServeZone>();
            zone.Orders = Orders;
            Text("Serve label", root, new Vector3(.38f, .993f, .58f), "SERVE", .024f, Color.white).transform.localRotation = Quaternion.Euler(75, 0, 0);
            var scottTexture = Resources.Load<Texture2D>("Upstream/Scott");
            if (scottTexture)
            {
                var customer = Child("Scott - upstream artwork", root);
                customer.localPosition = new Vector3(-.9f, 1.48f, 1.8f);
                var sprite = customer.gameObject.AddComponent<SpriteRenderer>();
                sprite.sprite = Sprite.Create(scottTexture, new Rect(0, 0, scottTexture.width, scottTexture.height), new Vector2(.5f, .5f), scottTexture.height / .85f);
                sprite.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default"));
                customer.localRotation = Quaternion.Euler(0, 180, 0);
            }
        }

        void Bottle(Transform parent, string id, Vector3 position)
        {
            var bottle = Child(id + " bottle", parent);
            bottle.localPosition = position;
            var color = DrinkVessel.IngredientColor(id);
            var material = Material(id, color * .65f + new Color(.03f, .03f, .03f));
            var collider = bottle.gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(.086f, .28f, .086f);
            var grab = bottle.gameObject.AddComponent<Grabbable>();
            grab.Body.mass = .4f;
            grab.Body.centerOfMass = new Vector3(0, -.05f, 0);
            grab.Body.interpolation = RigidbodyInterpolation.Interpolate;
            grab.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Shape("Body", PrimitiveType.Cylinder, bottle, Vector3.zero, new Vector3(.08f, .105f, .08f), material, false);
            Shape("Neck", PrimitiveType.Cylinder, bottle, new Vector3(0, .13f, 0), new Vector3(.035f, .04f, .035f), brass, false);
            var label = Text("Label", bottle, new Vector3(0, 0, -.043f), id.ToUpperInvariant(), .013f, Color.white);
            var spout = Child("Spout", bottle);
            spout.localPosition = new Vector3(0, .18f, 0);
            var pour = bottle.gameObject.AddComponent<PourBottle>();
            pour.IngredientId = id;
            pour.Spout = spout;
            pour.StreamColor = color;
            grab.CaptureHome();
        }

        void BuildMenu(Transform root)
        {
            var panel = Child("Experience controls", root);
            panel.localPosition = new Vector3(-.83f, 1.4f, .9f);
            Shape("Panel", PrimitiveType.Cube, panel, Vector3.zero, new Vector3(.58f, .71f, .035f), dark, false);
            Text("Brand", panel, new Vector3(0, .27f, -.024f), "TIPSY / XR", .035f, new Color(.95f, .8f, .43f));
            Button(panel, "IMMERSIVE VR", new Vector3(0, .16f, -.035f), () => Modes.SetMode(ExperienceMode.Immersive));
            Button(panel, "MIXED REALITY", new Vector3(0, .065f, -.035f), () => Modes.SetMode(ExperienceMode.Passthrough));
            Button(panel, "PLACE BAR HERE", new Vector3(0, -.03f, -.035f), Recenter);
            Button(panel, "LOWER", new Vector3(-.135f, -.125f, -.035f), () => AdjustHeight(-.05f), .24f);
            Button(panel, "RAISE", new Vector3(.135f, -.125f, -.035f), () => AdjustHeight(.05f), .24f);
            Button(panel, "RESET DRINK", new Vector3(0, -.22f, -.035f), ResetStation);
            status = Text("Status", root, new Vector3(0, 2.02f, 1.4f), "", .023f, Color.white);
            Text("Title", root, new Vector3(0, 2.2f, 1.6f), "TIPSY XR", .07f, new Color(.97f, .8f, .46f));
            Text("Instructions", root, new Vector3(0, 1.12f, .39f),
                "GRIP: hold / TILT: pour / TRIGGER: select\nDesktop: drag LMB / hold T: tilt / wheel: reach / RMB: look", .015f, Color.white);
            Button(root, "NEXT RECIPE", new Vector3(.9f, 1.75f, .9f), NextRecipe, .61f);
            Text("Finish shortcuts heading", root, new Vector3(.9f, 1.86f, .9f),
                "PROTOTYPE FINISH SHORTCUTS", .019f, Color.white);
            Button(root, "ICE ON / OFF", new Vector3(.735f, 1.63f, .9f), () =>
            {
                Glass.Mix.HasIce = !Glass.Mix.HasIce;
                FinishMessage("Ice " + (Glass.Mix.HasIce ? "added" : "removed"));
            }, .30f);
            Button(root, "SHAKEN", new Vector3(1.065f, 1.63f, .9f), () => AddProcessing("shaken"), .30f);
            Button(root, "+ CHERRY", new Vector3(.735f, 1.52f, .9f), () => AddGarnish("cherry"), .30f);
            Button(root, "+ OLIVE", new Vector3(1.065f, 1.52f, .9f), () => AddGarnish("olive"), .30f);
            Button(root, "+ LEMON HALF", new Vector3(.735f, 1.41f, .9f), () => AddGarnish("lemon_half"), .30f);
            Button(root, "+ LEMON SLICE", new Vector3(1.065f, 1.41f, .9f), () => AddGarnish("lemon_sliced"), .30f);
            Button(root, "+ HERB", new Vector3(.735f, 1.30f, .9f), () => AddGarnish("herb"), .30f);
            Button(root, "+ LEMON WHOLE", new Vector3(1.065f, 1.30f, .9f), () => AddGarnish("lemon_whole"), .30f);
            Button(root, "+ ICE BALL", new Vector3(.735f, 1.19f, .9f), () => AddGarnish("ice_ball"), .30f);
            Button(root, "SPECTRAL", new Vector3(1.065f, 1.19f, .9f), () => AddProcessing("spectral"), .30f);
            Button(root, "CLEAR FINISHES", new Vector3(.9f, 1.08f, .9f), () =>
            {
                Glass.Mix.Garnishes.Clear();
                Glass.Mix.ProcessingTags.Clear();
                Glass.Mix.HasIce = false;
                FinishMessage("Finishes cleared; liquids retained");
            }, .61f);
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

        void FinishMessage(string message)
        {
            status.text = "Prototype finish shortcut: " + message + ".\nPhysical garnish and tool minigames are not ported yet.";
        }

        void NextRecipe()
        {
            var recipes = RecipeCatalog.All;
            recipeIndex = (recipeIndex + 1) % recipes.Count;
            Glass.ClearDrink();
            Orders.SetRecipe(recipes[recipeIndex]);
        }

        void Recenter()
        {
            ReleaseHands();
            Modes.RecenterBar();
            ReturnPropsHome();
        }

        void AdjustHeight(float amount)
        {
            ReleaseHands();
            Modes.AdjustBarHeight(amount);
            ReturnPropsHome();
        }

        void ReleaseHands() { LeftHand.ReleaseHeld(false); RightHand.ReleaseHeld(false); }

        public void ResetStation()
        {
            ReleaseHands();
            Glass.ClearDrink();
            ReturnPropsHome();
            foreach (var bottle in BarRoot.GetComponentsInChildren<PourBottle>()) bottle.Refill();
        }

        void ReturnPropsHome()
        {
            foreach (var item in BarRoot.GetComponentsInChildren<Grabbable>()) item.ResetHome();
        }

        WorldButton Button(Transform parent, string title, Vector3 position, Action action, float width = .51f)
        {
            var buttonObject = Shape(title, PrimitiveType.Cube, parent, position, new Vector3(width, .075f, .025f), mint);
            // Keep text dimensions independent of the scaled collider mesh.
            var label = Text(title + " text", parent, position + new Vector3(0, 0, -.018f), title, .021f, new Color(.02f, .08f, .065f));
            var button = buttonObject.AddComponent<WorldButton>();
            button.label = label;
            button.onSelected = action;
            return button;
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
            if (!worldFont) worldFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
        }

        static Material Material(string name, Color color, float metallic = 0)
        {
            var material = new Material(Shader.Find("TipsyXR/StationColor"));
            material.name = name;
            material.color = color;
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

        static Mesh CupMesh(float outer, float inner, float height)
        {
            const int segments = 24;
            var vertices = new Vector3[segments * 4];
            var triangles = new int[segments * 18];
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2 / segments;
                var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                vertices[i * 4] = direction * outer - Vector3.up * height / 2;
                vertices[i * 4 + 1] = direction * outer + Vector3.up * height / 2;
                vertices[i * 4 + 2] = direction * inner + Vector3.up * height / 2;
                vertices[i * 4 + 3] = direction * inner - Vector3.up * height / 2;
                int a = i * 4, b = ((i + 1) % segments) * 4, t = i * 18;
                int[] face = { a, a + 1, b + 1, a, b + 1, b, a + 1, a + 2, b + 2, a + 1, b + 2, b + 1, a + 2, a + 3, b + 3, a + 2, b + 3, b + 2 };
                Array.Copy(face, 0, triangles, t, face.Length);
            }
            var mesh = new Mesh { name = "Low polygon open glass", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static string Wrap(string text, int width)
        {
            var words = text.Split(' ');
            var result = new System.Text.StringBuilder();
            int length = 0;
            foreach (var word in words)
            {
                if (length + word.Length > width) { result.Append('\n'); length = 0; }
                result.Append(word).Append(' ');
                length += word.Length + 1;
            }
            return result.ToString().Trim();
        }
    }
}
