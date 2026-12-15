using ElectricRide.Core;
using ElectricRide.Player;
using UnityEngine;

namespace ElectricRide.City
{
    /// <summary>A pillar of light and a ground ring at the GPS destination, visible from afar.</summary>
    public sealed class WaypointBeacon : MonoBehaviour
    {
        public PlayerController player;
        public float arrivalRadius = 6f;
        Material mat;
        Transform beam;

        public static WaypointBeacon Create(PlayerController player)
        {
            var go = new GameObject("WaypointBeacon");
            var b = go.AddComponent<WaypointBeacon>();
            b.player = player;
            b.mat = MaterialLibrary.CreateEmissiveInstance("waypoint_beam", new Color(0.2f, 0.75f, 1f), new Color(0.6f, 2.2f, 3f));
            var md = new MeshData();
            md.AddCylinder(Vector3.zero, 0.22f, 40f, 16, Quaternion.identity, false, false);
            md.AddTube(Vector3.up * 0.02f, Vector3.up * 0.05f, 1.6f, 32, false);
            b.beam = new GameObject("Beam").transform;
            b.beam.SetParent(go.transform, false);
            b.beam.gameObject.AddComponent<MeshFilter>().sharedMesh = md.ToMesh("WaypointBeam");
            var mr = b.beam.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = b.mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            b.beam.gameObject.SetActive(false);
            return b;
        }

        void Update()
        {
            bool on = Waypoint.Active;
            if (beam.gameObject.activeSelf != on) beam.gameObject.SetActive(on);
            if (!on) return;
            transform.position = Waypoint.Position;
            Color c = Waypoint.Color;
            float pulse = 1.6f + Mathf.Sin(Time.time * 3f) * 0.5f;
            MaterialLibrary.SetEmission(mat, c * pulse);
            if (Waypoint.ClearOnArrival && player != null)
            {
                Vector3 d = player.transform.position - Waypoint.Position;
                d.y = 0f;
                if (d.sqrMagnitude < arrivalRadius * arrivalRadius) Waypoint.Clear();
            }
        }
    }
}
