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
    public float attackRotationSpeed = 12f;
    [Range(1f, 90f)]
    public float attackAngleThreshold = 15f;
    public bool snapFaceOnAttack = true;
    public float detectionRange = 15f;
    public float attackRange = 1.2f;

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

    void Start()
    {
        currentHealth = maxHealth;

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

        float maxDelay = Mathf.Max(0f, Mathf.Max(idleMinInterval, idleMaxInterval));
        nextIdleSoundTime = Time.time + (maxDelay > 0f ? Random.Range(0f, Mathf.Min(2f, maxDelay)) : 0f);
    }

    void Update()
    {
        if (isDead || Time.timeScale == 0f) return;

        if (TarunaCompanion.IsDialogueActive)
        {
            if (animator != null) animator.SetBool("IsRunning", false);
            return;
        }

        Transform activeTarget = GetCurrentTarget(out TarunaCompanion tarunaTarget);
        if (activeTarget == null)
        {
            if (animator != null) animator.SetBool("IsRunning", false);
            if (audioSource != null) audioSource.Stop();
            return;
        }

        Vector3 toTarget = activeTarget.position - transform.position;
        toTarget.y = 0f;
        float distance = toTarget.magnitude;
        bool isChasing = distance <= detectionRange;

        if (isChasing)
        {
            Vector3 direction = distance > 0.001f ? toTarget / distance : Vector3.zero;
            Quaternion targetRotation = transform.rotation;

            if (direction != Vector3.zero)
            {
                targetRotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, rotationOffsetY, 0f);
                float currentRotSpeed = distance <= attackRange ? attackRotationSpeed : rotationSpeed;
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * currentRotSpeed);
            }

            if (distance > attackRange)
            {
                transform.position += direction * moveSpeed * Time.deltaTime;
                if (animator != null) animator.SetBool("IsRunning", true);
            }
            else
            {
                if (animator != null) animator.SetBool("IsRunning", false);
                float angleToTarget = direction != Vector3.zero ? Vector3.Angle(GetFacingDirection(), direction) : 0f;

                if (Time.time >= nextAttackTime && angleToTarget <= attackAngleThreshold)
                {
                    if (snapFaceOnAttack && direction != Vector3.zero)
                        transform.rotation = targetRotation;

                    Attack(tarunaTarget);
                    nextAttackTime = Time.time + attackCooldown;
                }
            }
        }
        else
        {
            if (animator != null) animator.SetBool("IsRunning", false);
        }

        HandleIdleSound(isChasing);
    }

    Transform GetCurrentTarget(out TarunaCompanion tarunaTarget)
    {
        tarunaTarget = null;
        bool playerAlive = player != null && (playerHealth == null || !playerHealth.IsDead);
        TarunaCompanion taruna = TarunaCompanion.ActiveCombatant;
        bool tarunaAlive = taruna != null && !taruna.IsDead;

        if (playerAlive && tarunaAlive)
        {
            Vector3 dp = player.position - transform.position; dp.y = 0f;
            Vector3 dt = taruna.transform.position - transform.position; dt.y = 0f;
            if (dt.sqrMagnitude < dp.sqrMagnitude)
            {
                tarunaTarget = taruna;
                return taruna.transform;
            }
            return player;
        }
        if (tarunaAlive)
        {
            tarunaTarget = taruna;
            return taruna.transform;
        }
        return playerAlive ? player : null;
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

    void Attack(TarunaCompanion tarunaTarget)
    {
        if (animator != null) animator.SetTrigger("Attack");
        PlayAttackSound();

        if (tarunaTarget != null)
        {
            tarunaTarget.TakeEnemyDamage(damage);
            return;
        }

        if (playerHealth == null && player != null)
            playerHealth = GetPlayerHealth(player);

        if (playerHealth != null)
            playerHealth.TakeDamage(damage);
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

    public void TakeDamage(int amount)
    {
        if (isDead) return;

        currentHealth -= amount;

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    void Die()
    {
        if (isDead) return;
        isDead = true;
        enabled = false;

        if (audioSource != null)
        {
            audioSource.Stop();
        }

        Destroy(gameObject);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        Gizmos.color = Color.cyan;
        Gizmos.DrawRay(transform.position + Vector3.up * 0.5f, GetFacingDirection() * 2f);
    }
}