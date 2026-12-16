using UnityEngine;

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

        Instantiate(carPrefab, spawnPoint.position, spawnPoint.rotation);
    }
}