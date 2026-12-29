using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class QuestNPC : MonoBehaviour
{
    public static bool IsDialogueActive { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        IsDialogueActive = false;
    }

    enum DialoguePhase
    {
        None,
        Intro,
        Reminder,
        Closing
    }

    [Header("Referensi")]
    public Transform player;
    public Animator animator;
    public LevelObjectiveManager objectiveManager;
    public GameObject promptUI;
    [Tooltip("Opsional: tampilkan prompt berbeda saat 10/10 sudah siap diserahkan")]
    public GameObject turnInPromptUI;
    [Tooltip("Opsional: lampu atau penanda di atas NPC yang menyala saat 10/10 tercapai")]
    public GameObject readyToTurnInIndicator;
    public GameObject dialoguePanel;
    public TextMeshProUGUI dialogueText;

    [Header("Dialog & Kamera")]
    public float interactRange = 3f;
    public float dialogueLookHeight = 1.4f;
    public float dialogueCamBackOffset = 1.2f;
    public float dialogueCamSideOffset = 1.8f;
    public LayerMask dialogueCamObstacleMask = ~0;
    public bool faceEachOtherDuringDialogue = true;

    [Header("Dialog Awal (Misi Dimulai)")]
    [TextArea(2, 4)]
    public string[] introDialogueLines =
    {
        "Alex: Permisi! Hutan ini penuh bahaya, apa yang terjadi di sini?",
        "Penjaga: Ada 10 dokumen penting yang tersebar di hutan ini. Tolong kumpulkan semuanya lalu bawa kembali padaku!",
        "Alex: Baik, tunggu di sini. Aku akan kembali setelah mendapatkan semuanya."
    };

    [Header("Dialog Pengingat (Jika Kembali Sebelum 10/10)")]
    [Tooltip("Gunakan {current} dan {target} untuk menampilkan progres otomatis")]
    [TextArea(2, 4)]
    public string[] reminderDialogueLines =
    {
        "Penjaga: Kamu baru mengumpulkan {current}/{target} dokumen. Cari sisanya lalu kembali ke sini!"
    };

    [Header("Dialog Penutup (Saat 10/10 & Misi Berhasil)")]
    [TextArea(2, 4)]
    public string[] closingDialogueLines =
    {
        "Alex: Ini semua 10 dokumen yang kamu minta.",
        "Penjaga: Kerja bagus, Alex! Berkatmu semua informasi penting ini berhasil diselamatkan. Misi selesai!"
    };

    Camera mainCam;
    ThirdPersonCamera thirdPersonCam;
    Animator playerAnimator;
    PlayerHealth playerHealth;
    readonly List<MonoBehaviour> disabledPlayerScripts = new List<MonoBehaviour>();

    static readonly HashSet<string> LockScriptNames = new HashSet<string>
    {
        "PlayerController", "Gun", "GrenadeThrower", "Flashlight"
    };

    string[] activeLines;
    DialoguePhase activePhase = DialoguePhase.None;
    int lineIndex;
    bool hasAcceptedQuest;
    bool hasTurnedIn;
    bool inDialogue;
    bool disabledThirdPersonCam;
    bool hasIsTalkingParam;
    Vector3 dialogueCamPos;
    Quaternion dialogueCamRot;

    void Start()
    {
        mainCam = ResolveMainCamera();
        thirdPersonCam = FindFirstObjectByType<ThirdPersonCamera>();

        if (animator == null) animator = GetComponentInChildren<Animator>();
        hasIsTalkingParam = HasAnimatorBool(animator, "IsTalking");

        if (objectiveManager == null)
        {
            objectiveManager = LevelObjectiveManager.Instance != null
                ? LevelObjectiveManager.Instance
                : FindFirstObjectByType<LevelObjectiveManager>();
        }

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

        if (promptUI != null) promptUI.SetActive(false);
        if (turnInPromptUI != null) turnInPromptUI.SetActive(false);
        if (readyToTurnInIndicator != null) readyToTurnInIndicator.SetActive(false);
        if (dialoguePanel != null) dialoguePanel.SetActive(false);

        Debug.Assert(player != null, "QuestNPC: objek ber-tag Player tidak ditemukan.", this);
        Debug.Assert(dialoguePanel != null && dialogueText != null, "QuestNPC: UI Dialog belum dihubungkan.", this);
        Debug.Assert(objectiveManager != null, "QuestNPC: LevelObjectiveManager tidak ditemukan.", this);
    }

    void Update()
    {
        if (Time.timeScale == 0f || player == null) return;

        if (playerHealth != null && playerHealth.IsDead)
        {
            if (inDialogue) EndDialogue(false);
            SetPromptState(false, false);
            if (readyToTurnInIndicator != null && readyToTurnInIndicator.activeSelf)
                readyToTurnInIndicator.SetActive(false);
            return;
        }

        if (inDialogue)
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                AdvanceDialogue();
            return;
        }

        if (hasTurnedIn)
        {
            SetPromptState(false, false);
            if (readyToTurnInIndicator != null && readyToTurnInIndicator.activeSelf)
                readyToTurnInIndicator.SetActive(false);
            return;
        }

        bool isReadyToTurnIn = objectiveManager != null && objectiveManager.IsTargetReached;

        if (readyToTurnInIndicator != null)
        {
            bool showIndicator = isReadyToTurnIn && hasAcceptedQuest;
            if (readyToTurnInIndicator.activeSelf != showIndicator)
                readyToTurnInIndicator.SetActive(showIndicator);
        }

        bool canTalk = FlatDistance(transform.position, player.position) <= interactRange;
        SetPromptState(canTalk && !isReadyToTurnIn, canTalk && isReadyToTurnIn);

        if (canTalk && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            if (isReadyToTurnIn)
            {
                // Jika pemain sudah sempat mengumpulkan 10/10 sebelum bicara, langsung ke dialog penutup
                StartDialogue(closingDialogueLines, DialoguePhase.Closing);
            }
            else if (!hasAcceptedQuest)
            {
                StartDialogue(introDialogueLines, DialoguePhase.Intro);
            }
            else
            {
                StartDialogue(reminderDialogueLines, DialoguePhase.Reminder);
            }
        }
    }

    void LateUpdate()
    {
        if (!inDialogue || mainCam == null || Time.timeScale == 0f) return;
        mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, dialogueCamPos, Time.deltaTime * 6f);
        mainCam.transform.rotation = Quaternion.Slerp(mainCam.transform.rotation, dialogueCamRot, Time.deltaTime * 6f);
    }

    void StartDialogue(string[] lines, DialoguePhase phase)
    {
        activePhase = phase;
        activeLines = lines;

        if (activeLines == null || activeLines.Length == 0)
        {
            FinishActivePhase();
            return;
        }

        if (mainCam == null) mainCam = ResolveMainCamera();
        if (thirdPersonCam == null) thirdPersonCam = FindFirstObjectByType<ThirdPersonCamera>();

        inDialogue = true;
        IsDialogueActive = true;
        lineIndex = 0;

        SetPromptState(false, false);
        if (dialoguePanel != null) dialoguePanel.SetActive(true);
        if (dialogueText != null) dialogueText.text = FormatLine(activeLines[0]);

        LockPlayer(true);

        if (thirdPersonCam != null && thirdPersonCam.enabled)
        {
            thirdPersonCam.enabled = false;
            disabledThirdPersonCam = true;
        }

        Vector3 dir = transform.position - player.position;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.001f ? dir.normalized : transform.forward;

        if (faceEachOtherDuringDialogue)
        {
            player.rotation = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.LookRotation(-dir);
        }

        if (hasIsTalkingParam && animator != null)
        {
            animator.SetBool("IsTalking", true);
        }

        Vector3 mid = (player.position + transform.position) * 0.5f + Vector3.up * dialogueLookHeight;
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
        if (activeLines != null && lineIndex < activeLines.Length)
        {
            if (dialogueText != null) dialogueText.text = FormatLine(activeLines[lineIndex]);
            return;
        }

        DialoguePhase finishedPhase = activePhase;
        EndDialogue(true);
        activePhase = finishedPhase;
        FinishActivePhase();
    }

    void FinishActivePhase()
    {
        DialoguePhase phase = activePhase;
        activePhase = DialoguePhase.None;
        activeLines = null;

        if (phase == DialoguePhase.Intro)
        {
            hasAcceptedQuest = true;
            if (objectiveManager != null)
            {
                objectiveManager.SetObjectiveHUDVisible(true);
            }
        }
        else if (phase == DialoguePhase.Closing)
        {
            hasAcceptedQuest = true;
            hasTurnedIn = true;
            SetPromptState(false, false);

            if (readyToTurnInIndicator != null)
                readyToTurnInIndicator.SetActive(false);

            if (objectiveManager != null)
                objectiveManager.CompleteLevelFromNPC();
        }
    }

    void EndDialogue(bool restorePlayerControl)
    {
        inDialogue = false;
        IsDialogueActive = false;
        activePhase = DialoguePhase.None;

        if (dialoguePanel != null) dialoguePanel.SetActive(false);

        if (hasIsTalkingParam && animator != null)
        {
            animator.SetBool("IsTalking", false);
        }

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

    void SetPromptState(bool showBasePrompt, bool showTurnInPrompt)
    {
        if (turnInPromptUI != null)
        {
            if (promptUI != null && promptUI.activeSelf != showBasePrompt)
                promptUI.SetActive(showBasePrompt);
            if (turnInPromptUI.activeSelf != showTurnInPrompt)
                turnInPromptUI.SetActive(showTurnInPrompt);
        }
        else if (promptUI != null)
        {
            bool showAny = showBasePrompt || showTurnInPrompt;
            if (promptUI.activeSelf != showAny)
                promptUI.SetActive(showAny);
        }
    }

    string FormatLine(string line)
    {
        if (string.IsNullOrEmpty(line)) return string.Empty;
        int current = objectiveManager != null ? objectiveManager.CurrentAmount : 0;
        int target = objectiveManager != null ? objectiveManager.TargetAmount : 10;
        return line.Replace("{current}", current.ToString()).Replace("{target}", target.ToString());
    }

    Camera ResolveMainCamera()
    {
        if (Camera.main != null) return Camera.main;
        ThirdPersonCamera tpc = FindFirstObjectByType<ThirdPersonCamera>();
        return tpc != null ? tpc.GetComponent<Camera>() : null;
    }

    bool HasAnimatorBool(Animator anim, string paramName)
    {
        if (anim == null || anim.runtimeAnimatorController == null) return false;
        foreach (AnimatorControllerParameter param in anim.parameters)
        {
            if (param.name == paramName && param.type == AnimatorControllerParameterType.Bool)
                return true;
        }
        return false;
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