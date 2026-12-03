using System.Collections;
using UnityEngine;

public class MineSpawnerRemastered : MonoBehaviour
{
    [Header("Prefabs")]
    [SerializeField] private GameObject[] minePrefabs;

    [Header("Intervalles selon Phase")]
    [SerializeField] private Vector2 phase1Interval = new Vector2(5f, 8f);
    [SerializeField] private Vector2 phase2Interval = new Vector2(3f, 6f);
    [SerializeField] private Vector2 phase3Interval = new Vector2(2f, 5f);

    [Header("Zone de Spawn 3D")]
    [SerializeField] private float spawnDistanceZ = 35f;
    [SerializeField] private float minX = -18f;
    [SerializeField] private float maxX = 18f;
    [SerializeField] private float waterSurfaceY = -1f;

    private IEnumerator SpawnRoutine()
    {
        while (true)
        {
            int phase = 1;
            if (GameManagerRemastered.Instance != null)
            {
                phase = GameManagerRemastered.Instance.currentPhase;
                if (GameManagerRemastered.Instance.isPlaying)
                {
                    SpawnMine();
                }
            }

            Vector2 range = phase switch
            {
                2 => phase2Interval,
                3 => phase3Interval,
                _ => phase1Interval
            };

            float waitTime = Random.Range(range.x, range.y);
            yield return new WaitForSeconds(waitTime);
        }
    }

    private void SpawnMine()
    {
        if (minePrefabs == null || minePrefabs.Length == 0) return;

        int randomIndex = Random.Range(0, minePrefabs.Length);
        GameObject selectedPrefab = minePrefabs[randomIndex];

        float randomX = Random.Range(minX, maxX);
        Vector3 spawnPosition = new Vector3(randomX, waterSurfaceY, spawnDistanceZ);

        GameObject mine = Instantiate(selectedPrefab, spawnPosition, Quaternion.identity);

        if (!mine.CompareTag("ShipTarget") && !mine.CompareTag("Enemy"))
        {
            mine.tag = "Enemy";
        }
    }
    void OnEnable()
    {
        GameManagerRemastered.OnGameReset += HandleGameReset;
        RestartRoutine();
    }

    void OnDisable()
    {
        GameManagerRemastered.OnGameReset -= HandleGameReset;
        StopAllCoroutines();
    }

    // Le spawner est un objet de la scène : on le garde (le détruire supprimait les mines pour le reste de la session)
    // et on relance simplement le cycle d'apparition pour la nouvelle partie.
    private void HandleGameReset()
    {
        RestartRoutine();
    }

    private void RestartRoutine()
    {
        StopAllCoroutines();
        StartCoroutine(SpawnRoutine());
    }
}