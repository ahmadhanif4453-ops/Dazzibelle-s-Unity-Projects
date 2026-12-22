using UnityEngine;

public class HealthPickup : MonoBehaviour
{
    [Header("Pengaturan Heal")]
    public int healAmount = 1;
    public bool onlyPickupWhenDamaged = true; 

    [Header("Animasi Berputar & Melayang")]
    public float rotateSpeed = 90f;
    public float bobSpeed = 2.5f;
    public float bobHeight = 0.12f;

    [Header("Efek Suara & Partikel (Opsional)")]
    public AudioClip pickupSound;
    [Range(0f, 1f)] public float soundVolume = 1f;
    public GameObject pickupParticlePrefab;

    private Vector3 startPos;

    private void Start()
    {
        startPos = transform.position;
    }

    private void Update()
    {
        
        transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);

        
        float newY = startPos.y + Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        transform.position = new Vector3(transform.position.x, newY, transform.position.z);
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerHealth playerHealth = other.GetComponentInParent<PlayerHealth>();
        if (playerHealth == null || playerHealth.IsDead) return;

        
        if (!other.CompareTag("Player") && !playerHealth.CompareTag("Player")) return;

        
        if (onlyPickupWhenDamaged && playerHealth.currentHealth >= playerHealth.maxHealth)
            return;

        
        playerHealth.Heal(healAmount);

       
        if (pickupSound != null)
        {
            AudioSource.PlayClipAtPoint(pickupSound, transform.position, soundVolume);
        }

       
        if (pickupParticlePrefab != null)
        {
            GameObject fx = Instantiate(pickupParticlePrefab, transform.position, Quaternion.identity);
            Destroy(fx, 2f);
        }

        Destroy(gameObject);
    }
}