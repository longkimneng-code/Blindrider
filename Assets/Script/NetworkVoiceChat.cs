using Mirror;
using UnityEngine;

/// <summary>
/// Always-on (open mic) networked voice chat for BlindRide.
/// Must sit on a Mirror-spawned player object (with NetworkIdentity).
/// Role rules: set CanSpeak / CanHear from RideVoice.Configure.
/// </summary>
public class NetworkVoiceChat : NetworkBehaviour
{
    [Header("Audio Settings")]
    [Tooltip("Sample rate of transmitted voice. Lower = less bandwidth.")]
    public int sampleRate = 16000;

    [Tooltip("Seconds between voice packets. 0.05 = 20 packets/sec.")]
    public float sendInterval = 0.05f;

    [Tooltip("Minimum average volume required to transmit (silence gate). 0 = send constantly.")]
    public float silenceThreshold = 0.01f;

    private AudioClip micClip;
    private string selectedDevice;
    private float nextSendTime;

    // Role-based rules (Section 3)
    public bool CanSpeak { get; set; } = true;
    public bool CanHear { get; set; } = true;

    private void Start()
    {
        if (!isLocalPlayer) return;
        StartMicrophone();
    }

    private void StartMicrophone()
    {
        if (Microphone.devices == null || Microphone.devices.Length == 0)
        {
            Debug.LogWarning("No microphone detected! Voice chat disabled.");
            return;
        }

        selectedDevice = Microphone.devices[0];
        micClip = Microphone.Start(selectedDevice, true, 1, sampleRate);

        if (micClip != null)
            Debug.Log("Always-on mic started: " + selectedDevice);
        else
            Debug.LogError("Failed to start microphone: " + selectedDevice);
    }

    private void Update()
    {
        // ALWAYS-ON: no push-to-talk key. Only role rules + silence gate apply.
        if (!isLocalPlayer || !CanSpeak || micClip == null) return;
        if (Time.time < nextSendTime) return;

        nextSendTime = Time.time + sendInterval;

        int samples = (int)(sampleRate * sendInterval);
        if (samples <= 0) return;

        float[] buffer = new float[samples];
        int pos = Microphone.GetPosition(selectedDevice);
        int startPos = pos - samples;
        if (startPos < 0) startPos = 0;

        micClip.GetData(buffer, startPos);

        // Silence gate: don't flood the network with dead air
        float avg = 0f;
        for (int i = 0; i < buffer.Length; i++) avg += Mathf.Abs(buffer[i]);
        avg /= buffer.Length;

        if (avg > silenceThreshold)
            CmdTransmitVoice(buffer);
    }

    [Command(requiresAuthority = false)]
    private void CmdTransmitVoice(float[] audioData)
    {
        // Rebroadcast to every client except the speaker
        RpcReceiveVoice(audioData, netId);
    }

    // includeOwner = false -> the speaker never hears their own echo
    [ClientRpc(includeOwner = false)]
    private void RpcReceiveVoice(float[] audioData, uint senderNetId)
    {
        // Deaf Passenger drops ALL incoming voice here (Section 3)
        if (!isLocalPlayer || !CanHear) return;

        // FIX for CS0117: spawned registry lives on NetworkClient / NetworkServer,
        // NOT on NetworkIdentity
        NetworkIdentity sender = null;
        if (NetworkClient.active)
            NetworkClient.spawned.TryGetValue(senderNetId, out sender);
        if (sender == null && NetworkServer.active)
            NetworkServer.spawned.TryGetValue(senderNetId, out sender);
        if (sender == null) return;

        var src = sender.GetComponent<AudioSource>();
        if (src == null) src = sender.gameObject.AddComponent<AudioSource>();

        var clip = AudioClip.Create("RemoteVoice", audioData.Length, 1, sampleRate, false);
        clip.SetData(audioData, 0);

        src.clip = clip;
        src.spatialBlend = 1f;  // 3D positional voice inside the car
        src.minDistance = 2f;
        src.maxDistance = 15f;
        src.Play();

        Destroy(clip, clip.length);
    }

    private void OnDestroy()
    {
        if (isLocalPlayer && !string.IsNullOrEmpty(selectedDevice) && Microphone.IsRecording(selectedDevice))
            Microphone.End(selectedDevice);
    }
}