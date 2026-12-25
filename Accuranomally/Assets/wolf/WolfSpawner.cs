using UnityEngine;

public class WolfSpawner : MonoBehaviour
{
    [Header("Prefab Wolf")]
    public GameObject wolfPrefab;

    [Header("Daftar Titik Spawn (Di Dalam Map)")]
    public Transform[] spawnPoints;

    [Header("Pengaturan Spawn")]
    public int maxWolves = 5;              // Jumlah maksimal wolf yang hidup bersamaan
    public float initialSpawnDelay = 5f;   // Jeda awal sebelum wolf pertama muncul (detik)
    public float spawnInterval = 4f;       // Jeda waktu spawn berikutnya (detik)

    private float nextSpawnTime = 0f;

    void Start()
    {
        // Mulai jeda awal dihitung sejak scene level dibuka
        nextSpawnTime = Time.time + initialSpawnDelay;
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;
        if (wolfPrefab == null || spawnPoints == null || spawnPoints.Length == 0) return;

        // Hitung jumlah wolf yang sedang ada di scene
        int currentWolves = GameObject.FindObjectsByType<WolfAI>(FindObjectsSortMode.None).Length;

        if (Time.time >= nextSpawnTime && currentWolves < maxWolves)
        {
            SpawnWolf();
            nextSpawnTime = Time.time + spawnInterval;
        }
    }

    void SpawnWolf()
    {
        // Pilih salah satu titik spawn secara acak dari daftar
        int randomIndex = Random.Range(0, spawnPoints.Length);
        Transform point = spawnPoints[randomIndex];

        if (point != null)
        {
            Instantiate(wolfPrefab, point.position, Quaternion.identity);
        }
    }

    // Menampilkan penanda lingkaran hijau di setiap titik spawn di Scene View
    void OnDrawGizmos()
    {
        if (spawnPoints == null) return;

        Gizmos.color = Color.green;
        foreach (Transform point in spawnPoints)
        {
            if (point != null)
            {
                Gizmos.DrawWireSphere(point.position, 0.5f);
            }
        }
    }
}