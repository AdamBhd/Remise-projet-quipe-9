using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Interface de la partie (scène SeawolfEscape_Game), affichée par la caméra du jeu :
/// rappel des commandes affiché toute la partie, et écran de fin de partie (score total, distance
/// parcourue, détail du score, record local et « nouveau record » ; B / Y / Menu : menu ; grip droit maintenu : micro).
/// En partie, la distance, les coquillages et les obstacles détruits sont affichés dans le coin supérieur gauche
/// (EscapeScoreCounters).
/// En fin de partie, le décompte du score : ces compteurs se rassemblent au centre et se
/// vident dans le score (une touche l'interrompt, une autre passe à la suite) ; puis l'écran de fin : comme dans
/// Sea Wolf Hunt, le joueur saisit ses initiales (joystick, gâchette pour valider), puis le top 10 s'affiche
/// (EscapeLeaderboardView) et n'importe quelle touche relance une partie.
/// </summary>
public class EscapeHud : MonoBehaviour
{
    [Tooltip("Canvas affiché par la caméra du jeu (Screen Space - Camera), assignée à l'exécution")]
    [SerializeField] private Canvas canvas;

    [Header("Rappel des commandes")]
    [SerializeField] private CanvasGroup controlsHint;

    [Header("Fin de partie")]
    [SerializeField] private CanvasGroup gameOverPanel;
    [SerializeField] private TextMeshProUGUI distanceLabel;
    [Tooltip("Texte de la distance ({0} = mètres) ; chasse fixe pour la police arcade")]
    [SerializeField] private string distanceFormat = "<mspace=0.6em>DISTANCE  {0} M</mspace>";
    [SerializeField] private TextMeshProUGUI scoreLabel;
    [Tooltip("Texte du score total ({0} = points)")]
    [SerializeField] private string scoreFormat = "<mspace=0.6em>SCORE  {0}</mspace>";
    [SerializeField] private TextMeshProUGUI detailsLabel;
    [Tooltip("Détail du score ({0} = coquillages, {1} = obstacles détruits) ; chasse fixe : la police arcade n'a pas d'espace")]
    [SerializeField] private string detailsFormat = "<mspace=0.55em>{0} COQUILLAGES  ·  {1} OBSTACLES DÉTRUITS</mspace>";
    [SerializeField] private TextMeshProUGUI recordLabel;
    [Tooltip("Record battu ({0} = nouveau record)")]
    [SerializeField] private string newRecordFormat = "<mspace=0.55em>NOUVEAU RECORD !  {0}</mspace>";
    [Tooltip("Record local, non battu ({0} = points)")]
    [SerializeField] private string recordFormat = "<mspace=0.55em>RECORD  {0}</mspace>";
    [Tooltip("Délai avant l'écran de fin, le temps de voir l'explosion")]
    [SerializeField] private float gameOverDelay = 1.3f;
    [SerializeField] private InputAction restartAction = new InputAction("Restart", InputActionType.Button);

    [Header("Compteurs et décompte du score")]
    [Tooltip("Distance, coquillages et obstacles détruits en partie, décompte du score en fin de partie ; vide : écran de fin directement")]
    [SerializeField] private EscapeScoreCounters counters;
    [Tooltip("Délai avant qu'une touche puisse interrompre le décompte (évite qu'un tir de la fin de partie le saute)")]
    [SerializeField] private float skipDelay = 0.35f;
    [Tooltip("Pause sur le score final avant l'écran de fin, quand le décompte n'a pas été interrompu")]
    [SerializeField] private float tallyHold = 1.2f;

    [Header("Classement")]
    [Tooltip("Saisie des initiales et top 10 ; vide : le score est enregistré avec les dernières initiales")]
    [SerializeField] private EscapeLeaderboardView leaderboard;
    [Tooltip("Délai avant de pouvoir valider les initiales, une fois la saisie affichée (la touche précédente retombe)")]
    [SerializeField] private float initialsInputDelay = 0.6f;
    [Tooltip("Délai avant de pouvoir rejouer, une fois le top 10 affiché")]
    [SerializeField] private float restartDelay = 0.6f;

    private enum Phase { Waiting, Tally, Initials, Results }

    private const float StickThreshold = 0.6f;
    private const float StickFirstRepeat = 0.4f;
    private const float StickRepeat = 0.15f;

    private EscapeGameFlow flow;
    private float playingSince = -1f;
    private float gameOverSince = -1f;
    private float startDistance;
    private Phase phase;
    private float resultsSince;
    private float tallySince;
    private bool tallySkipped;
    private float panelSince = -1f;
    private float initialsSince;
    private readonly char[] initials = new char[ArcadeLeaderboard.InitialsLength];
    private int initialsCursor;
    private float stickNextRepeat;
    private InputAction stickAction;
    private InputAction validateAction;

    private void Awake()
    {
        restartAction = ArcadeInputBindings.OrDefault(restartAction, ArcadeInputBindings.CreateAnyButtonAction);
        stickAction = ArcadeInputBindings.CreateStickAction("Initials");
        validateAction = ArcadeInputBindings.CreateFireAction();
    }

    private void OnEnable()
    {
        restartAction.Enable();
        stickAction.Enable();
        validateAction.Enable();
    }

    private void OnDisable()
    {
        restartAction.Disable();
        stickAction.Disable();
        validateAction.Disable();
    }

    private void Start()
    {
        flow = EscapeGameFlow.Instance;
        if (canvas != null && flow != null && flow.GameCamera != null)
        {
            canvas.worldCamera = flow.GameCamera;
            // Interface collée au plan de coupe proche : rien (bateau percuté contre la caméra…) ne passe devant
            canvas.planeDistance = flow.GameCamera.nearClipPlane + 0.005f;
        }
        if (controlsHint != null) controlsHint.alpha = 0f;
        if (gameOverPanel != null) gameOverPanel.alpha = 0f;
    }

    private void Update()
    {
        if (flow == null) return;

        if (flow.Current == EscapeGameFlow.State.GameOver)
        {
            UpdateGameOver();
            return;
        }
        bool playing = flow.Current == EscapeGameFlow.State.Playing;
        if (counters != null)
        {
            EscapeScore score = EscapeScore.Instance;
            counters.UpdateInGame(playing, score != null ? score.Distance : 0f, score != null ? score.Shells : 0,
                score != null ? score.ObstaclesDestroyed : 0);
        }
        if (!playing) return;

        if (playingSince < 0f)
        {
            playingSince = Time.time;
            startDistance = flow.Scroller.Distance;
        }
        if (controlsHint != null)
        {
            float elapsed = Time.time - playingSince;
            // Reste affiché toute la partie (apparition en fondu seulement)
            controlsHint.alpha = Mathf.Clamp01(elapsed / 0.4f);
        }
    }

    private void UpdateGameOver()
    {
        if (gameOverSince < 0f)
        {
            gameOverSince = Time.time;
            if (controlsHint != null) controlsHint.alpha = 0f;
            ShowScore();
        }

        float shown = Time.time - gameOverSince - Mathf.Max(gameOverDelay, flow.GameOverPanelDelay);
        if (gameOverPanel != null) gameOverPanel.alpha = panelSince < 0f ? 0f : Mathf.Clamp01((Time.time - panelSince) / 0.5f);
        if (shown < 0f) return;

        switch (phase)
        {
            case Phase.Waiting:
                phase = Phase.Tally;
                tallySince = Time.time;
                tallySkipped = false;
                if (counters != null) counters.BeginTally(EscapeScore.Instance);
                else ShowPanel();
                break;
            case Phase.Tally:
                UpdateTally();
                break;
            case Phase.Initials:
                UpdateInitials();
                break;
            case Phase.Results:
                if (Time.time - resultsSince > restartDelay && restartAction.WasPressedThisFrame()) flow.Restart();
                break;
        }
    }

    // ---------- Décompte du score ----------

    // Une touche interrompt le décompte (valeurs finales) ; une autre, ou la fin de la pause, passe à l'écran de fin
    private void UpdateTally()
    {
        if (counters != null && panelSince < 0f)
        {
            bool press = Time.time - tallySince > skipDelay && restartAction.WasPressedThisFrame();
            switch (counters.Current)
            {
                case EscapeScoreCounters.Stage.Gather:
                case EscapeScoreCounters.Stage.Count:
                    if (press)
                    {
                        counters.Skip();
                        tallySkipped = true;
                    }
                    break;
                case EscapeScoreCounters.Stage.Done:
                    if (press || (!tallySkipped && counters.StageTime >= tallyHold)) counters.BeginExit();
                    break;
                case EscapeScoreCounters.Stage.Exit:
                    // L'écran de fin apparaît quand les compteurs arrivent à leur place
                    if (counters.ExitProgress >= 0.55f) ShowPanel();
                    break;
                default:
                    ShowPanel();
                    break;
            }
            return;
        }

        // L'écran de fin s'affiche (les compteurs glissent vers lui) : saisie des initiales ensuite
        if (panelSince >= 0f && Time.time - panelSince >= 0.5f)
        {
            if (leaderboard != null) BeginInitials();
            else
            {
                // Sans écran de saisie : dernières initiales utilisées
                EscapeScore.Instance?.Submit(EscapeScore.Leaderboard.LastInitials);
                ShowResults(-1);
            }
        }
    }

    private void ShowPanel()
    {
        if (panelSince >= 0f) return;
        panelSince = Time.time;
        // Dernières initiales chargées avant que le panneau devienne visible (sinon « AAA » de la scène apparaît)
        if (leaderboard != null) LoadInitials();
    }

    // ---------- Initiales ----------

    private void LoadInitials()
    {
        EscapeScore.Leaderboard.LastInitials.CopyTo(0, initials, 0, initials.Length);
        initialsCursor = 0;
        leaderboard.ShowEntry(new string(initials), initialsCursor);
    }

    private void BeginInitials()
    {
        phase = Phase.Initials;
        initialsSince = Time.time;
        stickNextRepeat = 0f;
    }

    // Joystick haut / bas : lettre ; gauche / droite : position ; gâchette : valider
    private void UpdateInitials()
    {
        Vector2 stick = stickAction.ReadValue<Vector2>();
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
            leaderboard.SetInitials(new string(initials), initialsCursor);
        }

        if (Time.time - initialsSince >= initialsInputDelay && validateAction.WasPressedThisFrame())
        {
            EscapeScore score = EscapeScore.Instance;
            ShowResults(score != null ? score.Submit(new string(initials)) : -1);
        }
    }

    private void ShowResults(int rank)
    {
        phase = Phase.Results;
        resultsSince = Time.time;
        if (leaderboard == null) return;
        EscapeScore score = EscapeScore.Instance;
        var player = new ArcadeLeaderboard.Entry
        {
            initials = ArcadeLeaderboard.Sanitize(new string(initials)),
            score = score != null ? score.Total : 0
        };
        leaderboard.ShowResults(EscapeScore.Leaderboard.Entries, rank, player);
    }

    private void ShowScore()
    {
        EscapeScore score = EscapeScore.Instance;
        float distance = score != null ? score.Distance : flow.Scroller.Distance - startDistance;
        if (distanceLabel != null) distanceLabel.text = string.Format(distanceFormat, Mathf.FloorToInt(distance));
        if (score == null) return;

        if (scoreLabel != null) scoreLabel.text = string.Format(scoreFormat, score.Total);
        if (detailsLabel != null) detailsLabel.text = string.Format(Loc.Tr(detailsFormat), score.Shells, score.ObstaclesDestroyed);
        // Le record est toujours affiché ; battu, il est annoncé avec sa nouvelle valeur
        if (recordLabel != null) recordLabel.text = score.IsNewRecord ? string.Format(Loc.Tr(newRecordFormat), score.Total) : string.Format(recordFormat, score.PreviousRecord);
    }
}
