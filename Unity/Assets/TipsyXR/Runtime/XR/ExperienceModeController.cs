using System;
using System.Collections;
using Unity.XR.CompositionLayers;
using Unity.XR.CompositionLayers.Services;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.CompositionLayers;
using UnityEngine.XR.OpenXR.Features.CompositionLayers;
using UnityEngine.XR.OpenXR.Features.Meta;

namespace TipsyXR.XR
{
    public enum ExperienceMode
    {
        Immersive,
        Passthrough
    }

    /// <summary>
    /// Switches the environment around the same running bar session. The bar and rig
    /// must live outside immersiveWorld so changing mode never resets game state.
    /// </summary>
    public sealed class ExperienceModeController : MonoBehaviour
    {
        private const string PreferenceKey = "TipsyXR.ExperienceMode";
        private const string HeightKey = "TipsyXR.BarHeightOffset";
        private const float PassthroughStartupTimeout = 5f;
        private const float PassthroughRecoveryDelay = .35f;

        [Min(0f)] public float PlacementDistance;
        [SerializeField] private float minimumHeightOffset = -0.4f;
        [SerializeField] private float maximumHeightOffset = 0.4f;

        private Camera headCamera;
        private XRHeadPose headPose;
        private ARCameraManager cameraManager;
        private ARSession arSession;
        private CompositionLayer passthroughLayer;
        private GameObject immersiveWorld;
        private Transform sharedBarRoot;
        private Color immersiveBackground;
        private CameraClearFlags immersiveClearFlags;
        private Coroutine pendingPassthrough;
        private bool configured;
        private bool paused, restorePassthrough;
        private bool restoredHeight, barPlaced;
        private float lastPassthroughReadyTime;
        private float floorY;
        private float heightOffset;
        private Vector3 lastLevelHeading;

        public ExperienceMode CurrentMode { get; private set; } = ExperienceMode.Immersive;
        public ExperienceMode PreferredMode => PlayerPrefs.GetInt(PreferenceKey, 0) == 1
            ? ExperienceMode.Passthrough : ExperienceMode.Immersive;
        public string StatusMessage { get; private set; } = "Choose Immersive VR or Mixed Reality.";
        public bool IsSwitching => pendingPassthrough != null;
        public float BarHeightOffset => heightOffset;
        public event Action<ExperienceMode> ModeChanged;
        public event Action<string> StatusChanged;

        public void Configure(Camera camera, ARCameraManager manager, GameObject roomShell, Transform barRoot)
        {
            CancelPendingSwitch();
            headCamera = camera;
            headPose = camera != null ? camera.GetComponent<XRHeadPose>() : null;
            cameraManager = manager;
            arSession = camera != null ? camera.transform.root.GetComponentInChildren<ARSession>(true) : null;
            immersiveWorld = roomShell;
            sharedBarRoot = barRoot;

            configured = headCamera != null && sharedBarRoot != null;
            if (!configured)
            {
                Report("Experience setup needs a head camera and bar root.");
                return;
            }

            // Hiding a parent of either persistent object would hide gameplay or the headset.
            if (immersiveWorld != null &&
                (sharedBarRoot.IsChildOf(immersiveWorld.transform) ||
                 headCamera.transform.IsChildOf(immersiveWorld.transform)))
            {
                configured = false;
                Report("The bar and headset must be outside the immersive room shell.");
                return;
            }

            immersiveClearFlags = headCamera.clearFlags == CameraClearFlags.Nothing ||
                                  headCamera.clearFlags == CameraClearFlags.Depth
                ? CameraClearFlags.SolidColor : headCamera.clearFlags;
            immersiveBackground = headCamera.backgroundColor;
            immersiveBackground.a = 1f;
            floorY = sharedBarRoot.position.y;
            heightOffset = 0f;
            restoredHeight = false;
            barPlaced = false;
            lastLevelHeading = Vector3.zero;
            RestoreHeadsetHeight();
            restorePassthrough = false;
            ApplyImmersive();
            Report("Choose Immersive VR or Mixed Reality. Your last choice is remembered.");
        }

        public void SetMode(ExperienceMode mode)
        {
            if (!configured)
            {
                Report("Experience setup is not ready yet.");
                return;
            }

            PlayerPrefs.SetInt(PreferenceKey, mode == ExperienceMode.Passthrough ? 1 : 0);
            PlayerPrefs.Save();

            if (mode == ExperienceMode.Immersive)
            {
                restorePassthrough = false;
                CancelPendingSwitch();
                ApplyImmersive();
                Report("Immersive VR active.");
                return;
            }

            if (IsSwitching || CurrentMode == ExperienceMode.Passthrough) return;
            BeginPassthrough(false);
        }

        public void ApplyPreferredMode() => SetMode(PreferredMode);

        private void BeginPassthrough(bool recovering)
        {
            if (cameraManager == null)
            {
                Fallback("Mixed Reality needs the Meta passthrough camera provider. Immersive VR remains active.");
                return;
            }

            // Meta supports passthrough over a correctly configured Quest Link too.
            // A plain desktop preview cannot substitute for the physical headset camera.
            if (!recovering && !Application.isMobilePlatform && !XRSettings.isDeviceActive)
            {
                Fallback("Mixed Reality needs a connected Meta Quest with passthrough support. Desktop preview uses Immersive VR.");
                return;
            }

            var settings = OpenXRSettings.Instance;
            var compositionFeature = settings != null ? settings.GetFeature<OpenXRCompositionLayersFeature>() : null;
            if (compositionFeature == null || !compositionFeature.enabled)
            {
                Fallback("OpenXR Composition Layers Support is required for Mixed Reality. Immersive VR remains active.");
                return;
            }

            var feature = settings != null ? settings.GetFeature<ARCameraFeature>() : null;
            var sessionFeature = settings != null ? settings.GetFeature<ARSessionFeature>() : null;
            if (feature == null || !feature.enabled || sessionFeature == null || !sessionFeature.enabled)
            {
                Fallback("Enable Meta Quest: Session and Camera (Passthrough) in OpenXR settings to use Mixed Reality. Immersive VR remains active.");
                return;
            }

            if (arSession == null)
                arSession = headCamera.transform.root.GetComponentInChildren<ARSession>(true);
            if (arSession == null || !arSession.gameObject.activeInHierarchy)
            {
                Fallback("Mixed Reality needs an active AR Session in the scene. Immersive VR remains active.");
                return;
            }

            pendingPassthrough = StartCoroutine(StartPassthrough());
            Report(recovering ? "Restoring Mixed Reality..." : "Starting Mixed Reality...");
        }

        public void ToggleMode()
        {
            SetMode(IsSwitching || CurrentMode == ExperienceMode.Passthrough
                ? ExperienceMode.Immersive : ExperienceMode.Passthrough);
        }

        private IEnumerator StartPassthrough()
        {
            // Keep the opaque room while AR restarts. A frame also lets the
            // compositor finish removing a previously stopped layer.
            yield return null;
            if (!arSession || !cameraManager)
            {
                pendingPassthrough = null;
                Fallback("The passthrough camera is unavailable. Immersive VR remains active.");
                yield break;
            }
            float deadline = Time.realtimeSinceStartup + PassthroughStartupTimeout;
            while (!PassthroughProviderReady() && Time.realtimeSinceStartup < deadline) yield return null;
            if (!PassthroughProviderReady())
            {
                pendingPassthrough = null;
                Fallback("OpenXR did not start the passthrough compositor. Immersive VR restored.");
                yield break;
            }
            arSession.enabled = true;
            cameraManager.enabled = true;
            // Give the provider an update to register the layer before clearing alpha.
            yield return null;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (PassthroughReady())
                {
                    lastPassthroughReadyTime = Time.realtimeSinceStartup;
                    headCamera.clearFlags = CameraClearFlags.SolidColor;
                    headCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                    if (immersiveWorld != null) immersiveWorld.SetActive(false);
                    CurrentMode = ExperienceMode.Passthrough;
                    pendingPassthrough = null;
                    ModeChanged?.Invoke(CurrentMode);
                    Report("Mixed Reality active. Recenter the bar to place it in front of you.");
                    yield break;
                }
                yield return null;
            }

            pendingPassthrough = null;
            Fallback("Passthrough did not start on this device. Immersive VR restored; check Quest connection and OpenXR configuration.");
        }

        private void ApplyImmersive()
        {
            passthroughLayer = null;
            if (cameraManager != null) cameraManager.enabled = false;
            if (arSession != null) arSession.enabled = false;
            if (headCamera != null)
            {
                headCamera.clearFlags = immersiveClearFlags;
                headCamera.backgroundColor = immersiveBackground;
            }
            if (immersiveWorld != null) immersiveWorld.SetActive(true);
            if (CurrentMode != ExperienceMode.Immersive)
            {
                CurrentMode = ExperienceMode.Immersive;
                ModeChanged?.Invoke(CurrentMode);
            }
        }

        private void Fallback(string message)
        {
            restorePassthrough = false;
            ApplyImmersive();
            Report(message);
        }

        private bool PassthroughReady() =>
            arSession != null && arSession.isActiveAndEnabled &&
            arSession.subsystem is { running: true, trackingState: TrackingState.Tracking } &&
            cameraManager != null && cameraManager.isActiveAndEnabled &&
            cameraManager.subsystem is MetaOpenXRCameraSubsystem { running: true } &&
            PassthroughProviderReady() && HasPassthroughLayer();

        private static bool PassthroughProviderReady() =>
            OpenXRLayerProvider.isStarted &&
            CompositionLayerManager.Instance?.LayerProvider is OpenXRLayerProvider &&
            CompositionLayerManager.PassthroughLayerType == typeof(PassthroughLayerData);

        private bool HasPassthroughLayer()
        {
            if (passthroughLayer && passthroughLayer.isActiveAndEnabled) return true;
            var layers = CompositionLayerManager.Instance?.CompositionLayers;
            if (layers == null) return false;
            foreach (var layer in layers)
            {
                if (!layer || !layer.isActiveAndEnabled || layer.LayerData is not PassthroughLayerData) continue;
                passthroughLayer = layer;
                return true;
            }
            return false;
        }

        private void Update()
        {
            if (!configured || paused) return;
            RestoreHeadsetHeight();
            if (!headPose || !headPose.UsesHeadset || headPose.IsTracked) RememberLevelHeading();
            if (CurrentMode != ExperienceMode.Passthrough) return;
            float now = Time.realtimeSinceStartup;
            if (PassthroughReady()) lastPassthroughReadyTime = now;
            else if (now - lastPassthroughReadyTime >= PassthroughRecoveryDelay)
            {
                ApplyImmersive();
                BeginPassthrough(true);
            }
        }

        private void OnApplicationPause(bool value)
        {
            paused = value;
            if (!configured) return;
            if (paused)
            {
                restorePassthrough |= IsSwitching || CurrentMode == ExperienceMode.Passthrough;
                CancelPendingSwitch();
                if (restorePassthrough) ApplyImmersive();
            }
            else if (restorePassthrough)
            {
                restorePassthrough = false;
                BeginPassthrough(true);
            }
        }

        public bool TryPlaceBarAtStartup()
        {
            if (!configured || barPlaced || !headPose || !headPose.IsTracked) return false;
            PlaceBarInFrontOfHead();
            return true;
        }

        /// <summary>Moves content only. The tracked headset pose and XR origin are never recentered.</summary>
        public void RecenterBar()
        {
            if (!configured) return;
            if (headPose != null && headPose.UsesHeadset && !headPose.IsTracked)
            {
                Report("Wait for headset tracking, then place the bar.");
                return;
            }
            PlaceBarInFrontOfHead();
            Report("Bar placed in front of you. Height controls adjust your reach.");
        }

        private void PlaceBarInFrontOfHead()
        {
            RestoreHeadsetHeight();
            RememberLevelHeading();
            Vector3 forward = lastLevelHeading;
            if (forward.sqrMagnitude < 0.001f)
                forward = Vector3.Cross(headCamera.transform.right, Vector3.up);
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 position = headCamera.transform.position + forward * Mathf.Max(0f, PlacementDistance);
            position.y = floorY + heightOffset;
            sharedBarRoot.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
            barPlaced = true;
        }

        public void AdjustBarHeight(float deltaMetres)
        {
            if (!configured || float.IsNaN(deltaMetres) || float.IsInfinity(deltaMetres)) return;
            RestoreHeadsetHeight();
            SetBarHeight(heightOffset + deltaMetres);
            if (headPose && headPose.UsesHeadset)
            {
                PlayerPrefs.SetFloat(HeightKey, heightOffset);
                PlayerPrefs.Save();
            }
            Report($"Bar height adjusted ({heightOffset:+0.00;-0.00;0.00} m).");
        }

        private void RememberLevelHeading()
        {
            Vector3 levelHeading = Vector3.ProjectOnPlane(headCamera.transform.forward, Vector3.up);
            // Looking almost straight up or down gives an unstable projected yaw.
            if (levelHeading.sqrMagnitude >= .035f) lastLevelHeading = levelHeading.normalized;
        }

        private void RestoreHeadsetHeight()
        {
            if (restoredHeight || !headPose || (!headPose.IsTracked && !headPose.UsesHeadset)) return;
            restoredHeight = true;
            float remembered = PlayerPrefs.GetFloat(HeightKey);
            if (!float.IsNaN(remembered) && !float.IsInfinity(remembered)) SetBarHeight(remembered);
        }

        private void SetBarHeight(float offset)
        {
            heightOffset = Mathf.Clamp(offset, minimumHeightOffset, maximumHeightOffset);
            Vector3 position = sharedBarRoot.position;
            position.y = floorY + heightOffset;
            sharedBarRoot.position = position;
        }

        private void Report(string message)
        {
            StatusMessage = message;
            StatusChanged?.Invoke(message);
        }

        private void CancelPendingSwitch()
        {
            if (pendingPassthrough == null) return;
            StopCoroutine(pendingPassthrough);
            pendingPassthrough = null;
        }

        private void OnDisable()
        {
            CancelPendingSwitch();
            restorePassthrough = false;
            if (configured) ApplyImmersive();
        }
    }
}
