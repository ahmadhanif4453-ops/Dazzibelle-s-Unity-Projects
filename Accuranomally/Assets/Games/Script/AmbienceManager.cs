using UnityEngine;
using UnityEngine.Audio;

public class AmbienceManager : MonoBehaviour
{
    public enum FrozenBehavior
    {
        Pause,
        DuckVolume,
        KeepPlaying
    }

    [Header("Audio Ambience")]
    public AudioClip ambienceClip;
    [Range(0f, 1f)] public float volume = 0.3f;
    [Tooltip("Opsional: sambungkan ke AudioMixerGroup jika menggunakan Audio Mixer")]
    public AudioMixerGroup outputMixerGroup;
    [Tooltip("Boleh dikosongkan, script akan mencari atau membuat AudioSource otomatis")]
    public AudioSource audioSource;

    [Header("Transisi Fade")]
    [Tooltip("Durasi suara masuk perlahan saat level dimulai (detik)")]
    public float fadeInDuration = 1.5f;
    [Tooltip("Kecepatan transisi volume saat pause, game over, atau victory")]
    public float fadeSpeed = 3f;

    [Header("Saat Pause / Game Over / Victory (Time.timeScale = 0)")]
    public FrozenBehavior whenTimeStopped = FrozenBehavior.DuckVolume;
    [Range(0f, 1f)]
    [Tooltip("Pengali volume saat mode DuckVolume (0.25 = 25% dari volume normal)")]
    public float duckVolumeMultiplier = 0.25f;

    private float currentFadeMultiplier = 0f;
    private bool isInitialFadeIn = true;
    private bool isPausedByScript = false;

    void Awake()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }
        }

        audioSource.clip = ambienceClip;
        audioSource.loop = true;
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f; // 2D agar volume merata di seluruh map
        audioSource.pitch = 1f;
        audioSource.volume = 0f;
        audioSource.ignoreListenerPause = false;

        if (outputMixerGroup != null)
        {
            audioSource.outputAudioMixerGroup = outputMixerGroup;
        }
    }

    void Start()
    {
        if (ambienceClip == null) return;

        audioSource.Play();

        if (fadeInDuration <= 0f)
        {
            currentFadeMultiplier = 1f;
            isInitialFadeIn = false;
            audioSource.volume = volume;
        }
    }

    void Update()
    {
        if (ambienceClip == null || audioSource == null) return;

        bool isFrozen = Time.timeScale == 0f;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        float targetMultiplier = 1f;
        if (isFrozen)
        {
            isInitialFadeIn = false;

            if (whenTimeStopped == FrozenBehavior.Pause)
            {
                targetMultiplier = 0f;
            }
            else if (whenTimeStopped == FrozenBehavior.DuckVolume)
            {
                targetMultiplier = duckVolumeMultiplier;
            }
        }

        // Lanjutkan audio saat gameplay berjalan kembali
        if (!isFrozen && isPausedByScript)
        {
            audioSource.UnPause();
            isPausedByScript = false;
        }

        float step = isInitialFadeIn
            ? dt / fadeInDuration
            : (fadeSpeed > 0f ? dt * fadeSpeed : 1f);

        currentFadeMultiplier = Mathf.MoveTowards(currentFadeMultiplier, targetMultiplier, step);
        audioSource.volume = currentFadeMultiplier * volume;

        if (isInitialFadeIn && currentFadeMultiplier >= 1f)
        {
            isInitialFadeIn = false;
        }

        // Jeda AudioSource setelah volume benar-benar turun ke 0 agar tidak terpotong kasar
        if (isFrozen && whenTimeStopped == FrozenBehavior.Pause && currentFadeMultiplier <= 0.001f && audioSource.isPlaying)
        {
            audioSource.Pause();
            isPausedByScript = true;
        }
    }
}