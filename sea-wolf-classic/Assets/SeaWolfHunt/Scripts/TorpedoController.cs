using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

/// <summary>
/// Tire une torpille dans la direction du laser bleu généré par HandsController.
/// </summary>
public class TorpedoController : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private GameObject torpedoPrefab;
    [Tooltip("Prefab ou modèle bubbles_5.glb utilisé comme effet derrière chaque torpille.")]
    [SerializeField] private GameObject bubbleEffectPrefab;
    [SerializeField] private LineRenderer handsControllerLaser;

    [Header("Tir")]
    [SerializeField, Min(0.01f)] private float fireRate = 0.5f;
    [SerializeField, Min(0f)] private float spawnOffset = 0.1f;
    [SerializeField, Min(0.01f)] private float torpedoSpeed = 12f;
    [SerializeField, Min(0.1f)] private float torpedoLifetime = 10f;
    [Tooltip("Réduction appliquée à l'échelle du modèle de la torpille.")]
    [SerializeField, Min(0.01f)] private float torpedoScale = 0.1275f;
    [Tooltip("Correction d'orientation du modèle. L'axe Z local est aligné avec le laser avant cette correction.")]
    [SerializeField] private Vector3 modelRotationOffset;

    [Header("Traînée de bulles (bubbles_5.glb)")]
    [Tooltip("Taille, décalage et animation de la traînée. L'alignement et l'échelle de l'asset sont calculés automatiquement.")]
    [SerializeField] private BubbleTrailEffect.Settings bubbleTrail = new BubbleTrailEffect.Settings();

    [Header("Haptique (main gauche)")]
    [SerializeField, Range(0f, 1f)] private float fireHapticAmplitude = 0.7f;
    [SerializeField, Min(0f)] private float fireHapticDuration = 0.15f;

    [Header("Entrées")]
    [SerializeField] private InputAction fireAction = new InputAction("Fire", InputActionType.Button);

    private float nextFireTime;

    private void Awake()
    {
        fireAction = ArcadeInputBindings.OrDefault(fireAction, ArcadeInputBindings.CreateLeftFireAction);
        FindHandsControllerLaser();
    }

    private void OnEnable() => fireAction.Enable();

    private void OnDisable() => fireAction.Disable();

    private void Update()
    {
        if (!HuntGameManager.CanFire ||
            !fireAction.WasPressedThisFrame() ||
            Time.time < nextFireTime ||
            !TryGetAim(out Vector3 origin, out Vector3 direction))
        {
            return;
        }

        if (Shoot(origin, direction))
        {
            nextFireTime = Time.time + fireRate;
            HuntAudio.Instance?.PlayTorpedoLaunch();
            HuntHaptics.Pulse(XRNode.LeftHand, fireHapticAmplitude, fireHapticDuration);
        }
    }

    private bool Shoot(Vector3 origin, Vector3 direction)
    {
        if (torpedoPrefab == null)
        {
            Debug.LogError($"{nameof(TorpedoController)} requires a Torpedo Prefab reference.", this);
            return false;
        }

        Vector3 spawnPosition = origin + direction * spawnOffset;
        Quaternion rotation = Quaternion.LookRotation(direction, Vector3.up) *
                              Quaternion.Euler(modelRotationOffset);
        GameObject torpedo = Instantiate(torpedoPrefab, spawnPosition, rotation);
        torpedo.transform.localScale *= torpedoScale;
        ClearMuzzle(torpedo.transform, origin, direction);
        AttachBubbleEffect(torpedo, direction);
        torpedo.AddComponent<TorpedoImpact>(); // détruit les sous-marins et missiles ennemis touchés

        if (torpedo.GetComponentInChildren<Projectile>() == null)
        {
            TorpedoFlight flight = torpedo.AddComponent<TorpedoFlight>();
            flight.Initialize(direction, torpedoSpeed, torpedoLifetime);
        }

        return true;
    }

    // La torpille apparaît entièrement devant le bout du canon : son arrière est au moins à spawnOffset de l'origine du
    // laser. Sans cela, sa moitié arrière traverserait le modèle du lanceur au moment du tir.
    private void ClearMuzzle(Transform torpedo, Vector3 origin, Vector3 direction)
    {
        Renderer[] renderers = torpedo.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return;
        }

        float rear = float.PositiveInfinity;
        foreach (Renderer renderer in renderers)
        {
            Bounds b = renderer.bounds;
            float center = Vector3.Dot(b.center - origin, direction);
            float half = Mathf.Abs(direction.x) * b.extents.x +
                         Mathf.Abs(direction.y) * b.extents.y +
                         Mathf.Abs(direction.z) * b.extents.z;
            rear = Mathf.Min(rear, center - half);
        }

        if (rear < spawnOffset)
        {
            torpedo.position += direction * (spawnOffset - rear);
        }
    }

    private void AttachBubbleEffect(GameObject torpedo, Vector3 direction)
    {
        if (bubbleEffectPrefab == null)
        {
            return;
        }

        BubbleTrailEffect.Create(bubbleEffectPrefab, torpedo.transform, direction, bubbleTrail);
    }

    private bool TryGetAim(out Vector3 origin, out Vector3 direction)
    {
        if ((handsControllerLaser == null || !handsControllerLaser.enabled) &&
            !FindHandsControllerLaser())
        {
            origin = default;
            direction = default;
            return false;
        }

        if (handsControllerLaser.positionCount < 2)
        {
            origin = default;
            direction = default;
            return false;
        }

        origin = handsControllerLaser.GetPosition(0);
        Vector3 laserEnd = handsControllerLaser.GetPosition(1);
        direction = laserEnd - origin;
        if (direction.sqrMagnitude < 0.0001f)
        {
            return false;
        }

        direction.Normalize();
        return true;
    }

    private bool FindHandsControllerLaser()
    {
        if (handsControllerLaser != null)
        {
            return handsControllerLaser.enabled;
        }

        LineRenderer[] lasers = FindObjectsByType<LineRenderer>(FindObjectsInactive.Include);
        foreach (LineRenderer laser in lasers)
        {
            if (laser.gameObject.name == "Torpedo Aim Laser")
            {
                handsControllerLaser = laser;
                return laser.enabled;
            }
        }

        return false;
    }

    private sealed class TorpedoFlight : MonoBehaviour
    {
        private Vector3 direction;
        private float speed;
        private float remainingLifetime;

        public void Initialize(Vector3 flightDirection, float flightSpeed, float lifetime)
        {
            direction = flightDirection;
            speed = flightSpeed;
            remainingLifetime = lifetime;
        }

        private void Update()
        {
            transform.position += direction * speed * Time.deltaTime;
            remainingLifetime -= Time.deltaTime;
            if (remainingLifetime <= 0f)
            {
                Destroy(gameObject);
            }
        }
    }
}
