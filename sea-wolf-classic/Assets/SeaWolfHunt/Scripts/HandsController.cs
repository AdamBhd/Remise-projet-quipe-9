using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;
using InputAction = UnityEngine.InputSystem.InputAction;

/// <summary>
/// Attache le harpon au contrôleur droit et le lanceur de torpilles au contrôleur gauche,
/// puis affiche un laser de visée pour chaque arme en VR.
/// Le contrôleur peut être assigné dans l'Inspector ; sinon il est recherché dans la hiérarchie XR.
/// </summary>
public class HandsController : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private Transform harpoon;
    [SerializeField] private Transform rightController;
    [SerializeField] private Transform torpedoLauncher;
    [SerializeField] private Transform leftController;
    [SerializeField] private Transform trackingSpace;
    [SerializeField] private LineRenderer aimLaser;
    [SerializeField] private LineRenderer torpedoAimLaser;

    [Header("Confort de visée")]
    [Tooltip("Vise le long de la pose « aim » (pointeur) des contrôleurs, celle des rayons des menus du Meta Quest : " +
             "elle est déjà inclinée pour que le poignet reste droit. Décoché, ou si le casque n'en fournit pas, la visée " +
             "suit la pose de la poignée abaissée de « Inclinaison vers le bas » ci-dessous.")]
    [SerializeField] private bool useAimPose = true;
    [Tooltip("Correction d'inclinaison ajoutée à la pose « aim » (degrés, positif = vers le bas), pour affiner le confort.")]
    [SerializeField, Range(-30f, 30f)] private float aimPoseExtraPitch = 0f;

    [Header("Position et orientation")]
    [Tooltip("Décalage du harpon exprimé dans l'espace local du contrôleur.")]
    [SerializeField] private Vector3 controllerLocalPosition = new Vector3(0f, 0f, 0.1f);
    [Tooltip("Axe local du modèle du harpon qui doit pointer vers l'avant.")]
    [SerializeField] private Vector3 harpoonAimAxis = Vector3.forward;
    [Tooltip("Inclinaison vers le bas par rapport à la direction du controller.")]
    [SerializeField, Range(0f, 30f)] private float downwardAimAngle = 10f;
    [Tooltip("Décalage du lanceur de torpilles exprimé dans l'espace local du contrôleur gauche. " +
             "Le décalage vertical négatif centre le modèle sur la main.")]
    [SerializeField] private Vector3 torpedoControllerLocalPosition = new Vector3(0f, -0.1f, 0.1f);
    [Tooltip("Axe local du lanceur de torpilles qui doit pointer vers l'avant.")]
    [SerializeField] private Vector3 torpedoAimAxis = Vector3.forward;
    [Tooltip("Inclinaison vers le bas par rapport à la direction du contrôleur gauche.")]
    [SerializeField, Range(0f, 30f)] private float torpedoDownwardAimAngle = 10f;

    [Header("Trait du harpon")]
    [Tooltip("Nœud du modèle sur lequel le laser et le tir sont alignés (axe le plus long de son maillage).")]
    [SerializeField] private string boltNodeName = "Cylinder.004_Low";

    [Tooltip("Recul (en mètres) du point de départ du laser et de la chaîne le long du trait, pour combler l'espace avec le harpon.")]
    [SerializeField, Min(0f)] private float boltStartInset = 0.1f;

    [Header("Laser")]
    [SerializeField, Min(0.1f)] private float laserLength = 10f;
    [SerializeField, Min(0.0001f)] private float laserWidth = 0.01f;
    [SerializeField] private Color laserColor = Color.red;
    [SerializeField] private Color torpedoLaserColor = new Color(0f, 0.05f, 0.35f, 1f);

    private GameObject generatedLaserObject;
    private GameObject generatedHarpoonObject;
    private GameObject generatedTorpedoLauncherObject;
    private GameObject generatedTorpedoLaserObject;
    private Material generatedLaserMaterial;
    private Material generatedTorpedoLaserMaterial;
    private InputDevice rightControllerDevice;
    private InputDevice leftControllerDevice;
    private readonly InputAction rightAimRotation = new InputAction("RightAimRotation", binding: "<XRController>{RightHand}/pointerRotation");
    private readonly InputAction leftAimRotation = new InputAction("LeftAimRotation", binding: "<XRController>{LeftHand}/pointerRotation");
    private Vector3 harpoonLocalVisualCenter;
    private bool hasHarpoonVisualCenter;
    // Avant et direction du trait, exprimés dans le repère du harpon (valables même quand le trait est détaché).
    private Vector3 boltFrontLocal;
    private Vector3 boltDirectionLocal;
    private bool hasBoltAim;
    private Vector3 harpoonLocalMuzzle;
    private Vector3 harpoonMuzzlePosition;
    private Vector3 harpoonMuzzleDirection;
    private bool hasHarpoonMuzzle;
    private Vector3 torpedoLauncherLocalVisualCenter;
    private bool hasTorpedoLauncherVisualCenter;
    private Vector3 torpedoLauncherLocalMuzzle;
    private bool hasTorpedoLauncherMuzzle;

    /// <summary>Objet du harpon (instance de scène), dont HarpoonController détache la pointe.</summary>
    public Transform Harpoon => harpoon;

    /// <summary>
    /// Bout avant du harpon et direction de visée (la même que le laser rouge), mis à jour à chaque frame.
    /// Retourne false si la main droite n'est pas suivie.
    /// </summary>
    public bool TryGetHarpoonMuzzle(out Vector3 position, out Vector3 direction)
    {
        position = harpoonMuzzlePosition;
        direction = harpoonMuzzleDirection;
        return hasHarpoonMuzzle;
    }

    private void Awake()
    {
        if (harpoon == null)
        {
            Debug.LogError($"{nameof(HandsController)} requires a Harpoon reference.", this);
        }
        else if (!harpoon.gameObject.scene.IsValid())
        {
            generatedHarpoonObject = Instantiate(harpoon.gameObject);
            generatedHarpoonObject.name = "Harpoon (Runtime)";
            harpoon = generatedHarpoonObject.transform;
        }

        if (torpedoLauncher != null && !torpedoLauncher.gameObject.scene.IsValid())
        {
            generatedTorpedoLauncherObject = Instantiate(torpedoLauncher.gameObject);
            generatedTorpedoLauncherObject.name = "Torpedo Launcher (Runtime)";
            torpedoLauncher = generatedTorpedoLauncherObject.transform;
        }

        if (trackingSpace == null)
        {
            XROrigin origin = FindAnyObjectByType<XROrigin>(FindObjectsInactive.Include);
            if (origin != null)
            {
                trackingSpace = origin.CameraFloorOffsetObject != null
                    ? origin.CameraFloorOffsetObject.transform
                    : origin.transform;
            }
        }

        CacheHarpoonVisualCenter();
        CacheBoltAxis();
        CacheTorpedoLauncherVisualCenter();
        EnsureLaser();
        EnsureTorpedoLaser();
    }

    private void OnEnable()
    {
        rightAimRotation.Enable();
        leftAimRotation.Enable();

        if (aimLaser != null)
        {
            aimLaser.enabled = false;
        }

        if (torpedoAimLaser != null)
        {
            torpedoAimLaser.enabled = false;
        }
    }

    private void OnDisable()
    {
        rightAimRotation.Disable();
        leftAimRotation.Disable();
    }

    // Direction de visée d'une main : pose « aim » du contrôleur (comme les rayons des menus Quest) si disponible,
    // sinon pose de la poignée abaissée de fallbackDownwardAngle.
    private Vector3 GetAimDirection(InputAction aimRotation, Quaternion gripRotation, float fallbackDownwardAngle)
    {
        if (useAimPose && aimRotation.controls.Count > 0)
        {
            Quaternion aim = aimRotation.ReadValue<Quaternion>();
            float norm = aim.x * aim.x + aim.y * aim.y + aim.z * aim.z + aim.w * aim.w;
            if (norm > 0.5f)
            {
                Quaternion world = trackingSpace != null ? trackingSpace.rotation * aim : aim;
                return world * (Quaternion.Euler(aimPoseExtraPitch, 0f, 0f) * Vector3.forward);
            }
        }

        return gripRotation * (Quaternion.Euler(fallbackDownwardAngle, 0f, 0f) * Vector3.forward);
    }

    private void LateUpdate()
    {
        UpdateHarpoon();
        UpdateTorpedoLauncher();
    }

    private void UpdateHarpoon()
    {
        if (harpoon == null ||
            !TryGetControllerPose(
                XRNode.RightHand,
                InputDeviceCharacteristics.Right,
                rightController,
                ref rightControllerDevice,
                out Vector3 controllerPosition,
                out Quaternion controllerRotation))
        {
            hasHarpoonMuzzle = false;
            SetLaserVisible(false);
            return;
        }

        Vector3 direction = GetAimDirection(rightAimRotation, controllerRotation, downwardAimAngle);
        if (direction.sqrMagnitude < 0.0001f)
        {
            hasHarpoonMuzzle = false;
            SetLaserVisible(false);
            return;
        }

        direction.Normalize();

        Vector3 localAxis = harpoonAimAxis.sqrMagnitude < 0.0001f
            ? Vector3.forward
            : harpoonAimAxis.normalized;
        Quaternion currentRotation = harpoon.rotation;
        Vector3 currentAimAxis = currentRotation * localAxis;
        Quaternion targetRotation = Quaternion.FromToRotation(currentAimAxis, direction) * currentRotation;
        Vector3 targetVisualCenter = controllerPosition + controllerRotation * controllerLocalPosition;

        harpoon.rotation = targetRotation;
        harpoon.position = hasHarpoonVisualCenter
            ? targetVisualCenter - targetRotation * harpoonLocalVisualCenter
            : targetVisualCenter;

        Vector3 laserOrigin = targetVisualCenter;
        Vector3 laserDirection = direction;
        harpoonMuzzlePosition = hasHarpoonVisualCenter
            ? harpoon.TransformPoint(harpoonLocalMuzzle)
            : targetVisualCenter;

        // Laser et tir alignés sur l'axe du trait (Cylinder.004_Low), de son extrémité avant.
        if (hasBoltAim && TryGetBoltAim(out Vector3 boltFront, out Vector3 boltDirection))
        {
            laserOrigin = boltFront - boltDirection * boltStartInset;
            laserDirection = boltDirection;
            harpoonMuzzlePosition = laserOrigin;
        }

        harpoonMuzzleDirection = laserDirection;
        hasHarpoonMuzzle = true;

        UpdateLaser(laserOrigin, laserDirection);
    }

    private void CacheBoltAxis()
    {
        if (harpoon == null)
        {
            return;
        }

        foreach (Transform t in harpoon.GetComponentsInChildren<Transform>(true))
        {
            if (t.name != boltNodeName)
            {
                continue;
            }

            Mesh mesh = null;
            MeshFilter filter = t.GetComponent<MeshFilter>();
            if (filter != null)
            {
                mesh = filter.sharedMesh;
            }
            else
            {
                SkinnedMeshRenderer skinned = t.GetComponent<SkinnedMeshRenderer>();
                mesh = skinned != null ? skinned.sharedMesh : null;
            }

            if (mesh == null)
            {
                return;
            }

            Bounds b = mesh.bounds;
            Vector3 e = b.extents;
            int axis = e.x >= e.y && e.x >= e.z ? 0 : e.y >= e.z ? 1 : 2;
            Vector3 localAxis = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
            Vector3 direction = harpoon.InverseTransformDirection(t.TransformDirection(localAxis)).normalized;

            Vector3 aimAxis = harpoonAimAxis.sqrMagnitude < 0.0001f ? Vector3.forward : harpoonAimAxis.normalized;
            float sign = Vector3.Dot(direction, aimAxis) >= 0f ? 1f : -1f;
            boltDirectionLocal = direction * sign;
            boltFrontLocal = harpoon.InverseTransformPoint(t.TransformPoint(b.center + localAxis * (e[axis] * sign)));
            hasBoltAim = true;
            return;
        }

        Debug.LogWarning($"{nameof(HandsController)} : nœud « {boltNodeName} » introuvable dans le harpon, " +
                         "le laser reste aligné sur le contrôleur.", this);
    }

    private bool TryGetBoltAim(out Vector3 front, out Vector3 direction)
    {
        front = harpoon.TransformPoint(boltFrontLocal);
        direction = harpoon.TransformDirection(boltDirectionLocal).normalized;
        return true;
    }

    private void UpdateTorpedoLauncher()
    {
        if (torpedoLauncher == null ||
            !TryGetControllerPose(
                XRNode.LeftHand,
                InputDeviceCharacteristics.Left,
                leftController,
                ref leftControllerDevice,
                out Vector3 controllerPosition,
                out Quaternion controllerRotation))
        {
            SetTorpedoLaserVisible(false);
            return;
        }

        Vector3 direction = GetAimDirection(leftAimRotation, controllerRotation, torpedoDownwardAimAngle);
        if (direction.sqrMagnitude < 0.0001f)
        {
            SetTorpedoLaserVisible(false);
            return;
        }

        direction.Normalize();

        Vector3 localAxis = torpedoAimAxis.sqrMagnitude < 0.0001f
            ? Vector3.forward
            : torpedoAimAxis.normalized;
        Quaternion currentRotation = torpedoLauncher.rotation;
        Vector3 currentAimAxis = currentRotation * localAxis;
        Quaternion targetRotation = Quaternion.FromToRotation(currentAimAxis, direction) * currentRotation;
        Vector3 targetVisualCenter = controllerPosition +
                                    controllerRotation * torpedoControllerLocalPosition;

        torpedoLauncher.rotation = targetRotation;
        torpedoLauncher.position = hasTorpedoLauncherVisualCenter
            ? targetVisualCenter - targetRotation * torpedoLauncherLocalVisualCenter
            : targetVisualCenter;

        // Le laser, et donc la torpille (TorpedoController), partent du bout du canon
        Vector3 laserOrigin = hasTorpedoLauncherMuzzle
            ? torpedoLauncher.TransformPoint(torpedoLauncherLocalMuzzle)
            : hasTorpedoLauncherVisualCenter
                ? torpedoLauncher.TransformPoint(torpedoLauncherLocalVisualCenter)
                : torpedoLauncher.position;
        UpdateTorpedoLaser(laserOrigin, direction);
    }

    private void CacheHarpoonVisualCenter()
    {
        if (harpoon == null)
        {
            return;
        }

        Renderer[] renderers = harpoon.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return;
        }

        Bounds bounds = new Bounds();
        bool hasBounds = false;
        foreach (Renderer renderer in renderers)
        {
            Bounds rendererBounds = renderer.bounds;
            Vector3 min = rendererBounds.min;
            Vector3 max = rendererBounds.max;
            Vector3[] corners =
            {
                new Vector3(min.x, min.y, min.z),
                new Vector3(min.x, min.y, max.z),
                new Vector3(min.x, max.y, min.z),
                new Vector3(min.x, max.y, max.z),
                new Vector3(max.x, min.y, min.z),
                new Vector3(max.x, min.y, max.z),
                new Vector3(max.x, max.y, min.z),
                new Vector3(max.x, max.y, max.z)
            };

            foreach (Vector3 corner in corners)
            {
                Vector3 localCorner = harpoon.InverseTransformPoint(corner);
                if (!hasBounds)
                {
                    bounds = new Bounds(localCorner, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(localCorner);
                }
            }
        }

        if (hasBounds)
        {
            harpoonLocalVisualCenter = bounds.center;
            hasHarpoonVisualCenter = true;

            // Bout avant : centre + demi-étendue de la boîte le long de l'axe de visée.
            Vector3 axis = harpoonAimAxis.sqrMagnitude < 0.0001f ? Vector3.forward : harpoonAimAxis.normalized;
            float halfLength = Mathf.Abs(axis.x) * bounds.extents.x +
                               Mathf.Abs(axis.y) * bounds.extents.y +
                               Mathf.Abs(axis.z) * bounds.extents.z;
            harpoonLocalMuzzle = bounds.center + axis * halfLength;
        }
    }

    private void CacheTorpedoLauncherVisualCenter()
    {
        if (torpedoLauncher == null)
        {
            return;
        }

        Renderer[] renderers = torpedoLauncher.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return;
        }

        Bounds bounds = new Bounds();
        bool hasBounds = false;
        foreach (Renderer renderer in renderers)
        {
            Bounds rendererBounds = renderer.bounds;
            Vector3 min = rendererBounds.min;
            Vector3 max = rendererBounds.max;
            Vector3[] corners =
            {
                new Vector3(min.x, min.y, min.z),
                new Vector3(min.x, min.y, max.z),
                new Vector3(min.x, max.y, min.z),
                new Vector3(min.x, max.y, max.z),
                new Vector3(max.x, min.y, min.z),
                new Vector3(max.x, min.y, max.z),
                new Vector3(max.x, max.y, min.z),
                new Vector3(max.x, max.y, max.z)
            };

            foreach (Vector3 corner in corners)
            {
                Vector3 localCorner = torpedoLauncher.InverseTransformPoint(corner);
                if (!hasBounds)
                {
                    bounds = new Bounds(localCorner, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(localCorner);
                }
            }
        }

        if (hasBounds)
        {
            torpedoLauncherLocalVisualCenter = bounds.center;
            hasTorpedoLauncherVisualCenter = true;
            CacheTorpedoLauncherMuzzle();
        }
    }

    // Bout du canon : point le plus avancé du modèle le long de l'axe de visée, mesuré sur les boîtes de maillage
    // (pas sur les boîtes monde des renderers, trop grandes dès que le lanceur est incliné). Le laser et les torpilles
    // en partent : elles ne traversent plus le modèle.
    private void CacheTorpedoLauncherMuzzle()
    {
        Vector3 axis = torpedoAimAxis.sqrMagnitude < 0.0001f ? Vector3.forward : torpedoAimAxis.normalized;
        float front = float.NegativeInfinity;

        foreach (Renderer renderer in torpedoLauncher.GetComponentsInChildren<Renderer>(true))
        {
            Mesh mesh = null;
            if (renderer is SkinnedMeshRenderer skinned)
            {
                mesh = skinned.sharedMesh;
            }
            else if (renderer.TryGetComponent(out MeshFilter filter))
            {
                mesh = filter.sharedMesh;
            }

            if (mesh == null)
            {
                continue;
            }

            Bounds b = mesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3(
                    (i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 local = torpedoLauncher.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                front = Mathf.Max(front, Vector3.Dot(local, axis));
            }
        }

        if (float.IsNegativeInfinity(front))
        {
            return;
        }

        float centerAlongAxis = Vector3.Dot(torpedoLauncherLocalVisualCenter, axis);
        torpedoLauncherLocalMuzzle = torpedoLauncherLocalVisualCenter + axis * Mathf.Max(0f, front - centerAlongAxis);
        hasTorpedoLauncherMuzzle = true;
    }

    private void EnsureLaser()
    {
        if (aimLaser == null)
        {
            generatedLaserObject = new GameObject("Harpoon Aim Laser");
            generatedLaserObject.transform.SetParent(transform, false);
            aimLaser = generatedLaserObject.AddComponent<LineRenderer>();
            aimLaser.useWorldSpace = true;
            aimLaser.positionCount = 2;
            aimLaser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            aimLaser.receiveShadows = false;
            aimLaser.numCapVertices = 4;
            aimLaser.numCornerVertices = 4;
        }

        aimLaser.startWidth = laserWidth;
        aimLaser.endWidth = laserWidth;
        aimLaser.startColor = laserColor;
        aimLaser.endColor = laserColor;

        if (aimLaser.sharedMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            if (shader != null)
            {
                generatedLaserMaterial = new Material(shader)
                {
                    name = "Harpoon Aim Laser Material",
                    color = laserColor
                };
                aimLaser.sharedMaterial = generatedLaserMaterial;
            }
        }
    }

    private void EnsureTorpedoLaser()
    {
        if (torpedoAimLaser == null)
        {
            generatedTorpedoLaserObject = new GameObject("Torpedo Aim Laser");
            generatedTorpedoLaserObject.transform.SetParent(transform, false);
            torpedoAimLaser = generatedTorpedoLaserObject.AddComponent<LineRenderer>();
            torpedoAimLaser.useWorldSpace = true;
            torpedoAimLaser.positionCount = 2;
            torpedoAimLaser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            torpedoAimLaser.receiveShadows = false;
            torpedoAimLaser.numCapVertices = 4;
            torpedoAimLaser.numCornerVertices = 4;
        }

        torpedoAimLaser.startWidth = laserWidth;
        torpedoAimLaser.endWidth = laserWidth;
        torpedoAimLaser.startColor = torpedoLaserColor;
        torpedoAimLaser.endColor = torpedoLaserColor;

        if (torpedoAimLaser.sharedMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            if (shader != null)
            {
                generatedTorpedoLaserMaterial = new Material(shader)
                {
                    name = "Torpedo Aim Laser Material",
                    color = torpedoLaserColor
                };
                torpedoAimLaser.sharedMaterial = generatedTorpedoLaserMaterial;
            }
        }
    }

    private void UpdateLaser(Vector3 origin, Vector3 direction)
    {
        if (aimLaser == null)
        {
            return;
        }

        aimLaser.SetPosition(0, origin);
        aimLaser.SetPosition(1, origin + direction * laserLength);
        SetLaserVisible(true);
    }

    private void UpdateTorpedoLaser(Vector3 origin, Vector3 direction)
    {
        if (torpedoAimLaser == null)
        {
            return;
        }

        torpedoAimLaser.SetPosition(0, origin);
        torpedoAimLaser.SetPosition(1, origin + direction * laserLength);
        SetTorpedoLaserVisible(true);
    }

    private void SetLaserVisible(bool visible)
    {
        if (aimLaser != null)
        {
            aimLaser.enabled = visible;
        }
    }

    private void SetTorpedoLaserVisible(bool visible)
    {
        if (torpedoAimLaser != null)
        {
            torpedoAimLaser.enabled = visible;
        }
    }

    private bool TryGetControllerPose(
        XRNode node,
        InputDeviceCharacteristics hand,
        Transform fallbackController,
        ref InputDevice controllerDevice,
        out Vector3 position,
        out Quaternion rotation)
    {
        if (!controllerDevice.isValid)
        {
            controllerDevice = InputDevices.GetDeviceAtXRNode(node);
            if (!controllerDevice.isValid)
            {
                var devices = new System.Collections.Generic.List<InputDevice>();
                InputDevices.GetDevicesWithCharacteristics(
                    hand |
                    InputDeviceCharacteristics.Controller |
                    InputDeviceCharacteristics.TrackedDevice,
                    devices);

                if (devices.Count > 0)
                {
                    controllerDevice = devices[0];
                }
            }
        }

        if (controllerDevice.isValid)
        {
            bool gotPosition = controllerDevice.TryGetFeatureValue(CommonUsages.devicePosition, out position);
            bool gotRotation = controllerDevice.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation);
            if (gotPosition && gotRotation)
            {
                if (trackingSpace != null)
                {
                    position = trackingSpace.TransformPoint(position);
                    rotation = trackingSpace.rotation * rotation;
                }

                return true;
            }
        }

        if (fallbackController != null)
        {
            position = fallbackController.position;
            rotation = fallbackController.rotation;
            return true;
        }

        position = default;
        rotation = default;
        return false;
    }

    private void OnDestroy()
    {
        rightAimRotation.Dispose();
        leftAimRotation.Dispose();

        if (generatedLaserMaterial != null)
        {
            Destroy(generatedLaserMaterial);
        }

        if (generatedTorpedoLaserMaterial != null)
        {
            Destroy(generatedTorpedoLaserMaterial);
        }

        if (generatedLaserObject != null)
        {
            Destroy(generatedLaserObject);
        }

        if (generatedTorpedoLaserObject != null)
        {
            Destroy(generatedTorpedoLaserObject);
        }

        if (generatedHarpoonObject != null)
        {
            Destroy(generatedHarpoonObject);
        }

        if (generatedTorpedoLauncherObject != null)
        {
            Destroy(generatedTorpedoLauncherObject);
        }
    }
}
