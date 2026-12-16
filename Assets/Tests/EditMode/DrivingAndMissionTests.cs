using System.Collections.Generic;
using ElectricRide.City;
using ElectricRide.Core;
using ElectricRide.Missions;
using ElectricRide.Player;
using ElectricRide.Scooter;
using NUnit.Framework;
using UnityEngine;

namespace ElectricRide.Tests
{
    /// <summary>
    /// Touch steering (the stick gives the direction to ride towards, seen from the camera),
    /// fall damage and repair prices, and the delivery jobs generated from the city.
    /// </summary>
    public class DrivingAndMissionTests
    {
        // ------------------------------------------------------------------ camera-relative steering

        [Test]
        public void Stick_Up_RidesStraight_AtFullThrottle()
        {
            var i = PlayerController.SteerTowards(new Vector2(0f, 1f), 0f, 0f, 3f, false, false);
            Assert.AreEqual(0f, i.steer, 1e-4f);
            Assert.Greater(i.throttle, 0.99f);
            Assert.AreEqual(0f, i.brake);
        }

        [Test]
        public void Stick_SlightlyOffUp_StillHoldsTheScooterHeading_WhileTheCameraLags()
        {
            // camera 20 degrees to the left of the scooter, stick 8 degrees right of up: no weaving
            var i = PlayerController.SteerTowards(new Vector2(Mathf.Sin(8f * Mathf.Deg2Rad), Mathf.Cos(8f * Mathf.Deg2Rad)), -20f, 0f, 5f, false, false);
            Assert.AreEqual(0f, i.steer, 1e-4f);
        }

        [Test]
        public void Stick_Right_TurnsRight_AndLeft_TurnsLeft()
        {
            var right = PlayerController.SteerTowards(new Vector2(1f, 0f), 0f, 0f, 5f, false, false);
            var left = PlayerController.SteerTowards(new Vector2(-1f, 0f), 0f, 0f, 5f, false, false);
            Assert.AreEqual(1f, right.steer, 1e-4f);
            Assert.AreEqual(-1f, left.steer, 1e-4f);
            Assert.Greater(right.throttle, 0f, "keeps moving through the turn");
            Assert.Less(right.throttle, 1f, "eases off in a sharp turn");
        }

        [Test]
        public void Steering_FollowsTheCamera_NotTheScreen()
        {
            // camera and scooter both face east (90); stick 20 degrees right of up = heading 110
            // (full lock from 26 degrees of error: the scooter turns quickly)
            var i = PlayerController.SteerTowards(new Vector2(Mathf.Sin(20f * Mathf.Deg2Rad), Mathf.Cos(20f * Mathf.Deg2Rad)), 90f, 90f, 5f, false, false);
            Assert.AreEqual(20f / 26f, i.steer, 1e-3f);
        }

        [Test]
        public void Stick_Back_Brakes_ThenReversesOnceStopped()
        {
            var moving = PlayerController.SteerTowards(new Vector2(0f, -1f), 0f, 0f, 5f, false, false);
            Assert.Greater(moving.brake, 0.99f);
            Assert.AreEqual(0f, moving.throttle);
            Assert.IsFalse(moving.reverse);
            var stopped = PlayerController.SteerTowards(new Vector2(0f, -1f), 0f, 0f, 0.1f, false, false);
            Assert.IsTrue(stopped.reverse);
        }

        [Test]
        public void DeadZone_And_BrakeButton_GiveNoThrottle()
        {
            var tiny = PlayerController.SteerTowards(new Vector2(0.1f, 0.08f), 0f, 0f, 2f, false, false);
            Assert.AreEqual(0f, tiny.throttle);
            Assert.AreEqual(0f, tiny.steer);
            var braking = PlayerController.SteerTowards(new Vector2(0f, 1f), 0f, 0f, 5f, true, false);
            Assert.AreEqual(0f, braking.throttle);
            Assert.AreEqual(1f, braking.brake);
        }

        // ------------------------------------------------------------------ damage and repair

        [Test]
        public void Damage_GrowsWithTheImpact_AndStaysBounded()
        {
            float light = ScooterController.DamageFor(6.5f);
            float hard = ScooterController.DamageFor(14f);
            Assert.Greater(hard, light);
            Assert.GreaterOrEqual(light, 0.04f);
            Assert.LessOrEqual(ScooterController.DamageFor(100f), 0.45f, "one fall never wrecks a scooter outright");
        }

        [Test]
        public void RepairCost_IsFree_WhenNew_AndGrowsWithDamage_AndThePrice()
        {
            var starter = ScooterCatalog.Get("volt_s1");
            var fast = ScooterCatalog.Get("titan_x");
            Assert.AreEqual(0, PlayerProfile.RepairCost(starter, 1f));
            int small = PlayerProfile.RepairCost(starter, 0.9f), big = PlayerProfile.RepairCost(starter, 0.4f);
            Assert.Greater(big, small);
            Assert.Greater(PlayerProfile.RepairCost(fast, 0.4f), big);
            Assert.AreEqual(0, small % 5, "prices are rounded to 5");
        }

        [Test]
        public void Condition_IsSavedPerScooter()
        {
            var p = new PlayerProfile();
            Assert.AreEqual(1f, p.GetCondition("volt_s1"));
            p.SetCondition("volt_s1", 0.62f);
            p.SetCondition("pulse_10", 0.3f);
            p.SetCondition("volt_s1", 0.7f);
            Assert.AreEqual(0.7f, p.GetCondition("volt_s1"), 1e-5f);
            Assert.AreEqual(0.3f, p.GetCondition("pulse_10"), 1e-5f);
        }

        // ------------------------------------------------------------------ delivery jobs

        static CityBuilder.Result FakeCity()
        {
            var r = new CityBuilder.Result
            {
                landmarks = new List<CityBuilder.Landmark>
                {
                    new CityBuilder.Landmark { id = "depot", name = "Dépôt", position = new Vector3(0f, 0f, -150f) },
                    new CityBuilder.Landmark { id = "cafe", name = "Café", position = new Vector3(80f, 0f, 0f) }
                },
                addresses = new List<CityBuilder.Landmark>()
            };
            for (int i = 0; i < 24; i++)
                r.addresses.Add(new CityBuilder.Landmark { id = "addr_" + i, name = (i + 1) + " rue Test", position = new Vector3((i % 6) * 45f - 110f, 0f, (i / 6) * 70f - 100f) });
            return r;
        }

        [Test]
        public void Board_OffersEveryKindOfJob_WithSensibleRewards()
        {
            var board = MissionBoard.Create(FakeCity(), null, 5);
            try
            {
                Assert.AreEqual(4, board.Offers.Count);
                foreach (var m in board.Offers)
                {
                    Assert.IsTrue(m.stops[0].pickup, "a job starts with the pickup");
                    Assert.GreaterOrEqual(m.Deliveries, 1);
                    Assert.Greater(m.reward, 0);
                    Assert.Greater(m.xp, 0);
                    Assert.Greater(m.distance, 50f);
                    Assert.AreEqual(0, m.reward % 5);
                    switch (m.kind)
                    {
                        case Mission.Kind.Food:
                            Assert.AreEqual(new Vector3(80f, 0f, 0f), m.stops[0].position, "meals are picked up at the café");
                            Assert.Greater(m.timeLimit, 0f);
                            break;
                        case Mission.Kind.Express:
                            Assert.Greater(m.timeLimit, 0f);
                            // reachable at an average 6.5 m/s, with room for traffic lights
                            Assert.Greater(m.timeLimit, m.distance / 6.5f);
                            break;
                        case Mission.Kind.Multi:
                            Assert.GreaterOrEqual(m.Deliveries, 2);
                            break;
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
            }
        }

        [Test]
        public void LongerJobs_PayMore()
        {
            var board = MissionBoard.Create(FakeCity(), null, 9);
            try
            {
                var jobs = new List<Mission>();
                for (int i = 0; i < 40; i++) jobs.Add(board.Make(Mission.Kind.Parcel));
                jobs.Sort((a, b) => a.distance.CompareTo(b.distance));
                Assert.Greater(jobs[jobs.Count - 1].reward, jobs[0].reward);
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
            }
        }

        [Test]
        public void Accepting_SetsTheGps_OnThePickup_AndAbandoning_ClearsIt()
        {
            var board = MissionBoard.Create(FakeCity(), null, 3);
            try
            {
                var m = board.Offers[0];
                board.Accept(m);
                Assert.AreSame(m, board.Active);
                Assert.IsTrue(Waypoint.Active);
                Assert.AreEqual(m.stops[0].position, Waypoint.Position);
                board.Abandon();
                Assert.IsNull(board.Active);
                Assert.IsFalse(Waypoint.Active);
                Assert.AreEqual(4, board.Offers.Count, "new jobs appear on the board");
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
            }
        }
    }
}
