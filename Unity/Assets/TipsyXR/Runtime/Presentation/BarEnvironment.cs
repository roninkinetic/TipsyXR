using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TipsyXR.Presentation
{
    /// <summary>Immersive room dressed with the source bar model and its imported textures.</summary>
    public sealed class BarEnvironment : MonoBehaviour
    {
        readonly Dictionary<Material, Material> materials = new();
        Material fallbackMaterial;
        AmbientMode previousAmbientMode;
        Color previousAmbientLight;
        float previousReflectionIntensity;

        public static void Build(Transform shell)
        {
            var environment = shell.gameObject.AddComponent<BarEnvironment>();
            var source = Resources.Load<GameObject>("Upstream/bar");
            if (!source)
            {
                Debug.LogWarning("The original bar model is missing from Unity Resources.");
                return;
            }

            var room = Instantiate(source, shell);
            room.name = "Original bar and booths";
            // Godot faces its customer seats toward -Z and turns to +Z for prep.
            // Align that service aisle with Unity's +Z facing direction.
            room.transform.localPosition = new Vector3(.18f, 0, 1.10f);
            room.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            room.transform.localScale = new Vector3(.72f, .80f, .72f);

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit)
            {
                foreach (var renderer in room.GetComponentsInChildren<Renderer>())
                {
                    var originals = renderer.sharedMaterials;
                    for (int index = 0; index < originals.Length; index++)
                        originals[index] = environment.GetRoomMaterial(originals[index], lit);
                    renderer.sharedMaterials = originals;
                }
            }

            // Local pools of warm light give the booths the same emphasis as
            // the source scene without illuminating the whole room uniformly.
            AddSpot(shell, "Left booth lamp", new Vector3(-1.5f, 2.45f, 2.42f),
                new Vector3(-1.6f, 1.2f, 3.32f), new Color(1f, .62f, .32f), 2.25f, 4f, 67f);
            AddSpot(shell, "Right booth lamp", new Vector3(1.34f, 2.48f, 2.42f),
                new Vector3(1.49f, 1.17f, 3.32f), new Color(1f, .70f, .40f), 1.85f, 4f, 65f);
            AddSpot(shell, "Bar lamp", new Vector3(.22f, 2.5f, .35f),
                new Vector3(.0f, .78f, .65f), new Color(1f, .79f, .51f), 2.4f, 3f, 86f);
            AddSpot(shell, "Rear prep lamp", new Vector3(-.20f, 2.42f, -.34f),
                new Vector3(.0f, 1.12f, -.91f), new Color(1f, .85f, .65f), 2.8f, 3.2f, 84f);
        }

        void OnEnable()
        {
            previousAmbientMode = RenderSettings.ambientMode;
            previousAmbientLight = RenderSettings.ambientLight;
            previousReflectionIntensity = RenderSettings.reflectionIntensity;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.25f, .205f, .17f);
            RenderSettings.reflectionIntensity = .24f;
        }

        void OnDisable()
        {
            RenderSettings.ambientMode = previousAmbientMode;
            RenderSettings.ambientLight = previousAmbientLight;
            RenderSettings.reflectionIntensity = previousReflectionIntensity;
        }

        Material GetRoomMaterial(Material original, Shader shader)
        {
            if (!original)
            {
                if (!fallbackMaterial) fallbackMaterial = new Material(shader) { color = new Color(.18f, .12f, .09f) };
                return fallbackMaterial;
            }
            if (materials.TryGetValue(original, out var result)) return result;

            result = new Material(shader)
            {
                name = original.name,
                color = original.color,
                mainTexture = original.mainTexture ? original.mainTexture : Texture2D.whiteTexture
            };
            result.SetFloat("_Smoothness", .18f);
            if (original.mainTexture)
            {
                result.mainTextureScale = original.mainTextureScale;
                result.mainTextureOffset = original.mainTextureOffset;
                // The room's 128px source textures are deliberately coarse.
                if (original.mainTexture.width <= 128 && original.mainTexture.height <= 128)
                    original.mainTexture.filterMode = FilterMode.Point;
            }

            if (original.name.StartsWith("Windows"))
            {
                result.SetTexture("_EmissionMap", result.mainTexture);
                result.SetColor("_EmissionColor", new Color(.40f, .36f, .31f));
                result.EnableKeyword("_EMISSION");
            }
            else if (original.name == "Neon")
            {
                result.SetColor("_EmissionColor", new Color(.85f, .25f, .045f));
                result.EnableKeyword("_EMISSION");
            }
            materials.Add(original, result);
            return result;
        }

        static void AddSpot(Transform parent, string name, Vector3 position, Vector3 target,
            Color color, float intensity, float range, float angle)
        {
            var lamp = new GameObject(name);
            lamp.transform.SetParent(parent, false);
            lamp.transform.localPosition = position;
            lamp.transform.localRotation = Quaternion.LookRotation(target - position, Vector3.up);
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * .58f;
            light.shadows = LightShadows.None;
        }

        void OnDestroy()
        {
            foreach (var material in materials.Values) Destroy(material);
            if (fallbackMaterial) Destroy(fallbackMaterial);
        }
    }
}
