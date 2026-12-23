using Mirror;
using UnityEngine;
using BlindRide.Gameplay;

namespace BlindRide.Menu
{
    public enum RideRole { Unselected = -1, BlindDriver = 0, DeafPassenger = 1, MuteBackseat = 2 }
    public enum RideGesture { Clear = 0, Left = 1, Straight = 2, Right = 3, Stop = 4, Reverse = 5, Park = 6 }

    public struct LobbyPlayer
    {
        public bool Connected;
        public RideRole Role;
        public bool Ready;
    }

    public sealed class LobbySnapshot
    {
        public const int Capacity = 3;
        public readonly LobbyPlayer[] Players = new LobbyPlayer[Capacity];
        public bool Started { get; private set; }

        public LobbySnapshot()
        {
            for (int i = 0; i < Capacity; i++)
                Players[i].Role = RideRole.Unselected;
        }

        public int ConnectedCount
        {
            get { int count = 0; foreach (var p in Players) if (p.Connected) count++; return count; }
        }

        public int ReadyCount
        {
            get { int count = 0; foreach (var p in Players) if (p.Connected && p.Ready) count++; return count; }
        }

        public int OwnerOf(RideRole role)
        {
            if (role == RideRole.Unselected) return -1;
            for (int i = 0; i < Capacity; i++)
                if (Players[i].Connected && Players[i].Role == role) return i;
            return -1;
        }

        public int AddPlayer()
        {
            if (Started) return -1;
            for (int i = 0; i < Capacity; i++)
            {
                if (Players[i].Connected) continue;
                Players[i] = new LobbyPlayer { Connected = true, Role = RideRole.Unselected };
                return i;
            }
            return -1;
        }

        public void RemovePlayer(int slot)
        {
            Players[slot] = new LobbyPlayer { Role = RideRole.Unselected };
            if (!Started)
                for (int i = 0; i < Capacity; i++) Players[i].Ready = false;
        }

        public bool ChooseRole(int slot, RideRole role, out string error)
        {
            error = null;
            if (Started || !Players[slot].Connected) { error = "The match has already started."; return false; }
            if ((int)role < 0 || (int)role >= Capacity) { error = "Choose one of the three roles."; return false; }
            int owner = OwnerOf(role);
            if (owner != -1 && owner != slot) { error = "That character is already taken. Choose another."; return false; }
            if (Players[slot].Role != role)
            {
                Players[slot].Role = role;
                Players[slot].Ready = false;
            }
            return true;
        }

        public bool SetReady(int slot, bool ready, out string error)
        {
            error = null;
            if (Started || !Players[slot].Connected) { error = "The match has already started."; return false; }
            if (Players[slot].Role == RideRole.Unselected) { error = "Select a character before readying up."; return false; }
            Players[slot].Ready = ready;
            Started = ConnectedCount == Capacity && ReadyCount == Capacity
                && OwnerOf(RideRole.BlindDriver) >= 0 && OwnerOf(RideRole.DeafPassenger) >= 0
                && OwnerOf(RideRole.MuteBackseat) >= 0;
            return true;
        }

        public static LobbySnapshot FromNetwork(LobbyPlayer[] players, bool started)
        {
            var result = new LobbySnapshot { Started = started };
            System.Array.Copy(players, result.Players, Capacity);
            return result;
        }
    }

    public struct LobbyStateMessage : NetworkMessage
    {
        public int slot;
        public LobbyPlayer[] players;
        public bool started;
        public int loaded;
        public bool running;
    }

    public struct LobbyErrorMessage : NetworkMessage { public string error; }
    public struct ChooseRoleMessage : NetworkMessage { public RideRole role; }
    public struct ReadyRoleMessage : NetworkMessage { public bool ready; }
    public struct RideLoadedMessage : NetworkMessage { }
    public struct RideDriveMessage : NetworkMessage { public Vector2 input; }
    public struct RideLookMessage : NetworkMessage { public RideRole role; public Vector2 angles; }
    public struct RideGestureMessage : NetworkMessage { public RideGesture gesture; }
    public struct RideVoiceMessage : NetworkMessage
    {
        public const int SampleRate = 16000;
        public const int SamplesPerPacket = SampleRate / 25;
        public const int PacketBytes = SamplesPerPacket * sizeof(short);

        public RideRole speaker;
        public byte[] samples;
    }
    public struct RideWorldMessage : NetworkMessage { public MultiplayerRide.WorldFrame frame; }
    public struct RideImpactMessage : NetworkMessage { public float force; }
}
