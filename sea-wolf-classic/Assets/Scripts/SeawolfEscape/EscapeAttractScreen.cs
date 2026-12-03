using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Écran titre de l'attract mode (scène SeawolfEscape_Attract) : titre du jeu et « appuyez sur une touche ».
/// N'importe quelle touche du clavier sauf M, Échap et Retour arrière, gâchette, bouton A / X ou de prise des manettes lance la partie.
/// (B / Y / Menu et Échap restent le retour au menu de la borne ; le grip droit maintenu active le micro.)
/// </summary>
public class EscapeAttractScreen : MonoBehaviour
{
    [Tooltip("Canvas affiché par la caméra du jeu (Screen Space - Camera), assignée à l'exécution")]
    [SerializeField] private Canvas canvas;

    [Tooltip("Délai avant d'accepter une touche, pour ne pas démarrer avec la pression qui a lancé le jeu")]
    [SerializeField] private float inputDelay = 0.6f;

    [SerializeField] private InputAction startAction = new InputAction("Start", InputActionType.Button);

    private float readyTime;

    private void Awake()
    {
        startAction = ArcadeInputBindings.OrDefault(startAction, ArcadeInputBindings.CreateAnyButtonAction);
    }

    private void OnEnable() => startAction.Enable();

    private void OnDisable() => startAction.Disable();

    private void Start()
    {
        readyTime = Time.time + inputDelay;
        if (canvas != null && EscapeGameFlow.Instance != null)
        {
            canvas.worldCamera = EscapeGameFlow.Instance.GameCamera;
        }
    }

    private void Update()
    {
        if (Time.time < readyTime || !startAction.WasPressedThisFrame()) return;
        if (EscapeGameFlow.Instance != null) EscapeGameFlow.Instance.StartGame();
    }
}
