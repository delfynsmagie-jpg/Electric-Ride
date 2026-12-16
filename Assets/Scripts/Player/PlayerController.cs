using ElectricRide.Core;
using ElectricRide.Scooter;
using UnityEngine;

namespace ElectricRide.Player
{
    public enum PlayerState { OnFoot, Mounting, Riding, Dismounting, Fallen }

    /// <summary>
    /// On-foot movement (walk/run relative to the camera), detection of nearby scooters,
    /// mounting and dismounting with a short transition, and translation of the touch
    /// controls into scooter inputs while riding.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        public float walkSpeed = 1.9f;
        public float runSpeed = 5.2f;
        [Tooltip("Sprint (action button held): faster than the joystick's run, costs energy.")]
        public float sprintSpeed = 7.8f;
        [Tooltip("Seconds of sprint on a full energy bar.")]
        public float sprintEndurance = 6f;
        [Tooltip("Seconds to refill the bar from empty once the sprint stops.")]
        public float sprintRecovery = 7f;
        public float jumpSpeed = 4.3f;
        public float turnSpeed = 720f;
        public float gravity = -20f;
        public float interactRange = 2.4f;
        public float mountDuration = 0.6f;
        public Transform cameraTransform;

        public PlayerState State { get; private set; }
        public ScooterController CurrentScooter { get; private set; }
        public ScooterController NearbyScooter { get; private set; }
        public float HorizontalSpeed { get; private set; }
        /// <summary>Energy for the sprint, 0..1: drains while sprinting, refills slowly after.</summary>
        public float Stamina { get; private set; } = 1f;
        public bool Sprinting { get; private set; }
        /// <summary>True from an empty bar until it is back to 25 %: no sprint meanwhile.</summary>
        public bool Exhausted { get; private set; }
        public bool Airborne { get; private set; }

        CharacterController cc;
        CharacterAnimator anim;
        float verticalVelocity;
        float transition;
        Vector3 transitionFromLocal;
        Quaternion transitionFromRot;
        Vector3 dismountTarget;
        bool dismountBraking;
        float restTimer, airTimer;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            cc.height = 1.78f;
            cc.radius = 0.28f;
            cc.center = new Vector3(0f, 0.89f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.03f;
            cc.minMoveDistance = 0f; // never drop small per-frame moves at high frame rates
            anim = GetComponentInChildren<CharacterAnimator>();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (State != PlayerState.OnFoot)
            {
                Sprinting = false;
                Airborne = false;
                UpdateStamina(dt);
            }
            switch (State)
            {
                case PlayerState.OnFoot: UpdateOnFoot(dt); break;
                case PlayerState.Mounting: UpdateMounting(dt); break;
                case PlayerState.Riding: UpdateRiding(); break;
                case PlayerState.Dismounting: UpdateDismounting(dt); break;
                case PlayerState.Fallen: UpdateFallen(dt); break;
            }
        }

        // ------------------------------------------------------------------ on foot

        void UpdateOnFoot(float dt)
        {
            Vector2 m = Vector2.ClampMagnitude(InputHub.Move, 1f);
            float mag = m.magnitude;
            Vector3 camF = Vector3.forward, camR = Vector3.right;
            if (cameraTransform != null)
            {
                camF = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
                if (camF.sqrMagnitude < 1e-4f) camF = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up);
                camF.Normalize();
                camR = Vector3.Cross(Vector3.up, camF);
            }
            Vector3 dir = camF * m.y + camR * m.x;
            // the stick walks, pushed all the way it runs; the action button held sprints
            float speed = mag < 0.75f ? walkSpeed * (mag / 0.75f) : Mathf.Lerp(walkSpeed, runSpeed, (mag - 0.75f) / 0.25f);
            bool grounded = cc.isGrounded;
            Sprinting = InputHub.Sprint && !Exhausted && Stamina > 0f && mag > 0.3f;
            if (Sprinting) speed = Mathf.Max(speed, sprintSpeed * Mathf.Clamp01(mag / 0.6f));
            UpdateStamina(dt);
            Vector3 vel = mag > 0.05f ? dir.normalized * speed : Vector3.zero;
            if (!grounded && Airborne)
            {
                // in the air the jump keeps its momentum, the stick only nudges it
                Vector3 keep = new Vector3(lastVelocity.x, 0f, lastVelocity.z);
                vel = Vector3.MoveTowards(keep, vel, 4f * dt);
            }
            if (vel.sqrMagnitude > 0.01f)
            {
                Quaternion look = Quaternion.LookRotation(vel, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * dt);
            }
            // jump: action button tapped, Space, pad B
            bool jump = InputHub.ConsumeJump();
            if (grounded && verticalVelocity < 0f) verticalVelocity = -2f;
            if (jump && (grounded || airTimer < 0.12f) && !Airborne)
            {
                verticalVelocity = jumpSpeed;
                Airborne = true;
                grounded = false;
            }
            airTimer = grounded ? 0f : airTimer + dt;
            if (grounded && verticalVelocity <= 0f) Airborne = false;
            else if (airTimer > 0.18f) Airborne = true;   // walked off a step
            verticalVelocity += gravity * dt;
            lastVelocity = vel;
            Vector3 before = transform.position;
            cc.Move((vel + Vector3.up * verticalVelocity) * dt);
            Vector3 moved = transform.position - before;
            moved.y = 0f;
            HorizontalSpeed = dt > 0f ? moved.magnitude / dt : 0f;
            if (cc.isGrounded && verticalVelocity <= 0f) Airborne = false;
            if (anim != null) { anim.speed = HorizontalSpeed; anim.riding = false; anim.airborne = Airborne; }

            NearbyScooter = FindNearbyScooter();
            if (InputHub.ConsumeInteract() && NearbyScooter != null) BeginMount(NearbyScooter);
        }

        Vector3 lastVelocity;

        void UpdateStamina(float dt)
        {
            if (Sprinting)
            {
                Stamina = Mathf.Max(0f, Stamina - dt / Mathf.Max(0.5f, sprintEndurance));
                restTimer = 0f;
                if (Stamina <= 0f) Exhausted = true;
            }
            else
            {
                // a short breath, then the bar climbs back little by little
                restTimer += dt;
                if (restTimer > 0.6f) Stamina = Mathf.Min(1f, Stamina + dt / Mathf.Max(0.5f, sprintRecovery));
            }
            if (Exhausted && Stamina >= 0.25f) Exhausted = false;
            // the administrator's endless energy (menu admin)
            if (AdminPowers.InfiniteEnergy)
            {
                Stamina = 1f;
                Exhausted = false;
            }
        }

        ScooterController FindNearbyScooter()
        {
            ScooterController best = null;
            float bestDist = interactRange;
            var list = ScooterController.All;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.HasRider) continue;
                Vector3 d = s.transform.position - transform.position;
                d.y *= 0.5f;
                float dist = d.magnitude;
                if (dist < bestDist) { bestDist = dist; best = s; }
            }
            return best;
        }

        // ------------------------------------------------------------------ mounting

        public void BeginMount(ScooterController s)
        {
            if (s == null || s.riderAnchor == null) return;
            CurrentScooter = s;
            NearbyScooter = null;
            s.Crashed += OnScooterCrash;
            cc.enabled = false;
            transform.SetParent(s.riderAnchor, true);
            transitionFromLocal = transform.localPosition;
            transitionFromRot = transform.localRotation;
            transition = 0f;
            State = PlayerState.Mounting;
            if (anim != null) { anim.scooter = s; anim.riding = true; anim.speed = 0f; anim.SetHelmet(true); }
        }

        void UpdateMounting(float dt)
        {
            transition = Mathf.Clamp01(transition + dt / mountDuration);
            float t = transition * transition * (3f - 2f * transition);
            // small hop onto the deck
            float hop = Mathf.Sin(t * Mathf.PI) * 0.12f;
            transform.localPosition = Vector3.Lerp(transitionFromLocal, Vector3.zero, t) + Vector3.up * hop;
            transform.localRotation = Quaternion.Slerp(transitionFromRot, Quaternion.identity, t);
            if (transition >= 1f)
            {
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
                State = PlayerState.Riding;
                CurrentScooter.SetRider(true);
            }
        }

        // ------------------------------------------------------------------ riding

        void UpdateRiding()
        {
            var s = CurrentScooter;
            if (s == null) { ForceOnFoot(); return; }
            if (InputHub.MoveCameraRelative && cameraTransform != null)
                s.input = SteerTowards(InputHub.Move, cameraTransform.eulerAngles.y, s.transform.eulerAngles.y, s.ForwardSpeed, InputHub.Brake, InputHub.Wheelie);
            else
                s.input = RidingInput(InputHub.Move, InputHub.Throttle, InputHub.Brake, InputHub.Wheelie, s.ForwardSpeed);
            RecordRide(s);
            if (InputHub.ConsumeInteract()) BeginDismount();
        }

        /// <summary>
        /// One joystick drives the scooter: forward = throttle (full at 45° so you can steer
        /// and accelerate together), backward = brake (then slow reverse when stopped),
        /// sideways = steering with a soft centre.
        /// </summary>
        public static ScooterInput RidingInput(Vector2 stick, bool throttleKey, bool brakeButton, bool wheelie, float forwardSpeed)
        {
            Vector2 m = Vector2.ClampMagnitude(stick, 1f);
            float steer = Mathf.Clamp(m.x / 0.85f, -1f, 1f);
            float throttle = throttleKey ? 1f : Mathf.Clamp01((m.y - 0.15f) / 0.55f);
            float pull = Mathf.Clamp01((-m.y - 0.25f) / 0.6f);
            return new ScooterInput
            {
                steer = Mathf.Sign(steer) * Mathf.Pow(Mathf.Abs(steer), 1.1f),
                throttle = throttle,
                brake = brakeButton ? 1f : (forwardSpeed > 0.8f ? pull : 0f),
                reverse = pull > 0.4f && forwardSpeed < 0.8f && !throttleKey,
                wheelie = wheelie
            };
        }

        /// <summary>
        /// Touch joystick: push it towards where you want to go (relative to the camera). The
        /// scooter turns towards that direction, the push strength is the throttle, pointing
        /// behind brakes and then reverses slowly. Holding it sideways keeps turning.
        /// </summary>
        public static ScooterInput SteerTowards(Vector2 stick, float cameraYaw, float scooterYaw, float forwardSpeed, bool brakeButton, bool wheelie)
        {
            var input = new ScooterInput { wheelie = wheelie, brake = brakeButton ? 1f : 0f };
            float mag = Mathf.Clamp01(stick.magnitude);
            if (mag < 0.18f) return input;                             // dead zone: coast
            float stickAngle = Mathf.Atan2(stick.x, stick.y) * Mathf.Rad2Deg;
            // nearly straight up = keep going where the scooter points (no weaving while the camera catches up)
            float desired = Mathf.Abs(stickAngle) < 10f ? scooterYaw : cameraYaw + stickAngle;
            float error = Mathf.DeltaAngle(scooterYaw, desired);       // positive = turn right
            float absErr = Mathf.Abs(error);
            if (absErr > 125f)
            {
                // pointing behind: brake, then roll back slowly once stopped
                if (forwardSpeed > 0.8f) input.brake = Mathf.Max(input.brake, Mathf.Clamp01((mag - 0.2f) / 0.5f));
                else if (!brakeButton) input.reverse = true;
                return input;
            }
            input.steer = Mathf.Clamp(error / 26f, -1f, 1f);
            float ease = Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(50f, 115f, absErr));   // ease off in a U-turn
            input.throttle = brakeButton ? 0f : Mathf.Clamp01((mag - 0.18f) / 0.55f) * ease;
            // stopped, brake held and the stick pushed straight ahead: burn on the spot
            if (brakeButton && forwardSpeed < 1.2f && absErr < 30f) input.throttle = Mathf.Clamp01((mag - 0.18f) / 0.55f);
            return input;
        }

        float lastTrip = -1f, saveTimer;

        void RecordRide(ScooterController s)
        {
            float trip = s.TripMeters;
            if (lastTrip < 0f || trip < lastTrip) lastTrip = trip;
            float delta = trip - lastTrip;
            lastTrip = trip;
            float dt = Time.deltaTime;
            var profile = PlayerProfile.Ensure();
            profile.AddRide(delta, dt, s.SpeedKmh);
            saveTimer += dt;
            if (saveTimer > 15f) { saveTimer = 0f; profile.Save(); }
        }

        public void BeginDismount()
        {
            if (CurrentScooter == null) return;
            State = PlayerState.Dismounting;
            dismountBraking = true;
            transition = 0f;
        }

        void UpdateDismounting(float dt)
        {
            var s = CurrentScooter;
            if (s == null) { ForceOnFoot(); return; }
            if (dismountBraking)
            {
                s.input = new ScooterInput { brake = 1f };
                if (s.SpeedKmh > 2.5f) return;
                dismountBraking = false;
                s.SetRider(false);
                s.Park();
                if (anim != null) { anim.riding = false; anim.SetHelmet(false); }
                transform.SetParent(null, true);
                transitionFromLocal = transform.position;
                transitionFromRot = transform.rotation;
                dismountTarget = FindDismountPoint(s);
                transition = 0f;
            }
            transition = Mathf.Clamp01(transition + dt / mountDuration);
            float t = transition * transition * (3f - 2f * transition);
            Vector3 p = Vector3.Lerp(transitionFromLocal, dismountTarget, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.08f;
            transform.position = p;
            Vector3 fwd = Vector3.ProjectOnPlane(s.transform.forward, Vector3.up).normalized;
            transform.rotation = Quaternion.Slerp(transitionFromRot, Quaternion.LookRotation(fwd, Vector3.up), t);
            if (transition >= 1f) ForceOnFoot();
        }

        Vector3 FindDismountPoint(ScooterController s)
        {
            Vector3 basePos = s.transform.position;
            Vector3 side = -s.transform.right;
            foreach (var candidate in new[] { basePos + side * 0.65f, basePos - side * 0.65f, basePos - s.transform.forward * 1.1f })
            {
                Vector3 c = candidate;
                if (UnityEngine.Physics.Raycast(c + Vector3.up * 1.5f, Vector3.down, out var hit, 3f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                    c.y = hit.point.y;
                Vector3 p0 = c + Vector3.up * 0.35f, p1 = c + Vector3.up * 1.5f;
                if (!UnityEngine.Physics.CheckCapsule(p0, p1, 0.25f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                    return c;
            }
            return basePos + side * 0.65f;
        }

        // ------------------------------------------------------------------ crash

        Vector3 crashVelocity;
        float crashTimer;
        ScooterController crashedScooter;

        /// <summary>Thrown off the scooter: momentum carries the rider, who falls and gets back up.</summary>
        void OnScooterCrash(float impact)
        {
            var s = CurrentScooter;
            if (s == null || State != PlayerState.Riding) return;
            s.Crashed -= OnScooterCrash;
            crashedScooter = s;
            // the fall damages the scooter; it stays damaged until it is repaired at the workshop
            // (not the administrator's when "Indestructible" is on)
            if (!AdminPowers.Indestructible) s.ApplyDamage(impact);
            var profile = PlayerProfile.Ensure();
            profile.SetCondition(s.spec.id, s.Condition);
            profile.Save();
            Vector3 v = s.Body != null ? s.Body.linearVelocity : Vector3.zero;
            s.SetRider(false);
            transform.SetParent(null, true);
            Vector3 fwd = Vector3.ProjectOnPlane(s.transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = transform.forward;
            transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            crashVelocity = Vector3.ProjectOnPlane(v, Vector3.up) * 0.55f;
            cc.enabled = true;
            verticalVelocity = 0f;
            CurrentScooter = null;
            State = PlayerState.Fallen;
            crashTimer = anim != null ? anim.PlayCrash() : 1.2f;
            if (GameSettings.Ensure().vibration) Vibrate();
            Crashed?.Invoke(impact);
        }

        /// <summary>Raised after the player has been thrown off (impact speed in m/s).</summary>
        public event System.Action<float> Crashed;

        static void Vibrate()
        {
#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
        }

        void UpdateFallen(float dt)
        {
            // slide to a stop on the ground
            float speed = crashVelocity.magnitude;
            if (speed > 0f) crashVelocity *= Mathf.Max(0f, speed - 6f * dt) / speed;
            verticalVelocity = cc.isGrounded ? -1f : verticalVelocity - 9.81f * dt;
            cc.Move((crashVelocity + Vector3.up * verticalVelocity) * dt);
            crashTimer -= dt;
            if (crashedScooter != null && crashTimer < 2.2f && !crashedScooter.Body.isKinematic)
            {
                crashedScooter.Park();
                crashedScooter = null;
            }
            if (crashTimer <= 0f)
            {
                if (crashedScooter != null) { crashedScooter.Park(); crashedScooter = null; }
                ForceOnFoot();
            }
        }

        void ForceOnFoot()
        {
            lastTrip = -1f;
            if (CurrentScooter != null) CurrentScooter.Crashed -= OnScooterCrash;
            if (PlayerProfile.Current != null) PlayerProfile.Current.Save();
            transform.SetParent(null, true);
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (fwd.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            cc.enabled = true;
            verticalVelocity = 0f;
            CurrentScooter = null;
            State = PlayerState.OnFoot;
            if (anim != null) { anim.riding = false; anim.scooter = null; anim.SetHelmet(false); }
        }

        /// <summary>Puts the player back on foot at a position (used by the respawn button).</summary>
        public void Respawn(Vector3 position, Quaternion rotation)
        {
            if (CurrentScooter != null && State != PlayerState.OnFoot)
            {
                CurrentScooter.SetRider(false);
                CurrentScooter.Park();
            }
            ForceOnFoot();
            cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            cc.enabled = true;
        }

        /// <summary>Changes the clothes the character wears (Urban Wear).</summary>
        public void ApplyOutfit(Outfit outfit)
        {
            var rider = GetComponentInChildren<RiderAnimator>(true);
            if (rider != null && rider.female != outfit.female)
            {
                // another body: a new model (the woman's and the man's are separate meshes)
                var old = rider.gameObject;
                old.SetActive(false);
                old.transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(old); else DestroyImmediate(old);
                if (RiderAnimator.TryCreate(transform, outfit))
                {
                    anim = GetComponentInChildren<CharacterAnimator>();
                    if (anim != null)
                    {
                        anim.riding = State == PlayerState.Riding;
                        anim.scooter = CurrentScooter;
                        anim.SetHelmet(State != PlayerState.OnFoot);
                    }
                }
                return;
            }
            if (rider != null) rider.ApplyOutfit(outfit);
        }

        /// <summary>Creates the playable character.</summary>
        public static PlayerController Create(Vector3 position, Quaternion rotation, Outfit outfit)
        {
            var go = new GameObject("Player") { layer = GameLayers.Actors };
            go.transform.SetPositionAndRotation(position, rotation);
            go.AddComponent<CharacterController>();
            if (!RiderAnimator.TryCreate(go.transform, outfit))
            {
                // procedural fallback when the motion-captured character is not in the build
                HumanoidRig.Build(go.transform, outfit);
                go.AddComponent<HumanoidAnimator>();
            }
            return go.AddComponent<PlayerController>();
        }
    }
}
