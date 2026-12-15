using ElectricRide.Scooter;
using UnityEngine;

namespace ElectricRide.Player
{
    /// <summary>
    /// Fallback procedural animation (used when the motion-captured character is not
    /// available): walk/run cycle driven by speed, idle breathing, and a riding
    /// pose solved with two-bone IK (feet on the deck, hands on the grips that follow the
    /// handlebar), blended in and out when mounting.
    /// </summary>
    [RequireComponent(typeof(HumanoidRig))]
    public sealed class HumanoidAnimator : CharacterAnimator
    {
        HumanoidRig rig;
        float phase;
        float breath;
        float riderLean;

        void Awake() => rig = GetComponent<HumanoidRig>();

        void LateUpdate() => Evaluate(Time.deltaTime);

        public override void SetHelmet(bool on)
        {
            if (rig == null) rig = GetComponent<HumanoidRig>();
            if (rig != null) rig.SetHelmet(on);
        }

        /// <summary>Computes and applies the pose; public so edit-mode tools can pose the character.</summary>
        public override void Evaluate(float dt)
        {
            if (rig == null) rig = GetComponent<HumanoidRig>();
            rideWeight = Mathf.MoveTowards(rideWeight, riding ? 1f : 0f, dt / 0.45f);
            Locomotion(dt);
            if (rideWeight > 0.001f && scooter != null && scooter.footFront != null) Ride(dt, Smooth(rideWeight));
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        void Locomotion(float dt)
        {
            float s = riding ? 0f : speed;
            float walk = Mathf.Clamp01(s / 1.8f);
            float run = Mathf.Clamp01((s - 2.2f) / 2.8f);
            float stride = Mathf.Lerp(1.3f, 2.4f, run);
            if (s > 0.05f) phase += dt * 2f * Mathf.PI * s / stride;
            else phase = Mathf.MoveTowards(phase, Mathf.Round(phase / Mathf.PI) * Mathf.PI, dt * 4f);
            breath += dt * 1.6f;

            float legAmp = 28f * walk + 16f * run;
            float kneeAmp = 30f * walk + 50f * run;
            float armAmp = 16f * walk + 26f * run;
            float elbow = 10f + 6f * walk + 70f * run;
            float lean = 3f * walk + 10f * run;
            float sin = Mathf.Sin(phase), cos = Mathf.Cos(phase);

            float bob = -Mathf.Abs(sin) * (0.022f * walk + 0.045f * run) + Mathf.Sin(breath) * 0.004f * (1f - walk);
            rig.hips.localPosition = new Vector3(0f, HumanoidRig.HipHeight + bob, 0f);
            rig.hips.localRotation = Quaternion.Euler(0f, sin * 6f * walk, 0f);
            rig.spine.localRotation = Quaternion.Euler(lean * 0.5f, -sin * 4f * walk, 0f);
            rig.chest.localRotation = Quaternion.Euler(lean * 0.5f + Mathf.Sin(breath) * 0.8f * (1f - walk), -sin * 5f * walk, 0f);
            rig.neck.localRotation = Quaternion.Euler(-lean * 0.4f, 0f, 0f);
            rig.head.localRotation = Quaternion.Euler(-lean * 0.3f, sin * 3f * walk, 0f);

            // legs: negative X rotation swings a hanging limb forward
            float thL = sin * legAmp, thR = -sin * legAmp;
            rig.upperLegL.localRotation = Quaternion.Euler(-thL, 0f, 0f);
            rig.upperLegR.localRotation = Quaternion.Euler(-thR, 0f, 0f);
            rig.lowerLegL.localRotation = Quaternion.Euler(4f + kneeAmp * Mathf.Max(0f, cos), 0f, 0f);
            rig.lowerLegR.localRotation = Quaternion.Euler(4f + kneeAmp * Mathf.Max(0f, -cos), 0f, 0f);
            rig.footL.localRotation = Quaternion.Euler(thL * 0.3f - kneeAmp * Mathf.Max(0f, cos) * 0.4f, 0f, 0f);
            rig.footR.localRotation = Quaternion.Euler(thR * 0.3f - kneeAmp * Mathf.Max(0f, -cos) * 0.4f, 0f, 0f);

            // arms swing opposite to the legs, slightly away from the body
            rig.upperArmL.localRotation = Quaternion.Euler(-(-sin * armAmp) - 4f, 0f, -7f);
            rig.upperArmR.localRotation = Quaternion.Euler(-(sin * armAmp) - 4f, 0f, 7f);
            rig.lowerArmL.localRotation = Quaternion.Euler(-elbow - Mathf.Max(0f, sin) * 12f * walk, 0f, 0f);
            rig.lowerArmR.localRotation = Quaternion.Euler(-elbow - Mathf.Max(0f, -sin) * 12f * walk, 0f, 0f);
            rig.handL.localRotation = Quaternion.identity;
            rig.handR.localRotation = Quaternion.identity;
        }

        void Ride(float dt, float w)
        {
            Transform sc = scooter.transform;
            Vector3 up = scooter.riderAnchor != null ? scooter.riderAnchor.up : sc.up;
            Vector3 fwd = scooter.riderAnchor != null ? scooter.riderAnchor.forward : sc.forward;
            Vector3 right = Vector3.Cross(up, fwd);

            // lean forward when accelerating, back when braking or wheeling
            float wheelie = scooter.WheelieAmount;
            float targetLean = Mathf.Clamp(scooter.LongitudinalAcceleration * 1.4f, -10f, 10f);
            targetLean = Mathf.Lerp(targetLean, -18f, wheelie);
            riderLean = Mathf.Lerp(riderLean, targetLean, dt * 5f);

            Vector3 fF = scooter.footFront.position;
            Vector3 fR = scooter.footRear.position;
            Vector3 mid = (fF + fR) * 0.5f;
            float legLen = HumanoidRig.UpperLeg + HumanoidRig.LowerLeg;
            // wheelie: weight back over the rear wheel, knees bent a little more
            Vector3 hipsTarget = mid + up * (legLen * (0.9f - 0.06f * wheelie) + HumanoidRig.AnkleHeight + 0.04f) - fwd * (0.03f + 0.14f * wheelie);
            rig.hips.position = Vector3.Lerp(rig.hips.position, hipsTarget, w);
            Quaternion hipsRot = Quaternion.LookRotation(Quaternion.AngleAxis(-12f, up) * fwd, up);
            rig.hips.rotation = Quaternion.Slerp(rig.hips.rotation, hipsRot, w);

            // spine leans until the shoulders reach a comfortable distance to the grips
            Vector3 gripMid = (scooter.gripLeft.position + scooter.gripRight.position) * 0.5f;
            float bestLean = 0f;
            for (int i = 0; i <= 12; i++)
            {
                float a = i * 4f;
                Vector3 shoulderMid = rig.hips.position + Quaternion.AngleAxis(a, right) * (up * 0.45f);
                if (Vector3.Distance(shoulderMid, gripMid) <= 0.5f) { bestLean = a; break; }
                bestLean = a;
            }
            bestLean = Mathf.Clamp(bestLean + riderLean, 0f, 55f);
            // the torso stays more upright than the scooter in a turn (counter-lean)
            Quaternion counter = Quaternion.AngleAxis(-scooter.RollDegrees * 0.3f, fwd);
            Quaternion spineRot = counter * Quaternion.AngleAxis(bestLean * 0.45f, right) * Quaternion.LookRotation(fwd, up);
            rig.spine.rotation = Quaternion.Slerp(rig.spine.rotation, spineRot, w);
            Quaternion chestRot = counter * counter * Quaternion.AngleAxis(bestLean, right) * Quaternion.LookRotation(fwd, up);
            rig.chest.rotation = Quaternion.Slerp(rig.chest.rotation, chestRot, w);
            Quaternion headRot = Quaternion.LookRotation(fwd - up * 0.08f, up);
            rig.neck.rotation = Quaternion.Slerp(rig.neck.rotation, Quaternion.AngleAxis(bestLean * 0.5f, right) * Quaternion.LookRotation(fwd, up), w);
            rig.head.rotation = Quaternion.Slerp(rig.head.rotation, headRot, w);

            // legs: knees bend forward, front foot straight, rear foot turned out
            Vector3 ankleF = fF + up * HumanoidRig.AnkleHeight;
            Vector3 ankleR = fR + up * HumanoidRig.AnkleHeight;
            Vector3 kneeHint = fwd * 0.6f + up * 0.2f;
            SolveTwoBone(rig.upperLegR, rig.lowerLegR, HumanoidRig.UpperLeg, HumanoidRig.LowerLeg, ankleF,
                rig.upperLegR.position + kneeHint, fwd, w);
            SolveTwoBone(rig.upperLegL, rig.lowerLegL, HumanoidRig.UpperLeg, HumanoidRig.LowerLeg, ankleR,
                rig.upperLegL.position + kneeHint - right * 0.1f, fwd, w);
            rig.footR.rotation = Quaternion.Slerp(rig.footR.rotation, Quaternion.LookRotation(Quaternion.AngleAxis(8f, up) * fwd, up), w);
            rig.footL.rotation = Quaternion.Slerp(rig.footL.rotation, Quaternion.LookRotation(Quaternion.AngleAxis(-35f, up) * fwd, up), w);

            // arms to the grips, elbows out and slightly down
            SolveTwoBone(rig.upperArmL, rig.lowerArmL, HumanoidRig.UpperArm, HumanoidRig.LowerArm,
                scooter.gripLeft.position + up * 0.02f, rig.upperArmL.position - right * 0.35f - up * 0.25f - fwd * 0.1f, fwd, w);
            SolveTwoBone(rig.upperArmR, rig.lowerArmR, HumanoidRig.UpperArm, HumanoidRig.LowerArm,
                scooter.gripRight.position + up * 0.02f, rig.upperArmR.position + right * 0.35f - up * 0.25f - fwd * 0.1f, fwd, w);
            rig.handL.rotation = Quaternion.Slerp(rig.handL.rotation, Quaternion.LookRotation(-up, -fwd), w * 0.6f);
            rig.handR.rotation = Quaternion.Slerp(rig.handR.rotation, Quaternion.LookRotation(-up, -fwd), w * 0.6f);
        }

        static void AimBone(Transform bone, Vector3 point, Vector3 forwardHint, float weight)
        {
            Vector3 dir = point - bone.position;
            if (dir.sqrMagnitude < 1e-8f) return;
            dir.Normalize();
            Vector3 f = forwardHint - Vector3.Dot(forwardHint, dir) * dir;
            if (f.sqrMagnitude < 1e-6f) f = Vector3.Cross(dir, Vector3.right);
            Quaternion target = Quaternion.LookRotation(f.normalized, -dir);
            bone.rotation = Quaternion.Slerp(bone.rotation, target, weight);
        }

        /// <summary>Analytic two-bone IK; the bend plane goes through the hint point.</summary>
        public static void SolveTwoBone(Transform upper, Transform lower, float lenA, float lenB, Vector3 target,
            Vector3 hint, Vector3 twistForward, float weight)
        {
            Vector3 a = upper.position;
            Vector3 toT = target - a;
            float d = Mathf.Clamp(toT.magnitude, 0.01f, lenA + lenB - 0.001f);
            Vector3 dir = toT.sqrMagnitude > 1e-8f ? toT.normalized : Vector3.down;
            float cosA = Mathf.Clamp((lenA * lenA + d * d - lenB * lenB) / (2f * lenA * d), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            Vector3 bend = hint - a;
            bend -= Vector3.Dot(bend, dir) * dir;
            if (bend.sqrMagnitude < 1e-6f) bend = twistForward - Vector3.Dot(twistForward, dir) * dir;
            bend.Normalize();
            Vector3 joint = a + dir * (lenA * cosA) + bend * (lenA * sinA);
            AimBone(upper, joint, twistForward, weight);
            AimBone(lower, a + dir * d, twistForward, weight);
        }
    }
}
