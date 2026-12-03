using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Scène hôte du périscope, chargée en entrant dans la borne. Elle porte le seul XR Origin du parcours et la lunette
/// (contours noirs, voir PeriscopeLens), puis affiche le menu et les jeux, chargés en additif comme « contenu ».
/// Elle porte aussi l'écran LCD sur lequel le menu et chaque jeu s'affichent, le même pour tous (voir PeriscopeScreen).
/// Chaque scène de contenu garde son propre XR Origin pour rester jouable seule : ici, il est désactivé dès son
/// chargement et la caméra du joueur reprend son masque de rendu (ex. le monde 2D d'un jeu reste caché au casque).
/// Les changements de scène (menu → jeu → menu) passent par ScreenFader.LoadSceneWithFade, redirigé ici tant que
/// cette scène est ouverte ; le retour au hub la ferme.
/// </summary>
[DefaultExecutionOrder(-90)]
public class PeriscopeView : MonoBehaviour
{
    public static PeriscopeView Instance { get; private set; }

    // Scènes utilisées hors du périscope si aucun ArcadeGameManager n'est présent
    private const string DefaultMenuScene = "Periscope_Menu";
    private const string DefaultViewScene = "PeriscopeView";

    [Tooltip("XR Origin du joueur dans cette scène")]
    [SerializeField] private XROrigin xrOrigin;

    [Tooltip("Écran LCD où le contenu est affiché (trouvé sur cet objet si vide)")]
    [SerializeField] private PeriscopeScreen screen;

    /// <summary>Écran du périscope (contenu affiché, caméra du jeu).</summary>
    public PeriscopeScreen Screen => screen;

    [Tooltip("Scène affichée à l'ouverture du périscope. Vide = menu de sélection des jeux.")]
    [SerializeField] private string initialScene;

    [Tooltip("Scènes utilisées si aucun ArcadeGameManager n'est présent (scène lancée directement)")]
    [SerializeField] private string menuSceneName = "Periscope_Menu";
    [SerializeField] private string hubSceneName = "Hub_Arcade";

    [Header("Transition")]
    [SerializeField] private float fadeInDuration = 0.5f;

    private Camera head;
    private ScreenFader fader;
    private PeriscopeLens lens;
    private int defaultCullingMask;
    private string pendingScene;
    private float pendingFadeDuration;
    private bool isSwitching;

    private string MenuSceneName => ArcadeGameManager.Instance != null ? ArcadeGameManager.Instance.MenuSceneName : menuSceneName;
    private string HubSceneName => ArcadeGameManager.Instance != null ? ArcadeGameManager.Instance.HubSceneName : hubSceneName;

    // Scène demandée avant l'ouverture du périscope (ex. jeu lancé à la voix depuis la borne), affichée à la place du menu
    private static string requestedInitialScene;

    // Le rechargement du domaine est désactivé en Play Mode : on repart d'une instance vide à chaque lancement
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        requestedInitialScene = null;
    }

    /// <summary>Le prochain périscope ouvert affichera cette scène au lieu du menu (une seule fois).</summary>
    public static void RequestInitialScene(string sceneName) => requestedInitialScene = sceneName;

    /// <summary>
    /// Affiche une scène dans le périscope s'il est ouvert. Faux si elle doit être chargée normalement :
    /// pas de périscope, retour au hub (qui ferme le périscope) ou jeu immersif (voir GameEntry.immersive).
    /// </summary>
    public static bool TryShow(string sceneName, float fadeDuration)
    {
        if (Instance == null || string.IsNullOrEmpty(sceneName)) return false;
        if (sceneName == Instance.HubSceneName || sceneName == Instance.gameObject.scene.name) return false;
        if (IsImmersive(sceneName)) return false;

        Instance.Show(sceneName, fadeDuration);
        return true;
    }

    /// <summary>
    /// Scène à charger normalement (périscope fermé) : le menu s'ouvre dans le périscope, comme depuis la borne
    /// (ex. retour au menu depuis un jeu immersif). Les autres scènes sont chargées telles quelles.
    /// </summary>
    public static string SceneToLoad(string sceneName)
    {
        ArcadeGameManager manager = ArcadeGameManager.Instance;
        string menuScene = manager != null ? manager.MenuSceneName : DefaultMenuScene;
        string viewScene = manager != null ? manager.PeriscopeViewSceneName : DefaultViewScene;
        return sceneName == menuScene && Application.CanStreamedLevelBeLoaded(viewScene) ? viewScene : sceneName;
    }

    // Jeu du catalogue en VR immersive : il ne s'affiche pas sur l'écran du périscope
    private static bool IsImmersive(string sceneName)
    {
        GameCatalog catalog = ArcadeGameManager.Instance != null ? ArcadeGameManager.Instance.Catalog : null;
        GameEntry game = catalog != null ? catalog.Get(catalog.IndexOfScene(sceneName)) : null;
        return game != null && game.immersive;
    }

    /// <summary>
    /// Tête du joueur à suivre : la caméra assignée si elle est active, sinon la caméra principale.
    /// Dans le périscope, la caméra propre à une scène de contenu est désactivée au profit de celle de l'hôte.
    /// </summary>
    public static Transform ResolveHead(Transform assigned)
    {
        if (assigned != null && assigned.gameObject.activeInHierarchy) return assigned;
        Camera main = Camera.main;
        return main != null ? main.transform : assigned;
    }

    /// <summary>XR Origin à déplacer : celui assigné s'il est actif, sinon celui de la scène hôte.</summary>
    public static XROrigin ResolveOrigin(XROrigin assigned)
    {
        if (assigned != null && assigned.isActiveAndEnabled) return assigned;
        XROrigin active = FindAnyObjectByType<XROrigin>();
        return active != null ? active : assigned;
    }

    private void Awake()
    {
        Instance = this;
        if (xrOrigin == null) xrOrigin = GetComponentInChildren<XROrigin>();
        if (screen == null) screen = GetComponent<PeriscopeScreen>();
        head = xrOrigin != null ? xrOrigin.Camera : Camera.main;
        if (head != null)
        {
            defaultCullingMask = head.cullingMask;
            lens = head.GetComponent<PeriscopeLens>();
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        // Le hub a fondu au noir avant de charger le périscope : l'image ne s'ouvre qu'une fois le contenu chargé
        fader = ScreenFader.ForCamera(head);
        if (fader != null) fader.SetAlpha(1f);

        string first = !string.IsNullOrEmpty(requestedInitialScene) ? requestedInitialScene
            : string.IsNullOrEmpty(initialScene) ? MenuSceneName : initialScene;
        requestedInitialScene = null;
        Show(first, 0f);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this) Instance = null;
    }

    /// <summary>Remplace le contenu affiché dans le périscope (fondu au noir, déchargement, chargement, ouverture).</summary>
    public void Show(string sceneName, float fadeDuration)
    {
        pendingScene = sceneName;
        pendingFadeDuration = fadeDuration;
        if (!isSwitching) StartCoroutine(SwitchContent());
    }

    private IEnumerator SwitchContent()
    {
        isSwitching = true;

        // Une demande arrivée pendant une transition est traitée à sa suite
        while (pendingScene != null)
        {
            string sceneName = pendingScene;
            float fadeDuration = pendingFadeDuration;
            pendingScene = null;

            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"Périscope : la scène « {sceneName} » est introuvable dans les Build Settings.", this);
                continue;
            }

            long transition = SeaWolf.Voice.PipecatContentLifecycle.Begin(sceneName);

            if (fader != null) yield return fader.FadeTo(1f, fadeDuration);

            yield return UnloadContent();
            AsyncOperation load = null;
            try { load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive); }
            catch (System.Exception error) { Debug.LogException(error); }
            if (load == null) {
                SeaWolf.Voice.PipecatContentLifecycle.Fail(transition);
                continue;
            }
            yield return load;

            // Les objets créés en jeu (projectiles, navires...) rejoignent le contenu et sont déchargés avec lui
            Scene content = SceneManager.GetSceneByName(sceneName);
            if (content.IsValid() && content.isLoaded) {
                SceneManager.SetActiveScene(content);
                SeaWolf.Voice.PipecatContentLifecycle.Complete(transition, sceneName);
            } else SeaWolf.Voice.PipecatContentLifecycle.Fail(transition);

            // Une image pour que le XRViewAligner du contenu recale la vue avant l'ouverture
            yield return null;
            if (pendingScene == null && fader != null) yield return fader.FadeTo(0f, fadeInDuration);
        }

        isSwitching = false;
    }

    private IEnumerator UnloadContent()
    {
        Scene host = gameObject.scene;
        SceneManager.SetActiveScene(host);

        // Le contenu peut avoir chargé ses propres scènes additives (ex. Sea Wolf Escape)
        var contentScenes = new List<Scene>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene != host && scene.isLoaded) contentScenes.Add(scene);
        }

        foreach (Scene scene in contentScenes)
        {
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        if (screen != null) screen.Clear();
        if (lens != null) lens.Hide();
        SetCullingMask(defaultCullingMask);
    }

    // Appelé après les Awake / OnEnable de la scène chargée, avant ses Start
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Additive || scene == gameObject.scene) return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (XROrigin origin in root.GetComponentsInChildren<XROrigin>(true))
            {
                if (origin == xrOrigin) continue;

                if (origin.Camera != null) SetCullingMask(origin.Camera.cullingMask);
                origin.gameObject.SetActive(false);
            }

            // Le joueur entend le jeu depuis le casque : une seule AudioListener, celle de l'hôte
            foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true))
            {
                listener.enabled = false;
            }
        }

        // Le contenu passe sur l'écran du périscope : la caméra du joueur ne voit plus que lui
        if (screen != null && head != null) SetCullingMask(screen.Dress(scene, ScreenFilterFor(scene.name), head.cullingMask, ScreenScaleFor(scene.name)));

        // La lunette se cale sur l'écran : hauteur de l'image, un peu moins large qu'elle
        if (lens != null && screen != null && screen.MainScreen != null)
        {
            lens.Fit(screen.MainScreen, screen.MainImageSize, screen.MainScreenDistance, screen.MainViewPoint);
        }
    }

    // Filtre coloré du jeu affiché, blanc si la scène n'est pas au catalogue
    private static Color ScreenFilterFor(string sceneName)
    {
        GameEntry game = GameFor(sceneName);
        return game != null ? game.screenFilter : Color.white;
    }

    // Taille de l'écran propre au jeu affiché, taille commune si la scène n'est pas au catalogue
    private static Vector2 ScreenScaleFor(string sceneName)
    {
        GameEntry game = GameFor(sceneName);
        return game != null ? game.screenScale : Vector2.one;
    }

    private static GameEntry GameFor(string sceneName)
    {
        GameCatalog catalog = ArcadeGameManager.Instance != null ? ArcadeGameManager.Instance.Catalog : null;
        return catalog != null ? catalog.Get(catalog.IndexOfScene(sceneName)) : null;
    }

    private void SetCullingMask(int mask)
    {
        if (head == null) return;

        head.cullingMask = mask;
        // Fondu et lunette doivent rester sur un layer que la caméra affiche
        if (fader != null) fader.MatchCameraLayer();
        if (lens != null) lens.MatchCameraLayer();
    }
}
