using System.Collections.Generic;
using UnityEngine;

namespace ElectricRide.City
{
    /// <summary>A position and orientation inside a shop (staff, displays, mannequins...).</summary>
    public struct Spot
    {
        public Vector3 position;
        public Quaternion rotation;
        public string id;

        public Spot(Vector3 p, Quaternion r, string id = null)
        {
            position = p;
            rotation = r;
            this.id = id;
        }
    }

    /// <summary>
    /// What the city builder leaves for the living part of a shop you can walk into: the
    /// door, where the staff stand, the counter, the stage or lift, the display spots, the
    /// lights. The static geometry (walls, furniture) is already batched into the city.
    /// Local frame: origin at the floor centre, +Z towards the street (the shop front).
    /// </summary>
    public sealed class ShopLayout
    {
        public string id, name;
        public Vector3 center;
        public Quaternion rotation;
        public float width, depth, height, ceiling;
        public Vector3 door;
        public float doorWidth = 2.4f, doorHeight = 2.7f;
        public Spot staff, counter;
        public string staffName = "", greeting = "", counterLabel = "PARLER";
        public bool hasStage;
        public Spot stage;
        public float stageRadius = 2.2f;
        public readonly List<Spot> displays = new List<Spot>();
        public readonly List<Spot> workers = new List<Spot>();
        public readonly List<Spot> mannequins = new List<Spot>();
        public readonly List<Vector3> lights = new List<Vector3>();
        public readonly List<Color> lightColors = new List<Color>();
        public float lightRange = 11f, lightIntensity = 2.2f;

        public Vector3 W(float x, float y, float z) => center + rotation * new Vector3(x, y, z);
        public Quaternion Yaw(float degrees) => rotation * Quaternion.Euler(0f, degrees, 0f);
        public Vector3 Front => rotation * Vector3.forward;

        public Vector3 ToLocal(Vector3 world) => Quaternion.Inverse(rotation) * (world - center);

        /// <summary>True inside the walls (used to greet the customer and light the shop).</summary>
        public bool Contains(Vector3 world)
        {
            Vector3 l = ToLocal(world);
            return Mathf.Abs(l.x) < width * 0.5f - 0.2f && l.z > -depth * 0.5f + 0.2f && l.z < depth * 0.5f - 0.05f && l.y > -1f && l.y < ceiling;
        }

        public void AddLight(float x, float y, float z, Color color)
        {
            lights.Add(W(x, y, z));
            lightColors.Add(color);
        }
    }
}
