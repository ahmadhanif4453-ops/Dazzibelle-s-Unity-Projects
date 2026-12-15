using UnityEngine;
using UnityEngine.AI;

public class ZombieHealth : MonoBehaviour
{
    [Header("Pengaturan HP Zombie")]
    public int maxHealth = 3;
    private int currentHealth;
    private bool isDead = false;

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
        Debug.Log("Zombie tertembak! Sisa HP: " + currentHealth);

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    private void Die()
    {
        isDead = true;

        if (zombieAI != null) zombieAI.enabled = false;
        if (agent != null) agent.enabled = false;
        if (zombieCollider != null) zombieCollider.enabled = false;

        

        
        Destroy(gameObject, 0.2f);
    }


    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Bullet"))
        {
            TakeDamage(1);
            Destroy(collision.gameObject);
        }
    }
}