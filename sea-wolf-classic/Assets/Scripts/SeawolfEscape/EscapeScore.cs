using UnityEngine;

/// <summary>
/// Score d'une partie de Sea Wolf Escape, affiché seulement à la fin (EscapeHud) :
/// coquillages ramassés × pointsPerShell + distance parcourue × pointsPerMeter + obstacles détruits à la torpille ×
/// pointsPerObstacle. La distance est comptée depuis le début de la partie (fin de l'intro).
/// Les scores sont enregistrés avec les initiales du joueur dans le classement (Leaderboard, saisie sur l'écran de fin
/// par EscapeHud) ; le meilleur est recopié sous HighScoreKey (même clé que GameEntry.highScoreKey) : la fiche du jeu
/// dans le menu affiche ce record local.
/// </summary>
public class EscapeScore : MonoBehaviour
{
    /// <summary>Clé PlayerPrefs du record local, reprise par la fiche du jeu (GameEntry.highScoreKey).</summary>
    public const string HighScoreKey = "SeawolfEscape.HighScore";

    /// <summary>Classement persistant (top 10 affiché en fin de partie).</summary>
    public static readonly ArcadeLeaderboard Leaderboard =
        new ArcadeLeaderboard("sea_wolf_escape_scores.json", HighScoreKey, "SeawolfEscape.LastInitials");

    [Tooltip("Points par coquillage ramassé")]
    [SerializeField] private int pointsPerShell = 25;

    [Tooltip("Points par mètre parcouru")]
    [SerializeField] private float pointsPerMeter = 1f;

    [Tooltip("Points par obstacle détruit à la torpille (mines)")]
    [SerializeField] private int pointsPerObstacle = 100;

    private static EscapeScore instance;
    private EscapeGameFlow flow;
    private float startDistance;
    private float finalDistance = -1f;
    private bool submitted;

    public int PointsPerShell => pointsPerShell;
    public float PointsPerMeter => pointsPerMeter;
    public int PointsPerObstacle => pointsPerObstacle;

    public int Shells { get; private set; }
    public int ObstaclesDestroyed { get; private set; }

    /// <summary>Distance parcourue depuis le début de la partie, en mètres (figée à la fin de la partie).</summary>
    public float Distance
    {
        get
        {
            if (finalDistance >= 0f) return finalDistance;
            if (flow == null || flow.Current != EscapeGameFlow.State.Playing) return 0f;
            return flow.Scroller.Distance - startDistance;
        }
    }

    public int Total => Shells * pointsPerShell + Mathf.FloorToInt(Distance * pointsPerMeter) + ObstaclesDestroyed * pointsPerObstacle;

    /// <summary>Record local avant cette partie.</summary>
    public int PreviousRecord { get; private set; }

    /// <summary>La partie terminée a battu le record local.</summary>
    public bool IsNewRecord { get; private set; }

    public static EscapeScore Instance => instance;

    // Le rechargement du domaine est désactivé en Play Mode : on repart d'un score vide à chaque lancement
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        Leaderboard.Invalidate();
    }

    private void Awake() => instance = this;

    private void Start()
    {
        flow = EscapeGameFlow.Instance;
        PreviousRecord = Leaderboard.BestScore;
        if (flow != null) flow.StateChanged += OnStateChanged;
    }

    private void OnDestroy()
    {
        if (flow != null) flow.StateChanged -= OnStateChanged;
        if (instance == this) instance = null;
    }

    /// <summary>Un coquillage ramassé pendant la partie.</summary>
    public static void AddShell()
    {
        if (instance != null && instance.IsPlaying) instance.Shells++;
    }

    /// <summary>Un obstacle détruit par une torpille pendant la partie.</summary>
    public static void AddDestroyedObstacle()
    {
        if (instance != null && instance.IsPlaying) instance.ObstaclesDestroyed++;
    }

    private bool IsPlaying => flow != null && flow.Current == EscapeGameFlow.State.Playing;

    private void OnStateChanged(EscapeGameFlow.State state)
    {
        if (state == EscapeGameFlow.State.Playing)
        {
            startDistance = flow.Scroller.Distance;
            finalDistance = -1f;
        }
        else if (state == EscapeGameFlow.State.GameOver && finalDistance < 0f)
        {
            finalDistance = flow.Scroller.Distance - startDistance;
            // Le score est enregistré dans le classement une fois les initiales saisies (Submit)
            IsNewRecord = Total > PreviousRecord;
            submitted = false;
        }
    }

    /// <summary>
    /// Enregistre le score de la partie terminée dans le classement, avec ces initiales ; renvoie son rang (0 = premier),
    /// ou -1 s'il est déjà enregistré ou que la partie n'est pas finie.
    /// </summary>
    public int Submit(string initials)
    {
        if (submitted || finalDistance < 0f) return -1;
        submitted = true;
        return Leaderboard.Add(initials, Total);
    }
}
