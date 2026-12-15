using System.Collections.Generic;
using UnityEngine;

namespace ElectricRide.Scooter
{
    /// <summary>
    /// The Custom Lab's parts: pieces that change the model (rim designs, mirrors, windscreen,
    /// phone mount, top case or rear wing) and performance parts that change the ride (motor,
    /// battery, brakes, tyres). Index 0 is always the factory part (or nothing), and is free.
    /// Every visual part is modelled in Blender for every scooter (tools/make_scooters.py):
    /// part names in the model file are front_spokes_k / rear_spokes_k and acc_slot_k.
    /// </summary>
    public static class ScooterParts
    {
        public struct Part
        {
            public string name;
            public int price;
            public string blurb;
            public Part(string n, int p, string b) { name = n; price = p; blurb = b; }
        }

        public enum Slot { Rims, Mirrors, Screen, Phone, Rear }

        public static readonly Part[] RimDesigns =
        {
            new Part("D'origine", 0, "Les rayons montés à l'usine."),
            new Part("Étoile", 240, "Cinq larges branches en Y."),
            new Part("Rayons fins", 260, "Seize rayons croisés, look vélo de course."),
            new Part("Turbine", 300, "Sept pales courbes."),
        };

        public static readonly Part[] Mirrors =
        {
            new Part("Aucun", 0, "Guidon dégagé."),
            new Part("Ronds sur tiges", 140, "Deux rétroviseurs ronds au-dessus des poignées."),
            new Part("Embouts sport", 180, "Rétroviseurs en bout de guidon."),
        };

        public static readonly Part[] Screens =
        {
            new Part("Aucune", 0, "Pas de bulle."),
            new Part("Bulle courte", 220, "Petit saute-vent teinté devant le guidon."),
            new Part("Pare-brise haut", 320, "Grand pare-brise de route."),
        };

        public static readonly Part[] Phones =
        {
            new Part("Aucun", 0, "Pas de support."),
            new Part("Support téléphone", 70, "Ton téléphone sur la colonne, écran vers toi."),
        };

        public static readonly Part[] Rears =
        {
            new Part("Rien", 0, "Arrière nu."),
            new Part("Top case livraison", 260, "Coffre sur porte-bagages, idéal pour les livraisons."),
            new Part("Aileron carbone", 340, "Aileron de course sur deux mâts."),
        };

        public static Part[] List(Slot slot)
        {
            switch (slot)
            {
                case Slot.Rims: return RimDesigns;
                case Slot.Mirrors: return Mirrors;
                case Slot.Screen: return Screens;
                case Slot.Phone: return Phones;
                default: return Rears;
            }
        }

        /// <summary>Name of a part in the Blender model file.</summary>
        public static string PartName(Slot slot, int index)
        {
            switch (slot)
            {
                case Slot.Rims: return "front_spokes_" + index;
                case Slot.Mirrors: return "acc_mirrors_" + index;
                case Slot.Screen: return "acc_screen_" + index;
                case Slot.Phone: return "acc_phone_" + index;
                default: return "acc_rear_" + index;
            }
        }

        /// <summary>True when the model has this part (the competition model has its own visor, for example).</summary>
        public static bool Available(ScooterSpec spec, Slot slot, int index)
        {
            if (index == 0) return true;
            var asset = spec != null ? ScooterMeshAsset.Load(spec.id) : null;
            return asset == null || asset.Has(PartName(slot, index));
        }

        public static int Get(ScooterCustomization c, Slot slot)
        {
            switch (slot)
            {
                case Slot.Rims: return c.rimDesign;
                case Slot.Mirrors: return c.mirrors;
                case Slot.Screen: return c.windscreen;
                case Slot.Phone: return c.phoneMount;
                default: return c.rear;
            }
        }

        public static ScooterCustomization With(ScooterCustomization c, Slot slot, int index)
        {
            switch (slot)
            {
                case Slot.Rims: c.rimDesign = index; break;
                case Slot.Mirrors: c.mirrors = index; break;
                case Slot.Screen: c.windscreen = index; break;
                case Slot.Phone: c.phoneMount = index; break;
                default: c.rear = index; break;
            }
            return c;
        }

        /// <summary>Which variant a model part belongs to: slot and index, or false for a fixed part.</summary>
        public static bool ParseVariant(string partName, out Slot slot, out int index)
        {
            slot = Slot.Rims;
            index = 0;
            if (string.IsNullOrEmpty(partName)) return false;
            string rest;
            if (partName.StartsWith("front_spokes_")) rest = partName.Substring(13);
            else if (partName.StartsWith("rear_spokes_")) rest = partName.Substring(12);
            else if (partName.StartsWith("acc_mirrors_")) { slot = Slot.Mirrors; rest = partName.Substring(12); }
            else if (partName.StartsWith("acc_screen_")) { slot = Slot.Screen; rest = partName.Substring(11); }
            else if (partName.StartsWith("acc_phone_")) { slot = Slot.Phone; rest = partName.Substring(10); }
            else if (partName.StartsWith("acc_rear_")) { slot = Slot.Rear; rest = partName.Substring(9); }
            else return false;
            return int.TryParse(rest, out index);
        }

        // ------------------------------------------------------------------ performance

        public enum Perf { Motor, Battery, Brakes, Tyres }

        public static readonly string[] PerfTitles = { "MOTEUR", "BATTERIE", "FREINS", "PNEUS" };

        public static readonly string[][] PerfLevels =
        {
            new[] { "D'origine", "Stage 1", "Stage 2", "Stage 3" },
            new[] { "D'origine", "+25 %", "+50 %", "+80 %" },
            new[] { "D'origine", "Plaquettes sport", "Disques flottants", "Étriers 4 pistons" },
            new[] { "Route", "Sport", "Compétition" },
        };

        static readonly float[] MotorGain = { 1f, 1.08f, 1.16f, 1.25f };
        static readonly float[] BatteryGain = { 1f, 1.25f, 1.5f, 1.8f };
        static readonly float[] BrakeGain = { 1f, 1.15f, 1.3f, 1.45f };
        static readonly float[] GripGain = { 1f, 1.08f, 1.16f };

        public static int Levels(Perf p) => PerfLevels[(int)p].Length;

        public static int Get(ScooterCustomization c, Perf p)
        {
            switch (p)
            {
                case Perf.Motor: return c.motor;
                case Perf.Battery: return c.battery;
                case Perf.Brakes: return c.brakes;
                default: return c.tyres;
            }
        }

        public static ScooterCustomization With(ScooterCustomization c, Perf p, int level)
        {
            switch (p)
            {
                case Perf.Motor: c.motor = level; break;
                case Perf.Battery: c.battery = level; break;
                case Perf.Brakes: c.brakes = level; break;
                default: c.tyres = level; break;
            }
            return c;
        }

        /// <summary>Price of one performance level for a model (scales with the scooter's price).</summary>
        public static int PerfPrice(ScooterSpec spec, Perf p, int level)
        {
            if (level <= 0 || spec == null) return 0;
            float baseCost = 220f + spec.price * 0.025f;
            float k = p == Perf.Motor ? 1.3f : p == Perf.Battery ? 1.1f : p == Perf.Brakes ? 0.8f : 0.7f;
            return Mathf.Max(50, Mathf.RoundToInt(baseCost * k * level / 10f) * 10);
        }

        /// <summary>Short effect line for a performance level ("+16 % de puissance").</summary>
        public static string Effect(Perf p, int level)
        {
            if (level <= 0) return "Réglage d'usine.";
            switch (p)
            {
                case Perf.Motor: return "+" + Mathf.RoundToInt((MotorGain[level] - 1f) * 100f) + " % de puissance et de couple (reprises plus fortes).";
                case Perf.Battery: return "+" + Mathf.RoundToInt((BatteryGain[level] - 1f) * 100f) + " % d'autonomie.";
                case Perf.Brakes: return "+" + Mathf.RoundToInt((BrakeGain[level] - 1f) * 100f) + " % de freinage.";
                default: return "+" + Mathf.RoundToInt((GripGain[level] - 1f) * 100f) + " % d'adhérence en virage et au freinage.";
            }
        }

        public struct Gains
        {
            public float power, battery, brakes, grip;
        }

        public static Gains GainsFor(ScooterCustomization c)
        {
            return new Gains
            {
                power = MotorGain[Mathf.Clamp(c.motor, 0, MotorGain.Length - 1)],
                battery = BatteryGain[Mathf.Clamp(c.battery, 0, BatteryGain.Length - 1)],
                brakes = BrakeGain[Mathf.Clamp(c.brakes, 0, BrakeGain.Length - 1)],
                grip = GripGain[Mathf.Clamp(c.tyres, 0, GripGain.Length - 1)],
            };
        }

        /// <summary>Puts the profile's performance parts on a scooter (its own model's parts).</summary>
        public static void ApplyUpgrades(ScooterController ctrl)
        {
            if (ctrl == null || ctrl.spec == null) return;
            var profile = Core.PlayerProfile.Current;
            var c = profile != null ? profile.GetCustomization(ctrl.spec.id) : ScooterCustomization.Factory(ctrl.spec.id);
            var g = GainsFor(c);
            ctrl.ApplyUpgrades(g.power, g.battery, g.brakes, g.grip);
        }
    }
}
