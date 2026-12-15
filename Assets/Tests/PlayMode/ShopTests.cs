using System.Collections;
using System.Collections.Generic;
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
    /// The walk-in shops: the door closes the shop and opens for the customer, the way from
    /// the street through the door to the counter is free, someone stands behind each
    /// counter, and the scooters on display are really there.
    /// </summary>
    public class ShopTests
    {
        readonly List<GameObject> spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
        }

        static readonly string[] WalkIn = { "showroom", "atelier", "custom", "clothes", "depot", "pets" };

        [UnityTest]
        public IEnumerator EveryShop_CanBeWalkedInto_FromTheStreetToTheCounter()
        {
            var city = CityBuilder.Build(1234);
            spawned.Add(city.root);
            var director = ShopDirector.Create(city.shops, null);
            spawned.Add(director.gameObject);
            director.ActivateAll();
            director.SetDoors(0f);
            Physics.SyncTransforms();
            yield return null;

            Assert.IsNotNull(city.shops);
            foreach (var id in WalkIn)
            {
                var L = city.shops.Find(s => s.id == id);
                Assert.IsNotNull(L, "missing walk-in shop " + id);
                Vector3 outside = L.door + L.Front * 3f;
                Vector3 inside = L.door - L.Front * 1.5f;
                Vector3 counter = L.counter.position;
                Assert.IsTrue(L.Contains(inside), id + ": the doorway leads inside");
                Assert.IsTrue(L.Contains(counter), id + ": the counter is inside");

                // closed: the glass doors stop the customer
                Assert.IsTrue(Blocked(outside, inside), id + ": a closed door must block the way");
            }

            director.SetDoors(1f);
            Physics.SyncTransforms();
            yield return null;
            foreach (var id in WalkIn)
            {
                var L = city.shops.Find(s => s.id == id);
                Vector3 outside = L.door + L.Front * 3f;
                Vector3 inside = L.door - L.Front * 1.5f;
                Assert.IsFalse(Blocked(outside, inside, out string what), id + ": the doorway is blocked by " + what);
                Assert.IsFalse(Blocked(inside, L.counter.position, out what), id + ": the way to the counter is blocked by " + what);

                // the counter answers with the shop's action
                var near = Interactable.Nearest(L.counter.position, out _);
                Assert.IsNotNull(near, id + ": nothing to talk to at the counter");
                Assert.AreEqual(L.counterLabel, near.label);
                Debug.Log($"[Test] {id}: door {L.door}, counter {L.counter.position}, '{near.label}'");
            }
        }

        [UnityTest]
        public IEnumerator Shops_HaveStaff_AndScootersOnDisplay()
        {
            var city = CityBuilder.Build(1234);
            spawned.Add(city.root);
            var director = ShopDirector.Create(city.shops, null);
            spawned.Add(director.gameObject);
            director.ActivateAll();
            yield return null;
            yield return null;

            foreach (var shop in director.Shops)
            {
                Assert.IsNotNull(shop.staff, shop.layout.id + ": nobody behind the counter");
                var animator = shop.staff.GetComponent<Animator>();
                Vector3 head = animator.GetBoneTransform(HumanBodyBones.Head).position;
                Assert.Greater(head.y - shop.layout.center.y, 1.3f, shop.layout.id + ": the staff stand up");
                Assert.Greater(shop.lights.Count, 0, shop.layout.id + ": the shop is lit");
            }
            var showroom = director.Get("showroom");
            Assert.IsNotNull(showroom.onStage, "a scooter turns on the showroom stage");
            int displays = showroom.root.GetComponentsInChildren<ScooterController>(true).Length;
            Debug.Log($"[Test] showroom: {displays} scooters shown");
            Assert.GreaterOrEqual(displays, 13, "eight podiums, four on the wall and the turntable");

            // the shops are furnished for their trade, under a shop-height ceiling
            var minimum = new Dictionary<string, int> { { "atelier", 8 }, { "custom", 5 }, { "depot", 6 } };
            foreach (var shop in director.Shops)
            {
                string id = shop.layout.id;
                int n = shop.root.GetComponentsInChildren<ScooterController>(true).Length;
                int tags = 0;
                foreach (var t in shop.root.GetComponentsInChildren<Transform>(true)) if (t.name == "JobTag") tags++;
                Debug.Log($"[Test] {id}: {n} scooters, {tags} job tags, ceiling {shop.layout.ceiling:0.0} m");
                if (minimum.TryGetValue(id, out int min)) Assert.GreaterOrEqual(n, min, id + ": not enough scooters inside");
                Assert.That(shop.layout.ceiling, Is.InRange(3.5f, 6.5f), id + ": ceiling height");
                if (id == "atelier") Assert.AreEqual(5, tags, "atelier: three waiting and two ready scooters carry a tag");

                // displays stay where the shop put them: up on the repair stands and wall racks
                int raised = 0, hung = 0;
                foreach (var sc in shop.root.GetComponentsInChildren<ScooterController>(true))
                {
                    float y = sc.transform.position.y - shop.layout.center.y;
                    if (y > 0.3f) raised++;
                    if (y > 1.0f) hung++;
                }
                if (id == "atelier") Assert.AreEqual(3, raised, "atelier: three scooters up on the repair stands");
                if (id == "showroom") Assert.AreEqual(4, hung, "showroom: four scooters on the wall racks");
                if (id == "custom") Assert.AreEqual(2, hung, "custom lab: two builds on the wall racks");
            }

            // shop signs, posters and boards show their whole picture once (texture
            // coordinates 0..1), not the corner of it repeated by the metre
            int pictures = 0;
            foreach (var mf in city.root.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (r == null || r.sharedMaterial == null || mf.sharedMesh == null) continue;
                string n = r.sharedMaterial.name;
                if (!(n.StartsWith("sign_") || n.StartsWith("picture_") || n.StartsWith("poster_"))) continue;
                pictures++;
                foreach (var uv in mf.sharedMesh.uv)
                    Assert.IsTrue(uv.x >= -0.001f && uv.x <= 1.001f && uv.y >= -0.001f && uv.y <= 1.001f,
                        n + ": texture coordinates " + uv + " outside the picture");
            }
            Assert.Greater(pictures, 10, "shop signs and posters are drawn");
            director.ShowOnStage("showroom", "apex_dual");
            yield return null;
            Assert.AreEqual("apex_dual", showroom.stageId);
            Assert.AreEqual("apex_dual", showroom.onStage.spec.id);

            var lab = director.Get("custom");
            Assert.IsNotNull(lab.onStage, "the player's scooter is on the Custom Lab lift");
            Assert.AreEqual(PlayerProfile.Ensure().currentScooter, lab.stageId);
            foreach (var sc in showroom.root.GetComponentsInChildren<ScooterController>(true))
                Assert.IsFalse(sc.enabled, "display scooters do not drive");
        }

        static bool Blocked(Vector3 a, Vector3 b) => Blocked(a, b, out _);

        /// <summary>Moves a person-sized capsule from a to b (0.35 to 1.6 m above the floor).</summary>
        static bool Blocked(Vector3 a, Vector3 b, out string what)
        {
            what = "";
            Vector3 lo = Vector3.up * 0.45f, hi = Vector3.up * 1.6f;
            Vector3 d = b - a;
            d.y = 0f;
            float len = d.magnitude;
            if (len < 0.01f) return false;
            if (Physics.CapsuleCast(a + lo, a + hi, 0.28f, d / len, out var hit, len, ~0, QueryTriggerInteraction.Ignore))
            {
                what = hit.collider.name + " at " + hit.point;
                return true;
            }
            return false;
        }
    }
}
