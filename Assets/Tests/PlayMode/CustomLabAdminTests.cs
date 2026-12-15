using System.Collections;
using System.Collections.Generic;
using ElectricRide.CameraSystem;
using ElectricRide.City;
using ElectricRide.Core;
using ElectricRide.Scooter;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ElectricRide.Tests
{
    /// <summary>
    /// Custom Lab parts on the real models (rim designs, mirrors, windscreen, phone mount,
    /// top case, wing), the performance parts in the ride, the white turntable turned by hand,
    /// and the administrator's competition scooter on the road.
    /// </summary>
    public class CustomLabAdminTests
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
            ground.transform.localScale = new Vector3(60f, 1f, 4000f);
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
            AdminPowers.ClearAll();
            OwnerAccess.Lock();
            OwnerAccess.UseRealVault();
            ThirdPersonCamera.EndShowcase();
        }

        ScooterController Spawn(string id, float x, float z = -1900f)
        {
            var spec = ScooterCatalog.Get(id);
            Assert.IsNotNull(spec, id);
            var s = ScooterFactory.Create(spec, new Vector3(x, 0.02f, z), Quaternion.identity, false, false);
            spawned.Add(s.gameObject);
            Physics.SyncTransforms();
            s.manualStepping = true;
            s.Body.interpolation = RigidbodyInterpolation.None;
            s.SetRider(true);
            for (int i = 0; i < 40; i++) { s.input = new ScooterInput(); s.Step(Dt); Physics.Simulate(Dt); }
            return s;
        }

        static void Drive(ScooterController s, float seconds, System.Func<float, ScooterInput> input, System.Action<float> each = null)
        {
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                float t = i * Dt;
                s.input = input(t);
                s.Step(Dt);
                Physics.Simulate(Dt);
                each?.Invoke(t);
            }
        }

        /// <summary>Both scooters step together (Physics.Simulate moves every body at once).</summary>
        static void DriveBoth(ScooterController a, ScooterController b, float seconds, System.Func<float, ScooterInput> input, System.Action<float> each = null)
        {
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                float t = i * Dt;
                a.input = input(t);
                b.input = input(t);
                a.Step(Dt);
                b.Step(Dt);
                Physics.Simulate(Dt);
                each?.Invoke(t);
            }
        }

        static int Shown(ScooterController s, ScooterParts.Slot slot) => s.GetComponent<ScooterPartSlots>().Shown(slot);

        [UnityTest]
        public IEnumerator Parts_AppearOnTheModel_AndSwapWithoutRebuilding()
        {
            yield return null;
            var look = ScooterCustomization.Factory("storm_gt");
            look.rimDesign = 3;
            look.mirrors = 1;
            look.windscreen = 2;
            look.phoneMount = 1;
            look.rear = 1;
            var s = ScooterFactory.CreateDisplay(ScooterCatalog.Get("storm_gt"), new Vector3(0f, 0f, 5f), Quaternion.identity, look, true);
            spawned.Add(s.gameObject);
            var slots = s.GetComponent<ScooterPartSlots>();
            Assert.IsNotNull(slots, "the variants are built");
            Assert.AreEqual(3, Shown(s, ScooterParts.Slot.Rims));
            Assert.AreEqual(1, Shown(s, ScooterParts.Slot.Mirrors));
            Assert.AreEqual(2, Shown(s, ScooterParts.Slot.Screen));
            Assert.AreEqual(1, Shown(s, ScooterParts.Slot.Phone));
            Assert.AreEqual(1, Shown(s, ScooterParts.Slot.Rear));
            // exactly one rim design per wheel is on screen
            int activeSpokes = 0;
            foreach (var e in slots.entries)
                if (e.slot == ScooterParts.Slot.Rims && e.node.activeInHierarchy) activeSpokes++;
            Assert.AreEqual(2, activeSpokes);
            // the top case sits above the rear wheel, the windscreen in front of the bar
            Transform top = null, screen = null;
            foreach (var e in slots.entries)
            {
                if (e.slot == ScooterParts.Slot.Rear && e.index == 1) top = e.node.transform;
                if (e.slot == ScooterParts.Slot.Screen && e.index == 2) screen = e.node.transform;
            }
            var topBounds = Bounds(top);
            var screenBounds = Bounds(screen);
            Debug.Log($"[Test] top case {topBounds.center} size {topBounds.size}, windscreen {screenBounds.center} size {screenBounds.size}");
            Assert.Less(topBounds.center.z - s.transform.position.z, -0.3f, "the top case is at the back");
            Assert.Greater(topBounds.min.y - s.transform.position.y, s.spec.wheelRadius * 2f, "above the rear wheel");
            Assert.Greater(screenBounds.max.y - s.transform.position.y, s.spec.handlebarHeight, "the windscreen rises above the bar");

            // the garage swaps parts on the same object (a rider could stay on board)
            ScooterLook.Override = ScooterCustomization.Factory("storm_gt");
            try { ScooterModelBuilder.ApplyLook(s); }
            finally { ScooterLook.Override = null; }
            Assert.AreEqual(0, Shown(s, ScooterParts.Slot.Rims));
            Assert.AreEqual(0, Shown(s, ScooterParts.Slot.Mirrors));
            Assert.AreEqual(0, Shown(s, ScooterParts.Slot.Rear));
            Assert.IsTrue(s.GetComponent<ScooterPartSlots>() == slots, "same model");
        }

        static Bounds Bounds(Transform t)
        {
            var b = new Bounds(t.position, Vector3.zero);
            bool first = true;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        [UnityTest]
        public IEnumerator CompetitionModel_KeepsItsVisor_InsteadOfAWindscreen()
        {
            yield return null;
            var look = ScooterCustomization.Factory(ScooterCatalog.AdminId);
            look.windscreen = 2;
            var s = ScooterFactory.CreateDisplay(ScooterCatalog.Get(ScooterCatalog.AdminId), new Vector3(3f, 0f, 5f), Quaternion.identity, look, true);
            spawned.Add(s.gameObject);
            Assert.AreEqual(0, Shown(s, ScooterParts.Slot.Screen), "no windscreen on the fairing");
            Assert.IsFalse(ScooterParts.Available(s.spec, ScooterParts.Slot.Screen, 1));
            bool gold = false;
            foreach (var r in s.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.name == "scd_gold") gold = true;
            Assert.IsTrue(gold, "gold rims from the factory");
        }

        [UnityTest]
        public IEnumerator PerformanceParts_ChangeTheRide()
        {
            yield return null;
            var stock = Spawn("storm_gt", -10f);
            var tuned = Spawn("storm_gt", 10f);
            tuned.ApplyUpgrades(1.25f, 1.8f, 1.45f, 1.16f);
            Assert.AreEqual(stock.spec.batteryWh * 1.8f, tuned.CapacityWh, 0.5f);
            Assert.AreEqual(100f, tuned.BatteryPercent, 0.1f, "the bigger pack starts full");

            float tStock = -1f, tTuned = -1f, minUp = 1f;
            DriveBoth(stock, tuned, 12f, t => new ScooterInput { throttle = 1f }, t =>
            {
                if (tStock < 0f && stock.SpeedKmh >= 45f) tStock = t;
                if (tTuned < 0f && tuned.SpeedKmh >= 45f) tTuned = t;
                minUp = Mathf.Min(minUp, Vector3.Dot(tuned.transform.up, Vector3.up));
            });
            Debug.Log($"[Test] 0-45 km/h: stock {tStock:0.00} s, stage 3 {tTuned:0.00} s; tops {stock.SpeedKmh:0.0} / {tuned.SpeedKmh:0.0} km/h, min up {minUp:0.00}");
            Assert.Greater(tStock, 0f);
            Assert.Greater(tTuned, 0f);
            Assert.Less(tTuned, tStock - 0.1f, "the stage 3 motor pulls harder");
            Assert.LessOrEqual(tuned.SpeedKmh, tuned.spec.topSpeedKmh * 1.03f, "the top speed stays the model's");
            Assert.Greater(minUp, 0.8f, "still stable");

            // braking from the same speed: the big brakes stop sooner
            float zs = stock.transform.position.z, zt = tuned.transform.position.z;
            float vs = stock.SpeedKmh, vt = tuned.SpeedKmh;
            DriveBoth(stock, tuned, 8f, t => new ScooterInput { brake = 1f });
            float ds = stock.transform.position.z - zs, dtn = tuned.transform.position.z - zt;
            Debug.Log($"[Test] braking from {vs:0.0}/{vt:0.0} km/h: stock {ds:0.0} m, upgraded {dtn:0.0} m");
            Assert.Less(stock.SpeedKmh, 2f);
            Assert.Less(tuned.SpeedKmh, 2f);
            Assert.Less(dtn, ds, "the upgraded brakes stop sooner");
        }

        [UnityTest]
        public IEnumerator Admin_InfiniteBattery_OnlyWithTheOwnerAccess()
        {
            yield return null;
            var s = Spawn("storm_gt", 0f);
            AdminPowers.InfiniteBattery = true;
            Drive(s, 20f, t => new ScooterInput { throttle = 1f });
            Assert.Less(s.BatteryPercent, 99.5f, "without the access the battery runs down");

            OwnerAccess.UseTestVault("000102030405060708090a0b0c0d0e0f", "ee256cb1b83f073c9ec14c4ecc9e787d290e95ab11374192c8278a9bdfed880b", 1000);
            Assert.AreEqual(OwnerAccess.Result.Unlocked, OwnerAccess.TryUnlock("test-code 42"));
            Drive(s, 10f, t => new ScooterInput { throttle = 1f });
            Debug.Log($"[Test] battery with the admin switch: {s.BatteryPercent:0.0} %");
            Assert.AreEqual(100f, s.BatteryPercent, 0.01f);
        }

        [UnityTest]
        public IEnumerator SovereignGP_Reaches180_StaysStable_AndStops()
        {
            yield return null;
            var s = Spawn(ScooterCatalog.AdminId, 0f, -1950f);
            float max = 0f, minUp = 1f, t100 = -1f;
            Drive(s, 40f, t => new ScooterInput { throttle = 1f }, t =>
            {
                max = Mathf.Max(max, s.SpeedKmh);
                if (t100 < 0f && s.SpeedKmh >= 100f) t100 = t;
                minUp = Mathf.Min(minUp, Vector3.Dot(s.transform.up, Vector3.up));
            });
            // a lane change at full speed
            Drive(s, 3f, t => new ScooterInput { throttle = 1f, steer = t < 1f ? 0.35f : t < 2f ? -0.35f : 0f }, t =>
                minUp = Mathf.Min(minUp, Vector3.Dot(s.transform.up, Vector3.up)));
            float z0 = s.transform.position.z, v0 = s.SpeedKmh;
            Drive(s, 12f, t => new ScooterInput { brake = 1f }, t => minUp = Mathf.Min(minUp, Vector3.Dot(s.transform.up, Vector3.up)));
            float stop = s.transform.position.z - z0;
            Debug.Log($"[Test] Sovereign GP: max {max:0.0} km/h, 0-100 in {t100:0.00} s, braking from {v0:0.0} km/h in {stop:0.0} m, min up {minUp:0.00}");
            Assert.That(max, Is.InRange(170f, 185f));
            Assert.That(t100, Is.InRange(1.5f, 7f), "fast but not a rocket");
            Assert.Greater(minUp, 0.75f, "never falls");
            Assert.Less(s.SpeedKmh, 2f, "it stops");
            Assert.Less(stop, 220f);
        }

        [UnityTest]
        public IEnumerator Turntables_AreWhite_AndTurnByHand()
        {
            var city = CityBuilder.Build(1234);
            spawned.Add(city.root);
            var director = ShopDirector.Create(city.shops, null);
            spawned.Add(director.gameObject);
            director.ActivateAll();
            yield return null;
            foreach (var id in new[] { "showroom", "custom" })
            {
                var shop = director.Get(id);
                var disc = shop.stage.Find("Disc");
                Assert.IsNotNull(disc, id + ": a turntable disc");
                var c = disc.GetComponent<MeshRenderer>().sharedMaterial.color;
                Assert.Greater(c.grayscale, 0.85f, id + ": white turntable");
                Assert.IsNotNull(shop.onStage, id + ": a scooter on it");
                Assert.Greater(shop.onStage.transform.position.y, shop.stage.position.y + ShopDirector.DiscHeight - 0.01f, id + ": standing on the disc");
            }
            Assert.IsTrue(director.StageView("custom", out var cam, out var target));
            ThirdPersonCamera.Showcase(cam, target, 46f);
            director.SetStageYaw("custom", 40f);
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(40f, director.StageYaw("custom"), 0.01f, "stays where the finger left it");
            float before = director.Get("custom").onStage.transform.eulerAngles.y;
            director.SetStageYaw("custom", 130f);
            yield return null;
            Assert.AreEqual(130f, director.StageYaw("custom"), 0.01f);
            float after = director.Get("custom").onStage.transform.eulerAngles.y;
            Assert.AreEqual(90f, Mathf.DeltaAngle(before, after), 0.5f, "the scooter turns with the disc");
        }
    }
}
