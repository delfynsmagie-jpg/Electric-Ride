using System.Collections;
using System.Collections.Generic;
using ElectricRide.Core;
using ElectricRide.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ElectricRide.Tests
{
    /// <summary>
    /// On foot: the joystick walks and runs, the action button sprints on an energy bar that
    /// empties and refills, a tap jumps (the body leaves the ground and the jump animation
    /// plays); the character can be a man or a woman with the chosen hair style.
    /// </summary>
    public class OnFootTests
    {
        readonly List<GameObject> spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            InputHub.ResetAll();
        }

        void Ground()
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.transform.position = new Vector3(0f, -0.5f, 60f);
            g.transform.localScale = new Vector3(40f, 1f, 240f);
            spawned.Add(g);
            Physics.SyncTransforms();
        }

        PlayerController Spawn(Outfit outfit, float z = -50f)
        {
            var p = PlayerController.Create(new Vector3(0f, 0.05f, z), Quaternion.identity, outfit);
            spawned.Add(p.gameObject);
            return p;
        }

        [UnityTest]
        public IEnumerator Sprint_IsFaster_EmptiesTheEnergy_ThenRefills()
        {
            Ground();
            var p = Spawn(Outfit.Default);
            yield return null;
            InputHub.Move = new Vector2(0f, 1f);
            yield return new WaitForSeconds(1.2f);
            float run = p.HorizontalSpeed;
            Assert.Greater(run, 4.5f, "the stick pushed all the way runs");
            Assert.IsFalse(p.Sprinting);

            InputHub.Sprint = true;
            yield return new WaitForSeconds(1.2f);
            float sprint = p.HorizontalSpeed;
            Assert.IsTrue(p.Sprinting);
            Assert.Greater(sprint, run + 1.8f, "the sprint is clearly faster than the run");
            Assert.Less(p.Stamina, 0.95f, "sprinting costs energy");

            // keep sprinting until the bar is empty: back to running, no more sprint
            float t = 0f;
            while (!p.Exhausted && t < 10f) { t += Time.deltaTime; yield return null; }
            Assert.IsTrue(p.Exhausted, "the energy runs out");
            Debug.Log($"[Test] on foot: run {run:0.0} m/s, sprint {sprint:0.0} m/s, energy empty after {1.2f + t:0.0} s of sprint");
            Assert.That(1.2f + t, Is.InRange(4.5f, 7.5f), "about six seconds of sprint on a full bar");
            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(p.Sprinting, "no sprint on an empty bar");
            Assert.Less(p.HorizontalSpeed, run + 0.5f);

            // stop: the bar refills little by little
            InputHub.Sprint = false;
            InputHub.Move = Vector2.zero;
            float before = p.Stamina;
            yield return new WaitForSeconds(2.5f);
            Debug.Log($"[Test] energy {before:0.00} -> {p.Stamina:0.00} after 2.5 s of rest");
            Assert.Greater(p.Stamina, before + 0.15f, "the energy comes back at rest");
            Assert.Less(p.Stamina, 0.8f, "but slowly");
        }

        [UnityTest]
        public IEnumerator Tap_Jumps_AndTheJumpAnimationPlays()
        {
            Ground();
            var p = Spawn(Outfit.Default);
            for (int i = 0; i < 20; i++) yield return null;
            float ground = p.transform.position.y;
            var animator = p.GetComponentInChildren<Animator>();
            InputHub.RequestJump();
            float top = ground, t = 0f;
            bool airborne = false, jumpState = false;
            while (t < 1.4f)
            {
                t += Time.deltaTime;
                top = Mathf.Max(top, p.transform.position.y);
                airborne |= p.Airborne;
                if (animator != null && animator.GetCurrentAnimatorStateInfo(0).IsName("Jump")) jumpState = true;
                yield return null;
            }
            Debug.Log($"[Test] jump: {top - ground:0.00} m high, jump animation {(jumpState ? "played" : "missing")}");
            Assert.IsTrue(airborne);
            Assert.That(top - ground, Is.InRange(0.3f, 0.7f), "jump height");
            Assert.IsTrue(jumpState, "the Jump state of the animator plays in the air");
            Assert.IsFalse(p.Airborne, "landed");
            Assert.Less(p.transform.position.y - ground, 0.05f);
        }

        [UnityTest]
        public IEnumerator Woman_IsHerOwnBody_WithTheChosenHair_AndSwitchesBack()
        {
            Ground();
            var woman = new Outfit { female = true, hairStyle = 3, skin = CharacterLooks.Skin(4), hair = CharacterLooks.Hair(3) };
            var p = Spawn(woman, 0f);
            for (int i = 0; i < 30; i++) yield return null;
            var rider = p.GetComponentInChildren<RiderAnimator>();
            Assert.IsNotNull(rider);
            Assert.IsTrue(rider.female, "the woman's model is loaded");
            var animator = rider.GetComponent<Animator>();
            Assert.IsTrue(animator.avatar != null && animator.avatar.isHuman && animator.avatar.isValid);
            float head = animator.GetBoneTransform(HumanBodyBones.Head).position.y - p.transform.position.y;
            var shown = new List<string>();
            foreach (var r in rider.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.gameObject.name.StartsWith("Hair") && r.enabled) shown.Add(r.gameObject.name);
            Debug.Log($"[Test] woman: head joint {head:0.00} m, hair meshes shown: {string.Join(", ", shown)}");
            Assert.That(head, Is.InRange(1.4f, 1.62f));
            Assert.Contains("HairTail", shown, "ponytail style");
            Assert.IsFalse(shown.Contains("HairLong"), "only the chosen style");

            // back to the man's body
            p.ApplyOutfit(Outfit.Default);
            for (int i = 0; i < 5; i++) yield return null;
            var man = p.GetComponentInChildren<RiderAnimator>();
            Assert.IsNotNull(man);
            Assert.IsFalse(man.female);
            Assert.AreEqual(1, p.GetComponentsInChildren<RiderAnimator>(true).Length, "one body at a time");
            float manHead = man.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head).position.y - p.transform.position.y;
            Debug.Log($"[Test] man: head joint {manHead:0.00} m");
            Assert.Greater(manHead, head + 0.04f, "the man is taller");
        }
    }
}
