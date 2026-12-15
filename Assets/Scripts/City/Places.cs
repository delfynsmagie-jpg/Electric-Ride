using System.Collections.Generic;
using UnityEngine;

namespace ElectricRide.City
{
    /// <summary>What each named place of the city offers, for the phone, the map and the GPS.</summary>
    public static class Places
    {
        public struct Info
        {
            public string id, name, subtitle;
            public Color color;
            public bool shop;
        }

        static readonly List<Info> all = new List<Info>
        {
            new Info { id = "showroom", name = "Volt Showroom", subtitle = "Acheter une trottinette", color = new Color(0.24f, 0.86f, 0.52f), shop = true },
            new Info { id = "atelier", name = "L'Atelier", subtitle = "Réparer sa trottinette", color = new Color(1f, 0.54f, 0.12f), shop = true },
            new Info { id = "custom", name = "Custom Lab", subtitle = "Personnaliser sa trottinette", color = new Color(0.25f, 0.7f, 1f), shop = true },
            new Info { id = "clothes", name = "Urban Wear", subtitle = "Vêtements et casques", color = new Color(1f, 0.31f, 0.55f), shop = true },
            new Info { id = "pets", name = "Animalerie", subtitle = "Adopter un compagnon", color = new Color(0.62f, 0.45f, 1f), shop = true },
            new Info { id = "depot", name = "Dépôt Livraisons", subtitle = "Missions de livraison", color = new Color(1f, 0.82f, 0.25f), shop = true },
            new Info { id = "cafe", name = "Café", subtitle = "Repas à livrer", color = new Color(0.85f, 0.6f, 0.35f) },
            new Info { id = "recharge", name = "Recharge +", subtitle = "Recharger la batterie", color = new Color(0.2f, 0.75f, 1f) },
            new Info { id = "park", name = "Parc", subtitle = "Étang et allées", color = new Color(0.35f, 0.8f, 0.35f) },
            new Info { id = "woods", name = "Bois du Nord", subtitle = "Sentiers", color = new Color(0.25f, 0.6f, 0.3f) },
            new Info { id = "stadium", name = "Stade", subtitle = "Terrain de sport", color = new Color(0.9f, 0.9f, 0.9f) },
        };

        public static IReadOnlyList<Info> All => all;

        public static bool TryGet(string id, out Info info)
        {
            foreach (var i in all)
                if (i.id == id) { info = i; return true; }
            info = default;
            return false;
        }

        public static Color ColorOf(string id) => TryGet(id, out var i) ? i.color : new Color(1f, 1f, 1f, 0.7f);
    }
}
