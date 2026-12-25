using TMPro;
using UnityEngine;

/// <summary>
/// Κοντέρ ταχύτητας κάτω δεξιά: ημικυκλικό καντράν με βελόνα, η ταχύτητα σε km/h και η δυσκολία.
/// Στην αρχή είναι κρυφό και εμφανίζεται από τις ρυθμίσεις. Η επιλογή αποθηκεύεται στα PlayerPrefs.
/// </summary>
public class Speedometer : MonoBehaviour
{
    public RectTransform needle;
    public TextMeshProUGUI speedText;
    public TextMeshProUGUI difficultyText;

    [Tooltip("Η ένδειξη στο δεξί άκρο του καντράν (km/h).")]
    public float dialMax = 120f;
    [Tooltip("Πόσα km/h αλλάζει η ένδειξη σε ένα δευτερόλεπτο, ώστε η βελόνα να κινείται ομαλά.")]
    public float needleSpeed = 8f;
    [Tooltip("Δευτερόλεπτα που ο αριθμός μένει τονισμένος όταν ανέβει η ταχύτητα.")]
    public float pulseTime = 1f;

    const string VISIBLE_KEY = "Speedometer";
    static readonly Color PULSE_COLOR = new Color(1f, 0.8f, 0.2f);

    SpawnManager spawner;
    float target;    // η πραγματική ταχύτητα
    float shown;     // αυτή που δείχνει η βελόνα
    float pulse;     // 1 μόλις ανέβει η ταχύτητα και σβήνει ως το 0

    public bool IsVisible => gameObject.activeSelf;

    void Awake()
    {
        gameObject.SetActive(PlayerPrefs.GetInt(VISIBLE_KEY, 0) == 1);
    }

    void Start()
    {
        ShowCurrentSpeed();
    }

    /// <summary>Εμφανίζει ή κρύβει το κοντέρ. Το καλεί το μενού, και λειτουργεί και όσο είναι κρυφό.</summary>
    public void Toggle()
    {
        bool visible = !IsVisible;
        PlayerPrefs.SetInt(VISIBLE_KEY, visible ? 1 : 0);
        PlayerPrefs.Save();
        gameObject.SetActive(visible);
        if (visible) ShowCurrentSpeed();
    }

    // Κατευθείαν στην τωρινή ταχύτητα, χωρίς κίνηση της βελόνας και χωρίς τονισμό.
    void ShowCurrentSpeed()
    {
        if (spawner == null) spawner = FindObjectOfType<SpawnManager>();
        target = shown = spawner.CurrentSpeed() * SpawnManager.KMH;
        pulse = 0f;
        Show();
    }

    // Όλα κινούνται με Time.deltaTime, που είναι 0 στην παύση και μετά τον τερματισμό: το κοντέρ σταματά μόνο του.
    void Update()
    {
        float speed = spawner.CurrentSpeed() * SpawnManager.KMH;
        if (speed > target) pulse = 1f;
        target = speed;

        shown = Mathf.MoveTowards(shown, target, needleSpeed * Time.deltaTime);
        pulse = Mathf.MoveTowards(pulse, 0f, Time.deltaTime / pulseTime);
        Show();
    }

    void Show()
    {
        // Από +90 μοίρες (αριστερά, 0 km/h) ως -90 (δεξιά, dialMax).
        float angle = Mathf.Lerp(90f, -90f, shown / dialMax);
        needle.localRotation = Quaternion.Euler(0f, 0f, angle);

        speedText.SetText("{0} km/h", Mathf.RoundToInt(shown));
        speedText.transform.localScale = Vector3.one * (1f + 0.35f * pulse);
        speedText.color = Color.Lerp(Color.white, PULSE_COLOR, pulse);
        difficultyText.text = spawner.DifficultyTitle;
    }
}
