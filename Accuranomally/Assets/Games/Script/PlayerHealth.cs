using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class PlayerHealth : MonoBehaviour
{
    [Header("Pengaturan Darah (3 HP)")]
    public int maxHealth = 3;
    public int currentHealth;
    public float invulnerabilityDuration = 1.0f;

    [Header("UI Nyawa (HealthHeartSystem)")]
    public Image[] heartImages;      
    public Sprite fullHeartSprite;   
    public Sprite emptyHeartSprite;  

    [Header("Panel Game Over")]
    public GameObject gameOverPanel;

    [Header("Animasi & Jeda Mati")]
    public Animator playerAnimator;
    public float deathAnimDuration = 2.2f; 

    [Header("Efek Suara (Opsional)")]
    public AudioClip hurtSound;
    public AudioClip deathSound;

    [Header("Kontrol yang Dimatikan Saat Mati")]
    public MonoBehaviour[] scriptsToDisableOnDeath; 

    private AudioSource audioSource;
    private float lastDamageTime = -10f;
    private bool isDead = false;

    
    public bool IsDead => isDead;

    private void Start()
    {
        Time.timeScale = 1f;
        currentHealth = maxHealth;
        audioSource = GetComponent<AudioSource>();

        if (playerAnimator == null)
        {
            playerAnimator = GetComponentInChildren<Animator>();
        }

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }

        UpdateHealthUI();
    }

    public void TakeDamage(int damage)
    {
        if (isDead || Time.time < lastDamageTime + invulnerabilityDuration)
            return;

        lastDamageTime = Time.time;
        currentHealth = Mathf.Clamp(currentHealth - damage, 0, maxHealth);
        UpdateHealthUI();

        Debug.Log("Pemain terkena serangan! Sisa HP: " + currentHealth + "/" + maxHealth);

        if (currentHealth <= 0)
        {
            Die();
        }
        else if (audioSource != null && hurtSound != null)
        {
            audioSource.PlayOneShot(hurtSound);
        }
    }

    public void Heal(int amount)
    {
        if (isDead) return;

        currentHealth = Mathf.Clamp(currentHealth + amount, 0, maxHealth);
        UpdateHealthUI();
    }

    private void UpdateHealthUI()
    {
        if (heartImages == null || heartImages.Length == 0) return;

        for (int i = 0; i < heartImages.Length; i++)
        {
            if (heartImages[i] == null) continue;

            bool isFull = i < currentHealth;

            if (emptyHeartSprite != null)
            {
                
                heartImages[i].gameObject.SetActive(true);
                if (isFull && fullHeartSprite != null)
                {
                    heartImages[i].sprite = fullHeartSprite;
                }
                else if (!isFull)
                {
                    heartImages[i].sprite = emptyHeartSprite;
                }
            }
            else
            {
                
                if (isFull && fullHeartSprite != null)
                {
                    heartImages[i].sprite = fullHeartSprite;
                }
                heartImages[i].gameObject.SetActive(isFull);
            }
        }
    }

    private void Die()
    {
        isDead = true;
        Debug.Log("Game Over! HP Pemain Habis.");

        if (audioSource != null && deathSound != null)
        {
            audioSource.PlayOneShot(deathSound);
        }

        foreach (MonoBehaviour script in scriptsToDisableOnDeath)
        {
            if (script != null) script.enabled = false;
        }

        if (playerAnimator != null)
        {
            playerAnimator.SetTrigger("Die");
        }

        StartCoroutine(FreezeGameAfterDeath());
    }

    private IEnumerator FreezeGameAfterDeath()
    {
        yield return new WaitForSeconds(deathAnimDuration);

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Time.timeScale = 0f;
    }
}