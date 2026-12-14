using System.Collections.Generic;
using ElectricRide.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElectricRide.City
{
    /// <summary>
    /// First explorable district of Voltera Bay (working name): a 420 m tree-lined avenue
    /// with protected bike lanes, two cross streets, signalised crossings, a plaza with a
    /// fountain and cafe terrace, glass towers, shopping streets and a distant skyline.
    /// Everything is generated from code, merged per material and chunk for mobile.
    /// </summary>
    public static class CityBuilder
    {
        public const float CurbHeight = 0.12f;
        public const float AvenueHalfRoad = 7f;
        public const float BikeLaneWidth = 2f;
        public const float AvenueSidewalkOuter = 14f;
        public const float HalfLength = 210f;
        public const float HalfWidth = 160f;
        public static readonly float[] CrossStreets = { -90f, 90f };
        public const float CrossHalfRoad = 5f;
        public const float CrossSidewalk = 4f;

        const float GroundFloor = 4.4f, FloorHeight = 3.2f, Bay = 3.0f;

        public struct Result
        {
            public GameObject root;
            public Vector3 scooterSpawn;
            public Quaternion scooterRotation;
            public Vector3 playerSpawn;
            public Quaternion playerRotation;
            public Bounds bounds;
        }

        static CityMaterials m;
        static MeshBatcher b;
        static PropFactory props;
        static Transform colliders;
        static System.Random rng;

        static float R(float a, float c) => a + (float)rng.NextDouble() * (c - a);
        static int RI(int a, int c) => rng.Next(a, c);

        public static Result Build(int seed = 1234)
        {
            rng = new System.Random(seed);
            m = CityMaterials.Create();
            b = new MeshBatcher(80f);
            var root = new GameObject("City");
            root.isStatic = true;
            colliders = new GameObject("Colliders").transform;
            colliders.SetParent(root.transform, false);
            props = new PropFactory(b, m, colliders, seed + 7);

            BuildGround();
            BuildRoads();
            BuildMarkings();
            BuildSidewalkProps();
            BuildBlocks();
            BuildPlaza(new Vector3(42f, CurbHeight, 0f));
            BuildTowers();
            BuildEdges();
            BuildSkyline();

            int renderers = b.Build(root.transform, "City");
            Debug.Log($"[City] built {renderers} merged renderers");

            var res = new Result
            {
                root = root,
                scooterSpawn = new Vector3(11.7f, CurbHeight, -31.5f),
                scooterRotation = Quaternion.identity,
                playerSpawn = new Vector3(12.9f, CurbHeight + 0.05f, -34f),
                playerRotation = Quaternion.identity,
                bounds = new Bounds(Vector3.zero, new Vector3(HalfWidth * 2f + 60f, 220f, HalfLength * 2f + 80f))
            };
            m = null; b = null; props = null; colliders = null;
            return res;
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
            AddCollider(new Vector3(0f, -0.5f, 0f), new Vector3(HalfWidth * 2f + 80f, 1f, HalfLength * 2f + 120f));
            // far ground under the skyline (visual only)
            var far = MaterialLibrary.Lit("city_far_ground", new Color(0.34f, 0.36f, 0.33f), 0.1f);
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
                        props.TrafficLight(new Vector3(sx * 9.6f, y, zEdge + side * 0.4f), side * Vector3.forward, true);
                    }
                    props.SignPost(new Vector3(sx * 13.5f, y, zc - sx * (CrossHalfRoad + 1f)), -sx * Vector3.right);
                }
            }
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
                        if (rng.NextDouble() < 0.7) props.ParkedCar(new Vector3(sx * (x + 3f), 0f, zc + CrossHalfRoad - 1.15f), sx > 0 ? 90f : -90f);
                        if (rng.NextDouble() < 0.6) props.ParkedCar(new Vector3(sx * (x + 9f), 0f, zc - CrossHalfRoad + 1.15f), sx > 0 ? -90f : 90f);
                        if (rng.NextDouble() < 0.25) props.StreetLamp(new Vector3(sx * x, y, zc + CrossHalfRoad + 0.45f), Vector3.back);
                    }
                }
        }

        // ================================================================== buildings

        struct Lot { public float x0, x1, z0, z1; public Vector3 front; }

        static void BuildBlocks()
        {
            float edge = AvenueSidewalkOuter;
            var zRanges = new List<Vector2>
            {
                new Vector2(-HalfLength, CrossStreets[0] - CrossHalfRoad - CrossSidewalk),
                new Vector2(CrossStreets[0] + CrossHalfRoad + CrossSidewalk, CrossStreets[1] - CrossHalfRoad - CrossSidewalk),
                new Vector2(CrossStreets[1] + CrossHalfRoad + CrossSidewalk, HalfLength)
            };
            for (int bi = 0; bi < zRanges.Count; bi++)
            {
                foreach (float sx in new[] { -1f, 1f })
                {
                    var zr = zRanges[bi];
                    bool middle = bi == 1;
                    // block surface
                    float ax0 = sx > 0 ? edge : -HalfWidth, ax1 = sx > 0 ? HalfWidth : -edge;
                    if (middle && sx > 0)
                    {
                        Slab(ax0, zr.x, ax1, -40f, m.sidewalk);
                        Slab(ax0, -40f, 70f, 40f, m.plaza);
                        Slab(70f, -40f, ax1, 40f, m.sidewalk);
                        Slab(ax0, 40f, ax1, zr.y, m.sidewalk);
                    }
                    else if (middle && sx < 0)
                    {
                        Slab(ax0, zr.x, ax1, -62f, m.sidewalk);
                        Slab(-80f, -62f, ax1, 62f, m.plaza);
                        Slab(ax0, -62f, -80f, 62f, m.sidewalk);
                        Slab(ax0, 62f, ax1, zr.y, m.sidewalk);
                    }
                    else Slab(ax0, zr.x, ax1, zr.y, m.sidewalk);

                    // front row along the avenue
                    var segs = new List<Vector2>();
                    if (middle && sx > 0) { segs.Add(new Vector2(zr.x, -40f)); segs.Add(new Vector2(40f, zr.y)); }
                    else if (middle && sx < 0) { segs.Add(new Vector2(zr.x, -62f)); segs.Add(new Vector2(62f, zr.y)); }
                    else segs.Add(zr);
                    foreach (var seg in segs)
                    {
                        float z = seg.x;
                        while (seg.y - z > 8f)
                        {
                            float w = Mathf.Min(R(14f, 24f), seg.y - z);
                            if (seg.y - (z + w) < 8f) w = seg.y - z;
                            float depth = R(16f, 22f);
                            float x0 = sx > 0 ? edge : -edge - depth, x1 = sx > 0 ? edge + depth : -edge;
                            Building(new Lot { x0 = x0, x1 = x1, z0 = z + 0.2f, z1 = z + w - 0.2f, front = new Vector3(-sx, 0f, 0f) },
                                RI(4, 9), rng.Next(m.facades.Length), true);
                            z += w;
                        }
                    }
                    // rows along the cross streets and the interior
                    float innerX0 = sx > 0 ? edge + 24f : -HalfWidth, innerX1 = sx > 0 ? HalfWidth : -edge - 24f;
                    bool hasSouthStreet = bi > 0, hasNorthStreet = bi < 2;
                    float rowDepth = 18f;
                    if (hasSouthStreet) StreetRow(innerX0, innerX1, zr.x, zr.x + rowDepth, Vector3.back);
                    if (hasNorthStreet) StreetRow(innerX0, innerX1, zr.y - rowDepth, zr.y, Vector3.forward);
                    float fz0 = hasSouthStreet ? zr.x + rowDepth + 2f : zr.x + 2f;
                    float fz1 = hasNorthStreet ? zr.y - rowDepth - 2f : zr.y - 2f;
                    if (middle && sx > 0)
                    {
                        // buildings facing the plaza
                        StreetRowZ(70.5f, 96f, -40f, 40f, Vector3.left);
                        Filler(96f + 2f, innerX1, fz0, fz1);
                        Filler(innerX0, 68f, fz0, -42f);
                        Filler(innerX0, 68f, 42f, fz1);
                    }
                    else if (middle && sx < 0)
                    {
                        Filler(innerX0, -82f, fz0, -24f);
                        Filler(innerX0, -82f, 24f, fz1);
                    }
                    else Filler(innerX0, innerX1, fz0, fz1);
                }
            }
        }

        static void StreetRow(float x0, float x1, float z0, float z1, Vector3 front)
        {
            float x = x0;
            while (x1 - x > 8f)
            {
                float w = Mathf.Min(R(14f, 22f), x1 - x);
                if (x1 - (x + w) < 8f) w = x1 - x;
                Building(new Lot { x0 = x + 0.2f, x1 = x + w - 0.2f, z0 = z0, z1 = z1, front = front }, RI(4, 10), rng.Next(m.facades.Length), true);
                x += w;
            }
        }

        static void StreetRowZ(float x0, float x1, float z0, float z1, Vector3 front)
        {
            float z = z0;
            while (z1 - z > 8f)
            {
                float w = Mathf.Min(R(14f, 20f), z1 - z);
                if (z1 - (z + w) < 8f) w = z1 - z;
                Building(new Lot { x0 = x0, x1 = x1, z0 = z + 0.2f, z1 = z + w - 0.2f, front = front }, RI(5, 9), rng.Next(m.facades.Length), true);
                z += w;
            }
        }

        static void Filler(float x0, float x1, float z0, float z1)
        {
            if (x1 - x0 < 6f || z1 - z0 < 6f) return;
            float h = GroundFloor + FloorHeight * RI(6, 12);
            var c = new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f);
            var size = new Vector3(x1 - x0, h, z1 - z0);
            var fac = m.facades[rng.Next(m.facades.Length)];
            b.Get(fac, c).AddBox(c + Vector3.up * (CurbHeight + h * 0.5f), size, Quaternion.identity, new Vector2(Bay, FloorHeight), BoxFaces.Sides);
            b.Get(m.roof, c).AddBox(c + Vector3.up * (CurbHeight + h - 0.05f), new Vector3(size.x, 0.1f, size.z), 4f, BoxFaces.PosY);
            AddCollider(c + Vector3.up * (CurbHeight + h * 0.5f), size);
        }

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

        // ================================================================== plaza & towers

        static void BuildPlaza(Vector3 center)
        {
            props.Fountain(center, 4.5f);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f + 0.2f;
                var p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 13f;
                props.Tree(p, R(1f, 1.2f));
                var bp = center + new Vector3(Mathf.Cos(a + 0.39f), 0f, Mathf.Sin(a + 0.39f)) * 8.5f;
                props.Bench(bp, Mathf.Atan2(center.x - bp.x, center.z - bp.z) * Mathf.Rad2Deg + 180f);
            }
            // terrace in front of the cafes
            for (float z = -26f; z <= 26f; z += 4.4f)
                for (float x = 62f; x <= 67f; x += 3.2f)
                    props.CafeTable(new Vector3(x, CurbHeight, z), true);
            // planters with flowers bordering the avenue side
            for (float z = -34f; z <= 34f; z += 8.5f)
                props.Planter(new Vector3(16.5f, CurbHeight, z), new Vector3(1.4f, 0.55f, 4.2f));
            // lawns at the corners
            foreach (var p in new[] { new Vector3(26f, 0f, -30f), new Vector3(26f, 0f, 30f), new Vector3(54f, 0f, -32f), new Vector3(54f, 0f, 32f) })
            {
                var c = p + Vector3.up * CurbHeight;
                b.Get(m.grass, c, false).AddBox(c + Vector3.up * 0.12f, new Vector3(9f, 0.24f, 6f), 3f, BoxFaces.PosY);
                b.Get(m.curb, c, false).AddBox(c + Vector3.up * 0.12f, new Vector3(9.2f, 0.25f, 6.2f), 1f, BoxFaces.Sides);
                props.Tree(c + new Vector3(R(-2f, 2f), 0.24f, R(-1.5f, 1.5f)), R(1.1f, 1.3f), false);
                AddCollider(c + Vector3.up * 0.12f, new Vector3(9.2f, 0.25f, 6.2f));
            }
            props.Kiosk(new Vector3(30f, CurbHeight, 14f), 90f);
            for (int i = 0; i < 6; i++)
            {
                float a = (i * 60f + 30f) * Mathf.Deg2Rad;
                var lp = new Vector3(center.x + Mathf.Cos(a) * 19f, CurbHeight, center.z + Mathf.Sin(a) * 19f);
                props.StreetLamp(lp, (center - lp).normalized);
            }
        }

        static void BuildTowers()
        {
            Tower(new Vector3(-50f, CurbHeight, -32f), 30f, 30f, 96f, m.towers[0]);
            Tower(new Vector3(-48f, CurbHeight, 26f), 28f, 26f, 128f, m.towers[1]);
            Tower(new Vector3(-118f, CurbHeight, 0f), 34f, 40f, 72f, m.towers[3]);
            // lobby forecourt between the avenue and the towers
            for (float z = -54f; z <= 54f; z += 12f)
            {
                props.Tree(new Vector3(-20f, CurbHeight, z), R(1f, 1.2f), true);
                if (Mathf.Abs(z) > 10f) props.Planter(new Vector3(-26f, CurbHeight, z + 6f), new Vector3(3.5f, 0.5f, 1.2f));
            }
            props.Billboard(new Vector3(-35.2f, CurbHeight + 22f, -32f), Vector3.right, 14f, 7f);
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

        // ================================================================== edges & skyline

        static void BuildEdges()
        {
            // buildings closing the cross streets and the avenue vistas
            foreach (float sx in new[] { -1f, 1f })
            {
                float x0 = sx > 0 ? HalfWidth : -HalfWidth - 22f, x1 = sx > 0 ? HalfWidth + 22f : -HalfWidth;
                for (float z = -HalfLength - 30f; z < HalfLength + 30f; z += 30f)
                    Building(new Lot { x0 = x0, x1 = x1, z0 = z + 0.2f, z1 = z + 29.8f, front = new Vector3(-sx, 0f, 0f) },
                        RI(6, 12), rng.Next(m.facades.Length), true);
            }
            foreach (float sz in new[] { -1f, 1f })
            {
                float z0 = sz > 0 ? HalfLength : -HalfLength - 26f, z1 = sz > 0 ? HalfLength + 26f : -HalfLength;
                for (float x = -HalfWidth; x < HalfWidth; x += 32f)
                    Building(new Lot { x0 = x + 0.2f, x1 = x + 31.8f, z0 = z0, z1 = z1, front = new Vector3(0f, 0f, -sz) },
                        Mathf.Abs(x + 16f) < 40f ? 12 : RI(6, 11), rng.Next(m.facades.Length), true);
                // giant screen at the end of the avenue
                props.Billboard(new Vector3(0f, 24f, sz * (HalfLength - 0.3f)), new Vector3(0f, 0f, -sz), 18f, 9f);
            }
            // invisible safety walls
            AddCollider(new Vector3(0f, 20f, HalfLength + 40f), new Vector3(HalfWidth * 2f + 100f, 60f, 2f));
            AddCollider(new Vector3(0f, 20f, -HalfLength - 40f), new Vector3(HalfWidth * 2f + 100f, 60f, 2f));
            AddCollider(new Vector3(HalfWidth + 35f, 20f, 0f), new Vector3(2f, 60f, HalfLength * 2f + 100f));
            AddCollider(new Vector3(-HalfWidth - 35f, 20f, 0f), new Vector3(2f, 60f, HalfLength * 2f + 100f));
        }

        static void BuildSkyline()
        {
            for (int i = 0; i < 70; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                float dist = R(300f, 650f);
                var c = new Vector3(Mathf.Cos(a) * dist, 0f, Mathf.Sin(a) * dist);
                float w = R(20f, 45f), d = R(20f, 45f), h = R(35f, 170f);
                var mat = rng.NextDouble() < 0.6 ? m.towers[rng.Next(m.towers.Length)] : m.facades[rng.Next(m.facades.Length)];
                var uv = rng.NextDouble() < 0.6 ? new Vector2(3f, 3.6f) : new Vector2(Bay, FloorHeight);
                b.Get(mat, c, false).AddBox(c + Vector3.up * (h * 0.5f), new Vector3(w, h, d), Quaternion.identity, uv, BoxFaces.Sides);
                b.Get(m.roof, c, false).AddBox(c + Vector3.up * h, new Vector3(w, 0.1f, d), 8f, BoxFaces.PosY);
            }
        }
    }
}
