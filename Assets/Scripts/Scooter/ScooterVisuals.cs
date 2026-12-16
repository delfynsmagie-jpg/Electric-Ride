using ElectricRide.Core;
using UnityEngine;

namespace ElectricRide.Scooter
{
    /// <summary>
    /// Animates the moving parts of a scooter model from the physics state: steering,
    /// suspension travel, wheel spin, swing arms, springs, kickstand and lights.
    /// </summary>
    public sealed class ScooterVisuals : MonoBehaviour
    {
        public ScooterController controller;
        public Transform steer;           // rotates around the steering axis (local Y)
        public Transform frontHolder;     // slides along the steering axis
        public Transform frontSpin;       // spins around local X
        public Transform rearHolder;      // moves vertically in body space
        public Transform rearSpin;
        public Transform rearArm;         // swing arm pivot (optional)
        public Transform rearSpring;      // stretched between two points (optional)
        public Transform rearSpringTop;
        public Transform kickstand;
        public Transform visualRoot;      // tilted on the kickstand when parked
        public Transform gripLeft, gripRight, footFront, footRear, riderAnchor;
        public float rakeDegrees = 14f;
        public float rearArmLength = 0.3f;
        [Tooltip("Rear shock lower mount, relative to the rear axle (scooter space).")]
        public Vector3 rearSpringBottomOffset = new Vector3(0f, 0.02f, 0.06f);
        [Tooltip("Length of the shock mesh at scale 1.")]
        public float rearSpringLength = 0.12f;

        public Material headlightMat, tailLightMat, displayMat;
        [Tooltip("Per-scooter material of the stem LED strips (big models only).")]
        public Material stemLedMat;
        [Tooltip("Colour of the stem LEDs (the Custom Lab LED colour).")]
        public Color stemLedColor = new Color(0.2f, 1f, 0.7f);
        public Light headlight;
        public TextMesh speedText;
        float displayTimer;
        int shownSpeed = -1;

        static readonly Color TailIdle = new Color(1.2f, 0.05f, 0.05f);
        static readonly Color TailBrake = new Color(6f, 0.25f, 0.2f);
        static readonly Color HeadOn = new Color(5f, 5f, 4.6f);
        static readonly Color DisplayOn = new Color(0.4f, 2.2f, 1.4f);
        [Tooltip("Emission of the display while powered (the detailed model draws its own dashboard on top).")]
        public Color displayOnColor = DisplayOn;
        [Tooltip("Headlight lens emission when lit.")]
        public Color headlightOnColor = HeadOn;

        /// <summary>Held upright by a stand (shop turntable, lift, repair stand): no lean, kickstand up.</summary>
        public bool upright;
        float parkedTilt;
        bool lastPower;
        bool lastBrake;
        LightsMode lastLights;
        bool lastStemLeds;
        float ledPulse;

        void Start()
        {
            ApplyLights(true);
        }

        void LateUpdate() => Evaluate(Time.deltaTime, false);

        /// <summary>Updates every moving part; public so edit-mode tools can refresh the model.</summary>
        public void Evaluate(float dt, bool forceLights)
        {
            if (controller == null || controller.spec == null) return;
            var spec = controller.spec;
            if (forceLights) ApplyLights(true);

            if (steer != null) steer.localRotation = Quaternion.Euler(0f, controller.SteerAngle, 0f);

            // front suspension: slide along the raked steering axis
            if (frontHolder != null)
            {
                float dy = controller.Front.LocalCenterY - spec.wheelRadius;
                frontHolder.localPosition = Vector3.up * (dy / Mathf.Cos(rakeDegrees * Mathf.Deg2Rad));
            }
            if (rearHolder != null)
            {
                float dy = controller.Rear.LocalCenterY - spec.wheelRadius;
                rearHolder.localPosition = new Vector3(0f, spec.wheelRadius + dy, -spec.wheelbase * 0.5f);
                if (rearArm != null)
                {
                    float angle = Mathf.Asin(Mathf.Clamp(dy / Mathf.Max(0.05f, rearArmLength), -0.9f, 0.9f)) * Mathf.Rad2Deg;
                    rearArm.localRotation = Quaternion.Euler(angle, 0f, 0f);
                }
            }
            if (frontSpin != null) frontSpin.localRotation = Quaternion.Euler(controller.Front.spinAngle, 0f, 0f);
            if (rearSpin != null) rearSpin.localRotation = Quaternion.Euler(controller.Rear.spinAngle, 0f, 0f);

            if (rearSpring != null && rearSpringTop != null && rearHolder != null)
            {
                Vector3 bottom = rearHolder.localPosition + rearSpringBottomOffset;
                Vector3 top = rearSpringTop.localPosition;
                Vector3 d = top - bottom;
                rearSpring.localPosition = bottom;
                if (d.sqrMagnitude > 1e-6f)
                    rearSpring.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
                rearSpring.localScale = new Vector3(1f, d.magnitude / rearSpringLength, 1f);
            }

            bool parked = controller.Body != null && controller.Body.isKinematic && !upright;
            float tiltTarget = parked ? -7f : 0f;
            parkedTilt = Mathf.MoveTowards(parkedTilt, tiltTarget, 40f * dt);
            if (visualRoot != null) visualRoot.localRotation = Quaternion.Euler(0f, 0f, -parkedTilt);
            if (kickstand != null)
                kickstand.localRotation = Quaternion.Slerp(kickstand.localRotation,
                    Quaternion.Euler(parked ? 0f : -80f, 0f, parked ? -25f : 0f), 10f * dt);

            if (controller.PoweredOn != lastPower || controller.IsBraking != lastBrake || controller.lightsMode != lastLights
                || StemLedsLit != lastStemLeds) ApplyLights(true);
            if (stemLedMat != null && lastStemLeds)
            {
                // a slow breathing glow, brighter with speed
                ledPulse += dt * (1.4f + controller.SpeedKmh * 0.05f);
                float k = 0.82f + 0.18f * Mathf.Sin(ledPulse) + Mathf.Clamp01(controller.SpeedKmh / 60f) * 0.35f;
                MaterialLibrary.SetEmission(stemLedMat, stemLedColor * (StemLedIntensity * k));
            }

            // the display shows the speed while the scooter is on
            if (speedText != null)
            {
                displayTimer -= dt;
                if (displayTimer <= 0f || forceLights)
                {
                    displayTimer = 0.12f;
                    int v = controller.PoweredOn ? Mathf.RoundToInt(controller.SpeedKmh) : -1;
                    if (forceLights && v < 0) v = 0;
                    if (v != shownSpeed)
                    {
                        shownSpeed = v;
                        speedText.text = v < 0 ? "" : v.ToString();
                    }
                }
            }
        }

        const float StemLedIntensity = 3.2f;

        /// <summary>True while the stem LEDs glow: model with LEDs, scooter on, LEDs switched on.</summary>
        /// <summary>A display on a stand (showroom turntable, Custom Lab) shows its LEDs lit too.</summary>
        public bool StemLedsLit => controller != null && controller.HasStemLeds && controller.stemLedsOn && (controller.PoweredOn || upright);

        /// <summary>Re-applies every light after a change made outside the ride (Custom Lab colour, phone switch).</summary>
        public void RefreshLights() => ApplyLights(true);

        void ApplyLights(bool force)
        {
            bool powered = controller != null && controller.PoweredOn;
            bool braking = controller != null && controller.IsBraking;
            var mode = controller != null ? controller.lightsMode : LightsMode.Auto;
            if (!force && powered == lastPower && braking == lastBrake && mode == lastLights) return;
            lastPower = powered;
            lastBrake = braking;
            lastLights = mode;
            bool on = powered && mode != LightsMode.Off;
            MaterialLibrary.SetEmission(headlightMat, on ? headlightOnColor : Color.black);
            MaterialLibrary.SetEmission(displayMat, powered ? displayOnColor : Color.black);
            MaterialLibrary.SetEmission(tailLightMat, braking ? TailBrake : on ? TailIdle : new Color(0.15f, 0f, 0f));
            if (headlight != null) headlight.enabled = on && (mode == LightsMode.On || EnvironmentState.IsDark);
            lastStemLeds = StemLedsLit;
            MaterialLibrary.SetEmission(stemLedMat, lastStemLeds ? stemLedColor * StemLedIntensity : Color.black);
        }
    }
}
