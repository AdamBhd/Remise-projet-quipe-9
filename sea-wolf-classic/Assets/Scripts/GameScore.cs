using UnityEngine;
using TMPro;

public class GameScore : MonoBehaviour
{
    public static GameScore Instance { get; private set; }

    private const string HighScoreKey = "SeaWolf.HighScore";

    [Header("UI")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI gameOverScoreText;
    [SerializeField] private TextMeshProUGUI highScoreText;

    private int currentScore = 0;
    private int highScoreValue;
    private bool isGameActive;

    public int ScoreValue => currentScore;
    public int HighScoreValue => highScoreValue;

    private void Awake()
    {
        // Singleton pour pouvoir y accéder facilement depuis n'importe quel script
        if (Instance != null && Instance != deathCheck())
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        highScoreValue = PlayerPrefs.GetInt(HighScoreKey, 0);
    }

    private void Start()
    {
        UpdateScoreDisplay();
        UpdateHighScoreDisplay();
    }

    public void AddScore(int points)
    {
        if (!isGameActive) return;

        currentScore += points;
        UpdateScoreDisplay();
    }

    public void StartGame()
    {
        currentScore = 0;
        isGameActive = true;
        UpdateScoreDisplay();
    }

    public void EndGame()
    {
        isGameActive = false;

        if (currentScore > highScoreValue)
        {
            highScoreValue = currentScore;
            PlayerPrefs.SetInt(HighScoreKey, highScoreValue);
            PlayerPrefs.Save();
        }

        UpdateGameOverDisplay();
    }

    private void UpdateScoreDisplay()
    {
        if (scoreText != null)
        {
            scoreText.text = $"{currentScore:D4}"; 
        }
    }

    private void UpdateGameOverDisplay()
    {
        if (gameOverScoreText != null)
        {
            gameOverScoreText.text = $"{currentScore:D4}";
        }

        UpdateHighScoreDisplay();
    }

    private void UpdateHighScoreDisplay()
    {
        if (highScoreText != null)
        {
            highScoreText.text = $"{highScoreValue:D4}";
        }
    }

    private GameObject deathCheck() => gameObject;
}