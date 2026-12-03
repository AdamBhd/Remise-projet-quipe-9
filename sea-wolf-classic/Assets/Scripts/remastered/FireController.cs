using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class FireController : MonoBehaviour
{
    [Header("Configuration des Tirs")]
    [SerializeField] private GameObject torpedoPrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private float waterLevelY = -0.5f;

    [Header("Ammos")]
    [SerializeField] private int maxAmmo = 4;
    [SerializeField] private float fireRateDelay = 0.25f;
    [SerializeField] private float reloadDuration = 1f;

    [Header("Couleurs")]
    [SerializeField] private Image[] ammoIndicators;
    [SerializeField] private Color readyColor = new Color(1f, 0.45f, 0f, 1f);
    [SerializeField] private Color reloadingColor = new Color(0.9f, 0.15f, 0.15f, 1f);
    [SerializeField] private Color emptyColor = new Color(0.15f, 0.15f, 0.15f, 0.4f);

    [Header("Entrées")]
    [Tooltip("Tir : gâchette des manettes, Espace ou bouton Sud (et clic gauche). Sans binding, les bindings par défaut sont utilisés.")]
    [SerializeField] private InputAction fireAction = new InputAction("Fire", InputActionType.Button);

    private int currentAmmo;
    private float nextFireTime = 0f;
    private bool isReloading = false;

    private Coroutine reloadRoutine;

    public Vector3 MuzzlePosition
    {
        get
        {
            Vector3 position = (firePoint != null) ? firePoint.position : transform.position;
            position.y = waterLevelY;
            return position;
        }
    }

    void Awake()
    {
        fireAction = ArcadeInputBindings.OrDefault(fireAction, ArcadeInputBindings.CreateFireAction);
    }

    void OnEnable()
    {
        fireAction.Enable();
        GameManagerRemastered.OnGameReset += InstantReload;
    }

    void OnDisable()
    {
        fireAction.Disable();
        GameManagerRemastered.OnGameReset -= InstantReload;
    }

    void Start()
    {
        currentAmmo = maxAmmo;
        UpdateHUD();
    }

    void Update()
    {
        if (GameManagerRemastered.Instance != null && !GameManagerRemastered.Instance.isPlaying) return;
        // La souris est lue directement : la pause ne la désactive pas
        if (ArcadePause.IsPaused) return;

        if (isReloading) return;

        bool wantsToFire = false;

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            wantsToFire = true;

        if (fireAction.WasPressedThisFrame())
            wantsToFire = true;

        if (wantsToFire && Time.time >= nextFireTime)
        {
            if (currentAmmo > 0)
            {
                LaunchTorpedo();
                currentAmmo--;
                nextFireTime = Time.time + fireRateDelay;
                UpdateHUD();

                if (currentAmmo == 0)
                {
                    reloadRoutine = StartCoroutine(AutoReloadRoutine());
                }
            }
        }
    }

    private void LaunchTorpedo()
    {
        if (torpedoPrefab == null) return;

        Vector3 spawnPos = MuzzlePosition;

        Transform aimSource = firePoint;
        if (aimSource == null && Camera.main != null)
        {
            aimSource = Camera.main.transform;
        }
        else if (aimSource == null)
        {
            aimSource = transform;
        }

        float yawAngle = aimSource.eulerAngles.y;
        if (aimSource.TryGetComponent(out PeriscopeController periscope))
        {
            // Cap du viseur (au centre de la fenêtre de la lunette dans le périscope de la borne)
            yawAngle = periscope.AimYaw;
        }
        else if (aimSource.childCount > 0 && yawAngle == 0f)
        {
            yawAngle = aimSource.GetChild(0).eulerAngles.y;
        }

        Quaternion spawnRotation = Quaternion.Euler(0f, yawAngle, 0f);
        Instantiate(torpedoPrefab, spawnPos, spawnRotation);

        if (RemasteredAudio.Instance != null) RemasteredAudio.Instance.PlayTorpedo();
    }

    private IEnumerator AutoReloadRoutine()
    {
        isReloading = true;

        float elapsed = 0f;
        while (elapsed < reloadDuration)
        {
            elapsed += 0.2f;
            SetIndicatorsColor((Mathf.FloorToInt(elapsed * 5f) % 2 == 0) ? reloadingColor : emptyColor);
            yield return new WaitForSeconds(0.2f);
        }

        currentAmmo = maxAmmo;
        isReloading = false;

        if (GameManagerRemastered.Instance != null)
        {
            GameManagerRemastered.Instance.ResetCombo();
        }

        UpdateHUD();
        if (RemasteredAudio.Instance != null) RemasteredAudio.Instance.OnTorpedoesReloaded();
    }

    public void InstantReload()
    {
        if (reloadRoutine != null)
        {
            StopCoroutine(reloadRoutine);
        }

        currentAmmo = maxAmmo;
        isReloading = false;

        UpdateHUD();
        if (RemasteredAudio.Instance != null) RemasteredAudio.Instance.OnTorpedoesReloaded();
    }

    private void UpdateHUD()
    {
        if (ammoIndicators != null && ammoIndicators.Length > 0)
        {
            for (int i = 0; i < ammoIndicators.Length; i++)
            {
                if (ammoIndicators[i] != null)
                {
                    ammoIndicators[i].color = (i < currentAmmo) ? readyColor : emptyColor;
                }
            }
        }
    }

    private void SetIndicatorsColor(Color col)
    {
        if (ammoIndicators == null) return;
        foreach (var img in ammoIndicators)
        {
            if (img != null) img.color = col;
        }
    }


}