using System;
using System.Collections.Generic;
using TipsyXR.Interaction;
using TipsyXR.XR;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Hands;
using InputHand = TipsyXR.Interaction.XRHand;
using SkeletalHand = UnityEngine.XR.Hands.XRHand;

namespace TipsyXR.Presentation
{
    public sealed class HandMenuButton : MonoBehaviour
    {
        const float Width = .060f;
        const float Height = .037f;
        const float RearmDepth = .032f;
        const float TouchDepth = .012f;
        const float MaxPenetration = .010f;

        readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();
        XRHandSubsystem subsystem;
        InputHand left, right;
        Camera head;
        Action toggle;
        Transform badge;
        Mesh boardMesh;
        Material edgeMaterial, faceMaterial, labelMaterial;
        Font labelFont;
        float nextSubsystemCheck;
        bool armed, paused, focusLost;

        public void Configure(InputHand left, InputHand right, Camera head, Action toggle)
        {
            this.left = left;
            this.right = right;
            this.head = head;
            this.toggle = toggle;
            if (!badge) BuildBadge();
        }

        void LateUpdate()
        {
            if (!badge) return;
            if (paused || focusLost || !head || !left || !right || !left.IsTracked ||
                !FindSubsystem() || !TryBadgePose(subsystem.leftHand, out var pose))
            {
                badge.gameObject.SetActive(false);
                armed = false;
                return;
            }

            badge.SetPositionAndRotation(pose.position, pose.rotation);
            badge.gameObject.SetActive(true);
            var rightHand = subsystem.rightHand;
            if (!right.IsTracked || right.HeldObject || !rightHand.isTracked ||
                !TryWorldJoint(rightHand, XRHandJointID.IndexTip, right.TrackingOrigin, out var tip))
            {
                armed = false;
                return;
            }

            if (SampleTap(badge.InverseTransformPoint(tip), ref armed)) toggle?.Invoke();
        }

        bool TryBadgePose(SkeletalHand hand, out Pose pose)
        {
            pose = default;
            var origin = left.TrackingOrigin;
            if (!hand.isTracked ||
                !TryWorldJoint(hand, XRHandJointID.Wrist, origin, out var wrist) ||
                !TryWorldJoint(hand, XRHandJointID.IndexProximal, origin, out var index) ||
                !TryWorldJoint(hand, XRHandJointID.MiddleProximal, origin, out var middle) ||
                !TryWorldJoint(hand, XRHandJointID.LittleProximal, origin, out var little) ||
                !TrackedHandInput.TryPalmRotation(true, wrist, index, middle, little, out var palmRotation))
                return false;

            Vector3 back = palmRotation * Vector3.up;
            Vector3 fingers = palmRotation * Vector3.forward;
            var center = Vector3.Lerp(wrist, (index + middle + little) / 3f, .57f) + back * .019f;
            var toEye = head.transform.position - center;
            if (toEye.sqrMagnitude < .020f || toEye.sqrMagnitude > .90f) return false;
            var view = toEye.normalized;
            if (Vector3.Dot(back, view) < .48f || Vector3.Dot(head.transform.forward, -view) < .22f)
                return false;

            // Local -Z faces the viewer, matching Unity's world TextMesh.
            pose = new Pose(center, Quaternion.LookRotation(-back, fingers));
            return true;
        }

        static bool TryWorldJoint(SkeletalHand hand, XRHandJointID joint, Transform origin, out Vector3 position)
        {
            position = Vector3.zero;
            if (!hand.GetJoint(joint).TryGetPose(out var pose) || !TrackedPose.IsValidPosition(pose.position))
                return false;
            position = origin ? origin.TransformPoint(pose.position) : pose.position;
            return true;
        }

        bool FindSubsystem()
        {
            if (subsystem != null && subsystem.running) return true;
            if (Time.unscaledTime < nextSubsystemCheck) return false;
            nextSubsystemCheck = Time.unscaledTime + .5f;
            SubsystemManager.GetSubsystems(subsystems);
            foreach (var candidate in subsystems)
            {
                if (!candidate.running) continue;
                subsystem = candidate;
                return true;
            }
            return false;
        }

        internal static bool SampleTap(Vector3 localTip, ref bool armed)
        {
            float depth = -localTip.z;
            if (depth >= RearmDepth)
            {
                armed = true;
                return false;
            }
            if (depth < -MaxPenetration)
            {
                armed = false;
                return false;
            }
            if (!armed || depth > TouchDepth || Mathf.Abs(localTip.x) > Width * .5f ||
                Mathf.Abs(localTip.y) > Height * .5f)
                return false;

            armed = false;
            return true;
        }

        void BuildBadge()
        {
            badge = new GameObject("Left hand menu badge").transform;
            badge.SetParent(transform, false);
            badge.gameObject.SetActive(false);

            var cardShader = Shader.Find("TipsyXR/StationColor");
            edgeMaterial = new Material(cardShader) { color = new Color32(234, 183, 104, 255) };
            faceMaterial = new Material(cardShader) { color = new Color32(37, 30, 32, 255) };
            boardMesh = new Mesh
            {
                name = "Hand badge surface",
                vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f), new Vector3(.5f, -.5f) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            boardMesh.RecalculateNormals();
            AddPanel("Menu badge rim", edgeMaterial, Width, Height, 0f);
            AddPanel("Menu badge face", faceMaterial, Width - .004f, Height - .004f, -.0005f);

            labelFont = Resources.Load<Font>("Upstream/Pixel/Fonts/Merchant Copy") ??
                Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            labelFont.RequestCharactersInTexture("MENU", 64, FontStyle.Normal);
            labelMaterial = new Material(Shader.Find("TipsyXR/WorldText"));
            RefreshFontAtlas(labelFont);
            Font.textureRebuilt += RefreshFontAtlas;

            var label = new GameObject("MENU").transform;
            label.SetParent(badge, false);
            label.localPosition = new Vector3(0f, 0f, -.0013f);
            var letters = label.gameObject.AddComponent<TextMesh>();
            letters.font = labelFont;
            letters.fontSize = 64;
            letters.characterSize = .020f * 10f / letters.fontSize;
            letters.anchor = TextAnchor.MiddleCenter;
            letters.alignment = TextAlignment.Center;
            letters.color = new Color32(255, 241, 215, 255);
            letters.text = "MENU";
            label.GetComponent<MeshRenderer>().sharedMaterial = labelMaterial;
        }

        void AddPanel(string name, Material material, float width, float height, float depth)
        {
            var layer = new GameObject(name).transform;
            layer.SetParent(badge, false);
            layer.localPosition = new Vector3(0f, 0f, depth);
            layer.localScale = new Vector3(width, height, 1f);
            layer.gameObject.AddComponent<MeshFilter>().sharedMesh = boardMesh;
            var renderer = layer.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void RefreshFontAtlas(Font rebuiltFont)
        {
            if (rebuiltFont == labelFont && labelMaterial && labelFont && labelFont.material)
                labelMaterial.mainTexture = labelFont.material.mainTexture;
        }

        void OnApplicationPause(bool value)
        {
            paused = value;
            if (paused) HideBadge();
        }

        void OnApplicationFocus(bool value)
        {
            focusLost = !value;
            if (focusLost) HideBadge();
        }

        void OnDisable() => HideBadge();

        void HideBadge()
        {
            armed = false;
            if (badge) badge.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            Font.textureRebuilt -= RefreshFontAtlas;
            if (badge) Destroy(badge.gameObject);
            if (boardMesh) Destroy(boardMesh);
            if (edgeMaterial) Destroy(edgeMaterial);
            if (faceMaterial) Destroy(faceMaterial);
            if (labelMaterial) Destroy(labelMaterial);
        }
    }
}
