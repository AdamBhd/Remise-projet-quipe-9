using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;

/// <summary>
/// Sans casque XR actif (build Mac / PC, éditeur sans casque), simule la tête du joueur au clavier et à la souris,
/// avec les contrôles de XR Simulation (qui n'existe que dans l'éditeur, jamais dans un build) :
/// clic droit maintenu + souris pour regarder, ZQSD / WASD pour se déplacer, A / E (Q / E en QWERTY)
/// pour descendre / monter, Maj pour aller plus vite. Avec un casque, la tête suit le casque et ce composant se coupe.
/// </summary>
public class DesktopHeadSimulator : MonoBehaviour
{
    [Tooltip("XR Origin du joueur (par défaut : celui de cet objet, sinon celui de la scène)")]
    [SerializeField] private XROrigin xrOrigin;

    [Tooltip("Hauteur des yeux au démarrage, en mètres (un XRViewAligner peut ensuite replacer la vue)")]
    [SerializeField] private float eyeHeight = 1.6f;

    [Header("Déplacement")]
    [Tooltip("Décocher dans les scènes où la vue est placée par un XRViewAligner (menu, jeu) : on y regarde sans se déplacer")]
    [SerializeField] private bool allowMovement = true;
    [SerializeField] private float moveSpeed = 1.2f;
    [SerializeField] private float fastMultiplier = 3f;

    [Header("Regard")]
    [Tooltip("Degrés de rotation par pixel de déplacement de la souris")]
    [SerializeField] private float lookSensitivity = 0.15f;
    [SerializeField, Range(10f, 89f)] private float maxPitch = 85f;

    private Transform head;
    private bool cursorCaptured;

    private void Awake()
    {
        // Avec un casque, la tête suit le casque
        if (XRPresence.IsXRLoaded)
        {
            enabled = false;
            return;
        }

        if (xrOrigin == null) xrOrigin = GetComponentInParent<XROrigin>();
        if (xrOrigin == null) xrOrigin = FindAnyObjectByType<XROrigin>();
        if (xrOrigin == null || xrOrigin.Camera == null)
        {
            enabled = false;
            return;
        }
        head = xrOrigin.Camera.transform;

        // Sans casque, le Tracked Pose Driver n'a aucune pose à appliquer : la tête est pilotée ici
        TrackedPoseDriver poseDriver = head.GetComponent<TrackedPoseDriver>();
        if (poseDriver != null) poseDriver.enabled = false;

        Vector3 position = head.position;
        position.y = eyeHeight;
        head.position = position;
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        Keyboard keyboard = Keyboard.current;
        if (mouse == null || keyboard == null) return;

        bool looking = mouse.rightButton.isPressed;
        CaptureCursor(looking);
        if (!looking) return;

        // Regard : lacet et tangage relatifs au rig (le XR Origin peut être recentré par ailleurs)
        Vector2 delta = mouse.delta.ReadValue() * lookSensitivity;
        Vector3 euler = head.localEulerAngles;
        float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, euler.x) - delta.y, -maxPitch, maxPitch);
        head.localRotation = Quaternion.Euler(pitch, euler.y + delta.x, 0f);
        if (!allowMovement) return;

        // Déplacement : touches physiques, donc ZQSD en AZERTY et WASD en QWERTY
        Vector3 input = new Vector3(
            Axis(keyboard.dKey, keyboard.aKey),
            Axis(keyboard.eKey, keyboard.qKey),
            Axis(keyboard.wKey, keyboard.sKey));
        if (input == Vector3.zero) return;

        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(head.right, Vector3.up).normalized;
        Vector3 direction = (forward * input.z + right * input.x + Vector3.up * input.y).normalized;
        float speed = moveSpeed * (keyboard.shiftKey.isPressed ? fastMultiplier : 1f);
        head.position += direction * speed * Time.deltaTime;
    }

    private void OnDisable() => CaptureCursor(false);

    // Curseur masqué et bloqué tant que le clic droit est maintenu
    private void CaptureCursor(bool capture)
    {
        if (capture == cursorCaptured) return;
        cursorCaptured = capture;
        Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !capture;
    }

    private static float Axis(KeyControl positive, KeyControl negative)
    {
        return (positive.isPressed ? 1f : 0f) - (negative.isPressed ? 1f : 0f);
    }
}
