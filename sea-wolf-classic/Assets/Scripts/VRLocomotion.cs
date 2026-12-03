using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Déplacement dans la salle d'arcade en réalité virtuelle : joystick gauche pour se déplacer, par rapport
/// à la direction du regard (on tourne physiquement sur soi). Un CharacterController, recalé chaque image sous la tête
/// du joueur, l'empêche de traverser les murs et la borne (BoxCollider sur sa racine).
/// À placer sur le XR Origin ; activé par HubSetup en réalité virtuelle uniquement.
/// </summary>
[RequireComponent(typeof(XROrigin), typeof(CharacterController))]
public class VRLocomotion : MonoBehaviour
{
    [Tooltip("Vitesse de déplacement, en mètres par seconde")]
    [SerializeField] private float moveSpeed = 1.5f;

    [Tooltip("Inclinaison du joystick en deçà de laquelle il est ignoré")]
    [SerializeField, Range(0f, 0.5f)] private float deadZone = 0.15f;

    [Tooltip("Rayon du corps du joueur, en mètres : assez fin pour approcher la tête de l'oculaire du périscope")]
    [SerializeField, Min(0.05f)] private float bodyRadius = 0.1f;

    [Header("Entrées")]
    [Tooltip("Déplacement : joystick gauche. Sans binding, les bindings par défaut sont utilisés.")]
    [SerializeField] private InputAction moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");

    private XROrigin xrOrigin;
    private CharacterController body;

    private void Awake()
    {
        xrOrigin = GetComponent<XROrigin>();
        body = GetComponent<CharacterController>();
        body.radius = bodyRadius;
        body.enabled = false;
        moveAction = ArcadeInputBindings.OrDefault(moveAction, ArcadeInputBindings.CreateMoveAction);

        // Le collider de la tête (évènements trigger du périscope) ne doit pas bloquer le corps
        if (xrOrigin.Camera != null && xrOrigin.Camera.TryGetComponent(out Collider headCollider))
        {
            Physics.IgnoreCollision(body, headCollider);
        }
    }

    private void OnEnable()
    {
        body.enabled = true;
        moveAction.Enable();
    }

    private void OnDisable()
    {
        body.enabled = false;
        moveAction.Disable();
    }

    private void Update()
    {
        if (xrOrigin.Camera == null) return;

        Transform head = xrOrigin.Camera.transform;
        FitBodyUnderHead(head);

        Vector2 input = moveAction.ReadValue<Vector2>();
        if (input.magnitude < deadZone) return;

        Vector3 up = xrOrigin.transform.up;
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(head.right, up).normalized;
        Vector3 direction = Vector3.ClampMagnitude(forward * input.y + right * input.x, 1f);
        body.Move(direction * moveSpeed * Time.deltaTime);
    }

    // Le corps suit la tête quand le joueur marche dans sa pièce : capsule du sol jusqu'aux yeux, sous la tête
    private void FitBodyUnderHead(Transform head)
    {
        Vector3 headLocal = transform.InverseTransformPoint(head.position);
        float height = Mathf.Clamp(headLocal.y, body.radius * 2f, 2.5f);
        body.height = height;
        body.center = new Vector3(headLocal.x, height * 0.5f + body.skinWidth, headLocal.z);
    }
}
