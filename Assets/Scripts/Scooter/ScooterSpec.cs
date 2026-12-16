using UnityEngine;

namespace ElectricRide.Scooter
{
    public enum DriveLayout { Rear, Front, Dual }
    public enum StemStyle { Classic, VBar, Sport }

    /// <summary>
    /// Every number that defines one scooter model: performance, chassis, suspension,
    /// handling, lights and colours. Adding a model = adding a spec, no code change.
    /// Real brands are only used as proportion references; names and looks are original.
    /// </summary>
    [CreateAssetMenu(menuName = "Electric Ride/Scooter Spec", fileName = "ScooterSpec")]
    public sealed class ScooterSpec : ScriptableObject
    {
        [Header("Identity")]
        public string id = "volt_s1";
        public string displayName = "Volt S1";
        [Range(1, 5)] public int category = 1;
        [TextArea] public string description = "";
        public int price;
        [Tooltip("Only the game's administrator owns it: never sold, never shown in the showroom.")]
        public bool adminOnly;

        /// <summary>The big models (categories 4 and 5) carry LED strips on the stem, switched on and off by the rider.</summary>
        public bool HasStemLeds => category >= 4;

        [Header("Performance")]
        [Tooltip("Gameplay top speed (km/h).")] public float topSpeedKmh = 25f;
        [Tooltip("Peak electrical power of all motors (W).")] public float peakPowerW = 600f;
        [Tooltip("Peak torque per motor at the wheel (N.m).")] public float peakTorqueNm = 16f;
        public DriveLayout drive = DriveLayout.Rear;
        [Tooltip("Scooter mass without rider (kg).")] public float massKg = 15f;
        public float batteryWh = 280f;
        [Tooltip("Drag area CdA with rider (m2).")] public float dragArea = 0.45f;
        public float rollingResistance = 0.012f;

        [Header("Brakes")]
        [Tooltip("Total brake force at full lever (N).")] public float brakeForceN = 420f;
        [Range(0f, 1f)] public float frontBrakeShare = 0.55f;
        [Range(0f, 1f)] public float regenStrength = 0.15f;

        [Header("Chassis (meters)")]
        public float wheelRadius = 0.11f;
        public float tireWidth = 0.055f;
        public float wheelbase = 0.86f;
        [Tooltip("Top of the deck above the ground at rest.")] public float deckHeight = 0.12f;
        public float deckLength = 0.52f;
        public float deckWidth = 0.15f;
        public float deckThickness = 0.05f;
        public float handlebarHeight = 1.08f;
        public float handlebarWidth = 0.44f;
        public StemStyle stemStyle = StemStyle.Classic;
        public bool offroadTires;

        [Header("Suspension")]
        public float frontTravel = 0.025f;
        public float rearTravel = 0.02f;
        [Tooltip("1 = 30% sag with a 75 kg rider.")] public float springStiffness = 1f;
        [Range(0.1f, 1.5f)] public float dampingRatio = 0.6f;
        public bool visibleFrontSpring;
        public bool visibleRearSpring;

        [Header("Handling")]
        public float tireGrip = 1.0f;
        public float maxSteerAngle = 28f;
        public float highSpeedSteerAngle = 4f;
        public float maxLeanAngle = 32f;
        public float wheelieAngle = 16f;

        [Header("Lights")]
        public bool hasTurnSignals;
        public bool dualHeadlights;

        [Header("Look")]
        public Color bodyColor = new Color(0.12f, 0.12f, 0.13f);
        public Color accentColor = new Color(0.24f, 0.86f, 0.52f);
        public Color deckColor = new Color(0.07f, 0.07f, 0.08f);

        [Header("Ride modes (fraction of top speed)")]
        [Range(0.2f, 1f)] public float ecoFraction = 0.6f;
        [Range(0.2f, 1f)] public float driveFraction = 0.8f;

        [Header("Audio")]
        public float motorPitch = 1f;

        public float TopSpeedMs => topSpeedKmh / 3.6f;
        public int MotorCount => drive == DriveLayout.Dual ? 2 : 1;
        public bool HasFrontSuspension => frontTravel >= 0.04f;
        public bool HasRearSuspension => rearTravel >= 0.04f;
    }
}
