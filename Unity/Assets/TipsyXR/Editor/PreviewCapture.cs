using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TipsyXR.Editor
{
    /// <summary>Renders the actual running bootstrap for repeatable visual inspection.</summary>
    [InitializeOnLoad]
    public static class PreviewCapture
    {
        const string CaptureKey = "TipsyXR.PreviewCapture";
        static double deadline;
        static bool capturing;

        static PreviewCapture()
        {
            if (SessionState.GetBool(CaptureKey, false)) Register();
        }

        static void Register()
        {
            deadline = EditorApplication.timeSinceStartup + 120;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        public static void Start()
        {
            EditorSceneManager.OpenScene(ProjectSetup.ScenePath);
            SessionState.SetBool(CaptureKey, true);
            Register();
            EditorApplication.EnterPlaymode();
        }

        static void Tick()
        {
            if (!capturing && EditorApplication.isPlaying)
            {
                capturing = true;
                deadline = EditorApplication.timeSinceStartup + 3;
            }
            if (EditorApplication.timeSinceStartup < deadline) return;
            if (!capturing) { Debug.LogError("Preview failed to enter Play mode."); EditorApplication.Exit(1); return; }
            EditorApplication.update -= Tick;
            SessionState.SetBool(CaptureKey, false);
            try
            {
                var bootstrap = UnityEngine.Object.FindFirstObjectByType<BarBootstrap>();
                if (!bootstrap || !bootstrap.HeadCamera) throw new InvalidOperationException("Runtime bar did not initialize.");
                var camera = bootstrap.HeadCamera;
                camera.GetComponent<TipsyXR.XR.XRHeadPose>().enabled = false;
                var simulator = bootstrap.GetComponent<TipsyXR.Interaction.DesktopBarSimulator>();
                if (simulator) simulator.enabled = false;
                camera.transform.SetPositionAndRotation(new Vector3(0, 1.65f, -.75f), Quaternion.Euler(9, 0, 0));
                var target = new RenderTexture(1440, 1000, 24, RenderTextureFormat.ARGB32);
                target.Create();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                var old = RenderTexture.active;
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                Directory.CreateDirectory("Builds");
                File.WriteAllBytes("Builds/TipsyXR-preview.png", image.EncodeToPNG());
                RenderTexture.active = old;
                UnityEngine.Object.DestroyImmediate(image);
                target.Release();
                Debug.Log("TipsyXR: runtime preview saved to Builds/TipsyXR-preview.png");
                EditorApplication.Exit(0);
            }
            catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
        }
    }
}
