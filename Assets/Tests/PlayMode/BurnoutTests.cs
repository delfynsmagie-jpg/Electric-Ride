using System.Collections;
using System.Collections.Generic;
using ElectricRide.Core;
using ElectricRide.Scooter;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ElectricRide.Tests
{
    /// <summary>
    /// The burn: a powerful scooter spins its rear tyre for an instant at a full-throttle
    /// start and then pulls away, or on the spot while the brake is held; a small 25 km/h
    /// scooter never does. The physics is stepped by hand like the other driving tests.
    /// </summary>
    public class BurnoutTests
    {
        const float Dt = 0.02f;
        readonly List<GameObject> spawned = new List<GameObject>();
        SimulationMode previousMode;

        [SetUp]
        public void SetUp()
        {
            previousMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(60f, 1f, 600f);
            spawned.Add(ground);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            Physics.simulationMode = previousMode;
            InputHub.ResetAll();
        }

        ScooterController Spawn(string id, float x)
        {
            var spec = ScooterCatalog.Get(id);
            Assert.IsNotNull(spec, id);
            var s = ScooterFactory.Create(spec, new Vector3(x, 0.02f, -250f), Quaternion.identity, false, false);
            spawned.Add(s.gameObject);
            Physics.SyncTransforms();
            s.manualStepping = true;
            s.Body.interpolation = RigidbodyInterpolation.None;
            s.SetRider(true);
            // settle on the suspension
            for (int i = 0; i < 40; i++) { s.input = new ScooterInput(); s.Step(Dt); Physics.Simulate(Dt); }
            return s;
        }

        static void Drive(ScooterController s, float seconds, ScooterInput input, System.Action each = null)
        {
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                s.input = input;
                s.Step(Dt);
                Physics.Simulate(Dt);
                each?.Invoke();
            }
        }

        [UnityTest]
        public IEnumerator HardStart_Burns_OnlyOnPowerfulScooters_ThenPullsAway()
        {
            var big = Spawn("storm_gt", -10f);
            var small = Spawn("volt_s1", 10f);
            yield return null;
            float burnBig = 0f, burnSmall = 0f, peak = 0f;
            var full = new ScooterInput { throttle = 1f };
            int steps = Mathf.RoundToInt(3f / Dt);
            for (int i = 0; i < steps; i++)
            {
                big.input = full;
                small.input = full;
                big.Step(Dt);
                small.Step(Dt);
                Physics.Simulate(Dt);
                if (big.Burnout) burnBig += Dt;
                if (small.Burnout) burnSmall += Dt;
                peak = Mathf.Max(peak, big.BurnoutIntensity);
            }
            Debug.Log($"[Test] burn at a hard start: storm_gt {burnBig:0.00} s (peak {peak:0.00}), then {big.SpeedKmh:0} km/h after 3 s; volt_s1 {burnSmall:0.00} s");
            Assert.That(burnBig, Is.InRange(0.3f, 1.3f), "a short wheelspin, not a long one");
            Assert.Greater(peak, 0.5f);
            Assert.AreEqual(0f, burnSmall, "the 25 km/h scooter has not the torque to burn");
            Assert.IsFalse(big.Burnout, "the tyre bites and the scooter pulls away");
            Assert.Greater(big.SpeedKmh, 25f, "it still accelerates hard");
        }

        [UnityTest]
        public IEnumerator BrakeHeld_AndThrottle_BurnsOnTheSpot()
        {
            var s = Spawn("titan_x", 0f);
            yield return null;
            Vector3 start = s.transform.position;
            float spin = 0f;
            Drive(s, 2f, new ScooterInput { throttle = 1f, brake = 1f }, () => spin = Mathf.Max(spin, s.Rear.angularSpeed));
            float moved = Vector3.Distance(start, s.transform.position);
            Debug.Log($"[Test] burn on the spot: moved {moved:0.00} m, rear wheel {spin:0} rad/s, intensity {s.BurnoutIntensity:0.00}");
            Assert.IsTrue(s.Burnout);
            Assert.Greater(s.BurnoutIntensity, 0.8f);
            Assert.Less(moved, 0.4f, "the front brake holds the scooter");
            Assert.Greater(spin, 60f, "the rear tyre spins fast");
            Assert.Less(Mathf.Abs(s.RollDegrees), 15f, "and it stays upright");

            // releasing the brake: off it goes
            Drive(s, 2f, new ScooterInput { throttle = 1f });
            Assert.Greater(s.SpeedKmh, 20f);
            Drive(s, 1.5f, new ScooterInput());
            Assert.IsFalse(s.Burnout);
        }
    }
}
