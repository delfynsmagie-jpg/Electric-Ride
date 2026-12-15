using UnityEngine;

namespace ElectricRide.City
{
    /// <summary>
    /// Drives every traffic light of the city through the shared lamp materials: the avenue
    /// (phase A) and the cross streets (phase B) alternate, with amber and a short all-red.
    /// </summary>
    public sealed class TrafficLightCycle : MonoBehaviour
    {
        public float greenA = 18f, greenB = 12f, amber = 3f, allRed = 1.5f;
        Material[] lampsA, lampsB;
        int shown = -1;

        static readonly Color[] On =
        {
            new Color(4f, 0.25f, 0.18f),   // red
            new Color(3.6f, 1.9f, 0.1f),   // amber
            new Color(0.25f, 3.4f, 1.2f)   // green
        };

        void Awake()
        {
            lampsA = new[] { CityMaterials.TrafficLamp('A', 0), CityMaterials.TrafficLamp('A', 1), CityMaterials.TrafficLamp('A', 2) };
            lampsB = new[] { CityMaterials.TrafficLamp('B', 0), CityMaterials.TrafficLamp('B', 1), CityMaterials.TrafficLamp('B', 2) };
            Apply(0f);
        }

        void Update() => Apply(Time.time);

        /// <summary>Lamp lit for each phase at a time: 0 red, 1 amber, 2 green.</summary>
        public void StateAt(float time, out int a, out int b)
        {
            float period = greenA + amber + allRed + greenB + amber + allRed;
            float t = Mathf.Repeat(time, period);
            a = 0; b = 0;
            if (t < greenA) a = 2;
            else if ((t -= greenA) < amber) a = 1;
            else if ((t -= amber) < allRed) { }
            else if ((t -= allRed) < greenB) b = 2;
            else if ((t -= greenB) < amber) b = 1;
        }

        void Apply(float time)
        {
            StateAt(time, out int a, out int b);
            int key = a * 3 + b;
            if (key == shown || lampsA == null) return;
            shown = key;
            for (int i = 0; i < 3; i++)
            {
                Core.MaterialLibrary.SetEmission(lampsA[i], i == a ? On[i] : Color.black);
                Core.MaterialLibrary.SetEmission(lampsB[i], i == b ? On[i] : Color.black);
            }
        }
    }
}
