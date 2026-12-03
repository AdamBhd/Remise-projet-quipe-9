using UnityEngine;
using System;

public class TargetShip : MonoBehaviour
{
    [Header("Mouvement")]
    [SerializeField] private float speed = 5f;
    [SerializeField] private float boundaryX = 12f;
    [Tooltip("Point de sortie optionnel. S'il est assigné, il remplace boundaryX.")]
    [SerializeField] private Transform exitPoint;

    [Header("Score")]
    [SerializeField] private int scoreValue = 100;
    [SerializeField] private GameObject floatingScorePrefab;

    [Header("Explosion")]
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private float explosionDuration = 0.5f;

    [Header("Bateau qui coule")]
    [SerializeField] private GameObject sinkingPrefab;
    [SerializeField] private float sinkingSpeed = 2f;
    [SerializeField] private float sinkingDuration = 0.5f;

    [Header("Son")]
    [Tooltip("PT Boat : déclenche le son de plongée (dive) tant qu'il traverse l'écran, comme sur la borne d'origine")]
    [SerializeField] private bool isPTBoat;

    private int moveDirection = -1; // -1 = gauche, 1 = droite
    private float currentLaneY;
    private float startX;
    private Action<TargetShip> onDestroyCallback;
    private bool isSinking;
    private bool isPlayingDiveSound;
    private float? configuredExitX;
    private float speedMultiplier = 1f;
    private float sizeMultiplier = 1f;

    public float CurrentLaneY => currentLaneY;
    public int MoveDirection => moveDirection;
    /// <summary>Vitesse réelle : vitesse du prefab multipliée par le réglage général du ShipSpawner.</summary>
    public float Speed => speed * speedMultiplier;
    public float BaseSpeed => speed;
    public void ConfigureExitPoint(float exitX) => configuredExitX = exitX;

    private float ExitX => configuredExitX ??
        (exitPoint != null
            ? exitPoint.position.x
            : (moveDirection == -1 ? -boundaryX : boundaryX));

    /// <summary>Part du trajet (apparition -> sortie) déjà parcourue, de 0 à 1.</summary>
    public float TravelProgress
    {
        get
        {
            float totalDistance = Mathf.Abs(ExitX - startX);
            if (totalDistance <= Mathf.Epsilon) return 1f;
            return Mathf.Clamp01(Mathf.Abs(transform.position.x - startX) / totalDistance);
        }
    }

    /// <summary>
    /// Un nouveau bateau de vitesse newSpeed, apparu en newSpawnX dans le même sens, peut-il suivre celui-ci
    /// sans jamais le rattraper (ni le croiser) avant que celui-ci ait quitté l'écran ?
    /// </summary>
    public bool CanBeFollowedBy(float newSpawnX, float newSpeed, float minGap)
    {
        float gap = Mathf.Abs(transform.position.x - newSpawnX);
        if (gap < minGap) return false;
        if (newSpeed <= Speed) return true;
        if (Speed <= Mathf.Epsilon) return false;

        // Le nouveau bateau doit rester à minGap derrière celui-ci jusqu'à sa sortie
        float timeUntilCatch = (gap - minGap) / (newSpeed - Speed);
        float timeUntilExit = Mathf.Abs(ExitX - transform.position.x) / Speed;
        return timeUntilCatch >= timeUntilExit;
    }

    public void Initialize(bool spawnOnLeft, float laneY, Action<TargetShip> onDestroyCallback,
        float speedMultiplier = 1f, float sizeMultiplier = 1f)
    {
        this.speedMultiplier = Mathf.Max(0f, speedMultiplier);
        this.sizeMultiplier = Mathf.Max(0.01f, sizeMultiplier);
        this.currentLaneY = laneY;
        this.onDestroyCallback = onDestroyCallback;
        this.startX = transform.position.x;

        if (spawnOnLeft)
        {
            moveDirection = 1; // spawn à gauche -> va vers la droite
            Vector3 scale = transform.localScale;
            scale.x = -Mathf.Abs(scale.x);
            transform.localScale = scale;
        }
        else
        {
            moveDirection = -1; // spawn à droite -> va vers la gauche
            Vector3 scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x);
            transform.localScale = scale;
        }

        if (isPTBoat && SeaWolfAudio.Instance != null)
        {
            SeaWolfAudio.Instance.OnPTBoatEnter();
            isPlayingDiveSound = true;
        }
    }

    void Update()
    {
        if (isSinking)
        {
            return;
        }

        transform.Translate(Vector3.right * moveDirection * Speed * Time.deltaTime, Space.World);

        // Destruction en fin de course
        float exitX = ExitX;
        if ((moveDirection == -1 && transform.position.x < exitX) ||
            (moveDirection == 1 && transform.position.x > exitX))
        {
            Destroy(gameObject);
        }
    }

    public void OnHit()
    {
        if (isSinking)
        {
            return;
        }

        isSinking = true;

        if (GameScore.Instance != null)
        {
            GameScore.Instance.AddScore(scoreValue);
        }

        SpawnExplosion();

        if (SeaWolfAudio.Instance != null)
        {
            SeaWolfAudio.Instance.PlayShipHit();
        }

        if (floatingScorePrefab != null)
        {
            Vector3 spawnPos = transform.position + Vector3.up * 2f + Vector3.right * 0.5f; // Décalé au-dessus et légèrement à droite de la coque
            GameObject popup = Instantiate(floatingScorePrefab, spawnPos, Quaternion.identity);
            
            FloatingScore popupScript = popup.GetComponent<FloatingScore>();
            if (popupScript != null)
            {
                popupScript.Setup(scoreValue);
            }
        }

        Collider2D[] colliders = GetComponentsInChildren<Collider2D>();
        foreach (Collider2D collider in colliders)
        {
            collider.enabled = false;
        }

        GameObject sinkingInstance = null;
        if (sinkingPrefab != null)
        {
            sinkingInstance = Instantiate(sinkingPrefab, transform.position, transform.rotation);
            // Même taille que le bateau agrandi par le ShipSpawner
            sinkingInstance.transform.localScale *= sizeMultiplier;
            SinkingBoat sinkingBoat = sinkingInstance.GetComponent<SinkingBoat>();
            if (sinkingBoat == null)
            {
                sinkingBoat = sinkingInstance.AddComponent<SinkingBoat>();
            }

            sinkingBoat.StartSinking(sinkingSpeed, sinkingDuration);
        }

        Destroy(gameObject);
    }

    private void SpawnExplosion()
    {
        {
            GameObject explosionInstance = Instantiate(explosionPrefab, transform.position, transform.rotation);
            Destroy(explosionInstance, explosionDuration);
        }
    }

    private void OnDestroy()
    {
        // Notifie le spawner que le bateau n'occupe plus la ligne
        onDestroyCallback?.Invoke(this);

        // Le PT Boat a quitté l'écran ou a coulé : fin du son de plongée
        if (isPlayingDiveSound && SeaWolfAudio.Instance != null)
        {
            SeaWolfAudio.Instance.OnPTBoatExit();
        }
    }
}