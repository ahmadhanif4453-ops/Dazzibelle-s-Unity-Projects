using System;
using UnityEngine;

public class BossProjectile : MonoBehaviour
{
    [Header("Pergerakan & Damage")]
    public float speed = 11f;
    public int damage = 1;
    public float hitRadius = 0.35f;
    public float lifeTime = 5f;
    public LayerMask hitMask = ~0;

    [Header("Efek & Audio Impact (Opsional)")]
    public GameObject impactVFXPrefab;
    public AudioClip impactSound;
    [Range(0f, 1f)] public float impactVolume = 0.85f;

    Transform ownerRoot;
    Vector3 moveDirection;
    float spawnTime;
    bool hasImpacted;

    public void Initialize(Transform owner, Vector3 direction, int overrideDamage = -1)
    {
        ownerRoot = owner != null ? owner.root : null;
        moveDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;
        transform.rotation = Quaternion.LookRotation(moveDirection);

        if (overrideDamage >= 0)
            damage = overrideDamage;

        spawnTime = Time.time;
    }

    void Start()
    {
        if (moveDirection == Vector3.zero)
            moveDirection = transform.forward;
        if (spawnTime <= 0f)
            spawnTime = Time.time;
    }

    void Update()
    {
        if (hasImpacted || Time.timeScale == 0f) return;

        if (FinalBossManager.IsDialogueActive || QuestNPC.IsDialogueActive || TarunaCompanion.IsDialogueActive)
        {
            spawnTime += Time.deltaTime;
            return;
        }

        if (Time.time >= spawnTime + lifeTime)
        {
            Destroy(gameObject);
            return;
        }

        float step = speed * Time.deltaTime;
        RaycastHit[] hits = Physics.SphereCastAll(
            transform.position,
            hitRadius,
            moveDirection,
            step,
            hitMask,
            QueryTriggerInteraction.Ignore);

        if (hits.Length > 0)
        {
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null) continue;
                if (ownerRoot != null && hit.transform.IsChildOf(ownerRoot)) continue;
                if (hit.transform.GetComponentInParent<BossProjectile>() != null) continue;

                // Abaikan trigger atau musuh lain agar serangan tidak meledak di badan zombie
                if (hit.transform.GetComponentInParent<ZombieAI>() != null) continue;
                if (hit.transform.GetComponentInParent<WolfAI>() != null) continue;

                PlayerHealth ph = hit.transform.GetComponentInParent<PlayerHealth>()
                    ?? hit.transform.GetComponentInChildren<PlayerHealth>();

                if (ph != null)
                {
                    ph.TakeDamage(damage);
                }

                TriggerImpact(hit.point);
                return;
            }
        }

        transform.position += moveDirection * step;
    }

    void TriggerImpact(Vector3 point)
    {
        if (hasImpacted) return;
        hasImpacted = true;

        if (impactVFXPrefab != null)
        {
            GameObject vfx = Instantiate(impactVFXPrefab, point, Quaternion.identity);
            Destroy(vfx, 3f);
        }

        if (impactSound != null)
        {
            AudioSource.PlayClipAtPoint(impactSound, point, impactVolume);
        }

        Destroy(gameObject);
    }
}