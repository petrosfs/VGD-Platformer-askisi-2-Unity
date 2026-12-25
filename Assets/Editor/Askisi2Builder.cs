using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Editor script που φτιάχνει τα prefabs, τους Animator Controllers και τις σκηνές του παιχνιδιού.
/// Εκτελείται από το μενού Askisi2 → Build All Levels.
///
/// Γιατί με script: όλες οι πίστες έχουν ακριβώς την ίδια λειτουργικότητα και αλλάζει μόνο το
/// εικαστικό (bonus 2). Με ένα script η λογική είναι κοινή και αλλάζει μόνο το «θέμα» (Theme).
/// Όλα τα μοντέλα, οι ήχοι και τα backgrounds είναι δωρεάν (CC0) από τον φάκελο Assets/ThirdParty
/// (βλ. CREDITS.md). Δεν χρησιμοποιείται τίποτα από το έτοιμο παράδειγμα του εργαστηρίου.
/// </summary>
public static class Askisi2Builder
{
    // Διαδρομές
    const string QT = "Assets/ThirdParty/Quaternius/";
    const string TEX = Askisi2Art.FOLDER;
    const string HILLS_IMAGES = "Assets/ThirdParty/Backgrounds/Level1_Hills/";
    const string BRICKS_IMAGE = "Assets/ThirdParty/Backgrounds/Level2_City/Background city Seamless.png";
    const string SFX = "Assets/ThirdParty/Audio/SFX/";
    const string MUSIC = "Assets/ThirdParty/Audio/Music/";
    const string OUT = "Assets/Game/";
    const string PREFABS = OUT + "Prefabs/";
    const string MATERIALS = OUT + "Materials/";
    const string ANIMATION = OUT + "Animation/";
    const string SCENES = "Assets/Scenes/";
    const string TMP_SETTINGS = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
    const string TMP_ESSENTIALS = "Packages/com.unity.textmeshpro/Package Resources/TMP Essential Resources.unitypackage";
    const string TMP_FALLBACK_FONT = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset";

    const string CHARACTER = QT + "Character/Character.fbx";
    const string COIN = QT + "Powerups and Pickups/Coin.fbx";
    const string FLAG = QT + "Level and Mechanics/Goal_Flag.fbx";

    // Διαστάσεις (μονάδες Unity)
    const float PLAYER_X = -5f;
    const float PLAYER_HEIGHT = 1.6f;
    const float BODY_WIDTH = 0.1f;               // πόσο πιο μπροστά από την κάψουλα φτάνει το σώμα του παίκτη
    const float ENEMY_HEIGHT = 1.1f;
    const float FLYER_HEIGHT = 1.3f;
    const float FINISH_HEIGHT = 6f;              // πιο ψηλά από τις πλατφόρμες, κάτω από το πλαίσιο μηνυμάτων
    const float OBSTACLE_SINK = 0.07f;           // πόσο βυθίζεται ένα εμπόδιο στο έδαφος
    const float COIN_HEIGHT = 0.7f;
    const float CAMERA_SIZE = 5.5f;              // ορθογραφική κάμερα: μισό ύψος της εικόνας
    static readonly Vector3 CAMERA_POS = new Vector3(0f, 3f, -10f);
    const float VIEW_HALF_WIDTH = 9.8f;          // μισό πλάτος για 16:9 (5.5 * 16 / 9)
    const float WIDE_HALF_WIDTH = CAMERA_SIZE * 5f;   // φόντο και έδαφος καλύπτουν παράθυρα έως 5:1

    // Το έδαφος στην εικόνα: η πάνω επιφάνεια φαίνεται σαν λωρίδα από το GROUND_BACK ως το GROUND_FRONT
    // και όλα πατάνε στο y = 0, δηλαδή μέσα στη λωρίδα. Από το GROUND_FRONT και κάτω είναι η πρόσοψη.
    const float GROUND_BACK = 0.42f;
    const float GROUND_FRONT = -0.2f;
    const float GROUND_TILE = 8f;                // πλάτος ενός αντιγράφου της υφής

    // Οι μοντέλα του Quaternius κοιτάζουν προς +Z. Ο παίκτης στρίβει προς τα δεξιά (+X),
    // οι εχθροί προς τα αριστερά (-X), δηλαδή προς τον παίκτη.
    const float PLAYER_YAW = 90f;
    const float ENEMY_YAW = -90f;

    // Άλμα, ίδιο σε όλες τις πίστες. Ύψος = JUMP_FORCE² / (2 * 9,81 * GRAVITY) και διάρκεια
    // = 2 * JUMP_FORCE / (9,81 * GRAVITY), δηλαδή περίπου 3,3 μονάδες και 0,87 δευτερόλεπτα.
    const float GRAVITY = 3.5f;
    const float JUMP_FORCE = 15f;
    const float JUMP_CLIP_SPEED = 1.4f;          // ώστε οι κινήσεις Jump και Land να ταιριάζουν στη διάρκεια

    static readonly string[] LOOPING_CLIPS = { "Run", "Idle", "Walk", "Jump_Idle", "Flying", "Dance" };

    class EnemyType
    {
        public string model;
        public string idleClip;   // η κίνηση που παίζει συνέχεια (περπάτημα ή πέταγμα)
    }

    // Ένα επίπεδο του φόντου. Με speed = 0 μένει ακίνητο· τα υπόλοιπα κυλούν με διαφορετική
    // ταχύτητα (parallax): όσο πιο μακριά, τόσο πιο αργά.
    class Layer
    {
        public string image;      // όνομα στο Assets/Game/Textures ή ολόκληρη διαδρομή
        public float bottom, height, speed;

        public Layer(string image, float bottom, float height, float speed)
        {
            this.image = image;
            this.bottom = bottom;
            this.height = height;
            this.speed = speed;
        }
    }

    // Το «θέμα» κάθε πίστας: ό,τι αλλάζει από πίστα σε πίστα (bonus 2).
    class Theme
    {
        public string sceneName;
        public string title;
        public string nextScene;
        public bool isLast;
        public Color sky;
        public Layer[] layers;          // από το πιο μακρινό στο πιο κοντινό
        public string skyBody;          // ήλιος ή φεγγάρι (null = κανένα)
        public string ground;           // αρχή του ονόματος των εικόνων του εδάφους, π.χ. "L1"
        public Color sun, fill, rim;
        public float rimIntensity;
        public Color ambientSky, ambientSide, ambientBelow;
        public Color dust;
        public Color hud;               // φόντο των πλαισίων του UI
        public Dictionary<string, string> palette;   // "Μοντέλο/υλικό" → χρώμα
        public string platformBlock;
        public string[][] obstacles;    // τα τρία σετ εμποδίων (Askisi2Obstacles)
        public float obstacleBrightness; // φωτεινότητα των εμποδίων, πιο ψηλή σε σκούρο φόντο
        public string leaves = "3E9B2F";  // χρώμα για τη φυλλωσιά δίπλα στα βράχια
        public EnemyType[] enemies;
        public string music;
        public float baseSpeed;
        public float speedUpFactor = 1f;    // πολλαπλασιαστής για το πόσο ανεβαίνει η ταχύτητα με κάθε εμπόδιο
        public float duration;
    }

    // Χρώματα για ό,τι είναι ίδιο και στις δύο πίστες.
    static readonly Dictionary<string, string> COMMON_PALETTE = new Dictionary<string, string>
    {
        { "Coin/Gold", "FFC928" }, { "Coin/Gold_Dark", "E89A00" },
        { "Goal_Flag/Flag", "E53935" }, { "Goal_Flag/Metal", "D5DAE6" },
    };

    static readonly Dictionary<string, string> HILLS_PALETTE = new Dictionary<string, string>
    {
        { "Cube_Grass_Single/Green_Light", "6FCB3A" }, { "Cube_Grass_Single/Dirt_3", "D08A52" },
        { "Cube_Grass_Single/Dirt_1", "A9673A" }, { "Cube_Grass_Single/Dirt_2", "7C4A2A" },
        { "Enemy/Main", "9B4FD6" }, { "Enemy/Main_Dark", "5E2A8E" },
        { "Enemy/Horns", "FFD36B" }, { "Enemy/Teeth", "FFFFFF" },
        { "Crab/Main", "E8413C" }, { "Crab/Main_Dark", "A82622" },
        { "Bee/Main", "FFC423" }, { "Bee/Wings", "9BE8F0" },
    };

    // Το γρασίδι και το χώμα της πλατφόρμας στους τόνους του σούρουπου.
    static readonly Dictionary<string, string> DUSK_PALETTE = new Dictionary<string, string>(HILLS_PALETTE)
    {
        ["Cube_Grass_Single/Green_Light"] = "9AA64A", ["Cube_Grass_Single/Dirt_3"] = "C98656",
        ["Cube_Grass_Single/Dirt_1"] = "9C5B3A", ["Cube_Grass_Single/Dirt_2"] = "70402B",
        ["Enemy/Main"] = "B06AE0",
    };

    static readonly Dictionary<string, string> CITY_PALETTE = new Dictionary<string, string>
    {
        { "Cube_Bricks/Red", "93A8DE" }, { "Cube_Bricks/Red_Dark", "55679E" },
        { "Skull/Main", "E4D8B8" }, { "Skull/Main_Light", "FFF4D8" },
        { "Enemy/Main", "C76BFF" }, { "Enemy/Main_Dark", "7A3CB0" },
        { "Enemy/Horns", "FFD36B" }, { "Enemy/Teeth", "FFFFFF" },
        { "Bee/Main", "FFC423" }, { "Bee/Wings", "9BE8F0" },
        { "Character/Main", "1FA8FF" },
    };

    static readonly Dictionary<string, string> BRICKS_PALETTE = new Dictionary<string, string>(CITY_PALETTE)
    {
        ["Cube_Bricks/Red"] = "C4634A", ["Cube_Bricks/Red_Dark"] = "7E3527",
    };

    static readonly EnemyType[] HILLS_ENEMIES =
    {
        new EnemyType { model = QT + "Enemies/Enemy.fbx", idleClip = "Walk" },
        new EnemyType { model = QT + "Enemies/Crab.fbx", idleClip = "Walk" },
    };

    static readonly EnemyType[] CITY_ENEMIES =
    {
        new EnemyType { model = QT + "Enemies/Skull.fbx", idleClip = "Walk" },
        new EnemyType { model = QT + "Enemies/Enemy.fbx", idleClip = "Walk" },
    };

    // Ο ιπτάμενος εχθρός, ίδιος σε όλες τις πίστες.
    static readonly EnemyType FLYER = new EnemyType { model = QT + "Enemies/Bee.fbx", idleClip = "Flying" };

    static readonly Theme[] THEMES =
    {
        new Theme
        {
            sceneName = "Level1", title = "Level 1: Λόφοι", nextScene = "Level2", isLast = false,
            sky = new Color(0.29f, 0.62f, 0.91f),
            layers = new[]
            {
                new Layer("L1_Sky", -2.6f, 11.2f, 0f),
                new Layer("L1_Clouds", 3.0f, 6f, 0.3f),
                new Layer("L1_Far", -3.4f, 12f, 0.8f),
                new Layer("L1_Mid", -3.3f, 12f, 1.5f),
                new Layer("L1_Near", -2.57f, 10f, 2.6f),
            },
            skyBody = "Sun", ground = "L1",
            sun = new Color(1f, 0.95f, 0.85f), fill = new Color(0.6f, 0.75f, 1f),
            rim = new Color(1f, 0.98f, 0.9f), rimIntensity = 0.5f,
            ambientSky = new Color(0.62f, 0.68f, 0.75f), ambientSide = new Color(0.55f, 0.55f, 0.55f),
            ambientBelow = new Color(0.38f, 0.3f, 0.24f),
            dust = new Color(0.75f, 0.55f, 0.35f, 0.8f),
            hud = new Color(0.06f, 0.08f, 0.2f, 0.68f),
            palette = HILLS_PALETTE,
            platformBlock = QT + "Cubes/Cube_Grass_Single.fbx",
            obstacles = Askisi2Obstacles.HILLS, obstacleBrightness = 0.82f,
            enemies = HILLS_ENEMIES,
            music = MUSIC + "Level1_flowerbed_fields.ogg",
            baseSpeed = 8f, duration = 50f,
        },
        new Theme
        {
            sceneName = "Level2", title = "Level 2: Πόλη", nextScene = "Level3", isLast = false,
            sky = new Color(0.03f, 0.05f, 0.17f),
            layers = new[]
            {
                new Layer("L2_Sky", -2.6f, 11.2f, 0f),
                new Layer("L2_Stars", 2.6f, 6f, 0.15f),
                new Layer("L2_FarCity", -0.5f, 8f, 0.7f),
                new Layer("L2_MidCity", -0.8f, 8f, 1.5f),
                new Layer("L2_Lamps", -0.1f, 5f, 3f),
            },
            skyBody = "Moon", ground = "L2",
            sun = new Color(0.95f, 0.94f, 1f), fill = new Color(0.5f, 0.6f, 1f),
            rim = new Color(0.55f, 0.8f, 1f), rimIntensity = 0.9f,
            ambientSky = new Color(0.55f, 0.6f, 0.8f), ambientSide = new Color(0.55f, 0.53f, 0.62f),
            ambientBelow = new Color(0.32f, 0.27f, 0.38f),
            dust = new Color(0.6f, 0.65f, 0.8f, 0.7f),
            hud = new Color(0.33f, 0.4f, 0.72f, 0.62f),
            palette = CITY_PALETTE,
            platformBlock = QT + "Cubes/Cube_Bricks.fbx",
            obstacles = Askisi2Obstacles.CITY, obstacleBrightness = 0.86f,
            enemies = CITY_ENEMIES,
            music = MUSIC + "Level2_overworld_theme.ogg",
            baseSpeed = 9f, speedUpFactor = 1.5f, duration = 60f,
        },
        // Τα επίπεδα των λόφων με τα αρχικά τους χρώματα (σούρουπο). Έχουν όλα ίδιο μέγεθος και θέση,
        // ώστε στην αρχή να σχηματίζουν ακριβώς την αρχική εικόνα.
        new Theme
        {
            sceneName = "Level3", title = "Level 3: Σούρουπο", nextScene = "Level4", isLast = false,
            sky = new Color(0.93f, 0.85f, 0.78f),
            layers = new[]
            {
                new Layer(HILLS_IMAGES + "sky.png", -2.5f, 12f, 0f),
                new Layer(HILLS_IMAGES + "clouds.png", -2.5f, 12f, 0.3f),
                new Layer(HILLS_IMAGES + "background_hills.png", -2.5f, 12f, 0.8f),
                new Layer(HILLS_IMAGES + "middle_part.png", -2.5f, 12f, 1.5f),
                new Layer(HILLS_IMAGES + "foreground.png", -2.5f, 12f, 2.6f),
            },
            ground = "L3",
            sun = new Color(1f, 0.9f, 0.76f), fill = new Color(0.9f, 0.75f, 0.8f),
            rim = new Color(1f, 0.82f, 0.6f), rimIntensity = 0.9f,
            ambientSky = new Color(0.72f, 0.67f, 0.66f), ambientSide = new Color(0.6f, 0.56f, 0.55f),
            ambientBelow = new Color(0.42f, 0.34f, 0.3f),
            dust = new Color(0.72f, 0.56f, 0.42f, 0.8f),
            hud = new Color(0.2f, 0.12f, 0.13f, 0.74f),
            palette = DUSK_PALETTE,
            platformBlock = QT + "Cubes/Cube_Grass_Single.fbx",
            obstacles = Askisi2Obstacles.HILLS, obstacleBrightness = 0.9f, leaves = "77853A",
            enemies = HILLS_ENEMIES,
            music = MUSIC + "Level1_flowerbed_fields.ogg",
            baseSpeed = 9.5f, speedUpFactor = 1.5f, duration = 65f,
        },
        new Theme
        {
            sceneName = "Level4", title = "Level 4: Παλιά γειτονιά", nextScene = "Level1", isLast = true,
            sky = new Color(0.25f, 0.27f, 0.32f),
            layers = new[] { new Layer(BRICKS_IMAGE, -2.5f, 14.16f, 2.5f) },
            ground = "L4",
            sun = new Color(1f, 0.96f, 0.9f), fill = new Color(0.75f, 0.82f, 0.95f),
            rim = new Color(0.95f, 0.97f, 1f), rimIntensity = 0.9f,
            ambientSky = new Color(0.68f, 0.69f, 0.72f), ambientSide = new Color(0.6f, 0.6f, 0.6f),
            ambientBelow = new Color(0.4f, 0.37f, 0.34f),
            dust = new Color(0.7f, 0.69f, 0.64f, 0.7f),
            hud = new Color(0.1f, 0.11f, 0.14f, 0.76f),
            palette = BRICKS_PALETTE,
            platformBlock = QT + "Cubes/Cube_Bricks.fbx",
            obstacles = Askisi2Obstacles.CITY, obstacleBrightness = 0.88f,
            enemies = CITY_ENEMIES,
            music = MUSIC + "Level2_overworld_theme.ogg",
            baseSpeed = 10f, speedUpFactor = 1.6f, duration = 70f,
        },
    };

    // Μενού

    [MenuItem("Askisi2/Build All Levels")]
    public static void BuildAll()
    {
        // Το TextMeshPro χρειάζεται τα «TMP Essential Resources» (γραμματοσειρά, ρυθμίσεις).
        // Αν λείπουν, τα εισάγουμε και ξανατρέχουμε το build όταν τελειώσει η εισαγωγή.
        if (!File.Exists(TMP_SETTINGS))
        {
            Debug.Log("Askisi2: εισαγωγή των TMP Essential Resources. Το build συνεχίζει μόλις τελειώσει " +
                      "(αν δεν συνεχίσει, τρέξτε ξανά Askisi2 → Build All Levels).");
            AssetDatabase.importPackageCompleted += OnTmpImported;
            AssetDatabase.ImportPackage(Path.GetFullPath(TMP_ESSENTIALS), false);   // πλήρης διαδρομή του πακέτου
            return;
        }

        AddTag("Ground");
        AddTag("Obstacle");
        AddTag("Enemy");
        AddTag("Coin");

        foreach (string dir in new[] { OUT, PREFABS, MATERIALS, ANIMATION, SCENES })
            Directory.CreateDirectory(dir);

        ConfigureImports();
        ConfigureFont();
        ConfigureQuality();
        Askisi2Art.CreateCommon();
        Askisi2Art.CreateDay();
        Askisi2Art.CreateNight();
        Askisi2Art.CreateDusk();
        Askisi2Art.CreateOldTown();
        AssetDatabase.Refresh();
        Directory.CreateDirectory(MATERIALS + "Models/");
        AssetDatabase.Refresh();

        AnimatorController playerController = CreatePlayerController();
        GameObject coin = CreateCoinPrefab();
        GameObject finish = CreateFinishPrefab();

        var buildScenes = new List<EditorBuildSettingsScene>();
        foreach (Theme theme in THEMES)
        {
            string path = BuildLevel(theme, playerController, coin, finish);
            buildScenes.Add(new EditorBuildSettingsScene(path, true));
        }
        EditorBuildSettings.scenes = buildScenes.ToArray();

        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(buildScenes[0].path);
        Debug.Log("Askisi2: έτοιμες " + buildScenes.Count + " σκηνές: " + string.Join(", ", THEMES.Select(t => t.sceneName)) + ".");
    }

    static void OnTmpImported(string packageName)
    {
        AssetDatabase.importPackageCompleted -= OnTmpImported;
        EditorApplication.delayCall += BuildAll;
    }

    // Ρυθμίσεις εισαγωγής (μοντέλα, εικόνες)

    static void ConfigureImports()
    {
        // Animations που επαναλαμβάνονται (Loop Time) για τον παίκτη και τους εχθρούς.
        ConfigureAnimatedModel(CHARACTER);
        foreach (Theme theme in THEMES)
            foreach (EnemyType enemy in theme.enemies)
                ConfigureAnimatedModel(enemy.model);

        // Έτοιμες εικόνες φόντου: επαναλαμβάνονται οριζόντια και μένουν σε πλήρη ανάλυση.
        foreach (Theme theme in THEMES)
            foreach (Layer layer in theme.layers)
                if (ImagePath(layer.image).StartsWith("Assets/ThirdParty/")) ConfigureBackground(layer.image);
    }

    static void ConfigureBackground(string path)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.wrapModeU = TextureWrapMode.Repeat;
        importer.wrapModeV = TextureWrapMode.Clamp;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.maxTextureSize = 4096;
        importer.SaveAndReimport();
    }

    // Anti-aliasing 4x σε όλα τα επίπεδα ποιότητας, για λείες άκρες στα μοντέλα.
    static void ConfigureQuality()
    {
        int current = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.antiAliasing = 4;
        }
        QualitySettings.SetQualityLevel(current, false);
    }

    // Τα ελληνικά γράμματα έρχονται από την εφεδρική (dynamic) γραμματοσειρά του TextMeshPro.
    // Ο atlas 512x512 γεμίζει και κάποια γράμματα (π.χ. «Π») εμφανίζονται ως τετράγωνο,
    // γι αυτό τον μεγαλώνουμε σε 1024x1024 και προσθέτουμε από την αρχή όλο το αλφάβητο.
    static void ConfigureFont()
    {
        var font = Load<TMP_FontAsset>(TMP_FALLBACK_FONT);
        if (font == null) return;

        var serialized = new SerializedObject(font);
        serialized.FindProperty("m_AtlasWidth").intValue = 1024;
        serialized.FindProperty("m_AtlasHeight").intValue = 1024;
        serialized.ApplyModifiedProperties();
        font.ClearFontAssetData(true);

        string greek = "ΑΒΓΔΕΖΗΘΙΚΛΜΝΞΟΠΡΣΤΥΦΧΨΩαβγδεζηθικλμνξοπρσςτυφχψωΆΈΉΊΌΎΏάέήίόύώϊϋΐΰ";
        if (!font.TryAddCharacters(greek, out string missing))
            Debug.LogWarning("Askisi2: δεν προστέθηκαν στη γραμματοσειρά τα: " + missing);

        EditorUtility.SetDirty(font.atlasTexture);
        EditorUtility.SetDirty(font);
    }

    static void ConfigureAnimatedModel(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) { Debug.LogError("Δεν βρέθηκε το μοντέλο " + path); return; }

        importer.animationType = ModelImporterAnimationType.Generic;
        importer.importAnimation = true;

        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
            clip.loopTime = LOOPING_CLIPS.Contains(ShortName(clip.name));
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }

    // Τα clips του Quaternius λέγονται π.χ. "CharacterArmature|Run" · κρατάμε το "Run".
    static string ShortName(string clipName)
    {
        return clipName.Substring(clipName.LastIndexOf('|') + 1);
    }

    static AnimationClip Clip(string modelPath, string name)
    {
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(modelPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__") && ShortName(c.name) == name);
        if (clip == null) Debug.LogError("Δεν βρέθηκε το animation " + name + " στο " + modelPath);
        return clip;
    }

    // Animator Controllers (ερωτήματα 4 και 8)

    /// <summary>
    /// Run (αρχική) → Jump (Jump_trig) → InAir → Land (Grounded_b) → Run.
    /// Run → InAir όταν χάσει το έδαφος (π.χ. πέφτει από πλατφόρμα).
    /// Any State → Death ή DeathForward (Death_b και DeathType_int 1 ή 2).
    /// Χτύπημα από εχθρό (bonus 1), ανάλογα με τη ρύθμιση: η κατάσταση Hit, όπου ο παίκτης σκουντουφλά με όλο το
    /// σώμα, ή το δεύτερο layer (Hit_trig), όπου τα πόδια συνεχίζουν το τρέξιμο ή το άλμα.
    /// </summary>
    static AnimatorController CreatePlayerController()
    {
        string path = ANIMATION + "Player.controller";
        AssetDatabase.DeleteAsset(path);
        AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(path);

        ac.AddParameter("Jump_trig", AnimatorControllerParameterType.Trigger);
        ac.AddParameter("Hit_trig", AnimatorControllerParameterType.Trigger);
        ac.AddParameter("Grounded_b", AnimatorControllerParameterType.Bool);
        ac.AddParameter("Death_b", AnimatorControllerParameterType.Bool);
        ac.AddParameter("DeathType_int", AnimatorControllerParameterType.Int);

        // Ο παίκτης ξεκινά πάνω στο έδαφος.
        AnimatorControllerParameter[] parameters = ac.parameters;
        foreach (AnimatorControllerParameter p in parameters)
            if (p.name == "Grounded_b") p.defaultBool = true;
        ac.parameters = parameters;

        AnimatorStateMachine sm = ac.layers[0].stateMachine;
        AnimatorState run = AddState(sm, "Run", Clip(CHARACTER, "Run"), new Vector3(300, 0));
        AnimatorState jump = AddState(sm, "Jump", Clip(CHARACTER, "Jump"), new Vector3(550, 0));
        AnimatorState inAir = AddState(sm, "InAir", Clip(CHARACTER, "Jump_Idle"), new Vector3(550, 120));
        AnimatorState land = AddState(sm, "Land", Clip(CHARACTER, "Jump_Land"), new Vector3(300, 120));
        AnimatorState hit = AddState(sm, "Hit", Clip(CHARACTER, "HitReact"), new Vector3(50, 200));
        AnimatorState death = AddState(sm, "Death", Clip(CHARACTER, "Death"), new Vector3(300, 260));
        AnimatorState deathForward = AddState(sm, "DeathForward", Load<AnimationClip>(ANIMATION + "DeathForward.anim"), new Vector3(550, 260));
        sm.defaultState = run;
        jump.speed = land.speed = JUMP_CLIP_SPEED;

        // Άλμα
        AddTransition(run, jump, 0.05f).AddCondition(AnimatorConditionMode.If, 0, "Jump_trig");
        AddTransition(land, jump, 0.05f).AddCondition(AnimatorConditionMode.If, 0, "Jump_trig");
        AddTransition(jump, inAir, 0.1f, 0.85f);
        AddTransition(jump, land, 0.05f).AddCondition(AnimatorConditionMode.If, 0, "Grounded_b");
        AddTransition(inAir, land, 0.05f).AddCondition(AnimatorConditionMode.If, 0, "Grounded_b");
        AddTransition(land, run, 0.1f, 0.6f);

        // Πτώση από πλατφόρμα χωρίς άλμα
        AddTransition(run, inAir, 0.1f).AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded_b");

        // Σκουντούφλημα. Την κατάσταση Hit την ξεκινά ο PlayerController με Play: ένα trigger θα περίμενε να τελειώσει
        // η μετάβαση που ήδη τρέχει (π.χ. στην προσγείωση) και το χτύπημα θα φαινόταν αργότερα από την επαφή.
        AddTransition(hit, jump, 0.05f).AddCondition(AnimatorConditionMode.If, 0, "Jump_trig");
        AnimatorStateTransition hitToRun = AddTransition(hit, run, 0.1f, 0.8f);
        hitToRun.AddCondition(AnimatorConditionMode.If, 0, "Grounded_b");
        hitToRun.interruptionSource = TransitionInterruptionSource.Destination;    // το άλμα δεν περιμένει να τελειώσει
        AddTransition(hit, inAir, 0.1f, 0.8f).AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded_b");

        AddHitLayer(ac);

        // Θάνατος: 1 από εμπόδιο (πέφτει ανάσκελα), 2 από εχθρό (πέφτει μπροστά). Με το offset το πρώτο clip αρχίζει
        // εκεί που λυγίζει, ώστε να φαίνεται αμέσως στη σύγκρουση.
        AddDeath(sm, death, 1, 0.13f);
        AddDeath(sm, deathForward, 2, 0f);

        EditorUtility.SetDirty(ac);
        return ac;
    }

    /// <summary>
    /// Any State → θάνατος. Το clip δεν επαναλαμβάνεται και η κατάσταση δεν έχει έξοδο, οπότε ο παίκτης μένει
    /// πεσμένος στο τελευταίο καρέ.
    /// </summary>
    static void AddDeath(AnimatorStateMachine sm, AnimatorState death, int type, float offset)
    {
        AnimatorStateTransition t = sm.AddAnyStateTransition(death);
        t.hasExitTime = false;
        t.duration = 0f;
        t.offset = offset;
        t.canTransitionToSelf = false;
        t.AddCondition(AnimatorConditionMode.If, 0, "Death_b");
        t.AddCondition(AnimatorConditionMode.Equals, type, "DeathType_int");
    }

    /// <summary>
    /// Δεύτερο layer για το χτύπημα «Στο τρέξιμο». Στην κατάσταση None δεν κάνει τίποτα και φαίνεται μόνο το πρώτο layer.
    /// </summary>
    static void AddHitLayer(AnimatorController ac)
    {
        ac.AddLayer("Hit");
        AnimatorControllerLayer[] layers = ac.layers;
        layers[1].defaultWeight = 1f;
        layers[1].avatarMask = UpperBodyMask();
        ac.layers = layers;

        AnimatorStateMachine sm = ac.layers[1].stateMachine;
        AnimatorState none = AddState(sm, "None", null, new Vector3(300, 0));
        AnimatorState hit = AddState(sm, "Hit", Clip(CHARACTER, "HitReact"), new Vector3(300, 120));
        sm.defaultState = none;

        // Χωρίς μετάβαση και με offset στο σημείο που το σώμα τινάζεται πίσω, ώστε να φαίνεται στο καρέ της επαφής.
        AnimatorStateTransition toHit = sm.AddAnyStateTransition(hit);
        toHit.hasExitTime = false;
        toHit.duration = 0f;
        toHit.offset = 0.25f;
        toHit.AddCondition(AnimatorConditionMode.If, 0, "Hit_trig");
        toHit.AddCondition(AnimatorConditionMode.IfNot, 0, "Death_b");

        AddTransition(hit, none, 0.15f, 0.6f);
        AddTransition(hit, none, 0f).AddCondition(AnimatorConditionMode.If, 0, "Death_b");    // ο θάνατος σε όλο το σώμα
    }

    /// <summary>Μάσκα με όλο το σώμα εκτός από τα πόδια.</summary>
    static AvatarMask UpperBodyMask()
    {
        string path = ANIMATION + "UpperBody.mask";
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
        if (mask == null)
        {
            mask = new AvatarMask();
            AssetDatabase.CreateAsset(mask, path);
        }

        mask.transformCount = 0;
        mask.AddTransformPath(AssetDatabase.LoadAssetAtPath<GameObject>(CHARACTER).transform);
        for (int i = 0; i < mask.transformCount; i++)
        {
            string bone = mask.GetTransformPath(i);
            mask.SetTransformActive(i, bone.Contains("/Body") && !bone.Contains("Leg"));
        }
        EditorUtility.SetDirty(mask);
        return mask;
    }

    /// <summary>Εχθρός: συνεχής κίνηση (Walk ή Flying) και «δάγκωμα» με Attack_trig.</summary>
    static AnimatorController CreateEnemyController(EnemyType type)
    {
        string path = ANIMATION + Path.GetFileNameWithoutExtension(type.model) + ".controller";
        AssetDatabase.DeleteAsset(path);
        AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(path);
        ac.AddParameter("Attack_trig", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = ac.layers[0].stateMachine;
        AnimatorState idle = AddState(sm, type.idleClip, Clip(type.model, type.idleClip), new Vector3(300, 0));
        AnimatorState attack = AddState(sm, "Attack", Clip(type.model, "Bite_Front"), new Vector3(300, 120));
        sm.defaultState = idle;

        AddTransition(idle, attack, 0.05f).AddCondition(AnimatorConditionMode.If, 0, "Attack_trig");
        AddTransition(attack, idle, 0.1f, 0.9f);

        EditorUtility.SetDirty(ac);
        return ac;
    }

    static AnimatorState AddState(AnimatorStateMachine sm, string name, Motion motion, Vector3 position)
    {
        AnimatorState state = sm.AddState(name, position);
        state.motion = motion;
        return state;
    }

    /// <summary>Μετάβαση· με exitTime &gt; 0 περιμένει να τελειώσει (σχεδόν) το clip.</summary>
    static AnimatorStateTransition AddTransition(AnimatorState from, AnimatorState to, float duration, float exitTime = 0f)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = exitTime > 0f;
        t.exitTime = exitTime;
        t.duration = duration;
        return t;
    }

    // Prefabs

    static GameObject CreateCoinPrefab()
    {
        var root = new GameObject("Coin");
        root.tag = "Coin";
        GameObject model = AddModel(root, COIN, COIN_HEIGHT, 10f, 0f);
        model.transform.localPosition += Vector3.down * COIN_HEIGHT / 2f;   // κέντρο στο σημείο του root
        Paint(model, "Common", COIN, COMMON_PALETTE);
        AddShadow(root, 0.65f);

        var trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.45f;

        root.AddComponent<MoveLeft>();
        root.AddComponent<Coin>();
        return SavePrefab(root, "Coin");
    }

    static GameObject CreateFinishPrefab()
    {
        var root = new GameObject("Finish");
        root.tag = "Finish";
        Paint(AddModel(root, FLAG, FINISH_HEIGHT, 10f, 0f), "Common", FLAG, COMMON_PALETTE);
        AddShadow(root, 1.2f);

        // Ψηλός trigger: ο παίκτης τον ακουμπά είτε τρέχει είτε πηδά.
        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 5f, 0f);
        trigger.size = new Vector3(1f, 10f, 3f);

        var move = root.AddComponent<MoveLeft>();
        move.destroyOutOfBounds = false;
        return SavePrefab(root, "Finish");
    }

    static GameObject CreateObstaclePrefab(string obstacle, Theme theme)
    {
        string name = theme.sceneName + "_Obstacle_" + obstacle;
        var root = new GameObject(name);
        root.tag = "Obstacle";

        GameObject model = Askisi2Obstacles.Create(obstacle, theme.obstacleBrightness, theme.leaves);
        model.transform.SetParent(root.transform, false);
        model.transform.localPosition += Vector3.down * OBSTACLE_SINK;

        float width = Askisi2Obstacles.AddColliders(root, model);
        AddShadow(root, width * 1.33f);
        AddTuft(root, theme, width * 1.12f);

        AddKinematicBody(root);
        root.AddComponent<MoveLeft>().countAsObstacle = true;
        return SavePrefab(root, name);
    }

    /// <summary>
    /// Γρασίδι και χώμα (ή χαλίκια στην πόλη) μπροστά στη βάση του εμποδίου, ώστε να φαίνεται ότι
    /// πατάει μέσα στο έδαφος. Υπάρχει στενή και φαρδιά εικόνα, για να μην παραμορφώνεται πολύ.
    /// </summary>
    static void AddTuft(GameObject root, Theme theme, float width)
    {
        string image = theme.ground + (width < 1.4f ? "_TuftSmall" : "_TuftLarge");
        GameObject tuft = Quad("Tuft", ImageMaterial(image, 3002, MATERIALS + image + ".mat"));
        tuft.transform.SetParent(root.transform, false);
        tuft.transform.localPosition = new Vector3(0f, 0.08f, -1.2f);    // μπροστά από το μοντέλο
        tuft.transform.localScale = new Vector3(width, 0.41f, 1f);
    }

    static GameObject CreatePlatformPrefab(Theme theme, int blocks)
    {
        string prefix = theme.sceneName;
        string name = prefix + "_Platform_" + blocks;
        var root = new GameObject(name);
        root.tag = "Ground";

        // Κύβοι 1x1x1 δίπλα-δίπλα. Το root είναι στο κέντρο της κάτω πλευράς.
        for (int i = 0; i < blocks; i++)
        {
            GameObject block = AddModel(root, theme.platformBlock, 1f, 1f, 0f);
            Paint(block, prefix, theme.platformBlock, theme.palette);
            // Η πάνω πλευρά του κύβου ακριβώς στο ύψος του collider, για να μη φαίνεται ότι ο παίκτης αιωρείται.
            float gap = 1f - Askisi2Obstacles.VertexBounds(block).max.y;
            block.transform.localPosition += new Vector3(i - (blocks - 1) / 2f, gap, 0f);
        }

        var box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.5f, 0f);
        box.size = new Vector3(blocks, 1f, 1f);

        AddShadow(root, blocks + 0.4f, true);   // μόνο αχνή σκιά στο έδαφος κάτω από την πλατφόρμα

        AddKinematicBody(root);
        root.AddComponent<MoveLeft>();
        return SavePrefab(root, name);
    }

    static GameObject CreateEnemyPrefab(EnemyType type, Theme theme, bool flying = false)
    {
        float height = flying ? FLYER_HEIGHT : ENEMY_HEIGHT;
        string prefix = theme.sceneName;
        string name = prefix + "_Enemy_" + Path.GetFileNameWithoutExtension(type.model);
        var root = new GameObject(name);
        root.tag = "Enemy";
        GameObject model = AddModel(root, type.model, height, height * 1.3f, ENEMY_YAW);
        PutFeetOnGround(model, Clip(type.model, type.idleClip));
        Paint(model, prefix, type.model, theme.palette);

        Animator animator = model.GetComponent<Animator>();
        if (animator == null) animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = CreateEnemyController(type);
        animator.applyRootMotion = false;

        Bounds b = LocalBounds(root, model);
        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = b.center;
        trigger.size = b.size * 0.8f;
        // Μπροστά φτάνει ως εκεί που φαίνεται να ακουμπούν οι δύο εικόνες, αλλιώς το χτύπημα θα αργούσε.
        float front = b.min.x - BODY_WIDTH, back = trigger.center.x + trigger.size.x / 2f;
        trigger.center = new Vector3((front + back) / 2f, b.center.y, b.center.z);
        trigger.size = new Vector3(back - front, trigger.size.y, trigger.size.z);

        AddShadow(root, Mathf.Clamp(b.size.x * 1.1f, 0.8f, 1.5f));

        root.AddComponent<MoveLeft>();    // δεν μετράει ως εμπόδιο, άρα δεν ανεβάζει την ταχύτητα
        root.AddComponent<Enemy>();
        if (flying) root.AddComponent<Hover>();    // το ύψος που πετά το δίνει το SpawnManager
        return SavePrefab(root, name);
    }

    static void AddKinematicBody(GameObject go)
    {
        // Κινούμενοι colliders με kinematic Rigidbody: η φυσική τους χειρίζεται σωστά
        // όταν μετακινούνται με Translate.
        var rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
    }

    static GameObject SavePrefab(GameObject root, string name)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PREFABS + name + ".prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    // Μοντέλα

    /// <summary>
    /// Βάζει ένα μοντέλο ως παιδί του parent, το στρίβει, το κλιμακώνει ώστε να έχει το ζητούμενο
    /// ύψος (και πλάτος το πολύ maxWidth) και το τοποθετεί με τη βάση του στο y = 0 του parent.
    /// </summary>
    static GameObject AddModel(GameObject parent, string path, float height, float maxWidth, float yaw)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null)
        {
            Debug.LogError("Δεν βρέθηκε το μοντέλο " + path);
            var missing = new GameObject("Missing_" + Path.GetFileNameWithoutExtension(path));
            missing.transform.SetParent(parent.transform, false);
            return missing;
        }

        var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        model.transform.SetParent(parent.transform, false);
        // Κρατάμε την περιστροφή που έχει το ίδιο το μοντέλο (κάποια FBX έρχονται γυρισμένα -90° στον X,
        // αλλιώς θα εμφανίζονταν «ξαπλωμένα») και προσθέτουμε τη στροφή γύρω από τον κατακόρυφο άξονα.
        model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * asset.transform.localRotation;

        Bounds b = LocalBounds(parent, model);
        float scale = 1f;
        if (b.size.y > 0.0001f) scale = height / b.size.y;
        float width = Mathf.Max(b.size.x, b.size.z) * scale;
        if (width > maxWidth) scale *= maxWidth / width;
        model.transform.localScale *= scale;

        b = LocalBounds(parent, model);
        model.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        return model;
    }

    /// <summary>
    /// Κατεβάζει ένα μοντέλο με animation ώστε το πιο χαμηλό σημείο της κίνησης να ακουμπά στο y = 0.
    /// Τα όρια του renderer είναι λίγο μεγαλύτερα από το ίδιο το μοντέλο, οπότε χωρίς αυτό τα πόδια
    /// θα έμεναν λίγο πάνω από το έδαφος. Η μέτρηση γίνεται σε αντίγραφο, για να μην αλλάξει η πόζα.
    /// </summary>
    static void PutFeetOnGround(GameObject model, AnimationClip clip)
    {
        GameObject copy = Object.Instantiate(model, model.transform.parent);
        var mesh = new Mesh();
        float lowest = float.MaxValue;
        const int SAMPLES = 12;
        for (int i = 0; i < SAMPLES; i++)
        {
            clip.SampleAnimation(copy, clip.length * i / SAMPLES);
            foreach (SkinnedMeshRenderer skin in copy.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.BakeMesh(mesh, true);
                foreach (Vector3 vertex in mesh.vertices)
                    lowest = Mathf.Min(lowest, skin.transform.TransformPoint(vertex).y);
            }
        }
        Object.DestroyImmediate(copy);
        Object.DestroyImmediate(mesh);
        if (lowest < float.MaxValue) model.transform.localPosition += Vector3.down * lowest;
    }

    /// <summary>Τα όρια όλων των renderers του model, σε συντεταγμένες του root (που είναι στο 0,0,0).</summary>
    static Bounds LocalBounds(GameObject root, GameObject model)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one);

        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        b.center -= root.transform.position;
        return b;
    }

    // Χρώματα και σκιές

    /// <summary>
    /// Βάζει δικά μας υλικά στο μοντέλο. Όσα χρώματα υπάρχουν στην παλέτα αλλάζουν· τα υπόλοιπα
    /// μετατρέπονται από linear σε gamma, γιατί αλλιώς τα FBX εμφανίζονται πολύ σκούρα.
    /// </summary>
    static void Paint(GameObject model, string group, string modelPath, Dictionary<string, string> palette)
    {
        string modelName = Path.GetFileNameWithoutExtension(modelPath);
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material original = materials[i];
                Color color = palette.TryGetValue(modelName + "/" + original.name, out string hex)
                    ? Askisi2Art.Hex(hex)
                    : original.color.gamma;

                materials[i] = SaveMaterial(StandardMaterial(color, 0.14f), MATERIALS + "Models/" + group + "_" + modelName + "_" + original.name + ".mat");
            }
            renderer.sharedMaterials = materials;
        }
    }

    /// <summary>Ματ υλικό με λίγο δικό του φως (glow), για πιο ζωηρό χρώμα.</summary>
    public static Material StandardMaterial(Color color, float glow)
    {
        var material = new Material(Shader.Find("Standard")) { color = color };
        material.SetFloat("_Glossiness", 0.15f);
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        material.SetColor("_EmissionColor", color * glow);
        return material;
    }

    /// <summary>
    /// Δύο σκιές: μία σκούρα και στενή εκεί που το αντικείμενο ακουμπά το έδαφος και μία απαλή και
    /// φαρδιά προς τα δεξιά, αφού ο ήλιος έρχεται από αριστερά. Με faint μπαίνει μόνο μία, αχνή.
    /// </summary>
    static void AddShadow(GameObject root, float width, bool faint = false)
    {
        var blob = root.AddComponent<BlobShadow>();
        blob.width = width;
        blob.shadow = ShadowQuad(root, "Shadow", faint ? 0.3f : 0.68f);
        if (!faint) blob.softShadow = ShadowQuad(root, "Shadow_Soft", 0.38f);
        blob.Place(0f, 1f);
    }

    static Transform ShadowQuad(GameObject root, string name, float opacity)
    {
        var material = new Material(Shader.Find("Sprites/Default"));
        material.mainTexture = Load<Texture2D>(TEX + "Shadow.png");
        material.color = new Color(0.04f, 0.07f, 0.06f, opacity);
        material.renderQueue = 3001;                              // πάνω από την εικόνα του εδάφους
        string file = opacity < 0.35f ? "Shadow_Faint" : name;

        GameObject quad = Quad(name, SaveMaterial(material, MATERIALS + file + ".mat"));
        quad.transform.SetParent(root.transform, false);
        return quad.transform;
    }

    /// <summary>Quad χωρίς collider, για εικόνες.</summary>
    static GameObject Quad(string name, Material material)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        Object.DestroyImmediate(quad.GetComponent<MeshCollider>());
        var renderer = quad.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return quad;
    }

    static Material ImageMaterial(string image, int queue, string path)
    {
        var material = new Material(Shader.Find(queue < 2500 ? "Unlit/Texture" : "Unlit/Transparent"));
        material.mainTexture = Load<Texture2D>(ImagePath(image));
        material.renderQueue = queue;
        return SaveMaterial(material, path);
    }

    static string ImagePath(string image)
    {
        return image.StartsWith("Assets/") ? image : TEX + image + ".png";
    }

    // Σκηνή

    static string BuildLevel(Theme theme, AnimatorController playerController, GameObject coin, GameObject finish)
    {
        string prefix = theme.sceneName;

        // Prefabs που αλλάζουν ανά πίστα (bonus 2: διαφορετικό εικαστικό)
        ObstacleSet[] obstacleSets = CreateObstacleSets(theme);
        GameObject[] platforms = { CreatePlatformPrefab(theme, 3), CreatePlatformPrefab(theme, 4),
                                   CreatePlatformPrefab(theme, 5) };
        GameObject[] enemies = theme.enemies.Select(e => CreateEnemyPrefab(e, theme)).ToArray();

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        CreateLighting(theme);
        CreateCamera(theme, out AudioSource music);
        CreateBackground(theme);
        GroundScroll[] ground = CreateGround(theme);
        GameObject player = CreatePlayer(playerController, theme);

        // GameManager και UI
        var managerGo = new GameObject("GameManager");
        var manager = managerGo.AddComponent<GameManager>();
        manager.levelTitle = theme.title;
        manager.nextSceneName = theme.nextScene;
        manager.isLastLevel = theme.isLast;
        manager.player = player.transform;
        manager.musicSource = music;
        manager.effectsSource = managerGo.AddComponent<AudioSource>();
        manager.effectsSource.playOnAwake = false;
        manager.gameOverSound = Load<AudioClip>(SFX + "Lose.wav");
        manager.finishSound = Load<AudioClip>(SFX + "Powerup.wav");
        CreateUI(manager, theme.hud);

        // SpawnManager
        var spawner = new GameObject("SpawnManager").AddComponent<SpawnManager>();
        spawner.obstacleSets = obstacleSets;
        spawner.platformPrefabs = platforms;
        spawner.enemyPrefabs = enemies;
        spawner.flyerPrefab = CreateEnemyPrefab(FLYER, theme, true);
        spawner.coinPrefab = coin;
        spawner.finishPrefab = finish;
        spawner.baseSpeed = theme.baseSpeed;
        spawner.speedUpFactor = theme.speedUpFactor;
        spawner.levelDuration = theme.duration;
        spawner.spawnX = VIEW_HALF_WIDTH + 4f;
        foreach (GroundScroll picture in ground) picture.spawner = spawner;
        manager.pauseMenu.spawner = spawner;
        manager.pauseMenu.player = player.GetComponent<PlayerController>();

        string path = SCENES + theme.sceneName + ".unity";
        // Η Level2 στήθηκε με το χέρι στον Editor, ως αντίγραφο της Level1: ανανεώνονται τα prefabs και τα
        // υλικά της, αλλά όχι η σκηνή.
        if (theme.sceneName != "Level2") EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
        return path;
    }

    // Κάθε εμπόδιο γίνεται prefab μία φορά, ακόμη κι αν υπάρχει σε δύο σετ.
    static ObstacleSet[] CreateObstacleSets(Theme theme)
    {
        var prefabs = new Dictionary<string, GameObject>();
        foreach (string obstacle in theme.obstacles.SelectMany(set => set).Distinct())
            prefabs[obstacle] = CreateObstaclePrefab(obstacle, theme);

        return theme.obstacles.Select((set, i) => new ObstacleSet
        {
            title = Askisi2Obstacles.SET_TITLES[i],
            prefabs = set.Select(obstacle => prefabs[obstacle]).ToArray(),
        }).ToArray();
    }

    static void CreateLighting(Theme theme)
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = theme.ambientSky;
        RenderSettings.ambientEquatorColor = theme.ambientSide;
        RenderSettings.ambientGroundColor = theme.ambientBelow;

        // Τρία φώτα: κύριο από πάνω-αριστερά, αδύναμο γέμισμα από το πλάι και φως από πίσω,
        // που φωτίζει τις άκρες ώστε τα μοντέλα να ξεκολλούν από το φόντο.
        AddLight("Directional Light", theme.sun, 0.75f, new Vector3(40f, 30f, 0f));
        AddLight("Fill Light", theme.fill, 0.25f, new Vector3(10f, -65f, 0f));
        AddLight("Rim Light", theme.rim, theme.rimIntensity, new Vector3(30f, 195f, 0f));
    }

    static void AddLight(string name, Color color, float intensity, Vector3 angles)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        light.shadows = LightShadows.None;   // τις σκιές τις δίνει το BlobShadow
        light.transform.rotation = Quaternion.Euler(angles);
    }

    /// <summary>
    /// Ερώτημα 1: ορθογραφική κάμερα που κοιτά τη σκηνή από το πλάι. Τα αντικείμενα είναι 3D
    /// (μοντέλα, φυσική, φωτισμός), αλλά δεν φαίνεται βάθος, οπότε ο παίκτης «βλέπει» 2D.
    /// Όλη η δράση γίνεται στο επίπεδο z = 0.
    /// </summary>
    static Camera CreateCamera(Theme theme, out AudioSource music)
    {
        var go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        go.transform.position = CAMERA_POS;

        var camera = go.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = CAMERA_SIZE;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = theme.sky;
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = 100f;
        go.AddComponent<AudioListener>();

        // Μουσική υπόκρουσης της πίστας
        music = go.AddComponent<AudioSource>();
        music.clip = Load<AudioClip>(theme.music);
        music.loop = true;
        music.playOnAwake = true;
        music.volume = 0.35f;
        return camera;
    }

    /// <summary>
    /// Ερώτημα 2: κάθε επίπεδο είναι quad με την εικόνα πολλές φορές στη σειρά (tiling στον X), πίσω
    /// από τη δράση. Κινείται αργά προς τα αριστερά (MoveLeft) και επιστρέφει όταν διανύσει ένα
    /// αντίγραφο (RepeatBackground). Τα αντίγραφα φτάνουν ώστε να μη φαίνεται κενό ακόμη και σε
    /// πολύ φαρδύ παράθυρο.
    /// </summary>
    static void CreateBackground(Theme theme)
    {
        string folder = MATERIALS + "Background_" + theme.sceneName + "_";

        for (int i = 0; i < theme.layers.Length; i++)
        {
            Layer layer = theme.layers[i];
            // Το πρώτο (ουρανός) είναι αδιαφανές· τα υπόλοιπα διάφανα, με σειρά από πίσω προς τα εμπρός.
            Material material = ImageMaterial(layer.image, i == 0 ? 2000 : 2980 + i * 3, folder + i + ".mat");
            float z = 24f - i * 2f;

            if (layer.speed <= 0f)
            {
                GameObject still = Quad("Sky", material);
                still.transform.position = new Vector3(0f, layer.bottom + layer.height / 2f, z);
                still.transform.localScale = new Vector3(WIDE_HALF_WIDTH * 2f + 2f, layer.height, 1f);
                continue;
            }

            Texture texture = material.mainTexture;
            float copyWidth = layer.height * texture.width / texture.height;

            // Πόσα ολόκληρα αντίγραφα χρειάζονται αριστερά της οθόνης 16:9 και πόσα συνολικά,
            // ώστε να καλύπτεται όλο το πλάτος και όταν το φόντο έχει μετακινηθεί κατά ένα αντίγραφο.
            int leftCopies = Mathf.CeilToInt((WIDE_HALF_WIDTH - VIEW_HALF_WIDTH) / copyWidth);
            float left = -VIEW_HALF_WIDTH - 0.5f - leftCopies * copyWidth;
            int copies = Mathf.CeilToInt((WIDE_HALF_WIDTH + 0.5f - left) / copyWidth) + 1;

            material.mainTextureScale = new Vector2(copies, 1f);
            EditorUtility.SetDirty(material);

            GameObject bg = Quad("Background_" + layer.image, material);
            bg.AddComponent<BoxCollider>().isTrigger = true;

            // Το αριστερό άκρο του quad είναι στο left.
            bg.transform.position = new Vector3(left + copyWidth * copies / 2f, layer.bottom + layer.height / 2f, z);
            bg.transform.localScale = new Vector3(copyWidth * copies, layer.height, 1f);

            var move = bg.AddComponent<MoveLeft>();
            move.speed = layer.speed;
            move.destroyOutOfBounds = false;
            bg.AddComponent<RepeatBackground>().copies = copies;
        }

        // Ήλιος ή φεγγάρι, ακίνητο, λίγο μπροστά από τον ουρανό.
        if (theme.skyBody == null) return;
        GameObject body = Quad(theme.skyBody, ImageMaterial(theme.skyBody, 2981, folder + "Body.mat"));
        body.transform.position = new Vector3(6.3f, 6.2f, 23f);
        body.transform.localScale = new Vector3(2.6f, 2.6f, 1f);
    }

    /// <summary>
    /// Ο collider του εδάφους έχει την πάνω πλευρά στο y = 0. Αυτό που φαίνεται είναι δύο εικόνες λίγο
    /// πίσω από τη δράση: η πάνω επιφάνεια (λωρίδα με βάθος) και η πρόσοψη. Κυλούν μαζί (GroundScroll).
    /// </summary>
    static GroundScroll[] CreateGround(Theme theme)
    {
        var ground = new GameObject("Ground");
        ground.tag = "Ground";
        ground.transform.position = new Vector3(0f, -1.5f, 0f);
        ground.transform.localScale = new Vector3(WIDE_HALF_WIDTH * 2f + 1f, 3f, 3f);
        ground.AddComponent<BoxCollider>();

        // Οι εικόνες έχουν λίγα φυλλαράκια πάνω από την άκρη τους (0,0625) και η επιφάνεια συνεχίζει
        // λίγο κάτω από την πρόσοψη, ώστε να μη φαίνεται κενό ανάμεσά τους.
        const float blades = 0.0625f;
        return new[]
        {
            GroundPicture(theme, "GroundTop", 2999, 1.05f, GROUND_BACK + blades),
            GroundPicture(theme, "Ground", 3000, 1f, GROUND_FRONT + blades),
        };
    }

    static GroundScroll GroundPicture(Theme theme, string image, int queue, float z, float top)
    {
        float width = WIDE_HALF_WIDTH * 2f + 2f;
        Material material = ImageMaterial(theme.ground + "_" + image, queue, MATERIALS + image + "_" + theme.sceneName + ".mat");
        material.mainTextureScale = new Vector2(width / GROUND_TILE, 1f);
        EditorUtility.SetDirty(material);

        Texture texture = material.mainTexture;
        float height = GROUND_TILE * texture.height / texture.width;
        GameObject picture = Quad(image + "Picture", material);
        picture.transform.position = new Vector3(0f, top - height / 2f, z);
        picture.transform.localScale = new Vector3(width, height, 1f);

        var scroll = picture.AddComponent<GroundScroll>();
        scroll.tileWidth = GROUND_TILE;
        return scroll;
    }

    static GameObject CreatePlayer(AnimatorController controller, Theme theme)
    {
        var player = new GameObject("Player");
        player.tag = "Player";
        player.transform.position = new Vector3(PLAYER_X, 0f, 0f);

        GameObject model = AddModel(player, CHARACTER, PLAYER_HEIGHT, 2f, PLAYER_YAW);
        PutFeetOnGround(model, Clip(CHARACTER, "Run"));
        Paint(model, theme.sceneName, CHARACTER, theme.palette);
        AddShadow(player, 1.2f);
        Animator animator = model.GetComponent<Animator>();
        if (animator == null) animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;

        // Φυσική: κινείται μόνο πάνω-κάτω (ο X και ο Z είναι παγωμένοι) και δεν περιστρέφεται.
        var rb = player.AddComponent<Rigidbody>();
        rb.mass = 1f;
        rb.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ |
                         RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        var capsule = player.AddComponent<CapsuleCollider>();
        capsule.height = PLAYER_HEIGHT;
        capsule.radius = 0.35f;
        capsule.center = new Vector3(0f, PLAYER_HEIGHT / 2f, 0f);

        var audio = player.AddComponent<AudioSource>();
        audio.playOnAwake = false;

        var pc = player.AddComponent<PlayerController>();
        pc.gravityModifier = GRAVITY;
        pc.jumpForce = JUMP_FORCE;
        pc.jumpSound = Load<AudioClip>(SFX + "Jump.wav");
        pc.coinSound = Load<AudioClip>(SFX + "Coin.wav");
        pc.enemyHitSound = Load<AudioClip>(SFX + "Hit.wav");
        pc.platformHitSound = Load<AudioClip>(SFX + "Hit2.wav");
        pc.crashSound = Load<AudioClip>(SFX + "Explosion.wav");
        pc.dirtParticle = CreateDirtParticle(player.transform, theme.dust);
        pc.explosionParticle = CreateBurst("ExplosionParticle", player.transform, new Color(1f, 0.55f, 0.15f), 40, 0.6f, 5f, 0.5f);
        pc.hitParticle = CreateBurst("HitParticle", player.transform, new Color(1f, 0.88f, 0.25f), 12, 0.3f, 4f, 0.25f);
        return player;
    }

    // Σκόνη στα πόδια όσο τρέχει (Εργαστήριο 5). Play On Awake κλειστό· την ελέγχει ο κώδικας.
    static ParticleSystem CreateDirtParticle(Transform parent, Color color)
    {
        ParticleSystem ps = NewParticleSystem("DirtParticle", parent, new Vector3(-0.3f, 0.05f, 0f));
        var main = ps.main;
        main.loop = true;
        main.startLifetime = 0.5f;
        main.startSpeed = 2f;
        main.startSize = 0.2f;
        main.startColor = color;
        main.gravityModifier = 0.5f;
        var emission = ps.emission;
        emission.rateOverTime = 25f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 25f;
        shape.radius = 0.1f;
        ps.transform.localRotation = Quaternion.Euler(-30f, -90f, 0f);   // προς τα πίσω και πάνω
        return ps;
    }

    // Σωματίδια που σκορπίζουν μία φορά: έκρηξη στη σύγκρουση με εμπόδιο, μικρή κίτρινη λάμψη στο χτύπημα εχθρού.
    static ParticleSystem CreateBurst(string name, Transform parent, Color color, int count, float lifetime, float speed, float size)
    {
        ParticleSystem ps = NewParticleSystem(name, parent, new Vector3(0.4f, 0.8f, 0f));
        var main = ps.main;
        main.loop = false;
        main.duration = 0.5f;
        main.startLifetime = lifetime;
        main.startSpeed = speed;
        main.startSize = size;
        main.startColor = color;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.2f;
        return ps;
    }

    static ParticleSystem NewParticleSystem(string name, Transform parent, Vector3 localPosition)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial =
            AssetDatabase.GetBuiltinExtraResource<Material>("Default-ParticleSystem.mat");
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return ps;
    }

    // UI (TextMeshPro, Εργαστήριο 9)

    static void CreateUI(GameManager manager, Color panel)
    {
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        Transform root = canvasGo.transform;

        Sprite round = Load<Sprite>(TEX + "UI_Round.png");

        // Στρογγυλεμένα πλαίσια, ώστε τα κείμενα να διαβάζονται σε κάθε φόντο.
        RectTransform coins = Box(root, "CoinsPanel", round, panel, new Vector2(0f, 1f), new Vector2(24f, -18f), new Vector2(380f, 78f));
        Icon(coins, "CoinIcon", TEX + "UI_Coin.png");
        manager.coinsText = MakeText(coins, "CoinsText", new Vector2(0f, 0.5f), new Vector2(84f, 0f), new Vector2(290f, 70f),
                                 40, TextAlignmentOptions.MidlineLeft, "Νομίσματα: 0");
        CreateFpsCounter(root, round, panel);

        RectTransform lives = Box(root, "LivesPanel", round, panel, new Vector2(1f, 1f), new Vector2(-24f, -18f), new Vector2(260f, 78f));
        Icon(lives, "HeartIcon", TEX + "UI_Heart.png");
        manager.livesText = MakeText(lives, "LivesText", new Vector2(0f, 0.5f), new Vector2(84f, 0f), new Vector2(170f, 70f),
                                 40, TextAlignmentOptions.MidlineLeft, "Ζωές: 3");

        // Τίτλος και μπάρα προόδου
        RectTransform progress = Box(root, "ProgressPanel", round, panel, new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(780f, 96f));
        manager.progressText = MakeText(progress, "ProgressText", new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(760f, 56f),
                                    36, TextAlignmentOptions.Center, "");
        RectTransform track = Box(progress, "Track", round, new Color(1f, 1f, 1f, 0.22f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(700f, 18f));
        track.GetComponent<Image>().pixelsPerUnitMultiplier = 3f;
        RectTransform fill = Box(track, "Fill", round, new Color(1f, 0.8f, 0.2f), Vector2.zero, Vector2.zero, Vector2.zero);
        fill.GetComponent<Image>().pixelsPerUnitMultiplier = 3f;
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0f, 1f);
        fill.pivot = new Vector2(0f, 0.5f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        manager.progressFill = fill;

        // Μήνυμα συλλογής νομίσματος ή απώλειας ζωής (ερώτημα 6)
        RectTransform message = Box(root, "MessagePanel", round, panel, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(760f, 80f));
        manager.messagePanel = message.gameObject;
        manager.messageText = MakeText(root, "MessageText", new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(1200f, 80f),
                                   48, TextAlignmentOptions.Center, "");
        manager.messageText.color = new Color(1f, 0.85f, 0.25f);

        // Οδηγίες χειρισμού κάτω
        RectTransform helpBox = Box(root, "ControlsPanel", round, panel, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(1170f, 58f));
        TextMeshProUGUI help = MakeText(helpBox, "ControlsText", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1160f, 50f),
                                    30, TextAlignmentOptions.Center, "Space: άλμα    Esc: παύση    R: επανεκκίνηση (μετά το τέλος)    Enter: επόμενη πίστα");
        help.color = new Color(1f, 1f, 1f, 0.95f);
        CreateSpeedometer(root, round, panel);

        // Πάνελ τέλους (Game Over ή τερματισμός), κρυφό στην αρχή
        RectTransform end = Box(root, "EndPanel", round, new Color(0.04f, 0.05f, 0.14f, 0.86f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 450f));
        manager.endPanel = end.gameObject;
        manager.endText = MakeText(end, "EndText", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1050f, 420f),
                               110, TextAlignmentOptions.Center, "");
        manager.endText.fontStyle = FontStyles.Bold;

        CreateMenus(manager, root, round, panel);
    }

    // Μετρητής FPS κάτω από τα νομίσματα, στο ίδιο ύψος με το εικονίδιο «i»
    static void CreateFpsCounter(Transform root, Sprite round, Color panel)
    {
        RectTransform box = Box(root, "FpsPanel", round, panel, new Vector2(0f, 1f), new Vector2(24f, -108f), new Vector2(176f, 54f));
        box.GetComponent<Image>().pixelsPerUnitMultiplier = 1.4f;    // μικρότερες γωνίες, γιατί το πλαίσιο είναι χαμηλό
        var counter = box.gameObject.AddComponent<FpsCounter>();
        counter.fpsText = MakeText(box, "FpsText", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170f, 50f),
                                   30, TextAlignmentOptions.Center, "FPS: --");
    }

    // Κοντέρ κάτω δεξιά, μπροστά από το χώμα: δεν κρύβει ούτε τον διάδρομο ούτε τις οδηγίες χειρισμού.
    // Στη σκηνή είναι ενεργό και κρύβεται μόνο του όταν αρχίζει το παιχνίδι, αν έτσι λένε οι ρυθμίσεις.
    static void CreateSpeedometer(Transform root, Sprite round, Color panel)
    {
        Vector2 top = new Vector2(0.5f, 1f);
        RectTransform box = Box(root, "SpeedPanel", round, panel, new Vector2(1f, 0f), new Vector2(-24f, 16f), new Vector2(216f, 200f));
        RectTransform dial = Box(box, "Dial", Load<Sprite>(TEX + "UI_Dial.png"), Color.white, top, new Vector2(0f, -12f), new Vector2(188f, 98f));

        // Άξονας περιστροφής της βελόνας: το κέντρο του κύκλου της, πάνω στο κέντρο του ημικυκλίου.
        RectTransform needle = Box(dial, "Needle", Load<Sprite>(TEX + "UI_Needle.png"), Color.white,
                                   new Vector2(0.5f, 16f / 208f), Vector2.zero, new Vector2(19f, 75f));
        needle.pivot = new Vector2(0.5f, 20f / 160f);

        var speedometer = box.gameObject.AddComponent<Speedometer>();
        speedometer.needle = needle;
        speedometer.speedText = MakeText(box, "SpeedText", new Vector2(0.5f, 0.5f), new Vector2(0f, -34f), new Vector2(210f, 40f),
                                         32, TextAlignmentOptions.Center, "0 km/h");
        speedometer.speedText.fontStyle = FontStyles.Bold;
        speedometer.difficultyText = MakeText(box, "DifficultyText", new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(210f, 34f),
                                              26, TextAlignmentOptions.Center, "");
    }

    // Μενού παύσης, ρυθμίσεις και πληροφορίες. Μπαίνουν τελευταία στον Canvas, ώστε να σχεδιάζονται πάνω από όλα.
    static void CreateMenus(GameManager manager, Transform root, Sprite round, Color panel)
    {
        // Χωρίς EventSystem τα κουμπιά δεν δέχονται ούτε ποντίκι ούτε πληκτρολόγιο.
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        var menu = root.gameObject.AddComponent<PauseMenu>();
        manager.pauseMenu = menu;

        // Στρογγυλό εικονίδιο «i» κάτω από τις ζωές.
        menu.infoIcon = MakeButton(root, "InfoIcon", round, new Vector2(1f, 1f), new Vector2(-24f, -108f),
                                   new Vector2(76f, 76f), "i", 52);
        menu.infoIcon.GetComponent<Image>().pixelsPerUnitMultiplier = 0.74f;    // γωνίες τόσο μεγάλες που γίνεται κύκλος
        var noNavigation = menu.infoIcon.navigation;
        noNavigation.mode = Navigation.Mode.None;    // τα βελάκια του μενού να μη φτάνουν ως εδώ
        menu.infoIcon.navigation = noNavigation;

        // Σκούρο φόντο σε όλη την οθόνη
        RectTransform shade = Box(root, "Shade", null, new Color(0f, 0f, 0f, 0.6f), Vector2.zero, Vector2.zero, Vector2.zero);
        shade.anchorMax = Vector2.one;
        shade.GetComponent<Image>().raycastTarget = true;
        menu.shade = shade.gameObject;

        Color window = new Color(panel.r * 0.5f, panel.g * 0.5f, panel.b * 0.5f, 0.97f);
        Vector2 center = new Vector2(0.5f, 0.5f), top = new Vector2(0.5f, 1f), bottom = new Vector2(0.5f, 0f);

        RectTransform pause = Box(root, "PausePanel", round, window, center, Vector2.zero, new Vector2(640f, 804f));
        menu.pausePanel = pause.gameObject;
        MakeText(pause, "Title", top, new Vector2(0f, -30f), new Vector2(600f, 100f), 72, TextAlignmentOptions.Center, "ΠΑΥΣΗ")
            .fontStyle = FontStyles.Bold;
        Vector2 size = new Vector2(540f, 88f);
        menu.resumeButton = MakeButton(pause, "ResumeButton", round, top, new Vector2(0f, -160f), size, "Συνέχεια", 40);
        menu.restartButton = MakeButton(pause, "RestartButton", round, top, new Vector2(0f, -262f), size, "Επανεκκίνηση πίστας", 40);
        menu.obstaclesButton = MakeButton(pause, "ObstaclesButton", round, top, new Vector2(0f, -364f), size, "Εμπόδια", 40);
        menu.obstaclesLabel = menu.obstaclesButton.GetComponentInChildren<TextMeshProUGUI>();
        menu.settingsButton = MakeButton(pause, "SettingsButton", round, top, new Vector2(0f, -466f), size, "Ρυθμίσεις", 40);
        menu.infoButton = MakeButton(pause, "InfoButton", round, top, new Vector2(0f, -568f), size, "Πληροφορίες", 40);
        menu.quitButton = MakeButton(pause, "QuitButton", round, top, new Vector2(0f, -670f), size, "Έξοδος", 40);

        RectTransform settings = Box(root, "SettingsPanel", round, window, center, Vector2.zero, new Vector2(640f, 600f));
        menu.settingsPanel = settings.gameObject;
        MakeText(settings, "Title", top, new Vector2(0f, -30f), new Vector2(600f, 100f), 72, TextAlignmentOptions.Center, "ΡΥΘΜΙΣΕΙΣ")
            .fontStyle = FontStyles.Bold;
        menu.difficultyButton = MakeButton(settings, "DifficultyButton", round, top, new Vector2(0f, -160f), size, "Δυσκολία", 40);
        menu.difficultyLabel = menu.difficultyButton.GetComponentInChildren<TextMeshProUGUI>();
        menu.speedometerButton = MakeButton(settings, "SpeedometerButton", round, top, new Vector2(0f, -262f), size, "Κοντέρ", 40);
        menu.speedometerLabel = menu.speedometerButton.GetComponentInChildren<TextMeshProUGUI>();
        menu.speedometer = root.GetComponentInChildren<Speedometer>(true);
        menu.hitButton = MakeButton(settings, "HitButton", round, top, new Vector2(0f, -364f), size, "Χτύπημα", 36);
        menu.hitLabel = menu.hitButton.GetComponentInChildren<TextMeshProUGUI>();
        menu.backButton = MakeButton(settings, "BackButton", round, top, new Vector2(0f, -466f), size, "Πίσω", 40);

        RectTransform info = Box(root, "InfoPanel", round, window, center, Vector2.zero, new Vector2(1640f, 1000f));
        menu.infoPanel = info.gameObject;
        MakeText(info, "Title", top, new Vector2(0f, -24f), new Vector2(1500f, 80f), 56, TextAlignmentOptions.Center,
                 "Πληροφορίες και κανόνες").fontStyle = FontStyles.Bold;
        Column(info, "LeftText", new Vector2(50f, -130f), InfoLeft());
        Column(info, "RightText", new Vector2(840f, -130f), InfoRight());
        menu.closeInfoButton = MakeButton(info, "CloseButton", round, bottom, new Vector2(0f, 30f),
                                          new Vector2(420f, 80f), "Κλείσιμο (Esc)", 38);

        shade.gameObject.SetActive(false);
        pause.gameObject.SetActive(false);
        settings.gameObject.SetActive(false);
        info.gameObject.SetActive(false);
    }

    static Button MakeButton(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size,
                             string label, float fontSize)
    {
        RectTransform rt = Box(parent, name, sprite, Color.white, anchor, position, size);
        var image = rt.GetComponent<Image>();
        image.raycastTarget = true;    // για να δέχεται κλικ

        // Το χρώμα αλλάζει όταν περνά το ποντίκι (μπλε) ή όταν είναι επιλεγμένο με τα βελάκια (πορτοκαλί).
        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Askisi2Art.Hex("34468C");
        colors.highlightedColor = Askisi2Art.Hex("4F69C6");
        colors.selectedColor = Askisi2Art.Hex("E07B00");
        colors.pressedColor = Askisi2Art.Hex("A85A00");
        button.colors = colors;

        MakeText(rt, "Label", new Vector2(0.5f, 0.5f), Vector2.zero, size, fontSize, TextAlignmentOptions.Center, label)
            .fontStyle = FontStyles.Bold;
        return button;
    }

    static void Column(Transform parent, string name, Vector2 position, string text)
    {
        TextMeshProUGUI column = MakeText(parent, name, new Vector2(0f, 1f), position, new Vector2(750f, 740f),
                                          28, TextAlignmentOptions.TopLeft, text);
        column.paragraphSpacing = 8f;
    }

    static string Heading(string title)
    {
        return "<color=#FFC928><size=120%><b>" + title + "</b></size></color>\n";
    }

    // Οι κανόνες όπως ισχύουν στον κώδικα (PlayerController, GameManager, SpawnManager). Είναι γραμμένοι
    // γενικά, ώστε να ισχύουν για όλες τις πίστες.
    static string InfoLeft()
    {
        return Heading("Στόχος") +
               "Τρέξε ως τη σημαία στο τέλος της πίστας. Η σημαία εμφανίζεται όταν γεμίσει η μπάρα «Διαδρομή».\n\n" +
               Heading("Χειρισμός") +
               "Space: άλμα (μόνο όταν πατάς σε έδαφος ή πλατφόρμα)\n" +
               "Esc: παύση ή κλείσιμο παραθύρου\n" +
               "R: ξανά η πίστα (μετά από Game Over ή τερματισμό)\n" +
               "Enter: συνέχεια μετά τον τερματισμό\n\n" +
               Heading("Εμπόδια") +
               "Πήδα πάνω από τα εμπόδια χωρίς να τα αγγίξεις. Με ένα άγγιγμα είναι αμέσως Game Over, " +
               "όσες ζωές κι αν έχεις. Στο μενού παύσης (Esc) διαλέγεις ποια θα βγαίνουν: της πίστας, παγίδες ή " +
               "τύπου Mario.\n\n" +
               Heading("Δυσκολία") +
               "Εύκολο, Κανονικό ή Δύσκολο: Esc και μετά «Ρυθμίσεις». Όσο πιο δύσκολο, τόσο πιο γρήγορα τρέχεις, " +
               "τόσο πιο πολύ ανεβαίνει η ταχύτητα με κάθε εμπόδιο και τόσο πιο πολλά εμπόδια βγαίνουν.";
    }

    static string InfoRight()
    {
        int[] coins = LevelProgress.COIN_TOTALS;
        return Heading("Εχθροί και ζωές") +
               "Κάθε επαφή με εχθρό, ακόμη και από πάνω, κοστίζει μία ζωή. Ξεκινάς με 3 σε κάθε πίστα και " +
               "στις 0 είναι Game Over. Μετά από χτύπημα δεν χάνεις άλλη για 1,2 δευτερόλεπτα. Οι ιπτάμενοι " +
               "περνούν από πάνω σου: μην πηδήξεις.\n\n" +
               Heading("Νομίσματα και πλατφόρμες") +
               "Τα μαζεύεις αγγίζοντάς τα. Στις πλατφόρμες πήδα πάνω για νομίσματα ή πέρνα από κάτω. " +
               "Κάθε πίστα έχει πάντα τα ίδια: η 1η " + coins[0] + ", η 2η " + coins[1] + ", η 3η " + coins[2] +
               " και η 4η " + coins[3] + ".\n\n" +
               Heading("Πίστες") +
               "Η 3η ανοίγει με το 75% των νομισμάτων στην 1η και το 75% στη 2η. Η 4η με το 80% σε καθεμία από " +
               "τις τρεις προηγούμενες. Μετρά η καλύτερη προσπάθεια που έφτασε στη σημαία. Αν η επόμενη είναι " +
               "κλειστή, ξαναρχίζεις από την πρώτη.\n\n" +
               Heading("Ταχύτητα") +
               "Ανεβαίνει λίγο με κάθε εμπόδιο που περνάς, ως το τέλος της πίστας. Το κοντέρ ανοίγει " +
               "από τις «Ρυθμίσεις».";
    }

    static RectTransform Box(Transform parent, string name, Sprite sprite, Color color, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        return rt;
    }

    static void Icon(Transform parent, string name, string spritePath)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.sprite = Load<Sprite>(spritePath);
        image.raycastTarget = false;
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(18f, 0f);
        rt.sizeDelta = new Vector2(52f, 52f);
    }

    static TextMeshProUGUI MakeText(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
                                float fontSize, TextAlignmentOptions alignment, string text)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;

        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = alignment;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        return tmp;
    }

    // Βοηθητικά

    public static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) Debug.LogError("Δεν βρέθηκε το " + path);
        return asset;
    }

    public static Material SaveMaterial(Material material, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // Ενημέρωση στη θέση του: όσα prefabs το χρησιμοποιούν δεν χάνουν την αναφορά.
        material.name = existing.name;
        EditorUtility.CopySerialized(material, existing);
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(material);
        return existing;
    }

    static void AddTag(string tag)
    {
        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty tags = tagManager.FindProperty("tags");
        for (int i = 0; i < tags.arraySize; i++)
            if (tags.GetArrayElementAtIndex(i).stringValue == tag) return;

        tags.InsertArrayElementAtIndex(tags.arraySize);
        tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
        tagManager.ApplyModifiedProperties();
    }
}
