using System;
using System.Collections.Generic;
using UnityEngine;

namespace ElectricRide.Core
{
    /// <summary>
    /// Something the player can use on foot: a shop counter, a seller, the mission desk.
    /// The HUD's action button shows its label when the player stands close enough.
    /// </summary>
    public sealed class Interactable : MonoBehaviour
    {
        public string label = "PARLER";
        public float radius = 2.2f;
        public Action onInteract;

        static readonly List<Interactable> all = new List<Interactable>();
        public static IReadOnlyList<Interactable> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => all.Clear();

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        public static Interactable Create(Transform parent, Vector3 position, string label, float radius, Action action)
        {
            var go = new GameObject("Interact_" + label);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var i = go.AddComponent<Interactable>();
            i.label = label;
            i.radius = radius;
            i.onInteract = action;
            return i;
        }

        /// <summary>Closest interactable within its radius (horizontal distance, 1.5 m of height).</summary>
        public static Interactable Nearest(Vector3 p, out float distance)
        {
            Interactable best = null;
            distance = float.MaxValue;
            foreach (var i in all)
            {
                if (i == null || i.onInteract == null) continue;
                Vector3 d = i.transform.position - p;
                if (Mathf.Abs(d.y) > 1.5f) continue;
                d.y = 0f;
                float m = d.magnitude;
                if (m < i.radius && m < distance) { best = i; distance = m; }
            }
            return best;
        }
    }
}
