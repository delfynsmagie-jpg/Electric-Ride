using UnityEngine;
using UnityEngine.UI;

namespace ElectricRide.UI
{
    /// <summary>
    /// Full-screen loading screen shown while the city is generated: key art of the game
    /// (rendered from the game itself at build time, with a drawn fallback), the
    /// ELECTRIC RIDE logo, a progress bar, the current step and a riding tip.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        static readonly string[] Tips =
        {
            "Pousse le joystick vers l'avant pour accélérer, tire-le vers toi pour freiner.",
            "Maintiens WHEELING pour lever la roue avant, relâche pour la reposer en douceur.",
            "Le mode ECO limite la vitesse et économise la batterie.",
            "Les boutiques de la place ouvriront bientôt leurs portes : repère leurs enseignes.",
            "Le grand parc et le bois au nord sont parfaits pour une balade tranquille.",
            "Ouvre ton téléphone pour consulter la batterie et les réglages de ta trottinette."
        };

        CanvasGroup group;
        RectTransform barFill;
        Text status, percent, tip;
        float shown, target;
        float fadeOut = -1f;
        const float BarWidth = 760f;

        public bool Finished { get; private set; }

        public static LoadingScreen Create(string version)
        {
            var go = new GameObject("LoadingScreen");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            var ls = go.AddComponent<LoadingScreen>();
            ls.Build(version);
            return ls;
        }

        void Build(string version)
        {
            group = gameObject.AddComponent<CanvasGroup>();
            var root = (RectTransform)transform;

            // background art, cropped to fill the screen
            var bgRt = UIFactory.Stretch("Background", root);
            var bg = bgRt.gameObject.AddComponent<RawImage>();
            var art = Resources.Load<Texture2D>("ElectricRide/Art/loading_keyart");
            if (art == null) art = Resources.Load<Texture2D>("ElectricRide/Art/loading_fallback");
            bg.texture = art;
            bg.color = art != null ? Color.white : new Color(0.05f, 0.06f, 0.08f);
            var fitter = bgRt.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = art != null ? (float)art.width / art.height : 16f / 9f;

            // darkening gradient towards the bottom for legibility
            var shadeRt = UIFactory.Stretch("Shade", root);
            var shade = shadeRt.gameObject.AddComponent<RawImage>();
            shade.texture = VerticalGradient(new Color(0f, 0f, 0f, 0.15f), new Color(0.01f, 0.02f, 0.03f, 0.88f));
            shade.raycastTarget = true; // block touches while loading

            // the game's logo (round badge) on the left, the rider of the key art on the right;
            // a soft blue halo behind it, a short entrance, then a slow "breathing"
            var logoTex = Resources.Load<Texture2D>("ElectricRide/Art/logo_electric_ride");
            float aspect = logoTex != null ? (float)logoTex.width / logoTex.height : 1f;
            var haloRt = UIFactory.NewRect("LogoHalo", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), LogoCentre, new Vector2(LogoSize * 1.5f, LogoSize * 1.5f));
            halo = haloRt.gameObject.AddComponent<RawImage>();
            halo.texture = RadialHalo();
            halo.color = new Color(0.25f, 0.6f, 1f, 0.55f);
            halo.raycastTarget = false;
            logoRt = UIFactory.NewRect("Logo", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), LogoCentre, new Vector2(LogoSize * aspect, LogoSize));
            logoGroup = logoRt.gameObject.AddComponent<CanvasGroup>();
            if (logoTex != null)
            {
                var logo = logoRt.gameObject.AddComponent<RawImage>();
                logo.texture = logoTex;
                logo.raycastTarget = false;
            }
            else
            {
                var t = UIFactory.Label(logoRt, "ELECTRIC RIDE", 110, Color.white);
                t.font = UIFactory.Display;
            }
            ApplyLogoMotion(0f);

            // progress bar
            var barBg = UIFactory.NewRect("BarBg", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 170f), new Vector2(BarWidth, 14f));
            UIFactory.AddImage(barBg, UIFactory.RoundedSmall, new Color(1f, 1f, 1f, 0.16f), false);
            barFill = UIFactory.NewRect("BarFill", barBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 14f));
            UIFactory.AddImage(barFill, UIFactory.RoundedSmall, UIFactory.Accent, false);

            var statusRt = UIFactory.NewRect("Status", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-BarWidth * 0.5f + 300f, 205f), new Vector2(600f, 40f));
            status = UIFactory.Label(statusRt, "Chargement…", 26, Color.white, TextAnchor.MiddleLeft, FontStyle.Italic);
            var pctRt = UIFactory.NewRect("Percent", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(BarWidth * 0.5f - 60f, 205f), new Vector2(120f, 40f));
            percent = UIFactory.Label(pctRt, "0 %", 26, UIFactory.Accent, TextAnchor.MiddleRight);

            var tipRt = UIFactory.NewRect("Tip", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 95f), new Vector2(1500f, 50f));
            tip = UIFactory.Label(tipRt, "", 27, UIFactory.TextDim, TextAnchor.MiddleCenter, FontStyle.Normal);
            tip.text = "Astuce : " + Tips[Random.Range(0, Tips.Length)];

            var verRt = UIFactory.NewRect("Version", root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 26f), new Vector2(400f, 34f));
            UIFactory.Label(verRt, "v" + version, 22, new Color(1f, 1f, 1f, 0.45f), TextAnchor.MiddleRight, FontStyle.Normal);
        }

        // ------------------------------------------------------------------ logo motion

        static readonly Vector2 LogoCentre = new Vector2(-480f, 90f);
        const float LogoSize = 620f, IntroTime = 0.75f;
        RectTransform logoRt;
        CanvasGroup logoGroup;
        RawImage halo;
        float logoClock;

        /// <summary>Entrance (scale up with a small overshoot, fade in), then a slow breathing.</summary>
        void ApplyLogoMotion(float t)
        {
            if (logoRt == null) return;
            float k = Mathf.Clamp01(t / IntroTime);
            // ease out back
            const float c1 = 1.5f, c3 = c1 + 1f;
            float ease = 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f);
            float breathe = k >= 1f ? 1f + 0.012f * Mathf.Sin((t - IntroTime) * 1.9f) : 1f;
            logoRt.localScale = Vector3.one * Mathf.LerpUnclamped(0.82f, 1f, ease) * breathe;
            if (logoGroup != null) logoGroup.alpha = Mathf.Clamp01(k * 1.8f);
            if (halo != null)
            {
                float pulse = k >= 1f ? 0.5f + 0.12f * Mathf.Sin((t - IntroTime) * 1.9f) : 0.5f * k;
                halo.color = new Color(0.25f, 0.6f, 1f, pulse);
            }
        }

        static Texture2D RadialHalo()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "LogoHalo" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        static Texture2D VerticalGradient(Color top, Color bottom)
        {
            var t = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "LoadingShade" };
            for (int y = 0; y < 64; y++)
            {
                float k = y / 63f;
                // y = 0 is the bottom row: dark at the bottom, light at the top
                t.SetPixel(0, y, Color.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 1.4f - 0.1f))));
            }
            t.Apply();
            return t;
        }

        public void SetProgress(float value, string step)
        {
            target = Mathf.Clamp01(value);
            if (!string.IsNullOrEmpty(step) && status != null) status.text = step;
        }

        /// <summary>Shows the target progress immediately (screenshots).</summary>
        public void SnapProgress()
        {
            logoClock = IntroTime + 0.83f;   // the logo fully in, at the top of its breathing
            ApplyLogoMotion(logoClock);
            shown = target;
            if (barFill != null) barFill.sizeDelta = new Vector2(BarWidth * shown, 14f);
            if (percent != null) percent.text = Mathf.RoundToInt(shown * 100f) + " %";
        }

        /// <summary>Fills the bar and fades the screen out.</summary>
        public void Finish()
        {
            target = 1f;
            fadeOut = 0f;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            logoClock += dt;
            ApplyLogoMotion(logoClock);
            shown = Mathf.MoveTowards(shown, target, dt * 1.6f);
            if (barFill != null) barFill.sizeDelta = new Vector2(BarWidth * shown, 14f);
            if (percent != null) percent.text = Mathf.RoundToInt(shown * 100f) + " %";
            if (fadeOut >= 0f && shown >= 0.999f)
            {
                fadeOut += dt;
                group.alpha = 1f - Mathf.Clamp01((fadeOut - 0.25f) / 0.6f);
                group.blocksRaycasts = group.alpha > 0.5f;
                if (fadeOut > 0.9f)
                {
                    Finished = true;
                    Destroy(gameObject);
                }
            }
        }
    }
}
