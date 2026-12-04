using System;
using System.Collections.Generic;
using TipsyXR.Interaction;
using UnityEngine;
using UnityEngine.XR;

namespace TipsyXR.Gameplay.Minigames
{
    public enum CuttingTask { LemonHalf, LemonSlice, IceBall }

    public sealed class CuttingStation : MonoBehaviour
    {
        const float WorkpieceHalf = .14f;
        const float ContactRadius = .245f;
        const float IceCore = .074f;
        const float IceRim = .103f;
        const float IceFinishRadius = .116f;
        const float FruitCutRadius = .09f;
        const float FruitTolerance = .031f;
        const float MinimumStroke = .16f;

        static readonly Vector2[] FruitDirections =
        {
            Vector2.up, new Vector2(.7071f, .7071f), Vector2.right, new Vector2(.7071f, -.7071f)
        };

        readonly List<Vector2> stroke = new List<Vector2>(128);
        Transform surface;
        Transform bladeTip;
        Grabbable knife;
        Camera view;
        CuttingBoardArt art;
        CuttingTask task;
        List<Vector2> ice;
        bool hasPrevious;
        bool hadKnife;
        Vector2 previousPoint;
        float timeLeft;
        int cuts;
        int shownSeconds;
        string hint;

        public bool IsActive { get; private set; }
        public event Action<string> StatusChanged;
        public event Action<string> Completed;
        public event Action Ended;

        public void Configure(Transform boardSurface, Grabbable knifeGrabbable, Transform knifeTip,
            Camera desktopCamera, Material guideMaterial)
        {
            surface = boardSurface;
            knife = knifeGrabbable;
            bladeTip = knifeTip;
            view = desktopCamera;
            art = new CuttingBoardArt(surface, guideMaterial);
        }

        public bool Begin(CuttingTask requested)
        {
            if (IsActive || art == null || !knife || !surface || !bladeTip) return false;
            task = requested;
            cuts = 0;
            hadKnife = false;
            hasPrevious = false;
            stroke.Clear();
            knife.ResetHome();

            if (task == CuttingTask.IceBall)
            {
                ice = new List<Vector2>
                {
                    new Vector2(-WorkpieceHalf, -WorkpieceHalf), new Vector2(WorkpieceHalf, -WorkpieceHalf),
                    new Vector2(WorkpieceHalf, WorkpieceHalf), new Vector2(-WorkpieceHalf, WorkpieceHalf)
                };
                timeLeft = 32f;
                art.ShowIce(ice, WorkpieceHalf, IceCore, IceRim);
                hint = "Shave along the green rim. Leave the red core intact.";
            }
            else
            {
                timeLeft = task == CuttingTask.LemonHalf ? 14f : 23f;
                art.ShowFruit(task == CuttingTask.LemonHalf ? "lemon_whole" : "lemon_half",
                    WorkpieceHalf, FruitDirections[0]);
                hint = "Sweep the knife tip through the whole dotted line.";
            }

            shownSeconds = -1;
            IsActive = true;
            PublishStatus();
            return true;
        }

        public void Cancel()
        {
            if (IsActive) Finish("Cutting cancelled.");
        }

        void LateUpdate()
        {
            if (!IsActive) return;
            if (knife.IsHeld) hadKnife = true;
            if (hadKnife)
            {
                timeLeft -= Time.unscaledDeltaTime;
                if (timeLeft <= 0f)
                {
                    Finish("Time is up. Start with a fresh piece.");
                    return;
                }

                int seconds = Mathf.CeilToInt(timeLeft);
                if (seconds != shownSeconds) PublishStatus();
            }

            if (!knife.IsHeld || !TrySurfacePoint(out Vector2 point))
            {
                hasPrevious = false;
                stroke.Clear();
                return;
            }

            CaptureStroke(point);
        }

        bool TrySurfacePoint(out Vector2 point)
        {
            Vector3 local = surface.InverseTransformPoint(bladeTip.position);
#if ENABLE_LEGACY_INPUT_MANAGER
            if (view && Input.GetMouseButton(0) && !XRSettings.isDeviceActive &&
                !InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid)
            {
                var plane = new Plane(surface.up, surface.position);
                var ray = view.ScreenPointToRay(Input.mousePosition);
                if (plane.Raycast(ray, out float distance)) local = surface.InverseTransformPoint(ray.GetPoint(distance));
            }
#endif
            point = new Vector2(local.x, local.z);
            return local.y >= -.035f && local.y <= .078f && point.sqrMagnitude <= ContactRadius * ContactRadius;
        }

        void CaptureStroke(Vector2 point)
        {
            if (!hasPrevious || Vector2.Distance(point, previousPoint) > .27f)
            {
                stroke.Clear();
                previousPoint = point;
                hasPrevious = true;
                return;
            }

            bool overlaps = InWorkpiece(point);
            if (stroke.Count == 0)
            {
                if (!InWorkpiece(previousPoint) && overlaps)
                {
                    stroke.Add(previousPoint);
                    stroke.Add(point);
                }
                else if (!overlaps && !InWorkpiece(previousPoint) &&
                    CuttingStroke.DistanceToSegment(Vector2.zero, previousPoint, point) < WorkpieceHalf)
                {
                    EvaluateCut(previousPoint, point);
                }
            }
            else
            {
                if (Vector2.Distance(stroke[stroke.Count - 1], point) > .004f) stroke.Add(point);
                if (!overlaps)
                {
                    Vector2 start = stroke[0];
                    bool straight = true;
                    foreach (Vector2 sample in stroke)
                    {
                        if (CuttingStroke.DistanceToSegment(sample, start, point) <= .028f) continue;
                        straight = false;
                        break;
                    }
                    stroke.Clear();
                    if (straight) EvaluateCut(start, point);
                    else Report("Keep the next stroke straight.");
                }
            }
            previousPoint = point;
        }

        static bool InWorkpiece(Vector2 point) =>
            Mathf.Abs(point.x) < WorkpieceHalf && Mathf.Abs(point.y) < WorkpieceHalf;

        // Shared by the tracked blade and the projected desktop drag.
        void EvaluateCut(Vector2 start, Vector2 end)
        {
            if (Vector2.Distance(start, end) < MinimumStroke) return;
            if (task == CuttingTask.IceBall) TrimIce(start, end);
            else CutFruit(start, end);
        }

        void CutFruit(Vector2 start, Vector2 end)
        {
            if (!CuttingStroke.MatchesFruitGuide(start, end, FruitDirections[cuts], FruitCutRadius, FruitTolerance))
            {
                Report("Try a straight stroke through both ends of the dotted guide.");
                return;
            }

            cuts++;
            if (task == CuttingTask.LemonHalf)
            {
                Finish("Clean cut. Lemon half ready.", "lemon_half");
                return;
            }
            if (cuts == FruitDirections.Length)
            {
                Finish("Lemon slices ready.", "lemon_sliced");
                return;
            }

            art.ShowFruitGuide(FruitDirections[cuts], WorkpieceHalf);
            Report($"Slices {cuts}/{FruitDirections.Length}. Lift, then follow the next guide.");
        }

        void TrimIce(Vector2 start, Vector2 end)
        {
            if (!CuttingStroke.CrossesIce(ice, start, end, out _)) return;
            if (CuttingStroke.DistanceToSegment(Vector2.zero, start, end) < IceCore)
            {
                Finish("You clipped the red core. Start with fresh ice.");
                return;
            }

            List<Vector2> remaining = CuttingStroke.KeepCenterSide(ice, start, end);
            float remainingArea = CuttingStroke.Area(remaining);
            if (remaining.Count < 3 || CuttingStroke.Area(ice) - remainingArea < .00012f)
            {
                Report("Barely nicked the ice. Stay near the green rim.");
                return;
            }

            ice = remaining;
            art.UpdateIce(ice, WorkpieceHalf);
            bool trimmed = true;
            foreach (Vector2 vertex in ice)
            {
                if (vertex.sqrMagnitude <= IceFinishRadius * IceFinishRadius) continue;
                trimmed = false;
                break;
            }
            if (trimmed)
            {
                Finish("Clean shave. Ice ball ready.", "ice_ball");
                return;
            }

            float blockArea = 4f * WorkpieceHalf * WorkpieceHalf;
            float wantedArea = Mathf.PI * IceRim * IceRim;
            int progress = Mathf.Clamp(Mathf.RoundToInt(100f * (blockArea - remainingArea) / (blockArea - wantedArea)), 0, 99);
            Report($"Trimmed {progress}%. Shave another side of the rim.");
        }

        void Report(string message)
        {
            hint = message;
            PublishStatus();
        }

        void PublishStatus()
        {
            shownSeconds = Mathf.CeilToInt(timeLeft);
            StatusChanged?.Invoke(hadKnife ? $"{hint}\n{shownSeconds}s" : hint);
        }

        void Finish(string message, string garnish = null)
        {
            IsActive = false;
            art.Hide();
            knife.ResetHome();
            StatusChanged?.Invoke(message);
            if (garnish != null) Completed?.Invoke(garnish);
            Ended?.Invoke();
        }

        void OnDisable()
        {
            if (!IsActive) return;
            IsActive = false;
            art.Hide();
            knife.ResetHome();
        }

        void OnDestroy() { art?.Dispose(); }
    }
}
