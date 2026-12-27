using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class PauseMenuManager : MonoBehaviour
{
    [Header("Referensi UI")]
    [SerializeField] private GameObject pausePanel;

    [Header("Pengaturan Scene")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("Pengaturan Kursor & Audio")]
    [Tooltip("Centang jika kursor disembunyikan/dikunci saat bermain.")]
    [SerializeField] private bool lockCursorOnResume = true;
    [SerializeField] private bool pauseAudioWhenPaused = true;

    [Tooltip("Opsional: masukkan script kontrol kamera/player jika masih bisa menoleh saat pause.")]
    [SerializeField] private MonoBehaviour[] scriptsToDisableOnPause;

    public static bool IsPaused { get; private set; }

    private void Start()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;

        if (pausePanel != null)
            pausePanel.SetActive(false);
    }

    private void Update()
    {
        if (!IsPaused && TarunaCompanion.IsDialogueActive) return;

        if (IsEscapePressed())
        {
            if (IsPaused)
                ResumeGame();
            else
                PauseGame();
        }
    }

    private bool IsEscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    public void PauseGame()
    {
        if (pausePanel != null)
            pausePanel.SetActive(true);

        Time.timeScale = 0f;
        if (pauseAudioWhenPaused)
            AudioListener.pause = true;

        IsPaused = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SetScriptsActive(false);
    }

    public void ResumeGame()
    {
        if (pausePanel != null)
            pausePanel.SetActive(false);

        Time.timeScale = 1f;
        AudioListener.pause = false;
        IsPaused = false;

        if (lockCursorOnResume)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        SetScriptsActive(true);
    }

    public void RestartLevel()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        IsPaused = false;

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void ExitToMainMenu()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        IsPaused = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SceneManager.LoadScene(mainMenuSceneName);
    }

    public void QuitGame()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        IsPaused = false;

        Application.Quit();
    }

    private void SetScriptsActive(bool active)
    {
        if (scriptsToDisableOnPause == null) return;

        foreach (MonoBehaviour script in scriptsToDisableOnPause)
        {
            if (script != null)
                script.enabled = active;
        }
    }
}