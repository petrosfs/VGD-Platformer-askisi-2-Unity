using UnityEngine;

/// <summary>
/// Απαλή σκιά κάτω από ένα αντικείμενο, ώστε να ξεχωρίζει από το φόντο και να φαίνεται πού πατάει.
/// Η κάμερα κοιτά οριζόντια, οπότε οι πραγματικές σκιές δεν θα φαίνονταν στο έδαφος· βάζουμε ένα
/// σκούρο οβάλ στην πρώτη επιφάνεια "Ground" κάτω από το αντικείμενο (έδαφος ή πλατφόρμα).
/// Στο έδαφος υπάρχει και μια δεύτερη, απαλή σκιά προς τα δεξιά, γιατί το φως έρχεται από αριστερά.
/// Είναι μόνο οπτικό: δεν έχει collider και δεν επηρεάζει το παιχνίδι.
/// </summary>
public class BlobShadow : MonoBehaviour
{
    public Transform shadow;
    [Tooltip("Προαιρετική απαλή σκιά προς τη μία πλευρά.")]
    public Transform softShadow;
    [Tooltip("Πλάτος της σκιάς όταν το αντικείμενο πατάει κάτω.")]
    public float width = 1f;

    const float HEIGHT = 0.28f;
    const float SOFT_HEIGHT = 0.5f;
    const float GROUND_DEPTH = 0.9f;       // πίσω από τα μοντέλα, μπροστά από την εικόνα του εδάφους
    const float PLATFORM_DEPTH = -0.6f;    // μπροστά από την πρόσοψη της πλατφόρμας

    static readonly RaycastHit[] hits = new RaycastHit[8];

    void LateUpdate()
    {
        Vector3 position = transform.position;
        int count = Physics.RaycastNonAlloc(position + Vector3.up * 0.3f, Vector3.down, hits, 20f,
                                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        float floor = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
            if (hits[i].collider.CompareTag("Ground") && hits[i].point.y > floor) floor = hits[i].point.y;

        bool found = !float.IsNegativeInfinity(floor);
        shadow.gameObject.SetActive(found);
        if (softShadow != null) softShadow.gameObject.SetActive(found && floor <= 0.1f);    // μόνο στο έδαφος
        if (!found) return;

        // Όσο πιο ψηλά από την επιφάνεια, τόσο πιο μικρή η σκιά.
        Place(floor, Mathf.Clamp(1f - Mathf.Max(0f, position.y - floor) * 0.15f, 0.4f, 1f));
    }

    /// <summary>Βάζει τις σκιές στο ύψος floor. Το καλεί και ο builder, για να φαίνονται σωστά στον Editor.</summary>
    public void Place(float floor, float size)
    {
        bool onPlatform = floor > 0.1f;
        float x = transform.position.x;
        float z = onPlatform ? PLATFORM_DEPTH : GROUND_DEPTH;
        float y = onPlatform ? floor - 0.1f : floor;    // λίγο πιο κάτω, ώστε να πέφτει πάνω στον κύβο

        shadow.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.identity);
        shadow.localScale = new Vector3(width * size, HEIGHT * size, 1f);

        if (softShadow == null) return;
        softShadow.SetPositionAndRotation(new Vector3(x + width * size * 0.2f, y + 0.02f, z), Quaternion.identity);
        softShadow.localScale = new Vector3(width * size * 1.42f, SOFT_HEIGHT * size, 1f);
    }
}
