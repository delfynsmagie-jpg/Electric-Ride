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

            // 1. spawn: player standing next to the parked starter scooter
            var parked = ScooterFactory.Create(ScooterCatalog.Starter, city.scooterSpawn, city.scooterRotation, true, false);
            RefreshScooter(parked);
            var walker = PlayerController.Create(city.playerSpawn, Quaternion.Euler(0f, -20f, 0f), Outfit.Default);
            PoseWalk(walker, 1.6f);
            Shot(cam, dir, "01_depart", city.playerSpawn + new Vector3(1.8f, 1.9f, -4.2f), city.scooterSpawn + new Vector3(0f, 0.7f, 1f));

            // 2. riding on the avenue, camera behind like in game
            var ride = ScooterFactory.Create(ScooterCatalog.Starter, new Vector3(3.5f, 0f, 40f), Quaternion.identity, true, false);
            var rider = PlayerController.Create(new Vector3(3.5f, 0f, 40f), Quaternion.identity, Outfit.Default);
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

            // 5. plaza with fountain and terrace
            Shot(cam, dir, "05_place", new Vector3(18f, 3.2f, -26f), new Vector3(46f, 1.5f, 4f));

            // 6. the avenue from above
            Shot(cam, dir, "06_avenue", new Vector3(0f, 42f, -195f), new Vector3(0f, 0f, -20f), 55f);

            // 7. street level towards the towers
            Shot(cam, dir, "07_tours", new Vector3(6f, 1.7f, -70f), new Vector3(-40f, 25f, -10f), 62f);
            Debug.Log("[Screenshots] done: " + Path.GetFullPath(dir));
        }

        static void RefreshScooter(ScooterController s, bool lights = false)
        {
            var v = s.GetComponent<ScooterVisuals>();
            if (v != null) v.Evaluate(1f, true);
        }

        static void PoseWalk(PlayerController p, float speed)
        {
            var anim = p.GetComponent<HumanoidAnimator>();
            if (anim == null) return;
            anim.speed = speed;
            anim.Evaluate(0.21f);
        }

        static void Mount(PlayerController p, ScooterController s)
        {
            p.transform.SetParent(s.riderAnchor, false);
            p.transform.localPosition = Vector3.zero;
            p.transform.localRotation = Quaternion.identity;
            var rig = p.GetComponent<HumanoidRig>();
            if (rig != null) rig.SetHelmet(true);
            s.SetRider(true);
            var v = s.GetComponent<ScooterVisuals>();
            if (v != null) v.Evaluate(1f, true);
            s.Body.isKinematic = true; // keep it still for the picture
            var anim = p.GetComponent<HumanoidAnimator>();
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
            cam.transform.position = position;
            cam.transform.rotation = Quaternion.LookRotation(target - position, Vector3.up);
            cam.fieldOfView = fov;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render(); // warm-up: the first render can miss shadows, textures and reflections
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            Debug.Log("[Screenshots] " + name);
        }
    }
}
