using UnityEngine;

public class BossAreaAttack : MonoBehaviour
{
    [Header("Ukuran & Damage Area")]
    public float radius = 2.8f;
    public float warningDuration = 1.25f;
    public int damage = 1;
    public float maxHeightDiff = 2.2f;
    public float cleanupDelay = 1.5f;

    [Header("Visual Telegraph Lingkaran Sihir")]
    [Tooltip("Objek disc/quad indikator di lantai (opsional, default memakai child pertama atau transform ini)")]
    public Transform warningVisual;
    public Color warningStartColor = new Color(0.65f, 0.1f, 1f, 0.25f);
    public Color warningEndColor = new Color(1f, 0.12f, 0.35f, 0.85f);

    [Header("Ledakan & Audio (Opsional)")]
    public GameObject explosionVFXPrefab;
    public AudioClip chargeSound;
    public AudioClip explosionSound;
    [Range(0f, 1f)] public float soundVolume = 0.9f;

    Transform targetPlayer;
    PlayerHealth playerHealth;
    Renderer warningRenderer;
    Material warningMaterialInstance;
    Vector3 baseWarningScale;
    float elapsed;
    bool hasDetonated;
    bool hasPlayedCharge;

    public void Initialize(Transform player, float overrideRadius = -1f, int overrideDamage = -1, float overrideWarning = -1f)
    {
        targetPlayer = player;
        if (targetPlayer != null)
        {
            playerHealth = targetPlayer.GetComponentInParent<PlayerHealth>()
                ?? targetPlayer.GetComponentInChildren<PlayerHealth>();
        }

        if (overrideRadius > 0f) radius = overrideRadius;
        if (overrideDamage >= 0) damage = overrideDamage;
        if (overrideWarning > 0f) warningDuration = overrideWarning;
    }

    void Start()
    {
        if (warningVisual == null)
        {
            warningVisual = transform.childCount > 0 ? transform.GetChild(0) : transform;
        }

        baseWarningScale = warningVisual.localScale;
        warningRenderer = warningVisual.GetComponentInChildren<Renderer>();

        if (warningRenderer != null)
        {
            warningMaterialInstance = warningRenderer.material;
            SetMaterialColor(warningStartColor);
        }

        float diameter = radius * 2f;
        warningVisual.localScale = new Vector3(diameter * 0.2f, baseWarningScale.y, diameter * 0.2f);
    }

    void Update()
    {
        if (hasDetonated || Time.timeScale == 0f) return;

        if (FinalBossManager.IsDialogueActive || QuestNPC.IsDialogueActive || TarunaCompanion.IsDialogueActive)
            return;

        if (!hasPlayedCharge && chargeSound != null)
        {
            hasPlayedCharge = true;
            AudioSource.PlayClipAtPoint(chargeSound, transform.position, soundVolume * 0.8f);
        }

        elapsed += Time.deltaTime;
        float t = warningDuration > 0f ? Mathf.Clamp01(elapsed / warningDuration) : 1f;

        if (warningVisual != null)
        {
            float diameter = radius * 2f;
            float currentDiameter = Mathf.Lerp(diameter * 0.25f, diameter, t);
            warningVisual.localScale = new Vector3(currentDiameter, baseWarningScale.y, currentDiameter);
        }

        if (warningMaterialInstance != null)
        {
            Color c = Color.Lerp(warningStartColor, warningEndColor, t);
            float pulse = 1f + Mathf.Sin(Time.time * 18f) * 0.1f;
            c.a = Mathf.Clamp01(c.a * pulse);
            SetMaterialColor(c);
        }

        if (t >= 1f)
        {
            Detonate();
        }
    }

    void Detonate()
    {
        hasDetonated = true;

        if (warningVisual != null)
        {
            warningVisual.gameObject.SetActive(false);
        }

        if (explosionVFXPrefab != null)
        {
            GameObject vfx = Instantiate(explosionVFXPrefab, transform.position, Quaternion.identity);
            Destroy(vfx, 3f);
        }

        if (explosionSound != null)
        {
            AudioSource.PlayClipAtPoint(explosionSound, transform.position, soundVolume);
        }

        if (targetPlayer != null && playerHealth != null && !playerHealth.IsDead)
        {
            Vector3 diff = targetPlayer.position - transform.position;
            float heightDiff = Mathf.Abs(diff.y);
            diff.y = 0f;

            if (diff.magnitude <= radius && heightDiff <= maxHeightDiff)
            {
                playerHealth.TakeDamage(damage);
                Debug.Log("Serangan area bos mengenai Player! Damage: " + damage);
            }
        }

        Destroy(gameObject, cleanupDelay);
    }

    void SetMaterialColor(Color color)
    {
        if (warningMaterialInstance == null) return;

        if (warningMaterialInstance.HasProperty("_BaseColor"))
            warningMaterialInstance.SetColor("_BaseColor", color);
        else if (warningMaterialInstance.HasProperty("_Color"))
            warningMaterialInstance.SetColor("_Color", color);
    }

    void OnDestroy()
    {
        if (warningMaterialInstance != null)
            Destroy(warningMaterialInstance);
    }
}