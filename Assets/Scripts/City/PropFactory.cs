using System.Collections.Generic;
using ElectricRide.Core;
using UnityEngine;

namespace ElectricRide.City
{
    /// <summary>
    /// Street furniture and decoration written straight into the city batcher:
    /// trees, lamps, benches, bins, bollards, traffic lights, bus shelter, parked cars,
    /// cafe terraces, fountain, kiosk, billboards. Colliders are simple primitives.
    /// </summary>
    public sealed partial class PropFactory
    {
        readonly MeshBatcher b;
        readonly CityMaterials m;
        readonly Transform colliderRoot;
        readonly System.Random rng;

        public PropFactory(MeshBatcher batcher, CityMaterials mats, Transform colliderRoot, int seed)
        {
            b = batcher;
            m = mats;
            this.colliderRoot = colliderRoot;
            rng = new System.Random(seed);
        }

        float R(float a, float c) => a + (float)rng.NextDouble() * (c - a);

        public void AddBoxCollider(Vector3 center, Vector3 size, Quaternion rot)
        {
            var go = new GameObject("Col") { isStatic = true };
            go.transform.SetParent(colliderRoot, false);
            go.transform.SetPositionAndRotation(center, rot);
            go.AddComponent<BoxCollider>().size = size;
        }

        public void AddCapsuleCollider(Vector3 bottom, float height, float radius)
        {
            var go = new GameObject("ColC") { isStatic = true };
            go.transform.SetParent(colliderRoot, false);
            go.transform.position = bottom + Vector3.up * height * 0.5f;
            var c = go.AddComponent<CapsuleCollider>();
            c.height = height;
            c.radius = radius;
        }

        // ------------------------------------------------------------------ vegetation

        public void Tree(Vector3 basePos, float scale = 1f, bool pit = true)
        {
            float h = R(3.2f, 4.2f) * scale;
            var leaves = m.leaves[rng.Next(m.leaves.Length)];
            if (pit)
            {
                b.Get(m.soil, basePos, false).AddBox(basePos + new Vector3(0f, 0.005f, 0f), new Vector3(1.3f, 0.01f, 1.3f), 1f, BoxFaces.PosY);
                b.Get(m.darkMetal, basePos, false).AddBox(basePos + new Vector3(0f, 0.012f, 0f), new Vector3(1.4f, 0.012f, 1.4f), 1f, BoxFaces.Sides | BoxFaces.PosY);
            }
            var trunk = b.Get(m.bark, basePos);
            trunk.AddCylinder(basePos, 0.13f * scale, h, 8, Quaternion.identity, false, false, 0.6f);
            // a couple of branches
            for (int i = 0; i < 3; i++)
            {
                float a = R(0f, 360f);
                Vector3 from = basePos + Vector3.up * h * R(0.65f, 0.85f);
                Vector3 to = from + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.9f, 0.9f) * scale;
                trunk.AddTube(from, to, 0.06f * scale, 6, false);
            }
            var foliage = b.Get(leaves, basePos);
            int blobs = rng.Next(5, 8);
            Vector3 crown = basePos + Vector3.up * (h + 0.9f * scale);
            for (int i = 0; i < blobs; i++)
            {
                float a = i / (float)blobs * Mathf.PI * 2f + R(-0.3f, 0.3f);
                float rr = R(0.7f, 1.25f) * scale;
                Vector3 off = new Vector3(Mathf.Cos(a) * R(0.6f, 1.2f), R(-0.4f, 0.7f), Mathf.Sin(a) * R(0.6f, 1.2f)) * scale;
                foliage.AddSphere(crown + off, rr, 10, 7, 1f, R(0.8f, 1f), 1f);
            }
            foliage.AddSphere(crown + Vector3.up * 0.6f * scale, 1.3f * scale, 12, 8, 1f, 0.85f, 1f);
            AddCapsuleCollider(basePos, h, 0.18f * scale);
        }

        public void Bush(Vector3 p, float size)
        {
            var leaves = m.leaves[rng.Next(m.leaves.Length)];
            var d = b.Get(leaves, p);
            for (int i = 0; i < 3; i++)
                d.AddSphere(p + new Vector3(R(-0.3f, 0.3f), size * 0.4f, R(-0.3f, 0.3f)) * 1f, size * R(0.45f, 0.6f), 9, 6, 1f, 0.8f, 1f);
        }

        public void Planter(Vector3 center, Vector3 size)
        {
            b.Get(m.planter, center).AddBox(center + Vector3.up * size.y * 0.5f, size, 1f, BoxFaces.AllButBottom);
            b.Get(m.soil, center, false).AddBox(center + Vector3.up * (size.y + 0.002f), new Vector3(size.x - 0.1f, 0.004f, size.z - 0.1f), 1f, BoxFaces.PosY);
            int n = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(size.x, size.z) / 0.9f));
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) / n - 0.5f;
                Vector3 p = center + (size.x > size.z ? new Vector3(t * size.x, 0f, 0f) : new Vector3(0f, 0f, t * size.z)) + Vector3.up * size.y;
                Bush(p, R(0.5f, 0.7f));
            }
            AddBoxCollider(center + Vector3.up * size.y * 0.5f, size, Quaternion.identity);
        }

        // ------------------------------------------------------------------ street furniture

        public void StreetLamp(Vector3 p, Vector3 armDir)
        {
            var pole = b.Get(m.darkMetal, p);
            pole.AddCylinder(p, 0.13f, 0.5f, 10, Quaternion.identity, true, false);
            pole.AddCylinder(p, 0.07f, 6.2f, 8, Quaternion.identity, false, false);
            Vector3 top = p + Vector3.up * 6.2f;
            Vector3 end = top + armDir.normalized * 1.4f + Vector3.up * 0.15f;
            pole.AddTube(top, end, 0.045f, 6);
            pole.AddBox(end + Vector3.down * 0.06f, new Vector3(0.5f, 0.12f, 0.28f), Quaternion.LookRotation(armDir), Vector2.one);
            b.Get(m.lampGlow, p, false).AddBox(end + Vector3.down * 0.13f, new Vector3(0.42f, 0.02f, 0.22f), Quaternion.LookRotation(armDir), Vector2.one);
            AddCapsuleCollider(p, 6.2f, 0.1f);
        }

        public void Bench(Vector3 p, float yaw)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var wood = b.Get(m.bench, p);
            var metal = b.Get(m.darkMetal, p);
            for (int i = 0; i < 3; i++)
                wood.AddBox(p + rot * new Vector3(0f, 0.45f, -0.18f + i * 0.13f), new Vector3(1.8f, 0.04f, 0.1f), rot, Vector2.one);
            for (int i = 0; i < 2; i++)
                wood.AddBox(p + rot * new Vector3(0f, 0.65f + i * 0.14f, -0.28f), new Vector3(1.8f, 0.1f, 0.03f), rot * Quaternion.Euler(-10f, 0f, 0f), Vector2.one);
            foreach (float x in new[] { -0.78f, 0.78f })
            {
                metal.AddBox(p + rot * new Vector3(x, 0.22f, -0.05f), new Vector3(0.05f, 0.44f, 0.48f), rot, Vector2.one);
                metal.AddBox(p + rot * new Vector3(x, 0.62f, -0.3f), new Vector3(0.05f, 0.4f, 0.05f), rot, Vector2.one);
            }
            AddBoxCollider(p + rot * new Vector3(0f, 0.4f, -0.08f), new Vector3(1.85f, 0.8f, 0.55f), rot);
        }

        public void Bin(Vector3 p)
        {
            b.Get(m.metal, p).AddCylinder(p, 0.24f, 0.85f, 12, Quaternion.identity, true, false);
            b.Get(m.darkMetal, p).AddCylinder(p + Vector3.up * 0.85f, 0.26f, 0.08f, 12, Quaternion.identity);
            AddCapsuleCollider(p, 0.9f, 0.26f);
        }

        public void Bollard(Vector3 p)
        {
            var d = b.Get(m.darkMetal, p);
            d.AddCylinder(p, 0.08f, 0.85f, 8, Quaternion.identity, false, false);
            d.AddSphere(p + Vector3.up * 0.85f, 0.085f, 8, 5);
            b.Get(m.markingWhite, p, false).AddCylinder(p + Vector3.up * 0.65f, 0.083f, 0.06f, 8, Quaternion.identity, false, false);
            AddCapsuleCollider(p, 0.9f, 0.09f);
        }

        public void BikeRack(Vector3 p, float yaw)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var d = b.Get(m.metal, p);
            for (int i = 0; i < 4; i++)
            {
                Vector3 c = p + rot * new Vector3(i * 0.7f - 1.05f, 0f, 0f);
                Vector3 a = c + rot * new Vector3(0f, 0f, -0.35f), e = c + rot * new Vector3(0f, 0f, 0.35f);
                d.AddTube(a, a + Vector3.up * 0.75f, 0.025f, 6, false);
                d.AddTube(e, e + Vector3.up * 0.75f, 0.025f, 6, false);
                d.AddTube(a + Vector3.up * 0.75f, e + Vector3.up * 0.75f, 0.025f, 6, false);
            }
        }

        public void TrafficLight(Vector3 p, Vector3 facing, bool green)
        {
            var d = b.Get(m.darkMetal, p);
            d.AddCylinder(p, 0.09f, 3.4f, 8, Quaternion.identity, false, false);
            var rot = Quaternion.LookRotation(facing, Vector3.up);
            Vector3 head = p + Vector3.up * 3.0f + facing * 0.15f;
            d.AddBox(head, new Vector3(0.32f, 0.9f, 0.25f), rot, Vector2.one);
            Vector3 face = head + facing * 0.13f;
            b.Get(green ? m.trafficAmber : m.trafficRed, p, false).AddBox(face + Vector3.up * 0.27f, new Vector3(0.18f, 0.18f, 0.02f), rot, Vector2.one);
            b.Get(m.trafficAmber, p, false).AddBox(face, new Vector3(0.18f, 0.18f, 0.02f), rot, Vector2.one);
            b.Get(green ? m.trafficGreen : m.trafficAmber, p, false).AddBox(face - Vector3.up * 0.27f, new Vector3(0.18f, 0.18f, 0.02f), rot, Vector2.one);
            AddCapsuleCollider(p, 3.4f, 0.12f);
        }

        public void SignPost(Vector3 p, Vector3 facing)
        {
            b.Get(m.metal, p).AddCylinder(p, 0.04f, 2.6f, 6, Quaternion.identity, false, false);
            var rot = Quaternion.LookRotation(facing, Vector3.up);
            b.Get(m.signBlue, p).AddCylinder(p + Vector3.up * 2.35f + facing * 0.03f, 0.3f, 0.02f, 16, rot * Quaternion.Euler(90f, 0f, 0f));
            b.Get(m.markingWhite, p, false).AddBox(p + Vector3.up * 2.35f + facing * 0.055f, new Vector3(0.36f, 0.08f, 0.01f), rot, Vector2.one);
        }

        public void BusShelter(Vector3 p, float yaw)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var metal = b.Get(m.darkMetal, p);
            foreach (float x in new[] { -1.9f, 1.9f })
                foreach (float z in new[] { -0.6f, 0.6f })
                    metal.AddBox(p + rot * new Vector3(x, 1.25f, z), new Vector3(0.08f, 2.5f, 0.08f), rot, Vector2.one);
            metal.AddBox(p + rot * new Vector3(0f, 2.55f, 0f), new Vector3(4.1f, 0.1f, 1.6f), rot, Vector2.one);
            b.Get(m.glassDark, p).AddBox(p + rot * new Vector3(0f, 1.35f, -0.62f), new Vector3(3.7f, 2.0f, 0.03f), rot, Vector2.one);
            b.Get(m.billboards[rng.Next(m.billboards.Length)], p, false)
                .AddBox(p + rot * new Vector3(1.85f, 1.4f, 0f), new Vector3(0.05f, 1.6f, 1.1f), rot, new Vector2(1.1f, 1.6f), BoxFaces.PosX | BoxFaces.NegX);
            b.Get(m.bench, p).AddBox(p + rot * new Vector3(0f, 0.45f, -0.35f), new Vector3(2.6f, 0.06f, 0.4f), rot, Vector2.one);
            AddBoxCollider(p + rot * new Vector3(0f, 1.3f, -0.62f), new Vector3(4f, 2.6f, 0.1f), rot);
        }

        public void Kiosk(Vector3 p, float yaw)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            b.Get(m.awningGreen, p).AddBox(p + Vector3.up * 1.3f, new Vector3(3.2f, 2.6f, 2.4f), rot, Vector2.one);
            b.Get(m.shopfronts[0], p).AddBox(p + rot * new Vector3(0f, 1.25f, 1.21f), new Vector3(2.6f, 1.3f, 0.02f), rot, new Vector2(2.6f, 1.3f), BoxFaces.PosZ);
            b.Get(m.roof, p).AddBox(p + Vector3.up * 2.75f, new Vector3(3.8f, 0.25f, 3.0f), rot, Vector2.one);
            AddBoxCollider(p + Vector3.up * 1.3f, new Vector3(3.2f, 2.6f, 2.4f), rot);
        }

        // ------------------------------------------------------------------ terrace & fountain

        public void CafeTable(Vector3 p, bool umbrella)
        {
            var metal = b.Get(m.darkMetal, p);
            metal.AddCylinder(p, 0.25f, 0.03f, 10, Quaternion.identity);
            metal.AddCylinder(p, 0.035f, 0.74f, 6, Quaternion.identity, false, false);
            b.Get(m.wood, p).AddCylinder(p + Vector3.up * 0.74f, 0.4f, 0.03f, 16, Quaternion.identity);
            for (int i = 0; i < 2; i++)
            {
                float a = i * 180f + R(-15f, 15f);
                var rot = Quaternion.Euler(0f, a, 0f);
                Vector3 c = p + rot * new Vector3(0f, 0f, 0.65f);
                Chair(c, a + 180f);
            }
            if (umbrella)
            {
                metal.AddCylinder(p, 0.025f, 2.4f, 6, Quaternion.identity, false, false);
                var mat = rng.NextDouble() < 0.5 ? m.umbrellaWhite : m.umbrellaTeal;
                var prof = new List<Vector2> { new Vector2(1.35f, 0f), new Vector2(0.7f, 0.22f), new Vector2(0.02f, 0.38f) };
                b.Get(mat, p).AddLathe(p + Vector3.up * 2.05f, Quaternion.identity, prof, 8);
                // underside
                var under = new List<Vector2> { new Vector2(0.02f, 0.36f), new Vector2(0.7f, 0.2f), new Vector2(1.35f, -0.01f) };
                b.Get(mat, p).AddLathe(p + Vector3.up * 2.05f, Quaternion.identity, under, 8);
            }
            AddCapsuleCollider(p, 0.8f, 0.4f);
        }

        void Chair(Vector3 p, float yaw)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var d = b.Get(m.darkMetal, p);
            d.AddBox(p + Vector3.up * 0.45f, new Vector3(0.42f, 0.03f, 0.42f), rot, Vector2.one);
            d.AddBox(p + rot * new Vector3(0f, 0.68f, -0.2f), new Vector3(0.42f, 0.42f, 0.03f), rot, Vector2.one);
            foreach (float x in new[] { -0.18f, 0.18f })
                foreach (float z in new[] { -0.18f, 0.18f })
                    d.AddBox(p + rot * new Vector3(x, 0.22f, z), new Vector3(0.025f, 0.45f, 0.025f), rot, Vector2.one);
        }

        public void Fountain(Vector3 c, float radius)
        {
            var stone = b.Get(m.concrete, c);
            var basin = new List<Vector2>
            {
                new Vector2(radius - 0.35f, 0.62f), new Vector2(radius - 0.35f, 0.5f), // inner lip (drawn below)
            };
            // outer wall
            stone.AddLathe(c, Quaternion.identity, new List<Vector2> { new Vector2(radius, 0f), new Vector2(radius, 0.55f), new Vector2(radius - 0.05f, 0.62f) }, 40);
            // top rim
            stone.AddLathe(c, Quaternion.identity, new List<Vector2> { new Vector2(radius - 0.05f, 0.62f), new Vector2(radius - 0.35f, 0.62f) }, 40);
            // inner wall (facing inwards: profile goes downward)
            stone.AddLathe(c, Quaternion.identity, new List<Vector2> { basin[0], new Vector2(radius - 0.35f, 0.3f) }, 40);
            b.Get(m.water, c, false).AddCylinder(c, radius - 0.35f, 0.42f, 40, Quaternion.identity, true, false);
            // central column with two bowls
            stone.AddCylinder(c, 0.35f, 1.6f, 16, Quaternion.identity);
            stone.AddLathe(c + Vector3.up * 1.6f, Quaternion.identity, new List<Vector2> { new Vector2(0.3f, -0.15f), new Vector2(1.2f, 0.12f), new Vector2(1.15f, 0.18f) }, 24);
            b.Get(m.water, c, false).AddCylinder(c + Vector3.up * 1.7f, 1.1f, 0.05f, 24, Quaternion.identity, true, false);
            stone.AddCylinder(c + Vector3.up * 1.6f, 0.18f, 1.0f, 12, Quaternion.identity);
            stone.AddLathe(c + Vector3.up * 2.6f, Quaternion.identity, new List<Vector2> { new Vector2(0.15f, -0.1f), new Vector2(0.6f, 0.1f), new Vector2(0.56f, 0.15f) }, 18);
            // water jets (light blue tapered cylinders)
            var jet = b.Get(m.water, c, false);
            jet.AddLathe(c + Vector3.up * 2.65f, Quaternion.identity, new List<Vector2> { new Vector2(0.08f, 0f), new Vector2(0.03f, 0.7f), new Vector2(0.0f, 0.78f) }, 8);
            // ring collider approximated by boxes
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * 360f;
                var rot = Quaternion.Euler(0f, a, 0f);
                AddBoxCollider(c + rot * new Vector3(0f, 0.31f, radius - 0.17f), new Vector3(radius * 0.55f, 0.62f, 0.36f), rot);
            }
            AddCapsuleCollider(c, 3f, 0.4f);
        }

        // ------------------------------------------------------------------ cars

        public void ParkedCar(Vector3 p, float yaw)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var paint = m.carPaints[rng.Next(m.carPaints.Length)];
            float L = R(4.1f, 4.7f), W = 1.82f;
            bool suv = rng.NextDouble() < 0.35;
            float bodyH = suv ? 0.85f : 0.68f;
            float clearance = suv ? 0.3f : 0.2f;
            var body = b.Get(paint, p);
            // lower body with rounded nose/tail
            body.AddBox(p + rot * new Vector3(0f, clearance + bodyH * 0.5f, 0f), new Vector3(W, bodyH, L - 0.5f), rot, Vector2.one);
            foreach (float s in new[] { -1f, 1f })
                body.AddCylinder(p + rot * new Vector3(W * 0.5f, clearance + bodyH * 0.45f, s * (L * 0.5f - 0.25f)), 0.25f, W, 10,
                    rot * Quaternion.Euler(0f, 0f, 90f), true, true);
            // cabin
            float cabinL = L * (suv ? 0.62f : 0.5f);
            float cabinH = suv ? 0.72f : 0.6f;
            Vector3 cabinC = p + rot * new Vector3(0f, clearance + bodyH + cabinH * 0.5f, suv ? -0.2f : -0.1f);
            body.AddBox(cabinC + Vector3.up * (cabinH * 0.5f - 0.03f), new Vector3(W * 0.86f, 0.06f, cabinL * 0.9f), rot, Vector2.one);
            b.Get(m.carGlass, p).AddBox(cabinC - Vector3.up * 0.02f, new Vector3(W * 0.88f, cabinH - 0.06f, cabinL), rot, Vector2.one);
            // wheels
            var tire = b.Get(m.rubber, p);
            var hub = b.Get(m.chrome, p);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 wc = p + rot * new Vector3(sx * (W * 0.5f - 0.12f), 0.34f, sz * (L * 0.5f - 0.82f));
                    Quaternion axle = rot * Quaternion.Euler(0f, 0f, 90f);
                    tire.AddCylinder(wc + rot * new Vector3(0.13f, 0f, 0f), 0.34f, 0.26f, 14, axle);
                    hub.AddCylinder(wc + rot * new Vector3(sx > 0f ? 0.135f : -0.125f, 0f, 0f), 0.2f, 0.01f, 12, axle);
                }
            // lights
            foreach (float sx in new[] { -1f, 1f })
            {
                b.Get(m.headLight, p, false).AddBox(p + rot * new Vector3(sx * 0.62f, clearance + bodyH * 0.65f, L * 0.5f - 0.02f), new Vector3(0.35f, 0.1f, 0.04f), rot, Vector2.one);
                b.Get(m.tailLight, p, false).AddBox(p + rot * new Vector3(sx * 0.66f, clearance + bodyH * 0.7f, -L * 0.5f + 0.02f), new Vector3(0.32f, 0.1f, 0.04f), rot, Vector2.one);
            }
            AddBoxCollider(p + rot * new Vector3(0f, (clearance + bodyH + cabinH) * 0.5f, 0f), new Vector3(W, clearance + bodyH + cabinH, L), rot);
        }

        public void Billboard(Vector3 p, Vector3 facing, float w, float h)
        {
            var rot = Quaternion.LookRotation(facing, Vector3.up);
            b.Get(m.billboards[rng.Next(m.billboards.Length)], p, false)
                .AddBox(p, new Vector3(w, h, 0.02f), rot, new Vector2(w, h), BoxFaces.PosZ);
            b.Get(m.darkMetal, p).AddBox(p - facing * 0.06f, new Vector3(w + 0.2f, h + 0.2f, 0.1f), rot, Vector2.one);
        }
    }
}
