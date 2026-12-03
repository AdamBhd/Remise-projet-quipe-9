using System;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Pose de la borne dans la pièce réelle (réalité mixte). La borne suit le point du sol visé par la manette droite
/// (ou par le regard, sans manette), façade tournée vers le joueur ; le joystick droit la fait pivoter.
/// Son empreinte au sol est verte si l'emplacement est libre, rouge s'il touche un obstacle réel (mur, meuble :
/// voir ARObstacleColliders) ou le joueur lui-même. Le bouton A la pose, uniquement sur un emplacement libre.
/// À placer sur la racine de la borne (avec CabinetPlacer) ; activé par HubSetup.
/// </summary>
public class ARCabinetPlacement : MonoBehaviour
{
    [SerializeField] private CabinetPlacer placer;

    [Tooltip("XR Origin du joueur (trouvé automatiquement si vide)")]
    [SerializeField] private XROrigin xrOrigin;

    [Tooltip("Obstacles réels de la pièce (sans : tout emplacement est libre)")]
    [SerializeField] private ARObstacleColliders obstacles;

    [Tooltip("Volume de la borne (son BoxCollider) : son empreinte est testée contre les obstacles")]
    [SerializeField] private BoxCollider body;

    [Tooltip("Matériau transparent de l'empreinte au sol et du rayon (URP Unlit, Transparent)")]
    [SerializeField] private Material guideMaterial;

    [Header("Visée")]
    [Tooltip("Distance max du point visé, en mètres")]
    [SerializeField] private float maxDistance = 6f;

    [Tooltip("Vitesse de rotation au joystick, en degrés par seconde")]
    [SerializeField] private float rotateSpeed = 90f;

    [Header("Emplacement libre")]
    [Tooltip("Hauteur ignorée au bas de la borne, en mètres : le sol scanné n'est pas parfaitement plat")]
    [SerializeField] private float floorClearance = 0.05f;

    [Tooltip("Marge entre la borne et le joueur, en mètres")]
    [SerializeField] private float playerClearance = 0.25f;

    [SerializeField] private Color freeColor = new Color(0.45f, 1f, 0.9f, 0.45f);
    [SerializeField] private Color blockedColor = new Color(1f, 0.35f, 0.3f, 0.45f);

    [Header("Entrées")]
    [Tooltip("Pose de la borne : bouton A. Sans binding, les bindings par défaut sont utilisés.")]
    [SerializeField] private InputAction placeAction = new InputAction("Place", InputActionType.Button);

    [Tooltip("Rotation de la borne : joystick droit. Sans binding, les bindings par défaut sont utilisés.")]
    [SerializeField] private InputAction rotateAction = new InputAction("Turn", InputActionType.Value, expectedControlType: "Vector2");

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    // Pose de la manette droite dans l'espace de suivi : rayon de visée (aim) si le profil le fournit, sinon prise (grip)
    private readonly InputAction aimPosition = new InputAction("AimPosition", binding: "<XRController>{RightHand}/pointerPosition");
    private readonly InputAction aimRotation = new InputAction("AimRotation", binding: "<XRController>{RightHand}/pointerRotation");
    private readonly InputAction gripPosition = new InputAction("GripPosition", binding: "<XRController>{RightHand}/devicePosition");
    private readonly InputAction gripRotation = new InputAction("GripRotation", binding: "<XRController>{RightHand}/deviceRotation");
    private readonly InputAction controllerTracked = new InputAction("Tracked", binding: "<XRController>{RightHand}/isTracked");

    /// <summary>La borne a été posée sur un emplacement libre.</summary>
    public event Action Placed;

    /// <summary>Vrai si l'emplacement visé est libre.</summary>
    public bool IsFree { get; private set; } = true;

    private GameObject footprint;
    private Material footprintMaterial;
    private LineRenderer ray;
    private Material rayMaterial;
    private float yawOffset;
    private Vector3 lastTarget;
    private bool hasTarget;

    private InputAction[] PoseActions => new[] { aimPosition, aimRotation, gripPosition, gripRotation, controllerTracked };

    private void Awake()
    {
        if (placer == null) placer = GetComponent<CabinetPlacer>();
        if (body == null) body = GetComponent<BoxCollider>();
        if (xrOrigin == null) xrOrigin = FindAnyObjectByType<XROrigin>();
        placeAction = ArcadeInputBindings.OrDefault(placeAction, ArcadeInputBindings.CreatePlaceAction);
        rotateAction = ArcadeInputBindings.OrDefault(rotateAction, ArcadeInputBindings.CreateTurnAction);
        CreateGuides();
    }

    private void OnEnable()
    {
        placeAction.Enable();
        rotateAction.Enable();
        foreach (InputAction action in PoseActions) action.Enable();
        yawOffset = 0f;
        hasTarget = false;
        if (placer != null) placer.SetVisible(true);
        ShowGuides(true);
    }

    private void OnDisable()
    {
        placeAction.Disable();
        rotateAction.Disable();
        foreach (InputAction action in PoseActions) action.Disable();
        ShowGuides(false);
    }

    private void OnDestroy()
    {
        foreach (InputAction action in PoseActions) action.Dispose();
        if (ray != null) Destroy(ray.gameObject);
        Destroy(footprintMaterial);
        Destroy(rayMaterial);
    }

    private void Update()
    {
        if (xrOrigin == null || xrOrigin.Camera == null || body == null) return;

        Transform head = xrOrigin.Camera.transform;
        Vector3 up = xrOrigin.transform.up;
        GetAimRay(head, out Vector3 origin, out Vector3 direction);

        // Point visé sur le sol réel, à la hauteur du XR Origin (mode de suivi Floor)
        var floor = new Plane(up, xrOrigin.transform.position);
        if (floor.Raycast(new Ray(origin, direction), out float distance) && distance <= maxDistance)
        {
            lastTarget = origin + direction * distance;
            hasTarget = true;
        }
        else if (!hasTarget)
        {
            // Visée au-dessus de l'horizon dès le départ : la borne attend devant le joueur
            lastTarget = floor.ClosestPointOnPlane(head.position + Vector3.ProjectOnPlane(head.forward, up).normalized * 1.5f);
            hasTarget = true;
        }

        yawOffset += rotateAction.ReadValue<Vector2>().x * rotateSpeed * Time.deltaTime;

        // Façade face au joueur : l'axe Z de la borne s'éloigne de lui
        Vector3 away = Vector3.ProjectOnPlane(lastTarget - head.position, up);
        if (away.sqrMagnitude < 0.01f) away = Vector3.ProjectOnPlane(head.forward, up);
        Quaternion rotation = Quaternion.AngleAxis(yawOffset, up) * Quaternion.LookRotation(away.normalized, up);

        // Le point visé est le centre de l'empreinte au sol de la borne
        Vector3 footprintCenter = new Vector3(body.center.x, 0f, body.center.z);
        Vector3 position = lastTarget - rotation * footprintCenter;
        placer.Place(position, rotation, false);

        IsFree = CheckFree(head);
        footprintMaterial.SetColor(BaseColorId, IsFree ? freeColor : blockedColor);
        rayMaterial.SetColor(BaseColorId, IsFree ? freeColor : blockedColor);
        ray.SetPosition(0, origin);
        ray.SetPosition(1, lastTarget);

        if (IsFree && placeAction.WasPressedThisFrame())
        {
            placer.Place(position, rotation, true);
            enabled = false;
            Placed?.Invoke();
        }
    }

    // Rayon de la manette droite ; sans manette suivie (mains, éditeur au clavier), celui du regard
    private void GetAimRay(Transform head, out Vector3 origin, out Vector3 direction)
    {
        Transform space = xrOrigin.CameraFloorOffsetObject != null ? xrOrigin.CameraFloorOffsetObject.transform : xrOrigin.transform;
        bool tracked = controllerTracked.controls.Count > 0 && controllerTracked.ReadValue<float>() > 0.5f;
        if (tracked)
        {
            bool hasAim = aimRotation.controls.Count > 0;
            Vector3 localPosition = (hasAim ? aimPosition : gripPosition).ReadValue<Vector3>();
            Quaternion localRotation = (hasAim ? aimRotation : gripRotation).ReadValue<Quaternion>();
            if (localRotation != new Quaternion(0f, 0f, 0f, 0f))
            {
                origin = space.TransformPoint(localPosition);
                direction = space.rotation * localRotation * Vector3.forward;
                return;
            }
        }

        origin = head.position;
        direction = head.forward;
    }

    // Libre : ni obstacle réel dans le volume de la borne (sauf au ras du sol), ni joueur sur son empreinte
    private bool CheckFree(Transform head)
    {
        Vector3 size = body.size;
        Vector3 center = body.center + Vector3.up * (floorClearance * 0.5f);
        Vector3 halfExtents = new Vector3(size.x, Mathf.Max(0.01f, size.y - floorClearance), size.z) * 0.5f;
        if (obstacles != null && obstacles.Overlaps(transform.TransformPoint(center), halfExtents, transform.rotation)) return false;

        Vector3 headLocal = transform.InverseTransformPoint(head.position) - body.center;
        return Mathf.Abs(headLocal.x) > size.x * 0.5f + playerClearance || Mathf.Abs(headLocal.z) > size.z * 0.5f + playerClearance;
    }

    private void CreateGuides()
    {
        if (guideMaterial == null)
        {
            Debug.LogError("Pose de la borne : le matériau de l'empreinte au sol n'est pas assigné.", this);
            enabled = false;
            return;
        }

        // Empreinte au sol, enfant de la borne : un rectangle de la taille de sa base, juste au-dessus du sol
        footprint = new GameObject("Empreinte au sol", typeof(MeshFilter), typeof(MeshRenderer));
        footprint.transform.SetParent(transform, false);
        Vector3 c = body != null ? body.center : Vector3.zero;
        Vector2 h = body != null ? new Vector2(body.size.x, body.size.z) * 0.5f : new Vector2(0.4f, 0.4f);
        var mesh = new Mesh
        {
            name = "Empreinte de la borne",
            vertices = new[]
            {
                new Vector3(c.x - h.x, 0.01f, c.z - h.y), new Vector3(c.x - h.x, 0.01f, c.z + h.y),
                new Vector3(c.x + h.x, 0.01f, c.z + h.y), new Vector3(c.x + h.x, 0.01f, c.z - h.y)
            },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        footprint.GetComponent<MeshFilter>().sharedMesh = mesh;
        footprintMaterial = new Material(guideMaterial) { name = "Empreinte de la borne" };
        var footprintRenderer = footprint.GetComponent<MeshRenderer>();
        footprintRenderer.sharedMaterial = footprintMaterial;
        footprintRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Rayon de la manette au point visé, dans le monde (pas enfant de la borne)
        ray = new GameObject("Rayon de pose de la borne", typeof(LineRenderer)).GetComponent<LineRenderer>();
        ray.useWorldSpace = true;
        ray.positionCount = 2;
        ray.widthMultiplier = 0.006f;
        ray.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rayMaterial = new Material(guideMaterial) { name = "Rayon de pose de la borne" };
        ray.sharedMaterial = rayMaterial;

        ShowGuides(false);
    }

    private void ShowGuides(bool visible)
    {
        if (footprint != null) footprint.SetActive(visible);
        if (ray != null) ray.gameObject.SetActive(visible);
    }
}
