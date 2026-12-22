using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Editor script που φτιάχνει τα prefabs, τους Animator Controllers και τις δύο σκηνές του παιχνιδιού.
/// Εκτελείται από το μενού Askisi2 → Build All Levels.
///
/// Γιατί με script: οι δύο πίστες έχουν ακριβώς την ίδια λειτουργικότητα και αλλάζει μόνο το
/// εικαστικό (bonus 2). Με ένα script η λογική είναι κοινή και αλλάζει μόνο το «θέμα» (Theme).
/// Όλα τα μοντέλα, οι ήχοι και τα backgrounds είναι δωρεάν (CC0) από τον φάκελο Assets/ThirdParty
/// (βλ. CREDITS.md). Δεν χρησιμοποιείται τίποτα από το έτοιμο παράδειγμα του εργαστηρίου.
/// </summary>
public static class Askisi2Builder
{
    // Διαδρομές
    const string QT = "Assets/ThirdParty/Quaternius/";
    const string BG = "Assets/ThirdParty/Backgrounds/";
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
    const float ENEMY_HEIGHT = 1.1f;
    const float OBSTACLE_HEIGHT = 1.0f;
    const float OBSTACLE_MAX_WIDTH = 1.4f;
    const float COIN_HEIGHT = 0.7f;
    const float CAMERA_SIZE = 5.5f;              // ορθογραφική κάμερα: μισό ύψος της εικόνας
    static readonly Vector3 CAMERA_POS = new Vector3(0f, 3f, -10f);
    const float VIEW_HALF_WIDTH = 9.8f;          // μισό πλάτος για 16:9 (5.5 * 16 / 9)
    const float WIDE_HALF_WIDTH = CAMERA_SIZE * 5f;   // φόντο και έδαφος καλύπτουν παράθυρα έως 5:1

    // Οι μοντέλα του Quaternius κοιτάζουν προς +Z. Ο παίκτης στρίβει προς τα δεξιά (+X),
    // οι εχθροί προς τα αριστερά (-X), δηλαδή προς τον παίκτη.
    // Για να ξεχωρίζουν τα εμπόδια από το φόντο
    const float OUTLINE_WIDTH = 0.07f;                          // πάχος περιγράμματος σε μονάδες
    static readonly Color OUTLINE_COLOR = new Color(1f, 0.82f, 0.12f);

    const float PLAYER_YAW = 90f;
    const float ENEMY_YAW = -90f;

    static readonly string[] LOOPING_CLIPS = { "Run", "Idle", "Walk", "Jump_Idle", "Flying", "Dance" };

    class EnemyType
    {
        public string model;
        public string idleClip;   // η κίνηση που παίζει συνέχεια (περπάτημα ή πέταγμα)
        public float hover;       // ύψος πάνω από την επιφάνεια (για όσους πετούν)
    }

    // Το «θέμα» κάθε πίστας: ό,τι αλλάζει από πίστα σε πίστα (bonus 2).
    class Theme
    {
        public string sceneName;
        public string title;
        public string nextScene;
        public bool isLast;
        public string background;
        public Color sky;
        public Color haze;        // ημιδιαφανές πέπλο μπροστά από το φόντο (alpha = ένταση)
        public Color ground;
        public Color sun;
        public Color ambient;
        public string platformBlock;
        public string[] obstacles;
        public EnemyType[] enemies;
        public string music;
        public float baseSpeed;
        public float duration;
    }

    static readonly Theme[] THEMES =
    {
        new Theme
        {
            sceneName = "Level1", title = "Level 1: Λόφοι", nextScene = "Level2", isLast = false,
            background = BG + "Level1_Hills/scenery_complete.png",
            haze = new Color(0.93f, 0.85f, 0.78f, 0.4f),
            sky = new Color(0.93f, 0.85f, 0.78f), ground = new Color(0.17f, 0.12f, 0.11f),
            sun = new Color(1f, 0.92f, 0.8f), ambient = new Color(0.55f, 0.52f, 0.5f),
            platformBlock = QT + "Cubes/Cube_Grass_Single.fbx",
            obstacles = new[] { QT + "Nature/Rock_1.fbx", QT + "Nature/Rock_2.fbx", QT + "Nature/Bush.fbx", QT + "Level and Mechanics/Spikes.fbx" },
            enemies = new[]
            {
                new EnemyType { model = QT + "Enemies/Enemy.fbx", idleClip = "Walk" },
                new EnemyType { model = QT + "Enemies/Crab.fbx", idleClip = "Walk" },
            },
            music = MUSIC + "Level1_flowerbed_fields.ogg",
            baseSpeed = 7f, duration = 50f,
        },
        new Theme
        {
            sceneName = "Level2", title = "Level 2: Πόλη", nextScene = "Level1", isLast = true,
            background = BG + "Level2_City/Background city Seamless.png",
            haze = new Color(0.72f, 0.78f, 0.9f, 0.35f),
            sky = new Color(0.25f, 0.27f, 0.32f), ground = new Color(0.22f, 0.22f, 0.24f),
            sun = new Color(0.8f, 0.85f, 1f), ambient = new Color(0.45f, 0.47f, 0.55f),
            platformBlock = QT + "Cubes/Cube_Bricks.fbx",
            obstacles = new[] { QT + "Cubes/Cube_Crate.fbx", QT + "Level and Mechanics/Hazard_Cylinder.fbx", QT + "Level and Mechanics/Bomb.fbx", QT + "Cubes/Cube_Spikes.fbx" },
            enemies = new[]
            {
                new EnemyType { model = QT + "Enemies/Skull.fbx", idleClip = "Walk" },
                new EnemyType { model = QT + "Enemies/Bee.fbx", idleClip = "Flying", hover = 0.4f },
            },
            music = MUSIC + "Level2_overworld_theme.ogg",
            baseSpeed = 8f, duration = 60f,
        },
    };

    // ---------------------------------------------------------------------------------------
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
        Debug.Log("Askisi2: δημιουργήθηκαν " + buildScenes.Count + " σκηνές (Level1, Level2).");
    }

    static void OnTmpImported(string packageName)
    {
        AssetDatabase.importPackageCompleted -= OnTmpImported;
        EditorApplication.delayCall += BuildAll;
    }

    // ---------------------------------------------------------------------------------------
    // Ρυθμίσεις εισαγωγής (μοντέλα, εικόνες)

    static void ConfigureImports()
    {
        // Animations που επαναλαμβάνονται (Loop Time) για τον παίκτη και τους εχθρούς.
        ConfigureAnimatedModel(CHARACTER);
        foreach (Theme theme in THEMES)
            foreach (EnemyType enemy in theme.enemies)
                ConfigureAnimatedModel(enemy.model);

        // Τα backgrounds επαναλαμβάνονται οριζόντια (Wrap Mode = Repeat) σε πλήρη ανάλυση.
        foreach (Theme theme in THEMES)
        {
            var importer = AssetImporter.GetAtPath(theme.background) as TextureImporter;
            if (importer == null) { Debug.LogError("Δεν βρέθηκε το background " + theme.background); continue; }
            importer.textureType = TextureImporterType.Default;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 4096;
            importer.SaveAndReimport();
        }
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

    // ---------------------------------------------------------------------------------------
    // Animator Controllers (ερωτήματα 4 και 8)

    /// <summary>
    /// Run (αρχική) → Jump (Jump_trig) → InAir → Land (Grounded_b) → Run.
    /// Run → InAir όταν χάσει το έδαφος (π.χ. πέφτει από πλατφόρμα).
    /// Any State → Hit (Hit_trig, bonus 1) και Any State → Death (Death_b).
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
        sm.defaultState = run;

        // Άλμα
        AddTransition(run, jump, 0.05f).AddCondition(AnimatorConditionMode.If, 0, "Jump_trig");
        AddTransition(land, jump, 0.05f).AddCondition(AnimatorConditionMode.If, 0, "Jump_trig");
        AddTransition(jump, inAir, 0.1f, 0.85f);
        AddTransition(jump, land, 0.05f).AddCondition(AnimatorConditionMode.If, 0, "Grounded_b");
        AddTransition(inAir, land, 0.05f).AddCondition(AnimatorConditionMode.If, 0, "Grounded_b");
        AddTransition(land, run, 0.1f, 0.6f);

        // Πτώση από πλατφόρμα χωρίς άλμα
        AddTransition(run, inAir, 0.1f).AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded_b");

        // Χτύπημα από εχθρό (δεν διακόπτει τον θάνατο)
        AnimatorStateTransition toHit = sm.AddAnyStateTransition(hit);
        toHit.hasExitTime = false;
        toHit.duration = 0.05f;
        toHit.canTransitionToSelf = false;
        toHit.AddCondition(AnimatorConditionMode.If, 0, "Hit_trig");
        toHit.AddCondition(AnimatorConditionMode.IfNot, 0, "Death_b");
        AddTransition(hit, run, 0.1f, 0.8f).AddCondition(AnimatorConditionMode.If, 0, "Grounded_b");
        AddTransition(hit, inAir, 0.1f, 0.8f).AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded_b");

        // Θάνατος: το clip δεν επαναλαμβάνεται και η κατάσταση δεν έχει έξοδο,
        // οπότε ο παίκτης μένει πεσμένος στο τελευταίο καρέ.
        AnimatorStateTransition toDeath = sm.AddAnyStateTransition(death);
        toDeath.hasExitTime = false;
        toDeath.duration = 0.1f;
        toDeath.canTransitionToSelf = false;
        toDeath.AddCondition(AnimatorConditionMode.If, 0, "Death_b");

        EditorUtility.SetDirty(ac);
        return ac;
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

    // ---------------------------------------------------------------------------------------
    // Prefabs

    static GameObject CreateCoinPrefab()
    {
        var root = new GameObject("Coin");
        root.tag = "Coin";
        GameObject model = AddModel(root, COIN, COIN_HEIGHT, 10f, 0f);
        model.transform.localPosition += Vector3.down * COIN_HEIGHT / 2f;   // κέντρο στο σημείο του root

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
        AddModel(root, FLAG, 3f, 10f, 0f);

        // Ψηλός trigger: ο παίκτης τον ακουμπά είτε τρέχει είτε πηδά.
        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 5f, 0f);
        trigger.size = new Vector3(1f, 10f, 3f);

        var move = root.AddComponent<MoveLeft>();
        move.destroyOutOfBounds = false;
        return SavePrefab(root, "Finish");
    }

    static GameObject CreateObstaclePrefab(string modelPath, string prefix)
    {
        string name = prefix + "_Obstacle_" + Path.GetFileNameWithoutExtension(modelPath);
        var root = new GameObject(name);
        root.tag = "Obstacle";
        GameObject model = AddModel(root, modelPath, OBSTACLE_HEIGHT, OBSTACLE_MAX_WIDTH, 0f);

        // Λίγο μικρότερος collider από το μοντέλο, ώστε οι οριακές επαφές να μη «σκοτώνουν».
        Bounds b = LocalBounds(root, model);
        var box = root.AddComponent<BoxCollider>();
        box.center = b.center;
        box.size = Vector3.Scale(b.size, new Vector3(0.85f, 0.9f, 1f));

        AddOutline(root, model, b.size.z);

        AddKinematicBody(root);
        root.AddComponent<MoveLeft>().countAsObstacle = true;
        return SavePrefab(root, name);
    }

    /// <summary>
    /// Έντονο περίγραμμα γύρω από το εμπόδιο: 8 αντίγραφα του μοντέλου σε ένα χρώμα χωρίς φωτισμό,
    /// λίγο μετατοπισμένα προς κάθε κατεύθυνση και πίσω από το κανονικό μοντέλο. Η κάμερα είναι
    /// ορθογραφική, οπότε από τα αντίγραφα φαίνεται μόνο ό,τι προεξέχει γύρω γύρω.
    /// Έχουν μόνο renderer (όχι collider), άρα δεν αλλάζουν τις συγκρούσεις.
    /// </summary>
    static void AddOutline(GameObject root, GameObject model, float depth)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MATERIALS + "Obstacle_Outline.mat");

        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>())
        {
            Transform source = filter.transform;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                var copy = new GameObject("Outline");
                copy.transform.SetPositionAndRotation(
                    source.position + new Vector3(Mathf.Cos(angle) * OUTLINE_WIDTH, Mathf.Sin(angle) * OUTLINE_WIDTH, depth + 0.1f),
                    source.rotation);
                copy.transform.localScale = source.lossyScale;
                copy.transform.SetParent(root.transform, true);

                copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var renderer = copy.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = Enumerable.Repeat(material, filter.sharedMesh.subMeshCount).ToArray();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }
    }

    static GameObject CreatePlatformPrefab(string blockPath, int blocks, string prefix)
    {
        string name = prefix + "_Platform_" + blocks;
        var root = new GameObject(name);
        root.tag = "Ground";

        // Κύβοι 1x1x1 δίπλα-δίπλα. Το root είναι στο κέντρο της κάτω πλευράς.
        for (int i = 0; i < blocks; i++)
        {
            GameObject block = AddModel(root, blockPath, 1f, 1f, 0f);
            block.transform.localPosition += new Vector3(i - (blocks - 1) / 2f, 0f, 0f);
        }

        var box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.5f, 0f);
        box.size = new Vector3(blocks, 1f, 1f);

        AddKinematicBody(root);
        root.AddComponent<MoveLeft>();
        return SavePrefab(root, name);
    }

    static GameObject CreateEnemyPrefab(EnemyType type, string prefix)
    {
        string name = prefix + "_Enemy_" + Path.GetFileNameWithoutExtension(type.model);
        var root = new GameObject(name);
        root.tag = "Enemy";
        GameObject model = AddModel(root, type.model, ENEMY_HEIGHT, ENEMY_HEIGHT * 1.3f, ENEMY_YAW);
        model.transform.localPosition += Vector3.up * type.hover;

        Animator animator = model.GetComponent<Animator>();
        if (animator == null) animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = CreateEnemyController(type);
        animator.applyRootMotion = false;

        Bounds b = LocalBounds(root, model);
        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = b.center;
        trigger.size = b.size * 0.8f;

        root.AddComponent<MoveLeft>().countAsObstacle = true;
        root.AddComponent<Enemy>();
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

    // ---------------------------------------------------------------------------------------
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

    // ---------------------------------------------------------------------------------------
    // Σκηνή

    static string BuildLevel(Theme theme, AnimatorController playerController, GameObject coin, GameObject finish)
    {
        string prefix = theme.sceneName;

        // Κοινό υλικό για το περίγραμμα των εμποδίων και στις δύο πίστες: δημιουργείται μία φορά,
        // γιατί αν αντικαθιστόταν, τα prefabs της προηγούμενης πίστας θα έμεναν χωρίς υλικό.
        var outline = AssetDatabase.LoadAssetAtPath<Material>(MATERIALS + "Obstacle_Outline.mat");
        if (outline == null)
            SaveMaterial(new Material(Shader.Find("Unlit/Color")) { color = OUTLINE_COLOR }, MATERIALS + "Obstacle_Outline.mat");
        else
        {
            outline.color = OUTLINE_COLOR;
            EditorUtility.SetDirty(outline);
        }

        // Prefabs που αλλάζουν ανά πίστα (bonus 2: διαφορετικό εικαστικό)
        GameObject[] obstacles = theme.obstacles.Select(o => CreateObstaclePrefab(o, prefix)).ToArray();
        GameObject[] platforms = { CreatePlatformPrefab(theme.platformBlock, 3, prefix),
                                   CreatePlatformPrefab(theme.platformBlock, 4, prefix),
                                   CreatePlatformPrefab(theme.platformBlock, 5, prefix) };
        GameObject[] enemies = theme.enemies.Select(e => CreateEnemyPrefab(e, prefix)).ToArray();

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        CreateLighting(theme);
        CreateCamera(theme, out AudioSource music);
        CreateBackground(theme);
        CreateGround(theme);
        GameObject player = CreatePlayer(playerController);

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
        CreateUI(manager);

        // SpawnManager
        var spawner = new GameObject("SpawnManager").AddComponent<SpawnManager>();
        spawner.obstaclePrefabs = obstacles;
        spawner.platformPrefabs = platforms;
        spawner.enemyPrefabs = enemies;
        spawner.coinPrefab = coin;
        spawner.finishPrefab = finish;
        spawner.baseSpeed = theme.baseSpeed;
        spawner.levelDuration = theme.duration;
        spawner.spawnX = VIEW_HALF_WIDTH + 4f;

        string path = SCENES + theme.sceneName + ".unity";
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
        return path;
    }

    static void CreateLighting(Theme theme)
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = theme.ambient;

        var light = new GameObject("Directional Light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = theme.sun;
        light.intensity = 1.1f;
        light.shadows = LightShadows.Soft;
        light.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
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
    /// Ερώτημα 2: quad με την εικόνα πολλές φορές στη σειρά (tiling στον X), πίσω από τη δράση.
    /// Κινείται αργά προς τα αριστερά (MoveLeft) και επιστρέφει όταν διανύσει ένα αντίγραφο (RepeatBackground).
    /// Τα αντίγραφα φτάνουν ώστε να μη φαίνεται κενό ακόμη και σε πολύ φαρδύ παράθυρο.
    /// </summary>
    static void CreateBackground(Theme theme)
    {
        var texture = Load<Texture2D>(theme.background);
        float aspect = texture != null ? (float)texture.width / texture.height : 16f / 9f;

        // Το ένα αντίγραφο πρέπει να είναι τουλάχιστον όσο φαρδύ είναι η οθόνη (+ λίγο περιθώριο).
        float height = Mathf.Max(CAMERA_SIZE * 2f + 1f, (2f * VIEW_HALF_WIDTH + 1f) / aspect);
        float copyWidth = height * aspect;

        // Πόσα ολόκληρα αντίγραφα χρειάζονται αριστερά της οθόνης 16:9 και πόσα συνολικά,
        // ώστε να καλύπτεται όλο το πλάτος και όταν το φόντο έχει μετακινηθεί κατά ένα αντίγραφο.
        int leftCopies = Mathf.CeilToInt((WIDE_HALF_WIDTH - VIEW_HALF_WIDTH) / copyWidth);
        float left = -VIEW_HALF_WIDTH - 0.5f - leftCopies * copyWidth;
        int copies = Mathf.CeilToInt((WIDE_HALF_WIDTH + 0.5f - left) / copyWidth) + 1;

        var material = new Material(Shader.Find("Unlit/Texture"));
        material.mainTexture = texture;
        material.mainTextureScale = new Vector2(copies, 1f);
        SaveMaterial(material, MATERIALS + "Background_" + theme.sceneName + ".mat");

        GameObject bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        bg.name = "Background";
        Object.DestroyImmediate(bg.GetComponent<MeshCollider>());
        var box = bg.AddComponent<BoxCollider>();
        box.isTrigger = true;
        bg.GetComponent<Renderer>().sharedMaterial = material;
        bg.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Το αριστερό άκρο του quad είναι στο left· σε οθόνη 16:9 η εικόνα ξεκινά όπως πριν.
        float bottom = CAMERA_POS.y - CAMERA_SIZE;
        bg.transform.position = new Vector3(left + copyWidth * copies / 2f, bottom + height / 2f, 20f);
        bg.transform.localScale = new Vector3(copyWidth * copies, height, 1f);

        var move = bg.AddComponent<MoveLeft>();
        move.speed = 2.5f;                  // πιο αργά από τα εμπόδια: αίσθηση βάθους
        move.destroyOutOfBounds = false;
        bg.AddComponent<RepeatBackground>().copies = copies;

        CreateHaze(theme, height, bottom);
    }

    /// <summary>
    /// Ημιδιαφανές πέπλο ανάμεσα στο φόντο και στη δράση. Το φόντο «σβήνει» λίγο και δείχνει πιο
    /// μακριά, ώστε ο παίκτης, τα εμπόδια και οι εχθροί να ξεχωρίζουν καθαρά.
    /// </summary>
    static void CreateHaze(Theme theme, float height, float bottom)
    {
        var material = new Material(Shader.Find("Sprites/Default")) { color = theme.haze };
        SaveMaterial(material, MATERIALS + "Haze_" + theme.sceneName + ".mat");

        GameObject haze = GameObject.CreatePrimitive(PrimitiveType.Quad);
        haze.name = "BackgroundHaze";
        Object.DestroyImmediate(haze.GetComponent<MeshCollider>());
        haze.GetComponent<Renderer>().sharedMaterial = material;
        haze.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        haze.transform.position = new Vector3(0f, bottom + height / 2f, 15f);
        haze.transform.localScale = new Vector3(WIDE_HALF_WIDTH * 2f + 2f, height, 1f);
    }

    static void CreateGround(Theme theme)
    {
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Ground";
        ground.tag = "Ground";
        ground.transform.position = new Vector3(0f, -1.5f, 0f);       // η πάνω πλευρά στο y = 0
        ground.transform.localScale = new Vector3(WIDE_HALF_WIDTH * 2f + 1f, 3f, 3f);

        var material = new Material(Shader.Find("Standard"));
        material.color = theme.ground;
        material.SetFloat("_Glossiness", 0.1f);
        SaveMaterial(material, MATERIALS + "Ground_" + theme.sceneName + ".mat");
        ground.GetComponent<Renderer>().sharedMaterial = material;
    }

    static GameObject CreatePlayer(AnimatorController controller)
    {
        var player = new GameObject("Player");
        player.tag = "Player";
        player.transform.position = new Vector3(PLAYER_X, 0f, 0f);

        GameObject model = AddModel(player, CHARACTER, PLAYER_HEIGHT, 2f, PLAYER_YAW);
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
        pc.jumpSound = Load<AudioClip>(SFX + "Jump.wav");
        pc.coinSound = Load<AudioClip>(SFX + "Coin.wav");
        pc.enemyHitSound = Load<AudioClip>(SFX + "Hit.wav");
        pc.crashSound = Load<AudioClip>(SFX + "Explosion.wav");
        pc.dirtParticle = CreateDirtParticle(player.transform);
        pc.explosionParticle = CreateExplosionParticle(player.transform);
        return player;
    }

    // Σκόνη στα πόδια όσο τρέχει (Εργαστήριο 5). Play On Awake κλειστό· την ελέγχει ο κώδικας.
    static ParticleSystem CreateDirtParticle(Transform parent)
    {
        ParticleSystem ps = NewParticleSystem("DirtParticle", parent, new Vector3(-0.3f, 0.05f, 0f));
        var main = ps.main;
        main.loop = true;
        main.startLifetime = 0.5f;
        main.startSpeed = 2f;
        main.startSize = 0.2f;
        main.startColor = new Color(0.45f, 0.35f, 0.25f, 0.8f);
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

    // Έκρηξη στη σύγκρουση με εμπόδιο
    static ParticleSystem CreateExplosionParticle(Transform parent)
    {
        ParticleSystem ps = NewParticleSystem("ExplosionParticle", parent, new Vector3(0.4f, 0.8f, 0f));
        var main = ps.main;
        main.loop = false;
        main.duration = 0.5f;
        main.startLifetime = 0.6f;
        main.startSpeed = 5f;
        main.startSize = 0.5f;
        main.startColor = new Color(1f, 0.55f, 0.15f);
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)40) });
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

    // ---------------------------------------------------------------------------------------
    // UI (TextMeshPro, Εργαστήριο 9)

    static void CreateUI(GameManager manager)
    {
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        Transform root = canvasGo.transform;

        // Σκούρα λωρίδα πάνω, ώστε τα κείμενα να διαβάζονται σε κάθε background.
        RectTransform bar = Panel(root, "TopBar", new Color(0f, 0f, 0f, 0.45f));
        bar.anchorMin = new Vector2(0f, 1f);
        bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(0.5f, 1f);
        bar.sizeDelta = new Vector2(0f, 80f);
        bar.anchoredPosition = Vector2.zero;

        manager.coinsText = MakeText(bar, "CoinsText", new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(500f, 70f),
                                 44, TextAlignmentOptions.MidlineLeft, "Νομίσματα: 0");
        manager.progressText = MakeText(bar, "ProgressText", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 70f),
                                    40, TextAlignmentOptions.Center, "");
        manager.livesText = MakeText(bar, "LivesText", new Vector2(1f, 0.5f), new Vector2(-30f, 0f), new Vector2(400f, 70f),
                                 44, TextAlignmentOptions.MidlineRight, "Ζωές: 3");

        // Μήνυμα συλλογής νομίσματος ή απώλειας ζωής (ερώτημα 6)
        manager.messageText = MakeText(root, "MessageText", new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(1200f, 80f),
                                   52, TextAlignmentOptions.Center, "");
        manager.messageText.color = new Color(1f, 0.85f, 0.25f);

        // Οδηγίες χειρισμού κάτω
        TextMeshProUGUI help = MakeText(root, "ControlsText", new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(1600f, 50f),
                                    30, TextAlignmentOptions.Center, "Space: άλμα    R: επανεκκίνηση (μετά το τέλος)    Enter: επόμενη πίστα");
        help.color = new Color(1f, 1f, 1f, 0.8f);

        // Πάνελ τέλους (Game Over ή τερματισμός), κρυφό στην αρχή
        RectTransform end = Panel(root, "EndPanel", new Color(0f, 0f, 0f, 0.7f));
        end.anchorMin = end.anchorMax = end.pivot = new Vector2(0.5f, 0.5f);
        end.sizeDelta = new Vector2(1100f, 450f);
        manager.endPanel = end.gameObject;
        manager.endText = MakeText(end, "EndText", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1050f, 420f),
                               110, TextAlignmentOptions.Center, "");
        manager.endText.fontStyle = FontStyles.Bold;
    }

    static RectTransform Panel(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        return (RectTransform)go.transform;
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

    // ---------------------------------------------------------------------------------------
    // Βοηθητικά

    static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) Debug.LogError("Δεν βρέθηκε το " + path);
        return asset;
    }

    static void SaveMaterial(Material material, string path)
    {
        AssetDatabase.DeleteAsset(path);   // σε νέο build αντικαθίσταται
        AssetDatabase.CreateAsset(material, path);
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
