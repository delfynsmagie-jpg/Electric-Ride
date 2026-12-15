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
        public float footDistance = 3.6f, rideDistance = 3.7f;
        public float footPivotHeight = 1.55f, ridePivotHeight = 1.6f;
        public float defaultPitch = 11f;
        public float lookSensitivity = 0.18f;
        public float realignDelay = 1.2f;
        public float baseFov = 60f, fastFov = 78f;
        [Tooltip("Small shake at speed and over bumps (metres at 30 m/s).")]
        public float shake = 0.03f;

        Camera cam;
        float yaw, pitch;
        float distance;
        float lastManualLook = -10f;
        Vector3 smoothedPivot;
        bool initialized;
        float bank, accelPull, cornerShift;

        // shop showcase: a fixed framing while a shop panel is open (the game is paused, so
        // it moves with unscaled time)
        static bool showcase;
        static Vector3 showcasePos, showcaseTarget;
        static float showcaseFov = 50f;
        bool showcaseSnapped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => showcase = false;

        /// <summary>Frames something in a shop (the stage, the lift, the player trying clothes).</summary>
        public static void Showcase(Vector3 position, Vector3 target, float fov = 50f, bool leftOfPanel = true)
        {
            showcase = true;
            showcasePos = position;
            showcaseFov = fov;
            // shop panels cover the right of the screen: aim to the right of the subject so it
            // sits in the middle of the free part on the left
            if (leftOfPanel)
            {
                Vector3 d = target - position;
                Vector3 right = Vector3.Cross(Vector3.up, d).normalized;
                target += right * d.magnitude * 0.36f;
            }
            showcaseTarget = target;
        }

        public static void EndShowcase() => showcase = false;
        public static Vector3 ShowcasePosition => showcasePos;
        public static Vector3 ShowcaseTarget => showcaseTarget;
        public static float ShowcaseFov => showcaseFov;
        public static bool InShowcase => showcase;

        void Awake()
        {
            cam = GetComponent<Camera>();
            pitch = defaultPitch;
        }

        void LateUpdate()
        {
            if (player == null) return;
            if (showcase)
            {
                float k = showcaseSnapped ? 1f - Mathf.Exp(-Time.unscaledDeltaTime * 6f) : 1f;
                transform.position = Vector3.Lerp(transform.position, showcasePos, k);
                Quaternion framing = Quaternion.LookRotation(showcaseTarget - showcasePos, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, framing, k);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, showcaseFov, k);
                showcaseSnapped = true;
                return;
            }
            if (showcaseSnapped)
            {
                // back to the player: start again from behind them
                showcaseSnapped = false;
                initialized = false;
            }
            float dt = Time.deltaTime;
            bool riding = player.State != PlayerState.OnFoot && player.CurrentScooter != null;
            Transform target = riding ? player.CurrentScooter.transform : player.transform;
            float speed = riding ? player.CurrentScooter.SpeedKmh / 3.6f : player.HorizontalSpeed;

            Vector3 pivot = target.position + Vector3.up * (riding ? ridePivotHeight : footPivotHeight);
            if (riding && player.CurrentScooter.Body != null)
            {
                // look a little ahead of the scooter so the road in front stays in view
                Vector3 v = Vector3.ProjectOnPlane(player.CurrentScooter.Body.linearVelocity, Vector3.up);
                pivot += Vector3.ClampMagnitude(v * 0.06f, 1.2f);
                // in a turn, aim into the corner (where the rider is going)
                float yawRate = Vector3.Dot(player.CurrentScooter.Body.angularVelocity, Vector3.up);
                cornerShift = Mathf.Lerp(cornerShift, Mathf.Clamp(yawRate * speed * 0.06f, -1f, 1f), 1f - Mathf.Exp(-dt * 3f));
                pivot += target.right * cornerShift;
            }
            else cornerShift = Mathf.Lerp(cornerShift, 0f, 1f - Mathf.Exp(-dt * 3f));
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
                float rate = riding ? Mathf.Lerp(2.5f, 7f, Mathf.Clamp01(speed / 8f)) : 2f;
                if (speed > 0.5f) yaw = Mathf.LerpAngle(yaw, targetYaw, 1f - Mathf.Exp(-dt * rate));
                pitch = Mathf.Lerp(pitch, defaultPitch, 1f - Mathf.Exp(-dt * 1.5f));
            }

            // hard acceleration leaves the camera behind a little, braking brings it closer
            float pull = riding ? Mathf.Clamp(player.CurrentScooter.LongitudinalAcceleration * 0.09f, -0.45f, 0.8f) : 0f;
            accelPull = Mathf.Lerp(accelPull, pull, 1f - Mathf.Exp(-dt * 2.5f));
            float wanted = riding ? rideDistance + Mathf.Clamp01(speed / 25f) * 1.4f + accelPull : footDistance;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rot * Vector3.back;
            float allowed = ObstacleDistance(smoothedPivot, back, wanted);
            // pull in quickly but smoothly when a wall gets in the way, ease back out slowly
            float zoomRate = allowed < distance ? 18f : 3f;
            distance = Mathf.Lerp(distance, allowed, 1f - Mathf.Exp(-dt * zoomRate));

            transform.position = smoothedPivot + back * distance;
            if (riding)
            {
                // road feel: a light tremble growing with speed
                float amp = shake * Mathf.Clamp01(speed / 30f) * GameSettings.Ensure().cameraShake;
                float tt = Time.time * 13f;
                transform.position += new Vector3(Mathf.PerlinNoise(tt, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, tt) - 0.5f, 0f) * amp;
            }
            transform.rotation = Quaternion.LookRotation((smoothedPivot + rot * Vector3.forward * 2f) - transform.position, Vector3.up);
            // the horizon tilts a little with the scooter in the turns
            float bankTarget = riding ? player.CurrentScooter.RollDegrees * 0.3f * GameSettings.Ensure().cameraShake : 0f;
            bank = Mathf.Lerp(bank, bankTarget, 1f - Mathf.Exp(-dt * 4f));
            transform.rotation *= Quaternion.Euler(0f, 0f, bank);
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
