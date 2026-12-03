using System.Collections.Generic;
using UnityEngine;

public class ShipSpawnerRemastered : MonoBehaviour
{
    [Header("Prefabs")]
    public GameObject[] jetskiPrefabs;
    public GameObject[] attackerPrefabs;
    public GameObject[] cargoPrefabs;

    [Header("Timing")]
    public float spawnInterval = 3f;

    [Header("Zone de spawn")]
    public float spawnX = 65f;
    public float waterSurfaceY = -0.8f;

    [Header("Les 5 Couloirs Z")]
    [Tooltip("Couloir le plus proche (Jetski only)")]
    public float ultraNearLaneZ = 15f;

    [Tooltip("Couloir très proche (Shooting only)")]
    public float veryNearLaneZ = 21f;

    [Tooltip("Couloir intermédiaire proche (Shooting + Cargo)")]
    public float nearLaneZ = 28f;

    [Tooltip("Couloir du milieu (Cargo only)")]
    public float midLaneZ = 45f;

    [Tooltip("Couloir lointain (Cargo only)")]
    public float farLaneZ = 65f;

    [Header("Vitesses")]
    public float jetskiMinSpeed = 7f;
    public float jetskiMaxSpeed = 14f;
    public float attackerMinSpeed = 6f;
    public float attackerMaxSpeed = 9f;
    public float cargoMinSpeed = 3f;
    public float cargoMaxSpeed = 4.5f;

    [Header("Bulles derrière les jetskis (bubbles_5.glb de Sea Wolf Hunt)")]
    [Tooltip("Asset de bulles SeaWolfHunt/GameAssets/bubbles_5.glb. Vide = pas de bulles.")]
    public GameObject jetskiBubbleAsset;
    [Tooltip("Hauteur des bulles par rapport à la surface des vagues (mètres, négatif = sous la surface).")]
    public float jetskiBubbleHeight = -0.12f;
    public BubbleTrailEffect.Settings jetskiBubbleTrail = new BubbleTrailEffect.Settings { trailLength = 2.2f };

    [Header("Nombre de cargos à l'écran")]
    [Tooltip("Nombre maximal de cargos présents en même temps (phases 1 et 2). Les cargos sont très gros : trop nombreux, ils se chevauchent et surchargent l'écran.")]
    [Min(0)] public int maxCargos = 2;
    [Tooltip("Nombre maximal de cargos présents en même temps en phase 3 (fin de partie).")]
    [Min(0)] public int maxCargosPhase3 = 1;

    private GameObject[] currentShips = new GameObject[5];
    private readonly List<GameObject> activeCargos = new List<GameObject>();

    private bool[] laneFromLeft = new bool[5] { true, false, true, false, true };

    private float timer;

    void Update()
    {
        if (GameManagerRemastered.Instance == null || !GameManagerRemastered.Instance.isPlaying) return;

        int phase = GameManagerRemastered.Instance.currentPhase;
        if (phase == 1) spawnInterval = 3.5f;
        else if (phase == 2) spawnInterval = 2f;
        else if (phase == 3) spawnInterval = 1f;

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            Spawn();
            timer = spawnInterval;
        }
    }

    void Spawn()
    {
        int[] availableLanes = new int[5];
        int availableCount = 0;
        bool cargoAllowed = CanSpawnCargo();

        for (int i = 0; i < 5; i++)
        {
            // Les couloirs 3 et 4 ne portent que des cargos : ils sont ignorés quand le quota de cargos est atteint
            if (i >= 3 && !cargoAllowed) continue;

            if (IsLaneClear(currentShips[i]))
            {
                availableLanes[availableCount++] = i;
            }
        }

        if (availableCount == 0) return;

        int chosenLane = availableLanes[Random.Range(0, availableCount)];

        GameObject selectedPrefab = null;
        float chosenZ = 0f;
        float chosenSpeed = 0f;
        bool isCargo = false;

        bool fromLeft = laneFromLeft[chosenLane];
        laneFromLeft[chosenLane] = !laneFromLeft[chosenLane]; 

        switch (chosenLane)
        {
            case 0:
                if (jetskiPrefabs == null || jetskiPrefabs.Length == 0) return;
                selectedPrefab = jetskiPrefabs[Random.Range(0, jetskiPrefabs.Length)];
                chosenZ = ultraNearLaneZ;
                chosenSpeed = jetskiMinSpeed; // vitesse de depart, monte ensuite jusqu'a jetskiMaxSpeed (JetskiManeuvers)
                break;

            case 1:
                if (attackerPrefabs == null || attackerPrefabs.Length == 0) return;
                selectedPrefab = attackerPrefabs[Random.Range(0, attackerPrefabs.Length)];
                chosenZ = veryNearLaneZ;
                chosenSpeed = Random.Range(attackerMinSpeed, attackerMaxSpeed);
                break;

            case 2:
                chosenZ = nearLaneZ;
                int phase = GameManagerRemastered.Instance.currentPhase;
                float shootingChance = (phase == 3) ? 0.7f : (phase == 2 ? 0.5f : 0.3f);

                // Quota de cargos atteint : ce couloir ne reçoit que des bateaux tireurs
                if ((!cargoAllowed || Random.value < shootingChance) && attackerPrefabs != null && attackerPrefabs.Length > 0)
                {
                    selectedPrefab = attackerPrefabs[Random.Range(0, attackerPrefabs.Length)];
                    chosenSpeed = Random.Range(attackerMinSpeed, attackerMaxSpeed);
                }
                else if (cargoAllowed && cargoPrefabs != null && cargoPrefabs.Length > 0)
                {
                    selectedPrefab = cargoPrefabs[Random.Range(0, cargoPrefabs.Length)];
                    chosenSpeed = Random.Range(cargoMinSpeed, cargoMaxSpeed);
                    isCargo = true;
                }
                break;

            case 3:
                if (GameManagerRemastered.Instance.currentPhase == 3 && Random.value < 0.5f) return;

                if (cargoPrefabs == null || cargoPrefabs.Length == 0) return;
                selectedPrefab = cargoPrefabs[Random.Range(0, cargoPrefabs.Length)];
                chosenZ = midLaneZ;
                chosenSpeed = Random.Range(cargoMinSpeed, cargoMaxSpeed);
                isCargo = true;
                break;

            case 4:
                if (GameManagerRemastered.Instance.currentPhase == 3 && Random.value < 0.6f) return;

                if (cargoPrefabs == null || cargoPrefabs.Length == 0) return;
                selectedPrefab = cargoPrefabs[Random.Range(0, cargoPrefabs.Length)];
                chosenZ = farLaneZ;
                chosenSpeed = Random.Range(cargoMinSpeed, cargoMaxSpeed);
                isCargo = true;
                break;
        }

        if (selectedPrefab == null) return;

        if (GameManagerRemastered.Instance.currentPhase == 3) chosenSpeed *= 1.2f;

        float x = fromLeft ? -spawnX : spawnX;
        Vector3 pos = new Vector3(x, waterSurfaceY, chosenZ);

        Quaternion rot = Quaternion.Euler(0f, fromLeft ? -90f : 90f, 0f);
        GameObject ship = Instantiate(selectedPrefab, pos, rot);

        currentShips[chosenLane] = ship;
        if (isCargo) activeCargos.Add(ship);

        if (!ship.CompareTag("ShipTarget") && !ship.CompareTag("Enemy"))
            ship.tag = "ShipTarget";

        Target target = ship.GetComponentInChildren<Target>();
        if (target != null)
        {
            target.moveDirection = fromLeft ? Vector3.right : Vector3.left;
            target.speed = chosenSpeed;
        }

        if (chosenLane == 0)
        {
            AddBubbleTrail(ship, fromLeft ? Vector3.right : Vector3.left);
            ship.AddComponent<JetskiManeuvers>().rampSpeedRatio = jetskiMaxSpeed / Mathf.Max(jetskiMinSpeed, 0.1f);
        }
    }

    // Sillage de bulles à l'arrière du jetski, au ras de l'eau. Les bulles suivent un point d'ancrage enfant du
    // jetski : quand le jetski est détruit, elles restent sur place et se dissipent.
    void AddBubbleTrail(GameObject jetski, Vector3 direction)
    {
        if (jetskiBubbleAsset == null) return;

        Vector3 tail = jetski.transform.position;
        bool hasBounds = false;
        Bounds bounds = default;
        foreach (Renderer r in jetski.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer) continue;
            if (hasBounds) bounds.Encapsulate(r.bounds);
            else { bounds = r.bounds; hasBounds = true; }
        }
        if (hasBounds)
        {
            tail = bounds.center - direction * Mathf.Abs(Vector3.Dot(bounds.extents, direction));
        }

        tail.y = jetski.transform.position.y + jetskiBubbleHeight;

        Transform anchor = new GameObject("BubbleAnchor").transform;
        anchor.SetParent(jetski.transform, true);
        anchor.position = tail;

        // Le point d'ancrage suit la hauteur des vagues : les bulles restent dans l'eau
        JetskiBubbleAnchor follower = anchor.gameObject.AddComponent<JetskiBubbleAnchor>();
        follower.heightOffset = jetskiBubbleHeight;
        follower.Follow();

        BubbleTrailEffect.Create(jetskiBubbleAsset, anchor, direction, jetskiBubbleTrail);
    }

    // Vrai tant que le nombre de cargos encore présents (ni coulés, ni sortis de l'écran) est sous le quota de la phase
    bool CanSpawnCargo()
    {
        activeCargos.RemoveAll(cargo => cargo == null);
        int phase = GameManagerRemastered.Instance != null ? GameManagerRemastered.Instance.currentPhase : 1;
        return activeCargos.Count < (phase == 3 ? maxCargosPhase3 : maxCargos);
    }

    bool IsLaneClear(GameObject ship)
    {
        if (ship == null) return true;
        if (Mathf.Abs(ship.transform.position.x) < (spawnX - 35f))
            return true;
        return false;
    }

    void OnEnable()
    {
        GameManagerRemastered.OnGameReset += ResetSpawner;
    }

    void OnDisable()
    {
        GameManagerRemastered.OnGameReset -= ResetSpawner;
    }

    private void ResetSpawner()
    {
        StopAllCoroutines();
        timer = 0f;
        for (int i = 0; i < currentShips.Length; i++)
        {
            currentShips[i] = null;
        }
        activeCargos.Clear();
    }

}