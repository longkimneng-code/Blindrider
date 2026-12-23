using System;
using System.Globalization;
using System.Linq;
using BlindRide.Menu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace BlindRide.Gameplay
{
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(Rigidbody), typeof(CarMovement), typeof(RidePlayerRig))]
    public sealed class MultiplayerRide : MonoBehaviour
    {
        [Serializable]
        public struct BodyPose
        {
            public Vector3 position;
            public Quaternion rotation;
        }

        [Serializable]
        public class WorldFrame
        {
            public int sequence;
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 velocity;
            public float steering, wheelRoll, throttle, elapsed, parking;
            public bool finished;
            public BodyPose[] props;
        }

        private LobbySession session;
        private RideRole role;
        private Rigidbody body;
        private CarMovement movement;
        private CarEngineSound engine;
        private CarCollisionSound impact;
        private RidePlayerRig rig;
        private RideVoice voice;
        private RideHud hud;
        private RideParkingTarget parkingTarget;
        private Rigidbody[] propBodies;
        private InputAction drive, escape, mapToggle;
        private InputAction[] gestureInputs;
        private WorldFrame latest;
        private float wheelRoll, wheelSteering;
        private float nextDrive, nextSnapshot, elapsed, parkingTime;
        private bool initialized, finished, finalShown, disconnectedShown, finalFramePublished;
        private int sequence;
        private float oldListenerVolume;
        private CursorLockMode oldCursorLock;
        private bool oldCursorVisible;

        // Match these exactly to CarCollisionSound thresholds for consistent audio
        private const float MIN_IMPACT_FORCE = 2f;
        private const float MAX_IMPACT_FORCE = 15f;
        private const float MAX_COLLISION_VOLUME = 0.2f;

        public RideRole LocalRole => role;
        public Rigidbody SharedVehicle => body;
        public bool IsAuthority => session != null && session.IsHost;
        public bool CanDrive => role == RideRole.BlindDriver;
        public RideGesture CurrentGesture { get; private set; }

        public void Initialize(LobbySession lobby)
        {
            if (initialized) return;
            session = lobby;
            role = LobbySession.SelectedRole;
            if (role == RideRole.Unselected) return;
            body = GetComponent<Rigidbody>();
            movement = GetComponent<CarMovement>();
            engine = GetComponent<CarEngineSound>();
            impact = GetComponent<CarCollisionSound>();
            rig = GetComponent<RidePlayerRig>();
            rig.Configure(role);
            if (!rig.IsConfigured) { Debug.LogError("Ride cameras are missing."); return; }
            oldListenerVolume = AudioListener.volume;
            oldCursorLock = Cursor.lockState;
            oldCursorVisible = Cursor.visible;
            AudioListener.volume = role == RideRole.DeafPassenger ? 0f : 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            propBodies = FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r.gameObject.scene == gameObject.scene && !r.transform.IsChildOf(transform) && r != body)
                .OrderBy(r => HierarchyKey(r.transform), StringComparer.Ordinal).ToArray();

            movement.SetNetworkInput(Vector2.zero);
            movement.enabled = session.IsHost;
            if (!session.IsHost)
            {
                MakeReplica(body);
                foreach (var prop in propBodies) MakeReplica(prop);
            }
            else if (impact != null) impact.ImpactOccurred.AddListener(HostImpact);

            parkingTarget = FindFirstObjectByType<RideParkingTarget>();
            drive = InputSystem.actions?.FindAction("Player/Move");
            drive?.Enable();
            escape = new InputAction("RideMenu", InputActionType.Button, "<Keyboard>/escape");
            escape.Enable();
            if (role == RideRole.MuteBackseat)
            {
                mapToggle = new InputAction("Route map", InputActionType.Button, "<Keyboard>/m");
                mapToggle.performed += _ => ToggleRouteMap();
                mapToggle.Enable();
                gestureInputs = new InputAction[7];
                for (int i = 0; i < gestureInputs.Length; i++)
                {
                    RideGesture gesture = (RideGesture)i;
                    gestureInputs[i] = new InputAction(gesture.ToString(), InputActionType.Button);
                    gestureInputs[i].AddBinding("<Keyboard>/" + i);
                    gestureInputs[i].AddBinding("<Keyboard>/numpad" + i);
                    gestureInputs[i].performed += _ => SendGesture(gesture);
                    gestureInputs[i].Enable();
                }
            }

            voice = gameObject.AddComponent<RideVoice>();
            voice.Configure(session, role);
            hud = gameObject.AddComponent<RideHud>();
            hud.Build(role, LeaveRide, transform, parkingTarget);
            session.WorldReceived += OnWorldReceived;
            session.GestureReceived += OnGestureReceived;
            session.VoiceReceived += voice.Receive;
            session.ImpactReceived += OnImpactReceived;
            initialized = true;
            session.MarkRideLoaded();
        }

        private static string HierarchyKey(Transform t)
        {
            string key = t.GetSiblingIndex().ToString("D5");
            while (t.parent != null)
            {
                t = t.parent;
                key = t.GetSiblingIndex().ToString("D5") + "/" + key;
            }
            return key;
        }

        private static void MakeReplica(Rigidbody rb)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.detectCollisions = false;
        }

        private void Update()
        {
            if (!initialized) return;
            bool disconnected = session.ConnectionLost || session.Snapshot.ConnectedCount < LobbySnapshot.Capacity;
            if (disconnected && !finished && !disconnectedShown)
            {
                disconnectedShown = true;
                hud.ShowResult("RIDE INTERRUPTED", "A player disconnected. Return to the menu and start a new three-player ride.");
            }

            if (!disconnectedShown && !finalShown && escape.WasPressedThisFrame())
            {
                if (hud.MapExpanded) hud.CloseMap();
                else hud.ToggleMenu(!hud.MenuOpen);
            }
            rig.SetLookEnabled(!hud.MenuOpen && !hud.MapExpanded && !disconnected && !finished);
            voice.CaptureAllowed = session.RideRunning && !disconnected && !finished;

            if (!disconnected && !finished && session.RideRunning && role == RideRole.BlindDriver &&
                Time.unscaledTime >= nextDrive)
            {
                nextDrive = Time.unscaledTime + .04f;
                Vector2 input = hud.MenuOpen || drive == null ? Vector2.zero : drive.ReadValue<Vector2>();
                session.SendDrive(input);
            }

            if (!session.IsHost && latest != null) ApplyReplicaFrame();

            float speed = session.IsHost ? body.linearVelocity.magnitude : latest != null ? latest.velocity.magnitude : 0;
            float pedal = session.IsHost ? movement.CurrentDriveInput.y : latest != null ? latest.throttle : 0;
            if (engine != null) engine.SetNetworkDrive(speed, pedal);
            hud.SetTime(elapsed);
            string status = finished ? "Parking complete" : disconnected ? "Connection lost" :
                !session.RideRunning ? "Loading players " + session.LoadedPlayers + " / 3" :
                parkingTime > 0 ? "Parking... hold still" :
                role == RideRole.BlindDriver ? "Listen to your navigator" :
                role == RideRole.DeafPassenger ? "Watch the backseat passenger" : "Guide the navigator with gestures";
            hud.SetStatus(status);
            hud.SetVoice(role == RideRole.DeafPassenger ? "HEARING OFF  /  " + voice.Status :
                voice.Status);

            if (finished && !finalShown && !disconnectedShown)
            {
                finalShown = true;
                hud.ShowResult("YOU MADE IT!", "Parking completed together in " + elapsed.ToString("F1",
                    CultureInfo.InvariantCulture) + " seconds.");
            }
        }

        private void SendGesture(RideGesture gesture)
        {
            if (initialized && role == RideRole.MuteBackseat && session.RideRunning &&
                !session.ConnectionLost && !hud.MenuOpen && !finished)
                session.SendGesture(gesture);
        }

        private void ToggleRouteMap()
        {
            if (initialized && role == RideRole.MuteBackseat && !session.ConnectionLost &&
                !disconnectedShown && !finished && !hud.MenuOpen)
                hud.ToggleMap();
        }

        private void FixedUpdate()
        {
            if (!initialized || !session.IsHost) return;
            bool driving = session.RideRunning && !finished && session.Snapshot.ConnectedCount == 3;
            movement.SetNetworkInput(driving ? session.ReadAuthoritativeDrive() : Vector2.zero);
            if (!driving) return;

            elapsed += Time.fixedDeltaTime;
            if (parkingTarget != null && parkingTarget.IsParked(transform, body.linearVelocity.magnitude))
                parkingTime += Time.fixedDeltaTime;
            else parkingTime = 0;

            if (parkingTime >= 1.5f)
            {
                finished = true;
                movement.SetNetworkInput(Vector2.zero);
                movement.enabled = false;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
            }
        }

        private void LateUpdate()
        {
            if (!initialized || !session.IsHost || !session.RideRunning || finalFramePublished ||
                Time.unscaledTime < nextSnapshot) return;
            nextSnapshot = Time.unscaledTime + .05f;
            var frame = new WorldFrame
            {
                sequence = ++sequence, position = body.position, rotation = body.rotation,
                velocity = body.linearVelocity, steering = movement.CurrentSteeringAngle,
                wheelRoll = movement.CurrentWheelRoll, throttle = movement.CurrentDriveInput.y,
                elapsed = elapsed, parking = parkingTime, finished = finished,
                props = new BodyPose[propBodies.Length]
            };
            for (int i = 0; i < propBodies.Length; i++)
                frame.props[i] = new BodyPose { position = propBodies[i].position, rotation = propBodies[i].rotation };
            session.PublishWorld(frame);
            if (finished) finalFramePublished = true;
        }

        private void OnWorldReceived(WorldFrame frame)
        {
            if (session.IsHost || frame == null || (latest != null && frame.sequence <= latest.sequence)) return;
            if (latest == null)
            {
                transform.SetPositionAndRotation(frame.position, frame.rotation);
                for (int i = 0; frame.props != null && i < frame.props.Length && i < propBodies.Length; i++)
                    propBodies[i].transform.SetPositionAndRotation(frame.props[i].position, frame.props[i].rotation);
            }
            latest = frame;
            elapsed = frame.elapsed;
            parkingTime = frame.parking;
            finished = frame.finished;
        }

        private void OnGestureReceived(RideGesture gesture)
        {
            if (role == RideRole.BlindDriver || gesture < RideGesture.Clear || gesture > RideGesture.Park) return;
            CurrentGesture = gesture;
            rig.muteGestures?.SetGesture(gesture);
            hud.SetGesture(gesture);
        }

        /// <summary>
        /// Handles collision events received over the network.
        /// Calculates safe volume to protect voice chat clarity (Section 6).
        /// </summary>
        private void OnImpactReceived(float force)
        {
            // Deaf Passenger and Mute Backseat hear remote impacts
            // Blind Driver does NOT need remote impacts (already hears local ones via physics)
            if (!session.IsHost && role != RideRole.BlindDriver && impact != null)
            {
                float normalizedImpact = Mathf.Clamp01((force - MIN_IMPACT_FORCE) / (MAX_IMPACT_FORCE - MIN_IMPACT_FORCE));
                float safeVolume = normalizedImpact * MAX_COLLISION_VOLUME;
                
                impact.PlayImpact(force, safeVolume);
            }
        }

        private void ApplyReplicaFrame()
        {
            float t = 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, latest.position, t),
                Quaternion.Slerp(transform.rotation, latest.rotation, t));
            wheelSteering = Mathf.Lerp(wheelSteering, latest.steering, t);
            wheelRoll = Mathf.LerpAngle(wheelRoll, latest.wheelRoll, t);
            movement.ApplyRemoteWheelPose(wheelSteering, wheelRoll);
            if (latest.props == null || latest.props.Length != propBodies.Length) return;
            for (int i = 0; i < propBodies.Length; i++)
            {
                Transform prop = propBodies[i].transform;
                prop.SetPositionAndRotation(Vector3.Lerp(prop.position, latest.props[i].position, t),
                    Quaternion.Slerp(prop.rotation, latest.props[i].rotation, t));
            }
        }

        private void HostImpact(float force)
        {
            if (session != null && session.IsHost) session.PublishImpact(force);
        }

        private void LeaveRide()
        {
            session?.Leave(false);
            SceneManager.LoadSceneAsync("BlindRideMenu");
        }

        private void OnDestroy()
        {
            if (!initialized) return;
            if (session != null)
            {
                session.WorldReceived -= OnWorldReceived;
                session.GestureReceived -= OnGestureReceived;
                session.VoiceReceived -= voice.Receive;
                session.ImpactReceived -= OnImpactReceived;
            }
    
    // ✅ CORRECTED: Use RemoveListener for UnityEvent<float>
           if (impact != null && impact.ImpactOccurred != null) 
            impact.ImpactOccurred.RemoveListener(HostImpact);
        
            escape?.Dispose();
            mapToggle?.Dispose();
            if (gestureInputs != null) 
                foreach (var action in gestureInputs) action.Dispose();
        
            AudioListener.volume = oldListenerVolume;
            Cursor.lockState = oldCursorLock;
            Cursor.visible = oldCursorVisible;
        }
    }
}
