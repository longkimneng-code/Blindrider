using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(AudioSource))]
public class CarCollisionSound : MonoBehaviour
{
    [Header("Audio Clips")]
    public AudioClip lightBumpClip;
    public AudioClip heavyCrashClip;

    [Header("Settings")]
    public float minImpactForce = 2f;
    public float maxImpactForce = 15f;

    // Expose these so MultiplayerRide can use the exact same thresholds
    public float MinImpactForce => minImpactForce;
    public float MaxImpactForce => maxImpactForce;

    public UnityEvent<float> ImpactOccurred;

    private AudioSource audioSource;
    private const float MAX_COLLISION_VOLUME = 0.2f;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0.6f;
    }

    private void OnCollisionEnter(Collision collision)
    {
        float impactForce = collision.relativeVelocity.magnitude;
        if (impactForce < minImpactForce) return;

        // Calculate capped volume locally
        float normalizedImpact = Mathf.Clamp01((impactForce - minImpactForce) / (maxImpactForce - minImpactForce));
        float vol = normalizedImpact * MAX_COLLISION_VOLUME;

        PlayImpact(impactForce, vol);
        ImpactOccurred?.Invoke(impactForce);
    }

    /// <summary>
    /// Plays collision sound with a pre-calculated safe volume.
    /// </summary>
    public void PlayImpact(float impactForce, float volume)
    {
        if (lightBumpClip == null || heavyCrashClip == null) return;

        AudioClip clipToPlay;
        float pitchShift;

        if (impactForce >= maxImpactForce)
        {
            clipToPlay = heavyCrashClip;
            pitchShift = 0.6f;
        }
        else
        {
            clipToPlay = lightBumpClip;
            pitchShift = 0.75f;
        }

        audioSource.pitch = pitchShift;
        audioSource.PlayOneShot(clipToPlay, volume);

        Invoke(nameof(ResetPitch), 0.3f);
    }

    private void ResetPitch()
    {
        audioSource.pitch = 1f;
    }
}