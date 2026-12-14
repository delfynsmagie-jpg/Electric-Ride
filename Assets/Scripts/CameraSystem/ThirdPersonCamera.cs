using ElectricRide.Core;
using ElectricRide.Player;
using UnityEngine;

namespace ElectricRide.CameraSystem
{
    /// <summary>
    /// Third-person camera placed behind the rider. Drag on the right side of the screen
    /// to look around; it re-aligns behind the scooter after a moment. A sphere cast keeps
    /// it out of walls. Field of view widens with speed.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        public PlayerController player;
        public float footDistance = 3.6f, rideDistance = 4.3f;
        public float footPivotHeight = 1.55f, ridePivotHeight = 1.75f;
        public float defaultPitch = 13f;
        public float lookSensitivity = 0.18f;
        public float realignDelay = 1.2f;
        public float baseFov = 60f, fastFov = 74f;

        Camera cam;
        float yaw, pitch;
        float distance;
        float lastManualLook = -10f;
        Vector3 smoothedPivot;
        bool initialized;

        void Awake()
        {
            cam = GetComponent<Camera>();
            pitch = defaultPitch;
        }

        void LateUpdate()
        {
            if (player == null) return;
            float dt = Time.deltaTime;
            bool riding = player.State != PlayerState.OnFoot && player.CurrentScooter != null;
            Transform target = riding ? player.CurrentScooter.transform : player.transform;
            float speed = riding ? player.CurrentScooter.SpeedKmh / 3.6f : player.HorizontalSpeed;

            Vector3 pivot = target.position + Vector3.up * (riding ? ridePivotHeight : footPivotHeight);
            if (!initialized)
            {
                yaw = target.eulerAngles.y;
                smoothedPivot = pivot;
                distance = riding ? rideDistance : footDistance;
                initialized = true;
            }
            smoothedPivot = Vector3.Lerp(smoothedPivot, pivot, 1f - Mathf.Exp(-dt * 14f));

            Vector2 look = InputHub.ConsumeLook();
            if (look.sqrMagnitude > 0.01f)
            {
                yaw += look.x * lookSensitivity;
                pitch = Mathf.Clamp(pitch - look.y * lookSensitivity, -8f, 65f);
                lastManualLook = Time.time;
            }
            else if (Time.time - lastManualLook > realignDelay && (speed > 0.8f || riding))
            {
                float targetYaw = target.eulerAngles.y;
                float rate = riding ? Mathf.Lerp(1.2f, 5f, Mathf.Clamp01(speed / 8f)) : 2f;
                if (speed > 0.5f) yaw = Mathf.LerpAngle(yaw, targetYaw, 1f - Mathf.Exp(-dt * rate));
                pitch = Mathf.Lerp(pitch, defaultPitch, 1f - Mathf.Exp(-dt * 1.5f));
            }

            float wanted = riding ? rideDistance + Mathf.Clamp01(speed / 25f) * 1.2f : footDistance;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rot * Vector3.back;
            float allowed = wanted;
            if (UnityEngine.Physics.SphereCast(smoothedPivot, 0.25f, back, out var hit, wanted, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                allowed = Mathf.Max(0.6f, hit.distance - 0.1f);
            distance = allowed < distance ? allowed : Mathf.Lerp(distance, allowed, 1f - Mathf.Exp(-dt * 3f));

            transform.position = smoothedPivot + back * distance;
            transform.rotation = Quaternion.LookRotation((smoothedPivot + rot * Vector3.forward * 2f) - transform.position, Vector3.up);
            float fov = Mathf.Lerp(baseFov, fastFov, Mathf.Clamp01((speed - 5f) / 25f));
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 1f - Mathf.Exp(-dt * 3f));
        }

        public void SnapBehind()
        {
            initialized = false;
            pitch = defaultPitch;
        }
    }
}
