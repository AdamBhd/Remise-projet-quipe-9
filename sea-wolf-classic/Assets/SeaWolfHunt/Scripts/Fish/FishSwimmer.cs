using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Fait nager un poisson en orbite autour du joueur, avec des variations douces de distance et de hauteur,
/// une inclinaison dans les virages et l'animation de nage jouée en boucle (sans AnimatorController).
/// </summary>
public class FishSwimmer : MonoBehaviour, ITorpedoTarget
{
    public FishSpecies Species { get; private set; }

    /// <summary>Vrai quand le poisson est harponné : il ne nage plus, son déplacement est piloté de l'extérieur.</summary>
    public bool IsCaptured { get; private set; }

    /// <summary>Fige la trajectoire de nage (l'animation continue de jouer).</summary>
    public void Capture() => IsCaptured = true;

    /// <summary>Vrai si le poisson peut encore esquiver (rare ou légendaire, pas encore esquivé, pas capturé).</summary>
    public bool CanEvade => !hasEvaded && !IsCaptured && Species != null && Species.CanEvade;

    /// <summary>
    /// Lance la manœuvre d'esquive : un peu plus vite, quelques changements de direction aléatoires, une seule fois.
    /// Sans effet si le poisson a déjà esquivé.
    /// </summary>
    public void Evade()
    {
        if (!CanEvade)
        {
            return;
        }

        hasEvaded = true;
        evadeTimeLeft = Species.evadeDuration;
        nextEvadeTurn = 0f;
        evadeDirection = Vector3.zero;
    }

    /// <summary>Appelé juste avant que le poisson soit détruit.</summary>
    public event Action<FishSwimmer> Despawned;

    [SerializeField, Tooltip("Inclinaison maximale (roulis) dans les virages, en degrés.")]
    private float maxBank = 25f;

    [SerializeField, Tooltip("Vitesse à laquelle le poisson s'oriente dans sa direction de nage.")]
    private float turnSharpness = 4f;

    private Transform center;
    private float angle;          // radians, 0 = +Z du centre
    private float baseRadius;
    private float baseHeight;
    private float speed;
    private float direction;      // +1 = sens horaire vu du dessus, -1 = anti-horaire
    private float noiseSeed;
    private Vector3 lastPosition;

    // Esquive (poissons rares et légendaires) : une seule fois, déplacement aléatoire ajouté à la trajectoire d'orbite
    private bool hasEvaded;
    private float evadeTimeLeft;
    private float nextEvadeTurn;
    private float evadeBoost = 1f;
    private Vector3 evadeDirection;
    private Vector3 evadeVelocity;
    private Vector3 evadeOffset;

    // Durée de vie (poissons rares et légendaires) : après Species.lifetime secondes, le poisson disparaît dès qu'il est hors champ
    private float age;
    private Renderer[] visibilityRenderers;

    private PlayableGraph graph;
    private AnimationClipPlayable clipPlayable;
    private double clipLength;

    /// <summary>Crée un poisson prêt à nager.</summary>
    public static FishSwimmer Spawn(FishSpecies species, Transform center, float angleDegrees,
                                    float radius, float height, float speed, bool clockwise)
    {
        GameObject root = new GameObject($"Fish_{species.displayName}");
        FishSwimmer fish = root.AddComponent<FishSwimmer>();
        fish.Species = species;
        fish.center = center;
        fish.angle = angleDegrees * Mathf.Deg2Rad;
        fish.baseRadius = radius;
        fish.baseHeight = height;
        fish.speed = speed;
        fish.direction = clockwise ? 1f : -1f;
        fish.noiseSeed = UnityEngine.Random.Range(0f, 1000f);

        root.transform.position = fish.ComputePosition(0f);
        GameObject model = fish.BuildModel();
        if (model == null)
        {
            Destroy(root);
            return null;
        }

        // Orientation initiale dans le sens de la nage.
        Vector3 ahead = fish.ComputePosition(0.1f) - root.transform.position;
        if (ahead.sqrMagnitude > 1e-6f)
        {
            root.transform.rotation = Quaternion.LookRotation(ahead, Vector3.up);
        }

        fish.lastPosition = root.transform.position;
        fish.StartSwimAnimation(model);
        TorpedoImpact.Register(fish);
        return fish;
    }

    /// <summary>Retire le poisson de la scène (ex. touché par une torpille).</summary>
    public void Despawn()
    {
        Destroy(gameObject);
    }

    /// <summary>Une torpille qui traverse la boîte englobante du poisson le tue (les poissons déjà harponnés sont ignorés).</summary>
    public bool TryIntersect(Ray ray, float maxDistance, float margin, out float distance)
    {
        distance = 0f;
        if (IsCaptured || !TryGetWorldBounds(out Bounds bounds))
        {
            return false;
        }

        bounds.Expand(margin * 2f);
        return bounds.IntersectRay(ray, out distance) && distance <= maxDistance;
    }

    /// <summary>Touché par une torpille : le poisson meurt, sans points, dans un nuage de sang dilué et quelques éclats.</summary>
    public void OnTorpedoHit()
    {
        if (IsCaptured)
        {
            return;
        }

        HuntUnderwaterExplosion.PlayFishDeath(transform.position, Species != null ? Species.length : 2.5f);
        Despawn();
    }

    private Renderer[] cachedRenderers;

    /// <summary>Boîte englobante monde du poisson (les poissons n'ont pas de collider).</summary>
    public bool TryGetWorldBounds(out Bounds bounds)
    {
        cachedRenderers ??= GetComponentsInChildren<Renderer>(true);
        return TryGetBounds(cachedRenderers, out bounds);
    }

    private GameObject BuildModel()
    {
        if (Species.prefab == null)
        {
            Debug.LogWarning($"FishSpecies « {Species.name} » n'a pas de prefab.", Species);
            return null;
        }

        GameObject model = Instantiate(Species.prefab, transform);
        model.name = Species.prefab.name;
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.Euler(Species.modelRotationOffset);

        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        cachedRenderers = renderers; // bornes de capture : modèle seul, sans la lueur
        foreach (Renderer r in renderers)
        {
            if (Species.materialOverride != null)
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    mats[i] = Species.materialOverride;
                }

                r.sharedMaterials = mats;
            }

            if (r is SkinnedMeshRenderer skinned)
            {
                skinned.updateWhenOffscreen = false;
            }
        }

        // Mise à l'échelle automatique : la plus grande dimension du modèle = longueur voulue.
        if (TryGetBounds(renderers, out Bounds bounds))
        {
            float size = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            if (size > 1e-4f)
            {
                model.transform.localScale *= Species.length / size;
            }

            // Recentrage : le centre du poisson sur le pivot (pour une rotation naturelle).
            if (TryGetBounds(renderers, out bounds))
            {
                model.transform.position += transform.position - bounds.center;
            }
        }

        FishBodyAnimator.Attach(model, Species, Mathf.Clamp(speed / Mathf.Max(0.01f, Species.speedRange.x), 0.75f, 2f));
        FishGlow.Attach(this, Species.rarity, Species.length);
        return model;
    }

    private void StartSwimAnimation(GameObject model)
    {
        if (Species.swimClip == null)
        {
            Animator existing = model.GetComponentInChildren<Animator>();
            if (existing == null || existing.runtimeAnimatorController == null)
            {
                Debug.LogWarning($"FishSpecies « {Species.name} » : aucun Swim Clip assigné, le poisson ne sera pas animé.", Species);
            }

            return;
        }

        Animator animator = model.GetComponentInChildren<Animator>();
        if (animator == null)
        {
            animator = model.AddComponent<Animator>();
        }

        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        clipPlayable = AnimationPlayableUtilities.PlayClip(animator, Species.swimClip, out graph);
        clipLength = Mathf.Max(0.01f, Species.swimClip.length);
        clipPlayable.SetTime(UnityEngine.Random.Range(0f, (float)clipLength)); // désynchronise les poissons
        float referenceSpeed = Mathf.Max(0.01f, Species.speedRange.x);
        clipPlayable.SetSpeed(Species.animationSpeed * Mathf.Clamp(speed / referenceSpeed, 0.75f, 2f));
    }

    private void Update()
    {
        if (IsCaptured)
        {
            LoopAnimation();
            return;
        }

        if (center == null)
        {
            return;
        }

        float dt = Time.deltaTime;
        age += dt;
        if (Species.HasLifetime && age >= Species.lifetime && IsOutOfView())
        {
            Despawn();
            return;
        }

        float radius = CurrentRadius(Time.time);
        UpdateEvade(dt);
        angle += direction * speed * evadeBoost / Mathf.Max(0.5f, radius) * dt;

        Vector3 position = ComputePosition(0f) + evadeOffset;
        transform.position = position;

        Vector3 velocity = dt > 0f ? (position - lastPosition) / dt : Vector3.zero;
        lastPosition = position;
        if (velocity.sqrMagnitude > 1e-4f)
        {
            // Inclinaison vers l'intérieur du virage.
            float bank = Mathf.Clamp(-direction * speed * speed / Mathf.Max(0.5f, radius) * 10f, -maxBank, maxBank);
            Quaternion target = Quaternion.LookRotation(velocity.normalized, Vector3.up) *
                                Quaternion.Euler(0f, 0f, bank);
            float sharpness = turnSharpness * (evadeTimeLeft > 0f ? 2.5f : 1f); // vire plus vivement en fuyant
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-sharpness * dt));
        }

        LoopAnimation();
    }

    /// <summary>Vrai si aucun élément du poisson (corps, lueur, traînée) n'est dans le champ de la caméra du joueur.</summary>
    private bool IsOutOfView()
    {
        Camera cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        if (cam == null)
        {
            return true;
        }

        visibilityRenderers = GetComponentsInChildren<Renderer>(true);
        Plane[] frustum = GeometryUtility.CalculateFrustumPlanes(cam);
        foreach (Renderer r in visibilityRenderers)
        {
            if (r != null && r.enabled && GeometryUtility.TestPlanesAABB(frustum, r.bounds))
            {
                return false;
            }
        }

        return true;
    }

    private void UpdateEvade(float dt)
    {
        bool evading = evadeTimeLeft > 0f;
        float targetBoost = evading ? Species.evadeSpeedMultiplier : 1f;
        evadeBoost = Mathf.Lerp(evadeBoost, targetBoost, 1f - Mathf.Exp(-6f * dt));

        if (graph.IsValid())
        {
            float referenceSpeed = Mathf.Max(0.01f, Species.speedRange.x);
            clipPlayable.SetSpeed(Species.animationSpeed * Mathf.Clamp(speed / referenceSpeed, 0.75f, 2f) * evadeBoost);
        }

        if (evading)
        {
            evadeTimeLeft -= dt;
            nextEvadeTurn -= dt;
            if (nextEvadeTurn <= 0f)
            {
                evadeDirection = PickEvadeDirection(evadeDirection);
                nextEvadeTurn = UnityEngine.Random.Range(0.2f, 0.4f);
            }

            evadeVelocity = Vector3.Lerp(evadeVelocity, evadeDirection * (speed * Species.evadeSpeedMultiplier),
                                         1f - Mathf.Exp(-8f * dt));
        }
        else
        {
            // Fin de l'esquive : le poisson ralentit puis retrouve doucement sa trajectoire d'orbite
            evadeVelocity = Vector3.Lerp(evadeVelocity, Vector3.zero, 1f - Mathf.Exp(-6f * dt));
            evadeOffset = Vector3.Lerp(evadeOffset, Vector3.zero, 1f - Mathf.Exp(-1.5f * dt));
        }

        evadeOffset = Vector3.ClampMagnitude(evadeOffset + evadeVelocity * dt, Species.evadeMaxOffset);
    }

    /// <summary>Nouvelle direction aléatoire, nettement différente de la précédente, surtout horizontale.</summary>
    private static Vector3 PickEvadeDirection(Vector3 previous)
    {
        float yaw = UnityEngine.Random.Range(0f, 360f);
        if (previous.sqrMagnitude > 1e-4f)
        {
            float previousYaw = Mathf.Atan2(previous.x, previous.z) * Mathf.Rad2Deg;
            float turn = UnityEngine.Random.Range(80f, 180f) * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
            yaw = previousYaw + turn;
        }

        Vector3 flat = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        return new Vector3(flat.x, UnityEngine.Random.Range(-0.4f, 0.4f), flat.z).normalized;
    }

    private void LoopAnimation()
    {
        if (graph.IsValid() && clipPlayable.GetTime() >= clipLength)
        {
            clipPlayable.SetTime(clipPlayable.GetTime() % clipLength);
        }
    }

    private float CurrentRadius(float time)
    {
        float wander = (Mathf.PerlinNoise(noiseSeed, time * 0.08f) - 0.5f) * 2f * Species.radiusWander;
        return Mathf.Max(1f, baseRadius + wander);
    }

    private Vector3 ComputePosition(float angleAhead)
    {
        float t = Time.time;
        float a = angle + direction * angleAhead;
        float r = CurrentRadius(t);
        float h = baseHeight + (Mathf.PerlinNoise(noiseSeed + 37f, t * 0.12f) - 0.5f) * 2f * Species.heightWander;
        Vector3 c = center.position;
        return new Vector3(c.x + Mathf.Sin(a) * r, c.y + h, c.z + Mathf.Cos(a) * r);
    }

    private static bool TryGetBounds(Renderer[] renderers, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (Renderer r in renderers)
        {
            if (r == null)
            {
                continue;
            }

            if (!found)
            {
                bounds = r.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }

        return found;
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
