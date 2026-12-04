using System;
using System.Collections.Generic;
using UnityEngine;

namespace TipsyXR.Gameplay.Minigames
{
    /// <summary>Collect timed drops to replenish the fantasy blood ingredient.</summary>
    public sealed class BloodMinigame : MonoBehaviour
    {
        const float TimeLimit = 12f;
        const int CellCount = 10;
        const float BottleCapacity = 1000f;
        const float MaximumCellMl = 25f;
        const float FirstSpawn = .45f;
        const float SpawnInterval = .57f;
        const float FeedbackSeconds = .85f;
        const string TimingHint = "Collect when the moving ring is gold";

        static readonly Vector2[] TargetSlots =
        {
            new Vector2(-.16f, .08f), new Vector2(.16f, -.08f), new Vector2(0f, .09f),
            new Vector2(-.16f, -.08f), new Vector2(.16f, .08f), new Vector2(0f, -.09f)
        };

        public bool IsRunning { get; private set; }
        public int CollectedDrops { get; private set; }
        public float EarnedMl { get; private set; }
        public float RefilledMl { get; private set; }
        public IReadOnlyList<BloodTimingTarget> ActiveTargets => targets;
        public event Action<Vector3> TargetHit;

        readonly List<BloodTimingTarget> targets = new();
        readonly MinigameInput input = new MinigameInput();
        Transform targetParent;
        TextMesh readout;
        PourBottle bottle;
        Action<float> completed;
        Material darkInk, redInk, goldInk;
        Sprite dropSprite;
        Material dropMaterial;
        float elapsed, feedbackUntil;
        int spawned;
        string feedback;
        string displayedMessage;
        int displayedSeconds = -1, displayedDrops = -1;

        public void Configure(Transform targetsCenter, TextMesh display, PourBottle supply, Action<float> onCompleted,
            Func<bool> inputReady = null)
        {
            targetParent = targetsCenter;
            readout = display;
            bottle = supply;
            completed = onCompleted;
            input.Configure(inputReady);
            darkInk = MinigameDialArt.Ink(new Color32(105, 54, 40, 255));
            redInk = MinigameDialArt.Ink(new Color32(165, 40, 38, 255));
            goldInk = MinigameDialArt.Ink(new Color32(199, 125, 35, 255));
            var drop = Resources.Load<Texture2D>("Upstream/Pixel/Minigames/blood");
            var spriteShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (drop && spriteShader)
            {
                dropSprite = Sprite.Create(drop, new Rect(0, 0, drop.width, drop.height),
                    new Vector2(.5f, .5f), drop.height / .029f);
                dropMaterial = new Material(spriteShader);
            }
            UpdateReadout("Ready to collect");
        }

        public void Begin()
        {
            if (IsRunning || !targetParent) return;
            IsRunning = true;
            elapsed = 0f;
            spawned = 0;
            CollectedDrops = 0;
            EarnedMl = RefilledMl = 0f;
            feedbackUntil = 0f;
            input.Reset();
            UpdateReadout(TimingHint);
        }

        public void Cancel()
        {
            if (!IsRunning) return;
            IsRunning = false;
            ClearTargets();
            UpdateReadout("Collection cancelled");
        }

        void Update()
        {
            if (!IsRunning) return;
            if (!input.IsReady())
            {
                UpdateReadout(MinigameInput.Paused);
                return;
            }
            elapsed += Time.deltaTime;
            if (elapsed >= TimeLimit)
            {
                Finish();
                return;
            }

            for (int i = targets.Count - 1; i >= 0; i--)
            {
                if (!targets[i].Advance(Time.deltaTime)) RemoveAt(i);
            }
            while (spawned < CellCount && elapsed >= FirstSpawn + spawned * SpawnInterval)
            {
                float age = elapsed - (FirstSpawn + spawned * SpawnInterval);
                SpawnTarget(TargetSlots[spawned % TargetSlots.Length], age);
                spawned++;
            }
            if (spawned == CellCount && targets.Count == 0) Finish();
            else UpdateReadout(elapsed < feedbackUntil ? feedback : TimingHint);
        }

        void SpawnTarget(Vector2 position, float age)
        {
            var node = new GameObject("Blood drop target");
            node.transform.SetParent(targetParent, false);
            node.transform.localPosition = new Vector3(position.x, position.y, -.02f);
            var target = node.AddComponent<BloodTimingTarget>();
            target.Configure(darkInk, redInk, goldInk, dropSprite, dropMaterial, Collect);
            targets.Add(target);
            if (!target.Advance(age)) RemoveAt(targets.Count - 1);
        }

        void Collect(BloodTimingTarget target)
        {
            if (!IsRunning || !input.IsReady()) return;
            int index = targets.IndexOf(target);
            if (index < 0) return;

            float quality = target.Quality;
            if (target.InTimingWindow)
            {
                float amount = Mathf.Round(MaximumCellMl * quality);
                EarnedMl += amount;
                if (bottle)
                {
                    float credited = Mathf.Clamp(amount, 0f, Mathf.Max(0f, BottleCapacity - bottle.RemainingMl));
                    bottle.RemainingMl += credited;
                    RefilledMl += credited;
                }
                CollectedDrops++;
                feedback = quality >= .8f ? "Perfect timing!" : "Drop collected";
                TargetHit?.Invoke(target.transform.position);
            }
            else feedback = "Too early";
            feedbackUntil = elapsed + FeedbackSeconds;
            RemoveAt(index);
            if (spawned == CellCount && targets.Count == 0) Finish();
            else UpdateReadout(feedback);
        }

        void RemoveAt(int index)
        {
            var target = targets[index];
            targets.RemoveAt(index);
            target.gameObject.SetActive(false);
            Destroy(target.gameObject);
        }

        void ClearTargets()
        {
            for (int i = targets.Count - 1; i >= 0; i--) RemoveAt(i);
        }

        void Finish()
        {
            IsRunning = false;
            ClearTargets();
            UpdateReadout(RefilledMl > 0f ? $"Refilled {RefilledMl:0} mL" : EarnedMl > 0f ? "Bottle is full" : "No drops collected");
            completed?.Invoke(RefilledMl);
        }

        void UpdateReadout(string message)
        {
            if (!readout) return;
            int seconds = Mathf.Max(0, Mathf.CeilToInt(TimeLimit - elapsed));
            if (displayedSeconds == seconds && displayedDrops == CollectedDrops && displayedMessage == message) return;
            displayedSeconds = seconds;
            displayedDrops = CollectedDrops;
            displayedMessage = message;
            readout.text = $"{CollectedDrops}/{CellCount} drops   {seconds}s   +{RefilledMl:0} mL\n{message}";
        }

        void OnDisable() => Cancel();

        void OnDestroy()
        {
            if (darkInk) Destroy(darkInk);
            if (redInk) Destroy(redInk);
            if (goldInk) Destroy(goldInk);
            if (dropSprite) Destroy(dropSprite);
            if (dropMaterial) Destroy(dropMaterial);
        }
    }
}
