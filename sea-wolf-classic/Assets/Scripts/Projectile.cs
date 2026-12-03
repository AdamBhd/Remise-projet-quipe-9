using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class Projectile : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private float speed = 12f;
    [SerializeField] private float destroyHeight = 4f;
    [Tooltip("Point de fin optionnel. S'il est assigné, le projectile est détruit à sa hauteur.")]
    [SerializeField] private Transform exitPoint;
    [SerializeField] private LayerMask hitLayers;

    [Header("Depth effect")]
    [SerializeField] private float firstSizeChangeDistance = 1.5f;
    [SerializeField] private float secondSizeChangeDistance = 3f;
    [SerializeField] private float nearSize = 1f;
    [SerializeField] private float middleSize = 0.7f;
    [SerializeField] private float farSize = 0.4f;

    private Rigidbody2D rb;
    private float? configuredExitY;
    private Vector3 initialPosition;
    private Vector3 initialScale;
    private Vector2 travelDirection;
    private int currentSizeStage = -1;

    public void ConfigureExitPoint(float exitY) => configuredExitY = exitY;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    private void Start()
    {
        // Mouvement vers l'avant selon l'orientation locale
        initialPosition = transform.position;
        initialScale = transform.localScale;
        travelDirection = transform.up;
        rb.linearVelocity = transform.up * speed;
        UpdateDepthScale(0f);
    }

    private void Update()
    {
        float distanceTravelled = Vector2.Dot((Vector2)transform.position - (Vector2)initialPosition, travelDirection);
        UpdateDepthScale(distanceTravelled);

        float exitY = configuredExitY ?? (exitPoint != null ? exitPoint.position.y : destroyHeight);
        if (transform.position.y >= exitY)
        {
            Destroy(gameObject);
        }
    }

    private void UpdateDepthScale(float distanceTravelled)
    {
        int sizeStage = distanceTravelled < firstSizeChangeDistance
            ? 0
            : distanceTravelled < secondSizeChangeDistance ? 1 : 2;

        if (sizeStage == currentSizeStage) return;

        currentSizeStage = sizeStage;
        float sizeMultiplier = sizeStage == 0 ? nearSize : sizeStage == 1 ? middleSize : farSize;
        transform.localScale = initialScale * sizeMultiplier;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        TargetShip targetShip = collision.GetComponentInParent<TargetShip>();
        bool isTargetLayer = ((1 << collision.gameObject.layer) & hitLayers) != 0;
        bool isParentTargetLayer = targetShip != null &&
                                   ((1 << targetShip.gameObject.layer) & hitLayers) != 0;

        if (targetShip != null && (isTargetLayer || isParentTargetLayer))
        {
            targetShip.OnHit();
            Destroy(gameObject);
            return;
        }

        TargetMine targetMine = collision.GetComponentInParent<TargetMine>();
        bool isMineLayer = ((1 << collision.gameObject.layer) & hitLayers) != 0;
        bool isParentMineLayer = targetMine != null &&
                                 ((1 << targetMine.gameObject.layer) & hitLayers) != 0;

        if (targetMine != null && (isMineLayer || isParentMineLayer))
        {
            targetMine.OnHit();
            Destroy(gameObject);
        }
    }
}