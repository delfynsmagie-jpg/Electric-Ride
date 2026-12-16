using System;
using System.Collections;
using System.Collections.Generic;
using ElectricRide.Core;
using ElectricRide.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElectricRide.City
{
    /// <summary>
    /// Voltera Bay, a green city built around a 420 m avenue with protected bike lanes and
    /// two cross streets. Six districts: the Central Park with its pond (west), the plaza
    /// with the named shops (east), a residential street of houses with gardens, the North
    /// Woods with a trail, a small modern quarter with the delivery depot, and a sports
    /// ground. Forest and hills close the horizon. No pedestrians: the people will be the
    /// other players once the game is online.
    /// Everything is generated from code and merged per material and chunk for mobile.
    /// </summary>
    public static class CityBuilder
    {
        public const float CurbHeight = 0.08f;   // low kerbs: scooters roll onto every pavement
        public const float AvenueHalfRoad = 7f;
        public const float BikeLaneWidth = 2f;
        public const float AvenueSidewalkOuter = 14f;
        public const float HalfLength = 210f;
        public const float HalfWidth = 160f;
        public static readonly float[] CrossStreets = { -90f, 90f };
        public const float CrossHalfRoad = 5f;
        public const float CrossSidewalk = 4f;
        /// <summary>Grand Boulevard: a ring road around the whole city with long straights (laps, top speed).</summary>
        public const float RingX = HalfWidth + 24f, RingZ = HalfLength + 26f, RingHalfRoad = 6.5f, RingCorner = 34f;
        /// <summary>Outer limit of the play area (forest belt beyond the boulevard).</summary>
        public const float LimitX = RingX + 46f, LimitZ = RingZ + 46f;

        const float GroundFloor = 4.4f, FloorHeight = 3.2f, Bay = 3.0f;

        /// <summary>A named place of the city (shops, park...), used by the screenshots and future missions.</summary>
        public struct Landmark
        {
            public string id, name;
            public Vector3 position, front;
        }

        public struct Result
        {
            public GameObject root;
            public Vector3 scooterSpawn;
            public Quaternion scooterRotation;
            public Vector3 playerSpawn;
            public Quaternion playerRotation;
            public Bounds bounds;
            public List<Landmark> landmarks;
            /// <summary>Front doors that can receive deliveries ("12 rue des Lilas").</summary>
            public List<Landmark> addresses;
            /// <summary>Shops you can walk into (doors, staff, displays are added by ShopDirector).</summary>
            public List<ShopLayout> shops;
        }

        static CityMaterials m;
        static MeshBatcher b;
        static PropFactory props;
        static Transform colliders;
        static System.Random rng;
        static List<Landmark> landmarks, addresses;
        static List<ShopLayout> shops;
        static Dictionary<string, int> streetNumbers;

        static float R(float a, float c) => a + (float)rng.NextDouble() * (c - a);
        static int RI(int a, int c) => rng.Next(a, c);

        /// <summary>Builds the whole city in one go (tests, screenshots).</summary>
        public static Result Build(int seed = 1234)
        {
            Result result = default;
            var it = BuildRoutine(seed, null, r => result = r);
            while (it.MoveNext()) { }
            return result;
        }

        /// <summary>Builds the city step by step so a loading screen can show the progress.</summary>
        public static IEnumerator BuildRoutine(int seed, Action<float, string> progress, Action<Result> done)
        {
            rng = new System.Random(seed);
            m = CityMaterials.Create();
            b = new MeshBatcher(80f);
            landmarks = new List<Landmark>();
            addresses = new List<Landmark>();
            shops = new List<ShopLayout>();
            streetNumbers = new Dictionary<string, int>();
            var root = new GameObject("City");
            root.AddComponent<TrafficLightCycle>();
            root.isStatic = true;
            colliders = new GameObject("Colliders").transform;
            colliders.SetParent(root.transform, false);
            props = new PropFactory(b, m, colliders, seed + 7);

            string[] labels =
            {
                "Routes et trottoirs", "Mobilier urbain", "Le grand parc", "La place et les boutiques", "Le quartier résidentiel",
                "Le bois du Nord", "Le quartier moderne", "Le terrain de sport", "Le grand boulevard", "Forêt et collines"
            };
            Action[] steps =
            {
                () => { BuildGround(); BuildRoads(); BuildMarkings(); },
                () => BuildSidewalkProps(),
                () => BuildCentralPark(),
                () => BuildPlazaAndShops(),
                () => BuildResidential(),
                () => BuildWoods(),
                () => BuildModernQuarter(),
                () => BuildSports(),
                () => BuildRing(),
                () => { BuildEdges(); BuildHorizon(); }
            };
            for (int i = 0; i < steps.Length; i++)
            {
                progress?.Invoke(i / (float)(steps.Length + 1), labels[i]);
                yield return null;
                steps[i]();
            }
            progress?.Invoke(steps.Length / (float)(steps.Length + 1), "Optimisation pour le téléphone");
            yield return null;
            int renderers = b.Build(root.transform, "City");
            Debug.Log($"[City] built {renderers} merged renderers, {colliders.childCount} colliders");

            var res = new Result
            {
                root = root,
                scooterSpawn = new Vector3(11.7f, CurbHeight, -31.5f),
                scooterRotation = Quaternion.identity,
                playerSpawn = new Vector3(12.9f, CurbHeight + 0.05f, -34f),
                playerRotation = Quaternion.identity,
                bounds = new Bounds(Vector3.zero, new Vector3(LimitX * 2f, 220f, LimitZ * 2f)),
                landmarks = landmarks,
                addresses = addresses,
                shops = shops
            };
            m = null; b = null; props = null; colliders = null; landmarks = null; addresses = null; shops = null; streetNumbers = null;
            done?.Invoke(res);
        }

        static void AddCollider(Vector3 center, Vector3 size)
        {
            var go = new GameObject("Col") { isStatic = true };
            go.transform.SetParent(colliders, false);
            go.transform.position = center;
            go.AddComponent<BoxCollider>().size = size;
        }

        // ================================================================== ground & roads

        static void BuildGround()
        {
            // physics floor for the whole play area (top at y = 0)
            AddCollider(new Vector3(0f, -0.5f, 0f), new Vector3(LimitX * 2f + 40f, 1f, LimitZ * 2f + 40f));
            // far ground under the skyline (visual only)
            var far = MaterialLibrary.Lit("city_far_ground", new Color(0.3f, 0.38f, 0.24f), 0.05f);
            var mesh = new MeshData();
            mesh.AddGroundQuad(-1400f, -1400f, 1400f, 1400f, -0.03f, 40f);
            var go = new GameObject("FarGround");
            go.AddComponent<MeshFilter>().sharedMesh = mesh.ToMesh("FarGround");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = far;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            go.isStatic = true;
            go.transform.SetParent(colliders.parent, false);
        }

        /// <summary>Raised paved slab with a kerb (top at CurbHeight).</summary>
        static void Slab(float x0, float z0, float x1, float z1, Material top)
        {
            if (x1 - x0 < 0.01f || z1 - z0 < 0.01f) return;
            var c = new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f);
            b.Get(top, c, false).AddGroundQuad(x0, z0, x1, z1, CurbHeight, 2f);
            var curb = b.Get(m.curb, c, false);
            var size = new Vector3(x1 - x0, CurbHeight + 0.02f, z1 - z0);
            curb.AddBox(new Vector3(c.x, CurbHeight * 0.5f - 0.01f, c.z), size, 0.5f, BoxFaces.Sides);
            AddCollider(new Vector3(c.x, CurbHeight * 0.5f - 0.15f, c.z), new Vector3(size.x, CurbHeight + 0.3f, size.z));
        }

        static void Road(float x0, float z0, float x1, float z1, Material mat)
        {
            var c = new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f);
            // split long strips so each chunk keeps its own piece (better culling)
            float len = z1 - z0;
            int pieces = Mathf.Max(1, Mathf.CeilToInt(len / 80f));
            for (int i = 0; i < pieces; i++)
            {
                float a = z0 + len * i / pieces, e = z0 + len * (i + 1) / pieces;
                var pc = new Vector3(c.x, 0f, (a + e) * 0.5f);
                b.Get(mat, pc, false).AddGroundQuad(x0, a, x1, e, 0f, mat == m.asphalt ? 6f : 2f);
            }
        }

        static List<Vector2> AvenueSegments(float gap)
        {
            var segs = new List<Vector2>();
            float start = -HalfLength;
            foreach (float zc in CrossStreets)
            {
                segs.Add(new Vector2(start, zc - gap));
                start = zc + gap;
            }
            segs.Add(new Vector2(start, HalfLength));
            return segs;
        }

        static void BuildRoads()
        {
            float bikeOuter = AvenueHalfRoad + BikeLaneWidth;
            Road(-AvenueHalfRoad, -HalfLength, AvenueHalfRoad, HalfLength, m.asphalt);
            foreach (var seg in AvenueSegments(CrossHalfRoad))
            {
                Road(AvenueHalfRoad, seg.x, bikeOuter, seg.y, m.bikeLane);
                Road(-bikeOuter, seg.x, -AvenueHalfRoad, seg.y, m.bikeLane);
                // avenue sidewalks
                Slab(bikeOuter, seg.x, AvenueSidewalkOuter, seg.y, m.sidewalk);
                Slab(-AvenueSidewalkOuter, seg.x, -bikeOuter, seg.y, m.sidewalk);
            }
            foreach (float zc in CrossStreets)
            {
                // asphalt where the bike lanes cross the intersection
                Road(AvenueHalfRoad, zc - CrossHalfRoad, bikeOuter, zc + CrossHalfRoad, m.asphalt);
                Road(-bikeOuter, zc - CrossHalfRoad, -AvenueHalfRoad, zc + CrossHalfRoad, m.asphalt);
                // cross street carriageway (both sides of the avenue), split along x in chunks
                for (int s = -1; s <= 1; s += 2)
                {
                    float xa = bikeOuter, xb = HalfWidth;
                    int pieces = Mathf.CeilToInt((xb - xa) / 60f);
                    for (int i = 0; i < pieces; i++)
                    {
                        float a = xa + (xb - xa) * i / pieces, e = xa + (xb - xa) * (i + 1) / pieces;
                        float x0 = s > 0 ? a : -e, x1 = s > 0 ? e : -a;
                        var c = new Vector3((x0 + x1) * 0.5f, 0f, zc);
                        b.Get(m.asphalt, c, false).AddGroundQuad(x0, zc - CrossHalfRoad, x1, zc + CrossHalfRoad, 0f, 6f);
                    }
                    // cross street sidewalks
                    float sx0 = s > 0 ? AvenueSidewalkOuter : -HalfWidth, sx1 = s > 0 ? HalfWidth : -AvenueSidewalkOuter;
                    Slab(sx0, zc + CrossHalfRoad, sx1, zc + CrossHalfRoad + CrossSidewalk, m.sidewalk);
                    Slab(sx0, zc - CrossHalfRoad - CrossSidewalk, sx1, zc - CrossHalfRoad, m.sidewalk);
                }
            }
        }

        static void BuildMarkings()
        {
            const float y = 0.008f;
            foreach (var seg in AvenueSegments(11f))
            {
                // double yellow centre line
                Strip(m.markingYellow, -0.22f, seg.x, -0.1f, seg.y, y);
                Strip(m.markingYellow, 0.1f, seg.x, 0.22f, seg.y, y);
                // solid edge lines next to the bike lanes
                Strip(m.markingWhite, AvenueHalfRoad - 0.2f, seg.x, AvenueHalfRoad - 0.05f, seg.y, y);
                Strip(m.markingWhite, -AvenueHalfRoad + 0.05f, seg.x, -AvenueHalfRoad + 0.2f, seg.y, y);
                // dashed lane dividers
                for (float z = seg.x + 2f; z < seg.y - 3f; z += 9f)
                {
                    Strip(m.markingWhite, 3.45f, z, 3.6f, z + 3f, y);
                    Strip(m.markingWhite, -3.6f, z, -3.45f, z + 3f, y);
                }
                // bike lane symbols: simple white chevrons every 30 m
                for (float z = seg.x + 8f; z < seg.y - 8f; z += 30f)
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        float cx = sx * (AvenueHalfRoad + BikeLaneWidth * 0.5f);
                        Strip(m.markingWhite, cx - 0.35f, z, cx + 0.35f, z + 0.12f, y + 0.001f);
                        Strip(m.markingWhite, cx - 0.06f, z + 0.12f, cx + 0.06f, z + 0.9f, y + 0.001f);
                    }
            }
            foreach (float zc in CrossStreets)
            {
                // zebra crossings over the avenue (stripes run along the traffic)
                foreach (float side in new[] { -1f, 1f })
                {
                    float zMid = zc + side * (CrossHalfRoad + 2.4f);
                    for (float x = -AvenueHalfRoad - BikeLaneWidth + 0.3f; x < AvenueHalfRoad + BikeLaneWidth - 0.3f; x += 1.1f)
                        Strip(m.markingWhite, x, zMid - 1.7f, x + 0.55f, zMid + 1.7f, y + 0.002f);
                }
                // stop lines
                Strip(m.markingWhite, 0.3f, zc - CrossHalfRoad - 4.6f, AvenueHalfRoad, zc - CrossHalfRoad - 4.3f, y);
                Strip(m.markingWhite, -AvenueHalfRoad, zc + CrossHalfRoad + 4.3f, -0.3f, zc + CrossHalfRoad + 4.6f, y);
                // zebra crossings over the cross streets, at both sides of the avenue
                foreach (float sx in new[] { -1f, 1f })
                {
                    float xMid = sx * (AvenueHalfRoad + BikeLaneWidth + 2.5f);
                    for (float z = zc - CrossHalfRoad + 0.3f; z < zc + CrossHalfRoad - 0.3f; z += 1.1f)
                        StripX(m.markingWhite, xMid - 1.7f, z, xMid + 1.7f, z + 0.55f, y + 0.002f);
                    // centre line of the cross street
                    for (float x = AvenueSidewalkOuter + 6f; x < HalfWidth - 4f; x += 8f)
                        StripX(m.markingWhite, sx > 0 ? x : -x - 3f, zc - 0.08f, sx > 0 ? x + 3f : -x, zc + 0.08f, y);
                }
            }
        }

        static void Strip(Material mat, float x0, float z0, float x1, float z1, float y)
        {
            var c = new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f);
            float len = z1 - z0;
            int pieces = Mathf.Max(1, Mathf.CeilToInt(len / 80f));
            for (int i = 0; i < pieces; i++)
            {
                float a = z0 + len * i / pieces, e = z0 + len * (i + 1) / pieces;
                b.Get(mat, new Vector3(c.x, 0f, (a + e) * 0.5f), false).AddGroundQuad(x0, a, x1, e, y, 1f);
            }
        }

        static void StripX(Material mat, float x0, float z0, float x1, float z1, float y)
        {
            var c = new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f);
            b.Get(mat, c, false).AddGroundQuad(x0, z0, x1, z1, y, 1f);
        }

        static bool NearIntersection(float z, float margin)
        {
            foreach (float zc in CrossStreets)
                if (Mathf.Abs(z - zc) < CrossHalfRoad + margin) return true;
            return false;
        }

        // ================================================================== street furniture

        static void BuildSidewalkProps()
        {
            float y = CurbHeight;
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 toRoad = new Vector3(-sx, 0f, 0f);
                int i = 0;
                for (float z = -HalfLength + 6f; z < HalfLength - 4f; z += 14f, i++)
                {
                    if (NearIntersection(z, 7f)) continue;
                    bool plazaFront = sx > 0f && z > -40f && z < 40f;
                    props.Tree(new Vector3(sx * 10.4f, y, z), R(0.9f, 1.15f));
                    if (i % 2 == 0) props.StreetLamp(new Vector3(sx * 9.45f, y, z + 7f), toRoad);
                    if (i % 3 == 1 && !plazaFront)
                    {
                        props.Bench(new Vector3(sx * 13.1f, y, z + 4f), sx > 0 ? -90f : 90f);
                        props.Bin(new Vector3(sx * 13.3f, y, z + 6.3f));
                    }
                    if (i % 5 == 3) props.BikeRack(new Vector3(sx * 12.9f, y, z + 9.5f), 90f);
                }
                foreach (float zc in CrossStreets)
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float zEdge = zc + side * (CrossHalfRoad + 0.6f);
                        // bollards along the kerb of the cross street corner
                        for (int k = 0; k < 3; k++)
                            props.Bollard(new Vector3(sx * (AvenueSidewalkOuter + 0.8f + k * 1.5f), y, zc + side * (CrossHalfRoad + 0.35f)));
                        props.TrafficLight(new Vector3(sx * 9.6f, y, zEdge + side * 0.4f), side * Vector3.forward, 'A');
                    }
                    // the cross street gets its own lights, on the phase opposite to the avenue
                    props.TrafficLight(new Vector3(sx * (AvenueSidewalkOuter + 1.1f), y, zc + sx * (CrossHalfRoad + 0.7f)), sx * Vector3.right, 'B');
                }
            }
            // road signs: 30 zone at the avenue ends, scooter lanes, scooter parking
            props.RoadSign(new Vector3(9.9f, y, -HalfLength + 24f), Vector3.back, "limit30");
            props.RoadSign(new Vector3(-9.9f, y, HalfLength - 24f), Vector3.forward, "limit30");
            for (float z = -HalfLength + 60f; z < HalfLength - 40f; z += 70f)
            {
                if (Mathf.Abs(z - CrossStreets[0]) < 14f || Mathf.Abs(z - CrossStreets[1]) < 14f) continue;
                props.RoadSign(new Vector3(9.9f, y, z), Vector3.back, "cycle");
                props.RoadSign(new Vector3(-9.9f, y, z + 12f), Vector3.forward, "cycle");
            }
            props.RoadSign(new Vector3(13.4f, y, -24.5f), Vector3.back, "parking");
            props.RoadSign(new Vector3(AvenueSidewalkOuter + 0.8f, y, 146f), Vector3.right, "yield");
            props.RoadSign(new Vector3(-AvenueSidewalkOuter - 0.8f, y, -146f), Vector3.left, "yield");
            // bus shelter facing the avenue on the west sidewalk
            props.BusShelter(new Vector3(-12.6f, y, 40f), 90f);
            props.BusShelter(new Vector3(12.6f, y, -140f), -90f);
            // cross street trees and parked cars
            foreach (float zc in CrossStreets)
                foreach (float sx in new[] { -1f, 1f })
                {
                    for (float x = AvenueSidewalkOuter + 8f; x < HalfWidth - 6f; x += 12f)
                    {
                        props.Tree(new Vector3(sx * x, y, zc + CrossHalfRoad + 1.1f), R(0.8f, 1f));
                        props.Tree(new Vector3(sx * (x + 6f), y, zc - CrossHalfRoad - 1.1f), R(0.8f, 1f));
                        if (rng.NextDouble() < 0.25) props.StreetLamp(new Vector3(sx * x, y, zc + CrossHalfRoad + 0.45f), Vector3.back);
                    }
                }
        }

        // ================================================================== helpers

        static void AddBoxCollider(Vector3 center, Vector3 size, Quaternion rot)
        {
            var go = new GameObject("Col") { isStatic = true };
            go.transform.SetParent(colliders, false);
            go.transform.SetPositionAndRotation(center, rot);
            go.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>Delivery address in front of a door, numbered along its street (odd and even sides alike).</summary>
        static void Address(Vector3 door, Vector3 front, string street)
        {
            streetNumbers.TryGetValue(street, out int n);
            n += rng.Next(1, 3);
            streetNumbers[street] = n;
            Vector3 p = door + front.normalized * 2.2f;
            p.y = CurbHeight;
            addresses.Add(new Landmark { id = "addr_" + addresses.Count, name = n + " " + street, position = p, front = front });
        }

        /// <summary>Registers a walk-in shop; its landmark (GPS target, map pin) is just outside the door.</summary>
        static void AddShop(ShopLayout L)
        {
            shops.Add(L);
            Vector3 f = L.Front;
            Mark(L.id, L.name, L.door + f * 2.2f, f);
        }

        static void Mark(string id, string name, Vector3 position, Vector3 front)
        {
            landmarks.Add(new Landmark { id = id, name = name, position = position, front = front });
        }

        /// <summary>Paved or dirt path on top of a slab, following a polyline.</summary>
        static void Path(Material mat, float width, params Vector2[] pts)
        {
            if (pts.Length < 2) return;
            // split into chunk-sized pieces so culling stays effective
            var list = new List<Vector3>();
            foreach (var p in pts) list.Add(new Vector3(p.x, CurbHeight + 0.012f, p.y));
            var dense = new List<Vector3> { list[0] };
            for (int i = 1; i < list.Count; i++)
            {
                float d = Vector3.Distance(list[i - 1], list[i]);
                int n = Mathf.Max(1, Mathf.CeilToInt(d / 10f));
                for (int k = 1; k <= n; k++) dense.Add(Vector3.Lerp(list[i - 1], list[i], k / (float)n));
            }
            int piece = 0;
            while (piece < dense.Count - 1)
            {
                int last = Mathf.Min(dense.Count - 1, piece + 6);
                var seg = dense.GetRange(piece, last - piece + 1);
                b.Get(mat, seg[seg.Count / 2], false).AddRibbon(seg, width, 2.5f);
                piece = last;
            }
            pathSegments.Add(dense);
        }

        static readonly List<List<Vector3>> pathSegments = new List<List<Vector3>>();

        static float DistanceToPaths(Vector3 p)
        {
            float best = float.MaxValue;
            foreach (var seg in pathSegments)
                for (int i = 0; i < seg.Count - 1; i++)
                {
                    Vector3 a = seg[i], c = seg[i + 1];
                    a.y = c.y = p.y;
                    Vector3 ac = c - a;
                    float t = ac.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ac) / ac.sqrMagnitude) : 0f;
                    best = Mathf.Min(best, Vector3.Distance(p, a + ac * t));
                }
            return best;
        }

        static Vector2[] Ellipse(Vector2 c, float rx, float rz, int n, float startDeg = 0f)
        {
            var pts = new Vector2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float a = (startDeg + i * 360f / n) * Mathf.Deg2Rad;
                pts[i] = c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * rz);
            }
            return pts;
        }

        static Vector2 OnEllipse(Vector2 c, float rx, float rz, Vector2 toward)
        {
            Vector2 d = toward - c;
            float a = Mathf.Atan2(d.y / rz, d.x / rx);
            return c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * rz);
        }

        /// <summary>Scatters trees in a rectangle, avoiding paths and the given exclusion test.</summary>
        static void Scatter(float x0, float z0, float x1, float z1, int count, float pineShare, float pathClear,
            Func<Vector3, bool> excluded, bool shadows = true, float minSpacing = 4f)
        {
            var placed = new List<Vector3>();
            int attempts = count * 8;
            while (placed.Count < count && attempts-- > 0)
            {
                var p = new Vector3(R(x0, x1), CurbHeight, R(z0, z1));
                if (excluded != null && excluded(p)) continue;
                if (pathClear > 0f && DistanceToPaths(p) < pathClear) continue;
                bool tooClose = false;
                foreach (var q in placed) if ((q - p).sqrMagnitude < minSpacing * minSpacing) { tooClose = true; break; }
                if (tooClose) continue;
                placed.Add(p);
                if (rng.NextDouble() < pineShare) props.Pine(p, R(0.85f, 1.25f), true, shadows);
                else props.ForestTree(p, R(0.85f, 1.25f), true, shadows);
            }
        }

        static void Fence(Vector3 a, Vector3 e)
        {
            Vector3 d = e - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            var rot = Quaternion.LookRotation(d / len, Vector3.up);
            int posts = Mathf.CeilToInt(len / 2.5f);
            var wood = b.Get(m.wood, (a + e) * 0.5f);
            for (int i = 0; i <= posts; i++)
            {
                Vector3 p = Vector3.Lerp(a, e, i / (float)posts);
                wood.AddBox(p + Vector3.up * 0.5f, new Vector3(0.12f, 1f, 0.12f), rot, Vector2.one);
            }
            foreach (float y in new[] { 0.45f, 0.85f })
                wood.AddBox((a + e) * 0.5f + Vector3.up * y, new Vector3(0.06f, 0.1f, len), rot, Vector2.one);
            AddBoxCollider((a + e) * 0.5f + Vector3.up * 0.5f, new Vector3(0.15f, 1f, len), rot);
        }

        // ================================================================== A. central park (west, middle)

        static readonly Vector2 PondCenter = new Vector2(-92f, 8f);
        const float PondRx = 24f, PondRz = 17f;

        static bool InPond(Vector3 p, float margin)
        {
            float dx = (p.x - PondCenter.x) / (PondRx + margin), dz = (p.z - PondCenter.y) / (PondRz + margin);
            return dx * dx + dz * dz < 1f;
        }

        static void BuildCentralPark()
        {
            pathSegments.Clear();
            float x0 = -HalfWidth, x1 = -AvenueSidewalkOuter, z0 = CrossStreets[0] + CrossHalfRoad + CrossSidewalk, z1 = -z0;
            Slab(x0, z0, x1, z1, m.grass);
            Mark("park", "Parc Central", new Vector3(-40f, CurbHeight, 0f), Vector3.right);

            // pond: stone rim, water, a jet in the middle
            var pc = new Vector3(PondCenter.x, CurbHeight, PondCenter.y);
            float sz = PondRz / PondRx;
            b.Get(m.concrete, pc).AddLathe(pc, Quaternion.identity, new List<Vector2>
            {
                new Vector2(PondRx + 0.6f, 0f), new Vector2(PondRx + 0.6f, 0.42f), new Vector2(PondRx, 0.42f), new Vector2(PondRx, 0.1f)
            }, 48, 1f, sz);
            b.Get(m.waterDeep, pc, false).AddDisc(pc + Vector3.up * 0.16f, PondRx, PondRz, 48, 4f);
            b.Get(m.water, pc, false).AddLathe(pc + Vector3.up * 0.16f, Quaternion.identity,
                new List<Vector2> { new Vector2(0.35f, 0f), new Vector2(0.08f, 2.6f), new Vector2(0f, 2.9f) }, 10);
            b.Get(m.water, pc, false).AddLathe(pc + Vector3.up * 0.16f, Quaternion.identity,
                new List<Vector2> { new Vector2(2.2f, 0.02f), new Vector2(1.2f, 0.25f), new Vector2(0.3f, 0.02f) }, 16);
            for (int i = 0; i < 32; i++)
            {
                float a0 = i / 32f * Mathf.PI * 2f, a1 = (i + 1) / 32f * Mathf.PI * 2f;
                var p0 = pc + new Vector3(Mathf.Cos(a0) * (PondRx + 0.3f), 0f, Mathf.Sin(a0) * (PondRz + 0.3f));
                var p1 = pc + new Vector3(Mathf.Cos(a1) * (PondRx + 0.3f), 0f, Mathf.Sin(a1) * (PondRz + 0.3f));
                var d = p1 - p0;
                AddBoxCollider((p0 + p1) * 0.5f + Vector3.up * 0.4f, new Vector3(0.7f, 0.8f, d.magnitude + 0.2f), Quaternion.LookRotation(d.normalized));
            }
            // a small wooden pier
            var pierStart = new Vector3(PondCenter.x, CurbHeight, PondCenter.y - PondRz - 0.3f);
            b.Get(m.wood, pierStart).AddBox(pierStart + new Vector3(0f, 0.38f, 3f), new Vector3(2.4f, 0.12f, 6.5f), 1f);
            foreach (float x in new[] { -1.1f, 1.1f })
                foreach (float z in new[] { 1f, 3.2f, 5.6f })
                    b.Get(m.wood, pierStart).AddCylinder(pierStart + new Vector3(x, 0f, z), 0.1f, 0.4f, 6, Quaternion.identity, false, false);

            // paths: a loop around the pond and five alleys from the entrances
            float lrx = PondRx + 6f, lrz = PondRz + 6f;
            Path(m.plaza, 4f, Ellipse(PondCenter, lrx, lrz, 40));
            var entrances = new[]
            {
                new[] { new Vector2(x1 + 0.5f, 4f), new Vector2(-40f, 6f) },
                new[] { new Vector2(-20f, z1 + 0.5f), new Vector2(-48f, 52f) },
                new[] { new Vector2(-20f, z0 - 0.5f), new Vector2(-50f, -46f) },
                new[] { new Vector2(-154f, z1 + 0.5f), new Vector2(-128f, 48f) },
                new[] { new Vector2(-154f, z0 - 0.5f), new Vector2(-126f, -42f) }
            };
            foreach (var e in entrances)
                Path(m.plaza, 4f, e[0], e[1], OnEllipse(PondCenter, lrx, lrz, e[1]));
            // spur to the bandstand west of the pond
            var gazebo = new Vector3(-138f, CurbHeight, 8f);
            Path(m.plaza, 3f, OnEllipse(PondCenter, lrx, lrz, new Vector2(gazebo.x, gazebo.z)), new Vector2(gazebo.x + 4.2f, gazebo.z));
            props.Gazebo(gazebo, 3.6f);
            // playground (south-east)
            var play = new Vector3(-62f, CurbHeight, -60f);
            Path(m.plaza, 3f, new Vector2(-38f, -64f), new Vector2(play.x + 8.5f, play.z));
            b.Get(m.sand, play, false).AddDisc(play + Vector3.up * 0.02f, 8.5f, 7f, 24, 2f);
            props.Swing(play + new Vector3(-3f, 0f, 2f), 0f);
            props.Slide(play + new Vector3(3.5f, 0f, -1.5f), 90f);
            props.Bench(play + new Vector3(0f, 0f, -8.6f), 0f);
            props.Bench(play + new Vector3(-6f, 0f, -7.5f), 25f);
            // picnic lawn (north)
            for (int i = 0; i < 4; i++)
                props.PicnicTable(new Vector3(-108f + (i % 2) * 7f, CurbHeight, 60f + (i / 2) * 6f), R(-15f, 15f) + 90f);

            // benches and lamps along the pond loop, flower beds outside it
            for (int i = 0; i < 14; i++)
            {
                float a = (i + 0.5f) / 14f * Mathf.PI * 2f;
                var inner = new Vector3(PondCenter.x + Mathf.Cos(a) * (lrx - 2.8f), CurbHeight, PondCenter.y + Mathf.Sin(a) * (lrz - 2.8f));
                if (i % 2 == 0)
                {
                    float yaw = Mathf.Atan2(PondCenter.x - inner.x, PondCenter.y - inner.z) * Mathf.Rad2Deg + 180f;
                    props.Bench(inner, yaw);
                }
                var outer = new Vector3(PondCenter.x + Mathf.Cos(a) * (lrx + 2.6f), CurbHeight, PondCenter.y + Mathf.Sin(a) * (lrz + 2.6f));
                if (i % 2 == 1) props.StreetLamp(outer, (new Vector3(PondCenter.x, 0f, PondCenter.y) - outer).normalized);
                else if (i % 4 == 0 && DistanceToPaths(outer + (outer - new Vector3(PondCenter.x, CurbHeight, PondCenter.y)).normalized * 3f) > 4f)
                    props.FlowerBed(outer + (outer - new Vector3(PondCenter.x, CurbHeight, PondCenter.y)).normalized * 3.5f, 2.2f);
            }

            // hedges around the park with gaps at the entrances
            float hx = x1 - 1.2f;
            props.Hedge(new Vector3(hx, CurbHeight, z0 + 9f), new Vector3(hx, CurbHeight, 0f));
            props.Hedge(new Vector3(hx, CurbHeight, 9f), new Vector3(hx, CurbHeight, z1 - 9f));
            foreach (float zz in new[] { z0 + 1.2f, z1 - 1.2f })
                props.Hedge(new Vector3(-147f, CurbHeight, zz), new Vector3(-28f, CurbHeight, zz));
            props.Hedge(new Vector3(x0 + 1.2f, CurbHeight, z0 + 9f), new Vector3(x0 + 1.2f, CurbHeight, z1 - 9f));

            // trees: detailed ones near the avenue, lighter ones deeper in the park
            var placed = new List<Vector3>();
            int attempts = 2000;
            while (placed.Count < 130 && attempts-- > 0)
            {
                var p = new Vector3(R(x0 + 4f, x1 - 4f), CurbHeight, R(z0 + 4f, z1 - 4f));
                if (InPond(p, 10f) || DistanceToPaths(p) < 4.5f) continue;
                if ((p - gazebo).sqrMagnitude < 100f || (p - play).sqrMagnitude < 160f) continue;
                if (p.x > -116f && p.x < -96f && p.z > 52f && p.z < 72f) continue; // picnic lawn
                bool close = false;
                foreach (var q in placed) if ((q - p).sqrMagnitude < 36f) { close = true; break; }
                if (close) continue;
                placed.Add(p);
                if (p.x > -45f) props.Tree(p, R(1f, 1.3f), false);
                else if (rng.NextDouble() < 0.2) props.Pine(p, R(0.9f, 1.2f));
                else props.ForestTree(p, R(1f, 1.35f));
            }
            for (int i = 0; i < 6; i++)
            {
                var p = new Vector3(R(x0 + 10f, x1 - 10f), CurbHeight, R(z0 + 10f, z1 - 10f));
                if (!InPond(p, 4f) && DistanceToPaths(p) > 3f) props.Rock(p, R(0.4f, 0.9f));
            }
        }

        // ================================================================== B. plaza and shops (east, middle)

        static void BuildPlazaAndShops()
        {
            float x0 = AvenueSidewalkOuter, x1 = HalfWidth, z0 = CrossStreets[0] + CrossHalfRoad + CrossSidewalk, z1 = -z0;
            Slab(x0, z0, x1, z1, m.sidewalk);
            // light stone paving of the plaza
            for (float x = x0; x < 74f; x += 20f)
                for (float z = -40f; z < 40f; z += 20f)
                    b.Get(m.plaza, new Vector3(x + 10f, 0f, z + 10f), false).AddGroundQuad(x, z, Mathf.Min(74f, x + 20f), Mathf.Min(40f, z + 20f), CurbHeight + 0.004f, 3f);

            var center = new Vector3(44f, CurbHeight, 0f);
            props.Fountain(center, 4.5f);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f + 0.2f;
                var p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 13f;
                props.Tree(p, R(1f, 1.2f));
                var bp = center + new Vector3(Mathf.Cos(a + 0.39f), 0f, Mathf.Sin(a + 0.39f)) * 8.5f;
                props.Bench(bp, Mathf.Atan2(center.x - bp.x, center.z - bp.z) * Mathf.Rad2Deg + 180f);
            }
            for (int i = 0; i < 6; i++)
            {
                float a = (i * 60f + 30f) * Mathf.Deg2Rad;
                var lp = new Vector3(center.x + Mathf.Cos(a) * 19f, CurbHeight, center.z + Mathf.Sin(a) * 19f);
                props.StreetLamp(lp, (center - lp).normalized);
            }
            foreach (var p in new[] { new Vector3(22f, 0f, -14f), new Vector3(22f, 0f, 14f) })
                props.FlowerBed(p + Vector3.up * CurbHeight, 2.6f);

            // the shops, all facing the avenue or the plaza, each with its name in lights
            var face = Vector3.left;
            // shops you walk into: their door is the GPS destination
            AddShop(props.Showroom(new Vector3(31f, CurbHeight, -62f), face, MaterialLibrary.Lit("shop_green", new Color(0.12f, 0.62f, 0.36f), 0.4f)));
            var tops = new List<Color>();
            foreach (var t in ClothesCatalog.Tops) tops.Add(t.color);
            var shoes = new List<Color>();
            foreach (var t in ClothesCatalog.Shoes) shoes.Add(t.color);
            var helmets = new List<Color>();
            foreach (var t in ClothesCatalog.Helmets) helmets.Add(t.color);
            AddShop(props.ClothesShop(new Vector3(28f, CurbHeight, 52f), face, m.houseWalls[1], MaterialLibrary.Lit("shop_pink", new Color(0.85f, 0.22f, 0.45f), 0.4f),
                tops, shoes, helmets));
            AddShop(props.PetShop(new Vector3(28f, CurbHeight, 70f), face, m.houseWalls[2], MaterialLibrary.Lit("shop_blue", new Color(0.12f, 0.5f, 0.82f), 0.4f)));
            props.Shop(new Vector3(85f, CurbHeight, 0f), face, 20f, 14f, 6.2f, "cafe", m.houseWalls[0], MaterialLibrary.Lit("shop_brown", new Color(0.36f, 0.22f, 0.13f), 0.4f));
            Mark("cafe", "Café du Parc", new Vector3(78f, CurbHeight, 0f), face);
            AddShop(props.Atelier(new Vector3(89f, CurbHeight, -28f), face, MaterialLibrary.Lit("shop_orange", new Color(0.9f, 0.45f, 0.1f), 0.4f)));
            AddShop(props.CustomLab(new Vector3(89f, CurbHeight, 28f), face, MaterialLibrary.Lit("shop_violet", new Color(0.55f, 0.18f, 0.85f), 0.45f)));
            // cafe terrace on the plaza
            for (float z = -9f; z <= 9f; z += 4.5f)
                for (float x = 66f; x <= 72f; x += 3.2f)
                    props.CafeTable(new Vector3(x, CurbHeight, z), true);
            ChargingStation(new Vector3(24f, CurbHeight, 30f));

            // greenery between the shops and the car park
            foreach (var lawn in new[] { new Rect(78f, 42f, 24f, 22f), new Rect(100f, -40f, 6f, 80f), new Rect(44f, 44f, 54f, 34f), new Rect(48f, -78f, 50f, 34f) })
            {
                var c = new Vector3(lawn.center.x, CurbHeight, lawn.center.y);
                b.Get(m.meadow, c, false).AddGroundQuad(lawn.xMin, lawn.yMin, lawn.xMax, lawn.yMax, CurbHeight + 0.01f, 3f);
                int trees = Mathf.RoundToInt(lawn.width * lawn.height / 160f);
                for (int i = 0; i < trees; i++)
                    props.ForestTree(new Vector3(R(lawn.xMin + 3f, lawn.xMax - 3f), CurbHeight, R(lawn.yMin + 3f, lawn.yMax - 3f)), R(0.9f, 1.2f));
            }
            // green belt behind the shops (no cars in this world: players are the traffic)
            GreenBelt(new Rect(110f, -72f, 44f, 144f));
        }

        static void ChargingStation(Vector3 c)
        {
            var canopyH = 3.4f;
            var metal = b.Get(m.darkMetal, c);
            foreach (float x in new[] { -3.6f, 3.6f })
                metal.AddBox(c + new Vector3(x, canopyH * 0.5f, 0f), new Vector3(0.2f, canopyH, 0.2f), 1f);
            b.Get(m.whitePaint, c).AddBox(c + Vector3.up * (canopyH + 0.15f), new Vector3(8.6f, 0.3f, 4f), 1f);
            var sign = m.Sign("recharge");
            var face = Vector3.left;
            var rot = Quaternion.LookRotation(face, Vector3.up);
            b.Get(sign, c, false).AddBox(c + Vector3.up * (canopyH + 0.75f) + face * 1.9f, new Vector3(3.6f, 0.9f, 0.02f), rot, new Vector2(3.6f, 0.9f), BoxFaces.PosZ);
            b.Get(m.darkMetal, c).AddBox(c + Vector3.up * (canopyH + 0.75f) + face * 1.95f, new Vector3(3.8f, 1.05f, 0.05f), rot, Vector2.one);
            for (int i = 0; i < 3; i++)
                props.ChargingPost(c + new Vector3(0.8f, 0f, -2.5f + i * 2.5f), -90f);
            AddBoxCollider(c + Vector3.up * (canopyH + 0.15f), new Vector3(8.6f, 0.3f, 4f), Quaternion.identity);
            Mark("recharge", "Recharge +", c, face);
        }

        static void GreenBelt(Rect r)
        {
            var c = new Vector3(r.center.x, CurbHeight, r.center.y);
            for (float z = r.yMin; z < r.yMax; z += 40f)
                b.Get(m.meadow, new Vector3(r.center.x, 0f, z + 20f), false)
                    .AddGroundQuad(r.xMin, z, r.xMax, Mathf.Min(r.yMax, z + 40f), CurbHeight + 0.006f, 3f);
            Scatter(r.xMin + 3f, r.yMin + 3f, r.xMax - 3f, r.yMax - 3f, 26, 0.3f, 0f, null, true, 7f);
            for (float z = r.yMin + 10f; z < r.yMax - 10f; z += 18f)
                props.FlowerBed(new Vector3(r.xMin + 2.2f, CurbHeight, z), 1.2f);
        }

        // ================================================================== C. residential street (east, north)

        static void BuildResidential()
        {
            float x0 = AvenueSidewalkOuter, x1 = HalfWidth, z0 = CrossStreets[1] + CrossHalfRoad + CrossSidewalk, z1 = HalfLength;
            Slab(x0, z0, x1, z1, m.meadow);
            Mark("residential", "Rue des Lilas", new Vector3(20f, CurbHeight, 150f), Vector3.left);
            // the lane (asphalt) with pavements, open on the avenue
            const float laneZ = 150f;
            for (float x = x0; x < x1 - 4f; x += 40f)
            {
                float e = Mathf.Min(x1 - 4f, x + 40f);
                var c = new Vector3((x + e) * 0.5f, 0f, laneZ);
                b.Get(m.asphalt, c, false).AddGroundQuad(x, laneZ - 3f, e, laneZ + 3f, CurbHeight + 0.006f, 6f);
                b.Get(m.sidewalk, c, false).AddGroundQuad(x, laneZ + 3f, e, laneZ + 5f, CurbHeight + 0.008f, 2f);
                b.Get(m.sidewalk, c, false).AddGroundQuad(x, laneZ - 5f, e, laneZ - 3f, CurbHeight + 0.008f, 2f);
            }
            for (float x = x0 + 10f; x < x1 - 8f; x += 7f)
                b.Get(m.markingWhite, new Vector3(x, 0f, laneZ), false).AddGroundQuad(x, laneZ - 0.06f, x + 3f, laneZ + 0.06f, CurbHeight + 0.012f, 1f);
            Fence(new Vector3(x1 - 4f, CurbHeight, laneZ - 5f), new Vector3(x1 - 4f, CurbHeight, laneZ + 5f));

            for (float x = 30f; x < x1 - 8f; x += 17f)
            {
                float w = R(9.5f, 11.5f), d = R(8.5f, 9.5f);
                int floors = rng.NextDouble() < 0.6 ? 2 : 1;
                props.House(new Vector3(x, CurbHeight, laneZ + 5f + 6f + d * 0.5f), Vector3.back, w, d, floors, true);
                Address(new Vector3(x, CurbHeight, laneZ + 5f + 6f), Vector3.back, "rue des Lilas");
                w = R(9.5f, 11.5f); d = R(8.5f, 9.5f);
                floors = rng.NextDouble() < 0.6 ? 2 : 1;
                float hx = x + R(-1f, 1f);
                props.House(new Vector3(hx, CurbHeight, laneZ - 5f - 6f - d * 0.5f), Vector3.forward, w, d, floors, true);
                Address(new Vector3(hx, CurbHeight, laneZ - 5f - 6f), Vector3.forward, "rue des Lilas");
                props.StreetLamp(new Vector3(x + 8.5f, CurbHeight, laneZ + 4.6f), Vector3.back);
            }
            // back gardens: trees towards the cross street and the forest edge
            Scatter(x0 + 4f, z0 + 2f, x1 - 4f, laneZ - 28f, 28, 0.2f, 0f, null);
            Scatter(x0 + 4f, laneZ + 28f, x1 - 4f, z1 - 2f, 34, 0.35f, 0f, null);
            // two small apartment buildings on the avenue
            Building(new Lot { x0 = x0 + 1f, x1 = x0 + 17f, z0 = z0 + 2f, z1 = z0 + 22f, front = Vector3.left }, 3, 2, false);
            Building(new Lot { x0 = x0 + 1f, x1 = x0 + 17f, z0 = z1 - 22f, z1 = z1 - 2f, front = Vector3.left }, 3, 5, false);
        }

        // ================================================================== D. north woods (west, north)

        static void BuildWoods()
        {
            pathSegments.Clear();
            float x0 = -HalfWidth, x1 = -AvenueSidewalkOuter, z0 = CrossStreets[1] + CrossHalfRoad + CrossSidewalk, z1 = HalfLength;
            Slab(x0, z0, x1, z1, m.forestFloor);
            Mark("woods", "Bois du Nord", new Vector3(-20f, CurbHeight, 150f), Vector3.right);
            var loopC = new Vector2(-88f, 155f);
            var loop = Ellipse(loopC, 46f, 36f, 28);
            Path(m.dirt, 3.2f, loop);
            Path(m.dirt, 3.2f, new Vector2(x1 + 0.5f, 150f), new Vector2(-30f, 151f), OnEllipse(loopC, 46f, 36f, new Vector2(-30f, 151f)));
            Path(m.dirt, 3.2f, new Vector2(-70f, z0 - 0.5f), new Vector2(-72f, 108f), OnEllipse(loopC, 46f, 36f, new Vector2(-72f, 108f)));
            // clearing with picnic tables in the middle of the loop
            var clearing = new Vector3(loopC.x, CurbHeight, loopC.y);
            b.Get(m.meadow, clearing, false).AddDisc(clearing + Vector3.up * 0.01f, 14f, 11f, 28, 3f);
            props.PicnicTable(clearing + new Vector3(-3f, 0f, 2f), 20f);
            props.PicnicTable(clearing + new Vector3(4f, 0f, -2f), -15f);
            props.Log(clearing + new Vector3(-6f, 0f, -6f), 30f, 3.2f);
            props.Log(clearing + new Vector3(7f, 0f, 6f), -40f, 2.6f);
            // fence along the avenue with the trail opening
            Fence(new Vector3(x1 - 1f, CurbHeight, z0 + 2f), new Vector3(x1 - 1f, CurbHeight, 146f));
            Fence(new Vector3(x1 - 1f, CurbHeight, 154f), new Vector3(x1 - 1f, CurbHeight, z1 - 2f));
            Scatter(x0 + 3f, z0 + 3f, x1 - 4f, z1 - 3f, 260, 0.55f, 3.5f,
                p => ((p.x - clearing.x) / 15f) * ((p.x - clearing.x) / 15f) + ((p.z - clearing.z) / 12f) * ((p.z - clearing.z) / 12f) < 1f,
                true, 4.2f);
            for (int i = 0; i < 22; i++)
            {
                var p = new Vector3(R(x0 + 6f, x1 - 6f), CurbHeight, R(z0 + 6f, z1 - 6f));
                if (DistanceToPaths(p) > 3f) props.Rock(p, R(0.4f, 1.2f));
            }
            for (int i = 0; i < 8; i++)
            {
                var p = new Vector3(R(x0 + 8f, x1 - 8f), CurbHeight, R(z0 + 8f, z1 - 8f));
                if (DistanceToPaths(p) > 4f) props.Log(p, R(0f, 180f), R(2f, 3.5f));
            }
        }

        // ================================================================== E. modern quarter (east, south)

        static void BuildModernQuarter()
        {
            float x0 = AvenueSidewalkOuter, x1 = HalfWidth, z0 = -HalfLength, z1 = CrossStreets[0] - CrossHalfRoad - CrossSidewalk;
            Slab(x0, z0, x1, z1, m.sidewalk);
            Tower(new Vector3(48f, CurbHeight, -175f), 26f, 24f, 92f, m.towers[0]);
            Tower(new Vector3(48f, CurbHeight, -128f), 22f, 22f, 64f, m.towers[1]);
            // office lawns with trees and benches
            foreach (var lawn in new[] { new Rect(18f, -160f, 14f, 28f), new Rect(66f, -200f, 26f, 90f), new Rect(18f, -208f, 14f, 22f) })
            {
                var c = new Vector3(lawn.center.x, CurbHeight, lawn.center.y);
                b.Get(m.meadow, c, false).AddGroundQuad(lawn.xMin, lawn.yMin, lawn.xMax, lawn.yMax, CurbHeight + 0.01f, 3f);
                int trees = Mathf.Max(2, Mathf.RoundToInt(lawn.width * lawn.height / 120f));
                for (int i = 0; i < trees; i++)
                    props.Tree(new Vector3(R(lawn.xMin + 2.5f, lawn.xMax - 2.5f), CurbHeight, R(lawn.yMin + 2.5f, lawn.yMax - 2.5f)), R(0.9f, 1.1f), false);
            }
            for (int i = 0; i < 5; i++) props.Bench(new Vector3(68f, CurbHeight, -190f + i * 18f), 90f);
            // delivery depot with its yard (missions will start here)
            var depot = new Vector3(130f, CurbHeight, -190f);
            AddShop(props.Depot(depot, Vector3.forward, MaterialLibrary.Lit("shop_steel", new Color(0.25f, 0.32f, 0.4f), 0.5f, 0.3f), m.Picture("depot_board")));
            var yard = new Rect(108f, -172f, 48f, 66f);
            for (float z = yard.yMin; z < yard.yMax; z += 33f)
                b.Get(m.asphalt, new Vector3(yard.center.x, 0f, z + 16f), false).AddGroundQuad(yard.xMin, z, yard.xMax, Mathf.Min(yard.yMax, z + 33f), CurbHeight + 0.006f, 6f);
            for (int i = 0; i < 4; i++)
                b.Get(m.markingYellow, new Vector3(114f + i * 10f, 0f, -168f), false)
                    .AddGroundQuad(112f + i * 10f, -172f, 112.2f + i * 10f, -160f, CurbHeight + 0.01f, 1f);
            for (int i = 0; i < 4; i++) props.Bollard(new Vector3(110f + i * 1.6f, CurbHeight, -104f));
        }

        // ================================================================== F. sports ground (west, south)

        static void BuildSports()
        {
            float x0 = -HalfWidth, x1 = -AvenueSidewalkOuter, z0 = -HalfLength, z1 = CrossStreets[0] - CrossHalfRoad - CrossSidewalk;
            Slab(x0, z0, x1, z1, m.meadow);
            var pitch = new Vector3(-100f, CurbHeight, -155f);
            const float hw = 22f, hl = 34f;
            Mark("stadium", "Terrain de sport", pitch, Vector3.right);
            b.Get(m.grass, pitch, false).AddGroundQuad(pitch.x - hw - 3f, pitch.z - hl - 3f, pitch.x + hw + 3f, pitch.z + hl + 3f, CurbHeight + 0.008f, 4f);
            Line(pitch.x - hw, pitch.z - hl, pitch.x + hw, pitch.z - hl);
            Line(pitch.x - hw, pitch.z + hl, pitch.x + hw, pitch.z + hl);
            Line(pitch.x - hw, pitch.z - hl, pitch.x - hw, pitch.z + hl);
            Line(pitch.x + hw, pitch.z - hl, pitch.x + hw, pitch.z + hl);
            Line(pitch.x - hw, pitch.z, pitch.x + hw, pitch.z);
            for (int i = 0; i < 36; i++)
            {
                float a0 = i / 36f * Mathf.PI * 2f, a1 = (i + 1) / 36f * Mathf.PI * 2f;
                var p0 = pitch + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * 6f;
                var p1 = pitch + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * 6f;
                var d = p1 - p0;
                b.Get(m.markingWhite, pitch, false).AddBox((p0 + p1) * 0.5f + Vector3.up * 0.015f, new Vector3(0.12f, 0.004f, d.magnitude), Quaternion.LookRotation(d.normalized), Vector2.one, BoxFaces.PosY);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                Line(pitch.x - 9f, pitch.z + s * (hl - 9f), pitch.x + 9f, pitch.z + s * (hl - 9f));
                Line(pitch.x - 9f, pitch.z + s * hl, pitch.x - 9f, pitch.z + s * (hl - 9f));
                Line(pitch.x + 9f, pitch.z + s * hl, pitch.x + 9f, pitch.z + s * (hl - 9f));
                props.FootballGoal(pitch + new Vector3(0f, 0f, s * hl), new Vector3(0f, 0f, -s));
            }
            // small stand along the pitch
            var stand = pitch + new Vector3(-hw - 7f, 0f, 0f);
            for (int i = 0; i < 4; i++)
                b.Get(m.concrete, stand).AddBox(stand + new Vector3(-i * 0.9f, 0.25f + i * 0.45f, 0f), new Vector3(0.9f, 0.5f + i * 0.9f, 30f), 1f);
            AddBoxCollider(stand + new Vector3(-1.35f, 1f, 0f), new Vector3(3.6f, 2f, 30f), Quaternion.identity);
            b.Get(m.awningNavy, stand).AddBox(stand + new Vector3(-1.4f, 4.2f, 0f), new Vector3(4.4f, 0.15f, 31f), 1f);
            foreach (float z in new[] { -14f, 0f, 14f })
                b.Get(m.darkMetal, stand).AddBox(stand + new Vector3(-3.4f, 2.1f, z), new Vector3(0.15f, 4.2f, 0.15f), 1f);
            // hedge around the pitch with openings
            props.Hedge(new Vector3(pitch.x + hw + 5f, CurbHeight, pitch.z - hl - 4f), new Vector3(pitch.x + hw + 5f, CurbHeight, pitch.z - 4f));
            props.Hedge(new Vector3(pitch.x + hw + 5f, CurbHeight, pitch.z + 4f), new Vector3(pitch.x + hw + 5f, CurbHeight, pitch.z + hl + 4f));
            // houses on the avenue side, facing it
            for (float z = z1 - 12f; z > z0 + 8f; z -= 18f)
            {
                props.House(new Vector3(x1 - 2f - 6f - 4.5f, CurbHeight, z), Vector3.right, R(9.5f, 11f), 9f, rng.NextDouble() < 0.5 ? 2 : 1, true);
                Address(new Vector3(x1 - 2f - 6f, CurbHeight, z), Vector3.right, "allée du Stade");
            }
            Scatter(x0 + 4f, z0 + 4f, x0 + 30f, z1 - 4f, 30, 0.5f, 0f, null);
            Scatter(x0 + 30f, z1 - 18f, x1 - 30f, z1 - 4f, 14, 0.2f, 0f, null);
            Scatter(x0 + 30f, z0 + 4f, x1 - 30f, z0 + 14f, 14, 0.4f, 0f, null);
        }

        // ================================================================== buildings

        struct Lot { public float x0, x1, z0, z1; public Vector3 front; }

        static Material RandomAwning()
        {
            switch (rng.Next(4))
            {
                case 0: return m.awningRed;
                case 1: return m.awningGreen;
                case 2: return m.awningNavy;
                default: return m.awningOrange;
            }
        }

        /// <summary>Mid-rise building with shops on the ground floor facing 'front'.</summary>
        static void Building(Lot lot, int floors, int style, bool shops)
        {
            float w = lot.x1 - lot.x0, d = lot.z1 - lot.z0;
            var c = new Vector3((lot.x0 + lot.x1) * 0.5f, CurbHeight, (lot.z0 + lot.z1) * 0.5f);
            float upperH = floors * FloorHeight;
            float totalH = GroundFloor + upperH;
            var fac = m.facades[style % m.facades.Length];
            var footprint = new Vector3(w, 0f, d);

            // ground floor podium (stone), upper floors (facade texture), cornice and roof
            b.Get(m.concrete, c).AddBox(c + Vector3.up * (GroundFloor * 0.5f), new Vector3(w, GroundFloor, d), Quaternion.identity, new Vector2(2f, 2f), BoxFaces.Sides);
            b.Get(fac, c).AddBox(c + Vector3.up * (GroundFloor + upperH * 0.5f), new Vector3(w - 0.3f, upperH, d - 0.3f),
                Quaternion.identity, new Vector2(Bay, FloorHeight), BoxFaces.Sides);
            b.Get(m.concrete, c).AddBox(c + Vector3.up * (GroundFloor - 0.15f), new Vector3(w + 0.1f, 0.3f, d + 0.1f), 2f, BoxFaces.Sides | BoxFaces.NegY);
            b.Get(m.concrete, c).AddBox(c + Vector3.up * (totalH + 0.25f), new Vector3(w + 0.2f, 0.5f, d + 0.2f), 2f, BoxFaces.Sides | BoxFaces.NegY);
            b.Get(m.roof, c).AddBox(c + Vector3.up * (totalH + 0.5f), new Vector3(w + 0.2f, 0.02f, d + 0.2f), 4f, BoxFaces.PosY);
            // roof equipment
            for (int i = 0; i < RI(1, 4); i++)
            {
                Vector3 p = c + new Vector3(R(-w * 0.3f, w * 0.3f), totalH + 0.5f, R(-d * 0.3f, d * 0.3f));
                b.Get(m.metal, p).AddBox(p + Vector3.up * 0.5f, new Vector3(R(1.2f, 2.5f), 1f, R(1.2f, 2f)), 1f, BoxFaces.AllButBottom);
            }
            if (rng.NextDouble() < 0.3)
            {
                Vector3 p = c + new Vector3(R(-w * 0.25f, w * 0.25f), totalH + 0.5f, R(-d * 0.25f, d * 0.25f));
                b.Get(m.wood, p).AddCylinder(p + Vector3.up * 1.2f, 1.1f, 2.2f, 12, Quaternion.identity);
                foreach (var o in new[] { new Vector3(-0.7f, 0, -0.7f), new Vector3(0.7f, 0, 0.7f), new Vector3(-0.7f, 0, 0.7f), new Vector3(0.7f, 0, -0.7f) })
                    b.Get(m.darkMetal, p).AddBox(p + o + Vector3.up * 0.6f, new Vector3(0.1f, 1.2f, 0.1f), 1f);
            }
            AddCollider(c + Vector3.up * (totalH * 0.5f), new Vector3(w, totalH, d));
            {
                Vector3 fn = lot.front.normalized;
                Vector3 door = c + new Vector3(fn.x * w * 0.5f, 0f, fn.z * d * 0.5f);
                Address(door, fn, Mathf.Abs(fn.x) > 0.5f ? (fn.x > 0f ? "boulevard Est" : "boulevard Ouest") : (fn.z > 0f ? "rue du Nord" : "rue du Sud"));
            }

            if (!shops) return;
            // shopfronts on the front face
            Vector3 n = lot.front.normalized;
            Vector3 along = Vector3.Cross(Vector3.up, n); // left-to-right when looking at the facade
            float faceLen = Mathf.Abs(n.x) > 0.5f ? d : w;
            float faceOffset = Mathf.Abs(n.x) > 0.5f ? w * 0.5f : d * 0.5f;
            Vector3 faceCenter = c + n * faceOffset;
            int shopsCount = Mathf.Clamp(Mathf.RoundToInt(faceLen / 7f), 1, 4);
            float shopW = faceLen / shopsCount;
            var rot = Quaternion.LookRotation(n, Vector3.up);
            var band = m.signBands[rng.Next(m.signBands.Length)];
            for (int i = 0; i < shopsCount; i++)
            {
                float t = (i + 0.5f) * shopW - faceLen * 0.5f;
                Vector3 sc = faceCenter + along * t;
                var shop = m.shopfronts[rng.Next(m.shopfronts.Length)];
                b.Get(shop, sc).AddBox(sc + n * 0.03f + Vector3.up * 1.75f, new Vector3(shopW - 0.9f, 3.1f, 0.04f), rot,
                    new Vector2(shopW - 0.9f, 3.1f), BoxFaces.PosZ);
                // pilasters between shops
                b.Get(m.shopFrame, sc).AddBox(sc + along * (shopW * 0.5f) + n * 0.05f + Vector3.up * 1.9f, new Vector3(0.35f, 3.8f, 0.1f), rot, Vector2.one);
                // sign band
                b.Get(band, sc).AddBox(sc + n * 0.12f + Vector3.up * 3.75f, new Vector3(shopW - 0.6f, 0.65f, 0.22f), rot, Vector2.one);
                // awning on some shops
                if (rng.NextDouble() < 0.55)
                {
                    var awn = RandomAwning();
                    Quaternion tilt = rot * Quaternion.Euler(18f, 0f, 0f);
                    b.Get(awn, sc).AddBox(sc + n * 0.8f + Vector3.up * 3.15f, new Vector3(shopW - 1.0f, 0.06f, 1.6f), tilt, Vector2.one);
                    b.Get(awn, sc).AddBox(sc + n * 1.56f + Vector3.up * 2.82f, new Vector3(shopW - 1.0f, 0.3f, 0.04f), rot, Vector2.one);
                }
            }
            // balconies on residential styles
            if (style % 3 == 2 || style == 4)
            {
                for (int f = 1; f < floors; f += 1)
                {
                    float yb = GroundFloor + f * FloorHeight + 0.05f;
                    int bays = Mathf.FloorToInt((faceLen - 1f) / Bay);
                    for (int k = 0; k < bays; k += 2)
                    {
                        float t = -faceLen * 0.5f + 0.5f + (k + 0.5f) * Bay;
                        Vector3 p = faceCenter + along * t + n * 0.45f + Vector3.up * yb;
                        b.Get(m.concrete, p).AddBox(p, new Vector3(Bay * 0.9f, 0.12f, 0.9f), rot, Vector2.one);
                        b.Get(m.glassDark, p).AddBox(p + n * 0.43f + Vector3.up * 0.5f, new Vector3(Bay * 0.9f, 0.9f, 0.03f), rot, Vector2.one);
                        b.Get(m.darkMetal, p).AddBox(p + n * 0.43f + Vector3.up * 0.98f, new Vector3(Bay * 0.92f, 0.05f, 0.06f), rot, Vector2.one);
                    }
                }
            }
            // a billboard on tall corner buildings
            if (floors >= 7 && rng.NextDouble() < 0.35)
                props.Billboard(faceCenter + n * 0.2f + Vector3.up * (GroundFloor + upperH * 0.65f), n, Mathf.Min(10f, faceLen * 0.6f), 5f);
        }

        static void Tower(Vector3 baseCenter, float w, float d, float h, Material glass)
        {
            var c = baseCenter;
            // glass lobby
            b.Get(m.glassDark, c).AddBox(c + Vector3.up * 3f, new Vector3(w - 2f, 6f, d - 2f), 1f, BoxFaces.Sides);
            b.Get(m.concrete, c).AddBox(c + Vector3.up * 6.2f, new Vector3(w + 1f, 0.4f, d + 1f), 2f, BoxFaces.All);
            // shaft with setback crown
            float shaftH = h * 0.82f;
            b.Get(glass, c).AddBox(c + Vector3.up * (6.4f + shaftH * 0.5f), new Vector3(w, shaftH, d), Quaternion.identity, new Vector2(3f, 3.6f), BoxFaces.Sides);
            float crownH = h - shaftH - 6.4f;
            b.Get(glass, c).AddBox(c + Vector3.up * (6.4f + shaftH + crownH * 0.5f), new Vector3(w * 0.75f, crownH, d * 0.75f), Quaternion.identity, new Vector2(3f, 3.6f), BoxFaces.Sides);
            b.Get(m.roof, c).AddBox(c + Vector3.up * (6.4f + shaftH), new Vector3(w, 0.05f, d), 4f, BoxFaces.PosY);
            b.Get(m.roof, c).AddBox(c + Vector3.up * h, new Vector3(w * 0.75f, 0.05f, d * 0.75f), 4f, BoxFaces.PosY);
            // vertical fins
            for (int i = 0; i <= 4; i++)
            {
                float t = -w * 0.5f + w * i / 4f;
                b.Get(m.metal, c).AddBox(c + new Vector3(t, 6.4f + shaftH * 0.5f, -d * 0.5f - 0.15f), new Vector3(0.25f, shaftH, 0.3f), 1f, BoxFaces.Sides);
                b.Get(m.metal, c).AddBox(c + new Vector3(t, 6.4f + shaftH * 0.5f, d * 0.5f + 0.15f), new Vector3(0.25f, shaftH, 0.3f), 1f, BoxFaces.Sides);
            }
            // antenna
            b.Get(m.metal, c).AddCylinder(c + Vector3.up * h, 0.25f, 14f, 6, Quaternion.identity, true, false);
            AddCollider(c + Vector3.up * (h * 0.5f), new Vector3(w, h, d));
        }

        static void Line(float ax, float az, float ex, float ez)
        {
            var c = new Vector3((ax + ex) * 0.5f, 0f, (az + ez) * 0.5f);
            b.Get(m.markingWhite, c, false).AddGroundQuad(Mathf.Min(ax, ex) - 0.06f, Mathf.Min(az, ez) - 0.06f, Mathf.Max(ax, ex) + 0.06f, Mathf.Max(az, ez) + 0.06f, CurbHeight + 0.014f, 1f);
        }

        // ================================================================== edges & horizon

        static void BuildEdges()
        {
            // the avenue continues through the forest to the boulevard
            foreach (float sz in new[] { -1f, 1f })
            {
                float a = sz * HalfLength, e = sz * RingZ;
                for (int k = 0; k < 2; k++)
                {
                    float z0 = Mathf.Lerp(a, e, k * 0.5f), z1 = Mathf.Lerp(a, e, (k + 1) * 0.5f);
                    b.Get(m.asphalt, new Vector3(0f, 0f, (z0 + z1) * 0.5f), false)
                        .AddGroundQuad(-AvenueHalfRoad - BikeLaneWidth, Mathf.Min(z0, z1), AvenueHalfRoad + BikeLaneWidth, Mathf.Max(z0, z1), 0.012f, 6f);
                }
                // centre line on the link
                for (float z = HalfLength + 4f; z < RingZ - RingHalfRoad - 2f; z += 9f)
                    Strip(m.markingWhite, -0.08f, sz > 0 ? z : -z - 3f, 0.08f, sz > 0 ? z + 3f : -z, 0.02f);
                props.RoadSign(new Vector3(AvenueHalfRoad + BikeLaneWidth + 1.2f, 0f, sz * (RingZ - RingHalfRoad - 5f)), sz > 0 ? Vector3.back : Vector3.forward, "yield");
            }
            // the cross streets too
            foreach (float zc in CrossStreets)
                foreach (float sx in new[] { -1f, 1f })
                {
                    float xa = sx * HalfWidth, xb = sx * RingX;
                    b.Get(m.asphalt, new Vector3((xa + xb) * 0.5f, 0f, zc), false)
                        .AddGroundQuad(Mathf.Min(xa, xb), zc - CrossHalfRoad, Mathf.Max(xa, xb), zc + CrossHalfRoad, 0.012f, 6f);
                    props.RoadSign(new Vector3(sx * (RingX - RingHalfRoad - 5f), 0f, zc + sx * (CrossHalfRoad + 1.2f)), sx > 0 ? Vector3.left : Vector3.right, "yield");
                }

            // forest floor all around, from the districts to the limits of the map
            var floor = m.forestFloor;
            foreach (float sx in new[] { -1f, 1f })
            {
                float xa = sx > 0 ? HalfWidth : -LimitX, xb = sx > 0 ? LimitX : -HalfWidth;
                for (float z = -LimitZ; z < LimitZ; z += 40f)
                    b.Get(floor, new Vector3((xa + xb) * 0.5f, 0f, z + 20f), false).AddGroundQuad(xa, z, xb, Mathf.Min(LimitZ, z + 40f), 0.005f, 3f);
            }
            foreach (float sz in new[] { -1f, 1f })
            {
                float za = sz > 0 ? HalfLength : -LimitZ, zb = sz > 0 ? LimitZ : -HalfLength;
                for (float x = -HalfWidth; x < HalfWidth; x += 40f)
                    b.Get(floor, new Vector3(x + 20f, 0f, (za + zb) * 0.5f), false).AddGroundQuad(x, za, x + 40f, zb, 0.004f, 3f);
            }
            // trees between the districts and the boulevard, and a thick forest beyond it
            Belt(HalfWidth + 2f, -RingZ + 8f, RingX - RingHalfRoad - 5f, RingZ - 8f, 70);
            Belt(-RingX + RingHalfRoad + 5f, -RingZ + 8f, -HalfWidth - 2f, RingZ - 8f, 70);
            Belt(-RingX + 8f, HalfLength + 2f, RingX - 8f, RingZ - RingHalfRoad - 5f, 50);
            Belt(-RingX + 8f, -RingZ + RingHalfRoad + 5f, RingX - 8f, -HalfLength - 2f, 50);
            Belt(RingX + RingHalfRoad + 6f, -LimitZ, LimitX - 2f, LimitZ, 150);
            Belt(-LimitX + 2f, -LimitZ, -RingX - RingHalfRoad - 6f, LimitZ, 150);
            Belt(-RingX, RingZ + RingHalfRoad + 6f, RingX, LimitZ - 2f, 110);
            Belt(-RingX, -LimitZ + 2f, RingX, -RingZ - RingHalfRoad - 6f, 110);

            // invisible safety walls
            AddCollider(new Vector3(0f, 20f, LimitZ), new Vector3(LimitX * 2f + 20f, 60f, 2f));
            AddCollider(new Vector3(0f, 20f, -LimitZ), new Vector3(LimitX * 2f + 20f, 60f, 2f));
            AddCollider(new Vector3(LimitX, 20f, 0f), new Vector3(2f, 60f, LimitZ * 2f + 20f));
            AddCollider(new Vector3(-LimitX, 20f, 0f), new Vector3(2f, 60f, LimitZ * 2f + 20f));
        }

        // ================================================================== grand boulevard

        /// <summary>
        /// Points along the boulevard's centre line (a rectangle with rounded corners), with the
        /// outward direction at each point. Closed: the last point repeats the first.
        /// </summary>
        public static List<KeyValuePair<Vector3, Vector3>> RingSamples(float step = 6f)
        {
            var list = new List<KeyValuePair<Vector3, Vector3>>();
            float ax = RingX - RingCorner, az = RingZ - RingCorner;
            // corners counter-clockwise from the north-east, each followed by the next straight
            var corners = new[] { new Vector2(ax, az), new Vector2(-ax, az), new Vector2(-ax, -az), new Vector2(ax, -az) };
            for (int c = 0; c < 4; c++)
            {
                float a0 = c * 90f;
                int arcSteps = Mathf.CeilToInt(RingCorner * Mathf.PI * 0.5f / (step * 0.6f));
                for (int i = 0; i < arcSteps; i++)
                {
                    float a = (a0 + 90f * i / arcSteps) * Mathf.Deg2Rad;
                    var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    list.Add(new KeyValuePair<Vector3, Vector3>(new Vector3(corners[c].x, 0f, corners[c].y) + n * RingCorner, n));
                }
                // straight to the next corner
                float aEnd = (a0 + 90f) * Mathf.Deg2Rad;
                var ne = new Vector3(Mathf.Cos(aEnd), 0f, Mathf.Sin(aEnd));
                var from = new Vector3(corners[c].x, 0f, corners[c].y) + ne * RingCorner;
                var nextC = corners[(c + 1) % 4];
                var to = new Vector3(nextC.x, 0f, nextC.y) + ne * RingCorner;
                int straight = Mathf.CeilToInt(Vector3.Distance(from, to) / step);
                for (int i = 0; i < straight; i++)
                    list.Add(new KeyValuePair<Vector3, Vector3>(Vector3.Lerp(from, to, i / (float)straight), ne));
            }
            list.Add(list[0]);
            return list;
        }

        /// <summary>A strip along the boulevard at a lateral offset (+ outwards), in pieces for culling.</summary>
        static void RingStrip(List<KeyValuePair<Vector3, Vector3>> samples, Material mat, float offset, float width, float y, float uvScale, bool dashed = false)
        {
            if (dashed)
            {
                // dashes 3 m long every 10 m
                float run = 0f;
                for (int i = 1; i < samples.Count; i++)
                {
                    var p0 = samples[i - 1].Key + samples[i - 1].Value * offset;
                    var p1 = samples[i].Key + samples[i].Value * offset;
                    float d = Vector3.Distance(p0, p1);
                    for (float t = 0f; t < d; t += 1f)
                    {
                        if ((run + t) % 10f < 1f)
                        {
                            var a = Vector3.Lerp(p0, p1, t / d) + Vector3.up * y;
                            var dir = (p1 - p0).normalized;
                            b.Get(mat, a, false).AddRibbon(new[] { a, a + dir * 3f }, width, uvScale);
                        }
                    }
                    run += d;
                }
                return;
            }
            const int per = 14;
            for (int s0 = 0; s0 < samples.Count - 1; s0 += per)
            {
                var pts = new List<Vector3>();
                for (int i = s0; i <= Mathf.Min(samples.Count - 1, s0 + per); i++)
                    pts.Add(samples[i].Key + samples[i].Value * offset + Vector3.up * y);
                b.Get(mat, pts[pts.Count / 2], false).AddRibbon(pts, width, uvScale);
            }
        }

        static void BuildRing()
        {
            var ring = RingSamples();
            float h = RingHalfRoad;
            // carriageway, edge and centre lines, a cycle lane on each side, grass verges, footpaths
            RingStrip(ring, m.asphalt, 0f, h * 2f, 0.012f, 6f);
            RingStrip(ring, m.markingWhite, -h + 0.35f, 0.15f, 0.02f, 1f);
            RingStrip(ring, m.markingWhite, h - 0.35f, 0.15f, 0.02f, 1f);
            RingStrip(ring, m.markingWhite, 0f, 0.14f, 0.021f, 1f, true);
            RingStrip(ring, m.bikeLane, h + 1f, 2f, 0.013f, 2f);
            RingStrip(ring, m.bikeLane, -h - 1f, 2f, 0.013f, 2f);
            RingStrip(ring, m.grass, h + 3.5f, 3f, 0.011f, 3f);
            RingStrip(ring, m.grass, -h - 3.5f, 3f, 0.011f, 3f);
            RingStrip(ring, m.sidewalk, h + 6.5f, 3f, 0.012f, 2f);
            RingStrip(ring, m.sidewalk, -h - 6.5f, 3f, 0.012f, 2f);

            // lamps on the outer verge, trees on the inner one, signs at the start of each straight
            float run = 0f, nextLamp = 0f, nextTree = 12f;
            for (int i = 1; i < ring.Count; i++)
            {
                var p0 = ring[i - 1].Key;
                var p1 = ring[i].Key;
                run += Vector3.Distance(p0, p1);
                var n = ring[i].Value;
                if (run >= nextLamp)
                {
                    nextLamp += 34f;
                    if (!NearRingJoin(p1, 14f)) props.StreetLamp(p1 + n * (h + 3.6f) + Vector3.up * 0.011f, -n);
                }
                if (run >= nextTree)
                {
                    nextTree += 17f;
                    if (!NearRingJoin(p1, 12f)) props.Tree(p1 - n * (h + 3.6f), R(0.95f, 1.25f), false);
                }
            }
            landmarks.Add(new Landmark { id = "boulevard", name = "Grand Boulevard", position = new Vector3(RingX, 0f, 0f), front = Vector3.left });
        }

        /// <summary>True near the places where the avenue or a cross street joins the boulevard.</summary>
        static bool NearRingJoin(Vector3 p, float margin)
        {
            if (Mathf.Abs(p.x) < AvenueHalfRoad + BikeLaneWidth + margin && Mathf.Abs(Mathf.Abs(p.z) - RingZ) < RingHalfRoad + margin) return true;
            foreach (float zc in CrossStreets)
                if (Mathf.Abs(p.z - zc) < CrossHalfRoad + margin && Mathf.Abs(Mathf.Abs(p.x) - RingX) < RingHalfRoad + margin) return true;
            return false;
        }

        static bool OnRing(Vector3 p, float margin)
        {
            float ax = RingX - RingCorner, az = RingZ - RingCorner;
            float dx = Mathf.Max(0f, Mathf.Abs(p.x) - ax), dz = Mathf.Max(0f, Mathf.Abs(p.z) - az);
            float d;
            if (Mathf.Abs(p.x) > ax && Mathf.Abs(p.z) > az) d = Mathf.Abs(Mathf.Sqrt(dx * dx + dz * dz) - RingCorner);
            else if (Mathf.Abs(p.x) > ax) d = Mathf.Abs(Mathf.Abs(p.x) - RingX);
            else if (Mathf.Abs(p.z) > az) d = Mathf.Abs(Mathf.Abs(p.z) - RingZ);
            else d = Mathf.Min(RingX - Mathf.Abs(p.x), RingZ - Mathf.Abs(p.z));
            return d < RingHalfRoad + 8f + margin;
        }

        static bool OnRoad(Vector3 p)
        {
            if (Mathf.Abs(p.x) < AvenueHalfRoad + BikeLaneWidth + 3f) return true;
            foreach (float zc in CrossStreets) if (Mathf.Abs(p.z - zc) < CrossHalfRoad + 3f) return true;
            return OnRing(p, 1f);
        }

        static void Belt(float xa, float za, float xb, float zb, int n)
        {
            var placed = 0;
            int attempts = n * 6;
            while (placed < n && attempts-- > 0)
            {
                var p = new Vector3(R(xa, xb), 0f, R(za, zb));
                if (OnRoad(p)) continue;
                placed++;
                bool near = Mathf.Abs(p.x) < HalfWidth + 12f && Mathf.Abs(p.z) < HalfLength + 12f;
                if (rng.NextDouble() < 0.6) props.Pine(p, R(0.9f, 1.4f), true, near);
                else props.ForestTree(p, R(0.9f, 1.4f), true, near);
            }
        }

        /// <summary>Wooded hills all around and a distant downtown to the north-east.</summary>
        static void BuildHorizon()
        {
            for (int i = 0; i < 30; i++)
            {
                float a = i / 30f * Mathf.PI * 2f + R(-0.08f, 0.08f);
                float dist = R(330f, 560f);
                var c = new Vector3(Mathf.Cos(a) * dist * 1.1f, -6f, Mathf.Sin(a) * dist * 1.25f);
                float r = R(70f, 150f);
                b.Get(m.hill, c, false).AddSphere(c, r, 16, 7, 1f, R(0.22f, 0.4f), R(0.8f, 1.3f));
            }
            // far forest crowns in front of the hills
            for (int i = 0; i < 260; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                float dist = R(250f, 330f);
                var p = new Vector3(Mathf.Cos(a) * dist, 0f, Mathf.Sin(a) * dist * 1.15f);
                // never inside the play area (the boulevard runs through the corners)
                if (Mathf.Abs(p.x) < LimitX + 6f && Mathf.Abs(p.z) < LimitZ + 6f) continue;
                float s = R(1.2f, 2f);
                b.Get(m.pineNeedles, p, false).AddLathe(p, Quaternion.identity,
                    new List<Vector2> { new Vector2(0.01f, 0f), new Vector2(3.2f * s, 1.5f * s), new Vector2(0.01f, 11f * s) }, 6);
            }
            for (int i = 0; i < 9; i++)
            {
                float a = R(0.55f, 1.05f);
                float dist = R(620f, 820f);
                var c = new Vector3(Mathf.Cos(a) * dist, 0f, Mathf.Sin(a) * dist);
                float w = R(22f, 40f), d = R(22f, 40f), h = R(70f, 170f);
                var mat = m.towers[rng.Next(m.towers.Length)];
                b.Get(mat, c, false).AddBox(c + Vector3.up * (h * 0.5f), new Vector3(w, h, d), Quaternion.identity, new Vector2(3f, 3.6f), BoxFaces.Sides);
                b.Get(m.roof, c, false).AddBox(c + Vector3.up * h, new Vector3(w, 0.1f, d), 8f, BoxFaces.PosY);
            }
        }
    }
}
