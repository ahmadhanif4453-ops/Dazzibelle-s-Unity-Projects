using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelSelectMenu : MonoBehaviour
{
    [Header("Pengaturan Tombol Back")]
    [Tooltip("Isi nama scene Main Menu Anda")]
    public string mainMenuSceneName = "MainMenu";

    private void Start()
    {
        // Pastikan waktu berjalan normal dan kursor mouse terbuka agar tombol bisa diklik
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void LoadLevel(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogWarning("Nama scene level belum diisi pada tombol On Click ()!");
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogWarning($"Scene '{sceneName}' belum ditemukan di Build Profiles > Scene List!");
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    public void BackToMainMenu()
    {
        LoadLevel(mainMenuSceneName);
    }
}