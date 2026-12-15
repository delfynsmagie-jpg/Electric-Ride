using ElectricRide.City;
using ElectricRide.Scooter;
using ElectricRide.UI;
using UnityEngine;

namespace ElectricRide.Core
{
    /// <summary>
    /// What the administrator's menu does in the world: put a scooter in service under the
    /// player and get on it, bring the parked scooter over, teleport. Every entry point
    /// checks the owner access first.
    /// </summary>
    public sealed partial class GameBootstrap
    {
        /// <summary>The owner code was typed (or the access removed): grant or take back the admin scooter.</summary>
        void OnOwnerChanged()
        {
            var profile = PlayerProfile.Ensure();
            if (OwnerAccess.IsOwner)
            {
                AdminActions.GrantAdminScooter(profile);
            }
            else
            {
                bool wasAdmin = ScooterCatalog.IsAdminOnly(profile.currentScooter);
                AdminActions.RevokeFrom(profile);
                if (wasAdmin && StarterScooter != null && StarterScooter.spec != null && StarterScooter.spec.adminOnly)
                {
                    if (Player != null && Player.CurrentScooter == StarterScooter)
                        Player.Respawn(Player.transform.position, Quaternion.Euler(0f, Player.transform.eulerAngles.y, 0f));
                    SwapScooter(profile.currentScooter);
                }
            }
            profile.Save();
        }

        /// <summary>Ground under a point (the city's surfaces, not the player or the scooters).</summary>
        public static Vector3 GroundAt(Vector3 p)
        {
            if (UnityEngine.Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out var hit, 12f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                return hit.point;
            return p;
        }

        /// <summary>
        /// Puts one of the player's scooters in service right beside them and gets them on it
        /// (from riding: they step off the current one first).
        /// </summary>
        public bool AdminRide(string id)
        {
            if (!OwnerAccess.IsOwner || Player == null) return false;
            var spec = ScooterCatalog.Get(id);
            var profile = PlayerProfile.Ensure();
            if (spec == null || !profile.ownedScooters.Contains(id)) return false;
            if (Menus != null) Menus.Close();

            bool riding = Player.CurrentScooter != null;
            float yaw = riding ? Player.CurrentScooter.transform.eulerAngles.y : Player.transform.eulerAngles.y;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            // the new scooter stands where the old one was (riding) or on the player's right
            Vector3 at = riding ? Player.CurrentScooter.transform.position : Player.transform.position + rot * Vector3.right * 0.9f;
            if (riding) Player.Respawn(at - rot * Vector3.right * 0.9f, rot);

            profile.currentScooter = id;
            profile.Save();
            if (StarterScooter != null) Destroy(StarterScooter.gameObject);
            Vector3 pos = GroundAt(at);
            StarterScooter = ScooterFactory.Create(spec, pos + Vector3.up * 0.05f, rot);
            StarterScooter.ApplyTuning(profile.GetTuning(id));
            ScooterParts.ApplyUpgrades(StarterScooter);
            StarterScooter.SetCondition(profile.GetCondition(id));
            Player.BeginMount(StarterScooter);
            return true;
        }

        /// <summary>Brings the parked scooter next to the player (on foot).</summary>
        public bool AdminBringScooter()
        {
            if (!OwnerAccess.IsOwner || Player == null || StarterScooter == null || Player.CurrentScooter != null) return false;
            Quaternion rot = Quaternion.Euler(0f, Player.transform.eulerAngles.y, 0f);
            Vector3 pos = GroundAt(Player.transform.position + rot * Vector3.right * 1.1f);
            StarterScooter.Teleport(pos + Vector3.up * 0.05f, rot);
            return true;
        }

        /// <summary>Teleports to a place of the city: riding, with the scooter; on foot, the scooter follows.</summary>
        public bool AdminTeleport(Vector3 position, Vector3 front)
        {
            if (!OwnerAccess.IsOwner || Player == null) return false;
            Vector3 f = Vector3.ProjectOnPlane(front, Vector3.up);
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            f.Normalize();
            // face along the street, a little away from the door
            Quaternion rot = Quaternion.LookRotation(Vector3.Cross(Vector3.up, f), Vector3.up);
            Vector3 spot = GroundAt(position + f * 0.8f);
            if (Player.CurrentScooter != null)
            {
                Player.CurrentScooter.Teleport(spot + Vector3.up * 0.05f, rot);
            }
            else
            {
                Player.Respawn(spot + Vector3.up * 0.05f, rot);
                if (StarterScooter != null) StarterScooter.Teleport(GroundAt(spot + rot * Vector3.right * 1.1f) + Vector3.up * 0.05f, rot);
            }
            if (MainCamera != null)
            {
                var tpc = MainCamera.GetComponent<CameraSystem.ThirdPersonCamera>();
                if (tpc != null) tpc.SnapBehind();
            }
            return true;
        }

        /// <summary>The city's named places, for the teleport list.</summary>
        public static System.Collections.Generic.List<CityBuilder.Landmark> Places()
        {
            var list = new System.Collections.Generic.List<CityBuilder.Landmark>();
            if (CityMap.Current != null) list.AddRange(CityMap.Current.landmarks);
            return list;
        }
    }
}
