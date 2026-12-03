using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// À placer dans chaque scène additive de Sea Wolf Escape (Attract, Game). Si on lance Play directement depuis
/// l'une d'elles dans l'éditeur, la scène principale du jeu est chargée à la place : c'est elle qui charge
/// ensuite ses scènes additives dans le bon ordre.
/// </summary>
public class EscapeSubScene : MonoBehaviour
{
    [SerializeField] private string mainScene = "SeawolfEscape";

    private void Start()
    {
        if (EscapeGameFlow.Instance == null && Application.CanStreamedLevelBeLoaded(mainScene))
        {
            SceneManager.LoadScene(mainScene);
        }
    }
}
