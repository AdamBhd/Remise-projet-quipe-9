using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Fait apparaître des sous-marins ennemis HORS du champ de vision du joueur, comme le FishSpawner.
/// Les sous-marins tournent autour du joueur, s'arrêtent et lui tirent des missiles (voir EnemySubmarine).
/// Plus aucun sous-marin n'apparaît une fois le joueur mort.
/// La difficulté monte au fil de la partie : délai entre apparitions de plus en plus court et plus de sous-marins
/// simultanés (voir « Progression »).
///
/// Si aucun SubmarineSpawner n'est placé dans la scène SeaWolf_Hunt, un spawner est créé automatiquement
/// avec tous les SubmarineSettings trouvés dans Resources/Submarines.
/// </summary>
public class SubmarineSpawner : MonoBehaviour
{
    private const string AutoSceneName = "SeaWolf_Hunt";
    private const string SettingsResourcesFolder = "Submarines";

    [Header("Sous-marins")]
    [Tooltip("Vide = tous les SubmarineSettings de Assets/SeaWolfHunt/Resources/Submarines.")]
    [SerializeField] private List<SubmarineSettings> submarines = new List<SubmarineSettings>();

    [Header("Joueur")]
    [Tooltip("Centre de l'orbite. Vide = caméra du joueur.")]
    [SerializeField] private Transform orbitCenter;
    [Tooltip("Caméra utilisée pour le test de visibilité. Vide = Camera.main.")]
    [SerializeField] private Camera viewCamera;

    [Header("Apparition")]
    [SerializeField, Min(0f)] private float initialDelay = 5f;
    [Tooltip("Marge ajoutée à la moitié du champ de vision : plus grand = apparitions plus loin derrière le joueur.")]
    [SerializeField, Range(0f, 90f)] private float hiddenAngleMargin = 25f;
    [SerializeField, Min(1)] private int maxSpawnAttempts = 12;

    [Header("Progression (début → fin de partie)")]
    [Tooltip("Délai aléatoire entre deux apparitions au début de la partie, en secondes (min, max).")]
    [SerializeField] private Vector2 spawnIntervalStart = new Vector2(9f, 16f);
    [Tooltip("Même délai dans les dernières secondes.")]
    [SerializeField] private Vector2 spawnIntervalEnd = new Vector2(3.5f, 6.5f);
    [Tooltip("Nombre maximal de sous-marins en même temps au début, puis à la fin.")]
    [SerializeField, Min(1)] private int maxSubmarinesStart = 2;
    [SerializeField, Min(1)] private int maxSubmarinesEnd = 5;
    [Tooltip("Avancement de la difficulté (sortie) selon l'avancement de la partie (entrée), de 0 à 1.")]
    [SerializeField] private AnimationCurve difficultyCurve = new AnimationCurve(
        new Keyframe(0f, 0f), new Keyframe(0.3f, 0.12f), new Keyframe(0.65f, 0.45f), new Keyframe(1f, 0.9f));

    private readonly List<EnemySubmarine> alive = new List<EnemySubmarine>();
    private float nextSpawnTime;

    public IReadOnlyList<EnemySubmarine> AliveSubmarines => alive;

    private void Start()
    {
        if (submarines.Count == 0)
        {
            submarines.AddRange(Resources.LoadAll<SubmarineSettings>(SettingsResourcesFolder));
        }

        if (submarines.Count == 0)
        {
            Debug.LogWarning("SubmarineSpawner : aucun SubmarineSettings configuré.", this);
            enabled = false;
            return;
        }

        nextSpawnTime = Time.time + initialDelay;
    }

    private void Update()
    {
        alive.RemoveAll(s => s == null);
        PlayerHealth player = PlayerHealth.Instance;
        float difficulty = Mathf.Clamp01(difficultyCurve.Evaluate(HuntGameManager.Progress));
        int maxSubmarines = Mathf.RoundToInt(Mathf.Lerp(maxSubmarinesStart, Mathf.Max(maxSubmarinesStart, maxSubmarinesEnd), difficulty));
        if (!HuntGameManager.IsPlaying || Time.time < nextSpawnTime || alive.Count >= maxSubmarines ||
            (player != null && player.IsDead) ||
            !ResolvePlayer(out Transform center, out Camera cam))
        {
            return;
        }

        float minDelay = Mathf.Lerp(spawnIntervalStart.x, spawnIntervalEnd.x, difficulty);
        float maxDelay = Mathf.Lerp(spawnIntervalStart.y, spawnIntervalEnd.y, difficulty);
        nextSpawnTime = Time.time + Random.Range(minDelay, Mathf.Max(minDelay, maxDelay));

        SubmarineSettings chosen = PickSettings();
        if (chosen == null)
        {
            return;
        }

        if (FishSpawner.TryFindHiddenSpawn(center, cam, chosen.orbitRadiusRange, chosen.heightRange,
                chosen.length + chosen.radiusWander, hiddenAngleMargin, maxSpawnAttempts,
                out float angle, out float radius, out float height))
        {
            float speed = Random.Range(chosen.speedRange.x, Mathf.Max(chosen.speedRange.x, chosen.speedRange.y));
            EnemySubmarine sub = EnemySubmarine.Spawn(chosen, center, angle, radius, height, speed, Random.value < 0.5f);
            if (sub != null)
            {
                sub.transform.SetParent(transform, true);
                alive.Add(sub);
            }
        }
    }

    /// <summary>Retire tous les sous-marins et relance le délai initial (début / fin de partie).</summary>
    public void ResetSpawner()
    {
        foreach (EnemySubmarine sub in alive)
        {
            if (sub != null)
            {
                Destroy(sub.gameObject);
            }
        }

        alive.Clear();
        nextSpawnTime = Time.time + initialDelay;
    }

    private SubmarineSettings PickSettings()
    {
        float total = 0f;
        foreach (SubmarineSettings s in submarines)
        {
            if (IsAvailable(s))
            {
                total += s.spawnWeight;
            }
        }

        if (total <= 0f)
        {
            return null;
        }

        float roll = Random.value * total;
        foreach (SubmarineSettings s in submarines)
        {
            if (!IsAvailable(s))
            {
                continue;
            }

            roll -= s.spawnWeight;
            if (roll <= 0f)
            {
                return s;
            }
        }

        return null;
    }

    private bool IsAvailable(SubmarineSettings s)
    {
        if (s == null || s.prefab == null || s.spawnWeight <= 0f)
        {
            return false;
        }

        int count = 0;
        foreach (EnemySubmarine sub in alive)
        {
            if (sub != null && sub.Settings == s)
            {
                count++;
            }
        }

        return count < s.maxAlive;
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
        if (scene.name != AutoSceneName || FindAnyObjectByType<SubmarineSpawner>(FindObjectsInactive.Include) != null)
        {
            return;
        }

        if (Resources.LoadAll<SubmarineSettings>(SettingsResourcesFolder).Length == 0)
        {
            return;
        }

        GameObject go = new GameObject("Submarine Spawner (auto)");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<SubmarineSpawner>();
    }
}
