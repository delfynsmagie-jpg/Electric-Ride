using System;
using ElectricRide.City;
using ElectricRide.Core;
using ElectricRide.Scooter;
using UnityEngine;
using UnityEngine.UI;

namespace ElectricRide.UI
{
    /// <summary>
    /// The owner's screens: the code panel (reached by tapping the version five times in
    /// Paramètres) and the MENU ADMIN (money, levels, the whole collection, the Sovereign GP
    /// competition scooter, switches and teleport). Nothing here shows without the owner
    /// access, and every action checks it again.
    /// </summary>
    public sealed partial class MenuManager
    {
        static readonly Color AdminGold = new Color(0.93f, 0.68f, 0.18f, 1f);
        static readonly Color AdminGoldDark = new Color(0.42f, 0.3f, 0.07f, 1f);
        static readonly string[] AdminTabs = { "RESSOURCES", "TROTTINETTES", "POUVOIRS", "TÉLÉPORTATION" };

        int adminTab;
        string ownerCodeTyped = "";
        string ownerMessage;
        bool confirmLock;
        int versionTaps;
        float versionTapTime;

        /// <summary>Hidden entry: five quick taps on the version line in Paramètres.</summary>
        void CountVersionTap()
        {
            float now = Time.unscaledTime;
            if (now - versionTapTime > 2.5f) versionTaps = 0;
            versionTapTime = now;
            versionTaps++;
            if (versionTaps >= 5)
            {
                versionTaps = 0;
                OpenOwnerCode();
            }
        }

        // ------------------------------------------------------------------ owner code

        public void OpenOwnerCode()
        {
            var c = Open("ACCÈS PROPRIÉTAIRE", new Vector2(1100f, 660f));
            if (OwnerAccess.IsOwner)
            {
                Line(c, "Cet appareil est déverrouillé : tu es l'administrateur du jeu.", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -40f), new Vector2(960f, 50f), 26, AdminGold, TextAnchor.MiddleCenter, FontStyle.Bold);
                Widgets.Button(c, "OUVRIR LE MENU ADMIN", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(620f, 84f),
                    AdminGoldDark, OpenAdmin, 28);
                Widgets.Button(c, confirmLock ? "TOUCHE ENCORE POUR CONFIRMER" : "RETIRER L'ACCÈS DE CET APPAREIL", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -250f), new Vector2(620f, 70f), ButtonGrey, LockTapped, 21);
                Line(c, "Le code te redonne tout, à tout moment.", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -340f), new Vector2(900f, 40f), 20, UIFactory.TextDim, TextAnchor.MiddleCenter);
                return;
            }
            Line(c, "Réservé au créateur du jeu. Entre ton code propriétaire pour débloquer le menu admin sur ce téléphone.",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(940f, 70f), 22, UIFactory.TextDim, TextAnchor.MiddleCenter);
            var field = Widgets.TextField(c, ownerCodeTyped, "Code propriétaire", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -128f),
                new Vector2(620f, 80f), 24, v => ownerCodeTyped = v);
            field.contentType = InputField.ContentType.Password;
            field.asteriskChar = '*';
            field.onValueChanged.AddListener(v => ownerCodeTyped = v);
            Widgets.Button(c, "VALIDER", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -236f), new Vector2(620f, 80f), ButtonGreen, () =>
            {
                var result = OwnerAccess.TryUnlock(ownerCodeTyped);
                ownerCodeTyped = "";
                if (result == OwnerAccess.Result.Unlocked)
                {
                    ownerMessage = null;
                    var profile = PlayerProfile.Ensure();
                    AdminActions.GrantAdminScooter(profile);
                    profile.Save();
                    if (hud != null) hud.ShowToast("Accès propriétaire activé : menu admin débloqué.");
                    OpenAdmin();
                    return;
                }
                ownerMessage = result == OwnerAccess.Result.LockedOut
                    ? "Trop d'essais. Réessaie dans " + Mathf.CeilToInt(Mathf.Max(1f, OwnerAccess.LockoutLeft)) + " s."
                    : "Code incorrect.";
                OpenOwnerCode();
            }, 28);
            if (!string.IsNullOrEmpty(ownerMessage))
                Line(c, ownerMessage, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -334f), new Vector2(900f, 40f), 22,
                    new Color(1f, 0.5f, 0.45f), TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        void LockTapped()
        {
            if (!confirmLock)
            {
                confirmLock = true;
                OpenOwnerCode();
                return;
            }
            confirmLock = false;
            OwnerAccess.Lock();
            if (hud != null) hud.ShowToast("Accès propriétaire retiré de cet appareil.");
            Close();
        }

        // ------------------------------------------------------------------ MENU ADMIN

        public void OpenAdmin(int tab)
        {
            adminTab = Mathf.Clamp(tab, 0, AdminTabs.Length - 1);
            OpenAdmin();
        }

        public void OpenAdmin()
        {
            if (!OwnerAccess.IsOwner)
            {
                OpenOwnerCode();
                return;
            }
            var profile = PlayerProfile.Ensure();
            var c = Open("MENU ADMIN", new Vector2(1640f, 960f));
            var badge = UIFactory.NewRect("Badge", c, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-150f, 66f), new Vector2(560f, 40f));
            var wallet = UIFactory.Label(badge, "", 24, AdminGold, TextAnchor.MiddleRight, FontStyle.Bold);
            refresh = () => wallet.text = PlayerProfile.FormatMoney(profile.money) + "  ·  niveau " + profile.level;
            refresh();

            new Widgets.Segmented(c, AdminTabs, adminTab, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), 1520f, 64f, i =>
            {
                adminTab = i;
                OpenAdmin();
            }, 22);

            switch (adminTab)
            {
                case 1: AdminScooters(c, profile); break;
                case 2: AdminPowersPage(c); break;
                case 3: AdminTeleportPage(c); break;
                default: AdminResources(c, profile); break;
            }
        }

        void AdminDone(PlayerProfile profile, string toast)
        {
            profile.Save();
            if (hud != null && !string.IsNullOrEmpty(toast)) hud.ShowToast(toast);
            if (refresh != null) refresh();
        }

        void AdminRow(RectTransform c, string title, float y, string[] captions, Action<int> tap)
        {
            Widgets.RowLabel(c, title, y, 60f, 26);
            float x = 400f;
            for (int i = 0; i < captions.Length; i++)
            {
                int index = i;
                float w = Mathf.Max(220f, 22f * captions[i].Length * 0.62f + 60f);
                Widgets.Button(c, captions[i], new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(x, y), new Vector2(w, 74f), AdminGoldDark, () => tap(index), 22);
                x += w + 16f;
            }
        }

        void AdminResources(RectTransform c, PlayerProfile profile)
        {
            float y = -140f;
            AdminRow(c, "Argent", y, new[] { "+10 000 €", "+100 000 €", "+1 000 000 €", "+10 000 000 €" }, i =>
            {
                int amount = i == 0 ? 10000 : i == 1 ? 100000 : i == 2 ? 1000000 : 10000000;
                if (AdminActions.GiveMoney(profile, amount)) AdminDone(profile, "+" + PlayerProfile.FormatMoney(amount));
            });
            y -= 110f;
            AdminRow(c, "Niveau", y, new[] { "+1 NIVEAU", "+10 NIVEAUX", "NIVEAU MAX" }, i =>
            {
                if (AdminActions.AddLevels(profile, i == 0 ? 1 : i == 1 ? 10 : 99)) AdminDone(profile, "Niveau " + profile.level);
            });
            y -= 110f;
            AdminRow(c, "Collection", y, new[] { "TOUTES LES TROTTINETTES", "TOUS LES VÊTEMENTS" }, i =>
            {
                if (i == 0)
                {
                    int n = AdminActions.UnlockAllScooters(profile);
                    AdminDone(profile, n > 0 ? n + " trottinettes ajoutées au garage." : "Tu as déjà toute la collection.");
                }
                else
                {
                    int n = AdminActions.UnlockAllClothes(profile);
                    AdminDone(profile, n > 0 ? n + " vêtements ajoutés à ta garde-robe." : "Tu as déjà tous les vêtements.");
                }
            });
            y -= 110f;
            AdminRow(c, "Entretien", y, new[] { "TOUT RÉPARER", "BATTERIE PLEINE" }, i =>
            {
                var boot = GameBootstrap.Current;
                if (i == 0)
                {
                    if (!AdminActions.RepairAll(profile)) return;
                    foreach (var sc in UnityEngine.Object.FindObjectsByType<ScooterController>(FindObjectsSortMode.None))
                        if (sc.enabled) sc.SetCondition(1f);
                    AdminDone(profile, "Toutes tes trottinettes sont comme neuves.");
                }
                else
                {
                    if (boot != null && boot.StarterScooter != null) boot.StarterScooter.RefillBattery();
                    AdminDone(profile, "Batterie rechargée à 100 %.");
                }
            });
            Line(c, "Tout est enregistré tout de suite sur ce téléphone.", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f),
                new Vector2(1200f, 40f), 20, UIFactory.TextDim, TextAnchor.MiddleCenter);
        }

        void AdminScooters(RectTransform c, PlayerProfile profile)
        {
            var spec = ScooterCatalog.Get(ScooterCatalog.AdminId);
            var boot = GameBootstrap.Current;
            if (spec != null)
            {
                var card = UIFactory.NewRect("AdminScooter", c, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -100f), new Vector2(860f, 640f));
                UIFactory.AddImage(card, UIFactory.RoundedSmall, new Color(0.11f, 0.09f, 0.05f, 0.95f), false);
                Line(card, "TA TROTTINETTE DE COMPÉTITION", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -24f), new Vector2(780f, 30f), 20, AdminGold,
                    TextAnchor.MiddleLeft, FontStyle.Bold);
                Line(card, spec.displayName.ToUpperInvariant(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -60f), new Vector2(780f, 64f), 50, Color.white,
                    TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
                Line(card, spec.description, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -132f), new Vector2(790f, 60f), 20, UIFactory.TextDim, TextAnchor.UpperLeft);
                string[] k = { "VITESSE MAX", "PUISSANCE", "BATTERIE", "POIDS", "PNEUS", "ÉQUIPEMENT" };
                string[] v =
                {
                    Mathf.RoundToInt(spec.topSpeedKmh) + " km/h", Kw(spec.peakPowerW) + " · 2 moteurs", Mathf.RoundToInt(spec.batteryWh) + " Wh",
                    Mathf.RoundToInt(spec.massKg) + " kg", "Slicks " + Mathf.RoundToInt(spec.wheelRadius * 2f / 0.0254f) + " pouces", "Carénage, jantes or"
                };
                for (int i = 0; i < 6; i++)
                {
                    int col = i % 3, row = i / 3;
                    var t = UIFactory.NewRect("Spec" + i, card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f + col * 266f, -210f - row * 96f), new Vector2(256f, 86f));
                    UIFactory.AddImage(t, UIFactory.RoundedSmall, new Color(1f, 1f, 1f, 0.06f), false);
                    Line(t, k[i], new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(240f, 24f), 15, UIFactory.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
                    Line(t, v[i], new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(240f, 34f), 21, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                }
                bool inService = profile.currentScooter == spec.id && boot != null && boot.Player != null && boot.Player.CurrentScooter != null
                                 && boot.Player.CurrentScooter.spec == spec;
                Widgets.Button(card, inService ? "TU ROULES DÉJÀ DESSUS" : "MONTER DESSUS", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f),
                    new Vector2(780f, 88f), inService ? ButtonGrey : AdminGoldDark, () =>
                    {
                        if (inService) return;
                        AdminActions.GrantAdminScooter(profile);
                        profile.Save();
                        if (boot == null || !boot.AdminRide(spec.id)) { if (hud != null) hud.ShowToast("Impossible ici : réessaie dans la rue."); }
                    }, 30);
                Line(card, "Elle apparaît à côté de toi et tu montes dessus. Elle reste à toi, introuvable en boutique.", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 40f), new Vector2(790f, 60f), 18, UIFactory.TextDim, TextAnchor.MiddleCenter);
            }

            // the other scooters: tap one to ride it straight away
            var list = UIFactory.NewRect("Garage", c, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-60f, -100f), new Vector2(600f, 640f));
            UIFactory.AddImage(list, UIFactory.RoundedSmall, UIFactory.CardLight, false);
            Line(list, "TES TROTTINETTES · touche pour monter dessus", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(560f, 30f), 17,
                UIFactory.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
            float y = -60f;
            int shown = 0;
            foreach (var id in profile.ownedScooters)
            {
                var s = ScooterCatalog.Get(id);
                if (s == null || s.adminOnly || shown >= 9) continue;
                shown++;
                string pick = id;
                Widgets.Button(list, s.displayName + "  ·  " + Mathf.RoundToInt(s.topSpeedKmh) + " km/h", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y),
                    new Vector2(540f, 52f), id == profile.currentScooter ? ButtonGreen : ButtonGrey, () => { if (boot != null) boot.AdminRide(pick); }, 19);
                y -= 58f;
            }
            if (profile.ownedScooters.Count - 1 > shown)
                Line(list, "… et les autres dans le garage du showroom.", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 4f), new Vector2(540f, 30f), 16,
                    UIFactory.TextDim, TextAnchor.MiddleCenter);
            bool onFoot = boot != null && boot.Player != null && boot.Player.CurrentScooter == null;
            Widgets.Button(c, "FAIRE VENIR MA TROTTINETTE ICI", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 40f), new Vector2(600f, 70f),
                onFoot ? AdminGoldDark : ButtonGrey, () =>
                {
                    if (!onFoot) { if (hud != null) hud.ShowToast("Descends d'abord de ta trottinette."); return; }
                    Close();
                    if (boot.AdminBringScooter() && hud != null) hud.ShowToast("Ta trottinette est garée à côté de toi.");
                }, 21);
        }

        void AdminPowersPage(RectTransform c)
        {
            float y = -150f;
            PowerRow(c, ref y, "Batterie infinie", "La batterie de ta trottinette reste pleine.", AdminPowers.InfiniteBattery, v => AdminPowers.InfiniteBattery = v);
            PowerRow(c, ref y, "Indestructible", "Les chutes n'abîment plus ta trottinette.", AdminPowers.Indestructible, v => AdminPowers.Indestructible = v);
            PowerRow(c, ref y, "Énergie infinie", "La barre d'énergie du sprint ne se vide plus.", AdminPowers.InfiniteEnergy, v => AdminPowers.InfiniteEnergy = v);
            // weather on demand (AUTO = it changes by itself)
            var w = WeatherSystem.Current;
            Widgets.RowLabel(c, "Météo", y + 16f, 60f, 28);
            Line(c, w != null ? "En ce moment : " + WeatherSystem.KindName(w.kind) + ", " + Mathf.RoundToInt(w.temperature) + "°C (" + WeatherSystem.SeasonName(w.season) + ")" : "",
                new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(60f, y - 22f), new Vector2(760f, 30f), 19, UIFactory.TextDim, TextAnchor.MiddleLeft);
            int current = w == null || w.forced == null ? 0 : (int)w.forced.Value + 1;
            new Widgets.Segmented(c, new[] { "AUTO", "SOLEIL", "NUAGES", "PLUIE", "ORAGE", "NEIGE" }, current, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(560f, y), 1000f, 68f, i =>
                {
                    if (WeatherSystem.Current != null) WeatherSystem.Current.Force(i == 0 ? (WeatherKind?)null : (WeatherKind)(i - 1));
                    OpenAdmin();
                }, 20);
            Line(c, "Ces pouvoirs ne marchent que sur ce téléphone déverrouillé.", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f),
                new Vector2(1200f, 40f), 20, UIFactory.TextDim, TextAnchor.MiddleCenter);
        }

        void PowerRow(RectTransform c, ref float y, string title, string blurb, bool on, Action<bool> set)
        {
            Widgets.RowLabel(c, title, y + 16f, 60f, 28);
            Line(c, blurb, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(60f, y - 22f), new Vector2(760f, 30f), 19, UIFactory.TextDim, TextAnchor.MiddleLeft);
            new Widgets.Segmented(c, new[] { "NON", "OUI" }, on ? 1 : 0, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(1060f, y), 380f, 68f, i =>
            {
                set(i == 1);
                OpenAdmin();
            }, 22);
            y -= 150f;
        }

        void AdminTeleportPage(RectTransform c)
        {
            var places = GameBootstrap.Places();
            if (places.Count == 0)
            {
                Line(c, "La ville n'est pas encore chargée.", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(900f, 50f), 24,
                    UIFactory.TextDim, TextAnchor.MiddleCenter);
                return;
            }
            Line(c, "Touche un lieu : tu y es instantanément, avec ta trottinette.", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f),
                new Vector2(1200f, 36f), 20, UIFactory.TextDim, TextAnchor.MiddleCenter);
            const int Cols = 3;
            const float W = 490f, H = 78f;
            int shown = 0;
            foreach (var l in places)
            {
                if (shown >= 18) break;
                int col = shown % Cols, row = shown / Cols;
                Places.TryGet(l.id, out var info);
                string name = string.IsNullOrEmpty(info.name) ? l.name : info.name;
                var pos = l.position;
                var front = l.front;
                var rt = UIFactory.NewRect("Place_" + l.id, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2((col - 1) * (W + 16f), -160f - row * (H + 12f)), new Vector2(W, H));
                var bg = UIFactory.AddImage(rt, UIFactory.RoundedSmall, UIFactory.CardLight);
                var dot = UIFactory.NewRect("Dot", rt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(12f, 46f));
                UIFactory.AddImage(dot, UIFactory.RoundedSmall, string.IsNullOrEmpty(info.name) ? AdminGold : Places.ColorOf(l.id), false);
                Line(rt, name, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(W - 60f, 50f), 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                Tap(rt, bg, () =>
                {
                    var boot = GameBootstrap.Current;
                    Close();
                    if (boot != null && boot.AdminTeleport(pos, front) && hud != null) hud.ShowToast("Téléporté : " + name);
                });
                shown++;
            }
        }
    }
}
