using System;
using System.Collections.Generic;
using ElectricRide.City;
using ElectricRide.Core;
using ElectricRide.Missions;
using ElectricRide.Player;
using ElectricRide.Scooter;
using UnityEngine;
using UnityEngine.UI;

namespace ElectricRide.UI
{
    /// <summary>
    /// The character's smartphone: a home screen with the clock and six apps.
    /// Trottinette (Volt Connect: battery, modes, lights, settings the model allows, data sheet),
    /// Missions, Carte (city map, tap a place for the GPS), Boutiques (every shop and what it
    /// does), Profil and Réglages. Every text is centred on its column.
    /// </summary>
    public static class PhoneApp
    {
        public const float Width = 600f, Height = 1060f;
        static readonly Color AppBg = new Color(0.045f, 0.055f, 0.07f, 0.985f);
        static readonly Color Tile = new Color(1f, 1f, 1f, 0.07f);
        static readonly Color Dim = new Color(1f, 1f, 1f, 0.6f);

        public sealed class Context
        {
            public ScooterController scooter;
            public PlayerController player;
            public Action close, openProfile, openSettings;
            /// <summary>Set only on the owner's phone: adds the Admin app.</summary>
            public Action openAdmin;
            /// <summary>App to show straight away ("scooter", "map"...), null for the home screen.</summary>
            public string startApp;
        }

        sealed class Phone
        {
            public RectTransform screen, home;
            public Context ctx;
            public readonly List<Action> ticks = new List<Action>();
            public RectTransform openApp;
            public Text toast;
            public float toastTimer;
        }

        static readonly string[] Apps = { "scooter", "missions", "map", "shops", "profile", "settings", "admin" };
        static readonly string[] AppNames = { "Trottinette", "Missions", "Carte", "Boutiques", "Profil", "Réglages", "Admin" };

        /// <summary>Apps on this phone's home screen (the Admin app only on the owner's).</summary>
        static int AppCount(Context ctx) => ctx.openAdmin != null ? Apps.Length : Apps.Length - 1;

        public static void Build(RectTransform card, Context ctx)
        {
            var phone = new Phone { ctx = ctx };
            // body and screen (rounded, the wallpaper is clipped to it)
            var body = UIFactory.Stretch("Body", card);
            UIFactory.AddImage(body, UIFactory.Rounded, new Color(0.015f, 0.015f, 0.02f, 1f), false);
            var bezel = UIFactory.Stretch("Edge", card);
            bezel.offsetMin = new Vector2(2f, 2f);
            bezel.offsetMax = new Vector2(-2f, -2f);
            UIFactory.AddImage(bezel, UIFactory.Rounded, new Color(0.16f, 0.17f, 0.2f, 1f), false);
            var screen = UIFactory.Stretch("Screen", card);
            screen.offsetMin = new Vector2(14f, 14f);
            screen.offsetMax = new Vector2(-14f, -14f);
            UIFactory.AddImage(screen, UIFactory.Rounded, Color.white, false);
            screen.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            phone.screen = screen;
            var wall = UIFactory.Stretch("Wallpaper", screen);
            var wallImg = wall.gameObject.AddComponent<RawImage>();
            wallImg.texture = Resources.Load<Texture2D>("ElectricRide/Art/phone_wallpaper");
            wallImg.color = wallImg.texture != null ? Color.white : new Color(0.05f, 0.12f, 0.2f);
            wallImg.raycastTarget = false;

            BuildHome(phone);
            BuildStatusBar(phone);

            // home bar: back to the home screen, or put the phone away from the home screen
            var bar = UIFactory.NewRect("HomeBar", screen, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(260f, 44f));
            UIFactory.AddImage(bar, null, new Color(0f, 0f, 0f, 0f));
            var pill = UIFactory.NewRect("Pill", bar, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170f, 8f));
            UIFactory.AddImage(pill, UIFactory.RoundedSmall, new Color(1f, 1f, 1f, 0.75f), false);
            var barBtn = bar.gameObject.AddComponent<HoldButton>();
            barBtn.Pressed += () =>
            {
                if (phone.openApp != null) CloseApp(phone);
                else ctx.close?.Invoke();
            };

            // close button beside the phone
            Widgets.CloseButton(card, new Vector2(1f, 1f), new Vector2(66f, -40f), 92f, () => ctx.close?.Invoke());

            // toast (GPS set, purchases...)
            var toastRt = UIFactory.NewRect("Toast", screen, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(480f, 56f));
            UIFactory.AddImage(toastRt, UIFactory.RoundedSmall, new Color(0.08f, 0.09f, 0.11f, 0.95f), false);
            phone.toast = UIFactory.Label(toastRt, "", 20, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            toastRt.gameObject.SetActive(false);

            int start = Array.IndexOf(Apps, ctx.startApp);
            if (start >= 0 && Apps[start] != "admin") OpenApp(phone, start);

            var updater = screen.gameObject.AddComponent<PhoneUpdater>();
            updater.tick = () =>
            {
                foreach (var t in phone.ticks) t();
                if (phone.toastTimer > 0f)
                {
                    phone.toastTimer -= 0.3f;
                    if (phone.toastTimer <= 0f) phone.toast.transform.parent.gameObject.SetActive(false);
                }
            };
            updater.tick();
        }

        static void Toast(Phone phone, string text)
        {
            phone.toast.text = text;
            phone.toast.transform.parent.gameObject.SetActive(true);
            phone.toast.transform.parent.SetAsLastSibling();
            phone.toastTimer = 2.4f;
        }

        sealed class PhoneUpdater : MonoBehaviour
        {
            public Action tick;
            float timer;

            void Update()
            {
                timer -= Time.unscaledDeltaTime;
                if (timer > 0f) return;
                timer = 0.3f;
                tick?.Invoke();
            }
        }

        // ------------------------------------------------------------------ chrome

        static void BuildStatusBar(Phone phone)
        {
            var bar = UIFactory.NewRect("StatusBar", phone.screen, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(Width - 28f, 50f));
            var clock = Label(bar, DateTime.Now.ToString("HH:mm"), 20, Color.white, new Vector2(0f, 0.5f), new Vector2(64f, 0f), new Vector2(100f, 30f), FontStyle.Bold);
            var camRt = UIFactory.NewRect("Camera", bar, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
            UIFactory.AddImage(camRt, UIFactory.Circle, Color.black, false);
            Label(bar, "5G", 18, Color.white, new Vector2(1f, 0.5f), new Vector2(-104f, 0f), new Vector2(50f, 30f), FontStyle.Bold);
            var batRt = UIFactory.NewRect("Battery", bar, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-58f, 0f), new Vector2(34f, 34f));
            var bi = batRt.gameObject.AddComponent<RawImage>();
            bi.texture = Widgets.Icon("battery");
            bi.raycastTarget = false;
            phone.ticks.Add(() => clock.text = DateTime.Now.ToString("HH:mm"));
        }

        static Text Label(Transform parent, string text, int size, Color color, Vector2 anchor, Vector2 pos, Vector2 box, FontStyle style = FontStyle.Normal,
            TextAnchor align = TextAnchor.MiddleCenter)
        {
            var rt = UIFactory.NewRect("Text", parent, anchor, new Vector2(0.5f, 0.5f), pos, box);
            var t = UIFactory.Label(rt, text, size, color, align, style);
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        // ------------------------------------------------------------------ home screen

        static void BuildHome(Phone phone)
        {
            var home = UIFactory.Stretch("Home", phone.screen);
            phone.home = home;
            var clock = Label(home, DateTime.Now.ToString("HH:mm"), 112, Color.white, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(520f, 140f));
            clock.font = UIFactory.Display;
            Label(home, FrenchDate(DateTime.Now), 24, Dim, new Vector2(0.5f, 1f), new Vector2(0f, -262f), new Vector2(520f, 36f), FontStyle.Bold);
            phone.ticks.Add(() => clock.text = DateTime.Now.ToString("HH:mm"));

            const float Icon = 132f, ColW = 172f, RowH = 210f;
            for (int i = 0; i < AppCount(phone.ctx); i++)
            {
                int col = i % 3, row = i / 3;
                var cell = UIFactory.NewRect("App_" + Apps[i], home, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2((col - 1) * ColW, -380f - row * RowH), new Vector2(ColW, RowH - 20f));
                var iconRt = UIFactory.NewRect("Icon", cell, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(Icon, Icon));
                var img = iconRt.gameObject.AddComponent<RawImage>();
                img.texture = Resources.Load<Texture2D>("ElectricRide/Art/app_" + Apps[i]);
                Label(cell, AppNames[i], 21, Color.white, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(ColW, 30f), FontStyle.Bold);
                var btn = iconRt.gameObject.AddComponent<HoldButton>();
                int index = i;
                if (Apps[i] == "admin") btn.Pressed += () => phone.ctx.openAdmin?.Invoke();
                else btn.Pressed += () => OpenApp(phone, index);
            }
        }

        static readonly string[] Days = { "Dimanche", "Lundi", "Mardi", "Mercredi", "Jeudi", "Vendredi", "Samedi" };
        static readonly string[] Months = { "janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre" };

        /// <summary>"Mardi 15 décembre", without depending on the device's culture data.</summary>
        public static string FrenchDate(DateTime d) => Days[(int)d.DayOfWeek] + " " + d.Day + " " + Months[d.Month - 1];

        static void OpenApp(Phone phone, int index)
        {
            CloseApp(phone);
            var page = UIFactory.Stretch("AppPage", phone.screen);
            UIFactory.AddImage(page, null, AppBg);
            phone.openApp = page;
            phone.home.gameObject.SetActive(false);
            // header: back chevron and a centred title
            var header = UIFactory.NewRect("Header", page, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(Width - 28f, 70f));
            var back = UIFactory.NewRect("Back", header, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(64f, 64f));
            var backBg = UIFactory.AddImage(back, UIFactory.Circle, new Color(1f, 1f, 1f, 0.08f));
            var chevron = UIFactory.NewRect("Chevron", back, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-2f, 0f), new Vector2(30f, 30f));
            var chevronImg = chevron.gameObject.AddComponent<RawImage>();
            chevronImg.texture = Widgets.Icon("arrow");
            chevronImg.raycastTarget = false;
            chevron.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var backBtn = back.gameObject.AddComponent<HoldButton>();
            backBtn.visual = backBg;
            backBtn.idle = backBg.color;
            backBtn.held = new Color(1f, 1f, 1f, 0.25f);
            backBtn.Pressed += () => CloseApp(phone);
            Label(header, AppNames[index], 30, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(380f, 50f), FontStyle.Bold);
            Widgets.CloseButton(header, new Vector2(1f, 0.5f), new Vector2(-42f, 0f), 58f, () => CloseApp(phone));
            var content = UIFactory.Stretch("Content", page);
            content.offsetMax = new Vector2(0f, -130f);
            content.offsetMin = new Vector2(0f, 60f);
            switch (Apps[index])
            {
                case "scooter": BuildScooterApp(phone, content); break;
                case "missions": BuildMissionsApp(phone, content); break;
                case "map": BuildMapApp(phone, content); break;
                case "shops": BuildShopsApp(phone, content); break;
                case "profile": BuildProfileApp(phone, content); break;
                default: BuildSettingsApp(phone, content); break;
            }
            phone.screen.Find("StatusBar")?.SetAsLastSibling();
            phone.screen.Find("HomeBar")?.SetAsLastSibling();
        }

        static void CloseApp(Phone phone)
        {
            if (phone.openApp == null) return;
            UnityEngine.Object.Destroy(phone.openApp.gameObject);
            phone.openApp = null;
            phone.ticks.RemoveAll(t => t.Target is AppTick);
            phone.home.gameObject.SetActive(true);
        }

        /// <summary>Marks per-app refreshers so they are dropped when the app closes.</summary>
        sealed class AppTick
        {
            public Action action;
            public void Run() => action();
        }

        static void AddAppTick(Phone phone, Action a) => phone.ticks.Add(new AppTick { action = a }.Run);

        static HoldButton Pill(RectTransform parent, string caption, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Action onTap, int font = 20)
        {
            var b = Widgets.Button(parent, caption, anchor, new Vector2(0.5f, 0.5f), pos, size, color, onTap, font);
            return b;
        }

        static void GoTo(Phone phone, string id)
        {
            var map = CityMap.Current;
            if (map == null) return;
            foreach (var l in map.landmarks)
                if (l.id == id)
                {
                    Places.TryGet(id, out var info);
                    Waypoint.Set(l.position, string.IsNullOrEmpty(info.name) ? l.name : info.name, Places.ColorOf(id));
                    Toast(phone, "GPS : itinéraire vers " + Waypoint.Label);
                    return;
                }
            Toast(phone, "Lieu introuvable sur la carte");
        }

        // ------------------------------------------------------------------ Trottinette (Volt Connect)

        static void BuildScooterApp(Phone phone, RectTransform c)
        {
            var s = phone.ctx.scooter;
            Label(c, "VOLT CONNECT", 18, UIFactory.Accent, new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(500f, 26f), FontStyle.Bold);
            if (s == null)
            {
                Label(c, "Aucune trottinette connectée", 28, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(500f, 80f), FontStyle.Bold);
                Label(c, "Approche-toi de ta trottinette (moins de 60 m) pour la piloter depuis ton téléphone.", 21, Dim,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(480f, 90f));
                return;
            }
            Label(c, s.spec.displayName, 36, Color.white, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(520f, 48f), FontStyle.Bold);
            Label(c, "• Connectée · Catégorie " + s.spec.category, 18, UIFactory.Accent, new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(520f, 26f));

            var pages = new RectTransform[3];
            for (int i = 0; i < 3; i++)
            {
                pages[i] = UIFactory.Stretch("Tab" + i, c);
                pages[i].offsetMax = new Vector2(0f, -170f);
            }
            new Widgets.Segmented(c, new[] { "TABLEAU", "RÉGLAGES", "FICHE" }, 0, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), 520f, 52f, i =>
            {
                for (int p = 0; p < 3; p++) pages[p].gameObject.SetActive(p == i);
            }, 18);
            BuildDashboard(phone, pages[0], s);
            BuildTuning(pages[1], s);
            BuildSheet(pages[2], s.spec);
            pages[1].gameObject.SetActive(false);
            pages[2].gameObject.SetActive(false);
        }

        static void Save(ScooterController s)
        {
            var profile = PlayerProfile.Ensure();
            profile.SetTuning(s.GetTuning());
            profile.Save();
        }

        static void BuildDashboard(Phone phone, RectTransform page, ScooterController s)
        {
            var ringBg = UIFactory.NewRect("RingBg", page, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(190f, 190f));
            UIFactory.AddImage(ringBg, UIFactory.Ring, new Color(1f, 1f, 1f, 0.1f), false);
            var ring = UIFactory.Stretch("Ring", ringBg);
            var ringImg = UIFactory.AddImage(ring, UIFactory.Ring, UIFactory.Accent, false);
            ringImg.type = Image.Type.Filled;
            ringImg.fillMethod = Image.FillMethod.Radial360;
            ringImg.fillOrigin = (int)Image.Origin360.Top;
            var pct = Label(ringBg, "", 56, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(190f, 70f), FontStyle.Bold);
            pct.font = UIFactory.Display;
            var range = Label(ringBg, "", 18, Dim, new Vector2(0.5f, 0.5f), new Vector2(0f, -36f), new Vector2(190f, 26f));

            string[] titles = { "TRAJET", "COMPTEUR", "VITESSE", "ÉTAT" };
            var values = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                int col = i % 2, row = i / 2;
                var t = UIFactory.NewRect("Tile" + i, page, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2((col - 0.5f) * 258f, -212f - row * 104f), new Vector2(248f, 94f));
                UIFactory.AddImage(t, UIFactory.RoundedSmall, Tile, false);
                Label(t, titles[i], 16, Dim, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(240f, 24f), FontStyle.Bold);
                values[i] = Label(t, "", 30, Color.white, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(240f, 40f), FontStyle.Bold);
            }
            Label(page, "MODE DE CONDUITE", 16, Dim, new Vector2(0.5f, 1f), new Vector2(0f, -432f), new Vector2(500f, 24f), FontStyle.Bold);
            new Widgets.Segmented(page, new[] { "ECO", "DRIVE", "SPORT" }, (int)s.rideMode, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -452f), 500f, 54f, i => { s.rideMode = (RideMode)i; Save(s); }, 19);
            Label(page, "ÉCLAIRAGE", 16, Dim, new Vector2(0.5f, 1f), new Vector2(0f, -526f), new Vector2(500f, 24f), FontStyle.Bold);
            new Widgets.Segmented(page, new[] { "AUTO", "ALLUMÉ", "ÉTEINT" }, (int)s.lightsMode, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -544f), 500f, 54f, i => { s.lightsMode = (LightsMode)i; Save(s); }, 19);
            var repair = Pill(page, "RÉPARER À L'ATELIER", new Vector2(0.5f, 1f), new Vector2(0f, -640f), new Vector2(360f, 56f), new Color(0.75f, 0.38f, 0.1f, 1f),
                () => GoTo(phone, "atelier"), 18);

            AddAppTick(phone, () =>
            {
                float bat = s.BatteryPercent;
                ringImg.fillAmount = Mathf.Clamp01(bat / 100f);
                ringImg.color = bat > 20f ? UIFactory.Accent : new Color(1f, 0.35f, 0.25f);
                pct.text = Mathf.RoundToInt(bat) + "%";
                range.text = "≈ " + Mathf.RoundToInt(s.EstimatedRangeKm) + " km";
                values[0].text = (s.TripMeters / 1000f).ToString("0.0") + " km";
                values[1].text = (PlayerProfile.Ensure().totalMeters / 1000.0).ToString("0") + " km";
                values[2].text = Mathf.RoundToInt(s.SpeedKmh) + " km/h";
                int state = Mathf.RoundToInt(s.Condition * 100f);
                values[3].text = state + " %";
                values[3].color = state >= 80 ? Color.white : state >= 50 ? new Color(1f, 0.72f, 0.25f) : new Color(1f, 0.4f, 0.35f);
                repair.gameObject.SetActive(state < 100);
            });
        }

        static void BuildTuning(RectTransform page, ScooterController s)
        {
            var spec = s.spec;
            float y = -20f;
            float top = spec.topSpeedKmh;
            float limit = s.customLimitKmh > 0f ? s.customLimitKmh : top;
            var speedVal = TuningRow(page, "Vitesse maximale", ref y, true, "");
            speedVal.text = Mathf.RoundToInt(limit) + " km/h";
            Widgets.MakeSlider(page, new Vector2(0.5f, 1f), new Vector2(-250f, y + 52f), 500f, 6f, top, limit, v =>
            {
                s.customLimitKmh = v >= top - 0.5f ? 0f : v;
                speedVal.text = Mathf.RoundToInt(v) + " km/h";
                Save(s);
            }, true);
            bool hasAccel = spec.category >= 2;
            var accVal = TuningRow(page, "Accélération", ref y, hasAccel, "Catégorie 2 et plus");
            if (hasAccel)
            {
                accVal.text = Mathf.RoundToInt(s.accelerationSetting * 100f) + " %";
                Widgets.MakeSlider(page, new Vector2(0.5f, 1f), new Vector2(-250f, y + 52f), 500f, 40f, 100f, s.accelerationSetting * 100f, v =>
                {
                    s.accelerationSetting = v / 100f;
                    accVal.text = Mathf.RoundToInt(v) + " %";
                    Save(s);
                }, true);
            }
            bool hasPower = spec.category >= 3;
            var powVal = TuningRow(page, "Puissance", ref y, hasPower, "Catégorie 3 et plus");
            if (hasPower)
            {
                powVal.text = Mathf.RoundToInt(s.powerSetting * 100f) + " %";
                Widgets.MakeSlider(page, new Vector2(0.5f, 1f), new Vector2(-250f, y + 52f), 500f, 50f, 100f, s.powerSetting * 100f, v =>
                {
                    s.powerSetting = v / 100f;
                    powVal.text = Mathf.RoundToInt(v) + " %";
                    Save(s);
                }, true);
            }
            bool hasRegen = spec.regenStrength > 0.05f;
            var regVal = TuningRow(page, "Freinage régénératif", ref y, hasRegen, "Non disponible");
            if (hasRegen)
            {
                regVal.text = Mathf.RoundToInt(s.regenSetting * 100f) + " %";
                Widgets.MakeSlider(page, new Vector2(0.5f, 1f), new Vector2(-250f, y + 52f), 500f, 0f, 100f, s.regenSetting * 100f, v =>
                {
                    s.regenSetting = v / 100f;
                    regVal.text = Mathf.RoundToInt(v) + " %";
                    Save(s);
                }, true);
            }
            if (spec.drive == DriveLayout.Dual)
            {
                Label(page, "Moteurs", 22, Color.white, new Vector2(0.5f, 1f), new Vector2(0f, y - 14f), new Vector2(500f, 30f), FontStyle.Bold);
                new Widgets.Segmented(page, new[] { "1 MOTEUR", "2 MOTEURS" }, s.singleMotor ? 0 : 1, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, y - 36f), 500f, 52f, i => { s.singleMotor = i == 0; Save(s); }, 18);
                y -= 112f;
            }
            if (s.HasStemLeds)
            {
                // LED strips on the stem of the big models
                Label(page, "LED de la colonne", 22, Color.white, new Vector2(0.5f, 1f), new Vector2(0f, y - 14f), new Vector2(500f, 30f), FontStyle.Bold);
                new Widgets.Segmented(page, new[] { "ÉTEINTES", "ALLUMÉES" }, s.stemLedsOn ? 1 : 0, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, y - 36f), 500f, 52f, i => { s.stemLedsOn = i == 1; Save(s); }, 18);
            }
        }

        /// <summary>Setting title on the left, its value on the right, the slider goes under them.</summary>
        static Text TuningRow(RectTransform page, string title, ref float y, bool available, string unavailable)
        {
            var row = UIFactory.NewRect("Row_" + title, page, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(500f, 34f));
            var label = UIFactory.Label(row, title, 22, available ? Color.white : new Color(1f, 1f, 1f, 0.35f), TextAnchor.MiddleLeft, FontStyle.Bold);
            var valueRt = UIFactory.NewRect("Value", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(200f, 34f));
            var value = UIFactory.Label(valueRt, available ? "" : unavailable, available ? 22 : 17, available ? UIFactory.Accent : new Color(1f, 1f, 1f, 0.35f),
                TextAnchor.MiddleRight, FontStyle.Bold);
            y -= 112f;
            return value;
        }

        static void BuildSheet(RectTransform page, ScooterSpec spec)
        {
            float wheelInches = spec.wheelRadius * 2f / 0.0254f;
            string drive = spec.drive == DriveLayout.Dual ? "2 moteurs" : spec.drive == DriveLayout.Front ? "Moteur avant" : "Moteur arrière";
            var rows = new[]
            {
                new KeyValuePair<string, string>("Vitesse maximale", Mathf.RoundToInt(spec.topSpeedKmh) + " km/h"),
                new KeyValuePair<string, string>("Puissance crête", spec.peakPowerW >= 1000f ? (spec.peakPowerW / 1000f).ToString("0.#") + " kW" : Mathf.RoundToInt(spec.peakPowerW) + " W"),
                new KeyValuePair<string, string>("Transmission", drive),
                new KeyValuePair<string, string>("Batterie", Mathf.RoundToInt(spec.batteryWh) + " Wh"),
                new KeyValuePair<string, string>("Poids", Mathf.RoundToInt(spec.massKg) + " kg"),
                new KeyValuePair<string, string>("Roues", Mathf.RoundToInt(wheelInches) + " pouces" + (spec.offroadTires ? " tout-terrain" : "")),
                new KeyValuePair<string, string>("Suspensions", spec.visibleFrontSpring && spec.visibleRearSpring ? "Avant et arrière" : spec.visibleFrontSpring ? "Avant" : "Pneus"),
                new KeyValuePair<string, string>("Prix", spec.price > 0 ? PlayerProfile.FormatMoney(spec.price) : "Offerte")
            };
            float y = -10f;
            foreach (var kv in rows)
            {
                var row = UIFactory.NewRect("Sheet_" + kv.Key, page, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(520f, 60f));
                UIFactory.AddImage(row, UIFactory.RoundedSmall, Tile, false);
                var kr = UIFactory.NewRect("K", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(240f, 40f));
                UIFactory.Label(kr, kv.Key, 20, Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
                var vr = UIFactory.NewRect("V", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(260f, 40f));
                UIFactory.Label(vr, kv.Value, 22, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
                y -= 68f;
            }
        }

        // ------------------------------------------------------------------ Missions

        static void BuildMissionsApp(Phone phone, RectTransform c)
        {
            var board = MissionBoard.Current;
            if (board != null && board.Active != null)
            {
                var m = board.Active;
                Label(c, "MISSION EN COURS", 18, new Color(1f, 0.72f, 0.2f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(500f, 26f), FontStyle.Bold);
                Label(c, m.title, 30, Color.white, new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(520f, 60f), FontStyle.Bold);
                var step = Label(c, "", 22, Dim, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(500f, 60f));
                var timer = Label(c, "", 44, Color.white, new Vector2(0.5f, 1f), new Vector2(0f, -210f), new Vector2(500f, 60f), FontStyle.Bold);
                timer.font = UIFactory.Display;
                Label(c, "Récompense : " + PlayerProfile.FormatMoney(m.reward) + " · " + m.xp + " XP", 22, new Color(1f, 0.82f, 0.25f),
                    new Vector2(0.5f, 1f), new Vector2(0f, -275f), new Vector2(500f, 34f), FontStyle.Bold);
                Pill(c, "GPS VERS L'ÉTAPE", new Vector2(0.5f, 1f), new Vector2(0f, -360f), new Vector2(340f, 60f), new Color(0.12f, 0.5f, 0.85f, 1f), () =>
                {
                    board.PointGps();
                    Toast(phone, "GPS : " + Waypoint.Label);
                });
                Pill(c, "ABANDONNER", new Vector2(0.5f, 1f), new Vector2(0f, -440f), new Vector2(340f, 56f), new Color(0.55f, 0.12f, 0.12f, 1f), () =>
                {
                    board.Abandon();
                    CloseApp(phone);
                    OpenApp(phone, 1);
                }, 18);
                AddAppTick(phone, () =>
                {
                    step.text = board.Active != null ? board.Active.StepText : "Mission terminée";
                    timer.text = board.Active != null && board.Active.timeLimit > 0f ? FormatTime(board.Active.TimeLeft) : "";
                });
                return;
            }
            Label(c, "Aucune mission en cours", 28, Color.white, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(520f, 50f), FontStyle.Bold);
            Label(c, "Les missions de livraison se prennent au Dépôt Livraisons, auprès du responsable.", 22, Dim,
                new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(470f, 90f));
            if (board != null)
                Label(c, board.CompletedToday + " livraison(s) aujourd'hui", 20, UIFactory.Accent, new Vector2(0.5f, 1f), new Vector2(0f, -230f), new Vector2(470f, 30f), FontStyle.Bold);
            Pill(c, "Y ALLER", new Vector2(0.5f, 1f), new Vector2(0f, -320f), new Vector2(300f, 60f), new Color(0.12f, 0.5f, 0.85f, 1f), () => GoTo(phone, "depot"));
        }

        public static string FormatTime(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        // ------------------------------------------------------------------ Carte

        static void BuildMapApp(Phone phone, RectTransform c)
        {
            var map = CityMap.Current;
            const float S = 540f;
            var frame = UIFactory.NewRect("MapFrame", c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(S, S));
            UIFactory.AddImage(frame, UIFactory.RoundedSmall, new Color(1f, 1f, 1f, 0.08f), false);
            if (map == null)
            {
                Label(frame, "Carte en cours de chargement", 22, Dim, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 40f));
                return;
            }
            var mapRt = UIFactory.NewRect("Map", frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(S - 12f, S - 12f));
            var img = mapRt.gameObject.AddComponent<RawImage>();
            img.texture = map.texture;
            img.color = new Color(0.85f, 0.92f, 1f, 1f);
            img.raycastTarget = false;
            var spots = new List<Vector2>();
            foreach (var l in map.landmarks) spots.Add(map.WorldToUV(l.position));
            int li = -1;
            foreach (var l in map.landmarks)
            {
                li++;
                if (!Places.TryGet(l.id, out var info)) continue;
                Vector2 uv = spots[li];
                // names only where they do not overlap; the Boutiques app lists them all
                bool crowded = false;
                for (int o = 0; o < spots.Count; o++)
                    if (o != li && Mathf.Abs(spots[o].x - uv.x) < 0.17f && Mathf.Abs(spots[o].y - uv.y) < 0.06f) crowded = true;
                var pin = UIFactory.NewRect("Pin_" + l.id, mapRt, new Vector2(uv.x, uv.y), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
                var pinImg = UIFactory.AddImage(pin, UIFactory.Circle, Color.white);
                var dot = UIFactory.NewRect("Dot", pin, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f));
                UIFactory.AddImage(dot, UIFactory.Circle, info.color, false);
                if (!crowded)
                {
                    var name = UIFactory.NewRect("Name", pin, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(170f, 24f));
                    var t = UIFactory.Label(name, info.name, 15, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                    t.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.9f);
                }
                var btn = pin.gameObject.AddComponent<HoldButton>();
                btn.visual = pinImg;
                btn.idle = Color.white;
                btn.held = UIFactory.Accent;
                string id = l.id;
                btn.Pressed += () => GoTo(phone, id);
            }
            var me = UIFactory.NewRect("Me", mapRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
            UIFactory.AddImage(me, UIFactory.Circle, Color.white, false);
            var meIn = UIFactory.NewRect("In", me, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 20f));
            UIFactory.AddImage(meIn, UIFactory.Circle, new Color(0.2f, 0.75f, 1f), false);
            Label(c, "Touche une pastille pour lancer le GPS", 20, Dim, new Vector2(0.5f, 1f), new Vector2(0f, -575f), new Vector2(520f, 30f));
            var clear = Pill(c, "ARRÊTER LE GPS", new Vector2(0.5f, 1f), new Vector2(0f, -640f), new Vector2(300f, 56f), new Color(1f, 1f, 1f, 0.14f), () =>
            {
                Waypoint.Clear();
                Toast(phone, "GPS arrêté");
            }, 18);
            AddAppTick(phone, () =>
            {
                var p = phone.ctx.player;
                if (p != null)
                {
                    Vector2 uv = map.WorldToUV(p.transform.position);
                    me.anchorMin = me.anchorMax = new Vector2(Mathf.Clamp01(uv.x), Mathf.Clamp01(uv.y));
                    me.anchoredPosition = Vector2.zero;
                }
                clear.gameObject.SetActive(Waypoint.Active);
            });
        }

        // ------------------------------------------------------------------ Boutiques

        static void BuildShopsApp(Phone phone, RectTransform c)
        {
            float y = -10f;
            var inCity = new HashSet<string>();
            if (CityMap.Current != null) foreach (var l in CityMap.Current.landmarks) inCity.Add(l.id);
            foreach (var info in Places.All)
            {
                if (!info.shop && info.id != "cafe" && info.id != "recharge") continue;
                if (inCity.Count > 0 && !inCity.Contains(info.id)) continue;
                var row = UIFactory.NewRect("Shop_" + info.id, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(540f, 84f));
                UIFactory.AddImage(row, UIFactory.RoundedSmall, Tile, false);
                var dot = UIFactory.NewRect("Dot", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(46f, 46f));
                UIFactory.AddImage(dot, UIFactory.Circle, info.color, false);
                var nameRt = UIFactory.NewRect("Name", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(80f, 14f), new Vector2(300f, 32f));
                UIFactory.Label(nameRt, info.name, 23, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                var subRt = UIFactory.NewRect("Sub", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(80f, -16f), new Vector2(300f, 26f));
                UIFactory.Label(subRt, info.subtitle, 17, Dim, TextAnchor.MiddleLeft, FontStyle.Normal);
                string id = info.id;
                Pill(row, "Y ALLER", new Vector2(1f, 0.5f), new Vector2(-72f, 0f), new Vector2(120f, 50f), new Color(0.12f, 0.5f, 0.85f, 1f), () => GoTo(phone, id), 17);
                y -= 92f;
            }
        }

        // ------------------------------------------------------------------ Profil

        static void BuildProfileApp(Phone phone, RectTransform c)
        {
            var p = PlayerProfile.Ensure();
            var avatar = UIFactory.NewRect("Avatar", c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(150f, 150f));
            UIFactory.AddImage(avatar, UIFactory.Circle, PlayerProfile.AvatarColors[p.avatarColor], false);
            var initial = Label(avatar, string.IsNullOrEmpty(p.playerName) ? "R" : p.playerName.Substring(0, 1).ToUpperInvariant(), 84,
                new Color(0.03f, 0.05f, 0.06f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 150f));
            initial.font = UIFactory.Display;
            Label(c, p.playerName, 34, Color.white, new Vector2(0.5f, 1f), new Vector2(0f, -205f), new Vector2(520f, 46f), FontStyle.Bold);
            p.LevelProgress(out int inLevel, out int needed);
            Label(c, "NIVEAU " + p.level, 22, UIFactory.Accent, new Vector2(0.5f, 1f), new Vector2(0f, -245f), new Vector2(520f, 30f), FontStyle.Bold);
            var xpBg = UIFactory.NewRect("Xp", c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -275f), new Vector2(360f, 14f));
            UIFactory.AddImage(xpBg, UIFactory.RoundedSmall, new Color(1f, 1f, 1f, 0.15f), false);
            var fill = UIFactory.NewRect("Fill", xpBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(360f * inLevel / Mathf.Max(1f, needed), 14f));
            UIFactory.AddImage(fill, UIFactory.RoundedSmall, UIFactory.Accent, false);
            string[] k = { "ARGENT", "DISTANCE", "LIVRAISONS", "TROTTINETTES" };
            string[] v = { PlayerProfile.FormatMoney(p.money), (p.totalMeters / 1000.0).ToString("0.0") + " km", p.deliveries.ToString(), p.ownedScooters.Count.ToString() };
            for (int i = 0; i < 4; i++)
            {
                int col = i % 2, row = i / 2;
                var t = UIFactory.NewRect("Stat" + i, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2((col - 0.5f) * 258f, -320f - row * 104f), new Vector2(248f, 94f));
                UIFactory.AddImage(t, UIFactory.RoundedSmall, Tile, false);
                Label(t, k[i], 16, Dim, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(240f, 24f), FontStyle.Bold);
                Label(t, v[i], 28, Color.white, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(240f, 40f), FontStyle.Bold);
            }
            Pill(c, "PROFIL COMPLET", new Vector2(0.5f, 1f), new Vector2(0f, -560f), new Vector2(320f, 58f), new Color(0.45f, 0.25f, 0.85f, 1f),
                () => phone.ctx.openProfile?.Invoke());
        }

        // ------------------------------------------------------------------ Réglages

        static void BuildSettingsApp(Phone phone, RectTransform c)
        {
            var s = GameSettings.Ensure();
            float y = -20f;
            QuickToggle(c, "Vibrations", s.vibration, ref y, on => { s.vibration = on; s.Save(); });
            QuickToggle(c, "Secousses de la caméra", s.cameraShake > 0f, ref y, on => { s.cameraShake = on ? 1f : 0f; s.Save(); });
            QuickToggle(c, "Afficher les FPS", s.showFps, ref y, on => { s.showFps = on; s.Save(); });
            Label(c, "Graphismes, son, caméra et images par seconde :", 20, Dim, new Vector2(0.5f, 1f), new Vector2(0f, y - 30f), new Vector2(500f, 60f));
            Pill(c, "TOUS LES RÉGLAGES", new Vector2(0.5f, 1f), new Vector2(0f, y - 110f), new Vector2(320f, 58f), new Color(0.32f, 0.35f, 0.42f, 1f),
                () => phone.ctx.openSettings?.Invoke());
        }

        static void QuickToggle(RectTransform c, string title, bool on, ref float y, Action<bool> set)
        {
            var row = UIFactory.NewRect("Toggle_" + title, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(540f, 80f));
            UIFactory.AddImage(row, UIFactory.RoundedSmall, Tile, false);
            var nameRt = UIFactory.NewRect("Name", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(300f, 40f));
            UIFactory.Label(nameRt, title, 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            new Widgets.Segmented(row, new[] { "NON", "OUI" }, on ? 1 : 0, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), 180f, 52f,
                i => set(i == 1), 17);
            y -= 92f;
        }
    }
}
