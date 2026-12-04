using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Hands.OpenXR;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.CompositionLayers;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.Meta;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace TipsyXR.Editor
{
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/TipsyXR/Scenes/TipsyXR.unity";
        const string SettingsPath = "Assets/TipsyXR/Settings";

        [MenuItem("TipsyXR/Configure Quest project")]
        public static void Configure()
        {
            Directory.CreateDirectory(SettingsPath);
            Directory.CreateDirectory("Assets/TipsyXR/Scenes");
            AssetDatabase.Refresh();
            PlayerSettings.companyName = "RKE";
            PlayerSettings.productName = "TipsyXR";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "world.rke.tipsyxr");
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.defaultScreenWidth = 1440;
            PlayerSettings.defaultScreenHeight = 900;
            // OpenXR uses Input System; desktop preview additionally uses legacy mouse/keys.
            var playerSettings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            playerSettings.FindProperty("activeInputHandler").intValue = 2;
            playerSettings.ApplyModifiedPropertiesWithoutUndo();
            ConfigureRendering();
            ConfigureXR(BuildTargetGroup.Android, true);
            ConfigureXR(BuildTargetGroup.Standalone, false);
            ConfigureArt();
            EnsureShaders();
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("TipsyXR").AddComponent<BarBootstrap>();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("TipsyXR: configured Android ARM64, Vulkan, OpenXR, passthrough and URP. Original Godot files unchanged.");
        }

        static void ConfigureRendering()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(SettingsPath + "/QuestURP.asset");
            if (!pipeline)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                renderer.name = "Quest forward renderer";
                AssetDatabase.CreateAsset(renderer, SettingsPath + "/QuestRenderer.asset");
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, SettingsPath + "/QuestURP.asset");
            }
            pipeline.supportsHDR = false;
            pipeline.supportsCameraDepthTexture = false;
            pipeline.supportsCameraOpaqueTexture = false;
            pipeline.msaaSampleCount = 4;
            pipeline.renderScale = 1f;
            pipeline.shadowDistance = 0;
            var serialized = new SerializedObject(pipeline);
            serialized.FindProperty("m_AllowPostProcessAlphaOutput").boolValue = true;
            serialized.FindProperty("m_SupportsTerrainHoles").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            GraphicsSettings.defaultRenderPipeline = pipeline;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(2, false);
            EditorUtility.SetDirty(pipeline);
        }

        static void ConfigureXR(BuildTargetGroup group, bool automatic)
        {
            // XR Management's public container API keeps these assets portable.
            var containers = AssetDatabase.FindAssets("t:XRGeneralSettingsPerBuildTarget");
            var container = containers.Length > 0
                ? AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(AssetDatabase.GUIDToAssetPath(containers[0]))
                : ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            if (containers.Length == 0) AssetDatabase.CreateAsset(container, SettingsPath + "/XRGeneralSettings.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, container, true);
            if (!container.HasSettingsForBuildTarget(group)) container.CreateDefaultSettingsForBuildTarget(group);
            if (!container.HasManagerSettingsForBuildTarget(group)) container.CreateDefaultManagerSettingsForBuildTarget(group);
            var general = container.SettingsForBuildTarget(group);
            general.InitManagerOnStart = automatic;
            general.Manager.automaticLoading = true;
            general.Manager.automaticRunning = true;
            if (!XRPackageMetadataStore.AssignLoader(general.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", group))
                throw new InvalidOperationException("Could not assign OpenXR loader for " + group);

            // The pinned OpenXR package keeps its settings container internal.
            // Invoke its own creator rather than hand-authoring serialized feature assets.
            var packageType = typeof(FeatureHelpers).Assembly.GetType("UnityEditor.XR.OpenXR.OpenXRPackageSettings", true);
            packageType.GetMethod("GetOrCreateInstance", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
            FeatureHelpers.RefreshFeatures(group);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (!settings) throw new InvalidOperationException("OpenXR settings were not created for " + group);
            foreach (var feature in settings.GetFeatures()) feature.enabled = false;
            Enable<HandTracking>(settings);
            Enable<MetaHandTrackingAim>(settings);
            Enable<HandInteractionProfile>(settings);
            EnablePassthrough(settings);
            if (group == BuildTargetGroup.Android)
            {
                Enable<MetaQuestFeature>(settings);
            }
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            settings.depthSubmissionMode = OpenXRSettings.DepthSubmissionMode.None;
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(container);
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(general.Manager);
        }

        static void Enable<T>(OpenXRSettings settings) where T : UnityEngine.XR.OpenXR.Features.OpenXRFeature
        {
            var feature = settings.GetFeature<T>();
            if (!feature) throw new InvalidOperationException("Missing OpenXR feature " + typeof(T).Name);
            feature.enabled = true;
            EditorUtility.SetDirty(feature);
        }

        static void EnablePassthrough(OpenXRSettings settings)
        {
            Enable<OpenXRCompositionLayersFeature>(settings);
            Enable<ARSessionFeature>(settings);
            Enable<ARCameraFeature>(settings);
            settings.GetFeature<ARCameraFeature>().cameraImageSupportEnabled = false;
        }

        static void ConfigureArt()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/TipsyXR/Resources/Upstream" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (PixelArtImport.IsPixelArt(path)) continue;
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.Compressed;
                if (path.EndsWith("Scott.png") || path.EndsWith("Logo.png"))
                {
                    importer.filterMode = FilterMode.Point;
                    importer.alphaIsTransparency = true;
                }
                importer.SaveAndReimport();
            }
        }

        static void EnsureShaders()
        {
            var graphics = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            var shaders = graphics.FindProperty("m_AlwaysIncludedShaders");
            // Internal GUI/Text Shader has DontSaveInBuild; forcing it into the
            // player causes serialization of unity default resources to fail.
            for (int i = shaders.arraySize - 1; i >= 0; i--)
            {
                var shader = shaders.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (!shader || shader.name != "GUI/Text Shader") continue;
                shaders.GetArrayElementAtIndex(i).objectReferenceValue = null;
                shaders.DeleteArrayElementAtIndex(i);
            }
            foreach (var name in new[] { "TipsyXR/StationColor", "TipsyXR/WorldText", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit", "Universal Render Pipeline/2D/Sprite-Unlit-Default" })
            {
                var shader = Shader.Find(name);
                if (!shader) throw new InvalidOperationException("Required runtime shader missing: " + name);
                bool exists = false;
                for (int i = 0; i < shaders.arraySize; i++) exists |= shaders.GetArrayElementAtIndex(i).objectReferenceValue == shader;
                if (exists) continue;
                int index = shaders.arraySize++;
                shaders.GetArrayElementAtIndex(index).objectReferenceValue = shader;
            }
            graphics.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("TipsyXR/Enable Quest Link preview")]
        public static void EnableLink()
        {
            XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone).InitManagerOnStart = true;
            AssetDatabase.SaveAssets();
        }

        [MenuItem("TipsyXR/Enable desktop preview")]
        public static void DisableLink()
        {
            XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone).InitManagerOnStart = false;
            AssetDatabase.SaveAssets();
        }

        [MenuItem("TipsyXR/Build Quest APK")]
        public static void BuildQuest()
        {
            if (!File.Exists(ScenePath) || !GraphicsSettings.defaultRenderPipeline)
                throw new BuildFailedException("Run TipsyXR > Configure Quest project before building.");
            TrackedHandSampleAssets.EnsureImported();
            EnsureShaders();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (!settings) throw new BuildFailedException("Run TipsyXR > Configure Quest project to create Android OpenXR settings.");
            EnablePassthrough(settings);
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Builds");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath }, target = BuildTarget.Android,
                locationPathName = "Builds/TipsyXR-Quest.apk", options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("TipsyXR Android build failed: " + report.summary.result);
            Debug.Log("TipsyXR: APK built: " + Path.GetFullPath("Builds/TipsyXR-Quest.apk"));
        }
    }

    sealed class QuestPassthroughBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android) return;

            FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (!settings || settings.GetFeature<OpenXRCompositionLayersFeature>() is not { enabled: true } ||
                settings.GetFeature<ARSessionFeature>() is not { enabled: true } ||
                settings.GetFeature<ARCameraFeature>() is not { enabled: true })
                throw new BuildFailedException("Android OpenXR must enable Composition Layers Support, Meta Quest Session, and Meta Quest Camera. Run TipsyXR > Configure Quest project.");
        }
    }

    sealed class PixelArtImport : AssetPostprocessor
    {
        const string PixelArtDirectory = "Assets/TipsyXR/Resources/Upstream/Pixel/";

        internal static bool IsPixelArt(string path) =>
            path.StartsWith(PixelArtDirectory, StringComparison.Ordinal) &&
            path.EndsWith(".png", StringComparison.OrdinalIgnoreCase);

        void OnPreprocessTexture()
        {
            if (!IsPixelArt(assetPath)) return;

            var importer = (TextureImporter)assetImporter;
            bool isRoomTexture = assetPath.StartsWith(PixelArtDirectory + "Environment/", StringComparison.Ordinal);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = isRoomTexture ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = !isRoomTexture;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 4096;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.wrapMode = isRoomTexture ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            // Sprites may be trimmed to their original opaque bounds at runtime.
            importer.isReadable = !isRoomTexture;
        }
    }
}
