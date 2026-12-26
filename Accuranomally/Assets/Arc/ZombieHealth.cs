using UnityEngine;
using UnityEngine.AI;

public class ZombieHealth : MonoBehaviour
{
    [Header("Pengaturan HP Zombie")]
    public int maxHealth = 3;
    private int currentHealth;
    private bool isDead = false;

    [Header("Efek Kematian")]
    public GameObject deathParticlePrefab;
    public Vector3 particleOffset = new Vector3(0f, 1f, 0f);

    private Animator animator;
    private NavMeshAgent agent;
    private ZombieAI zombieAI;
    private Collider zombieCollider;

    private void Start()
    {
        currentHealth = maxHealth;
        animator = GetComponentInChildren<Animator>();
        agent = GetComponent<NavMeshAgent>();
        zombieAI = GetComponent<ZombieAI>();
        zombieCollider = GetComponent<Collider>();
    }

    public void TakeDamage(int damage)
    {
        if (isDead) return;

        currentHealth -= damage;

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        GetComponent<ZombieAudio>()?.PlayDeathSound();

        if (deathParticlePrefab != null)
        {
            GameObject fx = Instantiate(deathParticlePrefab, transform.position + particleOffset, Quaternion.identity);
            Destroy(fx, 2f);
        }

        // Hitung eliminasi ke LevelObjectiveManager (otomatis diabaikan pada level Collectible)
        if (LevelObjectiveManager.Instance != null)
        {
            LevelObjectiveManager.Instance.RegisterKill();
        }

        if (zombieAI != null) zombieAI.enabled = false;
        if (agent != null) agent.enabled = false;
        if (zombieCollider != null) zombieCollider.enabled = false;

        Destroy(gameObject, 0.2f);
    }
}