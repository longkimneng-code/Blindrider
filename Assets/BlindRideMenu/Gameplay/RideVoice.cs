using BlindRide.Menu;
using UnityEngine;

namespace BlindRide.Gameplay
{
    public class RideVoice : MonoBehaviour
    {
        public string Status { get; private set; } = "Connecting...";
        public bool CaptureAllowed { get; set; } = true;

        [Header("Voice")]
        public int sampleRate = 16000;
        public float sendInterval = 0.05f;
        public float silenceThreshold = 0.01f;

        private LobbySession session;
        private RideRole role;
        private AudioClip micClip;
        private string device;
        private float nextSend;
        private AudioSource playback;

        public void Configure(LobbySession lobby, RideRole playerRole)
        {
            session = lobby;
            role = playerRole;

            playback = gameObject.AddComponent<AudioSource>();
            playback.spatialBlend = 0f; // teammates must be clearly audible

            if (role != RideRole.MuteBackseat) StartMic(); // MUTE: mic never opens
            UpdateStatus();
        }

        private void StartMic()
        {
            if (Microphone.devices == null || Microphone.devices.Length == 0)
            {
                Status = "NO MICROPHONE";
                Debug.LogWarning("No microphone detected!");
                return;
            }
            device = Microphone.devices[0];
            micClip = Microphone.Start(device, true, 1, sampleRate);
            Debug.Log("Always-on mic started: " + device);
            UpdateStatus();
        }

        private void Update()
        {
            if (session == null) return;
            // ALWAYS-ON: no V key. Role + menu state gate capture.
            if (role == RideRole.MuteBackseat || micClip == null || !CaptureAllowed) return;
            if (Time.time < nextSend) return;
            nextSend = Time.time + sendInterval;

            int samples = (int)(sampleRate * sendInterval);
            float[] buffer = new float[samples];
            int pos = Microphone.GetPosition(device);
            int start = pos - samples; if (start < 0) start = 0;
            micClip.GetData(buffer, start);

            float avg = 0f;
            for (int i = 0; i < buffer.Length; i++) avg += Mathf.Abs(buffer[i]);
            avg /= buffer.Length;

            if (avg > silenceThreshold)
                session.SendVoice(FloatsToBytes(buffer)); // same proven path as gestures/impacts
        }

        // Subscribed by MultiplayerRide: session.VoiceReceived += voice.Receive
        public void Receive(byte[] data)
        {
            if (role == RideRole.DeafPassenger) return; // DEAF: drops all voice
            if (data == null || data.Length < 2 || playback == null) return;

            var clip = AudioClip.Create("RemoteVoice", data.Length / 2, 1, sampleRate, false);
            clip.SetData(BytesToFloats(data), 0);
            playback.PlayOneShot(clip);
        }

        private static byte[] FloatsToBytes(float[] f)
        {
            byte[] b = new byte[f.Length * 2];
            for (int i = 0; i < f.Length; i++)
            {
                short s = (short)(Mathf.Clamp(f[i], -1f, 1f) * short.MaxValue);
                b[i * 2] = (byte)(s & 0xFF);
                b[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
            }
            return b;
        }

        private static float[] BytesToFloats(byte[] b)
        {
            float[] f = new float[b.Length / 2];
            for (int i = 0; i < f.Length; i++)
            {
                short s = (short)(b[i * 2] | (b[i * 2 + 1] << 8));
                f[i] = s / (float)short.MaxValue;
            }
            return f;
        }

        private void UpdateStatus()
        {
            Status = role == RideRole.MuteBackseat ? "MIC OFF / LISTENING" :
                     role == RideRole.DeafPassenger ? "MIC ON / DEAF" : "MIC ON / LISTENING";
        }

        private void OnDestroy()
        {
            if (!string.IsNullOrEmpty(device) && Microphone.IsRecording(device))
                Microphone.End(device);
        }
    }
}