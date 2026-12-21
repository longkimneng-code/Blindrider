using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Transform))]
public class DriverHeadLook : MonoBehaviour
{
    [Header("Mouse Sensitivity")]
    public float mouseSensitivity = 2.0f;

    [Header("Vertical Rotation Limits (X-Axis: Look Up/Down)")]
    [Tooltip("Minimum X rotation (looking down). Negative values.")]
    public float minXRotation = -30f; 
    
    [Tooltip("Maximum X rotation (looking up). Positive values.")]
    public float maxXRotation = 30f;  

    [Header("Horizontal Rotation Limits (Y-Axis: Look Left/Right)")]
    [Tooltip("Minimum Y rotation (looking left/back). Negative values allow looking behind.")]
    public float minYRotation = -45f; 
    
    [Tooltip("Maximum Y rotation (looking right/forward). Positive values.")]
    public float maxYRotation = 45f;  

    [Header("Smoothness")]
    public float rotationSmoothSpeed = 10f;

    private Transform headTransform;
    private InputAction lookAction;
    private Vector2 currentLookInput;
    
    // Separate targets for each axis
    private float targetXRotation;
    private float targetYRotation;
    private float currentXRotation;
    private float currentYRotation;

    private void Awake()
    {
        headTransform = GetComponent<Transform>();
        lookAction = InputSystem.actions?.FindAction("Player/Look");
        
        if (lookAction == null)
            Debug.LogError("DriverHeadLook: 'Player/Look' action not found in Input System!");
            
        // Initialize current rotations to prevent snapping on start
        Vector3 startEuler = headTransform.localEulerAngles;
        currentXRotation = startEuler.x;
        currentYRotation = startEuler.y;
        targetXRotation = currentXRotation;
        targetYRotation = currentYRotation;
    }

    private void OnEnable() => lookAction?.Enable();
    private void OnDisable() => lookAction?.Disable();

    private void Update()
    {
        if (lookAction == null || headTransform == null) return;

        // Read mouse delta
        Vector2 mouseDelta = lookAction.ReadValue<Vector2>();
        currentLookInput = mouseDelta * mouseSensitivity * Time.deltaTime;

        // --- VERTICAL (X-AXIS): Look Up/Down ---
        targetXRotation -= currentLookInput.y; // Invert Y input for natural look up/down
        targetXRotation = Mathf.Clamp(targetXRotation, minXRotation, maxXRotation);

        // --- HORIZONTAL (Y-AXIS): Look Left/Right ---
        targetYRotation += currentLookInput.x;
        targetYRotation = Mathf.Clamp(targetYRotation, minYRotation, maxYRotation);

        // Smoothly interpolate both axes
        currentXRotation = Mathf.LerpAngle(currentXRotation, targetXRotation, rotationSmoothSpeed * Time.deltaTime);
        currentYRotation = Mathf.LerpAngle(currentYRotation, targetYRotation, rotationSmoothSpeed * Time.deltaTime);
        
        // Apply combined rotation
        headTransform.localRotation = Quaternion.Euler(currentXRotation, currentYRotation, 0f);
    }
}