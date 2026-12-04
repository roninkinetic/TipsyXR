using System;
using TipsyXR.Interaction;
using UnityEngine;
using UnityEngine.Rendering;

namespace TipsyXR.Gameplay.Minigames
{
    /// <summary>Time five reels against the moving needle on a world-space dial.</summary>
    public sealed class FishingMinigame : MonoBehaviour
    {
        const int ReelsRequired = 5;
        const float TimeLimit = 20f;
        const float SweepDegreesPerSecond = 2.8f * Mathf.Rad2Deg;
        const float Radius = .115f;
        const string HoldRodHint = "Hold the rod with a middle pinch";
        public const float TargetHalfWidth = 17f;

        public bool IsRunning { get; private set; }
        public int ReelsCompleted { get; private set; }
        public float MarkerAngle { get; private set; }
        public float TargetAngle { get; private set; }

        readonly MinigameInput input = new MinigameInput();
        TextMesh readout;
        Grabbable rod;
        Action<bool> completed;
        LineRenderer targetArc, needle;
        Material rimInk, goldInk, redInk, greenInk;
        float elapsed, flashUntil;
        bool requiresRod, castStarted, hitFlash;
        string feedback;
        string displayedMessage;
        int displayedSeconds = -1, displayedReels = -1;

        bool RodHeld => rod && rod.Owner && rod.Owner.IsTracked;

        public void Configure(Transform dialCenter, TextMesh display, Action<bool> onCompleted, Grabbable fishingRod = null,
            Func<bool> inputReady = null)
        {
            readout = display;
            completed = onCompleted;
            rod = fishingRod;
            input.Configure(inputReady);
            rimInk = MinigameDialArt.Ink(new Color32(76, 54, 43, 255));
            goldInk = MinigameDialArt.Ink(new Color32(183, 112, 19, 255));
            redInk = MinigameDialArt.Ink(new Color32(156, 53, 44, 255));
            greenInk = MinigameDialArt.Ink(new Color32(31, 109, 65, 255));
            var rim = MinigameDialArt.MakeLine(dialCenter, "Fishing dial rim", rimInk, .004f, -.004f, 64);
            rim.loop = true;
            MinigameDialArt.Arc(rim, 0, 360 - 360f / rim.positionCount, Radius);
            targetArc = MinigameDialArt.MakeLine(dialCenter, "Fishing catch window", goldInk, .016f, -.008f, 18);
            needle = MinigameDialArt.MakeLine(dialCenter, "Fishing needle", redInk, .0055f, -.014f, 2);
            needle.SetPosition(0, Vector3.zero);
            UpdateReadout("Ready to cast");
            DrawDial();
        }

        public void Begin(bool requireHeldRod = false)
        {
            if (IsRunning) return;
            IsRunning = true;
            requiresRod = requireHeldRod;
            castStarted = !requiresRod;
            hitFlash = false;
            ReelsCompleted = 0;
            MarkerAngle = 90f;
            TargetAngle = 267f;
            elapsed = 0f;
            flashUntil = 0f;
            input.Reset();
            feedback = castStarted ? "Reel in the gold zone" : HoldRodHint;
            if (needle) needle.sharedMaterial = redInk;
            DrawDial();
            UpdateReadout(feedback);
        }

        public void AttemptReel()
        {
            if (!IsRunning || !input.IsReady(requiresRod ? rod : null) || !castStarted ||
                (requiresRod && !RodHeld) || (hitFlash && elapsed < flashUntil)) return;
            if (!IsInsideWindow(MarkerAngle, TargetAngle))
            {
                hitFlash = false;
                flashUntil = elapsed + .33f;
                feedback = "Miss! Wait for gold";
                if (needle) needle.sharedMaterial = redInk;
                UpdateReadout(feedback);
                return;
            }

            ReelsCompleted++;
            if (ReelsCompleted == ReelsRequired)
            {
                Finish(true);
                return;
            }

            // Move the zone well ahead of the needle so the same input never scores twice.
            TargetAngle = Mathf.Repeat(MarkerAngle + UnityEngine.Random.Range(143f, 215f), 360f);
            hitFlash = true;
            flashUntil = elapsed + .33f;
            feedback = "Reel!";
            if (needle) needle.sharedMaterial = greenInk;
            DrawDial();
            UpdateReadout(feedback);
        }

        public static bool IsInsideWindow(float marker, float target) =>
            Mathf.Abs(Mathf.DeltaAngle(marker, target)) <= TargetHalfWidth;

        public void Cancel()
        {
            if (!IsRunning) return;
            IsRunning = false;
            UpdateReadout("Cast cancelled");
        }

        void Update()
        {
            if (!IsRunning) return;
            if (!input.IsReady(requiresRod ? rod : null))
            {
                UpdateReadout(MinigameInput.Paused);
                return;
            }
            bool canReel = !requiresRod || RodHeld;
            if (!castStarted)
            {
                if (!canReel)
                {
                    UpdateReadout(HoldRodHint);
                    return;
                }
                castStarted = true;
            }

            elapsed += Time.deltaTime;
            if (elapsed >= TimeLimit)
            {
                Finish(false);
                return;
            }

            MarkerAngle = Mathf.Repeat(MarkerAngle + SweepDegreesPerSecond * Time.deltaTime, 360f);
            if (!canReel)
            {
                if (needle) needle.sharedMaterial = redInk;
                feedback = HoldRodHint;
            }
            else if (elapsed >= flashUntil)
            {
                bool inWindow = IsInsideWindow(MarkerAngle, TargetAngle);
                if (needle) needle.sharedMaterial = inWindow ? goldInk : redInk;
                feedback = inWindow ? (requiresRod ? "Index pinch to reel!" : "Reel now!") : "Reel in the gold zone";
            }
            DrawNeedle();
            UpdateReadout(feedback);
        }

        void Finish(bool caught)
        {
            IsRunning = false;
            if (needle) needle.sharedMaterial = caught ? greenInk : redInk;
            UpdateReadout(caught ? "Fish caught!" : "The fish got away");
            completed?.Invoke(caught);
        }

        void DrawDial()
        {
            if (targetArc) MinigameDialArt.Arc(targetArc, TargetAngle - TargetHalfWidth, TargetAngle + TargetHalfWidth, Radius);
            DrawNeedle();
        }

        void DrawNeedle()
        {
            if (needle) needle.SetPosition(1, MinigameDialArt.Point(MarkerAngle, Radius + .013f));
        }

        void UpdateReadout(string message)
        {
            if (!readout) return;
            int seconds = Mathf.Max(0, Mathf.CeilToInt(TimeLimit - elapsed));
            if (displayedSeconds == seconds && displayedReels == ReelsCompleted && displayedMessage == message) return;
            displayedSeconds = seconds;
            displayedReels = ReelsCompleted;
            displayedMessage = message;
            readout.text = $"{ReelsCompleted}/{ReelsRequired} reels   {seconds}s\n{message}";
        }

        void OnDisable() => Cancel();

        void OnDestroy()
        {
            if (rimInk) Destroy(rimInk);
            if (goldInk) Destroy(goldInk);
            if (redInk) Destroy(redInk);
            if (greenInk) Destroy(greenInk);
        }
    }

    static class MinigameDialArt
    {
        public static Material Ink(Color color)
        {
            var shader = Shader.Find("TipsyXR/StationColor");
            if (!shader) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) shader = Shader.Find("Sprites/Default");
            return new Material(shader) { color = color, mainTexture = Texture2D.whiteTexture };
        }

        public static LineRenderer MakeLine(Transform host, string label, Material ink,
            float width, float offset, int points)
        {
            var node = new GameObject(label);
            node.transform.SetParent(host, false);
            node.transform.localPosition = new Vector3(0, 0, offset);
            var line = node.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.alignment = LineAlignment.View;
            line.positionCount = points;
            line.widthMultiplier = width;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = ink;
            return line;
        }

        public static void Arc(LineRenderer line, float from, float to, float radius)
        {
            int last = line.positionCount - 1;
            for (int i = 0; i <= last; i++)
                line.SetPosition(i, Point(Mathf.Lerp(from, to, i / (float)last), radius));
        }

        public static Vector3 Point(float degrees, float radius)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
        }
    }
}
