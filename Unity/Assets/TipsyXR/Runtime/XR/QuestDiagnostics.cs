#if UNITY_ANDROID && DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using TipsyXR.Gameplay;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Hands;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Meta;

namespace TipsyXR.XR
{
    sealed class QuestDiagnostics : MonoBehaviour
    {
        const string EnableExtra = "tipsyxr_qa";
        const string RunExtra = "tipsyxr_qa_run";
        const string LogMarker = "TIPSYXR_QA";
        const float SampleSeconds = 5f;

        readonly float[] frameTimes = new float[1024];
        readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
        readonly List<XRHandSubsystem> hands = new List<XRHandSubsystem>();
        BarBootstrap bar;
        XRHeadPose head;
        ARCameraManager arCamera;
        ARSession arSession;
        DrinkSink sink;
        XRHandMeshController[] handMeshes;
        ExperienceModeController modes;
        string runId, previousState;
        bool paused;
        float nextStateCheck, sampleLength;
        int frameCount, sampleCount, slowFrameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartIfRequested()
        {
            try
            {
                var activity = AndroidApplication.currentActivity;
                if (activity == null) return;
                using var intent = activity.Call<AndroidJavaObject>("getIntent");
                if (intent == null || !intent.Call<bool>("getBooleanExtra", EnableExtra, false)) return;

                var listener = new GameObject("Quest diagnostics").AddComponent<QuestDiagnostics>();
                listener.runId = Token(intent.Call<string>("getStringExtra", RunExtra));
                DontDestroyOnLoad(listener.gameObject);
            }
            catch (AndroidJavaException exception)
            {
                Debug.LogWarning($"{LogMarker} intent unreadable: {exception.Message}");
            }
        }

        void Start()
        {
            using var build = new AndroidJavaClass("android.os.Build$VERSION");
            using var process = new AndroidJavaClass("android.os.Process");
            Log($"startup package={Application.identifier} version={Application.version} sdk={build.GetStatic<int>("SDK_INT")} " +
                $"process64={process.CallStatic<bool>("is64Bit")} model='{Field(SystemInfo.deviceModel)}' graphics={SystemInfo.graphicsDeviceType}");
            ObserveState();
        }

        void LateUpdate()
        {
            if (paused || !Application.isFocused) return;
            if (Time.unscaledTime >= nextStateCheck)
            {
                nextStateCheck = Time.unscaledTime + 1f;
                ObserveState();
            }

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            int target = Application.targetFrameRate;
            float slowFrameSeconds = 1.5f / (target > 0 ? target : 72);
            sampleLength += dt;
            frameCount++;
            if (sampleCount < frameTimes.Length) frameTimes[sampleCount++] = dt * 1000f;
            if (dt > slowFrameSeconds) slowFrameCount++;
            if (sampleLength < SampleSeconds) return;

            Array.Sort(frameTimes, 0, sampleCount);
            int percentile = Mathf.CeilToInt(sampleCount * .95f) - 1;
            Log(Invariant($"frames active={modes?.CurrentMode} seconds={sampleLength:F2} frames={frameCount} unityFps={frameCount / sampleLength:F1} ") +
                Invariant($"p95Ms={frameTimes[percentile]:F2} maxMs={frameTimes[sampleCount - 1]:F2} slowFrames={slowFrameCount} targetFps={target}"));
            ResetFrames();
        }

        void ObserveState()
        {
            if (!bar)
            {
                Unsubscribe();
                bar = FindAnyObjectByType<BarBootstrap>();
                if (bar)
                {
                    var camera = bar.HeadCamera;
                    head = camera ? camera.GetComponent<XRHeadPose>() : null;
                    arCamera = camera ? camera.GetComponent<ARCameraManager>() : null;
                    arSession = bar.GetComponentInChildren<ARSession>(true);
                    sink = bar.GetComponentInChildren<DrinkSink>(true);
                    if (sink) sink.Drained += OnSinkDrained;
                    handMeshes = bar.GetComponentsInChildren<XRHandMeshController>(true);
                    modes = bar.Modes;
                    if (modes)
                    {
                        modes.ModeChanged += OnModeChanged;
                        modes.StatusChanged += OnModeStatus;
                        Log($"modeStatus text='{Field(modes.StatusMessage)}'");
                    }
                }
            }

            SubsystemManager.GetSubsystems(displays);
            var display = displays.Find(item => item.running);
            bool displayRunning = display != null;
            SubsystemManager.GetSubsystems(hands);
            var handTracking = hands.Find(item => item.running);
            int visibleHands = 0;
            if (handMeshes != null)
                foreach (var handMesh in handMeshes)
                    if (handMesh && handMesh.handMeshRenderer && handMesh.handMeshRenderer.enabled &&
                        handMesh.handMeshRenderer.gameObject.activeInHierarchy && !handMesh.handMeshRenderer.forceRenderingOff) visibleHands++;
            float refresh = displayRunning && display.TryGetDisplayRefreshRate(out float hz) ? hz : 0f;
            string runtime = displayRunning ? OpenXRRuntime.name : string.Empty;
            bool metaRunning = arCamera && arCamera.isActiveAndEnabled &&
                arCamera.subsystem is MetaOpenXRCameraSubsystem { running: true };
            string session = arSession && arSession.subsystem is { running: true } subsystem
                ? subsystem.trackingState.ToString() : "Stopped";
            string facing = head && head.IsTracked
                ? Vector3.Dot(bar.HeadCamera.transform.forward, bar.BarRoot.forward) >= 0f ? "service" : "prep"
                : "unknown";
            string leftHeld = bar && bar.LeftHand && bar.LeftHand.HeldObject ? bar.LeftHand.HeldObject.name : "none";
            string rightHeld = bar && bar.RightHand && bar.RightHand.HeldObject ? bar.RightHand.HeldObject.name : "none";
            string state = Invariant($"world={(bool)bar} display={displayRunning} refreshHz={refresh:F1} openxr='{Field(runtime)}' ") +
                $"head={(head && head.IsTracked)} handTracking={handTracking != null} " +
                $"leftJoints={handTracking?.leftHand.isTracked ?? false} rightJoints={handTracking?.rightHand.isTracked ?? false} " +
                $"visibleHands={visibleHands} " +
                $"left={(bar && bar.LeftHand && bar.LeftHand.IsTracked)} " +
                $"right={(bar && bar.RightHand && bar.RightHand.IsTracked)} floor={(head && head.FloorTrackingActive)} " +
                $"preferred={modes?.PreferredMode} active={modes?.CurrentMode} switching={(modes && modes.IsSwitching)} " +
                Invariant($"metaCamera={metaRunning} arSession={session} alpha={(bar && bar.HeadCamera ? bar.HeadCamera.backgroundColor.a : -1f):F2} ") +
                $"facing={facing} gameMenu={bar && bar.GameMenuIsOpen} leftHeld='{Field(leftHeld)}' rightHeld='{Field(rightHeld)}' " +
                Invariant($"fillMl={(bar && bar.Glass ? bar.Glass.Mix.TotalMl : 0f):F0} served={(bar && bar.Orders ? bar.Orders.ServedCount : 0)}");
            if (state == previousState) return;
            previousState = state;
            Log("state " + state);
        }

        void OnModeChanged(ExperienceMode mode)
        {
            Log($"mode active={mode}");
            ResetFrames();
            ObserveState();
        }

        void OnModeStatus(string message) => Log($"modeStatus text='{Field(message)}'");

        void OnSinkDrained(DrinkVessel vessel) =>
            Log($"sink drained mode={modes?.CurrentMode} gesture={(vessel.Grab.IsHeld ? "tip" : "drop")}");

        void OnApplicationFocus(bool focused)
        {
            ResetFrames();
            Log($"focus active={focused}");
        }

        void OnApplicationPause(bool value)
        {
            paused = value;
            ResetFrames();
            Log($"pause active={paused}");
        }

        void OnApplicationQuit() => Log("quit");

        void OnDestroy() => Unsubscribe();

        void Unsubscribe()
        {
            if (sink) sink.Drained -= OnSinkDrained;
            sink = null;
            if (!modes) return;
            modes.ModeChanged -= OnModeChanged;
            modes.StatusChanged -= OnModeStatus;
            modes = null;
        }

        void ResetFrames()
        {
            sampleLength = 0f;
            frameCount = sampleCount = slowFrameCount = 0;
        }

        void Log(string payload)
        {
            if (runId != null) Debug.Log($"{LogMarker} {runId} {payload}");
        }

        static string Invariant(FormattableString value) => FormattableString.Invariant(value);

        static string Field(string value) => (value ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Replace('\'', '_');

        static string Token(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 40) return "manual";
            foreach (char c in value)
                if (!char.IsLetterOrDigit(c) && c != '-' && c != '_') return "manual";
            return value;
        }
    }
}
#endif
