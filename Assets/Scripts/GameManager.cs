using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Κατάσταση του παιχνιδιού και UI (ερωτήματα 5, 6, 7 και bonus 1, 2).
/// Κρατά νομίσματα, ζωές και εμπόδια που πέρασε ο παίκτης, και ενημερώνει τα κείμενα TextMeshPro.
/// - Game Over: όλα σταματούν (τα MoveLeft και το SpawnManager ρωτούν το IsRunning). Το παράθυρο βγαίνει λίγο
///   αργότερα, αφού πέσει ο παίκτης.
/// - Τερματισμός: Time.timeScale = 0 (το παιχνίδι «παγώνει») και μήνυμα στο Console.
/// - Επόμενη πίστα με SceneManager.LoadScene (Εργαστήριο 6), αν είναι ανοιχτή (LevelProgress).
/// </summary>
public class GameManager : MonoBehaviour
{
    [Header("Πίστα")]
    public string levelTitle = "Level 1";
    [Tooltip("Σκηνή που φορτώνεται με Enter μετά τον τερματισμό.")]
    public string nextSceneName = "Level2";
    public bool isLastLevel = false;

    [Header("Ζωές (bonus 1)")]
    public int lives = 3;

    [Header("UI")]
    public TextMeshProUGUI coinsText;
    public TextMeshProUGUI livesText;
    public TextMeshProUGUI progressText;
    public TextMeshProUGUI messageText;
    public GameObject messagePanel;          // το πλαίσιο πίσω από το μήνυμα
    public RectTransform progressFill;       // το γεμάτο μέρος της μπάρας προόδου
    public GameObject endPanel;
    public TextMeshProUGUI endText;

    [Header("Ήχος")]
    public AudioSource musicSource;
    public AudioSource effectsSource;
    public AudioClip gameOverSound;
    public AudioClip finishSound;

    [Header("Παίκτης")]
    public Transform player;

    [Header("Μενού")]
    public PauseMenu pauseMenu;

    // Πόσα δευτερόλεπτα μετά την επαφή βγαίνει το παράθυρο GAME OVER, ώστε να φαίνεται ολόκληρη η πτώση.
    const float GAME_OVER_DELAY = 1.2f;

    public bool IsRunning => !gameOver && !finished;
    // Με ανοιχτό μενού τα πλήκτρα του παιχνιδιού (Space, R, Enter) δεν μετράνε.
    public bool InputBlocked => pauseMenu != null && pauseMenu.BlocksInput;
    public int ObstaclesPassed { get; private set; }
    public float PlayerX => player != null ? player.position.x : 0f;

    bool NextIsOpen => !isLastLevel && LevelProgress.IsUnlocked(nextSceneName);

    int coins;
    bool gameOver;
    bool finished;
    bool showsLoading;       // η επόμενη πίστα δεν έχει ανοίξει
    float messageHideTime;

    void Start()
    {
        Time.timeScale = 1f;   // σε περίπτωση που η προηγούμενη σκηνή έμεινε «παγωμένη»
        endPanel.SetActive(false);
        ShowMessagePanel(false);
        UpdateUI();
        SetProgress(0f);
    }

    void Update()
    {
        // unscaledTime: δουλεύει και όταν το παιχνίδι είναι παγωμένο (timeScale = 0).
        if (messageText.gameObject.activeSelf && Time.unscaledTime > messageHideTime)
            ShowMessagePanel(false);

        if (showsLoading) ShowFinish();

        if (IsRunning || InputBlocked) return;

        if (Input.GetKeyDown(KeyCode.R))
            LoadScene(SceneManager.GetActiveScene().name);
        else if (finished && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            LoadScene(NextIsOpen ? nextSceneName : LevelProgress.FirstLevel);
    }

    public void CollectCoin()
    {
        coins++;
        UpdateUI();
        ShowMessage("+1 νόμισμα! Σύνολο: " + coins);
    }

    /// <summary>Αφαιρεί μία ζωή και επιστρέφει πόσες έμειναν.</summary>
    public int LoseLife()
    {
        lives = Mathf.Max(0, lives - 1);
        UpdateUI();
        if (lives > 0) ShowMessage("Ουχ! Έμειναν " + lives + (lives == 1 ? " ζωή" : " ζωές"));
        return lives;
    }

    public void ObstaclePassed()
    {
        ObstaclesPassed++;
    }

    public void SetProgress(float progress)
    {
        progressText.text = levelTitle + "   Διαδρομή: " + Mathf.RoundToInt(progress * 100f) + "%";
        progressFill.anchorMax = new Vector2(progress, 1f);
        progressFill.gameObject.SetActive(progress > 0.02f);   // πολύ μικρό πλαίσιο παραμορφώνεται
    }

    public void GameOver()
    {
        if (!IsRunning) return;
        gameOver = true;

        Debug.Log("Game Over! Νομίσματα: " + coins);
        if (musicSource != null) musicSource.Stop();
        if (effectsSource != null && gameOverSound != null) effectsSource.PlayOneShot(gameOverSound);

        // Το Invoke μετρά χρόνο παιχνιδιού: αν ανοίξει το «i», περιμένει να κλείσει. Το R δουλεύει αμέσως.
        Invoke(nameof(ShowGameOver), GAME_OVER_DELAY);
    }

    void ShowGameOver()
    {
        ShowEnd("GAME OVER\n<size=50%>Νομίσματα: " + coins + "\nR: επανεκκίνηση</size>");
    }

    public void ReachFinish()
    {
        if (!IsRunning) return;
        finished = true;

        // Ερώτημα 7: μήνυμα στην κονσόλα και πάγωμα του παιχνιδιού.
        Debug.Log("Τερματισμός! Ο παίκτης έφτασε στο τέλος του " + levelTitle + " με " + coins + " νομίσματα.");
        Time.timeScale = 0f;
        LevelProgress.Save(SceneManager.GetActiveScene().name, coins);

        if (effectsSource != null && finishSound != null) effectsSource.PlayOneShot(finishSound);

        showsLoading = !isLastLevel && !NextIsOpen;
        ShowFinish();
    }

    void ShowFinish()
    {
        string next = NextIsOpen ? "Enter: επόμενη πίστα" : "Enter: ξανά από την αρχή";
        if (showsLoading) next = "Επόμενη πίστα: Loading" + LoadingDots() + "\n" + next;
        ShowEnd("ΤΕΡΜΑΤΙΣΜΟΣ!\n<size=50%>Νομίσματα: " + coins + "\n" + next + "\nR: ξανά αυτή η πίστα</size>");
    }

    /// <summary>
    /// Μία, δύο ή τρεις τελείες με τη σειρά. Οι υπόλοιπες είναι διαφανείς, ώστε το πλάτος της γραμμής να μένει
    /// σταθερό και το κείμενο να μη μετακινείται.
    /// </summary>
    static string LoadingDots()
    {
        int visible = 1 + (int)(Time.unscaledTime / 0.4f) % 3;
        return "...".Insert(visible, "<alpha=#00>") + "<alpha=#FF>";
    }

    void ShowEnd(string text)
    {
        endText.text = text;
        endPanel.SetActive(true);
    }

    void ShowMessage(string text)
    {
        messageText.text = text;
        ShowMessagePanel(true);
        messageHideTime = Time.unscaledTime + 1.5f;
    }

    void ShowMessagePanel(bool visible)
    {
        messageText.gameObject.SetActive(visible);
        messagePanel.SetActive(visible);
    }

    void UpdateUI()
    {
        coinsText.text = "Νομίσματα: " + coins;
        livesText.text = "Ζωές: " + lives;
    }

    void LoadScene(string sceneName)
    {
        Time.timeScale = 1f;
        Debug.Log("Φόρτωση πίστας: " + sceneName);
        SceneManager.LoadScene(sceneName);
    }
}
