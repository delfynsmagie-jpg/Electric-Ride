using UnityEngine;

namespace ElectricRide.Player
{
    /// <summary>
    /// What the player chooses when creating the character: body (man or woman), skin tone,
    /// hair style and hair colour. Clothes are not here: everyone starts in the same plain
    /// outfit and buys the rest at Urban Wear.
    /// </summary>
    public static class CharacterLooks
    {
        public struct Choice
        {
            public string name;
            public Color color;
            public Choice(string name, Color color) { this.name = name; this.color = color; }
        }

        /// <summary>Tints over the skin texture (its own colour is the lightest tone).</summary>
        public static readonly Choice[] SkinTones =
        {
            new Choice("Claire", new Color(1f, 1f, 1f)),
            new Choice("Rosée", new Color(1f, 0.92f, 0.9f)),
            new Choice("Mate", new Color(0.88f, 0.77f, 0.66f)),
            new Choice("Hâlée", new Color(0.74f, 0.6f, 0.48f)),
            new Choice("Brune", new Color(0.56f, 0.42f, 0.32f)),
            new Choice("Foncée", new Color(0.4f, 0.28f, 0.21f)),
            new Choice("Ébène", new Color(0.27f, 0.19f, 0.15f)),
        };

        public static readonly Choice[] HairColors =
        {
            new Choice("Noir", new Color(0.03f, 0.025f, 0.02f)),
            new Choice("Brun", new Color(0.08f, 0.055f, 0.035f)),
            new Choice("Châtain", new Color(0.2f, 0.12f, 0.065f)),
            new Choice("Roux", new Color(0.46f, 0.17f, 0.06f)),
            new Choice("Blond", new Color(0.64f, 0.5f, 0.27f)),
            new Choice("Platine", new Color(0.83f, 0.79f, 0.7f)),
            new Choice("Gris", new Color(0.46f, 0.46f, 0.47f)),
        };

        /// <summary>Hair styles: the meshes of the character model each one shows.</summary>
        public static readonly string[] HairStyleNames = { "Court", "Rasé", "Long", "Queue", "Chignon" };

        static readonly string[][] HairMeshes =
        {
            new[] { "Hair" },
            new[] { "HairBuzz" },
            new[] { "Hair", "HairLong" },
            new[] { "Hair", "HairTail" },
            new[] { "Hair", "HairBun" },
        };

        public const int DefaultHairMan = 0, DefaultHairWoman = 3;

        public static bool ShowsHairMesh(int style, string meshName)
        {
            var list = HairMeshes[Mathf.Clamp(style, 0, HairMeshes.Length - 1)];
            foreach (var n in list)
                if (meshName == n || (meshName.StartsWith(n) && meshName.Length > n.Length && !char.IsLetter(meshName[n.Length])))
                    return true;
            return false;
        }

        public static Color Skin(int index) => SkinTones[Mathf.Clamp(index, 0, SkinTones.Length - 1)].color;
        public static Color Hair(int index) => HairColors[Mathf.Clamp(index, 0, HairColors.Length - 1)].color;
    }
}
