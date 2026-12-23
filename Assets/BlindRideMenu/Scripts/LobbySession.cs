using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using BlindRide.Gameplay;
using kcp2k;
using Mirror;
using UnityEngine;

namespace BlindRide.Menu
{
    public sealed class LobbySession : MonoBehaviour
    {
        public const int Port = 7777;
        private const string WelcomeStatus = "Host a lobby or join using your host's IP address.";
        public static LobbySession Instance { get; private set; }
        public static RideRole SelectedRole => Instance != null && Instance.LocalSlot >= 0
            ? Instance.Snapshot.Players[Instance.LocalSlot].Role : RideRole.Unselected;

        public LobbySnapshot Snapshot { get; private set; } = new LobbySnapshot();
        public int LocalSlot { get; private set; } = -1;
        public bool Connecting { get; private set; }
        public bool IsHost => NetworkServer.active && manager != null;
        public bool RideRunning { get; private set; }
        public bool ConnectionLost { get; private set; }
        public int LoadedPlayers { get; private set; }
        public string Status { get; private set; } = WelcomeStatus;
        public event Action Changed;
        public event Action<MultiplayerRide.WorldFrame> WorldReceived;
        public event Action<RideLookMessage> LookReceived;
        public event Action<RideGesture> GestureReceived;
        public event Action<RideVoiceMessage> VoiceReceived;
        public event Action<float> ImpactReceived;

        private RideNetworkManager manager;
        private double connectDeadline;
        private bool leaving;
        private bool previousRunInBackground;

        public static LobbySession GetOrCreate()
        {
            if (Instance != null) return Instance;
            var root = new GameObject("Blind Ride Mirror Network Manager");
            root.SetActive(false);
            var session = root.AddComponent<LobbySession>();
            var transport = root.AddComponent<KcpTransport>();
            transport.Port = Port;
            var networkManager = root.AddComponent<RideNetworkManager>();
            networkManager.transport = transport;
            networkManager.maxConnections = LobbySnapshot.Capacity;
            networkManager.autoCreatePlayer = false;
            networkManager.sendRate = 30;
            networkManager.Session = session;
            session.manager = networkManager;
            root.SetActive(true);
            return session;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            previousRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
        }

        public void Host()
        {
            Leave(false);
            BeginConnection("Starting host on UDP port " + Port + "...");
            try { manager.StartHost(); }
            catch (Exception ex) when (ex is SocketException || ex is InvalidOperationException || ex is ArgumentException)
            {
                FailConnection("Could not host on port " + Port + ". Another lobby may already be running.");
            }
        }

        public void Join(string address)
        {
            Leave(false);
            if (!IPAddress.TryParse(address.Trim(), out IPAddress ip) ||
                ip.AddressFamily != AddressFamily.InterNetwork)
            {
                ReceiveError("Enter the host's IPv4 address, e.g. 192.168.1.12.");
                return;
            }
            manager.networkAddress = ip.ToString();
            BeginConnection("Connecting to " + manager.networkAddress + "...");
            try { manager.StartClient(); }
            catch (Exception ex) when (ex is SocketException || ex is InvalidOperationException || ex is ArgumentException)
            {
                FailConnection("Could not connect to the host. Check the IP address.");
            }
        }

        private void BeginConnection(string status)
        {
            Connecting = true;
            connectDeadline = Time.realtimeSinceStartupAsDouble + 10;
            Status = status;
            Changed?.Invoke();
        }

        private void Update()
        {
            if (Connecting && Time.realtimeSinceStartupAsDouble >= connectDeadline)
                FailConnection("Connection timed out. Check the host IP, UDP port and network.");
        }

        private void FailConnection(string error)
        {
            Leave(false);
            ReceiveError(error);
        }

        public void Choose(RideRole role)
        {
            if (LocalSlot >= 0 && !Snapshot.Started && NetworkClient.isConnected)
                NetworkClient.Send(new ChooseRoleMessage { role = role });
        }

        public void ToggleReady()
        {
            if (LocalSlot >= 0 && !Snapshot.Started && NetworkClient.isConnected)
                NetworkClient.Send(new ReadyRoleMessage { ready = !Snapshot.Players[LocalSlot].Ready });
        }

        public void MarkRideLoaded()
        {
            if (Snapshot.Started && NetworkClient.isConnected)
                NetworkClient.Send(new RideLoadedMessage());
        }

        public void SendDrive(Vector2 input)
        {
            if (RideRunning && SelectedRole == RideRole.BlindDriver && NetworkClient.isConnected)
                NetworkClient.Send(new RideDriveMessage { input = input }, Channels.Unreliable);
        }

        public void SendLook(Vector2 angles)
        {
            if (RideRunning && NetworkClient.isConnected)
                NetworkClient.Send(new RideLookMessage { angles = angles }, Channels.Unreliable);
        }

        internal void ReceiveLook(RideLookMessage message) => LookReceived?.Invoke(message);

        public void SendGesture(RideGesture gesture)
        {
            if (RideRunning && SelectedRole == RideRole.MuteBackseat && NetworkClient.isConnected)
                NetworkClient.Send(new RideGestureMessage { gesture = gesture });
        }

        public void SendVoice(byte[] samples)
        {
            if (RideRunning && SelectedRole != RideRole.MuteBackseat &&
                SelectedRole != RideRole.Unselected && NetworkClient.isConnected)
                NetworkClient.Send(new RideVoiceMessage { samples = samples });
        }

        public Vector2 ReadAuthoritativeDrive() => IsHost ? manager.ReadDrive() : Vector2.zero;
        public void PublishWorld(MultiplayerRide.WorldFrame frame) => manager.PublishWorld(frame);
        public void PublishImpact(float impact) => manager.PublishImpact(impact);

        internal void ReceiveRoster(LobbyStateMessage message)
        {
            if (leaving || message.players == null || message.players.Length != LobbySnapshot.Capacity ||
                message.slot < 0 || message.slot >= LobbySnapshot.Capacity) return;
            Snapshot = LobbySnapshot.FromNetwork(message.players, message.started);
            LocalSlot = message.slot;
            LoadedPlayers = message.loaded;
            RideRunning = message.running;
            Connecting = false;
            Status = Snapshot.Started ? "All three players are ready. Starting the ride!" :
                "Choose an available character and click Ready.";
            Changed?.Invoke();
        }

        internal void ReceiveError(string error)
        {
            if (leaving) return;
            Status = error;
            Changed?.Invoke();
        }

        internal void TransportFailed(string reason)
        {
            if (Connecting) ReceiveError("Connection failed. " + reason);
        }

        internal void Disconnected()
        {
            if (leaving) return;
            if (Snapshot.Started)
            {
                RideRunning = false;
                ConnectionLost = true;
                Status = "The host disconnected. Return to the menu.";
            }
            else
            {
                bool joining = Connecting;
                string prior = Status;
                ResetLobby();
                Status = joining && prior.StartsWith("Connection failed") ? prior :
                    "The host disconnected or lobby is full. Host or join a new lobby.";
            }
            Changed?.Invoke();
        }

        internal void ReceiveWorld(MultiplayerRide.WorldFrame frame) => WorldReceived?.Invoke(frame);
        internal void ReceiveGesture(RideGesture gesture) => GestureReceived?.Invoke(gesture);
        internal void ReceiveVoice(RideVoiceMessage message) => VoiceReceived?.Invoke(message);
        internal void ReceiveImpact(float force) => ImpactReceived?.Invoke(force);

        public void Leave(bool notify = true)
        {
            leaving = true;
            if (manager != null)
            {
                if (NetworkServer.active) manager.StopHost();
                else if (NetworkClient.active) manager.StopClient();
            }
            ResetLobby();
            leaving = false;
            if (notify) Changed?.Invoke();
        }

        private void ResetLobby()
        {
            Snapshot = new LobbySnapshot();
            LocalSlot = -1;
            Connecting = false;
            RideRunning = false;
            ConnectionLost = false;
            LoadedPlayers = 0;
            Status = WelcomeStatus;
        }

        public static string LocalAddresses()
        {
            try
            {
                string[] addresses = Dns.GetHostAddresses(Dns.GetHostName())
                    .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
                    .Select(a => a.ToString()).Distinct().ToArray();
                return addresses.Length == 0 ? "127.0.0.1" : string.Join(" / ", addresses.Take(2));
            }
            catch (SocketException) { return "127.0.0.1"; }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Application.runInBackground = previousRunInBackground;
                Instance = null;
            }
        }
    }
}
