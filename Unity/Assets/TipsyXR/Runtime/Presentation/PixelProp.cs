using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using UnityEngine;
using UnityEngine.Rendering;

namespace TipsyXR.Presentation
{
    /// <summary>
    /// Draws original prop art on one plane shared by both eyes. When a held
    /// prop is seen end-on, the art turns about its opening to stay readable.
    /// </summary>
    public sealed class PixelProp : MonoBehaviour
    {
        const string ArtRoot = "Upstream/Pixel/";
        const int MaximumLiquidLayers = 8;
        const float RollSpeed = 540f;
        static readonly int ArtTextureId = Shader.PropertyToID("_MainTex");
        static readonly int ArtRectId = Shader.PropertyToID("_ArtRect");
        static readonly int GlassTextureId = Shader.PropertyToID("_GlassTex");
        static readonly int HasGlassId = Shader.PropertyToID("_HasGlass");
        static readonly int FillLineId = Shader.PropertyToID("_FillLine");
        static readonly int LiquidColorId = Shader.PropertyToID("_LiquidColor");
        static readonly int LiquidLayersId = Shader.PropertyToID("_LiquidLayers");
        static readonly int LiquidLayerCountId = Shader.PropertyToID("_LiquidLayerCount");
        static readonly int SpectralId = Shader.PropertyToID("_Spectral");
        static readonly int WriteDepthId = Shader.PropertyToID("_WriteDepth");

        Camera viewer;
        Grabbable grab;
        Vector3 openingAnchor;
        Mesh quad;
        Material material;
        MeshRenderer rendererForArt;
        MaterialPropertyBlock artProperties;
        PropGuidanceGlow guidanceGlow;
        DrinkVessel vessel;
        Vector4[] liquidLayers;
        float shownFill = -1f;
        Color shownColor;
        int shownLayerCount;
        bool shownSpectral;
        bool wasHeld;

        public static bool AddBottle(Transform body, Camera viewer, string ingredientId, float width,
            float height, Vector3 localCenter, Transform spout = null)
        {
            var texture = Resources.Load<Texture2D>(ArtRoot + "Bottles/" + ingredientId);
            if (!texture) return false;

            BottleFrame(ingredientId, texture, out RectInt crop, out Vector2 opening);
            float metresPerPixel = Mathf.Min(width / crop.width, height / crop.height);
            float visibleWidth = crop.width * metresPerPixel;
            float visibleHeight = crop.height * metresPerPixel;
            float artworkBottom = localCenter.y - height * .5f;

            // Keep the opening on the physical spout's local-Y axis as the art yaws.
            localCenter.x += (crop.center.x - opening.x) * metresPerPixel;
            localCenter.y = artworkBottom + visibleHeight * .5f;
            float openingHeight = artworkBottom + (crop.yMax - opening.y) * metresPerPixel;
            var prop = Create(body, viewer, texture, crop, visibleWidth, visibleHeight, localCenter, "Bottle sprite");
            if (!prop) return false;
            prop.openingAnchor = new Vector3(0f, openingHeight, localCenter.z);
            // The bottle source art has only transparent and fully opaque pixels.
            prop.material.SetFloat(WriteDepthId, 1f);
            prop.material.renderQueue = (int)RenderQueue.AlphaTest;
            prop.material.SetOverrideTag("RenderType", "TransparentCutout");
            if (spout && spout.parent == body)
            {
                var openingPosition = spout.localPosition;
                openingPosition.y = openingHeight;
                spout.localPosition = openingPosition;
            }
            prop.FaceViewer();
            return true;
        }

        public static bool AddShotGlass(Transform body, Camera viewer, DrinkVessel vessel,
            float width, float height, Vector3 localCenter)
        {
            var outline = Resources.Load<Texture2D>(ArtRoot + "Cups/inside_shot_glass");
            var sheen = Resources.Load<Texture2D>(ArtRoot + "Cups/outside_shot_glass");
            if (!outline || !sheen || !vessel) return false;

            // Both source layers share the same 73 × 89 grid. Trim only their
            // common transparent padding so the outline and sheen stay aligned.
            var crop = new RectInt(0, 10, 73, 78);
            var prop = Create(body, viewer, outline, crop, width, height, localCenter, "Shot glass sprite");
            if (!prop) return false;
            prop.vessel = vessel;
            prop.openingAnchor = localCenter + Vector3.up * (height * .5f);
            prop.artProperties.SetTexture(GlassTextureId, sheen);
            prop.artProperties.SetFloat(HasGlassId, 1f);
            // Keep each glass and its finishes in the same transparent sort group.
            prop.gameObject.AddComponent<SortingGroup>();
            prop.gameObject.AddComponent<GlassFinishArt>().Bind(vessel);
            prop.UpdateFill();
            prop.FaceViewer();
            return true;
        }

        internal static PixelProp CreateGuidanceIcon(Transform parent, Camera viewer, string artPath, float height)
        {
            var texture = Resources.Load<Texture2D>(ArtRoot + artPath);
            if (!texture) return null;
            Rect visible = PixelPresentation.VisibleRect(texture);
            var crop = new RectInt(Mathf.RoundToInt(visible.x), Mathf.RoundToInt(visible.y),
                Mathf.RoundToInt(visible.width), Mathf.RoundToInt(visible.height));
            float width = height * crop.width / crop.height;
            var icon = Create(parent, viewer, texture, crop, width, height, Vector3.zero, "Original guidance icon");
            if (icon) icon.FaceViewer();
            return icon;
        }

        internal void SetGuidanceGlow(Color color)
        {
            if (!guidanceGlow && color.a > 0f)
                guidanceGlow = PropGuidanceGlow.Attach(transform, quad.bounds, artProperties.GetTexture(ArtTextureId),
                    artProperties.GetVector(ArtRectId));
            if (guidanceGlow) guidanceGlow.Show(color);
        }

        static PixelProp Create(Transform body, Camera camera, Texture2D texture, RectInt crop,
            float width, float height, Vector3 center, string name)
        {
            var shader = Resources.Load<Shader>("Shaders/PixelProp");
            if (!shader) return null;

            var art = new GameObject(name);
            art.transform.SetParent(body, false);
            var prop = art.AddComponent<PixelProp>();
            prop.viewer = camera;
            prop.grab = body.GetComponent<Grabbable>();
            prop.quad = MakeQuad(width, height, center);
            art.AddComponent<MeshFilter>().sharedMesh = prop.quad;
            prop.rendererForArt = art.AddComponent<MeshRenderer>();
            prop.rendererForArt.shadowCastingMode = ShadowCastingMode.Off;
            prop.rendererForArt.receiveShadows = false;
            prop.rendererForArt.lightProbeUsage = LightProbeUsage.Off;
            prop.rendererForArt.reflectionProbeUsage = ReflectionProbeUsage.Off;
            prop.material = new Material(shader) { name = "TipsyXR original prop art" };
            prop.rendererForArt.sharedMaterial = prop.material;
            prop.artProperties = new MaterialPropertyBlock();
            prop.artProperties.SetTexture(ArtTextureId, texture);
            prop.artProperties.SetVector(ArtRectId, new Vector4(
                crop.x / (float)texture.width,
                1f - crop.yMax / (float)texture.height,
                crop.width / (float)texture.width,
                crop.height / (float)texture.height));
            prop.rendererForArt.SetPropertyBlock(prop.artProperties);
            return prop;
        }

        static Mesh MakeQuad(float width, float height, Vector3 center)
        {
            float x = width * .5f;
            float y = height * .5f;
            var mesh = new Mesh
            {
                name = "Pixel prop plane",
                vertices = new[]
                {
                    center + new Vector3(-x, -y), center + new Vector3(-x, y),
                    center + new Vector3(x, y), center + new Vector3(x, -y)
                },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        void LateUpdate()
        {
            FaceViewer();
            if (vessel) UpdateFill();
        }

        public void FaceViewer() => FaceViewer(Time.unscaledDeltaTime);

        void FaceViewer(float deltaTime)
        {
            var body = transform.parent;
            if (!viewer || !body) return;
            var localView = body.InverseTransformPoint(viewer.transform.position);
            if (grab && grab.IsHeld && localView.sqrMagnitude > 1e-6f)
            {
                var localHeadUp = body.InverseTransformDirection(viewer.transform.up);
                var rotation = HeldArtRotation(localView.normalized, localHeadUp);
                if (wasHeld)
                {
                    // Follow the face direction immediately, then ease only the sprite's roll.
                    // The physical tilt and opening still follow the tracked body each frame.
                    Quaternion previous = transform.localRotation;
                    var followFace = Quaternion.FromToRotation(previous * Vector3.forward, rotation * Vector3.forward) * previous;
                    rotation = Quaternion.RotateTowards(followFace, rotation, RollSpeed * Mathf.Min(deltaTime, .03f));
                }
                wasHeld = true;
                transform.SetLocalPositionAndRotation(openingAnchor - rotation * openingAnchor, rotation);
                return;
            }

            wasHeld = false;
            transform.localPosition = Vector3.zero;
            localView.y = 0;
            if (localView.sqrMagnitude < .0025f) return;

            // The artwork reads left to right from its -Z side.
            transform.localRotation = Quaternion.LookRotation(-localView, Vector3.up);
        }

        static Quaternion HeldArtRotation(Vector3 view, Vector3 headUp)
        {
            float vertical = Mathf.Abs(view.y);
            float pitch = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.62f, .90f, vertical));
            var horizontal = new Vector3(view.x, 0f, view.z);
            var front = pitch >= 1f ? view : Vector3.Slerp(horizontal.normalized, view, pitch);
            var up = Vector3.ProjectOnPlane(Vector3.up, front);
            var screenUp = Vector3.ProjectOnPlane(headUp, front);
            float roll = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.88f, .98f, vertical));
            if (roll >= 1f && screenUp.sqrMagnitude > 1e-6f) up = screenUp;
            else if (roll > 0f && screenUp.sqrMagnitude > 1e-6f)
                up = Quaternion.AngleAxis(Vector3.SignedAngle(up, screenUp, front) * roll, front) * up;
            if (up.sqrMagnitude < 1e-6f) up = Vector3.ProjectOnPlane(Vector3.forward, front);
            return Quaternion.LookRotation(-front, up);
        }

        void UpdateFill()
        {
            var mix = vessel.Mix;
            if (mix == null) return;
            float volume = mix.TotalMl;
            float fillLine = volume > .001f ? PixelFillHeight(mix.FillRatio) : 0f;
            Color color = Color.black;
            int layerCount = 0;
            bool layersChanged = false;
            if (volume > .001f)
            {
                bool showLayers = mix.Ingredients.Count > 1 && !mix.ProcessingTags.Contains("shaken");
                bool linear = showLayers && QualitySettings.activeColorSpace == ColorSpace.Linear;
                Color weightedColor = Color.clear;
                Color topColor = Color.clear;
                float cumulativeVolume = 0f;
                float topVolume = 0f;
                foreach (var ingredient in mix.Ingredients)
                {
                    float amount = ingredient.Value;
                    if (!(amount > 0f) || float.IsInfinity(amount)) continue;
                    Color ingredientColor = DrinkVessel.IngredientColor(ingredient.Key);
                    weightedColor += ingredientColor * amount;
                    if (!showLayers) continue;

                    // AddLiquid keeps one entry per ingredient. Its first pour sets
                    // the band's position; topping up that ingredient widens it.
                    cumulativeVolume += amount;
                    if (layerCount < MaximumLiquidLayers - 1)
                    {
                        layersChanged |= SetLiquidLayer(layerCount++, ingredientColor,
                            PixelFillHeight(cumulativeVolume / mix.CapacityMl), linear);
                    }
                    else
                    {
                        topColor += ingredientColor * amount;
                        topVolume += amount;
                    }
                }

                if (topVolume > 0f)
                    layersChanged |= SetLiquidLayer(layerCount++, topColor / topVolume, fillLine, linear);

                color = weightedColor / volume;
            }

            bool spectral = mix.ProcessingTags.Contains("spectral");
            if (!layersChanged && shownFill == fillLine && shownColor == color && shownLayerCount == layerCount
                && shownSpectral == spectral) return;
            shownFill = fillLine;
            shownColor = color;
            shownLayerCount = layerCount;
            shownSpectral = spectral;
            artProperties.SetFloat(FillLineId, fillLine);
            artProperties.SetColor(LiquidColorId, color);
            artProperties.SetFloat(LiquidLayerCountId, layerCount);
            artProperties.SetFloat(SpectralId, spectral ? 1f : 0f);
            if (layersChanged) artProperties.SetVectorArray(LiquidLayersId, liquidLayers);
            rendererForArt.SetPropertyBlock(artProperties);
        }

        bool SetLiquidLayer(int index, Color color, float height, bool linear)
        {
            liquidLayers ??= new Vector4[MaximumLiquidLayers];
            // SetVectorArray uploads raw numbers, unlike SetColor in a linear project.
            if (linear) color = color.linear;
            var packed = new Vector4(color.r, color.g, color.b, height);
            if (liquidLayers[index] == packed) return false;
            liquidLayers[index] = packed;
            return true;
        }

        // Match both the surface and band boundaries to whole pixels in the glass art.
        static float PixelFillHeight(float ratio) => Mathf.Round(Mathf.Lerp(5f, 69f, ratio)) / 78f;

        // Asset-space bounds and opening anchors in the untouched 100 × 100 PNGs.
        // They account for transparent padding without requiring readable textures at runtime.
        static void BottleFrame(string id, Texture2D texture, out RectInt crop, out Vector2 opening)
        {
            switch (id)
            {
                case "gin":
                case "blood": crop = new RectInt(30, 0, 40, 96); opening = new Vector2(50, 1); break;
                case "vodka": crop = new RectInt(26, 0, 48, 96); opening = new Vector2(50, 1); break;
                case "whiskey": crop = new RectInt(29, 14, 42, 82); opening = new Vector2(50, 15); break;
                case "rum": crop = new RectInt(24, 35, 52, 64); opening = new Vector2(50, 36); break;
                case "tequila": crop = new RectInt(25, 23, 50, 74); opening = new Vector2(50, 24); break;
                case "spirit": crop = new RectInt(31, 6, 53, 89); opening = new Vector2(78, 20); break;
                case "beer": crop = new RectInt(4, 0, 92, 100); opening = new Vector2(50, 20); break;
                default:
                    crop = new RectInt(0, 0, texture.width, texture.height);
                    opening = new Vector2(texture.width * .5f, 0);
                    break;
            }
        }

        void OnDestroy()
        {
            DestroyGenerated(quad);
            DestroyGenerated(material);
        }

        static void DestroyGenerated(Object generated)
        {
            if (!generated) return;
            if (Application.isPlaying) Destroy(generated);
            else DestroyImmediate(generated);
        }
    }
}
