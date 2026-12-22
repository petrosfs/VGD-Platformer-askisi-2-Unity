using UnityEngine;

/// <summary>
/// Νόμισμα που περιστρέφεται (ερώτημα 6). Η συλλογή γίνεται στο PlayerController
/// (OnTriggerEnter με tag "Coin"), ώστε όλες οι επαφές του παίκτη να είναι σε ένα σημείο.
/// </summary>
public class Coin : MonoBehaviour
{
    public float rotationSpeed = 180f;   // μοίρες ανά δευτερόλεπτο

    void Update()
    {
        transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);
    }
}
