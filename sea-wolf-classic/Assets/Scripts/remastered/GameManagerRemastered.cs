using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections;

public class GameManagerRemastered : MonoBehaviour, IArcadeGameSession
{
    public static GameManagerRemastered Instance;
    public static event System.Action OnGameReset;

    public const string HighScoreKey = "SeaWolfRemastered.HighScore";
    public const string HighScoreInfiniteKey = "SeaWolfRemastered.HighScore.Infinite";

    private static bool launchInfiniteMode = false;

    public enum GameMode { Timed, Infinite }

    [Header("Mode de Jeu")]
    public GameMode currentMode = GameMode.Timed;

    [Header("Phases Progressives")]
    public int currentPhase = 1;
    private int previousPhase = 1;

    [Header("HUD")]
    public TextMeshProUGUI scoreText;
    public TextMeshProUGUI timerText;
    public TextMeshProUGUI comboMultiplierText;
    public TextMeshProUGUI bonusTimeAlertText;
    public GameObject crosshairUI;

    [Header("Écran Game Over")]
    public GameObject gameOverPanel;
    public TextMeshProUGUI finalScoreText;

    [Header("Valeurs")]
    public int score = 0;
    public int highScore = 0;
    public int lives = 3;
    public float initialTime = 60f;
    public float timeLeft = 60f;
    public bool isPlaying = true;

    /// <summary>Partie en cours : le bouton retour demande confirmation (ArcadePause).</summary>
    public bool IsGameInProgress => isPlaying;
    public int currentCombo = 0;

    [Header("Temps Bonus (Timed)")]
    public int bonusScoreThreshold = 4500;
    public float bonusTimeAmount = 30f;
    private bool bonusGranted = false;

    [Header("Effet dégat")]
    public Image damageFlashImage;
    public float flashDuration = 0.5f;

    [Header("Vies UI (Icônes)")]
    [SerializeField] private GameObject[] lifeIcons;

    [Header("Entrées (fin de partie)")]
    [Tooltip("Rejouer : gâchette, Espace ou bouton Sud. Sans binding, les bindings par défaut sont utilisés.")]
    [SerializeField] private InputAction restartAction = new InputAction("Restart", InputActionType.Button);

    [Tooltip("Mode infini : bouton A / X, touche I ou bouton Ouest. Sans binding, les bindings par défaut sont utilisés.")]
    [SerializeField] private InputAction infiniteModeAction = new InputAction("InfiniteMode", InputActionType.Button);

    [Tooltip("Délai avant que les boutons de fin de partie répondent (évite de relancer en tirant encore)")]
    [SerializeField] private float gameOverInputDelay = 1f;

    [Tooltip("Dans le périscope : délai, en secondes, entre la fin du fondu d'ouverture et le début de la partie")]
    [SerializeField, Min(0f)] private float startDelay = 0.5f;

    [Header("Combo Score Multiplier")]
    public float comboWindow = 0.75f;

    [Tooltip("Combo Duration")]
    public float maxComboDuration = 1f;

    private float comboTimer = 0f;

    [Header("Recharge Automatique")]
    private int consecutiveHitsThisClip = 0;

    private Coroutine bonusAlertRoutine;
    private float gameOverTime;
    private bool isRestarting;
    private RebornMenus menus;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        restartAction = ArcadeInputBindings.OrDefault(restartAction, ArcadeInputBindings.CreateFireAction);
        infiniteModeAction = ArcadeInputBindings.OrDefault(infiniteModeAction, CreateInfiniteModeAction);

        SetFoveation(foveationLevel);
    }

    void OnEnable()
    {
        restartAction.Enable();
        infiniteModeAction.Enable();
    }

    void OnDisable()
    {
        restartAction.Disable();
        infiniteModeAction.Disable();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        SetFoveation(0f);
    }

    // Foveated rendering (Quest) : les bords de l'image sont rendus en moins bonne qualité, le centre reste net.
    // Réglé seulement pendant Sea Wolf Remastered ; remis à zéro en quittant la scène pour ne pas toucher aux autres jeux.
    [Header("Performances (casque)")]
    [Tooltip("Niveau de foveated rendering pendant ce jeu : 0 = désactivé, 1 = maximum")]
    [SerializeField, Range(0f, 1f)] private float foveationLevel = 1f;

    private static readonly System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem> displaySubsystems =
        new System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem>();

    private static void SetFoveation(float level)
    {
        displaySubsystems.Clear();
        SubsystemManager.GetSubsystems(displaySubsystems);
        foreach (var display in displaySubsystems)
        {
            if (display.running) display.foveatedRenderingLevel = level;
        }
    }

    private static InputAction CreateInfiniteModeAction()
    {
        var action = new InputAction("InfiniteMode", InputActionType.Button);
        action.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
        action.AddBinding("<XRController>{LeftHand}/{PrimaryButton}");
        action.AddBinding("<Keyboard>/i");
        action.AddBinding("<Gamepad>/buttonWest");
        return action;
    }

    void Start()
    {
        Time.timeScale = 1f;

        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (bonusTimeAlertText != null) bonusTimeAlertText.gameObject.SetActive(false);
        if (crosshairUI != null) crosshairUI.SetActive(true);

        currentPhase = 1;
        previousPhase = 1;
        score = 0;
        lives = 3;
        isPlaying = true;
        currentCombo = 0;
        bonusGranted = false;

        if (launchInfiniteMode)
        {
            currentMode = GameMode.Infinite;
            timeLeft = 0f;
            launchInfiniteMode = false;
            highScore = PlayerPrefs.GetInt(HighScoreInfiniteKey, 0);
        }
        else
        {
            currentMode = GameMode.Timed;
            timeLeft = initialTime;
            highScore = PlayerPrefs.GetInt(HighScoreKey, 0);
        }

        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;

        DestroyLeftovers();
        UpdateUI();

        if (EnvironmentController.Instance != null)
        {
            EnvironmentController.Instance.SetPhase(1);
        }

        // Écrans de début et de fin (gâchette pour commencer, initiales, top 10) : la partie attend la gâchette
        Canvas canvas = gameOverPanel != null ? gameOverPanel.GetComponentInParent<Canvas>() : null;
        if (canvas == null && scoreText != null) canvas = scoreText.GetComponentInParent<Canvas>();
        if (canvas != null && menus == null)
        {
            menus = RebornMenus.Create(canvas, this);
            isPlaying = false;
            if (crosshairUI != null) crosshairUI.SetActive(false);
        }

        // L'écran de début s'affiche tout de suite, avant que l'environnement n'apparaisse (le fondu du périscope
        // le recouvre) ; la gâchette n'est lue qu'une fois l'image visible (voir RebornMenus)
        if (menus != null) menus.ShowTitle();
        else StartCoroutine(BeginWhenVisible());
    }

    private IEnumerator BeginWhenVisible()
    {
        if (PeriscopeView.Instance != null)
        {
            Camera head = Camera.main;
            ScreenFader fader = head != null ? head.GetComponent<ScreenFader>() : null;
            yield return null;
            while (fader != null && fader.Alpha > 0.01f) yield return null;
            if (startDelay > 0f) yield return new WaitForSeconds(startDelay);
        }

        if (menus != null) menus.ShowTitle();
        else isPlaying = true;
    }

    private void DestroyLeftovers()
    {
        Scene own = gameObject.scene;
        foreach (Target ship in FindObjectsByType<Target>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (ship.gameObject.scene != own) Destroy(ship.transform.root.gameObject);
        foreach (MineMovement mine in FindObjectsByType<MineMovement>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (mine.gameObject.scene != own) Destroy(mine.transform.root.gameObject);
        foreach (EnemyTorpedo torpedo in FindObjectsByType<EnemyTorpedo>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (torpedo.gameObject.scene != own) Destroy(torpedo.transform.root.gameObject);
        foreach (Torpedo3D torpedo in FindObjectsByType<Torpedo3D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (torpedo.gameObject.scene != own) Destroy(torpedo.transform.root.gameObject);
    }

    void Update()
    {
        if (!isPlaying)
        {
            // Avec les écrans de début / fin, ce sont eux qui lisent la gâchette
            if (menus != null) return;

            if (gameOverPanel != null && gameOverPanel.activeSelf && Time.time >= gameOverTime + gameOverInputDelay)
            {
                if (restartAction.WasPressedThisFrame()) RestartGame();
                else if (infiniteModeAction.WasPressedThisFrame()) StartInfiniteMode();
            }
            return;
        }

        if (currentCombo > 0)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f)
            {
                ResetCombo();
            }
        }

        if (currentMode == GameMode.Timed)
        {
            timeLeft -= Time.deltaTime;
            if (timeLeft <= 0f)
            {
                timeLeft = 0f;
                GameOver();
                return;
            }

            int targetPhase;
            if (timeLeft <= 20f) targetPhase = 3;
            else if (timeLeft <= 40f) targetPhase = 2;
            else targetPhase = 1;

            if (targetPhase > currentPhase)
            {
                currentPhase = targetPhase;
            }
        }
        else
        {
            timeLeft += Time.deltaTime;

            int targetPhase;
            if (timeLeft >= 75f) targetPhase = 3;
            else if (timeLeft >= 30f) targetPhase = 2;
            else targetPhase = 1;

            if (targetPhase > currentPhase)
            {
                currentPhase = targetPhase;
            }
        }

        if (currentPhase != previousPhase)
        {
            previousPhase = currentPhase;
            OnPhaseChanged(currentPhase);
        }

        UpdateUI();
    }

    private void OnPhaseChanged(int newPhase)
    {
        if (EnvironmentController.Instance != null)
        {
            EnvironmentController.Instance.SetPhase(newPhase);
        }
    }

    /// <summary>Lance une partie depuis les écrans de début / fin (RebornMenus).</summary>
    public void BeginSession(GameMode mode)
    {
        ResetSession(mode);
    }

    public void StartInfiniteMode()
    {
        ResetSession(GameMode.Infinite);
    }

    public void RestartGame()
    {
        ResetSession(GameMode.Timed);
    }

    private void ResetSession(GameMode mode)
    {
        currentMode = mode;
        score = 0;
        lives = 3;
        currentCombo = 0;
        currentPhase = 1;
        previousPhase = 1;
        bonusGranted = false;
        isPlaying = true;

        timeLeft = (currentMode == GameMode.Timed) ? initialTime : 0f;

        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (crosshairUI != null) crosshairUI.SetActive(true);
        if (bonusTimeAlertText != null) bonusTimeAlertText.gameObject.SetActive(false);

        OnGameReset?.Invoke();

        UpdateUI();

        if (EnvironmentController.Instance != null)
        {
            EnvironmentController.Instance.SetPhase(1);
        }
    }

    public void RegisterHit()
    {
        consecutiveHitsThisClip++;
        if (consecutiveHitsThisClip >= 4)
        {
            consecutiveHitsThisClip = 0;
            FireController fireCtrl = FindAnyObjectByType<FireController>();
            if (fireCtrl != null)
            {
                fireCtrl.InstantReload();
            }
        }

        if (currentCombo == 0)
        {
            currentCombo = 1;
            comboTimer = comboWindow;
        }
        else
        {
            currentCombo = Mathf.Min(currentCombo + 1, 4);
            comboTimer = (currentCombo == 4) ? maxComboDuration : comboWindow;
        }

        UpdateUI();
    }

    public void ResetCombo()
    {
        currentCombo = 0;
        comboTimer = 0f;
        UpdateUI();
    }

    public void ResetClipCombo()
    {
        consecutiveHitsThisClip = 0;
    }

    public void AddScore(int amount)
    {
        int multiplier = Mathf.Clamp(currentCombo, 1, 4);
        score += amount * multiplier;

        if (currentMode == GameMode.Timed && !bonusGranted && score >= bonusScoreThreshold)
        {
            bonusGranted = true;
            timeLeft += bonusTimeAmount;
            ShowBonusTimeAlert(Loc.Tr("+30s TEMPS BONUS !"));
            if (RemasteredAudio.Instance != null) RemasteredAudio.Instance.PlayTimeBonus();
        }

        UpdateUI();
    }

    public void LoseLife()
    {
        lives--;
        ResetCombo();
        ResetClipCombo();
        UpdateUI();
        StartCoroutine(FlashRoutine());
        if (RemasteredAudio.Instance != null) RemasteredAudio.Instance.PlayPlayerHit();

        if (lives <= 0)
        {
            lives = 0;
            UpdateLivesUI(0);
            GameOver();
        }
    }

    private void ShowBonusTimeAlert(string message)
    {
        if (bonusTimeAlertText == null) return;
        if (bonusAlertRoutine != null) StopCoroutine(bonusAlertRoutine);
        bonusAlertRoutine = StartCoroutine(BonusAlertFlashRoutine(message));
    }

    private IEnumerator BonusAlertFlashRoutine(string message)
    {
        bonusTimeAlertText.gameObject.SetActive(true);
        bonusTimeAlertText.text = message;

        for (int i = 0; i < 4; i++)
        {
            bonusTimeAlertText.alpha = 1f;
            yield return new WaitForSeconds(0.25f);
            bonusTimeAlertText.alpha = 0f;
            yield return new WaitForSeconds(0.15f);
        }

        bonusTimeAlertText.gameObject.SetActive(false);
    }

    private IEnumerator FlashRoutine()
    {
        if (damageFlashImage == null) yield break;

        damageFlashImage.color = new Color(1f, 0f, 0f, 0.5f);

        float elapsed = 0f;
        while (elapsed < flashDuration)
        {
            elapsed += Time.deltaTime;
            float currentAlpha = Mathf.Lerp(0.5f, 0f, elapsed / flashDuration);
            damageFlashImage.color = new Color(1f, 0f, 0f, currentAlpha);
            yield return null;
        }

        damageFlashImage.color = new Color(1f, 0f, 0f, 0f);
    }

    private const float MultiplierGap = 30f;

    // Le multiplicateur se colle à la fin du texte du score, quelle que soit sa longueur, avec un petit espace
    private void PlaceMultiplierNextToScore()
    {
        if (!scoreText) return;
        RectTransform scoreRect = scoreText.rectTransform;
        RectTransform multRect = comboMultiplierText.rectTransform;
        if (multRect.parent != scoreRect.parent) return;

        float scoreWidth = scoreText.GetPreferredValues(scoreText.text).x;
        Vector2 pos = multRect.anchoredPosition;
        pos.x = scoreRect.anchoredPosition.x + scoreWidth + MultiplierGap;
        multRect.anchoredPosition = pos;
    }

    void UpdateUI()
    {
        if (scoreText) scoreText.text = $"<color=#FFFFFF>SCORE</color>  <color=#FFB946>{score}</color>";

        UpdateLivesUI(lives);

        if (comboMultiplierText)
        {
            int multiplier = Mathf.Clamp(currentCombo, 1, 4);
            if (multiplier > 1)
            {
                comboMultiplierText.text = (multiplier == 4) ? Loc.Tr("x4 MAX !") : $"x{multiplier}";
                comboMultiplierText.color = (multiplier == 4) ? Color.yellow : Color.white;
            }
            else
            {
                comboMultiplierText.text = "";
            }

            PlaceMultiplierNextToScore();
        }

        if (timerText)
        {
            if (currentMode == GameMode.Timed)
                timerText.text = $"<color=#FFB946>{Mathf.CeilToInt(timeLeft)}S</color>";
            else
                timerText.text = $"<size=60%><color=#82BEDC>SURVIE</color></size> <color=#FFB946>{Mathf.FloorToInt(timeLeft)}S</color>";
        }
    }

    private void GameOver()
    {
        isPlaying = false;

        if (menus != null)
        {
            if (bonusTimeAlertText != null) bonusTimeAlertText.gameObject.SetActive(false);
            if (crosshairUI != null) crosshairUI.SetActive(false);
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            // Le record est enregistré avec les initiales (ArcadeLeaderboard), pas ici
            menus.ShowGameOver(score, currentMode == GameMode.Infinite, timeLeft);
            return;
        }

        string activeKey = (currentMode == GameMode.Infinite) ? HighScoreInfiniteKey : HighScoreKey;
        if (score > highScore)
        {
            highScore = score;
            PlayerPrefs.SetInt(activeKey, highScore);
            PlayerPrefs.Save();
        }

        if (bonusTimeAlertText != null) bonusTimeAlertText.gameObject.SetActive(false);

        if (crosshairUI != null)
        {
            crosshairUI.SetActive(false);
        }

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
        }

        if (finalScoreText != null)
        {
            if (currentMode == GameMode.Infinite)
            {
                int totalSeconds = Mathf.FloorToInt(timeLeft);
                int minutes = totalSeconds / 60;
                int seconds = totalSeconds % 60;

                finalScoreText.text = $"{score}\n<size=60%><color=#82BEDC>SURVIE :</color> <color=#FFB946>{minutes}m {seconds:00}s</color></size>";
            }
            else
            {
                finalScoreText.text = $"{score}";
            }
        }

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    public void UpdateLivesUI(int currentLives)
    {
        if (lifeIcons == null || lifeIcons.Length == 0) return;

        for (int i = 0; i < lifeIcons.Length; i++)
        {
            if (lifeIcons[i] != null)
            {
                lifeIcons[i].SetActive(i < currentLives);
            }
        }
    }
}