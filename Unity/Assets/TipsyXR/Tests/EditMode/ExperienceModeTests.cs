using NUnit.Framework;
using TipsyXR.XR;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace TipsyXR.Tests
{
    public sealed class ExperienceModeTests
    {
        private const string PreferenceKey = "TipsyXR.ExperienceMode";
        private const string HeightKey = "TipsyXR.BarHeightOffset";
        private GameObject fixture;
        private ExperienceModeController modes;
        private Camera camera;
        private Transform bar;
        private GameObject shell;
        private bool hadPreference;
        private int savedPreference;
        private bool hadHeight;
        private float savedHeight;

        [SetUp]
        public void SetUp()
        {
            hadPreference = PlayerPrefs.HasKey(PreferenceKey);
            savedPreference = PlayerPrefs.GetInt(PreferenceKey);
            PlayerPrefs.DeleteKey(PreferenceKey);
            hadHeight = PlayerPrefs.HasKey(HeightKey);
            savedHeight = PlayerPrefs.GetFloat(HeightKey);
            PlayerPrefs.DeleteKey(HeightKey);
            fixture = new GameObject("Mode test fixture");
            modes = fixture.AddComponent<ExperienceModeController>();
            camera = Child("Head").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = new Color(.1f, .2f, .3f, 1f);
            camera.transform.position = new Vector3(2f, 1.7f, -3f);
            bar = Child("Persistent bar").transform;
            shell = Child("Immersive room shell");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(fixture);
            if (hadPreference) PlayerPrefs.SetInt(PreferenceKey, savedPreference);
            else PlayerPrefs.DeleteKey(PreferenceKey);
            if (hadHeight) PlayerPrefs.SetFloat(HeightKey, savedHeight);
            else PlayerPrefs.DeleteKey(HeightKey);
            PlayerPrefs.Save();
        }

        [Test]
        public void StartupPlacementUsesTrackedHeadAndRememberedHeightOnce()
        {
            PlayerPrefs.SetFloat(HeightKey, -.3f);
            var headPose = camera.gameObject.AddComponent<XRHeadPose>();
            bar.position = new Vector3(-4f, .2f, 5f);
            modes.Configure(camera, null, shell, bar);
            modes.PlacementDistance = .6f;
            var authoredPosition = bar.position;
            int statusUpdates = 0;
            modes.StatusChanged += _ => statusUpdates++;

            Assert.That(modes.TryPlaceBarAtStartup(), Is.False);
            Assert.That(bar.position, Is.EqualTo(authoredPosition));
            SetHeadTracked(headPose);
            camera.transform.rotation = Quaternion.Euler(12f, 90f, 0f);
            Vector3 headPosition = camera.transform.position;
            Quaternion headRotation = camera.transform.rotation;

            Assert.That(modes.TryPlaceBarAtStartup(), Is.True);
            Assert.That(bar.position.x, Is.EqualTo(headPosition.x + .6f).Within(.0001f));
            Assert.That(bar.position.y, Is.EqualTo(-.1f).Within(.0001f));
            Assert.That(bar.position.z, Is.EqualTo(headPosition.z).Within(.0001f));
            Assert.That(Vector3.Dot(bar.forward, Vector3.right), Is.GreaterThan(.9999f));
            Assert.That(camera.transform.rotation, Is.EqualTo(headRotation));
            Assert.That(camera.transform.position, Is.EqualTo(headPosition));
            Assert.That(statusUpdates, Is.Zero);

            camera.transform.position += Vector3.forward * 2f;
            var placedPosition = bar.position;
            Assert.That(modes.TryPlaceBarAtStartup(), Is.False);
            Assert.That(bar.position, Is.EqualTo(placedPosition));
        }

        [Test]
        public void StartupPlacementLeavesManualPlacementInPlace()
        {
            var headPose = camera.gameObject.AddComponent<XRHeadPose>();
            modes.Configure(camera, null, shell, bar);
            SetHeadTracked(headPose);
            modes.RecenterBar();
            var position = bar.position;

            camera.transform.position += Vector3.forward * 2f;

            Assert.That(modes.TryPlaceBarAtStartup(), Is.False);
            Assert.That(bar.position, Is.EqualTo(position));
        }

        private static void SetHeadTracked(XRHeadPose headPose) =>
            typeof(XRHeadPose).GetProperty(nameof(XRHeadPose.IsTracked)).SetValue(headPose, true);

        [Test]
        public void Configure_StartsImmersiveAndDisablesPassthroughUntilLaunchChoice()
        {
            PlayerPrefs.SetInt(PreferenceKey, 1);
            var manager = camera.gameObject.AddComponent<ARCameraManager>();
            var sessionObject = Child("AR session");
            sessionObject.SetActive(false);
            var session = sessionObject.AddComponent<ARSession>();
            modes.Configure(camera, manager, shell, bar);

            Assert.That(modes.PreferredMode, Is.EqualTo(ExperienceMode.Passthrough));
            Assert.That(modes.CurrentMode, Is.EqualTo(ExperienceMode.Immersive));
            Assert.That(manager.enabled, Is.False);
            Assert.That(session.enabled, Is.False);
            Assert.That(shell.activeSelf, Is.True);
            Assert.That(camera.backgroundColor.a, Is.EqualTo(1f));
            Assert.That(camera.clearFlags, Is.EqualTo(CameraClearFlags.Skybox));
        }

        [Test]
        public void UnsupportedPassthrough_KeepsGameplayAndCameraInImmersiveMode()
        {
            modes.Configure(camera, null, shell, bar);
            Vector3 originalBarPosition = bar.position;
            Quaternion originalHeadRotation = camera.transform.rotation;
            string status = null;
            modes.StatusChanged += message => status = message;

            modes.SetMode(ExperienceMode.Passthrough);

            Assert.That(modes.CurrentMode, Is.EqualTo(ExperienceMode.Immersive));
            Assert.That(modes.IsSwitching, Is.False);
            Assert.That(shell.activeSelf, Is.True);
            Assert.That(bar.gameObject.activeInHierarchy, Is.True);
            Assert.That(bar.position, Is.EqualTo(originalBarPosition));
            Assert.That(camera.transform.rotation, Is.EqualTo(originalHeadRotation));
            Assert.That(camera.backgroundColor.a, Is.EqualTo(1f));
            Assert.That(status, Does.Contain("Immersive VR"));
            Assert.That(modes.PreferredMode, Is.EqualTo(ExperienceMode.Passthrough));
        }

        [Test]
        public void Recenter_MovesFloorPivotToHeadXZAndYawWithoutMovingHead()
        {
            bar.position = new Vector3(-4f, .2f, 5f);
            modes.Configure(camera, null, shell, bar);
            camera.transform.rotation = Quaternion.Euler(30f, 75f, 12f);
            Vector3 headPosition = camera.transform.position;
            Quaternion headRotation = camera.transform.rotation;

            modes.RecenterBar();

            Assert.That(bar.position.x, Is.EqualTo(headPosition.x).Within(.0001f));
            Assert.That(bar.position.z, Is.EqualTo(headPosition.z).Within(.0001f));
            Assert.That(bar.position.y, Is.EqualTo(.2f).Within(.0001f));
            Assert.That(Vector3.Dot(bar.up, Vector3.up), Is.GreaterThan(.9999f));
            Vector3 flatHeadForward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
            Assert.That(Vector3.Dot(bar.forward, flatHeadForward), Is.GreaterThan(.9999f));
            Assert.That(camera.transform.position, Is.EqualTo(headPosition));
            Assert.That(camera.transform.rotation, Is.EqualTo(headRotation));
        }

        [Test]
        public void HeightAdjustment_IsBoundedAndSurvivesRecenter()
        {
            modes.Configure(camera, null, shell, bar);
            modes.AdjustBarHeight(10f);
            Assert.That(modes.BarHeightOffset, Is.EqualTo(.4f).Within(.0001f));
            modes.RecenterBar();
            Assert.That(bar.position.y, Is.EqualTo(.4f).Within(.0001f));
            modes.AdjustBarHeight(-20f);
            Assert.That(modes.BarHeightOffset, Is.EqualTo(-.4f).Within(.0001f));
            modes.AdjustBarHeight(float.NaN);
            Assert.That(bar.position.y, Is.EqualTo(-.4f).Within(.0001f));
            Assert.That(camera.transform.position.y, Is.EqualTo(1.7f).Within(.0001f));
        }

        [Test]
        public void InvalidSharedHierarchy_RejectsSwitchThatWouldHideGameplay()
        {
            bar.SetParent(shell.transform, true);
            modes.Configure(camera, null, shell, bar);
            modes.SetMode(ExperienceMode.Passthrough);

            Assert.That(shell.activeSelf, Is.True);
            Assert.That(bar.gameObject.activeInHierarchy, Is.True);
            Assert.That(modes.CurrentMode, Is.EqualTo(ExperienceMode.Immersive));
            Assert.That(modes.IsSwitching, Is.False);
        }

        [Test]
        public void ExplicitPlacementDistance_OffsetsContentInHorizontalHeadDirection()
        {
            modes.Configure(camera, null, shell, bar);
            modes.PlacementDistance = 1.2f;
            camera.transform.rotation = Quaternion.Euler(60f, 90f, 0f);

            modes.RecenterBar();

            Assert.That(bar.position.x, Is.EqualTo(3.2f).Within(.0001f));
            Assert.That(bar.position.z, Is.EqualTo(-3f).Within(.0001f));
            Assert.That(bar.position.y, Is.EqualTo(0f).Within(.0001f));
        }

        [Test]
        public void Recenter_WhileLookingUpKeepsLastReliableHeading()
        {
            modes.Configure(camera, null, shell, bar);
            camera.transform.rotation = Quaternion.Euler(12f, 75f, 0f);
            modes.RecenterBar();
            var previous = bar.forward;

            camera.transform.rotation = Quaternion.Euler(-90f, 75f, 0f);
            modes.RecenterBar();

            Assert.That(Vector3.Dot(previous, bar.forward), Is.GreaterThan(.9999f));
            Assert.That(Vector3.Dot(bar.up, Vector3.up), Is.GreaterThan(.9999f));
        }

        [Test]
        public void Recenter_FirstPlacementWhileLookingUpUsesHeadSideForHeading()
        {
            modes.Configure(camera, null, shell, bar);
            camera.transform.rotation = Quaternion.Euler(-90f, 90f, 0f);

            modes.RecenterBar();

            Assert.That(Vector3.Dot(bar.forward, Vector3.right), Is.GreaterThan(.9999f));
        }

        private GameObject Child(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(fixture.transform, false);
            return child;
        }
    }
}
