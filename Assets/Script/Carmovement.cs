using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class CarMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 12f;
    [SerializeField] private float turnSpeed = 90f;

    private Rigidbody rb;
    private float moveInput;
    private float turnInput;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
    }

    private void Update()
    {
        moveInput = 0f;
        turnInput = 0f;

        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveInput += 1f;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveInput -= 1f;

        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) turnInput += 1f;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) turnInput -= 1f;
    }

    private void FixedUpdate()
    {
        float turnAngle = turnInput * turnSpeed * Time.fixedDeltaTime;
        Quaternion turnOffset = Quaternion.Euler(0f, turnAngle, 0f);
        rb.MoveRotation(rb.rotation * turnOffset);

        Vector3 forwardMove = transform.forward * (moveInput * moveSpeed * Time.fixedDeltaTime);
        rb.MovePosition(rb.position + forwardMove);
    }
}