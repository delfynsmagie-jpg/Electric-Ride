using System;
using System.IO;
using ElectricRide.City;
using ElectricRide.Core;
using ElectricRide.Player;
using ElectricRide.Scooter;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ElectricRide.EditorTools
{
    /// <summary>
    /// Builds the world in edit mode and renders reference views to PNG files, so the
    /// visuals of every CI build can be reviewed without a phone:
    ///   Unity -batchmode -executeMethod ElectricRide.EditorTools.ScreenshotCapture.Run (needs a GPU or xvfb, no -nographics)
    /// </summary>
    public static class ScreenshotCapture
    {
        const int Width = 1600, Height = 900;

        [MenuItem("Electric Ride/Capture screenshots")]
        public static void Run()
        {
            int code = 0;
            try
            {
                string dir = Environment.GetEnvironmentVariable("ER_SCREENSHOT_DIR");
                if (string.IsNullOrEmpty(dir)) dir = "Screenshots";
                Directory.CreateDirectory(dir);
                Capture(dir);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                code = 1;
            }
            if (code != 0 && Application.isBatchMode) EditorApplication.Exit(code);
        }

        static void Capture(string dir)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EnvironmentSetup.CreateLighting();
            EnvironmentSetup.CreatePostProcessing();
            var city = CityBuilder.Build(1234);
            var cam = EnvironmentSetup.CreateCamera();
            cam.fieldOfView = 60f;
            var shops = city.landmarks;
            Func<string, Vector3> L = id => shops.Find(l => l.id == id).position;

            // 1. spawn: player standing next to the parked starter scooter
            var parked = ScooterFactory.Create(ScooterCatalog.Starter, city.scooterSpawn, city.scooterRotation, true, false);
            RefreshScooter(parked);
            var walker = PlayerController.Create(city.playerSpawn, Quaternion.Euler(0f, -20f, 0f), ClothesCatalog.For(null));
            PoseWalk(walker, 1.6f);
            Shot(cam, dir, "01_depart", city.playerSpawn + new Vector3(1.8f, 1.9f, -4.2f), city.scooterSpawn + new Vector3(0f, 0.7f, 1f));

            // 2. riding on the avenue, camera behind like in game
            var ride = ScooterFactory.Create(ScooterCatalog.Starter, new Vector3(3.5f, 0f, 40f), Quaternion.identity, true, false);
            var rider = PlayerController.Create(new Vector3(3.5f, 0f, 40f), Quaternion.identity, ClothesCatalog.For(null));
            Mount(rider, ride);
            Shot(cam, dir, "02_conduite", ride.transform.position + new Vector3(0f, 2.2f, -4.4f), ride.transform.position + new Vector3(0f, 1.4f, 3f));

            // 3. close-up of the Volt S1
            Vector3 studio = new Vector3(5.5f, 0f, -60f);
            var hero = ScooterFactory.Create(ScooterCatalog.Starter, studio, Quaternion.Euler(0f, -35f, 0f), true, false);
            hero.SetPower(true);
            RefreshScooter(hero, true);
            Shot(cam, dir, "03_volt_s1", studio + new Vector3(1.1f, 0.85f, 0.9f), studio + new Vector3(0f, 0.5f, 0f), 45f);

            // 4. collection line-up (cat 1 to 5) parked in the bike lane
            string[] ids = { "volt_s1", "pulse_10", "ranger_10", "storm_gt", "titan_x", "overdrive_zero" };
            for (int i = 0; i < ids.Length; i++)
            {
                var spec = ScooterCatalog.Get(ids[i]);
                if (spec == null) continue;
                var s = ScooterFactory.Create(spec, new Vector3(-8f, 0f, -150f + i * 1.6f), Quaternion.Euler(0f, 180f, 0f), true, false);
                RefreshScooter(s);
            }
            Shot(cam, dir, "04_collection", new Vector3(-1.5f, 1.4f, -146f), new Vector3(-8f, 0.5f, -146f), 55f);

            // 5. the plaza and its shops seen from the avenue
            Shot(cam, dir, "05_place_boutiques", new Vector3(4f, 3.4f, -20f), new Vector3(40f, 3f, 10f), 66f);
            // 6. aerial view of the city
            Shot(cam, dir, "06_vue_aerienne", new Vector3(-30f, 120f, -300f), new Vector3(-10f, 0f, -20f), 60f);
            // 7. shops close: showroom, clothes and pets
            Shot(cam, dir, "07_showroom", L("showroom") + new Vector3(-14f, 2.2f, 10f), L("showroom") + new Vector3(4f, 3.5f, -2f), 60f);
            Shot(cam, dir, "08_vetements_animalerie", new Vector3(6f, 2.4f, 44f), new Vector3(24f, 3.4f, 62f), 62f);
            Shot(cam, dir, "09_cafe_atelier", new Vector3(50f, 2.2f, 6f), new Vector3(80f, 3.5f, -14f), 64f);
            // 10. the park and its pond
            Shot(cam, dir, "10_parc", new Vector3(-50f, 2.6f, -22f), new Vector3(-92f, 1f, 8f), 62f);
            // 11. woods trail
            Shot(cam, dir, "11_bois", new Vector3(-36f, 1.8f, 150f), new Vector3(-60f, 1.5f, 154f), 64f);
            // 12. residential street
            Shot(cam, dir, "12_rue_des_lilas", new Vector3(18f, 2f, 150f), new Vector3(60f, 2f, 150f), 62f);
            // 13. sports ground and depot
            Shot(cam, dir, "13_stade", new Vector3(-58f, 6f, -110f), new Vector3(-100f, 0f, -150f), 62f);
            Shot(cam, dir, "14_depot", new Vector3(118f, 3f, -120f), new Vector3(130f, 3f, -180f), 62f);

            // 15. riding pose in a turn and in a wheelie
            var lean = ScooterFactory.Create(ScooterCatalog.Get("storm_gt") ?? ScooterCatalog.Starter, new Vector3(-3.5f, 0f, 120f), Quaternion.Euler(0f, 180f, 0f), true, false);
            var leaner = PlayerController.Create(lean.transform.position, lean.transform.rotation, ClothesCatalog.For(null));
            Mount(leaner, lean);
            lean.transform.rotation = Quaternion.Euler(0f, 180f, 12f);
            Settle(leaner, lean);
            Shot(cam, dir, "15_virage", lean.transform.position + new Vector3(2.5f, 1.3f, -4f), lean.transform.position + Vector3.up * 0.9f, 50f);
            var wh = ScooterFactory.Create(ScooterCatalog.Get("storm_gt") ?? ScooterCatalog.Starter, new Vector3(3.5f, 0f, 100f), Quaternion.identity, true, false);
            var wr = PlayerController.Create(wh.transform.position, wh.transform.rotation, ClothesCatalog.For(null));
            Mount(wr, wh);
            wh.transform.rotation = Quaternion.Euler(-18f, 0f, 0f);
            SetWheelie(wh, 1f);
            Settle(wr, wh);
            Shot(cam, dir, "16_wheeling", wh.transform.position + new Vector3(4.2f, 1.1f, 1f), wh.transform.position + Vector3.up * 0.9f, 48f);

            // detailed models: three-quarter close-up of a performance scooter and the dashboard
            CityMap.RenderNow(city);
            Vector3 studio2 = new Vector3(5.5f, 0f, -70f);
            var gt = ScooterFactory.Create(ScooterCatalog.Get("storm_gt") ?? ScooterCatalog.Starter, studio2, Quaternion.Euler(0f, 145f, 0f), true, false);
            gt.SetPower(true);
            RefreshScooter(gt, true);
            Shot(cam, dir, "23_storm_gt_detail", studio2 + new Vector3(1.25f, 0.75f, -0.55f), studio2 + new Vector3(0f, 0.45f, 0f), 42f);
            Shot(cam, dir, "24_storm_gt_cote", studio2 + new Vector3(-1.9f, 0.6f, -0.3f), studio2 + new Vector3(0f, 0.5f, 0f), 42f);
            var dashS = ScooterFactory.Create(ScooterCatalog.Get("storm_gt") ?? ScooterCatalog.Starter, new Vector3(3.5f, 0f, 70f), Quaternion.identity, true, false);
            var dashR = PlayerController.Create(dashS.transform.position, dashS.transform.rotation, ClothesCatalog.For(null));
            Mount(dashR, dashS);
            dashS.SetPower(true);
            RefreshScooter(dashS, true);
            var dash = dashS.GetComponentInChildren<ScooterDashboard>();
            if (dash != null) dash.ForceUpdate(1f);
            Vector3 bar = dashS.gripLeft != null ? (dashS.gripLeft.position + dashS.gripRight.position) * 0.5f : dashS.transform.position + Vector3.up;
            Shot(cam, dir, "25_tableau_de_bord", bar + new Vector3(0f, 0.32f, -0.3f), bar + new Vector3(0f, 0.02f, 0f), 50f);
            UnityEngine.Object.DestroyImmediate(dashR.gameObject);

            // key art for the loading screen: rider on the avenue in front of the plaza
            var art = ScooterFactory.Create(ScooterCatalog.Get("storm_gt") ?? ScooterCatalog.Starter, new Vector3(5f, 0f, -12f), Quaternion.Euler(0f, 12f, 0f), true, false);
            art.SetPower(true);
            var artRider = PlayerController.Create(art.transform.position, art.transform.rotation, ClothesCatalog.For(null));
            Mount(artRider, art);
            Settle(artRider, art);
            RefreshScooter(art, true);
            string keyArt = "Assets/Resources/ElectricRide/Art/loading_keyart.png";
            ShotTo(cam, keyArt, 1920, 1080, art.transform.position + new Vector3(-2.6f, 0.6f, 3.6f), art.transform.position + new Vector3(1.2f, 1.6f, -2f), 58f);
            File.Copy(keyArt, Path.Combine(dir, "17_image_chargement.png"), true);
            AssetDatabase.ImportAsset(keyArt);

            // inside the walk-in shops: staff, displays, the turntable, the lift, the lights
            var director = ShopDirector.Create(city.shops, walker);
            director.ActivateAll();
            foreach (var a in director.GetComponentsInChildren<CharacterAnimator>(true))
                for (int i = 0; i < 4; i++) a.Evaluate(0.2f);
            foreach (var v in director.GetComponentsInChildren<ScooterVisuals>(true)) v.Evaluate(1f, true);
            // eye level, a normal lens: how the player sees the shop on entering
            InsideShot(cam, dir, city, "showroom", "30_showroom_interieur", new Vector3(7.5f, 1.85f, 9f), new Vector3(-2.5f, 1.5f, -6f), 56f);
            InsideShot(cam, dir, city, "showroom", "30b_showroom_mur", new Vector3(2f, 1.7f, 1f), new Vector3(10f, 2.0f, -10f), 55f);
            InsideShot(cam, dir, city, "atelier", "31_atelier_interieur", new Vector3(7.5f, 1.8f, 8.5f), new Vector3(-4f, 1.0f, -3f), 58f);
            InsideShot(cam, dir, city, "atelier", "31b_atelier_attente", new Vector3(-4.3f, 1.6f, 4.6f), new Vector3(-8.5f, 0.7f, 0.4f), 55f);
            InsideShot(cam, dir, city, "custom", "32_custom_lab_interieur", new Vector3(-8f, 1.8f, 9f), new Vector3(3f, 1.1f, -6f), 58f);
            InsideShot(cam, dir, city, "clothes", "33_urban_wear_interieur", new Vector3(5.8f, 1.75f, 6.8f), new Vector3(-3f, 1.1f, -3f), 58f);
            InsideShot(cam, dir, city, "depot", "34_depot_interieur", new Vector3(-13.5f, 2.0f, 10.5f), new Vector3(8f, 1.2f, -4f), 58f);
            InsideShot(cam, dir, city, "showroom", "35_showroom_entree", new Vector3(-2f, 1.8f, 16f), new Vector3(0f, 1.6f, 0f), 60f);
            foreach (var pa in director.GetComponentsInChildren<ElectricRide.Pets.PetAnimator>(true))
                for (int i = 0; i < 6; i++) pa.Evaluate(0.2f);
            InsideShot(cam, dir, city, "pets", "38_animalerie_interieur", new Vector3(5.5f, 1.8f, 6.5f), new Vector3(-2f, 0.7f, -2.5f), 58f);
            InsideShot(cam, dir, city, "pets", "39_animalerie_enclos", new Vector3(0.2f, 1.5f, 1.8f), new Vector3(-1.6f, 0.25f, -2.4f), 52f);

            // the companion riding in its basket
            var petProfile = PlayerProfile.Ensure();
            var savedPets = new System.Collections.Generic.List<OwnedPet>(petProfile.pets);
            int savedCompanion = petProfile.companion;
            petProfile.pets.Add(new OwnedPet { species = "dog", coat = "golden", name = "Rocky", collar = 1 });
            petProfile.companion = petProfile.pets.Count - 1;
            var companion = ElectricRide.Pets.PetCompanion.Refresh(artRider);
            if (companion != null)
            {
                companion.SitInBasket(art);
                var pa = companion.GetComponent<ElectricRide.Pets.PetAnimator>();
                for (int i = 0; i < 8; i++) pa.Evaluate(0.2f);
                Vector3 sp = art.transform.position;
                Shot(cam, dir, "40_compagnon_panier", sp + art.transform.forward * 2.3f + art.transform.right * 1.1f + Vector3.up * 1.25f,
                    sp + Vector3.up * 0.75f + art.transform.forward * 0.25f, 42f);
                UnityEngine.Object.DestroyImmediate(companion.gameObject);
            }
            petProfile.pets = savedPets;
            petProfile.companion = savedCompanion;

            // the real UI screens rendered through a camera
            UICaptures(cam, dir, city, art, artRider);
            Debug.Log("[Screenshots] done: " + Path.GetFullPath(dir));
        }

        static void InsideShot(Camera cam, string dir, CityBuilder.Result city, string shopId, string name, Vector3 localCam, Vector3 localTarget, float fov)
        {
            var L = city.shops != null ? city.shops.Find(x => x.id == shopId) : null;
            if (L == null) { Debug.LogWarning("[Screenshots] no shop " + shopId); return; }
            Shot(cam, dir, name, L.W(localCam.x, localCam.y, localCam.z), L.W(localTarget.x, localTarget.y, localTarget.z), fov);
        }

        static void SetWheelie(ScooterController s, float amount)
        {
            var prop = typeof(ScooterController).GetProperty("WheelieAmount");
            prop?.GetSetMethod(true)?.Invoke(s, new object[] { amount });
        }

        static void Settle(PlayerController p, ScooterController s)
        {
            // the physics is not running: give the animator the lean the scooter shows
            Vector3 fwd = s.transform.forward;
            Vector3 refUp = Vector3.ProjectOnPlane(Vector3.up, fwd);
            float roll = Vector3.SignedAngle(refUp, s.transform.up, fwd);
            typeof(ScooterController).GetProperty("RollDegrees")?.GetSetMethod(true)?.Invoke(s, new object[] { roll });
            var anim = p.GetComponentInChildren<CharacterAnimator>();
            if (anim == null) return;
            for (int i = 0; i < 6; i++) anim.Evaluate(0.2f);
        }

        static void UICaptures(Camera cam, string dir, CityBuilder.Result city, ScooterController scooter, PlayerController player)
        {
            GameSettings.Load();
            PlayerProfile.Load();
            var profile = PlayerProfile.Ensure();
            profile.playerName = "Leandro";
            profile.money = 1250;
            profile.totalMeters = 12400;
            profile.xp = 260;
            profile.level = PlayerProfile.LevelForXp(profile.xp);
            cam.transform.SetPositionAndRotation(new Vector3(4f, 2.2f, -22f), Quaternion.LookRotation(new Vector3(30f, 0f, 30f)));

            // loading screen
            var loading = ElectricRide.UI.LoadingScreen.Create("0.2");
            loading.SetProgress(0.64f, "La place et les boutiques");
            RenderUI(cam, dir, "18_ecran_chargement", loading.GetComponent<Canvas>(), loading.SnapProgress);
            UnityEngine.Object.DestroyImmediate(loading.gameObject);

            // HUD while riding, with a delivery job on the GPS
            var hud = ElectricRide.UI.GameHUD.Create(player, "0.2");
            var board = ElectricRide.Missions.MissionBoard.Create(city, player, 7);
            var menus = ElectricRide.UI.MenuManager.Create(hud, player, () => scooter);
            menus.OpenMissions();
            RenderUI(cam, dir, "27_missions", menus.GetComponent<Canvas>(), null);
            menus.Close();
            board.Accept(board.Offers.Count > 1 ? board.Offers[1] : board.Offers[0]);
            player.GetType().GetProperty("State").GetSetMethod(true)?.Invoke(player, new object[] { PlayerState.Riding });
            player.GetType().GetProperty("CurrentScooter").GetSetMethod(true)?.Invoke(player, new object[] { scooter });
            hud.SendMessage("Update", SendMessageOptions.DontRequireReceiver);
            var mini = hud.GetComponentInChildren<ElectricRide.UI.MiniMap>(true);
            if (mini != null) mini.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
            cam.transform.SetPositionAndRotation(scooter.transform.position + new Vector3(0f, 2.2f, -4.4f) , Quaternion.LookRotation(new Vector3(0f, -0.15f, 1f)));
            RenderUI(cam, dir, "19_hud", hud.GetComponent<Canvas>(), null);

            menus.OpenProfile();
            RenderUI(cam, dir, "20_profil", menus.GetComponent<Canvas>(), null);
            menus.OpenSettings();
            RenderUI(cam, dir, "21_parametres", menus.GetComponent<Canvas>(), null);
            menus.OpenPhone();
            RenderUI(cam, dir, "22_telephone", menus.GetComponent<Canvas>(), null);
            scooter.SetCondition(0.72f);
            menus.OpenPhone("scooter");
            RenderUI(cam, dir, "22b_appli_trottinette", menus.GetComponent<Canvas>(), null);
            menus.OpenPhone("map");
            RenderUI(cam, dir, "22c_appli_carte", menus.GetComponent<Canvas>(), null);
            menus.OpenPhone("shops");
            RenderUI(cam, dir, "22d_appli_boutiques", menus.GetComponent<Canvas>(), null);
            menus.OpenPhone("missions");
            RenderUI(cam, dir, "22e_appli_missions", menus.GetComponent<Canvas>(), null);
            profile.SetCondition(scooter.spec.id, 0.72f);
            menus.OpenRepair();
            RenderUI(cam, dir, "28_atelier_reparations", menus.GetComponent<Canvas>(), null);
            scooter.SetCondition(1f);
            profile.SetCondition(scooter.spec.id, 1f);
            if (!profile.ownedScooters.Contains("storm_gt")) profile.ownedScooters.Add("storm_gt");
            // shop counters, the camera framing the turntable, the lift and the customer
            Action showcase = () =>
            {
                cam.transform.SetPositionAndRotation(ElectricRide.CameraSystem.ThirdPersonCamera.ShowcasePosition,
                    Quaternion.LookRotation(ElectricRide.CameraSystem.ThirdPersonCamera.ShowcaseTarget - ElectricRide.CameraSystem.ThirdPersonCamera.ShowcasePosition));
                cam.fieldOfView = ElectricRide.CameraSystem.ThirdPersonCamera.ShowcaseFov;
                foreach (var v in UnityEngine.Object.FindObjectsByType<ScooterVisuals>(FindObjectsSortMode.None)) v.Evaluate(1f, true);
            };
            menus.OpenShowroom();
            RenderUI(cam, dir, "26_showroom_achat", menus.GetComponent<Canvas>(), showcase);
            var custom = profile.GetCustomization("volt_s1");
            custom.rims = 4; custom.grips = 2; custom.accent = 1;
            profile.SetCustomization(custom);
            menus.OpenCustomLab(0, 0);
            RenderUI(cam, dir, "36_custom_lab", menus.GetComponent<Canvas>(), showcase);
            // real parts on the model: rim design, mirrors, windscreen, phone mount, top case
            custom = profile.GetCustomization("volt_s1");
            custom.rimDesign = 3; custom.mirrors = 1; custom.windscreen = 1; custom.phoneMount = 1; custom.rear = 1;
            profile.SetCustomization(custom);
            if (ShopDirector.Current != null) ShopDirector.Current.RefreshStage("custom");
            menus.OpenCustomLab(1, 4);
            RenderUI(cam, dir, "36b_custom_lab_pieces", menus.GetComponent<Canvas>(), showcase);
            // turned and zoomed by hand, on the performance page
            menus.OrbitTurn(75f, 10f);
            menus.OrbitZoomBy(0.62f);
            menus.OpenCustomLab(2, 0);
            RenderUI(cam, dir, "36c_custom_lab_performances_zoom", menus.GetComponent<Canvas>(), showcase);
            menus.Close();

            // the owner's screens (with the tests' code: the real one is not in the project)
            OwnerAccess.UseTestVault("000102030405060708090a0b0c0d0e0f", "ee256cb1b83f073c9ec14c4ecc9e787d290e95ab11374192c8278a9bdfed880b", 1000);
            OwnerAccess.Lock();
            menus.OpenOwnerCode();
            RenderUI(cam, dir, "50_acces_proprietaire", menus.GetComponent<Canvas>(), null);
            OwnerAccess.TryUnlock("test-code 42");
            AdminActions.GrantAdminScooter(profile);
            string[] adminShots = { "51_admin_ressources", "52_admin_trottinettes", "53_admin_pouvoirs", "54_admin_teleportation" };
            for (int i = 0; i < adminShots.Length; i++)
            {
                menus.OpenAdmin(i);
                RenderUI(cam, dir, adminShots[i], menus.GetComponent<Canvas>(), null);
            }
            menus.OpenPhone();
            RenderUI(cam, dir, "55_telephone_admin", menus.GetComponent<Canvas>(), null);
            menus.Close();
            OwnerAccess.Lock();
            OwnerAccess.UseRealVault();
            AdminActions.RevokeFrom(profile);
            menus.OpenPetShop();
            RenderUI(cam, dir, "41_animalerie_adoption", menus.GetComponent<Canvas>(), showcase);
            profile.SetCustomization(ScooterCustomization.Factory("volt_s1"));
            menus.Close();
            var clothesShop = city.shops != null ? city.shops.Find(x => x.id == "clothes") : null;
            if (clothesShop != null)
            {
                var shopper = PlayerController.Create(clothesShop.counter.position, clothesShop.counter.rotation, ClothesCatalog.For(profile));
                var shopperMenus = ElectricRide.UI.MenuManager.Create(hud, shopper, () => null);
                shopperMenus.OpenClothes();
                var anim = shopper.GetComponentInChildren<CharacterAnimator>();
                if (anim != null) for (int i = 0; i < 4; i++) anim.Evaluate(0.2f);
                RenderUI(cam, dir, "37_urban_wear_essayage", shopperMenus.GetComponent<Canvas>(), showcase);
                shopperMenus.Close();
            }
            menus.Close();

            // character creation at the first launch: a woman, then a man
            Vector3 plaza = city.playerSpawn + new Vector3(5f, 0f, 6f);
            var creator = PlayerController.Create(plaza, Quaternion.Euler(0f, 205f, 0f), ClothesCatalog.For(profile));
            var creatorMenus = ElectricRide.UI.MenuManager.Create(hud, creator, () => null);
            Action poseCreator = () =>
            {
                showcase();
                var a = creator.GetComponentInChildren<CharacterAnimator>();
                if (a != null) { a.speed = 0f; for (int i = 0; i < 6; i++) a.Evaluate(0.2f); }
            };
            bool savedCreated = profile.characterCreated, savedFemale = profile.female;
            int savedSkin = profile.skinTone, savedStyle = profile.hairStyle, savedHair = profile.hairColor;
            profile.characterCreated = false;
            profile.female = true; profile.hairStyle = 3; profile.skinTone = 2; profile.hairColor = 2;
            creatorMenus.OpenCreator(true);
            RenderUI(cam, dir, "42_creation_femme", creatorMenus.GetComponent<Canvas>(), poseCreator);
            profile.female = false; profile.hairStyle = 0; profile.skinTone = 4; profile.hairColor = 0;
            creatorMenus.OpenCreator(true);
            RenderUI(cam, dir, "43_creation_homme", creatorMenus.GetComponent<Canvas>(), poseCreator);
            profile.female = true; profile.hairStyle = 2; profile.skinTone = 6; profile.hairColor = 0;
            creatorMenus.OpenCreator(true);
            RenderUI(cam, dir, "43b_creation_cheveux_longs", creatorMenus.GetComponent<Canvas>(), poseCreator);
            profile.female = false; profile.hairStyle = 1; profile.skinTone = 0; profile.hairColor = 4;
            creatorMenus.OpenCreator(true);
            RenderUI(cam, dir, "43c_creation_rase", creatorMenus.GetComponent<Canvas>(), poseCreator);
            creatorMenus.Close();
            profile.characterCreated = savedCreated; profile.female = savedFemale;
            profile.skinTone = savedSkin; profile.hairStyle = savedStyle; profile.hairColor = savedHair;
            UnityEngine.Object.DestroyImmediate(creatorMenus.gameObject);
            UnityEngine.Object.DestroyImmediate(creator.gameObject);

            // on foot: walking (new stride), sprinting, jumping
            var man = PlayerController.Create(plaza, Quaternion.Euler(0f, 90f, 0f), ClothesCatalog.For(null));
            PoseWalk(man, 1.3f);
            Shot(cam, dir, "44_marche_homme", plaza + new Vector3(0.6f, 1.2f, -3.6f), plaza + new Vector3(0f, 0.95f, 0f), 45f);
            PoseWalk(man, 7.8f);
            Shot(cam, dir, "45_sprint", plaza + new Vector3(0.6f, 1.2f, -3.6f), plaza + new Vector3(0f, 0.95f, 0f), 45f);
            var manAnim = man.GetComponentInChildren<CharacterAnimator>();
            if (manAnim != null)
            {
                manAnim.airborne = true;
                for (int i = 0; i < 3; i++) manAnim.Evaluate(0.1f);
                man.transform.position = plaza + Vector3.up * 0.4f;
                Shot(cam, dir, "46_saut", plaza + new Vector3(0.6f, 1.2f, -3.6f), plaza + new Vector3(0f, 1.2f, 0f), 45f);
            }
            UnityEngine.Object.DestroyImmediate(man.gameObject);
            var woman = PlayerController.Create(plaza, Quaternion.Euler(0f, 90f, 0f),
                new Outfit { female = true, hairStyle = 3, skin = CharacterLooks.Skin(3), hair = CharacterLooks.Hair(1), top = new Color(0.86f, 0.86f, 0.85f),
                             pants = new Color(0.32f, 0.32f, 0.34f), denim = true, shoes = new Color(0.93f, 0.93f, 0.91f) });
            PoseWalk(woman, 1.3f);
            Shot(cam, dir, "47_marche_femme", plaza + new Vector3(0.6f, 1.15f, -3.4f), plaza + new Vector3(0f, 0.9f, 0f), 45f);
            Shot(cam, dir, "48_visage_femme", plaza + new Vector3(0.9f, 1.55f, -0.3f), plaza + new Vector3(0f, 1.52f, 0f), 30f);
            UnityEngine.Object.DestroyImmediate(woman.gameObject);

            // a burn: storm_gt, rear tyre smoking, black mark behind it
            var burner = ScooterFactory.Create(ScooterCatalog.Get("storm_gt"), plaza + new Vector3(0f, 0f, 9f), Quaternion.Euler(0f, 90f, 0f), true, false);
            RefreshScooter(burner, true);
            var burnRider = PlayerController.Create(burner.transform.position, burner.transform.rotation, ClothesCatalog.For(null));
            Mount(burnRider, burner);
            ScooterBurnoutFx.Stage(burner, burner.transform.position - burner.transform.forward * 5f);
            Shot(cam, dir, "49_burn", burner.transform.position + new Vector3(-2.6f, 1.3f, -3.2f), burner.transform.position + new Vector3(-0.4f, 0.6f, 0f), 50f);
            UnityEngine.Object.DestroyImmediate(burnRider.gameObject);
            UnityEngine.Object.DestroyImmediate(burner.gameObject);

            // the administrator's competition scooter, then a Storm GT with Custom Lab parts
            Vector3 studio3 = new Vector3(5.5f, 0f, -82f);
            var gp = ScooterFactory.Create(ScooterCatalog.Get(ScooterCatalog.AdminId), studio3, Quaternion.Euler(0f, 145f, 0f), true, false);
            gp.SetPower(true);
            RefreshScooter(gp, true);
            Shot(cam, dir, "56_sovereign_gp", studio3 + new Vector3(1.45f, 0.8f, -0.75f), studio3 + new Vector3(0f, 0.52f, 0f), 42f);
            Shot(cam, dir, "57_sovereign_gp_cote", studio3 + new Vector3(-2.2f, 0.65f, -0.35f), studio3 + new Vector3(0f, 0.55f, 0f), 42f);
            Shot(cam, dir, "57b_sovereign_gp_avant", studio3 + new Vector3(-0.9f, 0.75f, -1.45f), studio3 + new Vector3(0f, 0.6f, 0f), 40f);
            var gpRider = PlayerController.Create(gp.transform.position, gp.transform.rotation, ClothesCatalog.For(null));
            Mount(gpRider, gp);
            Shot(cam, dir, "58_sovereign_gp_pilote", studio3 + new Vector3(2.2f, 1.3f, -1.6f), studio3 + new Vector3(0f, 0.9f, 0f), 46f);
            UnityEngine.Object.DestroyImmediate(gpRider.gameObject);
            UnityEngine.Object.DestroyImmediate(gp.gameObject);
            var kit = ScooterCustomization.Factory("storm_gt");
            kit.rimDesign = 1; kit.mirrors = 2; kit.windscreen = 2; kit.phoneMount = 1; kit.rear = 2; kit.rims = 3;
            Vector3 studio4 = new Vector3(5.5f, 0f, -94f);
            var equipped = ScooterFactory.CreateDisplay(ScooterCatalog.Get("storm_gt"), studio4, Quaternion.Euler(0f, 145f, 0f), kit, true);
            RefreshScooter(equipped, true);
            Shot(cam, dir, "59_pieces_storm_gt", studio4 + new Vector3(1.5f, 0.95f, -0.8f), studio4 + new Vector3(0f, 0.6f, 0f), 44f);
            UnityEngine.Object.DestroyImmediate(equipped.gameObject);

            // the weather and the Grand Boulevard
            var weather = WeatherSystem.Create(cam);
            weather.Init();
            Shot(cam, dir, "60_grand_boulevard", new Vector3(CityBuilder.RingX - 3f, 2.2f, -60f), new Vector3(CityBuilder.RingX, 1.2f, 40f), 62f);
            Shot(cam, dir, "61_boulevard_aerien", new Vector3(CityBuilder.RingX + 60f, 90f, -CityBuilder.RingZ - 60f), new Vector3(60f, 0f, -40f), 60f);
            weather.Preview(WeatherKind.Rain, 0.9f, 0f);
            Shot(cam, dir, "62_pluie", new Vector3(4f, 2.2f, -20f), new Vector3(2f, 1.2f, 30f), 62f);
            weather.Preview(WeatherKind.Storm, 1f, 0f);
            Shot(cam, dir, "63_orage", new Vector3(-30f, 3f, -60f), new Vector3(10f, 4f, 10f), 64f);
            weather.Preview(WeatherKind.Snow, 0.2f, 0.85f);
            Shot(cam, dir, "64_neige", new Vector3(-50f, 2.6f, -22f), new Vector3(-92f, 1f, 8f), 62f);
            weather.Restore();
            UnityEngine.Object.DestroyImmediate(weather.gameObject);

            board.Abandon();
            UnityEngine.Object.DestroyImmediate(board.gameObject);
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        static void RenderUI(Camera cam, string dir, string name, Canvas canvas, Action beforeRender)
        {
            if (canvas == null) return;
            var mode = canvas.renderMode;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            beforeRender?.Invoke();
            Canvas.ForceUpdateCanvases();
            cam.Render();
            Canvas.ForceUpdateCanvases();
            cam.Render();
            Save(rt, Path.Combine(dir, name + ".png"), Width, Height);
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            canvas.renderMode = mode;
            Debug.Log("[Screenshots] " + name);
        }

        static void RefreshScooter(ScooterController s, bool lights = false)
        {
            var v = s.GetComponent<ScooterVisuals>();
            if (v != null) v.Evaluate(1f, true);
        }

        static void PoseWalk(PlayerController p, float speed)
        {
            var anim = p.GetComponentInChildren<CharacterAnimator>();
            if (anim == null) return;
            anim.speed = speed;
            for (int i = 0; i < 4; i++) anim.Evaluate(0.21f);
        }

        static void Mount(PlayerController p, ScooterController s)
        {
            p.transform.SetParent(s.riderAnchor, false);
            p.transform.localPosition = Vector3.zero;
            p.transform.localRotation = Quaternion.identity;
            var anim0 = p.GetComponentInChildren<CharacterAnimator>();
            if (anim0 != null) anim0.SetHelmet(true);
            s.SetRider(true);
            var v = s.GetComponent<ScooterVisuals>();
            if (v != null) v.Evaluate(1f, true);
            s.Body.isKinematic = true; // keep it still for the picture
            var anim = p.GetComponentInChildren<CharacterAnimator>();
            if (anim != null)
            {
                anim.scooter = s;
                anim.riding = true;
                anim.rideWeight = 1f;
                anim.Evaluate(0.02f);
            }
        }

        static void Shot(Camera cam, string dir, string name, Vector3 position, Vector3 target, float fov = 60f)
        {
            ShotTo(cam, Path.Combine(dir, name + ".png"), Width, Height, position, target, fov);
            Debug.Log("[Screenshots] " + name);
        }

        static void ShotTo(Camera cam, string file, int w, int h, Vector3 position, Vector3 target, float fov)
        {
            cam.transform.position = position;
            cam.transform.rotation = Quaternion.LookRotation(target - position, Vector3.up);
            cam.fieldOfView = fov;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render(); // warm-up: the first render can miss shadows, textures and reflections
            cam.Render();
            Save(rt, file, w, h);
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        static void Save(RenderTexture rt, string file, int w, int h)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
