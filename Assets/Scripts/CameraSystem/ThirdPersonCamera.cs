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
                yaw = Mathf.Atan2(target.forward.x, target.forward.z) * Mathf.Rad2Deg;
                smoothedPivot = pivot;
                distance = riding ? rideDistance : footDistance;
                initialized = true;
            }
            smoothedPivot = Vector3.Lerp(smoothedPivot, pivot, 1f - Mathf.Exp(-dt * 14f));

            Vector2 look = InputHub.ConsumeLook();
            if (look.sqrMagnitude > 0.01f)
            {
                float sens = lookSensitivity * GameSettings.Ensure().cameraSensitivity;
                yaw += look.x * sens;
                pitch = Mathf.Clamp(pitch - look.y * sens, -8f, 65f);
                lastManualLook = Time.time;
            }
            else if (Time.time - lastManualLook > realignDelay && (speed > 0.8f || riding))
            {
                Vector3 f = target.forward;
                float targetYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; // heading only, ignores lean and wheelie
                float rate = riding ? Mathf.Lerp(1.2f, 5f, Mathf.Clamp01(speed / 8f)) : 2f;
                if (speed > 0.5f) yaw = Mathf.LerpAngle(yaw, targetYaw, 1f - Mathf.Exp(-dt * rate));
                pitch = Mathf.Lerp(pitch, defaultPitch, 1f - Mathf.Exp(-dt * 1.5f));
            }

            float wanted = riding ? rideDistance + Mathf.Clamp01(speed / 25f) * 1.2f : footDistance;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rot * Vector3.back;
            float allowed = ObstacleDistance(smoothedPivot, back, wanted);
            // pull in quickly but smoothly when a wall gets in the way, ease back out slowly
            float zoomRate = allowed < distance ? 18f : 3f;
            distance = Mathf.Lerp(distance, allowed, 1f - Mathf.Exp(-dt * zoomRate));

            transform.position = smoothedPivot + back * distance;
            transform.rotation = Quaternion.LookRotation((smoothedPivot + rot * Vector3.forward * 2f) - transform.position, Vector3.up);
            float fov = Mathf.Lerp(baseFov, fastFov, Mathf.Clamp01((speed - 5f) / 25f));
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 1f - Mathf.Exp(-dt * 3f));
        }

        readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>
        /// Distance the camera can back off before hitting a wall. Thin street furniture
        /// (trees, lamp posts, poles, bollards) is ignored so the view never jumps while
        /// riding past it.
        /// </summary>
        float ObstacleDistance(Vector3 pivot, Vector3 dir, float wanted)
        {
            int n = UnityEngine.Physics.SphereCastNonAlloc(pivot, 0.25f, dir, hits, wanted, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
            float best = wanted;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.distance <= 0f) continue;
                Vector3 size = h.collider.bounds.size;
                if (size.x < 1.6f && size.z < 1.6f) continue; // thin prop
                if (size.y < 0.7f) continue;                   // kerbs, low planters
                best = Mathf.Min(best, Mathf.Max(0.6f, h.distance - 0.1f));
            }
            return best;
        }

        public void SnapBehind()
        {
            initialized = false;
            pitch = defaultPitch;
        }
    }
}
