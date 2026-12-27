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
        if (Time.timeScale == 0f) return;

        if (TarunaCompanion.IsDialogueActive)
        {
            StopMoving();
            return;
        }

        Transform activeTarget = GetCurrentTarget(out TarunaCompanion tarunaTarget);
        if (activeTarget == null)
        {
            StopMoving();
            return;
        }

        Vector3 toTarget = activeTarget.position - transform.position;
        toTarget.y = 0f;
        float distanceToTarget = toTarget.magnitude;

        if (distanceToTarget <= attackRange)
        {
            StopMoving();
            FaceTarget(toTarget);

            if (Time.time >= lastAttackTime + attackCooldown)
            {
                AttackTarget(tarunaTarget);
            }
        }
        else if (distanceToTarget <= detectionRange)
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                agent.SetDestination(activeTarget.position);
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

    private Transform GetCurrentTarget(out TarunaCompanion tarunaTarget)
    {
        tarunaTarget = null;
        bool playerAlive = player != null && (playerHealth == null || !playerHealth.IsDead);
        TarunaCompanion taruna = TarunaCompanion.ActiveCombatant;
        bool tarunaAlive = taruna != null && !taruna.IsDead;

        if (playerAlive && tarunaAlive)
        {
            Vector3 dp = player.position - transform.position;
            dp.y = 0f;
            Vector3 dt = taruna.transform.position - transform.position;
            dt.y = 0f;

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

    private void FaceTarget(Vector3 toTarget)
    {
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude > 0.001f)
        {
            Quaternion lookRotation = Quaternion.LookRotation(toTarget.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, Time.deltaTime * 10f);
        }
    }

    private void AttackTarget(TarunaCompanion tarunaTarget)
    {
        lastAttackTime = Time.time;
        if (animator != null)
        {
            animator.SetTrigger("Attack");
        }

        if (tarunaTarget != null)
        {
            tarunaTarget.TakeEnemyDamage(attackDamage);
            return;
        }

        if (playerHealth == null && player != null)
        {
            playerHealth = GetPlayerHealth(player);
        }

        if (playerHealth != null)
        {
            playerHealth.TakeDamage(attackDamage);
        }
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