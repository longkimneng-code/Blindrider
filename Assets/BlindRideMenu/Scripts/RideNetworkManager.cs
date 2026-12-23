using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace BlindRide.Menu
{
    // A Mirror connection represents one seat. The server owns membership,
    // driving input and the shared physics simulation for the whole car.
    public sealed class RideNetworkManager : NetworkManager
    {
        internal LobbySession Session { get; set; }
        private LobbySnapshot roster = new LobbySnapshot();
        private readonly Dictionary<NetworkConnectionToClient, int> seats = new();
        private readonly HashSet<int> loaded = new();
        private Vector2 driveInput;
        private double lastDrive = double.NegativeInfinity;

        private bool Running => roster.Started && seats.Count == LobbySnapshot.Capacity &&
                                loaded.Count == LobbySnapshot.Capacity;

        public override void OnStartServer()
        {
            roster = new LobbySnapshot();
            seats.Clear();
            loaded.Clear();
            driveInput = Vector2.zero;
            lastDrive = double.NegativeInfinity;
            NetworkServer.RegisterHandler<ChooseRoleMessage>(ChooseRole);
            NetworkServer.RegisterHandler<ReadyRoleMessage>(ReadyRole);
            NetworkServer.RegisterHandler<RideLoadedMessage>(MarkLoaded);
            NetworkServer.RegisterHandler<RideDriveMessage>(Drive);
            NetworkServer.RegisterHandler<RideLookMessage>(Look);
            NetworkServer.RegisterHandler<RideGestureMessage>(Gesture);
            NetworkServer.RegisterHandler<RideVoiceMessage>(Voice);
        }

        public override void OnStartClient()
        {
            NetworkClient.RegisterHandler<LobbyStateMessage>(Session.ReceiveRoster);
            NetworkClient.RegisterHandler<LobbyErrorMessage>(m => Session.ReceiveError(m.error));
            NetworkClient.RegisterHandler<RideWorldMessage>(m => Session.ReceiveWorld(m.frame));
            NetworkClient.RegisterHandler<RideLookMessage>(Session.ReceiveLook);
            NetworkClient.RegisterHandler<RideGestureMessage>(m => Session.ReceiveGesture(m.gesture));
            NetworkClient.RegisterHandler<RideVoiceMessage>(Session.ReceiveVoice);
            NetworkClient.RegisterHandler<RideImpactMessage>(m => Session.ReceiveImpact(m.force));
        }

        public override void OnServerConnect(NetworkConnectionToClient connection)
        {
            int slot = roster.AddPlayer();
            if (slot < 0)
            {
                connection.Disconnect();
                return;
            }
            seats.Add(connection, slot);
            BroadcastRoster();
        }

        public override void OnServerDisconnect(NetworkConnectionToClient connection)
        {
            if (seats.Remove(connection, out int slot))
            {
                roster.RemovePlayer(slot);
                loaded.Remove(slot);
                driveInput = Vector2.zero;
                lastDrive = double.NegativeInfinity;
                BroadcastRoster();
            }
            base.OnServerDisconnect(connection);
        }

        public override void OnServerAddPlayer(NetworkConnectionToClient connection) { }
        public override void OnClientDisconnect() => Session?.Disconnected();
        public override void OnClientError(TransportError error, string reason) => Session?.TransportFailed(reason);

        private void BroadcastRoster()
        {
            foreach (var seat in seats)
                seat.Key.Send(new LobbyStateMessage
                {
                    slot = seat.Value,
                    players = roster.Players,
                    started = roster.Started,
                    loaded = loaded.Count,
                    running = Running
                });
        }

        private void ChooseRole(NetworkConnectionToClient connection, ChooseRoleMessage message)
        {
            if (!seats.TryGetValue(connection, out int slot)) return;
            if (roster.ChooseRole(slot, message.role, out string error)) BroadcastRoster();
            else connection.Send(new LobbyErrorMessage { error = error });
        }

        private void ReadyRole(NetworkConnectionToClient connection, ReadyRoleMessage message)
        {
            if (!seats.TryGetValue(connection, out int slot)) return;
            if (roster.SetReady(slot, message.ready, out string error)) BroadcastRoster();
            else connection.Send(new LobbyErrorMessage { error = error });
        }

        private void MarkLoaded(NetworkConnectionToClient connection, RideLoadedMessage message)
        {
            if (roster.Started && seats.TryGetValue(connection, out int slot) && loaded.Add(slot))
                BroadcastRoster();
        }

        private bool TryRole(NetworkConnectionToClient connection, out RideRole role)
        {
            role = RideRole.Unselected;
            if (!Running || !seats.TryGetValue(connection, out int slot)) return false;
            role = roster.Players[slot].Role;
            return role != RideRole.Unselected;
        }

        private void Drive(NetworkConnectionToClient connection, RideDriveMessage message)
        {
            if (!TryRole(connection, out RideRole role) || role != RideRole.BlindDriver) return;
            Vector2 input = message.input;
            if (!float.IsFinite(input.x) || !float.IsFinite(input.y)) return;
            driveInput = new Vector2(Mathf.Clamp(input.x, -1, 1), Mathf.Clamp(input.y, -1, 1));
            lastDrive = Time.realtimeSinceStartupAsDouble;
        }

        private void Look(NetworkConnectionToClient connection, RideLookMessage message)
        {
            if (!TryRole(connection, out message.role)) return;
            if (!float.IsFinite(message.angles.x) || !float.IsFinite(message.angles.y)) return;

            foreach (var seat in seats)
                if (seat.Key != connection)
                    seat.Key.Send(message, Channels.Unreliable);
        }

        private void Gesture(NetworkConnectionToClient connection, RideGestureMessage message)
        {
            if (!TryRole(connection, out RideRole role) || role != RideRole.MuteBackseat ||
                message.gesture < RideGesture.Clear || message.gesture > RideGesture.Park) return;
            foreach (var seat in seats)
                if (roster.Players[seat.Value].Role != RideRole.BlindDriver)
                    seat.Key.Send(message);
        }

        private void Voice(NetworkConnectionToClient connection, RideVoiceMessage message)
        {
            if (!TryRole(connection, out RideRole role) || role == RideRole.MuteBackseat ||
                message.samples == null || message.samples.Length != RideVoiceMessage.PacketBytes) return;
            message.speaker = role;
            foreach (var seat in seats)
                if (seat.Key != connection && roster.Players[seat.Value].Role != RideRole.DeafPassenger)
                    seat.Key.Send(message);
        }

        internal Vector2 ReadDrive() => Running && Time.realtimeSinceStartupAsDouble - lastDrive < .65
            ? driveInput : Vector2.zero;

        internal void PublishWorld(Gameplay.MultiplayerRide.WorldFrame frame)
        {
            if (!NetworkServer.active || !Running) return;
            // KCP's unreliable channel drops stale state rather than delaying newer snapshots.
            // The final result is repeated in the subsequent updates too.
            foreach (var seat in seats)
                if (seat.Key != NetworkServer.localConnection)
                    seat.Key.Send(new RideWorldMessage { frame = frame }, Channels.Unreliable);
        }

        internal void PublishImpact(float force)
        {
            if (!NetworkServer.active || !Running) return;
            foreach (var seat in seats)
                if (seat.Key != NetworkServer.localConnection &&
                    roster.Players[seat.Value].Role != RideRole.DeafPassenger)
                    seat.Key.Send(new RideImpactMessage { force = force });
        }
    }
}
