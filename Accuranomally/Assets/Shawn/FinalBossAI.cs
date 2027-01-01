using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Audio;

public class FinalBossAI : MonoBehaviour
{
    [Header("Statistik Bos")]
    public int maxHealth = 30;
    public float moveSpeed = 3.2f;
    public float rotationSpeed = 8f;
    public float destroyAfterDeathDelay = 2.5f;

    [Header("Jarak & Cooldown Penyihir")]
    public float preferredDistance = 7.5f;
    public float maxAttackRange = 18f;
    public float closeRangeAreaBoost = 5f;
    public float attackCooldown = 2.4f;
    [Range(0f, 1f)] public float areaAttackChance = 0.45f;

    [Header("Serangan Projektil")]
    public GameObject projectilePrefab;
    public Transform castPoint;
    public float aimHeightOffset = 1.15f;
    public int projectileDamage = 1;
    public int projectilesPerCast = 1;
    public float projectileSpreadAngle = 10f;
    public float projectileCastDelay = 0.45f;
    public float projectileRecoveryTime = 0.65f;

    [Header("Serangan Area (AoE)")]
    public GameObject areaAttackPrefab;
    public float areaRadius = 2.8f;
    public int areaDamage = 1;
    public float areaWarningDuration = 1.25f;
    public float areaCastDelay = 0.55f;
    public float areaRecoveryTime = 0.85f;
    public LayerMask groundMask = ~0;

    [Header("Animasi")]
    public Animator animator;
    public string walkBoolParam = "IsWalking";
    public string areaAttackTrigger = "AreaAttack";
    public string projectileAttackTrigger = "ProjectileAttack";
    public string dieTrigger = "Die";

    [Header("Audio Serangan (Diputar Random)")]
    public AudioSource sfxAudioSource;
    public AudioClip[] projectileAttackSounds;
    public AudioClip[] areaAttackSounds;
    public AudioClip[] hurtSounds;
    public AudioClip[] deathSounds;
    [Range(0f, 1f)] public float attackVolume = 1f;
    public float minAudioDistance = 3f;
    public float maxAudioDistance = 30f;

    [Header("Audio Dialog/Ejekan Saat Bertarung (Random)")]
    public AudioSource voiceAudioSource;
    public AudioClip[] battleDialogueSounds;
    [Range(0f, 1f)] public float battleVoiceVolume = 0.9f;
    public float minBattleDialogueInterval = 6f;
    public float maxBattleDialogueInterval = 12f;
    public AudioMixerGroup outputMixerGroup;

    [Header("Efek Kematian (Opsional)")]
    public GameObject deathVFXPrefab;

    public int CurrentHealth => currentHealth;
    public float HealthNormalized => maxHealth > 0 ? Mathf.Clamp01((float)currentHealth / maxHealth) : 0f;
    public bool IsDead => isDead;

    FinalBossManager bossManager;
    Transform player;
    PlayerHealth playerHealth;
    NavMeshAgent agent;

    int currentHealth;
    bool isCombatActive;
    bool isCasting;
    bool isDead;
    bool isPausedByDialogue;
    float savedAnimatorSpeed = 1f;
    float nextAttackTime;
    float nextBattleVoiceTime;
    int lastAttackType = -1; // 0 = projectile, 1 = area
    int sameAttackCount;
    int lastProjectileClip = -1;
    int lastAreaClip = -1;
    int lastHurtClip = -1;
    int lastVoiceClip = -1;

    bool hasWalkBool;
    bool hasAreaTrigger;
    bool hasProjectileTrigger;
    bool hasDieTrigger;

    void Awake()
    {
        currentHealth = maxHealth;
        if (animator == null) animator = GetComponentInChildren<Animator>();
        agent = GetComponent<NavMeshAgent>();
        CacheAnimatorParams();
        SetupAudioSources();
    }

    public void Initialize(FinalBossManager manager, Transform targetPlayer)
    {
        bossManager = manager;
        player = targetPlayer;
        currentHealth = maxHealth;
        isDead = false;
        isCasting = false;
        isCombatActive = true;

        if (player != null)
        {
            playerHealth = player.GetComponentInParent<PlayerHealth>()
                ?? player.GetComponentInChildren<PlayerHealth>();
        }

        if (agent != null)
        {
            agent.speed = moveSpeed;
            agent.updateRotation = false;
            agent.stoppingDistance = 0.5f;
        }

        nextAttackTime = Time.time + 1.2f;
        ScheduleNextBattleVoice();
    }

    void Update()
    {
        if (isDead || !isCombatActive || Time.timeScale == 0f || player == null) return;

        if (IsAnyDialogueActive())
        {
            SetDialoguePause(true);
            nextAttackTime += Time.deltaTime;
            nextBattleVoiceTime += Time.deltaTime;
            return;
        }
        else if (isPausedByDialogue)
        {
            SetDialoguePause(false);
        }

        if (playerHealth != null && playerHealth.IsDead)
        {
            StopMovement();
            return;
        }

        // Audio ejekan/dialog acak di tengah pertarungan
        if (Time.time >= nextBattleVoiceTime && battleDialogueSounds != null && battleDialogueSounds.Length > 0)
        {
            if (voiceAudioSource != null && !voiceAudioSource.isPlaying)
            {
                PlayRandomClip(voiceAudioSource, battleDialogueSounds, battleVoiceVolume, ref lastVoiceClip, false);
                ScheduleNextBattleVoice();
            }
        }

        FacePlayer();

        if (isCasting)
        {
            StopMovement();
            return;
        }

        float dist = FlatDistance(transform.position, player.position);

        if (dist <= maxAttackRange && Time.time >= nextAttackTime)
        {
            ChooseAndCastAttack(dist);
            return;
        }

        if (dist > preferredDistance)
        {
            MoveTowardPlayer();
        }
        else
        {
            StopMovement();
        }
    }

    void ChooseAndCastAttack(float dist)
    {
        bool canArea = areaAttackPrefab != null;
        bool canProjectile = projectilePrefab != null;

        if (!canArea && !canProjectile)
        {
            nextAttackTime = Time.time + attackCooldown;
            return;
        }

        int chosenType; // 0 = projectile, 1 = area
        if (canArea && !canProjectile)
        {
            chosenType = 1;
        }
        else if (!canArea)
        {
            chosenType = 0;
        }
        else
        {
            float chance = dist <= closeRangeAreaBoost ? Mathf.Max(areaAttackChance, 0.7f) : areaAttackChance;
            chosenType = Random.value < chance ? 1 : 0;

            // Hindari mengulang jenis serangan yang sama lebih dari 2 kali berturut-turut
            if (chosenType == lastAttackType && sameAttackCount >= 2)
            {
                chosenType = 1 - chosenType;
            }
        }

        if (chosenType == lastAttackType)
            sameAttackCount++;
        else
        {
            lastAttackType = chosenType;
            sameAttackCount = 1;
        }

        if (chosenType == 1)
            StartCoroutine(CastAreaAttack());
        else
            StartCoroutine(CastProjectileAttack());
    }

    IEnumerator CastProjectileAttack()
    {
        isCasting = true;
        StopMovement();

        if (hasProjectileTrigger && animator != null)
            animator.SetTrigger(projectileAttackTrigger);

        PlayRandomClip(sfxAudioSource, projectileAttackSounds, attackVolume, ref lastProjectileClip, true);

        yield return WaitGameplaySeconds(projectileCastDelay);
        if (isDead || (playerHealth != null && playerHealth.IsDead))
        {
            isCasting = false;
            yield break;
        }

        SpawnProjectiles();

        yield return WaitGameplaySeconds(projectileRecoveryTime);
        isCasting = false;
        nextAttackTime = Time.time + attackCooldown;
    }

    void SpawnProjectiles()
    {
        if (projectilePrefab == null || player == null) return;

        Vector3 spawnPos = castPoint != null
            ? castPoint.position
            : transform.position + Vector3.up * 1.45f + transform.forward * 0.75f;

        Vector3 targetPos = player.position + Vector3.up * aimHeightOffset;
        Vector3 baseDir = (targetPos - spawnPos).normalized;
        if (baseDir.sqrMagnitude < 0.001f) baseDir = transform.forward;

        int count = Mathf.Max(1, projectilesPerCast);
        float startAngle = count == 1 ? 0f : -projectileSpreadAngle * (count - 1) * 0.5f;

        for (int i = 0; i < count; i++)
        {
            float angle = startAngle + (i * projectileSpreadAngle);
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * baseDir;
            GameObject projObj = Instantiate(projectilePrefab, spawnPos, Quaternion.LookRotation(dir));

            BossProjectile proj = projObj.GetComponent<BossProjectile>();
            if (proj != null)
            {
                proj.Initialize(transform, dir, projectileDamage);
            }
        }
    }

    IEnumerator CastAreaAttack()
    {
        isCasting = true;
        StopMovement();

        if (hasAreaTrigger && animator != null)
            animator.SetTrigger(areaAttackTrigger);

        PlayRandomClip(sfxAudioSource, areaAttackSounds, attackVolume, ref lastAreaClip, true);

        yield return WaitGameplaySeconds(areaCastDelay);
        if (isDead || (playerHealth != null && playerHealth.IsDead))
        {
            isCasting = false;
            yield break;
        }

        if (areaAttackPrefab != null && player != null)
        {
            Vector3 groundPos = SampleGroundPosition(player.position);
            GameObject aoeObj = Instantiate(areaAttackPrefab, groundPos, Quaternion.identity);

            BossAreaAttack aoe = aoeObj.GetComponent<BossAreaAttack>();
            if (aoe != null)
            {
                aoe.Initialize(player, areaRadius, areaDamage, areaWarningDuration);
            }
        }

        yield return WaitGameplaySeconds(areaRecoveryTime);
        isCasting = false;
        nextAttackTime = Time.time + attackCooldown;
    }

    Vector3 SampleGroundPosition(Vector3 targetPos)
    {
        Vector3 rayOrigin = targetPos + Vector3.up * 2.5f;
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 8f, groundMask, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.IsChildOf(transform)) continue;
            if (player != null && hit.transform.IsChildOf(player.root)) continue;
            return hit.point + Vector3.up * 0.06f;
        }

        return new Vector3(targetPos.x, targetPos.y + 0.06f, targetPos.z);
    }

    public void TakeDamage(int amount)
    {
        if (isDead || !isCombatActive || IsAnyDialogueActive()) return;

        currentHealth = Mathf.Max(0, currentHealth - amount);
        Debug.Log($"Boss terkena serangan! Sisa HP: {currentHealth}/{maxHealth}");

        if (currentHealth > 0)
        {
            PlayRandomClip(sfxAudioSource, hurtSounds, attackVolume * 0.85f, ref lastHurtClip, true);
        }
        else
        {
            Die();
        }
    }

    void Die()
    {
        if (isDead) return;
        isDead = true;
        isCombatActive = false;

        StopAllCoroutines();
        SetDialoguePause(false);
        StopMovement();

        if (agent != null && agent.enabled)
            agent.enabled = false;

        foreach (Collider col in GetComponentsInChildren<Collider>())
            col.enabled = false;

        if (voiceAudioSource != null) voiceAudioSource.Stop();

        if (deathSounds != null && deathSounds.Length > 0)
        {
            int dummy = -1;
            PlayRandomClip(sfxAudioSource, deathSounds, attackVolume, ref dummy, false);
        }

        if (deathVFXPrefab != null)
        {
            GameObject vfx = Instantiate(deathVFXPrefab, transform.position + Vector3.up * 1.2f, Quaternion.identity);
            Destroy(vfx, 3.5f);
        }

        if (hasDieTrigger && animator != null)
            animator.SetTrigger(dieTrigger);

        if (bossManager != null)
            bossManager.OnBossDefeated();

        Destroy(gameObject, destroyAfterDeathDelay);
    }

    void MoveTowardPlayer()
    {
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = false;
            agent.SetDestination(player.position);
        }
        else
        {
            Vector3 dir = player.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
                transform.position += dir.normalized * (moveSpeed * Time.deltaTime);
        }

        if (hasWalkBool && animator != null)
            animator.SetBool(walkBoolParam, true);
    }

    void StopMovement()
    {
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }

        if (hasWalkBool && animator != null)
            animator.SetBool(walkBoolParam, false);
    }

    void FacePlayer()
    {
        Vector3 dir = player.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
        }
    }

    void SetDialoguePause(bool pause)
    {
        if (pause == isPausedByDialogue) return;
        isPausedByDialogue = pause;

        if (pause)
        {
            StopMovement();
            if (animator != null)
            {
                savedAnimatorSpeed = animator.speed;
                animator.speed = 0f;
            }
            if (sfxAudioSource != null && sfxAudioSource.isPlaying) sfxAudioSource.Pause();
            if (voiceAudioSource != null && voiceAudioSource.isPlaying) voiceAudioSource.Pause();
        }
        else
        {
            if (animator != null) animator.speed = savedAnimatorSpeed;
            if (sfxAudioSource != null) sfxAudioSource.UnPause();
            if (voiceAudioSource != null) voiceAudioSource.UnPause();
        }
    }

    IEnumerator WaitGameplaySeconds(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (isDead || (playerHealth != null && playerHealth.IsDead)) yield break;
            if (Time.timeScale > 0f && !IsAnyDialogueActive())
                elapsed += Time.deltaTime;
            yield return null;
        }
    }

    void ScheduleNextBattleVoice()
    {
        float minDelay = Mathf.Max(1f, Mathf.Min(minBattleDialogueInterval, maxBattleDialogueInterval));
        float maxDelay = Mathf.Max(minDelay, Mathf.Max(minBattleDialogueInterval, maxBattleDialogueInterval));
        nextBattleVoiceTime = Time.time + Random.Range(minDelay, maxDelay);
    }

    void PlayRandomClip(AudioSource src, AudioClip[] clips, float volume, ref int lastIndex, bool varyPitch)
    {
        if (src == null || clips == null || clips.Length == 0) return;

        int index = Random.Range(0, clips.Length);
        if (clips.Length > 1 && index == lastIndex)
            index = (index + Random.Range(1, clips.Length)) % clips.Length;

        lastIndex = index;
        AudioClip clip = clips[index];
        if (clip == null) return;

        src.pitch = varyPitch ? Random.Range(0.92f, 1.08f) : 1f;
        src.PlayOneShot(clip, volume);
    }

    void SetupAudioSources()
    {
        AudioSource[] existing = GetComponents<AudioSource>();
        if (sfxAudioSource == null)
            sfxAudioSource = existing.Length > 0 ? existing[0] : gameObject.AddComponent<AudioSource>();
        if (voiceAudioSource == null)
            voiceAudioSource = existing.Length > 1 ? existing[1] : gameObject.AddComponent<AudioSource>();

        sfxAudioSource.playOnAwake = false;
        sfxAudioSource.loop = false;
        sfxAudioSource.spatialBlend = 1f; // 3D untuk suara serangan
        sfxAudioSource.rolloffMode = AudioRolloffMode.Linear;
        sfxAudioSource.minDistance = minAudioDistance;
        sfxAudioSource.maxDistance = maxAudioDistance;

        voiceAudioSource.playOnAwake = false;
        voiceAudioSource.loop = false;
        voiceAudioSource.spatialBlend = 0.25f; // Hampir 2D agar ejekan bos tetap terdengar jelas

        if (outputMixerGroup != null)
        {
            sfxAudioSource.outputAudioMixerGroup = outputMixerGroup;
            voiceAudioSource.outputAudioMixerGroup = outputMixerGroup;
        }
    }

    void CacheAnimatorParams()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.name == walkBoolParam && p.type == AnimatorControllerParameterType.Bool) hasWalkBool = true;
            if (p.name == areaAttackTrigger && p.type == AnimatorControllerParameterType.Trigger) hasAreaTrigger = true;
            if (p.name == projectileAttackTrigger && p.type == AnimatorControllerParameterType.Trigger) hasProjectileTrigger = true;
            if (p.name == dieTrigger && p.type == AnimatorControllerParameterType.Trigger) hasDieTrigger = true;
        }
    }

    bool IsAnyDialogueActive()
    {
        return FinalBossManager.IsDialogueActive || QuestNPC.IsDialogueActive || TarunaCompanion.IsDialogueActive;
    }

    float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, maxAttackRange);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, preferredDistance);
    }
}