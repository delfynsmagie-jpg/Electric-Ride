using System;
using System.Collections.Generic;
using ElectricRide.Core;
using ElectricRide.Dynamics;
using UnityEngine;

namespace ElectricRide.Scooter
{
    public struct ScooterInput
    {
        public float throttle;   // 0..1
        public float brake;      // 0..1
        public float steer;      // -1..1
        public bool wheelie;
        public bool reverse;     // slow walking-speed reverse at standstill
    }

    public enum RideMode { Eco, Drive, Sport }

    public enum LightsMode { Auto, On, Off }

    /// <summary>Settings chosen in the phone app; persisted per scooter in the profile.</summary>
    [Serializable]
    public struct ScooterTuning
    {
        public string id;
        public float speedLimitKmh;   // 0 = model maximum
        public float acceleration;    // 0.4 .. 1
        public float power;           // 0.5 .. 1
        public float regen;           // 0 .. 1
        public bool singleMotor;      // dual-motor models only
        public RideMode mode;
        public LightsMode lights;
        public bool stemLedsOff;      // stem LED strips (big models): on unless switched off

        public static ScooterTuning Default(string id) => new ScooterTuning
        {
            id = id, speedLimitKmh = 0f, acceleration = 1f, power = 1f, regen = 1f, singleMotor = false,
            mode = RideMode.Sport, lights = LightsMode.Auto
        };
    }

    [Serializable]
    public sealed class WheelState
    {
        public bool isFront;
        public Vector3 localAnchor;
        public float restLength;
        public float radius;
        public bool grounded;
        public float compression;
        public float load;
        public Vector3 contactPoint;
        public Vector3 contactNormal = Vector3.up;
        public float angularSpeed;   // rad/s
        public float spinAngle;      // degrees, visual only
        public float longitudinalSlip;
        /// <summary>How far the ground under the wheel is above full compression (a kerb being climbed).</summary>
        public float climb;

        /// <summary>Wheel centre height in the scooter's local space.</summary>
        public float LocalCenterY => localAnchor.y - (restLength - compression);
    }

    /// <summary>
    /// Raycast-suspension scooter simulation: one rigid body carried by two simulated
    /// wheels, a torque/power-limited motor and front/rear brakes. Steering follows the
    /// bicycle geometry (yaw rate = v·tan(steer)/wheelbase) with a speed-dependent
    /// steering lock, and the tyres hold the line within their grip, so the scooter turns
    /// like a real one instead of sliding. The balance assist leans it moderately into
    /// turns; the wheelie is a progressive, balanced manual.
    /// Step() can be driven manually by tests for deterministic, faster-than-real-time runs.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ScooterController : MonoBehaviour
    {
        public const float RiderMassKg = 75f;
        /// <summary>Fraction of travel used by the static sag; the root sits on the ground at rest.</summary>
        public const float SagFraction = 0.3f;

        public ScooterSpec spec;
        public ScooterInput input;
        public bool manualStepping;
        public RideMode rideMode = RideMode.Sport;
        [Tooltip("Optional extra limit set from the phone app (km/h, 0 = none).")]
        public float customLimitKmh;
        [Header("Phone app settings")]
        [Range(0.4f, 1f)] public float accelerationSetting = 1f;
        [Range(0.5f, 1f)] public float powerSetting = 1f;
        [Range(0f, 1f)] public float regenSetting = 1f;
        public bool singleMotor;
        public LightsMode lightsMode = LightsMode.Auto;
        [Tooltip("Stem LED strips of the big models (they glow while the scooter is on).")]
        public bool stemLedsOn = true;

        /// <summary>True when this model has stem LED strips.</summary>
        public bool HasStemLeds => spec != null && spec.HasStemLeds;

        /// <summary>Switches the stem LEDs (no effect on models without them). Returns the new state.</summary>
        public bool ToggleStemLeds()
        {
            if (!HasStemLeds) return false;
            stemLedsOn = !stemLedsOn;
            return stemLedsOn;
        }

        [Header("Mount points (set by ScooterFactory)")]
        public Transform riderAnchor;
        public Transform gripLeft;
        public Transform gripRight;
        public Transform footFront;
        public Transform footRear;

        [Header("Handling")]
        public float rollStiffness = 60f;
        public float rollDamping = 14f;
        [Tooltip("Share of the physical lean angle shown by the scooter (riders lean less on a scooter than on a bike).")]
        public float leanFactor = 0.55f;
        public float maxVisualLean = 20f;
        [Tooltip("How quickly the yaw rate follows the steering geometry (1/s).")]
        public float yawResponse = 14f;
        [Tooltip("Seconds to close the gap to the balance angle.")] public float wheelieResponse = 0.16f;
        [Tooltip("Fastest nose rise or fall (deg/s).")] public float wheelieMaxRate = 45f;
        public float wheelieRiseTime = 0.55f;
        public float wheelieFallTime = 0.45f;

        public Rigidbody Body { get; private set; }
        public WheelState Front { get; private set; }
        public WheelState Rear { get; private set; }
        public bool HasRider { get; private set; }
        public bool PoweredOn { get; private set; }
        public float SteerAngle { get; private set; }
        public float ForwardSpeed { get; private set; }
        public float SpeedKmh => Mathf.Abs(ForwardSpeed) * 3.6f;
        public float BatteryWh { get; private set; }
        public float BatteryPercent => spec != null && CapacityWh > 0f ? 100f * BatteryWh / CapacityWh : 0f;

        // ------------------------------------------------------------------ Custom Lab performance parts

        /// <summary>Motor (power and torque), battery, brake and tyre gains; 1 = factory.</summary>
        public float PowerGain { get; private set; } = 1f;
        public float BatteryGain { get; private set; } = 1f;
        public float BrakeGain { get; private set; } = 1f;
        public float GripGain { get; private set; } = 1f;

        /// <summary>Usable battery capacity (Wh), with the Custom Lab battery.</summary>
        public float CapacityWh => spec != null ? spec.batteryWh * BatteryGain : 0f;

        public float TyreGrip => spec != null ? spec.tireGrip * GripGain : 1f;

        public void ApplyUpgrades(float power, float battery, float brakes, float grip)
        {
            float fill = CapacityWh > 0f ? BatteryWh / CapacityWh : 1f;
            PowerGain = Mathf.Clamp(power, 1f, 1.5f);
            BatteryGain = Mathf.Clamp(battery, 1f, 2f);
            BrakeGain = Mathf.Clamp(brakes, 1f, 1.6f);
            GripGain = Mathf.Clamp(grip, 1f, 1.3f);
            // the charge level is kept when the pack gets bigger
            BatteryWh = Mathf.Clamp01(fill) * CapacityWh;
        }
        public float TripMeters { get; private set; }
        public float RollDegrees { get; private set; }
        /// <summary>Nose up is positive (read from the transform, so it is valid even when parked).</summary>
        public float PitchDegrees => Mathf.Asin(Mathf.Clamp(transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
        public bool IsWheelieActive { get; private set; }
        /// <summary>0..1, how far into the wheelie the rider is (drives the rider pose).</summary>
        public float WheelieAmount { get; private set; }
        public float LateralAcceleration { get; private set; }
        /// <summary>Sideways speed of the centre of mass (m/s): ~0 while the tyres hold.</summary>
        public float SideSlipSpeed { get; private set; }
        public bool IsBraking => input.brake > 0.05f && HasRider;

        /// <summary>
        /// Burn: the rear tyre spins against the road (smoke, black marks, screech). On the
        /// spot with the brake held and the throttle open, or for an instant at a full-throttle
        /// start. Only the powerful models (from 2 500 W) have the torque for it.
        /// </summary>
        public bool Burnout { get; private set; }
        /// <summary>0..1, eases in and out, for the effects.</summary>
        public float BurnoutIntensity { get; private set; }
        public const float BurnoutMinPowerW = 2500f;
        public bool CanBurn => spec != null && spec.peakPowerW >= BurnoutMinPowerW;
        float launchBurn;
        bool launchArmed = true;
        public float LongitudinalAcceleration { get; private set; }
        public float ComHeight { get; private set; }

        public float CurrentLimitKmh
        {
            get
            {
                if (spec == null) return 0f;
                float f = rideMode == RideMode.Eco ? spec.ecoFraction : rideMode == RideMode.Drive ? spec.driveFraction : 1f;
                float limit = spec.topSpeedKmh * f;
                if (customLimitKmh > 0f) limit = Mathf.Min(limit, customLimitKmh);
                // a damaged scooter (bent fork, worn tyres) is held back
                return limit * Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(0.15f, 0.75f, Condition));
            }
        }

        // ------------------------------------------------------------------ wear and damage

        /// <summary>1 = new, 0 = wrecked. Falls lower it; the repair shop restores it.</summary>
        public float Condition { get; private set; } = 1f;
        public event Action<float> ConditionChanged;

        public void SetCondition(float c)
        {
            float v = Mathf.Clamp01(c);
            if (Mathf.Approximately(v, Condition)) return;
            Condition = v;
            ConditionChanged?.Invoke(v);
        }

        /// <summary>Damage from an impact (m/s): about 25 % for a 40 km/h hit.</summary>
        public static float DamageFor(float impactSpeed) => Mathf.Clamp((impactSpeed - 4f) * 0.035f, 0.04f, 0.45f);

        public void ApplyDamage(float impactSpeed) => SetCondition(Condition - DamageFor(impactSpeed));

        /// <summary>Brakes lose bite as the scooter gets damaged.</summary>
        public float BrakeEfficiency => Mathf.Lerp(0.65f, 1f, Mathf.InverseLerp(0.15f, 0.75f, Condition));

        public event Action<bool> PowerChanged;

        static readonly List<ScooterController> registry = new List<ScooterController>();
        public static IReadOnlyList<ScooterController> All => registry;

        float springFront, springRear, damperFront, damperRear;
        float prevForwardSpeed;
        float wheelieTime, wheelieLastRate, wheelieDisturbance;
        bool wheelieRateValid;
        readonly Collider[] riderColliders = new Collider[1];

        void OnEnable() { if (!registry.Contains(this)) registry.Add(this); }
        void OnDisable() { registry.Remove(this); }

        public void Initialize(ScooterSpec s, CapsuleCollider riderCollider)
        {
            spec = s;
            Body = GetComponent<Rigidbody>();
            Body.mass = s.massKg;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.solverIterations = 12;
            Body.linearDamping = 0f;
            Body.angularDamping = 0.8f;
            Body.maxAngularVelocity = 14f;
            riderColliders[0] = riderCollider;

            Front = new WheelState
            {
                isFront = true,
                radius = s.wheelRadius,
                restLength = s.frontTravel,
                localAnchor = new Vector3(0f, s.wheelRadius + s.frontTravel * (1f - SagFraction), s.wheelbase * 0.5f)
            };
            Rear = new WheelState
            {
                isFront = false,
                radius = s.wheelRadius,
                restLength = s.rearTravel,
                localAnchor = new Vector3(0f, s.wheelRadius + s.rearTravel * (1f - SagFraction), -s.wheelbase * 0.5f)
            };
            Front.compression = Front.restLength * SagFraction;
            Rear.compression = Rear.restLength * SagFraction;
            BatteryWh = s.batteryWh;
            ApplyMassProperties();
            Park();
        }

        void ApplyMassProperties()
        {
            float riderMass = HasRider ? RiderMassKg : 0f;
            float total = spec.massKg + riderMass;
            Body.mass = total;
            ComHeight = HasRider
                ? (spec.massKg * (spec.deckHeight * 0.8f) + riderMass * (spec.deckHeight + 0.98f)) / total
                : spec.deckHeight + 0.15f;
            Body.centerOfMass = new Vector3(0f, ComHeight, 0f);
            float wb = spec.wheelbase;
            // Diagonal inertia (x = pitch, y = yaw, z = roll), simple rider + deck approximation.
            Body.inertiaTensor = new Vector3(total * (0.08f * wb * wb + 0.1f), total * (0.06f * wb * wb + 0.02f), total * 0.09f);
            Body.inertiaTensorRotation = Quaternion.identity;

            float loadPerWheel = total * MotorModel.Gravity * 0.5f;
            springFront = MotorModel.SpringRate(loadPerWheel, spec.frontTravel, spec.springStiffness);
            springRear = MotorModel.SpringRate(loadPerWheel, spec.rearTravel, spec.springStiffness);
            damperFront = MotorModel.DamperRate(springFront, total * 0.5f, spec.dampingRatio);
            damperRear = MotorModel.DamperRate(springRear, total * 0.5f, spec.dampingRatio);
        }

        // ------------------------------------------------------------------ rider / parking

        public void SetRider(bool riding)
        {
            if (spec == null) return;
            HasRider = riding;
            if (riderColliders[0] != null) riderColliders[0].enabled = riding;
            ApplyMassProperties();
            if (riding)
            {
                Body.isKinematic = false;
                Body.WakeUp();
                SetPower(true);
            }
            else
            {
                input = default;
                SetPower(false);
                if (Body.linearVelocity.magnitude < 0.8f) Park();
            }
        }

        /// <summary>Raised when the rider is thrown off (impact speed in m/s).</summary>
        public event Action<float> Crashed;
        [Tooltip("Head-on impact speed (m/s) that throws the rider off (6.5 m/s = 23 km/h).")]
        public float crashImpactSpeed = 6.5f;
        float crashCooldown;

        void OnCollisionEnter(Collision c)
        {
            if (!HasRider || crashCooldown > 0f || c.contactCount == 0) return;
            var contact = c.GetContact(0);
            Vector3 n = contact.normal;
            if (Mathf.Abs(n.y) > 0.6f) return;                         // ground or ramps, not obstacles
            float impact = Mathf.Abs(Vector3.Dot(c.relativeVelocity, n));
            if (impact > crashImpactSpeed) Crash(impact);
        }

        /// <summary>Throws the rider off: the player controller listens and plays the fall.</summary>
        public void Crash(float impactSpeed)
        {
            if (!HasRider || crashCooldown > 0f) return;
            crashCooldown = 2f;
            Crashed?.Invoke(impactSpeed);
        }

        public void SetPower(bool on)
        {
            if (PoweredOn == on) return;
            PoweredOn = on;
            PowerChanged?.Invoke(on);
        }

        /// <summary>Stops the scooter upright on its kickstand.</summary>
        public void Park()
        {
            if (Body == null) Body = GetComponent<Rigidbody>();
            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            Body.isKinematic = true;
            Vector3 pos = transform.position;
            if (UnityEngine.Physics.Raycast(pos + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                pos.y = hit.point.y;
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd.normalized, Vector3.up));
            Body.position = pos;
            Body.rotation = transform.rotation;
            ForwardSpeed = 0f;
            SteerAngle = 0f;
            Front.grounded = Rear.grounded = true;
            Front.compression = Front.restLength * SagFraction;
            Rear.compression = Rear.restLength * SagFraction;
            Front.angularSpeed = Rear.angularSpeed = 0f;
            IsWheelieActive = false;
            WheelieAmount = 0f;
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            bool kinematic = Body.isKinematic;
            if (!kinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            transform.SetPositionAndRotation(position, rotation);
            Body.position = position;
            Body.rotation = rotation;
            if (kinematic || !HasRider) Park();
        }

        public void RefillBattery() => BatteryWh = CapacityWh;

        public ScooterTuning GetTuning() => new ScooterTuning
        {
            id = spec != null ? spec.id : "", speedLimitKmh = customLimitKmh, acceleration = accelerationSetting, power = powerSetting,
            regen = regenSetting, singleMotor = singleMotor, mode = rideMode, lights = lightsMode,
            stemLedsOff = !stemLedsOn
        };

        public void ApplyTuning(ScooterTuning t)
        {
            customLimitKmh = t.speedLimitKmh > 0f && spec != null ? Mathf.Clamp(t.speedLimitKmh, 6f, spec.topSpeedKmh) : 0f;
            accelerationSetting = Mathf.Clamp(t.acceleration <= 0f ? 1f : t.acceleration, 0.4f, 1f);
            powerSetting = Mathf.Clamp(t.power <= 0f ? 1f : t.power, 0.5f, 1f);
            regenSetting = Mathf.Clamp01(t.regen);
            singleMotor = t.singleMotor && spec != null && spec.drive == DriveLayout.Dual;
            rideMode = t.mode;
            lightsMode = t.lights;
            stemLedsOn = !t.stemLedsOff;
        }

        /// <summary>Remaining range at the current average consumption (km), for the phone app.</summary>
        public float EstimatedRangeKm
        {
            get
            {
                if (spec == null) return 0f;
                float whPerKm = Mathf.Lerp(9f, 22f, Mathf.InverseLerp(500f, 9000f, spec.peakPowerW)) * Mathf.Lerp(0.8f, 1f, powerSetting);
                return BatteryWh / Mathf.Max(1f, whPerKm);
            }
        }

        // ------------------------------------------------------------------ simulation

        void FixedUpdate()
        {
            if (!manualStepping) Step(Time.fixedDeltaTime);
        }

        public void Step(float dt)
        {
            if (crashCooldown > 0f) crashCooldown -= dt;
            if (spec == null || Body == null || Body.isKinematic || dt <= 0f) return;
            // tipped over with a rider on board
            if (HasRider && Mathf.Abs(RollDegrees) > 62f) Crash(Mathf.Abs(ForwardSpeed));

            Transform t = transform;
            Vector3 fwd = t.forward;
            ForwardSpeed = Vector3.Dot(Body.linearVelocity, fwd);
            LongitudinalAcceleration = Mathf.Lerp(LongitudinalAcceleration, (ForwardSpeed - prevForwardSpeed) / dt, 0.2f);
            prevForwardSpeed = ForwardSpeed;
            float speedAbs = Mathf.Abs(ForwardSpeed);

            // --- steering: progressive, with a lock that shrinks with speed
            float maxSteer = MotorModel.MaxSteer(spec, speedAbs);
            float steerTarget = Mathf.Clamp(input.steer, -1f, 1f) * maxSteer;
            steerTarget *= Mathf.Lerp(1f, 0.35f, WheelieAmount);
            float steerRate = Mathf.Lerp(240f, 110f, Mathf.Clamp01(speedAbs / 12f));
            SteerAngle = Mathf.MoveTowards(SteerAngle, steerTarget, steerRate * dt);

            // --- suspension
            Suspension(Front, springFront, damperFront, dt);
            Suspension(Rear, springRear, damperRear, dt);
            ClimbWheel(Front, Rear, dt);
            ClimbWheel(Rear, Front, dt);

            // --- drivetrain
            bool powered = PoweredOn && HasRider;
            float throttle = powered ? Mathf.Clamp01(input.throttle) : 0f;
            float battery = BatteryWh > 0f ? 1f : 0f;
            float motors = singleMotor && spec.drive == DriveLayout.Dual ? 0.5f : 1f;
            float drive = MotorModel.DriveForce(spec, throttle, Mathf.Max(0f, ForwardSpeed), CurrentLimitKmh / 3.6f, battery,
                accelerationSetting * motors * PowerGain, powerSetting * motors * PowerGain);
            if (powered && input.reverse && throttle < 0.05f && ForwardSpeed < 0.4f)
                drive = -Mathf.Clamp01((1.2f + ForwardSpeed) / 0.4f) * 70f;

            float brake = HasRider ? Mathf.Clamp01(input.brake) * spec.brakeForceN * BrakeGain * BrakeEfficiency : 0f;
            // gentle motor braking when coasting
            if (powered && throttle < 0.02f && brake <= 0f && ForwardSpeed > 1f)
                brake = spec.brakeForceN * 0.04f * (1f + spec.regenStrength * regenSetting);

            // --- burn: on the spot (brake + throttle), or a short wheelspin at a hard start
            bool canBurn = powered && CanBurn && Rear.grounded;
            bool onTheSpot = canBurn && throttle > 0.5f && input.brake > 0.5f && speedAbs < 1.5f;
            if (canBurn && launchArmed && throttle > 0.85f && input.brake < 0.1f && speedAbs < 1f)
            {
                // the stronger the motor, the longer the tyre spins before it bites
                launchBurn = Mathf.Lerp(0.45f, 1.1f, Mathf.InverseLerp(BurnoutMinPowerW, 23000f, spec.peakPowerW));
                launchArmed = false;
            }
            if (speedAbs < 0.8f && throttle < 0.3f) launchArmed = true;
            if (throttle < 0.5f || !canBurn) launchBurn = 0f;
            else if (launchBurn > 0f) launchBurn -= dt;
            Burnout = onTheSpot || launchBurn > 0f;
            float burnTarget = onTheSpot ? throttle : Burnout ? Mathf.Clamp01(0.35f + launchBurn * 2f) * throttle : 0f;
            BurnoutIntensity = Mathf.MoveTowards(BurnoutIntensity, burnTarget, dt * (Burnout ? 6f : 2.5f));
            if (onTheSpot)
            {
                // the front brake holds, the rear wheel spins in place: no push forward
                drive = 0f;
                brake = Mathf.Max(brake, spec.brakeForceN);
            }

            float frontDrive = spec.drive == DriveLayout.Front ? drive : spec.drive == DriveLayout.Dual && !singleMotor ? drive * 0.5f : 0f;
            float rearDrive = drive - frontDrive;
            Tyre(Front, frontDrive, brake * spec.frontBrakeShare, dt);
            Tyre(Rear, rearDrive, onTheSpot ? 0f : brake * (1f - spec.frontBrakeShare), dt);
            if (onTheSpot)
            {
                // nothing pushes the scooter: the front tyre's brake holds it still
                Vector3 hv = Vector3.ProjectOnPlane(Body.linearVelocity, Vector3.up);
                Body.AddForce(-hv * Body.mass * 4f, ForceMode.Force);
            }
            if (BurnoutIntensity > 0.01f && Rear.grounded)
            {
                // the rear wheel turns much faster than the scooter rolls
                float spin = Mathf.Lerp(Mathf.Abs(Rear.angularSpeed), 95f, BurnoutIntensity);
                Rear.spinAngle += (spin - Rear.angularSpeed) * Mathf.Rad2Deg * dt;
                Rear.angularSpeed = spin;
            }

            Cornering(dt);

            // --- aerodynamic drag
            Vector3 v = Body.linearVelocity;
            float vm = v.magnitude;
            if (vm > 0.05f) Body.AddForce(-v / vm * MotorModel.AeroDrag(spec, vm), ForceMode.Force);

            Balance(dt);
            Wheelie(throttle, dt);

            // --- battery and trip
            float elec = powered ? MotorModel.ElectricalPower(drive, speedAbs) : 0f;
            BatteryWh = Mathf.Max(0f, BatteryWh - elec * dt / 3600f);
            if (brake > 0f && speedAbs > 1f)
                BatteryWh = Mathf.Min(CapacityWh, BatteryWh + spec.regenStrength * regenSetting * brake * speedAbs * 0.25f * dt / 3600f);
            // the administrator's endless battery (menu admin)
            if (HasRider && Core.AdminPowers.InfiniteBattery) BatteryWh = CapacityWh;
            if (Front.grounded || Rear.grounded) TripMeters += speedAbs * dt;
        }

        Vector3 GroundUp()
        {
            if (Front.grounded && Rear.grounded) return (Front.contactNormal + Rear.contactNormal).normalized;
            if (Rear.grounded) return Rear.contactNormal;
            if (Front.grounded) return Front.contactNormal;
            return Vector3.up;
        }

        /// <summary>
        /// Bicycle-model steering: the yaw rate follows v·tan(steer)/wheelbase and the
        /// tyres cancel the sideways speed within their grip, so the scooter carves a clean
        /// arc. The force acts at the centre of mass: no tipping moment, no slide.
        /// </summary>
        void Cornering(float dt)
        {
            bool frontOn = Front.grounded, rearOn = Rear.grounded;
            if (!frontOn && !rearOn)
            {
                LateralAcceleration = 0f;
                return;
            }
            Vector3 groundUp = GroundUp();
            Vector3 heading = Vector3.ProjectOnPlane(transform.forward, groundUp);
            if (heading.sqrMagnitude < 1e-4f) return;
            heading.Normalize();
            Vector3 side = Vector3.Cross(groundUp, heading);
            Vector3 com = Body.worldCenterOfMass;
            Vector3 vel = Body.GetPointVelocity(com);
            float vFwd = Vector3.Dot(vel, heading);
            SideSlipSpeed = Vector3.Dot(vel, side);

            // yaw: steering geometry (only the rear wheel on the ground = pivot on it, no steering)
            float wheelbase = Mathf.Max(0.5f, spec.wheelbase);
            float steer = frontOn ? SteerAngle : 0f;
            float yawTarget = vFwd * Mathf.Tan(steer * Mathf.Deg2Rad) / wheelbase;
            float yawRate = Vector3.Dot(Body.angularVelocity, groundUp);
            float response = frontOn ? yawResponse : yawResponse * 0.3f;
            Body.AddTorque(groundUp * ((yawTarget - yawRate) * response), ForceMode.Acceleration);

            // lateral grip: cancel the side slip, limited by the tyres
            float load = Front.load + Rear.load;
            float maxLat = TyreGrip * load;
            float needed = -SideSlipSpeed * Body.mass / dt * 0.9f;
            float fLat = Mathf.Clamp(needed, -maxLat, maxLat);
            Body.AddForceAtPosition(side * fLat, com, ForceMode.Force);
            LateralAcceleration = Mathf.Lerp(LateralAcceleration, vFwd * yawRate, 0.25f);
        }

        // The wheel is probed like a disc: rays fall from points spread around the lower half
        // of the tyre (in the wheel plane). The lowest centre height that keeps the whole
        // circle above every hit is where the wheel rests, so a kerb edge is met by the front
        // of the tyre and the wheel rolls up it smoothly instead of hitting it.
        static readonly float[] ProbeAngles = { -62f, -40f, -20f, 0f, 20f, 40f, 62f };
        static float[] probeSin, probeCos;
        [Tooltip("Highest step (m) the wheels roll onto; anything taller is a wall.")]
        public float maxStep = 0.17f;

        void Suspension(WheelState w, float k, float c, float dt)
        {
            Transform t = transform;
            Vector3 up = t.up;
            Vector3 fwd = t.forward;
            Vector3 anchor = t.TransformPoint(w.localAnchor);
            if (probeSin == null)
            {
                probeSin = new float[ProbeAngles.Length];
                probeCos = new float[ProbeAngles.Length];
                for (int i = 0; i < ProbeAngles.Length; i++)
                {
                    probeSin[i] = Mathf.Sin(ProbeAngles[i] * Mathf.Deg2Rad);
                    probeCos[i] = Mathf.Cos(ProbeAngles[i] * Mathf.Deg2Rad);
                }
            }
            float r = w.radius;
            const float lift = 0.25f;
            float castLength = lift + w.restLength + r + 0.05f;
            // s = how far the wheel centre hangs below the anchor (restLength when fully extended)
            float centreS = float.MaxValue, best = float.MaxValue;
            RaycastHit bestHit = default;
            bool any = false;
            float[] sValues = probeS;
            for (int i = 0; i < ProbeAngles.Length; i++)
            {
                sValues[i] = float.MaxValue;
                Vector3 origin = anchor + fwd * (r * probeSin[i]) + up * lift;
                if (!UnityEngine.Physics.Raycast(origin, -up, out var hit, castLength, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                    continue;
                probeHits[i] = hit;
                float sValue = hit.distance - lift - r * probeCos[i];
                sValues[i] = sValue;
                if (i == ProbeAngles.Length / 2) centreS = sValue;
            }
            float reference = centreS < float.MaxValue ? centreS : w.restLength - w.compression;
            for (int i = 0; i < ProbeAngles.Length; i++)
            {
                float sValue = sValues[i];
                if (sValue == float.MaxValue) continue;
                // much higher than the ground under the axle: a wall, not a kerb
                if (sValue < reference - maxStep) continue;
                if (sValue < best)
                {
                    best = sValue;
                    any = true;
                    bestHit = probeHits[i];
                }
            }
            float previous = w.compression;
            if (any && best <= w.restLength)
            {
                w.grounded = true;
                w.contactPoint = bestHit.point;
                w.contactNormal = bestHit.normal.y > 0.5f ? bestHit.normal : up;
                float raw = w.restLength - best;
                float over = Mathf.Max(0f, raw - w.restLength);
                w.compression = Mathf.Clamp(raw, 0f, w.restLength);
                float rate = (w.compression - previous) / dt;
                float force = k * w.compression + c * rate;
                w.climb = over;
                if (over > 0f)
                {
                    // Past full travel (a kerb edge, a hard landing). A stiff bump stop would
                    // launch the scooter: instead the wheel just stops sinking (its closing speed
                    // is cancelled, nothing more) and ClimbWheel lifts the frame over the step,
                    // the way the rider's legs and the tyre absorb it.
                    force = Mathf.Min(force, Body.mass * MotorModel.Gravity * 0.65f);
                    float closing = Mathf.Max(0f, -Vector3.Dot(Body.GetPointVelocity(anchor), up));
                    force += closing * EffectiveMass(anchor, up) / dt;
                }
                force = Mathf.Max(0f, force);
                w.load = force;
                Body.AddForceAtPosition(up * force, anchor, ForceMode.Force);
            }
            else
            {
                w.grounded = false;
                w.load = 0f;
                w.climb = 0f;
                w.compression = Mathf.MoveTowards(w.compression, 0f, dt * 0.5f);
            }
        }

        /// <summary>Mass felt at a point pushed along 'dir' (translation plus rotation of the body).</summary>
        float EffectiveMass(Vector3 point, Vector3 dir)
        {
            Vector3 r = point - Body.worldCenterOfMass;
            Vector3 rn = Vector3.Cross(r, dir);
            Vector3 local = Quaternion.Inverse(Body.rotation * Body.inertiaTensorRotation) * rn;
            Vector3 inertia = Body.inertiaTensor;
            float inv = 1f / Body.mass + local.x * local.x / Mathf.Max(1e-3f, inertia.x)
                        + local.y * local.y / Mathf.Max(1e-3f, inertia.y) + local.z * local.z / Mathf.Max(1e-3f, inertia.z);
            return 1f / inv;
        }

        /// <summary>
        /// Lifts the frame over a step under one wheel without launching it: the scooter pivots
        /// about the other wheel's contact (nose up when the front climbs, back down when the
        /// rear follows) at a rate that grows with speed. Lifting costs a little speed, like a
        /// real kerb. No velocity is added, so the scooter does not bounce off the pavement.
        /// </summary>
        void ClimbWheel(WheelState w, WheelState other, float dt)
        {
            if (w.climb <= 0.002f) return;
            float speed = Mathf.Abs(ForwardSpeed);
            float moving = Mathf.Clamp01(speed / 0.4f);
            if (moving <= 0f) return;
            float d = Mathf.Min(w.climb, (0.5f + 0.3f * speed) * moving * dt);
            Transform t = transform;
            Vector3 newPos;
            Quaternion newRot;
            if (other.grounded)
            {
                Vector3 anchor = t.TransformPoint(w.localAnchor);
                float dist = Mathf.Max(0.3f, Mathf.Abs(Vector3.Dot(anchor - other.contactPoint, t.forward)));
                // Unity: a positive turn about 'right' lowers the nose
                var q = Quaternion.AngleAxis(d / dist * Mathf.Rad2Deg * (w.isFront ? -1f : 1f), t.right);
                Vector3 pivot = other.contactPoint;
                newPos = pivot + q * (t.position - pivot);
                newRot = q * t.rotation;
            }
            else
            {
                newPos = t.position + t.up * d;
                newRot = t.rotation;
            }
            t.SetPositionAndRotation(newPos, newRot);
            Body.position = newPos;
            Body.rotation = newRot;
            w.climb -= d;
            // energy spent lifting the share of the weight on this wheel
            Vector3 vel = Body.linearVelocity;
            float vf = Vector3.Dot(vel, t.forward);
            if (Mathf.Abs(vf) > 0.1f)
            {
                float v2 = vf * vf - 2f * MotorModel.Gravity * d * 0.75f;
                float nv = Mathf.Max(v2 > 0f ? Mathf.Sqrt(v2) : 0f, Mathf.Abs(vf) * 0.97f) * Mathf.Sign(vf);
                Body.linearVelocity = vel + t.forward * (nv - vf);
            }
        }

        readonly float[] probeS = new float[ProbeAngles.Length];
        readonly RaycastHit[] probeHits = new RaycastHit[ProbeAngles.Length];

        /// <summary>Longitudinal tyre force (drive, brakes, rolling resistance) and wheel spin.</summary>
        void Tyre(WheelState w, float driveForce, float brakeForce, float dt)
        {
            Transform t = transform;
            if (!w.grounded)
            {
                w.angularSpeed = Mathf.MoveTowards(w.angularSpeed, driveForce > 0f ? w.angularSpeed + 40f * dt : 0f, 4f * dt);
                w.spinAngle += w.angularSpeed * Mathf.Rad2Deg * dt;
                return;
            }
            Vector3 n = w.contactNormal;
            Vector3 wheelFwd = Vector3.ProjectOnPlane(t.forward, n).normalized;
            Vector3 pv = Body.GetPointVelocity(w.contactPoint);
            float vLong = Vector3.Dot(pv, wheelFwd);
            float massShare = Body.mass * 0.5f;
            float maxF = TyreGrip * w.load;

            // drive minus brakes and rolling resistance (never reversing the wheel)
            float resist = brakeForce + spec.rollingResistance * w.load;
            float stop = Mathf.Abs(vLong) * massShare / dt;
            float fLong = driveForce - Mathf.Sign(vLong) * Mathf.Min(resist, stop);
            if (Mathf.Abs(vLong) < 0.05f && Mathf.Abs(driveForce) < 1f) fLong = -vLong * massShare / dt;

            w.longitudinalSlip = 0f;
            if (Mathf.Abs(fLong) > maxF && maxF > 0f)
            {
                float s = maxF / Mathf.Abs(fLong);
                if (Mathf.Abs(driveForce) > maxF) w.longitudinalSlip = 1f - s;
                fLong *= s;
            }

            // acts below the centre of mass: weight transfer (squat, nose dive)
            Body.AddForceAtPosition(wheelFwd * fLong, w.contactPoint + t.up * (ComHeight * 0.55f), ForceMode.Force);

            float rolling = vLong / Mathf.Max(0.05f, w.radius);
            w.angularSpeed = rolling * (1f + w.longitudinalSlip * 1.5f * Mathf.Sign(driveForce + 1e-4f));
            w.spinAngle += w.angularSpeed * Mathf.Rad2Deg * dt;
        }

        void Balance(float dt)
        {
            Transform t = transform;
            Vector3 fwd = t.forward;
            Vector3 groundUp = GroundUp();

            Vector3 refUp = Vector3.ProjectOnPlane(groundUp, fwd);
            if (refUp.sqrMagnitude < 1e-4f) refUp = Vector3.up;
            RollDegrees = Vector3.SignedAngle(refUp, t.up, fwd);

            // moderate lean into the turn: a share of the physical lean, capped
            float yawRate = Vector3.Dot(Body.angularVelocity, groundUp);
            float v = Mathf.Max(0f, ForwardSpeed);
            float lean = -Mathf.Atan2(v * yawRate, MotorModel.Gravity) * Mathf.Rad2Deg * leanFactor;
            if (!Front.grounded && !Rear.grounded) lean = 0f;
            float cap = Mathf.Min(maxVisualLean, spec.maxLeanAngle * 0.5f);
            lean = Mathf.Clamp(lean, -cap, cap);

            float rollRate = Vector3.Dot(Body.angularVelocity, fwd) * Mathf.Rad2Deg;
            float accel = rollStiffness * (lean - RollDegrees) - rollDamping * rollRate;
            Body.AddTorque(fwd * (accel * Mathf.Deg2Rad), ForceMode.Acceleration);

            // keep the nose from flipping when airborne or after a big hit
            if (WheelieAmount <= 0f && (PitchDegrees > 40f || PitchDegrees < -35f))
            {
                float pitchRateUp = -Vector3.Dot(Body.angularVelocity, t.right) * Mathf.Rad2Deg;
                float a = 20f * (0f - PitchDegrees) - 6f * pitchRateUp;
                Body.AddTorque(-t.right * (a * Mathf.Deg2Rad), ForceMode.Acceleration);
            }
        }

        /// <summary>
        /// Progressive manual: holding the button makes the rider shift back and lift the
        /// front over ~0.5 s to a balance point; releasing lowers it gently onto the tyre.
        /// </summary>
        void Wheelie(float throttle, float dt)
        {
            Transform t = transform;
            bool want = HasRider && input.wheelie && Rear.grounded && ForwardSpeed > 1.5f && PoweredOn;
            WheelieAmount = Mathf.MoveTowards(WheelieAmount, want ? 1f : 0f, dt / (want ? wheelieRiseTime : wheelieFallTime));
            bool landing = !want && !Front.grounded && Rear.grounded && PitchDegrees > 1.5f;
            if (WheelieAmount <= 0f && !landing)
            {
                IsWheelieActive = false;
                wheelieTime = 0f;
                wheelieRateValid = false;
                wheelieDisturbance = 0f;
                return;
            }
            wheelieTime += dt;
            float ease = WheelieAmount * WheelieAmount * (3f - 2f * WheelieAmount);
            // balance point with a small natural sway
            float sway = Mathf.Sin(wheelieTime * 4.4f) * 1.2f * ease;
            float target = spec.wheelieAngle * Mathf.Lerp(0.8f, 1.05f, throttle) * ease + sway;
            // The rider holds the balance point. The pitch rate is commanded directly, and what
            // the suspension and drive torques did to it during the previous step is cancelled
            // (disturbance observer), so the nose tracks the target instead of oscillating.
            // The rotation pivots about the rear contact patch, like a real manual.
            Vector3 axis = t.right;
            float rateUp = -Vector3.Dot(Body.angularVelocity, axis) * Mathf.Rad2Deg;
            if (wheelieRateValid) wheelieDisturbance = rateUp - wheelieLastRate;
            float desired = Mathf.Clamp((target - PitchDegrees) / wheelieResponse, -wheelieMaxRate, wheelieMaxRate);
            float command = desired - wheelieDisturbance * 0.9f;
            Body.angularVelocity += -axis * ((command - rateUp) * Mathf.Deg2Rad);
            wheelieLastRate = command;
            wheelieRateValid = true;
            if (Rear.grounded)
            {
                Vector3 n = Rear.contactNormal;
                Vector3 pivotVelocity = Body.GetPointVelocity(Rear.contactPoint);
                Body.linearVelocity -= n * Vector3.Dot(pivotVelocity, n);
            }
            IsWheelieActive = !Front.grounded && PitchDegrees > 3f;
        }
    }
}
