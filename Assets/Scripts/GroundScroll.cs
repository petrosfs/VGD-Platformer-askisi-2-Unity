using UnityEngine;

/// <summary>
/// Κυλάει την υφή του εδάφους μαζί με τα εμπόδια, ώστε να μη «γλιστρούν» πάνω του.
/// Κινείται μόνο η εικόνα· ο collider του εδάφους μένει στη θέση του.
/// </summary>
[RequireComponent(typeof(Renderer))]
public class GroundScroll : MonoBehaviour
{
    [Tooltip("Πλάτος ενός αντιγράφου της υφής σε μονάδες.")]
    public float tileWidth = 8f;
    public SpawnManager spawner;

    Material material;
    GameManager gameManager;
    float offset;

    void Start()
    {
        material = GetComponent<Renderer>().material;   // αντίγραφο: το asset δεν αλλάζει
        gameManager = FindObjectOfType<GameManager>();
    }

    void Update()
    {
        if (gameManager == null || !gameManager.IsRunning) return;

        offset = Mathf.Repeat(offset + spawner.CurrentSpeed() * Time.deltaTime / tileWidth, 1f);
        material.mainTextureOffset = new Vector2(offset, 0f);
    }

    void OnDestroy()
    {
        if (material != null) Destroy(material);
    }
}
