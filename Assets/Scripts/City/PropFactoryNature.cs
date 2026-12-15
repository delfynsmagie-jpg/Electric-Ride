using System.Collections.Generic;
using ElectricRide.Core;
using UnityEngine;

namespace ElectricRide.City
{
    /// <summary>
    /// Vegetation and park furniture (forest trees, pines, hedges, flower beds, rocks,
    /// playground, gazebo, picnic tables, goals), houses with pitched roofs and the shops
    /// with their illuminated signs and lit interiors.
    /// </summary>
    public sealed partial class PropFactory
    {
        // ------------------------------------------------------------------ trees

        /// <summary>Light broadleaf tree for woods and park edges (about 250 vertices).</summary>
        public void ForestTree(Vector3 p, float scale = 1f, bool collider = true, bool shadows = true)
        {
            float h = R(3.4f, 5.2f) * scale;
            b.Get(m.bark, p, shadows).AddCylinder(p, 0.16f * scale, h, 6, Quaternion.Euler(0f, R(0f, 60f), 0f), false, false, 0.6f);
            var leaves = b.Get(m.leaves[rng.Next(m.leaves.Length)], p, shadows);
            Vector3 crown = p + Vector3.up * (h + 0.6f * scale);
            int blobs = rng.Next(3, 5);
            for (int i = 0; i < blobs; i++)
            {
                float a = i / (float)blobs * Mathf.PI * 2f + R(0f, 1f);
                Vector3 off = new Vector3(Mathf.Cos(a) * R(0.5f, 1.1f), R(-0.5f, 0.6f), Mathf.Sin(a) * R(0.5f, 1.1f)) * scale;
                leaves.AddSphere(crown + off, R(1.0f, 1.5f) * scale, 8, 5, 1f, R(0.8f, 1f), 1f);
            }
            leaves.AddSphere(crown + Vector3.up * 0.7f * scale, 1.4f * scale, 8, 6, 1f, 0.85f, 1f);
            if (collider) AddCapsuleCollider(p, h, 0.2f * scale);
        }

        /// <summary>Conifer made of stacked cones.</summary>
        public void Pine(Vector3 p, float scale = 1f, bool collider = true, bool shadows = true)
        {
            float h = R(6f, 9f) * scale;
            b.Get(m.bark, p, shadows).AddCylinder(p, 0.17f * scale, h * 0.35f, 6, Quaternion.identity, false, false, 0.6f);
            var n = b.Get(m.pineNeedles, p, shadows);
            int tiers = 3;
            for (int i = 0; i < tiers; i++)
            {
                float t = i / (float)tiers;
                float baseY = h * (0.22f + t * 0.24f);
                float radius = Mathf.Lerp(2.1f, 0.9f, t) * scale * R(0.9f, 1.1f);
                float coneH = h * (0.42f - t * 0.06f);
                var prof = new List<Vector2> { new Vector2(0.01f, 0f), new Vector2(radius, 0f), new Vector2(0.01f, coneH) };
                n.AddLathe(p + Vector3.up * baseY, Quaternion.Euler(0f, R(0f, 45f), 0f), prof, 8);
            }
            if (collider) AddCapsuleCollider(p, h * 0.5f, 0.22f * scale);
        }

        /// <summary>Clipped hedge between two points (with a collider).</summary>
        public void Hedge(Vector3 a, Vector3 e, float height = 1f, float width = 0.9f)
        {
            Vector3 d = e - a;
            d.y = 0f;
            float len = d.magnitude;
            if (len < 0.3f) return;
            var rot = Quaternion.LookRotation(d / len, Vector3.up);
            Vector3 c = (a + e) * 0.5f + Vector3.up * height * 0.5f;
            b.Get(m.hedge, c).AddBox(c, new Vector3(width, height, len), rot, new Vector2(1.5f, 1.5f), BoxFaces.AllButBottom);
            AddBoxCollider(c, new Vector3(width, height, len), rot);
        }

        public void FlowerBed(Vector3 c, float radius)
        {
            b.Get(m.soil, c, false).AddDisc(c + Vector3.up * 0.02f, radius, radius, 18, 1f);
            b.Get(m.curb, c).AddLathe(c, Quaternion.identity, new List<Vector2>
            {
                new Vector2(radius + 0.12f, 0f), new Vector2(radius + 0.12f, 0.12f), new Vector2(radius, 0.12f), new Vector2(radius, 0.02f)
            }, 20);
            var mat = m.flowers[rng.Next(m.flowers.Length)];
            var mat2 = m.flowers[rng.Next(m.flowers.Length)];
            int n = Mathf.Max(4, Mathf.RoundToInt(radius * radius * 2.2f));
            for (int i = 0; i < n; i++)
            {
                float a = R(0f, Mathf.PI * 2f), r = Mathf.Sqrt(R(0f, 1f)) * (radius - 0.25f);
                Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r);
                b.Get(r < radius * 0.5f ? mat : mat2, p, false).AddSphere(p + Vector3.up * 0.12f, R(0.18f, 0.28f), 6, 4, 1f, 0.7f, 1f);
            }
        }

        public void Rock(Vector3 p, float size)
        {
            b.Get(m.rock, p).AddSphere(p + Vector3.up * size * 0.25f, size, 7, 5, R(0.8f, 1.2f), R(0.45f, 0.7f), R(0.8f, 1.2f));
            if (size > 0.6f) AddCapsuleCollider(p, size * 0.8f, size * 0.7f);
        }

        public void Log(Vector3 p, float yaw, float length = 3f)
        {
            var rot = Quaternion.Euler(0f, yaw, 90f);
            b.Get(m.bark, p).AddCylinder(p + Quaternion.Euler(0f, yaw, 0f) * new Vector3(-length * 0.5f, 0.25f, 0f), 0.25f, length, 8, rot);
            AddBoxCollider(p + Vector3.up * 0.25f, new Vector3(length, 0.5f, 0.5f), Quaternion.Euler(0f, yaw + 90f, 0f));
        }

        public void PicnicTable(Vector3 p, float yaw)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var w = b.Get(m.wood, p);
            w.AddBox(p + Vector3.up * 0.74f, new Vector3(1.8f, 0.05f, 0.75f), rot, Vector2.one);
            foreach (float z in new[] { -0.62f, 0.62f })
                w.AddBox(p + rot * new Vector3(0f, 0.45f, z), new Vector3(1.8f, 0.05f, 0.28f), rot, Vector2.one);
            foreach (float x in new[] { -0.7f, 0.7f })
            {
                w.AddBox(p + rot * new Vector3(x, 0.37f, 0f), new Vector3(0.06f, 0.74f, 1.5f), rot * Quaternion.Euler(0f, 0f, 0f), Vector2.one);
            }
            AddBoxCollider(p + Vector3.up * 0.4f, new Vector3(1.8f, 0.8f, 1.5f), rot);
        }

        public void Gazebo(Vector3 c, float radius)
        {
            var stone = b.Get(m.concrete, c);
            stone.AddCylinder(c, radius + 0.4f, 0.35f, 8, Quaternion.Euler(0f, 22.5f, 0f));
            var white = b.Get(m.whitePaint, c);
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) / 8f * Mathf.PI * 2f;
                Vector3 p = c + new Vector3(Mathf.Cos(a) * radius, 0.35f, Mathf.Sin(a) * radius);
                white.AddCylinder(p, 0.1f, 2.8f, 6, Quaternion.identity, false, false);
                AddCapsuleCollider(p, 2.8f, 0.12f);
            }
            var roofProfile = new List<Vector2> { new Vector2(radius + 0.9f, 0f), new Vector2(radius * 0.4f, 1.3f), new Vector2(0.05f, 1.9f) };
            b.Get(m.roofSlate, c).AddLathe(c + Vector3.up * 3.15f, Quaternion.Euler(0f, 22.5f, 0f), roofProfile, 8);
            var under = new List<Vector2> { new Vector2(0.05f, 1.85f), new Vector2(radius * 0.4f, 1.25f), new Vector2(radius + 0.9f, -0.02f) };
            white.AddLathe(c + Vector3.up * 3.15f, Quaternion.Euler(0f, 22.5f, 0f), under, 8);
            white.AddCylinder(c + Vector3.up * 3.05f, radius + 0.95f, 0.15f, 8, Quaternion.Euler(0f, 22.5f, 0f));
            AddBoxCollider(c + Vector3.up * 0.18f, new Vector3(radius * 2f, 0.35f, radius * 2f), Quaternion.identity);
        }

        public void Swing(Vector3 p, float yaw)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var metal = b.Get(m.awningNavy, p);
            foreach (float x in new[] { -1.6f, 1.6f })
            {
                Vector3 top = p + rot * new Vector3(x, 2.3f, 0f);
                metal.AddTube(p + rot * new Vector3(x, 0f, -0.8f), top, 0.05f, 6);
                metal.AddTube(p + rot * new Vector3(x, 0f, 0.8f), top, 0.05f, 6);
            }
            metal.AddTube(p + rot * new Vector3(-1.6f, 2.3f, 0f), p + rot * new Vector3(1.6f, 2.3f, 0f), 0.06f, 6);
            var chain = b.Get(m.metal, p);
            foreach (float x in new[] { -0.7f, 0.7f })
            {
                foreach (float dx in new[] { -0.2f, 0.2f })
                    chain.AddTube(p + rot * new Vector3(x + dx, 2.3f, 0f), p + rot * new Vector3(x + dx, 0.55f, 0f), 0.012f, 4, false);
                b.Get(m.awningRed, p).AddBox(p + rot * new Vector3(x, 0.52f, 0f), new Vector3(0.5f, 0.05f, 0.2f), rot, Vector2.one);
            }
            AddBoxCollider(p + Vector3.up * 1.2f, new Vector3(3.4f, 2.4f, 0.4f), rot);
        }

        public void Slide(Vector3 p, float yaw)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var frame = b.Get(m.awningGreen, p);
            foreach (float x in new[] { -0.35f, 0.35f })
                foreach (float z in new[] { -0.35f, 0.35f })
                    frame.AddBox(p + rot * new Vector3(x, 0.8f, z), new Vector3(0.08f, 1.6f, 0.08f), rot, Vector2.one);
            frame.AddBox(p + rot * new Vector3(0f, 1.6f, 0f), new Vector3(0.9f, 0.08f, 0.9f), rot, Vector2.one);
            Quaternion slope = rot * Quaternion.Euler(-32f, 0f, 0f);
            b.Get(m.awningOrange, p).AddBox(p + rot * new Vector3(0f, 0.85f, 1.65f), new Vector3(0.6f, 0.05f, 2.8f), slope, Vector2.one);
            AddBoxCollider(p + rot * new Vector3(0f, 0.8f, 0.6f), new Vector3(1f, 1.6f, 2.6f), rot);
        }

        public void FootballGoal(Vector3 p, Vector3 facing)
        {
            var rot = Quaternion.LookRotation(facing, Vector3.up);
            var white = b.Get(m.whitePaint, p);
            foreach (float x in new[] { -3.66f, 3.66f })
                white.AddCylinder(p + rot * new Vector3(x, 0f, 0f), 0.06f, 2.44f, 6, Quaternion.identity, false, false);
            white.AddTube(p + rot * new Vector3(-3.66f, 2.44f, 0f), p + rot * new Vector3(3.66f, 2.44f, 0f), 0.06f, 6);
            var net = b.Get(m.net, p, false);
            net.AddBox(p + rot * new Vector3(0f, 1.22f, -1.2f), new Vector3(7.3f, 2.44f, 0.02f), rot, Vector2.one, BoxFaces.PosZ | BoxFaces.NegZ);
            net.AddBox(p + rot * new Vector3(0f, 2.44f, -0.6f), new Vector3(7.3f, 0.02f, 1.2f), rot, Vector2.one, BoxFaces.PosY | BoxFaces.NegY);
            AddBoxCollider(p + rot * new Vector3(0f, 1.22f, -0.6f), new Vector3(7.5f, 2.5f, 1.3f), rot);
        }

        public void Barrier(Vector3 p, float yaw, float width)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            foreach (float x in new[] { -width * 0.5f + 0.1f, width * 0.5f - 0.1f })
                b.Get(m.darkMetal, p).AddBox(p + rot * new Vector3(x, 0.5f, 0f), new Vector3(0.12f, 1f, 0.12f), rot, Vector2.one);
            b.Get(m.awningRed, p).AddBox(p + rot * new Vector3(0f, 0.85f, 0f), new Vector3(width, 0.25f, 0.06f), rot, Vector2.one);
            b.Get(m.whitePaint, p).AddBox(p + rot * new Vector3(0f, 0.85f, 0.035f), new Vector3(width * 0.94f, 0.08f, 0.02f), rot, Vector2.one);
            AddBoxCollider(p + Vector3.up * 0.6f, new Vector3(width, 1.2f, 0.3f), rot);
        }

        public void ChargingPost(Vector3 p, float yaw)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            b.Get(m.whitePaint, p).AddBox(p + Vector3.up * 0.65f, new Vector3(0.32f, 1.3f, 0.22f), rot, Vector2.one);
            b.Get(m.trafficGreen, p, false).AddBox(p + rot * new Vector3(0f, 1.05f, 0.115f), new Vector3(0.2f, 0.12f, 0.01f), rot, Vector2.one);
            b.Get(m.darkMetal, p).AddBox(p + rot * new Vector3(0f, 0.75f, 0.12f), new Vector3(0.1f, 0.16f, 0.04f), rot, Vector2.one);
            AddCapsuleCollider(p, 1.3f, 0.2f);
        }

        // ------------------------------------------------------------------ houses

        /// <summary>
        /// Detached house with a gable roof, windows, door, garden lawn, a hedge along the
        /// street and a tree. 'front' points from the house to the street.
        /// </summary>
        public void House(Vector3 c, Vector3 front, float width, float depth, int floors, bool fence)
        {
            var rot = Quaternion.LookRotation(front, Vector3.up);
            float h = 2.9f * floors + 0.4f;
            var wall = m.houseWalls[rng.Next(m.houseWalls.Length)];
            b.Get(wall, c).AddBox(c + Vector3.up * h * 0.5f, new Vector3(width, h, depth), rot, new Vector2(2f, 2f), BoxFaces.Sides);
            b.Get(m.concrete, c).AddBox(c + Vector3.up * 0.2f, new Vector3(width + 0.12f, 0.4f, depth + 0.12f), rot, Vector2.one, BoxFaces.Sides);
            // gable roof: two slopes plus the triangular gables
            float roofH = Mathf.Min(width, depth) * 0.38f;
            var roofMat = rng.NextDouble() < 0.6 ? m.roofTiles : m.roofSlate;
            float half = depth * 0.5f + 0.4f;
            float slopeLen = Mathf.Sqrt(half * half + roofH * roofH);
            float angle = Mathf.Atan2(roofH, half) * Mathf.Rad2Deg;
            var roof = b.Get(roofMat, c);
            foreach (float s in new[] { -1f, 1f })
            {
                Quaternion r = rot * Quaternion.Euler(s * angle, 0f, 0f);
                Vector3 mid = c + Vector3.up * (h + roofH * 0.5f) + rot * new Vector3(0f, 0f, s * half * 0.5f);
                roof.AddBox(mid, new Vector3(width + 0.6f, 0.12f, slopeLen), r, new Vector2(1.5f, 1.5f));
            }
            var gable = b.Get(wall, c);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 n = rot * new Vector3(s, 0f, 0f);
                Vector3 baseC = c + Vector3.up * h + rot * new Vector3(s * width * 0.5f, 0f, 0f);
                Vector3 l = baseC + rot * new Vector3(0f, 0f, -depth * 0.5f), r = baseC + rot * new Vector3(0f, 0f, depth * 0.5f);
                Vector3 top = baseC + Vector3.up * roofH;
                int i0 = gable.VertexCount;
                gable.Vertices.Add(l); gable.Vertices.Add(top); gable.Vertices.Add(r);
                for (int k = 0; k < 3; k++) { gable.Normals.Add(n); gable.UVs.Add(new Vector2(k * 0.5f, k == 1 ? 1f : 0f)); }
                if (s > 0) { gable.Triangles.Add(i0); gable.Triangles.Add(i0 + 1); gable.Triangles.Add(i0 + 2); }
                else { gable.Triangles.Add(i0); gable.Triangles.Add(i0 + 2); gable.Triangles.Add(i0 + 1); }
            }
            // chimney
            if (rng.NextDouble() < 0.6)
                b.Get(m.concrete, c).AddBox(c + Vector3.up * (h + roofH * 0.7f) + rot * new Vector3(width * 0.25f, 0f, -depth * 0.15f),
                    new Vector3(0.6f, roofH * 1.2f, 0.6f), rot, Vector2.one);
            // windows and door on the street side, windows on the back
            var glass = b.Get(m.glassDark, c);
            var frame = b.Get(m.whitePaint, c);
            int cols = Mathf.Max(2, Mathf.FloorToInt(width / 2.6f));
            for (int f = 0; f < floors; f++)
                for (int i = 0; i < cols; i++)
                {
                    float x = -width * 0.5f + (i + 0.5f) * width / cols;
                    bool door = f == 0 && i == cols / 2;
                    float y = door ? 1.1f : 0.4f + f * 2.9f + 1.5f;
                    var size = door ? new Vector2(1.0f, 2.1f) : new Vector2(1.1f, 1.25f);
                    foreach (float side in new[] { 1f, -1f })
                    {
                        if (door && side < 0f) continue;
                        Vector3 pos = c + rot * new Vector3(x, door ? 0.4f + size.y * 0.5f : y, side * (depth * 0.5f + 0.03f));
                        Quaternion faceRot = side > 0f ? rot : rot * Quaternion.Euler(0f, 180f, 0f);
                        frame.AddBox(pos, new Vector3(size.x + 0.16f, size.y + 0.16f, 0.04f), faceRot, Vector2.one, BoxFaces.PosZ);
                        (door ? b.Get(m.wood, c) : glass).AddBox(pos + faceRot * Vector3.forward * 0.015f, new Vector3(size.x, size.y, 0.03f), faceRot, Vector2.one, BoxFaces.PosZ);
                    }
                }
            AddBoxCollider(c + Vector3.up * (h + roofH) * 0.5f, new Vector3(width, h + roofH, depth), rot);

            // garden: lawn in front, hedge along the street with a gate gap, a tree
            float yard = 6f;
            Vector3 lawnC = c + front * (depth * 0.5f + yard * 0.5f);
            Vector3 right = rot * Vector3.right;
            var lawn = b.Get(m.meadow, lawnC, false);
            Vector3 l0 = lawnC - right * (width * 0.5f + 2f) - front * yard * 0.5f;
            Vector3 l1 = lawnC + right * (width * 0.5f + 2f) + front * yard * 0.5f;
            lawn.AddGroundQuad(Mathf.Min(l0.x, l1.x), Mathf.Min(l0.z, l1.z), Mathf.Max(l0.x, l1.x), Mathf.Max(l0.z, l1.z), c.y + 0.015f, 2f);
            // path to the door
            b.Get(m.sidewalk, lawnC, false).AddBox(lawnC + Vector3.up * 0.025f, new Vector3(1.2f, 0.01f, yard), rot, Vector2.one, BoxFaces.PosY);
            if (fence)
            {
                Vector3 edge = c + front * (depth * 0.5f + yard - 0.4f);
                Hedge(edge - right * (width * 0.5f + 2f), edge - right * 0.9f, 0.9f, 0.6f);
                Hedge(edge + right * 0.9f, edge + right * (width * 0.5f + 2f), 0.9f, 0.6f);
            }
            if (rng.NextDouble() < 0.8)
                Tree(c + front * (depth * 0.5f + 2.5f) + right * (width * 0.5f - 0.5f) * (rng.NextDouble() < 0.5 ? -1f : 1f), R(0.8f, 1f), false);
        }

        // ------------------------------------------------------------------ shops

        /// <summary>
        /// A shop that reads from the street: low building with a full glass front showing a
        /// lit interior, a large illuminated sign with its name above the entrance, a
        /// canopy and a totem sign by the pavement. 'front' points to the street.
        /// </summary>
        public void Shop(Vector3 c, Vector3 front, float width, float depth, float height, string id, Material wallMat, Material accentMat)
        {
            var rot = Quaternion.LookRotation(front, Vector3.up);
            Vector3 right = rot * Vector3.right;
            // body: three walls and the roof, the front is glass
            b.Get(wallMat, c).AddBox(c + Vector3.up * height * 0.5f, new Vector3(width, height, depth), rot, new Vector2(2f, 2f), BoxFaces.NegZ | BoxFaces.PosX | BoxFaces.NegX);
            b.Get(m.roof, c).AddBox(c + Vector3.up * (height + 0.1f), new Vector3(width + 0.3f, 0.2f, depth + 0.3f), rot, new Vector2(4f, 4f), BoxFaces.AllButBottom);
            b.Get(m.concrete, c).AddBox(c + Vector3.up * (height - 0.15f), new Vector3(width + 0.35f, 0.3f, depth + 0.35f), rot, Vector2.one, BoxFaces.Sides | BoxFaces.NegY);
            Vector3 face = c + front * (depth * 0.5f);
            // lit interior set back behind the glass, then the glass with mullions
            float glassH = height - 1.9f;
            b.Get(m.Interior(id), c, false).AddBox(face - front * 1.2f + Vector3.up * (glassH * 0.5f + 0.1f), new Vector3(width - 0.6f, glassH, 0.05f),
                rot, new Vector2(width - 0.6f, glassH), BoxFaces.PosZ);
            // side reveals between the glass and the interior picture
            foreach (float s in new[] { -1f, 1f })
                b.Get(wallMat, c).AddBox(face - front * 0.6f + right * s * (width * 0.5f - 0.32f) + Vector3.up * glassH * 0.5f,
                    new Vector3(0.05f, glassH, 1.2f), rot, Vector2.one, BoxFaces.PosX | BoxFaces.NegX);
            b.Get(m.shopGlass, c).AddBox(face + Vector3.up * (glassH * 0.5f + 0.1f), new Vector3(width - 0.6f, glassH, 0.02f), rot, Vector2.one, BoxFaces.PosZ);
            var frame = b.Get(m.shopFrame, c);
            int panes = Mathf.Max(2, Mathf.RoundToInt(width / 3.2f));
            for (int i = 0; i <= panes; i++)
            {
                float x = -width * 0.5f + 0.3f + i * (width - 0.6f) / panes;
                frame.AddBox(face + right * x + Vector3.up * (glassH * 0.5f + 0.1f) + front * 0.03f, new Vector3(0.12f, glassH, 0.08f), rot, Vector2.one);
            }
            frame.AddBox(face + Vector3.up * 0.1f + front * 0.03f, new Vector3(width - 0.4f, 0.2f, 0.1f), rot, Vector2.one);
            frame.AddBox(face + Vector3.up * (glassH + 0.15f) + front * 0.03f, new Vector3(width - 0.4f, 0.14f, 0.1f), rot, Vector2.one);
            // fascia band in the shop colour with the big sign on it
            float fasciaH = height - glassH - 0.25f;
            b.Get(accentMat, c).AddBox(face + Vector3.up * (glassH + 0.22f + fasciaH * 0.5f) + front * 0.1f, new Vector3(width + 0.2f, fasciaH, 0.2f), rot, Vector2.one);
            float signW = Mathf.Min(width - 1f, fasciaH * 0.85f * 4f);
            float signH = signW / 4f;
            var sign = m.Sign(id);
            b.Get(sign, c, false).AddBox(face + Vector3.up * (glassH + 0.22f + fasciaH * 0.5f) + front * 0.215f, new Vector3(signW, signH, 0.02f),
                rot, new Vector2(signW, signH), BoxFaces.PosZ);
            // rooftop sign, visible from far away
            Vector3 roofSign = c + Vector3.up * (height + 0.2f + signH * 0.6f) + front * (depth * 0.5f - 0.8f);
            b.Get(m.darkMetal, c).AddBox(roofSign - Vector3.up * signH * 0.6f, new Vector3(signW * 0.9f, 0.12f, 0.4f), rot, Vector2.one);
            foreach (float s in new[] { -0.35f, 0.35f })
                b.Get(m.darkMetal, c).AddBox(roofSign + right * s * signW - Vector3.up * signH * 0.3f, new Vector3(0.1f, signH * 0.6f, 0.1f), rot, Vector2.one);
            b.Get(m.shopFrame, c).AddBox(roofSign - front * 0.06f, new Vector3(signW * 1.2f + 0.2f, signH * 1.2f + 0.2f, 0.1f), rot, Vector2.one);
            b.Get(sign, c, false).AddBox(roofSign, new Vector3(signW * 1.2f, signH * 1.2f, 0.02f), rot, new Vector2(signW * 1.2f, signH * 1.2f), BoxFaces.PosZ);
            // canopy over the entrance
            Quaternion tilt = rot * Quaternion.Euler(8f, 0f, 0f);
            b.Get(m.darkMetal, c).AddBox(face + front * 1.0f + Vector3.up * (glassH + 0.15f), new Vector3(width * 0.6f, 0.08f, 2f), tilt, Vector2.one);
            // totem at the pavement edge
            Vector3 totem = face + front * 3.2f + right * (width * 0.5f - 1f);
            b.Get(m.darkMetal, c).AddBox(totem + Vector3.up * 1.4f, new Vector3(1.2f, 2.8f, 0.3f), rot, Vector2.one);
            var totemSign = new Vector3(1.12f, 0.28f, 0.02f);
            b.Get(sign, c, false).AddBox(totem + Vector3.up * 2.45f + front * 0.16f, totemSign, rot, new Vector2(totemSign.x, totemSign.y), BoxFaces.PosZ);
            b.Get(accentMat, c).AddBox(totem + Vector3.up * 1.2f + front * 0.16f, new Vector3(1.0f, 1.6f, 0.02f), rot, Vector2.one, BoxFaces.PosZ);
            AddBoxCollider(totem + Vector3.up * 1.4f, new Vector3(1.2f, 2.8f, 0.3f), rot);
            // walls (the glass front is solid for the player: interiors come with the shop phase)
            AddBoxCollider(c + Vector3.up * height * 0.5f, new Vector3(width, height, depth), rot);
        }
    }
}
