using UnityEngine;

/// <summary>
/// Obstacle de Sea Wolf Escape, placé par EscapeObstacleSpawner : n'importe où en largeur dans le canyon, à la surface
/// (bateaux, mines flottantes, tornades) ou au fond du plongeon (ancien sous-marin, mines à chaîne, anguilles) ; la
/// grosse mine de surface ancrée au fond par une chaîne occupe les deux niveaux (mine en surface, chaîne en plongée).
/// Le gros bateau en travers, blindé sur les flancs, est aussi large que le canyon : il barre toute la surface.
/// Origine de l'objet : centre du niveau occupé (hauteur du sous-marin à ce niveau), au milieu de sa largeur et de sa
/// longueur. Il recule avec le décor ; tout contact avec le sous-marin met fin à la partie (pas de points de vie) ;
/// une tornade, elle, l'emporte dans les airs. Un obstacle destructible (mines) est détruit par une torpille ; sur un
/// obstacle indestructible (bateaux, ancien sous-marin, anguille), la torpille explose sans effet, et elle traverse
/// la tornade. Les obstacles de surface s'esquivent aussi en plongeant dessous. Le sous-marin en fusée (bidon
/// d'huile) pulvérise tout ce qu'il touche (Smash).
/// L'obstacle porte des colliders en trigger (sans Rigidbody) : le sous-marin et les torpilles, cinématiques, les détectent.
/// </summary>
public class EscapeObstacle : MonoBehaviour
{
    [Tooltip("Détruit par une torpille (mines) ; sinon la torpille explose contre l'obstacle")]
    [SerializeField] private bool destructible;

    [Tooltip("Disparaît dans l'explosion quand le sous-marin le heurte (mine de contact)")]
    [SerializeField] private bool explodesOnContact;

    [Tooltip("Emporte le sous-marin dans les airs au lieu de le détruire (tornade)")]
    [SerializeField] private bool capturesSubmarine;

    [Tooltip("Arrête les torpilles (elles explosent contre lui) ; sinon elles le traversent (tornade)")]
    [SerializeField] private bool stopsTorpedoes = true;

    [Tooltip("Électrocute le sous-marin au contact (anguille) : il tremble dans les arcs électriques avant d'exploser")]
    [SerializeField] private bool electrocutes;

    [Tooltip("Point où l'obstacle explose (la mine d'une mine à chaîne) ; vide : son origine")]
    [SerializeField] private Transform explosionPoint;

    [Header("Encombrement")]
    [Tooltip("Largeur occupée, en mètres (celle de ses colliders) : le générateur laisse toujours un passage à côté")]
    [SerializeField, Min(0.5f)] private float width = 2f;

    [Tooltip("Niveaux occupés vers le haut à partir du niveau de placement")]
    [SerializeField, Range(1, 2)] private int heightLevels = 1;

    [Tooltip("Unités de longueur occupées (1 pour les obstacles actuels)")]
    [SerializeField, Range(1, 6)] private int lengthUnits = 1;

    [Tooltip("Distance derrière la caméra où l'obstacle est retiré, une fois entièrement passé")]
    [SerializeField] private float despawnZ = -40f;

    private float halfLength;
    private bool destroyed;
    private bool anchored;

    private float prefabHalfLength = -1f;

    public bool Destructible => destructible;
    public bool CapturesSubmarine => capturesSubmarine;
    public bool StopsTorpedoes => stopsTorpedoes;
    public bool Electrocutes => electrocutes;

    /// <summary>Où l'obstacle explose : sa mine (mine à chaîne), sinon son origine.</summary>
    public Vector3 ExplosionPosition => explosionPoint != null ? explosionPoint.position : transform.position;
    public float Width => width;
    public int HeightLevels => heightLevels;
    public int LengthUnits => lengthUnits;

    /// <summary>
    /// Demi-longueur (m) de ses colliders le long de l'axe du canyon, depuis son origine. Lisible sur le prefab lui-même
    /// (calculée à partir des formes des colliders) : le générateur s'en sert pour les changements de niveau.
    /// </summary>
    public float HalfLength
    {
        get
        {
            if (prefabHalfLength >= 0f) return prefabHalfLength;
            float half = 0f;
            Matrix4x4 toRoot = transform.worldToLocalMatrix;
            foreach (Collider c in GetComponentsInChildren<Collider>(true))
            {
                Matrix4x4 m = toRoot * c.transform.localToWorldMatrix;
                Vector3 center;
                Vector3 extents;
                switch (c)
                {
                    case BoxCollider b: center = b.center; extents = b.size * 0.5f; break;
                    case SphereCollider s: center = s.center; extents = Vector3.one * s.radius; break;
                    case CapsuleCollider k:
                        center = k.center;
                        extents = Vector3.one * k.radius;
                        extents[k.direction] = Mathf.Max(k.radius, k.height * 0.5f);
                        break;
                    default: continue;
                }
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = center + Vector3.Scale(extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    half = Mathf.Max(half, Mathf.Abs(m.MultiplyPoint3x4(corner).z));
                }
            }
            prefabHalfLength = half;
            return half;
        }
    }

    private void Start()
    {
        foreach (Collider c in GetComponentsInChildren<Collider>()) halfLength = Mathf.Max(halfLength, c.bounds.max.z - transform.position.z);
    }

    private void Update()
    {
        EscapeGameFlow flow = EscapeGameFlow.Instance;
        if (flow == null) return;

        if (anchored) return;
        transform.position += Vector3.back * (flow.Scroller.Speed * Time.deltaTime);
        if (transform.position.z + halfLength < despawnZ) Destroy(gameObject);
    }

    /// <summary>Cesse de reculer avec le décor (tornade qui emporte le sous-marin : elle reste face à la caméra).</summary>
    public void Anchor() => anchored = true;

    /// <summary>Le sous-marin a heurté l'obstacle (fin de partie).</summary>
    public void HitBySubmarine()
    {
        if (explodesOnContact) gameObject.SetActive(false);
    }

    /// <summary>
    /// Percuté par le sous-marin en fusée (bidon d'huile) : pulvérisé quel qu'il soit, et compté comme obstacle détruit.
    /// </summary>
    public void Smash()
    {
        if (destroyed) return;
        destroyed = true;
        EscapeScore.AddDestroyedObstacle();
        EscapeEffects.Play(explodesOnContact ? EscapeEffects.Kind.MineDestroyed : EscapeEffects.Kind.ObstacleDestroyed, ExplosionPosition);
        Destroy(gameObject);
    }

    /// <summary>Impact de torpille. Renvoie true si l'obstacle a été détruit.</summary>
    public bool HitByTorpedo()
    {
        if (destroyed || !destructible) return false;
        destroyed = true;
        EscapeScore.AddDestroyedObstacle();
        EscapeEffects.Play(explodesOnContact ? EscapeEffects.Kind.MineDestroyed : EscapeEffects.Kind.ObstacleDestroyed, ExplosionPosition);
        Destroy(gameObject);
        return true;
    }
}
