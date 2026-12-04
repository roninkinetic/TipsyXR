using System.Collections.Generic;
using TipsyXR.Domain;
using TipsyXR.Gameplay;
using TipsyXR.Gameplay.Minigames;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Presentation
{
    public sealed class BarAudio : MonoBehaviour
    {
        public enum Track { Title, Bar, AfterNight }
        public enum Cue
        {
            Click, Pause, Entrance, GlassPickup, LiquidPour, ShakerRattle,
            KnifeDraw, KnifeStab, KnifeSlice, CoinSmall, CoinMedium
        }

        const string MusicKey = "TipsyXR.Audio.Music";
        const string EffectsKey = "TipsyXR.Audio.Effects";
        const string AssetRoot = "Upstream/Audio/";
        const float FadeOutSeconds = .5f;
        const float FadeInSeconds = 1.15f;

        static readonly string[] Tracks = { "Piano Solo 1", "Piano Saxophone", "ShopTheme" };
        static readonly string[] Sounds =
        {
            "VideoGameMenuButtonShort", "PauseMenuSFX", "842380__mihacappy__entrance_open1",
            "Pickupglass", "liquidpour", "Shaker1", "Knifesheaf", "KnifeStab",
            "344665__daymonjlong__knife-slide", "699534__coin_small", "213988__coin_medium"
        };

        readonly AudioClip[] musicClips = new AudioClip[Tracks.Length];
        readonly AudioClip[] effectsClips = new AudioClip[Sounds.Length];
        readonly AudioSource[] voices = new AudioSource[6];
        readonly float[] voiceGains = new float[6];
        readonly Dictionary<PourBottle, AudioSource> pourSources = new();
        readonly HashSet<Grabbable> glassSounds = new();
        AudioSource music, rattle;
        AudioClip wantedMusic;
        float fade, trackGain, wantedTrackGain, musicVolume, effectsVolume;
        int nextVoice, observedCash;
        bool suspended, resumeMusic;
        OrderManager orders;
        Transform servePoint;
        CuttingStation cutting;
        ShakerMinigame shaking;
        BloodMinigame blood;

        public float MusicVolume
        {
            get => musicVolume;
            set
            {
                PreviewMusicVolume(value);
                SaveMusicVolume();
            }
        }

        public float EffectsVolume
        {
            get => effectsVolume;
            set
            {
                PreviewEffectsVolume(value);
                SaveEffectsVolume();
            }
        }

        public void PreviewMusicVolume(float value) => musicVolume = Mathf.Clamp01(value);

        public void PreviewEffectsVolume(float value)
        {
            effectsVolume = Mathf.Clamp01(value);
            if (effectsVolume == 0f) StopTransientAudio();
        }

        public void SaveMusicVolume() => SaveVolume(MusicKey, musicVolume);

        public void SaveEffectsVolume() => SaveVolume(EffectsKey, effectsVolume);

        void Awake()
        {
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
            effectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, 1f));
            music = AddSource(transform, "Bar music", false, true);
            for (int i = 0; i < voices.Length; i++)
                voices[i] = AddSource(transform, "Original effect", true, false);
            for (int i = 0; i < effectsClips.Length; i++)
                effectsClips[i] = LoadClip("SFX/", Sounds[i]);
        }

        public void PlayMusic(Track track)
        {
            int index = (int)track;
            if (!musicClips[index]) musicClips[index] = LoadClip("Music/", Tracks[index]);
            wantedMusic = musicClips[index];
            // Match the original track trim and its quieter music bus.
            wantedTrackGain = track == Track.Bar ? .40f : .425f;
        }

        public void Play(Cue cue, Transform emitter = null)
        {
            PlayAt(cue, emitter ? emitter.position : transform.position, emitter != null);
        }

        public void WatchBottle(PourBottle bottle)
        {
            if (!bottle || pourSources.ContainsKey(bottle)) return;
            var source = AddSource(bottle.Spout ? bottle.Spout : bottle.transform, "Pouring audio", true, true);
            source.clip = effectsClips[(int)Cue.LiquidPour];
            pourSources.Add(bottle, source);
        }

        public void WatchGlass(Grabbable vessel)
        {
            if (vessel && glassSounds.Add(vessel)) vessel.Acquired += PlayGlassPickup;
        }

        public void WatchOrders(OrderManager orderManager, Transform emitter)
        {
            if (orders) orders.OrderServed -= PlayPayout;
            orders = orderManager;
            servePoint = emitter;
            observedCash = orders ? orders.Cash : 0;
            if (orders) orders.OrderServed += PlayPayout;
        }

        public void WatchActivities(CuttingStation board, ShakerMinigame shakerMinigame, Transform shakerEmitter, BloodMinigame bloodMinigame)
        {
            if (cutting) cutting.BladeStroke -= PlayCut;
            if (shaking) shaking.Pumped -= PlayRattle;
            if (blood) blood.TargetHit -= PlayBloodHit;
            if (rattle) Destroy(rattle.gameObject);

            cutting = board;
            shaking = shakerMinigame;
            blood = bloodMinigame;
            rattle = shakerEmitter ? AddSource(shakerEmitter, "Shaker rattle audio", true, false) : null;
            if (rattle) rattle.clip = effectsClips[(int)Cue.ShakerRattle];
            if (cutting) cutting.BladeStroke += PlayCut;
            if (shaking) shaking.Pumped += PlayRattle;
            if (blood) blood.TargetHit += PlayBloodHit;
        }

        void LateUpdate()
        {
            if (suspended) return;
            UpdateMusic(Time.unscaledDeltaTime);
            if (effectsVolume == 0f) return;
            for (int i = 0; i < voices.Length; i++) voices[i].volume = voiceGains[i] * effectsVolume;
            if (rattle) rattle.volume = .56f * effectsVolume;
            foreach (var bottle in pourSources)
            {
                var source = bottle.Value;
                if (!source || !source.clip) continue;
                if (bottle.Key && bottle.Key.IsPouring)
                {
                    source.volume = .60f * effectsVolume;
                    if (!source.isPlaying) source.Play();
                }
                else if (source.isPlaying) source.Stop();
            }
        }

        void UpdateMusic(float deltaTime)
        {
            if (music.clip != wantedMusic)
            {
                fade = Mathf.MoveTowards(fade, 0f, deltaTime / FadeOutSeconds);
                if (fade <= 0f)
                {
                    music.Stop();
                    music.clip = wantedMusic;
                    trackGain = wantedTrackGain;
                    music.volume = 0f;
                    if (wantedMusic) music.Play();
                }
            }
            else if (music.clip) fade = Mathf.MoveTowards(fade, 1f, deltaTime / FadeInSeconds);
            music.volume = fade * trackGain * musicVolume;
        }

        void PlayAt(Cue cue, Vector3 position, bool spatial)
        {
            var clip = effectsClips[(int)cue];
            if (!clip || !isActiveAndEnabled || suspended || effectsVolume <= 0f) return;

            // Use an idle voice first and recycle the oldest when there is a burst.
            int index = nextVoice;
            for (int offset = 0; offset < voices.Length; offset++)
            {
                int candidate = (nextVoice + offset) % voices.Length;
                if (voices[candidate].isPlaying) continue;
                index = candidate;
                break;
            }
            nextVoice = (index + 1) % voices.Length;
            var source = voices[index];
            source.transform.position = position;
            source.spatialBlend = spatial ? .85f : 0f;
            float gain = cue switch
            {
                Cue.Click or Cue.Pause => .45f,
                Cue.Entrance or Cue.KnifeStab => .52f,
                Cue.KnifeDraw => .58f,
                Cue.KnifeSlice or Cue.GlassPickup => .68f,
                Cue.CoinSmall => .72f,
                _ => .62f
            };
            voiceGains[index] = gain;
            source.volume = gain * effectsVolume;
            source.clip = clip;
            source.Play();
        }

        void PlayGlassPickup(Grabbable grabbed) => Play(Cue.GlassPickup, grabbed.transform);

        void PlayPayout(ScoreResult result)
        {
            int earned = orders.Cash - observedCash;
            observedCash = orders.Cash;
            if (result.IsSatisfactory && earned > 0) Play(earned >= 30 ? Cue.CoinMedium : Cue.CoinSmall, servePoint);
        }

        void PlayCut(CuttingTask task, Vector3 position, bool clean) =>
            PlayAt(clean && task == CuttingTask.LemonSlice ? Cue.KnifeSlice : Cue.KnifeStab, position, true);

        void PlayBloodHit(Vector3 position) => PlayAt(Cue.KnifeStab, position, true);

        void PlayRattle()
        {
            if (!rattle || !rattle.isActiveAndEnabled || !rattle.clip || suspended || effectsVolume <= 0f) return;
            rattle.volume = .56f * effectsVolume;
            rattle.Play();
        }

        static AudioSource AddSource(Transform parent, string name, bool spatial, bool loop)
        {
            var node = new GameObject(name);
            node.transform.SetParent(parent, false);
            var source = node.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = spatial ? .85f : 0f;
            source.dopplerLevel = 0f;
            source.minDistance = .45f;
            source.maxDistance = 5f;
            return source;
        }

        static AudioClip LoadClip(string directory, string name)
        {
            var clip = Resources.Load<AudioClip>(AssetRoot + directory + name);
            if (!clip) Debug.LogWarning("TipsyXR audio clip missing: " + directory + name);
            return clip;
        }

        static void SaveVolume(string key, float value)
        {
            PlayerPrefs.SetFloat(key, value);
            PlayerPrefs.Save();
        }

        void OnDisable()
        {
            if (music) music.Stop();
            StopTransientAudio();
            if (music) music.clip = null;
            fade = 0f;
            resumeMusic = false;
        }

        void OnApplicationPause(bool paused)
        {
            if (suspended == paused) return;
            suspended = paused;
            if (paused)
            {
                resumeMusic = music && music.isPlaying;
                if (resumeMusic) music.Pause();
                StopTransientAudio();
            }
            else if (resumeMusic && music)
            {
                music.UnPause();
                resumeMusic = false;
            }
        }

        void StopTransientAudio()
        {
            if (rattle) rattle.Stop();
            foreach (var voice in voices)
                if (voice) voice.Stop();
            foreach (var source in pourSources.Values)
                if (source) source.Stop();
        }

        void OnDestroy()
        {
            foreach (var glass in glassSounds)
                if (glass) glass.Acquired -= PlayGlassPickup;
            if (orders) orders.OrderServed -= PlayPayout;
            if (cutting) cutting.BladeStroke -= PlayCut;
            if (shaking) shaking.Pumped -= PlayRattle;
            if (blood) blood.TargetHit -= PlayBloodHit;
            foreach (var source in pourSources.Values)
                if (source) Destroy(source.gameObject);
            if (rattle) Destroy(rattle.gameObject);
        }
    }
}
