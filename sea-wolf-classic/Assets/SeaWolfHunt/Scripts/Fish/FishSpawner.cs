using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Fait apparaître des poissons à des positions aléatoires HORS du champ de vision du joueur,
/// puis les laisse nager en orbite autour de lui (voir FishSwimmer).
///
/// Si aucun FishSpawner n'est placé dans la scène SeaWolf_Hunt, un spawner est créé automatiquement
/// avec toutes les espèces trouvées dans Resources/Fish.
/// </summary>
public class FishSpawner : MonoBehaviour
{
    private const string AutoSceneName = "SeaWolf_Hunt";
    private const string SpeciesResourcesFolder = "Fish";

    [Header("Espèces")]
    [Tooltip("Vide = toutes les FishSpecies de Assets/SeaWolfHunt/Resources/Fish.")]
    [SerializeField] private List<FishSpecies> species = new List<FishSpecies>();

    [Header("Joueur")]
    [Tooltip("Centre de l'orbite. Vide = caméra du joueur.")]
    [SerializeField] private Transform orbitCenter;
    [Tooltip("Caméra utilisée pour le test de visibilité. Vide = Camera.main.")]
    [SerializeField] private Camera viewCamera;

    [Header("Apparition")]
    [Tooltip("Nombre maximal de poissons en même temps (les plafonds par espèce, maxAlive, s'appliquent en plus).")]
    [SerializeField, Min(1)] private int maxFish = 12;
    [Tooltip("Délai aléatoire entre deux apparitions, en secondes (min, max).")]
    [SerializeField] private Vector2 spawnInterval = new Vector2(1f, 2.5f);
    [SerializeField, Min(0f)] private float initialDelay = 1f;
    [Tooltip("Nombre de poissons qui apparaissent d'affilée au début de la partie, pour que l'eau ne soit pas vide.")]
    [SerializeField, Min(0)] private int initialBurstCount = 6;
    [Tooltip("Délai entre deux apparitions de la salve initiale, en secondes.")]
    [SerializeField, Min(0.05f)] private float initialBurstInterval = 0.3f;
    [Tooltip("Marge ajoutée à la moitié du champ de vision : plus grand = apparitions plus loin derrière le joueur.")]
    [SerializeField, Range(0f, 90f)] private float hiddenAngleMargin = 25f;
    [SerializeField, Min(1)] private int maxSpawnAttempts = 12;

    [Header("Distance d'apparition")]
    [Tooltip("Distance au joueur des poissons (m, min / max), qui remplace celle des espèces. Le harpon porte à 14 m : " +
             "au-delà, un poisson n'est attrapable que quand sa nage le rapproche (variation de distance de l'espèce).")]
    [SerializeField] private Vector2 distanceRange = new Vector2(6f, 17f);
    [Tooltip("Répartition des distances : 1 = uniforme, 2 = progressive (densité croissante avec la distance : beaucoup " +
             "de poissons loin, peu près du joueur), plus grand = encore plus loin.")]
    [SerializeField, Range(1f, 4f)] private float farBias = 2f;

    [Header("Raretés")]
    [Tooltip("Répartition des apparitions par rareté, en % (normalisée si la somme n'est pas 100).")]
    [SerializeField, Min(0f)] private float commonChance = 65f;
    [SerializeField, Min(0f)] private float rareChance = 34f;
    [SerializeField, Min(0f)] private float legendaryChance = 1f;

    [Header("Légendaire garanti")]
    [Tooltip("Un poisson légendaire apparaît au moins une fois par partie, à un moment aléatoire dans cette plage, en secondes depuis le début de la partie (min = pas avant 45 s).")]
    [SerializeField] private Vector2 guaranteedLegendaryTime = new Vector2(45f, 80f);

    private readonly List<FishSwimmer> alive = new List<FishSwimmer>();
    private float nextSpawnTime;
    private bool legendarySpawned;
    private float legendaryTimeTarget;
    private int burstSpawned;

    public IReadOnlyList<FishSwimmer> AliveFish => alive;

    private void Start()
    {
        if (species.Count == 0)
        {
            species.AddRange(Resources.LoadAll<FishSpecies>(SpeciesResourcesFolder));
        }

        if (species.Count == 0)
        {
            Debug.LogWarning("FishSpawner : aucune FishSpecies configurée.", this);
            enabled = false;
            return;
        }

        nextSpawnTime = Time.time + initialDelay;
        RollGuaranteedLegendary();
    }

    private void RollGuaranteedLegendary()
    {
        legendarySpawned = false;
        legendaryTimeTarget = Random.Range(guaranteedLegendaryTime.x,
                                           Mathf.Max(guaranteedLegendaryTime.x, guaranteedLegendaryTime.y));
    }

    private void Update()
    {
        alive.RemoveAll(f => f == null);
        if (!HuntGameManager.IsPlaying || !ResolvePlayer(out Transform center, out Camera cam))
        {
            return;
        }

        // Légendaire garanti : au moment tiré au hasard, on le force (même si la limite de poissons est atteinte).
        if (!legendarySpawned && HuntGameManager.ElapsedTime >= legendaryTimeTarget)
        {
            FishSpecies legendary = PickFromRarity(FishRarity.Legendary, true);
            if (legendary == null)
            {
                legendarySpawned = true; // aucune espèce légendaire disponible
            }
            else if (SpawnFish(legendary, center, cam))
            {
                return;
            }
        }

        if (Time.time < nextSpawnTime || alive.Count >= maxFish)
        {
            return;
        }

        // Salve initiale : les premiers poissons arrivent rapidement, puis le rythme normal reprend
        bool bursting = burstSpawned < initialBurstCount;
        nextSpawnTime = Time.time + (bursting
            ? initialBurstInterval
            : Random.Range(spawnInterval.x, Mathf.Max(spawnInterval.x, spawnInterval.y)));

        FishSpecies chosen = PickSpecies();
        if (chosen == null)
        {
            return;
        }

        if (SpawnFish(chosen, center, cam) && bursting)
        {
            burstSpawned++;
        }
    }

    private bool SpawnFish(FishSpecies chosen, Transform center, Camera cam)
    {
        if (!TryFindHiddenSpawn(chosen, center, cam, out float angle, out float radius, out float height))
        {
            return false;
        }

        float speed = Random.Range(chosen.speedRange.x, Mathf.Max(chosen.speedRange.x, chosen.speedRange.y));
        FishSwimmer fish = FishSwimmer.Spawn(chosen, center, angle, radius, height, speed, Random.value < 0.5f);
        if (fish == null)
        {
            return false;
        }

        fish.transform.SetParent(transform, true);
        alive.Add(fish);
        if (chosen.rarity == FishRarity.Legendary)
        {
            legendarySpawned = true;
        }

        return true;
    }

    /// <summary>Retire tous les poissons et relance le délai initial (début / fin de partie).</summary>
    public void ResetSpawner()
    {
        foreach (FishSwimmer fish in alive)
        {
            if (fish != null)
            {
                fish.Despawn();
            }
        }

        alive.Clear();
        burstSpawned = 0;
        nextSpawnTime = Time.time + initialDelay;
        RollGuaranteedLegendary();
    }

    /// <summary>
    /// Tire d'abord une rareté (65 % commun / 34 % rare / 1 % légendaire par défaut), puis une espèce de cette
    /// rareté selon son spawnWeight. Si l'espèce tirée a déjà atteint son maxAlive, l'apparition est sautée
    /// (pas de report sur une autre rareté).
    /// </summary>
    private FishSpecies PickSpecies()
    {
        float c = HasAny(FishRarity.Common) ? commonChance : 0f;
        float r = HasAny(FishRarity.Rare) ? rareChance : 0f;
        float l = HasAny(FishRarity.Legendary) ? legendaryChance : 0f;
        float total = c + r + l;
        if (total <= 0f)
        {
            return null;
        }

        float roll = Random.value * total;
        FishRarity rarity = roll < c ? FishRarity.Common : roll < c + r ? FishRarity.Rare : FishRarity.Legendary;
        return PickFromRarity(rarity, false);
    }

    private bool HasAny(FishRarity rarity)
    {
        foreach (FishSpecies s in species)
        {
            if (IsSpawnable(s) && s.rarity == rarity)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Espèce d'une rareté donnée, pondérée par spawnWeight. ignoreMaxAlive : pour le légendaire garanti.</summary>
    private FishSpecies PickFromRarity(FishRarity rarity, bool ignoreMaxAlive)
    {
        float total = 0f;
        foreach (FishSpecies s in species)
        {
            if (IsSpawnable(s) && s.rarity == rarity)
            {
                total += s.spawnWeight;
            }
        }

        if (total <= 0f)
        {
            return null;
        }

        float roll = Random.value * total;
        FishSpecies last = null;
        foreach (FishSpecies s in species)
        {
            if (!IsSpawnable(s) || s.rarity != rarity)
            {
                continue;
            }

            last = s;
            roll -= s.spawnWeight;
            if (roll <= 0f)
            {
                break;
            }
        }

        return last != null && (ignoreMaxAlive || HasRoomFor(last)) ? last : null;
    }

    private static bool IsSpawnable(FishSpecies s) => s != null && s.prefab != null && s.spawnWeight > 0f;

    private bool HasRoomFor(FishSpecies s)
    {
        int count = 0;
        foreach (FishSwimmer f in alive)
        {
            if (f != null && f.Species == s)
            {
                count++;
            }
        }

        return count < s.maxAlive;
    }

    private bool TryFindHiddenSpawn(FishSpecies s, Transform center, Camera cam,
                                    out float angle, out float radius, out float height)
    {
        // Distance tirée avec une densité croissante : t = u^(1/farBias) (loi de puissance, plus de poissons loin)
        float t = Mathf.Pow(Random.value, 1f / Mathf.Max(1f, farBias));
        float r = Mathf.Lerp(distanceRange.x, Mathf.Max(distanceRange.x, distanceRange.y), t);
        return TryFindHiddenSpawn(center, cam, new Vector2(r, r), s.heightRange, s.length + s.radiusWander,
                                  hiddenAngleMargin, maxSpawnAttempts, out angle, out radius, out height);
    }

    /// <summary>
    /// Choisit un angle autour du joueur situé hors de son champ de vision horizontal (+ marge),
    /// puis vérifie avec le frustum de la caméra qu'un objet de taille « size » n'y est pas visible.
    /// Utilisé aussi par le SubmarineSpawner.
    /// </summary>
    public static bool TryFindHiddenSpawn(Transform center, Camera cam, Vector2 radiusRange, Vector2 heightRange,
                                          float size, float hiddenAngleMargin, int maxSpawnAttempts,
                                          out float angle, out float radius, out float height)
    {
        Vector3 forward = cam.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 1e-4f)
        {
            forward = cam.transform.up; // joueur qui regarde droit en haut/bas
            forward.y = 0f;
        }

        float viewYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        float hiddenHalfAngle = Mathf.Clamp(HorizontalHalfFov(cam) + hiddenAngleMargin, 30f, 170f);
        Plane[] frustum = GeometryUtility.CalculateFrustumPlanes(cam);

        for (int attempt = 0; attempt < maxSpawnAttempts; attempt++)
        {
            // Angle aléatoire dans la zone située derrière / sur les côtés du joueur.
            float offset = Random.Range(hiddenHalfAngle, 360f - hiddenHalfAngle);
            angle = viewYaw + offset;
            radius = Random.Range(radiusRange.x, Mathf.Max(radiusRange.x, radiusRange.y));
            height = Random.Range(heightRange.x, Mathf.Max(heightRange.x, heightRange.y));

            float a = angle * Mathf.Deg2Rad;
            Vector3 c = center.position;
            Vector3 position = new Vector3(c.x + Mathf.Sin(a) * radius, c.y + height, c.z + Mathf.Cos(a) * radius);
            Bounds bounds = new Bounds(position, Vector3.one * size);
            if (!GeometryUtility.TestPlanesAABB(frustum, bounds))
            {
                return true;
            }
        }

        angle = radius = height = 0f;
        return false;
    }

    private static float HorizontalHalfFov(Camera cam)
    {
        float vHalf = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
        return Mathf.Atan(Mathf.Tan(vHalf) * Mathf.Max(0.1f, cam.aspect)) * Mathf.Rad2Deg;
    }

    private bool ResolvePlayer(out Transform center, out Camera cam)
    {
        if (viewCamera == null)
        {
            viewCamera = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        }

        cam = viewCamera;
        center = orbitCenter != null ? orbitCenter : cam != null ? cam.transform : null;
        return cam != null && center != null;
    }

    // ---------- Création automatique dans la scène SeaWolf_Hunt ----------

    private static bool hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => hooked = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (!hooked)
        {
            SceneManager.sceneLoaded += (scene, _) => EnsureSpawner(scene);
            hooked = true;
        }

        EnsureSpawner(SceneManager.GetActiveScene());
    }

    private static void EnsureSpawner(Scene scene)
    {
        if (scene.name != AutoSceneName || FindAnyObjectByType<FishSpawner>(FindObjectsInactive.Include) != null)
        {
            return;
        }

        if (Resources.LoadAll<FishSpecies>(SpeciesResourcesFolder).Length == 0)
        {
            return;
        }

        GameObject go = new GameObject("Fish Spawner (auto)");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<FishSpawner>();
    }
}
