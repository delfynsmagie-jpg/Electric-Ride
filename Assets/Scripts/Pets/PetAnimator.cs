using UnityEngine;

namespace ElectricRide.Pets
{
    /// <summary>
    /// Procedural animation of a pet: trot and gallop (rabbit: hops), a sit, breathing, a
    /// head that looks at the player, and a tail that wags when the animal is happy. The
    /// gait follows the real ground speed so the paws do not slide.
    /// </summary>
    [RequireComponent(typeof(PetRig))]
    public sealed class PetAnimator : MonoBehaviour
    {
        public float speed;          // m/s over the ground
        public bool sit;
        [Range(0f, 1f)] public float happy = 0.6f;
        public Transform lookTarget;
        public bool useUnscaledTime;

        PetRig rig;
        float phase, sitAmount, gait, time, lookYaw, lookPitch, idleTimer, idleYaw;
        uint seed;
        static int created;

        void Awake()
        {
            rig = GetComponent<PetRig>();
            // each animal its own rhythm (counter, not instance ids: obsolete in Unity 6.7)
            seed = 2166136261u ^ (uint)(++created * 7919);
            phase = (seed % 100) / 100f;
        }

        float Rand()
        {
            seed = seed * 1664525u + 1013904223u;
            return (seed >> 8) / 16777216f;
        }

        public void Evaluate(float dt) => Tick(dt);

        void LateUpdate()
        {
            Tick(useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);
        }

        void Tick(float dt)
        {
            if (rig == null || rig.body == null) return;
            time += dt;
            var sp = rig.species;
            bool rabbit = sp != null && sp.id == "rabbit";
            bool dog = sp != null && sp.id == "dog";
            float scale = sp != null ? sp.scale : 1f;

            float targetGait = Mathf.Clamp01(speed / 0.15f);
            gait = Mathf.MoveTowards(gait, targetGait, dt * 4f);
            sitAmount = Mathf.MoveTowards(sitAmount, sit && speed < 0.1f ? 1f : 0f, dt * 2.2f);
            // one stride: dog 0.6 m, cat 0.42 m, rabbit 0.34 m (bigger strides when running)
            float stride = (dog ? 0.6f : rabbit ? 0.34f : 0.42f) * scale * Mathf.Lerp(1f, 1.9f, Mathf.Clamp01((speed - 1.5f) / 4f));
            phase = Mathf.Repeat(phase + dt * speed / Mathf.Max(0.05f, stride), 1f);
            float run = Mathf.Clamp01((speed - 2.5f) / 2f);
            float twoPi = Mathf.PI * 2f;

            float swing = Mathf.Lerp(22f, 38f, run) * gait;
            float fl, fr, bl, br, bob, bodyPitch;
            if (rabbit)
            {
                // hops: the hind legs push together, the front paws land first
                float hop = Mathf.Sin(twoPi * phase);
                fl = fr = -hop * swing * 0.9f;
                bl = br = hop * swing * 1.1f;
                bob = Mathf.Max(0f, hop) * 0.07f * gait * scale;
                bodyPitch = -hop * 10f * gait;
            }
            else if (run > 0.5f)
            {
                // bound: front pair then hind pair
                float a = Mathf.Sin(twoPi * phase), b = Mathf.Sin(twoPi * (phase + 0.5f));
                fl = a * swing; fr = Mathf.Sin(twoPi * (phase + 0.08f)) * swing;
                bl = b * swing; br = Mathf.Sin(twoPi * (phase + 0.58f)) * swing;
                bob = Mathf.Abs(Mathf.Sin(twoPi * phase)) * 0.025f * gait * scale;
                bodyPitch = Mathf.Sin(twoPi * phase) * 4f * gait;
            }
            else
            {
                // trot: diagonal pairs
                float a = Mathf.Sin(twoPi * phase);
                fl = a * swing; br = a * swing;
                fr = -a * swing; bl = -a * swing;
                bob = Mathf.Abs(Mathf.Cos(twoPi * phase)) * 0.012f * gait * scale;
                bodyPitch = 0f;
            }

            // sitting: hind legs fold forward, body tilts up, front legs stay upright
            float s = sitAmount * sitAmount * (3f - 2f * sitAmount);
            float sitPitch = rabbit ? 0f : 24f * s;
            float sitDrop = rabbit ? 0.01f * s : (dog ? 0.11f : 0.07f) * s * scale;
            float breathe = 1f + Mathf.Sin(time * twoPi * (speed > 2f ? 1.3f : 0.45f)) * 0.012f;

            rig.body.localPosition = rig.bodyRest + new Vector3(0f, bob - sitDrop, 0f);
            rig.body.localRotation = Quaternion.Euler(-bodyPitch - sitPitch, 0f, 0f);
            rig.body.localScale = new Vector3(1f, breathe, 1f);
            if (rig.legFL != null) rig.legFL.localRotation = Quaternion.Euler(fl + sitPitch, 0f, 0f);
            if (rig.legFR != null) rig.legFR.localRotation = Quaternion.Euler(fr + sitPitch, 0f, 0f);
            if (rig.legBL != null) rig.legBL.localRotation = Quaternion.Euler(bl - (rabbit ? 0f : 62f * s), 0f, 0f);
            if (rig.legBR != null) rig.legBR.localRotation = Quaternion.Euler(br - (rabbit ? 0f : 62f * s), 0f, 0f);

            // head: looks at the player when close, else glances around; nods with the gait
            float wantYaw = 0f, wantPitch = 0f;
            if (lookTarget != null && rig.head != null)
            {
                Vector3 to = lookTarget.position + Vector3.up * 1.2f - rig.head.position;
                Vector3 local = Quaternion.Inverse(transform.rotation) * to;
                if (local.magnitude < 6f && local.z > -0.5f)
                {
                    wantYaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -55f, 55f);
                    wantPitch = Mathf.Clamp(Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -10f, 35f);
                }
                else LookAround(dt, ref wantYaw);
            }
            else LookAround(dt, ref wantYaw);
            float k = 1f - Mathf.Exp(-dt * 5f);
            lookYaw = Mathf.Lerp(lookYaw, wantYaw * (1f - gait * 0.6f), k);
            lookPitch = Mathf.Lerp(lookPitch, wantPitch * (1f - gait * 0.6f), k);
            float nod = (rabbit ? 0f : Mathf.Sin(twoPi * phase * 2f) * 3f) * gait;
            if (rig.head != null) rig.head.localRotation = Quaternion.Euler(-lookPitch + nod + sitPitch * 0.75f, lookYaw, lookYaw * -0.15f);

            // tail
            if (rig.tail != null)
            {
                float wagYaw, wagPitch;
                if (dog)
                {
                    float rate = Mathf.Lerp(6f, 15f, happy);
                    wagYaw = Mathf.Sin(time * rate) * Mathf.Lerp(12f, 34f, happy);
                    wagPitch = -10f * happy + gait * 8f;
                }
                else if (rabbit)
                {
                    wagYaw = Mathf.Sin(time * 22f) * 6f * (Mathf.Sin(time * 0.9f) > 0.7f ? 1f : 0f);
                    wagPitch = 0f;
                }
                else
                {
                    wagYaw = Mathf.Sin(time * 1.6f) * 14f + Mathf.Sin(time * 0.5f) * 8f;
                    wagPitch = Mathf.Lerp(18f, -6f, gait) + (sitAmount > 0.5f ? 25f : 0f);
                }
                rig.tail.localRotation = Quaternion.Euler(wagPitch, wagYaw, 0f);
            }
        }

        void LookAround(float dt, ref float yaw)
        {
            idleTimer -= dt;
            if (idleTimer <= 0f)
            {
                idleTimer = 1.5f + Rand() * 3f;
                idleYaw = Rand() < 0.4f ? 0f : (Rand() - 0.5f) * 80f;
            }
            yaw = idleYaw;
        }
    }
}
