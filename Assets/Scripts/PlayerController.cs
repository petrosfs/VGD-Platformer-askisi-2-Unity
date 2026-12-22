using UnityEngine;

/// <summary>
/// Ο παίκτης (ερωτήματα 4, 5, 6, 7, 8, 9 και bonus 1).
/// Τρέχει επί τόπου (animation Run) ενώ ο κόσμος κινείται προς αυτόν.
/// - Άλμα με Space: στιγμιαία δύναμη AddForce(ForceMode.Impulse) και trigger "Jump_trig" στον Animator.
/// - Έδαφος και πλατφόρμες έχουν tag "Ground". Πατάει πάνω τους μόνο όταν η επαφή είναι από πάνω.
/// - Εμπόδιο (tag "Obstacle"): θάνατος με animation μέσω Animator και ήχο σύγκρουσης.
/// - Εχθρός (tag "Enemy"): χάνει μία ζωή· με την τρίτη επαφή θάνατος και Game Over.
/// - Νόμισμα (tag "Coin") και σημαία τερματισμού (tag "Finish").
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(AudioSource))]
public class PlayerController : MonoBehaviour
{
    [Header("Άλμα")]
    public float jumpForce = 12f;
    [Tooltip("Πολλαπλασιαστής βαρύτητας: πιο γρήγορη πτώση, ώστε το άλμα να μη «αιωρείται».")]
    public float gravityModifier = 2f;
    public bool isOnGround = true;

    [Header("Ήχοι")]
    public AudioClip jumpSound;
    public AudioClip coinSound;
    public AudioClip enemyHitSound;
    public AudioClip crashSound;

    [Header("Εφέ")]
    public ParticleSystem dirtParticle;
    public ParticleSystem explosionParticle;

    [Header("Ζωές (bonus 1)")]
    [Tooltip("Δευτερόλεπτα μετά από χτύπημα εχθρού όπου ο παίκτης δεν χάνει άλλη ζωή.")]
    public float invulnerableTime = 1.2f;

    Rigidbody playerRb;
    Animator playerAnim;
    AudioSource playerAudio;
    GameManager gameManager;
    float invulnerableUntil;

    void Start()
    {
        playerRb = GetComponent<Rigidbody>();
        playerAudio = GetComponent<AudioSource>();
        playerAnim = GetComponentInChildren<Animator>();   // το Animator είναι στο μοντέλο (παιδί)
        gameManager = FindObjectOfType<GameManager>();

        // Ορίζουμε τη βαρύτητα με απόλυτη τιμή και όχι με Physics.gravity *= ...,
        // γιατί με το *= η βαρύτητα θα διπλασιαζόταν σε κάθε επανεκκίνηση της σκηνής.
        Physics.gravity = new Vector3(0f, -9.81f * gravityModifier, 0f);

        if (dirtParticle != null) dirtParticle.Play();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space) && isOnGround && gameManager.IsRunning && !gameManager.InputBlocked)
            Jump();
    }

    /// <summary>Άλμα (ερώτημα 4): στιγμιαία δύναμη προς τα πάνω, animation και ήχος.</summary>
    void Jump()
    {
        // Μηδενίζουμε την κάθετη ταχύτητα ώστε το άλμα να έχει πάντα το ίδιο ύψος.
        playerRb.velocity = new Vector3(playerRb.velocity.x, 0f, playerRb.velocity.z);
        playerRb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
        SetGrounded(false);
        playerAnim.SetTrigger("Jump_trig");
        playerAudio.PlayOneShot(jumpSound, 0.8f);
    }

    void OnCollisionEnter(Collision collision)
    {
        CheckGround(collision);

        if (collision.gameObject.CompareTag("Obstacle") && gameManager.IsRunning)
        {
            Debug.Log("Σύγκρουση με εμπόδιο: " + collision.gameObject.name);
            Die(crashSound);
        }
    }

    void OnCollisionStay(Collision collision)
    {
        CheckGround(collision);
    }

    void OnCollisionExit(Collision collision)
    {
        // Π.χ. η πλατφόρμα πέρασε κάτω από τον παίκτη και αυτός αρχίζει να πέφτει.
        if (collision.gameObject.CompareTag("Ground")) SetGrounded(false);
    }

    /// <summary>
    /// Πατάει σε έδαφος μόνο αν η επαφή είναι από πάνω (κάθετο διάνυσμα επαφής προς τα πάνω)
    /// και δεν ανεβαίνει ακόμα· αλλιώς ένα χτύπημα στο πλάι ή από κάτω θα επέτρεπε νέο άλμα.
    /// </summary>
    void CheckGround(Collision collision)
    {
        if (isOnGround || !collision.gameObject.CompareTag("Ground")) return;
        if (playerRb.velocity.y > 0.1f) return;

        foreach (ContactPoint contact in collision.contacts)
        {
            if (contact.normal.y > 0.5f)
            {
                SetGrounded(true);
                return;
            }
        }
    }

    void SetGrounded(bool grounded)
    {
        isOnGround = grounded;
        playerAnim.SetBool("Grounded_b", grounded);

        if (dirtParticle == null || !gameManager.IsRunning) return;
        if (grounded) dirtParticle.Play();
        else dirtParticle.Stop();
    }

    void OnTriggerEnter(Collider other)
    {
        if (!gameManager.IsRunning) return;

        if (other.CompareTag("Coin"))
        {
            playerAudio.PlayOneShot(coinSound, 0.7f);
            gameManager.CollectCoin();
            Destroy(other.gameObject);
        }
        else if (other.CompareTag("Enemy"))
        {
            HitByEnemy(other);
        }
        else if (other.CompareTag("Finish"))
        {
            if (dirtParticle != null) dirtParticle.Stop();
            playerAnim.SetBool("Grounded_b", true);
            gameManager.ReachFinish();
        }
    }

    void HitByEnemy(Collider enemyCollider)
    {
        if (Time.time < invulnerableUntil) return;
        invulnerableUntil = Time.time + invulnerableTime;

        Enemy enemy = enemyCollider.GetComponentInParent<Enemy>();
        if (enemy != null) enemy.HitPlayer();

        Debug.Log("Επαφή με εχθρό: " + enemyCollider.gameObject.name);
        int livesLeft = gameManager.LoseLife();

        if (livesLeft > 0)
        {
            playerAnim.SetTrigger("Hit_trig");
            playerAudio.PlayOneShot(enemyHitSound, 1f);
        }
        else
        {
            Die(enemyHitSound);
        }
    }

    /// <summary>Animation θανάτου (ερώτημα 8), ήχος (ερώτημα 9) και Game Over (ερώτημα 5).</summary>
    void Die(AudioClip sound)
    {
        gameManager.GameOver();

        playerAnim.SetBool("Death_b", true);
        playerAudio.PlayOneShot(sound, 1f);

        if (dirtParticle != null) dirtParticle.Stop();
        if (explosionParticle != null) explosionParticle.Play();
    }
}
