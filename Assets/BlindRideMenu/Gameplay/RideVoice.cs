using BlindRide.Menu;
using UnityEngine;
using static BlindRide.Menu.RideVoiceMessage;

namespace BlindRide.Gameplay
{
    public sealed class RideVoice : MonoBehaviour
    {
        public string Status { get; private set; } = "MIC OFF";
        public bool CaptureAllowed { get; set; }

        private readonly byte[] packet = new byte[PacketBytes];
        private readonly Speaker[] speakers = new Speaker[2];
        private LobbySession session;
        private RideRole role;
        private AudioClip mic;
        private string device;
        private float[] input;
        private int cursor;
        private float retryAt;

        public void Configure(LobbySession lobby, RideRole playerRole)
        {
            session = lobby;
            role = playerRole;
            if (role == RideRole.MuteBackseat) Status = "MIC OFF / LISTENING";
        }

        private void Update()
        {
            if (role != RideRole.BlindDriver && role != RideRole.DeafPassenger) return;
            if (!CaptureAllowed || session == null || !session.RideRunning)
            {
                if (mic != null) StopMic();
                Status = "MIC OFF";
                return;
            }

            if (mic == null)
            {
                if (Time.unscaledTime < retryAt) return;
                retryAt = Time.unscaledTime + 3f;
                Status = "NO MICROPHONE";
                var devices = Microphone.devices;
                if (devices.Length == 0) return;
                device = devices[0];
                Status = "MIC UNAVAILABLE";
                mic = Microphone.Start(device, true, 1, SampleRate);
                if (mic == null) return;
                input = new float[SamplesPerPacket * mic.channels];
                cursor = 0;
                Status = "MIC STARTING";
                return;
            }

            int position = Microphone.GetPosition(device);
            if (position < 0 || !Microphone.IsRecording(device))
            {
                StopMic();
                Status = "MIC UNAVAILABLE";
                return;
            }

            // Read every complete 40 ms chunk, even when the frame rate varies.
            int channels = mic.channels;
            int available = (position - cursor + mic.samples) % mic.samples;
            while (available >= SamplesPerPacket)
            {
                if (!mic.GetData(input, cursor)) break;
                cursor = (cursor + SamplesPerPacket) % mic.samples;
                available -= SamplesPerPacket;
                for (int i = 0; i < SamplesPerPacket; i++)
                {
                    float sum = 0;
                    for (int c = 0; c < channels; c++)
                        sum += input[i * channels + c];
                    short value = (short)(Mathf.Clamp(sum / channels, -1f, 1f) * short.MaxValue);
                    packet[2 * i] = (byte)value;
                    packet[2 * i + 1] = (byte)(value >> 8);
                }
                session.SendVoice(packet);
                Status = "MIC ON";
            }
        }

        public void Receive(RideVoiceMessage message)
        {
            if (role == RideRole.DeafPassenger || message.speaker == role ||
                message.samples == null || message.samples.Length != PacketBytes) return;
            int index = (int)message.speaker;
            if (index < 0 || index >= speakers.Length) return;
            speakers[index] ??= new Speaker(gameObject);
            speakers[index].Play(message.samples);
        }

        // Each speaker has a separate playback clock so two people can talk at once.
        private sealed class Speaker
        {
            private const double Duration = (double)SamplesPerPacket / SampleRate;
            private readonly AudioSource[] sources = new AudioSource[8];
            private readonly float[] samples = new float[SamplesPerPacket];
            private double next;
            private int slot;

            public Speaker(GameObject owner)
            {
                for (int i = 0; i < sources.Length; i++)
                {
                    var source = owner.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.clip = AudioClip.Create("Voice", SamplesPerPacket, 1, SampleRate, false);
                    sources[i] = source;
                }
            }

            public void Play(byte[] bytes)
            {
                double now = AudioSettings.dspTime;
                if (next <= now) next = now + 2 * Duration;
                if (next + Duration > now + sources.Length * Duration) return;

                for (int i = 0; i < samples.Length; i++)
                    samples[i] = (short)(bytes[2 * i] | bytes[2 * i + 1] << 8) / 32768f;

                var source = sources[slot];
                source.clip.SetData(samples, 0);
                source.PlayScheduled(next);
                next += Duration;
                slot = (slot + 1) % sources.Length;
            }

            public void Dispose()
            {
                foreach (var source in sources)
                    if (source != null) Destroy(source.clip);
            }
        }

        private void StopMic()
        {
            if (mic == null) return;
            Microphone.End(device);
            Destroy(mic);
            mic = null;
        }

        private void OnDisable()
        {
            StopMic();
            Status = "MIC OFF";
        }

        private void OnDestroy()
        {
            foreach (var speaker in speakers) speaker?.Dispose();
        }
    }
}
