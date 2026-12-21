using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BlindRide.Menu
{
    public sealed class BlindRideMenu : MonoBehaviour
    {
        [Serializable]
        public class RoleCard
        {
            public Button choose;
            public TMP_Text chooseLabel;
            public TMP_Text assignment;
            public Image border;
            public Image statusBackground;
            public Color roleColor;
        }

        [Header("Screens")]
        public GameObject homeScreen;
        public GameObject aboutScreen;
        public GameObject selectionScreen;
        public Button startButton, aboutButton, aboutBackButton, aboutStartButton, lobbyBackButton;

        [Header("Lobby")]
        public Button hostButton, joinButton, leaveButton, readyButton;
        public GameObject connectionControls, connectionInfo;
        public TMP_InputField hostAddress;
        public TMP_Text connectionText, lobbyStatus, readyText, readyCounter;
        public TMP_Text[] playerSeats = new TMP_Text[3];
        public RoleCard[] roles = new RoleCard[3];

        [Header("Character stages")]
        public Animator[] dancers = new Animator[3];
        public Camera[] stageCameras = new Camera[3];

        private LobbySession session;
        private bool loading;
        private readonly Color inactive = new Color32(53, 65, 84, 255);
        private readonly Color selected = new Color32(255, 183, 45, 255);
        private readonly Color ready = new Color32(77, 202, 145, 255);

        private void Awake()
        {
            session = LobbySession.GetOrCreate();
            if (session.Snapshot.Started) session.Leave(false);
            session.Changed += Refresh;

            startButton.onClick.AddListener(ShowLobby);
            aboutButton.onClick.AddListener(ShowAbout);
            aboutBackButton.onClick.AddListener(ShowHome);
            aboutStartButton.onClick.AddListener(ShowLobby);
            lobbyBackButton.onClick.AddListener(LeaveToHome);
            hostButton.onClick.AddListener(session.Host);
            joinButton.onClick.AddListener(() => session.Join(hostAddress.text));
            leaveButton.onClick.AddListener(() => session.Leave());
            readyButton.onClick.AddListener(session.ToggleReady);
            for (int i = 0; i < roles.Length; i++)
            {
                RideRole role = (RideRole)i;
                roles[i].choose.onClick.AddListener(() => session.Choose(role));
            }
            ShowHome();
        }

        private void Start()
        {
            for (int i = 0; i < dancers.Length; i++)
            {
                Animator dancer = dancers[i];
                if (dancer == null) continue;
                dancer.applyRootMotion = false;
                dancer.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                dancer.SetBool("Dance 1", i != 1);
                dancer.SetBool("Dance 2", i == 1);
            }
        }

        public void ShowHome() => Show(homeScreen, false);
        public void ShowAbout() => Show(aboutScreen, true);
        public void ShowLobby()
        {
            Show(selectionScreen, true);
            Refresh();
        }

        private void Show(GameObject page, bool previews)
        {
            homeScreen.SetActive(page == homeScreen);
            aboutScreen.SetActive(page == aboutScreen);
            selectionScreen.SetActive(page == selectionScreen);
            foreach (Camera camera in stageCameras)
                if (camera != null) camera.enabled = previews;
        }

        private void LeaveToHome()
        {
            if (loading) return;
            session.Leave();
            ShowHome();
        }

        public void Refresh()
        {
            if (session == null || loading) return;
            LobbySnapshot state = session.Snapshot;
            int local = session.LocalSlot;
            bool connected = local >= 0 && state.Players[local].Connected;
            connectionControls.SetActive(!connected);
            connectionInfo.SetActive(connected);
            hostButton.interactable = !session.Connecting;
            joinButton.interactable = !session.Connecting;
            hostAddress.interactable = !session.Connecting;
            connectionText.text = session.IsHost
                ? "HOST   " + LobbySession.LocalAddresses() + ":" + LobbySession.Port
                : connected ? "CONNECTED TO HOST" : "";
            lobbyStatus.text = session.Status;
            readyCounter.text = state.ReadyCount + " / 3 READY";

            for (int i = 0; i < roles.Length; i++)
            {
                RoleCard card = roles[i];
                int owner = state.OwnerOf((RideRole)i);
                bool mine = connected && owner == local;
                bool isReady = owner >= 0 && state.Players[owner].Ready;
                card.choose.interactable = connected && !state.Started && (owner < 0 || mine);
                card.chooseLabel.text = mine ? "SELECTED" : owner >= 0 ? "TAKEN" : "CHOOSE";
                card.assignment.text = owner < 0 ? "AVAILABLE" :
                    "PLAYER " + (owner + 1) + (mine ? "  (YOU)" : "") + (isReady ? "  -  READY" : "");
                card.border.color = mine ? selected : isReady ? ready : inactive;
                card.statusBackground.color = mine ? new Color32(100, 75, 24, 255) :
                    isReady ? new Color32(27, 87, 65, 255) : inactive;
            }

            for (int i = 0; i < playerSeats.Length; i++)
            {
                LobbyPlayer p = state.Players[i];
                string role = p.Role == RideRole.Unselected ? "Choosing" : RoleName(p.Role);
                playerSeats[i].text = "P" + (i + 1) + (i == local ? " YOU" : "") + "  |  " +
                    (!p.Connected ? "Waiting to join" : p.Ready ? role + " / READY" : role);
                playerSeats[i].color = p.Ready ? ready : p.Connected ? Color.white : new Color32(145, 157, 175, 255);
            }

            bool hasRole = connected && state.Players[local].Role != RideRole.Unselected;
            readyButton.interactable = hasRole && !state.Started;
            readyText.text = hasRole && state.Players[local].Ready ? "UNREADY" : "READY";
            readyText.color = readyButton.interactable ? new Color32(23, 29, 43, 255) : new Color32(174, 187, 208, 255);
            if (state.Started && hasRole && selectionScreen.activeSelf)
                StartCoroutine(EnterGame());
        }

        public static string RoleName(RideRole role)
        {
            switch (role)
            {
                case RideRole.BlindDriver: return "Blind Driver";
                case RideRole.DeafPassenger: return "Deaf Passenger";
                case RideRole.MuteBackseat: return "Mute Backseat";
                default: return "Choosing";
            }
        }

        private IEnumerator EnterGame()
        {
            loading = true;
            lobbyBackButton.interactable = false;
            leaveButton.interactable = false;
            readyButton.interactable = false;
            foreach (var card in roles) card.choose.interactable = false;
            lobbyStatus.text = "All three players are ready. Loading the ride...";
            readyText.text = "STARTING";
            yield return new WaitForSecondsRealtime(.65f);
            SceneManager.LoadSceneAsync("GameScene");
        }

        private void OnDestroy()
        {
            if (session != null) session.Changed -= Refresh;
        }
    }
}
