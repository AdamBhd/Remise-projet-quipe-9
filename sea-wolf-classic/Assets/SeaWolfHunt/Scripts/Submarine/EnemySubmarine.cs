using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Sous-marin ennemi : tourne autour du joueur pendant quelques secondes, freine en se tournant vers lui,
/// tire un missile, puis repart. Détruit par une torpille du joueur.
/// </summary>
public class EnemySubmarine : MonoBehaviour, ITorpedoTarget
{
    private enum State { Moving, Aiming, Recovering }

    public SubmarineSettings Settings { get; private set; }

    /// <summary>Instant (Time.time) du dernier missile tiré, utilisé par le sonar.</summary>
    public float LastFireTime { get; private set; } = float.NegativeInfinity;

    /// <summary>Instant (Time.time) où le sous-marin a commencé à se préparer au tir, utilisé par le sonar.</summary>
    public float AimStartTime { get; private set; } = float.NegativeInfinity;

    /// <summary>Appelé quand un sous-marin commence à se préparer à tirer un missile.</summary>
    public static event Action<EnemySubmarine> AttackWarning;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => AttackWarning = null;

    /// <summary>Appelé juste avant que le sous-marin soit détruit.</summary>
    public event Action<EnemySubmarine> Despawned;

    [SerializeField, Tooltip("Vitesse à laquelle le sous-marin s'oriente.")]
    private float turnSharpness = 1.5f;

    [SerializeField] private Color explosionColor = new Color(1f, 0.6f, 0.2f, 0.9f);

    private Transform center;
    private float angle;          // radians, 0 = +Z du centre
    private float baseRadius;
    private float baseHeight;
    private float cruiseSpeed;
    private float currentSpeed;
    private float direction;      // +1 = sens horaire vu du dessus, -1 = anti-horaire
    private float noiseSeed;
    private float wanderTime;     // n'avance que pendant le déplacement : le sous-marin reste immobile à l'arrêt

    private State state;
    private float stateEndTime;
    private float aimStartSpeed;

    private GameObject missileTemplate;
    private Bounds localBounds;

    private PlayableGraph graph;
    private AnimationClipPlayable clipPlayable;
    private double clipLength;

    /// <summary>Crée un sous-marin prêt à se déplacer.</summary>
    public static EnemySubmarine Spawn(SubmarineSettings settings, Transform center, float angleDegrees,
                                       float radius, float height, float speed, bool clockwise)
    {
        GameObject root = new GameObject($"Submarine_{settings.displayName}");
        EnemySubmarine sub = root.AddComponent<EnemySubmarine>();
        sub.Settings = settings;
        sub.center = center;
        sub.angle = angleDegrees * Mathf.Deg2Rad;
        sub.baseRadius = radius;
        sub.baseHeight = height;
        sub.cruiseSpeed = speed;
        sub.currentSpeed = speed;
        sub.direction = clockwise ? 1f : -1f;
        sub.noiseSeed = UnityEngine.Random.Range(0f, 1000f);

        root.transform.position = sub.ComputePosition(0f);
        GameObject model = sub.BuildModel();
        if (model == null)
        {
            Destroy(root);
            return null;
        }

        Vector3 ahead = sub.ComputePosition(0.1f) - root.transform.position;
        if (ahead.sqrMagnitude > 1e-6f)
        {
            root.transform.rotation = Quaternion.LookRotation(ahead, Vector3.up);
        }

        sub.missileTemplate = sub.BuildMissileTemplate(model);
        sub.StartIdleAnimation(model);
        sub.EnterMoving();
        TorpedoImpact.Register(sub);
        return sub;
    }

    private GameObject BuildModel()
    {
        if (Settings.prefab == null)
        {
            Debug.LogWarning($"SubmarineSettings « {Settings.name} » n'a pas de prefab.", Settings);
            return null;
        }

        GameObject model = Instantiate(Settings.prefab, transform);
        model.name = Settings.prefab.name;

        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renderers)
        {
            bool isMissile = IsMissileNode(r.transform);
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material replacement = isMissile ? Settings.missileMaterial : Settings.hullMaterial;
                bool isWindow = mats[i] != null && mats[i].name.IndexOf("window", StringComparison.OrdinalIgnoreCase) >= 0;
                if (replacement != null && !isWindow)
                {
                    mats[i] = replacement;
                }
            }

            r.sharedMaterials = mats;
            if (r is SkinnedMeshRenderer skinned)
            {
                skinned.updateWhenOffscreen = false;
            }
        }

        HuntModelUtility.FitModel(model.transform, Settings.length, Settings.modelRotationOffset);
        if (!HuntModelUtility.TryGetLocalBounds(transform, renderers, out localBounds))
        {
            localBounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, Settings.length));
        }

        return model;
    }

    private bool IsMissileNode(Transform t)
    {
        string prefix = Settings.missileNodeName;
        for (; t != null && t != transform; t = t.parent)
        {
            if (!string.IsNullOrEmpty(prefix) && t.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Copie le premier missile du modèle dans un objet inactif (maillage figé, aligné sur +Z),
    /// instancié à chaque tir. Sans missile dans le modèle, une capsule est utilisée.
    /// </summary>
    private GameObject BuildMissileTemplate(GameObject model)
    {
        var template = new GameObject("Missile Template");
        template.transform.SetParent(transform, false);
        var visual = new GameObject("Model");
        visual.transform.SetParent(template.transform, false);

        bool copied = false;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            if (!IsMissileNode(r.transform))
            {
                continue;
            }

            Mesh mesh = null;
            if (r is SkinnedMeshRenderer skinned)
            {
                mesh = new Mesh { name = "Baked Missile" };
                skinned.BakeMesh(mesh, true);
            }
            else if (r.TryGetComponent(out MeshFilter filter))
            {
                mesh = filter.sharedMesh;
            }

            if (mesh == null)
            {
                continue;
            }

            var part = new GameObject(r.name);
            part.transform.SetParent(visual.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
            copied = true;
            break; // un seul missile
        }

        if (!copied)
        {
            GameObject capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(capsule.GetComponent<Collider>());
            capsule.transform.SetParent(visual.transform, false);
            if (Settings.missileMaterial != null)
            {
                capsule.GetComponent<Renderer>().sharedMaterial = Settings.missileMaterial;
            }
        }

        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        HuntModelUtility.FitModel(visual.transform, Settings.missileLength, Vector3.zero);
        template.SetActive(false);
        return template;
    }

    private void StartIdleAnimation(GameObject model)
    {
        if (Settings.idleClip == null)
        {
            return;
        }

        Animator animator = model.GetComponentInChildren<Animator>();
        if (animator == null)
        {
            animator = model.AddComponent<Animator>();
        }

        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        clipPlayable = AnimationPlayableUtilities.PlayClip(animator, Settings.idleClip, out graph);
        clipLength = Mathf.Max(0.01f, Settings.idleClip.length);
    }

    private void Update()
    {
        LoopAnimation();
        if (center == null)
        {
            return;
        }

        float dt = Time.deltaTime;
        switch (state)
        {
            case State.Moving:
                currentSpeed = Mathf.MoveTowards(currentSpeed, cruiseSpeed, cruiseSpeed * dt);
                if (Time.time >= stateEndTime && CanAttack())
                {
                    state = State.Aiming;
                    stateEndTime = Time.time + Settings.aimDuration;
                    aimStartSpeed = currentSpeed;
                    AimStartTime = Time.time;
                    AttackWarning?.Invoke(this);
                }

                break;

            case State.Aiming:
                float remaining = Mathf.Clamp01((stateEndTime - Time.time) / Settings.aimDuration);
                currentSpeed = aimStartSpeed * remaining * remaining;
                if (Time.time >= stateEndTime)
                {
                    currentSpeed = 0f;
                    if (CanAttack())
                    {
                        FireMissile();
                    }

                    state = State.Recovering;
                    stateEndTime = Time.time + Settings.recoverDuration;
                }

                break;

            case State.Recovering:
                if (Time.time >= stateEndTime)
                {
                    EnterMoving();
                }

                break;
        }

        Move(dt);
    }

    private void EnterMoving()
    {
        state = State.Moving;
        Vector2 range = Settings.moveDurationRange;
        stateEndTime = Time.time + UnityEngine.Random.Range(range.x, Mathf.Max(range.x, range.y));
        if (UnityEngine.Random.value < 0.3f)
        {
            direction = -direction; // change parfois de sens pour être moins prévisible
        }
    }

    private static bool CanAttack()
    {
        PlayerHealth player = PlayerHealth.Instance;
        return player == null || !player.IsDead;
    }

    private void Move(float dt)
    {
        wanderTime += dt * currentSpeed / Mathf.Max(0.01f, cruiseSpeed);
        float radius = CurrentRadius();
        angle += direction * currentSpeed / Mathf.Max(0.5f, radius) * dt;
        transform.position = ComputePosition(0f);

        // En déplacement : proue dans le sens de la marche. À l'arrêt : face au joueur pour tirer.
        Vector3 forward;
        if (state == State.Moving)
        {
            forward = ComputePosition(0.05f) - transform.position;
        }
        else
        {
            forward = center.position - transform.position;
            forward.y = 0f;
        }

        if (forward.sqrMagnitude > 1e-6f)
        {
            Quaternion target = Quaternion.LookRotation(forward.normalized, Vector3.up);
            float sharpness = state == State.Moving ? turnSharpness : turnSharpness * 2f;
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-sharpness * dt));
        }
    }

    private void FireMissile()
    {
        PlayerHealth player = PlayerHealth.Instance;
        Vector3 target = player != null && player.TryGetHead(out Vector3 head) ? head : center.position;
        Vector3 muzzle = transform.TransformPoint(new Vector3(localBounds.center.x, localBounds.center.y,
                                                              localBounds.max.z + Settings.missileLength * 0.6f));
        Vector3 aim = target - muzzle;
        if (aim.sqrMagnitude < 1e-4f || missileTemplate == null)
        {
            return;
        }

        EnemyMissile.Launch(missileTemplate, muzzle, aim.normalized, Settings);
        HuntAudio.Instance?.PlayEnemyFire(muzzle);
        LastFireTime = Time.time;
    }

    private void LoopAnimation()
    {
        if (graph.IsValid() && clipPlayable.GetTime() >= clipLength)
        {
            clipPlayable.SetTime(clipPlayable.GetTime() % clipLength);
        }
    }

    private float CurrentRadius()
    {
        float wander = (Mathf.PerlinNoise(noiseSeed, wanderTime * 0.08f) - 0.5f) * 2f * Settings.radiusWander;
        return Mathf.Max(3f, baseRadius + wander);
    }

    private Vector3 ComputePosition(float angleAhead)
    {
        float a = angle + direction * angleAhead;
        float r = CurrentRadius();
        float h = baseHeight + (Mathf.PerlinNoise(noiseSeed + 37f, wanderTime * 0.1f) - 0.5f);
        Vector3 c = center.position;
        return new Vector3(c.x + Mathf.Sin(a) * r, c.y + h, c.z + Mathf.Cos(a) * r);
    }

    /// <summary>Boîte englobante monde (pour le test de visibilité à l'apparition).</summary>
    public Bounds WorldBounds => new Bounds(transform.position, Vector3.one * localBounds.size.magnitude);

    public bool TryIntersect(Ray ray, float maxDistance, float margin, out float distance) =>
        HuntModelUtility.IntersectLocalBounds(transform, localBounds, ray, maxDistance, margin, out distance);

    public void OnTorpedoHit()
    {
        HuntGameManager.Report(HuntGameManager.ScoreEvent.SubmarineDestroyed);
        HuntUnderwaterExplosion.Play(transform.position, Settings.length * 0.8f * Settings.submarineExplosionScale,
                                     explosionColor);
        HuntAudio.Instance?.PlaySubmarineDestroyed(transform.position);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        TorpedoImpact.Unregister(this);
        if (graph.IsValid())
        {
            graph.Destroy();
        }

        Despawned?.Invoke(this);
    }
}
