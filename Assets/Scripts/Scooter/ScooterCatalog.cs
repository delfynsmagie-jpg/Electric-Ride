using System.Collections.Generic;
using UnityEngine;

namespace ElectricRide.Scooter
{
    /// <summary>
    /// The scooter collection. Specs are loaded from Resources/ElectricRide/Scooters when
    /// the editor bootstrap has exported them, otherwise built from the table below.
    /// </summary>
    public static class ScooterCatalog
    {
        public const string StarterId = "volt_s1";
        /// <summary>The administrator's competition scooter (menu admin only).</summary>
        public const string AdminId = "sovereign_gp";
        public const string ResourceFolder = "ElectricRide/Scooters";

        static List<ScooterSpec> all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            all = null;
            shop = null;
        }

        public static IReadOnlyList<ScooterSpec> All
        {
            get
            {
                if (all == null)
                {
                    var loaded = Resources.LoadAll<ScooterSpec>(ResourceFolder);
                    all = loaded != null && loaded.Length > 0 ? new List<ScooterSpec>(loaded) : CreateDefaults();
                    all.Sort((a, b) => a.adminOnly != b.adminOnly ? a.adminOnly.CompareTo(b.adminOnly) : a.price.CompareTo(b.price));
                    shop = all.FindAll(s => !s.adminOnly);
                }
                return all;
            }
        }

        static List<ScooterSpec> shop;

        /// <summary>The models sold at the showroom (everything except the administrator's).</summary>
        public static IReadOnlyList<ScooterSpec> Shop
        {
            get
            {
                if (all == null) _ = All;
                return shop;
            }
        }

        /// <summary>Same filter for a list built by hand (tests, editor).</summary>
        public static List<ScooterSpec> ShopModels(List<ScooterSpec> list) => list.FindAll(s => !s.adminOnly);

        public static bool IsAdminOnly(string id)
        {
            var s = Get(id);
            return s != null && s.adminOnly;
        }

        public static ScooterSpec Get(string id)
        {
            foreach (var s in All)
                if (s.id == id) return s;
            return null;
        }

        public static ScooterSpec Starter => Get(StarterId);

        /// <summary>Category speed bands from the design document (km/h).</summary>
        public static Vector2 CategorySpeedRange(int category)
        {
            switch (category)
            {
                case 1: return new Vector2(20f, 25f);
                case 2: return new Vector2(25f, 45f);
                case 3: return new Vector2(45f, 80f);
                case 4: return new Vector2(80f, 120f);
                default: return new Vector2(120f, 150f);
            }
        }

        static readonly Color Black = new Color(0.10f, 0.10f, 0.11f);
        static readonly Color Graphite = new Color(0.22f, 0.23f, 0.25f);
        static readonly Color White = new Color(0.86f, 0.87f, 0.88f);

        public static List<ScooterSpec> CreateDefaults()
        {
            var list = new List<ScooterSpec>
            {
                // ---------------- Category 1: small urban ----------------
                Make("volt_s1", "Volt S1", 1, 0, 25f, 600f, 16f, DriveLayout.Rear, 14f, 280f,
                    0.108f, 0.055f, 0.86f, 0.12f, 0.15f, 1.08f, 0.44f, StemStyle.Classic, 0.025f, 0.02f,
                    420f, 0.55f, 1.0f, Graphite, new Color(0.24f, 0.86f, 0.52f), Black,
                    "Ta première trottinette : légère, pliable, bridée à 25 km/h."),
                Make("breeze_9", "Breeze 9", 1, 1200, 25f, 650f, 17f, DriveLayout.Front, 13f, 300f,
                    0.114f, 0.055f, 0.88f, 0.12f, 0.15f, 1.1f, 0.45f, StemStyle.Classic, 0.025f, 0.02f,
                    440f, 0.5f, 1.0f, White, new Color(1f, 0.55f, 0.2f), Graphite,
                    "Colonne fine et moteur avant, idéale pour le centre-ville."),
                Make("cityhop_10", "CityHop 10", 1, 1900, 25f, 700f, 18f, DriveLayout.Rear, 16f, 360f,
                    0.127f, 0.065f, 0.92f, 0.13f, 0.16f, 1.1f, 0.47f, StemStyle.Classic, 0.04f, 0.03f,
                    460f, 0.55f, 1.02f, new Color(0.1f, 0.22f, 0.42f), new Color(0.3f, 0.75f, 1f), Black,
                    "Pneus 10 pouces et fourche suspendue pour le confort."),
                // ---------------- Category 2: intermediate ----------------
                Make("pulse_10", "Pulse 10", 2, 3500, 32f, 900f, 22f, DriveLayout.Rear, 19f, 480f,
                    0.127f, 0.065f, 0.94f, 0.14f, 0.17f, 1.12f, 0.5f, StemStyle.Classic, 0.05f, 0.03f,
                    520f, 0.55f, 1.02f, Black, new Color(0.95f, 0.2f, 0.3f), Black,
                    "Suspension avant et reprise vive."),
                Make("metro_max", "Metro Max", 2, 5200, 38f, 1100f, 26f, DriveLayout.Rear, 22f, 700f,
                    0.127f, 0.07f, 1.0f, 0.15f, 0.19f, 1.14f, 0.52f, StemStyle.Classic, 0.05f, 0.04f,
                    560f, 0.6f, 1.02f, new Color(0.3f, 0.32f, 0.3f), new Color(0.95f, 0.85f, 0.2f), Black,
                    "Deck long et grande autonomie pour traverser la ville."),
                Make("ranger_10", "Ranger 10", 2, 7800, 45f, 1500f, 30f, DriveLayout.Rear, 26f, 750f,
                    0.13f, 0.075f, 1.0f, 0.18f, 0.2f, 1.15f, 0.56f, StemStyle.VBar, 0.07f, 0.06f,
                    640f, 0.6f, 1.05f, new Color(0.18f, 0.24f, 0.16f), new Color(0.95f, 0.6f, 0.1f), Black,
                    "Double suspension et pneus mixtes.", offroad: true),
                // ---------------- Category 3: sport ----------------
                Make("storm_gt", "Storm GT", 3, 12000, 55f, 2600f, 34f, DriveLayout.Dual, 30f, 900f,
                    0.13f, 0.08f, 1.02f, 0.2f, 0.21f, 1.16f, 0.6f, StemStyle.VBar, 0.08f, 0.07f,
                    760f, 0.6f, 1.08f, Black, new Color(0.15f, 0.7f, 1f), Black,
                    "Double moteur, guidon en V, freins hydrauliques."),
                Make("vortex_11", "Vortex 11", 3, 18500, 68f, 4000f, 40f, DriveLayout.Dual, 36f, 1200f,
                    0.14f, 0.09f, 1.06f, 0.22f, 0.22f, 1.18f, 0.62f, StemStyle.VBar, 0.09f, 0.08f,
                    860f, 0.6f, 1.1f, new Color(0.08f, 0.08f, 0.09f), new Color(0.98f, 0.62f, 0.12f), Black,
                    "Bras oscillants et pneus 11 pouces.", dualLights: true),
                Make("apex_dual", "Apex Dual", 3, 26000, 80f, 6000f, 46f, DriveLayout.Dual, 40f, 1500f,
                    0.14f, 0.09f, 1.08f, 0.23f, 0.22f, 1.2f, 0.64f, StemStyle.VBar, 0.1f, 0.09f,
                    940f, 0.6f, 1.12f, White, new Color(0.9f, 0.15f, 0.25f), Black,
                    "Sportive haut de gamme, doubles phares.", dualLights: true, turn: true),
                // ---------------- Category 4: very powerful ----------------
                Make("titan_x", "Titan X", 4, 38000, 90f, 8500f, 55f, DriveLayout.Dual, 46f, 2000f,
                    0.15f, 0.1f, 1.12f, 0.25f, 0.24f, 1.2f, 0.66f, StemStyle.Sport, 0.11f, 0.1f,
                    1050f, 0.6f, 1.14f, Graphite, new Color(0.25f, 0.95f, 0.45f), Black,
                    "Châssis massif et accélération brutale.", dualLights: true, turn: true),
                Make("thunderbolt", "Thunderbolt", 4, 52000, 105f, 11000f, 62f, DriveLayout.Dual, 52f, 2500f,
                    0.15f, 0.1f, 1.16f, 0.26f, 0.25f, 1.22f, 0.68f, StemStyle.Sport, 0.12f, 0.11f,
                    1150f, 0.6f, 1.15f, new Color(0.12f, 0.1f, 0.3f), new Color(0.98f, 0.85f, 0.15f), Black,
                    "Amortisseurs réglables et puissance démesurée.", dualLights: true, turn: true),
                Make("goliath_13", "Goliath 13", 4, 70000, 120f, 14500f, 70f, DriveLayout.Dual, 60f, 3200f,
                    0.17f, 0.12f, 1.22f, 0.28f, 0.27f, 1.25f, 0.7f, StemStyle.Sport, 0.13f, 0.12f,
                    1250f, 0.6f, 1.16f, Black, new Color(1f, 0.35f, 0.1f), Black,
                    "Pneus 13 pouces et deck très large.", dualLights: true, turn: true),
                // ---------------- Category 5: extreme ----------------
                Make("hyperion_r", "Hyperion R", 5, 95000, 135f, 18500f, 78f, DriveLayout.Dual, 62f, 3600f,
                    0.17f, 0.12f, 1.24f, 0.28f, 0.27f, 1.24f, 0.68f, StemStyle.Sport, 0.13f, 0.12f,
                    1350f, 0.6f, 1.18f, new Color(0.75f, 0.76f, 0.8f), new Color(0.1f, 0.85f, 0.95f), Black,
                    "Carrosserie profilée, modèle de circuit.", dualLights: true, turn: true, cda: 0.4f),
                Make("overdrive_zero", "Overdrive Zero", 5, 140000, 150f, 23000f, 85f, DriveLayout.Dual, 66f, 4200f,
                    0.17f, 0.12f, 1.26f, 0.29f, 0.28f, 1.24f, 0.7f, StemStyle.Sport, 0.14f, 0.13f,
                    1450f, 0.6f, 1.2f, new Color(0.05f, 0.05f, 0.06f), new Color(0.95f, 0.1f, 0.6f), Black,
                    "Le modèle ultime de la collection.", dualLights: true, turn: true, cda: 0.38f),
                // ---------------- the administrator's competition scooter (never sold) ----------------
                Make("sovereign_gp", "Sovereign GP", 5, 0, 180f, 34000f, 92f, DriveLayout.Dual, 58f, 5000f,
                    0.165f, 0.13f, 1.3f, 0.24f, 0.27f, 1.14f, 0.64f, StemStyle.Sport, 0.13f, 0.12f,
                    1700f, 0.62f, 1.3f, new Color(0.035f, 0.035f, 0.04f), new Color(0.93f, 0.68f, 0.18f), Black,
                    "La trottinette de compétition de l'administrateur : carénage, slicks, 180 km/h. Introuvable en boutique.",
                    dualLights: true, turn: true, cda: 0.32f, admin: true),
            };
            return list;
        }

        static ScooterSpec Make(string id, string name, int cat, int price, float topKmh, float powerW, float torqueNm,
            DriveLayout drive, float massKg, float wh, float wheelR, float tireW, float wheelbase, float deckH, float deckW,
            float barH, float barW, StemStyle stem, float fTravel, float rTravel, float brakeN, float frontShare, float grip,
            Color body, Color accent, Color deck, string desc, bool offroad = false, bool dualLights = false, bool turn = false,
            float cda = 0.45f, bool admin = false)
        {
            var s = ScriptableObject.CreateInstance<ScooterSpec>();
            s.name = name;
            s.id = id;
            s.displayName = name;
            s.category = cat;
            s.price = price;
            s.description = desc;
            s.topSpeedKmh = topKmh;
            s.peakPowerW = powerW;
            s.peakTorqueNm = torqueNm;
            s.drive = drive;
            s.massKg = massKg;
            s.batteryWh = wh;
            s.dragArea = cda;
            s.wheelRadius = wheelR;
            s.tireWidth = tireW;
            s.wheelbase = wheelbase;
            s.deckHeight = deckH;
            s.deckWidth = deckW;
            s.deckThickness = Mathf.Lerp(0.045f, 0.09f, (cat - 1) / 4f);
            s.deckLength = wheelbase - wheelR * 2f - 0.07f;
            s.handlebarHeight = barH;
            s.handlebarWidth = barW;
            s.stemStyle = stem;
            s.frontTravel = fTravel;
            s.rearTravel = rTravel;
            s.visibleFrontSpring = fTravel >= 0.04f;
            s.visibleRearSpring = rTravel >= 0.04f;
            s.brakeForceN = brakeN;
            s.frontBrakeShare = frontShare;
            s.regenStrength = cat >= 3 ? 0.25f : 0.15f;
            s.tireGrip = grip;
            s.offroadTires = offroad;
            s.maxSteerAngle = cat >= 4 ? 24f : 28f;
            s.highSpeedSteerAngle = cat >= 4 ? 2.5f : 4f;
            s.maxLeanAngle = cat >= 3 ? 38f : 32f;
            s.wheelieAngle = cat >= 3 ? 20f : 12f;
            s.dualHeadlights = dualLights;
            s.hasTurnSignals = turn;
            s.bodyColor = body;
            s.accentColor = accent;
            s.deckColor = deck;
            s.motorPitch = Mathf.Lerp(1.15f, 0.75f, (cat - 1) / 4f);
            s.adminOnly = admin;
            if (admin)
            {
                // racing set-up: quick steering lock at low speed, very stable at speed
                s.highSpeedSteerAngle = 2f;
                s.maxLeanAngle = 42f;
                s.wheelieAngle = 14f;
                s.regenStrength = 0.3f;
                s.motorPitch = 0.68f;
            }
            return s;
        }
    }
}
