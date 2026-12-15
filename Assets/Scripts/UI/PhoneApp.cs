using System;
using System.Collections.Generic;
using ElectricRide.Core;
using ElectricRide.Scooter;
using UnityEngine;
using UnityEngine.UI;

namespace ElectricRide.UI
{
    /// <summary>
    /// "Volt Connect", the scooter app on the character's phone: battery and range, trip
    /// and total distance, ride modes, lights, and the settings the current model allows
    /// (speed limit, acceleration, power, regenerative braking, one or two motors).
    /// Settings that a model does not support are shown as unavailable.
    /// </summary>
    public static class PhoneApp
    {
        static readonly Color Screen = new Color(0.035f, 0.045f, 0.055f, 1f);
        static readonly Color Tile = new Color(0.09f, 0.11f, 0.13f, 1f);

        public static void Build(RectTransform card, ScooterController scooter, Action close)
        {
            var screen = UIFactory.Stretch("Screen", card);
            screen.offsetMin = new Vector2(16f, 16f);
            screen.offsetMax = new Vector2(-16f, -16f);
            UIFactory.AddImage(screen, UIFactory.Rounded, Screen, false);

            // status bar
            var clockRt = UIFactory.NewRect("Clock", screen, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -14f), new Vector2(120f, 34f));
            var clock = UIFactory.Label(clockRt, DateTime.Now.ToString("HH:mm"), 22, Color.white, TextAnchor.MiddleLeft);
            var notch = UIFactory.NewRect("Notch", screen, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(110f, 28f));
            UIFactory.AddImage(notch, UIFactory.RoundedSmall, Color.black, false);

            // app header
            var appRt = UIFactory.NewRect("App", screen, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -64f), new Vector2(400f, 40f));
            UIFactory.Label(appRt, "VOLT CONNECT", 22, UIFactory.Accent, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            var nameRt = UIFactory.NewRect("Name", screen, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -100f), new Vector2(480f, 56f));
            var nameText = UIFactory.Label(nameRt, scooter != null ? scooter.spec.displayName : "Aucune trottinette", 40, Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            var stateRt = UIFactory.NewRect("State", screen, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -152f), new Vector2(480f, 30f));
            UIFactory.Label(stateRt, scooter != null ? "● Connectée · Catégorie " + scooter.spec.category : "Approche-toi de ta trottinette", 20,
                scooter != null ? UIFactory.Accent : UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Normal);

            var pages = new List<RectTransform>();
            var refreshers = new List<Action>();
            string[] tabs = { "ACCUEIL", "RÉGLAGES", "INFOS" };
            for (int i = 0; i < tabs.Length; i++)
            {
                var page = UIFactory.Stretch("Page_" + tabs[i], screen);
                page.offsetMin = new Vector2(0f, 150f);
                page.offsetMax = new Vector2(0f, -196f);
                pages.Add(page);
            }

            if (scooter == null)
            {
                var msgRt = UIFactory.NewRect("Empty", pages[0], new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 200f));
                var msg = UIFactory.Label(msgRt, "Aucune trottinette connectée.\nApproche-toi de la tienne pour la piloter depuis le téléphone.", 24, UIFactory.TextDim,
                    TextAnchor.MiddleCenter, FontStyle.Normal);
                msg.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
            else
            {
                refreshers.Add(BuildHome(pages[0], scooter));
                BuildSettings(pages[1], scooter);
                BuildInfo(pages[2], scooter.spec);
            }

            // tab bar
            var tabBar = UIFactory.NewRect("Tabs", screen, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 82f), new Vector2(520f, 60f));
            Widgets.Segmented seg = null;
            seg = new Widgets.Segmented(tabBar, tabs, 0, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, 520f, 60f, i =>
            {
                for (int p = 0; p < pages.Count; p++) pages[p].gameObject.SetActive(p == i);
            }, 19);
            for (int p = 0; p < pages.Count; p++) pages[p].gameObject.SetActive(p == 0);

            // home indicator closes the phone
            Widgets.Button(screen, "RANGER LE TÉLÉPHONE", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(360f, 50f),
                new Color(1f, 1f, 1f, 0.12f), close, 18);

            // live values while the phone is open
            var updater = screen.gameObject.AddComponent<PhoneUpdater>();
            updater.tick = () =>
            {
                clock.text = DateTime.Now.ToString("HH:mm");
                foreach (var r in refreshers) r();
            };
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

        static void Save(ScooterController s)
        {
            var profile = PlayerProfile.Ensure();
            profile.SetTuning(s.GetTuning());
            profile.Save();
        }

        // ------------------------------------------------------------------ home

        static Action BuildHome(RectTransform page, ScooterController s)
        {
            // battery ring
            var ringBg = UIFactory.NewRect("RingBg", page, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(240f, 240f));
            UIFactory.AddImage(ringBg, UIFactory.Ring, new Color(1f, 1f, 1f, 0.1f), false);
            var ring = UIFactory.Stretch("Ring", ringBg);
            var ringImg = UIFactory.AddImage(ring, UIFactory.Ring, UIFactory.Accent, false);
            ringImg.type = Image.Type.Filled;
            ringImg.fillMethod = Image.FillMethod.Radial360;
            ringImg.fillOrigin = (int)Image.Origin360.Top;
            ringImg.fillClockwise = true;
            var pctRt = UIFactory.NewRect("Pct", ringBg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(220f, 80f));
            var pct = UIFactory.Label(pctRt, "", 64, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            var rangeRt = UIFactory.NewRect("Range", ringBg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -42f), new Vector2(220f, 30f));
            var range = UIFactory.Label(rangeRt, "", 20, UIFactory.TextDim, TextAnchor.MiddleCenter, FontStyle.Normal);

            // three tiles
            string[] titles = { "TRAJET", "COMPTEUR", "VITESSE" };
            var values = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                var t = UIFactory.NewRect("Tile" + i, page, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f + i * 172f, -300f), new Vector2(160f, 100f));
                UIFactory.AddImage(t, UIFactory.RoundedSmall, Tile, false);
                var tt = UIFactory.NewRect("T", t, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -8f), new Vector2(140f, 28f));
                UIFactory.Label(tt, titles[i], 16, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Italic);
                var tv = UIFactory.NewRect("V", t, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(14f, 10f), new Vector2(140f, 50f));
                values[i] = UIFactory.Label(tv, "", 28, Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            }

            var modeRt = UIFactory.NewRect("ModeTitle", page, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(30f, -440f), new Vector2(300f, 30f));
            UIFactory.Label(modeRt, "MODE DE CONDUITE", 18, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Italic);
            new Widgets.Segmented(page, new[] { "ECO", "DRIVE", "SPORT" }, (int)s.rideMode, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -486f), 500f, 60f, i => { s.rideMode = (RideMode)i; Save(s); });
            var lightRt = UIFactory.NewRect("LightTitle", page, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(30f, -550f), new Vector2(300f, 30f));
            UIFactory.Label(lightRt, "ÉCLAIRAGE", 18, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Italic);
            new Widgets.Segmented(page, new[] { "AUTO", "ALLUMÉ", "ÉTEINT" }, (int)s.lightsMode, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -596f), 500f, 60f, i => { s.lightsMode = (LightsMode)i; Save(s); });

            return () =>
            {
                float bat = s.BatteryPercent;
                ringImg.fillAmount = Mathf.Clamp01(bat / 100f);
                ringImg.color = bat > 20f ? UIFactory.Accent : new Color(1f, 0.35f, 0.25f);
                pct.text = Mathf.RoundToInt(bat) + "%";
                range.text = "≈ " + Mathf.RoundToInt(s.EstimatedRangeKm) + " km d'autonomie";
                values[0].text = (s.TripMeters / 1000f).ToString("0.00") + " km";
                values[1].text = (PlayerProfile.Ensure().totalMeters / 1000.0).ToString("0.0") + " km";
                values[2].text = Mathf.RoundToInt(s.SpeedKmh) + " km/h";
            };
        }

        // ------------------------------------------------------------------ settings

        static void BuildSettings(RectTransform page, ScooterController s)
        {
            var spec = s.spec;
            float y = -30f;
            const float Step = 108f;

            // speed limit
            float top = spec.topSpeedKmh;
            float limit = s.customLimitKmh > 0f ? s.customLimitKmh : top;
            Text speedVal = null;
            SettingRow(page, "Vitesse maximale", ref y, Step, true, "", out speedVal);
            speedVal.text = Mathf.RoundToInt(limit) + " km/h";
            Widgets.MakeSlider(page, new Vector2(0f, 1f), new Vector2(28f, y + Step - 62f), 500f, 6f, top, limit, v =>
            {
                s.customLimitKmh = v >= top - 0.5f ? 0f : v;
                speedVal.text = Mathf.RoundToInt(v) + " km/h";
                Save(s);
            }, true);

            bool hasAccel = spec.category >= 2;
            SettingRow(page, "Accélération", ref y, Step, hasAccel, "Réservé aux catégories 2 et plus", out var accVal);
            if (hasAccel)
            {
                accVal.text = Mathf.RoundToInt(s.accelerationSetting * 100f) + " %";
                Widgets.MakeSlider(page, new Vector2(0f, 1f), new Vector2(28f, y + Step - 62f), 500f, 40f, 100f, s.accelerationSetting * 100f, v =>
                {
                    s.accelerationSetting = v / 100f;
                    accVal.text = Mathf.RoundToInt(v) + " %";
                    Save(s);
                }, true);
            }

            bool hasPower = spec.category >= 3;
            SettingRow(page, "Puissance", ref y, Step, hasPower, "Réservé aux catégories 3 et plus", out var powVal);
            if (hasPower)
            {
                powVal.text = Mathf.RoundToInt(s.powerSetting * 100f) + " %";
                Widgets.MakeSlider(page, new Vector2(0f, 1f), new Vector2(28f, y + Step - 62f), 500f, 50f, 100f, s.powerSetting * 100f, v =>
                {
                    s.powerSetting = v / 100f;
                    powVal.text = Mathf.RoundToInt(v) + " %";
                    Save(s);
                }, true);
            }

            bool hasRegen = spec.regenStrength > 0.05f;
            SettingRow(page, "Freinage régénératif", ref y, Step, hasRegen, "Non disponible sur ce modèle", out var regVal);
            if (hasRegen)
            {
                regVal.text = Mathf.RoundToInt(s.regenSetting * 100f) + " %";
                Widgets.MakeSlider(page, new Vector2(0f, 1f), new Vector2(28f, y + Step - 62f), 500f, 0f, 100f, s.regenSetting * 100f, v =>
                {
                    s.regenSetting = v / 100f;
                    regVal.text = Mathf.RoundToInt(v) + " %";
                    Save(s);
                }, true);
            }

            if (spec.drive == DriveLayout.Dual)
            {
                Widgets.RowLabel(page, "Moteurs", y - 24f, 30f, 24);
                new Widgets.Segmented(page, new[] { "1 MOTEUR", "2 MOTEURS" }, s.singleMotor ? 0 : 1, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, y - 72f), 500f, 56f, i => { s.singleMotor = i == 0; Save(s); }, 18);
            }
        }

        static void SettingRow(RectTransform page, string title, ref float y, float step, bool available, string unavailable, out Text value)
        {
            var label = Widgets.RowLabel(page, title, y, 30f, 24);
            value = Widgets.ValueLabel(page, y, -30f, 180f);
            if (!available)
            {
                label.color = new Color(1f, 1f, 1f, 0.35f);
                value.text = "";
                var noteRt = UIFactory.NewRect("Unavailable", page, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(30f, y - 40f), new Vector2(500f, 30f));
                UIFactory.Label(noteRt, unavailable, 18, new Color(1f, 1f, 1f, 0.35f), TextAnchor.MiddleLeft, FontStyle.Normal);
            }
            y -= step;
        }

        // ------------------------------------------------------------------ info

        static void BuildInfo(RectTransform page, ScooterSpec spec)
        {
            float wheelInches = spec.wheelRadius * 2f / 0.0254f;
            string drive = spec.drive == DriveLayout.Dual ? "2 moteurs" : spec.drive == DriveLayout.Front ? "Moteur avant" : "Moteur arrière";
            var rows = new[]
            {
                new KeyValuePair<string, string>("Modèle", spec.displayName),
                new KeyValuePair<string, string>("Catégorie", spec.category.ToString()),
                new KeyValuePair<string, string>("Vitesse maximale", Mathf.RoundToInt(spec.topSpeedKmh) + " km/h"),
                new KeyValuePair<string, string>("Puissance crête", spec.peakPowerW >= 1000f ? (spec.peakPowerW / 1000f).ToString("0.#") + " kW" : Mathf.RoundToInt(spec.peakPowerW) + " W"),
                new KeyValuePair<string, string>("Transmission", drive),
                new KeyValuePair<string, string>("Batterie", Mathf.RoundToInt(spec.batteryWh) + " Wh"),
                new KeyValuePair<string, string>("Poids", Mathf.RoundToInt(spec.massKg) + " kg"),
                new KeyValuePair<string, string>("Roues", Mathf.RoundToInt(wheelInches) + " pouces" + (spec.offroadTires ? " tout-terrain" : "")),
                new KeyValuePair<string, string>("Suspensions", spec.visibleFrontSpring || spec.visibleRearSpring ? "Avant et arrière" : "Pneus et deck"),
                new KeyValuePair<string, string>("Prix", spec.price > 0 ? PlayerProfile.FormatMoney(spec.price) : "Offerte")
            };
            float y = -24f;
            foreach (var kv in rows)
            {
                string k = kv.Key, v = kv.Value;
                var row = UIFactory.NewRect("Info_" + k, page, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(510f, 54f));
                UIFactory.AddImage(row, UIFactory.RoundedSmall, Tile, false);
                var kr = UIFactory.NewRect("K", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(240f, 40f));
                UIFactory.Label(kr, k, 20, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Normal);
                var vr = UIFactory.NewRect("V", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(260f, 40f));
                UIFactory.Label(vr, v, 22, Color.white, TextAnchor.MiddleRight);
                y -= 62f;
            }
        }
    }
}
