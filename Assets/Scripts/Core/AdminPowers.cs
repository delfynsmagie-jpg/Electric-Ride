using System;
using UnityEngine;

namespace ElectricRide.Core
{
    /// <summary>
    /// The administrator's switches (menu admin). They are kept on the phone, and only work
    /// while the device holds the owner access: without it every switch reads "off".
    /// </summary>
    public static class AdminPowers
    {
        const string PrefKey = "er_admin_powers";

        [Flags]
        enum Bits { None = 0, Battery = 1, Indestructible = 2, Energy = 4 }

        static Bits? bits;

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            bits = null;
            Changed = null;
        }

        static Bits Current
        {
            get
            {
                if (!bits.HasValue) bits = (Bits)PlayerPrefs.GetInt(PrefKey, 0);
                return bits.Value;
            }
        }

        static bool Get(Bits b) => OwnerAccess.IsOwner && (Current & b) != 0;

        static void Set(Bits b, bool on)
        {
            var v = on ? Current | b : Current & ~b;
            bits = v;
            PlayerPrefs.SetInt(PrefKey, (int)v);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>The battery of the ridden scooter never runs down.</summary>
        public static bool InfiniteBattery { get => Get(Bits.Battery); set => Set(Bits.Battery, value); }

        /// <summary>Falls no longer damage the scooter.</summary>
        public static bool Indestructible { get => Get(Bits.Indestructible); set => Set(Bits.Indestructible, value); }

        /// <summary>The sprint energy bar stays full.</summary>
        public static bool InfiniteEnergy { get => Get(Bits.Energy); set => Set(Bits.Energy, value); }

        /// <summary>Everything off (when the access is removed).</summary>
        public static void ClearAll()
        {
            bits = Bits.None;
            PlayerPrefs.SetInt(PrefKey, 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
