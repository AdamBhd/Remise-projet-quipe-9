using UnityEngine;
using UnityEngine.Serialization;
using TMPro;

public class GameTimer : MonoBehaviour, IArcadeGameSession
{
    public enum GameState
    {
        InGame,
        GameOver
    }

    [Header("Configuration")]
    [SerializeField] private TextMeshProUGUI timerDisplay;
    [SerializeField] private TextMeshProUGUI stateDisplay;
    [FormerlySerializedAs("bonusDisplay")]
    [SerializeField] private TextMeshProUGUI extendedTimeDisplay;
    [SerializeField] private float timeRemaining = 60f; // Durée de la partie en secondes
    [SerializeField] private bool countUp = false;      // Cocher pour faire un chrono au lieu d'un compte à rebours
    [SerializeField] private int bonusScoreThreshold = 1000;
    [SerializeField] private float bonusTime = 20f;
    [SerializeField] private GameObject inGameCanvas;
    [SerializeField] private GameObject gameOverCanvas;

    [Header("Fin de partie")]
    [Tooltip("Délai après la fin d'une partie avant de pouvoir en relancer une, en secondes")]
    [SerializeField, Min(0f)] private float restartDelay = 3f;

    [Tooltip("Invitation à relancer (ex. PRESS BUTTON), cachée pendant ce délai")]
    [SerializeField] private GameObject restartPrompt;

    [Header("Spawners")]
    [SerializeField] private MineSpawner mineSpawner;
    [SerializeField] private ShipSpawner shipSpawner;

    private string gameOverText = "GAME OVER";
    private bool isTimerRunning = false;
    private bool bonusArmed;
    private bool bonusUsed;
    private float gameDuration;
    private float gameOverTime = float.NegativeInfinity;
    private float elapsedInGame;

    /// <summary>
    /// Avancement de la partie, de 0 (début) à 1 (durée de base écoulée ; reste à 1 pendant le temps bonus).
    /// Sert aux spawners pour augmenter la cadence au fil de la partie.
    /// </summary>
    public float GameProgress => CurrentState == GameState.InGame && gameDuration > 0f
        ? Mathf.Clamp01(elapsedInGame / gameDuration)
        : 0f;

    public GameState CurrentState { get; private set; } = GameState.GameOver;

    /// <summary>Partie en cours : le bouton retour demande confirmation (ArcadePause).</summary>
    public bool IsGameInProgress => CurrentState == GameState.InGame;

    /// <summary>Une partie peut être lancée : écran de fin, une fois le délai après la partie précédente écoulé.</summary>
    public bool CanBeginGame => CurrentState == GameState.GameOver && Time.time >= gameOverTime + restartDelay;

    private void Awake()
    {
        gameDuration = timeRemaining;

        if (mineSpawner == null)
        {
            mineSpawner = FindAnyObjectByType<MineSpawner>(FindObjectsInactive.Include);
        }

        if (shipSpawner == null)
        {
            shipSpawner = FindAnyObjectByType<ShipSpawner>(FindObjectsInactive.Include);
        }
    }

    private void Start()
    {
        SetState(GameState.GameOver);
        UpdateDisplay(timeRemaining);
    }

    public void BeginGame()
    {
        if (!CanBeginGame) return;

        ClearPlayfield();
        foreach (WeaponController weapon in FindObjectsByType<WeaponController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            weapon.ResetMagazine();
        }
        timeRemaining = gameDuration;
        elapsedInGame = 0f;
        isTimerRunning = true;
        bonusArmed = false;
        bonusUsed = false;
        if (extendedTimeDisplay != null)
        {
            extendedTimeDisplay.gameObject.SetActive(false);
        }

        if (GameScore.Instance != null)
        {
            GameScore.Instance.StartGame();
        }

        SetState(GameState.InGame);
        UpdateDisplay(timeRemaining);
    }

    void Update()
    {
        if (restartPrompt != null && CurrentState == GameState.GameOver) restartPrompt.SetActive(CanBeginGame);

        if (!isTimerRunning) return;

        elapsedInGame += Time.deltaTime;

        if (!bonusArmed && GameScore.Instance != null && GameScore.Instance.ScoreValue >= bonusScoreThreshold)
        {
            bonusArmed = true;
        }

        if (countUp)
        {
            // Mode chronomètre croissant
            timeRemaining += Time.deltaTime;
            UpdateDisplay(timeRemaining);
        }
        else
        {
            // Mode compte à rebours (style arcade)
            if (timeRemaining > 0f)
            {
                timeRemaining -= Time.deltaTime;
                if (timeRemaining <= 0f)
                {
                    timeRemaining = 0f;
                    isTimerRunning = false;
                    OnTimeUp();
                }
                UpdateDisplay(timeRemaining);
            }
        }
    }

    private void UpdateDisplay(float timeToDisplay)
    {
        // Format MM:SS (ex: 01:25) ou juste secondes entières
        int minutes = Mathf.FloorToInt(timeToDisplay / 60f);
        int seconds = Mathf.FloorToInt(timeToDisplay % 60f);

        if (timerDisplay != null)
        {
            timerDisplay.text = string.Format("{0:00}:{1:00}", minutes, seconds);
        }
    }

    private void OnTimeUp()
    {
        if (bonusArmed && !bonusUsed)
        {
            bonusUsed = true;
            bonusArmed = false;
            timeRemaining = bonusTime;
            isTimerRunning = true;

            if (SeaWolfAudio.Instance != null)
            {
                SeaWolfAudio.Instance.PlayTimeBonus();
            }

            if (extendedTimeDisplay != null)
            {
                extendedTimeDisplay.gameObject.SetActive(true);
            }

            return;
        }

        SetState(GameState.GameOver);
    }

    private void SetState(GameState newState)
    {
        GameState previousState = CurrentState;
        CurrentState = newState;

        if (newState == GameState.GameOver && previousState == GameState.InGame)
        {
            gameOverTime = Time.time;
            if (GameScore.Instance != null) GameScore.Instance.EndGame();
        }

        if (inGameCanvas != null)
        {
            inGameCanvas.SetActive(newState == GameState.InGame);
        }

        if (gameOverCanvas != null)
        {
            gameOverCanvas.SetActive(newState == GameState.GameOver);
        }

        SetSpawnerActive(mineSpawner, newState == GameState.InGame);
        SetSpawnerActive(shipSpawner, newState == GameState.InGame);

        if (stateDisplay != null)
        {
            stateDisplay.text = newState == GameState.GameOver ? Loc.Tr(gameOverText) : "";
        }
    }

    // Nouvelle partie : les bateaux, mines et torpilles de la partie précédente disparaissent
    private static void ClearPlayfield()
    {
        foreach (TargetShip ship in FindObjectsByType<TargetShip>(FindObjectsSortMode.None)) Destroy(ship.gameObject);
        foreach (TargetMine mine in FindObjectsByType<TargetMine>(FindObjectsSortMode.None)) Destroy(mine.gameObject);
        foreach (SinkingBoat wreck in FindObjectsByType<SinkingBoat>(FindObjectsSortMode.None)) Destroy(wreck.gameObject);
        foreach (Projectile torpedo in FindObjectsByType<Projectile>(FindObjectsSortMode.None)) Destroy(torpedo.gameObject);
    }

    private void SetSpawnerActive(MonoBehaviour spawner, bool isActive)
    {
        if (spawner == null) return;

        spawner.gameObject.SetActive(isActive);
        spawner.enabled = isActive;
    }
}