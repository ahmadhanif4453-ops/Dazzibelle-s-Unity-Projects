using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

public class SplashScreenManager : MonoBehaviour
{
    public enum SplashMode
    {
        Image,
        Video
    }

    [Header("Mode & Scene Tujuan")]
    public SplashMode mode = SplashMode.Video;
    public string nextSceneName = "MainMenu";
    public bool allowSkip = true;
    [Tooltip("Mati = skip per video. Aktif = langsung lompat ke Next Scene Name")]
    public bool skipAllVideos = false;
    public float skipUnlockDelay = 0.4f;

    [Header("Transisi Fade ke Scene Berikutnya")]
    public bool useSceneFadeTransition = true;
    public Color sceneFadeColor = Color.black;
    public float sceneFadeOutDuration = 0.6f;
    [Tooltip("Jeda layar hitam sebentar sebelum MainMenu mulai terbuka")]
    public float blackHoldDuration = 0.2f;
    public float sceneFadeInDuration = 0.8f;

    [Header("Daftar Video Berurutan (Mode Video)")]
    [Tooltip("Masukkan 2 atau lebih file video sesuai urutan putar (jika kosong, memakai Video Clip di VideoPlayer)")]
    public VideoClip[] videoClips;
    [Tooltip("Jeda layar hitam di antara video (detik)")]
    public float pauseBetweenVideos = 0.3f;

    [Header("Stabilitas Video Pertama")]
    [Tooltip("Jeda singkat sebelum Prepare video pertama agar beban awal scene selesai dulu")]
    public float firstVideoStartupDelay = 0.25f;

    [Header("Referensi UI")]
    [Tooltip("CanvasGroup pada Image logo atau RawImage video untuk efek fade")]
    public CanvasGroup displayCanvasGroup;
    [Tooltip("Dipakai jika mode = Video (otomatis dicari di objek ini jika kosong)")]
    public VideoPlayer videoPlayer;
    [Tooltip("Dipakai jika mode = Image untuk memutar suara logo (opsional)")]
    public AudioSource audioSource;
    public AudioClip logoSound;
    [Range(0f, 1f)] public float logoSoundVolume = 1f;

    [Header("Durasi Fade & Tampil (Detik)")]
    public float fadeInDuration = 0.6f;
    public float imageHoldDuration = 2.0f;
    public float fadeOutDuration = 0.6f;
    public float videoPrepareTimeout = 5.0f;

    private bool hasLoadedNextScene = false;
    private bool videoFinished = false;
    private bool videoFailed = false;
    private bool skipCurrentRequested = false;
    private bool firstFrameReady = false;
    private float lastSkipTime = 0f;

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;
        lastSkipTime = Time.unscaledTime;

        if (displayCanvasGroup != null)
        {
            displayCanvasGroup.alpha = 0f;
        }

        if (mode == SplashMode.Video)
        {
            StartCoroutine(PlayVideoSplash());
        }
        else
        {
            StartCoroutine(PlayImageSplash());
        }
    }

    void Update()
    {
        if (hasLoadedNextScene || !allowSkip) return;
        if (Time.unscaledTime - lastSkipTime < skipUnlockDelay) return;

        bool pressedKey = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
        bool clickedMouse = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        if (pressedKey || clickedMouse)
        {
            if (mode == SplashMode.Video && !skipAllVideos)
            {
                lastSkipTime = Time.unscaledTime;
                skipCurrentRequested = true;
            }
            else
            {
                LoadNextScene();
            }
        }
    }

    IEnumerator PlayImageSplash()
    {
        if (logoSound != null)
        {
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                    audioSource = gameObject.AddComponent<AudioSource>();
            }
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            audioSource.PlayOneShot(logoSound, logoSoundVolume);
        }

        yield return FadeCanvasGroup(0f, 1f, fadeInDuration, false);

        if (imageHoldDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(imageHoldDuration);
        }

        if (!useSceneFadeTransition)
        {
            yield return FadeCanvasGroup(1f, 0f, fadeOutDuration, false);
        }

        LoadNextScene();
    }

    IEnumerator PlayVideoSplash()
    {
        if (videoPlayer == null)
        {
            videoPlayer = GetComponent<VideoPlayer>();
        }

        if (videoPlayer == null)
        {
            Debug.LogWarning("SplashScreenManager: VideoPlayer tidak ditemukan, langsung pindah ke scene berikutnya.");
            LoadNextScene();
            yield break;
        }

        List<VideoClip> playlist = new List<VideoClip>();
        if (videoClips != null)
        {
            foreach (VideoClip clip in videoClips)
            {
                if (clip != null) playlist.Add(clip);
            }
        }

        if (playlist.Count == 0 && videoPlayer.clip != null)
        {
            playlist.Add(videoPlayer.clip);
        }

        if (playlist.Count == 0)
        {
            Debug.LogWarning("SplashScreenManager: Belum ada file video di Video Clips maupun VideoPlayer.");
            LoadNextScene();
            yield break;
        }

        videoPlayer.playOnAwake = false;
        videoPlayer.isLooping = false;
        videoPlayer.waitForFirstFrame = true;
        videoPlayer.source = VideoSource.VideoClip;
        videoPlayer.loopPointReached += OnVideoLoopPointReached;
        videoPlayer.errorReceived += OnVideoError;
        videoPlayer.frameReady += OnVideoFrameReady;

        for (int i = 0; i < playlist.Count; i++)
        {
            if (hasLoadedNextScene) yield break;

            bool isLastVideo = i == playlist.Count - 1;
            bool handOffToSceneFader = isLastVideo && useSceneFadeTransition;

            skipCurrentRequested = false;
            lastSkipTime = Time.unscaledTime;
            videoFinished = false;
            videoFailed = false;
            firstFrameReady = false;

            if (displayCanvasGroup != null) displayCanvasGroup.alpha = 0f;
            videoPlayer.sendFrameReadyEvents = false;
            videoPlayer.Stop();
            ClearRenderTexture(videoPlayer.targetTexture);

            // Beri jeda agar beban inisialisasi awal scene selesai sebelum video pertama disiapkan
            if (i == 0 && firstVideoStartupDelay > 0f)
            {
                float delayElapsed = 0f;
                while (delayElapsed < firstVideoStartupDelay && !skipCurrentRequested && !hasLoadedNextScene)
                {
                    delayElapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    yield return null;
                }

                if (hasLoadedNextScene) yield break;
                if (skipCurrentRequested) continue;
            }

            videoPlayer.clip = playlist[i];
            videoPlayer.Prepare();

            float waitElapsed = 0f;
            while (!videoPlayer.isPrepared && !videoFailed && !skipCurrentRequested && waitElapsed < videoPrepareTimeout)
            {
                waitElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (hasLoadedNextScene) yield break;

            if (skipCurrentRequested)
            {
                continue;
            }

            if (videoFailed || !videoPlayer.isPrepared)
            {
                Debug.LogWarning($"SplashScreenManager: Video ke-{i + 1} ({playlist[i].name}) gagal disiapkan, lanjut ke berikutnya.");
                continue;
            }

            // Tunggu frame pertama benar-benar selesai dirender ke RenderTexture sebelum fade-in
            firstFrameReady = false;
            videoPlayer.sendFrameReadyEvents = true;
            videoPlayer.Play();

            float firstFrameWait = 0f;
            while (!firstFrameReady && !videoFinished && !videoFailed && !skipCurrentRequested && !hasLoadedNextScene && firstFrameWait < 1.0f)
            {
                firstFrameWait += Time.unscaledDeltaTime;
                yield return null;
            }
            videoPlayer.sendFrameReadyEvents = false;

            if (!videoFailed && !skipCurrentRequested && !hasLoadedNextScene)
            {
                lastSkipTime = Time.unscaledTime;
                yield return FadeCanvasGroup(0f, 1f, fadeInDuration, true);
            }

            double maxDuration = videoPlayer.length > 0 ? videoPlayer.length + 2.0 : 0.0;
            float playElapsed = 0f;

            while (!videoFinished && !videoFailed && !skipCurrentRequested && !hasLoadedNextScene)
            {
                playElapsed += Time.unscaledDeltaTime;
                if (maxDuration > 0.0 && playElapsed >= maxDuration)
                {
                    break;
                }
                yield return null;
            }

            // Pada video terakhir, serahkan fade-out langsung ke SceneFader agar tidak double fade
            if (handOffToSceneFader)
            {
                LoadNextScene();
                yield break;
            }

            if (!videoFailed && !hasLoadedNextScene && !skipCurrentRequested)
            {
                yield return FadeCanvasGroup(1f, 0f, fadeOutDuration, true);
            }

            videoPlayer.Stop();
            if (displayCanvasGroup != null) displayCanvasGroup.alpha = 0f;
            ClearRenderTexture(videoPlayer.targetTexture);

            if (i < playlist.Count - 1 && pauseBetweenVideos > 0f && !skipCurrentRequested && !hasLoadedNextScene)
            {
                yield return new WaitForSecondsRealtime(pauseBetweenVideos);
            }
        }

        LoadNextScene();
    }

    IEnumerator FadeCanvasGroup(float from, float to, float duration, bool breakOnSkip)
    {
        if (displayCanvasGroup == null) yield break;

        if (duration <= 0f)
        {
            displayCanvasGroup.alpha = to;
            yield break;
        }

        float elapsed = 0f;
        displayCanvasGroup.alpha = from;

        while (elapsed < duration)
        {
            if (breakOnSkip && skipCurrentRequested) yield break;
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            displayCanvasGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        displayCanvasGroup.alpha = to;
    }

    void ClearRenderTexture(RenderTexture rt)
    {
        if (rt == null) return;
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(true, true, Color.black);
        RenderTexture.active = previous;
    }

    void OnVideoLoopPointReached(VideoPlayer source)
    {
        videoFinished = true;
    }

    void OnVideoError(VideoPlayer source, string message)
    {
        Debug.LogWarning("SplashScreenManager: Error pada VideoPlayer - " + message);
        videoFailed = true;
    }

    void OnVideoFrameReady(VideoPlayer source, long frameIdx)
    {
        if (frameIdx >= 0)
        {
            firstFrameReady = true;
            source.sendFrameReadyEvents = false;
        }
    }

    AudioSource ResolveFadeableAudioSource()
    {
        if (mode == SplashMode.Video && videoPlayer != null && videoPlayer.audioOutputMode == VideoAudioOutputMode.AudioSource)
        {
            return videoPlayer.GetTargetAudioSource(0);
        }
        return audioSource;
    }

    void LoadNextScene()
    {
        if (hasLoadedNextScene) return;
        hasLoadedNextScene = true;

        StopAllCoroutines();
        Cursor.visible = true;

        if (string.IsNullOrEmpty(nextSceneName))
        {
            Debug.LogError("SplashScreenManager: Next Scene Name masih kosong!");
            return;
        }

        if (useSceneFadeTransition)
        {
            AudioSource activeAudio = ResolveFadeableAudioSource();
            SceneFader.LoadSceneWithFade(
                nextSceneName,
                sceneFadeOutDuration,
                blackHoldDuration,
                sceneFadeInDuration,
                sceneFadeColor,
                activeAudio);
        }
        else
        {
            if (videoPlayer != null) videoPlayer.Stop();
            if (audioSource != null) audioSource.Stop();
            SceneManager.LoadScene(nextSceneName);
        }
    }

    void OnDestroy()
    {
        if (videoPlayer != null)
        {
            videoPlayer.sendFrameReadyEvents = false;
            videoPlayer.loopPointReached -= OnVideoLoopPointReached;
            videoPlayer.errorReceived -= OnVideoError;
            videoPlayer.frameReady -= OnVideoFrameReady;
        }
    }
}