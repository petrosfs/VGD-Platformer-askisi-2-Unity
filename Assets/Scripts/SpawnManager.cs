using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Μια ομάδα εμποδίων που διαλέγει ο παίκτης από το μενού παύσης.</summary>
[System.Serializable]
public class ObstacleSet
{
    public string title;
    public GameObject[] prefabs;
}

/// <summary>Ένα επίπεδο δυσκολίας που διαλέγει ο παίκτης από τις ρυθμίσεις.</summary>
[System.Serializable]
public class Difficulty
{
    public string title;
    public float speedBonus;            // προστίθεται στην αρχική ταχύτητα της πίστας
    public float kmhPerObstacle;        // πόσα km/h ανεβαίνει η ταχύτητα με κάθε εμπόδιο που περνά ο παίκτης
    public float spawnInterval;         // δευτερόλεπτα ανάμεσα σε δύο αντικείμενα

    // Πόσα στα 10 αντικείμενα είναι από κάθε είδος. Τα υπόλοιπα είναι πλατφόρμες.
    public int obstacleChance;
    public int enemyChance;             // εχθρός στο έδαφος
    public int flyerChance;             // ιπτάμενος εχθρός, μερικές φορές με νομίσματα κοντά του
    public int coinChance;              // σειρά νομισμάτων στο έδαφος
}

/// <summary>
/// Δημιουργεί εμπόδια, πλατφόρμες, εχθρούς και νομίσματα στα δεξιά της οθόνης (ερωτήματα 3, 5, 6, 7).
/// Κάθε πίστα αρχίζει με ένα από κάθε είδος (OPENING) και μετά η σειρά είναι τυχαία, αλλά με σταθερές
/// αναλογίες: τα είδη βγαίνουν από μια «σακούλα» που αδειάζει και ξαναγεμίζει (FromBag).
/// Όπως στο Εργαστήριο 5-6: InvokeRepeating για τη δημιουργία, Instantiate των prefabs και
/// ταχύτητα των αντικειμένων (MoveLeft) ανάλογα με τη δυσκολία.
/// Ένα αντικείμενο τη φορά, ώστε να μην επικαλύπτονται (π.χ. εμπόδιο κάτω από πλατφόρμα).
/// Κάθε πίστα βγάζει πάντα τον ίδιο συνολικό αριθμό νομισμάτων (LevelProgress), μοιρασμένα στη διάρκειά της.
/// Μετά από levelDuration δευτερόλεπτα σταματά και στέλνει τη σημαία τερματισμού.
/// </summary>
public class SpawnManager : MonoBehaviour
{
    [Header("Prefabs")]
    public ObstacleSet[] obstacleSets;
    public GameObject[] platformPrefabs;
    public GameObject[] enemyPrefabs;
    public GameObject flyerPrefab;
    public GameObject coinPrefab;
    public GameObject finishPrefab;

    [Header("Χρονισμός")]
    public float startDelay = 1.5f;
    [Tooltip("Διάρκεια της πίστας σε δευτερόλεπτα· μετά εμφανίζεται η σημαία τερματισμού.")]
    public float levelDuration = 50f;

    [Header("Ταχύτητα και δυσκολία (Εργαστήριο 6)")]
    public float baseSpeed = 8f;
    [Tooltip("Πολλαπλασιαστής της πίστας για το kmhPerObstacle της δυσκολίας, π.χ. με 1,5 η ταχύτητα ανεβαίνει μιάμιση φορά πιο γρήγορα.")]
    public float speedUpFactor = 1f;
    public Difficulty[] difficulties =
    {
        new Difficulty { title = "Εύκολο", speedBonus = 0f, kmhPerObstacle = 0.8f,
                         spawnInterval = 1.7f, obstacleChance = 3, enemyChance = 1, flyerChance = 1, coinChance = 2 },
        new Difficulty { title = "Κανονικό", speedBonus = 1f, kmhPerObstacle = 1f,
                         spawnInterval = 1.6f, obstacleChance = 4, enemyChance = 1, flyerChance = 2, coinChance = 1 },
        new Difficulty { title = "Δύσκολο", speedBonus = 2f, kmhPerObstacle = 1.2f,
                         spawnInterval = 1.45f, obstacleChance = 5, enemyChance = 1, flyerChance = 2, coinChance = 0 },
    };

    [Header("Θέσεις")]
    public float spawnX = 14f;
    [Tooltip("Ύψος της κάτω πλευράς των πλατφορμών. Ο παίκτης (1,6) περνά από κάτω.")]
    public float platformBottom = 2f;
    [Range(0f, 1f)] public float enemyOnPlatformChance = 0.6f;
    [Tooltip("Ύψος του ιπτάμενου εχθρού. Ο παίκτης περνά από κάτω, αλλά αν πηδήξει εκεί τον χτυπά.")]
    public float flyerHeight = 2.7f;

    /// <summary>
    /// Θέση δημιουργίας: το spawnX, ή πιο δεξιά αν το παράθυρο είναι τόσο φαρδύ που το
    /// αντικείμενο θα εμφανιζόταν μέσα στην οθόνη. Σε 16:9 ισχύει πάντα το spawnX.
    /// </summary>
    float SpawnX
    {
        get
        {
            Camera cam = Camera.main;
            return Mathf.Max(spawnX, cam.transform.position.x + cam.orthographicSize * cam.aspect + 1.5f);
        }
    }

    // Οι επιλογές αποθηκεύονται στα PlayerPrefs, ώστε να ισχύουν και στις επόμενες πίστες.
    const string SET_KEY = "ObstacleSet";
    const string DIFFICULTY_KEY = "Difficulty";
    const int DEFAULT_DIFFICULTY = 1;    // Κανονικό

    const float COIN_SPACING = 1.1f;
    const float FLYER_COINS_CHANCE = 0.5f;    // πόσο συχνά ο ιπτάμενος εχθρός έχει νομίσματα
    const int MIN_ROW = 3, MAX_ROW = 6;       // νομίσματα σε μία σειρά στο έδαφος
    const int MAX_WITHOUT_PLATFORM = 7;       // μετά από τόσα αντικείμενα η σακούλα δίνει σίγουρα πλατφόρμα
    const int COIN_MARGIN = 5;    // πόσα νομίσματα μπροστά ή πίσω από τον ρυθμό της πίστας επιτρέπονται

    /// <summary>Μία μονάδα της Unity είναι ένα μέτρο, άρα km/h = μονάδες ανά δευτερόλεπτο * 3,6.</summary>
    public const float KMH = 3.6f;

    enum Kind { Coins, Obstacle, Platform, Enemy, Flyer }

    // Η αρχή κάθε πίστας, ώστε να εμφανίζονται σίγουρα όλα τα είδη.
    static readonly Kind[] OPENING = { Kind.Coins, Kind.Obstacle, Kind.Platform, Kind.Enemy, Kind.Flyer };

    public string ObstacleSetTitle => obstacleSets[setIndex].title;
    public string DifficultyTitle => Current.title;

    Difficulty Current => difficulties[difficultyIndex];

    /// <summary>Πόσα νομίσματα έπρεπε να έχουν βγει ως τώρα, αν έβγαιναν με σταθερό ρυθμό.</summary>
    int CoinsDue => Mathf.RoundToInt(coinTotal * Mathf.Clamp01(elapsed / levelDuration));

    GameManager gameManager;
    int setIndex;
    int difficultyIndex;
    int openingIndex;    // πόσα από το OPENING έχουν βγει
    readonly List<Kind> bag = new List<Kind>();    // όσα είδη απομένουν ως το επόμενο γέμισμα
    int withoutPlatform;     // πόσα αντικείμενα βγήκαν μετά την τελευταία πλατφόρμα
    bool lastCoinsOnGround;  // πού βγήκαν τα τελευταία νομίσματα που ζήτησε ο ρυθμός
    int coinTotal;       // πόσα νομίσματα βγάζει συνολικά η πίστα
    int coinsSpawned;
    float gainedKmh;     // πόσο έχει ανέβει η ταχύτητα από τα εμπόδια ως τώρα
    float lastSpawnTime;
    float elapsed;
    bool finishSpawned;

    // Awake και όχι Start: το PauseMenu και το Speedometer διαβάζουν τις επιλογές και την ταχύτητα
    // στο δικό τους Start.
    void Awake()
    {
        gameManager = FindObjectOfType<GameManager>();
        coinTotal = LevelProgress.CoinTotal(SceneManager.GetActiveScene().name);
        setIndex = Mathf.Clamp(PlayerPrefs.GetInt(SET_KEY, 0), 0, obstacleSets.Length - 1);
        difficultyIndex = Mathf.Clamp(PlayerPrefs.GetInt(DIFFICULTY_KEY, DEFAULT_DIFFICULTY), 0, difficulties.Length - 1);
    }

    void Start()
    {
        // Σαν να είχε βγει ήδη ένα αντικείμενο, ώστε το πρώτο να έρθει μετά από startDelay.
        lastSpawnTime = Time.time + startDelay - Current.spawnInterval;
        StartSpawning();
    }

    /// <summary>
    /// Ξεκινά (ή ξαναρυθμίζει) το InvokeRepeating. Το επόμενο αντικείμενο απέχει πάντα ένα ολόκληρο
    /// spawnInterval από το προηγούμενο, ώστε μια αλλαγή δυσκολίας να μη βγάζει δύο μαζί.
    /// </summary>
    void StartSpawning()
    {
        float wait = lastSpawnTime + Current.spawnInterval - Time.time;
        CancelInvoke(nameof(SpawnNext));
        InvokeRepeating(nameof(SpawnNext), Mathf.Max(wait, 0.05f), Current.spawnInterval);
    }

    void Update()
    {
        if (!gameManager.IsRunning) return;

        elapsed += Time.deltaTime;
        gameManager.SetProgress(Mathf.Clamp01(elapsed / levelDuration));
    }

    /// <summary>
    /// Ταχύτητα με κανόνα, όπως στο Εργαστήριο 6: η αρχική της πίστας, το bonus της δυσκολίας και όσα
    /// κέρδισε ο παίκτης από τα εμπόδια. Δεν έχει όριο, οπότε ανεβαίνει ως το τέλος της πίστας.
    /// </summary>
    public float CurrentSpeed()
    {
        return baseSpeed + Current.speedBonus + gainedKmh / KMH;
    }

    /// <summary>
    /// Καλείται για κάθε εμπόδιο που περνά ο παίκτης. Αν αλλάξει η δυσκολία στη μέση της πίστας, όσα έχει ήδη
    /// κερδίσει μένουν ίδια και το νέο βήμα μετρά από το επόμενο εμπόδιο.
    /// </summary>
    public void ObstaclePassed()
    {
        gainedKmh += Current.kmhPerObstacle * speedUpFactor;
    }

    void SpawnNext()
    {
        if (!gameManager.IsRunning) return;
        lastSpawnTime = Time.time;

        if (elapsed >= levelDuration)
        {
            SpawnEnd();
            return;
        }

        bool opening = openingIndex < OPENING.Length;
        bool coinsLate = !opening && CoinsDue - coinsSpawned >= COIN_MARGIN;    // έχουν βγει λίγα ως τώρα
        Kind kind;
        if (opening) kind = OPENING[openingIndex++];
        else
        {
            kind = coinsLate ? NextCoinPlace() : FromBag();
            bag.Remove(kind);    // αν δεν έχει άλλο τέτοιο η σακούλα, δεν αλλάζει τίποτα
        }
        withoutPlatform = kind == Kind.Platform ? 0 : withoutPlatform + 1;

        switch (kind)
        {
            case Kind.Coins: SpawnGroundCoins(Random.Range(MIN_ROW, MAX_ROW + 1), SpawnX); break;
            case Kind.Obstacle: SpawnObstacle(); break;
            case Kind.Platform: SpawnPlatform(opening || !coinsLate && Random.value < enemyOnPlatformChance); break;
            case Kind.Enemy: SpawnGroundEnemy(); break;
            case Kind.Flyer: SpawnFlyer(); break;
        }
    }

    /// <summary>Το τέλος της πίστας: όσα νομίσματα έμειναν και μετά η σημαία.</summary>
    void SpawnEnd()
    {
        finishSpawned = true;
        CancelInvoke(nameof(SpawnNext));

        int left = coinTotal - coinsSpawned;
        SpawnGroundCoins(left, SpawnX);
        if (left > 0) Invoke(nameof(SpawnFinish), Current.spawnInterval);
        else SpawnFinish();
    }

    /// <summary>Εναλλάξ πάνω σε πλατφόρμα (χωρίς εχθρό) και στο έδαφος, ώστε να μην αρκεί το έδαφος.</summary>
    Kind NextCoinPlace()
    {
        lastCoinsOnGround = !lastCoinsOnGround;
        return lastCoinsOnGround ? Kind.Coins : Kind.Platform;
    }

    /// <summary>
    /// Ένα τυχαίο είδος από όσα έχει η σακούλα. Όταν αδειάσει, ξαναγεμίζει με 10 αντικείμενα στις αναλογίες της
    /// δυσκολίας, οπότε κανένα είδος δεν λείπει από τύχη.
    /// </summary>
    Kind FromBag()
    {
        if (bag.Count == 0)
        {
            Difficulty d = Current;
            AddToBag(Kind.Obstacle, d.obstacleChance);
            AddToBag(Kind.Enemy, d.enemyChance);
            AddToBag(Kind.Flyer, d.flyerChance);
            AddToBag(Kind.Coins, d.coinChance);
            AddToBag(Kind.Platform, 10 - bag.Count);
        }

        return withoutPlatform >= MAX_WITHOUT_PLATFORM ? Kind.Platform : bag[Random.Range(0, bag.Count)];
    }

    void AddToBag(Kind kind, int count)
    {
        for (int i = 0; i < count; i++) bag.Add(kind);
    }

    /// <summary>
    /// Επόμενο σετ εμποδίων, κυκλικά. Ισχύει για όσα εμπόδια εμφανιστούν από εδώ και πέρα.
    /// </summary>
    public void NextObstacleSet()
    {
        setIndex = (setIndex + 1) % obstacleSets.Length;
        PlayerPrefs.SetInt(SET_KEY, setIndex);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Επόμενο επίπεδο δυσκολίας, κυκλικά. Ισχύει αμέσως. Αν έχει τελειώσει η δημιουργία αντικειμένων
    /// και έρχεται η σημαία, αλλάζει μόνο η ταχύτητα.
    /// </summary>
    public void NextDifficulty()
    {
        difficultyIndex = (difficultyIndex + 1) % difficulties.Length;
        PlayerPrefs.SetInt(DIFFICULTY_KEY, difficultyIndex);
        PlayerPrefs.Save();
        bag.Clear();    // ξαναγεμίζει με τις νέες αναλογίες
        if (!finishSpawned) StartSpawning();
    }

    void SpawnObstacle()
    {
        GameObject[] prefabs = obstacleSets[setIndex].prefabs;
        GameObject prefab = prefabs[Random.Range(0, prefabs.Length)];
        Spawn(prefab, new Vector3(SpawnX, 0f, 0f));
    }

    void SpawnGroundEnemy()
    {
        GameObject prefab = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
        Spawn(prefab, new Vector3(SpawnX, 0f, 0f));
    }

    void SpawnGroundCoins(int count, float startX)
    {
        for (int i = 0; i < count; i++)
            SpawnCoin(new Vector3(startX + i * COIN_SPACING, 0.7f, 0f));
    }

    /// <summary>
    /// Ιπτάμενος εχθρός. Τις μισές φορές έχει στο έδαφος 2 έως 6 νομίσματα, που αρχίζουν έως δύο θέσεις πριν ή
    /// μετά από αυτόν, ώστε να μην είναι πάντα από κάτω του.
    /// </summary>
    void SpawnFlyer()
    {
        float flyerX = SpawnX + 2 * COIN_SPACING;
        Spawn(flyerPrefab, new Vector3(flyerX, flyerHeight, 0f));

        if (Random.value < FLYER_COINS_CHANCE)
            SpawnGroundCoins(Random.Range(2, 7), flyerX + Random.Range(-2, 3) * COIN_SPACING);
    }

    void SpawnPlatform(bool hasEnemy)
    {
        GameObject prefab = platformPrefabs[Random.Range(0, platformPrefabs.Length)];

        // Το πλάτος και το πάχος της πλατφόρμας από τον Box Collider της.
        BoxCollider box = prefab.GetComponent<BoxCollider>();
        float width = box.size.x;
        float top = platformBottom + box.size.y;
        float centerX = SpawnX + width / 2f;

        Spawn(prefab, new Vector3(centerX, platformBottom, 0f));

        // Εχθρός στη δεξιά άκρη της πλατφόρμας, ώστε ο παίκτης να μπορεί να προσγειωθεί αριστερά του.
        float enemyX = centerX + width / 2f - 0.7f;
        if (hasEnemy)
        {
            GameObject enemy = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
            Spawn(enemy, new Vector3(enemyX, top, 0f));
        }

        // Νομίσματα πάνω στην πλατφόρμα, εκτός από τη θέση του εχθρού.
        for (float x = centerX - width / 2f + 0.5f; x < centerX + width / 2f; x += 1f)
        {
            if (hasEnemy && Mathf.Abs(x - enemyX) < 1f) continue;
            SpawnCoin(new Vector3(x, top + 0.7f, 0f));
        }
    }

    /// <summary>Δεν βγάζει νόμισμα αν έχουν ήδη βγει πολλά ως τώρα ή αν βγήκαν όλα της πίστας.</summary>
    void SpawnCoin(Vector3 position)
    {
        if (coinsSpawned >= Mathf.Min(CoinsDue + COIN_MARGIN, coinTotal)) return;
        coinsSpawned++;
        Spawn(coinPrefab, position);
    }

    void SpawnFinish()
    {
        if (!gameManager.IsRunning) return;
        Spawn(finishPrefab, new Vector3(SpawnX, 0f, 0f));
    }

    /// <summary>
    /// Instantiate. Το MoveLeft παίρνει από εδώ την τρέχουσα ταχύτητα, ίδια με του εδάφους, ώστε τα
    /// αντικείμενα να μη γλιστρούν πάνω του όταν ανεβαίνει η δυσκολία.
    /// </summary>
    void Spawn(GameObject prefab, Vector3 position)
    {
        GameObject obj = Instantiate(prefab, position, prefab.transform.rotation);
        MoveLeft moveLeft = obj.GetComponent<MoveLeft>();
        if (moveLeft != null) moveLeft.spawner = this;
    }
}
