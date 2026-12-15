using System;
using System.Collections.Generic;
using ElectricRide.CameraSystem;
using ElectricRide.City;
using ElectricRide.Core;
using ElectricRide.Pets;
using ElectricRide.Player;
using ElectricRide.Scooter;
using UnityEngine;
using UnityEngine.UI;

namespace ElectricRide.UI
{
    /// <summary>
    /// The shop counters: Volt Showroom (buy a scooter, put one in service), Custom Lab
    /// (paint and parts, live on the lift) and Urban Wear (clothes tried on the player).
    /// They open as a panel on the right so the shop, the stage or the player stay in view.
    /// </summary>
    public sealed partial class MenuManager
    {
        static readonly Color Gold = new Color(1f, 0.82f, 0.25f);
        static readonly Color ButtonGreen = new Color(0.12f, 0.55f, 0.32f, 1f);
        static readonly Color ButtonGrey = new Color(0.28f, 0.29f, 0.32f, 1f);
        static readonly Color Selected = new Color(0.24f, 0.86f, 0.52f, 0.26f);

        Text walletText;
        string showroomPick, labScooter;
        int showroomCategory = -1, labPart, clothesSlot;
        string clothesPreview;

        /// <summary>Shop panel on the right of the screen (the game is paused behind it).</summary>
        RectTransform OpenSide(string title, string subtitle, float width = 800f)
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
            // soft shade on the right half so the panel reads well over a bright shop
            var shade = UIFactory.NewRect("Shade", safe, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            shade.anchorMin = new Vector2(0.45f, 0f);
            shade.anchorMax = new Vector2(1f, 1f);
            shade.offsetMin = shade.offsetMax = Vector2.zero;
            UIFactory.AddImage(shade, null, new Color(0f, 0f, 0f, 0.18f), false);

            var card = UIFactory.NewRect("Card", safe, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            card.anchorMin = new Vector2(1f, 0f);
            card.anchorMax = new Vector2(1f, 1f);
            card.offsetMin = new Vector2(-24f - width, 24f);
            card.offsetMax = new Vector2(-24f, -24f);
            UIFactory.AddImage(card, UIFactory.Rounded, new Color(0.045f, 0.055f, 0.07f, 0.95f));
            var titleRt = UIFactory.NewRect("Title", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -22f), new Vector2(width - 170f, 56f));
            UIFactory.Label(titleRt, title, 38, Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            var subRt = UIFactory.NewRect("Subtitle", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(38f, -76f), new Vector2(width - 330f, 30f));
            var sub = UIFactory.Label(subRt, subtitle, 20, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Italic);
            sub.resizeTextForBestFit = true;
            sub.resizeTextMinSize = 14;
            sub.resizeTextMaxSize = 20;
            var wallet = UIFactory.NewRect("Wallet", card, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-120f, -92f), new Vector2(260f, 34f));
            walletText = UIFactory.Label(wallet, PlayerProfile.FormatMoney(PlayerProfile.Ensure().money), 26, Gold, TextAnchor.MiddleRight, FontStyle.Bold);
            Widgets.IconButton(card, "close", new Vector2(1f, 1f), new Vector2(-54f, -50f), 70f, Close);
            content = UIFactory.Stretch("Content", card);
            content.offsetMax = new Vector2(0f, -122f);
            refresh = () => { if (walletText != null) walletText.text = PlayerProfile.FormatMoney(PlayerProfile.Ensure().money); };
            return content;
        }

        static Text Line(RectTransform parent, string text, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, int font, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = UIFactory.NewRect("Text", parent, anchor, pivot, pos, size);
            var t = UIFactory.Label(rt, text, font, color, align, style);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.raycastTarget = false;
            return t;
        }

        HoldButton Tap(RectTransform rt, Image bg, Action onTap)
        {
            var b = rt.gameObject.AddComponent<HoldButton>();
            b.visual = bg;
            b.idle = bg.color;
            b.held = new Color(UIFactory.Accent.r, UIFactory.Accent.g, UIFactory.Accent.b, 0.5f);
            b.Pressed += onTap;
            return b;
        }

        void Status(RectTransform c, string text, bool error)
        {
            Line(c, text, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 118f), new Vector2(720f, 34f), 19,
                error ? new Color(1f, 0.5f, 0.45f) : UIFactory.TextDim, TextAnchor.MiddleCenter);
        }

        // ================================================================== Volt Showroom

        public void OpenShowroom()
        {
            var profile = PlayerProfile.Ensure();
            var catalog = ScooterCatalog.All;
            if (string.IsNullOrEmpty(showroomPick) || ScooterCatalog.Get(showroomPick) == null)
            {
                // start on the next model to buy, else the one in service
                showroomPick = profile.currentScooter;
                foreach (var sp in catalog)
                    if (!profile.ownedScooters.Contains(sp.id)) { showroomPick = sp.id; break; }
            }
            var spec = ScooterCatalog.Get(showroomPick) ?? ScooterCatalog.Starter;
            if (showroomCategory < 0) showroomCategory = spec.category - 1;
            var c = OpenSide("VOLT SHOWROOM", "Ton modèle tourne sur le plateau");
            var director = ShopDirector.Current;
            if (director != null)
            {
                director.ShowOnStage("showroom", spec.id);
                if (director.StageView("showroom", out var cam, out var target))
                {
                    ThirdPersonCamera.Showcase(cam, target, 44f);
                    director.Present("showroom", cam);
                }
            }

            int maxCat = 1;
            foreach (var sp in catalog) maxCat = Mathf.Max(maxCat, sp.category);
            var tabs = new string[maxCat];
            for (int i = 0; i < maxCat; i++) tabs[i] = "CAT. " + (i + 1);
            new Widgets.Segmented(c, tabs, Mathf.Clamp(showroomCategory, 0, maxCat - 1), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f),
                740f, 56f, i =>
                {
                    showroomCategory = i;
                    foreach (var sp in ScooterCatalog.All)
                        if (sp.category == i + 1) { showroomPick = sp.id; break; }
                    OpenShowroom();
                }, 19);

            // models of the category
            float y = -78f;
            foreach (var sp in catalog)
            {
                if (sp.category != showroomCategory + 1) continue;
                bool sel = sp.id == spec.id, owned = profile.ownedScooters.Contains(sp.id);
                var row = UIFactory.NewRect("Model_" + sp.id, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(740f, 62f));
                var bg = UIFactory.AddImage(row, UIFactory.RoundedSmall, sel ? Selected : UIFactory.CardLight);
                var dot = UIFactory.NewRect("Dot", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(12f, 40f));
                UIFactory.AddImage(dot, UIFactory.RoundedSmall, sp.accentColor, false);
                Line(row, sp.displayName, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(330f, 40f), 25, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                Line(row, Mathf.RoundToInt(sp.topSpeedKmh) + " km/h", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40f, 0f), new Vector2(140f, 40f), 20, UIFactory.TextDim, TextAnchor.MiddleCenter);
                string right = sp.id == profile.currentScooter ? "EN SERVICE" : owned ? "POSSÉDÉE" : PlayerProfile.FormatMoney(sp.price);
                Line(row, right, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(220f, 40f), 22,
                    owned ? UIFactory.Accent : Gold, TextAnchor.MiddleRight, FontStyle.Bold);
                string pick = sp.id;
                if (!sel) Tap(row, bg, () => { showroomPick = pick; OpenShowroom(); });
                y -= 70f;
            }

            // the chosen model
            y -= 10f;
            Line(c, spec.displayName.ToUpperInvariant(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, y), new Vector2(720f, 50f), 36, Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            y -= 50f;
            if (!string.IsNullOrEmpty(spec.description))
            {
                Line(c, spec.description, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, y), new Vector2(720f, 54f), 19, UIFactory.TextDim, TextAnchor.UpperLeft);
                y -= 62f;
            }
            float wheelInches = spec.wheelRadius * 2f / 0.0254f;
            string drive = spec.drive == DriveLayout.Dual ? "2 moteurs" : "1 moteur";
            string[] k = { "VITESSE MAX", "PUISSANCE", "BATTERIE", "POIDS", "ROUES", "SUSPENSIONS" };
            string[] v =
            {
                Mathf.RoundToInt(spec.topSpeedKmh) + " km/h",
                (spec.peakPowerW >= 1000f ? (spec.peakPowerW / 1000f).ToString("0.#") + " kW" : Mathf.RoundToInt(spec.peakPowerW) + " W") + " · " + drive,
                Mathf.RoundToInt(spec.batteryWh) + " Wh",
                Mathf.RoundToInt(spec.massKg) + " kg",
                Mathf.RoundToInt(wheelInches) + " pouces" + (spec.offroadTires ? " tout-terrain" : ""),
                spec.visibleFrontSpring && spec.visibleRearSpring ? "Avant + arrière" : spec.visibleFrontSpring ? "Avant" : spec.visibleRearSpring ? "Arrière" : "Pneus"
            };
            for (int i = 0; i < 6; i++)
            {
                int col = i % 2, row = i / 2;
                var t = UIFactory.NewRect("Spec" + i, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2((col - 0.5f) * 370f, y - row * 82f), new Vector2(360f, 74f));
                UIFactory.AddImage(t, UIFactory.RoundedSmall, UIFactory.CardLight, false);
                Line(t, k[i], new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(340f, 24f), 15, UIFactory.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
                Line(t, v[i], new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(340f, 34f), 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            // action
            bool ownedSel = profile.ownedScooters.Contains(spec.id);
            bool riding = player != null && player.CurrentScooter != null;
            if (spec.id == profile.currentScooter)
            {
                Status(c, "C'est ta trottinette en service.", false);
                Widgets.Button(c, "EN SERVICE", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(720f, 80f), ButtonGrey, null, 28);
            }
            else if (ownedSel)
            {
                Status(c, riding ? "Descends de ta trottinette pour en changer." : "Elle remplacera celle qui est garée dehors.", false);
                Widgets.Button(c, "METTRE EN SERVICE", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(720f, 80f),
                    riding ? ButtonGrey : ButtonGreen, () =>
                    {
                        if (riding) return;
                        profile.currentScooter = spec.id;
                        profile.Save();
                        ScooterSelected?.Invoke(spec.id);
                        OpenShowroom();
                    }, 28);
            }
            else
            {
                bool afford = profile.money >= spec.price;
                Status(c, afford ? "Paiement immédiat, la trottinette t'attend devant la boutique." : "Il te manque " + PlayerProfile.FormatMoney(spec.price - profile.money) + ". Fais des livraisons au Dépôt !", !afford);
                Widgets.Button(c, "ACHETER · " + PlayerProfile.FormatMoney(spec.price), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(720f, 80f),
                    afford ? new Color(0.85f, 0.6f, 0.1f, 1f) : ButtonGrey, () =>
                    {
                        if (!profile.BuyScooter(spec)) return;
                        profile.Save();
                        if (hud != null) hud.ShowToast("Félicitations ! La " + spec.displayName + " est à toi.");
                        OpenShowroom();
                    }, 28);
            }
        }

        // ================================================================== Custom Lab

        static readonly string[] LabParts = { "CADRE", "ACCENTS", "PLATEAU", "JANTES", "POIGNÉES", "ÉTRIERS", "RESSORTS", "NÉONS", "PHARE" };

        public void OpenCustomLab()
        {
            var profile = PlayerProfile.Ensure();
            if (string.IsNullOrEmpty(labScooter) || !profile.ownedScooters.Contains(labScooter)) labScooter = profile.currentScooter;
            var spec = ScooterCatalog.Get(labScooter) ?? ScooterCatalog.Starter;
            var c = OpenSide("CUSTOM LAB", "En direct sur le pont élévateur");
            var director = ShopDirector.Current;
            if (director != null)
            {
                var lab = director.Get("custom");
                if (lab != null && lab.stageId != spec.id) director.ShowOnLift(spec.id);
                if (director.StageView("custom", out var cam, out var target)) ThirdPersonCamera.Showcase(cam, target, 46f);
            }

            // which scooter: previous / next among the ones owned
            var owned = profile.ownedScooters;
            int idx = Mathf.Max(0, owned.IndexOf(spec.id));
            var selector = UIFactory.NewRect("Selector", c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(740f, 62f));
            UIFactory.AddImage(selector, UIFactory.RoundedSmall, UIFactory.CardLight, false);
            Line(selector, spec.displayName + (spec.id == profile.currentScooter ? "  ·  en service" : ""), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(520f, 44f), 25, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (owned.Count > 1)
            {
                Widgets.Button(selector, "<", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(70f, 50f), ButtonGrey,
                    () => { labScooter = owned[(idx - 1 + owned.Count) % owned.Count]; OpenCustomLab(); }, 30);
                Widgets.Button(selector, ">", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(70f, 50f), ButtonGrey,
                    () => { labScooter = owned[(idx + 1) % owned.Count]; OpenCustomLab(); }, 30);
            }

            // parts: 3 x 3 tabs
            for (int i = 0; i < LabParts.Length; i++)
            {
                int col = i % 3, row = i / 3;
                bool on = i == labPart;
                var tab = UIFactory.NewRect("Part" + i, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2((col - 1) * 248f, -82f - row * 58f), new Vector2(240f, 50f));
                var bg = UIFactory.AddImage(tab, UIFactory.RoundedSmall, on ? new Color(0.55f, 0.18f, 0.85f, 0.9f) : UIFactory.CardLight);
                Line(tab, LabParts[i], new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(230f, 40f), 19, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                int pick = i;
                if (!on) Tap(tab, bg, () => { labPart = pick; OpenCustomLab(); });
            }

            var custom = profile.GetCustomization(spec.id);
            float top = -270f;
            Action<ScooterCustomization, int, string> apply = (next, price, what) =>
            {
                if (price > 0 && !profile.TrySpend(price))
                {
                    if (hud != null) hud.ShowToast("Pas assez d'argent : il faut " + PlayerProfile.FormatMoney(price) + ".");
                    OpenCustomLab();
                    return;
                }
                profile.SetCustomization(next);
                profile.Save();
                if (ShopDirector.Current != null) ShopDirector.Current.RefreshStage("custom");
                foreach (var sc in UnityEngine.Object.FindObjectsByType<ScooterController>(FindObjectsSortMode.None))
                    if (sc.spec != null && sc.spec.id == next.id && sc.enabled) ScooterModelBuilder.ApplyLook(sc);
                OpenCustomLab();
            };

            switch (labPart)
            {
                case 0:
                    Swatches(c, top, ScooterLook.BodyPaints, custom.body + 1, spec.bodyColor, "Usine", i => { var n = custom; n.body = i - 1; apply(n, i > 0 ? ScooterLook.BodyPaints[i - 1].price : 0, "cadre"); });
                    break;
                case 1:
                    Swatches(c, top, ScooterLook.AccentPaints, custom.accent + 1, spec.accentColor, "Usine", i => { var n = custom; n.accent = i - 1; apply(n, i > 0 ? ScooterLook.AccentPaints[i - 1].price : 0, "accents"); });
                    break;
                case 2:
                    Swatches(c, top, ScooterLook.DeckTapes, custom.deck + 1, spec.deckColor, "Usine", i => { var n = custom; n.deck = i - 1; apply(n, i > 0 ? ScooterLook.DeckTapes[i - 1].price : 0, "plateau"); });
                    break;
                case 3:
                    Swatches(c, top, ScooterLook.RimFinishes, custom.rims, spec.category <= 2 ? new Color(0.64f, 0.65f, 0.68f) : new Color(0.03f, 0.03f, 0.035f), "Usine",
                        i => { var n = custom; n.rims = i; apply(n, i > 0 ? ScooterLook.RimFinishes[i - 1].price : 0, "jantes"); });
                    break;
                case 4:
                    Swatches(c, top, ScooterLook.GripColors, custom.grips, new Color(0.03f, 0.03f, 0.032f), "Usine",
                        i => { var n = custom; n.grips = i; apply(n, i > 0 ? ScooterLook.GripColors[i - 1].price : 0, "poignées"); });
                    break;
                case 5:
                    Swatches(c, top, ScooterLook.CaliperColors, custom.calipers, spec.category >= 3 ? spec.accentColor : new Color(0.06f, 0.06f, 0.065f), "Usine",
                        i => { var n = custom; n.calipers = i; apply(n, i > 0 ? ScooterLook.CaliperColors[i - 1].price : 0, "étriers"); });
                    break;
                case 6:
                    if (!spec.visibleFrontSpring && !spec.visibleRearSpring)
                        Line(c, "Ce modèle n'a pas de ressorts apparents : les suspensions se changent sur les catégories 2 et plus.", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                            new Vector2(0f, top), new Vector2(700f, 80f), 21, UIFactory.TextDim, TextAnchor.MiddleCenter);
                    else
                        Swatches(c, top, ScooterLook.SpringColors, custom.springs, ScooterLook.From(spec, custom).accent, "Accent",
                            i => { var n = custom; n.springs = i; apply(n, i > 0 ? ScooterLook.SpringColors[i - 1].price : 0, "ressorts"); });
                    break;
                case 7:
                    if (spec.category < 2)
                    {
                        Line(c, "Les néons sous le plateau se montent sur les catégories 2 et plus.", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                            new Vector2(0f, top), new Vector2(700f, 80f), 21, UIFactory.TextDim, TextAnchor.MiddleCenter);
                        break;
                    }
                    new Widgets.Segmented(c, new[] { "NÉONS ÉTEINTS", "NÉONS ALLUMÉS · " + ScooterLook.UnderglowPrice + " €" }, custom.underglow ? 1 : 0,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, top), 740f, 56f, i =>
                        {
                            var n = custom; n.underglow = i == 1;
                            apply(n, n.underglow && !custom.underglow ? ScooterLook.UnderglowPrice : 0, "néons");
                        }, 19);
                    Swatches(c, top - 80f, ScooterLook.LedColors, custom.led, ScooterLook.From(spec, custom).accent, "Accent",
                        i => { var n = custom; n.led = i; apply(n, i > 0 ? ScooterLook.LedColors[i - 1].price : 0, "couleur des néons"); });
                    break;
                default:
                    new Widgets.Segmented(c, new[] { "BLANC FROID · usine", "BLANC CHAUD · " + ScooterLook.WarmLightPrice + " €" }, custom.warmLight ? 1 : 0,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, top), 740f, 56f, i =>
                        {
                            var n = custom; n.warmLight = i == 1;
                            apply(n, n.warmLight && !custom.warmLight ? ScooterLook.WarmLightPrice : 0, "phare");
                        }, 19);
                    Line(c, "Le phare chaud éclaire jaune comme une ampoule, le froid comme une LED blanche.", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, top - 90f), new Vector2(700f, 60f), 20, UIFactory.TextDim, TextAnchor.MiddleCenter);
                    break;
            }
            Status(c, "Chaque pièce est payée à la pose. Les pièces d'usine sont gratuites.", false);
        }

        /// <summary>Colour swatches: the factory option first (free), then the catalogue with names and prices.</summary>
        void Swatches(RectTransform c, float top, ScooterLook.Paint[] list, int current, Color factory, string factoryName, Action<int> pick)
        {
            const int Cols = 5;
            const float W = 148f, H = 132f;
            for (int i = 0; i <= list.Length; i++)
            {
                int col = i % Cols, row = i / Cols;
                bool on = i == current;
                Color color = i == 0 ? factory : list[i - 1].color;
                var cell = UIFactory.NewRect("Swatch" + i, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2((col - (Cols - 1) * 0.5f) * W, top - row * H), new Vector2(W - 8f, H - 8f));
                var bg = UIFactory.AddImage(cell, UIFactory.RoundedSmall, on ? Selected : UIFactory.CardLight);
                var ring = UIFactory.NewRect("Ring", cell, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(62f, 62f));
                UIFactory.AddImage(ring, UIFactory.Circle, on ? Color.white : new Color(1f, 1f, 1f, 0.15f), false);
                var dot = UIFactory.NewRect("Color", ring, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52f, 52f));
                UIFactory.AddImage(dot, UIFactory.Circle, new Color(color.r, color.g, color.b, 1f), false);
                Line(cell, i == 0 ? factoryName : list[i - 1].name, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(W - 14f, 26f), 15,
                    Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                Line(cell, on ? "posé" : i == 0 ? "gratuit" : list[i - 1].price + " €", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(W - 14f, 22f), 15,
                    on ? UIFactory.Accent : Gold, TextAnchor.MiddleCenter);
                int index = i;
                if (!on) Tap(cell, bg, () => pick(index));
            }
        }

        // ================================================================== Urban Wear

        static readonly string[] ClothesTabs = { "HAUTS", "PANTALONS", "CHAUSSURES", "CASQUES" };

        public void OpenClothes()
        {
            var profile = PlayerProfile.Ensure();
            string pending = clothesPreview;
            var c = OpenSide("URBAN WEAR", "Touche un article pour l'essayer");
            clothesPreview = pending;
            var slot = (ClothesCatalog.Slot)clothesSlot;
            var list = ClothesCatalog.List(slot);
            string worn = Worn(profile, slot);
            if (string.IsNullOrEmpty(clothesPreview)) clothesPreview = worn;
            var rider = player != null ? player.GetComponentInChildren<RiderAnimator>(true) : null;

            // face the customer to the shop and frame them like in a mirror
            if (player != null)
            {
                var shop = ShopDirector.Current != null ? ShopDirector.Current.Get("clothes") : null;
                Vector3 face = shop != null ? shop.layout.Front : player.transform.forward;
                if (shop != null)
                {
                    // turn towards the inside of the shop (away from the counter wall)
                    Vector3 toCenter = shop.layout.center - player.transform.position;
                    toCenter.y = 0f;
                    if (toCenter.sqrMagnitude > 0.5f) face = toCenter.normalized;
                }
                player.transform.rotation = Quaternion.LookRotation(new Vector3(face.x, 0f, face.z), Vector3.up);
                Vector3 chest = player.transform.position + Vector3.up * (slot == ClothesCatalog.Slot.Shoes ? 0.55f : slot == ClothesCatalog.Slot.Helmet ? 1.45f : 1.05f);
                float dist = slot == ClothesCatalog.Slot.Shoes ? 2.0f : slot == ClothesCatalog.Slot.Helmet ? 1.6f : 3.1f;
                Vector3 camPos = chest + player.transform.forward * dist + player.transform.right * -0.35f + Vector3.up * 0.15f;
                ThirdPersonCamera.Showcase(camPos, chest, 46f);
            }
            PreviewOutfit(profile, slot, clothesPreview, rider);
            onClose = () =>
            {
                // back to what is actually worn
                clothesPreview = null;
                if (player != null) player.ApplyOutfit(ClothesCatalog.For(profile));
                if (rider != null) rider.SetHelmet(player != null && player.State != PlayerState.OnFoot);
            };

            new Widgets.Segmented(c, ClothesTabs, clothesSlot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), 740f, 56f, i =>
            {
                clothesSlot = i;
                clothesPreview = Worn(profile, (ClothesCatalog.Slot)i);
                OpenClothes();
            }, 18);

            float y = -76f;
            foreach (var item in list)
            {
                bool sel = item.id == clothesPreview, isWorn = item.id == worn, owned = profile.OwnsClothes(item.id, item.price);
                var row = UIFactory.NewRect("Item_" + item.id, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(740f, 50f));
                var bg = UIFactory.AddImage(row, UIFactory.RoundedSmall, sel ? Selected : UIFactory.CardLight);
                var dot = UIFactory.NewRect("Dot", row, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(34f, 0f), new Vector2(36f, 36f));
                UIFactory.AddImage(dot, UIFactory.Circle, new Color(item.color.r, item.color.g, item.color.b, 1f) * (item.denim ? new Color(0.35f, 0.45f, 0.7f, 1f) : Color.white), false);
                Line(row, item.name, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(66f, 0f), new Vector2(420f, 40f), 21, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                string right = isWorn ? "PORTÉ" : owned ? "À TOI" : PlayerProfile.FormatMoney(item.price);
                Line(row, right, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(200f, 40f), 21,
                    isWorn || owned ? UIFactory.Accent : Gold, TextAnchor.MiddleRight, FontStyle.Bold);
                string id = item.id;
                if (!sel) Tap(row, bg, () => { clothesPreview = id; OpenClothes(); });
                y -= 56f;
            }

            var chosen = ClothesCatalog.Find(slot, clothesPreview);
            bool chosenOwned = profile.OwnsClothes(chosen.id, chosen.price);
            if (chosen.id == worn)
            {
                Status(c, "Tu portes déjà « " + chosen.name + " ».", false);
                Widgets.Button(c, "PORTÉ", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(720f, 80f), ButtonGrey, null, 28);
            }
            else if (chosenOwned)
            {
                Status(c, "Déjà dans ta garde-robe.", false);
                Widgets.Button(c, "PORTER", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(720f, 80f), ButtonGreen, () =>
                {
                    Wear(profile, slot, chosen.id);
                    OpenClothes();
                }, 28);
            }
            else
            {
                bool afford = profile.money >= chosen.price;
                Status(c, afford ? "Tu l'essaies en ce moment. Acheté une fois, il est à toi pour toujours." : "Il te manque " + PlayerProfile.FormatMoney(chosen.price - profile.money) + ".", !afford);
                Widgets.Button(c, "ACHETER ET PORTER · " + PlayerProfile.FormatMoney(chosen.price), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f),
                    new Vector2(720f, 80f), afford ? new Color(0.85f, 0.22f, 0.45f, 1f) : ButtonGrey, () =>
                    {
                        if (!profile.TrySpend(chosen.price)) return;
                        if (!profile.ownedClothes.Contains(chosen.id)) profile.ownedClothes.Add(chosen.id);
                        Wear(profile, slot, chosen.id);
                        if (hud != null) hud.ShowToast("« " + chosen.name + " » ajouté à ta garde-robe !");
                        OpenClothes();
                    }, 26);
            }
        }

        // ================================================================== Pattes & Co

        int petTab, petCoat, petCollar, petName;

        public void OpenPetShop()
        {
            var profile = PlayerProfile.Ensure();
            var c = OpenSide("PATTES & CO", "Il te suit partout, même en trottinette");
            var director = ShopDirector.Current;
            if (director != null && director.StageView("pets", out var cam, out var target)) ThirdPersonCamera.Showcase(cam, target, 50f);
            onClose = () =>
            {
                // the animals in the pen go back to their own coat
                if (ShopDirector.Current == null) return;
                foreach (var sp in PetCatalog.All)
                {
                    var rig = ShopDirector.Current.PetDisplay(sp.id);
                    if (rig != null) PetModel.Recolor(rig, sp.coats[0], 0);
                }
            };

            var tabs = new string[PetCatalog.All.Length + 1];
            for (int i = 0; i < PetCatalog.All.Length; i++) tabs[i] = PetCatalog.All[i].name.ToUpperInvariant();
            tabs[tabs.Length - 1] = "MES ANIMAUX";
            new Widgets.Segmented(c, tabs, petTab, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), 740f, 56f, i =>
            {
                petTab = i; petCoat = 0; petCollar = 0; petName = 0;
                OpenPetShop();
            }, 18);

            if (petTab >= PetCatalog.All.Length)
            {
                MyPets(c, profile);
                return;
            }

            var sp0 = PetCatalog.All[petTab];
            petCoat = Mathf.Clamp(petCoat, 0, sp0.coats.Length - 1);
            var coat = sp0.coats[petCoat];
            if (director != null)
            {
                var rig = director.PetDisplay(sp0.id);
                if (rig != null) PetModel.Recolor(rig, coat, petCollar);
            }
            float y = -78f;
            Line(c, sp0.name + " · " + PlayerProfile.FormatMoney(sp0.price), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, y), new Vector2(720f, 44f), 30,
                Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            y -= 44f;
            Line(c, sp0.description, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, y), new Vector2(720f, 50f), 19, UIFactory.TextDim, TextAnchor.UpperLeft);
            y -= 62f;

            Line(c, "PELAGE", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, y), new Vector2(300f, 26f), 17, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            y -= 30f;
            for (int i = 0; i < sp0.coats.Length; i++)
            {
                var co = sp0.coats[i];
                bool on = i == petCoat;
                var cell = UIFactory.NewRect("Coat" + i, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2((i - (sp0.coats.Length - 1) * 0.5f) * 146f, y), new Vector2(138f, 104f));
                var bg = UIFactory.AddImage(cell, UIFactory.RoundedSmall, on ? Selected : UIFactory.CardLight);
                var d1 = UIFactory.NewRect("Fur", cell, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-12f, -10f), new Vector2(46f, 46f));
                UIFactory.AddImage(d1, UIFactory.Circle, new Color(co.fur.r, co.fur.g, co.fur.b, 1f), false);
                var d2 = UIFactory.NewRect("Fur2", cell, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(18f, -26f), new Vector2(30f, 30f));
                UIFactory.AddImage(d2, UIFactory.Circle, new Color(co.fur2.r, co.fur2.g, co.fur2.b, 1f), false);
                Line(cell, co.name, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(132f, 26f), 16, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                int pick = i;
                if (!on) Tap(cell, bg, () => { petCoat = pick; OpenPetShop(); });
            }
            y -= 118f;

            Line(c, "COLLIER", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, y), new Vector2(300f, 26f), 17, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            y -= 30f;
            for (int i = 0; i < PetCatalog.Collars.Length; i++)
            {
                bool on = i == petCollar;
                var cell = UIFactory.NewRect("Collar" + i, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2((i - (PetCatalog.Collars.Length - 1) * 0.5f) * 122f, y), new Vector2(114f, 70f));
                var bg = UIFactory.AddImage(cell, UIFactory.RoundedSmall, on ? Selected : UIFactory.CardLight);
                var dot = UIFactory.NewRect("Dot", cell, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(30f, 30f));
                UIFactory.AddImage(dot, UIFactory.Circle, PetCatalog.Collars[i], false);
                Line(cell, PetCatalog.CollarNames[i], new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(110f, 24f), 15, Color.white, TextAnchor.MiddleCenter);
                int pick = i;
                if (!on) Tap(cell, bg, () => { petCollar = pick; OpenPetShop(); });
            }
            y -= 84f;

            Line(c, "NOM", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, y), new Vector2(300f, 26f), 17, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            y -= 30f;
            for (int i = 0; i < sp0.names.Length; i++)
            {
                bool on = i == petName;
                int col = i % 3, row = i / 3;
                var cell = UIFactory.NewRect("Name" + i, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2((col - 1) * 246f, y - row * 58f), new Vector2(238f, 50f));
                var bg = UIFactory.AddImage(cell, UIFactory.RoundedSmall, on ? Selected : UIFactory.CardLight);
                Line(cell, sp0.names[i], new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(230f, 40f), 20, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                int pick = i;
                if (!on) Tap(cell, bg, () => { petName = pick; OpenPetShop(); });
            }

            string chosenName = sp0.names[Mathf.Clamp(petName, 0, sp0.names.Length - 1)];
            bool afford = profile.money >= sp0.price;
            Status(c, afford ? chosenName + " rentrera avec toi et voyagera dans le panier de ta trottinette." : "Il te manque " + PlayerProfile.FormatMoney(sp0.price - profile.money) + ".", !afford);
            Widgets.Button(c, "ADOPTER " + chosenName.ToUpperInvariant() + " · " + PlayerProfile.FormatMoney(sp0.price), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(720f, 80f), afford ? new Color(0.12f, 0.5f, 0.82f, 1f) : ButtonGrey, () =>
                {
                    if (!profile.TrySpend(sp0.price)) return;
                    profile.pets.Add(new OwnedPet { species = sp0.id, coat = coat.id, name = chosenName, collar = petCollar });
                    profile.companion = profile.pets.Count - 1;
                    profile.Save();
                    PetCompanion.Refresh(player);
                    if (hud != null) hud.ShowToast("Bienvenue à " + chosenName + " ! Il te suit maintenant partout.");
                    petTab = PetCatalog.All.Length;
                    OpenPetShop();
                }, 24);
        }

        void MyPets(RectTransform c, PlayerProfile profile)
        {
            if (profile.pets.Count == 0)
            {
                Line(c, "Tu n'as pas encore d'animal. Choisis un chien, un chat ou un lapin dans les onglets.", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -120f), new Vector2(680f, 90f), 22, UIFactory.TextDim, TextAnchor.MiddleCenter);
                return;
            }
            float y = -80f;
            for (int i = 0; i < profile.pets.Count && i < 7; i++)
            {
                var pet = profile.pets[i];
                var sp = PetCatalog.Get(pet.species);
                if (sp == null) continue;
                var coat = PetCatalog.GetCoat(sp, pet.coat);
                bool with = i == profile.companion;
                var row = UIFactory.NewRect("Pet" + i, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(740f, 82f));
                UIFactory.AddImage(row, UIFactory.RoundedSmall, with ? Selected : UIFactory.CardLight, false);
                var dot = UIFactory.NewRect("Fur", row, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(46f, 0f), new Vector2(52f, 52f));
                UIFactory.AddImage(dot, UIFactory.Circle, new Color(coat.fur.r, coat.fur.g, coat.fur.b, 1f), false);
                var ring = UIFactory.NewRect("Collar", dot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(34f, 8f));
                UIFactory.AddImage(ring, UIFactory.RoundedSmall, PetCatalog.Collars[Mathf.Clamp(pet.collar, 0, PetCatalog.Collars.Length - 1)], false);
                Line(row, pet.name, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(86f, 13f), new Vector2(330f, 34f), 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                Line(row, sp.name + " · " + coat.name, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(86f, -16f), new Vector2(330f, 26f), 18, UIFactory.TextDim, TextAnchor.MiddleLeft);
                int index = i;
                if (with)
                    Widgets.Button(row, "À LA MAISON", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(230f, 60f), ButtonGrey, () =>
                    {
                        profile.companion = -1;
                        profile.Save();
                        PetCompanion.Refresh(player);
                        OpenPetShop();
                    }, 19);
                else
                    Widgets.Button(row, "AVEC MOI", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(230f, 60f), ButtonGreen, () =>
                    {
                        profile.companion = index;
                        profile.Save();
                        PetCompanion.Refresh(player);
                        OpenPetShop();
                    }, 19);
                y -= 92f;
            }
            Status(c, "Un seul compagnon te suit à la fois ; les autres t'attendent à la maison.", false);
        }

        static string Worn(PlayerProfile p, ClothesCatalog.Slot slot)
        {
            string id;
            switch (slot)
            {
                case ClothesCatalog.Slot.Pants: id = p.pants; break;
                case ClothesCatalog.Slot.Shoes: id = p.shoes; break;
                case ClothesCatalog.Slot.Helmet: id = p.helmet; break;
                default: id = p.top; break;
            }
            return ClothesCatalog.Find(slot, id).id;
        }

        void Wear(PlayerProfile p, ClothesCatalog.Slot slot, string id)
        {
            switch (slot)
            {
                case ClothesCatalog.Slot.Pants: p.pants = id; break;
                case ClothesCatalog.Slot.Shoes: p.shoes = id; break;
                case ClothesCatalog.Slot.Helmet: p.helmet = id; break;
                default: p.top = id; break;
            }
            p.Save();
            if (player != null) player.ApplyOutfit(ClothesCatalog.For(p));
        }

        /// <summary>Shows an item on the player without buying it (helmet on while choosing helmets).</summary>
        void PreviewOutfit(PlayerProfile p, ClothesCatalog.Slot slot, string id, RiderAnimator rider)
        {
            if (player == null) return;
            var o = ClothesCatalog.For(p);
            var item = ClothesCatalog.Find(slot, id);
            switch (slot)
            {
                case ClothesCatalog.Slot.Pants: o.pants = item.color; o.denim = item.denim; break;
                case ClothesCatalog.Slot.Shoes: o.shoes = item.color; break;
                case ClothesCatalog.Slot.Helmet: o.helmet = item.color; o.helmetChrome = item.id == "helmet_chrome"; break;
                default: o.top = item.color; break;
            }
            player.ApplyOutfit(o);
            if (rider != null) rider.SetHelmet(slot == ClothesCatalog.Slot.Helmet || player.State != PlayerState.OnFoot);
        }
    }
}
