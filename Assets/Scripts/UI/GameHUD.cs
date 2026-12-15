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
    /// Landscape touch HUD. Left: floating joystick (push forward to accelerate, pull back
    /// to brake, sideways to steer). Right: FREIN and WHEELING. Top left: wallet and level,
    /// then the scooter card (name, category, battery). Top right: phone, profile and
    /// settings. Bottom centre: speedometer and ride mode. Every visible button works.
    /// Keyboard controls are merged in for testing in the editor.
    /// </summary>
    public sealed class GameHUD : MonoBehaviour
    {
        public PlayerController player;
        public System.Action ProfileRequested, SettingsRequested, PhoneRequested, GarageRequested;

        VirtualJoystick joystick;
        HoldButton brake, wheelie, interact, modeButton;
        Text interactLabel, speedText, modeText, fpsText, hintText;
        Text moneyText, levelText, scooterName, scooterInfo, scooterBattery;
        Image batteryFill, xpFill;
        RectTransform speedPanel, drivingGroup, scooterCard;
        MiniMap miniMap;
        float hintTimer = 10f;
        float fpsTimer;
        int fpsFrames;
        int shownMoney = int.MinValue, shownXp = int.MinValue;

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

        public static void EnsureEventSystem()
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

        static Texture2D Icon(string name) => Resources.Load<Texture2D>("ElectricRide/Art/ui_" + name);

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

            // joystick zone: left 42%, lower 72%
            var zone = UIFactory.NewRect("JoystickZone", safe, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            zone.anchorMin = Vector2.zero;
            zone.anchorMax = new Vector2(0.42f, 0.72f);
            zone.offsetMin = zone.offsetMax = Vector2.zero;
            UIFactory.AddImage(zone, null, new Color(0f, 0f, 0f, 0f));
            var baseRt = UIFactory.NewRect("Base", zone, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(260f, 250f), new Vector2(300f, 300f));
            UIFactory.AddImage(baseRt, UIFactory.Circle, new Color(0f, 0f, 0f, 0.28f), false);
            var baseRing = UIFactory.Stretch("Ring", baseRt);
            UIFactory.AddImage(baseRing, UIFactory.Ring, new Color(1f, 1f, 1f, 0.5f), false);
            var knob = UIFactory.NewRect("Knob", baseRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130f, 130f));
            UIFactory.AddImage(knob, UIFactory.Circle, new Color(1f, 1f, 1f, 0.85f), false);
            joystick = zone.gameObject.AddComponent<VirtualJoystick>();
            joystick.baseRect = baseRt;
            joystick.knob = knob;
            joystick.radius = 120f;
#if UNITY_STANDALONE
            // computer: keyboard, mouse or gamepad, no on-screen stick
            baseRt.gameObject.SetActive(false);
#endif

            // driving buttons (bottom right): brake and wheelie only, throttle is on the joystick
            drivingGroup = UIFactory.Stretch("Driving", safe);
            var br = new Vector2(1f, 0f);
            brake = UIFactory.RoundButton(drivingGroup, "Brake", "FREIN", br, new Vector2(-200f, 190f), 240f, new Color(1f, 0.3f, 0.25f), 34);
            wheelie = UIFactory.RoundButton(drivingGroup, "Wheelie", "WHEELING", br, new Vector2(-430f, 120f), 160f, new Color(1f, 0.78f, 0.2f), 22);

            // contextual interaction (mount / dismount)
            interact = UIFactory.PillButton(safe, "Interact", "MONTER", br, new Vector2(-250f, 420f), new Vector2(330f, 92f), 32);
            interactLabel = interact.GetComponentInChildren<Text>();
            interact.Pressed += InputHub.RequestInteract;

            BuildWallet(safe);
            BuildScooterCard(safe);
            BuildTopRight(safe);
            BuildSpeedometer(safe);
            miniMap = MiniMap.Create(safe, player);

            var fpsRt = UIFactory.NewRect("Fps", safe, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(520f, 36f));
            fpsText = UIFactory.Label(fpsRt, "", 22, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleCenter, FontStyle.Normal);
            var hintRt = UIFactory.NewRect("Hint", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(1100f, 60f));
            hintText = UIFactory.Label(hintRt, "Approche-toi de la trottinette et appuie sur MONTER", 32, Color.white);
        }

        void BuildWallet(RectTransform safe)
        {
            var card = UIFactory.NewRect("Wallet", safe, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(360f, 110f));
            UIFactory.AddImage(card, UIFactory.Rounded, UIFactory.Panel, false);
            var coin = UIFactory.NewRect("Coin", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 14f), new Vector2(56f, 56f));
            var coinImg = coin.gameObject.AddComponent<RawImage>();
            coinImg.texture = Icon("coin");
            coinImg.color = new Color(1f, 0.82f, 0.25f);
            coinImg.raycastTarget = false;
            var moneyRt = UIFactory.NewRect("Money", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(88f, 14f), new Vector2(260f, 56f));
            moneyText = UIFactory.Label(moneyRt, "", 40, Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            var lvlRt = UIFactory.NewRect("Level", card, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 12f), new Vector2(110f, 28f));
            levelText = UIFactory.Label(lvlRt, "", 20, UIFactory.Accent, TextAnchor.MiddleLeft);
            var xpBg = UIFactory.NewRect("XpBg", card, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(118f, 22f), new Vector2(220f, 10f));
            UIFactory.AddImage(xpBg, UIFactory.RoundedSmall, new Color(1f, 1f, 1f, 0.15f), false);
            var xp = UIFactory.NewRect("XpFill", xpBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 10f));
            xpFill = UIFactory.AddImage(xp, UIFactory.RoundedSmall, UIFactory.Accent, false);
        }

        void BuildScooterCard(RectTransform safe)
        {
            scooterCard = UIFactory.NewRect("ScooterCard", safe, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -146f), new Vector2(360f, 128f));
            UIFactory.AddImage(scooterCard, UIFactory.Rounded, UIFactory.Panel, false);
            var accent = UIFactory.NewRect("Accent", scooterCard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(6f, 96f));
            UIFactory.AddImage(accent, UIFactory.RoundedSmall, UIFactory.Accent, false);
            var nameRt = UIFactory.NewRect("Name", scooterCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -12f), new Vector2(320f, 40f));
            scooterName = UIFactory.Label(nameRt, "", 30, Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            var infoRt = UIFactory.NewRect("Info", scooterCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -52f), new Vector2(320f, 30f));
            scooterInfo = UIFactory.Label(infoRt, "", 19, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Normal);
            var batIcon = UIFactory.NewRect("BatteryIcon", scooterCard, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(26f, 14f), new Vector2(36f, 36f));
            var bi = batIcon.gameObject.AddComponent<RawImage>();
            bi.texture = Icon("battery");
            bi.raycastTarget = false;
            var batBg = UIFactory.NewRect("BatteryBg", scooterCard, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(70f, 27f), new Vector2(190f, 12f));
            UIFactory.AddImage(batBg, UIFactory.RoundedSmall, new Color(1f, 1f, 1f, 0.15f), false);
            var bf = UIFactory.NewRect("BatteryFill", batBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(190f, 12f));
            batteryFill = UIFactory.AddImage(bf, UIFactory.RoundedSmall, UIFactory.Accent, false);
            var batTxt = UIFactory.NewRect("BatteryText", scooterCard, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(272f, 15f), new Vector2(80f, 36f));
            scooterBattery = UIFactory.Label(batTxt, "", 22, Color.white, TextAnchor.MiddleLeft);
        }

        void BuildTopRight(RectTransform safe)
        {
            string[] icons = { "settings", "profile", "phone", "garage" };
            string[] names = { "Settings", "Profile", "Phone", "Garage" };
            for (int i = 0; i < icons.Length; i++)
            {
                var rt = UIFactory.NewRect(names[i], safe, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-70f - i * 112f, -70f), new Vector2(96f, 96f));
                var bg = UIFactory.AddImage(rt, UIFactory.Circle, UIFactory.Panel);
                var iconRt = UIFactory.NewRect("Icon", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50f, 50f));
                var img = iconRt.gameObject.AddComponent<RawImage>();
                img.texture = Icon(icons[i]);
                img.raycastTarget = false;
                var btn = rt.gameObject.AddComponent<HoldButton>();
                btn.visual = bg;
                btn.idle = UIFactory.Panel;
                btn.held = new Color(UIFactory.Accent.r, UIFactory.Accent.g, UIFactory.Accent.b, 0.85f);
                int index = i;
                btn.Pressed += () =>
                {
                    if (index == 0) SettingsRequested?.Invoke();
                    else if (index == 1) ProfileRequested?.Invoke();
                    else if (index == 2) PhoneRequested?.Invoke();
                    else GarageRequested?.Invoke();
                };
            }
        }

        void BuildSpeedometer(RectTransform safe)
        {
            speedPanel = UIFactory.NewRect("Speedometer", safe, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(300f, 150f));
            UIFactory.AddImage(speedPanel, UIFactory.Rounded, UIFactory.Panel, false);
            var speedRt = UIFactory.NewRect("Speed", speedPanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(260f, 100f));
            speedText = UIFactory.Label(speedRt, "0", 86, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            var unitRt = UIFactory.NewRect("Unit", speedPanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(200f, 34f));
            UIFactory.Label(unitRt, "km/h", 24, UIFactory.TextDim, TextAnchor.MiddleCenter, FontStyle.Italic);
            // ride mode chip (tap to cycle)
            modeButton = UIFactory.PillButton(safe, "Mode", "SPORT", new Vector2(0.5f, 0f), new Vector2(240f, 62f), new Vector2(150f, 60f), 24);
            modeText = modeButton.GetComponentInChildren<Text>();
            modeButton.Pressed += CycleMode;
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
            bool thr = false;
            bool brk = brake != null && brake.IsHeld && brake.gameObject.activeInHierarchy;
            bool whl = wheelie != null && wheelie.IsHeld && wheelie.gameObject.activeInHierarchy;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                Vector2 k = Vector2.zero;
                // physical keys: WASD on QWERTY is ZQSD on a French AZERTY keyboard
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) k.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) k.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) k.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) k.x -= 1f;
                if (k != Vector2.zero && move.sqrMagnitude < 0.01f) move = Vector2.ClampMagnitude(k, 1f) * (kb.leftShiftKey.isPressed ? 1f : 0.7f);
                thr = kb.spaceKey.isPressed;
                brk |= kb.bKey.isPressed;
                whl |= kb.qKey.isPressed;
                if (kb.eKey.wasPressedThisFrame) InputHub.RequestInteract();
                if (kb.mKey.wasPressedThisFrame) CycleMode();
                if (kb.gKey.wasPressedThisFrame) GarageRequested?.Invoke();
                if (kb.tabKey.wasPressedThisFrame) PhoneRequested?.Invoke();
            }
            // PC: hold the right mouse button to look around
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed) InputHub.AddLook(mouse.delta.ReadValue());
            // gamepad: left stick, RT throttle, LT brake, A get on/off, X wheelie, Y ride mode, right stick camera
            var pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 ls = pad.leftStick.ReadValue();
                float rt = pad.rightTrigger.ReadValue(), lt = pad.leftTrigger.ReadValue();
                if (move.sqrMagnitude < 0.01f)
                {
                    if (ls.sqrMagnitude > 0.02f) move = ls;
                    if (rt > 0.05f) move.y = Mathf.Max(move.y, 0.15f + 0.55f * rt);
                }
                brk |= lt > 0.3f;
                whl |= pad.buttonWest.isPressed;
                if (pad.buttonSouth.wasPressedThisFrame) InputHub.RequestInteract();
                if (pad.buttonNorth.wasPressedThisFrame) CycleMode();
                Vector2 rs = pad.rightStick.ReadValue();
                if (rs.sqrMagnitude > 0.02f) InputHub.AddLook(rs * 900f * Time.unscaledDeltaTime);
            }
#endif
            InputHub.Move = move;
            InputHub.Throttle = thr;
            InputHub.Brake = brk;
            InputHub.Wheelie = whl;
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
            SetActive(scooterCard, player.CurrentScooter != null || player.NearbyScooter != null);
            if (interactLabel != null) interactLabel.text = riding ? "DESCENDRE" : "MONTER";
            if (hintText != null)
            {
                hintTimer -= Time.deltaTime;
#if UNITY_STANDALONE
                if (riding) hintText.text = "Z/W accélérer · S freiner · Q/D tourner · A wheeling · E descendre · G garage";
                else if (hintTimer > 9.5f) hintText.text = "Approche-toi de la trottinette et appuie sur E · clic droit pour regarder";
#else
                if (riding) hintText.text = "Joystick : avant = accélérer · arrière = freiner · côtés = tourner";
#endif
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
            var settings = GameSettings.Ensure();
            fpsFrames++;
            fpsTimer += Time.unscaledDeltaTime;
            if (fpsTimer >= 0.5f)
            {
                fpsText.text = settings.showFps ? $"{Mathf.RoundToInt(fpsFrames / fpsTimer)} FPS · v{Application.version}" : "";
                fpsFrames = 0;
                fpsTimer = 0f;
            }

            var profile = PlayerProfile.Ensure();
            if (profile.money != shownMoney)
            {
                shownMoney = profile.money;
                moneyText.text = PlayerProfile.FormatMoney(profile.money);
            }
            if (profile.xp != shownXp)
            {
                shownXp = profile.xp;
                profile.LevelProgress(out int inLevel, out int needed);
                levelText.text = "NIV. " + profile.level;
                ((RectTransform)xpFill.transform).sizeDelta = new Vector2(220f * Mathf.Clamp01(inLevel / (float)Mathf.Max(1, needed)), 10f);
            }

            var s = player != null ? (player.CurrentScooter != null ? player.CurrentScooter : player.NearbyScooter) : null;
            if (s != null && s.spec != null)
            {
                scooterName.text = s.spec.displayName;
                bool riding = player.State == PlayerState.Riding && player.CurrentScooter == s;
                scooterInfo.text = riding
                    ? $"Cat. {s.spec.category} · max {Mathf.RoundToInt(s.CurrentLimitKmh)} km/h · autonomie {Mathf.RoundToInt(s.EstimatedRangeKm)} km"
                    : $"Catégorie {s.spec.category} · {Mathf.RoundToInt(s.spec.topSpeedKmh)} km/h max";
                float bat = s.BatteryPercent;
                scooterBattery.text = Mathf.RoundToInt(bat) + "%";
                ((RectTransform)batteryFill.transform).sizeDelta = new Vector2(190f * Mathf.Clamp01(bat / 100f), 12f);
                batteryFill.color = bat > 20f ? UIFactory.Accent : new Color(1f, 0.35f, 0.25f);
            }
            var cur = player != null ? player.CurrentScooter : null;
            if (cur != null && player.State == PlayerState.Riding)
            {
                speedText.text = Mathf.RoundToInt(cur.SpeedKmh).ToString();
                modeText.text = cur.rideMode == RideMode.Eco ? "ECO" : cur.rideMode == RideMode.Drive ? "DRIVE" : "SPORT";
            }
        }
    }
}
