using System;
using UnityEngine;

namespace ElectricRide.Core
{
    /// <summary>
    /// Player settings (Paramètres): graphics level, frame rate, sound volumes, camera
    /// sensitivity and HUD options. Saved on the phone and applied immediately.
    /// </summary>
    [Serializable]
    public sealed class GameSettings
    {
        const string PrefKey = "er_settings_v1";

        public int graphics = -1;          // -1 = detect from the device
        public int targetFps = 60;         // 30 or 60
        public float masterVolume = 0.9f;
        public float engineVolume = 0.8f;
        public float ambienceVolume = 0.6f;
        public float musicVolume = 0.55f;
        /// <summary>Radio station (RadioPlayer.Stations): 0 = off, 1 Électro, 2 Chill, 3 Hip-hop, 4 Rock.</summary>
        public int radioStation = 1;
        public int radioTrack;
        public float cameraSensitivity = 1f;
        /// <summary>Camera vibration on rough ground and at speed (0 = off).</summary>
        public float cameraShake = 1f;
        public bool showFps;
        public bool showMinimapHints = true;
        public bool vibration = true;

        public static GameSettings Current { get; private set; }
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; Changed = null; }

        public static GameSettings Load()
        {
            GameSettings s = null;
            string json = PlayerPrefs.GetString(PrefKey, "");
            if (!string.IsNullOrEmpty(json))
            {
                // overwrite a fresh object so settings added in an update keep their defaults
                try { s = new GameSettings(); JsonUtility.FromJsonOverwrite(json, s); }
                catch (Exception e) { Debug.LogWarning("[Settings] unreadable, using defaults: " + e.Message); }
            }
            if (s == null) s = new GameSettings();
            if (s.graphics < 0 || s.graphics > 3) s.graphics = (int)GraphicsQuality.DetectDefault();
            s.targetFps = s.targetFps <= 30 ? 30 : 60;
            s.masterVolume = Mathf.Clamp01(s.masterVolume);
            s.engineVolume = Mathf.Clamp01(s.engineVolume);
            s.ambienceVolume = Mathf.Clamp01(s.ambienceVolume);
            s.musicVolume = Mathf.Clamp01(s.musicVolume);
            s.radioStation = Mathf.Clamp(s.radioStation, 0, 4);
            s.radioTrack = Mathf.Max(0, s.radioTrack);
            s.cameraSensitivity = Mathf.Clamp(s.cameraSensitivity, 0.3f, 2.5f);
            s.cameraShake = Mathf.Clamp01(s.cameraShake);
            Current = s;
            return s;
        }

        public static GameSettings Ensure() => Current ?? Load();

        public void Apply()
        {
            GraphicsQuality.Apply((GraphicsLevel)graphics);
            Application.targetFrameRate = targetFps;
            QualitySettings.vSyncCount = 0;
            AudioListener.volume = masterVolume;
        }

        /// <summary>Writes the settings without applying them again (small changes such as the radio track).</summary>
        public void Persist()
        {
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        public void Save()
        {
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
            Apply();
            Changed?.Invoke();
        }

        public static readonly string[] GraphicsNames = { "Faible", "Moyen", "Élevé", "Ultra" };
    }
}
