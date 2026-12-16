using UnityEngine;

namespace ElectricRide.Core
{
    /// <summary>
    /// Generates every texture of the prototype at startup (asphalt, pavers, facades,
    /// tire tread...). Nothing is downloaded: the repository only contains code, so it
    /// stays free of third-party licences.
    /// </summary>
    public static class ProceduralTextures
    {
        // ---------- noise ----------
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0x00FFFFFF) / 16777215f;
            }
        }

        static float ValueNoise(float x, float y, int seed, int period)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int xa = Mod(x0, period), xb = Mod(x0 + 1, period);
            int ya = Mod(y0, period), yb = Mod(y0 + 1, period);
            float a = Hash(xa, ya, seed), b = Hash(xb, ya, seed);
            float c = Hash(xa, yb, seed), d = Hash(xb, yb, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static int Mod(int a, int m) => ((a % m) + m) % m;

        /// <summary>Tileable fractal noise in 0..1; u,v in 0..1.</summary>
        public static float Fbm(float u, float v, int seed, int baseFreq = 4, int octaves = 4)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int freq = baseFreq;
            for (int o = 0; o < octaves; o++)
            {
                sum += ValueNoise(u * freq, v * freq, seed + o * 31, freq) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2;
            }
            return sum / norm;
        }

        static Texture2D NewTexture(int w, int h, string name, bool linear = false)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true, linear)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            return tex;
        }

        static Texture2D Finish(Texture2D tex, Color32[] px)
        {
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static Color32 C(Color c) => c;

        // ---------- ground ----------
        public static Texture2D Asphalt(int size = 256)
        {
            var tex = NewTexture(size, size, "Asphalt");
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float n = Fbm(u, v, 11, 8, 4);
                float grain = Hash(x, y, 3);
                float g = 0.20f + n * 0.10f + (grain > 0.93f ? 0.10f : 0f) - (grain < 0.05f ? 0.05f : 0f);
                px[y * size + x] = C(new Color(g, g, g * 1.03f, 1f));
            }
            return Finish(tex, px);
        }

        /// <summary>Square pavers with grout lines; tiles per texture side given.</summary>
        public static Texture2D Pavers(Color baseColor, int tiles, int seed, int size = 256, float grout = 0.06f)
        {
            var tex = NewTexture(size, size, "Pavers");
            var px = new Color32[size * size];
            float cell = size / (float)tiles;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int cx = (int)(x / cell), cy = (int)(y / cell);
                float fx = x / cell - cx, fy = y / cell - cy;
                bool g = fx < grout || fy < grout;
                float tileTone = 0.88f + Hash(cx, cy, seed) * 0.2f;
                float n = Fbm(x / (float)size, y / (float)size, seed, 8, 3);
                Color col = baseColor * (tileTone * (0.9f + n * 0.2f));
                if (g) col = baseColor * 0.55f;
                col.a = 1f;
                px[y * size + x] = C(col);
            }
            return Finish(tex, px);
        }

        /// <summary>Normal map (RGB encoded, alpha = 1) built from paver grout lines.</summary>
        public static Texture2D PaverNormal(int tiles, int size = 256, float grout = 0.06f)
        {
            var tex = NewTexture(size, size, "PaverNormal", true);
            var hgt = new float[size * size];
            float cell = size / (float)tiles;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fx = x / cell % 1f, fy = y / cell % 1f;
                float edge = Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy));
                hgt[y * size + x] = Mathf.Clamp01(edge / (grout * 1.5f)) + Fbm(x / (float)size, y / (float)size, 5, 16, 2) * 0.15f;
            }
            return NormalFromHeight(tex, hgt, size, 3f);
        }

        public static Texture2D AsphaltNormal(int size = 256)
        {
            var tex = NewTexture(size, size, "AsphaltNormal", true);
            var hgt = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                hgt[y * size + x] = Fbm(x / (float)size, y / (float)size, 21, 16, 3) + Hash(x, y, 9) * 0.25f;
            return NormalFromHeight(tex, hgt, size, 1.2f);
        }

        static Texture2D hairAlbedo, hairNormal;

        /// <summary>
        /// Hair strands running along V (from the roots to the tips), tileable: albedo near
        /// white with darker gaps and lighter strands (the hair colour tints it), and the
        /// matching normal map that gives the hair its sheen.
        /// </summary>
        public static void HairStrands(out Texture2D albedo, out Texture2D normal, int size = 256)
        {
            if (hairAlbedo != null && hairNormal != null)
            {
                albedo = hairAlbedo;
                normal = hairNormal;
                return;
            }
            var hgt = new float[size * size];
            var rng = new System.Random(4242);
            // hundreds of strands, each a thin column that waves a little along its length
            for (int k = 0; k < size * 3; k++)
            {
                float x0 = (float)rng.NextDouble() * size;
                int y0 = rng.Next(size), len = size / 3 + rng.Next(size);
                float bright = 0.35f + 0.65f * (float)rng.NextDouble();
                float phase = (float)rng.NextDouble() * 6.28f, wave = 0.6f + 1.4f * (float)rng.NextDouble();
                for (int j = 0; j < len; j++)
                {
                    int y = (y0 + j) % size;
                    float x = x0 + Mathf.Sin(phase + j * 6.28f / size * 2f) * wave;
                    int xi = Mathf.FloorToInt(x);
                    float f = x - xi;
                    float taper = Mathf.Sin(Mathf.PI * j / len);
                    int a = Mod(xi, size), b = Mod(xi + 1, size);
                    hgt[y * size + a] = Mathf.Max(hgt[y * size + a], bright * taper * (1f - f));
                    hgt[y * size + b] = Mathf.Max(hgt[y * size + b], bright * taper * f);
                }
            }
            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++)
            {
                byte v = (byte)(255 * Mathf.Lerp(0.62f, 1f, hgt[i]));
                px[i] = new Color32(v, v, v, 255);
            }
            hairAlbedo = Finish(NewTexture(size, size, "HairStrands", false), px);
            hairNormal = NormalFromHeight(NewTexture(size, size, "HairStrandsNormal", true), hgt, size, 2.2f);
            albedo = hairAlbedo;
            normal = hairNormal;
        }

        static Texture2D NormalFromHeight(Texture2D tex, float[] h, int size, float strength)
        {
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float l = h[y * size + Mod(x - 1, size)], r = h[y * size + Mod(x + 1, size)];
                float d = h[Mod(y - 1, size) * size + x], u = h[Mod(y + 1, size) * size + x];
                var n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                px[y * size + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255), (byte)((n.y * 0.5f + 0.5f) * 255),
                    (byte)((n.z * 0.5f + 0.5f) * 255), 255);
            }
            return Finish(tex, px);
        }

        public static Texture2D Noisy(Color a, Color b, int seed, int freq = 6, int size = 128, string name = "Noisy")
        {
            var tex = NewTexture(size, size, name);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = Fbm(x / (float)size, y / (float)size, seed, freq, 4);
                var c = Color.Lerp(a, b, n);
                c.a = 1f;
                px[y * size + x] = C(c);
            }
            return Finish(tex, px);
        }

        public static Texture2D Grass(int size = 256)
        {
            var tex = NewTexture(size, size, "Grass");
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = Fbm(x / (float)size, y / (float)size, 77, 6, 4);
                float blade = Hash(x, y, 12);
                var c = Color.Lerp(new Color(0.20f, 0.36f, 0.12f), new Color(0.36f, 0.52f, 0.20f), n);
                c *= 0.85f + blade * 0.3f;
                c.a = 1f;
                px[y * size + x] = C(c);
            }
            return Finish(tex, px);
        }

        public static Texture2D Foliage(Color dark, Color light, int seed, int size = 128)
        {
            var tex = NewTexture(size, size, "Foliage");
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = Fbm(x / (float)size, y / (float)size, seed, 8, 4);
                float leaf = Hash(x / 3, y / 3, seed + 1);
                var c = Color.Lerp(dark, light, Mathf.Clamp01(n * 1.2f - 0.1f));
                c *= 0.8f + leaf * 0.4f;
                c.a = 1f;
                px[y * size + x] = C(c);
            }
            return Finish(tex, px);
        }

        // ---------- buildings ----------
        /// <summary>
        /// One facade bay = one window on one floor. The building mesh UVs are scaled so
        /// that one texture tile covers exactly one bay (bay width x floor height).
        /// </summary>
        public static Texture2D FacadeBay(Color wall, Color frame, Color glassTop, Color glassBottom,
            float windowW, float windowH, int seed, bool balconyLine = false, int size = 128)
        {
            var tex = NewTexture(size, size, "Facade");
            var px = new Color32[size * size];
            float wx0 = (1f - windowW) * 0.5f, wx1 = 1f - wx0;
            float wy0 = 0.22f, wy1 = wy0 + windowH;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float n = Fbm(u, v, seed, 4, 3);
                Color c = wall * (0.9f + n * 0.18f);
                bool inWin = u > wx0 && u < wx1 && v > wy0 && v < wy1;
                float fw = 0.035f;
                bool inFrame = u > wx0 - fw && u < wx1 + fw && v > wy0 - fw && v < wy1 + fw && !inWin;
                if (inFrame) c = frame;
                if (inWin)
                {
                    float t = (v - wy0) / (wy1 - wy0);
                    c = Color.Lerp(glassBottom, glassTop, t * t);
                    // mullion
                    if (Mathf.Abs(u - 0.5f) < 0.012f) c = frame;
                    // reflection streak
                    float streak = Mathf.Clamp01(1f - Mathf.Abs((u - wx0) - (v - wy0) * 0.6f - 0.15f) * 12f);
                    c = Color.Lerp(c, glassTop * 1.3f, streak * 0.25f);
                }
                // sill
                if (!inWin && u > wx0 - 0.05f && u < wx1 + 0.05f && v > wy0 - 0.07f && v < wy0 - fw) c = wall * 1.15f;
                if (balconyLine && v < 0.08f) c = frame * 0.9f;
                c.a = 1f;
                px[y * size + x] = C(c);
            }
            return Finish(tex, px);
        }

        public static Texture2D CurtainWall(Color glassTop, Color glassBottom, Color mullion, int seed, int size = 128)
        {
            var tex = NewTexture(size, size, "CurtainWall");
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float t = v;
                Color c = Color.Lerp(glassBottom, glassTop, t);
                float n = Fbm(u, v, seed, 2, 2);
                c *= 0.9f + n * 0.2f;
                if (u < 0.03f || u > 0.97f || v < 0.04f || Mathf.Abs(u - 0.5f) < 0.008f) c = mullion;
                if (v > 0.08f && v < 0.12f) c = Color.Lerp(c, mullion, 0.6f);
                c.a = 1f;
                px[y * size + x] = C(c);
            }
            return Finish(tex, px);
        }

        public static Texture2D Shopfront(Color frame, int seed, int size = 128)
        {
            var tex = NewTexture(size * 2, size, "Shopfront");
            int w = size * 2;
            var px = new Color32[w * size];
            var warm = new Color(0.95f, 0.82f, 0.6f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)size;
                Color c;
                bool frameV = u < 0.03f || u > 0.97f || Mathf.Abs(u - 0.5f) < 0.015f;
                bool frameH = v < 0.06f || v > 0.9f;
                if (frameV || frameH) c = frame;
                else
                {
                    // interior seen through glass: warm light, shelves
                    float shelves = (Mathf.Repeat(v * 5f, 1f) < 0.1f) ? 0.6f : 1f;
                    float n = Fbm(u, v, seed, 6, 3);
                    c = Color.Lerp(new Color(0.12f, 0.13f, 0.15f), warm * 0.55f, 0.35f + n * 0.4f) * shelves;
                    float streak = Mathf.Clamp01(1f - Mathf.Abs(u * 2f % 1f - v * 0.5f - 0.2f) * 8f);
                    c = Color.Lerp(c, new Color(0.75f, 0.85f, 0.95f), streak * 0.3f);
                }
                c.a = 1f;
                px[y * w + x] = C(c);
            }
            return Finish(tex, px);
        }

        /// <summary>Abstract billboard artwork (original shapes, no text, no brands).</summary>
        public static Texture2D Billboard(int seed, int size = 128)
        {
            var tex = NewTexture(size * 2, size, "Billboard");
            int w = size * 2;
            var px = new Color32[w * size];
            var palette = new[]
            {
                new Color(0.95f, 0.25f, 0.45f), new Color(0.1f, 0.75f, 0.95f), new Color(0.98f, 0.75f, 0.15f),
                new Color(0.25f, 0.95f, 0.55f), new Color(0.55f, 0.3f, 0.95f), new Color(1f, 0.45f, 0.2f)
            };
            Color a = palette[seed % palette.Length], b = palette[(seed * 7 + 3) % palette.Length];
            float cx = 0.3f + Hash(seed, 1, 5) * 0.4f, cy = 0.5f, r = 0.25f + Hash(seed, 2, 5) * 0.15f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)size;
                Color c = Color.Lerp(a * 0.35f, b * 0.6f, u);
                float d = Vector2.Distance(new Vector2(u * 2f, v), new Vector2(cx * 2f, cy));
                if (d < r) c = Color.Lerp(b, Color.white, 0.2f);
                if (d < r * 0.55f) c = a;
                if (Mathf.Repeat(u * 6f + v * 2f, 1f) < 0.08f && u > 0.6f) c = Color.white * 0.9f;
                if (v > 0.15f && v < 0.22f && u > 0.62f && u < 0.92f) c = Color.white;
                if (v > 0.28f && v < 0.33f && u > 0.62f && u < 0.82f) c = Color.white * 0.85f;
                c.a = 1f;
                px[y * w + x] = C(c);
            }
            return Finish(tex, px);
        }

        // ---------- vehicles ----------
        public static Texture2D TireTread(bool offroad, int size = 128)
        {
            var tex = NewTexture(size, size / 2, "Tread");
            int h = size / 2;
            var px = new Color32[size * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)h;
                float g = 0.09f;
                float centre = Mathf.Abs(v - 0.5f);
                if (offroad)
                {
                    bool knob = Mathf.Repeat(u * 16f + (v > 0.5f ? 0.5f : 0f), 1f) < 0.55f && centre > 0.05f && centre < 0.42f;
                    g = knob ? 0.13f : 0.05f;
                }
                else
                {
                    bool groove = centre < 0.03f || Mathf.Abs(Mathf.Repeat(u * 24f + v * 3f, 1f) - 0.5f) < 0.06f && centre > 0.12f && centre < 0.4f;
                    g = groove ? 0.04f : 0.11f;
                }
                g += Hash(x, y, 4) * 0.02f;
                px[y * size + x] = new Color32((byte)(g * 255), (byte)(g * 255), (byte)(g * 255), 255);
            }
            return Finish(tex, px);
        }

        static Texture2D carbon;

        /// <summary>2x2 twill carbon weave (cached: one texture for the whole game).</summary>
        public static Texture2D Carbon()
        {
            if (carbon != null) return carbon;
            const int size = 64, cell = 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Carbon", wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int cx = x / cell, cy = y / cell;
                bool warp = ((cx + cy) & 3) < 2;
                float u = warp ? (x % cell + 0.5f) / cell : (y % cell + 0.5f) / cell;
                // each tow is a rounded bundle: bright in the middle, dark at its edges
                float tow = Mathf.Sin(u * Mathf.PI);
                float v = 0.05f + 0.11f * tow * (warp ? 1f : 0.72f);
                byte b = (byte)(Mathf.Clamp01(v) * 255f);
                px[y * size + x] = new Color32(b, b, (byte)Mathf.Min(255, b + 3), 255);
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            carbon = tex;
            return tex;
        }

        public static Texture2D DeckGrip(int size = 128)
        {
            return Noisy(new Color(0.05f, 0.05f, 0.055f), new Color(0.13f, 0.13f, 0.14f), 41, 32, size, "Grip");
        }

        // ---------- UI ----------
        public static Texture2D Circle(int size, float edgeSoftness, bool ring = false, float ringWidth = 0.12f)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = ring ? "Ring" : "Circle", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = Mathf.Clamp01((1f - d) / edgeSoftness);
                if (ring) a *= Mathf.Clamp01((d - (1f - ringWidth)) / edgeSoftness);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        public static Texture2D RoundedRect(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "RoundedRect", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                float dy = Mathf.Max(0, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(radius - d);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
