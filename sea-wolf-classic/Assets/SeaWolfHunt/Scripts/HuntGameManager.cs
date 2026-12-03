using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Déroulement d'une partie de Sea Wolf Hunt :
///  - écran de départ : « appuyez sur une gâchette » (et le score final de la partie précédente) ;
///  - partie : compte à rebours de 90 s et score affichés sur le panneau de contrôle (visible en baissant
///    la tête), poissons et sous-marins apparaissent ;
///  - fin (plus de vies ou temps écoulé) : saisie des initiales (joystick + gâchette), enregistrement du score dans
///    le classement persistant (HuntLeaderboard), puis écran de résultats avec le classement ;
///    une gâchette relance alors une partie.
///
/// Points : poisson capturé (selon l'espèce : commun 100, rare 500, légendaire 2000), sous-marin détruit 100,
/// missile ennemi intercepté 50.
/// </summary>
public class HuntGameManager : MonoBehaviour, IArcadeGameSession
{
    public enum ScoreEvent { FishCaptured, SubmarineDestroyed, MissileIntercepted }

    public static HuntGameManager Instance { get; private set; }

    /// <summary>Vrai pendant une partie. Sans gestionnaire dans la scène, le jeu tourne librement.</summary>
    public static bool IsPlaying => Instance == null || Instance.playing;

    /// <summary>
    /// Vrai quand le joueur peut tirer (harpon, torpilles) : pendant une partie, mais pas dans les menus ni à l'image
    /// où la gâchette vient de lancer la partie (sinon la même pression tirerait aussitôt).
    /// </summary>
    public static bool CanFire => IsPlaying && (Instance == null || Time.frameCount != Instance.gameStartFrame);

    /// <summary>Avancement de la partie en cours, de 0 (début) à 1 (temps écoulé) ; 0 hors partie.</summary>
    public static float Progress =>
        Instance != null && Instance.playing ? 1f - Instance.TimeRemaining / Instance.gameDuration : 0f;

    /// <summary>Secondes écoulées depuis le début de la partie en cours ; 0 hors partie.</summary>
    public static float ElapsedTime =>
        Instance != null && Instance.playing ? Instance.gameDuration - Instance.TimeRemaining : 0f;

    /// <summary>Ajoute les points de l'événement, uniquement pendant une partie.</summary>
    public static void Report(ScoreEvent scoreEvent, int points = 0)
    {
        if (Instance != null && Instance.playing)
        {
            Instance.AddPoints(scoreEvent, points);
        }
    }

    [Header("Partie")]
    [SerializeField, Min(1f)] private float gameDuration = 90f;
    [Tooltip("Délai avant qu'une gâchette puisse relancer une partie, pour laisser lire le score final.")]
    [SerializeField, Min(0f)] private float restartDelay = 2f;

    [Header("Points")]
    [SerializeField] private int submarinePoints = 100;
    [SerializeField] private int missilePoints = 50;

    [Header("Affichage")]
    [Tooltip("Message de l'écran de départ, devant la caméra.")]
    [SerializeField] private TMP_Text startText;
    [Tooltip("Écrans de départ, de saisie des initiales et de fin, placés dans la scène. Vide = construit par code au lancement. " +
             "Menu : Sea Wolf/Hunt/Créer l'écran de départ et de fin dans la scène.")]
    [SerializeField] private HuntMenuScreen menuScreen;
    [Tooltip("Panneau de contrôle (temps et score), affiché seulement pendant une partie.")]
    [SerializeField] private GameObject controlPanel;
    [SerializeField] private TMP_Text timeText;
    [SerializeField] private TMP_Text scoreText;

    [Header("Entrées")]
    [SerializeField] private InputAction startAction = new InputAction("Start", InputActionType.Button);

    private const float InitialsInputDelay = 1f;     // laisse retomber la gâchette de la fin de partie
    private const float StickThreshold = 0.6f;
    private const float StickFirstRepeat = 0.4f;
    private const float StickRepeat = 0.15f;

    public int Score { get; private set; }
    public float TimeRemaining { get; private set; }

    private HuntMenuScreen menu;
    private HuntHud hud;
    private InputAction navigateAction;
    private bool newRecord;
    private bool enteringInitials;
    private readonly char[] initials = new char[HuntLeaderboard.InitialsLength];
    private int initialsCursor;
    private float initialsAllowedTime;
    private float stickNextRepeat;
    private int lastRank = -1;
    private HuntLeaderboard.Entry lastEntry;
    private int fishCaught;
    private int submarinesDestroyed;
    private int missilesIntercepted;
    private bool playing;

    /// <summary>Partie en cours : le bouton retour demande confirmation (ArcadePause).</summary>
    public bool IsGameInProgress => playing;
    private bool hasPlayed;
    private float restartAllowedTime;
    private int gameStartFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        Instance = this;
        startAction = ArcadeInputBindings.OrDefault(startAction, ArcadeInputBindings.CreateFireAction);
        navigateAction = ArcadeInputBindings.CreateStickAction("Initials");
    }

    private void OnEnable()
    {
        startAction.Enable();
        navigateAction.Enable();
    }

    private void OnDisable()
    {
        startAction.Disable();
        navigateAction.Disable();
    }

    private void Start()
    {
        if (menuScreen != null)
        {
            menu = menuScreen;
        }
        else if (startText != null)
        {
            menu = HuntMenuScreen.Create(startText.transform, startText.font); // remplace le message de départ brut
        }

        if (controlPanel != null)
        {
            hud = HuntHud.Create(controlPanel.transform, startText != null ? startText.font : timeText != null ? timeText.font : null);
        }

        ShowStartScreen();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (!playing)
        {
            if (enteringInitials)
            {
                UpdateInitialsEntry();
                return;
            }

            if (Time.time >= restartAllowedTime && startAction.WasPressedThisFrame())
            {
                StartGame();
            }

            return;
        }

        TimeRemaining = Mathf.Max(0f, TimeRemaining - Time.deltaTime);
        PlayerHealth player = PlayerHealth.Instance;
        if (TimeRemaining <= 0f || (player != null && player.IsDead))
        {
            EndGame();
            return;
        }

        RefreshScoreText();
    }

    private void StartGame()
    {
        playing = true;
        gameStartFrame = Time.frameCount;
        hasPlayed = true;
        Score = 0;
        fishCaught = submarinesDestroyed = missilesIntercepted = 0;
        TimeRemaining = gameDuration;
        ResetWorld();
        PlayerHealth.Instance?.ResetHealth();
        PlayerHealth.Instance?.SetHudVisible(true);
        SetVisible(startText, false);
        menu?.Hide();
        SetVisible(controlPanel, true);
        RefreshScoreText();
    }

    private void EndGame()
    {
        playing = false;
        ResetWorld();
        PlayerHealth.Instance?.SetHudVisible(false);
        SetVisible(controlPanel, false);

        newRecord = Score > 0 && Score > HuntLeaderboard.BestScore;
        lastRank = -1;
        if (Score > 0)
        {
            if (menu != null)
            {
                BeginInitialsEntry();
                return;
            }

            SaveScore(HuntLeaderboard.LastInitials); // sans panneau de saisie : dernières initiales utilisées
        }

        ShowStartScreen();
    }

    private void SaveScore(string playerInitials)
    {
        lastEntry = new HuntLeaderboard.Entry { initials = HuntLeaderboard.Sanitize(playerInitials), score = Score };
        lastRank = HuntLeaderboard.Add(lastEntry.initials, Score);
    }

    // ---------- Saisie des initiales ----------

    private void BeginInitialsEntry()
    {
        enteringInitials = true;
        HuntLeaderboard.LastInitials.CopyTo(0, initials, 0, initials.Length);
        initialsCursor = 0;
        stickNextRepeat = 0f;
        initialsAllowedTime = Time.time + InitialsInputDelay;
        SetVisible(startText, false);
        menu.ShowInitials(Score, new string(initials), initialsCursor);
    }

    private void UpdateInitialsEntry()
    {
        Vector2 stick = navigateAction.ReadValue<Vector2>();
        if (stick.magnitude < StickThreshold)
        {
            stickNextRepeat = 0f;
        }
        else if (Time.time >= stickNextRepeat)
        {
            if (Mathf.Abs(stick.y) >= Mathf.Abs(stick.x))
            {
                int step = stick.y > 0f ? 1 : -1;
                int letter = ((initials[initialsCursor] - 'A' + step) % 26 + 26) % 26;
                initials[initialsCursor] = (char)('A' + letter);
            }
            else
            {
                initialsCursor = Mathf.Clamp(initialsCursor + (stick.x > 0f ? 1 : -1), 0, initials.Length - 1);
            }

            stickNextRepeat = Time.time + (stickNextRepeat == 0f ? StickFirstRepeat : StickRepeat);
            menu.SetInitials(new string(initials), initialsCursor);
        }

        if (Time.time >= initialsAllowedTime && startAction.WasPressedThisFrame())
        {
            enteringInitials = false;
            SaveScore(new string(initials));
            ShowStartScreen();
        }
    }

    private void ShowStartScreen()
    {
        restartAllowedTime = Time.time + (hasPlayed ? restartDelay : 0f);
        PlayerHealth.Instance?.SetHudVisible(false);
        SetVisible(controlPanel, false);
        if (menu != null)
        {
            SetVisible(startText, false);
            if (hasPlayed)
            {
                menu.ShowResults(Score, HuntLeaderboard.BestScore, newRecord, fishCaught, submarinesDestroyed,
                                 missilesIntercepted, HuntLeaderboard.Entries, lastRank, lastEntry);
            }
            else
            {
                menu.ShowStart();
            }

            return;
        }

        SetVisible(startText, true);
        RefreshStartText();
    }

    /// <summary>Retire poissons, sous-marins et missiles, et relance les délais d'apparition.</summary>
    private static void ResetWorld()
    {
        foreach (FishSpawner spawner in FindObjectsByType<FishSpawner>())
        {
            spawner.ResetSpawner();
        }

        foreach (SubmarineSpawner spawner in FindObjectsByType<SubmarineSpawner>())
        {
            spawner.ResetSpawner();
        }

        foreach (EnemyMissile missile in FindObjectsByType<EnemyMissile>())
        {
            Destroy(missile.gameObject);
        }
    }

    private void AddPoints(ScoreEvent scoreEvent, int fishPoints)
    {
        switch (scoreEvent)
        {
            case ScoreEvent.FishCaptured: fishCaught++; break;
            case ScoreEvent.SubmarineDestroyed: submarinesDestroyed++; break;
            case ScoreEvent.MissileIntercepted: missilesIntercepted++; break;
        }

        Score += scoreEvent switch
        {
            ScoreEvent.FishCaptured => fishPoints,
            ScoreEvent.SubmarineDestroyed => submarinePoints,
            ScoreEvent.MissileIntercepted => missilePoints,
            _ => 0
        };
        RefreshScoreText();
    }

    // ---------- Affichage ----------

    private void RefreshStartText()
    {
        if (startText == null)
        {
            return;
        }

        string message = Loc.Tr("SEA WOLF HUNT\n<size=60%>Appuyez sur une gâchette pour commencer</size>");
        if (hasPlayed)
        {
            message = Loc.T("SCORE FINAL", "FINAL SCORE") + $" : {Score}\n\n" + message;
        }

        startText.text = message;
    }

    private void RefreshScoreText()
    {
        hud?.Set(TimeRemaining, Score);

        if (timeText != null)
        {
            timeText.text = Mathf.CeilToInt(TimeRemaining).ToString();
        }

        if (scoreText != null)
        {
            scoreText.text = Score.ToString();
        }
    }

    private static void SetVisible(Component target, bool visible)
    {
        if (target != null)
        {
            SetVisible(target.gameObject, visible);
        }
    }

    private static void SetVisible(GameObject target, bool visible)
    {
        if (target != null && target.activeSelf != visible)
        {
            target.SetActive(visible);
        }
    }
}
