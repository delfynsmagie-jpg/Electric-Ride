using ElectricRide.Core;
using UnityEngine;

namespace ElectricRide.City
{
    /// <summary>Material palette of the city, all textures generated procedurally.</summary>
    public sealed class CityMaterials
    {
        public Material asphalt, markingWhite, markingYellow, bikeLane, sidewalk, plaza, curb, grass, soil, concrete,
            roof, metal, darkMetal, bark, water, glassDark, chrome, rubber, shopFrame, awningRed, awningGreen,
            awningNavy, awningOrange, wood, umbrellaWhite, umbrellaTeal, lampGlow, trafficRed, trafficGreen, trafficAmber,
            signBlue, bench, planter;
        public Material[] leaves;
        public Material[] facades;
        public Material[] towers;
        public Material[] shopfronts;
        public Material[] billboards;
        public Material[] signBands;
        public Material[] flowers;
        public Material[] houseWalls;
        public Material pineNeedles, forestFloor, meadow, rock, sand, dirt, roofTiles, roofSlate, hedge, hill,
            waterDeep, shopGlass, whitePaint, net, tarmacCourt;

        static Texture2D Art(string name) => Resources.Load<Texture2D>("ElectricRide/Art/" + name);

        /// <summary>Illuminated sign of a shop (name and icon drawn in the artwork).</summary>
        public Material Sign(string id)
        {
            var tex = Art("sign_" + id);
            return MaterialLibrary.Emissive("sign_" + id, Color.white, new Color(0.85f, 0.85f, 0.85f), tex);
        }

        /// <summary>Road sign face (texture drawn by tools/make_art.py).</summary>
        public Material RoadSign(string kind)
        {
            return MaterialLibrary.Lit("road_" + kind, Color.white, 0.45f, 0.1f, Art("road_" + kind));
        }

        /// <summary>Traffic light lamps of the two phases (A: avenue, B: cross streets), animated by TrafficLightCycle.</summary>
        public static Material TrafficLamp(char phase, int lamp)
        {
            Color[] baseCol = { new Color(0.35f, 0.03f, 0.03f), new Color(0.35f, 0.22f, 0.02f), new Color(0.03f, 0.3f, 0.12f) };
            string[] names = { "red", "amber", "green" };
            return MaterialLibrary.Emissive("city_lamp_" + phase + "_" + names[lamp], baseCol[lamp], Color.black);
        }

        /// <summary>Printed poster in a frame (not lit by itself).</summary>
        public Material Poster(string art)
        {
            return MaterialLibrary.Lit("poster_" + art, Color.white, 0.35f, 0f, Art(art));
        }

        /// <summary>Interior floor with a tiling texture (floor_tiles, floor_planks, floor_concrete).</summary>
        public Material Floor(string art, Color tint, float smoothness)
        {
            return MaterialLibrary.Lit("floor_" + art + "_" + ColorUtility.ToHtmlStringRGB(tint), tint, smoothness, 0f, Art(art));
        }

        /// <summary>Back-lit picture on a wall (the depot jobs board).</summary>
        public Material Picture(string art)
        {
            return MaterialLibrary.Emissive("picture_" + art, Color.white, new Color(0.8f, 0.8f, 0.8f), Art(art));
        }

        /// <summary>Lit interior seen through a shop window.</summary>
        public Material Interior(string id)
        {
            var tex = Art("interior_" + id);
            return MaterialLibrary.Emissive("interior_" + id, Color.white, new Color(0.55f, 0.55f, 0.55f), tex);
        }

        public static CityMaterials Create()
        {
            var m = new CityMaterials();
            var asphaltTex = ProceduralTextures.Asphalt();
            var asphaltN = ProceduralTextures.AsphaltNormal();
            m.asphalt = MaterialLibrary.LitNormal("city_asphalt", Color.white, asphaltTex, asphaltN, 0.22f, 0.6f);
            m.markingWhite = MaterialLibrary.Lit("city_mark_white", new Color(0.92f, 0.92f, 0.9f), 0.35f);
            m.markingYellow = MaterialLibrary.Lit("city_mark_yellow", new Color(0.95f, 0.72f, 0.1f), 0.35f);
            m.bikeLane = MaterialLibrary.Lit("city_bikelane", Color.white, 0.2f, 0f,
                ProceduralTextures.Noisy(new Color(0.22f, 0.5f, 0.3f), new Color(0.28f, 0.6f, 0.36f), 8, 16, 128, "BikeLane"));
            var paverTex = ProceduralTextures.Pavers(new Color(0.72f, 0.7f, 0.66f), 4, 3);
            var paverN = ProceduralTextures.PaverNormal(4);
            m.sidewalk = MaterialLibrary.LitNormal("city_sidewalk", Color.white, paverTex, paverN, 0.25f, 0.8f);
            var plazaTex = ProceduralTextures.Pavers(new Color(0.8f, 0.74f, 0.64f), 3, 9, 256, 0.035f);
            m.plaza = MaterialLibrary.LitNormal("city_plaza", Color.white, plazaTex, ProceduralTextures.PaverNormal(3, 256, 0.035f), 0.3f, 0.6f);
            m.curb = MaterialLibrary.Lit("city_curb", new Color(0.62f, 0.61f, 0.6f), 0.2f, 0f,
                ProceduralTextures.Noisy(new Color(0.8f, 0.8f, 0.78f), Color.white, 4, 8, 64, "Curb"));
            m.grass = MaterialLibrary.Lit("city_grass", Color.white, 0.12f, 0f, ProceduralTextures.Grass());
            m.soil = MaterialLibrary.Lit("city_soil", new Color(0.24f, 0.18f, 0.13f), 0.1f);
            m.concrete = MaterialLibrary.Lit("city_concrete", Color.white, 0.2f, 0f,
                ProceduralTextures.Noisy(new Color(0.66f, 0.66f, 0.64f), new Color(0.78f, 0.78f, 0.76f), 12, 6, 128, "Concrete"));
            m.roof = MaterialLibrary.Lit("city_roof", new Color(0.42f, 0.42f, 0.43f), 0.15f);
            m.metal = MaterialLibrary.Lit("city_metal", new Color(0.32f, 0.34f, 0.36f), 0.55f, 0.7f);
            m.darkMetal = MaterialLibrary.Lit("city_darkmetal", new Color(0.1f, 0.11f, 0.12f), 0.45f, 0.6f);
            m.bark = MaterialLibrary.Lit("city_bark", new Color(0.3f, 0.22f, 0.16f), 0.1f, 0f,
                ProceduralTextures.Noisy(new Color(0.5f, 0.45f, 0.42f), new Color(0.9f, 0.85f, 0.8f), 5, 12, 64, "Bark"));
            m.leaves = new[]
            {
                MaterialLibrary.Lit("city_leaves_a", Color.white, 0.15f, 0f, ProceduralTextures.Foliage(new Color(0.12f, 0.3f, 0.1f), new Color(0.35f, 0.58f, 0.2f), 1)),
                MaterialLibrary.Lit("city_leaves_b", Color.white, 0.15f, 0f, ProceduralTextures.Foliage(new Color(0.15f, 0.33f, 0.12f), new Color(0.45f, 0.62f, 0.22f), 2)),
                MaterialLibrary.Lit("city_leaves_c", Color.white, 0.15f, 0f, ProceduralTextures.Foliage(new Color(0.1f, 0.26f, 0.12f), new Color(0.28f, 0.5f, 0.24f), 3))
            };
            m.water = MaterialLibrary.Lit("city_water", new Color(0.12f, 0.32f, 0.42f), 0.96f, 0.15f);
            m.glassDark = MaterialLibrary.Lit("city_glass_dark", new Color(0.08f, 0.12f, 0.16f), 0.95f, 0.7f);
            m.chrome = MaterialLibrary.Lit("city_chrome", new Color(0.8f, 0.8f, 0.82f), 0.9f, 0.95f);
            m.rubber = MaterialLibrary.Lit("city_rubber", new Color(0.05f, 0.05f, 0.05f), 0.25f);
            m.shopFrame = MaterialLibrary.Lit("city_shopframe", new Color(0.12f, 0.12f, 0.13f), 0.5f, 0.6f);
            m.awningRed = MaterialLibrary.Lit("city_awning_red", new Color(0.72f, 0.14f, 0.12f), 0.2f);
            m.awningGreen = MaterialLibrary.Lit("city_awning_green", new Color(0.12f, 0.4f, 0.24f), 0.2f);
            m.awningNavy = MaterialLibrary.Lit("city_awning_navy", new Color(0.1f, 0.15f, 0.32f), 0.2f);
            m.awningOrange = MaterialLibrary.Lit("city_awning_orange", new Color(0.88f, 0.45f, 0.12f), 0.2f);
            m.wood = MaterialLibrary.Lit("city_wood", new Color(0.55f, 0.36f, 0.2f), 0.3f);
            m.umbrellaWhite = MaterialLibrary.Lit("city_umbrella_white", new Color(0.94f, 0.92f, 0.88f), 0.2f);
            m.umbrellaTeal = MaterialLibrary.Lit("city_umbrella_teal", new Color(0.1f, 0.5f, 0.52f), 0.2f);
            m.lampGlow = MaterialLibrary.Emissive("city_lamp_glow", new Color(1f, 0.95f, 0.85f), new Color(0.8f, 0.7f, 0.5f));
            m.trafficRed = MaterialLibrary.Emissive("city_tl_red", new Color(0.6f, 0.05f, 0.05f), new Color(3f, 0.2f, 0.15f));
            m.trafficGreen = MaterialLibrary.Emissive("city_tl_green", new Color(0.05f, 0.5f, 0.2f), new Color(0.2f, 2.5f, 0.9f));
            m.trafficAmber = MaterialLibrary.Emissive("city_tl_amber", new Color(0.4f, 0.25f, 0.02f), new Color(0.3f, 0.18f, 0f));
            m.signBlue = MaterialLibrary.Lit("city_sign_blue", new Color(0.1f, 0.3f, 0.7f), 0.4f);
            m.bench = MaterialLibrary.Lit("city_bench", new Color(0.45f, 0.3f, 0.18f), 0.35f);
            m.planter = MaterialLibrary.Lit("city_planter", new Color(0.35f, 0.35f, 0.37f), 0.3f);

            m.facades = new[]
            {
                Facade("fac_cream", new Color(0.86f, 0.8f, 0.68f), new Color(0.35f, 0.3f, 0.26f), 0.46f, 0.5f, 1, false),
                Facade("fac_brick", new Color(0.62f, 0.32f, 0.24f), new Color(0.88f, 0.86f, 0.82f), 0.42f, 0.52f, 2, false),
                Facade("fac_white", new Color(0.9f, 0.9f, 0.88f), new Color(0.2f, 0.22f, 0.25f), 0.6f, 0.56f, 3, true),
                Facade("fac_grey", new Color(0.55f, 0.56f, 0.58f), new Color(0.15f, 0.16f, 0.18f), 0.64f, 0.58f, 4, false),
                Facade("fac_sand", new Color(0.78f, 0.66f, 0.5f), new Color(0.95f, 0.95f, 0.92f), 0.4f, 0.5f, 5, true),
                Facade("fac_terracotta", new Color(0.74f, 0.45f, 0.32f), new Color(0.25f, 0.2f, 0.18f), 0.5f, 0.5f, 6, true),
                Facade("fac_slate", new Color(0.32f, 0.36f, 0.4f), new Color(0.75f, 0.75f, 0.72f), 0.66f, 0.6f, 7, false)
            };
            m.towers = new[]
            {
                Tower("tower_blue", new Color(0.55f, 0.72f, 0.88f), new Color(0.1f, 0.2f, 0.32f), new Color(0.6f, 0.65f, 0.7f), 11),
                Tower("tower_teal", new Color(0.5f, 0.78f, 0.8f), new Color(0.08f, 0.24f, 0.28f), new Color(0.2f, 0.22f, 0.24f), 12),
                Tower("tower_bronze", new Color(0.78f, 0.66f, 0.5f), new Color(0.2f, 0.15f, 0.1f), new Color(0.25f, 0.2f, 0.16f), 13),
                Tower("tower_silver", new Color(0.82f, 0.86f, 0.9f), new Color(0.25f, 0.3f, 0.36f), new Color(0.7f, 0.72f, 0.75f), 14)
            };
            m.shopfronts = new[]
            {
                MaterialLibrary.Lit("shop_a", Color.white, 0.8f, 0.1f, ProceduralTextures.Shopfront(new Color(0.12f, 0.12f, 0.13f), 1)),
                MaterialLibrary.Lit("shop_b", Color.white, 0.8f, 0.1f, ProceduralTextures.Shopfront(new Color(0.45f, 0.3f, 0.18f), 2)),
                MaterialLibrary.Lit("shop_c", Color.white, 0.8f, 0.1f, ProceduralTextures.Shopfront(new Color(0.85f, 0.85f, 0.82f), 3))
            };
            m.billboards = new Material[4];
            for (int i = 0; i < m.billboards.Length; i++)
            {
                var tex = ProceduralTextures.Billboard(i * 3 + 1);
                m.billboards[i] = MaterialLibrary.Emissive("billboard_" + i, Color.white, new Color(0.55f, 0.55f, 0.55f), tex);
            }
            m.flowers = new[]
            {
                MaterialLibrary.Lit("flowers_pink", Color.white, 0.2f, 0f, ProceduralTextures.Foliage(new Color(0.75f, 0.2f, 0.45f), new Color(1f, 0.6f, 0.8f), 21)),
                MaterialLibrary.Lit("flowers_yellow", Color.white, 0.2f, 0f, ProceduralTextures.Foliage(new Color(0.85f, 0.6f, 0.05f), new Color(1f, 0.92f, 0.35f), 22)),
                MaterialLibrary.Lit("flowers_white", Color.white, 0.2f, 0f, ProceduralTextures.Foliage(new Color(0.75f, 0.78f, 0.72f), new Color(1f, 1f, 0.96f), 23)),
                MaterialLibrary.Lit("flowers_purple", Color.white, 0.2f, 0f, ProceduralTextures.Foliage(new Color(0.35f, 0.2f, 0.6f), new Color(0.65f, 0.5f, 0.95f), 24)),
                MaterialLibrary.Lit("flowers_red", Color.white, 0.2f, 0f, ProceduralTextures.Foliage(new Color(0.6f, 0.06f, 0.08f), new Color(0.95f, 0.25f, 0.2f), 25))
            };
            m.pineNeedles = MaterialLibrary.Lit("pine_needles", Color.white, 0.1f, 0f, ProceduralTextures.Foliage(new Color(0.05f, 0.18f, 0.1f), new Color(0.16f, 0.36f, 0.18f), 31));
            m.forestFloor = MaterialLibrary.Lit("forest_floor", new Color(0.7f, 0.72f, 0.62f), 0.08f, 0f, ProceduralTextures.Grass());
            m.meadow = MaterialLibrary.Lit("meadow", new Color(0.92f, 1f, 0.85f), 0.1f, 0f, ProceduralTextures.Grass());
            m.rock = MaterialLibrary.Lit("rock", Color.white, 0.15f, 0f, ProceduralTextures.Noisy(new Color(0.4f, 0.4f, 0.38f), new Color(0.62f, 0.6f, 0.56f), 41, 8, 128, "Rock"));
            m.sand = MaterialLibrary.Lit("sand", Color.white, 0.1f, 0f, ProceduralTextures.Noisy(new Color(0.78f, 0.68f, 0.5f), new Color(0.88f, 0.8f, 0.64f), 42, 24, 128, "Sand"));
            m.dirt = MaterialLibrary.Lit("dirt_path", Color.white, 0.08f, 0f, ProceduralTextures.Noisy(new Color(0.45f, 0.35f, 0.24f), new Color(0.6f, 0.5f, 0.36f), 43, 20, 128, "Dirt"));
            m.roofTiles = MaterialLibrary.Lit("roof_tiles", Color.white, 0.25f, 0f, ProceduralTextures.Pavers(new Color(0.62f, 0.28f, 0.18f), 8, 51, 128, 0.12f));
            m.roofSlate = MaterialLibrary.Lit("roof_slate", Color.white, 0.35f, 0f, ProceduralTextures.Pavers(new Color(0.28f, 0.3f, 0.34f), 8, 52, 128, 0.1f));
            m.hedge = MaterialLibrary.Lit("hedge", Color.white, 0.12f, 0f, ProceduralTextures.Foliage(new Color(0.08f, 0.24f, 0.09f), new Color(0.22f, 0.45f, 0.16f), 61));
            m.hill = MaterialLibrary.Lit("hill", new Color(0.55f, 0.66f, 0.45f), 0.05f, 0f, ProceduralTextures.Foliage(new Color(0.12f, 0.24f, 0.1f), new Color(0.3f, 0.45f, 0.2f), 62));
            m.waterDeep = MaterialLibrary.Lit("water_pond", new Color(0.1f, 0.28f, 0.33f), 0.97f, 0.1f);
            m.shopGlass = MaterialLibrary.Lit("shop_glass", new Color(0.55f, 0.65f, 0.72f, 1f), 0.98f, 0.4f);
            m.whitePaint = MaterialLibrary.Lit("white_paint", new Color(0.94f, 0.94f, 0.92f), 0.3f);
            m.net = MaterialLibrary.Lit("goal_net", new Color(0.85f, 0.85f, 0.85f), 0.1f);
            m.tarmacCourt = MaterialLibrary.Lit("court", new Color(0.18f, 0.36f, 0.55f), 0.25f);
            m.houseWalls = new[]
            {
                MaterialLibrary.Lit("house_cream", new Color(0.93f, 0.88f, 0.78f), 0.2f),
                MaterialLibrary.Lit("house_white", new Color(0.95f, 0.95f, 0.93f), 0.2f),
                MaterialLibrary.Lit("house_sage", new Color(0.72f, 0.8f, 0.7f), 0.2f),
                MaterialLibrary.Lit("house_sand", new Color(0.88f, 0.76f, 0.6f), 0.2f),
                MaterialLibrary.Lit("house_rose", new Color(0.9f, 0.72f, 0.68f), 0.2f),
                MaterialLibrary.Lit("house_blue", new Color(0.72f, 0.8f, 0.88f), 0.2f)
            };
            m.signBands = new[]
            {
                MaterialLibrary.Lit("band_teal", new Color(0.05f, 0.45f, 0.45f), 0.4f),
                MaterialLibrary.Lit("band_wine", new Color(0.45f, 0.08f, 0.15f), 0.4f),
                MaterialLibrary.Lit("band_black", new Color(0.08f, 0.08f, 0.09f), 0.5f),
                MaterialLibrary.Lit("band_gold", new Color(0.75f, 0.58f, 0.25f), 0.6f, 0.5f)
            };
            return m;
        }

        static Material Facade(string key, Color wall, Color frame, float winW, float winH, int seed, bool balcony)
        {
            var glassTop = new Color(0.62f, 0.75f, 0.86f);
            var glassBottom = new Color(0.12f, 0.15f, 0.19f);
            var tex = ProceduralTextures.FacadeBay(wall, frame, glassTop, glassBottom, winW, winH, seed, balcony);
            return MaterialLibrary.Lit(key, Color.white, 0.35f, 0f, tex);
        }

        static Material Tower(string key, Color top, Color bottom, Color mullion, int seed)
        {
            var tex = ProceduralTextures.CurtainWall(top, bottom, mullion, seed);
            return MaterialLibrary.Lit(key, Color.white, 0.9f, 0.55f, tex);
        }
    }
}
