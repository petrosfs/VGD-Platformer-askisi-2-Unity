using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Φτιάχνει με κώδικα τις εικόνες του παιχνιδιού (ουρανό, σύννεφα, πόλη, έδαφος, σκιές, εικονίδια)
/// και ξαναχρωματίζει τα CC0 επίπεδα των λόφων για την πίστα 1. Οι εικόνες αποθηκεύονται στο Assets/Game/Textures.
/// Όλα τα σχέδια που κινούνται τυλίγονται οριζόντια, ώστε η επανάληψη να μη φαίνεται.
/// </summary>
public static class Askisi2Art
{
    public const string FOLDER = "Assets/Game/Textures/";
    const string HILLS = "Assets/ThirdParty/Backgrounds/Level1_Hills/";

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

        CreateDial();
    }

    // Καντράν του κοντέρ: ημικύκλιο από πράσινο σε κόκκινο με μία γραμμή ανά 20 km/h (ως το dialMax = 120 του Speedometer), και χωριστά η βελόνα.
    static void CreateDial()
    {
        const float CX = 200f, CY = 16f, OUTER = 190f, INNER = 158f;
        var dial = new Canvas(400, 208);
        dial.Fill(0, CY, 400, 208, (px, py) =>
        {
            float r = Mathf.Sqrt(Sq(px - CX) + Sq(py - CY));
            return r <= OUTER && r >= INNER && py >= CY;
        }, (x, y) => Gradient(1f - Mathf.Atan2(y - CY, x - CX) / Mathf.PI, (0f, "3ECF5A"), (0.5f, "FFC928"), (1f, "FF4D3D")));

        for (int i = 0; i <= 6; i++)
        {
            float angle = Mathf.PI * i / 6f, cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            dial.Fill(0, 0, 400, 208, (px, py) =>
            {
                float along = (px - CX) * cos + (py - CY) * sin, across = (py - CY) * cos - (px - CX) * sin;
                return along >= 122f && along <= 146f && Mathf.Abs(across) <= 4f;
            }, (x, y) => Color.white);
        }
        Save(dial, "UI_Dial", true);

        // Η βελόνα δείχνει προς τα πάνω και στρίβει γύρω από το κέντρο του κύκλου της, στο (20, 20).
        var needle = new Canvas(40, 160);
        needle.Fill(0, 20, 40, 160, (px, py) => Mathf.Abs(px - 20f) <= Mathf.Lerp(11f, 3f, (py - 20f) / 138f), (x, y) => Color.white);
        needle.Ellipse(20, 20, 18, 18, Color.white);
        needle.Ellipse(20, 20, 8, 8, Hex("34468C"));
        Save(needle, "UI_Needle", true);
    }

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

        CreateGrassGround("L1", new GrassColors
        {
            soilLow = "5E3520", soilMid = "8E5430", soilHigh = "B9763F", soilLine = "5A311C",
            stone = "9C5F34", stoneLight = "C08552", stoneDark = "4E2A18",
            grass = "5FBF35", grassLight = "7FD949", grassEdge = "A9EC6C", blade = "8BE052",
            petals = new[] { "FFF6D0", "FFD1E8" }, petalCount = 9,
            topFar = "58AD35", topNear = "8FDC55", topBlades = new[] { "4B9F2D", "6CC540", "A5E86C" },
            tuftSoil = "7A4A28", tuft = new[] { "3F9A2A", "56B936", "79D14B", "4AA830" },
        });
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

    // Έδαφος: 8 μονάδες πλάτος, 128 pixel ανά μονάδα. Κάθε έδαφος έχει τέσσερις εικόνες:
    // Ground (πρόσοψη), GroundTop (η πάνω επιφάνεια σαν λωρίδα) και TuftSmall/TuftLarge (βάση των εμποδίων).
    const int GROUND_W = 1024, GROUND_H = 360, TOP_H = 96;

    class GrassColors
    {
        public string soilLow, soilMid, soilHigh, soilLine;
        public string stone, stoneLight, stoneDark;
        public string grass, grassLight, grassEdge, blade;
        public string[] petals;
        public int petalCount;
        public string topFar, topNear;
        public string[] topBlades;
        public string tuftSoil;
        public string[] tuft;
    }

    static void CreateGrassGround(string prefix, GrassColors c)
    {
        GrassFront(prefix + "_Ground", c);
        GrassTop(prefix + "_GroundTop", c);
        GrassTuft(prefix + "_TuftSmall", 1.1f, 11, c);
        GrassTuft(prefix + "_TuftLarge", 1.8f, 25, c);
    }

    static void GrassFront(string name, GrassColors colors)
    {
        var g = new Canvas(GROUND_W, GROUND_H);
        var random = new System.Random(11);
        float top = GROUND_H - 8;

        // Χώμα με διαβάθμιση, στρώσεις και πετραδάκια
        for (int y = 0; y < top - 30; y++)
            for (int x = 0; x < GROUND_W; x++)
            {
                Color c = Gradient(y / top, (0f, colors.soilLow), (0.55f, colors.soilMid), (1f, colors.soilHigh));
                c *= 1f + (Noise(x, y, 0.06f) - 0.5f) * 0.12f;
                c.a = 1f;
                g.pixels[y * GROUND_W + x] = c;
            }
        for (int i = 0; i < 2; i++)
        {
            float level = 90f + i * 100f;
            g.Fill(0, level - 14, GROUND_W, level + 14,
                   (x, y) => Mathf.Abs(y - level - 7f * Mathf.Sin(x * Mathf.PI * 2f * (3 + i) / GROUND_W)) < 3.5f,
                   (x, y) => Hex(colors.soilLine, 0.35f));
        }
        for (int i = 0; i < 36; i++)
        {
            float x = Range(random, 0, GROUND_W), y = Range(random, 14, top - 80), r = Range(random, 4, 11);
            g.Ellipse(x, y - 3, r * 1.3f, r, Hex(colors.stoneDark, 0.6f));
            g.Ellipse(x, y, r * 1.3f, r, Hex(i % 3 == 0 ? colors.stoneLight : colors.stone));
        }

        // Γρασίδι από πάνω, με «δόντια» προς το χώμα και μικρά φυλλαράκια
        g.Rect(0, top - 46, GROUND_W, 46, Hex(colors.grass));
        for (int i = 0; i < 32; i++)
            g.Ellipse(i * 32f + Range(random, -6, 6), top - 46, 21, Range(random, 12, 22), Hex(colors.grass));
        g.Rect(0, top - 18, GROUND_W, 18, Hex(colors.grassLight));
        g.Rect(0, top - 4, GROUND_W, 4, Hex(colors.grassEdge));
        for (int i = 0; i < 60; i++)
        {
            float x = Range(random, 0, GROUND_W);
            Blade(g, x, top - 1, Range(random, 6, 8), 6f, 0f, Hex(colors.blade));
        }
        for (int i = 0; i < colors.petalCount; i++)
        {
            float x = Range(random, 0, GROUND_W), y = Range(random, top - 38, top - 24);
            Flower(g, x, y, 5f, Hex(colors.petals[i % colors.petals.Length]));
        }
        Save(g, name);
    }

    // Φυλλαράκι: φαρδύ στη βάση, μύτη στην κορυφή, γερμένο κατά lean pixels.
    static void Blade(Canvas canvas, float x, float bottom, float height, float halfWidth, float lean, Color color)
    {
        float reach = halfWidth + Mathf.Abs(lean);
        canvas.Fill(x - reach, bottom, x + reach, bottom + height, (px, py) =>
        {
            float t = (py - bottom) / height;
            return t >= 0f && t <= 1f && Mathf.Abs(px - x - lean * t * t) < halfWidth * (1f - t);
        }, (a, b) => color);
    }

    static void Flower(Canvas canvas, float x, float y, float size, Color petal)
    {
        for (int k = 0; k < 4; k++)
            canvas.Ellipse(x + Mathf.Cos(k * Mathf.PI / 2f) * size, y + Mathf.Sin(k * Mathf.PI / 2f) * size, size * 0.8f, size * 0.8f, petal);
        canvas.Ellipse(x, y, size * 0.6f, size * 0.6f, Hex("FFB400"));
    }

    /// <summary>
    /// Η πάνω επιφάνεια του εδάφους: πιο σκούρα μακριά, πιο φωτεινή κοντά, με φυλλαράκια που μεγαλώνουν
    /// όσο πλησιάζουν. Έτσι μια επίπεδη εικόνα δίνει την αίσθηση βάθους.
    /// </summary>
    static void GrassTop(string name, GrassColors c)
    {
        var g = new Canvas(GROUND_W, TOP_H);
        var random = new System.Random(77);
        float back = TOP_H - 8;

        for (int y = 0; y < back; y++)
            for (int x = 0; x < GROUND_W; x++)
                g.pixels[y * GROUND_W + x] = Gradient(y / back, (0f, c.topNear), (1f, c.topFar));

        for (int i = 0; i < 420; i++)
        {
            float y = Range(random, 0f, back - 1f), near = 1.4f - 0.9f * y / back;
            float x = Range(random, 0, GROUND_W);
            Blade(g, x, y, 9f * near, 1.8f * near, Range(random, -4f, 4f), Hex(c.topBlades[i % 3]));
            if (i % 22 == 0 && c.petalCount > 0) Flower(g, x, y, 2.4f * near, Hex(c.petals[i % c.petals.Length]));
        }
        Save(g, name);
    }

    /// <summary>
    /// Χώμα και γρασίδι που μπαίνουν μπροστά στη βάση ενός εμποδίου. Στις άκρες τα φύλλα είναι πιο
    /// ψηλά, γιατί στη μέση το εμπόδιο τα έχει πατήσει. Πλάτος width μονάδες, 220 pixel ανά μονάδα.
    /// </summary>
    static void GrassTuft(string name, float width, int seed, GrassColors c)
    {
        var g = new Canvas(Mathf.RoundToInt(width * 220f), 90);
        var random = new System.Random(seed);
        g.Ellipse(g.w / 2f, 12f, g.w * 0.44f, 9f, Hex(c.tuftSoil));

        int count = Mathf.RoundToInt(width * 34f);
        for (int i = 0; i < count; i++)
        {
            float u = Range(random, 0f, 1f), edge = Mathf.Abs(u - 0.5f) * 2f;
            float height = Range(random, 16f, 38f) * (0.55f + edge * 0.9f);
            Blade(g, g.w * (0.08f + 0.84f * u), 6f + Range(random, 0f, 6f), height, 4.5f, Range(random, -10f, 10f),
                  Hex(c.tuft[i % c.tuft.Length]));
        }
        Save(g, name);
    }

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
        CreateStoneGround("L2", new StoneColors
        {
            roadLow = "12162E", roadHigh = "2A3052", grainLight = "4A5278", grainDark = "0C0F22", line = "D9B45A",
            curb = "56618C", curbLight = "8793BC", curbEdge = "B9C3E4", curbJoint = "343D66", lightJoint = "6A769F",
            topFar = "6572A3", topNear = "98A4D0", topJoint = "525E8C",
            pebbles = new[] { "5D6791", "7F8BB8", "A3AED6" },
        });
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

    class StoneColors
    {
        public string roadLow, roadHigh, grainLight, grainDark, line;
        public string curb, curbLight, curbEdge, curbJoint, lightJoint;
        public string topFar, topNear, topJoint;
        public string[] pebbles;
    }

    static void CreateStoneGround(string prefix, StoneColors c)
    {
        StoneFront(prefix + "_Ground", c);
        StoneTop(prefix + "_GroundTop", c);
        PebbleTuft(prefix + "_TuftSmall", 1.1f, 11, c);
        PebbleTuft(prefix + "_TuftLarge", 1.8f, 25, c);
    }

    static void StoneFront(string name, StoneColors colors)
    {
        var g = new Canvas(GROUND_W, GROUND_H);
        var random = new System.Random(23);
        float top = GROUND_H - 8;

        // Άσφαλτος με κόκκους και διακεκομμένη γραμμή
        for (int y = 0; y < top - 74; y++)
            for (int x = 0; x < GROUND_W; x++)
            {
                Color c = Gradient(y / top, (0f, colors.roadLow), (0.8f, colors.roadHigh));
                c *= 1f + (Noise(x, y, 0.11f) - 0.5f) * 0.18f;
                c.a = 1f;
                g.pixels[y * GROUND_W + x] = c;
            }
        for (int i = 0; i < 320; i++)
        {
            float r = Range(random, 1.5f, 3.5f);
            g.Ellipse(Range(random, 0, GROUND_W), Range(random, 4, top - 82), r, r,
                      Hex(i % 2 == 0 ? colors.grainLight : colors.grainDark, 0.8f));
        }
        for (int i = 0; i < 4; i++)
            g.RoundRect(i * 256f + 40, 134, 130, 14, 6, Hex(colors.line));

        // Κράσπεδο με αρμούς
        g.Rect(0, top - 74, GROUND_W, 42, Hex(colors.curb));
        g.Rect(0, top - 32, GROUND_W, 32, Hex(colors.curbLight));
        g.Rect(0, top - 5, GROUND_W, 5, Hex(colors.curbEdge));
        g.Rect(0, top - 80, GROUND_W, 6, Hex(colors.grainDark));
        for (int i = 0; i < 8; i++)
        {
            g.Rect(i * 128f, top - 74, 5, 42, Hex(colors.curbJoint));
            g.Rect(i * 128f + 64, top - 30, 4, 25, Hex(colors.lightJoint));
        }
        Save(g, name);
    }

    /// <summary>Πλάκες πεζοδρομίου: οι λοξοί αρμοί δείχνουν το βάθος και συναντούν τους αρμούς του κράσπεδου.</summary>
    static void StoneTop(string name, StoneColors c)
    {
        const float lean = 38f;
        var g = new Canvas(GROUND_W, TOP_H);
        var random = new System.Random(77);
        float back = TOP_H - 8;

        for (int y = 0; y < back; y++)
            for (int x = 0; x < GROUND_W; x++)
                g.pixels[y * GROUND_W + x] = Gradient(y / back, (0f, c.topNear), (1f, c.topFar));

        for (int i = 0; i < 130; i++)
            g.Rect(Range(random, 0, GROUND_W), Range(random, 0, back - 3), Range(random, 3, 10), 2,
                   i % 2 == 0 ? new Color(1f, 1f, 1f, 0.1f) : new Color(0f, 0f, 0f, 0.12f));

        g.Rect(0, back * 0.58f, GROUND_W, 2.5f, Hex(c.topJoint));
        for (int i = 0; i < 8; i++)
        {
            float x = i * 128f + 66f;
            g.Fill(x - 3, 0, x + lean + 3, back, (px, py) => Mathf.Abs(px - x - lean * py / back) < 1.4f, (a, b) => Hex(c.topJoint));
        }
        Save(g, name);
    }

    // Χαλίκια γύρω από τη βάση των εμποδίων της πόλης, μεγαλύτερα προς τις άκρες.
    static void PebbleTuft(string name, float width, int seed, StoneColors c)
    {
        var g = new Canvas(Mathf.RoundToInt(width * 220f), 90);
        var random = new System.Random(seed);
        int count = Mathf.RoundToInt(width * 13f);
        for (int i = 0; i < count; i++)
        {
            float u = Range(random, 0f, 1f), r = 3f + Range(random, 0f, 8f) * (0.4f + Mathf.Abs(u - 0.5f) * 1.6f);
            float x = g.w * (0.07f + 0.86f * u), y = 8f + Range(random, 0f, 7f);
            g.Fill(x - r, y, x + r, y + r, (px, py) => py >= y && py <= y + r && Mathf.Abs(px - x) < r * (1f - 0.5f * (py - y) / r),
                   (a, b) => Hex(c.pebbles[i % 3]));
        }
        Save(g, name);
    }

    // Θόρυβος Perlin που ενώνει στις δύο άκρες της εικόνας, ώστε να μη φαίνεται ραφή στην επανάληψη.
    static float Noise(float x, float y, float scale)
    {
        float t = x / GROUND_W;
        return Mathf.Lerp(Mathf.PerlinNoise(x * scale, y * scale), Mathf.PerlinNoise((x - GROUND_W) * scale, y * scale), t * t * t);
    }

    // Πίστες 3 και 4: τα φόντα είναι έτοιμες εικόνες (Assets/ThirdParty/Backgrounds), εδώ φτιάχνεται
    // μόνο το έδαφος, σε χρώματα που ταιριάζουν μαζί τους.

    public static void CreateDusk()
    {
        CreateGrassGround("L3", new GrassColors
        {
            soilLow = "2E1D17", soilMid = "4C3027", soilHigh = "6E4837", soilLine = "24140F",
            stone = "7A5342", stoneLight = "9A6E57", stoneDark = "24140F",
            grass = "717B36", grassLight = "919C48", grassEdge = "BBC36A", blade = "A0AA54",
            petals = new[] { "EEDDB0", "DDB0B8" }, petalCount = 6,
            topFar = "566030", topNear = "919C48", topBlades = new[] { "4C562A", "7E8A3E", "B4BC64" },
            tuftSoil = "4A2F22", tuft = new[] { "5C672E", "7F8B3D", "A6AF56", "6B7636" },
        });
    }

    public static void CreateOldTown()
    {
        CreateStoneGround("L4", new StoneColors
        {
            roadLow = "1B1E1E", roadHigh = "3A3F3E", grainLight = "595F5C", grainDark = "141716", line = "C9B27A",
            curb = "77756C", curbLight = "A5A399", curbEdge = "CFCCC0", curbJoint = "4B4A43", lightJoint = "86847A",
            topFar = "7A7970", topNear = "ACA99D", topJoint = "5E5D55",
            pebbles = new[] { "66655D", "8F8D82", "BBB8AB" },
        });
    }
}
