using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class ZombieAudio : MonoBehaviour
{
    [Header("Daftar Suara Geraman Acak")]
    public AudioClip[] groanClips;
    public float minInterval = 4f;
    public float maxInterval = 10f;

    [Header("Daftar Suara Kematian")]
    public AudioClip[] deathClips;
    [Range(0f, 1f)] public float deathVolume = 1f;

    [Header("Variasi Nada (Pitch)")]
    public float minPitch = 0.85f;
    public float maxPitch = 1.15f;

    private AudioSource audioSource;
    private float nextPlayTime;
    private bool isDead = false;

    private void Start()
    {
        audioSource = GetComponent<AudioSource>();
        nextPlayTime = Time.time + Random.Range(1f, maxInterval);
    }

    private void Update()
    {
        if (isDead || groanClips == null || groanClips.Length == 0) return;

        if (Time.time >= nextPlayTime)
        {
            PlayRandomGroan();
            nextPlayTime = Time.time + Random.Range(minInterval, maxInterval);
        }
    }

    private void PlayRandomGroan()
    {
        if (audioSource.isPlaying) return;

        AudioClip selectedClip = groanClips[Random.Range(0, groanClips.Length)];
        audioSource.pitch = Random.Range(minPitch, maxPitch);
        audioSource.PlayOneShot(selectedClip);
    }

    public void PlayDeathSound()
    {
        isDead = true;
        if (audioSource != null) audioSource.Stop();

        if (deathClips == null || deathClips.Length == 0) return;

        AudioClip selectedClip = deathClips[Random.Range(0, deathClips.Length)];

        
        GameObject tempAudio = new GameObject("ZombieDeathAudio");
        tempAudio.transform.position = transform.position;

        AudioSource tempSource = tempAudio.AddComponent<AudioSource>();
        tempSource.clip = selectedClip;
        tempSource.volume = deathVolume;
        tempSource.pitch = Random.Range(minPitch, maxPitch);

        
        tempSource.spatialBlend = 1f;
        tempSource.rolloffMode = AudioRolloffMode.Linear;
        tempSource.minDistance = audioSource != null ? audioSource.minDistance : 2f;
        tempSource.maxDistance = audioSource != null ? audioSource.maxDistance : 15f;

        tempSource.Play();
        Destroy(tempAudio, selectedClip.length + 0.1f);
    }
}