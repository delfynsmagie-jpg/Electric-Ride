using System;
using ElectricRide.Core;
using UnityEngine;

namespace ElectricRide.Scooter
{
    /// <summary>Paint and equipment chosen in the garage for one scooter (saved in the profile).</summary>
    [Serializable]
    public struct ScooterCustomization
    {
        public string id;
        public int body;        // index in ScooterLook.BodyPaints, -1 = factory colour
        public int accent;      // index in ScooterLook.AccentPaints, -1 = factory colour
        public int deck;        // index in ScooterLook.DeckTapes, -1 = factory colour
        public bool underglow;  // LED strips under the deck
        public bool warmLight;  // warm white headlight
        // Custom Lab parts. 0 = factory part, k = catalogue entry k - 1 (an old save without
        // these fields reads 0, so it keeps the factory look)
        public int rims;        // ScooterLook.RimFinishes
        public int grips;       // ScooterLook.GripColors
        public int calipers;    // ScooterLook.CaliperColors
        public int springs;     // ScooterLook.SpringColors
        public int led;         // ScooterLook.LedColors (0 = the accent colour)
        // Custom Lab parts that change the model (ScooterParts, 0 = factory / none)
        public int rimDesign, mirrors, windscreen, phoneMount, rear;
        // performance parts (ScooterParts.PerfLevels, 0 = factory)
        public int motor, battery, brakes, tyres;

        public static ScooterCustomization Factory(string id) => new ScooterCustomization { id = id, body = -1, accent = -1, deck = -1, underglow = true };
    }

    /// <summary>The colours a scooter is drawn with: factory colours plus the garage choices.</summary>
    public sealed class ScooterLook
    {
        public Color body, accent, deck;
        public bool underglow, warmLight;
        /// <summary>Custom Lab parts; null = the factory part.</summary>
        public Paint? rim, grip, caliper, spring;
        public Color led;
        /// <summary>Model parts (ScooterParts), 0 = factory or none.</summary>
        public int rimDesign, mirrors, windscreen, phoneMount, rear;

        public int Part(ScooterParts.Slot slot)
        {
            switch (slot)
            {
                case ScooterParts.Slot.Rims: return rimDesign;
                case ScooterParts.Slot.Mirrors: return mirrors;
                case ScooterParts.Slot.Screen: return windscreen;
                case ScooterParts.Slot.Phone: return phoneMount;
                default: return rear;
            }
        }

        public struct Paint
        {
            public string name;
            public Color color;
            public int price;
            public Paint(string n, Color c, int p) { name = n; color = c; price = p; }
        }

        public static readonly Paint[] BodyPaints =
        {
            new Paint("Noir mat", new Color(0.06f, 0.06f, 0.07f), 150),
            new Paint("Graphite", new Color(0.2f, 0.21f, 0.23f), 150),
            new Paint("Gris ciment", new Color(0.45f, 0.46f, 0.47f), 150),
            new Paint("Blanc perle", new Color(0.86f, 0.87f, 0.88f), 200),
            new Paint("Bleu nuit", new Color(0.07f, 0.12f, 0.3f), 200),
            new Paint("Vert forêt", new Color(0.1f, 0.24f, 0.15f), 200),
            new Paint("Rouge vif", new Color(0.62f, 0.06f, 0.07f), 250),
            new Paint("Orange", new Color(0.9f, 0.38f, 0.06f), 250),
            new Paint("Sable", new Color(0.62f, 0.55f, 0.42f), 200),
            new Paint("Violet", new Color(0.3f, 0.12f, 0.45f), 250),
        };

        public static readonly Paint[] AccentPaints =
        {
            new Paint("Menthe", new Color(0.24f, 0.86f, 0.52f), 80),
            new Paint("Cyan", new Color(0.15f, 0.75f, 1f), 80),
            new Paint("Rose", new Color(1f, 0.3f, 0.6f), 80),
            new Paint("Jaune", new Color(1f, 0.82f, 0.15f), 80),
            new Paint("Orange", new Color(1f, 0.5f, 0.1f), 80),
            new Paint("Rouge", new Color(0.95f, 0.15f, 0.2f), 80),
            new Paint("Violet", new Color(0.62f, 0.4f, 1f), 80),
            new Paint("Blanc", new Color(0.92f, 0.93f, 0.95f), 80),
        };

        public static readonly Paint[] DeckTapes =
        {
            new Paint("Noir", new Color(0.035f, 0.035f, 0.04f), 60),
            new Paint("Gris", new Color(0.16f, 0.16f, 0.17f), 60),
            new Paint("Carbone", new Color(0.08f, 0.085f, 0.095f), 90),
            new Paint("Bleu", new Color(0.05f, 0.08f, 0.16f), 90),
        };

        /// <summary>Wheel rims and spokes: metallic finishes (smoothness, metallic in the price list order).</summary>
        public static readonly Paint[] RimFinishes =
        {
            new Paint("Noir brillant", new Color(0.03f, 0.03f, 0.035f), 180),
            new Paint("Alu brossé", new Color(0.64f, 0.65f, 0.68f), 180),
            new Paint("Chrome", new Color(0.88f, 0.88f, 0.9f), 260),
            new Paint("Or", new Color(0.83f, 0.62f, 0.22f), 260),
            new Paint("Bronze", new Color(0.5f, 0.33f, 0.18f), 220),
            new Paint("Rouge anodisé", new Color(0.7f, 0.06f, 0.08f), 220),
            new Paint("Bleu anodisé", new Color(0.1f, 0.28f, 0.75f), 220),
            new Paint("Vert anodisé", new Color(0.12f, 0.55f, 0.3f), 220),
            new Paint("Blanc", new Color(0.88f, 0.89f, 0.9f), 200),
        };

        public static readonly Paint[] GripColors =
        {
            new Paint("Noir", new Color(0.03f, 0.03f, 0.032f), 35),
            new Paint("Rouge", new Color(0.6f, 0.05f, 0.06f), 45),
            new Paint("Bleu", new Color(0.08f, 0.2f, 0.6f), 45),
            new Paint("Blanc", new Color(0.86f, 0.86f, 0.84f), 45),
            new Paint("Cuir marron", new Color(0.36f, 0.2f, 0.1f), 70),
            new Paint("Menthe", new Color(0.2f, 0.7f, 0.45f), 45),
            new Paint("Orange", new Color(0.9f, 0.4f, 0.06f), 45),
            new Paint("Rose", new Color(0.85f, 0.3f, 0.55f), 45),
        };

        public static readonly Paint[] CaliperColors =
        {
            new Paint("Noir", new Color(0.06f, 0.06f, 0.065f), 90),
            new Paint("Rouge course", new Color(0.78f, 0.06f, 0.06f), 120),
            new Paint("Or", new Color(0.85f, 0.65f, 0.2f), 140),
            new Paint("Bleu", new Color(0.1f, 0.3f, 0.85f), 120),
            new Paint("Jaune", new Color(0.95f, 0.78f, 0.1f), 120),
            new Paint("Vert", new Color(0.15f, 0.6f, 0.3f), 120),
        };

        public static readonly Paint[] SpringColors =
        {
            new Paint("Rouge", new Color(0.8f, 0.08f, 0.08f), 110),
            new Paint("Jaune", new Color(0.95f, 0.78f, 0.1f), 110),
            new Paint("Or", new Color(0.85f, 0.62f, 0.2f), 140),
            new Paint("Bleu", new Color(0.12f, 0.35f, 0.9f), 110),
            new Paint("Noir", new Color(0.05f, 0.05f, 0.055f), 90),
            new Paint("Blanc", new Color(0.9f, 0.9f, 0.9f), 110),
        };

        /// <summary>Colours of the LED strips under the deck.</summary>
        public static readonly Paint[] LedColors =
        {
            new Paint("Menthe", new Color(0.24f, 0.86f, 0.52f), 60),
            new Paint("Cyan", new Color(0.1f, 0.8f, 1f), 60),
            new Paint("Bleu", new Color(0.15f, 0.3f, 1f), 60),
            new Paint("Violet", new Color(0.55f, 0.2f, 1f), 60),
            new Paint("Rose", new Color(1f, 0.2f, 0.65f), 60),
            new Paint("Rouge", new Color(1f, 0.1f, 0.1f), 60),
            new Paint("Orange", new Color(1f, 0.45f, 0.05f), 60),
            new Paint("Blanc", new Color(0.95f, 0.95f, 1f), 60),
        };

        public const int UnderglowPrice = 300;
        public const int WarmLightPrice = 120;

        /// <summary>While set, models are built with this look instead of the player's (shop displays).</summary>
        public static ScooterCustomization? Override;

        public static ScooterLook For(ScooterSpec s)
        {
            if (Override.HasValue) return From(s, Override.Value);
            var c = ScooterCustomization.Factory(s.id);
            var profile = PlayerProfile.Current;
            if (profile != null) c = profile.GetCustomization(s.id);
            return From(s, c);
        }

        public static ScooterLook From(ScooterSpec s, ScooterCustomization c)
        {
            return new ScooterLook
            {
                body = c.body >= 0 && c.body < BodyPaints.Length ? BodyPaints[c.body].color : s.bodyColor,
                accent = c.accent >= 0 && c.accent < AccentPaints.Length ? AccentPaints[c.accent].color : s.accentColor,
                deck = c.deck >= 0 && c.deck < DeckTapes.Length ? DeckTapes[c.deck].color : s.deckColor,
                underglow = c.underglow,
                warmLight = c.warmLight,
                rim = Pick(RimFinishes, c.rims),
                grip = Pick(GripColors, c.grips),
                caliper = Pick(CaliperColors, c.calipers),
                spring = Pick(SpringColors, c.springs),
                led = c.led >= 1 && c.led <= LedColors.Length ? LedColors[c.led - 1].color
                    : (c.accent >= 0 && c.accent < AccentPaints.Length ? AccentPaints[c.accent].color : s.accentColor),
                rimDesign = Mathf.Clamp(c.rimDesign, 0, ScooterParts.RimDesigns.Length - 1),
                mirrors = Mathf.Clamp(c.mirrors, 0, ScooterParts.Mirrors.Length - 1),
                windscreen = Mathf.Clamp(c.windscreen, 0, ScooterParts.Screens.Length - 1),
                phoneMount = Mathf.Clamp(c.phoneMount, 0, ScooterParts.Phones.Length - 1),
                rear = Mathf.Clamp(c.rear, 0, ScooterParts.Rears.Length - 1),
            };
        }

        static Paint? Pick(Paint[] list, int oneBased)
        {
            if (oneBased < 1 || oneBased > list.Length) return null;
            return list[oneBased - 1];
        }
    }
}
