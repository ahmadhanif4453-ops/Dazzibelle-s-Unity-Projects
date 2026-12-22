using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class GrenadeThrower : MonoBehaviour
{
    [Header("Referensi")]
    public GameObject grenadePrefab;
    public Transform throwPoint;
    public Camera aimCamera;

    [Header("Kekuatan & Stok Lemparan")]
    public float throwForce = 12f;
    public float upwardForce = 3f;
    public float throwCooldown = 1.0f;
    public int maxGrenades = 3;
    public int currentGrenades;
    public bool infiniteGrenades = false;

    [Header("UI Granat")]
    public TextMeshProUGUI grenadeText;   
    public Image grenadeIcon;             
    [Range(0f, 1f)] public float emptyAlpha = 0.4f;

    [Header("Suara Lempar (Opsional)")]
    public AudioClip throwSound;

    private PlayerHealth playerHealth;
    private Collider[] playerColliders;
    private float nextThrowTime = 0f;

    private void Start()
    {
        currentGrenades = maxGrenades;
        playerHealth = GetComponentInParent<PlayerHealth>();

        if (aimCamera == null)
        {
            aimCamera = Camera.main;
        }

        playerColliders = playerHealth != null
            ? playerHealth.GetComponentsInChildren<Collider>()
            : GetComponentsInChildren<Collider>();

        UpdateGrenadeUI();
    }

    private void Update()
    {
        if (Time.timeScale == 0f) return;
        if (playerHealth != null && playerHealth.IsDead) return;

        bool pressedThrow = Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame;
        if (pressedThrow && Time.time >= nextThrowTime && (infiniteGrenades || currentGrenades > 0))
        {
            ThrowGrenade();
        }
    }

    private void ThrowGrenade()
    {
        if (grenadePrefab == null) return;

        nextThrowTime = Time.time + throwCooldown;
        if (!infiniteGrenades)
        {
            currentGrenades--;
            UpdateGrenadeUI();
        }

        Transform camTransform = aimCamera != null ? aimCamera.transform : transform;
        Vector3 spawnPos = throwPoint != null
            ? throwPoint.position
            : camTransform.position + camTransform.forward * 0.7f;

        GameObject grenadeObj = Instantiate(grenadePrefab, spawnPos, camTransform.rotation);

        Collider grenadeCollider = grenadeObj.GetComponent<Collider>();
        if (grenadeCollider != null && playerColliders != null)
        {
            foreach (Collider pCol in playerColliders)
            {
                if (pCol != null && pCol.enabled && pCol != grenadeCollider)
                {
                    Physics.IgnoreCollision(grenadeCollider, pCol);
                }
            }
        }

        Rigidbody rb = grenadeObj.GetComponent<Rigidbody>();
        if (rb != null)
        {
            Vector3 velocity = camTransform.forward * throwForce + Vector3.up * upwardForce;
            rb.AddForce(velocity, ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * 5f, ForceMode.VelocityChange);
        }

        if (throwSound != null)
        {
            AudioSource.PlayClipAtPoint(throwSound, spawnPos);
        }
    }

    public void UpdateGrenadeUI()
    {
        bool hasGrenade = infiniteGrenades || currentGrenades > 0;

        if (grenadeText != null)
        {
            grenadeText.text = currentGrenades.ToString();
            grenadeText.alpha = hasGrenade ? 1f : emptyAlpha;
        }

        if (grenadeIcon != null)
        {
            Color c = grenadeIcon.color;
            c.a = hasGrenade ? 1f : emptyAlpha;
            grenadeIcon.color = c;
        }
    }
}