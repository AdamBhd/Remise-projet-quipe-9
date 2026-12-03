using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;

/// <summary>
/// Déroulement du hub au lancement du jeu :
/// 1. choix du mode (HubModeMenu), demandé une fois par session ;
/// 2. réalité mixte : passthrough, la borne apparaît devant le joueur, qui la pose sur un emplacement libre de la pièce
///    réelle avec A (ARCabinetPlacement). Au retour du périscope, elle retrouve sa place ;
///    réalité virtuelle : salle d'arcade sans passthrough, la borne y est à sa place, le joueur s'y déplace au joystick ;
/// 3. le périscope (PeriscopeTrigger) n'est actif qu'à partir de là : A, ou s'approcher de la borne et regarder dedans.
/// Un recentrage du casque en réalité mixte fait reposer la borne. Y ramène au choix du mode ; le grip droit maintenu active le micro.
/// </summary>
public class HubSetup : MonoBehaviour
{
    [Header("Joueur")]
    [Tooltip("XR Origin du joueur (trouvé automatiquement si vide)")]
    [SerializeField] private XROrigin xrOrigin;

    [Tooltip("Durée max d'attente de la première pose du casque")]
    [SerializeField] private float trackingTimeout = 1f;

    [Header("Borne")]
    [SerializeField] private CabinetPlacer cabinet;
    [SerializeField] private ARCabinetPlacement placement;
    [SerializeField] private PeriscopeTrigger periscopeTrigger;

    [Header("Réalité mixte")]
    [Tooltip("Passthrough : désactivé en réalité virtuelle")]
    [SerializeField] private ARCameraManager cameraManager;
    [SerializeField] private ARCameraBackground cameraBackground;
    [SerializeField] private MixedRealityOcclusion occlusion;
    [SerializeField] private AROcclusionManager occlusionManager;
    [SerializeField] private ARObstacleColliders obstacles;

    [Header("Réalité virtuelle")]
    [Tooltip("Salle d'arcade, affichée en réalité virtuelle uniquement")]
    [SerializeField] private GameObject vrRoom;

    [Tooltip("Emplacement de la borne dans la salle : origine au sol au milieu de la façade, axe Z vers l'arrière")]
    [SerializeField] private Transform cabinetSpot;

    [Tooltip("Position de départ du joueur dans la salle ; l'axe Z donne la direction du regard")]
    [SerializeField] private Transform playerSpawn;

    [SerializeField] private VRLocomotion locomotion;

    [Tooltip("Couleur de fond de la caméra en réalité virtuelle (hors de la salle)")]
    [SerializeField] private Color vrBackground = new Color(0.01f, 0.01f, 0.02f, 1f);

    [Header("Interface")]
    [SerializeField] private HubModeMenu modeMenu;

    [Header("Entrées")]
    [Tooltip("Retour au choix du mode : bouton B (manette droite) ou Y (manette gauche). Sans binding, les bindings par défaut sont utilisés.")]
    [SerializeField] private InputAction backAction = new InputAction("Back", InputActionType.Button);

    [Tooltip("Durée du fondu au noir avant de revenir au choix du mode")]
    [SerializeField] private float backFadeDuration = 0.3f;

    private readonly List<XRInputSubsystem> inputSubsystems = new List<XRInputSubsystem>();
    private Transform head;
    private bool isReady;
    private bool replaceRequested;
    private bool isLeaving;

    private void Awake()
    {
        backAction = ArcadeInputBindings.OrDefault(backAction, ArcadeInputBindings.CreateBackAction);
        if (xrOrigin == null) xrOrigin = FindAnyObjectByType<XROrigin>();
        head = xrOrigin != null && xrOrigin.Camera != null ? xrOrigin.Camera.transform : null;

        // Rien n'est actif tant que la borne n'est pas à sa place
        if (periscopeTrigger != null) periscopeTrigger.enabled = false;
        if (placement != null) placement.enabled = false;
        if (locomotion != null) locomotion.enabled = false;
        if (vrRoom != null) vrRoom.SetActive(false);
    }

    private IEnumerator Start()
    {
        SubsystemManager.GetSubsystems(inputSubsystems);
        foreach (XRInputSubsystem subsystem in inputSubsystems) subsystem.trackingOriginUpdated += OnTrackingOriginUpdated;

        if (head == null) yield break;

        // Le Tracked Pose Driver ne fournit la pose du casque qu'après une ou deux frames
        float elapsed = 0f;
        while (head.localPosition == Vector3.zero && elapsed < trackingTimeout)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (HubMode.Current == HubMode.Kind.None)
        {
            HubMode.Kind chosen = HubMode.Kind.MixedReality;
            if (modeMenu != null) yield return modeMenu.Choose(head, kind => chosen = kind);
            HubMode.Current = chosen;
            // L'appui qui a validé le choix ne doit pas poser la borne
            yield return null;
        }

        if (HubMode.Current == HubMode.Kind.VirtualReality)
        {
            SetUpVirtualReality();
        }
        else
        {
            SetUpMixedReality();
        }
    }

    private void OnEnable()
    {
        backAction.Enable();
    }

    private void OnDisable()
    {
        backAction.Disable();
    }

    private void OnDestroy()
    {
        foreach (XRInputSubsystem subsystem in inputSubsystems) subsystem.trackingOriginUpdated -= OnTrackingOriginUpdated;
        inputSubsystems.Clear();
        if (placement != null) placement.Placed -= OnCabinetPlaced;
    }

    // La pièce a été recentrée : la borne n'est plus à sa place physique, le joueur la repose.
    // Ignoré avant que la borne soit en place (le casque peut signaler son origine au démarrage).
    private void OnTrackingOriginUpdated(XRInputSubsystem subsystem)
    {
        if (!isReady) return;
        CabinetPlacer.ForgetPlacement();
        if (HubMode.Current == HubMode.Kind.MixedReality) replaceRequested = true;
    }

    private void Update()
    {
        // Y : retour au choix du mode, une fois le mode choisi (pendant la pose de la borne aussi)
        if (backAction.WasPressedThisFrame() && HubMode.Current != HubMode.Kind.None && !isLeaving)
        {
            BackToModeChoice();
            return;
        }

        // La nouvelle pose du casque n'est appliquée qu'à la frame suivante
        if (replaceRequested && isReady)
        {
            replaceRequested = false;
            BeginPlacement();
        }
    }

    // Le hub est rechargé depuis le début : menu de choix du mode, puis borne à reposer en réalité mixte
    private void BackToModeChoice()
    {
        isLeaving = true;
        if (periscopeTrigger != null) periscopeTrigger.enabled = false;
        if (placement != null) placement.enabled = false;
        if (locomotion != null) locomotion.enabled = false;

        HubMode.Current = HubMode.Kind.None;
        CabinetPlacer.ForgetPlacement();
        ScreenFader.LoadSceneWithFade(gameObject.scene.name, backFadeDuration);
    }

    private void SetUpMixedReality()
    {
        SetPassthrough(true);
        if (vrRoom != null) vrRoom.SetActive(false);
        if (obstacles != null) obstacles.Begin();

        if (cabinet != null && cabinet.RestoreSavedPlacement())
        {
            OnCabinetPlaced();
            return;
        }
        BeginPlacement();
    }

    private void BeginPlacement()
    {
        isReady = false;
        if (periscopeTrigger != null) periscopeTrigger.enabled = false;

        if (placement == null)
        {
            // Sans pose interactive : la borne devant le joueur, comme avant
            if (cabinet != null) cabinet.PlaceInFrontOfPlayer(true);
            OnCabinetPlaced();
            return;
        }

        placement.Placed -= OnCabinetPlaced;
        placement.Placed += OnCabinetPlaced;
        placement.enabled = true;
    }

    private void SetUpVirtualReality()
    {
        SetPassthrough(false);
        if (vrRoom != null) vrRoom.SetActive(true);

        if (cabinet != null)
        {
            if (cabinetSpot != null) cabinet.Place(cabinetSpot.position, cabinetSpot.rotation, false);
            else cabinet.PlaceInFrontOfPlayer(false);
        }
        if (playerSpawn != null) MovePlayerTo(playerSpawn);
        if (locomotion != null) locomotion.enabled = true;

        OnCabinetPlaced();
    }

    private void OnCabinetPlaced()
    {
        if (cabinet != null) cabinet.SetVisible(true);
        StartCoroutine(EnablePeriscope());
    }

    // Une image plus tard : l'appui sur A qui a posé la borne ne doit pas lancer le jeu
    private IEnumerator EnablePeriscope()
    {
        yield return null;

        isReady = true;
        if (periscopeTrigger != null) periscopeTrigger.enabled = true;
    }

    // Passthrough et occlusion par le monde réel en réalité mixte ; fond opaque en réalité virtuelle
    private void SetPassthrough(bool on)
    {
        if (cameraManager != null) cameraManager.enabled = on;
        if (cameraBackground != null) cameraBackground.enabled = on;
        if (!on)
        {
            if (occlusion != null) occlusion.enabled = false;
            if (occlusionManager != null) occlusionManager.enabled = false;
        }

        Camera cam = xrOrigin != null ? xrOrigin.Camera : null;
        if (cam != null && !on)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = vrBackground;
        }
    }

    // Tête du joueur à la position de départ (hauteur des yeux conservée), regard dans l'axe
    private void MovePlayerTo(Transform spawn)
    {
        if (xrOrigin == null || head == null) return;

        Vector3 up = xrOrigin.transform.up;
        Vector3 headForward = Vector3.ProjectOnPlane(head.forward, up);
        Vector3 wantedForward = Vector3.ProjectOnPlane(spawn.forward, up);
        if (headForward.sqrMagnitude > 0.0001f && wantedForward.sqrMagnitude > 0.0001f)
        {
            xrOrigin.RotateAroundCameraUsingOriginUp(Vector3.SignedAngle(headForward, wantedForward, up));
        }

        Vector3 target = spawn.position;
        target += up * Vector3.Dot(head.position - spawn.position, up);
        xrOrigin.MoveCameraToWorldLocation(target);
    }
}
