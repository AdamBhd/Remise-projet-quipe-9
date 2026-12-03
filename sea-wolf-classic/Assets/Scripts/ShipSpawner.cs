using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ShipSpawner : MonoBehaviour
{
    [Header("État de la partie")]
    [Tooltip("Sert à accélérer la cadence d'apparition au fil de la partie. Trouvé automatiquement s'il est vide.")]
    [SerializeField] private GameTimer gameManager;

    [SerializeField] private GameObject[] shipPrefabs;
    [Tooltip("Points de spawn de secours. Utilisés seulement si les listes gauche/droite sont vides.")]
    [SerializeField] private Transform[] spawnPoints;
    [Tooltip("Points où les bateaux apparaissent à gauche, quel que soit le repère X de la scène.")]
    [SerializeField] private Transform[] leftSpawnPoints;
    [Tooltip("Points où les bateaux apparaissent à droite, quel que soit le repère X de la scène.")]
    [SerializeField] private Transform[] rightSpawnPoints;
    [Header("Sorties")]
    [Tooltip("Point de sortie à gauche. Les bateaux venant de la droite sont détruits après l'avoir dépassé.")]
    [SerializeField] private Transform leftExitPoint;
    [Tooltip("Point de sortie à droite. Les bateaux venant de la gauche sont détruits après l'avoir dépassé.")]
    [SerializeField] private Transform rightExitPoint;

    [Tooltip("Intervalle entre deux bateaux au début de la partie, en secondes")]
    [SerializeField] private float spawnIntervalMin = 1.5f;
    [SerializeField] private float spawnIntervalMax = 3.5f;

    [Header("Réglages généraux des bateaux")]
    [Tooltip("Multiplie la vitesse de base de tous les bateaux (évite de modifier chaque prefab)")]
    [SerializeField, Min(0f)] private float shipSpeedMultiplier = 1.15f;
    [Tooltip("Multiplicateur de taille appliqué à chaque bateau à son apparition")]
    [SerializeField, Min(0.1f)] private float shipScaleMultiplier = 1.1f;

    [Header("Difficulté progressive")]
    [Tooltip("Multiplicateur de l'intervalle de spawn en fin de partie (0.5 = deux fois plus de bateaux à la fin)")]
    [SerializeField, Range(0.1f, 1f)] private float endIntervalMultiplier = 0.5f;
    [Tooltip("Délai avant de réessayer quand aucune voie n'est libre, en secondes")]
    [SerializeField, Min(0.05f)] private float blockedRetryDelay = 0.3f;

    [Header("Anti-croisement")]
    [Tooltip("Écart minimum entre deux bateaux d'une même voie, en fraction de la largeur de l'image. " +
             "Un bateau plus rapide n'apparaît derrière un autre que s'il ne peut pas s'en approcher plus que ça " +
             "avant que l'autre ait quitté l'écran. Deux bateaux en sens opposés ne partagent jamais une voie.")]
    [SerializeField, Range(0.05f, 1f)] private float minFollowGapScreenFraction = 0.35f;

    [Header("Positions d'apparition")]
    [Tooltip("Caméra du jeu. Si elle est assignée, les bateaux apparaissent juste à l'extérieur du bord de son image " +
             "et disparaissent après le bord opposé : seule la hauteur des points de spawn est utilisée, " +
             "les points de sortie sont ignorés.")]
    [SerializeField] private Camera gameCamera;

    [Tooltip("Écart entre le bateau et le bord de l'image à son apparition et à sa disparition")]
    [SerializeField, Min(0f)] private float offscreenMargin = 0.5f;

    [Tooltip("Décalage max de la caméra du jeu quand le joueur tourne la tête (maxHorizontalOffset de son " +
             "PeriscopeViewCamera) : un bateau n'est détruit qu'une fois hors de l'image, même caméra décalée")]
    [SerializeField, Min(0f)] private float cameraPanRange = 2.5f;

    [SerializeField] private float spawnXOffset = 11f;
    [SerializeField] private float minY = 1f;
    [SerializeField] private float maxY = 2f;

    // Suivi des bateaux présents sur chaque voie.
    private class LaneState
    {
        public List<TargetShip> ships = new List<TargetShip>();
    }

    private struct SpawnCandidate
    {
        public Vector3 position;
        public bool onLeft;
    }

    private Dictionary<float, LaneState> lanes = new Dictionary<float, LaneState>();

    private void Awake()
    {
        if (gameManager == null)
        {
            gameManager = FindAnyObjectByType<GameTimer>(FindObjectsInactive.Include);
        }

        foreach (Transform point in GetAllSpawnPoints())
        {
            if (point != null && !lanes.ContainsKey(point.position.y))
                lanes[point.position.y] = new LaneState();
        }

        if (!lanes.ContainsKey(minY)) lanes[minY] = new LaneState();
        if (!lanes.ContainsKey(maxY)) lanes[maxY] = new LaneState();
    }

    private void OnEnable()
    {
        if (shipPrefabs == null || shipPrefabs.Length == 0)
        {
            Debug.LogError("ShipSpawner : aucun prefab de bateau n'est assigné.", this);
            return;
        }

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

            // Si toutes les voies sont occupées, on réessaie vite au lieu de sauter tout un intervalle
            while (!TrySpawnShip())
            {
                yield return new WaitForSeconds(blockedRetryDelay);
            }
        }
    }

    private bool TrySpawnShip()
    {
        if (shipPrefabs == null || shipPrefabs.Length == 0) return true;

        int randomIndex = Random.Range(0, shipPrefabs.Length);
        TargetShip prefabShip = shipPrefabs[randomIndex].GetComponentInChildren<TargetShip>();
        float newSpeed = (prefabShip != null ? prefabShip.BaseSpeed : 0f) * shipSpeedMultiplier;

        // Essaie les points dans un ordre aléatoire et prend le premier où le bateau ne croisera personne
        List<SpawnCandidate> candidates = GetCandidates();
        Shuffle(candidates);
        foreach (SpawnCandidate candidate in candidates)
        {
            LaneState lane = GetLane(candidate.position.y);
            if (!CanSpawnInLane(lane, candidate, newSpeed)) continue;

            SpawnShip(randomIndex, candidate, lane);
            return true;
        }

        return false;
    }

    private bool CanSpawnInLane(LaneState lane, SpawnCandidate candidate, float newSpeed)
    {
        lane.ships.RemoveAll(ship => ship == null);

        int spawnDirection = candidate.onLeft ? 1 : -1;
        float spawnX = ApproxSpawnX(candidate);
        float minGap = MinFollowGap();

        foreach (TargetShip ship in lane.ships)
        {
            // Un bateau en sens opposé doit avoir quitté la voie avant tout nouveau spawn.
            if (ship.MoveDirection != spawnDirection) return false;
            // Même sens : assez d'écart, et le nouveau ne doit pas rattraper celui de devant avant sa sortie.
            if (!ship.CanBeFollowedBy(spawnX, newSpeed, minGap)) return false;
        }

        return true;
    }

    private void SpawnShip(int prefabIndex, SpawnCandidate candidate, LaneState lane)
    {
        GameObject spawnedShip = Instantiate(shipPrefabs[prefabIndex], candidate.position, Quaternion.identity);
        spawnedShip.transform.localScale *= shipScaleMultiplier;

        if (gameCamera != null) ScreenEdgeSpawn.PlaceOutside(spawnedShip, gameCamera, candidate.onLeft, offscreenMargin);

        TargetShip shipScript = spawnedShip.GetComponentInChildren<TargetShip>();
        if (shipScript == null) return;

        Transform exitPoint = candidate.onLeft ? rightExitPoint : leftExitPoint;
        if (gameCamera != null)
            shipScript.ConfigureExitPoint(ScreenEdgeSpawn.ExitX(spawnedShip, gameCamera, candidate.onLeft, offscreenMargin, cameraPanRange));
        else if (exitPoint != null)
            shipScript.ConfigureExitPoint(exitPoint.position.x);
        shipScript.Initialize(candidate.onLeft, candidate.position.y, OnShipDestroyed, shipSpeedMultiplier, shipScaleMultiplier);
        lane.ships.Add(shipScript);
    }

    // Abscisse d'apparition (bord de l'image, sans la demi-largeur du bateau : estimation prudente de l'écart)
    private float ApproxSpawnX(SpawnCandidate candidate)
    {
        if (gameCamera == null) return candidate.position.x;

        float edge = ScreenEdgeSpawn.HalfWidth(gameCamera) + offscreenMargin;
        return gameCamera.transform.position.x + (candidate.onLeft ? -edge : edge);
    }

    private float MinFollowGap()
    {
        float screenWidth = gameCamera != null ? ScreenEdgeSpawn.HalfWidth(gameCamera) * 2f : spawnXOffset * 2f;
        return screenWidth * minFollowGapScreenFraction;
    }

    private List<SpawnCandidate> GetCandidates()
    {
        List<SpawnCandidate> candidates = new List<SpawnCandidate>();

        List<Transform> leftPoints = GetValidPoints(leftSpawnPoints);
        List<Transform> rightPoints = GetValidPoints(rightSpawnPoints);
        if (leftPoints.Count > 0 || rightPoints.Count > 0)
        {
            foreach (Transform point in leftPoints)
                candidates.Add(new SpawnCandidate { position = point.position, onLeft = true });
            foreach (Transform point in rightPoints)
                candidates.Add(new SpawnCandidate { position = point.position, onLeft = false });
            return candidates;
        }

        List<Transform> fallbackPoints = GetValidPoints(spawnPoints);
        if (fallbackPoints.Count > 0)
        {
            foreach (Transform point in fallbackPoints)
                candidates.Add(new SpawnCandidate
                {
                    position = point.position,
                    onLeft = point.position.x < transform.position.x
                });
            return candidates;
        }

        // Aucun point configuré : deux voies (minY / maxY), des deux côtés
        float z = transform.position.z;
        foreach (float y in new[] { minY, maxY })
        {
            candidates.Add(new SpawnCandidate { position = new Vector3(-spawnXOffset, y, z), onLeft = true });
            candidates.Add(new SpawnCandidate { position = new Vector3(spawnXOffset, y, z), onLeft = false });
        }
        return candidates;
    }

    private static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void OnShipDestroyed(TargetShip ship)
    {
        if (!lanes.ContainsKey(ship.CurrentLaneY)) return;

        lanes[ship.CurrentLaneY].ships.Remove(ship);
    }

    private LaneState GetLane(float y)
    {
        if (!lanes.TryGetValue(y, out LaneState lane))
        {
            lane = new LaneState();
            lanes[y] = lane;
        }

        return lane;
    }

    private IEnumerable<Transform> GetAllSpawnPoints()
    {
        if (leftSpawnPoints != null)
            foreach (Transform point in leftSpawnPoints) yield return point;
        if (rightSpawnPoints != null)
            foreach (Transform point in rightSpawnPoints) yield return point;
        if (spawnPoints != null)
            foreach (Transform point in spawnPoints) yield return point;
    }

    private List<Transform> GetValidPoints(Transform[] points)
    {
        List<Transform> validPoints = new List<Transform>();
        if (points == null) return validPoints;

        foreach (Transform point in points)
        {
            if (point != null) validPoints.Add(point);
        }

        return validPoints;
    }
}
