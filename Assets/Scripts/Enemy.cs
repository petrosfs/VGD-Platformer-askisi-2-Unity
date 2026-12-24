using UnityEngine;

/// <summary>
/// Απλός εχθρός (ερώτημα 5). Στέκεται στο έδαφος ή σε πλατφόρμα, ή πετά (Hover), και έρχεται προς
/// τον παίκτη μαζί με τον κόσμο (MoveLeft). Η κίνησή του (περπάτημα ή πέταγμα) ελέγχεται από τον Animator.
/// Όταν ακουμπήσει τον παίκτη, κάνει «δάγκωμα» και σβήνει τον collider του, ώστε να μη
/// χτυπήσει τον παίκτη δεύτερη φορά.
/// </summary>
public class Enemy : MonoBehaviour
{
    Animator enemyAnim;
    bool hasHit;

    void Start()
    {
        enemyAnim = GetComponentInChildren<Animator>();
    }

    /// <summary>Καλείται από τον παίκτη τη στιγμή της επαφής.</summary>
    public void HitPlayer()
    {
        if (hasHit) return;
        hasHit = true;

        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.enabled = false;

        if (enemyAnim != null) enemyAnim.SetTrigger("Attack_trig");
    }
}
