using UnityEngine;

/// <summary>
/// Απαλή σκιά κάτω από ένα αντικείμενο, ώστε να ξεχωρίζει από το φόντο και να φαίνεται πού πατάει.
/// Η κάμερα κοιτά οριζόντια, οπότε οι πραγματικές σκιές δεν θα φαίνονταν στο έδαφος· βάζουμε ένα
/// σκούρο οβάλ στην πρώτη επιφάνεια "Ground" κάτω από το αντικείμενο (έδαφος ή πλατφόρμα).
/// Είναι μόνο οπτικό: δεν έχει collider και δεν επηρεάζει το παιχνίδι.
/// </summary>
public class BlobShadow : MonoBehaviour
{
    public Transform shadow;
    [Tooltip("Πλάτος της σκιάς όταν το αντικείμενο πατάει κάτω.")]
    public float width = 1f;

    const float HEIGHT = 0.3f;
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
        if (!found) return;

        // Όσο πιο ψηλά από την επιφάνεια, τόσο πιο μικρή η σκιά.
        float size = Mathf.Clamp(1f - Mathf.Max(0f, position.y - floor) * 0.15f, 0.4f, 1f);
        float depth = floor > 0.1f ? PLATFORM_DEPTH : GROUND_DEPTH;

        // Το μοντέλο της πλατφόρμας είναι λίγο πιο χαμηλό από τον collider της.
        float y = floor > 0.1f ? floor - 0.1f : floor;
        shadow.SetPositionAndRotation(new Vector3(position.x, y, depth), Quaternion.identity);
        shadow.localScale = new Vector3(width * size, HEIGHT * size, 1f);
    }
}
