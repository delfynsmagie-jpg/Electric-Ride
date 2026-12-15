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
            hud.GarageRequested += m.OpenGarage;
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

        // ------------------------------------------------------------------ garage

        string garageScooter;

        public void OpenGarage()
        {
            var profile = PlayerProfile.Ensure();
            if (string.IsNullOrEmpty(garageScooter) || !profile.ownedScooters.Contains(garageScooter)) garageScooter = profile.currentScooter;
            var spec = ScooterCatalog.Get(garageScooter) ?? ScooterCatalog.Starter;
            var c = Open("GARAGE", new Vector2(1600f, 920f));
            var custom = profile.GetCustomization(spec.id);

            // left: owned scooters
            var listTitle = UIFactory.NewRect("Owned", c, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(44f, -20f), new Vector2(420f, 40f));
            UIFactory.Label(listTitle, "MES TROTTINETTES", 22, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Italic);
            float y = -80f;
            var ride = myScooter != null ? myScooter() : null;
            bool riding = player != null && player.CurrentScooter != null;
            foreach (var id in profile.ownedScooters)
            {
                var s = ScooterCatalog.Get(id);
                if (s == null) continue;
                bool selected = id == spec.id;
                var chip = UIFactory.NewRect("S_" + id, c, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(44f, y), new Vector2(420f, 84f));
                var bg = UIFactory.AddImage(chip, UIFactory.RoundedSmall, selected ? new Color(UIFactory.Accent.r, UIFactory.Accent.g, UIFactory.Accent.b, 0.28f) : UIFactory.CardLight);
                var dot = UIFactory.NewRect("Dot", chip, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(14f, 50f));
                UIFactory.AddImage(dot, UIFactory.RoundedSmall, ScooterLook.For(s).accent, false);
                var lbl = UIFactory.NewRect("Name", chip, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(360f, 76f));
                string tag = id == profile.currentScooter ? "  <color=#3ddc85>● en service</color>" : "";
                UIFactory.Label(lbl, s.displayName + tag + "\n<size=18>Catégorie " + s.category + " · " + Mathf.RoundToInt(s.topSpeedKmh) + " km/h</size>",
                    26, Color.white, TextAnchor.MiddleLeft).supportRichText = true;
                var btn = chip.gameObject.AddComponent<HoldButton>();
                btn.visual = bg;
                btn.idle = bg.color;
                btn.held = new Color(UIFactory.Accent.r, UIFactory.Accent.g, UIFactory.Accent.b, 0.5f);
                string pick = id;
                btn.Pressed += () => { garageScooter = pick; OpenGarage(); };
                y -= 96f;
            }
            if (spec.id != profile.currentScooter)
            {
                if (riding)
                {
                    var note = UIFactory.NewRect("RideNote", c, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(44f, 40f), new Vector2(420f, 70f));
                    UIFactory.Label(note, "Descends de ta trottinette pour en changer.", 20, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Normal)
                        .horizontalOverflow = HorizontalWrapMode.Wrap;
                }
                else
                {
                    Widgets.Button(c, "UTILISER CELLE-CI", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(44f, 40f), new Vector2(420f, 76f),
                        new Color(0.12f, 0.55f, 0.32f, 1f), () =>
                    {
                        profile.currentScooter = spec.id;
                        profile.Save();
                        ScooterSelected?.Invoke(spec.id);
                        OpenGarage();
                    });
                }
            }

            // right: customisation of the selected scooter
            const float X = 540f;
            var head = UIFactory.NewRect("Head", c, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(X, -20f), new Vector2(980f, 40f));
            UIFactory.Label(head, "PERSONNALISATION · " + spec.displayName.ToUpperInvariant(), 22, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Italic);
            var wallet = UIFactory.NewRect("Wallet", c, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-50f, -20f), new Vector2(400f, 40f));
            var walletText = UIFactory.Label(wallet, PlayerProfile.FormatMoney(profile.money), 28, new Color(1f, 0.82f, 0.25f), TextAnchor.MiddleRight, FontStyle.Bold);
            var status = UIFactory.NewRect("Status", c, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(X, 36f), new Vector2(1000f, 44f));
            var statusText = UIFactory.Label(status, "Les couleurs d'usine sont gratuites. Chaque changement est payé une fois.", 20, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Normal);

            Action<ScooterCustomization, int> apply = (next, price) =>
            {
                if (price > 0 && !profile.TrySpend(price))
                {
                    statusText.text = "Pas assez d'argent : il faut " + PlayerProfile.FormatMoney(price) + ".";
                    statusText.color = new Color(1f, 0.45f, 0.4f);
                    return;
                }
                profile.SetCustomization(next);
                profile.Save();
                var inWorld = myScooter != null ? myScooter() : null;
                if (inWorld != null && inWorld.spec.id == next.id) ScooterModelBuilder.ApplyLook(inWorld);
                OpenGarage();
            };

            float row = -90f;
            PaintRow(c, "Cadre", ScooterLook.BodyPaints, custom.body, spec.bodyColor, X, ref row, i =>
            {
                var n = custom; n.body = i; apply(n, i >= 0 ? ScooterLook.BodyPaints[i].price : 0);
            });
            PaintRow(c, "Accents et ressorts", ScooterLook.AccentPaints, custom.accent, spec.accentColor, X, ref row, i =>
            {
                var n = custom; n.accent = i; apply(n, i >= 0 ? ScooterLook.AccentPaints[i].price : 0);
            });
            PaintRow(c, "Revêtement du plateau", ScooterLook.DeckTapes, custom.deck, spec.deckColor, X, ref row, i =>
            {
                var n = custom; n.deck = i; apply(n, i >= 0 ? ScooterLook.DeckTapes[i].price : 0);
            });

            Widgets.RowLabel(c, "Équipements", row, X, 24);
            row -= 64f;
            EquipmentToggle(c, "LED sous le plateau", ScooterLook.UnderglowPrice, custom.underglow, spec.category >= 2, new Vector2(X, row), on =>
            {
                var n = custom; n.underglow = on; apply(n, on ? ScooterLook.UnderglowPrice : 0);
            });
            EquipmentToggle(c, "Phare blanc chaud", ScooterLook.WarmLightPrice, custom.warmLight, true, new Vector2(X + 500f, row), on =>
            {
                var n = custom; n.warmLight = on; apply(n, on ? ScooterLook.WarmLightPrice : 0);
            });
            refresh = () => walletText.text = PlayerProfile.FormatMoney(profile.money);
        }

        static void PaintRow(RectTransform c, string label, ScooterLook.Paint[] paints, int current, Color factory, float x, ref float y, Action<int> pick)
        {
            Widgets.RowLabel(c, label, y, x, 24);
            y -= 58f;
            // factory colour first (free), then the paints with their price
            for (int i = -1; i < paints.Length; i++)
            {
                Color col = i < 0 ? factory : paints[i].color;
                bool on = i == current;
                var sw = UIFactory.NewRect("Paint" + i, c, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(x + (i + 1) * 92f, y), new Vector2(80f, 80f));
                var ring = UIFactory.AddImage(sw, UIFactory.Circle, on ? Color.white : new Color(1f, 1f, 1f, 0.12f));
                var inner = UIFactory.NewRect("Color", sw, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
                UIFactory.AddImage(inner, UIFactory.Circle, new Color(col.r, col.g, col.b, 1f), false);
                var price = UIFactory.NewRect("Price", sw, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(92f, 24f));
                UIFactory.Label(price, i < 0 ? "Usine" : paints[i].price + " €", 16, UIFactory.TextDim, TextAnchor.MiddleCenter, FontStyle.Normal);
                if (on) continue;
                var btn = sw.gameObject.AddComponent<HoldButton>();
                btn.visual = ring;
                btn.idle = ring.color;
                btn.held = UIFactory.Accent;
                int index = i;
                btn.Pressed += () => pick(index);
            }
            y -= 92f;
        }

        static void EquipmentToggle(RectTransform c, string label, int price, bool on, bool available, Vector2 pos, Action<bool> set)
        {
            var card = UIFactory.NewRect("Eq_" + label, c, new Vector2(0f, 1f), new Vector2(0f, 0.5f), pos, new Vector2(470f, 84f));
            UIFactory.AddImage(card, UIFactory.RoundedSmall, UIFactory.CardLight, false);
            var t = UIFactory.NewRect("Label", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(260f, 76f));
            UIFactory.Label(t, label + "\n<size=18>" + (available ? price + " € à l'achat" : "Non disponible sur ce modèle") + "</size>", 24, Color.white,
                TextAnchor.MiddleLeft).supportRichText = true;
            if (!available) return;
            var b = UIFactory.PillButton(card, "Toggle", on ? "RETIRER" : "INSTALLER", new Vector2(1f, 0.5f), new Vector2(-95f, 0f), new Vector2(170f, 58f), 20);
            b.Pressed += () => set(!on);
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
