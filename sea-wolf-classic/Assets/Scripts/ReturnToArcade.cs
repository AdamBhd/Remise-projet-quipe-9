using UnityEngine;
using UnityEngine.InputSystem; // Si Nouveau Input System

/// <summary>
/// Retour arrière dans le parcours de la borne : d'un jeu vers le menu du périscope,
/// ou du menu vers la borne en réalité mixte. Pendant une partie (IArcadeGameSession), le bouton retour met le jeu
/// en pause et demande confirmation (ArcadePause) : le score de la partie ne serait pas enregistré.
/// </summary>
public class ReturnToArcade : MonoBehaviour
{
    public enum Destination
    {
        GameSelection, // menu de sélection dans le périscope (depuis un jeu)
        Hub            // borne en réalité mixte (depuis le menu)
    }

    [Tooltip("Scène atteinte avec le bouton retour")]
    public Destination destination = Destination.GameSelection;

    [Tooltip("Scènes utilisées si aucun ArcadeGameManager n'est présent (scène lancée directement)")]
    public string arcadeSceneName = "Hub_Arcade";
    public string selectionSceneName = "Periscope_Menu";

    [Header("Entrées")]
    [Tooltip("Retour : bouton B (manette droite), Menu ou Y (manette gauche), Échap ou Start. Le grip droit maintenu active le micro." +
             "Sans binding, les bindings par défaut sont utilisés.")]
    [SerializeField] private InputAction exitAction = new InputAction("Exit", InputActionType.Button);

    [Header("Transition")]
    [SerializeField] private float fadeDuration = 0.35f;

    private bool isLeaving;

    private void Awake()
    {
        exitAction = ArcadeInputBindings.OrDefault(exitAction, ArcadeInputBindings.CreateExitAction);
    }

    private void OnEnable() => exitAction.Enable();

    private void OnDisable() => exitAction.Disable();

    void Update()
    {
        // Pendant la pause, la fenêtre lit elle-même le bouton retour (reprise) ; l'appui qui la ferme ne compte pas
        if (ArcadePause.IsPaused || ArcadePause.ClosedFrame == Time.frameCount) return;

        if (exitAction.WasPressedThisFrame())
        {
            // Pendant une partie : pause et confirmation (le score de la partie ne serait pas enregistré)
            if (destination == Destination.GameSelection && ArcadePause.IsGameInProgress()) ArcadePause.Open(transform, GoBack);
            else GoBack();
        }
    }

    public void GoBack()
    {
        if (isLeaving) return;
        isLeaving = true;
        ScreenFader.LoadSceneWithFade(GetTargetScene(), fadeDuration);
    }

    private string GetTargetScene()
    {
        ArcadeGameManager manager = ArcadeGameManager.Instance;
        if (destination == Destination.Hub)
        {
            return manager != null ? manager.HubSceneName : arcadeSceneName;
        }
        return manager != null ? manager.MenuSceneName : selectionSceneName;
    }
}
