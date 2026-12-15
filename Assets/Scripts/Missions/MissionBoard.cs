using System;
using System.Collections.Generic;
using ElectricRide.City;
using ElectricRide.Core;
using ElectricRide.Player;
using UnityEngine;

namespace ElectricRide.Missions
{
    /// <summary>
    /// Generates delivery jobs from the city's addresses (no job is written by hand): parcels
    /// from the depot, meals from the café, express runs against the clock and multi-drop
    /// rounds. Rewards grow with the distance; the active job drives the GPS.
    /// </summary>
    public sealed class MissionBoard : MonoBehaviour
    {
        public static MissionBoard Current { get; private set; }
        /// <summary>Short message for the HUD (rewards, failures).</summary>
        public static event Action<string> Notify;

        public PlayerController player;
        public Mission Active { get; private set; }
        public readonly List<Mission> Offers = new List<Mission>();
        public int CompletedToday { get; private set; }
        public float stopRadius = 5f;

        List<CityBuilder.Landmark> addresses;
        CityBuilder.Landmark depot, cafe;
        bool hasDepot, hasCafe;
        System.Random rng;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; Notify = null; }

        public static MissionBoard Create(CityBuilder.Result city, PlayerController player, int seed)
        {
            var b = new GameObject("MissionBoard").AddComponent<MissionBoard>();
            b.player = player;
            b.addresses = city.addresses ?? new List<CityBuilder.Landmark>();
            b.rng = new System.Random(seed);
            if (city.landmarks != null)
                foreach (var l in city.landmarks)
                {
                    if (l.id == "depot") { b.depot = l; b.hasDepot = true; }
                    if (l.id == "cafe") { b.cafe = l; b.hasCafe = true; }
                }
            b.Refill();
            Current = b;
            return b;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        public void Refill()
        {
            Offers.Clear();
            if (addresses.Count == 0 || !hasDepot) return;
            Offers.Add(Make(Mission.Kind.Parcel));
            if (hasCafe) Offers.Add(Make(Mission.Kind.Food));
            Offers.Add(Make(Mission.Kind.Express));
            if (addresses.Count >= 3) Offers.Add(Make(Mission.Kind.Multi));
        }

        CityBuilder.Landmark RandomAddress(Vector3 awayFrom, float minDistance)
        {
            for (int tries = 0; tries < 30; tries++)
            {
                var a = addresses[rng.Next(addresses.Count)];
                if ((a.position - awayFrom).magnitude >= minDistance) return a;
            }
            return addresses[rng.Next(addresses.Count)];
        }

        public Mission Make(Mission.Kind kind)
        {
            var m = new Mission { kind = kind };
            var start = kind == Mission.Kind.Food && hasCafe ? cafe : depot;
            m.from = kind == Mission.Kind.Food ? "Café du Parc" : "Dépôt";
            m.stops.Add(new Mission.Stop { position = start.position, name = m.from, pickup = true });
            int drops = kind == Mission.Kind.Multi ? 2 + rng.Next(2) : 1;
            Vector3 last = start.position;
            for (int i = 0; i < drops; i++)
            {
                var a = RandomAddress(last, kind == Mission.Kind.Multi ? 60f : 120f);
                m.stops.Add(new Mission.Stop { position = a.position, name = a.name, pickup = false });
                m.distance += Vector3.Distance(last, a.position);
                last = a.position;
            }
            switch (kind)
            {
                case Mission.Kind.Food:
                    m.title = "Repas chaud à livrer";
                    m.timeLimit = Mathf.Round(m.distance / 5.5f + 60f);
                    break;
                case Mission.Kind.Express:
                    m.title = "Colis express";
                    m.timeLimit = Mathf.Round(m.distance / 6.5f + 40f);
                    break;
                case Mission.Kind.Multi:
                    m.title = "Tournée de " + drops + " colis";
                    break;
                default:
                    m.title = "Livraison de colis";
                    break;
            }
            float bonus = kind == Mission.Kind.Express ? 1.45f : kind == Mission.Kind.Food ? 1.25f : kind == Mission.Kind.Multi ? 1.2f : 1f;
            m.reward = Mathf.RoundToInt((30f + m.distance * 0.12f) * bonus / 5f) * 5;
            m.xp = Mathf.RoundToInt(10f + m.distance / 35f * bonus);
            return m;
        }

        public void Accept(Mission m)
        {
            if (m == null) return;
            Active = m;
            m.step = 0;
            m.startTime = Time.time;
            Offers.Remove(m);
            PointGps();
            Notify?.Invoke("Mission acceptée : " + m.title);
        }

        public void Abandon()
        {
            if (Active == null) return;
            Active = null;
            Waypoint.Clear();
            Refill();
            Notify?.Invoke("Mission abandonnée");
        }

        public void PointGps()
        {
            if (Active == null || Active.Finished) return;
            var s = Active.Current;
            Waypoint.Set(s.position, s.pickup ? "Récupérer : " + s.name : "Livrer : " + s.name,
                s.pickup ? new Color(1f, 0.72f, 0.2f) : new Color(0.25f, 0.9f, 0.5f), false);
        }

        void Update()
        {
            var m = Active;
            if (m == null || player == null) return;
            if (m.timeLimit > 0f && m.TimeLeft <= 0f)
            {
                Active = null;
                Waypoint.Clear();
                Refill();
                Notify?.Invoke("Trop tard ! La livraison est annulée.");
                return;
            }
            Vector3 d = player.transform.position - m.Current.position;
            d.y = 0f;
            if (d.magnitude > stopRadius) return;
            bool pickup = m.Current.pickup;
            m.step++;
            if (m.Finished)
            {
                Complete(m);
                return;
            }
            Notify?.Invoke(pickup ? "Commande récupérée : en route !" : "Colis livré · encore " + (m.stops.Count - m.step) + " arrêt(s)");
            PointGps();
        }

        void Complete(Mission m)
        {
            Active = null;
            Waypoint.Clear();
            var profile = PlayerProfile.Ensure();
            int reward = m.reward;
            // a few seconds to spare on a timed job earns a tip
            if (m.timeLimit > 0f && m.TimeLeft > m.timeLimit * 0.3f) reward += Mathf.RoundToInt(m.reward * 0.2f / 5f) * 5;
            profile.money += reward;
            profile.AddXp(m.xp);
            profile.deliveries += m.Deliveries;
            profile.Save();
            CompletedToday++;
            Refill();
            Notify?.Invoke("Livraison réussie ! +" + PlayerProfile.FormatMoney(reward) + " · +" + m.xp + " XP");
        }
    }
}
