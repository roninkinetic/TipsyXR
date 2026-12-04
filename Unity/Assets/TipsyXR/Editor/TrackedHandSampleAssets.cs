using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.XR.Hands;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace TipsyXR.Editor
{
    /// <summary>Imports Unity XR Hands Hand Visualizer assets locally for Play Mode and player builds.</summary>
    internal sealed class TrackedHandSampleAssets : IPreprocessBuildWithReport
    {
        internal const string Folder = "Assets/TipsyXR/Resources/TipsyXRHands";
        const string WhiteMaterialPath = Folder + "/White Hand.mat";
        const string HandShaderPath = "Assets/TipsyXR/Resources/Shaders/TrackedHand.shader";
        static readonly Color HandColor = new Color(1f, 1f, 1f, .20f);
        const string SampleMaterialGuid = "613690cd962241049a0ec289a6ff835e";
        const string HandPackagePath = "Packages/com.unity.xr.hands/Runtime/XRHand.cs";
        static readonly Regex MetaGuid = new Regex(@"^guid: ([0-9a-fA-F]{32})", RegexOptions.Multiline);
        static readonly string[] Sides = { "Left", "Right" };
        static readonly string[] ModelGuids = { "08dcc5287cfe454eae2049f30b563301", "08dcc5287cfe454eae2049f30b563302" };
        static readonly string[] PrefabGuids = { "08dcc5287cfe454eae2049f30b563303", "08dcc5287cfe454eae2049f30b563304" };

        public int callbackOrder => -100;

        [InitializeOnLoadMethod]
        static void QueueImport() => EditorApplication.delayCall += ImportWhenReady;

        static void ImportWhenReady()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
            if (PackageInfo.FindForAssetPath(HandPackagePath) != null) EnsureImported();
        }

        public void OnPreprocessBuild(BuildReport report) => EnsureImported();

        internal static void EnsureImported()
        {
            if (Sides.All(IsReady))
            {
                EnsureMaterial();
                return;
            }
            var package = PackageInfo.FindForAssetPath(HandPackagePath);
            if (package == null) throw new BuildFailedException("Unity XR Hands is required to prepare the tracked hand meshes.");
            string sample = Path.Combine(package.resolvedPath, "Samples~", "HandVisualizer");
            if (!Directory.Exists(sample)) throw new BuildFailedException("The installed Unity XR Hands package lacks its Hand Visualizer sample.");

            // The package licenses these sample assets for use in an integrated
            // build. Import them from the dependency locally, into an ignored folder.
            Directory.CreateDirectory(Folder);
            for (int i = 0; i < Sides.Length; i++)
            {
                string side = Sides[i];
                string name = side + "Hand.fbx";
                string sourceModel = Path.Combine(sample, "Models", name);
                string modelPath = Folder + "/" + name;
                File.Copy(sourceModel, modelPath, true);
                ImportMetadata(sourceModel, modelPath, ModelGuids[i]);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            EnsureMaterial();
            string whiteGuid = AssetDatabase.AssetPathToGUID(WhiteMaterialPath);

            for (int i = 0; i < Sides.Length; i++)
            {
                string side = Sides[i];
                string sourcePrefab = Path.Combine(sample, "Prefabs", side + " Hand Tracking.prefab");
                string modelMeta = File.ReadAllText(Path.Combine(sample, "Models", side + "Hand.fbx.meta"));
                string sourceGuid = ReadGuid(modelMeta);
                var prefab = File.ReadAllText(sourcePrefab)
                    .Replace(sourceGuid, ModelGuids[i])
                    .Replace(SampleMaterialGuid, whiteGuid);
                string target = PrefabPath(side);
                File.WriteAllText(target, prefab);
                ImportMetadata(sourcePrefab, target, PrefabGuids[i]);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (!Sides.All(IsReady)) throw new BuildFailedException("The imported Unity XR Hands visualization is missing a mesh, skin, or joint mapping.");
        }

        static void EnsureMaterial()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(HandShaderPath);
            if (!shader) throw new BuildFailedException("TipsyXR/TrackedHand is required for the tracked hand material.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(WhiteMaterialPath);
            if (!material)
            {
                AssetDatabase.CreateAsset(new Material(shader) { name = "White Hand", color = HandColor }, WhiteMaterialPath);
                return;
            }
            if (material.shader == shader && material.color == HandColor) return;

            // Keep the GUID referenced by the installed hand prefabs.
            material.shader = shader;
            material.color = HandColor;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }

        static string PrefabPath(string side) => Folder + "/" + side + " Hand Tracking.prefab";

        static bool IsReady(string side)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(side));
            if (!prefab) return false;
            var skin = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var skeleton = prefab.GetComponentInChildren<XRHandSkeletonDriver>(true);
            var visibility = prefab.GetComponentInChildren<XRHandMeshController>(true);
            return skin && skin.sharedMesh && skin.sharedMaterial && skeleton && skeleton.rootTransform &&
                skeleton.jointTransformReferences is { Count: 26 } &&
                skeleton.jointTransformReferences.All(reference => reference.jointTransform != null) &&
                visibility && visibility.handMeshRenderer == skin && visibility.handTrackingEvents;
        }

        static string ReadGuid(string metadata)
        {
            var match = MetaGuid.Match(metadata);
            if (!match.Success) throw new BuildFailedException("The Unity XR Hands sample asset metadata lacks its GUID.");
            return match.Groups[1].Value;
        }

        static void ImportMetadata(string source, string destination, string guid)
        {
            var metadata = File.ReadAllText(source + ".meta");
            File.WriteAllText(destination + ".meta", metadata.Replace(ReadGuid(metadata), guid));
        }
    }
}
