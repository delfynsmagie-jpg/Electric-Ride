using System;
using UnityEngine;

namespace ElectricRide.Core
{
    /// <summary>
    /// The GPS destination: set from the phone (map, shops) and by missions. The HUD shows
    /// it as a pill with the distance, the mini-map as a marker, the world as a light beam.
    /// </summary>
    public static class Waypoint
    {
        public static bool Active { get; private set; }
        public static Vector3 Position { get; private set; }
        public static string Label { get; private set; } = "";
        public static Color Color { get; private set; } = new Color(0.2f, 0.75f, 1f);
        /// <summary>Cleared automatically when the player arrives (missions clear it themselves).</summary>
        public static bool ClearOnArrival { get; private set; }
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Active = false; Changed = null; Label = ""; }

        public static void Set(Vector3 position, string label, Color color, bool clearOnArrival = true)
        {
            Active = true;
            Position = position;
            Label = label ?? "";
            Color = color;
            ClearOnArrival = clearOnArrival;
            Changed?.Invoke();
        }

        public static void Clear()
        {
            if (!Active) return;
            Active = false;
            Changed?.Invoke();
        }
    }
}
