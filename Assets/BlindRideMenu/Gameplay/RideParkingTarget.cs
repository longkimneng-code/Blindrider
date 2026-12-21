using UnityEngine;

namespace BlindRide.Gameplay
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class RideParkingTarget : MonoBehaviour
    {
        [SerializeField] private float maximumSpeed = .35f;

        public bool IsParked(Transform car, float speed)
        {
            if (speed > maximumSpeed) return false;
            var zone = GetComponent<BoxCollider>();
            Vector3 point = transform.InverseTransformPoint(car.position) - zone.center;
            Vector3 half = zone.size * .5f;
            // The full car footprint must fit inside the bay, in either direction.
            var direction = transform.InverseTransformDirection(car.forward);
            if (Mathf.Abs(direction.z) < .90f) return false;
            float width = .85f * Mathf.Abs(direction.z) + 1.88f * Mathf.Abs(direction.x);
            float length = 1.88f * Mathf.Abs(direction.z) + .85f * Mathf.Abs(direction.x);
            return Mathf.Abs(point.x) + width <= half.x &&
                   Mathf.Abs(point.z) + length <= half.z &&
                   Mathf.Abs(point.y) <= half.y + .6f;
        }
    }
}
