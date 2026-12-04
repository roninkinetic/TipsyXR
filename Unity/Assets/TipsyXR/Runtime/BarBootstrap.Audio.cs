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
        TextMesh musicLevel, effectsLevel;
        WorldButton musicTrackButton;
        int selectedTrack;

        void BuildAudioSettings(Transform root)
        {
            selectedTrack = Mathf.Clamp(PlayerPrefs.GetInt(TrackPreference, (int)BarAudio.Track.Bar), 0, TrackLabels.Length - 1);
            audio.PlayMusic((BarAudio.Track)selectedTrack);

            var paper = Child("Audio settings", root);
            paper.localPosition = new Vector3(-.52f, 1.59f, 1.02f);
            paper.localRotation = Quaternion.Euler(0, 13f, 0);
            Card(paper, "Audio paper", new Vector2(.51f, .42f), cream);
            Text("Audio title", paper, new Vector3(0, .164f, -.019f), "AUDIO", .048f, Ink);
            musicTrackButton = Button(paper, "", new Vector3(0, .098f, -.021f), NextSoundtrack, .39f, .055f);
            musicLevel = AddVolumeRow(paper, "Music", .023f, step => audio.MusicVolume = AdjustVolume(audio.MusicVolume, step));
            effectsLevel = AddVolumeRow(paper, "Effects", -.052f, step => audio.EffectsVolume = AdjustVolume(audio.EffectsVolume, step));
            Button(paper, "CLOSE", new Vector3(0, -.147f, -.021f), ToggleAudioSettings, .19f, .054f);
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
                recipeCard.SetActive(false);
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
            musicTrackButton.SetLabel(TrackLabels[selectedTrack] + "  >");
            musicLevel.text = $"MUSIC  {Mathf.RoundToInt(audio.MusicVolume * 100f)}%";
            effectsLevel.text = $"SFX  {Mathf.RoundToInt(audio.EffectsVolume * 100f)}%";
        }

        TextMesh AddVolumeRow(Transform sheet, string name, float y, System.Action<int> change)
        {
            var row = Child(name + " volume", sheet);
            row.localPosition = new Vector3(0, y, 0);
            var value = Text(name + " level", row, new Vector3(0, 0, -.018f), "", .042f, Ink);
            Button(row, "-", new Vector3(-.153f, 0, -.020f), () =>
            {
                change(-1);
                RefreshAudioSettings();
            }, .069f, .057f);
            Button(row, "+", new Vector3(.153f, 0, -.020f), () =>
            {
                change(1);
                RefreshAudioSettings();
            }, .069f, .057f);
            return value;
        }

        static float AdjustVolume(float value, int steps) => Mathf.Clamp01((Mathf.RoundToInt(value * 4f) + steps) * .25f);
    }
}
