using UnityEngine;

/// <summary>
/// Κινεί το αντικείμενο προς τα αριστερά, δηλαδή προς τον παίκτη (ερωτήματα 2 και 3).
/// Ο παίκτης μένει σταθερός στον άξονα X· κινούνται ο κόσμος γύρω του (background, πλατφόρμες,
/// εμπόδια, εχθροί, νομίσματα), όπως στο παράδειγμα του Εργαστηρίου 5.
/// </summary>
public class MoveLeft : MonoBehaviour
{
    [Tooltip("Ταχύτητα σε μονάδες ανά δευτερόλεπτο.")]
    public float speed = 7f;

    [Tooltip("Αν υπάρχει, η ταχύτητα έρχεται από εδώ και ανεβαίνει με τη δυσκολία (όχι για το background).")]
    public SpawnManager spawner;

    [Tooltip("Αν καταστρέφεται όταν βγει από την οθόνη αριστερά (όχι για το background).")]
    public bool destroyOutOfBounds = true;

    [Tooltip("Μετράει ως εμπόδιο που πέρασε ο παίκτης (για την αύξηση της δυσκολίας).")]
    public bool countAsObstacle = false;

    const float LEFT_BOUND = -16f;   // λίγο έξω από το αριστερό άκρο της κάμερας (16:9)

    GameManager gameManager;
    bool counted;

    void Start()
    {
        gameManager = FindObjectOfType<GameManager>();
    }

    void Update()
    {
        // Μετά το Game Over ή τον τερματισμό όλα σταματούν.
        if (gameManager != null && !gameManager.IsRunning) return;

        if (spawner != null) speed = spawner.CurrentSpeed();

        // Space.World: η κίνηση γίνεται πάντα στον άξονα X του κόσμου, ακόμα κι αν το αντικείμενο έχει περιστροφή.
        transform.Translate(Vector3.left * speed * Time.deltaTime, Space.World);

        // Μόλις το εμπόδιο περάσει πίσω από τον παίκτη, το μετράμε μία φορά.
        if (countAsObstacle && !counted && gameManager != null && transform.position.x < gameManager.PlayerX)
        {
            counted = true;
            gameManager.ObstaclePassed();
        }

        if (destroyOutOfBounds && transform.position.x < LeftBound())
            Destroy(gameObject);
    }

    /// <summary>Σε πολύ φαρδύ παράθυρο το όριο πάει πιο αριστερά, ώστε να μη χάνεται κάτι ορατό.</summary>
    float LeftBound()
    {
        Camera cam = Camera.main;
        // Περιθώριο 3: η μισή από τη φαρδύτερη πλατφόρμα και λίγο ακόμη.
        return Mathf.Min(LEFT_BOUND, cam.transform.position.x - cam.orthographicSize * cam.aspect - 3f);
    }
}
