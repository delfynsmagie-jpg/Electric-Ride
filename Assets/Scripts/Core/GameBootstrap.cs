using System.Collections;
using ElectricRide.Audio;
using ElectricRide.CameraSystem;
using ElectricRide.City;
using ElectricRide.Player;
using ElectricRide.Scooter;
using ElectricRide.UI;
using UnityEngine;

namespace ElectricRide.Core
{
    /// <summary>
    /// Entry point of the City scene. Shows the loading screen, loads the profile and the
    /// settings, then builds the city step by step, the player's scooter (with the settings
    /// saved from the phone app), the player, the camera, the HUD and the menus.
    /// </summary>
    public sealed partial class GameBootstrap : MonoBehaviour
    {
        public int citySeed = 1234;

        public PlayerController Player { get; private set; }
        public ScooterController StarterScooter { get; private set; }
        public Camera MainCamera { get; private set; }
        public bool Ready { get; private set; }
        public MenuManager Menus { get; private set; }

        CityBuilder.Result city;
        ReflectionProbe probe;
        AudioSource ambience;
        LoadingScreen loading;

        /// <summary>The running game (null in tests that build parts of it by hand).</summary>
        public static GameBootstrap Current { get; private set; }

        void Awake()
        {
            Current = this;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Time.fixedDeltaTime = 1f / 60f;
            GameSettings.Load().Apply();
            PlayerProfile.Load();
            GameHUD.EnsureEventSystem();
            loading = LoadingScreen.Create(Application.version);
        }

        IEnumerator Start()
        {
            // one frame so the loading screen is on screen before the heavy work starts
            yield return null;
            yield return BuildWorld();
        }

        IEnumerator BuildWorld()
        {
            Step(0.02f, "Lumière et ciel");
            EnvironmentSetup.CreateLighting();
            EnvironmentSetup.CreatePostProcessing();
            yield return null;

            bool done = false;
            yield return CityBuilder.BuildRoutine(citySeed, (p, label) => Step(0.05f + p * 0.8f, label), r => { city = r; done = true; });
            if (!done) Debug.LogError("[Boot] city routine did not finish");

            Step(0.86f, "Plan de la ville");
            yield return City.CityMap.Render(city);

            Step(0.88f, "Ta trottinette");
            yield return null;
            var profile = PlayerProfile.Ensure();
            var spec = ScooterCatalog.Get(profile.currentScooter) ?? ScooterCatalog.Starter;
            StarterScooter = ScooterFactory.Create(spec, city.scooterSpawn, city.scooterRotation);
            StarterScooter.ApplyTuning(profile.GetTuning(spec.id));
            ScooterParts.ApplyUpgrades(StarterScooter);
            StarterScooter.SetCondition(profile.GetCondition(spec.id));
            Player = PlayerController.Create(city.playerSpawn, city.playerRotation, ClothesCatalog.For(profile));

            Step(0.93f, "Caméra et commandes");
            yield return null;
            MainCamera = EnvironmentSetup.CreateCamera();
            var tpc = MainCamera.gameObject.AddComponent<ThirdPersonCamera>();
            tpc.player = Player;
            Player.cameraTransform = MainCamera.transform;
            MainCamera.transform.SetPositionAndRotation(city.playerSpawn + new Vector3(0f, 2.2f, -4f), Quaternion.Euler(12f, 0f, 0f));

            var hud = GameHUD.Create(Player, Application.version);
            MenuManager.ScooterSelected += SwapScooter;
            OwnerAccess.Changed += OnOwnerChanged;
            var menus = MenuManager.Create(hud, Player, () =>
            {
                if (Player.CurrentScooter != null) return Player.CurrentScooter;
                if (StarterScooter == null) return null;
                // the phone reaches the player's own scooter within 60 m
                return (StarterScooter.transform.position - Player.transform.position).sqrMagnitude < 3600f ? StarterScooter : null;
            });

            // GPS beacon, delivery jobs and the counters where the player talks to the staff
            City.WaypointBeacon.Create(Player);
            Missions.MissionBoard.Create(city, Player, citySeed + 17);
            Menus = menus;
            CreateShops(menus, hud);

            // radio (original tracks, keeps playing in the menus)
            RadioPlayer.Create();
            // seasons from the real date, weather changing by itself
            WeatherSystem.Create(MainCamera);

            ambience = new GameObject("CityAmbience").AddComponent<AudioSource>();
            ambience.clip = ProceduralAudio.CityAmbience();
            ambience.loop = true;
            ambience.spatialBlend = 0f;
            ambience.volume = 0.35f * GameSettings.Ensure().ambienceVolume;
            ambience.Play();
            GameSettings.Changed += () => { if (ambience != null) ambience.volume = 0.35f * GameSettings.Ensure().ambienceVolume; };

            // life without pedestrians: birds over the park and the woods, birdsong
            Birds.Create(new Vector3(-92f, 0f, 8f), 9, 11);
            Birds.Create(new Vector3(-88f, 0f, 155f), 7, 23);
            foreach (var spot in new[] { new Vector3(-92f, 4f, 8f), new Vector3(-88f, 4f, 155f), new Vector3(44f, 4f, 0f) })
            {
                var src = new GameObject("Birdsong").AddComponent<AudioSource>();
                src.transform.position = spot;
                src.clip = ProceduralAudio.Birdsong();
                src.loop = true;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 10f;
                src.maxDistance = 90f;
                src.volume = 0.5f * GameSettings.Ensure().ambienceVolume;
                src.time = Random.Range(0f, 7f);
                src.Play();
            }

            Step(0.97f, "Reflets");
            probe = EnvironmentSetup.CreateReflectionProbe(city.bounds);
            yield return null;
            yield return null;
            probe.RenderProbe();
            yield return null;
            Ready = true;
            if (loading != null) loading.Finish();
            // first launch: the player makes their character before riding
            if (!profile.characterCreated) menus.OpenCreator(true);
            StartCoroutine(AutoUpdateCheck());
        }

        /// <summary>At every launch: a newer version on GitHub is offered once the player is free.</summary>
        IEnumerator AutoUpdateCheck()
        {
            if (Application.isEditor) yield break;
            if (Application.platform != RuntimePlatform.Android && Application.platform != RuntimePlatform.WindowsPlayer) yield break;
            yield return new WaitForSecondsRealtime(2.5f);
            UpdateService.Info found = null;
            yield return UpdateService.Check(Application.version, AndroidUpdateInstaller.Supported, info => found = info);
            if (found == null || Menus == null) yield break;
            // not over the character creator or a shop: wait until the screen is free
            while (Menus.IsOpen) yield return new WaitForSecondsRealtime(1f);
            Menus.OpenUpdate(found);
        }

        /// <summary>
        /// The walk-in shops: what each counter opens, and the staff greeting the player.
        /// </summary>
        void CreateShops(MenuManager menus, GameHUD hud)
        {
            var director = ShopDirector.Create(city.shops, Player);
            director.SetAction("showroom", menus.OpenShowroom);
            director.SetAction("atelier", menus.OpenRepair);
            director.SetAction("custom", menus.OpenCustomLab);
            director.SetAction("clothes", menus.OpenClothes);
            director.SetAction("depot", menus.OpenMissions);
            director.SetAction("pets", menus.OpenPetShop);
            Pets.PetCompanion.Refresh(Player);
            ShopDirector.Entered += L =>
            {
                if (hud != null) hud.ShowSpeech(L.staffName + " · " + L.name, L.greeting);
            };
        }

        /// <summary>The garage put another scooter in service: it replaces the parked one.</summary>
        void SwapScooter(string id)
        {
            var spec = ScooterCatalog.Get(id);
            if (spec == null || (StarterScooter != null && StarterScooter.spec == spec)) return;
            if (Player != null && Player.CurrentScooter != null && Player.CurrentScooter == StarterScooter) return;
            Vector3 pos = StarterScooter != null ? StarterScooter.transform.position : city.scooterSpawn;
            Quaternion rot = StarterScooter != null ? Quaternion.Euler(0f, StarterScooter.transform.eulerAngles.y, 0f) : city.scooterRotation;
            if (StarterScooter != null) Destroy(StarterScooter.gameObject);
            StarterScooter = ScooterFactory.Create(spec, pos + Vector3.up * 0.05f, rot);
            StarterScooter.ApplyTuning(PlayerProfile.Ensure().GetTuning(spec.id));
            ScooterParts.ApplyUpgrades(StarterScooter);
            StarterScooter.SetCondition(PlayerProfile.Ensure().GetCondition(spec.id));
        }

        void Step(float progress, string label)
        {
            if (loading != null) loading.SetProgress(progress, label);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && PlayerProfile.Current != null) PlayerProfile.Current.Save();
        }

        void OnApplicationQuit()
        {
            if (PlayerProfile.Current != null) PlayerProfile.Current.Save();
        }
    }
}
