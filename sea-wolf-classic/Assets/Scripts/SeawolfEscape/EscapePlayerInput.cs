using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>
/// Commandes du joueur dans Sea Wolf Escape (scène SeawolfEscape_Game), toutes aux manettes (la tête ne commande rien) :
/// - joystick gauche / droite (ou flèches, A / D) : déplacement latéral fluide du sous-marin, qui garde son cap
///   quand le joystick revient au centre ;
/// - gâchette gauche (ou flèche bas, S, Ctrl gauche) maintenue : plongée, pour passer sous un bateau, une mine
///   flottante ou une tornade ; le sous-marin remonte dès qu'elle est relâchée ;
/// - gâchette droite (ou Espace) : lancer une torpille droit devant.
/// Les commandes ne sont prises en compte qu'une fois l'intro terminée, et sont suspendues pendant les bonus (fusée
/// du bidon d'huile, saut de rampe).
/// </summary>
public class EscapePlayerInput : MonoBehaviour
{
    [Header("Torpilles")]
    [SerializeField] private EscapeTorpedo torpedoPrefab;
    [Tooltip("Délai minimal entre deux torpilles, en secondes")]
    [SerializeField] private float fireCooldown = 0.35f;
    [SerializeField] private AudioSource launchSound;

    [Header("Plongeon")]
    [Tooltip("Son joué au début du plongeon (facultatif)")]
    [SerializeField] private AudioSource diveSound;

    [Header("Entrées (sans binding : bindings par défaut)")]
    [SerializeField] private InputAction moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
    [SerializeField] private InputAction fireAction = new InputAction("Fire", InputActionType.Button);
    [SerializeField] private InputAction diveAction = new InputAction("Dive", InputActionType.Button);

    [Header("Déplacement latéral")]
    [Tooltip("Vitesse du cap donné par le joystick ou le clavier (aller-retour de paroi à paroi par seconde)")]
    [FormerlySerializedAs("keyboardSteerSpeed")]
    [SerializeField] private float stickSteerSpeed = 1.2f;

    private EscapeSubmarine submarine;
    private float stickSteer;
    private float nextFireTime;
    private bool locked;

    private void Awake()
    {
        moveAction = ArcadeInputBindings.OrDefault(moveAction, CreateMoveAction);
        fireAction = ArcadeInputBindings.OrDefault(fireAction, CreateFireAction);
        diveAction = ArcadeInputBindings.OrDefault(diveAction, CreateDiveAction);
    }

    private void OnEnable()
    {
        moveAction.Enable();
        fireAction.Enable();
        diveAction.Enable();
    }

    private void OnDisable()
    {
        moveAction.Disable();
        fireAction.Disable();
        diveAction.Disable();
    }

    private void Update()
    {
        if (submarine == null)
        {
            // Le sous-marin est dans la scène principale du jeu
            if (EscapeGameFlow.Instance == null) return;
            submarine = EscapeGameFlow.Instance.Submarine;
        }
        if (!submarine.ControlsEnabled)
        {
            stickSteer = 0f;
            return;
        }
        if (submarine.InputLocked)
        {
            // Bonus en cours (fusée, saut) : commandes suspendues ; à la reprise, le cap repart d'où est le sous-marin
            locked = true;
            submarine.SetDiveHeld(false);
            return;
        }
        if (locked)
        {
            locked = false;
            stickSteer = submarine.CurrentSteering;
        }

        // Latéral : le joystick (ou le clavier) fait glisser le cap, qui reste en place quand il revient au centre
        Vector2 stick = moveAction.ReadValue<Vector2>();
        stickSteer = Mathf.Clamp(stickSteer + stick.x * stickSteerSpeed * 2f * Time.deltaTime, -1f, 1f);
        submarine.Steer(stickSteer);

        // Plongée : le sous-marin reste sous l'eau tant que la gâchette est maintenue et remonte dès qu'elle est relâchée
        submarine.SetDiveHeld(diveAction.IsPressed());
        if (diveAction.WasPressedThisFrame() && diveSound != null) diveSound.Play();

        if (fireAction.WasPressedThisFrame() && Time.time >= nextFireTime)
        {
            nextFireTime = Time.time + fireCooldown;
            Fire();
        }
    }

    private void Fire()
    {
        if (torpedoPrefab == null) return;

        Transform spawn = submarine.TorpedoSpawn;
        EscapeTorpedo torpedo = Instantiate(torpedoPrefab, spawn.position, Quaternion.identity);
        // La torpille vit dans la scène principale, avec le décor qu'elle traverse
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(torpedo.gameObject, submarine.gameObject.scene);
        // Toujours à un niveau (surface ou fond du plongeon), jamais entre les deux
        torpedo.Launch(submarine.NearestLevelHeight);

        if (launchSound != null) launchSound.Play();
    }

    private static InputAction CreateMoveAction()
    {
        var action = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
        action.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
        action.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
        action.AddBinding("<Gamepad>/leftStick");
        action.AddBinding("<Gamepad>/dpad");
        action.AddCompositeBinding("2DVector")
            .With("left", "<Keyboard>/leftArrow")
            .With("left", "<Keyboard>/a")
            .With("right", "<Keyboard>/rightArrow")
            .With("right", "<Keyboard>/d");
        return action;
    }

    private static InputAction CreateFireAction()
    {
        var action = new InputAction("Fire", InputActionType.Button);
        action.AddBinding("<XRController>{RightHand}/{TriggerButton}");
        action.AddBinding("<Gamepad>/rightTrigger");
        action.AddBinding("<Keyboard>/space");
        return action;
    }

    private static InputAction CreateDiveAction()
    {
        var action = new InputAction("Dive", InputActionType.Button);
        action.AddBinding("<XRController>{LeftHand}/{TriggerButton}");
        action.AddBinding("<Gamepad>/leftTrigger");
        action.AddBinding("<Keyboard>/downArrow");
        action.AddBinding("<Keyboard>/s");
        action.AddBinding("<Keyboard>/leftCtrl");
        return action;
    }
}
