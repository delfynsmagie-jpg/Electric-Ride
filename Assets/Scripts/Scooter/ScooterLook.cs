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

        public static ScooterCustomization Factory(string id) => new ScooterCustomization { id = id, body = -1, accent = -1, deck = -1, underglow = true };
    }

    /// <summary>The colours a scooter is drawn with: factory colours plus the garage choices.</summary>
    public sealed class ScooterLook
    {
        public Color body, accent, deck;
        public bool underglow, warmLight;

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

        public const int UnderglowPrice = 300;
        public const int WarmLightPrice = 120;

        public static ScooterLook For(ScooterSpec s)
        {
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
                warmLight = c.warmLight
            };
        }
    }
}
