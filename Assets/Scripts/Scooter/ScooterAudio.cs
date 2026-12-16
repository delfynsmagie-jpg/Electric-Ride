using ElectricRide.Audio;
using ElectricRide.Core;
using UnityEngine;

namespace ElectricRide.Scooter
{
    /// <summary>
    /// Real electric scooter sound: the hub motor whine follows the wheel's electrical
    /// frequency (pole pairs x wheel turns per second) like a real brushless motor, a rough
    /// growl comes in with the current (accelerating, climbing, regenerative braking), the
    /// controller hisses faintly while the scooter is on. Small scooters are quiet and thin,
    /// big dual-motor ones loud and deep. Plus tyre roll, wind that grows with speed, brake
    /// squeal, thuds on kerbs and landings, the crash and the power chime.
    /// </summary>
    public sealed class ScooterAudio : MonoBehaviour
    {
        public ScooterController controller;
        AudioSource motor, growl, hiss, roll, squeal, wind, oneShot, burn;
        int size;
        float loudness, polePairs, smoothLoad;

        /// <summary>0 = small (categories 1-2), 1 = medium (3), 2 = big (4-5).</summary>
        public static int SizeClass(ScooterSpec s) => s == null ? 0 : s.category <= 2 ? 0 : s.category == 3 ? 1 : 2;

        /// <summary>Electrical frequency of the hub motor (Hz) at a road speed (km/h).</summary>
        public static float ElectricalHz(ScooterSpec s, float speedKmh, float polePairs)
        {
            float r = s != null && s.wheelRadius > 0.05f ? s.wheelRadius : 0.12f;
            return Mathf.Abs(speedKmh) / 3.6f / (2f * Mathf.PI * r) * polePairs;
        }
        float prevFrontComp, prevRearComp, airTime, thumpCooldown;

        void Start()
        {
            var spec = controller != null ? controller.spec : null;
            size = SizeClass(spec);
            loudness = size == 0 ? 0.5f : size == 1 ? 0.75f : 1f;
            polePairs = size == 0 ? 14f : size == 1 ? 15f : 16f;
            motor = CreateSource(ProceduralAudio.MotorWhine(size), true);
            growl = CreateSource(ProceduralAudio.MotorGrowl(size), true);
            hiss = CreateSource(ProceduralAudio.ControllerHiss(), true);
            // big scooters carry further
            motor.maxDistance = growl.maxDistance = 30f + size * 15f;
            roll = CreateSource(ProceduralAudio.Roll(), true);
            squeal = CreateSource(ProceduralAudio.Squeal(), true);
            wind = CreateSource(ProceduralAudio.Wind(), true);
            burn = CreateSource(ProceduralAudio.TyreScreech(), true);
            oneShot = CreateSource(null, false);
            if (controller != null)
            {
                controller.PowerChanged += OnPower;
                controller.Crashed += OnCrash;
            }
        }

        void OnDestroy()
        {
            if (controller == null) return;
            controller.PowerChanged -= OnPower;
            controller.Crashed -= OnCrash;
        }

        void OnCrash(float impact)
        {
            if (oneShot == null) return;
            oneShot.PlayOneShot(ProceduralAudio.Crash(), Mathf.Clamp01(0.55f + impact * 0.04f) * GameSettings.Ensure().engineVolume);
        }

        AudioSource CreateSource(AudioClip clip, bool loop)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = 0.85f;
            src.minDistance = 2f;
            src.maxDistance = 40f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.dopplerLevel = 0.2f;
            src.volume = 0f;
            if (loop && clip != null) src.Play();
            return src;
        }

        void OnPower(bool on)
        {
            if (on && oneShot != null) oneShot.PlayOneShot(ProceduralAudio.Chime(), 0.6f);
        }

        void Update()
        {
            if (controller == null || controller.spec == null || motor == null) return;
            float dt = Time.deltaTime;
            float speedRatio = Mathf.Clamp01(controller.SpeedKmh / Mathf.Max(10f, controller.spec.topSpeedKmh));
            bool on = controller.PoweredOn;
            float load = on ? Mathf.Clamp01(controller.input.throttle) : 0f;
            float gain = GameSettings.Ensure().engineVolume;

            // current drawn by the motor: throttle, or regenerative braking
            float regenLoad = controller.IsBraking && controller.SpeedKmh > 4f ? controller.input.brake * controller.regenSetting * 0.7f : 0f;
            smoothLoad = Mathf.MoveTowards(smoothLoad, Mathf.Max(load, regenLoad), dt * 4f);
            float fe = ElectricalHz(controller.spec, controller.SpeedKmh, polePairs);
            float detune = Mathf.Lerp(1f, controller.spec.motorPitch, 0.2f);
            float pitch = Mathf.Clamp(fe / ProceduralAudio.MotorBaseHzFor(size) * detune, 0.05f, 3f);
            float turning = Mathf.Clamp01(fe / 110f);            // the whine is heard once the wheel turns
            float motorVol = on ? loudness * (0.05f + 0.42f * turning) * (0.6f + 0.55f * smoothLoad) : 0f;
            motor.volume = Mathf.MoveTowards(motor.volume, motorVol * gain, dt * 2.5f);
            motor.pitch = pitch;
            float growlVol = on ? loudness * smoothLoad * (0.12f + 0.16f * size) * (1f - 0.35f * speedRatio) : 0f;
            growl.volume = Mathf.MoveTowards(growl.volume, growlVol * gain, dt * 3f);
            growl.pitch = Mathf.Max(0.12f, pitch);
            float hissVol = on ? 0.025f + 0.05f * smoothLoad * (1f - turning * 0.6f) : 0f;
            hiss.volume = Mathf.MoveTowards(hiss.volume, hissVol * gain, dt * 2f);

            bool grounded = controller.Front.grounded || controller.Rear.grounded;
            float rollVol = grounded ? Mathf.Clamp01(controller.SpeedKmh / 30f) * 0.35f : 0f;
            roll.volume = Mathf.MoveTowards(roll.volume, rollVol * gain, dt * 2f);
            roll.pitch = 0.7f + speedRatio * 0.6f;

            // wind: quadratic with speed like real air flow, mostly heard above 15 km/h
            float v = controller.SpeedKmh;
            float windVol = Mathf.Clamp01((v - 8f) / 50f);
            wind.volume = Mathf.MoveTowards(wind.volume, windVol * windVol * 0.45f * gain, dt * 1.2f);
            wind.pitch = 0.85f + Mathf.Clamp01(v / 60f) * 0.45f;

            // thuds: a fast compression of a wheel (kerb edge, pothole) or a landing after a jump
            thumpCooldown -= dt;
            float fRate = dt > 0f ? (controller.Front.compression - prevFrontComp) / dt : 0f;
            float rRate = dt > 0f ? (controller.Rear.compression - prevRearComp) / dt : 0f;
            prevFrontComp = controller.Front.compression;
            prevRearComp = controller.Rear.compression;
            float hit = Mathf.Max(fRate, rRate);
            if (!grounded) airTime += dt;
            else
            {
                if (airTime > 0.25f) hit = Mathf.Max(hit, 0.6f + airTime * 2f);
                airTime = 0f;
            }
            if (hit > 0.55f && thumpCooldown <= 0f)
            {
                oneShot.pitch = 0.9f + Random.value * 0.2f;
                oneShot.PlayOneShot(ProceduralAudio.Thump(), Mathf.Clamp01(hit * 0.35f) * gain);
                thumpCooldown = 0.12f;
            }

            bool hardBrake = controller.IsBraking && controller.input.brake > 0.6f && controller.SpeedKmh > 8f;
            squeal.volume = Mathf.MoveTowards(squeal.volume, hardBrake ? 0.18f * gain : 0f, dt * 3f);
            // burn: the tyre screams with the spin
            float b = controller.BurnoutIntensity;
            if (burn != null)
            {
                burn.volume = Mathf.MoveTowards(burn.volume, b * 0.42f * gain, dt * 4f);
                burn.pitch = 0.85f + 0.3f * b;
            }
        }
    }
}
