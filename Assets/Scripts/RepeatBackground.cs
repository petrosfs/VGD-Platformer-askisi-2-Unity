using UnityEngine;

/// <summary>
/// Επαναλαμβάνει το background ώστε να φαίνεται ατελείωτο (ερώτημα 2, τεχνική του Εργαστηρίου 5).
/// Η εικόνα είναι seamless και μπαίνει δύο φορές στη σειρά πάνω στο quad (tiling 2 στον X).
/// Όταν το quad μετακινηθεί κατά το μισό του πλάτος, επιστρέφει στην αρχική θέση.
/// Επειδή το δεύτερο αντίγραφο είναι ίδιο με το πρώτο, η επιστροφή δεν φαίνεται.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class RepeatBackground : MonoBehaviour
{
    Vector3 startPos;
    float repeatWidth;

    void Start()
    {
        startPos = transform.position;
        // Το μισό πλάτος από τον Box Collider, όπως στο εργαστήριο. Το size είναι σε τοπικές
        // μονάδες, οπότε πολλαπλασιάζουμε με την κλίμακα του quad.
        repeatWidth = GetComponent<BoxCollider>().size.x * transform.lossyScale.x / 2f;
    }

    void Update()
    {
        if (transform.position.x < startPos.x - repeatWidth)
            transform.position = startPos;
    }
}
