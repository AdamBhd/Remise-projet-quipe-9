using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

public class WeaponController : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private Transform crosshairTransform;
    [SerializeField] private GameTimer gameTimer;

    [Header("Paramètres de tir")]
    [SerializeField] private float fireRate = 0.5f;
    [SerializeField] private float bottomSpawnY = -4.5f;
    [Tooltip("Point où les projectiles doivent être détruits, configurable dans la scène.")]
    [SerializeField] private Transform projectileExitPoint;

    [Header("Munitions")]
    [SerializeField] private int magazineSize = 4;
    [SerializeField] private float reloadTime = 2f;
    
    [Header("Torpedo UI")]
    [Tooltip("Images UI des torpilles : elles restent visibles et changent de couleur selon leur état")]
    [SerializeField] private Image[] ammoIcons;

    [Tooltip("Élément UI READY : allumé lorsqu'il reste au moins une torpille")]
    [SerializeField] private Image readyIndicator;

    [Tooltip("Élément UI RELOAD : allumé pendant le rechargement")]
    [SerializeField] private Image reloadIndicator;

    [Tooltip("Couleur lumineuse d'une torpille disponible")]
    [SerializeField] private Color litTorpedoColor = new Color(0.15f, 1f, 0.3f, 1f);

    [Tooltip("Couleur sombre et saturée d'une torpille indisponible")]
    [SerializeField] private Color unlitTorpedoColor = new Color(0.03f, 0.2f, 0.06f, 1f);

    [Header("Entrées")]
    [Tooltip("Tir : gâchette des manettes Quest, Espace ou bouton Sud de la manette. " +
             "Sans binding, les bindings par défaut sont utilisés.")]
    [SerializeField] private InputAction fireAction = new InputAction("Fire", InputActionType.Button);

    private float nextFireTime = 0f;
    private int remainingShots;
    private bool isReloading;

    private void Awake()
    {
        remainingShots = magazineSize;
        if (gameTimer == null)
        {
            gameTimer = FindAnyObjectByType<GameTimer>(FindObjectsInactive.Include);
        }

        fireAction = ArcadeInputBindings.OrDefault(fireAction, ArcadeInputBindings.CreateFireAction);
    }

    private void OnEnable() => fireAction.Enable();

    private void OnDisable() => fireAction.Disable();

    private void Start()
    {
        UpdateUI();
    }

    void Update()
    {
        if (!fireAction.WasPressedThisFrame()) return;
        if (gameTimer == null) return;

        // Écran de fin : la partie ne se relance qu'après le délai (voir GameTimer.restartDelay)
        if (gameTimer.CurrentState == GameTimer.GameState.GameOver)
        {
            if (gameTimer.CanBeginGame) gameTimer.BeginGame();
            return;
        }

        if (!isReloading &&
            remainingShots > 0 &&
            Time.time >= nextFireTime)
        {
            if (Shoot())
            {
                remainingShots--;
                nextFireTime = Time.time + fireRate;
                UpdateUI();

                if (remainingShots == 0)
                {
                    StartCoroutine(Reload());
                }
            }
        }
    }

    /// <summary>Nouvelle partie : chargeur plein, rechargement en cours annulé.</summary>
    public void ResetMagazine()
    {
        StopAllCoroutines();
        remainingShots = magazineSize;
        isReloading = false;
        nextFireTime = 0f;
        UpdateUI();
    }

    private bool Shoot()
    {
        if (projectilePrefab == null || crosshairTransform == null) return false;

        Vector3 spawnPosition = new Vector3(crosshairTransform.position.x, bottomSpawnY, 0f);
        GameObject projectile = Instantiate(projectilePrefab, spawnPosition, Quaternion.identity);
        Projectile projectileScript = projectile.GetComponentInChildren<Projectile>();
        if (projectileScript != null && projectileExitPoint != null)
            projectileScript.ConfigureExitPoint(projectileExitPoint.position.y);

        if (SeaWolfAudio.Instance != null)
        {
            SeaWolfAudio.Instance.PlayTorpedo();
        }
        return true;
    }

    private System.Collections.IEnumerator Reload()
    {
        isReloading = true;
        UpdateUI();

        yield return new WaitForSeconds(reloadTime);

        remainingShots = magazineSize;
        isReloading = false;
        UpdateUI();

        // Torpilles rechargées : le sonar reprend
        if (SeaWolfAudio.Instance != null)
        {
            SeaWolfAudio.Instance.OnTorpedoesReloaded();
        }
    }

    private void UpdateUI()
    {
        UpdateIndicator(readyIndicator, remainingShots > 0 && !isReloading);
        UpdateIndicator(reloadIndicator, isReloading);

        if (ammoIcons != null && ammoIcons.Length > 0)
        {
            for (int i = 0; i < ammoIcons.Length; i++)
            {
                if (ammoIcons[i] != null)
                {
                    bool isLit = !isReloading && i < remainingShots;
                    ammoIcons[i].enabled = true;
                    ammoIcons[i].color = isLit ? litTorpedoColor : unlitTorpedoColor;
                }
            }
        }
    }

    private void UpdateIndicator(Image indicator, bool isLit)
    {
        if (indicator == null) return;

        indicator.enabled = true;
        indicator.color = isLit ? litTorpedoColor : unlitTorpedoColor;
    }
}