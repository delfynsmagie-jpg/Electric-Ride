using ElectricRide.CameraSystem;
using ElectricRide.City;
using ElectricRide.Player;
using ElectricRide.Scooter;
using ElectricRide.UI;
using ElectricRide.Audio;
using UnityEngine;

namespace ElectricRide.Core
{
    /// <summary>
    /// Entry point of the City scene. Builds the environment, the district, the first
    /// scooter (Volt S1, 25 km/h), the player, the camera and the touch HUD.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        public int citySeed = 1234;

        public PlayerController Player { get; private set; }
        public ScooterController StarterScooter { get; private set; }
        public Camera MainCamera { get; private set; }

        CityBuilder.Result city;
        ReflectionProbe probe;
        int probeFrames;

        void Awake()
        {
            Screen.orientation = ScreenOrientation.AutoRotation;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            GraphicsQuality.ApplySaved();
            Time.fixedDeltaTime = 0.02f;
        }

        void Start()
        {
            BuildWorld();
        }

        public void BuildWorld()
        {
            EnvironmentSetup.CreateLighting();
            EnvironmentSetup.CreatePostProcessing();
            city = CityBuilder.Build(citySeed);

            StarterScooter = ScooterFactory.Create(ScooterCatalog.Starter, city.scooterSpawn, city.scooterRotation);
            Player = PlayerController.Create(city.playerSpawn, city.playerRotation, Outfit.Default);

            MainCamera = EnvironmentSetup.CreateCamera();
            var tpc = MainCamera.gameObject.AddComponent<ThirdPersonCamera>();
            tpc.player = Player;
            Player.cameraTransform = MainCamera.transform;
            MainCamera.transform.SetPositionAndRotation(city.playerSpawn + new Vector3(0f, 2.2f, -4f), Quaternion.Euler(12f, 0f, 0f));

            var hud = GameHUD.Create(Player, Application.version);
            hud.RespawnRequested += Respawn;

            var ambience = new GameObject("CityAmbience").AddComponent<AudioSource>();
            ambience.clip = ProceduralAudio.CityAmbience();
            ambience.loop = true;
            ambience.volume = 0.35f;
            ambience.spatialBlend = 0f;
            ambience.Play();

            probe = EnvironmentSetup.CreateReflectionProbe(city.bounds);
            probeFrames = 0;
        }

        void Update()
        {
            // render the reflection probe once the first frame (and the city) is drawn
            if (probe != null && probeFrames >= 0)
            {
                probeFrames++;
                if (probeFrames == 3)
                {
                    probe.RenderProbe();
                    probeFrames = -1;
                }
            }
        }

        void Respawn()
        {
            if (Player == null) return;
            if (StarterScooter != null)
            {
                Player.Respawn(city.playerSpawn, city.playerRotation);
                StarterScooter.Teleport(city.scooterSpawn, city.scooterRotation);
                StarterScooter.RefillBattery();
            }
            var tpc = MainCamera != null ? MainCamera.GetComponent<ThirdPersonCamera>() : null;
            if (tpc != null) tpc.SnapBehind();
        }
    }
}
