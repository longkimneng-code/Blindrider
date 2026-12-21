using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class CarMovement : MonoBehaviour
{
    [Header("Driving")]
    [SerializeField] private float moveSpeed = 12f;
    [SerializeField] private float reverseSpeed = 4.5f;
    [SerializeField] private float acceleration = 6.5f;
    [SerializeField] private float braking = 10f;
    [SerializeField] private float lateralGrip = 12f;

    [Header("Steering")]
    [SerializeField] private float turnSpeed = 90f;
    [SerializeField] private float steeringAcceleration = 180f;
    [SerializeField] private float maxSteeringAngle = 32f;
    [SerializeField] private float stationaryTurnSpeed = 28f;
    [SerializeField] private float wheelbase = 2.89f;

    [Header("Terrain")]
    [SerializeField] private float wheelRadius = 0.27f;
    [SerializeField] private float maxSlopeAngle = 42f;
    [SerializeField] private float maxStepHeight = 0.20f;
    [SerializeField] private float chassisTiltResponse = 9f;

    private const float IntoWallThreshold = -0.15f;
    private const float InputDeadzone = 0.05f;
    private const float ProbeHeight = 0.25f;
    private const float ProbeTravel = 0.12f;
    private readonly RaycastHit[] groundHits = new RaycastHit[16];
    private readonly List<Wheel> wheels = new List<Wheel>(4);

    private Rigidbody rb;
    private PhysicsMaterial drivingMaterial;
    private InputAction moveAction;
    private Vector2 driveInput;
    private Vector3 travelDirection;
    private Vector3 blockedNormal;
    private Vector3 groundNormal = Vector3.up;
    private float groundHeight;
    private float steeringAngle;
    private float wheelRoll;
    private bool grounded;
    private bool externalInput;

    public Vector2 CurrentDriveInput => driveInput;
    public float CurrentSteeringAngle => steeringAngle;
    public float CurrentWheelRoll => wheelRoll;

    public void SetNetworkInput(Vector2 input)
    {
        externalInput = true;
        driveInput = Vector2.ClampMagnitude(input, 1f);
    }

    public void ApplyRemoteWheelPose(float steering, float roll)
    {
        steeringAngle = steering;
        wheelRoll = roll;
        UpdateWheelVisuals();
    }

    private struct Wheel
    {
        public Transform Transform;
        public Quaternion RestRotation;
        public bool Front;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        moveAction = InputSystem.actions?.FindAction("Player/Move");

        // The controller supplies tire grip and braking. Low friction lets the
        // rounded wheel contacts roll over small changes in road height.
        drivingMaterial = new PhysicsMaterial("Car Driving")
        {
            staticFriction = 0f,
            dynamicFriction = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounciness = 0f
        };
        foreach (Collider collider in GetComponentsInChildren<Collider>())
        {
            if (collider.attachedRigidbody != rb || collider.isTrigger || !collider.enabled)
                continue;
            collider.sharedMaterial = drivingMaterial;
            if (collider is SphereCollider && collider.name.StartsWith("Wheel_"))
            {
                wheels.Add(new Wheel
                {
                    Transform = collider.transform,
                    RestRotation = collider.transform.localRotation,
                    Front = collider.name.StartsWith("Wheel_F")
                });
            }
        }
    }

    private void OnDestroy()
    {
        if (drivingMaterial != null)
            Destroy(drivingMaterial);
    }

    private void Update()
    {
        if (!externalInput)
            driveInput = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        UpdateGroundContact(dt);

        Vector3 supportNormal = grounded ? groundNormal : Vector3.up;
        Vector3 forward = Vector3.ProjectOnPlane(rb.rotation * Vector3.forward, supportNormal).normalized;
        Vector3 right = Vector3.Cross(supportNormal, forward);
        Vector3 velocity = rb.linearVelocity;
        float forwardSpeed = Vector3.Dot(velocity, forward);
        float throttle = Mathf.Abs(driveInput.y) > InputDeadzone ? driveInput.y : 0f;
        float targetSpeed = throttle * (throttle < 0f ? reverseSpeed : moveSpeed);
        bool blocked = IsBlocked(forward, throttle);

        UpdateSteering(supportNormal, forwardSpeed, throttle, blocked, dt);

        if (grounded)
        {
            bool brakingNow = throttle == 0f || targetSpeed * forwardSpeed < 0f
                              || Mathf.Abs(targetSpeed) < Mathf.Abs(forwardSpeed);
            float nextSpeed = Mathf.MoveTowards(forwardSpeed, targetSpeed,
                (brakingNow ? braking : acceleration) * dt);
            float sideSpeed = Mathf.MoveTowards(Vector3.Dot(velocity, right), 0f, lateralGrip * dt);

            Vector3 tangentVelocity = blocked ? Vector3.zero : forward * nextSpeed + right * sideSpeed;
            float normalSpeed = Vector3.Dot(velocity, supportNormal);
            rb.linearVelocity = tangentVelocity + supportNormal * normalSpeed;

            // Hold the car on a grade, including while steering at a standstill.
            // Airborne motion is left to gravity and momentum.
            rb.AddForce(-Vector3.ProjectOnPlane(Physics.gravity, supportNormal), ForceMode.Acceleration);
        }

        Vector3 planarVelocity = Vector3.ProjectOnPlane(rb.linearVelocity, Vector3.up);
        travelDirection = planarVelocity.sqrMagnitude > 0.0025f
            ? planarVelocity.normalized
            : Vector3.zero;

        AnimateWheels(Vector3.Dot(rb.linearVelocity, forward), dt);
    }

    private bool IsBlocked(Vector3 forward, float throttle)
    {
        if (blockedNormal == Vector3.zero)
            return false;
        if (throttle == 0f)
            return true;

        Vector3 direction = Vector3.ProjectOnPlane(forward, Vector3.up).normalized * Mathf.Sign(throttle);
        if (Vector3.Dot(direction, blockedNormal) < IntoWallThreshold)
            return true;

        blockedNormal = Vector3.zero;
        return false;
    }

    private void UpdateSteering(Vector3 supportNormal, float speed, float throttle, bool blocked, float dt)
    {
        float steerInput = Mathf.Abs(driveInput.x) > InputDeadzone ? driveInput.x : 0f;
        steeringAngle = Mathf.MoveTowards(steeringAngle, steerInput * maxSteeringAngle, steeringAcceleration * dt);

        // Bicycle-model yaw at speed, blended into a slow turn-in-place at rest.
        float movingYaw = Mathf.Tan(steeringAngle * Mathf.Deg2Rad) * speed / wheelbase * Mathf.Rad2Deg;
        float pivotYaw = steerInput * stationaryTurnSpeed * (throttle < 0f ? -1f : 1f);
        float movingBlend = blocked ? 0f : Mathf.InverseLerp(0.15f, 1.5f, Mathf.Abs(speed));
        float targetYaw = Mathf.Clamp(Mathf.Lerp(pivotYaw, movingYaw, movingBlend), -turnSpeed, turnSpeed);
        if (!grounded)
            targetYaw *= 0.1f;

        float currentYaw = Vector3.Dot(rb.angularVelocity, supportNormal) * Mathf.Rad2Deg;
        float nextYaw = Mathf.MoveTowards(currentYaw, targetYaw, steeringAcceleration * dt);

        // Correct pitch and roll gradually as the wheels follow terrain.
        Vector3 currentUp = rb.rotation * Vector3.up;
        Vector3 tiltCorrection = Vector3.Cross(currentUp, groundNormal) * chassisTiltResponse;
        Vector3 currentTilt = Vector3.ProjectOnPlane(rb.angularVelocity, supportNormal);
        Vector3 nextTilt = Vector3.Lerp(currentTilt, tiltCorrection, 1f - Mathf.Exp(-10f * dt));
        rb.angularVelocity = supportNormal * (nextYaw * Mathf.Deg2Rad) + nextTilt;
    }

    private void UpdateGroundContact(float dt)
    {
        Vector3 normalSum = Vector3.zero;
        Vector3 frontSum = Vector3.zero, rearSum = Vector3.zero;
        Vector3 rightSum = Vector3.zero, leftSum = Vector3.zero;
        int hitCount = 0, frontCount = 0, rearCount = 0, rightCount = 0, leftCount = 0;
        groundHeight = float.PositiveInfinity;
        Vector3 carRight = rb.rotation * Vector3.right;

        foreach (Wheel wheel in wheels)
        {
            Vector3 position = wheel.Transform.position;
            if (!TryGroundHit(position + Vector3.up * ProbeHeight,
                    ProbeHeight + wheelRadius + ProbeTravel, out RaycastHit hit))
                continue;

            normalSum += hit.normal;
            groundHeight = Mathf.Min(groundHeight, hit.point.y);
            hitCount++;
            if (wheel.Front)
            {
                frontSum += hit.point;
                frontCount++;
            }
            else
            {
                rearSum += hit.point;
                rearCount++;
            }
            if (Vector3.Dot(position - rb.position, carRight) > 0f)
            {
                rightSum += hit.point;
                rightCount++;
            }
            else
            {
                leftSum += hit.point;
                leftCount++;
            }
        }

        if (wheels.Count == 0 && TryGroundHit(rb.position + Vector3.up * ProbeHeight,
                ProbeHeight + wheelRadius + ProbeTravel, out RaycastHit fallbackHit))
        {
            normalSum = fallbackHit.normal;
            groundHeight = fallbackHit.point.y;
            hitCount = 1;
        }

        grounded = hitCount > 0;
        Vector3 targetNormal = grounded ? normalSum.normalized : Vector3.up;
        if (frontCount > 0 && rearCount > 0 && rightCount > 0 && leftCount > 0)
        {
            Vector3 longitudinal = frontSum / frontCount - rearSum / rearCount;
            Vector3 transverse = rightSum / rightCount - leftSum / leftCount;
            Vector3 wheelPlane = Vector3.Cross(longitudinal, transverse).normalized;
            if (IsDrivableNormal(wheelPlane))
                targetNormal = wheelPlane;
        }

        groundNormal = Vector3.Slerp(groundNormal, targetNormal, 1f - Mathf.Exp(-10f * dt));
    }

    private bool IsDrivableNormal(Vector3 normal)
    {
        return normal.y >= Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);
    }

    private bool TryGroundHit(Vector3 origin, float distance, out RaycastHit closest)
    {
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        closest = default;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = groundHits[i];
            if (hit.collider.attachedRigidbody == rb || !IsDrivableNormal(hit.normal) || hit.distance >= nearest)
                continue;
            closest = hit;
            nearest = hit.distance;
        }
        return nearest < float.PositiveInfinity;
    }

    private void AnimateWheels(float speed, float dt)
    {
        wheelRoll = Mathf.Repeat(wheelRoll + speed / wheelRadius * Mathf.Rad2Deg * dt, 360f);
        UpdateWheelVisuals();
    }

    private void UpdateWheelVisuals()
    {
        foreach (Wheel wheel in wheels)
        {
            Quaternion steer = Quaternion.AngleAxis(wheel.Front ? steeringAngle : 0f, Vector3.up);
            wheel.Transform.localRotation = steer * wheel.RestRotation * Quaternion.AngleAxis(wheelRoll, Vector3.up);
        }
    }

    private void OnCollisionEnter(Collision collision) => StopAtObstacle(collision);
    private void OnCollisionStay(Collision collision) => StopAtObstacle(collision);

    private void StopAtObstacle(Collision collision)
    {
        if (travelDirection == Vector3.zero)
            return;

        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            if (IsDrivableNormal(contact.normal))
                continue;

            Vector3 horizontalNormal = Vector3.ProjectOnPlane(contact.normal, Vector3.up).normalized;
            if (Vector3.Dot(travelDirection, horizontalNormal) >= IntoWallThreshold)
                continue;
            if (TryClimbStep(contact, horizontalNormal))
                continue;

            // Tall walls, barriers and crates still stop forward movement.
            blockedNormal = horizontalNormal;
            rb.linearVelocity = Vector3.Project(rb.linearVelocity, groundNormal);
            rb.angularVelocity = Vector3.zero;
            break;
        }
    }

    private bool TryClimbStep(ContactPoint contact, Vector3 horizontalNormal)
    {
        if (!grounded || Mathf.Abs(driveInput.y) <= InputDeadzone)
            return false;

        float heightLimit = groundHeight + maxStepHeight;
        if (contact.point.y > heightLimit + 0.03f)
            return false;

        Collider obstacle = contact.otherCollider;
        if (obstacle.attachedRigidbody != null)
            return false;

        // Look for a reachable top surface beyond the contact point. A tall
        // obstacle has no drivable surface within the curb-height limit.
        Vector3 probe = contact.point - horizontalNormal * 0.12f;
        probe.y = heightLimit + 0.05f;
        if (!TryGroundHit(probe, maxStepHeight + 0.10f, out RaycastHit hit) || hit.collider != obstacle)
            return false;

        float step = hit.point.y - groundHeight;
        if (step > maxStepHeight + 0.02f)
            return false;
        if (step > 0.025f)
        {
            Vector3 velocity = rb.linearVelocity;
            velocity.y = Mathf.Max(velocity.y, Mathf.Min(1f, Mathf.Sqrt(2f * -Physics.gravity.y * step)));
            rb.linearVelocity = velocity;
        }
        return true;
    }
}
