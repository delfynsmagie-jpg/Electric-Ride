using System.Linq;
using System.Text;
using ElectricRide.Core;
using ElectricRide.Dynamics;
using ElectricRide.Scooter;
using NUnit.Framework;
using UnityEngine;

namespace ElectricRide.Tests
{
    /// <summary>
    /// The owner access (the real code is not in the project: the tests use a test vault
    /// built from a known code), the administrator's actions and scooter, and the Custom Lab
    /// parts.
    /// </summary>
    public class OwnerAccessTests
    {
        // made with tools: derive("test-code 42", bytes 0..15, 1000 rounds)
        const string TestSalt = "000102030405060708090a0b0c0d0e0f";
        const string TestKey = "7b1b626f7e67bb66e01ca5a03aea9019c16c6ccbe76b3c15cb7abb7453d472af";
        const string TestCheck = "ee256cb1b83f073c9ec14c4ecc9e787d290e95ab11374192c8278a9bdfed880b";

        [SetUp]
        public void SetUp()
        {
            OwnerAccess.UseTestVault(TestSalt, TestCheck, 1000);
            OwnerAccess.Lock();
        }

        [TearDown]
        public void TearDown()
        {
            OwnerAccess.Lock();
            AdminPowers.ClearAll();
            OwnerAccess.UseRealVault();
        }

        [Test]
        public void Sha256_MatchesTheStandard()
        {
            Assert.AreEqual("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", Sha256.ToHex(Sha256.Hash(Encoding.ASCII.GetBytes("abc"))));
            Assert.AreEqual("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", Sha256.ToHex(Sha256.Hash(new byte[0])));
            // two blocks
            Assert.AreEqual("248d6a61d20638b8e5c026930c3e6039a33ce45964ff2167f6ecedd419db06c1",
                Sha256.ToHex(Sha256.Hash(Encoding.ASCII.GetBytes("abcdbcdecdefdefgefghfghighijhijkijkljklmklmnlmnomnopnopq"))));
        }

        [Test]
        public void KeyDerivation_MatchesTheTool()
        {
            var key = OwnerAccess.DeriveKey("test-code 42", Sha256.FromHex(TestSalt), 1000);
            Assert.AreEqual(TestKey, Sha256.ToHex(key));
            Assert.AreEqual(TestCheck, Sha256.ToHex(OwnerAccess.CheckOf(key)));
            Assert.AreEqual("TESTCODE42", OwnerAccess.Normalize(" test-Code 42 "));
        }

        [Test]
        public void RightCode_Unlocks_WrongCodes_DoNot_AndRepeatedGuessesLockOut()
        {
            Assert.IsFalse(OwnerAccess.IsOwner);
            Assert.AreEqual(OwnerAccess.Result.WrongCode, OwnerAccess.TryUnlock("1234"));
            Assert.IsFalse(OwnerAccess.IsOwner);
            // case, spaces and dashes do not matter
            Assert.AreEqual(OwnerAccess.Result.Unlocked, OwnerAccess.TryUnlock("TEST CODE-42"));
            Assert.IsTrue(OwnerAccess.IsOwner);
            OwnerAccess.Lock();
            Assert.IsFalse(OwnerAccess.IsOwner);
            for (int i = 0; i < OwnerAccess.MaxAttempts - 1; i++) Assert.AreEqual(OwnerAccess.Result.WrongCode, OwnerAccess.TryUnlock("guess" + i));
            Assert.AreEqual(OwnerAccess.Result.LockedOut, OwnerAccess.TryUnlock("guess"));
            Assert.AreEqual(OwnerAccess.Result.LockedOut, OwnerAccess.TryUnlock("test-code 42"), "no more tries during the lockout");
            Assert.IsFalse(OwnerAccess.IsOwner);
        }

        [Test]
        public void TheDevice_KeepsTheKey_NotTheCode()
        {
            OwnerAccess.TryUnlock("test-code 42");
            string stored = PlayerPrefs.GetString("er_owner_key", "");
            Assert.AreEqual(TestKey, stored, "the derived key is stored");
            Assert.IsFalse(stored.Contains("TESTCODE42"));
            // a made-up key does not pass
            PlayerPrefs.SetString("er_owner_key", new string('a', 64));
            OwnerAccess.UseTestVault(TestSalt, TestCheck, 1000);
            Assert.IsFalse(OwnerAccess.IsOwner);
        }

        [Test]
        public void RealVault_IsWellFormed_AndCommonCodesFail()
        {
            Assert.AreEqual(64, OwnerAccess.RealCheck.Length);
            Assert.AreEqual(32, OwnerAccess.RealSalt.Length);
            Assert.GreaterOrEqual(OwnerAccess.RealIterations, 100000, "slow on purpose");
            var salt = Sha256.FromHex(OwnerAccess.RealSalt);
            foreach (var guess in new[] { "0000", "1234", "123456", "ADMIN", "PASSWORD", "ELECTRICRIDE" })
            {
                var k = OwnerAccess.DeriveKey(guess, salt, OwnerAccess.RealIterations);
                Assert.AreNotEqual(OwnerAccess.RealCheck, Sha256.ToHex(OwnerAccess.CheckOf(k)), guess);
            }
        }

        [Test]
        public void AdminActions_NeedTheOwnerAccess()
        {
            var p = new PlayerProfile();
            Assert.IsFalse(AdminActions.GiveMoney(p, 1000));
            Assert.AreEqual(PlayerProfile.StartingMoney, p.money);
            Assert.AreEqual(0, AdminActions.UnlockAllScooters(p));
            Assert.IsFalse(AdminActions.GrantAdminScooter(p));
            AdminPowers.InfiniteBattery = true;
            Assert.IsFalse(AdminPowers.InfiniteBattery, "switches read off without the access");

            OwnerAccess.TryUnlock("test-code 42");
            Assert.IsTrue(AdminPowers.InfiniteBattery, "and come back with it");
            Assert.IsTrue(AdminActions.GiveMoney(p, 1000000));
            Assert.AreEqual(PlayerProfile.StartingMoney + 1000000, p.money);
            Assert.IsTrue(AdminActions.GiveMoney(p, int.MaxValue));
            Assert.AreEqual(AdminActions.MoneyCap, p.money, "no overflow");
            Assert.IsTrue(AdminActions.AddLevels(p, 10));
            Assert.AreEqual(11, p.level);
            Assert.IsTrue(AdminActions.AddLevels(p, 500));
            Assert.AreEqual(99, p.level);
            int added = AdminActions.UnlockAllScooters(p);
            Assert.AreEqual(ScooterCatalog.All.Count, p.ownedScooters.Count, "the whole collection");
            Assert.Greater(added, 10);
            Assert.Contains(ScooterCatalog.AdminId, p.ownedScooters);
            Assert.Greater(AdminActions.UnlockAllClothes(p), 5);
            p.SetCondition("storm_gt", 0.3f);
            Assert.IsTrue(AdminActions.RepairAll(p));
            Assert.AreEqual(1f, p.GetCondition("storm_gt"), 1e-4f);

            p.currentScooter = ScooterCatalog.AdminId;
            OwnerAccess.Lock();
            AdminActions.RevokeFrom(p);
            Assert.IsFalse(p.ownedScooters.Contains(ScooterCatalog.AdminId), "the admin scooter goes with the access");
            Assert.AreEqual(ScooterCatalog.StarterId, p.currentScooter);
        }

        [Test]
        public void AProfileFromAnotherPhone_CannotKeepTheAdminScooter()
        {
            string saved = PlayerPrefs.GetString("er_profile_v1", "");
            try
            {
                var p = new PlayerProfile();
                p.ownedScooters.Add(ScooterCatalog.AdminId);
                p.currentScooter = ScooterCatalog.AdminId;
                PlayerPrefs.SetString("er_profile_v1", JsonUtility.ToJson(p));
                var loaded = PlayerProfile.Load();
                Assert.IsFalse(loaded.ownedScooters.Contains(ScooterCatalog.AdminId));
                Assert.AreEqual(ScooterCatalog.StarterId, loaded.currentScooter);

                OwnerAccess.TryUnlock("test-code 42");
                PlayerPrefs.SetString("er_profile_v1", JsonUtility.ToJson(p));
                Assert.IsTrue(PlayerProfile.Load().ownedScooters.Contains(ScooterCatalog.AdminId), "the owner keeps it");
            }
            finally
            {
                if (string.IsNullOrEmpty(saved)) PlayerPrefs.DeleteKey("er_profile_v1");
                else PlayerPrefs.SetString("er_profile_v1", saved);
                PlayerProfile.Load();
            }
        }
    }

    public class AdminScooterTests
    {
        [Test]
        public void AdminScooter_IsTheFastest_AndIsNeverSold()
        {
            var all = ScooterCatalog.CreateDefaults();
            var admin = all.First(s => s.id == ScooterCatalog.AdminId);
            Assert.IsTrue(admin.adminOnly);
            Assert.AreEqual("Sovereign GP", admin.displayName);
            foreach (var s in ScooterCatalog.ShopModels(all))
            {
                Assert.IsFalse(s.adminOnly);
                Assert.Greater(admin.topSpeedKmh, s.topSpeedKmh, s.id);
                Assert.Greater(admin.peakPowerW, s.peakPowerW, s.id);
            }
            Assert.IsFalse(ScooterCatalog.ShopModels(all).Contains(admin));
            Assert.IsFalse(ScooterCatalog.Shop.Any(s => s.id == ScooterCatalog.AdminId), "not in the showroom");
            var p = new PlayerProfile { money = 10000000 };
            Assert.IsFalse(p.BuyScooter(admin), "cannot be bought");
            float top = MotorModel.EstimateTopSpeed(admin, 75f) * 3.6f;
            Debug.Log($"[Test] Sovereign GP: estimated top {top:0.0} km/h");
            Assert.That(top, Is.InRange(admin.topSpeedKmh * 0.95f, admin.topSpeedKmh * 1.001f));
        }
    }

    public class CustomLabPartsTests
    {
        [Test]
        public void ModelParts_AreRecognised()
        {
            Assert.IsTrue(ScooterParts.ParseVariant("front_spokes_2", out var slot, out int i));
            Assert.AreEqual(ScooterParts.Slot.Rims, slot);
            Assert.AreEqual(2, i);
            Assert.IsTrue(ScooterParts.ParseVariant("rear_spokes_0", out slot, out i));
            Assert.AreEqual(ScooterParts.Slot.Rims, slot);
            Assert.IsTrue(ScooterParts.ParseVariant("acc_rear_2", out slot, out i));
            Assert.AreEqual(ScooterParts.Slot.Rear, slot);
            Assert.AreEqual(2, i);
            Assert.IsTrue(ScooterParts.ParseVariant("acc_screen_1", out slot, out i));
            Assert.AreEqual(ScooterParts.Slot.Screen, slot);
            Assert.IsFalse(ScooterParts.ParseVariant("steer", out _, out _));
            Assert.IsFalse(ScooterParts.ParseVariant("front_wheel", out _, out _));
        }

        [Test]
        public void EveryModel_HasEveryPart_InBothDetailLevels()
        {
            foreach (var s in ScooterCatalog.CreateDefaults())
            {
                var a = ScooterMeshAsset.Load(s.id);
                Assert.IsNotNull(a, s.id);
                for (int k = 0; k < ScooterParts.RimDesigns.Length; k++)
                {
                    Assert.AreEqual(2, a.PartsNamed("front_spokes_" + k).Count(), s.id + " front rim design " + k);
                    Assert.AreEqual(2, a.PartsNamed("rear_spokes_" + k).Count(), s.id + " rear rim design " + k);
                }
                foreach (var name in new[] { "acc_mirrors_1", "acc_mirrors_2", "acc_phone_1", "acc_rear_1", "acc_rear_2" })
                    Assert.AreEqual(2, a.PartsNamed(name).Count(), s.id + " " + name);
                // the competition model has its own visor instead of a windscreen
                bool screens = a.Has("acc_screen_1") && a.Has("acc_screen_2");
                Assert.AreEqual(!s.adminOnly, screens, s.id + " windscreens");
            }
        }

        [Test]
        public void FactoryParts_AreFree_AndThePerformancePartsHelp()
        {
            var spec = ScooterCatalog.CreateDefaults().First(s => s.id == "storm_gt");
            var factory = ScooterCustomization.Factory("storm_gt");
            var g = ScooterParts.GainsFor(factory);
            Assert.AreEqual(1f, g.power);
            Assert.AreEqual(1f, g.battery);
            Assert.AreEqual(1f, g.brakes);
            Assert.AreEqual(1f, g.grip);
            foreach (ScooterParts.Perf p in System.Enum.GetValues(typeof(ScooterParts.Perf)))
            {
                Assert.AreEqual(0, ScooterParts.PerfPrice(spec, p, 0));
                int prev = 0;
                for (int l = 1; l < ScooterParts.Levels(p); l++)
                {
                    int price = ScooterParts.PerfPrice(spec, p, l);
                    Assert.Greater(price, prev, p + " level " + l);
                    prev = price;
                }
            }
            var maxed = factory;
            maxed.motor = 3;
            maxed.battery = 3;
            maxed.brakes = 3;
            maxed.tyres = 2;
            g = ScooterParts.GainsFor(maxed);
            Assert.Greater(g.power, 1.2f);
            Assert.Greater(g.battery, 1.7f);
            Assert.Greater(g.brakes, 1.4f);
            Assert.Greater(g.grip, 1.1f);
            foreach (var list in new[] { ScooterParts.RimDesigns, ScooterParts.Mirrors, ScooterParts.Screens, ScooterParts.Phones, ScooterParts.Rears })
                Assert.AreEqual(0, list[0].price, "the factory part is free");
            // an old save without the new fields reads the factory parts
            var old = JsonUtility.FromJson<ScooterCustomization>("{\"id\":\"storm_gt\",\"body\":2}");
            Assert.AreEqual(0, old.rimDesign + old.mirrors + old.windscreen + old.phoneMount + old.rear + old.motor + old.battery + old.brakes + old.tyres);
        }
    }
}
