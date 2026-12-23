using TMPro;
using UnityEngine;

/// <summary>
/// Μετρητής FPS (καρέ ανά δευτερόλεπτο) κάτω από τα νομίσματα.
/// Μετρά πόσα καρέ πέρασαν σε μισό δευτερόλεπτο και δείχνει τον μέσο όρο. Το κείμενο αλλάζει μόνο τότε,
/// ώστε ο αριθμός να μην τρεμοπαίζει.
/// </summary>
public class FpsCounter : MonoBehaviour
{
    public TextMeshProUGUI fpsText;
    [Tooltip("Κάθε πόσα δευτερόλεπτα ανανεώνεται ο αριθμός.")]
    public float interval = 0.5f;

    int frames;
    float elapsed;

    void Update()
    {
        // unscaledDeltaTime: μετρά σωστά και στην παύση, όπου timeScale = 0.
        frames++;
        elapsed += Time.unscaledDeltaTime;
        if (elapsed < interval) return;

        // Το SetText με αριθμό δεν δημιουργεί νέο string κάθε φορά.
        fpsText.SetText("FPS: {0}", Mathf.RoundToInt(frames / elapsed));
        frames = 0;
        elapsed = 0f;
    }
}
