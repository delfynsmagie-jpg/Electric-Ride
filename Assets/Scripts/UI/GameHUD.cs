using ElectricRide.Core;
using ElectricRide.Missions;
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
        public System.Action ProfileRequested, SettingsRequested, PhoneRequested;

        VirtualJoystick joystick;
        HoldButton brake, wheelie, interact, modeButton, ledButton, action;
        RectTransform actionGroup;
        Image staminaRing;
        float actionDownAt = -1f;
        bool actionWasHeld;
        const float TapMax = 0.22f;
        Text interactLabel, speedText, modeText, ledText, fpsText, hintText;
        bool ledShown = true;
        Text moneyText, levelText, scooterName, scooterInfo, scooterBattery;
        Image batteryFill, xpFill;
        RectTransform speedPanel, drivingGroup, scooterCard;
        MiniMap miniMap;
        RectTransform navPanel, toastPanel, navArrow, speechPanel;
        Image navDot;
        Text navLabel, navInfo, toastText, speechWho, speechText;
        float toastTimer, speechTimer;
        Interactable nearInteractable;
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

            // on foot: tap = jump, hold = sprint; the ring around it is the energy bar
            actionGroup = UIFactory.Stretch("OnFoot", safe);
            action = UIFactory.RoundButton(actionGroup, "Action", "", br, new Vector2(-200f, 190f), 220f, new Color(0.24f, 0.86f, 0.52f), 22);
            var actionIcon = UIFactory.NewRect("Icon", action.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(104f, 104f));
            var ai = actionIcon.gameObject.AddComponent<RawImage>();
            ai.texture = Icon("sprint");
            ai.raycastTarget = false;
            var capRt = UIFactory.NewRect("Caption", action.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(200f, 30f));
            UIFactory.Label(capRt, "SAUT · SPRINT", 19, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            var ringRt = UIFactory.NewRect("Energy", action.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(262f, 262f));
            staminaRing = UIFactory.AddImage(ringRt, UIFactory.Ring, UIFactory.Accent, false);
            staminaRing.type = Image.Type.Filled;
            staminaRing.fillMethod = Image.FillMethod.Radial360;
            staminaRing.fillOrigin = (int)Image.Origin360.Top;
            staminaRing.fillClockwise = false;
            action.Pressed += () => { actionDownAt = Time.unscaledTime; };

            // contextual interaction (mount / dismount)
            interact = UIFactory.PillButton(safe, "Interact", "MONTER", br, new Vector2(-250f, 420f), new Vector2(330f, 92f), 32);
            interactLabel = interact.GetComponentInChildren<Text>();
            if (interactLabel != null)
            {
                // long counter words (PERSONNALISER) shrink to fit the button
                interactLabel.resizeTextForBestFit = true;
                interactLabel.resizeTextMinSize = 18;
                interactLabel.resizeTextMaxSize = 32;
            }
            interact.Pressed += Interact;

            BuildWallet(safe);
            BuildScooterCard(safe);
            BuildRadio(safe);
            BuildTopRight(safe);
            BuildSpeedometer(safe);
            miniMap = MiniMap.Create(safe, player);
            BuildNavigation(safe);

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

        // ------------------------------------------------------------------ radio chip

        RectTransform radioChip;
        Text radioText;
        readonly RectTransform[] radioBars = new RectTransform[3];
        float radioShow, radioWidth = 360f;

        /// <summary>
        /// Small radio chip under the scooter card: three bars dancing while music plays, the
        /// station and the track. Tap = next station (Électro, Chill, Hip-hop, Rock, off).
        /// It is wide for a few seconds when a track starts, then shows the station only.
        /// </summary>
        void BuildRadio(RectTransform safe)
        {
            radioChip = UIFactory.NewRect("Radio", safe, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -288f), new Vector2(360f, 54f));
            var bg = UIFactory.AddImage(radioChip, UIFactory.RoundedSmall, UIFactory.Panel);
            for (int i = 0; i < 3; i++)
            {
                radioBars[i] = UIFactory.NewRect("Bar" + i, radioChip, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(24f + i * 11f, 0f), new Vector2(7f, 20f));
                UIFactory.AddImage(radioBars[i], UIFactory.RoundedSmall, UIFactory.Accent, false);
            }
            var textRt = UIFactory.NewRect("Text", radioChip, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(62f, 0f), new Vector2(286f, 40f));
            radioText = UIFactory.Label(textRt, "", 20, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            radioText.horizontalOverflow = HorizontalWrapMode.Overflow;
            var btn = radioChip.gameObject.AddComponent<HoldButton>();
            btn.visual = bg;
            btn.idle = UIFactory.Panel;
            btn.held = new Color(UIFactory.Accent.r, UIFactory.Accent.g, UIFactory.Accent.b, 0.6f);
            btn.Pressed += NextStation;
            Audio.RadioPlayer.TrackStarted += OnTrack;

            // weather and temperature, under the radio
            var wRt = UIFactory.NewRect("Weather", safe, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -350f), new Vector2(300f, 44f));
            UIFactory.AddImage(wRt, UIFactory.RoundedSmall, new Color(0f, 0f, 0f, 0.32f), false);
            var wtRt = UIFactory.NewRect("Text", wRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(280f, 36f));
            weatherText = UIFactory.Label(wtRt, "", 19, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            weatherChip = wRt;
        }

        RectTransform weatherChip;
        Text weatherText;
        string weatherShown;

        void RefreshWeather()
        {
            var w = WeatherSystem.Current;
            if (weatherChip == null) return;
            weatherChip.gameObject.SetActive(w != null);
            if (w == null) return;
            string t = Mathf.RoundToInt(w.temperature) + "°C  ·  " + WeatherSystem.KindName(w.kind) + "  ·  " + WeatherSystem.SeasonName(w.season);
            if (t == weatherShown) return;
            weatherShown = t;
            weatherText.text = t;
            weatherText.color = w.temperature <= 3f ? new Color(0.65f, 0.85f, 1f) : w.temperature >= 27f ? new Color(1f, 0.72f, 0.4f) : Color.white;
        }

        void OnTrack(int station, string title) => radioShow = 6f;

        void NextStation()
        {
            var s = GameSettings.Ensure();
            s.radioStation = (s.radioStation + 1) % Audio.RadioPlayer.StationNames.Length;
            s.radioTrack = 0;
            s.Save();
            radioShow = 6f;
        }

        void RefreshRadio()
        {
            if (radioChip == null) return;
            var radio = Audio.RadioPlayer.Current;
            int st = radio != null ? radio.Station : 0;
            bool on = st > 0;
            radioShow -= Time.unscaledDeltaTime;
            bool wide = radioShow > 0f;
            string name = Audio.RadioPlayer.StationLongNames[Mathf.Clamp(st, 0, Audio.RadioPlayer.StationLongNames.Length - 1)];
            string text = on && wide && radio.NowPlaying.Length > 0 ? name + "  ·  " + radio.NowPlaying : on ? name : "Radio éteinte · touche pour allumer";
            if (text != radioText.text)
            {
                radioText.text = text;
                radioText.color = on ? Color.white : UIFactory.TextDim;
                radioWidth = Mathf.Clamp(radioText.preferredWidth + 82f, 200f, 560f);
            }
            float w = radioWidth;
            var size = radioChip.sizeDelta;
            size.x = Mathf.Lerp(size.x, w, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            radioChip.sizeDelta = size;
            float time = Time.unscaledTime;
            for (int i = 0; i < 3; i++)
            {
                float h = on ? 8f + 16f * Mathf.Abs(Mathf.Sin(time * (3.1f + i * 1.7f) + i * 1.3f)) : 6f;
                radioBars[i].sizeDelta = new Vector2(7f, h);
            }
        }

        void BuildTopRight(RectTransform safe)
        {
            string[] icons = { "settings", "profile", "phone" };
            string[] names = { "Settings", "Profile", "Phone" };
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
                    else PhoneRequested?.Invoke();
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
            // stem LED switch (big models only), on the other side of the speedometer
            ledButton = UIFactory.PillButton(safe, "Leds", "LED ON", new Vector2(0.5f, 0f), new Vector2(-240f, 62f), new Vector2(150f, 60f), 24);
            ledText = ledButton.GetComponentInChildren<Text>();
            ledButton.Pressed += ToggleLeds;
        }

        /// <summary>Switches the stem LEDs of the current scooter and keeps the choice in the save.</summary>
        void ToggleLeds()
        {
            var s = player != null ? player.CurrentScooter : null;
            if (s == null || !s.HasStemLeds) return;
            s.ToggleStemLeds();
            var profile = PlayerProfile.Ensure();
            profile.SetTuning(s.GetTuning());
            profile.Save();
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
            RefreshRadio();
            RefreshWeather();
            RefreshTexts();
            RefreshNavigation();
        }

        void ReadInputs()
        {
            Vector2 move = joystick != null ? joystick.Value : Vector2.zero;
            bool fromTouch = move.sqrMagnitude > 0.0001f;
            bool thr = false;
            bool brk = brake != null && brake.IsHeld && brake.gameObject.activeInHierarchy;
            bool whl = wheelie != null && wheelie.IsHeld && wheelie.gameObject.activeInHierarchy;
            // action button: a short tap jumps (on release), holding it sprints
            bool sprint = false;
            bool actionHeld = action != null && action.IsHeld && action.gameObject.activeInHierarchy;
            if (actionHeld && actionDownAt >= 0f && Time.unscaledTime - actionDownAt > TapMax) sprint = true;
            if (!actionHeld && actionWasHeld && actionDownAt >= 0f)
            {
                if (Time.unscaledTime - actionDownAt <= TapMax) InputHub.RequestJump();
                actionDownAt = -1f;
            }
            actionWasHeld = actionHeld;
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
                bool onFoot = player != null && player.State == PlayerState.OnFoot;
                if (k != Vector2.zero && move.sqrMagnitude < 0.01f) move = Vector2.ClampMagnitude(k, 1f) * (onFoot ? 1f : kb.leftShiftKey.isPressed ? 1f : 0.7f);
                thr = kb.spaceKey.isPressed && !onFoot;
                // on foot: Shift sprints, Space jumps
                if (onFoot) sprint |= kb.leftShiftKey.isPressed;
                if (onFoot && kb.spaceKey.wasPressedThisFrame) InputHub.RequestJump();
                brk |= kb.bKey.isPressed;
                whl |= kb.qKey.isPressed;
                if (kb.eKey.wasPressedThisFrame) Interact();
                if (kb.mKey.wasPressedThisFrame) CycleMode();
                if (kb.lKey.wasPressedThisFrame) ToggleLeds();
                if (kb.rKey.wasPressedThisFrame) NextStation();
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
                sprint |= pad.leftShoulder.isPressed || pad.leftStickButton.isPressed;
                if (pad.buttonEast.wasPressedThisFrame) InputHub.RequestJump();
                if (pad.buttonSouth.wasPressedThisFrame) Interact();
                if (pad.buttonNorth.wasPressedThisFrame) CycleMode();
                Vector2 rs = pad.rightStick.ReadValue();
                if (rs.sqrMagnitude > 0.02f) InputHub.AddLook(rs * 900f * Time.unscaledDeltaTime);
            }
#endif
            InputHub.Move = move;
            InputHub.MoveCameraRelative = fromTouch;
            InputHub.Throttle = thr;
            InputHub.Brake = brk;
            InputHub.Wheelie = whl;
            InputHub.Sprint = sprint;
        }

        void RefreshVisibility()
        {
            if (player == null) return;
            bool riding = player.State == PlayerState.Riding;
            bool onFoot = player.State == PlayerState.OnFoot;
            SetActive(drivingGroup, riding);
            SetActive(actionGroup, onFoot);
            if (staminaRing != null && onFoot)
            {
                float e = player.Stamina;
                staminaRing.fillAmount = e;
                // green when full, orange then red as it empties, greyed while recovering
                Color c = player.Exhausted ? new Color(0.6f, 0.6f, 0.62f, 0.9f)
                    : e > 0.5f ? UIFactory.Accent : e > 0.2f ? new Color(1f, 0.66f, 0.18f) : new Color(1f, 0.28f, 0.22f);
                staminaRing.color = c;
            }
            SetActive(speedPanel, riding);
            SetActive(modeButton, riding);
            SetActive(ledButton, riding && player.CurrentScooter != null && player.CurrentScooter.HasStemLeds);
            bool canMount = onFoot && player.NearbyScooter != null;
            nearInteractable = onFoot ? Interactable.Nearest(player.transform.position, out _) : null;
            SetActive(interact, canMount || riding || nearInteractable != null);
            SetActive(scooterCard, player.CurrentScooter != null || player.NearbyScooter != null);
            if (interactLabel != null) interactLabel.text = riding ? "DESCENDRE" : nearInteractable != null ? nearInteractable.label : "MONTER";
            if (hintText != null)
            {
                hintTimer -= Time.deltaTime;
#if UNITY_STANDALONE
                if (riding) hintText.text = "Z accélérer · S freiner · Q/D tourner · A wheeling · E descendre";
                else if (hintTimer > 9.5f) hintText.text = "Approche-toi de la trottinette et appuie sur E · Maj : sprint · Espace : sauter";
#else
                if (riding) hintText.text = "Pousse le joystick vers où tu veux aller : la trottinette tourne et accélère toute seule";
                else if (nearInteractable != null) hintText.text = "Appuie sur " + nearInteractable.label + " pour parler au comptoir";
                else if (onFoot && player.NearbyScooter == null) hintText.text = "Joystick : marcher, à fond : courir · bouton vert : appui = sauter, maintenu = sprint";
#endif
                bool show = hintTimer > 0f || (onFoot && player.NearbyScooter == null && Time.timeSinceLevelLoad < 40f);
                hintText.enabled = show;
            }
        }

        /// <summary>Action button, E key, pad A: a shop counter or a seller first, then the scooter.</summary>
        void Interact()
        {
            if (player != null && player.State == PlayerState.OnFoot)
            {
                var near = Interactable.Nearest(player.transform.position, out _);
                if (near != null)
                {
                    near.onInteract?.Invoke();
                    return;
                }
            }
            InputHub.RequestInteract();
        }

        void BuildNavigation(RectTransform safe)
        {
            // GPS pill (top centre): destination, distance, mission step and timer, arrow towards it
            navPanel = UIFactory.NewRect("Navigation", safe, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(620f, 96f));
            UIFactory.AddImage(navPanel, UIFactory.Rounded, UIFactory.Panel, false);
            var dot = UIFactory.NewRect("Dot", navPanel, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(52f, 0f), new Vector2(64f, 64f));
            navDot = UIFactory.AddImage(dot, UIFactory.Circle, Color.white, false);
            navArrow = UIFactory.NewRect("Arrow", dot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            var arrowImg = navArrow.gameObject.AddComponent<RawImage>();
            arrowImg.texture = Icon("arrow");
            arrowImg.color = new Color(0.03f, 0.04f, 0.05f, 0.9f);
            arrowImg.raycastTarget = false;
            var lbl = UIFactory.NewRect("Label", navPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36f, 18f), new Vector2(500f, 40f));
            navLabel = UIFactory.Label(lbl, "", 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            var info = UIFactory.NewRect("Info", navPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36f, -22f), new Vector2(500f, 32f));
            navInfo = UIFactory.Label(info, "", 21, UIFactory.TextDim, TextAnchor.MiddleCenter, FontStyle.Normal);
            navPanel.gameObject.SetActive(false);

            // toast (mission accepted, delivered, rewards)
            toastPanel = UIFactory.NewRect("Toast", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), new Vector2(900f, 84f));
            UIFactory.AddImage(toastPanel, UIFactory.Rounded, new Color(0.03f, 0.04f, 0.05f, 0.85f), false);
            toastText = UIFactory.Label(toastPanel, "", 30, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            toastPanel.gameObject.SetActive(false);
            toastText.horizontalOverflow = HorizontalWrapMode.Wrap;
            MissionBoard.Notify += ShowToast;

            // what the shop staff say when the player walks in
            speechPanel = UIFactory.NewRect("Speech", safe, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 210f), new Vector2(1040f, 116f));
            UIFactory.AddImage(speechPanel, UIFactory.Rounded, new Color(0.03f, 0.04f, 0.05f, 0.88f), false);
            var who = UIFactory.NewRect("Who", speechPanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -10f), new Vector2(980f, 34f));
            speechWho = UIFactory.Label(who, "", 22, UIFactory.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            var said = UIFactory.NewRect("Text", speechPanel, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 12f), new Vector2(980f, 64f));
            speechText = UIFactory.Label(said, "", 25, Color.white, TextAnchor.MiddleLeft, FontStyle.Normal);
            speechText.horizontalOverflow = HorizontalWrapMode.Wrap;
            speechPanel.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            MissionBoard.Notify -= ShowToast;
            Audio.RadioPlayer.TrackStarted -= OnTrack;
        }

        /// <summary>A person speaking (shop staff): name on top, what they say below.</summary>
        public void ShowSpeech(string who, string text)
        {
            if (speechPanel == null) return;
            speechWho.text = who;
            speechText.text = "« " + text + " »";
            speechPanel.gameObject.SetActive(true);
            speechTimer = 5.5f;
        }

        public void ShowToast(string text)
        {
            if (toastPanel == null) return;
            toastText.text = text;
            toastPanel.gameObject.SetActive(true);
            toastTimer = 3.2f;
        }

        void RefreshNavigation()
        {
            if (toastTimer > 0f)
            {
                toastTimer -= Time.unscaledDeltaTime;
                if (toastTimer <= 0f) toastPanel.gameObject.SetActive(false);
            }
            if (speechTimer > 0f)
            {
                speechTimer -= Time.unscaledDeltaTime;
                if (speechTimer <= 0f) speechPanel.gameObject.SetActive(false);
            }
            var board = MissionBoard.Current;
            var mission = board != null ? board.Active : null;
            bool on = Waypoint.Active && player != null;
            SetActive(navPanel, on);
            if (!on) return;
            Vector3 d = Waypoint.Position - player.transform.position;
            d.y = 0f;
            float dist = d.magnitude;
            navDot.color = Waypoint.Color;
            navLabel.text = Waypoint.Label;
            string distText = dist >= 1000f ? (dist / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(dist / 5f) * 5 + " m";
            if (mission != null && mission.timeLimit > 0f)
                navInfo.text = distText + " · <color=#ffb84d>" + PhoneApp.FormatTime(mission.TimeLeft) + "</color> · " + PlayerProfile.FormatMoney(mission.reward);
            else if (mission != null)
                navInfo.text = distText + " · étape " + (mission.step + 1) + "/" + mission.stops.Count + " · " + PlayerProfile.FormatMoney(mission.reward);
            else navInfo.text = distText;
            navInfo.supportRichText = true;
            // arrow: direction of the destination relative to where the camera looks
            var cam = Camera.main;
            float camYaw = cam != null ? cam.transform.eulerAngles.y : player.transform.eulerAngles.y;
            float target = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            navArrow.localRotation = Quaternion.Euler(0f, 0f, -Mathf.DeltaAngle(camYaw, target));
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
                if (ledText != null && cur.HasStemLeds && cur.stemLedsOn != ledShown)
                {
                    ledShown = cur.stemLedsOn;
                    ledText.text = ledShown ? "LED ON" : "LED OFF";
                    var a = UIFactory.Accent;
                    ledButton.idle = ledShown ? new Color(a.r * 0.5f, a.g * 0.5f, a.b * 0.5f, 0.85f) : new Color(0.12f, 0.13f, 0.16f, 0.85f);
                    if (ledButton.visual != null) ledButton.visual.color = ledButton.idle;
                }
            }
        }
    }
}
