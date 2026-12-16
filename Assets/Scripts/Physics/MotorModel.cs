using ElectricRide.Scooter;
using UnityEngine;

namespace ElectricRide.Dynamics
{
    /// <summary>
    /// Pure functions for the electric drivetrain. Kept free of MonoBehaviour state so
    /// they can be unit-tested in edit mode.
    /// </summary>
    public static class MotorModel
    {
        public const float AirDensity = 1.2f;
        public const float Gravity = 9.81f;
        public const float Efficiency = 0.85f;
        public const float IdlePowerW = 12f;
        /// <summary>Speed window (m/s) below the limit where the controller fades the power out.</summary>
        public const float LimiterWindow = 0.6f;

        /// <summary>
        /// Traction force at the ground (N): torque-limited at low speed, power-limited at
        /// high speed, faded to zero when reaching the speed limit.
        /// </summary>
        public static float DriveForce(ScooterSpec spec, float throttle, float speedMs, float speedLimitMs, float batteryFactor = 1f,
            float torqueScale = 1f, float powerScale = 1f)
        {
            if (spec == null || throttle <= 0f || batteryFactor <= 0f) return 0f;
            throttle = Mathf.Clamp01(throttle);
            float speed = Mathf.Max(0f, speedMs);
            float torqueForce = spec.peakTorqueNm * spec.MotorCount / Mathf.Max(0.05f, spec.wheelRadius) * Mathf.Max(0.05f, torqueScale);
            float powerForce = spec.peakPowerW * Mathf.Max(0.05f, powerScale) * Efficiency / Mathf.Max(speed, 0.5f);
            float force = Mathf.Min(torqueForce, powerForce) * throttle;
            float limit = Mathf.Min(spec.TopSpeedMs, speedLimitMs > 0f ? speedLimitMs : spec.TopSpeedMs);
            float fade = Mathf.Clamp01((limit - speed) / LimiterWindow);
            return force * fade * Mathf.Clamp01(batteryFactor);
        }

        public static float AeroDrag(ScooterSpec spec, float speedMs)
        {
            return 0.5f * AirDensity * spec.dragArea * speedMs * speedMs;
        }

        public static float RollingResistance(ScooterSpec spec, float totalMassKg)
        {
            return spec.rollingResistance * totalMassKg * Gravity;
        }

        /// <summary>Comfortable cornering limit of a stand-up scooter (m/s², about 0.42 g).</summary>
        public const float MaxLateralAccel = 6.5f;

        /// <summary>
        /// Handlebar angle allowed at a given speed (degrees): the full lock when walking
        /// pace, then whatever keeps the turn under MaxLateralAccel (v²·tan(δ)/L), like a
        /// rider who naturally turns less at speed.
        /// </summary>
        public static float MaxSteer(ScooterSpec spec, float speedMs)
        {
            float v = Mathf.Abs(speedMs);
            float byFeel = Mathf.Lerp(spec.maxSteerAngle, spec.highSpeedSteerAngle, Mathf.Clamp01(v / 14f));
            float wheelbase = Mathf.Max(0.5f, spec.wheelbase);
            float byGrip = Mathf.Atan(MaxLateralAccel * wheelbase / Mathf.Max(v * v, 0.01f)) * Mathf.Rad2Deg;
            return Mathf.Max(0.05f, Mathf.Min(byFeel, byGrip));
        }

        /// <summary>Electrical power drawn from the battery (W).</summary>
        public static float ElectricalPower(float driveForce, float speedMs)
        {
            return Mathf.Max(0f, driveForce) * Mathf.Max(0f, speedMs) / Efficiency + IdlePowerW;
        }

        /// <summary>Theoretical equilibrium speed on flat ground at full throttle (m/s).</summary>
        public static float EstimateTopSpeed(ScooterSpec spec, float riderMassKg)
        {
            float total = spec.massKg + riderMassKg;
            float v = 0.1f;
            for (int i = 0; i < 6000; i++)
            {
                float net = DriveForce(spec, 1f, v, 0f) - AeroDrag(spec, v) - RollingResistance(spec, total);
                if (net <= 0f) break;
                v += 0.01f;
            }
            return v;
        }

        /// <summary>Spring rate giving 30% static sag for the given load on one wheel.</summary>
        public static float SpringRate(float loadPerWheelN, float travel, float stiffness)
        {
            return loadPerWheelN / Mathf.Max(0.005f, 0.3f * travel) * Mathf.Max(0.1f, stiffness);
        }

        public static float DamperRate(float springRate, float massPerWheel, float dampingRatio)
        {
            return 2f * Mathf.Sqrt(springRate * massPerWheel) * dampingRatio;
        }
    }
}
