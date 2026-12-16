using ElectricRide.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ElectricRide.UI
{
    /// <summary>
    /// "A new version is available": download it and open Android's installer, which puts it
    /// over the game (the save is kept, nothing to uninstall). On Windows the button opens
    /// the download page.
    /// </summary>
    public sealed partial class MenuManager
    {
        enum UpdatePhase { Offer, Permission, Downloading, Installing, Failed, OtherKey }

        UpdateService.Info pendingUpdate;
        UpdatePhase updatePhase;
        long updateDownload = -1;
        float updateProgress;

        public bool UpdateScreenOpen => openScreen != null && openScreen.name == "Screen_MISE À JOUR";

        public void OpenUpdate(UpdateService.Info info)
        {
            if (info == null) return;
            if (pendingUpdate == null || pendingUpdate.version != info.version)
            {
                pendingUpdate = info;
                updatePhase = UpdatePhase.Offer;
                updateDownload = -1;
            }
            ShowUpdate();
        }

        void ShowUpdate()
        {
            var info = pendingUpdate;
            var c = Open("MISE À JOUR", new Vector2(1180f, 760f));
            Line(c, "Version " + info.version + " disponible", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(1080f, 60f), 40,
                UIFactory.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            Line(c, "Tu as la version " + Application.version + (info.SizeText.Length > 0 ? "  ·  téléchargement de " + info.SizeText : ""),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(1080f, 36f), 22, UIFactory.TextDim, TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(info.notes))
            {
                var box = UIFactory.NewRect("Notes", c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -136f), new Vector2(1060f, 150f));
                UIFactory.AddImage(box, UIFactory.RoundedSmall, UIFactory.CardLight, false);
                Line(box, "NOUVEAUTÉS", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -12f), new Vector2(400f, 28f), 18, UIFactory.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
                Line(box, info.notes, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -44f), new Vector2(1010f, 96f), 19, Color.white, TextAnchor.UpperLeft);
            }
            bool android = AndroidUpdateInstaller.Supported;
            float y = -330f;
            switch (updatePhase)
            {
                case UpdatePhase.Permission:
                    Line(c, "Android demande d'autoriser Electric Ride à installer des applis (une seule fois). Active l'option, puis reviens dans le jeu : la mise à jour continue toute seule.",
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1040f, 90f), 22, Color.white, TextAnchor.MiddleCenter);
                    Widgets.Button(c, "AUTORISER", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 130f), new Vector2(620f, 84f), ButtonGreen,
                        AndroidUpdateInstaller.OpenInstallPermission, 28);
                    break;
                case UpdatePhase.Downloading:
                case UpdatePhase.Installing:
                    var label = Line(c, "", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1040f, 40f), 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                    var barBg = UIFactory.NewRect("Bar", c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 60f), new Vector2(900f, 22f));
                    UIFactory.AddImage(barBg, UIFactory.RoundedSmall, new Color(1f, 1f, 1f, 0.14f), false);
                    var fill = UIFactory.NewRect("Fill", barBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 22f));
                    UIFactory.AddImage(fill, UIFactory.RoundedSmall, UIFactory.Accent, false);
                    Line(c, "Tu peux continuer à jouer : ferme cette fenêtre, la mise à jour s'ouvrira une fois téléchargée.",
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 120f), new Vector2(1040f, 60f), 19, UIFactory.TextDim, TextAnchor.MiddleCenter);
                    refresh = () =>
                    {
                        TickUpdate();
                        fill.sizeDelta = new Vector2(900f * updateProgress, 22f);
                        label.text = updatePhase == UpdatePhase.Installing
                            ? "Téléchargé. Confirme l'installation sur l'écran d'Android."
                            : "Téléchargement… " + Mathf.RoundToInt(updateProgress * 100f) + " %";
                    };
                    refresh();
                    break;
                case UpdatePhase.OtherKey:
                    Line(c, "Une dernière fois seulement : désinstalle ce jeu puis installe la nouvelle version (le fichier est déjà dans tes téléchargements). Après ça, toutes les mises à jour s'installeront par-dessus, toutes seules.",
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1040f, 100f), 21, new Color(1f, 0.8f, 0.45f), TextAnchor.MiddleCenter);
                    Widgets.Button(c, "PAGE DE TÉLÉCHARGEMENT", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 130f), new Vector2(520f, 80f), ButtonGreen,
                        () => Application.OpenURL(info.pageUrl ?? info.downloadUrl), 24);
                    break;
                case UpdatePhase.Failed:
                    Line(c, "Le téléchargement n'a pas abouti. Vérifie ta connexion et réessaie, ou ouvre la page de téléchargement.",
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1040f, 70f), 22, new Color(1f, 0.6f, 0.55f), TextAnchor.MiddleCenter);
                    Widgets.Button(c, "RÉESSAYER", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-170f, y - 120f), new Vector2(320f, 80f), ButtonGreen, StartUpdate, 26);
                    Widgets.Button(c, "PAGE DE TÉLÉCHARGEMENT", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(190f, y - 120f), new Vector2(380f, 80f), ButtonGrey,
                        () => Application.OpenURL(info.pageUrl ?? info.downloadUrl), 20);
                    break;
                default:
                    Line(c, android ? "Ta partie est gardée : la nouvelle version s'installe par-dessus, sans rien désinstaller."
                                    : "Le téléchargement s'ouvre dans ton navigateur : décompresse le zip à la place de l'ancien dossier.",
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1040f, 60f), 22, Color.white, TextAnchor.MiddleCenter);
                    Widgets.Button(c, "METTRE À JOUR", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-170f, y - 110f), new Vector2(380f, 90f), ButtonGreen, StartUpdate, 30);
                    Widgets.Button(c, "PLUS TARD", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(230f, y - 110f), new Vector2(300f, 90f), ButtonGrey, Close, 26);
                    break;
            }
        }

        void StartUpdate()
        {
            var info = pendingUpdate;
            if (info == null) return;
            if (!AndroidUpdateInstaller.Supported)
            {
                Application.OpenURL(info.pageUrl ?? info.downloadUrl);
                Close();
                return;
            }
            if (!AndroidUpdateInstaller.CanInstall())
            {
                updatePhase = UpdatePhase.Permission;
                ShowUpdate();
                return;
            }
            updateDownload = AndroidUpdateInstaller.StartDownload(info.downloadUrl, info.fileName, "Electric Ride " + info.version);
            if (updateDownload < 0)
            {
                // the download manager is unavailable: the browser downloads it instead
                Application.OpenURL(info.downloadUrl);
                Close();
                return;
            }
            updateProgress = 0f;
            updatePhase = UpdatePhase.Downloading;
            ShowUpdate();
        }

        /// <summary>Follows the download, also while the window is closed (called from Update).</summary>
        void TickUpdate()
        {
            if (updatePhase != UpdatePhase.Downloading || updateDownload < 0) return;
            var state = AndroidUpdateInstaller.Query(updateDownload, out updateProgress);
            if (state == AndroidUpdateInstaller.State.Done)
            {
                if (!AndroidUpdateInstaller.SameSignature(pendingUpdate.fileName))
                {
                    // the installed game was signed with the old changing key: this once,
                    // Android needs the old game removed first (only the first time)
                    updatePhase = UpdatePhase.OtherKey;
                    if (UpdateScreenOpen) ShowUpdate();
                    else if (hud != null) hud.ShowToast("Mise à jour prête : ouvre Paramètres > Mises à jour.");
                    return;
                }
                updatePhase = UpdatePhase.Installing;
                if (!AndroidUpdateInstaller.Install(updateDownload))
                    Application.OpenURL(pendingUpdate.downloadUrl);
                if (!UpdateScreenOpen && hud != null) hud.ShowToast("Mise à jour téléchargée : confirme l'installation.");
            }
            else if (state == AndroidUpdateInstaller.State.Failed)
            {
                updatePhase = UpdatePhase.Failed;
                if (UpdateScreenOpen) ShowUpdate();
                else if (hud != null) hud.ShowToast("La mise à jour n'a pas pu se télécharger.");
            }
        }

        float updateTick;

        /// <summary>Keeps the download going when the window is closed; resumes after the permission page.</summary>
        void UpdateBackground()
        {
            if (pendingUpdate == null) return;
            if (updatePhase == UpdatePhase.Downloading && !UpdateScreenOpen)
            {
                updateTick -= Time.unscaledDeltaTime;
                if (updateTick <= 0f)
                {
                    updateTick = 0.5f;
                    TickUpdate();
                }
            }
        }

        void OnApplicationFocus(bool focus)
        {
            // back from Android's "install unknown apps" page
            if (focus && pendingUpdate != null && updatePhase == UpdatePhase.Permission && AndroidUpdateInstaller.CanInstall())
                StartUpdate();
        }
    }
}
