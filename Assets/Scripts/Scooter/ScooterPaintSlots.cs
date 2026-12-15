using System;
using System.Collections.Generic;
using UnityEngine;

namespace ElectricRide.Scooter
{
    /// <summary>Remembers which model material each renderer slot uses, so the garage can repaint.</summary>
    public sealed class ScooterPaintSlots : MonoBehaviour
    {
        [Serializable]
        public struct Names
        {
            public string[] materials;
        }

        public List<Renderer> renderers = new List<Renderer>();
        public List<Names> names = new List<Names>();
    }
}
