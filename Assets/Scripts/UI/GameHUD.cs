using ElectricRide.Core;
using ElectricRide.Player;
using ElectricRide.Scooter;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace ElectricRide.UI
{
    /// <summary>
    /// Landscape touch HUD: floating joystick on the left, driving buttons on the right,
    /// camera drag area, speedometer with battery and ride mode, contextual interaction
    /// button, respawn and FPS counter. Every visible button has a working action.
    /// Keyboard controls are merged in for testing in the editor.
    /// </summary>
    public sealed class GameHUD : MonoBehaviour
    {
        public PlayerController player;
        public System.Action RespawnRequested;

        VirtualJoystick joystick;
        HoldButton throttle, brake, wheelie, drift, interact, modeButton, respawn;
        Text interactLabel, speedText, unitText, batteryText, modeText, infoText, fpsText, hintText;
        Image batteryFill;
        RectTransform speedPanel, drivingGroup;
        float hintTimer = 9f;
        float fpsTimer;
        int fpsFrames;

        public static GameHUD Create(PlayerController player, string version)
        {
            EnsureEventSystem();
            var go = new GameObject("HUD");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.6f;
            go.AddComponent<GraphicRaycaster>();
            var hud = go.AddComponent<GameHUD>();
            hud.player = player;
            hud.Build(version);
            return hud;
        }

        static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            var module = es.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        void Build(string version)
        {
            var safe = UIFactory.Stretch("SafeArea", transform);
            safe.gameObject.AddComponent<SafeArea>();

            // camera look area: right 58% of the screen, behind the buttons
            var look = UIFactory.NewRect("LookArea", safe, new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, Vector2.zero);
            look.anchorMin = new Vector2(0.42f, 0f);
            look.anchorMax = new Vector2(1f, 1f);
            look.offsetMin = look.offsetMax = Vector2.zero;
            UIFactory.AddImage(look, null, new Color(0f, 0f, 0f, 0f));
            look.gameObject.AddComponent<TouchLookArea>();

            // joystick zone: left 42%, lower 75%
            var zone = UIFactory.NewRect("JoystickZone", safe, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            zone.anchorMin = Vector2.zero;
            zone.anchorMax = new Vector2(0.42f, 0.75f);
            zone.offsetMin = zone.offsetMax = Vector2.zero;
            UIFactory.AddImage(zone, null, new Color(0f, 0f, 0f, 0f));
            var baseRt = UIFactory.NewRect("Base", zone, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(260f, 250f), new Vector2(300f, 300f));
            UIFactory.AddImage(baseRt, UIFactory.Circle, new Color(0f, 0f, 0f, 0.28f), false);
            var baseRing = UIFactory.Stretch("Ring", baseRt);
            UIFactory.AddImage(baseRing, UIFactory.Ring, new Color(1f, 1f, 1f, 0.5f), false);
            var knob = UIFactory.NewRect("Knob", baseRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130f, 130f));
            UIFactory.AddImage(knob, UIFactory.Circle, new Color(1f, 1f, 1f, 0.8f), false);
            joystick = zone.gameObject.AddComponent<VirtualJoystick>();
            joystick.baseRect = baseRt;
            joystick.knob = knob;
            joystick.radius = 120f;

            // driving buttons (bottom right)
            drivingGroup = UIFactory.Stretch("Driving", safe);
            var br = new Vector2(1f, 0f);
            throttle = UIFactory.RoundButton(drivingGroup, "Throttle", "ACCÉLÉRER", br, new Vector2(-175f, 215f), 230f, UIFactory.Accent, 28);
            brake = UIFactory.RoundButton(drivingGroup, "Brake", "FREIN", br, new Vector2(-430f, 140f), 190f, new Color(1f, 0.3f, 0.25f), 30);
            wheelie = UIFactory.RoundButton(drivingGroup, "Wheelie", "WHEELING", br, new Vector2(-120f, 460f), 140f, new Color(1f, 0.78f, 0.2f), 20);
            drift = UIFactory.RoundButton(drivingGroup, "Drift", "DÉRAPAGE", br, new Vector2(-305f, 400f), 140f, new Color(0.35f, 0.7f, 1f), 20);

            // contextual interaction (mount / dismount)
            interact = UIFactory.PillButton(safe, "Interact", "MONTER", br, new Vector2(-330f, 610f), new Vector2(360f, 96f), 32);
            interactLabel = interact.GetComponentInChildren<Text>();
            interact.Pressed += InputHub.RequestInteract;

            // speedometer (bottom centre)
            speedPanel = UIFactory.NewRect("Speedometer", safe, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(380f, 170f));
            UIFactory.AddImage(speedPanel, UIFactory.Rounded, UIFactory.Panel, false);
            var speedRt = UIFactory.NewRect("Speed", speedPanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-30f, -10f), new Vector2(200f, 100f));
            speedText = UIFactory.Label(speedRt, "0", 84, Color.white);
            var unitRt = UIFactory.NewRect("Unit", speedPanel, new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(72f, -48f), new Vector2(100f, 40f));
            unitText = UIFactory.Label(unitRt, "km/h", 26, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleLeft);
            var batBg = UIFactory.NewRect("BatteryBg", speedPanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-40f, 26f), new Vector2(220f, 16f));
            UIFactory.AddImage(batBg, UIFactory.Rounded, new Color(1f, 1f, 1f, 0.18f), false);
            var batFill = UIFactory.NewRect("BatteryFill", batBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(220f, 16f));
            batteryFill = UIFactory.AddImage(batFill, UIFactory.Rounded, UIFactory.Accent, false);
            var batTxtRt = UIFactory.NewRect("BatteryText", speedPanel, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(80f, 14f), new Vector2(90f, 40f));
            batteryText = UIFactory.Label(batTxtRt, "100%", 24, Color.white, TextAnchor.MiddleLeft);
            // ride mode chip (tap to cycle)
            modeButton = UIFactory.PillButton(safe, "Mode", "SPORT", new Vector2(0.5f, 0f), new Vector2(260f, 70f), new Vector2(150f, 64f), 24);
            modeText = modeButton.GetComponentInChildren<Text>();
            modeButton.Pressed += CycleMode;

            // top bar
            var infoRt = UIFactory.NewRect("Info", safe, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(900f, 50f));
            infoText = UIFactory.Label(infoRt, "", 30, Color.white);
            var fpsRt = UIFactory.NewRect("Fps", safe, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(520f, 40f));
            fpsText = UIFactory.Label(fpsRt, "", 22, new Color(1f, 1f, 1f, 0.7f), TextAnchor.UpperLeft, FontStyle.Normal);
            fpsText.text = "Electric Ride " + version;
            respawn = UIFactory.PillButton(safe, "Respawn", "REPLACER", new Vector2(1f, 1f), new Vector2(-120f, -50f), new Vector2(200f, 64f), 22);
            respawn.Pressed += () => RespawnRequested?.Invoke();
            var hintRt = UIFactory.NewRect("Hint", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(1100f, 60f));
            hintText = UIFactory.Label(hintRt, "Approche-toi de la trottinette et appuie sur MONTER", 34, Color.white);
        }

        void CycleMode()
        {
            var s = player != null ? player.CurrentScooter : null;
            if (s == null) return;
            s.rideMode = s.rideMode == RideMode.Eco ? RideMode.Drive : s.rideMode == RideMode.Drive ? RideMode.Sport : RideMode.Eco;
        }

        void Update()
        {
            ReadInputs();
            RefreshVisibility();
            RefreshTexts();
        }

        void ReadInputs()
        {
            Vector2 move = joystick != null ? joystick.Value : Vector2.zero;
            bool thr = throttle != null && throttle.IsHeld && throttle.gameObject.activeInHierarchy;
            bool brk = brake != null && brake.IsHeld && brake.gameObject.activeInHierarchy;
            bool whl = wheelie != null && wheelie.IsHeld && wheelie.gameObject.activeInHierarchy;
            bool dft = drift != null && drift.IsHeld && drift.gameObject.activeInHierarchy;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                Vector2 k = Vector2.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) k.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) k.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) k.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) k.x -= 1f;
                if (k != Vector2.zero && move.sqrMagnitude < 0.01f) move = Vector2.ClampMagnitude(k, 1f) * (kb.leftShiftKey.isPressed ? 1f : 0.7f);
                thr |= kb.spaceKey.isPressed;
                brk |= kb.bKey.isPressed;
                whl |= kb.qKey.isPressed;
                dft |= kb.leftCtrlKey.isPressed;
                if (kb.eKey.wasPressedThisFrame) InputHub.RequestInteract();
                if (kb.mKey.wasPressedThisFrame) CycleMode();
            }
#endif
            InputHub.Move = move;
            InputHub.Throttle = thr;
            InputHub.Brake = brk;
            InputHub.Wheelie = whl;
            InputHub.Drift = dft;
        }

        void RefreshVisibility()
        {
            if (player == null) return;
            bool riding = player.State == PlayerState.Riding;
            bool onFoot = player.State == PlayerState.OnFoot;
            SetActive(drivingGroup, riding);
            SetActive(speedPanel, riding);
            SetActive(modeButton, riding);
            bool canMount = onFoot && player.NearbyScooter != null;
            SetActive(interact, canMount || riding);
            if (interactLabel != null) interactLabel.text = riding ? "DESCENDRE" : "MONTER";
            if (hintText != null)
            {
                hintTimer -= Time.deltaTime;
                if (riding) hintText.text = "Joystick : tourner   ·   ACCÉLÉRER / FREIN à droite";
                bool show = hintTimer > 0f || (onFoot && player.NearbyScooter == null && Time.timeSinceLevelLoad < 40f);
                hintText.enabled = show;
            }
        }

        static void SetActive(Component c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
        }

        void RefreshTexts()
        {
            fpsFrames++;
            fpsTimer += Time.unscaledDeltaTime;
            if (fpsTimer >= 0.5f)
            {
                fpsText.text = $"Electric Ride {Application.version} · {Mathf.RoundToInt(fpsFrames / fpsTimer)} FPS";
                fpsFrames = 0;
                fpsTimer = 0f;
            }
            var s = player != null ? player.CurrentScooter : null;
            if (s != null && player.State == PlayerState.Riding)
            {
                speedText.text = Mathf.RoundToInt(s.SpeedKmh).ToString();
                float bat = s.BatteryPercent;
                batteryText.text = Mathf.RoundToInt(bat) + "%";
                var size = ((RectTransform)batteryFill.transform).sizeDelta;
                size.x = 220f * Mathf.Clamp01(bat / 100f);
                ((RectTransform)batteryFill.transform).sizeDelta = size;
                batteryFill.color = bat > 20f ? UIFactory.Accent : new Color(1f, 0.35f, 0.25f);
                string mode = s.rideMode == RideMode.Eco ? "ECO" : s.rideMode == RideMode.Drive ? "DRIVE" : "SPORT";
                modeText.text = mode;
                infoText.text = $"{s.spec.displayName}  ·  max {Mathf.RoundToInt(s.CurrentLimitKmh)} km/h  ·  {s.TripMeters / 1000f:0.00} km";
            }
            else if (player != null && player.NearbyScooter != null)
            {
                infoText.text = player.NearbyScooter.spec.displayName + " · " + Mathf.RoundToInt(player.NearbyScooter.spec.topSpeedKmh) + " km/h";
            }
            else infoText.text = "";
        }
    }
}
