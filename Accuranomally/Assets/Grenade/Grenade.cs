using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Grenade : MonoBehaviour
{
    [Header("Pengaturan Ledakan")]
    public float fuseTime = 2.5f;
    public float explosionRadius = 5f;
    public int explosionDamage = 30;
    public float explosionForce = 500f;

    [Header("Ukuran Partikel")]
    public GameObject explosionParticlePrefab;
    public float explosionParticleScale = 2.0f;    
    public float explosionParticleLifetime = 3.0f; 

    [Header("Pengaturan Suara Ledakan")]
    public AudioClip explosionSound;
    [Range(0f, 1f)] public float soundVolume = 1f;
    public float soundMinDistance = 12f;          
    public float soundMaxDistance = 50f;          
    [Range(0f, 1f)] public float soundSpatialBlend = 0.6f; 
    [Range(0.5f, 1.5f)] public float explosionPitch = 0.9f; 
    public AudioMixerGroup outputMixerGroup;       

    private Rigidbody rb;
    private bool hasExploded = false;

    private void Start()
    {
        rb = GetComponent<Rigidbody>();
        Invoke(nameof(Explode), fuseTime);
    }

    private void Explode()
    {
        if (hasExploded) return;
        hasExploded = true;

        if (explosionParticlePrefab != null)
        {
            GameObject fx = Instantiate(explosionParticlePrefab, transform.position, Quaternion.identity);
            fx.transform.localScale = Vector3.one * explosionParticleScale;
            Destroy(fx, explosionParticleLifetime);
        }

        if (explosionSound != null)
        {
            PlayExplosionSound();
        }

        Collider[] hits = Physics.OverlapSphere(transform.position, explosionRadius);
        HashSet<ZombieHealth> damagedZombies = new HashSet<ZombieHealth>();
        HashSet<WolfAI> damagedWolves = new HashSet<WolfAI>();
        HashSet<FinalBossAI> damagedBosses = new HashSet<FinalBossAI>();

        foreach (Collider col in hits)
        {
            ZombieHealth zombie = col.GetComponentInParent<ZombieHealth>();
            if (zombie != null && !damagedZombies.Contains(zombie))
            {
                damagedZombies.Add(zombie);
                zombie.TakeDamage(explosionDamage);
            }

            WolfAI wolf = col.GetComponentInParent<WolfAI>();
            if (wolf != null && !damagedWolves.Contains(wolf))
            {
                damagedWolves.Add(wolf);
                wolf.TakeDamage(explosionDamage);
            }

            FinalBossAI boss = col.GetComponentInParent<FinalBossAI>();
            if (boss != null && !damagedBosses.Contains(boss))
            {
                damagedBosses.Add(boss);
                boss.TakeDamage(explosionDamage);
            }

            Rigidbody hitRb = col.attachedRigidbody;
            if (hitRb != null && hitRb != rb && boss == null)
            {
                hitRb.AddExplosionForce(explosionForce, transform.position, explosionRadius);
            }
        }

        Destroy(gameObject);
    }

    private void PlayExplosionSound()
    {
        GameObject tempAudio = new GameObject("GrenadeExplosionAudio");
        tempAudio.transform.position = transform.position;

        AudioSource tempSource = tempAudio.AddComponent<AudioSource>();
        tempSource.clip = explosionSound;
        tempSource.volume = soundVolume;
        tempSource.pitch = explosionPitch;
        tempSource.spatialBlend = soundSpatialBlend;
        tempSource.rolloffMode = AudioRolloffMode.Linear;
        tempSource.minDistance = soundMinDistance;
        tempSource.maxDistance = soundMaxDistance;

        if (outputMixerGroup != null)
        {
            tempSource.outputAudioMixerGroup = outputMixerGroup;
        }

        tempSource.Play();

        float duration = explosionSound.length / Mathf.Max(0.1f, Mathf.Abs(explosionPitch));
        Destroy(tempAudio, duration + 0.2f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.35f, 0f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}