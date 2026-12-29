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

    [Header("Pause Saat Dialog")]
    [Tooltip("Jeda timer dan proses spawn serigala selama dialog NPC berlangsung")]
    public bool pauseDuringDialogue = true;

    private float nextSpawnTime = 0f;

    void Start()
    {
        nextSpawnTime = Time.time + initialSpawnDelay;
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;

        // Hentikan spawn jika level sudah selesai (termasuk selama jeda fadeDelay VictoryPanel)
        if (LevelObjectiveManager.Instance != null && LevelObjectiveManager.Instance.IsCompleted) return;

        bool isDialogueActive = pauseDuringDialogue &&
            (QuestNPC.IsDialogueActive || TarunaCompanion.IsDialogueActive);

        if (isDialogueActive)
        {
            // Geser timer agar initialSpawnDelay dan spawnInterval ikut membeku selama dialog
            nextSpawnTime += Time.deltaTime;
            return;
        }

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