using UnityEngine;
using System.Collections;

public class Target : MonoBehaviour
{
    [Header("Stats")]
    public int hp = 2;
    public int points = 10;
    public float speed = 5f;
    public Vector3 moveDirection = Vector3.right;

    [Header("Animation Spawn (Pop)")]
    [SerializeField] private float popDuration = 0.4f;
    [SerializeField] private float bounceOvershoot = 1.25f;
    private Vector3 initialScale;

    [Header("Vitesse sur Impact")]
    public float speedMultiplierOnHit = 1.4f;
    private bool isSlowed = false;

    [Header("Effets Visuels d'Impact")]
    public GameObject hitVfxPrefab;
    public GameObject destroyVfxPrefab;

    public GameObject smokeVfxPrefab;
    [SerializeField] private Vector3 smokeOffset = new Vector3(0f, 1f, 0f);

    [Header("Attaque")]
    public GameObject enemyTorpedoPrefab;
    public bool canShoot = false;
    public float attackRangeX = 10f;

    [Header("Repère Visuel")]
    [Tooltip("Alerte avant le tir")]
    public float telegraphDuration = 1f;

    [Header("Feedback Score")]
    public GameObject floatingScorePrefab;
    public Vector3 scoreOffset = new Vector3(0f, 2f, 0f);

    private bool isAttacking = false;
    private bool hasFired = false;
    private Vector3 originalLocalPos;
    private GameObject activeSmokeInstance;
    private ShipHealthPips healthPips;

    void Start()
    {
        originalLocalPos = transform.localPosition;

        initialScale = transform.localScale;

        // Les bateaux qui encaissent plusieurs coups l'affichent : une pastille par point de vie, au-dessus du bateau.
        // Créé avant l'animation d'apparition, qui ramène l'échelle du bateau à zéro.
        if (hp > 1) healthPips = ShipHealthPips.Create(transform, hp);

        StartCoroutine(PopSpawnRoutine());
    }

    void Update()
    {
        if (GameManagerRemastered.Instance != null && !GameManagerRemastered.Instance.isPlaying) return;

        if (!isAttacking)
        {
            transform.Translate(moveDirection * speed * Time.deltaTime, Space.World);
        }

        if (canShoot && !hasFired && !isAttacking)
        {
            if (Mathf.Abs(transform.position.x) < attackRangeX)
            {
                StartCoroutine(AttackSequence());
            }
        }

        if (Mathf.Abs(transform.position.x) > 120f)
            Destroy(gameObject);
    }

    private IEnumerator PopSpawnRoutine()
    {
        transform.localScale = Vector3.zero;
        float elapsed = 0f;

        while (elapsed < popDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / popDuration);

            float scaleMultiplier = Mathf.Sin(t * Mathf.PI * 0.5f) + Mathf.Sin(t * Mathf.PI) * (bounceOvershoot - 1f);
            transform.localScale = initialScale * scaleMultiplier;

            yield return null;
        }

        transform.localScale = initialScale;
    }

    private IEnumerator AttackSequence()
    {
        isAttacking = true;

        // Alerte avant le tir : un feu clignotant s'allume sur le bateau (il remplace l'ancien tremblement)
        ShipWarningLight.Play(transform, telegraphDuration);

        float elapsed = 0f;
        while (elapsed < telegraphDuration)
        {
            if (GameManagerRemastered.Instance == null || GameManagerRemastered.Instance.isPlaying)
            {
                elapsed += Time.deltaTime;
            }

            yield return null;
        }

        if (enemyTorpedoPrefab != null)
        {
            Instantiate(enemyTorpedoPrefab, transform.position, Quaternion.identity);
        }
        hasFired = true;

        yield return new WaitForSeconds(0.4f);
        isAttacking = false;
    }

    public void TakeDamage(int dmg)
    {
        hp -= dmg;
        if (healthPips != null) healthPips.SetRemaining(hp);

        if (hp > 0)
        {
            if (!isSlowed)
            {
                speed *= speedMultiplierOnHit;
                isSlowed = true;
            }

            if (hitVfxPrefab != null)
            {
                Instantiate(hitVfxPrefab, transform.position, Quaternion.identity, transform);
            }

            if (hp == 1 && smokeVfxPrefab != null && activeSmokeInstance == null)
            {
                activeSmokeInstance = Instantiate(smokeVfxPrefab, transform.position + smokeOffset, Quaternion.identity, transform);
            }

            if (RemasteredAudio.Instance != null) RemasteredAudio.Instance.PlayShipHit();
        }
        else
        {
            if (destroyVfxPrefab != null)
            {
                Instantiate(destroyVfxPrefab, transform.position, Quaternion.identity);
            }

            if (GameManagerRemastered.Instance != null)
                GameManagerRemastered.Instance.AddScore(points);

            if (RemasteredAudio.Instance != null) RemasteredAudio.Instance.PlayShipHit();

            if (floatingScorePrefab != null)
            {
                int mult = GameManagerRemastered.Instance != null ? Mathf.Clamp(GameManagerRemastered.Instance.currentCombo, 1, 4) : 1;
                GameObject popup = Instantiate(floatingScorePrefab, transform.position + scoreOffset, Quaternion.identity);
                popup.GetComponent<FloatingScoreRemastered>()?.Setup(points, mult);
            }
            Destroy(gameObject);
        }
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