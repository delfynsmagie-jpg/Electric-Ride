using ElectricRide.Player;
using ElectricRide.Scooter;
using UnityEngine;

namespace ElectricRide.Core
{
    /// <summary>
    /// What the administrator's menu does to the profile. Every action refuses to run
    /// without the owner access, so nothing here can be triggered by another player.
    /// </summary>
    public static class AdminActions
    {
        public const int MoneyCap = 999999999;

        static bool Allowed(PlayerProfile p) => p != null && OwnerAccess.IsOwner;

        public static bool GiveMoney(PlayerProfile p, int amount)
        {
            if (!Allowed(p) || amount <= 0) return false;
            long next = (long)p.money + amount;
            p.money = (int)System.Math.Min(MoneyCap, next);
            return true;
        }

        /// <summary>Experience needed from level 1 to reach a level.</summary>
        public static int TotalXpFor(int level)
        {
            int total = 0;
            for (int l = 1; l < Mathf.Clamp(level, 1, 99); l++) total += PlayerProfile.XpForNextLevel(l);
            return total;
        }

        public static bool AddLevels(PlayerProfile p, int levels)
        {
            if (!Allowed(p) || levels <= 0) return false;
            int target = Mathf.Min(99, p.level + levels);
            p.xp = Mathf.Max(p.xp, TotalXpFor(target));
            p.level = PlayerProfile.LevelForXp(p.xp);
            return true;
        }

        /// <summary>Every scooter of the collection, the administrator's included.</summary>
        public static int UnlockAllScooters(PlayerProfile p)
        {
            if (!Allowed(p)) return 0;
            int added = 0;
            foreach (var s in ScooterCatalog.All)
                if (!p.ownedScooters.Contains(s.id)) { p.ownedScooters.Add(s.id); added++; }
            return added;
        }

        public static bool GrantAdminScooter(PlayerProfile p)
        {
            if (!Allowed(p) || ScooterCatalog.Get(ScooterCatalog.AdminId) == null) return false;
            if (!p.ownedScooters.Contains(ScooterCatalog.AdminId)) p.ownedScooters.Add(ScooterCatalog.AdminId);
            return true;
        }

        public static int UnlockAllClothes(PlayerProfile p)
        {
            if (!Allowed(p)) return 0;
            int added = 0;
            foreach (ClothesCatalog.Slot slot in System.Enum.GetValues(typeof(ClothesCatalog.Slot)))
                foreach (var item in ClothesCatalog.List(slot))
                    if (item.price > 0 && !p.ownedClothes.Contains(item.id)) { p.ownedClothes.Add(item.id); added++; }
            return added;
        }

        /// <summary>Puts every owned scooter back to new.</summary>
        public static bool RepairAll(PlayerProfile p)
        {
            if (!Allowed(p)) return false;
            foreach (var id in p.ownedScooters) p.SetCondition(id, 1f);
            return true;
        }

        /// <summary>
        /// Called when the device loses the owner access: the administrator's scooter and
        /// switches go (the code brings them back).
        /// </summary>
        public static void RevokeFrom(PlayerProfile p)
        {
            AdminPowers.ClearAll();
            if (p == null) return;
            p.ownedScooters.RemoveAll(ScooterCatalog.IsAdminOnly);
            if (!p.ownedScooters.Contains(p.currentScooter)) p.currentScooter = ScooterCatalog.StarterId;
        }
    }
}
