using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneFader : MonoBehaviour
{
    private static SceneFader instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
    }

    private CanvasGroup canvasGroup;
    private Image fadeImage;
    private bool isTransitioning = false;

    public static bool IsTransitioning => instance != null && instance.isTransitioning;

    public static void LoadSceneWithFade(
        string sceneName,
        float fadeOutDuration = 0.6f,
        float holdDuration = 0.2f,
        float fadeInDuration = 0.8f,
        Color? fadeColor = null,
        AudioSource audioToFade = null)
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogError("SceneFader: Nama scene tujuan masih kosong!");
            return;
        }

        if (instance != null && instance.isTransitioning) return;

        if (instance == null)
        {
            GameObject go = new GameObject("SceneFaderOverlay");
            instance = go.AddComponent<SceneFader>();
            DontDestroyOnLoad(go);
            instance.BuildOverlay();
        }

        Color targetColor = fadeColor ?? Color.black;
        instance.StartCoroutine(
            instance.TransitionRoutine(sceneName, fadeOutDuration, holdDuration, fadeInDuration, targetColor, audioToFade));
    }

    void BuildOverlay()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9999; // Selalu di atas semua UI scene

        gameObject.AddComponent<GraphicRaycaster>();

        GameObject imgObj = new GameObject("FadeImage");
        imgObj.transform.SetParent(transform, false);

        RectTransform rect = imgObj.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        fadeImage = imgObj.AddComponent<Image>();
        fadeImage.color = Color.black;
        fadeImage.raycastTarget = true;

        canvasGroup = gameObject.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
    }

    IEnumerator TransitionRoutine(
        string sceneName,
        float fadeOutDuration,
        float holdDuration,
        float fadeInDuration,
        Color color,
        AudioSource audioToFade)
    {
        isTransitioning = true;
        fadeImage.color = new Color(color.r, color.g, color.b, 1f);
        canvasGroup.blocksRaycasts = true;

        // 1. Fade Out (dari scene lama ke warna hitam)
        float startVolume = audioToFade != null ? audioToFade.volume : 0f;
        yield return FadeAlpha(0f, 1f, fadeOutDuration, audioToFade, startVolume);

        // 2. Muat scene tujuan secara asynchronous agar tidak patah
        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op == null)
        {
            Debug.LogError($"SceneFader: Scene '{sceneName}' gagal dimuat. Cek Build Profiles > Scene List.");
            canvasGroup.blocksRaycasts = false;
            isTransitioning = false;
            Destroy(gameObject);
            yield break;
        }

        while (!op.isDone)
        {
            yield return null;
        }

        // Beri jeda 2 frame agar UI dan pencahayaan MainMenu selesai siap
        yield return null;
        yield return null;

        if (holdDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(holdDuration);
        }

        // 3. Fade In (membuka MainMenu dari warna hitam)
        yield return FadeAlpha(1f, 0f, fadeInDuration, null, 0f);

        canvasGroup.blocksRaycasts = false;
        isTransitioning = false;
        Destroy(gameObject);
    }

    IEnumerator FadeAlpha(float from, float to, float duration, AudioSource audioToFade, float audioStartVolume)
    {
        if (duration <= 0f)
        {
            canvasGroup.alpha = to;
            if (audioToFade != null && to >= 1f) audioToFade.volume = 0f;
            yield break;
        }

        float elapsed = 0f;
        canvasGroup.alpha = from;

        while (elapsed < duration)
        {
            // Clamp deltaTime supaya lonjakan loading frame tidak memotong animasi fade
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(from, to, t);

            canvasGroup.alpha = eased;

            if (audioToFade != null)
            {
                audioToFade.volume = Mathf.Lerp(audioStartVolume, 0f, t);
            }

            yield return null;
        }

        canvasGroup.alpha = to;
        if (audioToFade != null && to >= 1f) audioToFade.volume = 0f;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}