using System;
using ElectricRide.Core;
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
    public sealed class MenuManager : MonoBehaviour
    {
        public PlayerController player;
        public GameHUD hud;
        public Func<ScooterController> myScooter;

        RectTransform root, content;
        GameObject openScreen;
        float previousTimeScale = 1f;
        Action refresh;
        float refreshTimer;

        public bool IsOpen => openScreen != null;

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
                Widgets.IconButton(card, "close", new Vector2(1f, 1f), new Vector2(-62f, -58f), 76f, Close);
            }
            content = UIFactory.Stretch("Content", card);
            if (!phone) content.offsetMax = new Vector2(0f, -110f);
            return content;
        }

        public void Close()
        {
            refresh = null;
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
                coll.text = $"{profile.ownedScooters.Count} / {ScooterCatalog.All.Count}";
            };
            refresh();
        }

        static string Initial(string name) => string.IsNullOrEmpty(name) ? "R" : name.Substring(0, 1).ToUpperInvariant();

        // ------------------------------------------------------------------ settings

        public void OpenSettings()
        {
            var s = GameSettings.Ensure();
            var c = Open("PARAMÈTRES", new Vector2(1400f, 900f));
            float y = -40f, step = 88f;
            const float ControlX = 560f, ControlW = 600f;

            Widgets.RowLabel(c, "Graphismes", y);
            new Widgets.Segmented(c, GameSettings.GraphicsNames, s.graphics, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(ControlX, y),
                ControlW, 64f, i => { s.graphics = i; s.Save(); });
            y -= step;
            Widgets.RowLabel(c, "Images par seconde", y);
            new Widgets.Segmented(c, new[] { "30 FPS", "60 FPS" }, s.targetFps >= 60 ? 1 : 0, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(ControlX, y), ControlW, 64f, i => { s.targetFps = i == 1 ? 60 : 30; s.Save(); });
            y -= step;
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
            Widgets.RowLabel(c, "Afficher les FPS", y);
            new Widgets.Segmented(c, new[] { "Non", "Oui" }, s.showFps ? 1 : 0, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(ControlX, y),
                300f, 64f, i => { s.showFps = i == 1; s.Save(); });
            y -= step;
            Widgets.RowLabel(c, "Vibrations", y);
            new Widgets.Segmented(c, new[] { "Non", "Oui" }, s.vibration ? 1 : 0, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(ControlX, y),
                300f, 64f, i => { s.vibration = i == 1; s.Save(); });
            var ver = UIFactory.NewRect("Version", c, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-44f, 26f), new Vector2(600f, 36f));
            UIFactory.Label(ver, "Electric Ride v" + Application.version + " · " + SystemInfo.deviceModel, 20, UIFactory.TextDim, TextAnchor.MiddleRight, FontStyle.Normal);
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

        // ------------------------------------------------------------------ phone

        public void OpenPhone()
        {
            var scooter = myScooter != null ? myScooter() : null;
            var c = Open("TÉLÉPHONE", new Vector2(600f, 1000f), true);
            PhoneApp.Build(c, scooter, Close);
        }
    }
}
