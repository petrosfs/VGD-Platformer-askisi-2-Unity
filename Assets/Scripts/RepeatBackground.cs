using UnityEngine;

/// <summary>
/// Επαναλαμβάνει το background ώστε να φαίνεται ατελείωτο (ερώτημα 2, τεχνική του Εργαστηρίου 5).
/// Η εικόνα είναι seamless και μπαίνει copies φορές στη σειρά πάνω στο quad (tiling στον X).
/// Όταν το quad μετακινηθεί κατά το πλάτος ενός αντιγράφου, επιστρέφει στην αρχική θέση.
/// Επειδή όλα τα αντίγραφα είναι ίδια, η επιστροφή δεν φαίνεται.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class RepeatBackground : MonoBehaviour
{
    [Tooltip("Πόσες φορές επαναλαμβάνεται η εικόνα πάνω στο quad.")]
    public int copies = 2;

    Vector3 startPos;
    float repeatWidth;

    void Start()
    {
        startPos = transform.position;
        // Το πλάτος από τον Box Collider, όπως στο εργαστήριο. Το size είναι σε τοπικές
        // μονάδες, οπότε πολλαπλασιάζουμε με την κλίμακα του quad και διαιρούμε με τα αντίγραφα.
        repeatWidth = GetComponent<BoxCollider>().size.x * transform.lossyScale.x / copies;
    }

    void Update()
    {
        if (transform.position.x < startPos.x - repeatWidth)
            transform.position = startPos;
    }
}
