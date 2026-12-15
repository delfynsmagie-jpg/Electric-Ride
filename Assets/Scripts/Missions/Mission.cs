using System.Collections.Generic;
using UnityEngine;

namespace ElectricRide.Missions
{
    /// <summary>One delivery job: pick up at a shop, drop at one or more doors, maybe against the clock.</summary>
    public sealed class Mission
    {
        public enum Kind { Parcel, Food, Express, Multi }

        public struct Stop
        {
            public Vector3 position;
            public string name;
            public bool pickup;
        }

        public Kind kind;
        public string title, from;
        public readonly List<Stop> stops = new List<Stop>();
        public int reward, xp;
        public float timeLimit;          // seconds, 0 = none
        public float distance;           // metres along the stops
        public float startTime;
        public int step;

        public Stop Current => stops[Mathf.Clamp(step, 0, stops.Count - 1)];
        public bool Finished => step >= stops.Count;
        public float TimeLeft => timeLimit > 0f ? timeLimit - (Time.time - startTime) : float.PositiveInfinity;
        public int Deliveries { get { int n = 0; foreach (var s in stops) if (!s.pickup) n++; return n; } }

        public string StepText
        {
            get
            {
                if (Finished) return "Livraison terminée";
                var s = Current;
                return s.pickup ? "Récupère la commande : " + s.name : "Livre au " + s.name;
            }
        }

        public string Summary
        {
            get
            {
                int n = Deliveries;
                string to = n == 1 ? stops[stops.Count - 1].name : n + " adresses";
                return from + " → " + to + " · " + (distance / 1000f).ToString("0.0") + " km";
            }
        }
    }
}
