using ElectricRide.City;
using ElectricRide.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ElectricRide.Scooter
{
    /// <summary>
    /// The colour display on the handlebar, drawn by a small world-space canvas lying on the
    /// screen surface: speed arc, battery and range gauges, ride mode, clock, lights and a
    /// rotating mini-map. Only built and updated while someone rides the scooter.
    /// </summary>
    public sealed class ScooterDashboard : MonoBehaviour
    {
        public ScooterController controller;
        public Material screenMaterial;
        // screen rectangle in the local space of this transform (from the model's UVs)
        public Vector3 center, right, up;

        const float W = 600f;
        Canvas canvas;
        float H;
        Image speedArc, batteryArc, rangeArc;
        Text speed, trip, battery, range, clock, lights;
        Image[] modeChips;
        Text[] modeTexts;
        RectTransform mapContent;
        RawImage mapImage;
        float timer;
        static Sprite arcSprite;

        static readonly Color Blue = new Color(0.2f, 0.72f, 1f);
        static readonly Color Dim = new Color(1f, 1f, 1f, 0.55f);
        static readonly Color Track = new Color(1f, 1f, 1f, 0.12f);

        void LateUpdate() => ForceUpdate(Time.deltaTime);

        /// <summary>Builds/updates the display now (also used by the editor screenshot tool).</summary>
        public void ForceUpdate(float dt)
        {
            bool on = controller != null && controller.HasRider && controller.PoweredOn && right.sqrMagnitude > 0f;
            if (on && canvas == null) Build();
            if (canvas == null) return;
            if (canvas.gameObject.activeSelf != on) canvas.gameObject.SetActive(on);
            if (!on) return;
            Refresh(dt);
        }

        static Sprite Arc
        {
            get
            {
                if (arcSprite == null)
                {
                    var t = Core.ProceduralTextures.Circle(256, 0.02f, true, 0.16f);
                    arcSprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
                }
                return arcSprite;
            }
        }

        void Build()
        {
            float width = right.magnitude, height = up.magnitude;
            H = W * height / width;
            var go = new GameObject("Dashboard");
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            Vector3 normal = Vector3.Cross(up, right).normalized;           // towards the rider
            go.transform.localPosition = center + normal * 0.0015f;
            go.transform.localRotation = Quaternion.LookRotation(-normal, up.normalized);
            go.transform.localScale = Vector3.one * (width / W);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 1.5f;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(W, H);

            var bg = UIFactory.Stretch("Bg", rt);
            UIFactory.AddImage(bg, UIFactory.Rounded, new Color(0.035f, 0.04f, 0.05f, 1f), false);

            // --- top bar: clock and indicators
            clock = Label(rt, "12:30", 30, Color.white, new Vector2(1f, 1f), new Vector2(-70f, -30f), new Vector2(150f, 40f), TextAnchor.MiddleRight);
            lights = Label(rt, "", 22, new Color(0.35f, 1f, 0.55f), new Vector2(0f, 1f), new Vector2(70f, -30f), new Vector2(160f, 40f), TextAnchor.MiddleLeft);

            // --- centre: speed arc
            float g = H * 0.7f;
            var gauge = UIFactory.NewRect("Speed", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(g, g));
            ArcPair(gauge, 0.8f, Blue, out speedArc);
            speed = Label(gauge, "0", 112, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(g, 120f), TextAnchor.MiddleCenter);
            speed.font = UIFactory.Display;
            Label(gauge, "km/h", 24, Dim, new Vector2(0.5f, 0.5f), new Vector2(0f, -46f), new Vector2(g, 30f), TextAnchor.MiddleCenter);
            trip = Label(gauge, "", 20, Blue, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(g, 26f), TextAnchor.MiddleCenter);

            // --- right: battery and range
            float s = H * 0.34f;
            var bat = UIFactory.NewRect("Battery", rt, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-s * 0.62f - 10f, H * 0.2f), new Vector2(s, s));
            ArcPair(bat, 0.72f, Blue, out batteryArc);
            battery = Label(bat, "", 40, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(s, 50f), TextAnchor.MiddleCenter);
            Label(bat, "% batterie", 15, Dim, new Vector2(0.5f, 0f), new Vector2(0f, -4f), new Vector2(s * 1.4f, 20f), TextAnchor.MiddleCenter);
            var rng = UIFactory.NewRect("Range", rt, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-s * 0.62f - 10f, -H * 0.22f), new Vector2(s, s));
            ArcPair(rng, 0.72f, Blue, out rangeArc);
            range = Label(rng, "", 40, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(s, 50f), TextAnchor.MiddleCenter);
            Label(rng, "km autonomie", 15, Dim, new Vector2(0.5f, 0f), new Vector2(0f, -4f), new Vector2(s * 1.6f, 20f), TextAnchor.MiddleCenter);

            // --- left: rotating mini-map
            float m = H * 0.62f;
            var frame = UIFactory.NewRect("Map", rt, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(m * 0.5f + 22f, 6f), new Vector2(m, m));
            UIFactory.AddImage(frame, UIFactory.RoundedSmall, new Color(1f, 1f, 1f, 0.08f), false);
            var mask = UIFactory.Stretch("Mask", frame);
            mask.offsetMin = new Vector2(4f, 4f);
            mask.offsetMax = new Vector2(-4f, -4f);
            mask.gameObject.AddComponent<RectMask2D>();
            mapContent = UIFactory.NewRect("Content", mask, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(m * 6f, m * 6f));
            mapImage = mapContent.gameObject.AddComponent<RawImage>();
            mapImage.raycastTarget = false;
            mapImage.color = new Color(0.75f, 0.85f, 0.95f, 1f);
            var arrow = UIFactory.NewRect("Me", frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
            UIFactory.AddImage(arrow, UIFactory.Circle, Blue, false);
            var dot = UIFactory.NewRect("Dot", arrow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f));
            UIFactory.AddImage(dot, UIFactory.Circle, Color.white, false);

            // --- bottom: ride modes
            string[] names = { "ECO", "DRIVE", "SPORT" };
            modeChips = new Image[3];
            modeTexts = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                var chip = UIFactory.NewRect("Mode" + i, rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2((i - 1) * 116f, 18f), new Vector2(104f, 40f));
                modeChips[i] = UIFactory.AddImage(chip, UIFactory.RoundedSmall, Track, false);
                modeTexts[i] = Label(chip, names[i], 20, Dim, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, 40f), TextAnchor.MiddleCenter);
            }
            Refresh(1f);
        }

        void ArcPair(RectTransform parent, float span, Color color, out Image fill)
        {
            var track = UIFactory.Stretch("Track", parent);
            var t = UIFactory.AddImage(track, Arc, Track, false);
            SetupArc(t, span);
            t.fillAmount = span;
            var f = UIFactory.Stretch("Fill", parent);
            fill = UIFactory.AddImage(f, Arc, color, false);
            SetupArc(fill, span);
        }

        static void SetupArc(Image img, float span)
        {
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Bottom;
            img.fillClockwise = true;
            // open at the bottom: rotate so the gap is centred under the gauge
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -(1f - span) * 180f);
        }

        Text Label(Transform parent, string text, int size, Color color, Vector2 anchor, Vector2 pos, Vector2 box, TextAnchor align)
        {
            var r = UIFactory.NewRect("Text", parent, anchor, new Vector2(0.5f, 0.5f), pos, box);
            var t = UIFactory.Label(r, text, size, color, align, FontStyle.Bold);
            t.raycastTarget = false;
            return t;
        }

        float shownSpeed;

        void Refresh(float dt)
        {
            var c = controller;
            float max = Mathf.Max(10f, c.spec.topSpeedKmh);
            shownSpeed = Mathf.Lerp(shownSpeed, c.SpeedKmh, Mathf.Clamp01(dt * 10f));
            speedArc.fillAmount = 0.8f * Mathf.Clamp01(shownSpeed / max);
            float bat = c.BatteryPercent;
            batteryArc.fillAmount = 0.72f * Mathf.Clamp01(bat / 100f);
            batteryArc.color = bat > 20f ? Blue : new Color(1f, 0.35f, 0.25f);
            float km = c.EstimatedRangeKm;
            rangeArc.fillAmount = 0.72f * Mathf.Clamp01(km / Mathf.Max(1f, c.spec.batteryWh / 12f));
            UpdateMap();

            timer -= dt;
            if (timer > 0f) return;
            timer = 0.1f;
            speed.text = Mathf.RoundToInt(c.SpeedKmh).ToString();
            trip.text = "Trajet " + (c.TripMeters / 1000f).ToString("0.0") + " km";
            battery.text = Mathf.RoundToInt(bat).ToString();
            range.text = Mathf.RoundToInt(km).ToString();
            clock.text = System.DateTime.Now.ToString("HH:mm");
            bool lit = c.lightsMode == LightsMode.On || (c.lightsMode == LightsMode.Auto && Core.EnvironmentState.IsDark);
            int state = Mathf.RoundToInt(c.Condition * 100f);
            if (state < 80)
            {
                lights.text = "ÉTAT " + state + " %";
                lights.color = state < 50 ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 0.7f, 0.2f);
            }
            else
            {
                lights.text = lit ? "FEUX" : "";
                lights.color = new Color(0.35f, 1f, 0.55f);
            }
            int mode = (int)c.rideMode;
            for (int i = 0; i < modeChips.Length; i++)
            {
                modeChips[i].color = i == mode ? Blue : Track;
                modeTexts[i].color = i == mode ? Color.white : Dim;
            }
        }

        void UpdateMap()
        {
            var map = CityMap.Current;
            if (map == null || map.texture == null)
            {
                if (mapImage.enabled) mapImage.enabled = false;
                return;
            }
            if (mapImage.texture != map.texture) mapImage.texture = map.texture;
            mapImage.enabled = true;
            // ~70 m across the panel, heading up
            float size = mapContent.parent is RectTransform p ? p.rect.width : 200f;
            float scale = map.world.width / 70f;
            mapContent.sizeDelta = new Vector2(size * scale, size * scale);
            Vector2 uv = map.WorldToUV(controller.transform.position);
            Vector2 offset = new Vector2((0.5f - uv.x) * size * scale, (0.5f - uv.y) * size * scale);
            float yaw = controller.transform.eulerAngles.y;
            var rot = Quaternion.Euler(0f, 0f, yaw);
            mapContent.localRotation = rot;
            mapContent.anchoredPosition = rot * offset;
        }
    }
}
