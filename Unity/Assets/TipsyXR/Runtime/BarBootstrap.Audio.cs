using System;
using TipsyXR.Presentation;
using TipsyXR.UI;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        const string TrackPreference = "TipsyXR.Audio.Track";
        static readonly string[] TrackLabels = { "PIANO SOLO 1", "PIANO SAXOPHONE", "SHOP THEME" };
        BarAudio audio;
        GameObject audioCard;
        WorldSlider musicSlider, effectsSlider;
        WorldButton musicTrackButton;
        int selectedTrack;

        void BuildAudioSettings(Transform root)
        {
            selectedTrack = Mathf.Clamp(PlayerPrefs.GetInt(TrackPreference, (int)BarAudio.Track.Bar), 0, TrackLabels.Length - 1);
            audio.PlayMusic((BarAudio.Track)selectedTrack);

            var paper = Child("Audio settings", root);
            paper.localPosition = new Vector3(-.52f, 1.59f, 1.02f);
            paper.localRotation = Quaternion.Euler(0, 13f, 0);
            Card(paper, "Audio paper", AudioCardSize, cream);
            Text("Audio title", paper, new Vector3(0, .178f, -.019f), "AUDIO", .048f, Ink);
            musicTrackButton = Button(paper, "", new Vector3(0, .111f, -.021f), NextSoundtrack, .39f, .055f);
            musicSlider = AddVolumeSlider(paper, "MUSIC", .027f, audio.MusicVolume,
                audio.PreviewMusicVolume, audio.SaveMusicVolume);
            effectsSlider = AddVolumeSlider(paper, "EFFECTS", -.052f, audio.EffectsVolume,
                audio.PreviewEffectsVolume, () =>
                {
                    audio.SaveEffectsVolume();
                    if (audio) audio.Play(BarAudio.Cue.Click);
                });
            Text("Volume instructions", paper, new Vector3(0, -.112f, -.019f),
                ControllerMode ? "Point, index pinch and drag" : "Click and drag", .030f, Ink);
            Button(paper, "CLOSE", new Vector3(0, -.169f, -.021f), ToggleAudioSettings, .19f, .054f);
            AddMenuInputHint(paper, -.216f, .028f, movable: true);
            audioCard = paper.gameObject;
            RefreshAudioSettings();
            audioCard.SetActive(false);
        }

        void ToggleAudioSettings()
        {
            if (TryToggleGameMenuPage(audioCard)) return;
            bool open = !audioCard.activeSelf;
            if (open)
            {
                CancelActivity();
                activityMenu.SetActive(false);
                finishDrawer.SetActive(false);
                guide.SetActive(false);
                recipeCard.SetActive(false);
                menuCard.SetActive(false);
            }
            audioCard.SetActive(open);
            if (open) RefreshAudioSettings();
            RefreshPatronCard();
        }

        void NextSoundtrack()
        {
            selectedTrack = (selectedTrack + 1) % TrackLabels.Length;
            audio.PlayMusic((BarAudio.Track)selectedTrack);
            PlayerPrefs.SetInt(TrackPreference, selectedTrack);
            PlayerPrefs.Save();
            RefreshAudioSettings();
        }

        void RefreshAudioSettings()
        {
            musicTrackButton.SetLabel(TrackLabels[selectedTrack] + "  >");
            musicSlider.SetValue(audio.MusicVolume);
            effectsSlider.SetValue(audio.EffectsVolume);
        }

        WorldSlider AddVolumeSlider(Transform sheet, string name, float y, float value,
            Action<float> preview, Action commit)
        {
            const float trackWidth = .286f;
            var row = Child(name + " volume", sheet);
            row.localPosition = new Vector3(.016f, y, -.022f);
            Text(name + " label", row, new Vector3(-.219f, 0, 0), name, .033f, Ink);
            var readout = Text(name + " value", row, new Vector3(.203f, 0, 0), "", .032f, Ink);
            Shape(name + " track", PrimitiveType.Cube, row, new Vector3(0, 0, -.001f),
                new Vector3(trackWidth, .012f, .003f), paperEdge, false);
            var fill = Shape(name + " fill", PrimitiveType.Cube, row, new Vector3(0, 0, -.004f),
                new Vector3(trackWidth, .006f, .002f), brass, false).transform;
            var thumb = Shape(name + " thumb", PrimitiveType.Cube, row, new Vector3(0, 0, -.007f),
                new Vector3(.021f, .034f, .009f), dark, false).transform;

            var target = row.gameObject.AddComponent<BoxCollider>();
            target.isTrigger = true;
            target.center = new Vector3(0, 0, .009f);
            target.size = new Vector3(trackWidth + .032f, .060f, .018f);
            var slider = row.gameObject.AddComponent<WorldSlider>();
            slider.Configure(trackWidth, fill, thumb, readout, value, preview, commit);
            return slider;
        }
    }
}
