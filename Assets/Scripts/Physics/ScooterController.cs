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
        public bool drift;
        public bool reverse;     // slow walking-speed reverse at standstill
    }

    public enum RideMode { Eco, Drive, Sport }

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

        /// <summary>Wheel centre height in the scooter's local space.</summary>
        public float LocalCenterY => localAnchor.y - (restLength - compression);
    }

    /// <summary>
    /// Raycast-suspension scooter simulation: one rigid body carried by two simulated
    /// wheels, a torque/power-limited motor, front and rear brakes, a friction-circle
    /// tyre model and an assisted balance that leans the scooter into turns.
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

        [Header("Mount points (set by ScooterFactory)")]
        public Transform riderAnchor;
        public Transform gripLeft;
        public Transform gripRight;
        public Transform footFront;
        public Transform footRear;

        [Header("Balance assist")]
        public float rollStiffness = 80f;
        public float rollDamping = 16f;
        public float wheelieStiffness = 30f;
        public float wheelieDamping = 9f;

        public Rigidbody Body { get; private set; }
        public WheelState Front { get; private set; }
        public WheelState Rear { get; private set; }
        public bool HasRider { get; private set; }
        public bool PoweredOn { get; private set; }
        public float SteerAngle { get; private set; }
        public float ForwardSpeed { get; private set; }
        public float SpeedKmh => Mathf.Abs(ForwardSpeed) * 3.6f;
        public float BatteryWh { get; private set; }
        public float BatteryPercent => spec != null && spec.batteryWh > 0f ? 100f * BatteryWh / spec.batteryWh : 0f;
        public float TripMeters { get; private set; }
        public float RollDegrees { get; private set; }
        public float PitchDegrees { get; private set; }
        public bool IsWheelieActive { get; private set; }
        public bool IsDrifting { get; private set; }
        public bool IsBraking => input.brake > 0.05f && HasRider;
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
                return limit;
            }
        }

        public event Action<bool> PowerChanged;

        static readonly List<ScooterController> registry = new List<ScooterController>();
        public static IReadOnlyList<ScooterController> All => registry;

        float springFront, springRear, damperFront, damperRear;
        float prevForwardSpeed;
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

        public void RefillBattery() => BatteryWh = spec != null ? spec.batteryWh : 0f;

        // ------------------------------------------------------------------ simulation

        void FixedUpdate()
        {
            if (!manualStepping) Step(Time.fixedDeltaTime);
        }

        public void Step(float dt)
        {
            if (spec == null || Body == null || Body.isKinematic || dt <= 0f) return;

            Transform t = transform;
            Vector3 up = t.up, fwd = t.forward;
            ForwardSpeed = Vector3.Dot(Body.linearVelocity, fwd);
            LongitudinalAcceleration = Mathf.Lerp(LongitudinalAcceleration, (ForwardSpeed - prevForwardSpeed) / dt, 0.2f);
            prevForwardSpeed = ForwardSpeed;
            float speedAbs = Mathf.Abs(ForwardSpeed);

            // --- steering
            float maxSteer = MotorModel.MaxSteer(spec, speedAbs);
            float steerTarget = Mathf.Clamp(input.steer, -1f, 1f) * maxSteer;
            if (IsWheelieActive) steerTarget *= 0.35f;
            SteerAngle = Mathf.MoveTowards(SteerAngle, steerTarget, 160f * dt);

            // --- suspension
            Suspension(Front, springFront, damperFront, dt);
            Suspension(Rear, springRear, damperRear, dt);

            // --- drivetrain
            bool powered = PoweredOn && HasRider;
            float throttle = powered ? Mathf.Clamp01(input.throttle) : 0f;
            float battery = BatteryWh > 0f ? 1f : 0f;
            float drive = MotorModel.DriveForce(spec, throttle, Mathf.Max(0f, ForwardSpeed), CurrentLimitKmh / 3.6f, battery);
            if (powered && input.reverse && throttle < 0.05f && ForwardSpeed < 0.4f)
                drive = -Mathf.Clamp01((1.2f + ForwardSpeed) / 0.4f) * 70f;

            float brake = HasRider ? Mathf.Clamp01(input.brake) * spec.brakeForceN : 0f;
            // gentle motor braking when coasting
            if (powered && throttle < 0.02f && brake <= 0f && ForwardSpeed > 1f)
                brake = spec.brakeForceN * 0.04f * (1f + spec.regenStrength);

            float frontDrive = spec.drive == DriveLayout.Front ? drive : spec.drive == DriveLayout.Dual ? drive * 0.5f : 0f;
            float rearDrive = drive - frontDrive;
            IsDrifting = HasRider && input.drift && Rear.grounded && speedAbs > 2f;

            Tyre(Front, frontDrive, brake * spec.frontBrakeShare, dt);
            Tyre(Rear, rearDrive, brake * (1f - spec.frontBrakeShare), dt);

            // --- aerodynamic drag
            Vector3 v = Body.linearVelocity;
            float vm = v.magnitude;
            if (vm > 0.05f) Body.AddForce(-v / vm * MotorModel.AeroDrag(spec, vm), ForceMode.Force);

            // drift assist: a touch of yaw to help the rear step out
            if (IsDrifting)
                Body.AddTorque(up * (Mathf.Clamp(input.steer, -1f, 1f) * 1.6f), ForceMode.Acceleration);

            Balance(dt);
            Wheelie(throttle);

            // --- battery and trip
            float elec = powered ? MotorModel.ElectricalPower(drive, speedAbs) : 0f;
            BatteryWh = Mathf.Max(0f, BatteryWh - elec * dt / 3600f);
            if (brake > 0f && speedAbs > 1f)
                BatteryWh = Mathf.Min(spec.batteryWh, BatteryWh + spec.regenStrength * brake * speedAbs * 0.25f * dt / 3600f);
            if (Front.grounded || Rear.grounded) TripMeters += speedAbs * dt;
        }

        void Suspension(WheelState w, float k, float c, float dt)
        {
            Transform t = transform;
            Vector3 up = t.up;
            Vector3 anchor = t.TransformPoint(w.localAnchor);
            float rayLength = w.restLength + w.radius;
            float previous = w.compression;
            if (UnityEngine.Physics.Raycast(anchor, -up, out var hit, rayLength + 0.02f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)
                && hit.distance <= rayLength)
            {
                w.grounded = true;
                w.contactPoint = hit.point;
                w.contactNormal = hit.normal;
                float raw = rayLength - hit.distance;
                float over = Mathf.Max(0f, raw - w.restLength);
                w.compression = Mathf.Min(raw, w.restLength);
                float rate = (w.compression - previous) / dt;
                float force = k * w.compression + c * rate;
                // bump stop: stiffer spring plus cancelling the closing speed
                if (over > 0f)
                {
                    force += k * 3f * over;
                    float closing = Mathf.Max(0f, -Vector3.Dot(Body.GetPointVelocity(anchor), up));
                    force += closing * Body.mass * 0.5f / dt * 0.5f;
                }
                force = Mathf.Max(0f, force);
                w.load = force;
                Body.AddForceAtPosition(up * force, anchor, ForceMode.Force);
            }
            else
            {
                w.grounded = false;
                w.load = 0f;
                w.compression = Mathf.MoveTowards(w.compression, 0f, dt * 0.5f);
            }
        }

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
            Vector3 heading = w.isFront ? Quaternion.AngleAxis(SteerAngle, t.up) * t.forward : t.forward;
            Vector3 wheelFwd = Vector3.ProjectOnPlane(heading, n).normalized;
            Vector3 wheelRight = Vector3.Cross(n, wheelFwd).normalized;
            Vector3 pv = Body.GetPointVelocity(w.contactPoint);
            float vLong = Vector3.Dot(pv, wheelFwd);
            float vLat = Vector3.Dot(pv, wheelRight);
            float massShare = Body.mass * 0.5f;
            float maxF = spec.tireGrip * w.load;

            // longitudinal: drive minus brakes and rolling resistance (never reversing the wheel)
            float resist = brakeForce + spec.rollingResistance * w.load;
            float stop = Mathf.Abs(vLong) * massShare / dt;
            float fLong = driveForce - Mathf.Sign(vLong) * Mathf.Min(resist, stop);
            if (Mathf.Abs(vLong) < 0.05f && Mathf.Abs(driveForce) < 1f) fLong = -vLong * massShare / dt;

            // lateral: cancel side slip within grip; drifting reduces rear grip
            float latGrip = !w.isFront && IsDrifting ? 0.35f : 1f;
            float fLat = -vLat * massShare / dt * 0.85f;
            fLat = Mathf.Clamp(fLat, -maxF * latGrip, maxF * latGrip);

            // friction circle
            float total = Mathf.Sqrt(fLong * fLong + fLat * fLat);
            float limit = maxF * Mathf.Max(latGrip, 0.6f);
            w.longitudinalSlip = 0f;
            if (total > limit && total > 1e-3f)
            {
                float s = limit / total;
                if (Mathf.Abs(driveForce) > Mathf.Abs(fLong) * s) w.longitudinalSlip = 1f - s;
                fLong *= s;
                fLat *= s;
            }

            // Longitudinal forces act below the centre of mass (weight transfer, nose dive);
            // lateral forces act at its height so cornering never tips the scooter over.
            Vector3 up = t.up;
            Body.AddForceAtPosition(wheelFwd * fLong, w.contactPoint + up * (ComHeight * 0.55f), ForceMode.Force);
            Body.AddForceAtPosition(wheelRight * fLat, w.contactPoint + up * ComHeight, ForceMode.Force);

            float rolling = vLong / Mathf.Max(0.05f, w.radius);
            w.angularSpeed = rolling * (1f + w.longitudinalSlip * 1.5f * Mathf.Sign(driveForce + 1e-4f));
            w.spinAngle += w.angularSpeed * Mathf.Rad2Deg * dt;
        }

        void Balance(float dt)
        {
            Transform t = transform;
            Vector3 fwd = t.forward;
            Vector3 groundUp = Vector3.up;
            if (Front.grounded && Rear.grounded) groundUp = (Front.contactNormal + Rear.contactNormal).normalized;
            else if (Rear.grounded) groundUp = Rear.contactNormal;
            else if (Front.grounded) groundUp = Front.contactNormal;

            Vector3 refUp = Vector3.ProjectOnPlane(groundUp, fwd);
            if (refUp.sqrMagnitude < 1e-4f) refUp = Vector3.up;
            RollDegrees = Vector3.SignedAngle(refUp, t.up, fwd);
            PitchDegrees = Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;

            float yawRate = Vector3.Dot(Body.angularVelocity, groundUp);
            float v = Mathf.Max(0f, ForwardSpeed);
            float lean = -Mathf.Atan2(v * yawRate, MotorModel.Gravity) * Mathf.Rad2Deg;
            if (!Front.grounded && !Rear.grounded) lean = 0f;
            lean = Mathf.Clamp(lean, -spec.maxLeanAngle, spec.maxLeanAngle);

            float rollRate = Vector3.Dot(Body.angularVelocity, fwd) * Mathf.Rad2Deg;
            float accel = rollStiffness * (lean - RollDegrees) - rollDamping * rollRate;
            Body.AddTorque(fwd * (accel * Mathf.Deg2Rad), ForceMode.Acceleration);

            // keep the nose from flipping when airborne or after a big hit
            if (!IsWheelieActive && (PitchDegrees > 40f || PitchDegrees < -35f))
            {
                float pitchRateUp = -Vector3.Dot(Body.angularVelocity, t.right) * Mathf.Rad2Deg;
                float a = 20f * (0f - PitchDegrees) - 6f * pitchRateUp;
                Body.AddTorque(-t.right * (a * Mathf.Deg2Rad), ForceMode.Acceleration);
            }
        }

        void Wheelie(float throttle)
        {
            Transform t = transform;
            bool want = HasRider && input.wheelie && Rear.grounded && ForwardSpeed > 1.5f && PoweredOn;
            if (!want)
            {
                IsWheelieActive = false;
                return;
            }
            float pitchRateUp = -Vector3.Dot(Body.angularVelocity, t.right) * Mathf.Rad2Deg;
            float target = spec.wheelieAngle * Mathf.Lerp(0.6f, 1f, throttle);
            // The rider shifts his weight over the rear wheel: cancel the pitch moment of the
            // suspension so the controller only has to place the nose at the target angle.
            float lever = spec.wheelbase * 0.5f;
            float inertia = Mathf.Max(0.1f, Body.inertiaTensor.x);
            float feedForward = (Rear.load - Front.load) * lever / inertia * Mathf.Rad2Deg;
            float a = feedForward + wheelieStiffness * (target - PitchDegrees) - wheelieDamping * pitchRateUp;
            a = Mathf.Clamp(a, -4000f, 4000f);
            Body.AddTorque(-t.right * (a * Mathf.Deg2Rad), ForceMode.Acceleration);
            IsWheelieActive = !Front.grounded && PitchDegrees > 3f;
        }
    }
}
