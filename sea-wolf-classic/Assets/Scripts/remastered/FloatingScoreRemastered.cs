using UnityEngine;
using TMPro;

public class FloatingScoreRemastered : MonoBehaviour
{
    [SerializeField] private TMP_Text scoreLabel;
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float duration = 1f;

    [Header("Taille & Distance")]
    [Tooltip("Distance de référence où l'échelle vaut 1")]
    [SerializeField] private float referenceDistance = 20f;
    [Tooltip("Échelle de base du texte")]
    [SerializeField] private float baseScale = 1f;
    [Tooltip("Facteur d'agrandissement avec la distance (1 = taille écran constante, >1 = encore plus gros au loin)")]
    [SerializeField] private float distanceScaleFactor = 1f;

    private Color initialColor;
    private float timer = 0f;
    private Transform targetCam;

    void Awake()
    {
        if (scoreLabel == null) scoreLabel = GetComponent<TMP_Text>();
        if (scoreLabel != null) initialColor = scoreLabel.color;
    }

    void Start()
    {
        if (PeriscopeController.PlayerView != null)
        {
            targetCam = PeriscopeController.PlayerView;
        }
        else if (Camera.main != null)
        {
            targetCam = Camera.main.transform;
        }

        AlignAndScale();
    }

    public void Setup(int points, int multiplier)
    {
        if (scoreLabel == null) return;

        int total = points * multiplier;
        scoreLabel.text = multiplier > 1 ? $"+{total} <size=70%>(x{multiplier})</size>" : $"+{total}";

        if (multiplier >= 4)
            scoreLabel.color = new Color(1f, 0.2f, 0f); // Rouge
        else if (multiplier > 1)
            scoreLabel.color = new Color(0f, 1f, 0.8f); // Cyan 
        else
            scoreLabel.color = new Color(1f, 0.75f, 0.2f); // Jaune

        initialColor = scoreLabel.color;
    }

    void Update()
    {
        transform.position += Vector3.up * moveSpeed * Time.deltaTime;

        AlignAndScale();

        timer += Time.deltaTime;
        float t = timer / duration;

        if (scoreLabel != null)
        {
            scoreLabel.color = new Color(initialColor.r, initialColor.g, initialColor.b, Mathf.Lerp(1f, 0f, t));
        }

        if (timer >= duration)
        {
            Destroy(gameObject);
        }
    }

    private void AlignAndScale()
    {
        if (targetCam == null)
        {
            if (PeriscopeController.PlayerView != null) targetCam = PeriscopeController.PlayerView;
            else if (Camera.main != null) targetCam = Camera.main.transform;
        }

        if (targetCam != null)
        {
            transform.rotation = targetCam.rotation;

            float dist = Vector3.Distance(transform.position, targetCam.position);

            float scaleMultiplier = Mathf.Pow(dist / referenceDistance, distanceScaleFactor);
            transform.localScale = Vector3.one * (baseScale * scaleMultiplier);
        }
    }
}