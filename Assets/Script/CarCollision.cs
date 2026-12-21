using UnityEngine;
using System;

[RequireComponent(typeof(AudioSource))]
public class CarCollisionSound : MonoBehaviour
{
    [Header("Repurposed Engine Sounds")]
    public AudioClip lightBumpClip;   // Use int_idle.wav or int_low_on.wav
    public AudioClip heavyCrashClip;  // Use int_high_on.wav or int_maxRPM.wav
    
    [Header("Impact Thresholds")]
    public float minImpactForce = 2f;  // Minimum force to trigger sound
    public float maxImpactForce = 15f; // Force for full-volume crash
    
    private AudioSource audioSource;
    public event Action<float> ImpactOccurred;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        
        // Separate audio source so collisions don't interrupt engine
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0.6f; // Directional: helps blind driver locate impact
        audioSource.volume = 0.9f;
    }

    private void OnCollisionEnter(Collision collision)
    {
        float impactForce = collision.relativeVelocity.magnitude;
        if (impactForce < minImpactForce) return;
        PlayImpact(impactForce);
        ImpactOccurred?.Invoke(impactForce);
    }

    public void PlayImpact(float impactForce)
    {
        if (lightBumpClip == null || heavyCrashClip == null || impactForce < minImpactForce) return;
        
        AudioClip clipToPlay;
        float volume;
        float pitchShift;
        
        if (impactForce >= maxImpactForce)
        {
            // HEAVY CRASH: Pitch DOWN high-RPM clip → sounds metallic/crunchy
            clipToPlay = heavyCrashClip;
            volume = 1.0f;
            pitchShift = 0.6f; // Low pitch = heavy impact
        }
        else
        {
            // LIGHT BUMP: Pitch DOWN idle clip → sounds like dull thud
            clipToPlay = lightBumpClip;
            volume = Mathf.Clamp01((impactForce - minImpactForce) / (maxImpactForce - minImpactForce));
            pitchShift = 0.75f; // Slightly higher than crash = lighter impact
        }
        
        // Play with modified pitch/volume
        audioSource.pitch = pitchShift;
        audioSource.PlayOneShot(clipToPlay, volume);
        
        // Reset pitch after short delay to avoid affecting next sound
        Invoke(nameof(ResetPitch), 0.3f);
    }

    private void ResetPitch() => audioSource.pitch = 1.0f;
}
