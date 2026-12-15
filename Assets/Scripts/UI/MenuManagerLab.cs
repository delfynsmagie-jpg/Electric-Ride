using System;
using ElectricRide.CameraSystem;
using ElectricRide.City;
using ElectricRide.Core;
using ElectricRide.Scooter;
using UnityEngine;
using UnityEngine.UI;

namespace ElectricRide.UI
{
    /// <summary>
    /// Custom Lab: colours, parts that change the model (rim designs, mirrors, windscreen,
    /// phone mount, top case or rear wing) and performance parts (motor, battery, brakes,
    /// tyres). The scooter stands on a white turntable on the lift: drag a finger on the left
    /// of the screen to turn it and tilt the view, pinch (or the mouse wheel) to zoom.
    /// The showroom uses the same view controls.
    /// </summary>
    public sealed partial class MenuManager
    {
        static readonly string[] LabModes = { "COULEURS", "PIÈCES", "PERFORMANCES" };
        static readonly string[] LabParts = { "CADRE", "ACCENTS", "PLATEAU", "JANTES", "POIGNÉES", "ÉTRIERS", "RESSORTS", "NÉONS", "PHARE" };
        static readonly string[] LabPieces = { "JANTES", "RÉTROS", "BULLE", "TÉLÉPHONE", "ARRIÈRE" };
        static readonly ScooterParts.Slot[] LabPieceSlots =
            { ScooterParts.Slot.Rims, ScooterParts.Slot.Mirrors, ScooterParts.Slot.Screen, ScooterParts.Slot.Phone, ScooterParts.Slot.Rear };
        static readonly Color LabViolet = new Color(0.55f, 0.18f, 0.85f, 0.9f);

        // ------------------------------------------------------------------ stage view (turn, tilt, zoom)

        sealed class StageOrbit
        {
            public string shop;
            public float pitch, zoom = 1f;
        }

        StageOrbit orbit;
        bool labOpen, showroomOpen;

        /// <summary>Current view settings of the open shop stage (tests and screenshots).</summary>
        public float OrbitZoom => orbit != null ? orbit.zoom : 1f;
        public float OrbitPitch => orbit != null ? orbit.pitch : 0f;

        public const float MinZoom = 0.45f, MaxZoom = 1.9f;

        void EnsureOrbit(string shopId)
        {
            if (orbit == null || orbit.shop != shopId) orbit = new StageOrbit { shop = shopId };
        }

        /// <summary>Puts the showcase camera where the orbit says (around the stage's framing).</summary>
        void ApplyOrbit()
        {
            var d = ShopDirector.Current;
            if (orbit == null || d == null || !d.StageView(orbit.shop, out var cam, out var target)) return;
            Vector3 off = cam - target;
            float dist = off.magnitude;
            float yaw = Mathf.Atan2(off.x, off.z);
            float basePitch = Mathf.Asin(Mathf.Clamp(off.y / Mathf.Max(0.01f, dist), -1f, 1f)) * Mathf.Rad2Deg;
            float pitch = Mathf.Clamp(basePitch + orbit.pitch, 3f, 72f) * Mathf.Deg2Rad;
            float r = dist * orbit.zoom;
            var dir = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
            ThirdPersonCamera.Showcase(target + dir * r, target, orbit.shop == "custom" ? 46f : 44f);
        }

        /// <summary>Turns the stage by hand (degrees) and tilts the view.</summary>
        public void OrbitTurn(float yawDegrees, float pitchDegrees)
        {
            var d = ShopDirector.Current;
            if (orbit == null || d == null) return;
            if (Mathf.Abs(yawDegrees) > 0.001f) d.SetStageYaw(orbit.shop, d.StageYaw(orbit.shop) + yawDegrees);
            if (Mathf.Abs(pitchDegrees) > 0.001f)
            {
                orbit.pitch = Mathf.Clamp(orbit.pitch + pitchDegrees, -12f, 45f);
                ApplyOrbit();
            }
        }

        public void OrbitZoomBy(float factor)
        {
            if (orbit == null) return;
            orbit.zoom = Mathf.Clamp(orbit.zoom * factor, MinZoom, MaxZoom);
            ApplyOrbit();
        }

        public void OrbitReset()
        {
            if (orbit == null) return;
            orbit.pitch = 0f;
            orbit.zoom = 1f;
            ApplyOrbit();
        }

        /// <summary>
        /// Touch area on the left of the shop panel and the small view buttons
        /// (zoom in, zoom out, recentre) with a hint.
        /// </summary>
        void AddOrbitControls(RectTransform content)
        {
            var card = (RectTransform)content.parent;
            var safe = (RectTransform)card.parent;
            var pad = UIFactory.Stretch("OrbitPad", safe);
            pad.SetSiblingIndex(card.GetSiblingIndex());
            UIFactory.AddImage(pad, null, new Color(0f, 0f, 0f, 0f));
            var orbitPad = pad.gameObject.AddComponent<StageOrbitPad>();
            orbitPad.Turn = OrbitTurn;
            orbitPad.Zoom = OrbitZoomBy;

            var bar = UIFactory.NewRect("ViewControls", safe, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 28f), new Vector2(560f, 76f));
            bar.SetSiblingIndex(card.GetSiblingIndex());
            Widgets.Button(bar, "+", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(76f, 76f), ButtonGrey, () => OrbitZoomBy(0.82f), 40);
            Widgets.Button(bar, "–", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(88f, 0f), new Vector2(76f, 76f), ButtonGrey, () => OrbitZoomBy(1.22f), 40);
            Widgets.Button(bar, "RECENTRER", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(176f, 0f), new Vector2(170f, 76f), ButtonGrey, OrbitReset, 19);
            // a dark pill so the hint reads over the white turntable
            var hint = UIFactory.NewRect("Hint", bar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(358f, 0f), new Vector2(250f, 76f));
            UIFactory.AddImage(hint, UIFactory.RoundedSmall, new Color(0.02f, 0.03f, 0.04f, 0.78f), false);
            var hintText = UIFactory.NewRect("Text", hint, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(226f, 70f));
            var t = UIFactory.Label(hintText, "Glisse pour tourner\nPince pour zoomer", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.raycastTarget = false;
        }

        // ================================================================== Custom Lab

        /// <summary>Opens a given page: mode 0 colours, 1 parts, 2 performance; tab inside it.</summary>
        public void OpenCustomLab(int mode, int tab)
        {
            labMode = Mathf.Clamp(mode, 0, LabModes.Length - 1);
            if (labMode == 0) labPart = tab;
            else if (labMode == 1) labPiece = tab;
            else labPerf = tab;
            OpenCustomLab();
        }

        public void OpenCustomLab()
        {
            var profile = PlayerProfile.Ensure();
            // a rebuild after a choice is not a closing: keep the view where the player left it
            if (labOpen) onClose = null;
            if (string.IsNullOrEmpty(labScooter) || !profile.ownedScooters.Contains(labScooter)) labScooter = profile.currentScooter;
            var spec = ScooterCatalog.Get(labScooter) ?? ScooterCatalog.Starter;
            var c = OpenSide("CUSTOM LAB", "Sur le plateau du pont élévateur");
            if (!labOpen) orbit = null;
            labOpen = true;
            onClose = () => { labOpen = false; orbit = null; };
            var director = ShopDirector.Current;
            if (director != null)
            {
                var lab = director.Get("custom");
                if (lab != null && lab.stageId != spec.id) director.ShowOnLift(spec.id);
            }
            EnsureOrbit("custom");
            ApplyOrbit();
            AddOrbitControls(c);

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

            new Widgets.Segmented(c, LabModes, labMode, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -76f), 740f, 56f, i =>
            {
                labMode = i;
                OpenCustomLab();
            }, 20);

            var custom = profile.GetCustomization(spec.id);
            Action<ScooterCustomization, int> apply = (next, price) =>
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
                    if (sc.spec != null && sc.spec.id == next.id)
                    {
                        ScooterModelBuilder.ApplyLook(sc);
                        if (sc.enabled) ScooterParts.ApplyUpgrades(sc);
                    }
                OpenCustomLab();
            };

            if (labMode == 1) LabPiecesPage(c, spec, custom, apply);
            else if (labMode == 2) LabPerformancePage(c, spec, custom, apply);
            else LabColoursPage(c, spec, custom, apply);
            Status(c, "Chaque pièce est payée à la pose. Les pièces d'usine sont gratuites.", false);
        }

        void SubTabs(RectTransform c, string[] names, int selected, float top, int cols, Action<int> pick)
        {
            float w = 740f / cols;
            for (int i = 0; i < names.Length; i++)
            {
                int col = i % cols, row = i / cols;
                bool on = i == selected;
                var tab = UIFactory.NewRect("Tab" + i, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2((col - (cols - 1) * 0.5f) * w, top - row * 58f), new Vector2(w - 8f, 50f));
                var bg = UIFactory.AddImage(tab, UIFactory.RoundedSmall, on ? LabViolet : UIFactory.CardLight);
                Line(tab, names[i], new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w - 14f, 40f), 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                int index = i;
                if (!on) Tap(tab, bg, () => pick(index));
            }
        }

        void LabColoursPage(RectTransform c, ScooterSpec spec, ScooterCustomization custom, Action<ScooterCustomization, int> apply)
        {
            SubTabs(c, LabParts, labPart, -146f, 3, i => { labPart = i; OpenCustomLab(); });
            float top = -330f;
            switch (labPart)
            {
                case 0:
                    Swatches(c, top, ScooterLook.BodyPaints, custom.body + 1, spec.bodyColor, "Usine", i => { var n = custom; n.body = i - 1; apply(n, i > 0 ? ScooterLook.BodyPaints[i - 1].price : 0); });
                    break;
                case 1:
                    Swatches(c, top, ScooterLook.AccentPaints, custom.accent + 1, spec.accentColor, "Usine", i => { var n = custom; n.accent = i - 1; apply(n, i > 0 ? ScooterLook.AccentPaints[i - 1].price : 0); });
                    break;
                case 2:
                    Swatches(c, top, ScooterLook.DeckTapes, custom.deck + 1, spec.deckColor, "Usine", i => { var n = custom; n.deck = i - 1; apply(n, i > 0 ? ScooterLook.DeckTapes[i - 1].price : 0); });
                    break;
                case 3:
                    Swatches(c, top, ScooterLook.RimFinishes, custom.rims,
                        spec.adminOnly ? new Color(0.83f, 0.6f, 0.2f) : spec.category <= 2 ? new Color(0.64f, 0.65f, 0.68f) : new Color(0.03f, 0.03f, 0.035f), "Usine",
                        i => { var n = custom; n.rims = i; apply(n, i > 0 ? ScooterLook.RimFinishes[i - 1].price : 0); });
                    break;
                case 4:
                    Swatches(c, top, ScooterLook.GripColors, custom.grips, new Color(0.03f, 0.03f, 0.032f), "Usine",
                        i => { var n = custom; n.grips = i; apply(n, i > 0 ? ScooterLook.GripColors[i - 1].price : 0); });
                    break;
                case 5:
                    Swatches(c, top, ScooterLook.CaliperColors, custom.calipers, spec.category >= 3 ? spec.accentColor : new Color(0.06f, 0.06f, 0.065f), "Usine",
                        i => { var n = custom; n.calipers = i; apply(n, i > 0 ? ScooterLook.CaliperColors[i - 1].price : 0); });
                    break;
                case 6:
                    if (!spec.visibleFrontSpring && !spec.visibleRearSpring)
                        Line(c, "Ce modèle n'a pas de ressorts apparents : les suspensions se changent sur les catégories 2 et plus.", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                            new Vector2(0f, top), new Vector2(700f, 80f), 21, UIFactory.TextDim, TextAnchor.MiddleCenter);
                    else
                        Swatches(c, top, ScooterLook.SpringColors, custom.springs, ScooterLook.From(spec, custom).accent, "Accent",
                            i => { var n = custom; n.springs = i; apply(n, i > 0 ? ScooterLook.SpringColors[i - 1].price : 0); });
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
                            apply(n, n.underglow && !custom.underglow ? ScooterLook.UnderglowPrice : 0);
                        }, 19);
                    Swatches(c, top - 80f, ScooterLook.LedColors, custom.led, ScooterLook.From(spec, custom).accent, "Accent",
                        i => { var n = custom; n.led = i; apply(n, i > 0 ? ScooterLook.LedColors[i - 1].price : 0); });
                    break;
                default:
                    new Widgets.Segmented(c, new[] { "BLANC FROID · usine", "BLANC CHAUD · " + ScooterLook.WarmLightPrice + " €" }, custom.warmLight ? 1 : 0,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, top), 740f, 56f, i =>
                        {
                            var n = custom; n.warmLight = i == 1;
                            apply(n, n.warmLight && !custom.warmLight ? ScooterLook.WarmLightPrice : 0);
                        }, 19);
                    Line(c, "Le phare chaud éclaire jaune comme une ampoule, le froid comme une LED blanche.", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, top - 90f), new Vector2(700f, 60f), 20, UIFactory.TextDim, TextAnchor.MiddleCenter);
                    break;
            }
        }

        void LabPiecesPage(RectTransform c, ScooterSpec spec, ScooterCustomization custom, Action<ScooterCustomization, int> apply)
        {
            labPiece = Mathf.Clamp(labPiece, 0, LabPieces.Length - 1);
            SubTabs(c, LabPieces, labPiece, -146f, 3, i => { labPiece = i; OpenCustomLab(); });
            var slot = LabPieceSlots[labPiece];
            var list = ScooterParts.List(slot);
            int current = ScooterParts.Get(custom, slot);
            float y = -276f;
            for (int i = 0; i < list.Length; i++)
            {
                int index = i;
                bool available = ScooterParts.Available(spec, slot, i);
                string right = i == current ? "POSÉ" : !available ? "" : list[i].price <= 0 ? "GRATUIT" : PlayerProfile.FormatMoney(list[i].price);
                string blurb = available ? list[i].blurb
                    : spec.adminOnly && slot == ScooterParts.Slot.Screen ? "Le carénage de course a déjà sa bulle." : "Pas compatible avec ce modèle.";
                OptionRow(c, y, list[i].name, blurb, right, i == current, available, () => apply(ScooterParts.With(custom, slot, index), list[index].price));
                y -= 86f;
            }
            if (slot == ScooterParts.Slot.Rear)
                Line(c, "Un seul équipement à l'arrière : le top case ou l'aileron.", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, y - 6f), new Vector2(700f, 40f), 19, UIFactory.TextDim, TextAnchor.MiddleCenter);
            if (slot == ScooterParts.Slot.Rims)
                Line(c, "La couleur des jantes se choisit dans COULEURS.", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, y - 6f), new Vector2(700f, 40f), 19, UIFactory.TextDim, TextAnchor.MiddleCenter);
        }

        void LabPerformancePage(RectTransform c, ScooterSpec spec, ScooterCustomization custom, Action<ScooterCustomization, int> apply)
        {
            labPerf = Mathf.Clamp(labPerf, 0, ScooterParts.PerfTitles.Length - 1);
            SubTabs(c, ScooterParts.PerfTitles, labPerf, -146f, 4, i => { labPerf = i; OpenCustomLab(); });
            var perf = (ScooterParts.Perf)labPerf;
            int current = ScooterParts.Get(custom, perf);
            var names = ScooterParts.PerfLevels[labPerf];
            float y = -218f;
            for (int i = 0; i < names.Length; i++)
            {
                int level = i;
                int price = ScooterParts.PerfPrice(spec, perf, i);
                string right = i == current ? "POSÉ" : price <= 0 ? "GRATUIT" : PlayerProfile.FormatMoney(price);
                OptionRow(c, y, names[i], ScooterParts.Effect(perf, i), right, i == current, true, () => apply(ScooterParts.With(custom, perf, level), price));
                y -= 86f;
            }
            // before / after on the model's numbers
            var g = ScooterParts.GainsFor(custom);
            string now;
            switch (perf)
            {
                case ScooterParts.Perf.Motor: now = "Puissance : " + Kw(spec.peakPowerW * g.power) + " · couple " + Mathf.RoundToInt(spec.peakTorqueNm * g.power) + " N·m par moteur"; break;
                case ScooterParts.Perf.Battery: now = "Batterie : " + Mathf.RoundToInt(spec.batteryWh * g.battery) + " Wh"; break;
                case ScooterParts.Perf.Brakes: now = "Freinage : " + Mathf.RoundToInt(spec.brakeForceN * g.brakes) + " N"; break;
                default: now = "Adhérence : " + (spec.tireGrip * g.grip).ToString("0.00") + " g"; break;
            }
            Line(c, now, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 8f), new Vector2(720f, 40f), 21, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Line(c, "La vitesse max reste celle du modèle : ces pièces donnent des reprises, de l'autonomie et de la tenue.",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 54f), new Vector2(720f, 56f), 18, UIFactory.TextDim, TextAnchor.MiddleCenter);
        }

        static string Kw(float w) => w >= 1000f ? (w / 1000f).ToString("0.#") + " kW" : Mathf.RoundToInt(w) + " W";

        void OptionRow(RectTransform c, float y, string name, string blurb, string right, bool on, bool available, Action pick)
        {
            var row = UIFactory.NewRect("Option_" + name, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(740f, 78f));
            var bg = UIFactory.AddImage(row, UIFactory.RoundedSmall, on ? Selected : UIFactory.CardLight);
            Color nameColor = available ? Color.white : new Color(1f, 1f, 1f, 0.38f);
            Line(row, name, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -6f), new Vector2(470f, 36f), 24, nameColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            Line(row, blurb, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 6f), new Vector2(520f, 30f), 16,
                available ? UIFactory.TextDim : new Color(1f, 1f, 1f, 0.32f), TextAnchor.MiddleLeft);
            Line(row, right, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(200f, 40f), 22,
                on ? UIFactory.Accent : Gold, TextAnchor.MiddleRight, FontStyle.Bold);
            if (!on && available) Tap(row, bg, pick);
        }
    }
}
