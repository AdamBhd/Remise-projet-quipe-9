using UnityEngine;

/// <summary>
/// Gestionnaire global de la borne, conservé entre les scènes : catalogue des jeux, scènes du parcours
/// (borne → vue du périscope → menu → jeu) et dernier jeu lancé, mémorisé d'une session à l'autre (PlayerPrefs).
/// </summary>
[DefaultExecutionOrder(-100)]
public class ArcadeGameManager : MonoBehaviour
{
    private const string SelectedScenePrefKey = "Arcade.SelectedScene";
    private const string DefaultHubScene = "Hub_Arcade";
    private const string DefaultPeriscopeViewScene = "PeriscopeView";
    private const string DefaultMenuScene = "Periscope_Menu";

    public static ArcadeGameManager Instance { get; private set; }

    [Header("Catalogue des jeux")]
    [SerializeField] private GameCatalog catalog;

    public GameCatalog Catalog => catalog;
    public int SelectedIndex { get; private set; } = -1;
    public GameEntry SelectedGame => catalog != null ? catalog.Get(SelectedIndex) : null;

    public string HubSceneName =>
        catalog != null && !string.IsNullOrEmpty(catalog.hubSceneName) ? catalog.hubSceneName : DefaultHubScene;

    public string PeriscopeViewSceneName =>
        catalog != null && !string.IsNullOrEmpty(catalog.periscopeViewSceneName) ? catalog.periscopeViewSceneName : DefaultPeriscopeViewScene;

    public string MenuSceneName =>
        catalog != null && !string.IsNullOrEmpty(catalog.menuSceneName) ? catalog.menuSceneName : DefaultMenuScene;

    // Le rechargement du domaine est désactivé en Play Mode : on repart d'une instance vide à chaque lancement
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        RestoreSelection();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Mémorise le jeu choisi. Les emplacements « bientôt » ne sont pas sélectionnables.</summary>
    public bool SelectGame(int index)
    {
        if (catalog == null || !catalog.IsPlayable(index)) return false;
        if (index == SelectedIndex) return true;

        SelectedIndex = index;
        PlayerPrefs.SetString(SelectedScenePrefKey, SelectedGame.sceneName);
        PlayerPrefs.Save();
        return true;
    }

    private void RestoreSelection()
    {
        if (catalog == null) return;

        int saved = catalog.IndexOfScene(PlayerPrefs.GetString(SelectedScenePrefKey, string.Empty));
        if (catalog.IsPlayable(saved))
        {
            SelectedIndex = saved;
            return;
        }

        // Par défaut : le premier jeu jouable du catalogue (Sea Wolf)
        for (int i = 0; i < catalog.Count; i++)
        {
            if (catalog.IsPlayable(i))
            {
                SelectedIndex = i;
                return;
            }
        }
    }
}
