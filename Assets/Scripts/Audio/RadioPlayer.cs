using System;
using ElectricRide.Core;
using UnityEngine;

namespace ElectricRide.Audio
{
    /// <summary>
    /// The in-game radio: four stations (Électro, Chill, Hip-hop, Rock) of original tracks
    /// made by tools/make_music.py. Plays the tracks of the chosen station one after the
    /// other, crossfades when the station or the track changes, keeps playing in the menus
    /// and the phone. Station and volume are in the settings (0 = radio off).
    /// </summary>
    public sealed class RadioPlayer : MonoBehaviour
    {
        public struct Track
        {
            public string file, title;
            public Track(string f, string t) { file = f; title = t; }
        }

        public static readonly string[] StationNames = { "OFF", "ÉLECTRO", "CHILL", "HIP-HOP", "ROCK" };
        public static readonly string[] StationLongNames = { "Radio éteinte", "Électro FM", "Chill Radio", "Hip-Hop 24", "Rock Express" };

        /// <summary>Tracks of each station (index 1..4; 0 is "off").</summary>
        public static readonly Track[][] Stations =
        {
            new Track[0],
            new[] { new Track("electro_1", "Neon Avenue"), new Track("electro_2", "Volt Runner") },
            new[] { new Track("chill_1", "Dimanche au parc"), new Track("chill_2", "Rue des Lilas") },
            new[] { new Track("hiphop_1", "Bitume"), new Track("hiphop_2", "Boulevard") },
            new[] { new Track("rock_1", "Pleine charge"), new Track("rock_2", "Survolté") },
        };

        const string Folder = "ElectricRide/Music/";
        const float Fade = 2.5f;

        public static RadioPlayer Current { get; private set; }
        /// <summary>Raised when a track starts: station index and track title (for a toast).</summary>
        public static event Action<int, string> TrackStarted;

        AudioSource a, b;          // a = playing, b = fading out
        int station = -1, trackIndex;
        float fadeT = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; TrackStarted = null; }

        public static RadioPlayer Create()
        {
            if (Current != null) return Current;
            var go = new GameObject("Radio");
            DontDestroyOnLoad(go);
            return go.AddComponent<RadioPlayer>();
        }

        public int Station => station;
        public string NowPlaying => station > 0 && a != null && a.clip != null ? Stations[station][trackIndex].title : "";

        void Awake()
        {
            Current = this;
            a = NewSource();
            b = NewSource();
            GameSettings.Changed += OnSettings;
        }

        void OnDestroy()
        {
            GameSettings.Changed -= OnSettings;
            if (Current == this) Current = null;
        }

        AudioSource NewSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 0f;
            s.ignoreListenerPause = true;   // keeps playing in the menus
            s.priority = 0;
            s.volume = 0f;
            return s;
        }

        void Start() => OnSettings();

        void OnSettings()
        {
            var s = GameSettings.Ensure();
            int want = Mathf.Clamp(s.radioStation, 0, Stations.Length - 1);
            if (want != station) SetStation(want, s.radioTrack);
        }

        /// <summary>Switches station (0 = off) and starts its track number `track`.</summary>
        public void SetStation(int index, int track = 0)
        {
            station = Mathf.Clamp(index, 0, Stations.Length - 1);
            if (station == 0)
            {
                Swap(null);
                return;
            }
            var list = Stations[station];
            Play((track % list.Length + list.Length) % list.Length);
        }

        /// <summary>Next track of the current station.</summary>
        public void Next()
        {
            if (station <= 0) return;
            Play((trackIndex + 1) % Stations[station].Length);
        }

        void Play(int index)
        {
            trackIndex = index;
            var t = Stations[station][index];
            var clip = Resources.Load<AudioClip>(Folder + t.file);
            if (clip == null)
            {
                Debug.LogWarning("[Radio] missing track " + t.file);
                return;
            }
            Swap(clip);
            var s = GameSettings.Ensure();
            if (s.radioTrack != index)
            {
                s.radioTrack = index;
                s.Persist();
            }
            TrackStarted?.Invoke(station, t.title);
        }

        void Swap(AudioClip clip)
        {
            // the old track fades out on b while the new one fades in on a
            var old = b;
            b = a;
            a = old;
            a.Stop();
            var unused = a.clip;
            a.clip = clip;
            if (unused != null && unused != b.clip && unused != clip) Resources.UnloadAsset(unused);
            a.volume = 0f;
            if (clip != null) a.Play();
            fadeT = 0f;
        }

        void Update()
        {
            float target = GameSettings.Ensure().musicVolume * 0.7f;
            fadeT = Mathf.Min(1f, fadeT + Time.unscaledDeltaTime / Fade);
            a.volume = a.clip != null ? target * fadeT : 0f;
            b.volume = target * (1f - fadeT);
            if (fadeT >= 1f && b.isPlaying) b.Stop();
            // next track a little before the end so the two overlap
            if (station > 0 && a.clip != null && a.isPlaying && a.time > a.clip.length - Fade * 0.8f && fadeT >= 1f) Next();
            else if (station > 0 && a.clip != null && !a.isPlaying && fadeT >= 1f && Application.isFocused) Next();
        }
    }
}
