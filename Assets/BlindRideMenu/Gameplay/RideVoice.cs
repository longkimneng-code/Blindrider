using System;
using BlindRide.Menu;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BlindRide.Gameplay
{
    public sealed class RideVoice : MonoBehaviour
    {
        private const int Rate = 16000;
        private const int PacketSamples = 640;
        private readonly float[] receiveBuffer = new float[Rate];
        private readonly object receiveGate = new object();
        private readonly byte[] pcm = new byte[PacketSamples * 2];
        private int receiveRead, receiveWrite, receiveCount;
        private LobbySession session;
        private RideRole role;
        private InputAction talk;
        private AudioClip microphoneClip, playbackClip;
        private AudioSource playback;
        private string microphone;
        private int readFrame, captureFrames;
        private float[] capture;
        public bool Talking { get; private set; }
        public string Status { get; private set; }
        public bool CaptureAllowed { get; set; } = true;

        public void Configure(LobbySession lobby, RideRole localRole)
        {
            session = lobby;
            role = localRole;
            Status = role == RideRole.MuteBackseat ? "Microphone disabled" : "Hold V to speak";
            if (role != RideRole.MuteBackseat)
            {
                talk = new InputAction("PushToTalk", InputActionType.Button, "<Keyboard>/v");
                talk.Enable();
            }
            if (role != RideRole.DeafPassenger)
            {
                playback = gameObject.AddComponent<AudioSource>();
                playback.spatialBlend = 0;
                playback.loop = true;
                playback.playOnAwake = false;
                playback.priority = 0;
                playbackClip = AudioClip.Create("Team Voice", Rate, 1, Rate, true, ReadPlayback);
                playback.clip = playbackClip;
                playback.Play();
            }
        }

        private void Update()
        {
            if (session == null || talk == null) return;
            bool allowed = session.RideRunning && CaptureAllowed && Application.isFocused;
            if (allowed && talk.WasPressedThisFrame()) BeginCapture();
            if (!allowed || !talk.IsPressed()) EndCapture();
            if (microphoneClip != null && Talking) TransmitSamples();
        }

        private void BeginCapture()
        {
            if (Talking || role == RideRole.MuteBackseat) return;
            string[] devices = Microphone.devices;
            if (devices.Length == 0)
            {
                Status = "No microphone found";
                return;
            }
            microphone = devices[0];
            try
            {
                microphoneClip = Microphone.Start(microphone, true, 2, Rate);
                if (microphoneClip == null)
                {
                    Status = "Microphone unavailable";
                    return;
                }
                readFrame = 0;
                captureFrames = Mathf.Max(1, Mathf.RoundToInt(microphoneClip.frequency * .04f));
                capture = new float[captureFrames * microphoneClip.channels];
                Talking = true;
                Status = "Speaking...";
            }
            catch (Exception)
            {
                Status = "Microphone unavailable";
                EndCapture();
            }
        }

        private void EndCapture()
        {
            if (microphoneClip == null) return;
            Microphone.End(microphone);
            Destroy(microphoneClip);
            microphoneClip = null;
            Talking = false;
            Status = "Hold V to speak";
        }

        private void TransmitSamples()
        {
            int position = Microphone.GetPosition(microphone);
            if (position < 0) return;
            int total = microphoneClip.samples;
            int available = (position - readFrame + total) % total;
            if (available > captureFrames * 8)
            {
                readFrame = (position - captureFrames * 2 + total) % total;
                available = captureFrames * 2;
            }
            int sent = 0;
            while (available >= captureFrames && sent++ < 4)
            {
                if (!microphoneClip.GetData(capture, readFrame)) break;
                int channels = microphoneClip.channels;
                for (int i = 0; i < PacketSamples; i++)
                {
                    int frame = Mathf.Min(captureFrames - 1, i * captureFrames / PacketSamples);
                    float sample = 0;
                    for (int channel = 0; channel < channels; channel++)
                        sample += capture[frame * channels + channel];
                    short quantized = (short)Mathf.RoundToInt(Mathf.Clamp(sample / channels, -1, 1) * 32767);
                    pcm[i * 2] = (byte)(quantized & 255);
                    pcm[i * 2 + 1] = (byte)((quantized >> 8) & 255);
                }
                session.SendVoice(pcm);
                readFrame = (readFrame + captureFrames) % total;
                available -= captureFrames;
            }
        }

        public void Receive(byte[] bytes)
        {
            if (role == RideRole.DeafPassenger || playbackClip == null) return;
            if (bytes == null || bytes.Length != PacketSamples * 2) return;
            lock (receiveGate)
            {
                for (int i = 0; i < bytes.Length; i += 2)
                {
                    if (receiveCount == receiveBuffer.Length)
                    {
                        receiveRead = (receiveRead + 1) % receiveBuffer.Length;
                        receiveCount--;
                    }
                    short sample = (short)(bytes[i] | bytes[i + 1] << 8);
                    receiveBuffer[receiveWrite] = sample / 32768f;
                    receiveWrite = (receiveWrite + 1) % receiveBuffer.Length;
                    receiveCount++;
                }
            }
        }

        // Unity invokes this on the audio thread, so it touches only the ring buffer.
        private void ReadPlayback(float[] data)
        {
            lock (receiveGate)
            {
                for (int i = 0; i < data.Length; i++)
                {
                    if (receiveCount == 0) { data[i] = 0; continue; }
                    data[i] = receiveBuffer[receiveRead];
                    receiveRead = (receiveRead + 1) % receiveBuffer.Length;
                    receiveCount--;
                }
            }
        }

        private void OnDestroy()
        {
            EndCapture();
            talk?.Dispose();
            if (playback != null) playback.Stop();
            if (playbackClip != null) Destroy(playbackClip);
        }
    }
}
