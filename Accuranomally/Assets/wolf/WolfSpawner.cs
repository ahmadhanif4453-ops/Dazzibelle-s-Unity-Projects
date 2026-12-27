using UnityEngine;

public class WolfSpawner : MonoBehaviour
{
    [Header("Prefab Wolf")]
    public GameObject wolfPrefab;

    [Header("Daftar Titik Spawn (Di Dalam Map)")]
    public Transform[] spawnPoints;

    [Header("Pengaturan Spawn")]
    public int maxWolves = 5;
    public float initialSpawnDelay = 5f;
    public float spawnInterval = 4f;

    private float nextSpawnTime = 0f;

    void Start()
    {
        nextSpawnTime = Time.time + initialSpawnDelay;
    }

    void Update()
    {
        if (Time.timeScale == 0f || TarunaCompanion.IsDialogueActive) return;
        if (wolfPrefab == null || spawnPoints == null || spawnPoints.Length == 0) return;

        int currentWolves = GameObject.FindObjectsByType<WolfAI>(FindObjectsSortMode.None).Length;

        if (Time.time >= nextSpawnTime && currentWolves < maxWolves)
        {
            SpawnWolf();
            nextSpawnTime = Time.time + spawnInterval;
        }
    }

    void SpawnWolf()
    {
        int randomIndex = Random.Range(0, spawnPoints.Length);
        Transform point = spawnPoints[randomIndex];

        if (point != null)
        {
            Instantiate(wolfPrefab, point.position, Quaternion.identity);
        }
    }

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