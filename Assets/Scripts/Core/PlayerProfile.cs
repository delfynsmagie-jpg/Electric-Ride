using System;
using System.Collections.Generic;
using ElectricRide.Scooter;
using UnityEngine;

namespace ElectricRide.Core
{
    /// <summary>
    /// The player's profile: name, avatar colour, level and experience, money, distance,
    /// deliveries and scooter collection. Saved on the phone (PlayerPrefs, JSON) for now;
    /// once the online phase is built, money and progression will be validated by the
    /// server and this local copy will only be a cache.
    /// </summary>
    [Serializable]
    public sealed class PlayerProfile
    {
        const string PrefKey = "er_profile_v1";
        public const int StartingMoney = 500;

        public string playerName = "Rider";
        public int avatarColor;
        public int level = 1;
        public int xp;
        public int money = StartingMoney;
        public double totalMeters;
        public int deliveries;
        public float topSpeedKmh;
        public double rideSeconds;
        public List<string> ownedScooters = new List<string> { "volt_s1" };
        public string currentScooter = "volt_s1";
        public List<ScooterTuning> tunings = new List<ScooterTuning>();
        public List<ScooterCustomization> customizations = new List<ScooterCustomization>();
        public long createdUnix;

        public static PlayerProfile Current { get; private set; }
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; Changed = null; }

        public static PlayerProfile Load()
        {
            PlayerProfile p = null;
            string json = PlayerPrefs.GetString(PrefKey, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { p = JsonUtility.FromJson<PlayerProfile>(json); }
                catch (Exception e) { Debug.LogWarning("[Profile] unreadable save, starting fresh: " + e.Message); }
            }
            if (p == null) p = new PlayerProfile { createdUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
            p.Sanitize();
            Current = p;
            return p;
        }

        public static PlayerProfile Ensure() => Current ?? Load();

        void Sanitize()
        {
            if (string.IsNullOrWhiteSpace(playerName)) playerName = "Rider";
            if (playerName.Length > 16) playerName = playerName.Substring(0, 16);
            if (ownedScooters == null) ownedScooters = new List<string>();
            if (tunings == null) tunings = new List<ScooterTuning>();
            if (customizations == null) customizations = new List<ScooterCustomization>();
            if (!ownedScooters.Contains("volt_s1")) ownedScooters.Insert(0, "volt_s1");
            if (string.IsNullOrEmpty(currentScooter) || !ownedScooters.Contains(currentScooter)) currentScooter = "volt_s1";
            level = Mathf.Max(1, LevelForXp(xp));
            money = Mathf.Max(0, money);
            avatarColor = Mathf.Clamp(avatarColor, 0, 7);
        }

        public void Save()
        {
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public ScooterTuning GetTuning(string id)
        {
            foreach (var t in tunings) if (t.id == id) return t;
            return ScooterTuning.Default(id);
        }

        public void SetTuning(ScooterTuning t)
        {
            for (int i = 0; i < tunings.Count; i++)
                if (tunings[i].id == t.id) { tunings[i] = t; return; }
            tunings.Add(t);
        }

        public ScooterCustomization GetCustomization(string id)
        {
            foreach (var c in customizations) if (c.id == id) return c;
            return ScooterCustomization.Factory(id);
        }

        public void SetCustomization(ScooterCustomization c)
        {
            for (int i = 0; i < customizations.Count; i++)
                if (customizations[i].id == c.id) { customizations[i] = c; return; }
            customizations.Add(c);
        }

        /// <summary>Pays for a garage item; false when the player cannot afford it.</summary>
        public bool TrySpend(int amount)
        {
            if (amount < 0 || money < amount) return false;
            money -= amount;
            return true;
        }

        // ------------------------------------------------------------------ progression

        /// <summary>Experience needed to go from level n to n+1.</summary>
        public static int XpForNextLevel(int lvl) => 200 + (Mathf.Max(1, lvl) - 1) * 150;

        public static int LevelForXp(int totalXp)
        {
            int lvl = 1, need = XpForNextLevel(1), left = Mathf.Max(0, totalXp);
            while (left >= need && lvl < 99) { left -= need; lvl++; need = XpForNextLevel(lvl); }
            return lvl;
        }

        /// <summary>Experience earned inside the current level, and needed for the next one.</summary>
        public void LevelProgress(out int inLevel, out int needed)
        {
            int left = xp;
            for (int l = 1; l < level; l++) left -= XpForNextLevel(l);
            inLevel = Mathf.Max(0, left);
            needed = XpForNextLevel(level);
        }

        public void AddXp(int amount)
        {
            if (amount <= 0) return;
            xp += amount;
            level = LevelForXp(xp);
        }

        /// <summary>Records riding distance; every full kilometre gives 10 XP.</summary>
        public void AddRide(float meters, float seconds, float speedKmh)
        {
            if (meters <= 0f) return;
            int kmBefore = (int)(totalMeters / 1000.0);
            totalMeters += meters;
            rideSeconds += seconds;
            topSpeedKmh = Mathf.Max(topSpeedKmh, speedKmh);
            int kmAfter = (int)(totalMeters / 1000.0);
            if (kmAfter > kmBefore) AddXp((kmAfter - kmBefore) * 10);
        }

        public static string FormatMoney(int amount)
        {
            string digits = Mathf.Abs(amount).ToString();
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && (digits.Length - i) % 3 == 0) sb.Append(' ');
                sb.Append(digits[i]);
            }
            return (amount < 0 ? "-" : "") + sb + " €";
        }

        public static readonly Color[] AvatarColors =
        {
            new Color(0.24f, 0.86f, 0.52f), new Color(0.22f, 0.71f, 1f), new Color(1f, 0.31f, 0.55f), new Color(1f, 0.54f, 0.12f),
            new Color(0.62f, 0.45f, 1f), new Color(1f, 0.82f, 0.25f), new Color(0.9f, 0.27f, 0.3f), new Color(0.85f, 0.87f, 0.9f)
        };
    }
}
