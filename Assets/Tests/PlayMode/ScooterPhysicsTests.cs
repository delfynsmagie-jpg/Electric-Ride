using System;
using System.Collections;
using System.Collections.Generic;
using ElectricRide.City;
using ElectricRide.Core;
using ElectricRide.Dynamics;
using ElectricRide.Player;
using ElectricRide.Scooter;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ElectricRide.Tests
{
    /// <summary>
    /// Driving tests run with manual physics stepping: deterministic and much faster than
    /// real time. They measure what the design document promises (top speed, braking,
    /// wheels on the ground, no tunnelling through walls, stable cornering, wheelie).
    /// </summary>
    public class ScooterPhysicsTests
    {
        const float Dt = 0.02f;
        const float StartZ = -3900f;
        readonly List<GameObject> spawned = new List<GameObject>();
        SimulationMode previousMode;

        [SetUp]
        public void SetUp()
        {
            previousMode = UnityEngine.Physics.simulationMode;
            UnityEngine.Physics.simulationMode = SimulationMode.Script;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "TestGround";
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(80f, 1f, 8000f);
            spawned.Add(ground);
            UnityEngine.Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            UnityEngine.Physics.simulationMode = previousMode;
            InputHub.ResetAll();
        }

        ScooterController Spawn(string id, float z = StartZ)
        {
            var spec = ScooterCatalog.Get(id);
            Assert.IsNotNull(spec, id);
            var s = ScooterFactory.Create(spec, new Vector3(0f, 0.02f, z), Quaternion.identity, false, false);
            spawned.Add(s.gameObject);
            UnityEngine.Physics.SyncTransforms();
            s.manualStepping = true;
            s.Body.interpolation = RigidbodyInterpolation.None;
            s.SetRider(true);
            return s;
        }

        static void Run(ScooterController s, float seconds, Func<float, ScooterInput> input, Action<float> each = null)
        {
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                float t = i * Dt;
                s.input = input(t);
                s.Step(Dt);
                UnityEngine.Physics.Simulate(Dt);
                each?.Invoke(t);
            }
        }

        [UnityTest]
        public IEnumerator VoltS1_ReachesButNeverExceeds25()
        {
            yield return null;
            var s = Spawn("volt_s1");
            float max = 0f;
            Run(s, 20f, t => new ScooterInput { throttle = 1f }, t => max = Mathf.Max(max, s.SpeedKmh));
            Debug.Log($"[Test] Volt S1 final {s.SpeedKmh:0.0} km/h, max {max:0.0} km/h");
            Assert.That(s.SpeedKmh, Is.InRange(22.5f, 25.6f));
            Assert.LessOrEqual(max, 25.8f);
        }

        [UnityTest]
        public IEnumerator EcoMode_LimitsSpeed()
        {
            yield return null;
            var s = Spawn("volt_s1");
            s.rideMode = RideMode.Eco;
            Run(s, 15f, t => new ScooterInput { throttle = 1f });
            float expected = s.spec.topSpeedKmh * s.spec.ecoFraction;
            Assert.That(s.SpeedKmh, Is.InRange(expected - 2f, expected + 0.6f));
        }

        [UnityTest]
        public IEnumerator Braking_StopsFrom25WithinNineMeters()
        {
            yield return null;
            var s = Spawn("volt_s1");
            Run(s, 12f, t => new ScooterInput { throttle = 1f });
            Assert.Greater(s.SpeedKmh, 22f);
            Vector3 start = s.transform.position;
            float stopTime = -1f;
            Run(s, 6f, t => new ScooterInput { brake = 1f }, t => { if (stopTime < 0f && s.SpeedKmh < 1f) stopTime = t; });
            float dist = Vector3.Distance(start, s.transform.position);
            Debug.Log($"[Test] braking distance {dist:0.00} m in {stopTime:0.00} s");
            Assert.Greater(stopTime, 0f, "never stopped");
            Assert.LessOrEqual(stopTime, 4f);
            Assert.LessOrEqual(dist, 9f);
            Assert.Greater(s.transform.up.y, 0.9f, "should not flip over the bars");
        }

        [UnityTest]
        public IEnumerator Wheels_StayOnGround_AndScooterStaysUpright()
        {
            yield return null;
            var s = Spawn("volt_s1");
            int both = 0, total = 0;
            float maxRoll = 0f, maxPitch = 0f;
            Run(s, 15f, t => new ScooterInput { throttle = 1f }, t =>
            {
                total++;
                if (s.Front.grounded && s.Rear.grounded) both++;
                if (t > 0.5f)
                {
                    maxRoll = Mathf.Max(maxRoll, Mathf.Abs(s.RollDegrees));
                    maxPitch = Mathf.Max(maxPitch, Mathf.Abs(s.PitchDegrees));
                }
            });
            float ratio = both / (float)total;
            Debug.Log($"[Test] grounded {ratio:P1}, max roll {maxRoll:0.0}, max pitch {maxPitch:0.0}");
            Assert.GreaterOrEqual(ratio, 0.97f);
            Assert.Less(maxRoll, 4f);
            Assert.Less(maxPitch, 6f);
            // the chassis rests on its suspension, not on the deck
            Assert.That(s.transform.position.y, Is.InRange(-0.03f, 0.05f));
        }

        [UnityTest]
        public IEnumerator Cornering_TurnsAndLeansWithoutFalling()
        {
            yield return null;
            var s = Spawn("volt_s1", -100f);
            Run(s, 6f, t => new ScooterInput { throttle = 1f });
            float yaw0 = s.transform.eulerAngles.y;
            float turned = 0f, lastYaw = yaw0, maxRoll = 0f, minUp = 1f, maxSlip = 0f;
            int airborne = 0;
            Run(s, 8f, t => new ScooterInput { throttle = 0.6f, steer = 0.7f }, t =>
            {
                float y = s.transform.eulerAngles.y;
                turned += Mathf.DeltaAngle(lastYaw, y);
                lastYaw = y;
                maxRoll = Mathf.Max(maxRoll, Mathf.Abs(s.RollDegrees));
                minUp = Mathf.Min(minUp, Vector3.Dot(s.transform.up, Vector3.up));
                if (t > 1f) maxSlip = Mathf.Max(maxSlip, Mathf.Abs(s.SideSlipSpeed));
                if (!s.Front.grounded && !s.Rear.grounded) airborne++;
            });
            Debug.Log($"[Test] turned {turned:0} deg, max roll {maxRoll:0.0}, side slip {maxSlip:0.00} m/s, min up {minUp:0.00}");
            Assert.Greater(Mathf.Abs(turned), 120f, "the scooter should turn");
            Assert.Greater(maxRoll, 3f, "the scooter should lean into the turn");
            Assert.Less(maxRoll, 17f, "a scooter rider leans moderately");
            Assert.Less(maxSlip, 0.3f, "the tyres should hold the line (no drift)");
            Assert.Greater(minUp, 0.5f);
            Assert.Less(airborne, 10);
        }

        [UnityTest]
        public IEnumerator FastCornering_HoldsTheLine_WithinComfortableGrip()
        {
            yield return null;
            var s = Spawn("storm_gt", -100f);
            Run(s, 8f, t => new ScooterInput { throttle = 1f });
            Assert.Greater(s.SpeedKmh, 40f);
            float maxSlip = 0f, maxLat = 0f, maxRoll = 0f, turned = 0f, lastYaw = s.transform.eulerAngles.y;
            Run(s, 5f, t => new ScooterInput { throttle = 0.7f, steer = 1f }, t =>
            {
                float y = s.transform.eulerAngles.y;
                turned += Mathf.DeltaAngle(lastYaw, y);
                lastYaw = y;
                if (t > 1f)
                {
                    maxSlip = Mathf.Max(maxSlip, Mathf.Abs(s.SideSlipSpeed));
                    maxLat = Mathf.Max(maxLat, Mathf.Abs(s.LateralAcceleration));
                }
                maxRoll = Mathf.Max(maxRoll, Mathf.Abs(s.RollDegrees));
            });
            Debug.Log($"[Test] fast turn: {turned:0} deg, lateral {maxLat:0.00} m/s2, slip {maxSlip:0.00} m/s, roll {maxRoll:0.0}");
            Assert.Greater(Mathf.Abs(turned), 45f, "still turns at speed");
            Assert.Less(maxSlip, 0.6f, "no slide at full lock");
            // the lock now allows a sharper turn (quicker steering), still well inside the grip
            Assert.Less(maxLat, MotorModel.MaxLateralAccel + 0.6f);
            Assert.Less(maxRoll, 21f);
            Assert.Greater(s.transform.up.y, 0.9f);
        }

        [UnityTest]
        public IEnumerator Wall_StopsTheScooter_NoTunnelling()
        {
            yield return null;
            var s = Spawn("volt_s1");
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(0f, 1.5f, StartZ + 40f);
            wall.transform.localScale = new Vector3(20f, 3f, 1f);
            spawned.Add(wall);
            UnityEngine.Physics.SyncTransforms();
            float maxZ = float.MinValue;
            // full throttle into the wall, then the rider lets go
            Run(s, 20f, t => new ScooterInput { throttle = t < 14f ? 1f : 0f }, t => maxZ = Mathf.Max(maxZ, s.transform.position.z));
            float wallFront = StartZ + 40f - 0.5f;
            Debug.Log($"[Test] max z {maxZ - StartZ:0.00} m, wall front at 39.5 m, final speed {s.SpeedKmh:0.0} km/h");
            Assert.Less(maxZ, wallFront, "root must stay in front of the wall");
            Assert.Less(s.SpeedKmh, 3f);
        }

        /// <summary>
        /// Kerbs are 8 cm high and the game lets you ride on the pavements: the wheels climb
        /// them at city speed, straight on or at an angle, without throwing the rider off.
        /// </summary>
        [UnityTest]
        public IEnumerator Kerb_IsClimbed_AtCitySpeed_WithoutAFall([Values(0f, 35f)] float approachDeg)
        {
            yield return null;
            var s = Spawn("volt_s1");
            s.transform.rotation = Quaternion.Euler(0f, approachDeg, 0f);
            var kerb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            kerb.name = "Kerb";
            const float H = 0.08f;
            kerb.transform.position = new Vector3(0f, H * 0.5f, StartZ + 25f + 100f);
            kerb.transform.localScale = new Vector3(80f, H, 200f);
            spawned.Add(kerb);
            UnityEngine.Physics.SyncTransforms();
            bool crashed = false;
            s.Crashed += _ => crashed = true;
            float minUp = 1f, speedAtKerb = 0f;
            bool reached = false;
            // hold about 15 km/h, the speed of someone riding onto the pavement
            Run(s, 14f, t => new ScooterInput { throttle = s.SpeedKmh < 15f ? 0.8f : 0.15f }, t =>
            {
                minUp = Mathf.Min(minUp, s.transform.up.y);
                if (!reached && s.transform.position.z > StartZ + 24.5f) { reached = true; speedAtKerb = s.SpeedKmh; }
            });
            float travelled = s.transform.position.z - StartZ;
            Debug.Log($"[Test] kerb at {approachDeg:0} deg: {speedAtKerb:0.0} km/h at the edge, z {travelled:0.0} m, root y {s.transform.position.y:0.000}, min up {minUp:0.00}, crash {crashed}");
            Assert.IsTrue(reached, "never reached the kerb");
            Assert.Greater(speedAtKerb, 10f);
            Assert.IsFalse(crashed, "the rider fell on an 8 cm kerb");
            Assert.Greater(travelled, 32f, "stuck at the kerb");
            Assert.Greater(s.Front.contactPoint.y, H - 0.02f, "front wheel on the pavement");
            Assert.Greater(s.Rear.contactPoint.y, H - 0.02f, "rear wheel on the pavement");
            Assert.Greater(minUp, 0.85f, "stays upright");
        }

        [UnityTest]
        public IEnumerator PerformanceModels_ReachTheirTopSpeed([Values("pulse_10", "storm_gt", "titan_x", "overdrive_zero", "sovereign_gp")] string id)
        {
            yield return null;
            var s = Spawn(id);
            float max = 0f, minUp = 1f;
            Run(s, 60f, t => new ScooterInput { throttle = 1f }, t =>
            {
                max = Mathf.Max(max, s.SpeedKmh);
                minUp = Mathf.Min(minUp, Vector3.Dot(s.transform.up, Vector3.up));
            });
            float top = s.spec.topSpeedKmh;
            Debug.Log($"[Test] {id}: max {max:0.0} / {top} km/h, min up {minUp:0.00}");
            Assert.That(max, Is.InRange(top * 0.9f, top * 1.03f));
            Assert.Greater(minUp, 0.8f);
        }

        [UnityTest]
        public IEnumerator Wheelie_LiftsTheFrontWheel_ThenLandsSafely()
        {
            yield return null;
            var s = Spawn("storm_gt");
            Run(s, 3f, t => new ScooterInput { throttle = 0.5f });
            float maxPitch = 0f, maxRate = 0f, last = s.PitchDegrees, minHeld = 90f, maxHeld = 0f;
            bool frontLifted = false;
            Run(s, 3f, t => new ScooterInput { throttle = 0.6f, wheelie = true }, t =>
            {
                maxPitch = Mathf.Max(maxPitch, s.PitchDegrees);
                maxRate = Mathf.Max(maxRate, Mathf.Abs(s.PitchDegrees - last) / Dt);
                last = s.PitchDegrees;
                if (t > 1.5f) { minHeld = Mathf.Min(minHeld, s.PitchDegrees); maxHeld = Mathf.Max(maxHeld, s.PitchDegrees); }
                if (!s.Front.grounded) frontLifted = true;
            });
            float landRate = 0f;
            Run(s, 3f, t => new ScooterInput { throttle = 0.3f }, t =>
            {
                landRate = Mathf.Max(landRate, Mathf.Abs(s.PitchDegrees - last) / Dt);
                last = s.PitchDegrees;
            });
            Debug.Log($"[Test] wheelie max pitch {maxPitch:0.0}, held {minHeld:0.0}..{maxHeld:0.0}, rise rate {maxRate:0} deg/s, landing rate {landRate:0} deg/s, final pitch {s.PitchDegrees:0.0}");
            Assert.IsTrue(frontLifted, "front wheel should lift");
            Assert.Greater(maxPitch, 8f);
            Assert.Less(maxPitch, 45f);
            Assert.Less(maxHeld - minHeld, 7f, "a held wheelie stays at its balance point");
            Assert.Less(maxRate, 90f, "the front rises progressively");
            Assert.Less(landRate, 90f, "the front comes down gently");
            Assert.Less(Mathf.Abs(s.PitchDegrees), 4f);
            Assert.IsTrue(s.Front.grounded && s.Rear.grounded);
        }

        [UnityTest]
        public IEnumerator Riding_UsesBattery_AndCountsDistance()
        {
            yield return null;
            var s = Spawn("volt_s1");
            Run(s, 20f, t => new ScooterInput { throttle = 1f });
            Assert.Less(s.BatteryPercent, 100f);
            Assert.Greater(s.TripMeters, 80f);
        }
    }

    /// <summary>Real-time tests for the character and the city.</summary>
    public class PlayerAndCityTests
    {
        readonly List<GameObject> spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            InputHub.ResetAll();
        }

        GameObject Ground()
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.transform.position = new Vector3(0f, -0.5f, 0f);
            g.transform.localScale = new Vector3(60f, 1f, 60f);
            spawned.Add(g);
            UnityEngine.Physics.SyncTransforms();
            return g;
        }

        [UnityTest]
        public IEnumerator Player_WalksForward_WithTheJoystick()
        {
            Ground();
            var p = PlayerController.Create(new Vector3(0f, 0.05f, 0f), Quaternion.identity, Outfit.Default);
            spawned.Add(p.gameObject);
            yield return null;
            InputHub.Move = new Vector2(0f, 1f);
            yield return new WaitForSeconds(1.5f);
            InputHub.Move = Vector2.zero;
            Debug.Log($"[Test] walked to z = {p.transform.position.z:0.00}");
            Assert.Greater(p.transform.position.z, 2f);
            Assert.That(p.transform.position.y, Is.InRange(-0.1f, 0.2f));
        }

        [UnityTest]
        public IEnumerator Player_MountsAndDismounts()
        {
            Ground();
            var s = ScooterFactory.Create(ScooterCatalog.Starter, new Vector3(0f, 0f, 3f), Quaternion.identity, true, false);
            spawned.Add(s.gameObject);
            var p = PlayerController.Create(new Vector3(0.8f, 0.05f, 1.6f), Quaternion.identity, Outfit.Default);
            spawned.Add(p.gameObject);
            yield return null;
            yield return null;
            Assert.AreSame(s, p.NearbyScooter, "scooter should be detected within reach");
            InputHub.RequestInteract();
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(PlayerState.Riding, p.State);
            Assert.IsTrue(s.HasRider);
            Assert.IsTrue(s.PoweredOn, "the scooter switches on when mounted");
            InputHub.RequestInteract();
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(PlayerState.OnFoot, p.State);
            Assert.IsFalse(s.HasRider);
            Assert.IsFalse(s.PoweredOn);
            Assert.IsTrue(s.Body.isKinematic, "parked again");
            Assert.Greater(Vector3.Distance(p.transform.position, s.transform.position), 0.4f);
        }

        [UnityTest]
        public IEnumerator Character_IsTheMotionCapturedHuman_FacingForward()
        {
            Ground();
            var p = PlayerController.Create(new Vector3(0f, 0.05f, 0f), Quaternion.identity, Outfit.Default);
            spawned.Add(p.gameObject);
            yield return null;
            var rider = p.GetComponentInChildren<RiderAnimator>();
            Assert.IsNotNull(rider, "the realistic character should be used");
            var animator = rider.GetComponent<Animator>();
            Assert.IsTrue(animator.avatar != null && animator.avatar.isHuman && animator.avatar.isValid, "humanoid avatar");
            foreach (var bone in new[] { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightFoot,
                         HumanBodyBones.LeftHand, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftIndexProximal })
                Assert.IsNotNull(animator.GetBoneTransform(bone), "mapped bone " + bone);
            // let the character land and the idle animation play before measuring
            for (int i = 0; i < 40; i++) yield return null;
            Vector3 l = animator.GetBoneTransform(HumanBodyBones.LeftFoot).position, r2 = animator.GetBoneTransform(HumanBodyBones.RightFoot).position;
            float ankles = Mathf.Min(l.y, r2.y); // the ground is the top of the test cube, y = 0
            float hips = animator.GetBoneTransform(HumanBodyBones.Hips).position.y;
            float head = animator.GetBoneTransform(HumanBodyBones.Head).position.y;
            Debug.Log($"[Test] character: ankles {ankles:0.00} m, hips {hips:0.00} m, head joint {head:0.00} m above the ground");
            Assert.Less(l.x, r2.x, "facing +Z: the left foot is on the -X side");
            Assert.That(ankles, Is.InRange(0.0f, 0.2f), "feet on the ground, not floating");
            Assert.That(hips - ankles, Is.InRange(0.72f, 1.0f), "adult leg length");
            Assert.That(head - hips, Is.InRange(0.5f, 0.8f), "adult torso length");
            InputHub.Move = new Vector2(0f, 1f);
            yield return new WaitForSeconds(1f);
            InputHub.Move = Vector2.zero;
            Assert.Greater(animator.GetFloat("Speed"), 0.5f, "the walk animation is driven by the speed");
        }

        [UnityTest]
        public IEnumerator Riding_HandsOnGrips_FeetOnDeck()
        {
            Ground();
            var s = ScooterFactory.Create(ScooterCatalog.Starter, new Vector3(0f, 0f, 3f), Quaternion.identity, true, false);
            spawned.Add(s.gameObject);
            var p = PlayerController.Create(new Vector3(0.8f, 0.05f, 1.6f), Quaternion.identity, Outfit.Default);
            spawned.Add(p.gameObject);
            yield return null;
            yield return null;
            InputHub.RequestInteract();
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(PlayerState.Riding, p.State);
            var animator = p.GetComponentInChildren<Animator>();
            Assert.IsNotNull(animator);
            float lh = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftHand).position, s.gripLeft.position);
            float rh = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.RightHand).position, s.gripRight.position);
            float rf = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.RightFoot).position, s.footFront.position);
            float lf = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftFoot).position, s.footRear.position);
            Debug.Log($"[Test] riding pose: hands {lh:0.00}/{rh:0.00} m from the grips, feet {lf:0.00}/{rf:0.00} m from the deck marks");
            Assert.Less(lh, 0.14f);
            Assert.Less(rh, 0.14f);
            Assert.Less(lf, 0.16f);
            Assert.Less(rf, 0.16f);
        }

        [UnityTest]
        public IEnumerator DetailedModel_IsUsed_WithLods_AndTheDashboardLightsUpWhenRiding()
        {
            Ground();
            var s = ScooterFactory.Create(ScooterCatalog.Get("storm_gt"), new Vector3(0f, 0f, 3f), Quaternion.identity, true, false);
            spawned.Add(s.gameObject);
            Assert.IsNotNull(s.GetComponent<ScooterPaintSlots>(), "the Blender model is used, not the procedural fallback");
            var lods = s.GetComponentInChildren<LODGroup>();
            Assert.IsNotNull(lods);
            Assert.AreEqual(2, lods.lodCount);
            var dash = s.GetComponentInChildren<ScooterDashboard>();
            Assert.IsNotNull(dash);
            Assert.Greater(dash.right.magnitude, 0.05f, "display rectangle found on the model");
            var p = PlayerController.Create(new Vector3(0.8f, 0.05f, 1.6f), Quaternion.identity, Outfit.Default);
            spawned.Add(p.gameObject);
            yield return null;
            yield return null;
            InputHub.RequestInteract();
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(PlayerState.Riding, p.State);
            Assert.IsTrue(s.PoweredOn);
            var canvas = dash.GetComponentInChildren<Canvas>();
            Assert.IsNotNull(canvas, "dashboard built while riding");
            Assert.IsTrue(canvas.gameObject.activeInHierarchy);
            // the garage repaint keeps the rider on board
            var profile = PlayerProfile.Ensure();
            var c = ScooterCustomization.Factory("storm_gt");
            c.body = 6;
            profile.SetCustomization(c);
            ScooterModelBuilder.ApplyLook(s);
            bool repainted = false;
            foreach (var r in s.GetComponentsInChildren<MeshRenderer>())
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.name.StartsWith("scd_paint_") && m.name.EndsWith(ColorUtility.ToHtmlStringRGB(ScooterLook.BodyPaints[6].color))) repainted = true;
            Assert.IsTrue(repainted);
            Assert.AreEqual(PlayerState.Riding, p.State);
            profile.SetCustomization(ScooterCustomization.Factory("storm_gt"));
        }

        [UnityTest]
        public IEnumerator HittingAWall_ThrowsTheRiderOff_WhoGetsBackUp()
        {
            Ground();
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(0f, 1f, 30f);
            wall.transform.localScale = new Vector3(8f, 2f, 1f);
            spawned.Add(wall);
            var s = ScooterFactory.Create(ScooterCatalog.Get("storm_gt"), new Vector3(0f, 0f, 1f), Quaternion.identity, true, false);
            spawned.Add(s.gameObject);
            var p = PlayerController.Create(new Vector3(0.8f, 0.05f, -0.4f), Quaternion.identity, Outfit.Default);
            spawned.Add(p.gameObject);
            yield return null;
            yield return null;
            InputHub.RequestInteract();
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(PlayerState.Riding, p.State);
            float impact = 0f, topKmh = 0f;
            p.Crashed += v => impact = v;
            InputHub.Move = new Vector2(0f, 1f);
            float t = 0f;
            while (p.State == PlayerState.Riding && t < 10f)
            {
                topKmh = Mathf.Max(topKmh, s.SpeedKmh);
                t += Time.deltaTime;
                yield return null;
            }
            InputHub.Move = Vector2.zero;
            Debug.Log($"[Test] crash: {topKmh:0} km/h before the wall, impact {impact:0.0} m/s, state {p.State}");
            Assert.AreEqual(PlayerState.Fallen, p.State, "the rider is thrown off");
            Assert.IsFalse(s.HasRider);
            Assert.Greater(impact, 5f);
            float wait = 0f;
            while (p.State == PlayerState.Fallen && wait < 9f) { wait += Time.deltaTime; yield return null; }
            Debug.Log($"[Test] back on foot after {wait:0.0} s");
            Assert.AreEqual(PlayerState.OnFoot, p.State, "gets back up");
            var animator = p.GetComponentInChildren<Animator>();
            Vector3 head = animator.GetBoneTransform(HumanBodyBones.Head).position;
            Assert.Greater(head.y, 1.3f, "standing again");
        }

        [UnityTest]
        public IEnumerator City_Builds_WithAFreeSpawnPoint()
        {
            var result = CityBuilder.Build(1234);
            spawned.Add(result.root);
            UnityEngine.Physics.SyncTransforms();
            yield return null;
            var renderers = result.root.GetComponentsInChildren<MeshRenderer>();
            var colliders = result.root.GetComponentsInChildren<Collider>();
            Debug.Log($"[Test] city: {renderers.Length} renderers, {colliders.Length} colliders");
            Assert.Greater(renderers.Length, 30);
            Assert.Greater(colliders.Length, 100);
            Assert.Less(renderers.Length, 1500, "too many draw calls for mobile");
            Assert.IsTrue(UnityEngine.Physics.Raycast(result.scooterSpawn + Vector3.up * 2f, Vector3.down, out var hit, 5f));
            Assert.AreEqual(CityBuilder.CurbHeight, hit.point.y, 0.02f, "scooter spawns on the sidewalk");
            Vector3 p = result.playerSpawn;
            Assert.IsFalse(UnityEngine.Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.5f, 0.3f), "player spawn must be free");
            Vector3 sc = result.scooterSpawn;
            Assert.IsFalse(UnityEngine.Physics.CheckBox(sc + new Vector3(0f, 0.7f, 0f), new Vector3(0.3f, 0.5f, 0.6f)), "scooter spawn must be free");

            long vertices = 0;
            foreach (var mf in result.root.GetComponentsInChildren<MeshFilter>()) vertices += mf.sharedMesh.vertexCount;
            Debug.Log($"[Test] city vertices: {vertices}");
            Assert.Less(vertices, 2_500_000, "vertex budget for mid-range phones");
        }

        [UnityTest]
        public IEnumerator City_Shops_AreReachableFromTheStreet()
        {
            var result = CityBuilder.Build(1234);
            spawned.Add(result.root);
            UnityEngine.Physics.SyncTransforms();
            yield return null;
            string[] expected = { "showroom", "atelier", "clothes", "pets", "cafe", "recharge", "depot" };
            foreach (var id in expected)
            {
                var lm = result.landmarks.Find(l => l.id == id);
                Assert.IsNotNull(lm.id, "missing landmark " + id);
                // stand 4 m in front of the entrance: ground under, nothing in the way
                Vector3 p = lm.position + lm.front * 4f;
                Assert.IsTrue(UnityEngine.Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var hit, 6f), id + ": no ground");
                Assert.Less(hit.point.y, 0.3f, id + ": blocked by something tall");
                Vector3 g = hit.point;
                Assert.IsFalse(UnityEngine.Physics.CheckCapsule(g + Vector3.up * 0.4f, g + Vector3.up * 1.6f, 0.3f), id + ": approach must be free");
            }
            Assert.IsNotNull(result.landmarks.Find(l => l.id == "park").id);
            Assert.IsNotNull(result.landmarks.Find(l => l.id == "woods").id);
        }
    }
}
