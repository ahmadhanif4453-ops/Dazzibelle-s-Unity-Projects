using UnityEngine;

public class WolfAI : MonoBehaviour
{
    [Header("Target")]
    public Transform player;

    [Header("Koreksi Arah Model")]
    [Tooltip("Ubah ke 90, -90, 180, atau sudut lain jika moncong serigala tidak sejajar dengan garis biru muda di Scene View")]
    public float rotationOffsetY = 0f;

    [Header("Pergerakan")]
    public float moveSpeed = 3.5f;
    public float rotationSpeed = 5f;
    public float attackRotationSpeed = 12f;      // Kecepatan putar lebih cepat saat di jarak serang
    [Range(1f, 90f)]
    public float attackAngleThreshold = 15f;     // Maksimal selisih sudut sebelum boleh menyerang
    public bool snapFaceOnAttack = true;         // Langsung kunci arah hadap tepat saat menyerang
    public float detectionRange = 15f;           // Jarak mulai mengejar
    public float attackRange = 1.2f;             // Jarak mulai menyerang

    [Header("Pause Saat Dialog")]
    [Tooltip("Bekukan pergerakan, animasi, suara, dan cooldown serigala selama dialog NPC berlangsung")]
    public bool pauseDuringDialogue = true;

    [Header("Serangan")]
    public int damage = 1;
    public float attackCooldown = 1.5f;
    private float nextAttackTime = 0f;

    [Header("Darah (HP)")]
    public int maxHealth = 3;
    private int currentHealth;
    private bool isDead = false;

    [Header("Animasi (Opsional)")]
    public Animator animator;

    [Header("Suara (Audio)")]
    [Tooltip("Boleh dikosongkan, script akan mencari atau membuat AudioSource otomatis")]
    public AudioSource audioSource;
    public AudioClip attackSound;
    [Range(0f, 1f)] public float attackVolume = 1f;

    public AudioClip idleSound;
    [Range(0f, 1f)] public float idleVolume = 0.6f;
    [Tooltip("Jeda minimal antar suara idle (isi 0 bersama Max jika ingin loop terus)")]
    public float idleMinInterval = 3f;
    [Tooltip("Jeda maksimal antar suara idle (detik)")]
    public float idleMaxInterval = 7f;
    [Tooltip("Centang jika suara idle hanya boleh bunyi saat belum mengejar player")]
    public bool onlyPlayIdleWhenNotChasing = false;

    [Header("Pengaturan Audio 3D")]
    public bool use3DAudio = true;
    public float maxAudioDistance = 20f;

    private float nextIdleSoundTime = 0f;
    private PlayerHealth playerHealth;
    private bool isPausedByDialogue = false;
    private bool pausedAudioByDialogue = false;
    private float savedAnimatorSpeed = 1f;

    void Start()
    {
        currentHealth = maxHealth;

        // Otomatis mencari objek dengan Tag "Player" jika belum diisi di Inspector
        if (player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                player = playerObj.transform;
            }
        }

        if (player != null)
        {
            playerHealth = GetPlayerHealth(player);
        }

        // Setup AudioSource otomatis
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }
        }

        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.volume = 1f;
        audioSource.spatialBlend = use3DAudio ? 1f : 0f;
        audioSource.minDistance = 2f;
        audioSource.maxDistance = maxAudioDistance;

        // Acak jeda awal agar semua wolf yang spawn tidak bersuara bersamaan
        float maxDelay = Mathf.Max(0f, Mathf.Max(idleMinInterval, idleMaxInterval));
        nextIdleSoundTime = Time.time + (maxDelay > 0f ? Random.Range(0f, Mathf.Min(2f, maxDelay)) : 0f);
    }

    void Update()
    {
        if (isDead || player == null || Time.timeScale == 0f) return;

        bool isDialogueActive = pauseDuringDialogue &&
            (QuestNPC.IsDialogueActive || TarunaCompanion.IsDialogueActive);

        if (isDialogueActive)
        {
            PauseForDialogue();
            // Geser timer agar cooldown serangan & suara idle tidak ikut habis selama dialog
            nextAttackTime += Time.deltaTime;
            nextIdleSoundTime += Time.deltaTime;
            return;
        }
        else if (isPausedByDialogue)
        {
            ResumeFromDialogue();
        }

        if (playerHealth != null && playerHealth.IsDead)
        {
            if (animator != null)
            {
                animator.SetBool("IsRunning", false);
            }
            if (audioSource != null)
            {
                audioSource.Stop();
            }
            return;
        }

        // Hitung jarak mendatar (X-Z) agar perbedaan tinggi model tidak menambah jarak serang
        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;
        bool isChasing = distance <= detectionRange;

        // Jika player dalam jangkauan deteksi
        if (isChasing)
        {
            Vector3 direction = distance > 0.001f ? toPlayer / distance : Vector3.zero;
            Quaternion targetRotation = transform.rotation;

            // Putar arah Wolf menghadap Player (hanya sumbu Y agar tidak miring)
            if (direction != Vector3.zero)
            {
                targetRotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, rotationOffsetY, 0f);
                float currentRotSpeed = distance <= attackRange ? attackRotationSpeed : rotationSpeed;
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * currentRotSpeed);
            }

            // Jika belum sampai jarak serang, bergerak maju mengejar player
            if (distance > attackRange)
            {
                transform.position += direction * moveSpeed * Time.deltaTime;

                if (animator != null)
                {
                    animator.SetBool("IsRunning", true);
                }
            }
            else
            {
                // Sudah di jarak serang -> berhenti, pastikan sudah menghadap player sebelum menyerang
                if (animator != null)
                {
                    animator.SetBool("IsRunning", false);
                }

                float angleToPlayer = direction != Vector3.zero ? Vector3.Angle(GetFacingDirection(), direction) : 0f;

                if (Time.time >= nextAttackTime && angleToPlayer <= attackAngleThreshold)
                {
                    if (snapFaceOnAttack && direction != Vector3.zero)
                    {
                        transform.rotation = targetRotation;
                    }

                    Attack();
                    nextAttackTime = Time.time + attackCooldown;
                }
            }
        }
        else
        {
            if (animator != null)
            {
                animator.SetBool("IsRunning", false);
            }
        }

        // Dipanggil setelah logika Attack agar suara idle tidak menimpa suara serangan
        HandleIdleSound(isChasing);
    }

    void PauseForDialogue()
    {
        if (isPausedByDialogue) return;
        isPausedByDialogue = true;

        if (animator != null)
        {
            savedAnimatorSpeed = animator.speed;
            animator.speed = 0f;
        }

        if (audioSource != null && audioSource.isPlaying)
        {
            audioSource.Pause();
            pausedAudioByDialogue = true;
        }
    }

    void ResumeFromDialogue()
    {
        if (!isPausedByDialogue) return;
        isPausedByDialogue = false;

        if (animator != null)
        {
            animator.speed = savedAnimatorSpeed;
        }

        if (pausedAudioByDialogue && audioSource != null)
        {
            audioSource.UnPause();
        }
        pausedAudioByDialogue = false;
    }

    void OnDisable()
    {
        ResumeFromDialogue();
    }

    Vector3 GetFacingDirection()
    {
        Vector3 facing = (transform.rotation * Quaternion.Euler(0f, -rotationOffsetY, 0f)) * Vector3.forward;
        facing.y = 0f;
        return facing.normalized;
    }

    void HandleIdleSound(bool isChasing)
    {
        if (idleSound == null || audioSource == null) return;
        if (onlyPlayIdleWhenNotChasing && isChasing) return;

        if (Time.time >= nextIdleSoundTime && !audioSource.isPlaying)
        {
            audioSource.pitch = Random.Range(0.92f, 1.08f);
            audioSource.PlayOneShot(idleSound, idleVolume);
            ScheduleNextIdle();
        }
    }

    void PlayAttackSound()
    {
        if (attackSound == null || audioSource == null) return;

        // Hentikan suara idle yang sedang berbunyi agar suara serangan terdengar jelas
        audioSource.Stop();
        audioSource.pitch = Random.Range(0.95f, 1.05f);
        audioSource.PlayOneShot(attackSound, attackVolume);
        ScheduleNextIdle();
    }

    void ScheduleNextIdle()
    {
        float minDelay = Mathf.Max(0f, Mathf.Min(idleMinInterval, idleMaxInterval));
        float maxDelay = Mathf.Max(minDelay, Mathf.Max(idleMinInterval, idleMaxInterval));
        nextIdleSoundTime = Time.time + Random.Range(minDelay, maxDelay);
    }

    void Attack()
    {
        if (animator != null)
        {
            animator.SetTrigger("Attack");
        }

        PlayAttackSound();

        if (playerHealth == null && player != null)
        {
            playerHealth = GetPlayerHealth(player);
        }

        if (playerHealth != null)
        {
            playerHealth.TakeDamage(damage);
            Debug.Log("Wolf menyerang Player! Damage: " + damage);
        }
        else
        {
            Debug.LogWarning("Komponen PlayerHealth tidak ditemukan pada objek Player!");
        }
    }

    PlayerHealth GetPlayerHealth(Transform target)
    {
        PlayerHealth ph = target.GetComponentInParent<PlayerHealth>();
        if (ph == null)
        {
            ph = target.GetComponentInChildren<PlayerHealth>();
        }
        return ph;
    }

    // Dipanggil dari script PlayerShoot / Grenade saat serigala terkena damage
    public void TakeDamage(int amount)
    {
        if (isDead) return;

        currentHealth -= amount;
        Debug.Log("Wolf terkena tembakan! Sisa HP: " + currentHealth);

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    void Die()
    {
        if (isDead) return;
        isDead = true;

        if (isPausedByDialogue && animator != null)
        {
            animator.speed = savedAnimatorSpeed;
        }
        isPausedByDialogue = false;
        pausedAudioByDialogue = false;

        if (audioSource != null)
        {
            audioSource.Stop();
        }

        // Hitung eliminasi ke LevelObjectiveManager (otomatis diabaikan pada level Collectible)
        if (LevelObjectiveManager.Instance != null)
        {
            LevelObjectiveManager.Instance.RegisterKill();
        }

        // Jika punya animasi mati, aktifkan di sini
        // if (animator != null) animator.SetTrigger("Die");

        Debug.Log("Wolf mati!");
        Destroy(gameObject);
    }

    // Membantu melihat radius deteksi, jarak serang, dan arah hadap di Scene View
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        // Garis biru muda: arah depan yang dibaca script untuk menghadap player
        Gizmos.color = Color.cyan;
        Gizmos.DrawRay(transform.position + Vector3.up * 0.5f, GetFacingDirection() * 2f);
    }
}