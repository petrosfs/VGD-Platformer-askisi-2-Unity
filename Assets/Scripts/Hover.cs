using UnityEngine;

/// <summary>
/// Ομαλή κίνηση πάνω κάτω γύρω από το αρχικό ύψος, για τον ιπτάμενο εχθρό. Τον άξονα X τον αλλάζει το MoveLeft.
/// </summary>
public class Hover : MonoBehaviour
{
    [Tooltip("Πόσο ανεβαίνει και πόσο κατεβαίνει από το αρχικό ύψος.")]
    public float amplitude = 0.15f;
    public float frequency = 0.6f;    // κύκλοι ανά δευτερόλεπτο

    float startY;
    float time;

    void Start()
    {
        startY = transform.position.y;
    }

    void Update()
    {
        time += Time.deltaTime;
        Vector3 position = transform.position;
        position.y = startY + amplitude * Mathf.Sin(time * frequency * 2f * Mathf.PI);
        transform.position = position;
    }
}
