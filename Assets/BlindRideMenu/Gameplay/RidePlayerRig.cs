using BlindRide.Menu;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BlindRide.Gameplay
{
    public sealed class RidePlayerRig : MonoBehaviour
    {
        public Camera blindCamera;
        public Camera deafCamera;
        public Camera muteCamera;
        public Transform muteHead;
        public MuteGestureAnimator muteGestures;

        public Camera ActiveCamera { get; private set; }
        public RideRole LocalRole { get; private set; }
        private InputAction look;
        private InputAction lookBack;
        private Quaternion restRotation;
        private float yaw, pitch;
        private bool lookEnabled = true;

        public bool IsConfigured => ActiveCamera != null;
        public void SetLookEnabled(bool allowed) => lookEnabled = allowed;

        public void Configure(RideRole role)
        {
            LocalRole = role;
            var selected = role == RideRole.BlindDriver ? blindCamera :
                role == RideRole.DeafPassenger ? deafCamera : muteCamera;
            if (selected == null)
            {
                Debug.LogError("The selected role has no camera.");
                return;
            }

            foreach (var camera in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (camera.gameObject.scene != gameObject.scene) continue;
                camera.enabled = camera == selected;
                if (camera != selected && camera.CompareTag("MainCamera"))
                    camera.tag = "Untagged";
            }
            foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (listener.gameObject.scene == gameObject.scene)
                    listener.enabled = listener.gameObject == selected.gameObject;

            selected.gameObject.SetActive(true);
            selected.enabled = true;
            selected.tag = "MainCamera";
            if (role != RideRole.BlindDriver)
            {
                // Keep the first-person eye position while hiding the local player's head.
                // Each other player's copy of this character retains its visible head.
                Transform ownHead = selected.transform.parent;
                selected.transform.SetParent(transform, true);
                if (ownHead != null && ownHead != transform)
                    ownHead.localScale *= .001f;
            }
            var oldLook = blindCamera != null ? blindCamera.GetComponent<DriverHeadLook>() : null;
            if (oldLook != null) oldLook.enabled = false;

            ActiveCamera = selected;
            restRotation = selected.transform.localRotation;
            look = InputSystem.actions?.FindAction("Player/Look");
            look?.Enable();
            lookBack = new InputAction("LookAtBackseat", InputActionType.Button, "<Keyboard>/tab");
            lookBack.Enable();
        }

        private void LateUpdate()
        {
            if (ActiveCamera == null || !lookEnabled) return;
            Vector2 delta = look != null ? look.ReadValue<Vector2>() : Vector2.zero;
            float limit = LocalRole == RideRole.BlindDriver ? 80f : 170f;
            yaw = Mathf.Clamp(yaw + delta.x * .11f, -limit, limit);
            pitch = Mathf.Clamp(pitch - delta.y * .09f, -50f, 50f);

            if (LocalRole == RideRole.DeafPassenger && muteHead != null && lookBack.IsPressed())
            {
                Vector3 direction = muteHead.position - ActiveCamera.transform.position;
                if (direction.sqrMagnitude > .001f)
                {
                    Quaternion target = Quaternion.LookRotation(direction, transform.up);
                    ActiveCamera.transform.rotation = Quaternion.Slerp(ActiveCamera.transform.rotation,
                        target, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
                }
                return;
            }

            Quaternion desired = restRotation * Quaternion.Euler(pitch, yaw, 0);
            ActiveCamera.transform.localRotation = Quaternion.Slerp(ActiveCamera.transform.localRotation,
                desired, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
        }

        private void OnDestroy()
        {
            lookBack?.Dispose();
        }
    }
}
