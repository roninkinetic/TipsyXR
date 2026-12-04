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
        const float BoardIndicatorExtent = .21f;
        const float LowestEdge = -.026f;
        const float FruitContactHeight = .046f;
        const float IceContactHeight = .034f;
        const float MinimumUprightDot = .45f;
        const float IceCore = .074f;
        const float IceRim = .103f;
        const float IceFinishRadius = .116f;
        const float FruitCutRadius = .09f;
        const float FruitStrokeRadius = .113f;
        const float FruitTolerance = .031f;
        const float MinimumFruitStroke = .16f;
        const float MinimumShave = .065f;
        const float PoseHintDelay = .32f;

        static readonly Vector2[] FruitDirections =
        {
            Vector2.up, new Vector2(.7071f, .7071f), Vector2.right, new Vector2(.7071f, -.7071f)
        };

        readonly List<Vector2> stroke = new List<Vector2>(128);
        readonly MinigameInput input = new MinigameInput();
        Transform surface;
        Transform knifeTip, shaverTip;
        Grabbable knife, iceShaver;
        Camera view;
        CuttingBoardArt art;
        CuttingTask task;
        List<Vector2> ice;
        XRHand edgeOwner;
        bool hasPrevious;
        bool hasEdgeSample, usedTool, interrupted;
        Vector2 previousPoint;
        Vector3 previousEdgeSample;
        float timeLeft;
        int cuts;
        int shownSeconds;
        string hint, poseHint, pendingPoseHint;
        float poseHintTime;

        public bool IsActive { get; private set; }
        public event Action<string> StatusChanged;
        public event Action<string> Completed;
        public event Action Ended;
        public event Action<CuttingTask, Vector3, bool> BladeStroke;

        bool IsFruit => task != CuttingTask.IceBall;
        Grabbable ActiveTool => IsFruit ? knife : iceShaver;
        Transform ActiveEdge => IsFruit ? knifeTip : shaverTip;

        public void Configure(Transform boardSurface, Grabbable knifeGrabbable, Transform knifeEdgeTip,
            Grabbable iceShaverGrabbable, Transform shaverEdgeTip, Camera desktopCamera, Material guideMaterial,
            Func<bool> inputReady = null)
        {
            surface = boardSurface;
            knife = knifeGrabbable;
            knifeTip = knifeEdgeTip;
            iceShaver = iceShaverGrabbable;
            shaverTip = shaverEdgeTip;
            view = desktopCamera;
            input.Configure(inputReady);
            art = new CuttingBoardArt(surface, guideMaterial);
        }

        public bool Begin(CuttingTask requested)
        {
            if (IsActive || art == null || !knife || !iceShaver || !knifeTip || !shaverTip || !surface) return false;
            task = requested;
            cuts = 0;
            usedTool = interrupted = false;
            input.Reset();
            edgeOwner = null;
            poseHint = pendingPoseHint = null;
            poseHintTime = 0f;
            ClearContact();
            if (task == CuttingTask.IceBall)
            {
                ice = new List<Vector2>
                {
                    new Vector2(-WorkpieceHalf, -WorkpieceHalf), new Vector2(WorkpieceHalf, -WorkpieceHalf),
                    new Vector2(WorkpieceHalf, WorkpieceHalf), new Vector2(-WorkpieceHalf, WorkpieceHalf)
                };
                timeLeft = 32f;
                art.ShowIce(ice, WorkpieceHalf, IceCore, IceRim);
                hint = "Draw the shaver edge along the green rim. Leave the red core intact.";
            }
            else
            {
                timeLeft = task == CuttingTask.LemonHalf ? 14f : 23f;
                art.ShowFruit(task == CuttingTask.LemonHalf ? "lemon_whole" : "lemon_half",
                    WorkpieceHalf, FruitDirections[0]);
                hint = "Lower the tip just outside one end of the dotted line, then cut straight through.";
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
            var tool = ActiveTool;
            if (!input.IsReady(tool))
            {
                if (interrupted) return;
                interrupted = true;
                ClearContact();
                poseHint = pendingPoseHint = null;
                poseHintTime = 0f;
                PublishStatus();
                return;
            }
            if (interrupted)
            {
                interrupted = false;
                PublishStatus();
            }
            if (!IsFruit && tool.IsHeld) usedTool = true;
            if (usedTool && (!IsFruit || tool.IsHeld))
            {
                timeLeft -= Time.deltaTime;
                if (timeLeft <= 0f)
                {
                    Finish("Time is up. Start with a fresh piece.");
                    return;
                }

                int seconds = Mathf.CeilToInt(timeLeft);
                if (seconds != shownSeconds) PublishStatus();
            }

            if (tool.Owner != edgeOwner)
            {
                edgeOwner = tool.Owner;
                ClearContact();
                if (IsFruit && usedTool) PublishStatus();
            }
            if (!tool.IsHeld)
            {
                UpdatePoseHint(null);
                return;
            }

            SampleEdge(tool, ActiveEdge);
        }

        void SampleEdge(Grabbable tool, Transform edge)
        {
            bool upright = true;
            if (!TryDesktopContact(out Vector3 sample))
            {
                Vector3 edgeUp = (tool.GetTrackedRotation() * edge.localRotation) * Vector3.up;
                upright = Vector3.Dot(edgeUp, surface.up) >= MinimumUprightDot;
                sample = surface.InverseTransformPoint(tool.GetTrackedPoint(edge.localPosition));
            }

            float contactHeight = task == CuttingTask.IceBall ? IceContactHeight : FruitContactHeight;
            bool atBoard = Mathf.Abs(sample.x) <= BoardIndicatorExtent && Mathf.Abs(sample.z) <= BoardIndicatorExtent;
            string guidance = null;
            if (atBoard && Mathf.Abs(sample.y) < .20f)
            {
                if (!upright) guidance = "Turn the cutting edge down.";
                else if (sample.y > contactHeight) guidance = "Lower the edge until the gold ring appears.";
                else if (sample.y < LowestEdge) guidance = "Raise the edge to the board surface.";
            }
            UpdatePoseHint(guidance);
            if (!upright)
            {
                ClearContact();
                return;
            }

            bool atDepth = sample.y >= LowestEdge && sample.y <= contactHeight;
            var point = new Vector2(sample.x, sample.z);
            art.ShowContact(point, atBoard && atDepth);
            if (IsFruit && !usedTool && atDepth && InWorkpiece(point)) StartFruitTimer();
            if (hasEdgeSample && CuttingStroke.IsContinuousMotion(previousEdgeSample, sample, Time.deltaTime) &&
                CuttingStroke.TryProjectBoardContact(previousEdgeSample, sample, LowestEdge, contactHeight,
                    out Vector2 from, out Vector2 to))
            {
                if (IsFruit && !usedTool && CrossesWorkpiece(from, to)) StartFruitTimer();
                CaptureStroke(from);
                if (IsActive) CaptureStroke(to);
                if (!atDepth)
                {
                    if (IsFruit && stroke.Count > 1) Report("Keep the gold contact ring visible until you're past the fruit.");
                    else if (stroke.Count > 2) Report("Keep the edge low through the whole cut.");
                    ClearStroke();
                }
            }
            else ClearStroke();

            hasEdgeSample = IsActive;
            previousEdgeSample = sample;
        }

        void StartFruitTimer()
        {
            usedTool = true;
            PublishStatus();
        }

        void UpdatePoseHint(string guidance)
        {
            if (pendingPoseHint != guidance)
            {
                pendingPoseHint = guidance;
                poseHintTime = 0f;
            }
            if (poseHint == guidance) return;
            poseHintTime += Time.deltaTime;
            if (guidance != null && poseHintTime < PoseHintDelay) return;
            poseHint = guidance;
            PublishStatus();
        }

        bool TryDesktopContact(out Vector3 local)
        {
            local = default;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (view && Input.GetMouseButton(0) && !XRSettings.isDeviceActive &&
                !InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid)
            {
                var plane = new Plane(surface.up, surface.position);
                var ray = view.ScreenPointToRay(Input.mousePosition);
                if (plane.Raycast(ray, out float distance))
                {
                    local = surface.InverseTransformPoint(ray.GetPoint(distance));
                    return true;
                }
            }
#endif
            return false;
        }

        void ClearContact()
        {
            hasEdgeSample = false;
            ClearStroke();
            art.ShowContact(Vector2.zero, false);
        }

        void ClearStroke()
        {
            hasPrevious = false;
            stroke.Clear();
        }

        void CaptureStroke(Vector2 point)
        {
            if (point.sqrMagnitude > ContactRadius * ContactRadius)
            {
                ClearStroke();
                return;
            }

            if (!hasPrevious)
            {
                previousPoint = point;
                hasPrevious = true;
                return;
            }

            bool overlaps = InWorkpiece(point);
            if (stroke.Count == 0)
            {
                bool previousOverlap = InWorkpiece(previousPoint);
                if (!previousOverlap && overlaps)
                {
                    stroke.Add(previousPoint);
                    stroke.Add(point);
                }
                else if (!overlaps && !previousOverlap && CrossesWorkpiece(previousPoint, point))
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
                    else if (IsFruit)
                    {
                        PlayStroke(start, point, false);
                        Report("Follow the dotted line in one straight stroke.");
                    }
                    else Report("Keep the next stroke straight.");
                }
            }
            previousPoint = point;
        }

        bool InWorkpiece(Vector2 point) => task == CuttingTask.IceBall
            ? CuttingStroke.IsInsideIce(ice, point)
            : point.sqrMagnitude < FruitStrokeRadius * FruitStrokeRadius;

        bool CrossesWorkpiece(Vector2 start, Vector2 end) => task == CuttingTask.IceBall
            ? CuttingStroke.CrossesIce(ice, start, end, out _)
            : CuttingStroke.DistanceToSegment(Vector2.zero, start, end) < FruitStrokeRadius;

        // Shared by the tracked blade and the projected desktop drag.
        void EvaluateCut(Vector2 start, Vector2 end)
        {
            float minimumTravel = task == CuttingTask.IceBall ? MinimumShave : MinimumFruitStroke;
            if ((end - start).sqrMagnitude < minimumTravel * minimumTravel)
            {
                if (IsFruit) Report("Cut all the way past the far end of the guide.");
                return;
            }
            if (task == CuttingTask.IceBall) TrimIce(start, end);
            else CutFruit(start, end);
        }

        void CutFruit(Vector2 start, Vector2 end)
        {
            var result = CuttingStroke.EvaluateFruitGuide(start, end, FruitDirections[cuts], FruitCutRadius, FruitTolerance);
            if (result != CuttingStroke.FruitGuideResult.Cut)
            {
                PlayStroke(start, end, false);
                Report(result == CuttingStroke.FruitGuideResult.Incomplete
                    ? "Start before the guide and cut past its far end."
                    : "Keep the blade over the dotted line through the cut.");
                return;
            }

            PlayStroke(start, end, true);
            cuts++;
            if (task == CuttingTask.LemonHalf)
            {
                Finish("Lemon half ready on the prep counter. Pick it up and place it in a glass.", "lemon_half");
                return;
            }
            if (cuts == FruitDirections.Length)
            {
                Finish("Lemon slices ready on the prep counter. Pick them up and place them in a glass.", "lemon_sliced");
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
                PlayStroke(start, end, false);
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

            PlayStroke(start, end, true);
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

        void PlayStroke(Vector2 start, Vector2 end, bool clean)
        {
            var center = (start + end) * .5f;
            BladeStroke?.Invoke(task, surface.TransformPoint(new Vector3(center.x, 0f, center.y)), clean);
        }

        void Report(string message)
        {
            hint = message;
            PublishStatus();
        }

        void PublishStatus()
        {
            shownSeconds = Mathf.CeilToInt(timeLeft);
            string status = interrupted ? MinigameInput.Paused
                : IsFruit && usedTool && !ActiveTool.IsHeld ? "Pick up the knife to continue."
                : poseHint ?? hint;
            StatusChanged?.Invoke(usedTool ? $"{status}\n{shownSeconds}s" : status);
        }

        void Finish(string message, string garnish = null)
        {
            IsActive = false;
            art.Hide();
            StatusChanged?.Invoke(message);
            if (garnish != null) Completed?.Invoke(garnish);
            Ended?.Invoke();
        }

        void OnDisable()
        {
            if (!IsActive) return;
            IsActive = false;
            art.Hide();
            ActiveTool.ResetHome();
        }

        void OnDestroy() { art?.Dispose(); }
    }
}
