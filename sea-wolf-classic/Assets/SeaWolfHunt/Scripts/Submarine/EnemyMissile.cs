using UnityEngine;

/// <summary>
/// Missile tiré par un sous-marin ennemi : file vers la tête du joueur (avec un léger guidage),
/// lui retire une vie s'il le touche, et peut être abattu par une torpille.
/// </summary>
public class EnemyMissile : MonoBehaviour, ITorpedoTarget
{
    [SerializeField, Tooltip("Distance à la tête du joueur en dessous de laquelle il est touché, en mètres.")]
    private float hitRadius = 0.6f;

    [SerializeField, Tooltip("Distance maximale parcourue avant autodestruction, en mètres.")]
    private float maxTravel = 60f;

    [SerializeField] private Color explosionColor = new Color(1f, 0.55f, 0.15f, 0.9f);

    private Vector3 direction;
    private float speed;
    private float homing;
    private float travelled;
    private Bounds localBounds;
    private SubmarineSettings settings;

    /// <summary>
    /// Lance une copie de « template » (objet inactif dont le modèle est aligné sur +Z).
    /// Vitesse, guidage, explosion et traînée viennent des réglages du sous-marin qui le tire.
    /// </summary>
    public static EnemyMissile Launch(GameObject template, Vector3 position, Vector3 direction, SubmarineSettings settings)
    {
        GameObject go = Instantiate(template, position, Quaternion.LookRotation(direction, Vector3.up));
        go.name = "Enemy Missile";
        go.SetActive(true);

        EnemyMissile missile = go.AddComponent<EnemyMissile>();
        missile.direction = direction.normalized;
        missile.settings = settings;
        missile.speed = settings.missileSpeed;
        missile.homing = settings.missileHoming;
        if (!HuntModelUtility.TryGetLocalBounds(go.transform, go.GetComponentsInChildren<Renderer>(), out missile.localBounds))
        {
            missile.localBounds = new Bounds(Vector3.zero, Vector3.one * 0.3f);
        }

        missile.AddTrail();
        TorpedoImpact.Register(missile);
        return missile;
    }

    // Mêmes bulles que les torpilles du joueur ; la traînée n'est pas enfant du missile (elle ne compte pas dans sa
    // boîte de touche) et se dissipe sur place quand il disparaît
    private void AddTrail()
    {
        BubbleTrailEffect.Create(settings.missileBubbleAsset, transform, direction, settings.missileBubbleTrail);
    }

    private void Update()
    {
        PlayerHealth player = PlayerHealth.Instance;
        Vector3 head = default;
        bool hasTarget = player != null && !player.IsDead && player.TryGetHead(out head);

        float dt = Time.deltaTime;
        if (hasTarget && homing > 0f)
        {
            Vector3 toHead = head - transform.position;
            if (toHead.sqrMagnitude > 1e-4f)
            {
                direction = Vector3.RotateTowards(direction, toHead.normalized, homing * Mathf.Deg2Rad * dt, 0f);
            }
        }

        Vector3 from = transform.position;
        Vector3 step = direction * (speed * dt);
        Vector3 to = from + step;
        transform.SetPositionAndRotation(to, Quaternion.LookRotation(direction, Vector3.up));
        travelled += step.magnitude;

        if (hasTarget && DistanceToSegment(head, from, to) <= hitRadius)
        {
            player.TakeDamage(1);
            HuntAudio.Instance?.PlayPlayerHit();
            Explode();
            return;
        }

        if (travelled >= maxTravel)
        {
            Destroy(gameObject);
        }
    }

    private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector3.Distance(point, a + ab * t);
    }

    public bool TryIntersect(Ray ray, float maxDistance, float margin, out float distance) =>
        HuntModelUtility.IntersectLocalBounds(transform, localBounds, ray, maxDistance, margin, out distance);

    public void OnTorpedoHit()
    {
        HuntGameManager.Report(HuntGameManager.ScoreEvent.MissileIntercepted);
        HuntAudio.Instance?.PlayMissileIntercepted(transform.position);
        Explode();
    }

    private void Explode()
    {
        HuntExplosion.Play(settings.missileExplosionPrefab, settings.missileExplosionScale, transform.position,
                           1.5f, explosionColor, 0.5f);
        Destroy(gameObject);
    }

    private void OnDestroy() => TorpedoImpact.Unregister(this);
}
