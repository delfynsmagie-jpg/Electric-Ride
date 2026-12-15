using ElectricRide.Audio;
using ElectricRide.Core;
using UnityEngine;

namespace ElectricRide.Scooter
{
    /// <summary>Electric whine that follows the motor load, tyre roll, brake squeal, power chime.</summary>
    public sealed class ScooterAudio : MonoBehaviour
    {
        public ScooterController controller;
        AudioSource motor, roll, squeal, oneShot;

        void Start()
        {
            motor = CreateSource(ProceduralAudio.Motor(), true);
            roll = CreateSource(ProceduralAudio.Roll(), true);
            squeal = CreateSource(ProceduralAudio.Squeal(), true);
            oneShot = CreateSource(null, false);
            if (controller != null) controller.PowerChanged += OnPower;
        }

        void OnDestroy()
        {
            if (controller != null) controller.PowerChanged -= OnPower;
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

            float motorVol = on ? 0.05f + speedRatio * 0.18f + load * 0.22f : 0f;
            motor.volume = Mathf.MoveTowards(motor.volume, motorVol * gain, dt * 1.5f);
            motor.pitch = controller.spec.motorPitch * (0.55f + speedRatio * 1.25f + load * 0.08f);

            bool grounded = controller.Front.grounded || controller.Rear.grounded;
            float rollVol = grounded ? Mathf.Clamp01(controller.SpeedKmh / 30f) * 0.35f : 0f;
            roll.volume = Mathf.MoveTowards(roll.volume, rollVol * gain, dt * 2f);
            roll.pitch = 0.7f + speedRatio * 0.6f;

            bool hardBrake = controller.IsBraking && controller.input.brake > 0.6f && controller.SpeedKmh > 8f;
            squeal.volume = Mathf.MoveTowards(squeal.volume, hardBrake ? 0.18f * gain : 0f, dt * 3f);
        }
    }
}
