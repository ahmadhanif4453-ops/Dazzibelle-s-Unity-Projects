using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

public class MenuMusicManager : MonoBehaviour
{
    private static MenuMusicManager instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
    }

    [Header("Audio BGM Menu")]
    public AudioClip musicClip;
    [Range(0f, 1f)] public float targetVolume = 0.35f;
    public bool loop = true;
    public AudioMixerGroup outputMixerGroup;

    [Header("Daftar Scene Menu (Harus Sama Persis dengan Build Profiles)")]
    [Tooltip("Musik tetap lanjut mulus selama berpindah di antara scene-scene ini")]
    public string[] menuSceneNames = { "MainMenu", "LevelSelect" };

    [Header("Pengaturan Fade (Detik)")]
    public float fadeInDuration = 0.8f;
    public float fadeOutDuration = 1.0f;
    [Tooltip("Hapus objek setelah fade out selesai agar bersih di scene level dan mulai segar saat kembali ke menu")]
    public bool destroyAfterFadeOut = true;

    private AudioSource audioSource;
    private Coroutine fadeCoroutine;
    private bool isFadingOut = false;

    public static MenuMusicManager Instance => instance;

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;
        audioSource.loop = loop;
        audioSource.spatialBlend = 0f; // 2D
        audioSource.ignoreListenerPause = true;
        audioSource.volume = 0f;

        if (outputMixerGroup != null)
        {
            audioSource.outputAudioMixerGroup = outputMixerGroup;
        }
    }

    void OnEnable()
    {
        if (instance == this)
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Start()
    {
        string currentScene = SceneManager.GetActiveScene().name;
        if (!IsMenuScene(currentScene))
        {
            Debug.LogWarning($"MenuMusicManager: Scene '{currentScene}' tidak ada di daftar Menu Scene Names, objek dihentikan.");
            Destroy(gameObject);
            return;
        }

        StartMusicWithFadeIn();
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;

        if (IsMenuScene(scene.name))
        {
            // Jika sempat mulai fade out lalu batal/balik ke scene menu, lanjutkan fade in lagi
            if (isFadingOut)
            {
                isFadingOut = false;
                StartMusicWithFadeIn();
            }
        }
        else
        {
            // Masuk ke level permainan (Level1 - Level5) -> otomatis fade out
            if (!isFadingOut)
            {
                FadeOut(fadeOutDuration);
            }
        }
    }

    void StartMusicWithFadeIn()
    {
        if (musicClip == null || audioSource == null) return;

        if (audioSource.clip != musicClip)
        {
            audioSource.clip = musicClip;
        }

        if (!audioSource.isPlaying)
        {
            audioSource.volume = fadeInDuration > 0f ? 0f : targetVolume;
            audioSource.Play();
        }

        StartFade(targetVolume, fadeInDuration, false);
    }

    public void FadeOut(float duration = -1f)
    {
        if (isFadingOut) return;

        float actualDuration = duration >= 0f ? duration : fadeOutDuration;
        isFadingOut = true;
        StartFade(0f, actualDuration, true);
    }

    // Panggil dari tombol masuk level (misal LevelSelectMenu) sebelum SceneFader.LoadSceneWithFade(...)
    public static void FadeOutCurrent(float duration = -1f)
    {
        if (instance != null)
        {
            instance.FadeOut(duration);
        }
    }

    void StartFade(float destinationVolume, float duration, bool stopAfterFade)
    {
        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
        }

        fadeCoroutine = StartCoroutine(FadeRoutine(destinationVolume, duration, stopAfterFade));
    }

    IEnumerator FadeRoutine(float destinationVolume, float duration, bool stopAfterFade)
    {
        if (audioSource == null) yield break;

        float startVolume = audioSource.volume;

        if (duration <= 0f)
        {
            audioSource.volume = destinationVolume;
        }
        else
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float t = Mathf.Clamp01(elapsed / duration);
                audioSource.volume = Mathf.Lerp(startVolume, destinationVolume, t);
                yield return null;
            }
            audioSource.volume = destinationVolume;
        }

        fadeCoroutine = null;

        if (stopAfterFade)
        {
            audioSource.Stop();
            isFadingOut = false;

            if (destroyAfterFadeOut)
            {
                Destroy(gameObject);
            }
        }
    }

    bool IsMenuScene(string sceneName)
    {
        if (menuSceneNames == null || string.IsNullOrEmpty(sceneName)) return false;

        foreach (string menuName in menuSceneNames)
        {
            if (string.Equals(sceneName, menuName?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }
}