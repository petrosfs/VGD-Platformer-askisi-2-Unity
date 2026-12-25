using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Μενού παύσης (Esc), ρυθμίσεις (μέσα από την παύση) και παράθυρο πληροφοριών (εικονίδιο «i»).
/// Όσο είναι ανοιχτό κάποιο από αυτά:
/// - Time.timeScale = 0: σταματούν κίνηση, φυσική, animations και το InvokeRepeating του SpawnManager.
/// - AudioListener.pause = true: σταματούν η μουσική και τα εφέ και συνεχίζουν από το ίδιο σημείο.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    [Header("Παράθυρα")]
    public GameObject shade;          // σκούρο φόντο που δεν αφήνει τα κλικ να περάσουν πίσω
    public GameObject pausePanel;
    public GameObject settingsPanel;
    public GameObject infoPanel;

    [Header("Κουμπιά")]
    public Button infoIcon;
    public Button resumeButton;
    public Button restartButton;
    public Button obstaclesButton;
    public TextMeshProUGUI obstaclesLabel;
    public Button settingsButton;
    public Button difficultyButton;
    public TextMeshProUGUI difficultyLabel;
    public Button speedometerButton;
    public TextMeshProUGUI speedometerLabel;
    public Button hitButton;
    public TextMeshProUGUI hitLabel;
    public Button backButton;
    public Button infoButton;
    public Button quitButton;
    public Button closeInfoButton;

    [Header("Επιλογή εμποδίων και δυσκολίας")]
    public SpawnManager spawner;

    [Header("Κοντέρ")]
    public Speedometer speedometer;

    [Header("Χτύπημα από εχθρό")]
    public PlayerController player;

    GameManager gameManager;
    float previousTimeScale = 1f;    // η τιμή πριν ανοίξει παράθυρο (0 μετά τον τερματισμό)
    bool infoFromPause;              // από πού άνοιξαν οι πληροφορίες, για να επιστρέψουμε εκεί
    int closedFrame = -1;

    public bool IsOpen => pausePanel.activeSelf || settingsPanel.activeSelf || infoPanel.activeSelf;

    /// <summary>
    /// Όσο είναι ανοιχτό παράθυρο, αλλά και στο καρέ που έκλεισε: το Space ή το Enter που πάτησε
    /// το κουμπί δεν πρέπει να κάνει και άλμα ή να αλλάξει πίστα.
    /// </summary>
    public bool BlocksInput => IsOpen || Time.frameCount == closedFrame;

    void Start()
    {
        gameManager = FindObjectOfType<GameManager>();
        AudioListener.pause = false;    // η τιμή μένει και μετά την αλλαγή σκηνής

        shade.SetActive(false);
        pausePanel.SetActive(false);
        settingsPanel.SetActive(false);
        infoPanel.SetActive(false);

        infoIcon.onClick.AddListener(OpenInfoFromIcon);
        resumeButton.onClick.AddListener(Resume);
        restartButton.onClick.AddListener(Restart);
        obstaclesButton.onClick.AddListener(ChangeObstacles);
        settingsButton.onClick.AddListener(OpenSettings);
        difficultyButton.onClick.AddListener(ChangeDifficulty);
        speedometerButton.onClick.AddListener(ToggleSpeedometer);
        hitButton.onClick.AddListener(ChangeHitReaction);
        backButton.onClick.AddListener(CloseSettings);
        infoButton.onClick.AddListener(OpenInfoFromPause);
        quitButton.onClick.AddListener(Quit);
        closeInfoButton.onClick.AddListener(CloseInfo);
        ShowObstacles();
        ShowDifficulty();
        ShowSpeedometer();
        ShowHitReaction();
    }

    void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;

        if (infoPanel.activeSelf) CloseInfo();
        else if (settingsPanel.activeSelf) CloseSettings();
        else if (pausePanel.activeSelf) Resume();
        else if (gameManager.IsRunning) Pause();    // μετά το Game Over ή τον τερματισμό δεν έχει παύση
    }

    void LateUpdate()
    {
        // Το Space και το Enter «πατούν» το επιλεγμένο κουμπί. Γι' αυτό μέσα στο παιχνίδι δεν μένει
        // κανένα επιλεγμένο, ενώ σε ανοιχτό παράθυρο υπάρχει πάντα ένα για τον χειρισμό με πλήκτρα.
        GameObject selected = EventSystem.current.currentSelectedGameObject;
        if (!IsOpen && selected != null) Select(null);
        else if (IsOpen && selected == null) Select(FirstButton());
    }

    /// <summary>Το κουμπί που είναι επιλεγμένο όταν ανοίγει κάθε παράθυρο.</summary>
    Button FirstButton()
    {
        if (infoPanel.activeSelf) return closeInfoButton;
        if (settingsPanel.activeSelf) return difficultyButton;
        return resumeButton;
    }

    void Pause()
    {
        Freeze();
        pausePanel.SetActive(true);
        Select(resumeButton);
    }

    void Resume()
    {
        pausePanel.SetActive(false);
        Unfreeze();
    }

    // Κάθε πάτημα πηγαίνει στο επόμενο σετ. Το μενού μένει ανοιχτό.
    void ChangeObstacles()
    {
        spawner.NextObstacleSet();
        ShowObstacles();
    }

    void ShowObstacles()
    {
        obstaclesLabel.text = "Εμπόδια: " + spawner.ObstacleSetTitle;
    }

    void OpenSettings()
    {
        pausePanel.SetActive(false);
        settingsPanel.SetActive(true);
        Select(difficultyButton);
    }

    void CloseSettings()
    {
        settingsPanel.SetActive(false);
        pausePanel.SetActive(true);
        Select(settingsButton);
    }

    // Κάθε πάτημα πηγαίνει στο επόμενο επίπεδο. Οι ρυθμίσεις μένουν ανοιχτές.
    void ChangeDifficulty()
    {
        spawner.NextDifficulty();
        ShowDifficulty();
    }

    void ShowDifficulty()
    {
        difficultyLabel.text = "Δυσκολία: " + spawner.DifficultyTitle;
    }

    void ToggleSpeedometer()
    {
        speedometer.Toggle();
        ShowSpeedometer();
    }

    void ShowSpeedometer()
    {
        speedometerLabel.text = "Κοντέρ: " + (speedometer.IsVisible ? "Εμφανές" : "Κρυφό");
    }

    void ChangeHitReaction()
    {
        player.ChangeHitReaction();
        ShowHitReaction();
    }

    void ShowHitReaction()
    {
        hitLabel.text = "Χτύπημα: " + (player.RunsWhenHit ? "Στο τρέξιμο" : "Σκουντούφλημα");
    }

    void OpenInfoFromIcon()
    {
        Freeze();
        OpenInfo(false);
    }

    void OpenInfoFromPause()
    {
        pausePanel.SetActive(false);
        OpenInfo(true);
    }

    void OpenInfo(bool fromPause)
    {
        infoFromPause = fromPause;
        infoPanel.SetActive(true);
        Select(closeInfoButton);
    }

    void CloseInfo()
    {
        infoPanel.SetActive(false);

        if (infoFromPause)
        {
            pausePanel.SetActive(true);
            Select(infoButton);
        }
        else Unfreeze();
    }

    void Freeze()
    {
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        shade.SetActive(true);
    }

    void Unfreeze()
    {
        // Επαναφέρουμε την προηγούμενη τιμή: ένα τελειωμένο παιχνίδι μένει παγωμένο.
        Time.timeScale = previousTimeScale;
        AudioListener.pause = false;
        shade.SetActive(false);
        closedFrame = Time.frameCount;
        Select(null);
    }

    void Restart()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    void Quit()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;    // στον Editor το Application.Quit δεν κάνει τίποτα
#else
        Application.Quit();
#endif
    }

    static void Select(Button button)
    {
        EventSystem.current.SetSelectedGameObject(button != null ? button.gameObject : null);
    }
}
