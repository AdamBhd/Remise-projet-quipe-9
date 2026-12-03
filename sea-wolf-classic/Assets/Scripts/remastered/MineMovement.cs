using UnityEngine;

public class MineMovement : MonoBehaviour
{
    [Header("Vitesses & Points")]
    public float speed = 2.2f;
    public int points = 20;

    [Header("Spawn")]
    public float submergedDepth = 3.5f;
    public float riseSpeed = 3.0f;

    [Header("Rebond & Clapotis (Buoyancy)")]
    public float bounceTension = 22f;
    public float bounceDamping = 4.5f;
    public float bobAmplitude = 0.12f;
    public float bobFrequency = 1.8f;

    [Header("Balancement (Swaying)")]
    public float swayAmplitude = 0.85f;
    public float swayFrequency = 0.9f;
    public float tiltAmount = 4f;

    [Header("Effets Visuels d'impact")]
    [SerializeField] GameObject destroyTorpedoVfx;

    [Header("Feedback Score")]
    public GameObject floatingScorePrefab;
    public Vector3 scoreOffset = new Vector3(0f, 2f, 0f);

    private Vector3 targetPosition;
    private float targetSurfaceY;
    private float currentY;
    private float verticalVelocity = 0f;
    private bool hasBreached = false;

    private Vector3 currentBasePosition;
    private Vector3 perpendicularDirection;
    private float timeOffset;
    private Quaternion initialRotation;

    void Start()
    {
        targetSurfaceY = transform.position.y;
        currentY = targetSurfaceY - submergedDepth;

        initialRotation = transform.rotation;

        // Dans le périscope de la borne, Camera.main est la caméra du casque : on vise le point de vue du jeu
        Transform player = PeriscopeController.PlayerView != null ? PeriscopeController.PlayerView : Camera.main != null ? Camera.main.transform : null;
        if (player != null)
        {
            targetPosition = new Vector3(player.position.x, targetSurfaceY, player.position.z);
        }
        else
        {
            targetPosition = new Vector3(0f, targetSurfaceY, 0f);
        }

        Vector3 startPos = transform.position;
        startPos.y = currentY;
        transform.position = startPos;

        currentBasePosition = new Vector3(startPos.x, targetSurfaceY, startPos.z);

        Vector3 forwardDir = (targetPosition - currentBasePosition).normalized;
        perpendicularDirection = Vector3.Cross(Vector3.up, forwardDir).normalized;

        timeOffset = Random.Range(0f, 10f);
    }

    void Update()
    {
        if (GameManagerRemastered.Instance != null && !GameManagerRemastered.Instance.isPlaying) return;

        if (!hasBreached)
        {
            currentY += riseSpeed * Time.deltaTime;
            if (currentY >= targetSurfaceY)
            {
                hasBreached = true;
                verticalVelocity = riseSpeed * 0.5f;
            }
        }
        else
        {
            float force = (targetSurfaceY - currentY) * bounceTension;
            verticalVelocity += force * Time.deltaTime;
            verticalVelocity = Mathf.Lerp(verticalVelocity, 0f, bounceDamping * Time.deltaTime);
            currentY += verticalVelocity * Time.deltaTime;
        }

        currentBasePosition = Vector3.MoveTowards(currentBasePosition, targetPosition, speed * Time.deltaTime);

        float swayWave = Mathf.Sin((Time.time + timeOffset) * swayFrequency);
        Vector3 newPos = currentBasePosition + (perpendicularDirection * (swayWave * swayAmplitude));

        float continuousBob = hasBreached ? Mathf.Sin((Time.time + timeOffset * 1.5f) * bobFrequency) * bobAmplitude : 0f;
        newPos.y = currentY + continuousBob;
        transform.position = newPos;

        float rollAngle = Mathf.Cos((Time.time + timeOffset) * swayFrequency) * tiltAmount;
        float pitchAngle = (hasBreached ? Mathf.Sin((Time.time + timeOffset * 1.5f) * bobFrequency) : 0f) * (tiltAmount * 0.5f);
        transform.rotation = initialRotation * Quaternion.Euler(pitchAngle, 0f, rollAngle);

        if (Vector3.Distance(currentBasePosition, targetPosition) <= 1.2f)
        {
            HitPlayer();
        }
    }

    public void TakeDamage(int dmg)
    {
        if (GameManagerRemastered.Instance != null)
        {
            GameManagerRemastered.Instance.AddScore(points);
        }

        if (destroyTorpedoVfx != null)
        {
            Instantiate(destroyTorpedoVfx, transform.position, Quaternion.identity);
        }

        if (floatingScorePrefab != null)
        {
            int mult = GameManagerRemastered.Instance != null ? Mathf.Clamp(GameManagerRemastered.Instance.currentCombo, 1, 4) : 1;
            GameObject popup = Instantiate(floatingScorePrefab, transform.position + scoreOffset, Quaternion.identity);
            popup.GetComponent<FloatingScoreRemastered>()?.Setup(points, mult);
        }

        if (RemasteredAudio.Instance != null) RemasteredAudio.Instance.PlayMineHit();
        Destroy(gameObject);
    }

    private void HitPlayer()
    {
        if (GameManagerRemastered.Instance != null)
        {
            GameManagerRemastered.Instance.LoseLife();
        }

        Destroy(gameObject);
    }

    void OnEnable()
    {
        GameManagerRemastered.OnGameReset += HandleGameReset;
    }

    void OnDisable()
    {
        GameManagerRemastered.OnGameReset -= HandleGameReset;
    }

    private void HandleGameReset()
    {
        Destroy(gameObject);
    }
}