using UnityEngine;

/// <summary>
/// Απλός εχθρός (ερώτημα 5). Στέκεται στο έδαφος ή σε πλατφόρμα, ή πετά (Hover), και έρχεται προς
/// τον παίκτη μαζί με τον κόσμο (MoveLeft). Η κίνησή του (περπάτημα ή πέταγμα) ελέγχεται από τον Animator.
/// Όταν ακουμπήσει τον παίκτη, κάνει «δάγκωμα» και μένει στη θέση του στην πίστα, οπότε ο παίκτης τον προσπερνά.
/// </summary>
public class Enemy : MonoBehaviour
{
    const float DEPTH = 0.9f;    // πόσο πιο πίσω από τον παίκτη πάει το μοντέλο, για να μην μπλέκονται

    /// <summary>Καλείται από τον παίκτη τη στιγμή της επαφής.</summary>
    public void HitPlayer()
    {
        // Χωρίς collider δεν χτυπά τον παίκτη δεύτερη φορά.
        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.enabled = false;

        // Μόνο το μοντέλο και όχι όλο το αντικείμενο, ώστε η σκιά να μείνει στη θέση της. Η κάμερα είναι
        // ορθογραφική, άρα στην εικόνα δεν μετακινείται.
        Animator enemyAnim = GetComponentInChildren<Animator>();
        enemyAnim.transform.position += Vector3.forward * DEPTH;
        enemyAnim.SetTrigger("Attack_trig");
    }
}
