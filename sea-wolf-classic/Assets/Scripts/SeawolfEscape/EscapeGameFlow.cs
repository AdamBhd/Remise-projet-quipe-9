using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Déroulé de Sea Wolf Escape, dans la scène principale du jeu (SeawolfEscape) :
/// 1. Attract mode : le monstre poursuit le sous-marin, vus de côté ; la scène additive SeawolfEscape_Attract
///    affiche le titre et « appuyez sur une touche ».
/// 2. Intro : travelling de la caméra vers la vue à la 3e personne, le monstre décroche et le décor accélère.
///    La scène SeawolfEscape_Attract est déchargée et SeawolfEscape_Game (commandes, HUD) est chargée.
/// 3. Partie : le joueur pilote le sous-marin ; la vitesse augmente avec le temps.
/// 4. Fin de partie : au premier obstacle touché, le décor ralentit et l'écran de fin s'affiche (scène Game).
///    « Rejouer » recharge la scène et enchaîne directement sur le travelling, sans repasser par l'écran titre.
/// La scène principale contient ce qui est commun à tous les états (périscope VR, décor, sous-marin, monstre, caméra) ;
/// les scènes additives séparent l'interface et le gameplay pour que l'équipe puisse y travailler en parallèle.
/// </summary>
public class EscapeGameFlow : MonoBehaviour, IArcadeGameSession
{
    public enum State
    {
        Attract,
        Intro,
        Playing,
        GameOver
    }

    public static EscapeGameFlow Instance { get; private set; }

    [Header("Scènes additives")]
    [SerializeField] private string attractScene = "SeawolfEscape_Attract";
    [SerializeField] private string gameScene = "SeawolfEscape_Game";

    [Header("Éléments de la scène principale")]
    [SerializeField] private Camera gameCamera;
    [SerializeField] private EscapeCameraRig cameraRig;
    [SerializeField] private EscapeSubmarine submarine;
    [SerializeField] private EscapeMonster monster;
    [SerializeField] private EscapeWorldScroller scroller;

    [Header("Vitesse de défilement (m/s)")]
    [Tooltip("Pendant l'attract mode : la poursuite est mise en scène, le décor défile doucement")]
    [SerializeField] private float attractSpeed = 6f;

    [Tooltip("Vitesse au début de la partie")]
    [SerializeField] private float gameSpeed = 16f;

    [Tooltip("Accélération pendant la partie (m/s gagnés par seconde) : plus la partie avance, plus le sous-marin va vite")]
    [SerializeField] private float acceleration = 0.2f;

    [Tooltip("Vitesse maximale, atteinte après (maxSpeed - gameSpeed) / acceleration secondes")]
    [SerializeField] private float maxSpeed = 45f;

    [Header("Fin de partie")]
    [Tooltip("Durée du ralentissement du décor après la collision")]
    [SerializeField] private float stopDuration = 1.2f;

    [Tooltip("Fondu au noir avant de recharger la scène pour rejouer")]
    [SerializeField] private float restartFadeDuration = 0.3f;

    [Header("Intro")]
    [Tooltip("Durée du travelling entre la vue de côté et la vue à la 3e personne")]
    [SerializeField] private float introDuration = 3.2f;

    // Rejouer : la scène rechargée passe l'écran titre
    private static bool skipAttract;

    public State Current { get; private set; } = State.Attract;

    /// <summary>Partie en cours : le bouton retour demande confirmation (ArcadePause).</summary>
    public bool IsGameInProgress => Current == State.Playing;
    public Camera GameCamera => gameCamera;
    public EscapeSubmarine Submarine => submarine;
    public EscapeWorldScroller Scroller => scroller;

    /// <summary>Temps passé en partie, en secondes.</summary>
    public float PlayTime { get; private set; }

    /// <summary>Vitesse normale à ce moment de la partie (sans bonus), en m/s : elle augmente avec le temps de jeu.</summary>
    public float BaseSpeed => Mathf.Min(maxSpeed, gameSpeed + acceleration * PlayTime);

    /// <summary>Délai demandé avant l'écran de fin (s), négatif : celui de l'interface (ex. le temps de voir la tornade emporter le sous-marin).</summary>
    public float GameOverPanelDelay { get; private set; } = -1f;

    // Vitesse imposée par un bonus (bidon d'huile, saut de rampe)
    private bool overriding;
    private float overrideSpeed;
    private float speedSmoothTime;
    private float speedVelocity;

    /// <summary>
    /// Retient le début de la partie à la fin de l'intro (ex. fenêtre explicative du premier lancement, EscapeTutorial) :
    /// le sous-marin file sans obstacle tant qu'il est vrai.
    /// </summary>
    public bool HoldStart { get; set; }

    /// <summary>L'intro est finie et la partie attend que HoldStart soit relâché.</summary>
    public bool WaitingToStart { get; private set; }

    /// <summary>Changement d'état (attract → intro → partie → fin).</summary>
    public event Action<State> StateChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        skipAttract = false;
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        submarine.ControlsEnabled = false;
        scroller.Speed = attractSpeed;
        cameraRig.ShowAttractView();
        if (skipAttract)
        {
            skipAttract = false;
            StartCoroutine(PlayIntro());
            return;
        }
        LoadAdditive(attractScene);
    }

    private void Update()
    {
        if (Current != State.Playing) return;
        PlayTime += Time.deltaTime;
        // Vers la vitesse du bonus, ou la vitesse normale ; lissé pour passer de l'une à l'autre sans à-coup
        float target = overriding ? overrideSpeed : BaseSpeed;
        if (!overriding && Mathf.Abs(scroller.Speed - target) < 0.05f) speedSmoothTime = 0f;
        scroller.Speed = speedSmoothTime > 0f
            ? Mathf.SmoothDamp(scroller.Speed, target, ref speedVelocity, speedSmoothTime)
            : target;
    }

    /// <summary>Impose une vitesse de défilement (bonus), atteinte en douceur en blendTime secondes environ.</summary>
    public void OverrideSpeed(float speed, float blendTime)
    {
        overriding = true;
        overrideSpeed = speed;
        speedSmoothTime = Mathf.Max(0.01f, blendTime * 0.35f);
    }

    /// <summary>Fin du bonus : retour en douceur à la vitesse normale.</summary>
    public void ReleaseSpeed(float blendTime)
    {
        overriding = false;
        speedSmoothTime = Mathf.Max(0.01f, blendTime * 0.35f);
    }

    /// <summary>Le joueur a appuyé sur une touche dans l'attract mode : lance le travelling puis la partie.</summary>
    public void StartGame()
    {
        if (Current != State.Attract) return;
        StartCoroutine(PlayIntro());
    }

    /// <summary>
    /// Le sous-marin a heurté un obstacle : fin de la partie. panelDelay (s) retarde l'écran de fin, le temps d'une
    /// animation (négatif : délai normal de l'interface).
    /// </summary>
    public void GameOver(float panelDelay = -1f)
    {
        if (Current != State.Playing) return;
        GameOverPanelDelay = panelDelay;
        overriding = false;
        scroller.RampTo(0f, stopDuration);
        SetState(State.GameOver);
    }

    /// <summary>
    /// Nouvelle partie : recharge la scène et enchaîne sur le travelling. Dans le périscope, la scène y est rechargée
    /// (voir ScreenFader.LoadSceneWithFade) : un chargement simple fermerait la vue du périscope.
    /// </summary>
    public void Restart()
    {
        if (Current != State.GameOver) return;
        skipAttract = true;
        ScreenFader.LoadSceneWithFade(gameObject.scene.name, restartFadeDuration);
    }

    private IEnumerator PlayIntro()
    {
        SetState(State.Intro);
        UnloadAdditive(attractScene);
        LoadAdditive(gameScene);

        cameraRig.PlayIntro(introDuration);
        monster.FallBehind(introDuration);
        scroller.RampTo(gameSpeed, introDuration);

        yield return new WaitForSeconds(introDuration);

        WaitingToStart = true;
        while (HoldStart) yield return null;
        WaitingToStart = false;

        submarine.ControlsEnabled = true;
        SetState(State.Playing);
    }

    private void SetState(State state)
    {
        Current = state;
        StateChanged?.Invoke(state);
    }

    private static void LoadAdditive(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName) || SceneManager.GetSceneByName(sceneName).isLoaded) return;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"Sea Wolf Escape : la scène « {sceneName} » est introuvable dans les Build Settings.");
            return;
        }
        SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
    }

    private static void UnloadAdditive(string sceneName)
    {
        if (SceneManager.GetSceneByName(sceneName).isLoaded) SceneManager.UnloadSceneAsync(sceneName);
    }
}
