using UnityEngine;
using System.Collections;

public class BirdSpawner : MonoBehaviour
{
    [Header("Prefabs d'oiseaux")]
    [Tooltip("Ajoute ici tes différents prefabs d'oiseaux ou de formations")]
    [SerializeField] private GameObject[] birdPrefabs;

    [Header("Intervalles d'apparition")]
    [SerializeField] private float minSpawnDelay = 8f;
    [SerializeField] private float maxSpawnDelay = 20f;

    [Header("Zone de vol")]
    [SerializeField] private float spawnX = 120f;
    [SerializeField] private float minY = 12f;
    [SerializeField] private float maxY = 26f;
    [SerializeField] private float minZ = 35f;
    [SerializeField] private float maxZ = 80f;

    [Header("Vitesse")]
    [SerializeField] private float minSpeed = 7f;
    [SerializeField] private float maxSpeed = 13f;

    private Coroutine spawnRoutine;

    void Start()
    {
        spawnRoutine = StartCoroutine(SpawnLoop());
    }

    void OnEnable()
    {
        GameManagerRemastered.OnGameReset += RestartSpawner;
    }

    void OnDisable()
    {
        GameManagerRemastered.OnGameReset -= RestartSpawner;
    }

    private void RestartSpawner()
    {
        if (spawnRoutine != null) StopCoroutine(spawnRoutine);
        spawnRoutine = StartCoroutine(SpawnLoop());
    }

    private IEnumerator SpawnLoop()
    {
        yield return new WaitForSeconds(Random.Range(2f, 6f));

        while (true)
        {
            if (GameManagerRemastered.Instance == null || GameManagerRemastered.Instance.isPlaying)
            {
                SpawnRandomFlock();
            }

            float waitTime = Random.Range(minSpawnDelay, maxSpawnDelay);
            yield return new WaitForSeconds(waitTime);
        }
    }

    private void SpawnRandomFlock()
    {
        if (birdPrefabs == null || birdPrefabs.Length == 0) return;

        int randomIndex = Random.Range(0, birdPrefabs.Length);
        GameObject selectedPrefab = birdPrefabs[randomIndex];
        if (selectedPrefab == null) return;

        bool fromLeft = Random.value > 0.5f;
        float startX = fromLeft ? -spawnX : spawnX;
        Vector3 moveDir = fromLeft ? Vector3.right : Vector3.left;

        float startY = Random.Range(minY, maxY);
        float startZ = Random.Range(minZ, maxZ);
        Vector3 spawnPos = new Vector3(startX, startY, startZ);

        GameObject flock = Instantiate(selectedPrefab, spawnPos, Quaternion.identity);

        float flightSpeed = Random.Range(minSpeed, maxSpeed);
        if (flock.TryGetComponent(out BirdFlock bf))
        {
            bf.Setup(moveDir, flightSpeed);
        }
    }
}