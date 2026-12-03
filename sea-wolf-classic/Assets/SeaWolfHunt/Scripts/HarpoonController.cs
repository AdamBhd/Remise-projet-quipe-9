using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

/// <summary>
/// Tir du harpon (gâchette de la manette droite uniquement) : le bout se détache, file dans la direction
/// du laser rouge relié au harpon par une chaîne, jusqu'à toucher un poisson ou atteindre la longueur
/// maximale, puis se rétracte avec la même chaîne. Aucun tir n'est possible tant que l'animation dure.
///
/// Si aucun HarpoonController n'est placé dans la scène SeaWolf_Hunt, il est créé automatiquement.
/// </summary>
[DefaultExecutionOrder(100)] // après HandsController.LateUpdate, qui positionne le harpon
public class HarpoonController : MonoBehaviour
{
    private const string AutoSceneName = "SeaWolf_Hunt";

    private enum State { Idle, Extending, Retracting }

    [Header("Références")]
    [Tooltip("Vide = HandsController trouvé dans la scène.")]
    [SerializeField] private HandsController hands;
    [Tooltip("Vide = FishSpawner trouvé dans la scène.")]
    [SerializeField] private FishSpawner fishSpawner;

    [Header("Tir")]
    [Tooltip("Portée du harpon, en mètres.")]
    [SerializeField, Min(0.5f)] private float maxLength = 24f;
    [Tooltip("Vitesse de déploiement du trait, en mètres par seconde.")]
    [SerializeField, Min(0.1f)] private float extendSpeed = 32f;
    [Tooltip("Vitesse de retour du trait, en mètres par seconde (la durée du retour reste proche de l'ancienne malgré la portée plus grande).")]
    [SerializeField, Min(0.1f)] private float retractSpeed = 34f;
    [Tooltip("Marge ajoutée autour des poissons pour la détection de touche, en mètres.")]
    [SerializeField, Min(0f)] private float hitMargin = 0f;
    [Tooltip("Marge autour d'un poisson rare ou légendaire pour qu'il se sente visé et esquive, en mètres.")]
    [SerializeField, Min(0f)] private float aimMargin = 0.3f;
    [Tooltip("Fraction de la boîte englobante d'un poisson qui compte pour la touche (la boîte alignée sur les axes déborde du corps).")]
    [SerializeField, Range(0.1f, 1f)] private float fishHitScale = 0.45f;

    [Header("Haptique (main droite)")]
    [SerializeField, Range(0f, 1f)] private float catchHapticAmplitude = 1f;
    [SerializeField, Min(0f)] private float catchHapticDuration = 0.25f;

    [Header("Bout du harpon")]
    [Tooltip("Nom du nœud du modèle du harpon (le trait, Cylinder.004_Low) qui se détache. S'il est introuvable, un cône générique est utilisé.")]
    [SerializeField] private string boltNodeName = "Cylinder.004_Low";
    [SerializeField, Min(0.01f)] private float tipLength = 0.25f;
    [SerializeField, Min(0.005f)] private float tipRadius = 0.04f;
    [SerializeField] private Color tipColor = new Color(0.75f, 0.78f, 0.8f, 1f);

    [Header("Chaîne")]
    [Tooltip("Distance entre deux maillons, en mètres.")]
    [SerializeField, Min(0.02f)] private float linkSpacing = 0.07f;
    [SerializeField, Min(0.005f)] private float linkThickness = 0.018f;
    [SerializeField] private Color chainColor = new Color(0.35f, 0.37f, 0.4f, 1f);

    [Header("Entrées")]
    [SerializeField] private InputAction fireAction = new InputAction("Fire", InputActionType.Button);

    private readonly List<Transform> links = new List<Transform>();
    private State state = State.Idle;
    private Transform tip;
    private Vector3 fireDirection;
    private Vector3 fireOrigin;
    private Vector3 tipPosition;
    private Material tipMaterial;
    private Material chainMaterial;
    private Mesh coneMesh;
    private Mesh linkMesh;
    private Transform chainRoot;

    // Poisson harponné, ramené avec le bout.
    private FishSwimmer capturedFish;
    private Vector3 capturedFishOffset;

    // Trait du vrai modèle de harpon, détaché pendant le tir.
    private Transform bolt;
    private Transform boltParent;
    private Vector3 boltRestPosition;
    private Quaternion boltRestRotation;
    private Vector3 boltRestScale;
    private Vector3 boltPositionOffset;   // dans le repère de visée
    private Quaternion boltRotationOffset;
    private float boltRearLength;          // distance entre l'avant et l'arrière du trait

    /// <summary>Vrai tant que le harpon est tiré ou se rétracte.</summary>
    public bool IsBusy => state != State.Idle;

    private void Awake()
    {
        fireAction = ArcadeInputBindings.OrDefault(fireAction, ArcadeInputBindings.CreateRightFireAction);
    }

    private void OnEnable() => fireAction.Enable();

    private void OnDisable()
    {
        fireAction.Disable();
        EndShot();
    }

    private void LateUpdate()
    {
        if (hands == null)
        {
            hands = FindAnyObjectByType<HandsController>();
        }

        if (hands == null)
        {
            return;
        }

        bool hasMuzzle = hands.TryGetHarpoonMuzzle(out Vector3 muzzle, out Vector3 aim);

        switch (state)
        {
            case State.Idle:
                if (hasMuzzle && HuntGameManager.IsPlaying)
                {
                    UpdateAimEvasion(muzzle, aim);
                }

                if (hasMuzzle && HuntGameManager.CanFire && fireAction.WasPressedThisFrame())
                {
                    StartShot(muzzle, aim);
                }

                break;

            case State.Extending:
                UpdateAimEvasion(fireOrigin, fireDirection);
                UpdateExtending();
                break;

            case State.Retracting:
                UpdateRetracting(hasMuzzle ? muzzle : fireOrigin);
                break;
        }

        if (state != State.Idle)
        {
            UpdateChain(hasMuzzle ? muzzle : fireOrigin);
        }
    }

    private void StartShot(Vector3 origin, Vector3 direction)
    {
        EnsureAssets();
        fireOrigin = origin;
        fireDirection = direction.normalized;
        tipPosition = origin;
        if (!DetachBolt(origin, fireDirection))
        {
            tip.gameObject.SetActive(true);
        }

        PlaceTip();
        state = State.Extending;
        HuntAudio.Instance?.StartChains();
    }

    private void UpdateExtending()
    {
        Vector3 previous = tipPosition;
        float travelled = Vector3.Distance(fireOrigin, previous);
        float step = Mathf.Min(extendSpeed * Time.deltaTime, maxLength - travelled);
        Vector3 next = previous + fireDirection * step;

        if (TryHitFish(previous, next, out float hitDistance, out FishSwimmer fish))
        {
            tipPosition = previous + fireDirection * hitDistance;
            PlaceTip();
            capturedFish = fish;
            fish.Capture();
            HuntAudio.Instance?.PlayFishCaught();
            HuntHaptics.Pulse(XRNode.RightHand, catchHapticAmplitude, catchHapticDuration);
            capturedFishOffset = fish.transform.position - tipPosition;
            state = State.Retracting;
            return;
        }

        tipPosition = next;
        PlaceTip();
        if (Vector3.Distance(fireOrigin, tipPosition) >= maxLength - 0.001f)
        {
            state = State.Retracting;
        }
    }

    private void UpdateRetracting(Vector3 target)
    {
        tipPosition = Vector3.MoveTowards(tipPosition, target, retractSpeed * Time.deltaTime);
        PlaceTip();
        if (capturedFish != null)
        {
            capturedFish.transform.position = tipPosition + capturedFishOffset;
        }

        if ((tipPosition - target).sqrMagnitude < 0.0025f)
        {
            EndShot();
        }
    }

    private void EndShot()
    {
        if (state != State.Idle)
        {
            HuntAudio.Instance?.StopChains();
        }

        state = State.Idle;
        if (capturedFish != null)
        {
            HuntGameManager.Report(HuntGameManager.ScoreEvent.FishCaptured,
                                   capturedFish.Species != null ? capturedFish.Species.points : 100);
            capturedFish.Despawn();
            capturedFish = null;
        }

        RestoreBolt();
        if (tip != null)
        {
            tip.gameObject.SetActive(false);
        }

        foreach (Transform link in links)
        {
            if (link != null)
            {
                link.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>Un poisson rare ou légendaire visé (laser pointé sur lui, ou trait en vol) lance sa manœuvre d'esquive.</summary>
    private void UpdateAimEvasion(Vector3 origin, Vector3 direction)
    {
        if (fishSpawner == null)
        {
            fishSpawner = FindAnyObjectByType<FishSpawner>();
        }

        if (fishSpawner == null)
        {
            return;
        }

        Ray ray = new Ray(origin, direction.normalized);
        foreach (FishSwimmer fish in fishSpawner.AliveFish)
        {
            if (fish == null || !fish.CanEvade || !fish.TryGetWorldBounds(out Bounds bounds))
            {
                continue;
            }

            bounds.Expand(aimMargin * 2f);
            if (bounds.IntersectRay(ray, out float d) && d <= maxLength)
            {
                fish.Evade();
            }
        }
    }

    private bool TryHitFish(Vector3 from, Vector3 to, out float distance, out FishSwimmer hitFish)
    {
        distance = 0f;
        hitFish = null;

        Vector3 segment = to - from;
        float length = segment.magnitude;
        if (length < 1e-5f)
        {
            return false;
        }

        if (fishSpawner == null)
        {
            fishSpawner = FindAnyObjectByType<FishSpawner>();
        }

        if (fishSpawner == null)
        {
            return false;
        }

        Ray ray = new Ray(from, segment / length);
        float best = float.MaxValue;
        foreach (FishSwimmer fish in fishSpawner.AliveFish)
        {
            if (fish == null || fish.IsCaptured || !fish.TryGetWorldBounds(out Bounds bounds))
            {
                continue;
            }

            bounds.size *= fishHitScale;
            bounds.Expand(hitMargin * 2f);
            if (bounds.IntersectRay(ray, out float d) && d <= length && d < best)
            {
                best = d;
                hitFish = fish;
            }
        }

        if (hitFish == null)
        {
            return false;
        }

        distance = best;
        return true;
    }

    private void PlaceTip()
    {
        Quaternion aim = Quaternion.LookRotation(fireDirection);
        if (bolt != null)
        {
            bolt.SetPositionAndRotation(tipPosition + aim * boltPositionOffset, aim * boltRotationOffset);
            return;
        }

        tip.SetPositionAndRotation(tipPosition, aim);
    }

    /// <summary>Détache le nœud « trait » du modèle du harpon. Retourne false si le modèle n'en a pas.</summary>
    private bool DetachBolt(Vector3 muzzle, Vector3 direction)
    {
        Transform harpoon = hands != null ? hands.Harpoon : null;
        if (harpoon == null)
        {
            return false;
        }

        Transform node = null;
        foreach (Transform t in harpoon.GetComponentsInChildren<Transform>(true))
        {
            if (t != harpoon && t.name == boltNodeName && t.GetComponentInChildren<Renderer>(true) != null)
            {
                node = t;
                break;
            }
        }

        if (node == null)
        {
            return false;
        }

        Quaternion aim = Quaternion.LookRotation(direction);
        Quaternion inverseAim = Quaternion.Inverse(aim);
        bolt = node;
        boltParent = node.parent;
        boltRestPosition = node.localPosition;
        boltRestRotation = node.localRotation;
        boltRestScale = node.localScale;
        boltPositionOffset = inverseAim * (node.position - muzzle);
        boltRotationOffset = inverseAim * node.rotation;

        // Longueur du trait derrière l'avant du harpon, pour accrocher la chaîne à l'arrière.
        boltRearLength = 0.05f;
        foreach (Renderer r in node.GetComponentsInChildren<Renderer>(true))
        {
            Bounds b = r.bounds;
            Vector3 min = b.min;
            Vector3 max = b.max;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? min.x : max.x,
                                             (i & 2) == 0 ? min.y : max.y,
                                             (i & 4) == 0 ? min.z : max.z);
                boltRearLength = Mathf.Max(boltRearLength, -Vector3.Dot(corner - muzzle, direction));
            }
        }

        boltRearLength = Mathf.Min(boltRearLength, 1f);
        node.SetParent(null, true);
        return true;
    }

    private void RestoreBolt()
    {
        if (bolt == null)
        {
            return;
        }

        if (boltParent != null)
        {
            bolt.SetParent(boltParent, false);
            bolt.localPosition = boltRestPosition;
            bolt.localRotation = boltRestRotation;
            bolt.localScale = boltRestScale;
        }
        else
        {
            Destroy(bolt.gameObject);
        }

        bolt = null;
        boltParent = null;
    }

    /// <summary>Aligne les maillons entre la main et l'arrière du bout, en alternant leur orientation.</summary>
    private void UpdateChain(Vector3 start)
    {
        Vector3 end = tipPosition - fireDirection * (bolt != null ? boltRearLength : 0.02f);
        Vector3 delta = end - start;
        float distance = delta.magnitude;
        int count = distance < 0.01f ? 0 : Mathf.Max(1, Mathf.RoundToInt(distance / linkSpacing));
        Vector3 dir = count > 0 ? delta / distance : fireDirection;
        float step = count > 0 ? distance / count : linkSpacing;

        while (links.Count < count)
        {
            links.Add(CreateLink());
        }

        Quaternion baseRotation = Quaternion.LookRotation(dir);
        for (int i = 0; i < links.Count; i++)
        {
            Transform link = links[i];
            bool active = i < count;
            if (link.gameObject.activeSelf != active)
            {
                link.gameObject.SetActive(active);
            }

            if (!active)
            {
                continue;
            }

            // Un maillon sur deux est tourné de 90° autour de l'axe de la chaîne.
            Quaternion roll = Quaternion.AngleAxis((i & 1) == 0 ? 0f : 90f, Vector3.forward);
            link.SetPositionAndRotation(start + dir * (step * (i + 0.5f)), baseRotation * roll);
            link.localScale = new Vector3(linkThickness * 1.4f, linkThickness * 0.7f, step * 1.35f);
        }
    }

    private Transform CreateLink()
    {
        var go = new GameObject("Chain Link");
        go.transform.SetParent(chainRoot, false);
        go.AddComponent<MeshFilter>().sharedMesh = linkMesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = chainMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go.transform;
    }

    // ---------- Ressources générées ----------

    private void EnsureAssets()
    {
        if (tip != null)
        {
            return;
        }

        tipMaterial = CreateMaterial("Harpoon Tip Material", tipColor);
        chainMaterial = CreateMaterial("Harpoon Chain Material", chainColor);
        chainMaterial.enableInstancing = true;
        coneMesh = BuildConeMesh(tipRadius, tipLength);
        linkMesh = GetPrimitiveMesh(PrimitiveType.Sphere);

        chainRoot = new GameObject("Harpoon Chain").transform;
        chainRoot.SetParent(transform, false);

        var tipRoot = new GameObject("Harpoon Tip");
        tipRoot.transform.SetParent(transform, false);
        tip = tipRoot.transform;

        // Pointe conique, légèrement en avant de l'origine.
        AddTipPart("Head", coneMesh, tipMaterial, Vector3.zero, Quaternion.identity, Vector3.one);

        // Tige cylindrique derrière la pointe (le cylindre primitif est orienté selon Y).
        float shaftLength = tipLength * 0.8f;
        AddTipPart("Shaft", GetPrimitiveMesh(PrimitiveType.Cylinder), tipMaterial,
            new Vector3(0f, 0f, -shaftLength * 0.5f), Quaternion.Euler(90f, 0f, 0f),
            new Vector3(tipRadius * 0.7f, shaftLength * 0.5f, tipRadius * 0.7f));

        tipRoot.SetActive(false);
    }

    private void AddTipPart(string partName, Mesh mesh, Material material,
        Vector3 localPosition, Quaternion localRotation, Vector3 localScale)
    {
        Transform parent = tip;
        var go = new GameObject(partName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = localRotation;
        go.transform.localScale = localScale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static Material CreateMaterial(string materialName, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Universal Render Pipeline/Unlit");
        }

        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        var material = new Material(shader) { name = materialName, color = color };
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        if (material.HasProperty("_Metallic"))
        {
            material.SetFloat("_Metallic", 0.8f);
        }

        return material;
    }

    private static Mesh GetPrimitiveMesh(PrimitiveType type)
    {
        GameObject temp = GameObject.CreatePrimitive(type);
        Mesh mesh = temp.GetComponent<MeshFilter>().sharedMesh;
        Destroy(temp);
        return mesh;
    }

    /// <summary>Cône dont la base est en z = 0 et la pointe en z = length.</summary>
    private static Mesh BuildConeMesh(float radius, float length)
    {
        const int segments = 12;
        var vertices = new Vector3[segments + 2];
        var triangles = new int[segments * 6];
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            vertices[i] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
        }

        int apex = segments;
        int baseCenter = segments + 1;
        vertices[apex] = new Vector3(0f, 0f, length);
        vertices[baseCenter] = Vector3.zero;

        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;
            // Flanc (vu de l'extérieur, sens horaire).
            triangles[i * 6] = i;
            triangles[i * 6 + 1] = next;
            triangles[i * 6 + 2] = apex;
            // Disque de base.
            triangles[i * 6 + 3] = i;
            triangles[i * 6 + 4] = baseCenter;
            triangles[i * 6 + 5] = next;
        }

        var mesh = new Mesh { name = "Harpoon Tip Cone", vertices = vertices, triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void OnDestroy()
    {
        RestoreBolt();
        DestroyIfExists(tipMaterial);
        DestroyIfExists(chainMaterial);
        DestroyIfExists(coneMesh);
        if (tip != null) Destroy(tip.gameObject);
        if (chainRoot != null) Destroy(chainRoot.gameObject);
    }

    private static void DestroyIfExists(Object obj)
    {
        if (obj != null)
        {
            Destroy(obj);
        }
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
            SceneManager.sceneLoaded += (scene, _) => EnsureController(scene);
            hooked = true;
        }

        EnsureController(SceneManager.GetActiveScene());
    }

    private static void EnsureController(Scene scene)
    {
        if (scene.name != AutoSceneName ||
            FindAnyObjectByType<HarpoonController>(FindObjectsInactive.Include) != null)
        {
            return;
        }

        var go = new GameObject("Harpoon Controller (auto)");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<HarpoonController>();
    }
}
