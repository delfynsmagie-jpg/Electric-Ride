using UnityEngine;

namespace ElectricRide.Pets
{
    /// <summary>
    /// The animals of Pattes &amp; Co: a dog, a cat and a rabbit, each in several coats. An
    /// adopted animal follows the player on foot and rides in a basket on the scooter.
    /// </summary>
    public static class PetCatalog
    {
        public struct Coat
        {
            public string id, name;
            public Color fur, fur2, nose;

            public Coat(string id, string name, Color fur, Color fur2, Color nose)
            {
                this.id = id; this.name = name; this.fur = fur; this.fur2 = fur2; this.nose = nose;
            }
        }

        public sealed class Species
        {
            public string id, name, description;
            public int price;
            public float walkSpeed, runSpeed, scale, basketScale;
            public Coat[] coats;
            public string[] names;
        }

        static readonly Color Black = new Color(0.03f, 0.025f, 0.025f);
        static readonly Color Pink = new Color(0.9f, 0.55f, 0.58f);

        public static readonly Species[] All =
        {
            new Species
            {
                id = "dog", name = "Chien", price = 450, walkSpeed = 1.4f, runSpeed = 7.5f, scale = 0.9f, basketScale = 0.62f,
                description = "Fidèle et joueur, il te suit partout et remue la queue dès qu'il te voit.",
                names = new[] { "Rocky", "Lucky", "Oscar", "Filou", "Nala", "Pepper" },
                coats = new[]
                {
                    new Coat("golden", "Doré", new Color(0.78f, 0.52f, 0.24f), new Color(0.96f, 0.88f, 0.72f), Black),
                    new Coat("choco", "Chocolat", new Color(0.33f, 0.2f, 0.12f), new Color(0.82f, 0.7f, 0.55f), Black),
                    new Coat("bw", "Noir et blanc", new Color(0.07f, 0.07f, 0.08f), new Color(0.95f, 0.95f, 0.94f), Black),
                    new Coat("red", "Roux", new Color(0.74f, 0.34f, 0.12f), new Color(0.97f, 0.94f, 0.9f), Black),
                    new Coat("grey", "Gris", new Color(0.46f, 0.47f, 0.5f), new Color(0.95f, 0.95f, 0.94f), Black),
                }
            },
            new Species
            {
                id = "cat", name = "Chat", price = 320, walkSpeed = 1.1f, runSpeed = 6f, scale = 1f, basketScale = 0.85f,
                description = "Curieux et câlin, il trottine derrière toi et adore se poser dans le panier.",
                names = new[] { "Mimi", "Félix", "Caramel", "Luna", "Simba", "Olive" },
                coats = new[]
                {
                    new Coat("ginger", "Roux", new Color(0.86f, 0.48f, 0.18f), new Color(0.98f, 0.9f, 0.78f), Pink),
                    new Coat("black", "Noir", new Color(0.05f, 0.05f, 0.06f), new Color(0.95f, 0.95f, 0.94f), Pink),
                    new Coat("grey", "Gris", new Color(0.5f, 0.52f, 0.56f), new Color(0.96f, 0.96f, 0.95f), Pink),
                    new Coat("cream", "Crème", new Color(0.93f, 0.83f, 0.66f), new Color(1f, 0.98f, 0.95f), Pink),
                    new Coat("choco", "Chocolat", new Color(0.38f, 0.25f, 0.17f), new Color(0.88f, 0.78f, 0.65f), Pink),
                }
            },
            new Species
            {
                id = "rabbit", name = "Lapin", price = 160, walkSpeed = 0.9f, runSpeed = 4.5f, scale = 1f, basketScale = 1f,
                description = "Petit, doux et tout calme, il avance par bonds et voyage dans le panier.",
                names = new[] { "Noisette", "Pompon", "Caramel", "Flocon", "Panpan", "Lila" },
                coats = new[]
                {
                    new Coat("white", "Blanc", new Color(0.95f, 0.94f, 0.92f), new Color(1f, 1f, 1f), Pink),
                    new Coat("brown", "Brun", new Color(0.5f, 0.36f, 0.24f), new Color(0.95f, 0.88f, 0.78f), Pink),
                    new Coat("grey", "Gris", new Color(0.55f, 0.55f, 0.58f), new Color(0.97f, 0.97f, 0.96f), Pink),
                    new Coat("black", "Noir", new Color(0.08f, 0.08f, 0.09f), new Color(0.95f, 0.95f, 0.94f), Pink),
                }
            },
        };

        /// <summary>Collar colours.</summary>
        public static readonly Color[] Collars =
        {
            new Color(0.8f, 0.1f, 0.12f), new Color(0.12f, 0.35f, 0.85f), new Color(0.2f, 0.7f, 0.42f),
            new Color(0.95f, 0.75f, 0.1f), new Color(0.85f, 0.3f, 0.6f), new Color(0.08f, 0.08f, 0.09f)
        };

        public static readonly string[] CollarNames = { "Rouge", "Bleu", "Vert", "Jaune", "Rose", "Noir" };

        public static Species Get(string id)
        {
            foreach (var s in All) if (s.id == id) return s;
            return null;
        }

        public static Coat GetCoat(Species s, string coatId)
        {
            if (s == null) return default;
            foreach (var c in s.coats) if (c.id == coatId) return c;
            return s.coats[0];
        }
    }
}
