using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class TarunaCompanion : MonoBehaviour
{
    public static bool IsDialogueActive { get; private set; }
    public static TarunaCompanion ActiveCombatant { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        IsDialogueActive = false;
        ActiveCombatant = null;
    }

    [Header("Referensi")]
    public Transform player;
    public Animator animator;
    public GameObject promptUI;
    public GameObject dialoguePanel;
    public TextMeshProUGUI dialogueText;

    [Header("Dialog & Kamera")]
    public float interactRange = 3f;
    public float dialogueCamBackOffset = 1.2f;
    public float dialogueCamSideOffset = 1.8f;
    public LayerMask dialogueCamObstacleMask = ~0;
    [TextArea(2, 4)]
    public string[] dialogueLines =
    {
        "Alex: Taruna! Banyak Wolf dan Possessed Archeologist di depan, bantu aku!",
        "Taruna: Tenang, Alex. Aku di belakangmu. Ayo habisi mereka!"
    };

    [Header("Pergerakan & Pertarungan")]
    public float moveSpeed = 4.2f;
    public float rotationSpeed = 10f;
    public float gravity = -20f;
    public float followStopDistance = 2.5f;
    public float enemyDetectRange = 18f;
    public float attackRange = 1.6f;
    public int attackDamage = 1;
    public float attackCooldown = 1.2f;

    [Header("Darah (HP)")]
    public int maxHealth = 10;
    public float destroyAfterDeathDelay = 4.2f;

    [Header("Suara Serangan (Audio)")]
    [Tooltip("Boleh dikosongkan, script akan mencari atau membuat AudioSource otomatis")]
    public AudioSource audioSource;
    public AudioClip punchSound;
    [Tooltip("Opsional: jika kosong akan otomatis memakai Punch Sound")]
    public AudioClip kickSound;
    [Range(0f, 1f)] public float attackVolume = 1f;
    [Tooltip("Jeda sebelum suara berbunyi agar pas dengan frame pukulan/tendangan animasi (detik)")]
    public float attackSoundDelay = 0f;
    public bool use3DAudio = true;
    public float minAudioDistance = 2f;
    public float maxAudioDistance = 20f;
    [Tooltip("Opsional: sambungkan ke AudioMixerGroup jika menggunakan Audio Mixer")]
    public AudioMixerGroup outputMixerGroup;

    public bool IsDead => isDead;

    CharacterController controller;
    Camera mainCam;
    Animator playerAnimator;
    PlayerHealth playerHealth;
    Transform currentEnemy;
    readonly List<MonoBehaviour> disabledPlayerScripts = new List<MonoBehaviour>();

    static readonly HashSet<string> LockScriptNames = new HashSet<string>
    {
        "PlayerController", "Gun", "GrenadeThrower", "Flashlight"
    };

    int currentHealth;
    int lineIndex;
    bool hasJoined;
    bool inDialogue;
    bool isDead;
    bool useKick;
    float verticalSpeed;
    float nextAttackTime;
    float nextScanTime;
    Vector3 dialogueCamPos;
    Quaternion dialogueCamRot;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        mainCam = ResolveMainCamera();
        currentHealth = maxHealth;

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        if (player != null)
        {
            playerAnimator = player.GetComponentInChildren<Animator>();
            playerHealth = player.GetComponentInParent<PlayerHealth>() ?? player.GetComponentInChildren<PlayerHealth>();
        }

        SetupAudioSource();

        if (promptUI != null) promptUI.SetActive(false);
        if (dialoguePanel != null) dialoguePanel.SetActive(false);

        Debug.Assert(player != null, "TarunaCompanion: objek ber-tag Player tidak ditemukan.", this);
        Debug.Assert(animator != null, "TarunaCompanion: Animator Taruna belum terpasang.", this);
        Debug.Assert(dialoguePanel != null && dialogueText != null, "TarunaCompanion: UI Dialog belum dihubungkan.", this);
        Debug.Assert(gameObject.layer != LayerMask.NameToLayer("Default"), "TarunaCompanion: pindahkan Taruna ke Layer 'Ally' agar bebas friendly fire.", this);
    }

    void SetupAudioSource()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.volume = 1f;
        audioSource.spatialBlend = use3DAudio ? 1f : 0f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
        audioSource.minDistance = minAudioDistance;
        audioSource.maxDistance = maxAudioDistance;

        if (outputMixerGroup != null)
            audioSource.outputAudioMixerGroup = outputMixerGroup;
    }

    void Update()
    {
        if (isDead || Time.timeScale == 0f || player == null) return;

        if (playerHealth != null && playerHealth.IsDead)
        {
            if (inDialogue) EndDialogue();
            if (promptUI != null && promptUI.activeSelf) promptUI.SetActive(false);
            if (animator != null) animator.SetBool("IsRunning", false);
            ApplyGravityOnly();
            return;
        }

        if (inDialogue)
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                AdvanceDialogue();
            return;
        }

        if (!hasJoined)
        {
            float distToPlayer = FlatDistance(transform.position, player.position);
            bool canTalk = distToPlayer <= interactRange;
            if (promptUI != null && promptUI.activeSelf != canTalk)
                promptUI.SetActive(canTalk);

            if (canTalk && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                StartDialogue();

            ApplyGravityOnly();
            return;
        }

        UpdateCombatAndFollow();
    }

    void LateUpdate()
    {
        if (!inDialogue || mainCam == null || Time.timeScale == 0f) return;
        mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, dialogueCamPos, Time.deltaTime * 6f);
        mainCam.transform.rotation = Quaternion.Slerp(mainCam.transform.rotation, dialogueCamRot, Time.deltaTime * 6f);
    }

    Camera ResolveMainCamera()
    {
        if (Camera.main != null) return Camera.main;
        ThirdPersonCamera tpc = FindFirstObjectByType<ThirdPersonCamera>();
        return tpc != null ? tpc.GetComponent<Camera>() : null;
    }

    void StartDialogue()
    {
        if (dialogueLines == null || dialogueLines.Length == 0)
        {
            JoinAlex();
            return;
        }

        if (mainCam == null) mainCam = ResolveMainCamera();

        inDialogue = true;
        IsDialogueActive = true;
        lineIndex = 0;

        if (promptUI != null) promptUI.SetActive(false);
        if (dialoguePanel != null) dialoguePanel.SetActive(true);
        if (dialogueText != null) dialogueText.text = dialogueLines[0];

        LockPlayer(true);

        Vector3 dir = transform.position - player.position;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.001f ? dir.normalized : transform.forward;

        player.rotation = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.LookRotation(-dir);

        if (animator != null)
        {
            animator.SetBool("IsRunning", false);
            animator.SetBool("IsTalking", true);
        }

        Vector3 mid = (player.position + transform.position) * 0.5f + Vector3.up * 1.35f;
        Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
        Vector3 desiredPos = mid - dir * dialogueCamBackOffset + side * dialogueCamSideOffset + Vector3.up * 0.25f;

        if (Physics.Linecast(mid, desiredPos, out RaycastHit hit, dialogueCamObstacleMask, QueryTriggerInteraction.Ignore))
            desiredPos = hit.point + hit.normal * 0.2f;

        dialogueCamPos = desiredPos;
        Vector3 lookDir = mid - desiredPos;
        dialogueCamRot = lookDir.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(lookDir.normalized)
            : Quaternion.LookRotation(dir);
    }

    void AdvanceDialogue()
    {
        lineIndex++;
        if (lineIndex < dialogueLines.Length)
        {
            if (dialogueText != null) dialogueText.text = dialogueLines[lineIndex];
            return;
        }

        EndDialogue();
        JoinAlex();
    }

    void EndDialogue()
    {
        inDialogue = false;
        IsDialogueActive = false;
        if (dialoguePanel != null) dialoguePanel.SetActive(false);
        if (animator != null) animator.SetBool("IsTalking", false);
        LockPlayer(false);
    }

    void JoinAlex()
    {
        hasJoined = true;
        ActiveCombatant = this;
        if (promptUI != null) promptUI.SetActive(false);
    }

    void LockPlayer(bool locked)
    {
        if (player == null) return;

        if (locked)
        {
            disabledPlayerScripts.Clear();
            MonoBehaviour[] allScripts = player.GetComponentsInChildren<MonoBehaviour>(true);

            // PlayerDash.OnDisable() re-enables extra scripts, so disable it first.
            foreach (MonoBehaviour mb in allScripts)
            {
                if (mb != null && mb.enabled && mb.GetType().Name == "PlayerDash")
                {
                    mb.enabled = false;
                    disabledPlayerScripts.Add(mb);
                }
            }

            foreach (MonoBehaviour mb in allScripts)
            {
                if (mb != null && mb.enabled && LockScriptNames.Contains(mb.GetType().Name))
                {
                    mb.enabled = false;
                    disabledPlayerScripts.Add(mb);
                }
            }

            if (playerAnimator != null)
            {
                playerAnimator.SetFloat("MoveX", 0f);
                playerAnimator.SetFloat("MoveY", 0f);
            }
        }
        else
        {
            foreach (MonoBehaviour mb in disabledPlayerScripts)
            {
                if (mb != null) mb.enabled = true;
            }
            disabledPlayerScripts.Clear();
        }
    }

    void UpdateCombatAndFollow()
    {
        if (Time.time >= nextScanTime || !IsEnemyAlive(currentEnemy))
        {
            currentEnemy = FindNearestEnemy();
            nextScanTime = Time.time + 0.25f;
        }

        if (currentEnemy != null)
        {
            float dist = FlatDistance(transform.position, currentEnemy.position);
            FaceTarget(currentEnemy.position);

            if (dist > attackRange)
            {
                MoveToward(currentEnemy.position);
            }
            else
            {
                ApplyGravityOnly();
                if (animator != null) animator.SetBool("IsRunning", false);
                if (Time.time >= nextAttackTime)
                {
                    PerformMeleeAttack(currentEnemy);
                    nextAttackTime = Time.time + attackCooldown;
                }
            }
            return;
        }

        float distToPlayer = FlatDistance(transform.position, player.position);
        if (distToPlayer > followStopDistance)
        {
            FaceTarget(player.position);
            MoveToward(player.position);
        }
        else
        {
            ApplyGravityOnly();
            if (animator != null) animator.SetBool("IsRunning", false);
        }
    }

    bool IsEnemyAlive(Transform enemy)
    {
        if (enemy == null || !enemy.gameObject.activeInHierarchy) return false;
        WolfAI wolf = enemy.GetComponentInParent<WolfAI>();
        if (wolf != null) return wolf.isActiveAndEnabled;
        ZombieAI zombie = enemy.GetComponentInParent<ZombieAI>();
        if (zombie != null) return zombie.isActiveAndEnabled;
        return false;
    }

    Transform FindNearestEnemy()
    {
        Transform best = null;
        float bestDist = enemyDetectRange;

        foreach (WolfAI wolf in FindObjectsByType<WolfAI>(FindObjectsSortMode.None))
        {
            if (wolf == null || !wolf.isActiveAndEnabled) continue;
            float d = FlatDistance(transform.position, wolf.transform.position);
            if (d < bestDist)
            {
                bestDist = d;
                best = wolf.transform;
            }
        }

        foreach (ZombieAI zombie in FindObjectsByType<ZombieAI>(FindObjectsSortMode.None))
        {
            if (zombie == null || !zombie.isActiveAndEnabled) continue;
            float d = FlatDistance(transform.position, zombie.transform.position);
            if (d < bestDist)
            {
                bestDist = d;
                best = zombie.transform;
            }
        }

        return best;
    }

    void PerformMeleeAttack(Transform target)
    {
        useKick = !useKick;
        if (animator != null) animator.SetTrigger(useKick ? "Kick" : "Punch");

        PlayAttackSound(useKick);

        WolfAI wolf = target.GetComponentInParent<WolfAI>() ?? target.GetComponentInChildren<WolfAI>();
        if (wolf != null)
        {
            wolf.TakeDamage(attackDamage);
            return;
        }

        ZombieHealth zombie = target.GetComponentInParent<ZombieHealth>() ?? target.GetComponentInChildren<ZombieHealth>();
        if (zombie != null)
        {
            zombie.TakeDamage(attackDamage);
        }
    }

    void PlayAttackSound(bool isKick)
    {
        AudioClip clip = isKick
            ? (kickSound != null ? kickSound : punchSound)
            : (punchSound != null ? punchSound : kickSound);

        if (clip == null || audioSource == null) return;

        if (attackSoundDelay > 0f)
            StartCoroutine(PlayAttackSoundDelayed(clip, attackSoundDelay));
        else
            PlayOneShotWithPitch(clip);
    }

    IEnumerator PlayAttackSoundDelayed(AudioClip clip, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (isDead || (playerHealth != null && playerHealth.IsDead) || clip == null || audioSource == null)
            yield break;

        PlayOneShotWithPitch(clip);
    }

    void PlayOneShotWithPitch(AudioClip clip)
    {
        audioSource.pitch = Random.Range(0.92f, 1.08f);
        audioSource.PlayOneShot(clip, attackVolume);
    }

    public void TakeEnemyDamage(int amount)
    {
        if (isDead || inDialogue) return;

        currentHealth -= amount;
        if (currentHealth <= 0)
            Die();
    }

    void Die()
    {
        if (isDead) return;
        isDead = true;

        StopAllCoroutines();
        if (audioSource != null) audioSource.Stop();

        if (ActiveCombatant == this) ActiveCombatant = null;
        if (promptUI != null) promptUI.SetActive(false);

        if (animator != null)
        {
            animator.SetBool("IsRunning", false);
            animator.SetBool("IsTalking", false);
            animator.SetTrigger("Die");
        }

        if (controller != null) controller.enabled = false;
        foreach (Collider col in GetComponentsInChildren<Collider>()) col.enabled = false;

        Destroy(gameObject, destroyAfterDeathDelay);
    }

    // shortcut: uses CharacterController without NavMesh, upgrade to NavMeshAgent if maps have tight mazes
    void MoveToward(Vector3 targetPos)
    {
        Vector3 dir = targetPos - transform.position;
        dir.y = 0f;
        Vector3 move = (dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.zero) * moveSpeed;

        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += gravity * Time.deltaTime;
        move.y = verticalSpeed;

        controller.Move(move * Time.deltaTime);
        if (animator != null) animator.SetBool("IsRunning", true);
    }

    void ApplyGravityOnly()
    {
        if (!controller.enabled) return;
        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += gravity * Time.deltaTime;
        controller.Move(new Vector3(0f, verticalSpeed, 0f) * Time.deltaTime);
    }

    void FaceTarget(Vector3 targetPos)
    {
        Vector3 dir = targetPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized), rotationSpeed * Time.deltaTime);
    }

    float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    void OnDestroy()
    {
        if (inDialogue) EndDialogue();
        if (ActiveCombatant == this) ActiveCombatant = null;
    }
}