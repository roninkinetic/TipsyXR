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
        WorldButton musicVolumeButton, effectsVolumeButton, musicTrackButton;
        int selectedTrack;

        void BuildAudioSettings(Transform root)
        {
            selectedTrack = Mathf.Clamp(PlayerPrefs.GetInt(TrackPreference, (int)BarAudio.Track.Bar), 0, TrackLabels.Length - 1);
            audio.PlayMusic((BarAudio.Track)selectedTrack);

            var paper = Child("Audio settings", root);
            paper.localPosition = new Vector3(-.52f, 1.59f, 1.02f);
            paper.localRotation = Quaternion.Euler(0, 13f, 0);
            Card(paper, "Audio paper", new Vector2(.49f, .37f), cream);
            Text("Audio title", paper, new Vector3(0, .138f, -.019f), "AUDIO", .048f, Ink);
            musicTrackButton = Button(paper, "", new Vector3(0, .069f, -.021f), NextSoundtrack, .39f, .055f);
            musicVolumeButton = Button(paper, "", new Vector3(0, .004f, -.021f), () =>
            {
                audio.MusicVolume = NextVolume(audio.MusicVolume);
                RefreshAudioSettings();
            }, .39f, .055f);
            effectsVolumeButton = Button(paper, "", new Vector3(0, -.061f, -.021f), () =>
            {
                audio.EffectsVolume = NextVolume(audio.EffectsVolume);
                RefreshAudioSettings();
            }, .39f, .055f);
            Button(paper, "CLOSE", new Vector3(0, -.132f, -.021f), ToggleAudioSettings, .19f, .054f);
            audioCard = paper.gameObject;
            RefreshAudioSettings();
            audioCard.SetActive(false);
        }

        void ToggleAudioSettings()
        {
            bool open = !audioCard.activeSelf;
            if (open)
            {
                CancelActivity();
                activityMenu.SetActive(false);
                finishDrawer.SetActive(false);
                guide.SetActive(false);
            }
            audioCard.SetActive(open);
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
            musicTrackButton.SetLabel(TrackLabels[selectedTrack]);
            musicVolumeButton.SetLabel($"MUSIC  {Mathf.RoundToInt(audio.MusicVolume * 100f)}%");
            effectsVolumeButton.SetLabel($"SFX  {Mathf.RoundToInt(audio.EffectsVolume * 100f)}%");
        }

        static float NextVolume(float value) => ((Mathf.RoundToInt(value * 4f) + 1) % 5) * .25f;
    }
}
