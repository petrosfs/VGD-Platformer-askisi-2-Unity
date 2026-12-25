using UnityEngine;

/// <summary>
/// Ο παίκτης (ερωτήματα 4, 5, 6, 7, 8, 9 και bonus 1).
/// Τρέχει επί τόπου (animation Run) ενώ ο κόσμος κινείται προς αυτόν.
/// - Άλμα με Space: στιγμιαία δύναμη AddForce(ForceMode.Impulse) και trigger "Jump_trig" στον Animator.
/// - Έδαφος και πλατφόρμες έχουν tag "Ground". Πατάει πάνω τους μόνο όταν η επαφή είναι από πάνω.
/// - Αν τον βρει η μπροστινή πλευρά πλατφόρμας στον αέρα, ανεβαίνει πάνω της ή πέφτει από κάτω της. Όταν πέφτει,
///   φαίνεται και ακούγεται ότι χτύπησε, αλλά δεν χάνει ζωή.
/// - Εμπόδιο (tag "Obstacle"): θάνατος με animation μέσω Animator και ήχο σύγκρουσης.
/// - Εχθρός (tag "Enemy"): χάνει μία ζωή και αναβοσβήνει όσο δεν μπορεί να χάσει άλλη· με την τρίτη επαφή
///   θάνατος και Game Over.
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
    public AudioClip platformHitSound;
    public AudioClip crashSound;

    [Header("Εφέ")]
    public ParticleSystem dirtParticle;
    public ParticleSystem explosionParticle;
    public ParticleSystem hitParticle;

    [Header("Ζωές (bonus 1)")]
    [Tooltip("Δευτερόλεπτα μετά από χτύπημα εχθρού όπου ο παίκτης δεν χάνει άλλη ζωή.")]
    public float invulnerableTime = 1.2f;

    [Header("Μπροστινή πλευρά πλατφόρμας")]
    [Tooltip("Αν τα πόδια είναι έως τόσο κάτω από την πάνω πλευρά, ο παίκτης ανεβαίνει στην πλατφόρμα.")]
    public float stepHeight = 0.5f;
    public float climbSpeed = 10f;
    [Tooltip("Ταχύτητα πτώσης όταν χτυπήσει πιο χαμηλά, ώστε να περάσει γρήγορα από κάτω.")]
    public float dropSpeed = 18f;
    [Tooltip("Επιτάχυνση και φρενάρισμα στην επιστροφή στην αρχική θέση, αφού τον έσπρωξε πίσω η πλατφόρμα.")]
    public float returnAcceleration = 45f;

    const float TOLERANCE = 0.05f;    // μικρότερη επικάλυψη από αυτήν δεν μετράει ως χτύπημα
    const float BLINK_TIME = 0.1f;    // πόσο κρατά κάθε λευκή λάμψη και πόσο το κενό ανάμεσα

    const float LEAN_ANGLE = 22f;     // πόσες μοίρες γέρνει πίσω όταν χτυπά σε πλατφόρμα
    const float LEAN_TIME = 0.35f;    // σε πόσα δευτερόλεπτα ισιώνει
    const int DUST_COUNT = 14;

    const float STUMBLE_START = 0.1f; // το σκουντούφλημα αρχίζει εκεί που το σώμα γέρνει ήδη, για να φαίνεται αμέσως
    const string RUNS_WHEN_HIT_KEY = "RunsWhenHit";

    // Τιμές του DeathType_int στον Animator
    const int DEATH_BY_OBSTACLE = 1;  // πέφτει ανάσκελα
    const int DEATH_BY_ENEMY = 2;     // σκοντάφτει και πέφτει μπροστά
    const float DEATH_START = 0.13f;  // το πρώτο clip αρχίζει εκεί που το σώμα λυγίζει ήδη
    const float BODY_DEPTH = 1.8f;    // πόσο πιο κοντά στην κάμερα πέφτει, για να μην μπλέκεται με το εμπόδιο

    static readonly Collider[] nearby = new Collider[8];

    Rigidbody playerRb;
    CapsuleCollider body;
    float homeX;              // η σταθερή θέση του παίκτη στον άξονα X
    BoxCollider blocker;      // η πλατφόρμα που τον σπρώχνει αυτή τη στιγμή (αλλιώς null)
    bool climbing;            // true: ανεβαίνει στην πλατφόρμα, false: πέφτει από κάτω της
    float homeSpeed;          // η ταχύτητα της επιστροφής στο homeX
    Transform model;
    Quaternion modelRotation;
    float lean;               // πόσες μοίρες γέρνει τώρα
    Animator playerAnim;
    AudioSource playerAudio;
    GameManager gameManager;
    float invulnerableUntil;
    Renderer[] bodyRenderers;
    MaterialPropertyBlock whiteGlow;
    bool glowing;

    /// <summary>Στο χτύπημα από εχθρό: false σκουντουφλά με όλο το σώμα, true τα πόδια συνεχίζουν να τρέχουν.</summary>
    public bool RunsWhenHit { get; private set; }

    void Awake()
    {
        RunsWhenHit = PlayerPrefs.GetInt(RUNS_WHEN_HIT_KEY, 0) == 1;
    }

    /// <summary>Αλλάζει την κίνηση του χτυπήματος. Το καλεί το μενού και ισχύει από το επόμενο χτύπημα.</summary>
    public void ChangeHitReaction()
    {
        RunsWhenHit = !RunsWhenHit;
        PlayerPrefs.SetInt(RUNS_WHEN_HIT_KEY, RunsWhenHit ? 1 : 0);
        PlayerPrefs.Save();
    }

    void Start()
    {
        bodyRenderers = GetComponentsInChildren<SkinnedMeshRenderer>();
        whiteGlow = new MaterialPropertyBlock();
        whiteGlow.SetColor("_EmissionColor", Color.white * 0.45f);

        playerRb = GetComponent<Rigidbody>();
        body = GetComponent<CapsuleCollider>();
        homeX = transform.position.x;
        playerAudio = GetComponent<AudioSource>();
        playerAnim = GetComponentInChildren<Animator>();   // το Animator είναι στο μοντέλο (παιδί)
        model = playerAnim.transform;
        modelRotation = model.localRotation;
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
        Blink();
    }

    /// <summary>
    /// Λευκή λάμψη που αναβοσβήνει όσο ο παίκτης δεν χάνει άλλη ζωή. Αρχίζει στο καρέ της επαφής. Ο παίκτης δεν
    /// εξαφανίζεται, ώστε να φαίνεται πάντα πού βρίσκεται.
    /// </summary>
    void Blink()
    {
        float left = invulnerableUntil - Time.time;
        bool glow = left > 0f && gameManager.IsRunning && !gameManager.InputBlocked &&
                    Mathf.Repeat(invulnerableTime - left, 2f * BLINK_TIME) < BLINK_TIME;
        if (glow == glowing) return;

        glowing = glow;
        foreach (Renderer part in bodyRenderers) part.SetPropertyBlock(glow ? whiteGlow : null);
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

    // Πλατφόρμες. Ο παίκτης έχει παγωμένο τον άξονα X και η πλατφόρμα κινείται με Translate, οπότε η φυσική
    // δεν μπορεί να τον σπρώξει πίσω: χωρίς τον παρακάτω κώδικα η πλατφόρμα θα περνούσε από μέσα του.

    void FixedUpdate()
    {
        if (blocker != null) MoveAlongFront();
        if (blocker != null) return;

        StopAtPlatform();
        ReturnHome();

        // Το σώμα που πέφτει μετά το Game Over σταματά ακριβώς στο έδαφος (y = 0), χωρίς να βυθιστεί για μια στιγμή.
        if (!gameManager.IsRunning && playerRb.position.y > 0f && NextHeight() < 0f) SetNextHeight(0f);
    }

    // LateUpdate: οι πλατφόρμες έχουν ήδη κινηθεί (Update), άρα διορθώνουμε πριν σχεδιαστεί το καρέ.
    void LateUpdate()
    {
        if (blocker == null) CheckFront();
        StraightenUp();
        if (blocker == null) return;

        // Όσο τον σπρώχνει, η κάψουλα ακουμπά ακριβώς στην μπροστινή πλευρά.
        Vector3 position = transform.position;
        position.x = Mathf.Min(position.x, Front(blocker) - body.radius);
        transform.position = position;
    }

    /// <summary>Ελέγχει αν η μπροστινή πλευρά πλατφόρμας βρήκε τον παίκτη και αποφασίζει: πάνω ή κάτω.</summary>
    void CheckFront()
    {
        BoxCollider platform = NearbyPlatform();
        if (platform == null) return;

        // Το transform δείχνει τη θέση που σχεδιάζεται (interpolation) και το Rigidbody τη θέση της φυσικής.
        float feet = Mathf.Min(transform.position.y, playerRb.position.y);
        float head = Mathf.Max(transform.position.y, playerRb.position.y) + body.height;
        float x = transform.position.x;

        if (feet > Top(platform) - TOLERANCE || head < Bottom(platform) + TOLERANCE) return;
        if (Front(platform) > x + body.radius || Back(platform) < x) return;

        blocker = platform;
        FreezeX(true);
        climbing = playerRb.position.y > Top(platform) - stepHeight;

        // Χωρίς interpolation όσο τον μετακινούμε εμείς, αλλιώς η θέση του θα έμενε ένα βήμα πίσω.
        playerRb.interpolation = RigidbodyInterpolation.None;
        transform.position = new Vector3(x, playerRb.position.y, transform.position.z);
        playerRb.velocity = Vector3.zero;

        if (!climbing) HitFront(x + body.radius);
    }

    /// <summary>
    /// Χτύπημα στην μπροστινή πλευρά: σκόνη στο σημείο της επαφής, σιγανός ήχος και το σώμα γέρνει πίσω.
    /// Καλείται μία φορά, στο καρέ της επαφής.
    /// </summary>
    void HitFront(float contactX)
    {
        lean = LEAN_ANGLE;
        playerAudio.PlayOneShot(platformHitSound, 0.5f);

        // Η σκόνη του τρεξίματος, αλλά στο σημείο της επαφής και πιο κοντά στην κάμερα, για να μην την κρύβει
        // η πλατφόρμα που συνεχίζει προς τα αριστερά.
        float middle = transform.position.y + body.height / 2f;
        float contactY = Mathf.Clamp(middle, Bottom(blocker), Top(blocker));
        Vector3 contact = new Vector3(contactX, contactY, -1f);
        var dust = new ParticleSystem.EmitParams { startSize = 0.32f, startLifetime = 0.35f };
        for (int i = 0; i < DUST_COUNT; i++)
        {
            Vector3 spread = Random.insideUnitCircle;
            dust.position = contact + spread * 0.2f;
            dust.velocity = spread * 4f + Vector3.up * 2f;
            dirtParticle.Emit(dust, 1);
        }
    }

    /// <summary>Μετά το χτύπημα το σώμα ισιώνει σιγά σιγά.</summary>
    void StraightenUp()
    {
        if (lean <= 0f) return;
        model.localRotation = Quaternion.Euler(0f, 0f, lean) * modelRotation;
        lean = Mathf.Max(0f, lean - LEAN_ANGLE / LEAN_TIME * Time.deltaTime);
        if (lean <= 0f) model.localRotation = modelRotation;
    }

    /// <summary>Ανεβαίνει ή κατεβαίνει μπροστά από την πλατφόρμα, μέχρι να βρεθεί πάνω ή κάτω από αυτήν.</summary>
    void MoveAlongFront()
    {
        float feet = playerRb.position.y;
        float target = climbing ? Top(blocker) : Bottom(blocker) - body.height;

        if (climbing ? feet > target - 0.01f : feet < target + 0.01f)
        {
            playerRb.velocity = Vector3.zero;
            playerRb.interpolation = RigidbodyInterpolation.Interpolate;
            blocker = null;
            return;
        }

        // Στο τελευταίο βήμα σταματά ακριβώς στο ύψος που θέλουμε.
        float speed = climbing ? climbSpeed : dropSpeed;
        SetNextHeight(Mathf.MoveTowards(feet, target, speed * Time.fixedDeltaTime));
    }

    /// <summary>
    /// Επιστροφή στην αρχική θέση, αφού τον έσπρωξε πίσω μια πλατφόρμα. Ο άξονας X ξεπαγώνει μόνο
    /// για όσο διαρκεί. Επιταχύνει και μετά φρενάρει, ώστε να μη σταματά απότομα.
    /// </summary>
    void ReturnHome()
    {
        float distance = homeX - playerRb.position.x;
        if (distance <= 0f || !gameManager.IsRunning)
        {
            homeSpeed = 0f;
            FreezeX(true);
            return;
        }

        // Τα τελευταία εκατοστά με το χέρι, γιατί η τριβή σταματά την πολύ αργή κίνηση.
        if (distance < 0.02f)
        {
            FreezeX(true);
            transform.position = new Vector3(homeX, playerRb.position.y, transform.position.z);
            return;
        }

        // Το Sqrt είναι η μεγαλύτερη ταχύτητα από την οποία προλαβαίνει να φρενάρει ως το homeX.
        homeSpeed += returnAcceleration * Time.fixedDeltaTime;
        homeSpeed = Mathf.Min(homeSpeed, Mathf.Sqrt(2f * returnAcceleration * distance));

        FreezeX(false);
        Vector3 velocity = playerRb.velocity;
        velocity.x = Mathf.Min(homeSpeed, distance / Time.fixedDeltaTime);
        playerRb.velocity = velocity;
    }

    void FreezeX(bool freeze)
    {
        RigidbodyConstraints constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
        if (freeze) constraints |= RigidbodyConstraints.FreezePositionX;
        if (playerRb.constraints != constraints) playerRb.constraints = constraints;
    }

    /// <summary>
    /// Σταματά τον παίκτη ακριβώς στην πάνω ή στην κάτω πλευρά της πλατφόρμας. Με μεγάλη ταχύτητα θα έμπαινε
    /// πρώτα λίγο μέσα και η φυσική θα τον έβγαζε στο επόμενο βήμα.
    /// </summary>
    void StopAtPlatform()
    {
        BoxCollider platform = NearbyPlatform();
        if (platform == null) return;

        float x = playerRb.position.x;
        if (Front(platform) > x + body.radius + 0.01f || Back(platform) <= x) return;

        float feet = playerRb.position.y;
        float next = NextHeight();
        float top = Top(platform);
        float under = Bottom(platform) - body.height;    // ύψος ποδιών όταν το κεφάλι ακουμπά από κάτω

        if (feet > top - TOLERANCE && next < top) SetNextHeight(top);
        else if (feet < under + TOLERANCE && next > under) SetNextHeight(under);
    }

    /// <summary>Το ύψος που θα έχουν τα πόδια στο επόμενο βήμα της φυσικής, αν δεν βρουν κάτι.</summary>
    float NextHeight()
    {
        float speed = playerRb.velocity.y + Physics.gravity.y * Time.fixedDeltaTime;
        return playerRb.position.y + speed * Time.fixedDeltaTime;
    }

    /// <summary>Δίνει την κάθετη ταχύτητα που φέρνει τα πόδια στο ύψος y στο επόμενο βήμα της φυσικής.</summary>
    void SetNextHeight(float y)
    {
        float speed = (y - playerRb.position.y) / Time.fixedDeltaTime;
        playerRb.velocity = Vector3.up * (speed - Physics.gravity.y * Time.fixedDeltaTime);
    }

    /// <summary>Η πλατφόρμα κοντά στον παίκτη ή null. Το έδαφος δεν μετράει, γιατί δεν έχει Rigidbody.</summary>
    BoxCollider NearbyPlatform()
    {
        // Περιθώριο 1 γύρω από τον παίκτη: η φυσική βλέπει την πλατφόρμα στη θέση του προηγούμενου βήματος.
        Vector3 halfSize = new Vector3(body.radius + 1f, body.height / 2f + 1f, 0.5f);
        int count = Physics.OverlapBoxNonAlloc(playerRb.position + body.center, halfSize, nearby, Quaternion.identity,
                                               Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (nearby[i].CompareTag("Ground") && nearby[i].attachedRigidbody != null)
                return nearby[i] as BoxCollider;
        return null;
    }

    // Οι πλευρές της πλατφόρμας από τον Box Collider της (ο κόσμος κινείται προς τα αριστερά, άρα μπροστά = αριστερά).
    static float Front(BoxCollider box) => box.transform.position.x + box.center.x - box.size.x / 2f;
    static float Back(BoxCollider box) => box.transform.position.x + box.center.x + box.size.x / 2f;
    static float Top(BoxCollider box) => box.transform.position.y + box.center.y + box.size.y / 2f;
    static float Bottom(BoxCollider box) => box.transform.position.y + box.center.y - box.size.y / 2f;

    void OnCollisionEnter(Collision collision)
    {
        CheckGround(collision);

        if (collision.gameObject.CompareTag("Obstacle") && gameManager.IsRunning)
        {
            Debug.Log("Σύγκρουση με εμπόδιο: " + collision.gameObject.name);
            Die(crashSound, DEATH_BY_OBSTACLE);

            // Αν έπεσε πάνω στο εμπόδιο, το σώμα δεν μένει στον αέρα: πέφτει μπροστά από αυτό ως το έδαφος.
            foreach (Collider part in collision.gameObject.GetComponents<Collider>()) part.enabled = false;
            playerRb.velocity = Vector3.down * 3f;    // χωρίς αναπήδηση από τη σύγκρουση
            model.position += Vector3.back * BODY_DEPTH;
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
            if (RunsWhenHit) playerAnim.SetTrigger("Hit_trig");
            else playerAnim.Play("Hit", 0, STUMBLE_START);
            if (hitParticle != null) hitParticle.Play();
            playerAudio.PlayOneShot(enemyHitSound, 1f);
        }
        else
        {
            Die(enemyHitSound, DEATH_BY_ENEMY);
        }
    }

    /// <summary>Animation θανάτου (ερώτημα 8), ήχος (ερώτημα 9) και Game Over (ερώτημα 5).</summary>
    void Die(AudioClip sound, int deathType)
    {
        gameManager.GameOver();

        playerAnim.SetInteger("DeathType_int", deathType);
        playerAnim.SetBool("Death_b", true);
        // Το Play αλλάζει κατάσταση αμέσως, ενώ το Any State περιμένει να τελειώσει η μετάβαση ενός άλματος.
        if (deathType == DEATH_BY_ENEMY) playerAnim.Play("DeathForward");
        else playerAnim.Play("Death", 0, DEATH_START);
        playerAnim.Play("None", 1);    // σταματά και το χτύπημα «Στο τρέξιμο», που έχει δικό του layer
        playerAudio.PlayOneShot(sound, 1f);

        if (dirtParticle != null) dirtParticle.Stop();
        if (explosionParticle != null) explosionParticle.Play();
    }
}
