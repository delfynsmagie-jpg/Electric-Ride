using System;
using ElectricRide.Audio;
using ElectricRide.Core;
using ElectricRide.Missions;
using ElectricRide.Player;
using ElectricRide.Scooter;
using UnityEngine;
using UnityEngine.UI;

namespace ElectricRide.UI
{
    /// <summary>
    /// Full-screen menus opened from the HUD: Profil, Paramètres and the phone with the
    /// scooter app. The game pauses while a menu is open (solo for now; the online phase
    /// will keep the world running).
    /// </summary>
    public sealed partial class MenuManager : MonoBehaviour
    {
        public PlayerController player;
        public GameHUD hud;
        public Func<ScooterController> myScooter;

        RectTransform root, content;
        GameObject openScreen;
        float previousTimeScale = 1f;
        Action refresh, onClose;
        float refreshTimer;

        public bool IsOpen => openScreen != null;

        /// <summary>Raised when the player picks another scooter in the garage (id).</summary>
        public static event Action<string> ScooterSelected;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => ScooterSelected = null;

        public static MenuManager Create(GameHUD hud, PlayerController player, Func<ScooterController> myScooter)
        {
            var go = new GameObject("Menus");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.6f;
            go.AddComponent<GraphicRaycaster>();
            var m = go.AddComponent<MenuManager>();
            m.hud = hud;
            m.player = player;
            m.myScooter = myScooter;
            m.root = (RectTransform)go.transform;
            hud.ProfileRequested += m.OpenProfile;
            hud.SettingsRequested += m.OpenSettings;
            hud.PhoneRequested += m.OpenPhone;
            return m;
        }

        void Update()
        {
            UpdateBackground();
            if (refresh == null) return;
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f)
            {
                refreshTimer = 0.25f;
                refresh();
            }
        }

        // ------------------------------------------------------------------ open / close

        RectTransform Open(string title, Vector2 cardSize, bool phone = false)
        {
            Close();
            InputHub.ResetAll();
            previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            if (hud != null) hud.gameObject.SetActive(false);

            var screen = UIFactory.Stretch("Screen_" + title, root);
            openScreen = screen.gameObject;
            var safe = UIFactory.Stretch("Safe", screen);
            safe.gameObject.AddComponent<SafeArea>();
            var backdrop = UIFactory.Stretch("Backdrop", safe);
            UIFactory.AddImage(backdrop, null, new Color(0.01f, 0.02f, 0.03f, phone ? 0.55f : 0.72f));

            var card = UIFactory.NewRect("Card", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, cardSize);
            UIFactory.AddImage(card, UIFactory.Rounded, phone ? new Color(0.02f, 0.02f, 0.03f, 1f) : UIFactory.Card);
            if (!phone)
            {
                var titleRt = UIFactory.NewRect("Title", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -26f), new Vector2(700f, 60f));
                UIFactory.Label(titleRt, title, 44, Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
                var line = UIFactory.NewRect("Line", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -94f), new Vector2(90f, 6f));
                UIFactory.AddImage(line, UIFactory.RoundedSmall, UIFactory.Accent, false);
                Widgets.CloseButton(card, new Vector2(1f, 1f), new Vector2(-64f, -60f), 84f, Close);
            }
            content = UIFactory.Stretch("Content", card);
            if (!phone) content.offsetMax = new Vector2(0f, -110f);
            return content;
        }

        public void Close()
        {
            refresh = null;
            var closing = onClose;
            onClose = null;
            closing?.Invoke();
            CameraSystem.ThirdPersonCamera.EndShowcase();
            if (openScreen == null) return;
            if (Application.isPlaying) Destroy(openScreen);
            else DestroyImmediate(openScreen);
            openScreen = null;
            Time.timeScale = previousTimeScale;
            AudioListener.pause = false;
            if (hud != null) hud.gameObject.SetActive(true);
        }

        void OnDestroy()
        {
            if (openScreen != null)
            {
                Time.timeScale = previousTimeScale;
                AudioListener.pause = false;
            }
        }

        // ------------------------------------------------------------------ profile

        public void OpenProfile()
        {
            var profile = PlayerProfile.Ensure();
            var c = Open("PROFIL", new Vector2(1500f, 880f));

            // avatar column
            var avatar = UIFactory.NewRect("Avatar", c, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(240f, -150f), new Vector2(200f, 200f));
            var avatarBg = UIFactory.AddImage(avatar, UIFactory.Circle, PlayerProfile.AvatarColors[profile.avatarColor], false);
            var initial = UIFactory.Label(avatar, Initial(profile.playerName), 110, new Color(0.03f, 0.05f, 0.06f));
            initial.font = UIFactory.Display;
            Widgets.TextField(c, profile.playerName, "Ton pseudo", new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(240f, -300f),
                new Vector2(380f, 68f), 16, v =>
                {
                    profile.playerName = string.IsNullOrWhiteSpace(v) ? "Rider" : v.Trim();
                    initial.text = Initial(profile.playerName);
                    profile.Save();
                });
            for (int i = 0; i < PlayerProfile.AvatarColors.Length; i++)
            {
                var dot = UIFactory.NewRect("Color" + i, c, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(72f + i * 48f, -375f), new Vector2(38f, 38f));
                var img = UIFactory.AddImage(dot, UIFactory.Circle, PlayerProfile.AvatarColors[i]);
                var btn = dot.gameObject.AddComponent<HoldButton>();
                btn.visual = img;
                btn.idle = btn.held = PlayerProfile.AvatarColors[i];
                int index = i;
                btn.Pressed += () =>
                {
                    profile.avatarColor = index;
                    avatarBg.color = PlayerProfile.AvatarColors[index];
                    profile.Save();
                };
            }
            Widgets.Button(c, "MODIFIER MON PERSONNAGE", new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(240f, -590f), new Vector2(400f, 64f),
                new Color(0.12f, 0.55f, 0.32f, 1f), () => { Close(); OpenCreator(false); }, 20);
            profile.LevelProgress(out int inLevel, out int needed);
            var lvlRt = UIFactory.NewRect("Level", c, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(50f, -450f), new Vector2(380f, 50f));
            UIFactory.Label(lvlRt, "NIVEAU " + profile.level, 34, UIFactory.Accent, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            var xpBg = UIFactory.NewRect("XpBg", c, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(50f, -495f), new Vector2(380f, 14f));
            UIFactory.AddImage(xpBg, UIFactory.RoundedSmall, new Color(1f, 1f, 1f, 0.15f), false);
            var xpFill = UIFactory.NewRect("XpFill", xpBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(380f * inLevel / Mathf.Max(1f, needed), 14f));
            UIFactory.AddImage(xpFill, UIFactory.RoundedSmall, UIFactory.Accent, false);
            var xpTxt = UIFactory.NewRect("XpText", c, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(50f, -530f), new Vector2(380f, 36f));
            UIFactory.Label(xpTxt, $"{inLevel} / {needed} XP · 10 XP par km parcouru", 20, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Normal);

            // statistics grid
            float x0 = 500f, w = 300f, h = 120f, gap = 20f;
            var money = Widgets.StatCard(c, "Argent", new Vector2(x0, -10f), new Vector2(w, h));
            var km = Widgets.StatCard(c, "Distance totale", new Vector2(x0 + w + gap, -10f), new Vector2(w, h));
            var deliveries = Widgets.StatCard(c, "Livraisons", new Vector2(x0 + 2f * (w + gap), -10f), new Vector2(w, h));
            var top = Widgets.StatCard(c, "Vitesse max", new Vector2(x0, -10f - h - gap), new Vector2(w, h));
            var time = Widgets.StatCard(c, "Temps de conduite", new Vector2(x0 + w + gap, -10f - h - gap), new Vector2(w, h));
            var coll = Widgets.StatCard(c, "Collection", new Vector2(x0 + 2f * (w + gap), -10f - h - gap), new Vector2(w, h));

            var collTitle = UIFactory.NewRect("CollectionTitle", c, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(x0, -330f), new Vector2(940f, 40f));
            UIFactory.Label(collTitle, "MES TROTTINETTES", 24, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Italic);
            float cx = x0, cy = -385f;
            foreach (var id in profile.ownedScooters)
            {
                var spec = ScooterCatalog.Get(id);
                if (spec == null) continue;
                var chip = UIFactory.NewRect("Chip_" + id, c, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(cx, cy), new Vector2(300f, 70f));
                UIFactory.AddImage(chip, UIFactory.RoundedSmall, UIFactory.CardLight, false);
                var dot = UIFactory.NewRect("Dot", chip, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(14f, 40f));
                UIFactory.AddImage(dot, UIFactory.RoundedSmall, spec.accentColor, false);
                var lbl = UIFactory.NewRect("Name", chip, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(250f, 60f));
                UIFactory.Label(lbl, spec.displayName + "\n<size=18>Cat. " + spec.category + " · " + Mathf.RoundToInt(spec.topSpeedKmh) + " km/h</size>",
                    24, Color.white, TextAnchor.MiddleLeft).supportRichText = true;
                cx += 320f;
                if (cx > x0 + 900f) { cx = x0; cy -= 86f; }
            }
            var note = UIFactory.NewRect("Note", c, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(x0, 30f), new Vector2(960f, 70f));
            var noteText = UIFactory.Label(note, "Progression enregistrée sur ce téléphone. Elle sera synchronisée et vérifiée par le serveur quand le mode en ligne arrivera.",
                19, UIFactory.TextDim, TextAnchor.LowerLeft, FontStyle.Normal);
            noteText.horizontalOverflow = HorizontalWrapMode.Wrap;

            refresh = () =>
            {
                money.text = PlayerProfile.FormatMoney(profile.money);
                km.text = (profile.totalMeters / 1000.0).ToString("0.0") + " km";
                deliveries.text = profile.deliveries.ToString();
                top.text = Mathf.RoundToInt(profile.topSpeedKmh) + " km/h";
                int minutes = (int)(profile.rideSeconds / 60.0);
                time.text = minutes >= 60 ? $"{minutes / 60} h {minutes % 60:00}" : $"{minutes} min";
                int ownedOnSale = 0;
                foreach (var sp in ScooterCatalog.Shop) if (profile.ownedScooters.Contains(sp.id)) ownedOnSale++;
                coll.text = $"{ownedOnSale} / {ScooterCatalog.Shop.Count}";
            };
            refresh();
        }

        static string Initial(string name) => string.IsNullOrEmpty(name) ? "R" : name.Substring(0, 1).ToUpperInvariant();

        // ------------------------------------------------------------------ settings

        public void OpenSettings()
        {
            var s = GameSettings.Ensure();
            var c = Open("PARAMÈTRES", new Vector2(1400f, 960f));
            float y = -36f, step = 72f;
            const float ControlX = 560f, ControlW = 600f;

            Widgets.RowLabel(c, "Graphismes", y);
            new Widgets.Segmented(c, GameSettings.GraphicsNames, s.graphics, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(ControlX, y),
                ControlW, 64f, i => { s.graphics = i; s.Save(); });
            y -= step;
            Widgets.RowLabel(c, "Images par seconde", y);
            new Widgets.Segmented(c, new[] { "30 FPS", "60 FPS" }, s.targetFps >= 60 ? 1 : 0, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(ControlX, y), ControlW, 64f, i => { s.targetFps = i == 1 ? 60 : 30; s.Save(); });
            y -= step;
            Widgets.RowLabel(c, "Radio", y);
            new Widgets.Segmented(c, RadioPlayer.StationNames, s.radioStation, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(ControlX, y),
                ControlW, 64f, i => { s.radioStation = i; s.radioTrack = 0; s.Save(); }, 19);
            y -= step;
            SliderRow(c, "Volume de la musique", ref y, step, ControlX, ControlW, s.musicVolume, v => { s.musicVolume = v; s.Persist(); });
            SliderRow(c, "Volume général", ref y, step, ControlX, ControlW, s.masterVolume, v => { s.masterVolume = v; s.Save(); AudioListener.volume = v; });
            SliderRow(c, "Son de la trottinette", ref y, step, ControlX, ControlW, s.engineVolume, v => { s.engineVolume = v; s.Save(); });
            SliderRow(c, "Ambiance de la ville", ref y, step, ControlX, ControlW, s.ambienceVolume, v => { s.ambienceVolume = v; s.Save(); });
            Widgets.RowLabel(c, "Sensibilité de la caméra", y);
            var camValue = Widgets.ValueLabel(c, y, -40f);
            camValue.text = Mathf.RoundToInt(s.cameraSensitivity * 100f) + " %";
            Widgets.MakeSlider(c, new Vector2(0f, 1f), new Vector2(ControlX, y), ControlW - 150f, 0.3f, 2.5f, s.cameraSensitivity, v =>
            {
                s.cameraSensitivity = v;
                camValue.text = Mathf.RoundToInt(v * 100f) + " %";
                s.Save();
            });
            y -= step;
            SliderRow(c, "Secousses de la caméra", ref y, step, ControlX, ControlW, s.cameraShake, v => { s.cameraShake = v; s.Save(); });
            // two small switches share the last row
            Widgets.RowLabel(c, "Vibrations", y);
            new Widgets.Segmented(c, new[] { "Non", "Oui" }, s.vibration ? 1 : 0, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(ControlX, y),
                200f, 64f, i => { s.vibration = i == 1; s.Save(); });
            Line(c, "Compteur FPS", new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(ControlX + 228f, y), new Vector2(170f, 40f), 22, Color.white,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            new Widgets.Segmented(c, new[] { "Non", "Oui" }, s.showFps ? 1 : 0, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(ControlX + 400f, y),
                200f, 64f, i => { s.showFps = i == 1; s.Save(); });
            var ver = UIFactory.NewRect("Version", c, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-130f, 52f), new Vector2(600f, 36f));
            UIFactory.Label(ver, "Electric Ride v" + Application.version + " · " + SystemInfo.deviceModel, 20, UIFactory.TextDim, TextAnchor.MiddleRight, FontStyle.Normal);
            // five quick taps on the version: the owner's code panel
            UIFactory.AddImage(ver, null, new Color(0f, 0f, 0f, 0f));
            ver.gameObject.AddComponent<HoldButton>().Pressed += CountVersionTap;
            if (OwnerAccess.IsOwner)
                Widgets.Button(c, "MENU ADMIN", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 30f), new Vector2(320f, 70f), AdminGoldDark, OpenAdmin, 24);
            // updates: the game also looks by itself at every launch
            var updLabel = Line(c, "", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-400f, 40f), new Vector2(520f, 50f), 19, UIFactory.TextDim, TextAnchor.MiddleRight);
            Widgets.Button(c, "MISES À JOUR", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 30f), new Vector2(330f, 70f), ButtonGrey, () =>
            {
                updLabel.text = "Recherche…";
                StartCoroutine(UpdateService.Check(Application.version, AndroidUpdateInstaller.Supported, info =>
                {
                    if (info != null) OpenUpdate(info);
                    else if (updLabel != null) updLabel.text = "Tu as la dernière version (v" + Application.version + ")";
                }));
            }, 22);
        }

        static void SliderRow(RectTransform c, string label, ref float y, float step, float x, float w, float value, Action<float> set)
        {
            Widgets.RowLabel(c, label, y);
            var v = Widgets.ValueLabel(c, y, -40f);
            v.text = Mathf.RoundToInt(value * 100f) + " %";
            Widgets.MakeSlider(c, new Vector2(0f, 1f), new Vector2(x, y), w - 150f, 0f, 1f, value, f =>
            {
                v.text = Mathf.RoundToInt(f * 100f) + " %";
                set(f);
            });
            y -= step;
        }

        // ------------------------------------------------------------------ missions (depot desk)

        public void OpenMissions()
        {
            var board = MissionBoard.Current;
            var c = Open("MISSIONS", new Vector2(1500f, 900f));
            var sub = UIFactory.NewRect("Sub", c, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(44f, -14f), new Vector2(1300f, 36f));
            UIFactory.Label(sub, "Dépôt Livraisons · choisis une course, le GPS te guide à chaque étape", 22, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Italic);
            if (board == null)
            {
                Widgets.RowLabel(c, "Aucune mission disponible pour le moment.", -120f);
                return;
            }
            if (board.Active != null)
            {
                var m = board.Active;
                var card = UIFactory.NewRect("Active", c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 260f));
                UIFactory.AddImage(card, UIFactory.Rounded, UIFactory.CardLight, false);
                var t = UIFactory.NewRect("T", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(1300f, 50f));
                UIFactory.Label(t, "EN COURS · " + m.title, 34, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                var st = UIFactory.NewRect("S", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(1300f, 40f));
                UIFactory.Label(st, m.StepText + " · " + PlayerProfile.FormatMoney(m.reward), 24, UIFactory.TextDim, TextAnchor.MiddleCenter, FontStyle.Normal);
                Widgets.Button(card, "ABANDONNER", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(340f, 70f),
                    new Color(0.6f, 0.14f, 0.14f, 1f), () => { board.Abandon(); OpenMissions(); }, 24);
                return;
            }
            if (board.Offers.Count == 0) board.Refill();
            int n = board.Offers.Count;
            float w = 330f, gap = 20f;
            float x0 = -(n * w + (n - 1) * gap) * 0.5f + w * 0.5f;
            for (int i = 0; i < n; i++)
            {
                var m = board.Offers[i];
                var card = UIFactory.NewRect("Offer" + i, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x0 + i * (w + gap), -70f), new Vector2(w, 640f));
                UIFactory.AddImage(card, UIFactory.Rounded, UIFactory.CardLight, false);
                Color kc = KindColor(m.kind);
                var band = UIFactory.NewRect("Band", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(w - 36f, 54f));
                UIFactory.AddImage(band, UIFactory.RoundedSmall, kc, false);
                UIFactory.Label(band, KindName(m.kind), 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                CenterLine(card, m.title, -112f, 28, Color.white, FontStyle.Bold, 70f);
                CenterLine(card, "Départ : " + m.from, -190f, 21, UIFactory.TextDim, FontStyle.Normal, 34f);
                CenterLine(card, m.Deliveries == 1 ? "Arrivée : " + m.stops[m.stops.Count - 1].name : m.Deliveries + " adresses à livrer", -228f, 21, UIFactory.TextDim, FontStyle.Normal, 60f);
                CenterLine(card, (m.distance / 1000f).ToString("0.0") + " km", -300f, 26, Color.white, FontStyle.Bold, 40f);
                CenterLine(card, m.timeLimit > 0f ? "Chrono : " + PhoneApp.FormatTime(m.timeLimit) : "Sans chrono", -344f, 22, m.timeLimit > 0f ? new Color(1f, 0.72f, 0.25f) : UIFactory.TextDim, FontStyle.Bold, 34f);
                CenterLine(card, PlayerProfile.FormatMoney(m.reward), -420f, 46, new Color(1f, 0.82f, 0.25f), FontStyle.BoldAndItalic, 60f);
                CenterLine(card, "+" + m.xp + " XP", -472f, 22, UIFactory.Accent, FontStyle.Bold, 30f);
                var mission = m;
                Widgets.Button(card, "ACCEPTER", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(w - 60f, 76f), kc, () =>
                {
                    board.Accept(mission);
                    Close();
                }, 26);
            }
        }

        static void CenterLine(RectTransform card, string text, float y, int size, Color color, FontStyle style, float height)
        {
            var rt = UIFactory.NewRect("Line", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(card.sizeDelta.x - 30f, height));
            var t = UIFactory.Label(rt, text, size, color, TextAnchor.MiddleCenter, style);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        public static Color KindColor(Mission.Kind k)
        {
            switch (k)
            {
                case Mission.Kind.Food: return new Color(0.85f, 0.4f, 0.12f, 1f);
                case Mission.Kind.Express: return new Color(0.78f, 0.15f, 0.25f, 1f);
                case Mission.Kind.Multi: return new Color(0.45f, 0.25f, 0.85f, 1f);
                default: return new Color(0.12f, 0.5f, 0.85f, 1f);
            }
        }

        public static string KindName(Mission.Kind k)
        {
            switch (k)
            {
                case Mission.Kind.Food: return "REPAS";
                case Mission.Kind.Express: return "EXPRESS";
                case Mission.Kind.Multi: return "TOURNÉE";
                default: return "COLIS";
            }
        }

        // ------------------------------------------------------------------ repair (atelier counter)

        public void OpenRepair()
        {
            var profile = PlayerProfile.Ensure();
            var c = OpenSide("L'ATELIER", "Remise à neuf après les chutes");
            float y = -6f;
            // the most damaged first, six at most on screen
            var ids = new System.Collections.Generic.List<string>(profile.ownedScooters);
            ids.Sort((a, b2) => profile.GetCondition(a).CompareTo(profile.GetCondition(b2)));
            if (ids.Count > 6) ids.RemoveRange(6, ids.Count - 6);
            foreach (var id in ids)
            {
                var spec = ScooterCatalog.Get(id);
                if (spec == null) continue;
                float cond = profile.GetCondition(id);
                int cost = PlayerProfile.RepairCost(spec, cond);
                var row = UIFactory.NewRect("R_" + id, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(740f, 96f));
                UIFactory.AddImage(row, UIFactory.RoundedSmall, UIFactory.CardLight, false);
                var dot = UIFactory.NewRect("Dot", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(12f, 64f));
                UIFactory.AddImage(dot, UIFactory.RoundedSmall, ScooterLook.For(spec).accent, false);
                var name = UIFactory.NewRect("Name", row, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -8f), new Vector2(380f, 40f));
                UIFactory.Label(name, spec.displayName + (id == profile.currentScooter ? "  · en service" : ""), 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                int pct = Mathf.RoundToInt(cond * 100f);
                Color pc = pct >= 80 ? UIFactory.Accent : pct >= 50 ? new Color(1f, 0.72f, 0.25f) : new Color(1f, 0.4f, 0.35f);
                var barBg = UIFactory.NewRect("Bar", row, new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(40f, 26f), new Vector2(300f, 14f));
                UIFactory.AddImage(barBg, UIFactory.RoundedSmall, new Color(1f, 1f, 1f, 0.12f), false);
                var fill = UIFactory.NewRect("Fill", barBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(300f * cond, 14f));
                UIFactory.AddImage(fill, UIFactory.RoundedSmall, pc, false);
                var pr = UIFactory.NewRect("Pct", row, new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(352f, 26f), new Vector2(90f, 30f));
                UIFactory.Label(pr, pct + " %", 22, pc, TextAnchor.MiddleLeft, FontStyle.Bold);
                if (cost <= 0)
                {
                    var ok = UIFactory.NewRect("Ok", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(240f, 40f));
                    UIFactory.Label(ok, "Comme neuve", 22, UIFactory.TextDim, TextAnchor.MiddleRight, FontStyle.Italic);
                }
                else
                {
                    string scooterId = id;
                    bool afford = profile.money >= cost;
                    Widgets.Button(row, "RÉPARER · " + PlayerProfile.FormatMoney(cost), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f),
                        new Vector2(270f, 66f), afford ? new Color(0.75f, 0.38f, 0.1f, 1f) : new Color(0.3f, 0.3f, 0.32f, 1f), () =>
                        {
                            if (!profile.TrySpend(cost))
                            {
                                if (hud != null) hud.ShowToast("Pas assez d'argent pour cette réparation.");
                                return;
                            }
                            profile.SetCondition(scooterId, 1f);
                            profile.Save();
                            foreach (var sc in UnityEngine.Object.FindObjectsByType<ScooterController>(FindObjectsSortMode.None))
                                if (sc.spec != null && sc.spec.id == scooterId) sc.SetCondition(1f);
                            if (hud != null) hud.ShowToast(ScooterCatalog.Get(scooterId).displayName + " remise à neuf !");
                            OpenRepair();
                        }, 21);
                }
                y -= 106f;
            }
            Line(c, "Le prix dépend des dégâts et de la valeur du modèle. Une trottinette abîmée roule moins vite et freine moins bien.",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(720f, 64f), 19, UIFactory.TextDim, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------------ phone

        public void OpenPhone() => OpenPhone(null);

        public void OpenPhone(string app)
        {
            var scooter = myScooter != null ? myScooter() : null;
            var c = Open("TÉLÉPHONE", new Vector2(PhoneApp.Width, PhoneApp.Height), true);
            PhoneApp.Build(c, new PhoneApp.Context
            {
                scooter = scooter,
                player = player,
                close = Close,
                openProfile = OpenProfile,
                openAdmin = OwnerAccess.IsOwner ? (Action)OpenAdmin : null,
                openSettings = OpenSettings,
                startApp = app
            });
        }
    }
}
