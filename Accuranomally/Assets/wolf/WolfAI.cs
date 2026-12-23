using UnityEngine;

public class WolfAI : MonoBehaviour
{
    [Header("Target")]
    public Transform player;

    [Header("Koreksi Arah Model")]
    [Tooltip("Ubah ke 90, -90, atau 180 jika kepala serigala menghadap arah yang salah")]
    public float rotationOffsetY = 0f;

    [Header("Pergerakan")]
    public float moveSpeed = 3.5f;
    public float rotationSpeed = 5f;
    public float detectionRange = 15f; // Jarak mulai mengejar
    public float attackRange = 2f;     // Jarak mulai menyerang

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
    }

    void Update()
    {
        if (isDead || player == null) return;

        float distance = Vector3.Distance(transform.position, player.position);

        // Jika player dalam jangkauan deteksi
        if (distance <= detectionRange)
        {
            // Putar arah Wolf menghadap Player (hanya sumbu Y agar tidak miring)
            Vector3 direction = (player.position - transform.position).normalized;
            direction.y = 0;

            if (direction != Vector3.zero)
            {
                Quaternion lookRotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0, rotationOffsetY, 0);
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, Time.deltaTime * rotationSpeed);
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
                // Sudah di jarak serang -> berhenti dan serang
                if (animator != null)
                {
                    animator.SetBool("IsRunning", false);
                }

                if (Time.time >= nextAttackTime)
                {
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
    }

    void Attack()
    {
        if (animator != null)
        {
            animator.SetTrigger("Attack");
        }

        // Contoh memanggil fungsi TakeDamage di script PlayerHealth (jika ada)
        /*
        PlayerHealth playerHealth = player.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.TakeDamage(damage);
        }
        */

        Debug.Log("Wolf menyerang Player! Damage: " + damage);
    }

    // Dipanggil dari script PlayerShoot saat serigala terkena tembakan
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
        isDead = true;

        // Jika punya animasi mati, aktifkan di sini
        // if (animator != null) animator.SetTrigger("Die");

        Debug.Log("Wolf mati!");
        Destroy(gameObject);
    }

    // Membantu melihat radius deteksi & serang di Scene View
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}