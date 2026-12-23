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
        private Vector3 eyePosition;
        private float backseatEyeOffset;
        private readonly Transform[] heads = new Transform[LobbySnapshot.Capacity];
        private readonly Quaternion[] headRest = new Quaternion[LobbySnapshot.Capacity];
        private readonly Vector2[] headAngles = new Vector2[LobbySnapshot.Capacity];
        private LobbySession session;
        private float nextLookUpdate;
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
            RegisterHead(RideRole.BlindDriver, blindCamera);
            RegisterHead(RideRole.DeafPassenger, deafCamera);
            RegisterHead(RideRole.MuteBackseat, muteCamera);

            // Keep the camera independent of the animated neck.
            selected.transform.SetParent(transform, true);
            var ownHead = heads[(int)role];
            if (role == RideRole.MuteBackseat && ownHead != null)
            {
                backseatEyeOffset = Vector3.Dot(selected.transform.position - ownHead.position, transform.forward);
                selected.nearClipPlane = .09f;
            }
            else if (ownHead != null)
            {
                ownHead.localScale *= .001f;
            }
            ActiveCamera = selected;
            eyePosition = selected.transform.localPosition;
            restRotation = selected.transform.localRotation;
            look = InputSystem.actions?.FindAction("Player/Look");
            look?.Enable();
            lookBack = new InputAction("LookAtBackseat", InputActionType.Button, "<Keyboard>/tab");
            lookBack.Enable();
            session = LobbySession.Instance;
            if (session != null) session.LookReceived += ReceiveLook;
        }

        private void RegisterHead(RideRole role, Camera camera)
        {
            if (camera == null) return;
            if (camera.TryGetComponent<DriverHeadLook>(out var oldLook)) oldLook.enabled = false;
            var head = camera.transform.parent;
            if (head == null || head == transform) return;
            heads[(int)role] = head;
            headRest[(int)role] = head.localRotation;
        }

        private void ReceiveLook(RideLookMessage message)
        {
            if (message.role != LocalRole)
                headAngles[(int)message.role] = message.angles;
        }

        private void LateUpdate()
        {
            if (ActiveCamera == null) return;
            float blend = 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime);
            if (lookEnabled) UpdateView(blend);

            if (session != null && session.RideRunning && Time.unscaledTime >= nextLookUpdate)
            {
                session.SendLook(headAngles[(int)LocalRole]);
                nextLookUpdate = Time.unscaledTime + .05f;
            }

            for (int i = 0; i < heads.Length; i++)
            {
                if (heads[i] == null) continue;
                Vector2 angles = headAngles[i];
                var turn = Quaternion.Euler(Mathf.Clamp(angles.y, -35f, 35f),
                    Mathf.Clamp(angles.x, -85f, 85f), 0f);
                heads[i].localRotation = Quaternion.Slerp(heads[i].localRotation, headRest[i] * turn, blend);
            }
        }

        private void UpdateView(float blend)
        {
            bool front = LocalRole == RideRole.DeafPassenger;
            bool checkingSignal = front && muteHead != null && lookBack.IsPressed();
            if (!checkingSignal)
            {
                Vector2 delta = look != null ? look.ReadValue<Vector2>() : Vector2.zero;
                float limit = LocalRole == RideRole.BlindDriver ? 80f : 180f;
                yaw = Mathf.Clamp(yaw + delta.x * .11f, -limit, limit);
                pitch = Mathf.Clamp(pitch - delta.y * .09f, -50f, 50f);
            }

            var view = ActiveCamera.transform;
            var position = transform.TransformPoint(eyePosition);
            if (front)
            {
                // Lean into the gap between the front seats to clear the headrest.
                float lean = checkingSignal ? 1f : Mathf.InverseLerp(90f, 155f, Mathf.Abs(yaw));
                position -= (transform.right * .33f + transform.forward * .31f) * lean;
            }
            view.position = Vector3.Lerp(view.position, position, blend);

            var target = Quaternion.Euler(0, yaw, 0) * restRotation * Quaternion.Euler(pitch, 0, 0);
            var angles = new Vector2(yaw, pitch);
            if (checkingSignal)
            {
                Vector3 chest = muteHead.position - transform.up * .1f;
                Vector3 direction = transform.InverseTransformDirection(chest - position);
                target = Quaternion.LookRotation(direction);
                angles = new Vector2(-85f, Mathf.DeltaAngle(0, target.eulerAngles.x));
            }
            view.localRotation = Quaternion.Slerp(view.localRotation, target, blend);
            if (LocalRole == RideRole.MuteBackseat)
            {
                // Orbit the full-size head and leave room for the rear window.
                Vector3 pivot = position - transform.forward * backseatEyeOffset;
                float rear = Mathf.Clamp01(-Vector3.Dot(view.forward, transform.forward));
                view.position = pivot + view.forward * Mathf.Lerp(backseatEyeOffset, .11f, rear);
            }
            headAngles[(int)LocalRole] = angles;
        }

        private void OnDestroy()
        {
            if (session != null) session.LookReceived -= ReceiveLook;
            lookBack?.Dispose();
        }
    }
}
