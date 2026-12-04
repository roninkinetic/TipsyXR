using System;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Gameplay.Minigames
{
    public sealed class ShakerMinigame : MonoBehaviour
    {
        public const float GoalMin = .30f;
        public const float GoalMax = .70f;
        public const float HoldSeconds = 3f;
        public const float TimeLimit = 12f;
        const float PumpAmount = .12f;
        const float DrainPerSecond = .28f;
        const float StartLevel = .05f;
        const float NeedleResponse = 18f;
        const float RecentStrokeSeconds = .58f;
        static readonly Vector3 motionPoint = Vector3.up * .085f;

        Grabbable tool;
        DrinkVessel cup;
        TextMesh readout;
        SpriteRenderer marker;
        Transform progressFill;
        Action<bool> completed;
        readonly ShakerStroke stroke = new ShakerStroke();
        readonly MinigameInput input = new MinigameInput();
        XRHand previousHand;
        bool keyboard, started, interrupted;
        int lastKey;
        int displayedTenths = -1;
        string displayedHint;
        float elapsed, sinceLastPump, targetLevel, markerBottom, markerTravel, progressBottom, trackHeight;

        public bool IsRunning { get; private set; }
        public bool HasStarted => IsRunning && started;
        public float Level { get; private set; }
        public float HeldInBand { get; private set; }
        public string ResultMessage { get; private set; }
        public event Action Pumped;

        public void Configure(Grabbable shaker, DrinkVessel drink, TextMesh status, SpriteRenderer positionMarker,
            Transform progress, float travel, float height, Action<bool> finish, Func<bool> inputReady = null)
        {
            tool = shaker;
            cup = drink;
            readout = status;
            marker = positionMarker;
            markerBottom = marker.transform.localPosition.y;
            markerTravel = travel;
            progressFill = progress;
            progressBottom = progressFill.localPosition.y;
            trackHeight = height;
            completed = finish;
            input.Configure(inputReady);
        }

        public void Begin(bool desktop, DrinkVessel drink = null)
        {
            if (drink) cup = drink;
            keyboard = desktop;
            IsRunning = true;
            started = interrupted = false;
            Level = targetLevel = StartLevel;
            HeldInBand = elapsed = 0f;
            sinceLastPump = float.PositiveInfinity;
            lastKey = 0;
            previousHand = null;
            input.Reset();
            ResultMessage = null;
            Draw(WaitingHint(false));
        }

        void LateUpdate()
        {
            if (!IsRunning) return;
            if (!input.IsReady(tool))
            {
                if (interrupted) return;
                interrupted = true;
                previousHand = null;
                sinceLastPump = float.PositiveInfinity;
                lastKey = 0;
                Draw(MinigameInput.Paused);
                return;
            }
            interrupted = false;
            if (cup.Mix.Ingredients.Count < 2)
            {
                Finish(false, "Add two different ingredients to the shaker first.");
                return;
            }
            float deltaTime = Time.deltaTime;
            bool held = SampleTrackedStroke(deltaTime);
#if ENABLE_LEGACY_INPUT_MANAGER
            if (keyboard)
            {
                if (Input.GetKeyDown(KeyCode.Q)) AcceptKey(-1);
                if (Input.GetKeyDown(KeyCode.E)) AcceptKey(1);
            }
#endif
            if (started) Step(deltaTime, held || (keyboard && lastKey != 0));
            else Draw(WaitingHint(held));
        }

        string WaitingHint(bool held) => held ? "Shake back and forth" : keyboard
            ? "Drag or alternate Q / E" : "Pinch thumb and middle to grab";

        void AcceptKey(int key)
        {
            if (lastKey == key) return;
            lastKey = key;
            Pump();
        }

        bool SampleTrackedStroke(float deltaTime)
        {
            var hand = tool.Owner;
            if (!hand || !hand.IsTracked)
            {
                previousHand = null;
                if (!keyboard) sinceLastPump = float.PositiveInfinity;
                return false;
            }

            Vector3 toolPoint = tool.GetTrackedPoint(motionPoint);
            Vector3 position = hand.TrackingOrigin
                ? hand.TrackingOrigin.InverseTransformPoint(toolPoint)
                : toolPoint;
            if (hand != previousHand)
            {
                previousHand = hand;
                stroke.Reset(position);
                if (!keyboard) sinceLastPump = float.PositiveInfinity;
            }
            else if (stroke.Sample(position, deltaTime)) Pump();
            return true;
        }

        void Pump()
        {
            started = true;
            sinceLastPump = 0f;
            targetLevel = Mathf.Min(1f, targetLevel + PumpAmount);
            Pumped?.Invoke();
        }

        void Step(float dt, bool engaged)
        {
            elapsed += dt;
            sinceLastPump += dt;
            targetLevel = Mathf.Max(0f, targetLevel - dt * DrainPerSecond);
            Level = Mathf.Lerp(Level, targetLevel, 1f - Mathf.Exp(-NeedleResponse * dt));
            bool buildingHold = engaged && IsHoldingPace(Level, sinceLastPump);
            if (buildingHold)
                HeldInBand += dt;
            else
                HeldInBand = Mathf.Max(0f, HeldInBand - dt * .5f);
            string hint = !engaged ? WaitingHint(false) : Level > GoalMax ? "Slow down" :
                buildingHold ? "Keep that rhythm" : "Shake a little faster";
            Draw(hint, buildingHold);
            if (HeldInBand >= HoldSeconds) Finish(true, "Shaken. Tip the shaker over a glass to serve.");
            else if (elapsed >= TimeLimit) Finish(false, "Time ran out. Use even strokes to stay in green.");
        }

        public static bool IsHoldingPace(float level, float timeSinceStroke) =>
            level >= GoalMin && level <= GoalMax && timeSinceStroke <= RecentStrokeSeconds;

        void Draw(string hint, bool buildingHold = false)
        {
            var markerPosition = marker.transform.localPosition;
            markerPosition.y = markerBottom + markerTravel * Level;
            marker.transform.localPosition = markerPosition;
            marker.color = buildingHold ? new Color(.7f, 1f, .7f) : Color.white;

            var scale = progressFill.localScale;
            scale.y = Mathf.Max(.0001f, trackHeight * Mathf.Clamp01(HeldInBand / HoldSeconds));
            progressFill.localScale = scale;
            var position = progressFill.localPosition;
            position.y = progressBottom + scale.y / 2f;
            progressFill.localPosition = position;
            int tenths = Mathf.Max(0, Mathf.CeilToInt((TimeLimit - elapsed) * 10f));
            if (displayedTenths == tenths && displayedHint == hint) return;
            displayedTenths = tenths;
            displayedHint = hint;
            readout.text = $"{hint}\n{tenths * .1f:0.0}s left";
        }

        public void Cancel() => IsRunning = false;

        void OnDisable() => Cancel();

        void Finish(bool success, string message)
        {
            IsRunning = false;
            ResultMessage = message;
            if (success) cup.Mix.AddProcessing("shaken");
            completed?.Invoke(success);
        }
    }

    public sealed class ShakerStroke
    {
        const float MinimumTravel = .075f;
        const float MinimumSpeed = .16f;
        const float RestSpeed = .035f;
        const float RestTime = .12f;

        Vector3 previous, endpoint, direction;
        float duration, rested;

        public void Reset(Vector3 position)
        {
            previous = endpoint = position;
            direction = Vector3.zero;
            duration = rested = 0f;
        }

        public bool Sample(Vector3 position, float deltaTime)
        {
            if (deltaTime <= 0f) return false;
            float distance = Vector3.Distance(previous, position);
            if (deltaTime > .12f || distance > Mathf.Max(.10f, 4f * deltaTime))
            {
                Reset(position);
                return false;
            }

            previous = position;
            if (distance < RestSpeed * deltaTime) rested += deltaTime;
            else rested = 0f;
            if (rested >= RestTime)
            {
                endpoint = position;
                duration = 0f;
                return false;
            }

            duration += deltaTime;
            Vector3 movement = position - endpoint;
            float distanceFromEndpoint = movement.magnitude;
            bool firstStroke = direction == Vector3.zero;
            float travel = firstStroke ? distanceFromEndpoint : -Vector3.Dot(direction, movement);
            if (travel < -.002f && -travel >= distanceFromEndpoint * .5f)
            {
                // Track the end of the current stroke until the tool reverses.
                endpoint = position;
                duration = 0f;
                return false;
            }

            if (!firstStroke && distanceFromEndpoint >= MinimumTravel * 1.3f &&
                Mathf.Abs(travel) < distanceFromEndpoint * .7f)
            {
                // Picking up the shaker can establish a different axis from the actual shake.
                direction = movement.normalized;
                endpoint = position;
                duration = 0f;
                return false;
            }
            if (travel < MinimumTravel || travel < distanceFromEndpoint * .7f) return false;

            bool quickEnough = travel >= MinimumSpeed * duration;
            if (quickEnough) direction = movement.normalized;
            endpoint = position;
            duration = 0f;
            return quickEnough && !firstStroke;
        }
    }
}
