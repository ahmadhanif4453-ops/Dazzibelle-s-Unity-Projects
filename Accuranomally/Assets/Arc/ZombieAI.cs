using UnityEngine;
using UnityEngine.AI;

public class ZombieAI : MonoBehaviour
{
    [Header("Pengaturan Deteksi & Serangan")]
    public float detectionRange = 15f;     
    public float attackRange = 1.8f;       
    public float attackCooldown = 1.5f;    
    public int attackDamage = 1;           

    private Transform player;
    private PlayerHealth playerHealth;
    private NavMeshAgent agent;
    private Animator animator;
    private float lastAttackTime;

    private void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            playerHealth = GetPlayerHealth(player);
        }
    }

    private void Update()
    {
        if (player == null || Time.timeScale == 0f) return;

        if (playerHealth != null && playerHealth.IsDead)
        {
            StopMoving();
            return;
        }

        // Hitung jarak mendatar (X-Z) agar perbedaan tinggi model tidak mengacaukan jarak serang
        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        float distanceToPlayer = toPlayer.magnitude;

        if (distanceToPlayer <= attackRange)
        {
            StopMoving();
            FacePlayer(toPlayer);

            if (Time.time >= lastAttackTime + attackCooldown)
            {
                AttackPlayer();
            }
        }
        else if (distanceToPlayer <= detectionRange)
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                agent.SetDestination(player.position);
            }
            if (animator != null)
            {
                animator.SetBool("isWalking", true);
            }
        }
        else
        {
            StopMoving();
        }
    }

    private void StopMoving()
    {
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
        }
        if (animator != null)
        {
            animator.SetBool("isWalking", false);
        }
    }

    private void FacePlayer(Vector3 toPlayer)
    {
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude > 0.001f)
        {
            Quaternion lookRotation = Quaternion.LookRotation(toPlayer.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, Time.deltaTime * 10f);
        }
    }

    private void AttackPlayer()
    {
        lastAttackTime = Time.time;
        if (animator != null)
        {
            animator.SetTrigger("Attack");
        }

        if (playerHealth == null && player != null)
        {
            playerHealth = GetPlayerHealth(player);
        }

        if (playerHealth != null)
        {
            playerHealth.TakeDamage(attackDamage);
        }

        Debug.Log("Zombie menyerang pemain! -" + attackDamage + " HP");
    }

    private PlayerHealth GetPlayerHealth(Transform target)
    {
        PlayerHealth ph = target.GetComponentInParent<PlayerHealth>();
        if (ph == null)
        {
            ph = target.GetComponentInChildren<PlayerHealth>();
        }
        return ph;
    }
}