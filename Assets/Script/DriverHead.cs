using UnityEngine;
using UnityEngine.InputSystem; // Required for New Input System

public class DriverHeadLook : MonoBehaviour
{
    [Header("Head Movement Settings")]
    public float sensitivityX = 2f;
    public float sensitivityY = 2f;
    
    [Header("Rotation Limits")]
    public float minY = -45f;
    public float maxY = 45f;

    private float rotationY = 0f;
    private InputAction lookAction;

    private void Awake()
    {
        // Get the "Look" action from your existing InputSystem_Actions asset
        // This matches the "Player/Look" action defined in your .inputactions file
        lookAction = InputSystem.actions?.FindAction("Player/Look");
        
        if (lookAction == null)
        {
            Debug.LogError("DriverHeadLook: Could not find 'Player/Look' action in InputSystem_Actions!");
        }
    }

    private void OnEnable()
    {
        if (lookAction != null) lookAction.Enable();
    }

    private void OnDisable()
    {
        if (lookAction != null) lookAction.Disable();
    }

    private void Update()
    {
        if (lookAction == null) return;

        // Read mouse delta from the New Input System
        Vector2 lookInput = lookAction.ReadValue<Vector2>();
        
        float mouseX = lookInput.x * sensitivityX;
        float mouseY = lookInput.y * sensitivityY;

        float rotationX = transform.localEulerAngles.y + mouseX;

        if(rotationX > 180f) rotationX -= 360f;
        if(rotationY < -180f) rotationX += 360f;

        rotationX = Mathf.Clamp(rotationX, -85f, 85f);

        // Rotate up/down (X-axis rotation, clamped)
        rotationY -= mouseY;
        rotationY = Mathf.Clamp(rotationY, minY, maxY);
        
        // Apply vertical rotation locally
        transform.localEulerAngles = new Vector3(rotationY, rotationX, 0);
    }
}