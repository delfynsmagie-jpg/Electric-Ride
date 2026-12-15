using ElectricRide.Core;
using UnityEngine;

namespace ElectricRide.Player
{
    /// <summary>
    /// What Urban Wear sells: tops, trousers, trainers and helmets. Each item is bought once
    /// and can then be worn for free. The first item of each list is what the player starts
    /// with. Colours are applied to the character's clothes; jeans keep their denim texture.
    /// </summary>
    public static class ClothesCatalog
    {
        public enum Slot { Top, Pants, Shoes, Helmet }

        public struct Item
        {
            public string id, name;
            public Color color;
            public int price;
            public bool denim;      // trousers drawn with the jeans fabric, tinted by 'color'

            public Item(string id, string name, Color color, int price, bool denim = false)
            {
                this.id = id; this.name = name; this.color = color; this.price = price; this.denim = denim;
            }
        }

        public static readonly Item[] Tops =
        {
            new Item("top_black", "T-shirt noir", new Color(0.09f, 0.1f, 0.11f), 0),
            new Item("top_white", "T-shirt blanc", new Color(0.86f, 0.86f, 0.85f), 35),
            new Item("top_grey", "T-shirt gris chiné", new Color(0.42f, 0.43f, 0.45f), 35),
            new Item("top_navy", "T-shirt marine", new Color(0.07f, 0.11f, 0.24f), 40),
            new Item("top_mint", "T-shirt Volt menthe", new Color(0.18f, 0.66f, 0.42f), 45),
            new Item("top_red", "T-shirt rouge", new Color(0.62f, 0.07f, 0.08f), 40),
            new Item("top_yellow", "T-shirt jaune", new Color(0.92f, 0.72f, 0.12f), 40),
            new Item("top_olive", "T-shirt kaki", new Color(0.3f, 0.33f, 0.18f), 40),
            new Item("top_purple", "T-shirt violet", new Color(0.32f, 0.15f, 0.48f), 45),
            new Item("top_orange", "T-shirt orange", new Color(0.88f, 0.38f, 0.08f), 40),
        };

        public static readonly Item[] Pants =
        {
            new Item("pants_raw", "Jean brut", Color.white, 0, true),
            new Item("pants_black_jeans", "Jean noir", new Color(0.32f, 0.32f, 0.34f), 60, true),
            new Item("pants_light_jeans", "Jean délavé", new Color(1f, 1f, 1f), 60, true),
            new Item("pants_chino", "Chino beige", new Color(0.62f, 0.53f, 0.38f), 55),
            new Item("pants_jogger", "Jogging gris", new Color(0.3f, 0.31f, 0.33f), 45),
            new Item("pants_cargo", "Cargo kaki", new Color(0.3f, 0.31f, 0.2f), 65),
            new Item("pants_black", "Pantalon noir", new Color(0.05f, 0.05f, 0.055f), 55),
            new Item("pants_white", "Pantalon blanc", new Color(0.85f, 0.85f, 0.83f), 55),
        };

        public static readonly Item[] Shoes =
        {
            new Item("shoes_white", "Baskets blanches", new Color(0.93f, 0.93f, 0.91f), 0),
            new Item("shoes_black", "Baskets noires", new Color(0.06f, 0.06f, 0.065f), 70),
            new Item("shoes_red", "Baskets rouges", new Color(0.7f, 0.07f, 0.08f), 75),
            new Item("shoes_blue", "Baskets bleues", new Color(0.1f, 0.25f, 0.65f), 75),
            new Item("shoes_mint", "Baskets menthe", new Color(0.22f, 0.7f, 0.46f), 75),
            new Item("shoes_brown", "Montantes cuir", new Color(0.33f, 0.19f, 0.09f), 110),
            new Item("shoes_grey", "Running grises", new Color(0.45f, 0.46f, 0.48f), 80),
        };

        public static readonly Item[] Helmets =
        {
            new Item("helmet_black", "Casque noir mat", new Color(0.06f, 0.07f, 0.08f), 0),
            new Item("helmet_white", "Casque blanc", new Color(0.88f, 0.88f, 0.87f), 80),
            new Item("helmet_red", "Casque rouge", new Color(0.7f, 0.06f, 0.07f), 80),
            new Item("helmet_mint", "Casque menthe", new Color(0.2f, 0.72f, 0.45f), 85),
            new Item("helmet_blue", "Casque bleu", new Color(0.08f, 0.22f, 0.7f), 80),
            new Item("helmet_yellow", "Casque jaune", new Color(0.95f, 0.75f, 0.1f), 80),
            new Item("helmet_orange", "Casque orange", new Color(0.92f, 0.4f, 0.06f), 80),
            new Item("helmet_chrome", "Casque chrome", new Color(0.8f, 0.8f, 0.82f), 160),
        };

        public static Item[] List(Slot slot)
        {
            switch (slot)
            {
                case Slot.Pants: return Pants;
                case Slot.Shoes: return Shoes;
                case Slot.Helmet: return Helmets;
                default: return Tops;
            }
        }

        public static Item Find(Slot slot, string id)
        {
            var list = List(slot);
            foreach (var i in list) if (i.id == id) return i;
            return list[0];
        }

        /// <summary>What the player wears, from the profile.</summary>
        public static Outfit For(PlayerProfile p)
        {
            var top = Find(Slot.Top, p != null ? p.top : null);
            var pants = Find(Slot.Pants, p != null ? p.pants : null);
            var shoes = Find(Slot.Shoes, p != null ? p.shoes : null);
            var helmet = Find(Slot.Helmet, p != null ? p.helmet : null);
            return new Outfit
            {
                female = p != null && p.female,
                hairStyle = p != null ? p.hairStyle : CharacterLooks.DefaultHairMan,
                skin = CharacterLooks.Skin(p != null ? p.skinTone : 0),
                hair = CharacterLooks.Hair(p != null ? p.hairColor : 1),
                top = top.color,
                topAccent = new Color(0.24f, 0.86f, 0.52f),
                pants = pants.color,
                denim = pants.denim,
                shoes = shoes.color,
                helmet = helmet.color,
                helmetChrome = helmet.id == "helmet_chrome"
            };
        }
    }
}
