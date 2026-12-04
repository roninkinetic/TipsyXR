using System;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Gameplay.Minigames
{
    public sealed class ShakerMinigame : MonoBehaviour
    {
        public const float GoalMin = .40f;
        public const float GoalMax = .60f;
        public const float HoldSeconds = 3f;
        public const float TimeLimit = 12f;
        const float PumpAmount = .12f;
        const float DrainPerSecond = .28f;
        const float MinimumStroke = .05f;

        Grabbable tool;
        DrinkVessel cup;
        TextMesh readout;
        Transform meter;
        Action<bool> completed;
        Vector3 strokeOrigin, lastDirection;
        XRHand previousHand;
        bool keyboard;
        int lastKey;
        float elapsed;

        public bool IsRunning { get; private set; }
        public float Level { get; private set; }
        public float HeldInBand { get; private set; }

        public void Configure(Grabbable shaker, DrinkVessel drink, TextMesh status, Transform fill, Action<bool> finish)
        {
            tool = shaker;
            cup = drink;
            readout = status;
            meter = fill;
            completed = finish;
        }

        public void Begin(bool desktop)
        {
            keyboard = desktop;
            IsRunning = true;
            Level = .05f;
            HeldInBand = elapsed = 0f;
            lastKey = 0;
            lastDirection = Vector3.zero;
            previousHand = null;
            Draw(desktop ? "Drag the shaker or alternate Q / E" : "Grip the shaker to begin");
        }

        void Update()
        {
            if (!IsRunning) return;
            if (cup.Mix.Ingredients.Count < 2) { Finish(false); return; }
            SampleTrackedStroke();
            if (!IsRunning) return;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (keyboard)
            {
                if (Input.GetKeyDown(KeyCode.Q)) AcceptKey(-1);
                if (Input.GetKeyDown(KeyCode.E)) AcceptKey(1);
            }
#endif
            // Wait for the first intentional stroke before starting the timer.
            if (elapsed == 0f && Level <= .05f) return;
            Step(Time.deltaTime);
        }

        void AcceptKey(int key)
        {
            if (lastKey == key) { Level = Mathf.Max(0f, Level - .08f); return; }
            lastKey = key;
            Pump();
        }

        void SampleTrackedStroke()
        {
            var hand = tool.Owner;
            if (!hand || hand != previousHand)
            {
                previousHand = hand;
                if (hand) strokeOrigin = hand.transform.position;
                lastDirection = Vector3.zero;
                return;
            }
            Vector3 stroke = hand.transform.position - strokeOrigin;
            if (stroke.sqrMagnitude < MinimumStroke * MinimumStroke) return;
            Vector3 direction = stroke.normalized;
            if (lastDirection == Vector3.zero || Vector3.Dot(lastDirection, direction) < -.50f)
            {
                lastDirection = direction;
                Pump();
            }
            strokeOrigin = hand.transform.position;
        }

        void Pump() => Level = Mathf.Clamp01(Level + PumpAmount);

        void Step(float dt)
        {
            elapsed += dt;
            if (Level >= GoalMin && Level <= GoalMax)
                HeldInBand += dt;
            else
                HeldInBand = Mathf.Max(0f, HeldInBand - dt * .5f);
            Level = Mathf.Max(0f, Level - dt * DrainPerSecond);
            Draw(Level > GoalMax ? "Slow down" : Level < GoalMin ? "Shake back and forth" : "Keep it in the band");
            if (HeldInBand >= HoldSeconds) Finish(true);
            else if (elapsed >= TimeLimit) Finish(false);
        }

        void Draw(string hint)
        {
            var scale = meter.localScale;
            scale.x = Mathf.Max(.001f, .32f * Level);
            meter.localScale = scale;
            var position = meter.localPosition;
            position.x = -.16f + scale.x / 2f;
            meter.localPosition = position;
            readout.text = $"{hint}\nIn band {HeldInBand:0.0} / {HoldSeconds:0} s   {Mathf.Max(0f, TimeLimit - elapsed):0}s left";
        }

        public void Cancel() => IsRunning = false;

        void Finish(bool success)
        {
            IsRunning = false;
            if (success) cup.Mix.AddProcessing("shaken");
            completed?.Invoke(success);
        }
    }
}
