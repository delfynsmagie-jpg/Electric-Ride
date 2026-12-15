using System.Collections.Generic;
using System.Linq;
using ElectricRide.Core;
using ElectricRide.Dynamics;
using ElectricRide.Scooter;
using NUnit.Framework;
using UnityEngine;

namespace ElectricRide.Tests
{
    public class CatalogTests
    {
        static List<ScooterSpec> Specs => ScooterCatalog.CreateDefaults();

        [Test]
        public void Catalog_HasAllFiveCategories_AndUniqueIds()
        {
            var specs = Specs;
            Assert.GreaterOrEqual(specs.Count, 14);
            Assert.AreEqual(specs.Count, specs.Select(s => s.id).Distinct().Count(), "ids must be unique");
            for (int c = 1; c <= 5; c++)
                Assert.IsTrue(specs.Any(s => s.category == c), "missing category " + c);
        }

        [Test]
        public void Starter_IsFree_AndLimitedTo25()
        {
            var starter = Specs.First(s => s.id == ScooterCatalog.StarterId);
            Assert.AreEqual(0, starter.price);
            Assert.AreEqual(25f, starter.topSpeedKmh, 0.01f);
            Assert.AreEqual(1, starter.category);
        }

        [Test]
        public void TopSpeeds_StayInsideTheirCategoryBand()
        {
            // the administrator's competition scooter is outside the showroom's bands
            foreach (var s in ScooterCatalog.ShopModels(Specs))
            {
                var band = ScooterCatalog.CategorySpeedRange(s.category);
                Assert.That(s.topSpeedKmh, Is.InRange(band.x, band.y), s.id);
            }
        }

        [Test]
        public void Prices_GrowWithCategory()
        {
            var specs = ScooterCatalog.ShopModels(Specs);
            for (int c = 1; c < 5; c++)
            {
                int maxLow = specs.Where(s => s.category == c).Max(s => s.price);
                int minHigh = specs.Where(s => s.category == c + 1).Min(s => s.price);
                Assert.Less(maxLow, minHigh, $"category {c} vs {c + 1}");
            }
        }

        [Test]
        public void Specs_HavePhysicallySaneValues()
        {
            foreach (var s in Specs)
            {
                Assert.Greater(s.massKg, 5f, s.id);
                Assert.That(s.wheelRadius, Is.InRange(0.08f, 0.2f), s.id);
                Assert.That(s.wheelbase, Is.InRange(0.7f, 1.4f), s.id);
                Assert.Greater(s.deckLength, 0.3f, s.id);
                Assert.Greater(s.handlebarHeight, s.deckHeight + 0.7f, s.id);
                Assert.Greater(s.brakeForceN, 300f, s.id);
                Assert.Greater(s.batteryWh, 100f, s.id);
                Assert.Greater(s.frontTravel, 0f, s.id);
                Assert.Greater(s.rearTravel, 0f, s.id);
            }
        }
    }

    public class MotorModelTests
    {
        static ScooterSpec Volt => ScooterCatalog.CreateDefaults().First(s => s.id == "volt_s1");

        [Test]
        public void NoThrottle_NoForce()
        {
            Assert.AreEqual(0f, MotorModel.DriveForce(Volt, 0f, 3f, 0f));
        }

        [Test]
        public void Force_IsTorqueLimitedAtStandstill()
        {
            var s = Volt;
            float expected = s.peakTorqueNm * s.MotorCount / s.wheelRadius;
            float power = s.peakPowerW * MotorModel.Efficiency / 0.5f;
            Assert.AreEqual(Mathf.Min(expected, power), MotorModel.DriveForce(s, 1f, 0f, 0f), 0.01f);
        }

        [Test]
        public void Force_DecreasesWithSpeed_AndIsZeroAtLimit()
        {
            var s = Volt;
            float prev = float.MaxValue;
            for (float v = 0f; v < s.TopSpeedMs; v += 0.5f)
            {
                float f = MotorModel.DriveForce(s, 1f, v, 0f);
                Assert.LessOrEqual(f, prev + 1e-3f, "at " + v);
                prev = f;
            }
            Assert.AreEqual(0f, MotorModel.DriveForce(s, 1f, s.TopSpeedMs, 0f), 1e-4f);
            Assert.AreEqual(0f, MotorModel.DriveForce(s, 1f, 15f / 3.6f, 15f / 3.6f), 1e-4f);
        }

        [Test]
        public void EmptyBattery_NoForce()
        {
            Assert.AreEqual(0f, MotorModel.DriveForce(Volt, 1f, 2f, 0f, 0f));
        }

        [Test]
        public void EveryModel_CanReachItsTopSpeed()
        {
            foreach (var s in ScooterCatalog.CreateDefaults())
            {
                float v = MotorModel.EstimateTopSpeed(s, 75f) * 3.6f;
                Assert.That(v, Is.InRange(s.topSpeedKmh * 0.95f, s.topSpeedKmh * 1.001f), s.id);
            }
        }

        [Test]
        public void Steering_NarrowsWithSpeed()
        {
            var s = Volt;
            Assert.Greater(MotorModel.MaxSteer(s, 0f), MotorModel.MaxSteer(s, 10f));
            Assert.AreEqual(s.maxSteerAngle, MotorModel.MaxSteer(s, 0.5f), 1.2f);
            // above walking pace the lock keeps the turn within the tyre's comfortable grip
            for (float v = 3f; v <= 42f; v += 1.5f)
            {
                float lat = v * v * Mathf.Tan(MotorModel.MaxSteer(s, v) * Mathf.Deg2Rad) / s.wheelbase;
                Assert.LessOrEqual(lat, MotorModel.MaxLateralAccel + 0.6f, $"lateral accel at {v} m/s");
            }
        }
    }

    public class MeshDataTests
    {
        [Test]
        public void Box_Has24Vertices_36Indices_UnitNormals()
        {
            var m = new MeshData();
            m.AddBox(Vector3.zero, new Vector3(2f, 1f, 3f));
            Assert.AreEqual(24, m.VertexCount);
            Assert.AreEqual(36, m.Triangles.Count);
            foreach (var n in m.Normals) Assert.AreEqual(1f, n.magnitude, 1e-4f);
            var mesh = m.ToMesh("box");
            Assert.AreEqual(new Vector3(2f, 1f, 3f), mesh.bounds.size);
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void Box_FacesPointOutwards()
        {
            var m = new MeshData();
            m.AddBox(Vector3.zero, Vector3.one);
            for (int t = 0; t < m.Triangles.Count; t += 3)
            {
                Vector3 a = m.Vertices[m.Triangles[t]], b = m.Vertices[m.Triangles[t + 1]], c = m.Vertices[m.Triangles[t + 2]];
                // Unity front faces are clockwise: cross(b-a, c-a) points along the normal
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                Vector3 centre = (a + b + c) / 3f;
                Assert.Greater(Vector3.Dot(n, centre), 0f, "triangle " + t / 3);
            }
        }

        [Test]
        public void Cylinder_FacesPointOutwards()
        {
            var m = new MeshData();
            m.AddCylinder(Vector3.zero, 1f, 2f, 12, Quaternion.identity);
            for (int t = 0; t < m.Triangles.Count; t += 3)
            {
                Vector3 a = m.Vertices[m.Triangles[t]], b = m.Vertices[m.Triangles[t + 1]], c = m.Vertices[m.Triangles[t + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-10f) continue;
                Vector3 centre = (a + b + c) / 3f - new Vector3(0f, 1f, 0f);
                Assert.Greater(Vector3.Dot(n.normalized, centre), 0f, "triangle " + t / 3);
            }
        }

        [Test]
        public void Textures_AreGeneratedAtRequestedSize()
        {
            var t = ProceduralTextures.Asphalt(64);
            Assert.AreEqual(64, t.width);
            var f = ProceduralTextures.FacadeBay(Color.white, Color.black, Color.cyan, Color.blue, 0.5f, 0.5f, 1, false, 32);
            Assert.AreEqual(32, f.height);
            Object.DestroyImmediate(t);
            Object.DestroyImmediate(f);
        }

        [Test]
        public void Joystick_ForwardAccelerates_BackBrakes_ThenReverses()
        {
            var full = ElectricRide.Player.PlayerController.RidingInput(new Vector2(0f, 1f), false, false, false, 5f);
            Assert.AreEqual(1f, full.throttle, 1e-4f);
            Assert.AreEqual(0f, full.brake, 1e-4f);
            var diag = ElectricRide.Player.PlayerController.RidingInput(new Vector2(0.707f, 0.707f), false, false, false, 5f);
            Assert.AreEqual(1f, diag.throttle, 1e-3f, "full throttle while steering at 45 degrees");
            Assert.Greater(diag.steer, 0.6f);
            var center = ElectricRide.Player.PlayerController.RidingInput(new Vector2(0.05f, 0.1f), false, false, false, 5f);
            Assert.AreEqual(0f, center.throttle, 1e-4f, "dead zone");
            var back = ElectricRide.Player.PlayerController.RidingInput(new Vector2(0f, -1f), false, false, false, 5f);
            Assert.Greater(back.brake, 0.9f);
            Assert.IsFalse(back.reverse);
            var stopped = ElectricRide.Player.PlayerController.RidingInput(new Vector2(0f, -1f), false, false, false, 0f);
            Assert.IsTrue(stopped.reverse);
            var button = ElectricRide.Player.PlayerController.RidingInput(Vector2.zero, false, true, false, 5f);
            Assert.AreEqual(1f, button.brake, 1e-4f);
        }

        [Test]
        public void Profile_LevelsMoneyAndDistance()
        {
            var p = new ElectricRide.Core.PlayerProfile();
            Assert.AreEqual(1, ElectricRide.Core.PlayerProfile.LevelForXp(0));
            Assert.AreEqual(2, ElectricRide.Core.PlayerProfile.LevelForXp(200));
            Assert.AreEqual(3, ElectricRide.Core.PlayerProfile.LevelForXp(200 + 350));
            p.AddRide(2500f, 300f, 24f);
            Assert.AreEqual(20, p.xp, "10 XP per full kilometre");
            Assert.AreEqual(24f, p.topSpeedKmh, 1e-4f);
            Assert.AreEqual("1\u202F250 €", ElectricRide.Core.PlayerProfile.FormatMoney(1250));
            Assert.AreEqual("500 €", ElectricRide.Core.PlayerProfile.FormatMoney(500));
            var t = ElectricRide.Scooter.ScooterTuning.Default("volt_s1");
            t.speedLimitKmh = 18f;
            p.SetTuning(t);
            Assert.AreEqual(18f, p.GetTuning("volt_s1").speedLimitKmh, 1e-4f);
            Assert.AreEqual(1f, p.GetTuning("storm_gt").acceleration, 1e-4f, "unknown models use defaults");
        }

        [Test]
        public void PhoneSettings_ReduceAccelerationAndPower_NotBelowLimits()
        {
            var s = ScooterCatalog.Get("storm_gt");
            float full = MotorModel.DriveForce(s, 1f, 2f, 0f);
            float soft = MotorModel.DriveForce(s, 1f, 2f, 0f, 1f, 0.5f, 1f);
            Assert.Less(soft, full * 0.6f, "acceleration setting reduces low-speed thrust");
            float fast = MotorModel.DriveForce(s, 1f, 14f, 0f);
            float limited = MotorModel.DriveForce(s, 1f, 14f, 0f, 1f, 1f, 0.6f);
            Assert.Less(limited, fast * 0.7f, "power setting reduces high-speed thrust");
        }
    }
}
