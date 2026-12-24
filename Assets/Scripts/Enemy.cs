using UnityEngine;

/// <summary>
/// Απλός εχθρός (ερώτημα 5). Στέκεται στο έδαφος ή σε πλατφόρμα, ή πετά (Hover), και έρχεται προς
/// τον παίκτη μαζί με τον κόσμο (MoveLeft). Η κίνησή του (περπάτημα ή πέταγμα) ελέγχεται από τον Animator.
/// Όταν ακουμπήσει τον παίκτη, κάνει «δάγκωμα», πετάγεται προς τα πίσω και πέφτει έξω από την πίστα.
/// Ο collider του σβήνει, ώστε να μη χτυπήσει τον παίκτη δεύτερη φορά.
/// </summary>
public class Enemy : MonoBehaviour
{
    const float GRAVITY = 30f;
    const float SPIN = 400f;          // μοίρες ανά δευτερόλεπτο
    const float BOTTOM = -5f;         // κάτω από την οθόνη

    Animator enemyAnim;
    bool hasHit;
    Vector3 velocity = new Vector3(5f, 9f, 0f);    // πώς πετάγεται μετά το χτύπημα

    void Start()
    {
        enemyAnim = GetComponentInChildren<Animator>();
    }

    void Update()
    {
        if (!hasHit) return;

        velocity.y -= GRAVITY * Time.deltaTime;
        transform.position += velocity * Time.deltaTime;
        transform.Rotate(0f, 0f, -SPIN * Time.deltaTime, Space.World);
        if (transform.position.y < BOTTOM) Destroy(gameObject);
    }

    /// <summary>Καλείται από τον παίκτη τη στιγμή της επαφής.</summary>
    public void HitPlayer()
    {
        if (hasHit) return;
        hasHit = true;

        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.enabled = false;

        // Από εδώ και πέρα τον κινεί το Update.
        GetComponent<MoveLeft>().enabled = false;
        Hover hover = GetComponent<Hover>();
        if (hover != null) hover.enabled = false;

        if (enemyAnim != null) enemyAnim.SetTrigger("Attack_trig");
    }
}
