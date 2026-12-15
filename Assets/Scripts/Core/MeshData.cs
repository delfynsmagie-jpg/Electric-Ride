using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElectricRide.Core
{
    [System.Flags]
    public enum BoxFaces
    {
        None = 0,
        PosX = 1, NegX = 2, PosY = 4, NegY = 8, PosZ = 16, NegZ = 32,
        Sides = PosX | NegX | PosZ | NegZ,
        All = Sides | PosY | NegY,
        AllButBottom = Sides | PosY
    }

    /// <summary>
    /// Lightweight procedural mesh builder used for the city, the scooters and the
    /// characters. All shapes are generated with outward normals and clockwise
    /// winding (Unity front faces).
    /// </summary>
    public sealed class MeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>(256);
        public readonly List<Vector3> Normals = new List<Vector3>(256);
        public readonly List<Vector2> UVs = new List<Vector2>(256);
        public readonly List<int> Triangles = new List<int>(512);

        public int VertexCount => Vertices.Count;

        public void Clear()
        {
            Vertices.Clear(); Normals.Clear(); UVs.Clear(); Triangles.Clear();
        }

        int AddVertex(Vector3 p, Vector3 n, Vector2 uv)
        {
            Vertices.Add(p); Normals.Add(n); UVs.Add(uv);
            return Vertices.Count - 1;
        }

        /// <summary>Quad given bottom-left, top-left, top-right, bottom-right as seen from the front.</summary>
        public void AddQuad(Vector3 bl, Vector3 tl, Vector3 tr, Vector3 br, Vector3 normal,
            Vector2 uvBL, Vector2 uvTL, Vector2 uvTR, Vector2 uvBR)
        {
            int a = AddVertex(bl, normal, uvBL);
            int b = AddVertex(tl, normal, uvTL);
            int c = AddVertex(tr, normal, uvTR);
            int d = AddVertex(br, normal, uvBR);
            Triangles.Add(a); Triangles.Add(b); Triangles.Add(c);
            Triangles.Add(a); Triangles.Add(c); Triangles.Add(d);
        }

        /// <summary>
        /// Flat regular polygon (sign plate) facing along right x up, with planar UVs so a
        /// square texture maps onto the inscribed shape. uvRadius = 0.5 for a circle.
        /// </summary>
        public void AddPolygon(Vector3 center, Vector3 right, Vector3 up, float radius, int sides, float startDeg, float uvRadius = 0.5f)
        {
            Vector3 n = Vector3.Cross(up, right).normalized;    // towards the viewer
            int c = AddVertex(center, n, new Vector2(0.5f, 0.5f));
            int first = -1, prev = -1;
            for (int k = 0; k <= sides; k++)
            {
                float a = (startDeg + 360f * k / sides) * Mathf.Deg2Rad;
                float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                int v = k < sides
                    ? AddVertex(center + (right * cs + up * sn) * radius, n, new Vector2(0.5f + cs * uvRadius, 0.5f + sn * uvRadius))
                    : first;
                if (k == 0) first = v;
                else
                {
                    Triangles.Add(c); Triangles.Add(v); Triangles.Add(prev);
                }
                prev = v;
            }
        }

        /// <summary>Horizontal quad facing up, from min to max on XZ at height y.</summary>
        public void AddGroundQuad(float x0, float z0, float x1, float z1, float y, float uvScale = 1f)
        {
            var bl = new Vector3(x0, y, z0);
            var tl = new Vector3(x0, y, z1);
            var tr = new Vector3(x1, y, z1);
            var br = new Vector3(x1, y, z0);
            AddQuad(bl, tl, tr, br, Vector3.up,
                new Vector2(x0, z0) / uvScale, new Vector2(x0, z1) / uvScale,
                new Vector2(x1, z1) / uvScale, new Vector2(x1, z0) / uvScale);
        }

        /// <summary>
        /// Oriented box. UVs are in world units divided by uvScale, so tiling textures
        /// keep a constant size whatever the box size (one texture tile = uvScale meters).
        /// </summary>
        public void AddBox(Vector3 center, Vector3 size, Quaternion rotation, Vector2 uvScale,
            BoxFaces faces = BoxFaces.All, Vector2 uvOffset = default)
        {
            Vector3 h = size * 0.5f;
            if (uvScale.x <= 0f) uvScale.x = 1f;
            if (uvScale.y <= 0f) uvScale.y = 1f;
            if ((faces & BoxFaces.PosX) != 0) AddBoxFace(center, rotation, Vector3.right, Vector3.up, h.x, h.z, h.y, uvScale, uvOffset);
            if ((faces & BoxFaces.NegX) != 0) AddBoxFace(center, rotation, Vector3.left, Vector3.up, h.x, h.z, h.y, uvScale, uvOffset);
            if ((faces & BoxFaces.PosZ) != 0) AddBoxFace(center, rotation, Vector3.forward, Vector3.up, h.z, h.x, h.y, uvScale, uvOffset);
            if ((faces & BoxFaces.NegZ) != 0) AddBoxFace(center, rotation, Vector3.back, Vector3.up, h.z, h.x, h.y, uvScale, uvOffset);
            if ((faces & BoxFaces.PosY) != 0) AddBoxFace(center, rotation, Vector3.up, Vector3.forward, h.y, h.x, h.z, uvScale, uvOffset);
            if ((faces & BoxFaces.NegY) != 0) AddBoxFace(center, rotation, Vector3.down, Vector3.back, h.y, h.x, h.z, uvScale, uvOffset);
        }

        public void AddBox(Vector3 center, Vector3 size, float uvScale = 1f, BoxFaces faces = BoxFaces.All)
        {
            AddBox(center, size, Quaternion.identity, new Vector2(uvScale, uvScale), faces);
        }

        void AddBoxFace(Vector3 c, Quaternion rot, Vector3 n, Vector3 v, float hn, float hu, float hv,
            Vector2 uvScale, Vector2 uvOffset)
        {
            Vector3 u = Vector3.Cross(n, v);
            Vector3 wn = rot * n, wu = rot * u, wv = rot * v;
            Vector3 fc = c + wn * hn;
            Vector3 bl = fc - wu * hu - wv * hv;
            Vector3 tl = fc - wu * hu + wv * hv;
            Vector3 tr = fc + wu * hu + wv * hv;
            Vector3 br = fc + wu * hu - wv * hv;
            float w = hu * 2f / uvScale.x, ht = hv * 2f / uvScale.y;
            AddQuad(bl, tl, tr, br, wn,
                uvOffset + new Vector2(0, 0), uvOffset + new Vector2(0, ht),
                uvOffset + new Vector2(w, ht), uvOffset + new Vector2(w, 0));
        }

        /// <summary>Cylinder along the local Y axis, from baseCenter up by height.</summary>
        public void AddCylinder(Vector3 baseCenter, float radius, float height, int segments, Quaternion rotation,
            bool capTop = true, bool capBottom = true, float uvScale = 1f)
        {
            segments = Mathf.Max(3, segments);
            float circ = 2f * Mathf.PI * radius;
            int start = Vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 wn = rotation * dir;
                float u = i / (float)segments * circ / uvScale;
                AddVertex(baseCenter + rotation * (dir * radius), wn, new Vector2(u, 0f));
                AddVertex(baseCenter + rotation * (dir * radius + Vector3.up * height), wn, new Vector2(u, height / uvScale));
            }
            for (int i = 0; i < segments; i++)
            {
                int b0 = start + i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                Triangles.Add(b0); Triangles.Add(t0); Triangles.Add(t1);
                Triangles.Add(b0); Triangles.Add(t1); Triangles.Add(b1);
            }
            if (capTop) AddCap(baseCenter + rotation * (Vector3.up * height), radius, segments, rotation, true);
            if (capBottom) AddCap(baseCenter, radius, segments, rotation, false);
        }

        void AddCap(Vector3 center, float radius, int segments, Quaternion rotation, bool top)
        {
            Vector3 n = rotation * (top ? Vector3.up : Vector3.down);
            int c = AddVertex(center, n, new Vector2(0.5f, 0.5f));
            int first = Vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                AddVertex(center + rotation * (dir * radius), n, new Vector2(0.5f + dir.x * 0.5f, 0.5f + dir.z * 0.5f));
            }
            for (int i = 0; i < segments; i++)
            {
                int p0 = first + i, p1 = first + i + 1;
                if (top) { Triangles.Add(c); Triangles.Add(p1); Triangles.Add(p0); }
                else { Triangles.Add(c); Triangles.Add(p0); Triangles.Add(p1); }
            }
        }

        /// <summary>Tube (cylinder without caps) between two points.</summary>
        public void AddTube(Vector3 from, Vector3 to, float radius, int segments = 8, bool caps = true)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 1e-5f) return;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, d / len);
            AddCylinder(from, radius, len, segments, rot, caps, caps);
        }

        /// <summary>
        /// Surface of revolution around the local Y axis. Profile points are (radius, y);
        /// listed bottom to top they produce an outward facing surface.
        /// </summary>
        public void AddLathe(Vector3 origin, Quaternion rotation, IList<Vector2> profile, int segments,
            float scaleX = 1f, float scaleZ = 1f, float uRepeat = 1f)
        {
            int count = profile.Count;
            if (count < 2) return;
            segments = Mathf.Max(3, segments);
            // per-point 2D normals, averaged between adjacent segments
            var n2 = new Vector2[count];
            for (int k = 0; k < count; k++)
            {
                Vector2 acc = Vector2.zero;
                if (k > 0) acc += SegNormal(profile[k - 1], profile[k]);
                if (k < count - 1) acc += SegNormal(profile[k], profile[k + 1]);
                n2[k] = acc.sqrMagnitude > 1e-8f ? acc.normalized : Vector2.right;
            }
            int start = Vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                for (int k = 0; k < count; k++)
                {
                    Vector2 p = profile[k];
                    var local = new Vector3(ca * p.x * scaleX, p.y, sa * p.x * scaleZ);
                    var ln = new Vector3(ca * n2[k].x / Mathf.Max(0.01f, scaleX), n2[k].y, sa * n2[k].x / Mathf.Max(0.01f, scaleZ)).normalized;
                    AddVertex(origin + rotation * local, rotation * ln,
                        new Vector2(i / (float)segments * uRepeat, k / (float)(count - 1)));
                }
            }
            for (int i = 0; i < segments; i++)
            {
                for (int k = 0; k < count - 1; k++)
                {
                    int b0 = start + i * count + k;
                    int t0 = b0 + 1;
                    int b1 = start + (i + 1) * count + k;
                    int t1 = b1 + 1;
                    Triangles.Add(b0); Triangles.Add(t0); Triangles.Add(t1);
                    Triangles.Add(b0); Triangles.Add(t1); Triangles.Add(b1);
                }
            }
        }

        static Vector2 SegNormal(Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            var n = new Vector2(d.y, -d.x);
            return n.sqrMagnitude > 1e-10f ? n.normalized : Vector2.zero;
        }

        public void AddSphere(Vector3 center, float radius, int segments = 12, int rings = 8,
            float scaleX = 1f, float scaleY = 1f, float scaleZ = 1f)
        {
            var profile = new List<Vector2>(rings + 1);
            for (int k = 0; k <= rings; k++)
            {
                float t = -Mathf.PI * 0.5f + Mathf.PI * k / rings;
                profile.Add(new Vector2(Mathf.Cos(t) * radius, Mathf.Sin(t) * radius * scaleY));
            }
            AddLathe(center, Quaternion.identity, profile, segments, scaleX, scaleZ);
        }

        /// <summary>Capsule hanging down the local -Y axis from origin (used for limbs).</summary>
        public void AddLimb(Vector3 origin, Quaternion rotation, float length, float radiusTop, float radiusBottom,
            int segments = 10, float depthScale = 1f)
        {
            var profile = new List<Vector2>();
            int capSteps = 4;
            // bottom cap (going up from the lowest point)
            for (int k = 0; k <= capSteps; k++)
            {
                float t = -Mathf.PI * 0.5f + Mathf.PI * 0.5f * k / capSteps;
                profile.Add(new Vector2(Mathf.Cos(t) * radiusBottom, -length + Mathf.Sin(t) * radiusBottom + radiusBottom));
            }
            for (int k = 0; k <= capSteps; k++)
            {
                float t = Mathf.PI * 0.5f * k / capSteps;
                profile.Add(new Vector2(Mathf.Cos(t) * radiusTop, -radiusTop + Mathf.Sin(t) * radiusTop));
            }
            AddLathe(origin, rotation, profile, segments, 1f, depthScale);
        }

        /// <summary>Curved strip (mudguard) following an arc around the X axis.</summary>
        public void AddArcStrip(Vector3 center, float radius, float fromDeg, float toDeg, float width, float thickness, int steps)
        {
            steps = Mathf.Max(1, steps);
            for (int i = 0; i < steps; i++)
            {
                float a0 = Mathf.Lerp(fromDeg, toDeg, i / (float)steps) * Mathf.Deg2Rad;
                float a1 = Mathf.Lerp(fromDeg, toDeg, (i + 1) / (float)steps) * Mathf.Deg2Rad;
                Vector3 p0 = center + new Vector3(0f, Mathf.Sin(a0), Mathf.Cos(a0)) * radius;
                Vector3 p1 = center + new Vector3(0f, Mathf.Sin(a1), Mathf.Cos(a1)) * radius;
                Vector3 mid = (p0 + p1) * 0.5f;
                Vector3 dir = p1 - p0;
                float len = dir.magnitude;
                if (len < 1e-5f) continue;
                Vector3 outward = (mid - center).normalized;
                Quaternion rot = Quaternion.LookRotation(dir / len, outward);
                AddBox(mid, new Vector3(width, thickness, len * 1.04f), rot, Vector2.one);
            }
        }

        /// <summary>
        /// Flat strip following a polyline on the ground (paths, trails), facing up, with
        /// mitred joints. U runs across the strip, V along it (in metres / uvScale).
        /// </summary>
        public void AddRibbon(IList<Vector3> points, float width, float uvScale = 2f)
        {
            if (points == null || points.Count < 2) return;
            float half = width * 0.5f, v = 0f;
            int start = Vertices.Count;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 prev = points[Mathf.Max(0, i - 1)], next = points[Mathf.Min(points.Count - 1, i + 1)];
                Vector3 dir = next - prev;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-8f) dir = Vector3.forward;
                dir.Normalize();
                Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                // mitre: keep the strip width constant at bends
                float mitre = 1f;
                if (i > 0 && i < points.Count - 1)
                {
                    Vector3 d0 = points[i] - points[i - 1]; d0.y = 0f;
                    Vector3 d1 = points[i + 1] - points[i]; d1.y = 0f;
                    if (d0.sqrMagnitude > 1e-8f && d1.sqrMagnitude > 1e-8f)
                    {
                        float cos = Vector3.Dot(d0.normalized, d1.normalized);
                        mitre = 1f / Mathf.Max(0.5f, Mathf.Sqrt((1f + cos) * 0.5f));
                    }
                }
                if (i > 0) v += Vector3.Distance(points[i], points[i - 1]) / uvScale;
                AddVertex(points[i] - side * half * mitre, Vector3.up, new Vector2(0f, v));
                AddVertex(points[i] + side * half * mitre, Vector3.up, new Vector2(width / uvScale, v));
            }
            for (int i = 0; i < points.Count - 1; i++)
            {
                int l0 = start + i * 2, r0 = l0 + 1, l1 = l0 + 2, r1 = l0 + 3;
                Triangles.Add(l0); Triangles.Add(l1); Triangles.Add(r1);
                Triangles.Add(l0); Triangles.Add(r1); Triangles.Add(r0);
            }
        }

        /// <summary>Flat filled ellipse facing up (ponds, lawns, sand pits).</summary>
        public void AddDisc(Vector3 center, float radiusX, float radiusZ, int segments, float uvScale = 2f)
        {
            int c = AddVertex(center, Vector3.up, new Vector2(center.x, center.z) / uvScale);
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var p = center + new Vector3(Mathf.Cos(a) * radiusX, 0f, Mathf.Sin(a) * radiusZ);
                AddVertex(p, Vector3.up, new Vector2(p.x, p.z) / uvScale);
            }
            for (int i = 0; i < segments; i++)
            {
                Triangles.Add(c); Triangles.Add(c + 2 + i); Triangles.Add(c + 1 + i);
            }
        }

        /// <summary>Appends another mesh transformed by a matrix (no non-uniform scale).</summary>
        public void Append(MeshData other, Matrix4x4 m)
        {
            int offset = Vertices.Count;
            for (int i = 0; i < other.Vertices.Count; i++)
            {
                Vertices.Add(m.MultiplyPoint3x4(other.Vertices[i]));
                Normals.Add(m.MultiplyVector(other.Normals[i]).normalized);
                UVs.Add(other.UVs[i]);
            }
            for (int i = 0; i < other.Triangles.Count; i++) Triangles.Add(other.Triangles[i] + offset);
        }

        public Mesh ToMesh(string name, bool tangents = false)
        {
            var mesh = new Mesh { name = name };
            if (Vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(Vertices);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, UVs);
            mesh.SetTriangles(Triangles, 0);
            mesh.RecalculateBounds();
            if (tangents) mesh.RecalculateTangents();
            return mesh;
        }
    }
}
