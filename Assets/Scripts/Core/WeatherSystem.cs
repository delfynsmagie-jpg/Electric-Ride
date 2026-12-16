using System;
using ElectricRide.Audio;
using UnityEngine;

namespace ElectricRide.Core
{
    public enum Season { Winter, Spring, Summer, Autumn }
    public enum WeatherKind { Clear, Cloudy, Rain, Storm, Snow }

    /// <summary>
    /// Seasons from the real date (cold in winter, hot in summer) and weather that changes by
    /// itself every few minutes: sun, clouds, rain, thunderstorm (lightning and thunder), snow
    /// in winter, wind. Rain wets the roads (shinier, darker), snow settles on the grass, the
    /// trees and the roofs and melts afterwards. Rain and snow fall around the camera.
    /// </summary>
    public sealed class WeatherSystem : MonoBehaviour
    {
        public static WeatherSystem Current { get; private set; }
        public static event Action<WeatherKind> Changed;

        public Season season;
        public WeatherKind kind;
        /// <summary>Set by the admin menu to choose the weather (null = automatic).</summary>
        public WeatherKind? forced;
        public float temperature;            // °C
        public Vector3 wind;                 // m/s
        public float cloudiness, precipitation, wetness, snowCover;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        Light sun;
        Transform cam;
        ParticleSystem rain, snow;
        ParticleSystem.EmissionModule rainEmission, snowEmission;
        ParticleSystem.VelocityOverLifetimeModule rainVelocity, snowVelocity;
        AudioSource rainAudio, windAudio, thunderAudio;
        float periodLeft, flash, nextLightning, thunderDelay = -1f, windAngle, gust;
        float tCloud, tPrecip, tWind;
        System.Random rng;

        // the look of a clear day, captured at start
        float sunIntensity, fogDensity;
        Color sunColor, fogColor, ambSky, ambEq, ambGround;
        Material sky;
        float skyExposure, skyThickness;
        Color skyTint;

        struct Tinted
        {
            public Material m;
            public Color color;
            public float smooth;
        }
        Tinted[] wet, snowy, leaves;

        static readonly string[] WetKeys = { "city_asphalt", "city_sidewalk", "city_plaza", "city_bikelane", "city_curb", "city_concrete", "city_mark_white", "city_mark_yellow" };
        static readonly string[] SnowKeys = { "city_grass", "forest_floor", "meadow", "hill", "hedge", "pine_needles", "roof_tiles", "roof_slate", "city_roof", "city_far_ground", "city_soil", "city_planter" };
        static readonly string[] LeafKeys = { "city_leaves_a", "city_leaves_b", "city_leaves_c" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; Changed = null; }

        public static WeatherSystem Create(Camera camera)
        {
            var go = new GameObject("Weather");
            var w = go.AddComponent<WeatherSystem>();
            w.cam = camera != null ? camera.transform : null;
            return w;
        }

        // ------------------------------------------------------------------ rules (tested)

        public static Season SeasonOf(DateTime d)
        {
            int m = d.Month;
            return m == 12 || m <= 2 ? Season.Winter : m <= 5 ? Season.Spring : m <= 8 ? Season.Summer : Season.Autumn;
        }

        public static string SeasonName(Season s) => s == Season.Winter ? "Hiver" : s == Season.Spring ? "Printemps" : s == Season.Summer ? "Été" : "Automne";

        public static string KindName(WeatherKind k) => k == WeatherKind.Clear ? "Soleil" : k == WeatherKind.Cloudy ? "Nuageux"
            : k == WeatherKind.Rain ? "Pluie" : k == WeatherKind.Storm ? "Orage" : "Neige";

        /// <summary>Temperature of the season at an hour of the day (coldest at dawn, warmest mid-afternoon).</summary>
        public static float BaseTemperature(Season s, float hour)
        {
            float lo, hi;
            switch (s)
            {
                case Season.Winter: lo = -2f; hi = 6f; break;
                case Season.Spring: lo = 8f; hi = 18f; break;
                case Season.Summer: lo = 19f; hi = 31f; break;
                default: lo = 7f; hi = 16f; break;
            }
            float day = 0.5f - 0.5f * Mathf.Cos((hour - 5f) / 24f * Mathf.PI * 2f);
            return Mathf.Lerp(lo, hi, day);
        }

        /// <summary>Weather drawn for a season (r in 0..1). Snow only in winter, storms mostly in summer.</summary>
        public static WeatherKind Pick(Season s, double r)
        {
            // clear, cloudy, rain, storm, snow
            float[] p;
            switch (s)
            {
                case Season.Winter: p = new[] { 0.3f, 0.3f, 0.12f, 0f, 0.28f }; break;
                case Season.Spring: p = new[] { 0.42f, 0.25f, 0.23f, 0.1f, 0f }; break;
                case Season.Summer: p = new[] { 0.58f, 0.14f, 0.1f, 0.18f, 0f }; break;
                default: p = new[] { 0.3f, 0.32f, 0.3f, 0.08f, 0f }; break;
            }
            double acc = 0;
            for (int i = 0; i < p.Length; i++)
            {
                acc += p[i];
                if (r < acc) return (WeatherKind)i;
            }
            return WeatherKind.Clear;
        }

        /// <summary>Temperature with the weather on top of the season (rain and snow are colder).</summary>
        public static float TemperatureFor(Season s, float hour, WeatherKind k)
        {
            float t = BaseTemperature(s, hour);
            if (k == WeatherKind.Cloudy) t -= 1.5f;
            if (k == WeatherKind.Rain) t -= 3f;
            if (k == WeatherKind.Storm) t -= 4f;
            if (k == WeatherKind.Snow) t = Mathf.Min(t - 3f, 0.5f);
            return t;
        }

        // ------------------------------------------------------------------ runtime

        void Awake() => Current = this;

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        bool initialised;

        void Start() => Init();

        /// <summary>Captures the clear-day look and builds the rain and snow (Start does it; tools call it directly).</summary>
        public void Init()
        {
            if (initialised) return;
            initialised = true;
            var now = DateTime.Now;
            season = SeasonOf(now);
            rng = new System.Random(now.DayOfYear * 97 + now.Hour * 7 + now.Year);
            sun = EnvironmentSetup.Sun != null ? EnvironmentSetup.Sun : RenderSettings.sun;
            if (cam == null && Camera.main != null) cam = Camera.main.transform;
            if (sun != null)
            {
                // the sun is lower in winter, high in summer
                float elev = season == Season.Winter ? 27f : season == Season.Summer ? 55f : 40f;
                var e = sun.transform.eulerAngles;
                sun.transform.rotation = Quaternion.Euler(elev, e.y, 0f);
                if (season == Season.Summer) sun.color = new Color(1f, 0.92f, 0.78f);
                if (season == Season.Winter) sun.color = new Color(0.95f, 0.95f, 1f);
                sunIntensity = sun.intensity;
                sunColor = sun.color;
            }
            fogDensity = RenderSettings.fogDensity;
            fogColor = RenderSettings.fogColor;
            ambSky = RenderSettings.ambientSkyColor;
            ambEq = RenderSettings.ambientEquatorColor;
            ambGround = RenderSettings.ambientGroundColor;
            sky = RenderSettings.skybox;
            if (sky != null)
            {
                skyExposure = sky.HasProperty("_Exposure") ? sky.GetFloat("_Exposure") : 1f;
                skyThickness = sky.HasProperty("_AtmosphereThickness") ? sky.GetFloat("_AtmosphereThickness") : 1f;
                skyTint = sky.HasProperty("_SkyTint") ? sky.GetColor("_SkyTint") : Color.gray;
                // the skybox is shared: work on a copy
                sky = new Material(sky) { name = "WeatherSky" };
                RenderSettings.skybox = sky;
            }
            wet = Collect(WetKeys);
            snowy = Collect(SnowKeys);
            leaves = Collect(LeafKeys);
            BuildParticles();
            rainAudio = NewLoop(ProceduralAudio.Rain());
            windAudio = NewLoop(ProceduralAudio.Wind());
            thunderAudio = gameObject.AddComponent<AudioSource>();
            thunderAudio.spatialBlend = 0f;
            thunderAudio.playOnAwake = false;
            windAngle = (float)rng.NextDouble() * 360f;
            // a winter morning keeps some frost and old snow
            snowCover = season == Season.Winter ? 0.18f : 0f;
            NewWeather(true);
        }

        Tinted[] Collect(string[] keys)
        {
            var list = new System.Collections.Generic.List<Tinted>();
            foreach (var k in keys)
                if (MaterialLibrary.TryGet(k, out var m) && m.HasProperty(BaseColorId))
                    list.Add(new Tinted { m = m, color = m.GetColor(BaseColorId), smooth = m.HasProperty(SmoothnessId) ? m.GetFloat(SmoothnessId) : 0.2f });
            return list.ToArray();
        }

        AudioSource NewLoop(AudioClip clip)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.clip = clip;
            a.loop = true;
            a.spatialBlend = 0f;
            a.volume = 0f;
            a.playOnAwake = false;
            a.Play();
            return a;
        }

        /// <summary>Chooses the weather for the next few minutes (or applies the admin's choice).</summary>
        public void NewWeather(bool instant = false)
        {
            var before = kind;
            kind = forced ?? Pick(season, rng.NextDouble());
            periodLeft = 240f + (float)rng.NextDouble() * 300f;
            switch (kind)
            {
                case WeatherKind.Clear: tCloud = 0.05f; tPrecip = 0f; tWind = 2f; break;
                case WeatherKind.Cloudy: tCloud = 0.6f; tPrecip = 0f; tWind = 4f; break;
                case WeatherKind.Rain: tCloud = 0.85f; tPrecip = 0.7f; tWind = 6f; break;
                case WeatherKind.Storm: tCloud = 1f; tPrecip = 1f; tWind = 12f; break;
                default: tCloud = 0.8f; tPrecip = 0.75f; tWind = 3f; break;
            }
            if (instant)
            {
                cloudiness = tCloud;
                precipitation = tPrecip;
                wind = Quaternion.Euler(0f, windAngle, 0f) * Vector3.forward * tWind;
                if (kind == WeatherKind.Rain || kind == WeatherKind.Storm) wetness = 0.7f;
                if (kind == WeatherKind.Snow) snowCover = Mathf.Max(snowCover, 0.55f);
            }
            nextLightning = 4f + (float)rng.NextDouble() * 8f;
            if (before != kind || instant) Changed?.Invoke(kind);
        }

        /// <summary>
        /// Shows a weather at once, with wet roads or settled snow, rain or snow already falling
        /// around the camera (screenshots; no time passes).
        /// </summary>
        public void Preview(WeatherKind k, float wet, float snowOnGround, float simulateSeconds = 1.5f)
        {
            Init();
            forced = k;
            NewWeather(true);
            wetness = wet;
            snowCover = snowOnGround;
            lastWet = lastSnow = -1f;
            ApplyLight(0f);
            ApplySurfaces();
            bool raining = k == WeatherKind.Rain || k == WeatherKind.Storm, snowing = k == WeatherKind.Snow;
            ApplyParticles(raining, snowing);
            if (raining && rain != null) rain.Simulate(simulateSeconds, true, true);
            if (snowing && snow != null) snow.Simulate(simulateSeconds * 3f, true, true);
        }

        /// <summary>Puts the clear-day look back (screenshots).</summary>
        public void Restore()
        {
            if (!initialised) return;
            Preview(WeatherKind.Clear, 0f, 0f, 0f);
            if (rain != null) rain.Clear();
            if (snow != null) snow.Clear();
        }

        /// <summary>Admin: choose the weather (null = back to automatic).</summary>
        public void Force(WeatherKind? k)
        {
            forced = k;
            NewWeather();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            periodLeft -= dt;
            if (periodLeft <= 0f) NewWeather();

            float rate = dt / 25f;
            cloudiness = Mathf.MoveTowards(cloudiness, tCloud, rate);
            precipitation = Mathf.MoveTowards(precipitation, tPrecip, rate * 1.4f);
            bool raining = precipitation > 0.05f && kind != WeatherKind.Snow;
            bool snowing = precipitation > 0.05f && kind == WeatherKind.Snow;
            wetness = Mathf.Clamp01(wetness + (raining ? dt / 50f * precipitation : -dt / 200f));
            float settled = season == Season.Winter ? 0.18f : 0f;
            snowCover = snowing ? Mathf.Min(0.9f, snowCover + dt / 160f * precipitation) : Mathf.Max(settled, snowCover - dt / (season == Season.Winter ? 600f : 120f));

            // wind turns slowly, with gusts
            windAngle += dt * 2f;
            gust = Mathf.PerlinNoise(Time.time * 0.15f, 3.7f);
            float strength = Mathf.MoveTowards(wind.magnitude, tWind * (0.7f + 0.6f * gust), dt * 2f);
            wind = Quaternion.Euler(0f, windAngle, 0f) * Vector3.forward * strength;
            temperature = TemperatureFor(season, DateTime.Now.Hour + DateTime.Now.Minute / 60f, kind);

            // lightning: a flash, the thunder a moment later (further storms rumble later)
            if (kind == WeatherKind.Storm && precipitation > 0.6f)
            {
                nextLightning -= dt;
                if (nextLightning <= 0f)
                {
                    nextLightning = 7f + (float)rng.NextDouble() * 16f;
                    flash = 1f;
                    thunderDelay = 0.4f + (float)rng.NextDouble() * 2.6f;
                }
            }
            if (thunderDelay > 0f)
            {
                thunderDelay -= dt;
                if (thunderDelay <= 0f && thunderAudio != null)
                {
                    thunderAudio.pitch = 0.8f + (float)rng.NextDouble() * 0.4f;
                    thunderAudio.PlayOneShot(ProceduralAudio.Thunder(), 0.85f * GameSettings.Ensure().ambienceVolume);
                }
            }
            flash = Mathf.Max(0f, flash - dt * 5f);
            float flicker = flash > 0f ? flash * (0.6f + 0.4f * Mathf.Sin(Time.time * 70f)) : 0f;

            ApplyLight(flicker);
            ApplySurfaces();
            ApplyParticles(raining, snowing);
            ApplyAudio(raining);
        }

        void ApplyLight(float flicker)
        {
            float c = cloudiness;
            if (sun != null)
            {
                sun.intensity = Mathf.Lerp(sunIntensity, sunIntensity * 0.28f, c) + flicker * 3f;
                sun.shadowStrength = Mathf.Lerp(0.82f, 0.3f, c);
                sun.color = Color.Lerp(sunColor, new Color(0.78f, 0.82f, 0.9f), c * 0.8f);
            }
            var grey = new Color(0.5f, 0.53f, 0.57f);
            float dark = Mathf.Lerp(1f, 0.62f, c) + flicker * 0.8f;
            RenderSettings.ambientSkyColor = Color.Lerp(ambSky, grey, c * 0.7f) * dark;
            RenderSettings.ambientEquatorColor = Color.Lerp(ambEq, grey * 0.9f, c * 0.6f) * dark;
            RenderSettings.ambientGroundColor = Color.Lerp(ambGround, ambGround * 0.8f, c) * dark;
            float fog = fogDensity * (1f + 2.2f * precipitation + (kind == WeatherKind.Snow ? 1.5f * precipitation : 0f) + 0.4f * c);
            if (season == Season.Summer && kind == WeatherKind.Clear) fog *= 1.15f;   // heat haze
            RenderSettings.fogDensity = fog;
            var fogGrey = kind == WeatherKind.Snow ? new Color(0.82f, 0.84f, 0.87f) : new Color(0.58f, 0.61f, 0.65f);
            RenderSettings.fogColor = Color.Lerp(fogColor, fogGrey, c * 0.85f) * (1f + flicker * 0.5f);
            if (sky != null)
            {
                if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", Mathf.Lerp(skyExposure, skyExposure * 0.55f, c) + flicker);
                if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", Mathf.Lerp(skyThickness, 2.2f, c));
                if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", Color.Lerp(skyTint, new Color(0.5f, 0.52f, 0.55f), c));
            }
        }

        float lastWet = -1f, lastSnow = -1f;

        void ApplySurfaces()
        {
            if (Mathf.Abs(wetness - lastWet) > 0.01f)
            {
                lastWet = wetness;
                foreach (var t in wet)
                {
                    t.m.SetFloat(SmoothnessId, Mathf.Lerp(t.smooth, 0.78f, wetness));
                    t.m.SetColor(BaseColorId, Color.Lerp(t.color, t.color * 0.62f, wetness));
                }
            }
            if (Mathf.Abs(snowCover - lastSnow) > 0.01f)
            {
                lastSnow = snowCover;
                var white = new Color(1.25f, 1.28f, 1.35f);
                foreach (var t in snowy) t.m.SetColor(BaseColorId, Color.Lerp(t.color, white, snowCover * 0.85f));
                // leafy trees: frosted in winter, whitened by snow
                foreach (var t in leaves)
                {
                    var c = season == Season.Winter ? Color.Lerp(t.color, new Color(0.72f, 0.66f, 0.55f), 0.35f) : season == Season.Autumn
                        ? Color.Lerp(t.color, new Color(1.25f, 0.75f, 0.3f), 0.45f) : t.color;
                    t.m.SetColor(BaseColorId, Color.Lerp(c, white, snowCover * 0.6f));
                }
            }
        }

        void ApplyParticles(bool raining, bool snowing)
        {
            if (cam == null || rain == null) return;
            var p = cam.position;
            rain.transform.position = p + Vector3.up * 11f;
            snow.transform.position = p + Vector3.up * 9f;
            float level = (int)GraphicsQuality.Current >= (int)GraphicsLevel.High ? 1f : (int)GraphicsQuality.Current == (int)GraphicsLevel.Medium ? 0.6f : 0.35f;
            rainEmission.rateOverTime = raining ? 2600f * precipitation * level : 0f;
            snowEmission.rateOverTime = snowing ? 900f * precipitation * level : 0f;
            rainVelocity.x = new ParticleSystem.MinMaxCurve(wind.x * 0.6f - 0.2f, wind.x * 0.6f + 0.2f);
            rainVelocity.z = new ParticleSystem.MinMaxCurve(wind.z * 0.6f - 0.2f, wind.z * 0.6f + 0.2f);
            snowVelocity.x = new ParticleSystem.MinMaxCurve(wind.x * 0.5f - 0.4f, wind.x * 0.5f + 0.4f);
            snowVelocity.z = new ParticleSystem.MinMaxCurve(wind.z * 0.5f - 0.4f, wind.z * 0.5f + 0.4f);
        }

        void ApplyAudio(bool raining)
        {
            float amb = GameSettings.Ensure().ambienceVolume;
            if (rainAudio != null) rainAudio.volume = Mathf.MoveTowards(rainAudio.volume, raining ? precipitation * 0.55f * amb : 0f, Time.deltaTime * 0.3f);
            if (windAudio != null)
            {
                float w = Mathf.Clamp01((wind.magnitude - 3f) / 12f);
                windAudio.volume = Mathf.MoveTowards(windAudio.volume, w * 0.4f * amb, Time.deltaTime * 0.3f);
                windAudio.pitch = 0.7f + 0.4f * gust;
            }
        }

        void BuildParticles()
        {
            rain = MakeSystem("Rain", RainTexture(), 6000, out rainEmission, out rainVelocity);
            var main = rain.main;
            main.startLifetime = 0.9f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.04f);
            main.startColor = new Color(0.8f, 0.85f, 0.95f, 0.45f);
            main.gravityModifier = 0f;
            var v = rain.velocityOverLifetime;
            v.y = new ParticleSystem.MinMaxCurve(-17f, -21f);
            var shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(38f, 0.5f, 38f);
            var r = rain.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.045f;
            r.lengthScale = 1f;

            snow = MakeSystem("Snow", SnowTexture(), 3000, out snowEmission, out snowVelocity);
            main = snow.main;
            main.startLifetime = 6f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.startColor = new Color(1f, 1f, 1f, 0.9f);
            var sv = snow.velocityOverLifetime;
            sv.y = new ParticleSystem.MinMaxCurve(-1.2f, -1.9f);
            var noise = snow.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.35f;
            shape = snow.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34f, 0.5f, 34f);
            snow.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;
        }

        ParticleSystem MakeSystem(string name, Texture2D tex, int max, out ParticleSystem.EmissionModule emission, out ParticleSystem.VelocityOverLifetimeModule velocity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            emission = ps.emission;
            emission.rateOverTime = 0f;
            velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            // all three curves in the same mode (two constants), as Unity requires
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = MaterialLibrary.Particle("weather_" + name.ToLowerInvariant(), tex);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static Texture2D RainTexture()
        {
            // a thin bright streak, soft at the ends
            var t = new Texture2D(8, 64, TextureFormat.RGBA32, false) { name = "RainStreak", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[8 * 64];
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 8; x++)
            {
                float a = (1f - Mathf.Abs(x - 3.5f) / 4f) * Mathf.Sin(Mathf.PI * y / 63f);
                px[y * 8 + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(a)));
            }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        static Texture2D SnowTexture()
        {
            var t = new Texture2D(32, 32, TextureFormat.RGBA32, false) { name = "Snowflake", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[32 * 32];
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f;
                px[y * 32 + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(1f - d * d)));
            }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }
    }
}
