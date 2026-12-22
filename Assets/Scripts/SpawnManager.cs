using UnityEngine;

/// <summary>
/// Δημιουργεί εμπόδια, πλατφόρμες, εχθρούς και νομίσματα στα δεξιά της οθόνης (ερωτήματα 3, 5, 6, 7).
/// Όπως στο Εργαστήριο 5-6: InvokeRepeating για τη δημιουργία, Instantiate των prefabs και
/// ρύθμιση της ταχύτητας του MoveLeft κάθε νέου αντικειμένου ανάλογα με τη δυσκολία.
/// Ένα αντικείμενο τη φορά, ώστε να μην επικαλύπτονται (π.χ. εμπόδιο κάτω από πλατφόρμα).
/// Μετά από levelDuration δευτερόλεπτα σταματά και στέλνει τη σημαία τερματισμού.
/// </summary>
public class SpawnManager : MonoBehaviour
{
    [Header("Prefabs")]
    public GameObject[] obstaclePrefabs;
    public GameObject[] platformPrefabs;
    public GameObject[] enemyPrefabs;
    public GameObject coinPrefab;
    public GameObject finishPrefab;

    [Header("Χρονισμός")]
    public float startDelay = 1.5f;
    public float spawnInterval = 1.7f;
    [Tooltip("Διάρκεια της πίστας σε δευτερόλεπτα· μετά εμφανίζεται η σημαία τερματισμού.")]
    public float levelDuration = 50f;

    [Header("Ταχύτητα και δυσκολία (Εργαστήριο 6)")]
    public float baseSpeed = 7f;
    public float speedStep = 0.6f;
    public int obstaclesPerLevelUp = 4;
    public float maxSpeed = 11f;

    [Header("Θέσεις")]
    public float spawnX = 14f;
    [Tooltip("Ύψος της κάτω πλευράς των πλατφορμών. Ο παίκτης (1,6) περνά από κάτω.")]
    public float platformBottom = 2f;
    [Range(0f, 1f)] public float enemyOnPlatformChance = 0.6f;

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

    GameManager gameManager;
    float elapsed;
    bool finishSpawned;

    void Start()
    {
        gameManager = FindObjectOfType<GameManager>();
        InvokeRepeating(nameof(SpawnNext), startDelay, spawnInterval);
    }

    void Update()
    {
        if (!gameManager.IsRunning) return;

        elapsed += Time.deltaTime;
        gameManager.SetProgress(Mathf.Clamp01(elapsed / levelDuration));

        if (!finishSpawned && elapsed >= levelDuration)
        {
            finishSpawned = true;
            CancelInvoke(nameof(SpawnNext));
            Invoke(nameof(SpawnFinish), spawnInterval);   // κενό διάστημα πριν από τη σημαία
        }
    }

    /// <summary>
    /// Ταχύτητα με κανόνα, όπως στο Εργαστήριο 6: ανά obstaclesPerLevelUp εμπόδια που περνά
    /// ο παίκτης, το επίπεδο δυσκολίας ανεβαίνει κατά 1 (ακέραια διαίρεση).
    /// </summary>
    public float CurrentSpeed()
    {
        int difficultyLevel = gameManager.ObstaclesPassed / obstaclesPerLevelUp;
        return Mathf.Min(baseSpeed + difficultyLevel * speedStep, maxSpeed);
    }

    void SpawnNext()
    {
        if (!gameManager.IsRunning) return;

        int choice = Random.Range(0, 10);
        if (choice < 3) SpawnObstacle();
        else if (choice < 4) SpawnGroundEnemy();
        else if (choice < 8) SpawnPlatform();
        else SpawnGroundCoins();
    }

    void SpawnObstacle()
    {
        GameObject prefab = obstaclePrefabs[Random.Range(0, obstaclePrefabs.Length)];
        Spawn(prefab, new Vector3(SpawnX, 0f, 0f));
    }

    void SpawnGroundEnemy()
    {
        GameObject prefab = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
        Spawn(prefab, new Vector3(SpawnX, 0f, 0f));
    }

    void SpawnGroundCoins()
    {
        int count = Random.Range(3, 6);
        float startX = SpawnX;
        for (int i = 0; i < count; i++)
            Spawn(coinPrefab, new Vector3(startX + i * 1.1f, 0.7f, 0f));
    }

    void SpawnPlatform()
    {
        GameObject prefab = platformPrefabs[Random.Range(0, platformPrefabs.Length)];

        // Το πλάτος και το πάχος της πλατφόρμας από τον Box Collider της.
        BoxCollider box = prefab.GetComponent<BoxCollider>();
        float width = box.size.x;
        float top = platformBottom + box.size.y;
        float centerX = SpawnX + width / 2f;

        Spawn(prefab, new Vector3(centerX, platformBottom, 0f));

        // Εχθρός στη δεξιά άκρη της πλατφόρμας, ώστε ο παίκτης να μπορεί να προσγειωθεί αριστερά του.
        bool hasEnemy = Random.value < enemyOnPlatformChance;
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
            Spawn(coinPrefab, new Vector3(x, top + 0.7f, 0f));
        }
    }

    void SpawnFinish()
    {
        if (!gameManager.IsRunning) return;
        Spawn(finishPrefab, new Vector3(SpawnX, 0f, 0f));
    }

    /// <summary>Instantiate και ρύθμιση της ταχύτητας του MoveLeft του νέου αντικειμένου.</summary>
    void Spawn(GameObject prefab, Vector3 position)
    {
        GameObject obj = Instantiate(prefab, position, prefab.transform.rotation);
        MoveLeft moveLeft = obj.GetComponent<MoveLeft>();
        if (moveLeft != null) moveLeft.speed = CurrentSpeed();
    }
}
