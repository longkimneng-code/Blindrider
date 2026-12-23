using BlindRide.Menu;
using UnityEngine;

namespace BlindRide.Gameplay
{
    public class RideVoice : MonoBehaviour
    {
        // These properties are required by MultiplayerRide.cs
        public string Status { get; private set; } = "Connecting...";
        public bool CaptureAllowed { get; set; } = true;

        private RideRole role;
        private NetworkVoiceChat voiceChat;

        // This is the method MultiplayerRide.cs calls when the ride starts
        public void Configure(LobbySession lobby, RideRole playerRole)
        {
            role = playerRole;

            // 1. Get or add our new NetworkVoiceChat component
            voiceChat = GetComponent<NetworkVoiceChat>();
            if (voiceChat == null)
                voiceChat = gameObject.AddComponent<NetworkVoiceChat>();

            // 2. Apply role-based voice restrictions (Section 3)
            switch (role)
            {
                case RideRole.BlindDriver:
                    voiceChat.CanSpeak = true;  // Can talk to navigator
                    voiceChat.CanHear = true;   // Must hear navigator
                    break;
                    
                case RideRole.DeafPassenger:
                    voiceChat.CanSpeak = true;  // Can give instructions
                    voiceChat.CanHear = false;  // DEAF: drops all incoming audio
                    break;
                    
                case RideRole.MuteBackseat:
                    voiceChat.CanSpeak = false; // MUTE: mic never transmits
                    voiceChat.CanHear = true;   // Can hear reactions
                    break;
            }
        }

        // Continuously syncs UI state and microphone toggle (e.g., muting when ESC menu is open)
        private void Update()
        {
            if (voiceChat == null) return;

            // If CaptureAllowed is false (e.g., pause menu is open), disable the voice component entirely
            voiceChat.enabled = CaptureAllowed;

            // Update the status text displayed on the HUD
            if (!CaptureAllowed)
                Status = "PAUSED";
            else if (role == RideRole.MuteBackseat)
                Status = "MIC OFF / LISTENING";
            else if (role == RideRole.DeafPassenger)
                Status = "MIC ON / DEAF";
            else
                Status = "MIC ON / LISTENING";
        }

        // MultiplayerRide.cs subscribes to this for legacy lobby events.
        // Actual audio playback is now handled entirely by NetworkVoiceChat via Mirror RPCs.
        public void Receive(byte[] data)
        {
            // Left intentionally empty - NetworkVoiceChat handles the actual audio playback
        }
    }
}