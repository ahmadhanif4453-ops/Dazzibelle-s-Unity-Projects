using UnityEngine;

[RequireComponent(typeof(Collider))]
public class CollectibleItem : MonoBehaviour
{
    [Header("Animasi Melayang")]
    public float rotateSpeed = 50f;
    public float bobHeight = 0.15f;
    public float bobSpeed = 2f;

    [Header("Efek Ambil (Opsional)")]
    public AudioClip pickupSound;
    [Range(0f, 1f)] public float pickupVolume = 1f;
    public GameObject pickupParticle;

    private Vector3 startPos;
    private bool isCollected = false;

    void Start()
    {
        startPos = transform.position;
        GetComponent<Collider>().isTrigger = true;
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;

        // Naik-turun halus dan putar di sumbu Y dunia agar tetap tegak
        float newY = startPos.y + Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        transform.position = new Vector3(startPos.x, newY, startPos.z);
        transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
    }

    void OnTriggerEnter(Collider other)
    {
        if (isCollected || Time.timeScale == 0f) return;

        PlayerHealth playerHealth = other.GetComponentInParent<PlayerHealth>();
        bool isPlayer = playerHealth != null
            || other.CompareTag("Player")
            || other.transform.root.CompareTag("Player");

        if (!isPlayer) return;
        if (playerHealth != null && playerHealth.IsDead) return;

        isCollected = true;
        PlayPickupEffect();

        LevelObjectiveManager manager = LevelObjectiveManager.Instance != null
            ? LevelObjectiveManager.Instance
            : FindFirstObjectByType<LevelObjectiveManager>();

        if (manager != null)
        {
            manager.CollectItem();
        }
        else
        {
            Debug.LogWarning("LevelObjectiveManager belum ada di scene!");
        }

        Destroy(gameObject);
    }

    void PlayPickupEffect()
    {
        if (pickupParticle != null)
        {
            GameObject fx = Instantiate(pickupParticle, transform.position, Quaternion.identity);
            Destroy(fx, 2f);
        }

        if (pickupSound != null)
        {
            GameObject audioObj = new GameObject("PickupAudio");
            AudioSource source = audioObj.AddComponent<AudioSource>();
            source.clip = pickupSound;
            source.volume = pickupVolume;
            source.spatialBlend = 0f; // 2D agar selalu terdengar jelas seperti suara UI
            source.Play();
            Destroy(audioObj, pickupSound.length + 0.1f);
        }
    }
}