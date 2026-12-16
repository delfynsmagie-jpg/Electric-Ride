using System.Collections.Generic;
using ElectricRide.Core;
using ElectricRide.Scooter;
using UnityEngine;

namespace ElectricRide.City
{
    /// <summary>
    /// Shops you walk into: hollow buildings with a glass front, an automatic door, a lit
    /// interior and the furniture of each trade (showroom, repair shop, custom lab, clothes
    /// shop, delivery depot). Static geometry is batched with the rest of the city; the
    /// living parts (door, staff, displayed scooters, lights) are listed in a ShopLayout
    /// and created by ShopDirector.
    /// </summary>
    public sealed partial class PropFactory
    {
        /// <summary>A local frame inside a shop: origin on the floor, +Z forward.</summary>
        struct Fr
        {
            public Vector3 o;
            public Quaternion r;
            public Vector3 P(float x, float y, float z) => o + r * new Vector3(x, y, z);
            public Fr Sub(float x, float z, float yaw, float y = 0f) => new Fr { o = P(x, y, z), r = r * Quaternion.Euler(0f, yaw, 0f) };
        }

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
        static Material Mat(string key, Color c, float smooth = 0.3f, float metal = 0f) => MaterialLibrary.Lit(key, c, smooth, metal);
        static Material Paint(Color c, float smooth = 0.35f, float metal = 0f) => MaterialLibrary.Lit("paint_" + Hex(c) + "_" + Mathf.RoundToInt(smooth * 10f) + Mathf.RoundToInt(metal * 10f), c, smooth, metal);
        static Material Neon(Color c, float k = 3f) => MaterialLibrary.Emissive("neon_" + Hex(c) + "_" + Mathf.RoundToInt(k * 10f), c, c * k);

        void Box(Fr f, Material mat, float x, float y, float z, float sx, float sy, float sz, BoxFaces faces = BoxFaces.All, float uv = 1f,
            bool shadows = true, float yaw = 0f)
        {
            Vector3 c = f.P(x, y, z);
            Quaternion rot = yaw != 0f ? f.r * Quaternion.Euler(0f, yaw, 0f) : f.r;
            b.Get(mat, c, shadows).AddBox(c, new Vector3(sx, sy, sz), rot, new Vector2(uv, uv), faces);
        }

        /// <summary>
        /// Flat picture facing +Z with its texture mapped once across it (signs, posters,
        /// prints). Box() maps textures by the metre, which suits tiling surfaces only.
        /// </summary>
        void Face(Fr f, Material mat, float x, float y, float z, float w, float h, float yaw = 0f)
        {
            Vector3 c = f.P(x, y, z);
            Quaternion rot = yaw != 0f ? f.r * Quaternion.Euler(0f, yaw, 0f) : f.r;
            b.Get(mat, c, false).AddBox(c, new Vector3(w, h, 0.002f), rot, new Vector2(w, h), BoxFaces.PosZ);
        }

        void BoxR(Fr f, Material mat, float x, float y, float z, float sx, float sy, float sz, Quaternion local, bool shadows = true)
        {
            Vector3 c = f.P(x, y, z);
            b.Get(mat, c, shadows).AddBox(c, new Vector3(sx, sy, sz), f.r * local, Vector2.one);
        }

        void Col(Fr f, float x, float y, float z, float sx, float sy, float sz, float yaw = 0f)
        {
            AddBoxCollider(f.P(x, y, z), new Vector3(sx, sy, sz), yaw != 0f ? f.r * Quaternion.Euler(0f, yaw, 0f) : f.r);
        }

        /// <summary>Upright cylinder (or along 'local' axis) from its base centre.</summary>
        void Cyl(Fr f, Material mat, float x, float y, float z, float radius, float height, int seg = 16, Quaternion? local = null, bool shadows = true)
        {
            Vector3 c = f.P(x, y, z);
            b.Get(mat, c, shadows).AddCylinder(c, radius, height, seg, f.r * (local ?? Quaternion.identity));
        }

        void Ball(Fr f, Material mat, float x, float y, float z, float radius, int seg = 10)
        {
            Vector3 c = f.P(x, y, z);
            b.Get(mat, c).AddSphere(c, radius, seg, Mathf.Max(4, seg * 2 / 3));
        }

        void Tube(Fr f, Material mat, Vector3 a, Vector3 c, float radius, int seg = 8)
        {
            Vector3 wa = f.P(a.x, a.y, a.z), wc = f.P(c.x, c.y, c.z);
            b.Get(mat, wa).AddTube(wa, wc, radius, seg);
        }

        // ================================================================== shell

        /// <summary>
        /// Hollow shop: outer walls, painted inner walls, ceiling with light panels, floor,
        /// glass front with a door opening at 'doorX', sign band, rooftop sign, canopy over
        /// the door and a totem on the pavement.
        /// </summary>
        public ShopLayout EnterableShop(string id, string name, Vector3 c, Vector3 front, float width, float depth, float height, float doorX,
            Material wallMat, Material accentMat, Material floorMat, Material innerWall, float floorUv = 2f, float ceilingMax = 99f)
        {
            var rot = Quaternion.LookRotation(front, Vector3.up);
            var L = new ShopLayout { id = id, name = name, center = c, rotation = rot, width = width, depth = depth, height = height };
            float glassH = height - 1.9f;
            // a false ceiling at shop height: a tall shell under a low ceiling, as in real
            // shops, so the room feels furnished rather than hangar-like
            L.ceiling = Mathf.Min(glassH + 0.35f, ceilingMax);
            var S = new Fr { o = c, r = rot };
            float hw = width * 0.5f, hd = depth * 0.5f;
            const float T = 0.3f;

            // outer skin (back and sides) and inner skin
            Box(S, wallMat, 0f, height * 0.5f, -hd + T * 0.5f, width, height, T, BoxFaces.NegZ, 2f);
            Box(S, wallMat, -hw + T * 0.5f, height * 0.5f, 0f, T, height, depth, BoxFaces.NegX | BoxFaces.PosZ, 2f);
            Box(S, wallMat, hw - T * 0.5f, height * 0.5f, 0f, T, height, depth, BoxFaces.PosX | BoxFaces.PosZ, 2f);
            float innerH = L.ceiling + 0.12f;
            Box(S, innerWall, 0f, innerH * 0.5f, -hd + T * 0.5f, width - 2f * T, innerH, T, BoxFaces.PosZ, 2f);
            Box(S, innerWall, -hw + T * 0.5f, innerH * 0.5f, 0f, T, innerH, depth - 0.1f, BoxFaces.PosX, 2f);
            Box(S, innerWall, hw - T * 0.5f, innerH * 0.5f, 0f, T, innerH, depth - 0.1f, BoxFaces.NegX, 2f);
            // skirting
            var skirting = Mat("shop_skirting", new Color(0.16f, 0.16f, 0.17f), 0.4f);
            Box(S, skirting, 0f, 0.06f, -hd + T + 0.01f, width - 2f * T, 0.12f, 0.02f, BoxFaces.PosZ, 1f, false);
            Box(S, skirting, -hw + T + 0.01f, 0.06f, 0f, 0.02f, 0.12f, depth - 0.2f, BoxFaces.PosX, 1f, false);
            Box(S, skirting, hw - T - 0.01f, 0.06f, 0f, 0.02f, 0.12f, depth - 0.2f, BoxFaces.NegX, 1f, false);
            AddBoxCollider(S.P(0f, height * 0.5f, -hd + T * 0.5f), new Vector3(width, height, T), rot);
            AddBoxCollider(S.P(-hw + T * 0.5f, height * 0.5f, 0f), new Vector3(T, height, depth), rot);
            AddBoxCollider(S.P(hw - T * 0.5f, height * 0.5f, 0f), new Vector3(T, height, depth), rot);

            // roof, cornice, ceiling, floor
            Box(S, m.roof, 0f, height + 0.1f, 0f, width + 0.3f, 0.2f, depth + 0.3f, BoxFaces.AllButBottom, 4f);
            Box(S, m.concrete, 0f, height - 0.15f, 0f, width + 0.35f, 0.3f, depth + 0.35f, BoxFaces.Sides | BoxFaces.NegY);
            // false ceiling in square acoustic tiles (60 cm)
            var tiles = MaterialLibrary.Lit("shop_ceiling_tiles", Color.white, 0.06f, 0f,
                ProceduralTextures.Pavers(new Color(0.9f, 0.9f, 0.88f), 4, 77, 128, 0.035f));
            Box(S, tiles, 0f, L.ceiling + 0.05f, 0f, width - 2f * T, 0.1f, depth - 0.1f, BoxFaces.NegY, 2.4f, false);
            Box(S, floorMat, 0f, 0.006f, -0.05f, width - 2f * T, 0.012f, depth - 0.15f, BoxFaces.PosY, floorUv, false);
            // bulkhead behind the top of the glass, down to the false ceiling
            float glassTop = glassH + 0.35f;
            if (glassTop - L.ceiling > 0.05f)
            {
                float bh = glassTop - L.ceiling + 0.12f;
                Box(S, Mat("shop_bulkhead", new Color(0.11f, 0.11f, 0.12f), 0.3f), 0f, L.ceiling - 0.06f + bh * 0.5f, hd - 0.3f,
                    width - 2f * T, bh, 0.12f, BoxFaces.PosZ | BoxFaces.NegZ | BoxFaces.NegY, 1f, false);
            }

            // glass front with the door opening
            float doorW = L.doorWidth;
            Vector3 face = S.P(0f, 0f, hd);
            var glass = MaterialLibrary.Glass("shop_glass", new Color(0.72f, 0.82f, 0.86f, 0.2f));
            var frame = m.shopFrame;
            float left0 = -hw + 0.3f, left1 = doorX - doorW * 0.5f - 0.1f, right0 = doorX + doorW * 0.5f + 0.1f, right1 = hw - 0.3f;
            foreach (var seg in new[] { new Vector2(left0, left1), new Vector2(right0, right1) })
            {
                float len = seg.y - seg.x;
                if (len < 0.2f) continue;
                float mid = (seg.x + seg.y) * 0.5f;
                Box(S, glass, mid, glassH * 0.5f + 0.1f, hd - 0.05f, len, glassH, 0.02f, BoxFaces.PosZ, 1f, false);
                Box(S, frame, mid, 0.1f, hd - 0.02f, len, 0.2f, 0.12f);
                AddBoxCollider(S.P(mid, glassH * 0.5f + 0.1f, hd - 0.05f), new Vector3(len, glassH + 0.2f, 0.2f), rot);
                int panes = Mathf.Max(1, Mathf.RoundToInt(len / 3.2f));
                for (int i = 0; i <= panes; i++)
                {
                    float x = seg.x + i * len / panes;
                    Box(S, frame, x, glassH * 0.5f + 0.1f, hd - 0.02f, 0.12f, glassH, 0.1f);
                }
            }
            // transom over the door, its frame and the threshold
            float transomH = glassH + 0.1f - L.doorHeight;
            if (transomH > 0.1f)
            {
                Box(S, glass, doorX, L.doorHeight + transomH * 0.5f, hd - 0.05f, doorW + 0.2f, transomH, 0.02f, BoxFaces.PosZ, 1f, false);
                AddBoxCollider(S.P(doorX, L.doorHeight + transomH * 0.5f + 0.05f, hd - 0.05f), new Vector3(doorW + 0.2f, transomH, 0.2f), rot);
            }
            Box(S, frame, doorX, L.doorHeight + 0.06f, hd - 0.02f, doorW + 0.3f, 0.14f, 0.14f);
            foreach (float s in new[] { -1f, 1f })
                Box(S, frame, doorX + s * (doorW * 0.5f + 0.08f), L.doorHeight * 0.5f, hd - 0.02f, 0.14f, L.doorHeight, 0.14f);
            Box(S, Mat("shop_threshold", new Color(0.55f, 0.56f, 0.58f), 0.6f, 0.8f), doorX, 0.008f, hd - 0.1f, doorW, 0.016f, 0.6f, BoxFaces.PosY, 1f, false);
            Box(S, frame, 0f, glassH + 0.15f, hd - 0.02f, width - 0.4f, 0.14f, 0.1f);
            // door motor housing
            Box(S, m.darkMetal, doorX, L.doorHeight + 0.28f, hd - 0.16f, doorW * 2f + 0.4f, 0.3f, 0.22f);
            L.door = S.P(doorX, 0f, hd - 0.05f);

            // sign band in the shop colour with the big sign
            float fasciaH = height - glassH - 0.25f;
            Box(S, accentMat, 0f, glassH + 0.22f + fasciaH * 0.5f, hd + 0.1f, width + 0.2f, fasciaH, 0.2f);
            float signW = Mathf.Min(width - 1f, fasciaH * 0.85f * 4f);
            float signH = signW / 4f;
            var sign = m.Sign(id);
            Face(S, sign, 0f, glassH + 0.22f + fasciaH * 0.5f, hd + 0.215f, signW, signH);
            // rooftop sign
            Vector3 up = Vector3.up;
            float roofY = height + 0.2f + signH * 0.6f;
            Box(S, m.darkMetal, 0f, roofY - signH * 0.6f, hd - 0.8f, signW * 0.9f, 0.12f, 0.4f);
            foreach (float s in new[] { -0.35f, 0.35f })
                Box(S, m.darkMetal, s * signW, roofY - signH * 0.3f, hd - 0.8f, 0.1f, signH * 0.6f, 0.1f);
            Box(S, m.shopFrame, 0f, roofY, hd - 0.86f, signW * 1.2f + 0.2f, signH * 1.2f + 0.2f, 0.1f);
            Face(S, sign, 0f, roofY, hd - 0.79f, signW * 1.2f, signH * 1.2f);
            // canopy over the door
            var canopy = S.Sub(doorX, hd + 1.0f, 0f, L.doorHeight + 0.55f);
            BoxR(canopy, m.darkMetal, 0f, 0f, 0f, doorW + 2.4f, 0.08f, 2f, Quaternion.Euler(8f, 0f, 0f));
            // totem at the pavement edge, on the side away from the door
            float tx = doorX > 0f ? -hw + 1.2f : hw - 1.2f;
            var totem = S.Sub(tx, hd + 3.2f, 0f);
            Box(totem, m.darkMetal, 0f, 1.4f, 0f, 1.2f, 2.8f, 0.3f);
            Face(totem, sign, 0f, 2.45f, 0.16f, 1.12f, 0.28f);
            Box(totem, accentMat, 0f, 1.2f, 0.16f, 1.0f, 1.6f, 0.02f, BoxFaces.PosZ);
            Col(totem, 0f, 1.4f, 0f, 1.2f, 2.8f, 0.3f);

            // finish of the room: a wainscot in the shop colour with a rail, an LED line in the
            // shop colour along the top of the walls, track spots aimed at the walls
            Color accent = accentMat != null && accentMat.HasProperty("_BaseColor") ? accentMat.GetColor("_BaseColor") : new Color(0.24f, 0.86f, 0.52f);
            var wainscot = Mat("shop_wainscot_" + Hex(accent), Color.Lerp(accent, new Color(0.08f, 0.08f, 0.09f), 0.55f), 0.45f);
            var rail = Mat("shop_rail", new Color(0.78f, 0.79f, 0.8f), 0.7f, 0.8f);
            const float WH = 1.05f;
            Box(S, wainscot, 0f, WH * 0.5f, -hd + T + 0.015f, width - 2f * T - 0.02f, WH, 0.03f, BoxFaces.PosZ | BoxFaces.PosY, 1f, false);
            Box(S, wainscot, -hw + T + 0.015f, WH * 0.5f, 0f, 0.03f, WH, depth - 0.4f, BoxFaces.PosX | BoxFaces.PosY, 1f, false);
            Box(S, wainscot, hw - T - 0.015f, WH * 0.5f, 0f, 0.03f, WH, depth - 0.4f, BoxFaces.NegX | BoxFaces.PosY, 1f, false);
            Box(S, rail, 0f, WH + 0.02f, -hd + T + 0.035f, width - 2f * T - 0.02f, 0.04f, 0.03f, BoxFaces.All, 1f, false);
            Box(S, rail, -hw + T + 0.035f, WH + 0.02f, 0f, 0.03f, 0.04f, depth - 0.4f, BoxFaces.All, 1f, false);
            Box(S, rail, hw - T - 0.035f, WH + 0.02f, 0f, 0.03f, 0.04f, depth - 0.4f, BoxFaces.All, 1f, false);
            var led = Neon(accent, 2.4f);
            Box(S, led, 0f, L.ceiling - 0.04f, -hd + T + 0.02f, width - 2f * T - 0.1f, 0.03f, 0.03f, BoxFaces.PosZ | BoxFaces.NegY, 1f, false);
            Box(S, led, -hw + T + 0.02f, L.ceiling - 0.04f, 0f, 0.03f, 0.03f, depth - 0.5f, BoxFaces.PosX | BoxFaces.NegY, 1f, false);
            Box(S, led, hw - T - 0.02f, L.ceiling - 0.04f, 0f, 0.03f, 0.03f, depth - 0.5f, BoxFaces.NegX | BoxFaces.NegY, 1f, false);
            var spotBody = m.darkMetal;
            var spotLens = MaterialLibrary.Emissive("shop_spot_lens", Color.white, new Color(2.6f, 2.4f, 2f));
            foreach (float sx in new[] { -1f, 1f })
            {
                float trackX = sx * (hw - T - 0.9f);
                Box(S, spotBody, trackX, L.ceiling - 0.02f, 0f, 0.05f, 0.03f, depth - 1.2f, BoxFaces.All, 1f, false);
                for (float z = -hd + 1.4f; z < hd - 1.4f; z += 1.8f)
                {
                    Cyl(S, spotBody, trackX, L.ceiling - 0.2f, z, 0.05f, 0.16f, 10, null, false);
                    Box(S, spotLens, trackX, L.ceiling - 0.205f, z, 0.07f, 0.01f, 0.07f, BoxFaces.NegY, 1f, false);
                }
            }

            // ceiling light panels on a grid
            var panel = MaterialLibrary.Emissive("shop_light_panel", Color.white, new Color(2.1f, 2.05f, 1.95f));
            int nx = Mathf.Max(2, Mathf.RoundToInt(width / 5f)), nz = Mathf.Max(2, Mathf.RoundToInt(depth / 5f));
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                {
                    float x = -hw + (i + 0.5f) * width / nx, z = -hd + (k + 0.5f) * depth / nz;
                    Box(S, panel, x, L.ceiling - 0.01f, z, 1.2f, 0.03f, 0.6f, BoxFaces.NegY, 1f, false);
                }
            return L;
        }

        // ================================================================== furniture

        /// <summary>Reception desk; the staff stand behind it (-Z), the customer in front (+Z).</summary>
        void Counter(ShopLayout L, Fr f, float w, Material frontMat, Material topMat)
        {
            var body = Mat("counter_body", new Color(0.92f, 0.92f, 0.9f), 0.35f);
            Box(f, body, 0f, 0.52f, 0f, w, 1.04f, 0.7f);
            Box(f, topMat, 0f, 1.065f, 0.02f, w + 0.1f, 0.05f, 0.82f);
            Box(f, frontMat, 0f, 0.56f, 0.355f, w - 0.1f, 0.66f, 0.02f, BoxFaces.PosZ);
            Box(f, Neon(new Color(1f, 1f, 1f), 1.6f), 0f, 0.08f, 0.33f, w - 0.1f, 0.02f, 0.02f, BoxFaces.PosZ | BoxFaces.NegY, 1f, false);
            // terminal and card reader
            Box(f, m.darkMetal, w * 0.28f, 1.12f, -0.12f, 0.08f, 0.06f, 0.08f);
            BoxR(f, m.darkMetal, w * 0.28f, 1.3f, -0.12f, 0.42f, 0.28f, 0.03f, Quaternion.Euler(-12f, 180f, 0f));
            BoxR(f, MaterialLibrary.Emissive("counter_screen", new Color(0.05f, 0.08f, 0.1f), new Color(0.35f, 0.65f, 0.9f)),
                w * 0.28f, 1.3f, -0.137f, 0.38f, 0.24f, 0.005f, Quaternion.Euler(-12f, 180f, 0f), false);
            Box(f, m.darkMetal, -w * 0.25f, 1.11f, 0.15f, 0.08f, 0.04f, 0.14f);
            Col(f, 0f, 0.55f, 0f, w + 0.1f, 1.1f, 0.85f);
            L.staff = new Spot(f.P(0f, 0f, -0.75f), f.r);
            L.counter = new Spot(f.P(0f, 0f, 1.05f), f.r * Quaternion.Euler(0f, 180f, 0f));
        }

        void Podium(Fr f, float w, float d, Material top)
        {
            Box(f, Mat("podium_side", new Color(0.12f, 0.12f, 0.13f), 0.5f), 0f, 0.12f, 0f, w, 0.24f, d, BoxFaces.Sides);
            Box(f, top, 0f, 0.245f, 0f, w, 0.01f, d, BoxFaces.PosY);
            Box(f, Neon(new Color(0.85f, 0.95f, 1f), 1.4f), 0f, 0.015f, d * 0.5f + 0.01f, w - 0.1f, 0.02f, 0.02f, BoxFaces.PosZ, 1f, false);
            Col(f, 0f, 0.12f, 0f, w, 0.24f, d);
        }

        void Plant(Fr f, float x, float z, float scale)
        {
            var pot = Mat("plant_pot", new Color(0.18f, 0.18f, 0.19f), 0.35f);
            Cyl(f, pot, x, 0f, z, 0.24f * scale, 0.5f * scale, 14);
            var leaf = m.leaves != null && m.leaves.Length > 0 ? m.leaves[0] : Mat("plant_leaf", new Color(0.12f, 0.35f, 0.12f), 0.2f);
            Ball(f, leaf, x, 0.85f * scale, z, 0.38f * scale, 9);
            Ball(f, leaf, x + 0.18f * scale, 1.15f * scale, z - 0.05f * scale, 0.3f * scale, 8);
            Ball(f, leaf, x - 0.16f * scale, 1.25f * scale, z + 0.08f * scale, 0.26f * scale, 8);
            Col(f, x, 0.6f * scale, z, 0.5f * scale, 1.2f * scale, 0.5f * scale);
        }

        void Sofa(Fr f, Material leather)
        {
            Box(f, leather, 0f, 0.22f, 0f, 2.1f, 0.44f, 0.86f);
            Box(f, leather, 0f, 0.62f, -0.33f, 2.1f, 0.46f, 0.2f);
            foreach (float s in new[] { -1f, 1f }) Box(f, leather, s * 0.98f, 0.33f, 0f, 0.18f, 0.66f, 0.86f);
            foreach (float s in new[] { -0.47f, 0.47f }) Box(f, leather, s, 0.49f, 0.04f, 0.88f, 0.1f, 0.7f);
            Col(f, 0f, 0.45f, 0f, 2.1f, 0.9f, 0.86f);
        }

        void LowTable(Fr f, float w, float d)
        {
            Box(f, Mat("table_oak", new Color(0.55f, 0.4f, 0.26f), 0.35f), 0f, 0.42f, 0f, w, 0.05f, d);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Box(f, m.darkMetal, sx * (w * 0.5f - 0.06f), 0.2f, sz * (d * 0.5f - 0.06f), 0.04f, 0.4f, 0.04f);
            Col(f, 0f, 0.22f, 0f, w, 0.45f, d);
        }

        /// <summary>Open helmet shell (quarter-sphere lathe) facing +Z of the frame.</summary>
        void HelmetModel(Fr f, float x, float y, float z, Color c, float yaw = 0f)
        {
            var prof = new List<Vector2>();
            for (int i = 0; i <= 6; i++)
            {
                float a = Mathf.Lerp(-0.1f, Mathf.PI * 0.5f, i / 6f);
                prof.Add(new Vector2(Mathf.Cos(a) * 0.15f, Mathf.Sin(a) * 0.15f));
            }
            Vector3 p = f.P(x, y, z);
            b.Get(Paint(c, 0.8f, 0.2f), p).AddLathe(p, f.r * Quaternion.Euler(0f, yaw, 0f), prof, 14, 0.92f, 1.12f);
            Vector3 visor = f.P(x, y + 0.03f, z) + f.r * Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 0.16f);
            b.Get(m.darkMetal, visor).AddBox(visor, new Vector3(0.2f, 0.02f, 0.05f), f.r * Quaternion.Euler(-12f, yaw, 0f), Vector2.one);
        }

        void WallShelves(Fr f, float w, float h, int levels, float d, Material board, Material post)
        {
            foreach (float s in new[] { -1f, 1f }) Box(f, post, s * (w * 0.5f - 0.03f), h * 0.5f, 0f, 0.05f, h, d);
            for (int i = 0; i < levels; i++)
            {
                float y = 0.25f + i * (h - 0.35f) / Mathf.Max(1, levels - 1);
                Box(f, board, 0f, y, 0f, w, 0.035f, d);
            }
            Col(f, 0f, h * 0.5f, 0f, w, h, d);
        }

        /// <summary>T-shirt hanging from a rail along X (the shirt faces ±Z).</summary>
        void HangingShirt(Fr f, float x, float railY, float z, Color c)
        {
            var cloth = Mat("fabric_" + Hex(c), c, 0.12f);
            Box(f, m.chrome, x, railY - 0.05f, z, 0.012f, 0.1f, 0.012f);
            Box(f, cloth, x, railY - 0.42f, z, 0.035f, 0.62f, 0.46f);
            Box(f, cloth, x, railY - 0.17f, z, 0.035f, 0.18f, 0.7f);
        }

        void ClothesRack(Fr f, float length, IList<Color> colors, int offset)
        {
            const float railY = 1.5f;
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * length * 0.5f;
                Box(f, m.chrome, x, railY * 0.5f, 0f, 0.04f, railY, 0.04f);
                Box(f, m.chrome, x, 0.02f, 0f, 0.06f, 0.04f, 0.55f);
            }
            Tube(f, m.chrome, new Vector3(-length * 0.5f, railY, 0f), new Vector3(length * 0.5f, railY, 0f), 0.016f);
            int n = Mathf.Max(3, Mathf.FloorToInt(length / 0.13f) - 1);
            for (int i = 0; i < n; i++)
            {
                float x = -length * 0.5f + 0.12f + i * (length - 0.24f) / (n - 1);
                HangingShirt(f, x, railY, 0f, colors[(i / 2 + offset) % colors.Count]);
            }
            Col(f, 0f, 0.8f, 0f, length + 0.1f, 1.6f, 0.6f);
        }

        void FoldedTable(Fr f, IList<Color> colors, int offset)
        {
            Box(f, Mat("table_white_oak", new Color(0.78f, 0.68f, 0.52f), 0.3f), 0f, 0.82f, 0f, 2.0f, 0.06f, 1.0f);
            foreach (float s in new[] { -1f, 1f }) Box(f, m.darkMetal, s * 0.92f, 0.4f, 0f, 0.06f, 0.8f, 0.9f);
            int k = offset;
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 2; j++)
                {
                    Color c = colors[k++ % colors.Count];
                    int stack = 3 + (i + j) % 3;
                    for (int s = 0; s < stack; s++)
                        Box(f, Mat("fabric_" + Hex(c), c, 0.12f), -0.72f + i * 0.48f, 0.88f + s * 0.06f, -0.22f + j * 0.44f, 0.36f, 0.055f, 0.3f);
                }
            Col(f, 0f, 0.45f, 0f, 2.0f, 0.9f, 1.0f);
        }

        void ShoeWall(Fr f, float w, IList<Color> colors)
        {
            var board = Mat("shelf_white", new Color(0.92f, 0.92f, 0.9f), 0.4f);
            WallShelves(f, w, 2.2f, 5, 0.34f, board, m.darkMetal);
            var sole = Mat("shoe_sole", new Color(0.9f, 0.9f, 0.88f), 0.3f);
            int k = 0;
            for (int lv = 0; lv < 5; lv++)
            {
                float y = 0.25f + lv * (2.2f - 0.35f) / 4f + 0.02f;
                for (float x = -w * 0.5f + 0.3f; x < w * 0.5f - 0.25f; x += 0.42f)
                {
                    Color c = colors[k++ % colors.Count];
                    var upper = Mat("shoe_" + Hex(c), c, 0.35f);
                    foreach (float s in new[] { -0.07f, 0.07f })
                    {
                        Box(f, sole, x + s, y + 0.015f, 0f, 0.1f, 0.03f, 0.27f);
                        Box(f, upper, x + s, y + 0.065f, -0.02f, 0.095f, 0.07f, 0.22f);
                    }
                }
            }
        }

        void FittingRooms(Fr f, int count, Color curtain)
        {
            var wall = Mat("fitting_wall", new Color(0.85f, 0.84f, 0.8f), 0.25f);
            var cloth = Mat("fabric_" + Hex(curtain), curtain, 0.1f);
            for (int i = 0; i <= count; i++)
                Box(f, wall, -count * 0.6f + i * 1.2f, 1.1f, 0f, 0.06f, 2.2f, 1.4f);
            Box(f, wall, 0f, 1.1f, -0.68f, count * 1.2f, 2.2f, 0.06f);
            for (int i = 0; i < count; i++)
            {
                float x = -count * 0.6f + 0.6f + i * 1.2f;
                Box(f, m.chrome, x, 2.15f, 0.68f, 1.2f, 0.02f, 0.02f);
                // curtain half drawn, with folds
                for (int k = 0; k < 4; k++)
                    Box(f, cloth, x - 0.42f + k * 0.12f, 1.12f, 0.66f + (k % 2) * 0.03f, 0.12f, 2.0f, 0.02f);
            }
            for (int i = 0; i <= count; i++) Col(f, -count * 0.6f + i * 1.2f, 1.1f, 0f, 0.08f, 2.2f, 1.4f);
            Col(f, 0f, 1.1f, -0.68f, count * 1.2f, 2.2f, 0.08f);
        }

        void Mirror(Fr f, float w, float h)
        {
            Box(f, m.darkMetal, 0f, h * 0.5f + 0.1f, 0f, w + 0.1f, h + 0.1f, 0.04f);
            Box(f, Mat("mirror", new Color(0.82f, 0.85f, 0.88f), 0.97f, 1f), 0f, h * 0.5f + 0.1f, 0.025f, w, h, 0.01f, BoxFaces.PosZ, 1f, false);
        }

        void Workbench(Fr f, float w)
        {
            var wood = Mat("bench_top", new Color(0.5f, 0.36f, 0.22f), 0.3f);
            var steel = Mat("bench_steel", new Color(0.18f, 0.32f, 0.5f), 0.45f, 0.4f);
            Box(f, wood, 0f, 0.92f, 0f, w, 0.06f, 0.75f);
            foreach (float s in new[] { -1f, 1f }) Box(f, steel, s * (w * 0.5f - 0.05f), 0.45f, 0f, 0.08f, 0.9f, 0.7f);
            Box(f, steel, 0f, 0.2f, 0f, w - 0.1f, 0.04f, 0.65f);
            // drawers on the right
            for (int i = 0; i < 3; i++)
            {
                Box(f, steel, w * 0.5f - 0.45f, 0.75f - i * 0.2f, 0.36f, 0.7f, 0.17f, 0.02f, BoxFaces.PosZ);
                Box(f, m.chrome, w * 0.5f - 0.45f, 0.75f - i * 0.2f, 0.38f, 0.3f, 0.02f, 0.02f);
            }
            // vice
            Box(f, steel, -w * 0.5f + 0.3f, 1.0f, 0.25f, 0.18f, 0.12f, 0.22f);
            Box(f, m.chrome, -w * 0.5f + 0.3f, 1.0f, 0.4f, 0.02f, 0.02f, 0.14f);
            // pegboard and tools
            var peg = Mat("pegboard", new Color(0.82f, 0.74f, 0.58f), 0.15f);
            Box(f, peg, 0f, 1.75f, -0.36f, w, 1.2f, 0.03f, BoxFaces.PosZ);
            var handleRed = Mat("tool_handle_red", new Color(0.75f, 0.08f, 0.07f), 0.4f);
            var handleYellow = Mat("tool_handle_yellow", new Color(0.95f, 0.72f, 0.08f), 0.4f);
            for (int i = 0; i < Mathf.FloorToInt(w / 0.16f) - 2; i++)
            {
                float x = -w * 0.5f + 0.25f + i * 0.16f;
                if (i % 3 == 0)
                {
                    // wrench
                    Box(f, m.chrome, x, 1.62f + (i % 2) * 0.05f, -0.33f, 0.035f, 0.22f + (i % 4) * 0.03f, 0.012f);
                    Box(f, m.chrome, x, 1.76f + (i % 2) * 0.05f + (i % 4) * 0.015f, -0.33f, 0.06f, 0.05f, 0.012f);
                }
                else if (i % 3 == 1)
                {
                    // screwdriver
                    Box(f, i % 2 == 0 ? handleRed : handleYellow, x, 1.95f, -0.32f, 0.035f, 0.11f, 0.035f);
                    Box(f, m.chrome, x, 1.84f, -0.32f, 0.008f, 0.12f, 0.008f);
                }
                else
                {
                    // pliers
                    Box(f, handleRed, x - 0.015f, 1.5f, -0.33f, 0.018f, 0.14f, 0.018f);
                    Box(f, handleRed, x + 0.015f, 1.5f, -0.33f, 0.018f, 0.14f, 0.018f);
                    Box(f, m.chrome, x, 1.6f, -0.33f, 0.04f, 0.07f, 0.014f);
                }
            }
            // tyre lever, multimeter and a battery pack on the bench
            Box(f, Mat("multimeter", new Color(0.95f, 0.75f, 0.1f), 0.4f), w * 0.15f, 0.98f, 0.05f, 0.1f, 0.05f, 0.18f);
            Box(f, m.darkMetal, -w * 0.12f, 1.0f, -0.05f, 0.32f, 0.1f, 0.12f);
            Box(f, Neon(new Color(0.24f, 0.86f, 0.52f), 1.5f), -w * 0.12f, 1.0f, 0.012f, 0.06f, 0.02f, 0.002f, BoxFaces.PosZ, 1f, false);
            Col(f, 0f, 0.48f, 0f, w, 0.96f, 0.75f);
        }

        void ToolCabinet(Fr f, Color c)
        {
            var paint = Paint(c, 0.6f, 0.3f);
            Box(f, paint, 0f, 0.58f, 0f, 0.72f, 1.0f, 0.48f);
            for (int i = 0; i < 6; i++)
            {
                float y = 0.2f + i * 0.155f;
                Box(f, m.darkMetal, 0f, y + 0.07f, 0.242f, 0.7f, 0.006f, 0.004f, BoxFaces.PosZ);
                Box(f, m.chrome, 0f, y, 0.25f, 0.46f, 0.02f, 0.02f);
            }
            foreach (float sx in new[] { -0.3f, 0.3f })
                foreach (float sz in new[] { -0.18f, 0.18f })
                    Cyl(f, m.rubber, sx, 0.05f, sz, 0.05f, 0.04f, 10, Quaternion.Euler(0f, 0f, 90f));
            Col(f, 0f, 0.55f, 0f, 0.72f, 1.1f, 0.48f);
        }

        /// <summary>Scooter tyre lying flat (or standing when 'standing').</summary>
        void Tyre(Fr f, float x, float y, float z, float r, bool standing, float yaw = 0f)
        {
            Quaternion q = standing ? Quaternion.Euler(0f, yaw, 90f) : Quaternion.identity;
            Vector3 c = f.P(x, y, z);
            float w = r * 0.42f, rim = r * 0.62f;
            Vector3 axis = f.r * q * Vector3.up;
            // tyre: sidewalls and rounded tread around the axis, the rim fills the middle
            var prof = new List<Vector2>
            {
                new Vector2(rim, -w * 0.45f), new Vector2(r * 0.93f, -w * 0.5f), new Vector2(r, -w * 0.28f),
                new Vector2(r, w * 0.28f), new Vector2(r * 0.93f, w * 0.5f), new Vector2(rim, w * 0.45f)
            };
            b.Get(Mat("shop_tyre", new Color(0.03f, 0.03f, 0.032f), 0.22f), c).AddLathe(c, f.r * q, prof, 22);
            b.Get(m.metal, c).AddCylinder(c - axis * w * 0.45f, rim, w * 0.9f, 16, f.r * q);
        }

        void TyreRack(Fr f, float w, int levels)
        {
            var post = Mat("rack_blue", new Color(0.1f, 0.25f, 0.55f), 0.45f, 0.3f);
            WallShelves(f, w, 2.3f, levels, 0.5f, m.metal, post);
            for (int lv = 0; lv < levels; lv++)
            {
                float y = 0.25f + lv * (2.3f - 0.35f) / Mathf.Max(1, levels - 1) + 0.02f;
                for (float x = -w * 0.5f + 0.3f; x < w * 0.5f - 0.2f; x += 0.17f)
                    Tyre(f, x, y + 0.15f, 0f, 0.125f + (lv % 2) * 0.02f, true, 0f);
            }
        }

        void PartsShelves(Fr f, float w, float h, int levels, Material post, Color[] boxColors)
        {
            WallShelves(f, w, h, levels, 0.55f, m.metal, post);
            int k = 0;
            for (int lv = 0; lv < levels; lv++)
            {
                float y = 0.25f + lv * (h - 0.35f) / Mathf.Max(1, levels - 1) + 0.02f;
                float x = -w * 0.5f + 0.1f;
                while (x < w * 0.5f - 0.35f)
                {
                    float bw = 0.25f + ((k * 37) % 5) * 0.06f, bh = 0.18f + ((k * 13) % 4) * 0.06f;
                    if (x + bw > w * 0.5f - 0.1f) break;
                    Color c = boxColors[k % boxColors.Length];
                    Box(f, Mat("box_" + Hex(c), c, 0.2f), x + bw * 0.5f, y + bh * 0.5f, 0f, bw, bh, 0.42f);
                    x += bw + 0.05f;
                    k++;
                }
            }
        }

        void OilDrum(Fr f, float x, float z, Color c)
        {
            var paint = Paint(c, 0.45f, 0.3f);
            Cyl(f, paint, x, 0f, z, 0.29f, 0.88f, 18);
            foreach (float y in new[] { 0.29f, 0.59f }) Cyl(f, paint, x, y, z, 0.3f, 0.03f, 18);
            Col(f, x, 0.44f, z, 0.6f, 0.88f, 0.6f);
        }

        void Compressor(Fr f)
        {
            var red = Paint(new Color(0.75f, 0.08f, 0.06f), 0.55f, 0.3f);
            Cyl(f, red, -0.4f, 0.35f, 0f, 0.22f, 0.8f, 18, Quaternion.Euler(0f, 0f, -90f));
            Box(f, m.darkMetal, 0.02f, 0.7f, 0f, 0.36f, 0.26f, 0.3f);
            Cyl(f, m.metal, 0.02f, 0.84f, 0f, 0.09f, 0.08f, 12);
            Box(f, m.chrome, -0.6f, 0.85f, 0f, 0.04f, 0.3f, 0.04f);
            foreach (float sx in new[] { -0.5f, 0.3f }) Cyl(f, m.rubber, sx, 0.07f, 0.2f, 0.07f, 0.05f, 10, Quaternion.Euler(90f, 0f, 0f));
            // coiled hose
            Vector3 hc = f.P(0.5f, 0.04f, 0.4f);
            FlatRing(Mat("hose_yellow", new Color(0.95f, 0.75f, 0.08f), 0.4f), hc, 0.28f, 0.03f, 0.03f, 20, true, 0f, 340f);
            FlatRing(Mat("hose_yellow", new Color(0.95f, 0.75f, 0.08f), 0.4f), hc + Vector3.up * 0.03f, 0.24f, 0.03f, 0.03f, 20, true, 20f, 360f);
            Col(f, -0.15f, 0.45f, 0f, 1.0f, 0.9f, 0.5f);
        }

        /// <summary>Repair stand: base, post and a clamp holding the deck of a scooter at 'lift' metres.</summary>
        void RepairStand(Fr f, float lift)
        {
            var yellow = Paint(new Color(0.95f, 0.7f, 0.06f), 0.5f, 0.2f);
            Box(f, m.darkMetal, 0f, 0.02f, 0f, 1.3f, 0.04f, 0.6f);
            Box(f, yellow, 0.42f, lift * 0.5f, 0f, 0.08f, lift, 0.08f);
            Box(f, yellow, 0.2f, lift - 0.03f, 0f, 0.46f, 0.05f, 0.06f);
            Box(f, m.darkMetal, 0.0f, lift - 0.02f, 0f, 0.12f, 0.08f, 0.3f);
            // yellow and black safety rectangle on the floor
            var stripe = Mat("safety_yellow", new Color(0.95f, 0.75f, 0.05f), 0.3f);
            foreach (float s in new[] { -1f, 1f })
            {
                Box(f, stripe, 0f, 0.004f, s * 1.0f, 2.4f, 0.008f, 0.08f, BoxFaces.PosY, 1f, false);
                Box(f, stripe, s * 1.2f, 0.004f, 0f, 0.08f, 0.008f, 2.08f, BoxFaces.PosY, 1f, false);
            }
            Col(f, 0.42f, lift * 0.5f, 0f, 0.12f, lift, 0.12f);
        }

        /// <summary>Wheel rim with spokes, standing in the plane of the frame (axis along Z).</summary>
        void Rim(Fr f, float x, float y, float z, float r, Color c, int spokes)
        {
            var mat = Paint(c, 0.75f, 0.85f);
            Vector3 p = f.P(x, y, z);
            Quaternion axisZ = f.r * Quaternion.Euler(90f, 0f, 0f);
            var prof = new List<Vector2> { new Vector2(r - 0.02f, -0.03f), new Vector2(r, -0.03f), new Vector2(r, 0.03f), new Vector2(r - 0.02f, 0.03f) };
            b.Get(mat, p).AddLathe(p, axisZ, prof, 28);
            b.Get(mat, p).AddCylinder(p - f.r * Vector3.forward * 0.03f, r * 0.18f, 0.06f, 12, axisZ);
            for (int i = 0; i < spokes; i++)
            {
                float a = i * 360f / spokes;
                Quaternion q = f.r * Quaternion.Euler(0f, 0f, a);
                Vector3 mid = p + q * new Vector3(0f, r * 0.55f, 0f);
                b.Get(mat, mid).AddBox(mid, new Vector3(0.025f, r * 0.75f, 0.018f), q, Vector2.one);
            }
        }

        /// <summary>Horizontal ring of small boxes (neon rings, coiled hose).</summary>
        void FlatRing(Material mat, Vector3 center, float radius, float width, float thickness, int steps, bool shadows = false, float from = 0f, float to = 360f)
        {
            var md = b.Get(mat, center, shadows);
            for (int i = 0; i < steps; i++)
            {
                float a0 = Mathf.Lerp(from, to, i / (float)steps) * Mathf.Deg2Rad;
                float a1 = Mathf.Lerp(from, to, (i + 1) / (float)steps) * Mathf.Deg2Rad;
                Vector3 p0 = center + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius;
                Vector3 p1 = center + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius;
                Vector3 d = p1 - p0;
                if (d.sqrMagnitude < 1e-8f) continue;
                md.AddBox((p0 + p1) * 0.5f, new Vector3(width, thickness, d.magnitude * 1.04f), Quaternion.LookRotation(d.normalized, Vector3.up), Vector2.one);
            }
        }

        void Neonline(Fr f, Color c, Vector3 a, Vector3 z, float thick = 0.03f)
        {
            Vector3 wa = f.P(a.x, a.y, a.z), wz = f.P(z.x, z.y, z.z);
            Vector3 mid = (wa + wz) * 0.5f;
            Vector3 d = wz - wa;
            if (d.sqrMagnitude < 1e-6f) return;
            b.Get(Neon(c, 3.2f), mid, false).AddBox(mid, new Vector3(thick, thick, d.magnitude), Quaternion.LookRotation(d.normalized, Mathf.Abs(d.normalized.y) > 0.9f ? f.r * Vector3.forward : Vector3.up), Vector2.one);
        }

        /// <summary>Flat picture on a wall (posters, the brand wall, the depot board).</summary>
        void Picture(Fr f, Material mat, float x, float y, float z, float w, float h)
        {
            Box(f, m.darkMetal, x, y, z - 0.015f, w + 0.08f, h + 0.08f, 0.03f);
            Face(f, mat, x, y, z + 0.003f, w, h);
        }

        // ================================================================== more furniture

        void PosterOn(Fr f, string art, float x, float y, float z, float w)
        {
            Picture(f, m.Poster(art), x, y, z, w, w * 1.5f);
        }

        /// <summary>Lower wall panelling with a rail, on the back and side walls.</summary>
        void Wainscot(ShopLayout L, Material panel, Material rail, float h = 1.05f)
        {
            var S = new Fr { o = L.center, r = L.rotation };
            float hw = L.width * 0.5f - 0.3f, hd = L.depth * 0.5f;
            Box(S, panel, 0f, h * 0.5f, -hd + 0.31f, L.width - 0.62f, h, 0.02f, BoxFaces.PosZ, 1f, false);
            Box(S, panel, -hw - 0.01f, h * 0.5f, 0f, 0.02f, h, L.depth - 0.4f, BoxFaces.PosX, 1f, false);
            Box(S, panel, hw + 0.01f, h * 0.5f, 0f, 0.02f, h, L.depth - 0.4f, BoxFaces.NegX, 1f, false);
            Box(S, rail, 0f, h + 0.02f, -hd + 0.33f, L.width - 0.62f, 0.04f, 0.05f, BoxFaces.All, 1f, false);
            Box(S, rail, -hw + 0.02f, h + 0.02f, 0f, 0.05f, 0.04f, L.depth - 0.4f, BoxFaces.All, 1f, false);
            Box(S, rail, hw - 0.02f, h + 0.02f, 0f, 0.05f, 0.04f, L.depth - 0.4f, BoxFaces.All, 1f, false);
        }

        /// <summary>Exposed round ducts and hanging industrial lamps under the ceiling.</summary>
        void Ducts(ShopLayout L, float[] xs, Material duct)
        {
            var S = new Fr { o = L.center, r = L.rotation };
            float y = L.ceiling - 0.45f, len = L.depth - 1.2f;
            foreach (float x in xs)
            {
                Cyl(S, duct, x, y, -len * 0.5f, 0.22f, len, 16, Quaternion.Euler(90f, 0f, 0f), false);
                for (float z = -len * 0.5f + 1f; z < len * 0.5f; z += 3f)
                {
                    Box(S, m.darkMetal, x, y + 0.2f, z, 0.03f, 0.45f, 0.03f, BoxFaces.All, 1f, false);
                    Cyl(S, duct, x, y - 0.012f, z - 0.03f, 0.235f, 0.06f, 16, Quaternion.Euler(90f, 0f, 0f), false);
                }
            }
        }

        void HangingLamp(Fr f, float x, float z, float ceiling, float drop, Material shade)
        {
            Box(f, m.darkMetal, x, ceiling - drop * 0.5f, z, 0.012f, drop, 0.012f, BoxFaces.All, 1f, false);
            Vector3 p = f.P(x, ceiling - drop - 0.18f, z);
            var prof = new List<Vector2> { new Vector2(0.03f, 0.18f), new Vector2(0.08f, 0.15f), new Vector2(0.2f, 0.03f), new Vector2(0.24f, 0f) };
            b.Get(shade, p, false).AddLathe(p, f.r, prof, 18);
            Ball(f, MaterialLibrary.Emissive("lamp_bulb", new Color(1f, 0.92f, 0.75f), new Color(3f, 2.6f, 1.9f)), x, ceiling - drop - 0.12f, z, 0.07f, 8);
        }

        /// <summary>Price and spec screen on a post beside a displayed scooter.</summary>
        void SpecTotem(Fr f, Material accent)
        {
            Box(f, m.darkMetal, 0f, 0.55f, 0f, 0.06f, 1.1f, 0.06f);
            Box(f, m.darkMetal, 0f, 0.01f, 0f, 0.36f, 0.02f, 0.36f);
            BoxR(f, m.darkMetal, 0f, 1.2f, 0.02f, 0.42f, 0.3f, 0.03f, Quaternion.Euler(-15f, 0f, 0f));
            BoxR(f, MaterialLibrary.Emissive("totem_screen", new Color(0.05f, 0.08f, 0.1f), new Color(0.45f, 0.85f, 0.65f)), 0f, 1.2f, 0.037f, 0.38f, 0.26f, 0.004f,
                Quaternion.Euler(-15f, 0f, 0f), false);
            Box(f, accent, 0f, 1.05f, 0.04f, 0.42f, 0.03f, 0.03f);
            Col(f, 0f, 0.6f, 0f, 0.36f, 1.2f, 0.36f);
        }

        /// <summary>Low double-sided shelving island with small boxes on it.</summary>
        void Gondola(Fr f, float w, Color[] boxes)
        {
            var white = Mat("shelf_white", new Color(0.92f, 0.92f, 0.9f), 0.4f);
            Box(f, white, 0f, 0.65f, 0f, w, 1.3f, 0.12f);
            Box(f, white, 0f, 0.06f, 0f, w, 0.12f, 0.8f);
            int k = 0;
            foreach (float side in new[] { -1f, 1f })
                for (int lv = 0; lv < 3; lv++)
                {
                    float y = 0.14f + lv * 0.42f;
                    Box(f, white, 0f, y, side * 0.24f, w, 0.03f, 0.38f);
                    for (float x = -w * 0.5f + 0.15f; x < w * 0.5f - 0.1f; x += 0.24f)
                    {
                        Color c = boxes[k++ % boxes.Length];
                        float bh = 0.14f + (k % 3) * 0.05f;
                        Box(f, Paint(c, 0.35f), x, y + 0.016f + bh * 0.5f, side * 0.26f, 0.18f, bh, 0.22f);
                    }
                }
            Col(f, 0f, 0.65f, 0f, w, 1.3f, 0.8f);
        }

        void Bench(Fr f, float w)
        {
            Box(f, Mat("table_oak", new Color(0.55f, 0.4f, 0.26f), 0.35f), 0f, 0.45f, 0f, w, 0.06f, 0.42f);
            foreach (float s in new[] { -1f, 1f }) Box(f, m.darkMetal, s * (w * 0.5f - 0.12f), 0.22f, 0f, 0.05f, 0.44f, 0.38f);
            Col(f, 0f, 0.24f, 0f, w, 0.48f, 0.42f);
        }

        void Rug(Fr f, float x, float z, float w, float d, Color c)
        {
            Box(f, Mat("rug_" + Hex(c), c, 0.05f), x, 0.016f, z, w, 0.008f, d, BoxFaces.PosY | BoxFaces.Sides, 1f, false);
        }

        void BatteryRack(Fr f, float w)
        {
            WallShelves(f, w, 1.9f, 4, 0.42f, m.metal, Mat("rack_blue", new Color(0.1f, 0.25f, 0.55f), 0.45f, 0.3f));
            var pack = Mat("battery_pack", new Color(0.08f, 0.08f, 0.09f), 0.5f);
            var led = Neon(new Color(0.24f, 0.86f, 0.52f), 2.2f);
            for (int lv = 0; lv < 4; lv++)
            {
                float y = 0.25f + lv * (1.9f - 0.35f) / 3f + 0.02f;
                for (float x = -w * 0.5f + 0.2f; x < w * 0.5f - 0.15f; x += 0.3f)
                {
                    Box(f, pack, x, y + 0.06f, 0f, 0.22f, 0.12f, 0.36f);
                    Box(f, led, x - 0.06f, y + 0.08f, 0.182f, 0.04f, 0.015f, 0.004f, BoxFaces.PosZ, 1f, false);
                }
            }
        }

        void Lockers(Fr f, int n)
        {
            var grey = Mat("locker_grey", new Color(0.5f, 0.53f, 0.56f), 0.45f, 0.4f);
            for (int i = 0; i < n; i++)
            {
                float x = (i - (n - 1) * 0.5f) * 0.42f;
                Box(f, grey, x, 0.95f, 0f, 0.4f, 1.9f, 0.45f);
                Box(f, m.darkMetal, x + 0.13f, 1.0f, 0.23f, 0.02f, 0.12f, 0.02f);
                for (int v = 0; v < 3; v++) Box(f, m.darkMetal, x, 1.65f - v * 0.03f, 0.226f, 0.22f, 0.008f, 0.004f, BoxFaces.PosZ, 1f, false);
            }
            Col(f, 0f, 0.95f, 0f, n * 0.42f, 1.9f, 0.45f);
        }

        void CardboardStack(Fr f, int count, Color label)
        {
            var card = Mat("box_cardboard", new Color(0.66f, 0.5f, 0.32f), 0.2f);
            var print = Mat("box_print_" + Hex(label), label, 0.3f);
            for (int i = 0; i < count; i++)
            {
                float y = 0.2f + i * 0.4f;
                float off = (i % 2) * 0.05f;
                Box(f, card, off, y, 0f, 1.15f, 0.39f, 0.32f);
                Box(f, print, off, y, 0.162f, 0.5f, 0.16f, 0.004f, BoxFaces.PosZ, 1f, false);
            }
            Col(f, 0f, count * 0.2f, 0f, 1.2f, count * 0.4f, 0.34f);
        }

        void CircleRack(Fr f, float r, IList<Color> colors)
        {
            Cyl(f, m.chrome, 0f, 0f, 0f, 0.03f, 1.45f, 10);
            Cyl(f, m.darkMetal, 0f, 0f, 0f, 0.3f, 0.03f, 20);
            Vector3 c = f.P(0f, 1.42f, 0f);
            FlatRing(m.chrome, c, r, 0.025f, 0.025f, 32, true);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f * Mathf.Deg2Rad;
                Tube(f, m.chrome, new Vector3(0f, 1.42f, 0f), new Vector3(Mathf.Cos(a) * r, 1.42f, Mathf.Sin(a) * r), 0.012f, 6);
            }
            int n = 18;
            for (int i = 0; i < n; i++)
            {
                float a = i * 360f / n;
                var sub = f.Sub(Mathf.Cos(a * Mathf.Deg2Rad) * r, Mathf.Sin(a * Mathf.Deg2Rad) * r, 90f - a);
                HangingShirt(sub, 0f, 1.42f, 0f, colors[(i / 2) % colors.Count]);
            }
            Col(f, 0f, 0.75f, 0f, r * 2f + 0.3f, 1.5f, r * 2f + 0.3f);
        }

        void SprayShelf(Fr f, float w)
        {
            WallShelves(f, w, 1.6f, 4, 0.3f, m.darkMetal, m.darkMetal);
            var paints = new List<ScooterLook.Paint>();
            paints.AddRange(ScooterLook.BodyPaints);
            paints.AddRange(ScooterLook.AccentPaints);
            int k = 0;
            for (int lv = 0; lv < 4; lv++)
            {
                float y = 0.25f + lv * (1.6f - 0.35f) / 3f + 0.02f;
                for (float x = -w * 0.5f + 0.1f; x < w * 0.5f - 0.08f; x += 0.11f)
                {
                    Color c = paints[k++ % paints.Count].color;
                    Cyl(f, Paint(c, 0.6f, 0.3f), x, y, 0f, 0.035f, 0.2f, 10);
                    Cyl(f, m.chrome, x, y + 0.2f, 0f, 0.025f, 0.04f, 8);
                }
            }
        }

        // ================================================================== fillers (stock, signs, hooks, carts)

        /// <summary>Stock of boxed scooters standing on their long edge, printed face to +Z.</summary>
        void ScooterBoxes(Fr f, int across, int high, int deep = 1)
        {
            var card = Mat("box_cardboard", new Color(0.66f, 0.5f, 0.32f), 0.2f);
            var print = m.Poster("box_scooter");
            const float bw = 1.2f, bh = 0.5f, bd = 0.26f;
            for (int k = 0; k < deep; k++)
                for (int i = 0; i < across; i++)
                    for (int j = 0; j < high; j++)
                    {
                        // a little untidy, like real stock
                        float jx = ((i * 7 + j * 3 + k) % 5 - 2) * 0.012f;
                        float yaw = ((i * 5 + j * 11 + k * 3) % 5 - 2) * 0.8f;
                        float x = (i - (across - 1) * 0.5f) * (bw + 0.03f) + jx, y = bh * 0.5f + j * (bh + 0.004f), z = -k * (bd + 0.02f);
                        Box(f, card, x, y, z, bw, bh, bd, BoxFaces.All, 1f, true, yaw);
                        if (k == 0) Face(f, print, x, y, z + bd * 0.5f + 0.003f, bw - 0.02f, bh - 0.02f, yaw);
                    }
            Col(f, 0f, high * bh * 0.5f, -(deep - 1) * (bd + 0.02f) * 0.5f, across * (bw + 0.03f), high * bh, deep * (bd + 0.02f));
        }

        /// <summary>Free-standing sign on two legs (the board faces +Z).</summary>
        void StandingBoard(Fr f, string art, float w = 1.0f)
        {
            float h = w * 0.5f;
            foreach (float s in new[] { -1f, 1f })
            {
                Box(f, m.darkMetal, s * (w * 0.5f - 0.04f), 0.75f, -0.02f, 0.04f, 1.5f, 0.04f);
                Box(f, m.darkMetal, s * (w * 0.5f - 0.04f), 0.015f, -0.02f, 0.08f, 0.03f, 0.45f);
            }
            Picture(f, m.Picture(art), 0f, 1.5f - h * 0.5f, 0f, w, h);
            Col(f, 0f, 0.75f, 0f, w, 1.5f, 0.3f);
        }

        /// <summary>
        /// Wall rack for one scooter hung side-on: a back plate with a light strip and two arms
        /// under the deck. Returns the display spot (the scooter's ground point and heading).
        /// The frame's +Z faces out of the wall; the scooter points along +X.
        /// </summary>
        Spot WallHook(Fr f, float y, Color light, string id)
        {
            Box(f, Mat("hook_plate", new Color(0.1f, 0.1f, 0.11f), 0.55f), 0f, y + 0.55f, 0.01f, 1.5f, 1.35f, 0.02f, BoxFaces.PosZ);
            Box(f, Neon(light, 2.2f), 0f, y + 1.24f, 0.025f, 1.4f, 0.025f, 0.01f, BoxFaces.PosZ | BoxFaces.NegY, 1f, false);
            foreach (float s in new[] { -0.25f, 0.25f })
            {
                Box(f, m.chrome, s, y + 0.1f, 0.24f, 0.035f, 0.035f, 0.46f);
                Box(f, m.chrome, s, y + 0.14f, 0.46f, 0.035f, 0.08f, 0.035f);
            }
            return new Spot(f.P(0f, y + 0.06f, 0.36f), f.r * Quaternion.Euler(0f, 90f, 0f), id);
        }

        /// <summary>Wheeled wire cage of parcels (depot).</summary>
        void RollCage(Fr f, int seed)
        {
            var wire = Mat("cage_wire", new Color(0.62f, 0.64f, 0.66f), 0.55f, 0.85f);
            const float w = 0.8f, d = 0.7f, h = 1.75f;
            Box(f, m.darkMetal, 0f, 0.14f, 0f, w, 0.04f, d);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    Box(f, wire, sx * w * 0.5f, 0.14f + h * 0.5f, sz * d * 0.5f, 0.03f, h, 0.03f);
                    Cyl(f, m.rubber, sx * (w * 0.5f - 0.06f), 0.05f, sz * (d * 0.5f - 0.06f), 0.05f, 0.04f, 10, Quaternion.Euler(0f, 0f, 90f));
                }
            for (int i = 1; i <= 6; i++)
            {
                float y = 0.14f + i * h / 6f;
                Box(f, wire, 0f, y, -d * 0.5f, w, 0.015f, 0.015f, BoxFaces.All, 1f, false);
                foreach (float sx in new[] { -1f, 1f }) Box(f, wire, sx * w * 0.5f, y, 0f, 0.015f, 0.015f, d, BoxFaces.All, 1f, false);
            }
            for (float x = -w * 0.5f + 0.1f; x < w * 0.5f; x += 0.1f)
                Box(f, wire, x, 0.14f + h * 0.5f, -d * 0.5f, 0.01f, h, 0.01f, BoxFaces.All, 1f, false);
            Color[] cb = { new Color(0.62f, 0.47f, 0.3f), new Color(0.55f, 0.4f, 0.25f), new Color(0.7f, 0.55f, 0.36f), new Color(0.9f, 0.9f, 0.88f) };
            float yy = 0.16f;
            for (int i = 0; i < 5; i++)
            {
                float bh = 0.18f + ((seed + i) % 3) * 0.08f;
                if (yy + bh > h) break;
                Color c = cb[(seed + i) % cb.Length];
                Box(f, Mat("box_" + Hex(c), c, 0.2f), ((seed + i) % 3 - 1) * 0.06f, yy + bh * 0.5f, 0.02f, w - 0.14f - (i % 2) * 0.12f, bh, d - 0.12f, BoxFaces.All, 1f, true, ((seed * 3 + i) % 5 - 2) * 3f);
                yy += bh + 0.01f;
            }
            Col(f, 0f, 0.14f + h * 0.5f, 0f, w, h, d);
        }

        /// <summary>Packing table with parcels, tape and a scanner.</summary>
        void SortingTable(Fr f, float w, int seed)
        {
            var top = Mat("table_steel", new Color(0.55f, 0.57f, 0.6f), 0.5f, 0.7f);
            Box(f, top, 0f, 0.9f, 0f, w, 0.05f, 0.9f);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Box(f, m.darkMetal, sx * (w * 0.5f - 0.06f), 0.45f, sz * 0.38f, 0.05f, 0.9f, 0.05f);
            Box(f, top, 0f, 0.25f, 0f, w - 0.1f, 0.03f, 0.8f);
            Color[] cb = { new Color(0.62f, 0.47f, 0.3f), new Color(0.7f, 0.55f, 0.36f), new Color(0.9f, 0.9f, 0.88f) };
            for (int i = 0; i < 4; i++)
            {
                Color c = cb[(seed + i) % cb.Length];
                float s = 0.25f + ((seed + i) % 3) * 0.08f;
                Box(f, Mat("box_" + Hex(c), c, 0.2f), -w * 0.5f + 0.35f + i * (w - 0.6f) / 3f, 0.925f + s * 0.35f, ((i % 2) - 0.5f) * 0.3f, s, s * 0.7f, s * 0.9f, BoxFaces.All, 1f, true, i * 13f);
                Box(f, Mat("box_" + Hex(c), c, 0.2f), -w * 0.5f + 0.4f + i * (w - 0.6f) / 3f, 0.28f + s * 0.35f, 0f, s, s * 0.7f, s * 0.9f);
            }
            Cyl(f, Mat("tape_brown", new Color(0.55f, 0.35f, 0.15f), 0.6f), w * 0.5f - 0.3f, 0.925f, 0.3f, 0.07f, 0.05f, 12);
            BoxR(f, Mat("scanner_yellow", new Color(0.95f, 0.75f, 0.1f), 0.5f), -w * 0.5f + 0.2f, 0.95f, 0.32f, 0.06f, 0.04f, 0.16f, Quaternion.Euler(0f, 30f, 0f));
            Col(f, 0f, 0.47f, 0f, w, 0.95f, 0.9f);
        }

        /// <summary>Hand pallet truck with its handle up.</summary>
        void PalletJack(Fr f)
        {
            var red = Paint(new Color(0.78f, 0.12f, 0.08f), 0.5f, 0.3f);
            foreach (float s in new[] { -0.27f, 0.27f }) Box(f, red, s, 0.05f, 0.25f, 0.16f, 0.07f, 1.15f);
            Box(f, red, 0f, 0.22f, -0.35f, 0.7f, 0.3f, 0.2f);
            Cyl(f, m.darkMetal, 0f, 0.36f, -0.4f, 0.05f, 0.2f, 10);
            Tube(f, m.darkMetal, new Vector3(0f, 0.5f, -0.42f), new Vector3(0f, 1.2f, -0.55f), 0.025f);
            Tube(f, m.rubber, new Vector3(-0.14f, 1.22f, -0.56f), new Vector3(0.14f, 1.22f, -0.56f), 0.03f);
            Col(f, 0f, 0.15f, 0.1f, 0.75f, 0.3f, 1.4f);
        }

        /// <summary>Three-tray rolling tool cart.</summary>
        void ToolCart(Fr f, Color c)
        {
            var body = Paint(c, 0.5f, 0.3f);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.2f + i * 0.32f;
                Box(f, body, 0f, y, 0f, 0.75f, 0.03f, 0.45f);
                Box(f, body, 0f, y + 0.04f, 0.215f, 0.75f, 0.08f, 0.02f);
                Box(f, body, 0f, y + 0.04f, -0.215f, 0.75f, 0.08f, 0.02f);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                Box(f, body, sx * 0.37f, 0.5f, 0f, 0.03f, 0.75f, 0.45f);
                foreach (float sz in new[] { -1f, 1f }) Cyl(f, m.rubber, sx * 0.3f, 0.04f, sz * 0.17f, 0.04f, 0.03f, 8, Quaternion.Euler(0f, 0f, 90f));
            }
            Tube(f, m.chrome, new Vector3(-0.45f, 0.9f, -0.15f), new Vector3(-0.45f, 0.9f, 0.15f), 0.015f);
            // tools on the top tray
            Box(f, m.chrome, -0.15f, 0.88f, 0.05f, 0.28f, 0.02f, 0.03f, BoxFaces.All, 1f, false, 20f);
            Box(f, Paint(new Color(0.85f, 0.1f, 0.1f), 0.5f), 0.12f, 0.885f, -0.06f, 0.18f, 0.03f, 0.04f, BoxFaces.All, 1f, false, -35f);
            Cyl(f, m.darkMetal, 0.2f, 0.865f, 0.1f, 0.05f, 0.12f, 10);
            Col(f, 0f, 0.5f, 0f, 0.8f, 1.0f, 0.5f);
        }

        // ================================================================== Volt Showroom

        public ShopLayout Showroom(Vector3 c, Vector3 front, Material accent)
        {
            var L = EnterableShop("showroom", "Volt Showroom", c, front, 32f, 22f, 7.5f, 0f, m.whitePaint, accent,
                m.Floor("floor_tiles", new Color(0.9f, 0.9f, 0.9f), 0.62f), Mat("wall_showroom", new Color(0.93f, 0.93f, 0.92f), 0.15f), 3f, 4.6f);
            var S = new Fr { o = L.center, r = L.rotation };
            L.staffName = "Inès";
            L.greeting = "Bienvenue chez Volt ! Toutes nos trottinettes sont à l'essai sur le plateau tournant.";
            L.counterLabel = "ACHETER";
            float hw = L.width * 0.5f, hd = L.depth * 0.5f;

            // the turntable in the middle: static base, the rotating disc is added at runtime
            var stage = S.Sub(0f, -2.5f, 0f);
            Cyl(stage, Mat("stage_base", new Color(0.86f, 0.86f, 0.87f), 0.7f, 0.05f), 0f, 0f, 0f, 2.7f, 0.1f, 40);
            Vector3 ring = stage.P(0f, 0.105f, 0f);
            FlatRing(Neon(new Color(0.24f, 0.86f, 0.52f), 2.6f), ring, 2.62f, 0.05f, 0.012f, 64);
            L.hasStage = true;
            L.stage = new Spot(stage.P(0f, 0.1f, 0f), S.r * Quaternion.Euler(0f, 210f, 0f));
            L.stageRadius = 2.4f;
            Col(stage, 0f, 0.05f, 0f, 5.2f, 0.1f, 5.2f);

            // brand wall behind the stage
            var back = S.Sub(0f, -hd + 0.32f, 0f);
            Box(back, accent, 0f, 2.45f, 0.02f, 11f, 3.5f, 0.04f, BoxFaces.PosZ);
            Picture(back, m.Sign("showroom"), 0f, 3.15f, 0.06f, 7.2f, 1.8f);
            Box(back, Neon(Color.white, 2f), 0f, 0.72f, 0.06f, 10.6f, 0.03f, 0.02f, BoxFaces.PosZ, 1f, false);

            // display podiums: four along the back wall, two on the right side
            Wainscot(L, Mat("wall_panel_grey", new Color(0.2f, 0.21f, 0.23f), 0.4f), accent, 0.9f);
            string[] shown = { "breeze_9", "pulse_10", "ranger_10", "vortex_11", "titan_x", "metro_max", "cityhop_10", "apex_dual" };
            var podiumTop = Mat("podium_top", new Color(0.9f, 0.9f, 0.9f), 0.7f);
            float[] backX = { -12.2f, -8f, 8f, 12.2f };
            for (int i = 0; i < 4; i++)
            {
                var p = S.Sub(backX[i], -hd + 2.4f, backX[i] < 0f ? 28f : -28f);
                Podium(p, 1.4f, 2.3f, podiumTop);
                L.displays.Add(new Spot(p.P(0f, 0.25f, 0f), p.r, shown[i]));
            }
            for (int i = 0; i < 2; i++)
            {
                var p = S.Sub(hw - 2.4f, -3.2f + i * 4.6f, -62f);
                Podium(p, 1.4f, 2.3f, podiumTop);
                L.displays.Add(new Spot(p.P(0f, 0.25f, 0f), p.r, shown[4 + i]));
            }
            // two more beside the stage, angled to the entrance
            foreach (float sx in new[] { -1f, 1f })
            {
                var p = S.Sub(sx * 6.4f, -1.4f, sx * -34f);
                Podium(p, 1.4f, 2.3f, podiumTop);
                L.displays.Add(new Spot(p.P(0f, 0.25f, 0f), p.r, shown[sx < 0f ? 6 : 7]));
            }
            // a spec screen beside every podium
            foreach (var d in L.displays)
            {
                Vector3 local = Quaternion.Inverse(L.rotation) * (d.position - L.center);
                Quaternion yaw = Quaternion.Inverse(L.rotation) * d.rotation;
                Vector3 side = yaw * new Vector3(0.95f, 0f, 0.55f);
                SpecTotem(S.Sub(local.x + side.x, local.z + side.z, yaw.eulerAngles.y), accent);
            }
            // dark floor zone and a light ring over the stage
            Vector3 zone = S.P(0f, 0.014f, -2.5f);
            b.Get(Mat("stage_zone", new Color(0.1f, 0.1f, 0.11f), 0.75f), zone, false).AddDisc(zone, 4.2f, 4.2f, 48, 2f);
            Vector3 halo = S.P(0f, L.ceiling - 0.7f, -2.5f);
            FlatRing(MaterialLibrary.Emissive("stage_halo", Color.white, new Color(2.6f, 2.6f, 2.5f)), halo, 3.1f, 0.12f, 0.06f, 64);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f * Mathf.Deg2Rad;
                Box(S, m.darkMetal, Mathf.Cos(a) * 3.1f, L.ceiling - 0.35f, -2.5f + Mathf.Sin(a) * 3.1f, 0.01f, 0.7f, 0.01f, BoxFaces.All, 1f, false);
            }
            // the performance range hung on the back wall, above the podiums
            string[] hung = { "thunderbolt", "goliath_13", "hyperion_r", "overdrive_zero" };
            float[] hookX = { -12.2f, -8.1f, 8.1f, 12.2f };
            for (int i = 0; i < 4; i++)
                L.displays.Add(WallHook(S.Sub(hookX[i], -hd + 0.32f, 0f), 2.3f, new Color(0.24f, 0.86f, 0.52f), "wall:" + hung[i]));
            // boxed stock in the back corners, ready to leave with a customer
            ScooterBoxes(S.Sub(-hw + 0.76f, -8.2f, 90f), 2, 3, 2);
            ScooterBoxes(S.Sub(hw - 0.76f, -8.2f, -90f), 2, 3, 2);
            ScooterBoxes(S.Sub(-hw + 0.48f, 1.2f, 90f), 1, 2, 1);
            // accessories islands and posters
            Color[] accessories = { new Color(0.12f, 0.12f, 0.13f), new Color(0.24f, 0.86f, 0.52f), new Color(0.9f, 0.9f, 0.9f), new Color(0.15f, 0.35f, 0.75f) };
            Gondola(S.Sub(5.5f, 5.2f, 90f), 2.6f, accessories);
            Gondola(S.Sub(-5.0f, 1.9f, 90f), 2.4f, new[] { new Color(0.85f, 0.15f, 0.12f), new Color(0.12f, 0.12f, 0.13f), new Color(0.95f, 0.75f, 0.1f) });
            PosterOn(S.Sub(-hw + 0.33f, 5.2f, 90f), "poster_showroom", 0f, 2.6f, 0f, 1.3f);
            PosterOn(S.Sub(hw - 0.33f, 5.4f, -90f), "poster_showroom", 0f, 2.6f, 0f, 1.3f);
            Plant(S, -hw + 1f, -hd + 1f, 1.3f);
            Plant(S, hw - 1f, -hd + 1f, 1.3f);

            // reception desk on the left of the entrance
            var desk = S.Sub(-9.5f, 4.2f, 0f);
            Counter(L, desk, 3.2f, accent, Mat("counter_top_dark", new Color(0.07f, 0.07f, 0.08f), 0.75f));
            Plant(S, -12.8f, 6.8f, 1.2f);

            // helmet wall on the left
            var hwall = S.Sub(-hw + 0.55f, -3.5f, 90f);
            WallShelves(hwall, 4.4f, 2.4f, 4, 0.36f, Mat("shelf_white", new Color(0.92f, 0.92f, 0.9f), 0.4f), m.darkMetal);
            Color[] helmets = { new Color(0.06f, 0.07f, 0.08f), new Color(0.88f, 0.88f, 0.87f), new Color(0.7f, 0.06f, 0.07f), new Color(0.2f, 0.72f, 0.45f), new Color(0.08f, 0.22f, 0.7f) };
            for (int lv = 1; lv < 4; lv++)
                for (int i = 0; i < 5; i++)
                    HelmetModel(hwall, -1.75f + i * 0.87f, 0.25f + lv * 0.683f + 0.06f, 0f, helmets[(i + lv) % helmets.Length], 0f);

            // lounge with a sofa, a low table and plants on the right of the entrance
            Rug(S, 10.5f, 6.6f, 4.2f, 3f, new Color(0.3f, 0.31f, 0.33f));
            Sofa(S.Sub(10.5f, 7.5f, 180f), Mat("sofa_leather", new Color(0.12f, 0.1f, 0.09f), 0.45f));
            LowTable(S.Sub(10.5f, 5.9f, 0f), 1.2f, 0.6f);
            Plant(S, 13.6f, 8.2f, 1.1f);
            Plant(S, 7.2f, 8.2f, 0.9f);

            L.AddLight(-7f, L.ceiling - 0.4f, -2.5f, new Color(1f, 0.96f, 0.9f));
            L.AddLight(0f, L.ceiling - 0.4f, -2.5f, new Color(1f, 1f, 1f));
            L.AddLight(8f, L.ceiling - 0.4f, -1f, new Color(1f, 0.96f, 0.9f));
            L.lightRange = 13f;
            L.lightIntensity = 2.6f;
            return L;
        }

        // ================================================================== L'Atelier (repairs)

        public ShopLayout Atelier(Vector3 c, Vector3 front, Material accent)
        {
            var L = EnterableShop("atelier", "L'Atelier", c, front, 22f, 22f, 7f, -5f, m.concrete, accent,
                m.Floor("floor_concrete", new Color(0.72f, 0.74f, 0.76f), 0.55f), Mat("wall_atelier", new Color(0.86f, 0.86f, 0.84f), 0.15f), 3f, 4.8f);
            var S = new Fr { o = L.center, r = L.rotation };
            L.staffName = "Malik";
            L.greeting = "Salut ! Une chute ? Montre-moi ta trottinette, on la remet à neuf.";
            L.counterLabel = "RÉPARER";
            float hw = L.width * 0.5f, hd = L.depth * 0.5f;

            Counter(L, S.Sub(4.5f, 5.2f, 0f), 3f, accent, Mat("counter_top_steel", new Color(0.5f, 0.52f, 0.54f), 0.6f, 0.8f));

            // three repair stands with scooters being serviced
            var stand1 = S.Sub(-5.5f, -3.5f, 90f);
            RepairStand(stand1, 0.55f);
            L.displays.Add(new Spot(stand1.P(0f, 0.55f, 0f), stand1.r, "repair:pulse_10"));
            var stand3 = S.Sub(-1f, -3.5f, 90f);
            RepairStand(stand3, 0.55f);
            L.displays.Add(new Spot(stand3.P(0f, 0.55f, 0f), stand3.r, "repair:ranger_10"));
            var stand2 = S.Sub(3.5f, -3.5f, 90f);
            RepairStand(stand2, 0.55f);
            L.displays.Add(new Spot(stand2.P(0f, 0.55f, 0f), stand2.r, "repair:storm_gt"));
            Tyre(S, -4.1f, 0.15f, -2.2f, 0.14f, true, 20f);
            Tyre(S, 5.1f, 0.04f, -2.1f, 0.14f, false);
            ToolCart(S.Sub(-3.25f, -4.6f, 90f), new Color(0.72f, 0.07f, 0.06f));
            ToolCart(S.Sub(1.25f, -4.8f, 90f), new Color(0.72f, 0.07f, 0.06f));
            // mechanics at work beside two of the stands
            L.workers.Add(new Spot(S.P(3.6f, 0f, -1.9f), S.r * Quaternion.Euler(0f, 180f, 0f), "worker"));
            L.workers.Add(new Spot(S.P(-1.2f, 0f, -1.95f), S.r * Quaternion.Euler(0f, 165f, 0f), "worker"));
            // scooters waiting for a diagnosis (orange tags), and repaired ones by the desk (green tags)
            foreach (var z in new[] { -1.1f, 0.4f, 1.9f })
                L.displays.Add(new Spot(S.P(-8.5f, 0f, z), S.r * Quaternion.Euler(0f, 90f, 0f), z < 0f ? "tagwait:cityhop_10" : z < 1f ? "tagwait:metro_max" : "tagwait:volt_s1"));
            StandingBoard(S.Sub(-7.6f, 3.6f, 0f), "board_attente");
            foreach (var x in new[] { 6.7f, 8.0f })
                L.displays.Add(new Spot(S.P(x, 0f, 2.7f), S.r * Quaternion.Euler(0f, 10f, 0f), x < 7f ? "tagready:breeze_9" : "tagready:vortex_11"));
            StandingBoard(S.Sub(9.1f, 4.1f, -15f), "board_pretes");

            // long workbench under the pegboard along the back wall
            Workbench(S.Sub(-2f, -hd + 0.72f, 0f), 7.5f);
            ToolCabinet(S.Sub(3.2f, -hd + 0.65f, 0f), new Color(0.72f, 0.07f, 0.06f));
            ToolCabinet(S.Sub(4.1f, -hd + 0.65f, 0f), new Color(0.72f, 0.07f, 0.06f));

            // tyres on the left wall, parts on the right wall
            TyreRack(S.Sub(-hw + 0.6f, 0.5f, 90f), 5f, 4);
            PartsShelves(S.Sub(hw - 0.62f, -3f, -90f), 5.5f, 2.6f, 5, Mat("rack_orange", new Color(0.9f, 0.42f, 0.06f), 0.45f, 0.3f),
                new[] { new Color(0.62f, 0.47f, 0.3f), new Color(0.55f, 0.4f, 0.25f), new Color(0.15f, 0.15f, 0.16f), new Color(0.2f, 0.45f, 0.75f) });
            Compressor(S.Sub(-hw + 1.4f, -hd + 1.4f, 30f));
            OilDrum(S, hw - 1.0f, 2.4f, new Color(0.12f, 0.3f, 0.6f));
            OilDrum(S, hw - 1.0f, 3.1f, new Color(0.75f, 0.1f, 0.08f));
            // floor lane markings from the door
            var stripe = Mat("safety_yellow", new Color(0.95f, 0.75f, 0.05f), 0.3f);
            foreach (float x in new[] { -6.6f, -3.4f })
                Box(S, stripe, x, 0.004f, 3.5f, 0.1f, 0.008f, 7f, BoxFaces.PosY, 1f, false);
            Wainscot(L, Mat("wall_panel_orange", new Color(0.85f, 0.42f, 0.1f), 0.35f), m.darkMetal, 1.1f);
            Picture(S.Sub(-hw + 0.33f, 5.5f, 90f), m.Sign("atelier"), 0f, 2.9f, 0f, 2.4f, 0.6f);
            PosterOn(S.Sub(hw - 0.33f, 3.6f, -90f), "poster_atelier", 0f, 2.5f, 0f, 1.2f);
            Ducts(L, new[] { -4f, 4f }, Mat("duct_alu", new Color(0.7f, 0.72f, 0.74f), 0.55f, 0.8f));
            var shade = Mat("lamp_shade_green", new Color(0.12f, 0.3f, 0.2f), 0.5f, 0.3f);
            foreach (var lp in new[] { new Vector2(-5.5f, -3.5f), new Vector2(-1f, -3.5f), new Vector2(3.5f, -3.5f), new Vector2(-2f, -8.5f) })
                HangingLamp(S, lp.x, lp.y, L.ceiling, 1.6f, shade);
            // a second bench by the right wall with a scooter taken apart
            var bench2 = S.Sub(hw - 0.75f, 7.2f, -90f);
            Workbench(bench2, 3.2f);
            Box(bench2, Mat("deck_grip_dark", new Color(0.05f, 0.05f, 0.06f), 0.3f), -0.4f, 1.0f, 0.05f, 1.0f, 0.06f, 0.2f);
            Cyl(bench2, Mat("stem_alu", new Color(0.6f, 0.62f, 0.65f), 0.6f, 0.9f), 0.5f, 0.99f, 0.1f, 0.025f, 0.9f, 10, Quaternion.Euler(0f, 0f, 90f));
            Tyre(bench2, 1.1f, 1.08f, 0.0f, 0.11f, false);
            // batteries charging, new scooters in their boxes, a bench for the customers
            BatteryRack(S.Sub(-hw + 0.55f, -6.5f, 90f), 3f);
            CardboardStack(S.Sub(-8.2f, 8.5f, 15f), 3, new Color(0.9f, 0.45f, 0.1f));
            Bench(S.Sub(8.2f, 9.2f, 180f), 1.8f);
            Plant(S, 9.8f, 9.6f, 0.9f);

            L.AddLight(-4.5f, L.ceiling - 0.4f, -3f, new Color(1f, 1f, 0.98f));
            L.AddLight(4f, L.ceiling - 0.4f, -3f, new Color(1f, 1f, 0.98f));
            L.AddLight(1f, L.ceiling - 0.4f, 4f, new Color(1f, 0.95f, 0.88f));
            return L;
        }

        // ================================================================== Custom Lab (customisation)

        public ShopLayout CustomLab(Vector3 c, Vector3 front, Material accent)
        {
            var dark = Mat("wall_lab", new Color(0.07f, 0.07f, 0.08f), 0.35f);
            var L = EnterableShop("custom", "Custom Lab", c, front, 22f, 22f, 7f, 4.5f, Mat("lab_outer", new Color(0.13f, 0.13f, 0.15f), 0.4f), accent,
                m.Floor("floor_concrete", new Color(0.2f, 0.2f, 0.22f), 0.82f), dark, 3f, 4.8f);
            var S = new Fr { o = L.center, r = L.rotation };
            L.staffName = "Zoé";
            L.greeting = "Bienvenue au Lab ! Cadre, jantes, poignées, néons : on transforme ta trottinette.";
            L.counterLabel = "PERSONNALISER";
            float hw = L.width * 0.5f, hd = L.depth * 0.5f;
            Color magenta = new Color(1f, 0.15f, 0.75f), cyan = new Color(0.1f, 0.85f, 1f), violet = new Color(0.55f, 0.25f, 1f);

            // the lift in the middle, under its spotlights; the scooter on it is the player's
            var lift = S.Sub(0f, -2f, 0f);
            Cyl(lift, Mat("lift_steel", new Color(0.3f, 0.31f, 0.33f), 0.6f, 0.8f), 0f, 0f, 0f, 2.3f, 0.32f, 40);
            Vector3 ring = lift.P(0f, 0.33f, 0f);
            FlatRing(Neon(magenta, 3f), ring, 2.24f, 0.06f, 0.012f, 64);
            Vector3 ring2 = lift.P(0f, 0.01f, 0f);
            FlatRing(Neon(cyan, 2.4f), ring2, 2.6f, 0.05f, 0.01f, 64);
            L.hasStage = true;
            L.stage = new Spot(lift.P(0f, 0.32f, 0f), S.r * Quaternion.Euler(0f, 150f, 0f));
            L.stageRadius = 2.1f;
            Col(lift, 0f, 0.16f, 0f, 4.6f, 0.32f, 4.6f);
            // ceiling spots aimed at the lift
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f + 45f;
                var spot = lift.Sub(Mathf.Sin(a * Mathf.Deg2Rad) * 2.6f, Mathf.Cos(a * Mathf.Deg2Rad) * 2.6f, -a, L.ceiling - 0.35f);
                Cyl(spot, m.darkMetal, 0f, 0f, 0f, 0.14f, 0.3f, 12, Quaternion.Euler(-35f, 0f, 0f));
            }

            // paint booth: glass cabin with a frame being painted
            var booth = S.Sub(-6.5f, -6.3f, 0f);
            var glass = MaterialLibrary.Glass("booth_glass", new Color(0.8f, 0.9f, 0.95f, 0.16f));
            const float bw = 5.2f, bd = 4.2f, bh = 2.9f;
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Box(booth, m.shopFrame, sx * bw * 0.5f, bh * 0.5f, sz * bd * 0.5f, 0.1f, bh, 0.1f);
            Box(booth, m.shopFrame, 0f, bh + 0.05f, 0f, bw + 0.1f, 0.1f, bd + 0.1f);
            Box(booth, MaterialLibrary.Emissive("booth_light", Color.white, new Color(2.4f, 2.4f, 2.3f)), 0f, bh - 0.01f, 0f, bw - 0.6f, 0.02f, bd - 0.8f, BoxFaces.NegY, 1f, false);
            Box(booth, glass, -bw * 0.5f, bh * 0.5f, 0f, 0.02f, bh - 0.1f, bd - 0.1f, BoxFaces.PosX, 1f, false);
            Box(booth, glass, bw * 0.5f, bh * 0.5f, -0.6f, 0.02f, bh - 0.1f, bd - 1.3f, BoxFaces.PosX, 1f, false);
            Box(booth, glass, 0f, bh * 0.5f, bd * 0.5f, bw - 0.1f, bh - 0.1f, 0.02f, BoxFaces.PosZ, 1f, false);
            Box(booth, Mat("booth_grate", new Color(0.18f, 0.18f, 0.2f), 0.4f, 0.6f), 0f, 0.01f, 0f, bw - 0.2f, 0.02f, bd - 0.2f, BoxFaces.PosY, 0.3f, false);
            Col(booth, -bw * 0.5f, bh * 0.5f, 0f, 0.12f, bh, bd);
            Col(booth, bw * 0.5f, bh * 0.5f, -0.6f, 0.12f, bh, bd - 1.3f);
            Col(booth, 0f, bh * 0.5f, bd * 0.5f, bw, bh, 0.12f);
            L.displays.Add(new Spot(booth.P(0f, 0f, -0.2f), booth.r * Quaternion.Euler(0f, 90f, 0f), "paint:storm_gt"));

            // wall of rims on the right
            var rims = S.Sub(hw - 0.33f, -1f, -90f);
            Box(rims, Mat("lab_panel", new Color(0.12f, 0.12f, 0.14f), 0.5f), 0f, 2.3f, 0.01f, 7f, 3.2f, 0.02f, BoxFaces.PosZ);
            var finishes = ScooterLook.RimFinishes;
            int k = 0;
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 6; col++)
                {
                    var p = finishes[k++ % finishes.Length];
                    Rim(rims, -2.85f + col * 1.14f, 1.2f + row * 1.05f, 0.08f, 0.33f, p.color, 5 + (col % 3) * 2);
                }
            Neonline(rims, violet, new Vector3(-3.5f, 3.95f, 0.04f), new Vector3(3.5f, 3.95f, 0.04f));
            // colour swatches on the left wall
            var sw = S.Sub(-hw + 0.33f, 2.5f, 90f);
            Box(sw, Mat("lab_panel", new Color(0.12f, 0.12f, 0.14f), 0.5f), 0f, 2.2f, 0.01f, 5.6f, 2.6f, 0.02f, BoxFaces.PosZ);
            var paints = new List<ScooterLook.Paint>();
            paints.AddRange(ScooterLook.BodyPaints);
            paints.AddRange(ScooterLook.AccentPaints);
            paints.AddRange(ScooterLook.GripColors);
            k = 0;
            for (int row = 0; row < 4; row++)
                for (int col = 0; col < 8; col++)
                {
                    var p = paints[k++ % paints.Count];
                    Box(sw, Paint(p.color, 0.7f, 0.1f), -2.45f + col * 0.7f, 1.2f + row * 0.62f, 0.04f, 0.5f, 0.42f, 0.03f);
                }
            // grips and LED strips samples on a low table
            var table = S.Sub(-hw + 2.2f, 6.2f, 90f);
            Box(table, m.darkMetal, 0f, 0.82f, 0f, 2.2f, 0.05f, 0.8f);
            foreach (float s in new[] { -1f, 1f }) Box(table, m.darkMetal, s * 1.0f, 0.4f, 0f, 0.05f, 0.8f, 0.7f);
            for (int i = 0; i < ScooterLook.GripColors.Length; i++)
            {
                var gc = ScooterLook.GripColors[i].color;
                Cyl(table, Paint(gc, 0.35f), -0.9f + i * 0.25f, 0.86f, 0.15f, 0.018f, 0.12f, 10, Quaternion.Euler(90f, 0f, 0f));
            }
            for (int i = 0; i < ScooterLook.LedColors.Length; i++)
                Box(table, Neon(ScooterLook.LedColors[i].color, 2.4f), -0.9f + i * 0.25f, 0.86f, -0.18f, 0.04f, 0.015f, 0.3f, BoxFaces.All, 1f, false);
            Col(table, 0f, 0.42f, 0f, 2.2f, 0.85f, 0.8f);

            // the designer's desk with two screens, near the entrance
            var desk = S.Sub(5.5f, 4.4f, 0f);
            Counter(L, desk, 3f, accent, Mat("counter_top_dark", new Color(0.07f, 0.07f, 0.08f), 0.75f));
            var screen = MaterialLibrary.Emissive("lab_screen", new Color(0.05f, 0.05f, 0.08f), new Color(0.9f, 0.3f, 1.1f));
            BoxR(desk, m.darkMetal, -0.7f, 1.45f, -0.25f, 0.6f, 0.36f, 0.03f, Quaternion.Euler(-8f, 180f, 0f));
            BoxR(desk, screen, -0.7f, 1.45f, -0.267f, 0.56f, 0.32f, 0.005f, Quaternion.Euler(-8f, 180f, 0f), false);

            // neon outlines along the ceiling and a floor grid
            float y = L.ceiling - 0.08f;
            Neonline(S, magenta, new Vector3(-hw + 0.4f, y, -hd + 0.4f), new Vector3(hw - 0.4f, y, -hd + 0.4f));
            Neonline(S, cyan, new Vector3(-hw + 0.4f, y, -hd + 0.4f), new Vector3(-hw + 0.4f, y, hd - 0.8f));
            Neonline(S, cyan, new Vector3(hw - 0.4f, y, -hd + 0.4f), new Vector3(hw - 0.4f, y, hd - 0.8f));
            for (int i = -2; i <= 2; i++)
                Neonline(S, new Color(0.35f, 0.2f, 0.9f), new Vector3(i * 4f, 0.006f, -hd + 0.6f), new Vector3(i * 4f, 0.006f, hd - 1.5f), 0.02f);
            Plant(S, hw - 1f, hd - 1.2f, 1.1f);

            // the big neon sign above the lift, posters, a lounge corner
            Picture(S.Sub(0f, -hd + 0.33f, 0f), m.Sign("custom"), 0f, 3.6f, 0f, 6.4f, 1.6f);
            PosterOn(S.Sub(-hw + 0.33f, 7.6f, 90f), "poster_custom", 0f, 2.6f, 0f, 1.2f);
            Rug(S, -6.6f, 8.2f, 3.6f, 2.6f, new Color(0.25f, 0.12f, 0.35f));
            Sofa(S.Sub(-6.6f, 9.3f, 180f), Mat("sofa_purple", new Color(0.22f, 0.1f, 0.3f), 0.4f));
            LowTable(S.Sub(-6.6f, 7.9f, 0f), 1.1f, 0.55f);
            SprayShelf(S.Sub(-3.0f, -hd + 0.5f, 0f), 2.2f);
            // two finished builds on plinths by the right wall, near the entrance
            foreach (var zz in new[] { 5.2f, 8.2f })
            {
                var plinth = S.Sub(hw - 1.9f, zz, -90f);
                Podium(plinth, 1.2f, 2.1f, Mat("podium_black", new Color(0.05f, 0.05f, 0.06f), 0.85f));
                L.displays.Add(new Spot(plinth.P(0f, 0.25f, 0f), plinth.r * Quaternion.Euler(0f, -18f, 0f), zz < 6f ? "build:vortex_11" : "build:pulse_10"));
            }
            Ducts(L, new[] { -5f, 5f }, Mat("duct_black", new Color(0.06f, 0.06f, 0.07f), 0.5f, 0.6f));
            // more builds hung on the back wall, parts on an island, the mechanic's cart by the lift
            L.displays.Add(WallHook(S.Sub(5.4f, -hd + 0.32f, 0f), 1.15f, magenta, "wall+build:storm_gt"));
            L.displays.Add(WallHook(S.Sub(8.2f, -hd + 0.32f, 0f), 1.15f, cyan, "wall+build:apex_dual"));
            var parts = new List<Color>();
            foreach (var g in ScooterLook.GripColors) parts.Add(g.color);
            foreach (var g in ScooterLook.LedColors) parts.Add(g.color);
            Gondola(S.Sub(-4.2f, 3.0f, 90f), 2.2f, parts.ToArray());
            ToolCart(S.Sub(2.9f, 0.9f, 25f), new Color(0.55f, 0.25f, 1f));

            L.AddLight(0f, L.ceiling - 0.4f, -2f, new Color(1f, 0.97f, 1f));
            L.AddLight(-6f, L.ceiling - 0.6f, 2f, new Color(0.85f, 0.55f, 1f));
            L.AddLight(6f, L.ceiling - 0.6f, -2f, new Color(0.5f, 0.85f, 1f));
            L.lightIntensity = 2.4f;
            return L;
        }

        // ================================================================== Urban Wear (clothes)

        public ShopLayout ClothesShop(Vector3 c, Vector3 front, Material wallMat, Material accent, IList<Color> tops, IList<Color> shoes, IList<Color> helmets)
        {
            var L = EnterableShop("clothes", "Urban Wear", c, front, 16f, 16f, 6.2f, 3f, wallMat, accent,
                m.Floor("floor_planks", new Color(1f, 0.97f, 0.94f), 0.42f), Mat("wall_cream", new Color(0.93f, 0.91f, 0.86f), 0.12f), 2.4f, 4.2f);
            var S = new Fr { o = L.center, r = L.rotation };
            L.staffName = "Sacha";
            L.greeting = "Salut ! Essaie ce que tu veux, le miroir est juste là.";
            L.counterLabel = "ESSAYER";
            float hw = L.width * 0.5f, hd = L.depth * 0.5f;

            Counter(L, S.Sub(4.3f, -3.6f, 0f), 2.6f, accent, Mat("table_white_oak", new Color(0.78f, 0.68f, 0.52f), 0.3f));
            ClothesRack(S.Sub(-3.6f, -1.8f, 0f), 2.6f, tops, 0);
            ClothesRack(S.Sub(-3.6f, 1.2f, 0f), 2.6f, tops, 3);
            ClothesRack(S.Sub(-hw + 0.75f, -1f, 90f), 3.2f, tops, 6);
            FoldedTable(S.Sub(0.6f, 3.6f, 0f), tops, 2);
            // shoes on the back wall, helmets beside them
            ShoeWall(S.Sub(-2.6f, -hd + 0.5f, 0f), 3.6f, shoes);
            var hs = S.Sub(1.6f, -hd + 0.5f, 0f);
            WallShelves(hs, 2.4f, 2.2f, 4, 0.36f, Mat("shelf_white", new Color(0.92f, 0.92f, 0.9f), 0.4f), m.darkMetal);
            for (int lv = 1; lv < 4; lv++)
                for (int i = 0; i < 3; i++)
                    HelmetModel(hs, -0.75f + i * 0.75f, 0.25f + lv * 0.617f + 0.06f, 0f, helmets[(i + lv * 2) % helmets.Count]);
            // fitting rooms and the big mirror on the right wall
            FittingRooms(S.Sub(hw - 0.75f, 0.2f, -90f), 2, new Color(0.55f, 0.12f, 0.2f));
            Mirror(S.Sub(hw - 0.32f, 3.4f, -90f), 1.1f, 2.1f);
            // window display plinths (mannequins are added at runtime)
            var plinth = Mat("plinth_white", new Color(0.95f, 0.95f, 0.94f), 0.5f);
            foreach (float x in new[] { -5.6f, -3.2f })
            {
                Cyl(S, plinth, x, 0f, hd - 1.1f, 0.45f, 0.18f, 24);
                Col(S, x, 0.09f, hd - 1.1f, 0.9f, 0.18f, 0.9f);
                L.mannequins.Add(new Spot(S.P(x, 0.18f, hd - 1.1f), S.r * Quaternion.Euler(0f, x < -4f ? -12f : 12f, 0f)));
            }
            // round rug, pendant lamps
            Vector3 rug = S.P(0.6f, 0.014f, 0.2f);
            b.Get(Mat("rug_grey", new Color(0.35f, 0.36f, 0.38f), 0.05f), rug, false).AddDisc(rug, 1.8f, 1.8f, 40, 2f);
            var cord = Mat("lamp_cord", new Color(0.05f, 0.05f, 0.05f), 0.3f);
            var bulb = MaterialLibrary.Emissive("pendant_bulb", new Color(1f, 0.9f, 0.7f), new Color(3f, 2.4f, 1.6f));
            foreach (float x in new[] { -2f, 0.6f, 3.2f })
            {
                Box(S, cord, x, L.ceiling - 0.6f, 0.6f, 0.012f, 1.2f, 0.012f);
                Ball(S, bulb, x, L.ceiling - 1.25f, 0.6f, 0.13f, 10);
            }
            Plant(S, hw - 1f, hd - 1.2f, 1f);

            // round rack on the rug, cubbies of folded tees by the window, a bench, posters
            CircleRack(S.Sub(0.6f, 0.2f, 0f), 0.75f, tops);
            var cub = S.Sub(-hw + 0.5f, 4.6f, 90f);
            WallShelves(cub, 2.6f, 2.0f, 5, 0.4f, Mat("table_white_oak", new Color(0.78f, 0.68f, 0.52f), 0.3f), Mat("table_white_oak", new Color(0.78f, 0.68f, 0.52f), 0.3f));
            int k = 0;
            for (int lv = 0; lv < 5; lv++)
            {
                float y = 0.25f + lv * (2.0f - 0.35f) / 4f + 0.02f;
                for (float x = -1.1f; x < 1.1f; x += 0.42f)
                {
                    Color cc = tops[k++ % tops.Count];
                    for (int st = 0; st < 3; st++) Box(cub, Mat("fabric_" + Hex(cc), cc, 0.12f), x + 0.18f, y + 0.03f + st * 0.055f, 0f, 0.32f, 0.05f, 0.3f);
                }
            }
            Bench(S.Sub(5.6f, 2.6f, 90f), 1.6f);
            PosterOn(S.Sub(-hw + 0.33f, 1.6f, 90f), "poster_clothes", 0f, 2.9f, 0f, 1.1f);
            PosterOn(S.Sub(1.6f, -hd + 0.33f, 0f), "poster_clothes", 0f, 3.2f, 0f, 0.8f);
            ClothesRack(S.Sub(-1.2f, -5.2f, 0f), 2.2f, tops, 5);

            L.AddLight(-3f, L.ceiling - 0.4f, -0.5f, new Color(1f, 0.93f, 0.82f));
            L.AddLight(3f, L.ceiling - 0.4f, 0.5f, new Color(1f, 0.93f, 0.82f));
            L.lightRange = 9f;
            return L;
        }

        // ================================================================== Pattes & Co (pets)

        void Aquarium(Fr f, float w, float d, float h, int seed)
        {
            // cabinet, tank, water, gravel, plants and fish
            Box(f, Mat("aquarium_cabinet", new Color(0.12f, 0.12f, 0.13f), 0.5f), 0f, 0.42f, 0f, w + 0.06f, 0.84f, d + 0.06f);
            float y0 = 0.86f;
            var water = MaterialLibrary.Glass("aquarium_water", new Color(0.25f, 0.6f, 0.85f, 0.35f), 0.95f);
            var glass = MaterialLibrary.Glass("aquarium_glass", new Color(0.85f, 0.95f, 1f, 0.12f), 0.98f);
            Box(f, Mat("aquarium_gravel", new Color(0.72f, 0.64f, 0.5f), 0.2f), 0f, y0 + 0.04f, 0f, w - 0.02f, 0.08f, d - 0.02f);
            Box(f, water, 0f, y0 + 0.08f + (h - 0.14f) * 0.5f, 0f, w - 0.03f, h - 0.14f, d - 0.03f, BoxFaces.All, 1f, false);
            Box(f, glass, 0f, y0 + h * 0.5f, 0f, w, h, d, BoxFaces.Sides, 1f, false);
            Box(f, m.darkMetal, 0f, y0 + h + 0.03f, 0f, w + 0.04f, 0.06f, d + 0.04f);
            Box(f, MaterialLibrary.Emissive("aquarium_light", Color.white, new Color(1.6f, 1.9f, 2.2f)), 0f, y0 + h - 0.005f, 0f, w - 0.1f, 0.01f, d * 0.5f, BoxFaces.NegY, 1f, false);
            var plant = Mat("aquarium_plant", new Color(0.15f, 0.5f, 0.2f), 0.3f);
            for (int i = 0; i < 4; i++)
            {
                float x = -w * 0.4f + i * w * 0.27f;
                float ph = 0.18f + ((seed + i * 7) % 4) * 0.06f;
                Box(f, plant, x, y0 + 0.08f + ph * 0.5f, -d * 0.25f + (i % 2) * 0.08f, 0.03f, ph, 0.03f, BoxFaces.All, 1f, true, 25f * i);
                Ball(f, plant, x, y0 + 0.08f + ph, -d * 0.25f + (i % 2) * 0.08f, 0.04f, 6);
            }
            Color[] fish = { new Color(1f, 0.5f, 0.08f), new Color(0.95f, 0.85f, 0.1f), new Color(0.15f, 0.55f, 1f), new Color(0.95f, 0.2f, 0.25f) };
            for (int i = 0; i < 7; i++)
            {
                float x = -w * 0.38f + ((seed * 13 + i * 29) % 100) / 100f * w * 0.76f;
                float y = y0 + 0.18f + ((seed * 7 + i * 17) % 100) / 100f * (h - 0.35f);
                float z = -d * 0.3f + ((seed + i * 11) % 100) / 100f * d * 0.6f;
                Color c = fish[(i + seed) % fish.Length];
                Vector3 p = f.P(x, y, z);
                var q = f.r * Quaternion.Euler(0f, (i % 2 == 0 ? 90f : -90f), 0f);
                b.Get(Paint(c, 0.6f), p).AddBox(p, new Vector3(0.025f, 0.035f, 0.07f), q, Vector2.one);
                Vector3 tail = p + q * new Vector3(0f, 0f, -0.045f);
                b.Get(Paint(c, 0.6f), tail).AddBox(tail, new Vector3(0.006f, 0.035f, 0.025f), q, Vector2.one);
            }
            Col(f, 0f, (y0 + h + 0.06f) * 0.5f, 0f, w + 0.06f, y0 + h + 0.06f, d + 0.06f);
        }

        void CatTree(Fr f)
        {
            var rope = Mat("sisal", new Color(0.72f, 0.6f, 0.4f), 0.15f);
            var plush = Mat("plush_beige", new Color(0.82f, 0.76f, 0.66f), 0.1f);
            Box(f, plush, 0f, 0.04f, 0f, 0.7f, 0.08f, 0.7f);
            Cyl(f, rope, -0.18f, 0.08f, -0.15f, 0.06f, 1.1f, 14);
            Cyl(f, rope, 0.2f, 0.08f, 0.12f, 0.055f, 0.65f, 14);
            Box(f, plush, 0.15f, 0.75f, 0.1f, 0.45f, 0.05f, 0.45f);
            Box(f, plush, -0.18f, 1.2f, -0.12f, 0.5f, 0.06f, 0.5f);
            Cyl(f, plush, -0.18f, 1.23f, -0.12f, 0.2f, 0.12f, 16);
            Ball(f, Mat("toy_red", new Color(0.85f, 0.12f, 0.1f), 0.4f), 0.32f, 0.62f, 0.3f, 0.035f, 8);
            Col(f, 0f, 0.62f, 0f, 0.7f, 1.25f, 0.7f);
        }

        void PetBed(Fr f, float r, Color c)
        {
            Vector3 p = f.P(0f, 0f, 0f);
            var prof = new List<Vector2> { new Vector2(0f, 0.04f), new Vector2(r * 0.75f, 0.05f), new Vector2(r * 0.86f, 0.14f), new Vector2(r, 0.12f), new Vector2(r, 0.0f) };
            b.Get(Mat("fabric_" + Hex(c), c, 0.1f), p).AddLathe(p, f.r, prof, 24);
        }

        public ShopLayout PetShop(Vector3 c, Vector3 front, Material wallMat, Material accent)
        {
            var L = EnterableShop("pets", "Pattes & Co", c, front, 16f, 16f, 6.2f, -3f, wallMat, accent,
                m.Floor("floor_tiles", new Color(0.93f, 0.96f, 0.97f), 0.45f), Mat("wall_aqua", new Color(0.85f, 0.93f, 0.95f), 0.12f), 2f, 4.2f);
            var S = new Fr { o = L.center, r = L.rotation };
            L.staffName = "Léa";
            L.greeting = "Coucou ! Ils attendent tous une famille, viens les voir dans l'enclos.";
            L.counterLabel = "ADOPTER";
            float hw = L.width * 0.5f, hd = L.depth * 0.5f;

            Counter(L, S.Sub(3.9f, 4.4f, 0f), 2.6f, accent, Mat("table_white_oak", new Color(0.78f, 0.68f, 0.52f), 0.3f));

            // the play pen: artificial grass, low fence, toys, a bed and a cat tree
            var pen = S.Sub(-1.6f, -2.2f, 0f);
            const float pw = 6.4f, pd = 4.6f;
            Box(pen, Mat("pen_grass", new Color(0.28f, 0.6f, 0.25f), 0.15f), 0f, 0.015f, 0f, pw, 0.03f, pd, BoxFaces.PosY | BoxFaces.Sides, 2f, false);
            var fence = Mat("pen_fence", new Color(0.95f, 0.95f, 0.93f), 0.45f);
            foreach (float sz in new[] { -1f, 1f })
            {
                Box(pen, fence, 0f, 0.55f, sz * pd * 0.5f, pw, 0.06f, 0.05f);
                Box(pen, fence, 0f, 0.25f, sz * pd * 0.5f, pw, 0.05f, 0.04f);
                for (float x = -pw * 0.5f; x <= pw * 0.5f + 0.01f; x += 0.4f)
                    Box(pen, fence, x, 0.3f, sz * pd * 0.5f, 0.04f, 0.6f, 0.04f);
                Col(pen, 0f, 0.3f, sz * pd * 0.5f, pw, 0.6f, 0.08f);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                Box(pen, fence, sx * pw * 0.5f, 0.55f, 0f, 0.05f, 0.06f, pd);
                Box(pen, fence, sx * pw * 0.5f, 0.25f, 0f, 0.04f, 0.05f, pd);
                for (float z = -pd * 0.5f; z <= pd * 0.5f + 0.01f; z += 0.4f)
                    Box(pen, fence, sx * pw * 0.5f, 0.3f, z, 0.04f, 0.6f, 0.04f);
                Col(pen, sx * pw * 0.5f, 0.3f, 0f, 0.08f, 0.6f, pd);
            }
            CatTree(pen.Sub(2.5f, -1.5f, 20f));
            PetBed(pen.Sub(-2.3f, -1.4f, 0f), 0.45f, new Color(0.55f, 0.2f, 0.25f));
            Ball(pen, Mat("toy_yellow", new Color(0.95f, 0.8f, 0.1f), 0.4f), 0.4f, 0.07f, 1.1f, 0.06f, 10);
            Ball(pen, Mat("toy_blue", new Color(0.15f, 0.4f, 0.9f), 0.4f), -1.2f, 0.06f, 0.9f, 0.05f, 10);
            Box(pen, Mat("hay", new Color(0.85f, 0.75f, 0.4f), 0.1f), 1.0f, 0.06f, -1.6f, 0.6f, 0.08f, 0.4f);
            L.displays.Add(new Spot(pen.P(-1.7f, 0.03f, -0.2f), pen.r * Quaternion.Euler(0f, 15f, 0f), "pet:dog"));
            L.displays.Add(new Spot(pen.P(0.2f, 0.03f, 0.3f), pen.r * Quaternion.Euler(0f, -10f, 0f), "pet:cat"));
            L.displays.Add(new Spot(pen.P(1.5f, 0.03f, -0.6f), pen.r * Quaternion.Euler(0f, -35f, 0f), "pet:rabbit"));
            L.hasStage = true;
            L.stage = new Spot(pen.P(0f, 0f, 0f), pen.r);
            L.stageRadius = 2.5f;

            // aquariums along the back wall
            for (int i = 0; i < 3; i++)
                Aquarium(S.Sub(-4.5f + i * 2.6f, -hd + 0.62f, 0f), 2.1f, 0.55f, 0.75f, i);
            // food and accessories on the right wall
            var shelf = S.Sub(hw - 0.55f, -2.5f, -90f);
            WallShelves(shelf, 4.2f, 2.2f, 4, 0.5f, Mat("shelf_white", new Color(0.92f, 0.92f, 0.9f), 0.4f), m.darkMetal);
            Color[] bags = { new Color(0.85f, 0.2f, 0.15f), new Color(0.15f, 0.45f, 0.8f), new Color(0.95f, 0.7f, 0.1f), new Color(0.2f, 0.6f, 0.3f), new Color(0.6f, 0.3f, 0.7f) };
            int k = 0;
            for (int lv = 0; lv < 4; lv++)
            {
                float y = 0.25f + lv * (2.2f - 0.35f) / 3f + 0.02f;
                for (float x = -1.9f; x < 1.9f; x += 0.36f)
                {
                    Color cc = bags[k++ % bags.Length];
                    if (lv < 2) Box(shelf, Paint(cc, 0.35f), x + 0.14f, y + 0.2f, 0f, 0.28f, 0.4f, 0.14f);
                    else
                        for (int j = 0; j < 3; j++) Cyl(shelf, Paint(cc, 0.6f, 0.4f), x + 0.05f + j * 0.1f, y, 0.05f, 0.04f, 0.1f, 10);
                }
            }
            // leashes and collars on a pegboard by the door, dog beds piled up
            var peg = S.Sub(-hw + 0.34f, 3.5f, 90f);
            Box(peg, Mat("pegboard", new Color(0.82f, 0.74f, 0.58f), 0.15f), 0f, 1.6f, 0f, 2.4f, 1.1f, 0.03f, BoxFaces.PosZ);
            Color[] collars = { new Color(0.8f, 0.1f, 0.12f), new Color(0.12f, 0.35f, 0.85f), new Color(0.2f, 0.7f, 0.42f), new Color(0.95f, 0.75f, 0.1f), new Color(0.85f, 0.3f, 0.6f) };
            for (int i = 0; i < 10; i++)
            {
                Color cc = collars[i % collars.Length];
                Vector3 p = peg.P(-1.0f + i * 0.22f, 1.75f - (i % 2) * 0.35f, 0.04f);
                var ring = new List<Vector2> { new Vector2(0.06f, -0.01f), new Vector2(0.075f, -0.01f), new Vector2(0.075f, 0.01f), new Vector2(0.06f, 0.01f) };
                b.Get(Paint(cc, 0.4f), p).AddLathe(p, peg.r * Quaternion.Euler(90f, 0f, 0f), ring, 18);
                Box(peg, m.chrome, -1.0f + i * 0.22f, 1.82f - (i % 2) * 0.35f, 0.03f, 0.012f, 0.012f, 0.06f);
            }
            for (int i = 0; i < 3; i++) PetBed(S.Sub(-hw + 1.2f, 1.2f, 0f).Sub(0f, 0f, 0f, i * 0.16f), 0.5f - i * 0.04f, bags[i]);
            Plant(S, hw - 1f, hd - 1.2f, 1f);
            Picture(S.Sub(-1.6f, -hd + 0.33f, 0f), m.Sign("pets"), 0f, 3.6f, 0f, 3.2f, 0.8f);
            Wainscot(L, Mat("wall_panel_blue", new Color(0.12f, 0.45f, 0.75f), 0.35f), Mat("rail_white", new Color(0.95f, 0.95f, 0.94f), 0.4f), 0.95f);
            PosterOn(S.Sub(hw - 0.33f, 3.2f, -90f), "poster_pets", 0f, 2.6f, 0f, 1.1f);
            Gondola(S.Sub(0.8f, 3.2f, 0f), 2.2f, bags);

            L.AddLight(-2f, L.ceiling - 0.4f, -2f, new Color(1f, 0.96f, 0.9f));
            L.AddLight(3f, L.ceiling - 0.4f, 2f, new Color(1f, 0.96f, 0.9f));
            L.lightRange = 9f;
            return L;
        }

        // ================================================================== Dépôt Livraisons (missions)

        public ShopLayout Depot(Vector3 c, Vector3 front, Material accent, Material boardPicture)
        {
            var L = EnterableShop("depot", "Dépôt Livraisons", c, front, 40f, 24f, 9f, -6f, m.concrete, accent,
                m.Floor("floor_concrete", new Color(0.66f, 0.68f, 0.7f), 0.45f), Mat("wall_depot", new Color(0.78f, 0.8f, 0.82f), 0.15f), 4f, 6.2f);
            var S = new Fr { o = L.center, r = L.rotation };
            L.staffName = "Karim";
            L.greeting = "Salut ! Des colis et des repas attendent, choisis ta course au comptoir.";
            L.counterLabel = "MISSIONS";
            float hw = L.width * 0.5f, hd = L.depth * 0.5f;

            Counter(L, S.Sub(-1f, 5.6f, 0f), 3.6f, accent, Mat("counter_top_steel", new Color(0.5f, 0.52f, 0.54f), 0.6f, 0.8f));
            // the jobs board behind the counter
            Picture(S.Sub(-1f, -hd + 0.33f, 0f), boardPicture, 0f, 2.9f, 0f, 6.4f, 3.2f);

            // pallet racking with parcels on both sides
            var orange = Mat("rack_orange", new Color(0.9f, 0.42f, 0.06f), 0.45f, 0.3f);
            var beam = Mat("rack_blue", new Color(0.1f, 0.25f, 0.55f), 0.45f, 0.3f);
            Color[] cardboard = { new Color(0.62f, 0.47f, 0.3f), new Color(0.55f, 0.4f, 0.25f), new Color(0.7f, 0.55f, 0.36f), new Color(0.9f, 0.9f, 0.88f) };
            for (int i = 0; i < 3; i++)
            {
                PartsShelves(S.Sub(-hw + 0.8f, -7f + i * 5.2f, 90f), 5f, 4.2f, 4, orange, cardboard);
                PartsShelves(S.Sub(hw - 0.8f, -7f + i * 5.2f, -90f), 5f, 4.2f, 4, beam, cardboard);
            }
            // conveyor along the back with parcels on it
            var conv = S.Sub(10f, -hd + 2.4f, 0f);
            const float cl = 12f;
            Box(conv, m.metal, 0f, 0.78f, 0f, cl, 0.08f, 0.9f);
            Box(conv, m.rubber, 0f, 0.83f, 0f, cl - 0.1f, 0.02f, 0.74f, BoxFaces.PosY);
            for (float x = -cl * 0.5f + 0.4f; x < cl * 0.5f; x += 1.5f)
                foreach (float s in new[] { -0.42f, 0.42f }) Box(conv, m.darkMetal, x, 0.39f, s, 0.06f, 0.78f, 0.06f);
            for (int i = 0; i < 6; i++)
            {
                Color cb = cardboard[i % cardboard.Length];
                float bwid = 0.4f + (i % 3) * 0.15f;
                Box(conv, Mat("box_" + Hex(cb), cb, 0.2f), -cl * 0.5f + 1f + i * 1.9f, 0.84f + bwid * 0.35f, 0f, bwid, bwid * 0.7f, 0.45f);
            }
            Col(conv, 0f, 0.42f, 0f, cl, 0.85f, 0.9f);
            // insulated delivery bags ready for the food runs
            var bagRed = Mat("bag_red", new Color(0.72f, 0.1f, 0.08f), 0.3f);
            var shelf = S.Sub(5.5f, 5.8f, 180f);
            WallShelves(shelf, 3f, 1.4f, 3, 0.5f, m.metal, beam);
            for (int lv = 0; lv < 3; lv++)
                for (int i = 0; i < 4; i++)
                    Box(shelf, bagRed, -1.1f + i * 0.73f, 0.25f + lv * 0.525f + 0.22f, 0f, 0.42f, 0.4f, 0.42f);
            // pallets with stacked boxes
            var pallet = Mat("pallet_wood", new Color(0.66f, 0.52f, 0.34f), 0.2f);
            foreach (var p in new[] { new Vector2(-8f, -1f), new Vector2(-4.5f, -2.5f), new Vector2(6f, -1.5f) })
            {
                var pf = S.Sub(p.x, p.y, p.x * 7f);
                Box(pf, pallet, 0f, 0.07f, 0f, 1.2f, 0.14f, 1.0f);
                for (int i = 0; i < 6; i++)
                {
                    Color cb = cardboard[(i + (int)p.x) & 3];
                    Box(pf, Mat("box_" + Hex(cb), cb, 0.2f), -0.3f + (i % 2) * 0.6f, 0.36f + (i / 2) * 0.44f, 0f, 0.56f, 0.42f, 0.9f);
                }
                Col(pf, 0f, 0.75f, 0f, 1.2f, 1.5f, 1.0f);
            }
            // floor lane markings
            var stripe = Mat("safety_yellow", new Color(0.95f, 0.75f, 0.05f), 0.3f);
            foreach (float x in new[] { -hw + 6f, hw - 6f })
                Box(S, stripe, x, 0.004f, 0f, 0.12f, 0.008f, L.depth - 4f, BoxFaces.PosY, 1f, false);
            L.workers.Add(new Spot(S.P(9.5f, 0f, -hd + 3.4f), S.r * Quaternion.Euler(0f, 180f, 0f), "worker"));
            Wainscot(L, Mat("wall_panel_steel", new Color(0.25f, 0.32f, 0.4f), 0.4f), Mat("safety_yellow", new Color(0.95f, 0.75f, 0.05f), 0.3f), 1.2f);
            Ducts(L, new[] { -10f, 0f, 10f }, Mat("duct_alu", new Color(0.7f, 0.72f, 0.74f), 0.55f, 0.8f));
            var shade = Mat("lamp_shade_steel", new Color(0.3f, 0.33f, 0.36f), 0.5f, 0.6f);
            for (int i = 0; i < 4; i++) HangingLamp(S, -15f + i * 10f, 3f, L.ceiling, 2.2f, shade);
            // the delivery fleet charging by the right wall, top boxes on the back
            var plug = MaterialLibrary.Emissive("charger_led", new Color(0.1f, 0.3f, 0.2f), new Color(0.3f, 1.4f, 0.7f));
            for (int i = 0; i < 3; i++)
            {
                float z = 7.4f + i * 1.4f;
                var spot = S.Sub(hw - 2.2f, z, -90f);
                L.displays.Add(new Spot(spot.P(0f, 0f, 0f), spot.r, "fleet:volt_s1"));
                Box(S, m.darkMetal, hw - 0.4f, 1.0f, z, 0.12f, 0.5f, 0.3f);
                Box(S, plug, hw - 0.47f, 1.1f, z, 0.01f, 0.08f, 0.16f, BoxFaces.NegX, 1f, false);
            }
            // a second row of the fleet on charging posts
            for (int i = 0; i < 3; i++)
            {
                float z = 7.4f + i * 1.4f;
                var spot = S.Sub(hw - 4.8f, z, -90f);
                L.displays.Add(new Spot(spot.P(0f, 0f, 0f), spot.r, "fleet:volt_s1"));
                Box(S, m.darkMetal, hw - 3.6f, 0.55f, z + 0.45f, 0.14f, 1.1f, 0.14f);
                Box(S, plug, hw - 3.68f, 0.95f, z + 0.45f, 0.01f, 0.08f, 0.1f, BoxFaces.NegX, 1f, false);
                Col(S, hw - 3.6f, 0.55f, z + 0.45f, 0.14f, 1.1f, 0.14f);
            }
            // spare delivery boxes stacked by the fleet
            var boxRed = Mat("delivery_box_red", new Color(0.78f, 0.1f, 0.08f), 0.45f);
            for (int i = 0; i < 5; i++)
                Box(S, boxRed, hw - 7.0f + (i % 2) * 0.42f, 0.17f + (i / 2) * 0.35f, 10.6f, 0.36f, 0.32f, 0.36f, BoxFaces.All, 1f, true, i * 7f);
            Col(S, hw - 6.8f, 0.5f, 10.6f, 0.9f, 1.0f, 0.45f);
            // sorting tables in front of the board, cages of parcels, more pallets
            SortingTable(S.Sub(-9.5f, -5.6f, 0f), 2.6f, 1);
            SortingTable(S.Sub(4.6f, -6.4f, 0f), 2.4f, 2);
            for (int i = 0; i < 4; i++) RollCage(S.Sub(9.6f + i * 0.95f, -3.6f, (i % 2) * 4f - 2f), i);
            RollCage(S.Sub(-12.6f, -7.6f, 90f), 5);
            RollCage(S.Sub(-12.6f, -6.6f, 92f), 6);
            foreach (var p in new[] { new Vector2(-9.8f, 2.2f), new Vector2(10.2f, 1.6f) })
            {
                var pf = S.Sub(p.x, p.y, p.x * 3f);
                Box(pf, pallet, 0f, 0.07f, 0f, 1.2f, 0.14f, 1.0f);
                for (int i = 0; i < 4; i++)
                {
                    Color cb = cardboard[(i + 1) & 3];
                    Box(pf, Mat("box_" + Hex(cb), cb, 0.2f), -0.3f + (i % 2) * 0.6f, 0.36f + (i / 2) * 0.44f, 0f, 0.56f, 0.42f, 0.9f);
                }
                Col(pf, 0f, 0.55f, 0f, 1.2f, 1.1f, 1.0f);
            }
            PalletJack(S.Sub(8.3f, -0.1f, 35f));
            Lockers(S.Sub(-hw + 0.6f, 8.6f, 90f), 7);
            PosterOn(S.Sub(-7f, -hd + 0.33f, 0f), "poster_depot", 0f, 2.8f, 0f, 1.3f);
            Bench(S.Sub(-15f, 7.6f, 0f), 2.2f);

            L.AddLight(-8f, L.ceiling - 0.4f, 0f, new Color(1f, 0.98f, 0.95f));
            L.AddLight(8f, L.ceiling - 0.4f, -2f, new Color(1f, 0.98f, 0.95f));
            L.AddLight(-1f, L.ceiling - 0.4f, 3f, new Color(1f, 0.95f, 0.88f));
            L.lightRange = 15f;
            L.lightIntensity = 2.8f;
            return L;
        }
    }
}
