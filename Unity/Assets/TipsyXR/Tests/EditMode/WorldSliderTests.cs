using System;
using System.Reflection;
using NUnit.Framework;
using TipsyXR.Presentation;
using TipsyXR.UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TipsyXR.Tests
{
    public sealed class WorldSliderTests
    {
        const float Width = .4f;
        const string MusicKey = "TipsyXR.Audio.Music";
        const string EffectsKey = "TipsyXR.Audio.Effects";
        GameObject panel;

        [SetUp]
        public void CreatePanel()
        {
            panel = new GameObject("Rotated audio panel");
            panel.transform.SetPositionAndRotation(new Vector3(.52f, 1.59f, 1.08f), Quaternion.Euler(-7, 35, 11));
        }

        [TearDown]
        public void DestroyPanel() => Object.DestroyImmediate(panel);

        [Test]
        public void DragUsesPanelSpaceAndClampsBeyondTheRail()
        {
            int commits = 0;
            var slider = Slider(.18f, null, () => commits++);
            Assert.That(slider.BeginDrag(Aim(slider, 0f)), Is.True);
            Assert.That(slider.Value, Is.EqualTo(.5f).Within(.0001f));
            Assert.That(slider.transform.Find("Thumb").localPosition.x, Is.Zero.Within(.0001f));
            Assert.That(slider.BeginDrag(Aim(slider, .3f)), Is.False, "A second hand cannot take over a live slider.");

            slider.UpdateDrag(Aim(slider, -.4f));
            Assert.That(slider.Value, Is.Zero);
            slider.UpdateDrag(Aim(slider, .4f));
            Assert.That(slider.Value, Is.EqualTo(1f));
            slider.UpdateDrag(new Ray(slider.transform.position - slider.transform.forward, slider.transform.right));
            Assert.That(slider.Value, Is.EqualTo(1f), "A ray parallel to the control keeps the last valid value.");
            Assert.That(commits, Is.Zero);
            slider.EndDrag();
            slider.EndDrag();
            Assert.That(commits, Is.EqualTo(1));
        }

        [Test]
        public void ClosingSliderCommitsItsOwnBusAndOtherBusWaitsForRelease()
        {
            bool hadMusic = PlayerPrefs.HasKey(MusicKey), hadEffects = PlayerPrefs.HasKey(EffectsKey);
            float oldMusic = PlayerPrefs.GetFloat(MusicKey), oldEffects = PlayerPrefs.GetFloat(EffectsKey);
            WorldSlider music = null, effects = null;
            try
            {
                var audio = panel.AddComponent<BarAudio>();
                audio.MusicVolume = .75f;
                audio.EffectsVolume = .25f;
                music = Slider(audio.MusicVolume, audio.PreviewMusicVolume, audio.SaveMusicVolume);
                effects = Slider(audio.EffectsVolume, audio.PreviewEffectsVolume, audio.SaveEffectsVolume);

                Assert.That(music.BeginDrag(Aim(music, 0f)), Is.True);
                Assert.That(effects.BeginDrag(Aim(effects, .1f)), Is.True);
                Assert.That(audio.MusicVolume, Is.EqualTo(.5f).Within(.0001f));
                Assert.That(audio.EffectsVolume, Is.EqualTo(.75f).Within(.0001f));
                Assert.That(PlayerPrefs.GetFloat(MusicKey), Is.EqualTo(.75f));
                Assert.That(PlayerPrefs.GetFloat(EffectsKey), Is.EqualTo(.25f));

                music.gameObject.SetActive(false);
                // EditMode does not send runtime MonoBehaviour messages on deactivation.
                typeof(WorldSlider).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(music, null);
                Assert.That(music.IsDragging, Is.False);
                Assert.That(PlayerPrefs.GetFloat(MusicKey), Is.EqualTo(.5f).Within(.0001f));
                Assert.That(PlayerPrefs.GetFloat(EffectsKey), Is.EqualTo(.25f));
                effects.EndDrag();
                Assert.That(PlayerPrefs.GetFloat(EffectsKey), Is.EqualTo(.75f).Within(.0001f));
            }
            finally
            {
                if (music) music.EndDrag();
                if (effects) effects.EndDrag();
                if (hadMusic) PlayerPrefs.SetFloat(MusicKey, oldMusic);
                else PlayerPrefs.DeleteKey(MusicKey);
                if (hadEffects) PlayerPrefs.SetFloat(EffectsKey, oldEffects);
                else PlayerPrefs.DeleteKey(EffectsKey);
                PlayerPrefs.Save();
            }
        }

        WorldSlider Slider(float value, Action<float> preview, Action commit)
        {
            var row = new GameObject("Volume slider");
            row.transform.SetParent(panel.transform, false);
            var thumb = new GameObject("Thumb").transform;
            thumb.SetParent(row.transform, false);
            var slider = row.AddComponent<WorldSlider>();
            slider.Configure(Width, null, thumb, null, value, preview, commit);
            return slider;
        }

        static Ray Aim(WorldSlider slider, float localX)
        {
            var transform = slider.transform;
            Vector3 point = transform.TransformPoint(new Vector3(localX, 0, 0));
            return new Ray(point - transform.forward, transform.forward);
        }
    }
}
