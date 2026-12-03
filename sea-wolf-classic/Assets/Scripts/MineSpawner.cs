using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MineSpawner : MonoBehaviour
{
    [Header("État de la partie")]
    [SerializeField] private GameTimer gameManager;

    [Header("Prefabs & Apparition")]
    [SerializeField] private GameObject[] minePrefabs; // Un ou plusieurs modèles de mines
    [Tooltip("Points de spawn des mines, configurables directement dans la scène. Les points à la même hauteur " +
             "forment une seule rangée : un doublon dans la liste ne change pas la fréquence de sa rangée.")]
    [SerializeField] private Transform[] spawnPoints;
    [Tooltip("Point de sortie optionnel. Sa valeur X indique jusqu'où les mines doivent aller.")]
    [SerializeField] private Transform exitPoint;
    [Tooltip("Intervalle entre deux mines au début de la partie, en secondes")]
    [SerializeField] private float spawnIntervalMin = 2f;
    [SerializeField] private float spawnIntervalMax = 4.5f;

    [Header("Difficulté progressive")]
    [Tooltip("Multiplicateur de l'intervalle de spawn en fin de partie (0.5 = deux fois plus de mines à la fin)")]
    [SerializeField, Range(0.1f, 1f)] private float endIntervalMultiplier = 0.5f;

    [Header("Alternance des rangées")]
    [Tooltip("Probabilité de changer de rangée à chaque nouvelle mine")]
    [SerializeField, Range(0f, 1f)] private float laneSwitchChance = 0.75f;
    [Tooltip("Nombre maximum de mines d'affilée sur la même rangée")]
    [SerializeField, Min(1)] private int maxSameLaneInARow = 2;

    [Header("Taille")]
    [Tooltip("Multiplicateur de taille appliqué à chaque mine à son apparition")]
    [SerializeField, Min(0.1f)] private float mineScaleMultiplier = 1.2f;

    [Header("Positions")]
    [Tooltip("Caméra du jeu. Si elle est assignée, les mines apparaissent juste à l'extérieur du bord gauche de son " +
             "image et disparaissent après le bord droit : seule la hauteur des points de spawn est utilisée, " +
             "le point de sortie est ignoré.")]
    [SerializeField] private Camera gameCamera;

    [Tooltip("Écart entre la mine et le bord de l'image à son apparition et à sa disparition")]
    [SerializeField, Min(0f)] private float offscreenMargin = 0.5f;

    [Tooltip("Décalage max de la caméra du jeu quand le joueur tourne la tête (maxHorizontalOffset de son " +
             "PeriscopeViewCamera) : une mine n'est détruite qu'une fois hors de l'image, même caméra décalée")]
    [SerializeField, Min(0f)] private float cameraPanRange = 2.5f;

    [SerializeField] private float spawnX = 0f; // Position X d'apparition (à gauche)
    [SerializeField] private float lane1Y = -0.5f; // Première ligne d'eau
    [SerializeField] private float lane2Y = -2.0f; // Deuxième ligne d'eau

    private int lastLane = -1;
    private int sameLaneCount;

    private void Awake()
    {
        if (gameManager == null)
        {
            gameManager = FindAnyObjectByType<GameTimer>(FindObjectsInactive.Include);
        }
    }

    // OnEnable (et non Start) : le GameTimer désactive le spawner entre les parties, ce qui arrête la coroutine.
    // Start n'étant appelé qu'une fois, les mines ne réapparaissaient plus à partir de la deuxième partie.
    private void OnEnable()
    {
        lastLane = -1;
        sameLaneCount = 0;
        StartCoroutine(SpawnRoutine());
    }

    private IEnumerator SpawnRoutine()
    {
        while (true)
        {
            float progress = gameManager != null ? gameManager.GameProgress : 0f;
            float intervalScale = Mathf.Lerp(1f, endIntervalMultiplier, progress);
            float waitTime = Random.Range(spawnIntervalMin, spawnIntervalMax) * intervalScale;
            yield return new WaitForSeconds(waitTime);

            SpawnMine();
        }
    }

    private void SpawnMine()
    {
        if (gameManager == null) return;
        if (gameManager.CurrentState != GameTimer.GameState.InGame) return;
        if (minePrefabs == null || minePrefabs.Length == 0) return;

        // Choix aléatoire du prefab de mine
        int randomIndex = Random.Range(0, minePrefabs.Length);
        GameObject selectedPrefab = minePrefabs[randomIndex];

        List<Transform> lanes = GetLanes();
        Vector3 spawnPosition;
        if (lanes.Count > 0)
        {
            spawnPosition = lanes[PickLane(lanes.Count)].position;
        }
        else
        {
            float chosenY = PickLane(2) == 0 ? lane1Y : lane2Y;
            spawnPosition = new Vector3(spawnX, chosenY, transform.position.z);
        }

        GameObject mine = Instantiate(selectedPrefab, spawnPosition, Quaternion.identity);
        mine.transform.localScale *= mineScaleMultiplier;
        if (gameCamera != null) ScreenEdgeSpawn.PlaceOutside(mine, gameCamera, true, offscreenMargin);

        TargetMine mineScript = mine.GetComponentInChildren<TargetMine>();
        if (mineScript == null) return;
        if (gameCamera != null)
            mineScript.ConfigureExitPoint(ScreenEdgeSpawn.ExitX(mine, gameCamera, true, offscreenMargin, cameraPanRange));
        else if (exitPoint != null)
            mineScript.ConfigureExitPoint(exitPoint.position.x);
    }

    // Choisit une rangée en favorisant l'alternance et en limitant les répétitions sur la même rangée.
    private int PickLane(int laneCount)
    {
        int lane;
        if (laneCount <= 1)
        {
            lane = 0;
        }
        else if (lastLane < 0)
        {
            lane = Random.Range(0, laneCount);
        }
        else if (sameLaneCount >= maxSameLaneInARow || Random.value < laneSwitchChance)
        {
            // Une autre rangée que la précédente
            lane = Random.Range(0, laneCount - 1);
            if (lane >= lastLane) lane++;
        }
        else
        {
            lane = lastLane;
        }

        sameLaneCount = lane == lastLane ? sameLaneCount + 1 : 1;
        lastLane = lane;
        return lane;
    }

    // Un point par rangée (hauteur distincte), triés de haut en bas pour garder des indices stables.
    private List<Transform> GetLanes()
    {
        List<Transform> lanes = new List<Transform>();
        if (spawnPoints == null) return lanes;

        foreach (Transform point in spawnPoints)
        {
            if (point == null) continue;

            bool duplicate = false;
            foreach (Transform lane in lanes)
            {
                if (Mathf.Abs(lane.position.y - point.position.y) < 0.01f)
                {
                    duplicate = true;
                    break;
                }
            }

            if (!duplicate) lanes.Add(point);
        }

        lanes.Sort((a, b) => b.position.y.CompareTo(a.position.y));
        return lanes;
    }
}
