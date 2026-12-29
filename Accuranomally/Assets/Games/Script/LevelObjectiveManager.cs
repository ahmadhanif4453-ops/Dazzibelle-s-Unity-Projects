using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;
using TMPro;

public class LevelObjectiveManager : MonoBehaviour
{
    public static LevelObjectiveManager Instance { get; private set; }

    public enum ObjectiveType
    {
        Elimination,
        Collectible
    }

    [Header("Jenis & Target Objektif")]
    public ObjectiveType objectiveType = ObjectiveType.Collectible;
    [FormerlySerializedAs("totalItems")]
    public int targetAmount = 5;
    [Tooltip("Khusus Collectible: otomatis samakan target dengan jumlah DocumentItem di scene")]
    public bool autoCountCollectiblesInScene = false;

    [Header("Opsi Lapor ke NPC (Khusus Level 4)")]
    [Tooltip("Jika dicentang, saat target tercapai misi belum selesai sebelum melapor kembali ke NPC")]
    public bool requireTurnInToComplete = false;
    [Tooltip("Opsional: sembunyikan ObjectiveHUD sampai dialog awal dengan NPC selesai")]
    public bool startObjectiveHUDHidden = false;
    [Tooltip("Ubah warna angka objektif saat target sudah penuh dan siap lapor ke NPC")]
    public bool highlightTextWhenReady = true;
    public Color readyToTurnInTextColor = new Color(0.4f, 1f, 0.55f, 1f);

    private int currentAmount = 0;
    private bool isCompleted = false;
    private Color defaultObjectiveTextColor = Color.white;
    private bool hasCachedTextColor = false;

    public int CurrentAmount => currentAmount;
    public int TargetAmount => targetAmount;
    public bool IsTargetReached => currentAmount >= targetAmount;
    public bool IsCompleted => isCompleted;

    [Header("Icon & UI Objektif")]
    public Image objectiveIcon;
    public Sprite eliminationSprite;   // Masukkan icon tengkorak
    public Sprite collectibleSprite;   // Masukkan icon dokumen
    public TMP_Text objectiveText;
    [Tooltip("Opsional: masukkan objek ObjectiveHUD agar otomatis hilang saat panel victory muncul")]
    public GameObject objectiveHUD;

    [Header("Panel Victory & Transisi Fade In")]
    public GameObject victoryPanel;
    [Tooltip("Boleh dikosongkan, script akan mencari atau menambahkan CanvasGroup otomatis di VictoryPanel")]
    public CanvasGroup victoryCanvasGroup;
    [Tooltip("Jeda sebelum panel dan suara victory muncul (detik)")]
    public float fadeDelay = 1.0f;
    [Tooltip("Jika dicentang, animasi/partikel tetap berjalan selama jeda lalu game membeku saat panel mulai muncul")]
    public bool freezeAfterDelay = true;
    [Tooltip("Durasi animasi fade in dari transparan ke terlihat penuh (detik)")]
    public float fadeDuration = 1.0f;

    [Header("Suara Victory")]
    [Tooltip("Boleh dikosongkan, script akan mencari atau menambahkan AudioSource otomatis")]
    public AudioSource victoryAudioSource;
    public AudioClip victorySound;
    [Range(0f, 1f)] public float victoryVolume = 1f;

    [Header("Navigasi Tombol Victory")]
    public string nextSceneName = "LevelSelect";

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        CacheObjectiveTextColor();
    }

    void OnValidate()
    {
        ApplyObjectiveIcon();
        if (!Application.isPlaying && objectiveText != null)
        {
            objectiveText.text = $"0/{Mathf.Max(0, targetAmount)}";
        }
    }

    void Start()
    {
        CacheObjectiveTextColor();

        if (objectiveType == ObjectiveType.Collectible && autoCountCollectiblesInScene)
        {
            int found = FindObjectsByType<CollectibleItem>(FindObjectsSortMode.None).Length;
            if (found > 0) targetAmount = found;
        }

        if (victoryPanel != null)
        {
            victoryCanvasGroup = GetOrSetupVictoryCanvasGroup();
            victoryCanvasGroup.alpha = 0f;
            victoryCanvasGroup.interactable = false;
            victoryCanvasGroup.blocksRaycasts = false;
            victoryPanel.SetActive(false);
        }

        GetOrSetupVictoryAudioSource();

        if (objectiveHUD != null)
        {
            objectiveHUD.SetActive(!startObjectiveHUDHidden);
        }

        ApplyObjectiveIcon();
        UpdateUI();
    }

    void CacheObjectiveTextColor()
    {
        if (!hasCachedTextColor && objectiveText != null)
        {
            defaultObjectiveTextColor = objectiveText.color;
            hasCachedTextColor = true;
        }
    }

    public void SetObjectiveHUDVisible(bool visible)
    {
        if (isCompleted || objectiveHUD == null) return;
        objectiveHUD.SetActive(visible);
    }

    // Dipanggil oleh CollectibleItem.cs
    public void CollectItem()
    {
        if (isCompleted || objectiveType != ObjectiveType.Collectible) return;
        AddProgress(1);
    }

    // Dipanggil oleh script musuh (ZombieHealth / WolfAI) saat mati di level eliminasi
    public void RegisterKill()
    {
        if (isCompleted || objectiveType != ObjectiveType.Elimination) return;
        AddProgress(1);
    }

    // Dipanggil oleh QuestNPC.cs setelah dialog penutup selesai
    public void CompleteLevelFromNPC()
    {
        if (isCompleted || currentAmount < targetAmount) return;
        CompleteLevel();
    }

    void AddProgress(int amount)
    {
        currentAmount = Mathf.Min(currentAmount + amount, targetAmount);
        UpdateUI();
        Debug.Log($"Objektif ({objectiveType}): {currentAmount}/{targetAmount}");

        if (currentAmount >= targetAmount)
        {
            if (!requireTurnInToComplete)
            {
                CompleteLevel();
            }
            else
            {
                Debug.Log("Target objektif tercapai! Kembali ke NPC untuk menyelesaikan misi.");
            }
        }
    }

    void ApplyObjectiveIcon()
    {
        if (objectiveIcon == null) return;

        Sprite targetSprite = objectiveType == ObjectiveType.Elimination
            ? eliminationSprite
            : collectibleSprite;

        if (targetSprite != null && objectiveIcon.sprite != targetSprite)
        {
            objectiveIcon.sprite = targetSprite;
        }
    }

    void UpdateUI()
    {
        if (objectiveText == null) return;

        objectiveText.text = $"{currentAmount}/{targetAmount}";
        if (hasCachedTextColor)
        {
            bool readyToTurnIn = requireTurnInToComplete && highlightTextWhenReady && currentAmount >= targetAmount;
            objectiveText.color = readyToTurnIn ? readyToTurnInTextColor : defaultObjectiveTextColor;
        }
    }

    void CompleteLevel()
    {
        if (isCompleted) return;
        isCompleted = true;

        if (freezeAfterDelay)
        {
            FreezeEnemies();
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 0f;

            if (objectiveHUD != null)
            {
                objectiveHUD.SetActive(false);
            }
        }

        StartCoroutine(ShowVictorySequence());
        Debug.Log("Level selesai!");
    }

    IEnumerator ShowVictorySequence()
    {
        if (fadeDelay > 0f)
        {
            if (freezeAfterDelay)
                yield return new WaitForSeconds(fadeDelay);
            else
                yield return new WaitForSecondsRealtime(fadeDelay);
        }

        PlayerHealth playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (playerHealth != null && playerHealth.IsDead)
        {
            yield break;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f;

        if (objectiveHUD != null)
        {
            objectiveHUD.SetActive(false);
        }

        PlayVictorySound();

        if (victoryPanel != null)
        {
            victoryCanvasGroup = GetOrSetupVictoryCanvasGroup();
            victoryCanvasGroup.alpha = 0f;
            victoryCanvasGroup.interactable = false;
            victoryCanvasGroup.blocksRaycasts = true;
            victoryPanel.SetActive(true);

            if (fadeDuration <= 0f)
            {
                victoryCanvasGroup.alpha = 1f;
                victoryCanvasGroup.interactable = true;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                float t = Mathf.Clamp01(elapsed / fadeDuration);
                victoryCanvasGroup.alpha = Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }

            victoryCanvasGroup.alpha = 1f;
            victoryCanvasGroup.interactable = true;
        }
    }

    void FreezeEnemies()
    {
        foreach (WolfAI wolf in FindObjectsByType<WolfAI>(FindObjectsSortMode.None))
        {
            if (wolf == null) continue;
            wolf.enabled = false;
            Animator anim = wolf.animator != null ? wolf.animator : wolf.GetComponentInChildren<Animator>();
            if (anim != null) anim.SetBool("IsRunning", false);
        }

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

    CanvasGroup GetOrSetupVictoryCanvasGroup()
    {
        if (victoryCanvasGroup == null)
        {
            victoryCanvasGroup = victoryPanel.GetComponent<CanvasGroup>();
            if (victoryCanvasGroup == null)
            {
                victoryCanvasGroup = victoryPanel.AddComponent<CanvasGroup>();
            }
        }
        return victoryCanvasGroup;
    }

    AudioSource GetOrSetupVictoryAudioSource()
    {
        if (victoryAudioSource == null)
        {
            victoryAudioSource = GetComponent<AudioSource>();
            if (victoryAudioSource == null)
            {
                victoryAudioSource = gameObject.AddComponent<AudioSource>();
            }
        }

        victoryAudioSource.playOnAwake = false;
        victoryAudioSource.loop = false;
        victoryAudioSource.spatialBlend = 0f;
        victoryAudioSource.pitch = 1f;
        victoryAudioSource.ignoreListenerPause = true;
        return victoryAudioSource;
    }

    void PlayVictorySound()
    {
        if (victorySound == null) return;

        AudioSource source = GetOrSetupVictoryAudioSource();
        source.Stop();
        source.clip = victorySound;
        source.volume = victoryVolume;
        source.Play();
    }

    void PrepareSceneExit()
    {
        StopAllCoroutines();
        if (victoryAudioSource != null)
        {
            victoryAudioSource.Stop();
        }
        Time.timeScale = 1f;
    }

    public void LoadNextLevel()
    {
        PrepareSceneExit();
        if (!string.IsNullOrEmpty(nextSceneName))
        {
            SceneManager.LoadScene(nextSceneName);
        }
    }

    public void RestartLevel()
    {
        PrepareSceneExit();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void LoadSceneByName(string sceneName)
    {
        PrepareSceneExit();
        if (!string.IsNullOrEmpty(sceneName))
        {
            SceneManager.LoadScene(sceneName);
        }
    }
}