using System.Collections;
using System.Collections.Generic;
using ElectricRide.Core;
using ElectricRide.Pets;
using ElectricRide.Player;
using ElectricRide.Scooter;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ElectricRide.Tests
{
    /// <summary>
    /// The pets: every species is built from its model with all its moving parts, walks
    /// with real leg movements, follows the player, and rides in the basket on the scooter.
    /// </summary>
    public class PetTests
    {
        readonly List<GameObject> spawned = new List<GameObject>();
        List<OwnedPet> savedPets;
        int savedCompanion;

        [SetUp]
        public void SetUp()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.localScale = new Vector3(120f, 1f, 120f);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            spawned.Add(ground);
            var profile = PlayerProfile.Ensure();
            savedPets = new List<OwnedPet>(profile.pets);
            savedCompanion = profile.companion;
        }

        [TearDown]
        public void TearDown()
        {
            var profile = PlayerProfile.Ensure();
            profile.pets = savedPets;
            profile.companion = savedCompanion;
            if (PetCompanion.Current != null) Object.Destroy(PetCompanion.Current.gameObject);
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
        }

        [UnityTest]
        public IEnumerator EverySpecies_IsBuilt_WithItsMovingParts_AndWalks()
        {
            foreach (var sp in PetCatalog.All)
            {
                var rig = PetModel.Build(null, sp, sp.coats[0], 0, null);
                spawned.Add(rig.gameObject);
                Assert.IsNotNull(rig.head, sp.id + ": head");
                Assert.IsNotNull(rig.tail, sp.id + ": tail");
                Assert.IsNotNull(rig.legFL, sp.id + ": legs");
                Assert.Greater(rig.renderers.Count, 7, sp.id + ": the model file was not found (stand-in used)");
                var bounds = new Bounds(rig.transform.position, Vector3.zero);
                foreach (var r in rig.renderers) bounds.Encapsulate(r.bounds);
                Debug.Log($"[Test] {sp.id}: {bounds.size.x:0.00} x {bounds.size.y:0.00} x {bounds.size.z:0.00} m");
                Assert.Greater(bounds.size.y, 0.2f);
                Assert.Less(bounds.size.y, 0.9f);
                Assert.Less(bounds.min.y, 0.05f, sp.id + ": stands on the ground");

                var anim = rig.gameObject.AddComponent<PetAnimator>();
                anim.speed = sp.walkSpeed;
                yield return null;
                Quaternion a = rig.legFL.localRotation;
                // batch-mode frames are very short: wait real time, not a frame count
                yield return new WaitForSeconds(0.4f);
                Assert.Greater(Quaternion.Angle(a, rig.legFL.localRotation), 0.5f, sp.id + ": the legs move when walking");
            }
        }

        [UnityTest]
        public IEnumerator Companion_FollowsThePlayer_AndRidesInTheBasket()
        {
            var profile = PlayerProfile.Ensure();
            profile.pets = new List<OwnedPet> { new OwnedPet { species = "dog", coat = "golden", name = "Rocky", collar = 1 } };
            profile.companion = 0;
            var player = PlayerController.Create(new Vector3(0f, 0.05f, 0f), Quaternion.identity, Outfit.Default);
            spawned.Add(player.gameObject);
            var pet = PetCompanion.Refresh(player);
            Assert.IsNotNull(pet, "the companion appears");
            yield return null;

            // the player walks off: the dog catches up
            player.transform.position = new Vector3(0f, 0.05f, 8f);
            UnityEngine.Physics.SyncTransforms();
            float t = 0f;
            while (t < 4f) { t += Time.deltaTime; yield return null; }
            float dist = Vector3.Distance(pet.transform.position, player.transform.position);
            Debug.Log($"[Test] dog {dist:0.00} m from the player after 4 s");
            Assert.Less(dist, 2.6f, "the dog follows");

            // the player rides: the dog is in the basket on the scooter
            Vector3 pp = player.transform.position;
            var scooter = ScooterFactory.Create(ScooterCatalog.Starter, new Vector3(pp.x - 0.8f, 0f, pp.z + 1.4f), Quaternion.identity, true, false);
            spawned.Add(scooter.gameObject);
            yield return null;
            yield return null;
            Assert.AreSame(scooter, player.NearbyScooter, "scooter within reach");
            InputHub.RequestInteract();
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(PlayerState.Riding, player.State);
            Assert.IsNotNull(pet.transform.parent, "the dog sits in the basket");
            Assert.AreEqual("PetBasket", pet.transform.parent.name);
            Assert.IsTrue(pet.transform.IsChildOf(scooter.transform), "the basket is on the scooter");
        }
    }
}
