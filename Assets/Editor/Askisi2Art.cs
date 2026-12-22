using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Φτιάχνει με κώδικα τις εικόνες του παιχνιδιού (ουρανό, σύννεφα, πόλη, έδαφος, σκιές, εικονίδια)
/// και ξαναχρωματίζει τα CC0 επίπεδα των λόφων. Οι εικόνες αποθηκεύονται στο Assets/Game/Textures.
/// Όλα τα σχέδια που κινούνται τυλίγονται οριζόντια, ώστε η επανάληψη να μη φαίνεται.
/// </summary>
public static class Askisi2Art
{
    public const string FOLDER = "Assets/Game/Textures/";
    const string HILLS = "Assets/ThirdParty/Backgrounds/Level1_Hills/";

    // ---------------------------------------------------------------------------------------
    // Καμβάς: (0,0) κάτω αριστερά, x που βγαίνει από τη μία πλευρά μπαίνει από την άλλη.

    class Canvas
    {
        public readonly int w, h;
        public readonly Color[] pixels;

        public Canvas(int width, int height)
        {
            w = width;
            h = height;
            pixels = new Color[width * height];
        }

        public void Blend(int x, int y, Color c)
        {
            if (y < 0 || y >= h || c.a <= 0f) return;
            x = ((x % w) + w) % w;

            Color under = pixels[y * w + x];
            float a = c.a + under.a * (1f - c.a);
            Color mixed = (c * c.a + under * (under.a * (1f - c.a))) / a;
            mixed.a = a;
            pixels[y * w + x] = mixed;
        }

        /// <summary>Γεμίζει ένα σχήμα. Το 3x3 supersampling δίνει λείες άκρες.</summary>
        public void Fill(float x0, float y0, float x1, float y1, Func<float, float, bool> inside, Func<float, float, Color> color)
        {
            for (int y = Mathf.Max(0, Mathf.FloorToInt(y0)); y < Mathf.Min(h, Mathf.CeilToInt(y1)); y++)
                for (int x = Mathf.FloorToInt(x0); x < Mathf.CeilToInt(x1); x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                            if (inside(x + (sx + 0.5f) / 3f, y + (sy + 0.5f) / 3f)) hits++;
                    if (hits == 0) continue;

                    Color c = color(x, y);
                    c.a *= hits / 9f;
                    Blend(x, y, c);
                }
        }

        public void Rect(float x, float y, float width, float height, Color color)
        {
            Fill(x, y, x + width, y + height, (px, py) => px >= x && px < x + width && py >= y && py < y + height, (a, b) => color);
        }

        public void Ellipse(float cx, float cy, float rx, float ry, Color color)
        {
            Fill(cx - rx, cy - ry, cx + rx, cy + ry,
                 (px, py) => Sq((px - cx) / rx) + Sq((py - cy) / ry) <= 1f, (a, b) => color);
        }

        public void RoundRect(float x, float y, float width, float height, float radius, Color color)
        {
            Fill(x, y, x + width, y + height, (px, py) =>
            {
                float dx = Mathf.Max(x + radius - px, 0f, px - (x + width - radius));
                float dy = Mathf.Max(y + radius - py, 0f, py - (y + height - radius));
                return px >= x && px <= x + width && py >= y && py <= y + height && dx * dx + dy * dy <= radius * radius;
            }, (a, b) => color);
        }

        /// <summary>Απαλή λάμψη γύρω από ένα σημείο.</summary>
        public void Glow(float cx, float cy, float radius, Color color)
        {
            for (int y = Mathf.FloorToInt(cy - radius); y <= Mathf.CeilToInt(cy + radius); y++)
                for (int x = Mathf.FloorToInt(cx - radius); x <= Mathf.CeilToInt(cx + radius); x++)
                {
                    float d = Mathf.Sqrt(Sq(x + 0.5f - cx) + Sq(y + 0.5f - cy)) / radius;
                    if (d >= 1f) continue;
                    Color c = color;
                    c.a *= Sq(1f - d);
                    Blend(x, y, c);
                }
        }
    }

    static float Sq(float v) { return v * v; }

    public static Color Hex(string hex, float alpha = 1f)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        c.a = alpha;
        return c;
    }

    static float Range(System.Random random, float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }

    /// <summary>Κάθετη διαβάθμιση με ενδιάμεσα σημεία (t = 0 κάτω, t = 1 πάνω).</summary>
    static Color Gradient(float t, params (float at, string hex)[] stops)
    {
        if (t <= stops[0].at) return Hex(stops[0].hex);
        for (int i = 1; i < stops.Length; i++)
            if (t <= stops[i].at)
                return Color.Lerp(Hex(stops[i - 1].hex), Hex(stops[i].hex),
                                  Mathf.InverseLerp(stops[i - 1].at, stops[i].at, t));
        return Hex(stops[stops.Length - 1].hex);
    }

    // ---------------------------------------------------------------------------------------
    // Αποθήκευση και ρυθμίσεις εισαγωγής

    static string Save(Canvas canvas, string name, bool sprite = false, float border = 0f)
    {
        // Στα διάφανα pixels δίνουμε το χρώμα του γειτονικού, για να μη βγαίνουν σκούρες άκρες.
        Color32[] data = new Color32[canvas.pixels.Length];
        for (int i = 0; i < data.Length; i++) data[i] = canvas.pixels[i];

        var texture = new Texture2D(canvas.w, canvas.h, TextureFormat.RGBA32, false);
        texture.SetPixels32(data);
        Directory.CreateDirectory(FOLDER);
        string path = FOLDER + name + ".png";
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
        if (sprite)
        {
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = new Vector4(border, border, border, border);
        }
        importer.wrapModeU = sprite ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        importer.wrapModeV = TextureWrapMode.Clamp;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.maxTextureSize = 4096;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return path;
    }

    // ---------------------------------------------------------------------------------------
    // Κοινά: σκιά και εικονίδια του UI

    public static void CreateCommon()
    {
        var shadow = new Canvas(128, 64);
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 128; x++)
            {
                float d = Mathf.Sqrt(Sq((x + 0.5f - 64f) / 64f) + Sq((y + 0.5f - 32f) / 32f));
                shadow.pixels[y * 128 + x] = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, (1f - d) * 1.8f));
            }
        Save(shadow, "Shadow");

        var round = new Canvas(64, 64);
        round.RoundRect(0, 0, 64, 64, 26, Color.white);
        Save(round, "UI_Round", true, 28f);

        var coin = new Canvas(96, 96);
        coin.Ellipse(48, 48, 46, 46, Hex("E08A00"));
        coin.Ellipse(48, 48, 37, 37, Hex("FFC928"));
        coin.RoundRect(41, 26, 14, 44, 7, Hex("E08A00"));
        coin.Ellipse(33, 66, 7, 5, Hex("FFF3B0"));
        Save(coin, "UI_Coin", true);

        var heart = new Canvas(96, 96);
        // Κλασική καμπύλη καρδιάς: (x² + y² − 1)³ ≤ x² y³
        heart.Fill(0, 0, 96, 96, (px, py) =>
        {
            float x = (px - 48f) / 38f, y = (py - 44f) / 38f;
            float a = x * x + y * y - 1f;
            return a * a * a - x * x * y * y * y <= 0f;
        }, (a, b) => Hex("FF4D5E"));
        heart.Ellipse(30, 62, 8, 6, Hex("FFC2C8"));
        Save(heart, "UI_Heart", true);
    }

    // ---------------------------------------------------------------------------------------
    // Πίστα 1: φωτεινή μέρα

    public static void CreateDay()
    {
        var sky = new Canvas(8, 512);
        for (int y = 0; y < 512; y++)
            for (int x = 0; x < 8; x++)
                sky.pixels[y * 8 + x] = Gradient(y / 511f, (0.2f, "E4F6FF"), (0.45f, "AEE0FF"), (1f, "4A9FE8"));
        Save(sky, "L1_Sky");

        var sun = new Canvas(256, 256);
        sun.Glow(128, 128, 126, Hex("FFF2A8", 0.9f));
        sun.Ellipse(128, 128, 52, 52, Hex("FFE066"));
        sun.Ellipse(128, 128, 42, 42, Hex("FFF0A0"));
        Save(sun, "Sun");

        // Σύννεφα: κύκλοι πάνω σε ίσια βάση (24 x 6 μονάδες).
        var clouds = new Canvas(2048, 512);
        var random = new System.Random(7);
        foreach (var (cx, cy, s) in new[] { (170f, 190f, 1f), (640f, 330f, 0.7f), (1110f, 150f, 0.85f), (1620f, 290f, 1.15f) })
        {
            foreach (var (dy, color) in new[] { (-12f, "D6EBFA"), (0f, "FFFFFF") })
            {
                clouds.RoundRect(cx - 120 * s, cy + dy, 250 * s, 56 * s, 28 * s, Hex(color));
                clouds.Ellipse(cx - 50 * s, cy + dy + 50 * s, 58 * s, 50 * s, Hex(color));
                clouds.Ellipse(cx + 30 * s, cy + dy + 66 * s, 74 * s, 66 * s, Hex(color));
                clouds.Ellipse(cx + 95 * s, cy + dy + 42 * s, 46 * s, 40 * s, Hex(color));
            }
        }
        Save(clouds, "L1_Clouds");

        // CC0 επίπεδα (tigitalart) σε απαλούς τόνους: όσο πιο μακριά, τόσο πιο ανοιχτό και γαλαζωπό.
        Recolor("background_hills.png", "L1_Far", 700, (0.3f, "BFE6DC"), (0.75f, "9CCFD2"));
        Recolor("middle_part.png", "L1_Mid", 920, (0.2f, "B4DF94"), (0.7f, "8FCB8C"));
        Recolor("foreground.png", "L1_Near", 1080, (0.25f, "86BF78"), (0.75f, "5FA377"));

        CreateDayGround();
    }

    /// <summary>
    /// Κρατά μόνο το σχήμα (alpha) της εικόνας και βάζει νέα χρώματα. Κάτω από τη γραμμή solidFrom
    /// (σε pixel από πάνω) το επίπεδο γεμίζει, ώστε να μη φαίνεται κενό πίσω από το έδαφος.
    /// </summary>
    static void Recolor(string source, string name, int solidFrom, (float, string) low, (float, string) high)
    {
        var texture = new Texture2D(2, 2);
        texture.LoadImage(File.ReadAllBytes(HILLS + source));
        Color32[] src = texture.GetPixels32();

        var canvas = new Canvas(texture.width, texture.height);
        for (int y = 0; y < canvas.h; y++)
        {
            Color color = Gradient(y / (float)canvas.h, low, high);
            bool solid = y < canvas.h - solidFrom;
            for (int x = 0; x < canvas.w; x++)
            {
                color.a = solid ? 1f : src[y * canvas.w + x].a / 255f;
                canvas.pixels[y * canvas.w + x] = color;
            }
        }
        UnityEngine.Object.DestroyImmediate(texture);
        Save(canvas, name);
    }

    // Έδαφος: 8 x 2.8 μονάδες, 128 pixel ανά μονάδα. Η πάνω άκρη είναι στο y = +0.2.
    const int GROUND_W = 1024, GROUND_H = 360;

    static void CreateDayGround()
    {
        var g = new Canvas(GROUND_W, GROUND_H);
        var random = new System.Random(11);
        float top = GROUND_H - 8;

        // Χώμα με διαβάθμιση, στρώσεις και πετραδάκια
        for (int y = 0; y < top - 30; y++)
            for (int x = 0; x < GROUND_W; x++)
            {
                Color c = Gradient(y / top, (0f, "5E3520"), (0.55f, "8E5430"), (1f, "B9763F"));
                c *= 1f + (Mathf.PerlinNoise(x * 0.06f, y * 0.06f) - 0.5f) * 0.12f;
                c.a = 1f;
                g.pixels[y * GROUND_W + x] = c;
            }
        for (int i = 0; i < 2; i++)
        {
            float level = 90f + i * 100f;
            g.Fill(0, level - 14, GROUND_W, level + 14,
                   (x, y) => Mathf.Abs(y - level - 7f * Mathf.Sin(x * Mathf.PI * 2f * (3 + i) / GROUND_W)) < 3.5f,
                   (x, y) => Hex("5A311C", 0.35f));
        }
        for (int i = 0; i < 36; i++)
        {
            float x = Range(random, 0, GROUND_W), y = Range(random, 14, top - 80), r = Range(random, 4, 11);
            g.Ellipse(x, y - 3, r * 1.3f, r, Hex("4E2A18", 0.6f));
            g.Ellipse(x, y, r * 1.3f, r, Hex(i % 3 == 0 ? "C08552" : "9C5F34"));
        }

        // Γρασίδι από πάνω, με «δόντια» προς το χώμα και μικρά φυλλαράκια
        g.Rect(0, top - 46, GROUND_W, 46, Hex("5FBF35"));
        for (int i = 0; i < 32; i++)
            g.Ellipse(i * 32f + Range(random, -6, 6), top - 46, 21, Range(random, 12, 22), Hex("5FBF35"));
        g.Rect(0, top - 18, GROUND_W, 18, Hex("7FD949"));
        g.Rect(0, top - 4, GROUND_W, 4, Hex("A9EC6C"));
        for (int i = 0; i < 60; i++)
        {
            float x = Range(random, 0, GROUND_W), height = Range(random, 6, 8);
            g.Fill(x - 7, top - 1, x + 7, top + height,
                   (px, py) => py >= top - 1 && Mathf.Abs(px - x) < 6f * (1f - (py - top + 1) / (height + 1)),
                   (a, b) => Hex("8BE052"));
        }
        for (int i = 0; i < 9; i++)
        {
            float x = Range(random, 0, GROUND_W), y = Range(random, top - 38, top - 24);
            Color petal = Hex(i % 2 == 0 ? "FFF6D0" : "FFD1E8");
            for (int k = 0; k < 4; k++)
                g.Ellipse(x + Mathf.Cos(k * Mathf.PI / 2f) * 5, y + Mathf.Sin(k * Mathf.PI / 2f) * 5, 4, 4, petal);
            g.Ellipse(x, y, 3, 3, Hex("FFB400"));
        }
        Save(g, "L1_Ground");
    }

    // ---------------------------------------------------------------------------------------
    // Πίστα 2: βράδυ στην πόλη

    public static void CreateNight()
    {
        var sky = new Canvas(8, 512);
        for (int y = 0; y < 512; y++)
            for (int x = 0; x < 8; x++)
                sky.pixels[y * 8 + x] = Gradient(y / 511f, (0.2f, "4A5AA8"), (0.45f, "26357A"), (1f, "080D2B"));
        Save(sky, "L2_Sky");

        var moon = new Canvas(256, 256);
        moon.Glow(128, 128, 126, Hex("AFC4FF", 0.55f));
        moon.Ellipse(128, 128, 50, 50, Hex("F1F4FF"));
        moon.Ellipse(112, 144, 11, 10, Hex("D3DAF5"));
        moon.Ellipse(146, 118, 15, 14, Hex("D3DAF5"));
        moon.Ellipse(120, 104, 7, 7, Hex("D3DAF5"));
        Save(moon, "Moon");

        var stars = new Canvas(2048, 512);
        var random = new System.Random(3);
        for (int i = 0; i < 150; i++)
        {
            float x = Range(random, 0, 2048), y = Range(random, 8, 500), r = Range(random, 1f, 2.6f);
            if (i % 17 == 0) stars.Glow(x, y, 10, Hex("BFD0FF", 0.6f));
            stars.Ellipse(x, y, r, r, Hex("E8EEFF", Range(random, 0.45f, 1f)));
        }
        Save(stars, "L2_Stars");

        // Δύο σειρές κτιρίων. Τα παράθυρα είναι χαμηλόφωτα, ώστε να μη μπερδεύονται με τα εμπόδια.
        Skyline("L2_FarCity", 5, "2B3A78", "35468A", new[] { "7C8FD0", "5E70B8" }, 260, 620, 0.35f);
        Skyline("L2_MidCity", 9, "161F4F", "1E2960", new[] { "B7995E", "6F86C4", "8C7A55" }, 170, 430, 0.3f);
        CreateLamps();
        CreateNightGround();
    }

    // 24 x 8 μονάδες (2048 x 683). Η βάση είναι στο κάτω μέρος της εικόνας.
    static void Skyline(string name, int seed, string wall, string edge, string[] lights,
                        float minHeight, float maxHeight, float lit)
    {
        var city = new Canvas(2048, 683);
        var random = new System.Random(seed);
        float x = 0f;
        while (x < 2048f)
        {
            float width = Mathf.Min(Range(random, 100, 210), 2048f - x);
            if (2048f - x - width < 90f) width = 2048f - x;
            float height = Range(random, minHeight, maxHeight);

            city.Rect(x, 0, width, height, Hex(wall));
            city.Rect(x, height - 8, width, 8, Hex(edge));
            city.Rect(x, 0, 6, height, Hex(edge));
            if (random.NextDouble() < 0.4)
            {
                city.Rect(x + width * 0.25f, height, width * 0.5f, 26, Hex(wall));
                city.Rect(x + width * 0.5f - 2, height + 26, 4, 34, Hex(wall));
            }

            for (float wy = 24; wy < height - 36; wy += 34)
                for (float wx = x + 18; wx < x + width - 22; wx += 30)
                {
                    bool on = random.NextDouble() < lit;
                    string color = on ? lights[random.Next(lights.Length)] : edge;
                    city.Rect(wx, wy, 13, 18, Hex(color));
                }
            x += width;
        }
        Save(city, name);
    }

    // Φανάρια του δρόμου: 16 x 5 μονάδες, ένα κάθε 8.
    static void CreateLamps()
    {
        var lamps = new Canvas(1280, 400);
        foreach (float x in new[] { 250f, 890f })
        {
            lamps.Glow(x + 62, 318, 80, Hex("FFD98A", 0.5f));
            lamps.Rect(x - 5, 0, 10, 340, Hex("0B1033"));
            lamps.Rect(x - 12, 0, 24, 26, Hex("0B1033"));
            lamps.RoundRect(x - 5, 332, 76, 10, 5, Hex("0B1033"));
            lamps.RoundRect(x + 46, 320, 34, 18, 8, Hex("0B1033"));
            lamps.Ellipse(x + 63, 319, 13, 6, Hex("FFE8B0"));
        }
        Save(lamps, "L2_Lamps");
    }

    static void CreateNightGround()
    {
        var g = new Canvas(GROUND_W, GROUND_H);
        var random = new System.Random(23);
        float top = GROUND_H - 2;

        // Άσφαλτος με κόκκους και διακεκομμένη γραμμή
        for (int y = 0; y < top - 74; y++)
            for (int x = 0; x < GROUND_W; x++)
            {
                Color c = Gradient(y / top, (0f, "12162E"), (0.8f, "2A3052"));
                c *= 1f + (Mathf.PerlinNoise(x * 0.11f, y * 0.11f) - 0.5f) * 0.18f;
                c.a = 1f;
                g.pixels[y * GROUND_W + x] = c;
            }
        for (int i = 0; i < 320; i++)
        {
            float r = Range(random, 1.5f, 3.5f);
            g.Ellipse(Range(random, 0, GROUND_W), Range(random, 4, top - 82), r, r,
                      Hex(i % 2 == 0 ? "4A5278" : "0C0F22", 0.8f));
        }
        for (int i = 0; i < 4; i++)
            g.RoundRect(i * 256f + 40, 134, 130, 14, 6, Hex("D9B45A"));

        // Πεζοδρόμιο και κράσπεδο με αρμούς
        g.Rect(0, top - 74, GROUND_W, 42, Hex("56618C"));
        g.Rect(0, top - 32, GROUND_W, 32, Hex("8793BC"));
        g.Rect(0, top - 5, GROUND_W, 5, Hex("B9C3E4"));
        g.Rect(0, top - 80, GROUND_W, 6, Hex("0C0F22"));
        for (int i = 0; i < 8; i++)
        {
            g.Rect(i * 128f, top - 74, 5, 42, Hex("343D66"));
            g.Rect(i * 128f + 64, top - 30, 4, 25, Hex("6A769F"));
        }
        Save(g, "L2_Ground");
    }
}
