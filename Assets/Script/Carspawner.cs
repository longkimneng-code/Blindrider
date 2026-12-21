using UnityEngine;
using BlindRide.Menu;
using BlindRide.Gameplay;

public class CarSpawner : MonoBehaviour
{
    [SerializeField] private GameObject carPrefab;
    [SerializeField] private Transform spawnPoint;

    private void Start()
    {
        if (carPrefab == null || spawnPoint == null)
        {
            Debug.LogWarning("CarSpawner is missing Car Prefab or Spawn Point.");
            return;
        }

        GameObject car = Instantiate(carPrefab, spawnPoint.position, spawnPoint.rotation);
        LobbySession lobby = LobbySession.Instance;
        if (lobby != null && lobby.Snapshot.Started)
        {
            var ride = car.GetComponent<MultiplayerRide>();
            if (ride == null) ride = car.AddComponent<MultiplayerRide>();
            ride.Initialize(lobby);
            return;
        }
#if UNITY_EDITOR
        SoloPreview.Configure(car);
#endif
    }
}
