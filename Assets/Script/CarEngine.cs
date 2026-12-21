using UnityEngine;
using UnityEngine.InputSystem; // Required for New Input System

[RequireComponent(typeof(AudioSource))]
public class CarEngineSound : MonoBehaviour
{
    [Header("Audio Clips (From i6 German Pack)")]
    public AudioClip idleClip;      // e.g., int_idle.wav
    public AudioClip midRevClip;    // e.g., int_low_on.wav
    public AudioClip highRevClip;   // e.g., int_high_on.wav
    
    [Header("Transition Thresholds")]
    public float midRevThreshold = 10f;  
    public float highRevThreshold = 25f; 
    
    [Header("Smoothing")]
    public float crossfadeSpeed = 5f;
    
    private AudioSource audioSource;
    private Rigidbody rb;
    private InputAction moveAction;
    private bool isInitialized = false;
    private bool networkDrive;
    private float networkSpeed;
    private float networkThrottle;

    public void SetNetworkDrive(float speed, float throttle)
    {
        networkDrive = true;
        networkSpeed = Mathf.Max(0, speed);
        networkThrottle = throttle;
    }

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        rb = GetComponent<Rigidbody>();
        
        // Get the "Move" action from your InputSystem_Actions
        moveAction = InputSystem.actions?.FindAction("Player/Move");
        
        if (idleClip == null || midRevClip == null || highRevClip == null)
        {
            Debug.LogError("CarEngineSound: Missing engine audio clips!");
            return;
        }

        audioSource.volume = 0.01f; 
        
        if (moveAction == null)
        {
            Debug.LogError("CarEngineSound: Could not find 'Player/Move' action!");
            return;
        }

        audioSource.spatialBlend = 0.0f; 
        
        // Start with idle
        audioSource.clip = idleClip;
        audioSource.loop = true;
        audioSource.playOnAwake = true;
        audioSource.spatialBlend = 0.15f;
        audioSource.volume = 0.8f;
        
        isInitialized = true;
    }

    private void Update()
    {
        if (!isInitialized || rb == null || moveAction == null) return;
        
        float speed = networkDrive ? networkSpeed : rb.linearVelocity.magnitude;
        
        // Read input from New Input System
        float pedal = networkDrive ? networkThrottle : moveAction.ReadValue<Vector2>().y;
        bool isAccelerating = pedal > 0.1f;
        bool isBraking = pedal < -0.1f;
        
        // Determine target clip based on speed AND throttle input
        AudioClip targetClip = idleClip;
        float targetPitch = 0.8f;
        
        if (isAccelerating)
        {
            if (speed > highRevThreshold)
            {
                targetClip = highRevClip;
                targetPitch = 1.0f + (speed - highRevThreshold) * 0.02f;
            }
            else if (speed > midRevThreshold)
            {
                targetClip = midRevClip;
                targetPitch = 0.9f + (speed - midRevThreshold) * 0.03f;
            }
            else
            {
                targetClip = idleClip;
                targetPitch = 0.8f + speed * 0.02f;
            }
        }
        else if (isBraking)
        {
            // Braking: Drop pitch and stay on lower clips
            targetClip = (speed > 5f) ? midRevClip : idleClip;
            targetPitch = Mathf.Lerp(0.5f, 0.7f, speed / 10f);
        }
        else
        {
            // Coasting: Pitch follows momentum
            targetClip = (speed > 5f) ? midRevClip : idleClip;
            targetPitch = Mathf.Lerp(0.7f, 0.85f, speed / 10f);
        }
        
        // Smoothly transition between clips
        if (audioSource.clip != targetClip)
        {
            audioSource.clip = targetClip;
            audioSource.Play(); // Restart clip to sync phase
        }
        
        // Apply smooth pitch transition
        audioSource.pitch = Mathf.Lerp(audioSource.pitch, targetPitch, crossfadeSpeed * Time.deltaTime);
    }
}
