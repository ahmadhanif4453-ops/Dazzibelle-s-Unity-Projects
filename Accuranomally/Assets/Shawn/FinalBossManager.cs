using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class FinalBossManager : MonoBehaviour
{
    public static bool IsDialogueActive { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        IsDialogueActive = false;
    }

    enum EncounterState
    {
        WaitingForObjective,
        IntroDialogue,
        BossActive,
        WaitingClosingDialogue,
        ClosingDialogue,
        Finished
    }

    [Header("Referensi Utama")]
    public Transform player;
    public LevelObjectiveManager objectiveManager;
    [Tooltip("Taruh objek bos di dalam scene (nonaktifkan sejak awal; skrip mengaturnya otomatis)")]
    public FinalBossAI bossAI;
    [Tooltip("Opsional: hanya dipakai sebagai cadangan jika Spawn In Front Of Player dimatikan")]
    public Transform bossSpawnPoint;
    [Tooltip("Centang jika ingin bos sudah terlihat saat dialog intro berlangsung")]
    public bool showBossDuringIntroDialogue = false;
    public bool clearRemainingZombiesOnBossSpawn = true;

    [Header("Spawn di Depan Player")]
    [Tooltip("Jika dicentang, bos selalu muncul di depan hadapan player di mana pun player berada")]
    public bool spawnInFrontOfPlayer = true;
    [Tooltip("Mati = ikut arah hadap badan player. Aktif = ikut arah pandang kamera")]
    public bool useCameraFacingDirection = false;
    public float spawnDistanceInFront = 4.5f;
    public float minSpawnDistance = 1.8f;
    [Tooltip("Jarak aman minimal antara badan bos dan permukaan dinding")]
    public float wallClearance = 0.75f;
    public LayerMask spawnObstacleMask = ~0;
    public LayerMask groundMask = ~0;

    [Header("Efek & Audio Spawn Bos (Opsional)")]
    public GameObject bossSpawnVFXPrefab;
    public AudioClip bossSpawnSound;
    [Range(0f, 1f)] public float spawnSoundVolume = 1f;

    [Header("UI Dialog (Pakai Ulang DialoguePanel)")]
    public GameObject dialoguePanel;
    public TextMeshProUGUI dialogueText;
    public float closingDialogueDelay = 0.8f;

    [Header("Kamera Dialog")]
    public float dialogueLookHeight = 1.5f;
    public float dialogueCamBackOffset = 1.5f;
    public float dialogueCamSideOffset = 1.6f;
    public LayerMask dialogueCamObstacleMask = ~0;

    [Header("UI Health Bar Bos (Gaya Minecraft)")]
    public GameObject bossBarRoot;
    public TMP_Text bossNameText;
    public string bossDisplayName = "PROFESOR ANOMALI";
    public Image bossHealthFill;
    [Tooltip("Opsional: bar kedua warna putih/kuning di belakang fill utama yang turun lebih lambat")]
    public Image bossHealthDelayedFill;
    public float healthLerpSpeed = 8f;
    public float delayedLerpSpeed = 2.2f;

    [Header("Dialog Intro (Muncul Setelah 20 Eliminasi)")]
    [TextArea(2, 4)]
    public string[] introDialogueLines =
    {
        "Suara Misterius: Luar biasa... dua puluh eksperimen terbaikku telah kau musnahkan.",
        "Alex: Siapa di sana?! Keluar dan tunjukkan dirimu!",
        "Profesor Anomali: Aku pencipta semua kegilaan ini. Bersiaplah menghadapi akhir perjalananmu!"
    };

    [Header("Dialog Penutup (Muncul Setelah Bos Kalah)")]
    [TextArea(2, 4)]
    public string[] closingDialogueLines =
    {
        "Profesor Anomali: Tidak mungkin... kalkulasiku tidak pernah gagal...",
        "Alex: Semuanya sudah berakhir. Waktunya keluar dari tempat ini!"
    };

    [Header("Audio Dialog Bos (Diputar Random)")]
    public AudioSource voiceAudioSource;
    public AudioClip[] randomDialogueSounds;
    [Range(0f, 1f)] public float dialogueVoiceVolume = 1f;
    public AudioMixerGroup outputMixerGroup;

    Camera mainCam;
    ThirdPersonCamera thirdPersonCam;
    Animator playerAnimator;
    PlayerHealth playerHealth;
    readonly List<MonoBehaviour> disabledPlayerScripts = new List<MonoBehaviour>();

    static readonly HashSet<string> LockScriptNames = new HashSet<string>
    {
        "PlayerController", "Gun", "GrenadeThrower", "Flashlight"
    };

    static readonly float[] SearchAngles = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 125f, -125f, 155f, -155f, 180f };

    EncounterState state = EncounterState.WaitingForObjective;
    string[] activeLines;
    int lineIndex;
    int lastVoiceIndex = -1;
    bool inDialogue;
    bool disabledThirdPersonCam;
    bool hasResolvedSpawnPos;
    Vector3 resolvedBossSpawnPos;
    Vector3 dialogueCamPos;
    Quaternion dialogueCamRot;

    void Start()
    {
        mainCam = ResolveMainCamera();
        thirdPersonCam = FindFirstObjectByType<ThirdPersonCamera>();

        if (objectiveManager == null)
        {
            objectiveManager = LevelObjectiveManager.Instance != null
                ? LevelObjectiveManager.Instance
                : FindFirstObjectByType<LevelObjectiveManager>();
        }

        ResolvePlayer();

        if (dialoguePanel != null) dialoguePanel.SetActive(false);
        if (bossBarRoot != null) bossBarRoot.SetActive(false);
        if (bossNameText != null) bossNameText.text = bossDisplayName;

        if (bossAI != null && !showBossDuringIntroDialogue)
        {
            bossAI.gameObject.SetActive(false);
        }

        SetupVoiceAudioSource();
    }

    void Update()
    {
        if (Time.timeScale == 0f || player == null) return;

        if (playerHealth != null && playerHealth.IsDead)
        {
            if (inDialogue) EndDialogue(false);
            if (bossBarRoot != null && bossBarRoot.activeSelf) bossBarRoot.SetActive(false);
            return;
        }

        switch (state)
        {
            case EncounterState.WaitingForObjective:
                if (objectiveManager != null && objectiveManager.IsTargetReached)
                {
                    StartIntroDialogue();
                }
                break;

            case EncounterState.IntroDialogue:
            case EncounterState.ClosingDialogue:
                Keyboard kb = Keyboard.current;
                if (kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                {
                    AdvanceDialogue();
                }
                break;

            case EncounterState.BossActive:
                UpdateBossHealthBar();
                break;
        }
    }

    void LateUpdate()
    {
        if (!inDialogue || mainCam == null || Time.timeScale == 0f) return;
        mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, dialogueCamPos, Time.deltaTime * 6f);
        mainCam.transform.rotation = Quaternion.Slerp(mainCam.transform.rotation, dialogueCamRot, Time.deltaTime * 6f);
    }

    void StartIntroDialogue()
    {
        state = EncounterState.IntroDialogue;

        if (objectiveManager != null)
            objectiveManager.SetObjectiveHUDVisible(false);

        FreezeRemainingZombies();

        resolvedBossSpawnPos = ResolveBossSpawnPosition();
        hasResolvedSpawnPos = true;

        if (showBossDuringIntroDialogue && bossAI != null)
        {
            ActivateBossAtPosition(resolvedBossSpawnPos);
        }

        StartDialogue(introDialogueLines, resolvedBossSpawnPos, true);
    }

    void SpawnAndStartBossFight()
    {
        state = EncounterState.BossActive;

        if (clearRemainingZombiesOnBossSpawn)
            ClearRemainingZombies();

        if (bossAI == null)
        {
            Debug.LogError("FinalBossManager: slot Boss AI belum diisi!");
            return;
        }

        if (!hasResolvedSpawnPos)
        {
            resolvedBossSpawnPos = ResolveBossSpawnPosition();
            hasResolvedSpawnPos = true;
        }

        ActivateBossAtPosition(resolvedBossSpawnPos);
        bossAI.Initialize(this, player);

        if (bossSpawnVFXPrefab != null)
        {
            GameObject vfx = Instantiate(bossSpawnVFXPrefab, bossAI.transform.position + Vector3.up * 0.5f, Quaternion.identity);
            Destroy(vfx, 3.5f);
        }

        if (bossSpawnSound != null)
        {
            AudioSource.PlayClipAtPoint(bossSpawnSound, bossAI.transform.position, spawnSoundVolume);
        }

        if (bossHealthFill != null) bossHealthFill.fillAmount = 1f;
        if (bossHealthDelayedFill != null) bossHealthDelayedFill.fillAmount = 1f;
        if (bossNameText != null) bossNameText.text = bossDisplayName;
        if (bossBarRoot != null) bossBarRoot.SetActive(true);
    }

    Vector3 ResolveBossSpawnPosition()
    {
        if (!spawnInFrontOfPlayer || player == null)
        {
            if (bossSpawnPoint != null) return bossSpawnPoint.position;
            if (bossAI != null) return bossAI.transform.position;
            return player != null ? player.position : Vector3.zero;
        }

        Vector3 baseForward = GetPlayerForwardFlat();
        Vector3 origin = player.position + Vector3.up * 1.1f;
        const float probeRadius = 0.35f;
        float extraPadding = Mathf.Max(0f, wallClearance - probeRadius);
        float desiredDist = Mathf.Max(minSpawnDistance, spawnDistanceInFront);

        bool foundFallback = false;
        float bestFallbackDist = -1f;
        Vector3 bestFallbackPos = player.position + baseForward * minSpawnDistance;

        for (int i = 0; i < SearchAngles.Length; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, SearchAngles[i], 0f) * baseForward;
            dir.y = 0f;
            dir.Normalize();

            float clearDist = desiredDist;
            if (TryGetClearHit(origin, dir, desiredDist, probeRadius, spawnObstacleMask, out RaycastHit wallHit))
            {
                clearDist = Mathf.Max(0f, wallHit.distance - extraPadding);
            }

            Vector3 horizontalPos = player.position + dir * clearDist;
            Vector3 snappedPos = SnapToGroundAndNavMesh(horizontalPos, player.position, out bool validOnNavMesh);

            if (clearDist >= minSpawnDistance && validOnNavMesh)
            {
                return snappedPos;
            }

            if (clearDist > bestFallbackDist)
            {
                bestFallbackDist = clearDist;
                bestFallbackPos = snappedPos;
                foundFallback = true;
            }
        }

        if (foundFallback && bestFallbackDist >= 0.8f)
        {
            return bestFallbackPos;
        }

        if (bossSpawnPoint != null) return bossSpawnPoint.position;
        return bestFallbackPos;
    }

    Vector3 GetPlayerForwardFlat()
    {
        if (mainCam == null) mainCam = ResolveMainCamera();

        Vector3 fwd = (useCameraFacingDirection && mainCam != null)
            ? mainCam.transform.forward
            : player.forward;

        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.001f && mainCam != null)
        {
            fwd = mainCam.transform.forward;
            fwd.y = 0f;
        }
        return fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
    }

    Vector3 SnapToGroundAndNavMesh(Vector3 horizontalPos, Vector3 playerRefPos, out bool validOnNavMesh)
    {
        validOnNavMesh = false;
        Vector3 rayOrigin = new Vector3(horizontalPos.x, playerRefPos.y + 1.5f, horizontalPos.z);
        Vector3 groundPos = new Vector3(horizontalPos.x, playerRefPos.y, horizontalPos.z);

        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 5f, groundMask, QueryTriggerInteraction.Ignore);
        if (hits.Length > 0)
        {
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (ShouldIgnoreAsObstacle(hit.collider)) continue;
                groundPos = hit.point;
                break;
            }
        }

        if (NavMesh.SamplePosition(groundPos, out NavMeshHit navHit, 1.5f, NavMesh.AllAreas))
        {
            Vector3 pChest = playerRefPos + Vector3.up * 1.0f;
            Vector3 bChest = navHit.position + Vector3.up * 1.0f;
            Vector3 seg = bChest - pChest;
            float segDist = seg.magnitude;

            if (segDist <= 0.1f || !TryGetClearHit(pChest, seg / segDist, segDist, 0.2f, spawnObstacleMask, out _))
            {
                validOnNavMesh = true;
                return navHit.position;
            }
        }

        return groundPos;
    }

    void ActivateBossAtPosition(Vector3 spawnPos)
    {
        if (bossAI == null) return;

        bossAI.transform.position = spawnPos;

        if (player != null)
        {
            Vector3 look = player.position - spawnPos;
            look.y = 0f;
            if (look.sqrMagnitude > 0.001f)
                bossAI.transform.rotation = Quaternion.LookRotation(look.normalized);
        }
        else if (bossSpawnPoint != null)
        {
            bossAI.transform.rotation = bossSpawnPoint.rotation;
        }

        if (!bossAI.gameObject.activeSelf)
            bossAI.gameObject.SetActive(true);

        NavMeshAgent agent = bossAI.GetComponent<NavMeshAgent>();
        if (agent != null && agent.enabled)
        {
            agent.Warp(spawnPos);
        }
    }

    public void OnBossDefeated()
    {
        if (state != EncounterState.BossActive) return;

        state = EncounterState.WaitingClosingDialogue;
        if (bossBarRoot != null) bossBarRoot.SetActive(false);

        ClearActiveBossAttacks();
        StartCoroutine(DelayedClosingDialogue());
    }

    IEnumerator DelayedClosingDialogue()
    {
        if (closingDialogueDelay > 0f)
            yield return new WaitForSeconds(closingDialogueDelay);

        if (playerHealth != null && playerHealth.IsDead) yield break;

        state = EncounterState.ClosingDialogue;
        StartDialogue(closingDialogueLines, Vector3.zero, false);
    }

    void UpdateBossHealthBar()
    {
        if (bossAI == null) return;

        float targetFill = bossAI.HealthNormalized;

        if (bossHealthFill != null)
        {
            bossHealthFill.fillAmount = Mathf.Lerp(bossHealthFill.fillAmount, targetFill, Time.deltaTime * healthLerpSpeed);
        }

        if (bossHealthDelayedFill != null)
        {
            if (bossHealthDelayedFill.fillAmount > targetFill)
                bossHealthDelayedFill.fillAmount = Mathf.Lerp(bossHealthDelayedFill.fillAmount, targetFill, Time.deltaTime * delayedLerpSpeed);
            else
                bossHealthDelayedFill.fillAmount = targetFill;
        }
    }

    void StartDialogue(string[] lines, Vector3 focusWorldPos, bool hasFocusTarget)
    {
        activeLines = lines;
        if (activeLines == null || activeLines.Length == 0)
        {
            FinishCurrentDialoguePhase();
            return;
        }

        if (mainCam == null) mainCam = ResolveMainCamera();
        if (thirdPersonCam == null) thirdPersonCam = FindFirstObjectByType<ThirdPersonCamera>();

        inDialogue = true;
        IsDialogueActive = true;
        lineIndex = 0;

        if (dialoguePanel != null) dialoguePanel.SetActive(true);
        if (dialogueText != null) dialogueText.text = activeLines[0];

        PlayRandomDialogueVoice();
        LockPlayer(true);

        if (thirdPersonCam != null && thirdPersonCam.enabled)
        {
            thirdPersonCam.enabled = false;
            disabledThirdPersonCam = true;
        }

        Vector3 dir = GetPlayerForwardFlat();
        if (hasFocusTarget)
        {
            Vector3 toTarget = focusWorldPos - player.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.001f) dir = toTarget.normalized;
        }

        player.rotation = Quaternion.LookRotation(dir);
        ComputeSafeDialogueCamera(dir, focusWorldPos, hasFocusTarget);
    }

    void ComputeSafeDialogueCamera(Vector3 dir, Vector3 focusWorldPos, bool hasFocusTarget)
    {
        const float camRadius = 0.22f;
        Vector3 playerAnchor = player.position + Vector3.up * dialogueLookHeight;
        Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;

        Vector3 lookTarget;
        Vector3[] candidates;

        if (hasFocusTarget)
        {
            float focusDist = Mathf.Min(FlatDistance(player.position, focusWorldPos), 5f);
            lookTarget = player.position + dir * (focusDist * 0.55f) + Vector3.up * dialogueLookHeight;

            candidates = new[]
            {
                playerAnchor - dir * dialogueCamBackOffset + side * dialogueCamSideOffset + Vector3.up * 0.25f,
                playerAnchor - dir * dialogueCamBackOffset - side * dialogueCamSideOffset + Vector3.up * 0.25f,
                playerAnchor - dir * Mathf.Max(dialogueCamBackOffset, 1.8f) + Vector3.up * 0.45f
            };
        }
        else
        {
            lookTarget = playerAnchor;

            candidates = new[]
            {
                playerAnchor + dir * dialogueCamBackOffset + side * dialogueCamSideOffset + Vector3.up * 0.2f,
                playerAnchor + dir * dialogueCamBackOffset - side * dialogueCamSideOffset + Vector3.up * 0.2f,
                playerAnchor - dir * Mathf.Max(dialogueCamBackOffset, 1.8f) + Vector3.up * 0.45f
            };
        }

        Vector3 bestPos = playerAnchor - dir * 0.8f + Vector3.up * 0.35f;
        float bestScore = -1f;

        for (int i = 0; i < candidates.Length; i++)
        {
            Vector3 toCand = candidates[i] - playerAnchor;
            float targetDist = toCand.magnitude;
            if (targetDist < 0.01f) continue;

            Vector3 rayDir = toCand / targetDist;
            float clampedDist = targetDist;

            if (TryGetClearHit(playerAnchor, rayDir, targetDist, camRadius, dialogueCamObstacleMask, out RaycastHit hit))
            {
                clampedDist = Mathf.Max(0.15f, hit.distance - 0.1f);
            }

            Vector3 candidatePos = playerAnchor + rayDir * clampedDist;

            // Pastikan garis pandang dari posisi kamera ke titik fokus tidak terhalang tembok
            Vector3 toLook = lookTarget - candidatePos;
            float lookDist = toLook.magnitude;
            bool viewClear = lookDist <= 0.1f ||
                !TryGetClearHit(candidatePos, toLook / lookDist, lookDist, 0.15f, dialogueCamObstacleMask, out _);

            float score = clampedDist + (viewClear ? 5f : 0f) + (i == 0 ? 0.05f : 0f);
            if (score > bestScore)
            {
                bestScore = score;
                bestPos = candidatePos;
            }
        }

        dialogueCamPos = bestPos;
        Vector3 finalLookDir = lookTarget - bestPos;
        dialogueCamRot = finalLookDir.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(finalLookDir.normalized)
            : Quaternion.LookRotation(dir);
    }

    bool TryGetClearHit(Vector3 origin, Vector3 direction, float maxDist, float sphereRadius, LayerMask mask, out RaycastHit bestHit)
    {
        bestHit = default;
        if (direction.sqrMagnitude < 0.0001f || maxDist <= 0f) return false;

        Vector3 dir = direction.normalized;
        RaycastHit[] hits = Physics.SphereCastAll(origin, sphereRadius, dir, maxDist, mask, QueryTriggerInteraction.Ignore);
        if (hits.Length == 0) return false;

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (ShouldIgnoreAsObstacle(hit.collider)) continue;
            bestHit = hit;
            return true;
        }
        return false;
    }

    bool ShouldIgnoreAsObstacle(Collider col)
    {
        if (col == null || col.isTrigger) return true;
        Transform t = col.transform;
        Transform playerRoot = playerHealth != null ? playerHealth.transform : player;

        if (playerRoot != null && t.IsChildOf(playerRoot)) return true;
        if (bossAI != null && t.IsChildOf(bossAI.transform)) return true;
        if (t.GetComponentInParent<ZombieAI>() != null) return true;
        if (t.GetComponentInParent<WolfAI>() != null) return true;
        if (t.GetComponentInParent<TarunaCompanion>() != null) return true;
        if (t.GetComponentInParent<QuestNPC>() != null) return true;
        if (t.GetComponentInParent<BossProjectile>() != null) return true;
        if (t.GetComponentInParent<BossAreaAttack>() != null) return true;
        return false;
    }

    void AdvanceDialogue()
    {
        lineIndex++;
        if (activeLines != null && lineIndex < activeLines.Length)
        {
            if (dialogueText != null) dialogueText.text = activeLines[lineIndex];
            PlayRandomDialogueVoice();
            return;
        }

        EndDialogue(true);
        FinishCurrentDialoguePhase();
    }

    void FinishCurrentDialoguePhase()
    {
        if (state == EncounterState.IntroDialogue)
        {
            SpawnAndStartBossFight();
        }
        else if (state == EncounterState.ClosingDialogue)
        {
            state = EncounterState.Finished;
            if (objectiveManager != null)
            {
                objectiveManager.CompleteLevelFromNPC();
            }
        }
    }

    void EndDialogue(bool restorePlayerControl)
    {
        inDialogue = false;
        IsDialogueActive = false;
        activeLines = null;

        if (dialoguePanel != null) dialoguePanel.SetActive(false);

        if (restorePlayerControl)
        {
            LockPlayer(false);
            if (disabledThirdPersonCam && thirdPersonCam != null)
                thirdPersonCam.enabled = true;
        }
        else
        {
            disabledPlayerScripts.Clear();
        }

        disabledThirdPersonCam = false;
    }

    void PlayRandomDialogueVoice()
    {
        if (voiceAudioSource == null || randomDialogueSounds == null || randomDialogueSounds.Length == 0) return;

        int index = UnityEngine.Random.Range(0, randomDialogueSounds.Length);
        if (randomDialogueSounds.Length > 1 && index == lastVoiceIndex)
            index = (index + UnityEngine.Random.Range(1, randomDialogueSounds.Length)) % randomDialogueSounds.Length;

        lastVoiceIndex = index;
        AudioClip clip = randomDialogueSounds[index];
        if (clip == null) return;

        voiceAudioSource.Stop();
        voiceAudioSource.clip = clip;
        voiceAudioSource.volume = dialogueVoiceVolume;
        voiceAudioSource.Play();
    }

    void FreezeRemainingZombies()
    {
        foreach (ZombieAI zombie in FindObjectsByType<ZombieAI>(FindObjectsSortMode.None))
        {
            if (zombie == null) continue;
            zombie.enabled = false;

            NavMeshAgent agent = zombie.GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }

            Animator anim = zombie.GetComponentInChildren<Animator>();
            if (anim != null) anim.SetBool("isWalking", false);
        }
    }

    void ClearRemainingZombies()
    {
        foreach (ZombieAI zombie in FindObjectsByType<ZombieAI>(FindObjectsSortMode.None))
        {
            if (zombie != null) Destroy(zombie.gameObject);
        }
    }

    void ClearActiveBossAttacks()
    {
        foreach (BossProjectile proj in FindObjectsByType<BossProjectile>(FindObjectsSortMode.None))
        {
            if (proj != null) Destroy(proj.gameObject);
        }
        foreach (BossAreaAttack aoe in FindObjectsByType<BossAreaAttack>(FindObjectsSortMode.None))
        {
            if (aoe != null) Destroy(aoe.gameObject);
        }
    }

    void LockPlayer(bool locked)
    {
        if (player == null) return;

        if (locked)
        {
            disabledPlayerScripts.Clear();
            MonoBehaviour[] allScripts = player.GetComponentsInChildren<MonoBehaviour>(true);

            // PlayerDash.OnDisable() mengaktifkan ulang skrip lain, jadi nonaktifkan lebih dulu.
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

    void ResolvePlayer()
    {
        if (player == null)
        {
            foreach (GameObject candidate in GameObject.FindGameObjectsWithTag("Player"))
            {
                PlayerHealth ph = candidate.GetComponentInParent<PlayerHealth>()
                    ?? candidate.GetComponentInChildren<PlayerHealth>();
                if (ph != null)
                {
                    player = candidate.transform;
                    playerHealth = ph;
                    break;
                }
            }
        }
        else
        {
            playerHealth = player.GetComponentInParent<PlayerHealth>()
                ?? player.GetComponentInChildren<PlayerHealth>();
        }

        if (player != null)
            playerAnimator = player.GetComponentInChildren<Animator>();
    }

    void SetupVoiceAudioSource()
    {
        if (voiceAudioSource == null)
            voiceAudioSource = GetComponent<AudioSource>() ?? gameObject.AddComponent<AudioSource>();

        voiceAudioSource.playOnAwake = false;
        voiceAudioSource.loop = false;
        voiceAudioSource.spatialBlend = 0f; // 2D agar suara dialog bos selalu jelas
        if (outputMixerGroup != null)
            voiceAudioSource.outputAudioMixerGroup = outputMixerGroup;
    }

    Camera ResolveMainCamera()
    {
        if (Camera.main != null) return Camera.main;
        ThirdPersonCamera tpc = FindFirstObjectByType<ThirdPersonCamera>();
        return tpc != null ? tpc.GetComponent<Camera>() : null;
    }

    float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    void OnDestroy()
    {
        if (inDialogue) EndDialogue(false);
    }
}