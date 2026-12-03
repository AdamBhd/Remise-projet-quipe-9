using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Déplace le XR Origin pour que la tête du joueur (caméra) coïncide avec un point de vue :
/// position des yeux + orientation horizontale. Au lancement d'une scène de jeu, cela recrée
/// l'alignement « dans le périscope », quelle que soit la position du joueur dans la pièce.
/// </summary>
public class XRViewAligner : MonoBehaviour
{
    [Tooltip("XR Origin du joueur (trouvé automatiquement si vide)")]
    [SerializeField] private XROrigin xrOrigin;

    [Tooltip("Position visée pour les yeux ; l'axe Z (bleu) donne la direction du regard. Par défaut : ce Transform.")]
    [SerializeField] private Transform viewPoint;

    [SerializeField] private bool alignOnStart = true;

    [Tooltip("Réaligne la vue quand le joueur recentre le casque (appui long sur le bouton Meta)")]
    [SerializeField] private bool realignOnRecenter = true;

    [Tooltip("Durée max d'attente de la première pose du casque avant d'aligner")]
    [SerializeField] private float trackingTimeout = 1f;

    private readonly List<XRInputSubsystem> inputSubsystems = new List<XRInputSubsystem>();
    private bool isAligned;
    private bool realignRequested;
    private float alignedOffsetHeight;

    /// <summary>Point de vue visé : position des yeux et direction de référence du regard.</summary>
    public Transform ViewPoint => viewPoint != null ? viewPoint : transform;

    private void Awake()
    {
        if (xrOrigin == null) xrOrigin = FindAnyObjectByType<XROrigin>();
        if (viewPoint == null) viewPoint = transform;
    }

    private IEnumerator Start()
    {
        // Dans le périscope, le XR Origin de cette scène est désactivé : c'est celui de l'hôte qui est aligné
        xrOrigin = PeriscopeView.ResolveOrigin(xrOrigin);

        if (realignOnRecenter)
        {
            SubsystemManager.GetSubsystems(inputSubsystems);
            foreach (XRInputSubsystem subsystem in inputSubsystems) subsystem.trackingOriginUpdated += OnTrackingOriginUpdated;
        }

        if (!alignOnStart || xrOrigin == null || xrOrigin.Camera == null) yield break;

        // Le Tracked Pose Driver ne fournit la pose du casque qu'après une ou deux frames
        Transform head = xrOrigin.Camera.transform;
        float elapsed = 0f;
        while (head.localPosition == Vector3.zero && elapsed < trackingTimeout)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        Align();
    }

    private void OnDestroy()
    {
        foreach (XRInputSubsystem subsystem in inputSubsystems) subsystem.trackingOriginUpdated -= OnTrackingOriginUpdated;
        inputSubsystems.Clear();
    }

    // La nouvelle pose du casque n'est appliquée qu'à la frame suivante : on réaligne dans LateUpdate.
    // La pièce a été recentrée : la borne du hub sera reposée devant le joueur à son retour.
    private void OnTrackingOriginUpdated(XRInputSubsystem subsystem)
    {
        realignRequested = true;
        CabinetPlacer.ForgetPlacement();
    }

    private void LateUpdate()
    {
        if (!isAligned || xrOrigin == null) return;

        // En mode Floor, le XR Origin peut encore modifier la hauteur du Camera Offset juste après l'alignement
        GameObject cameraOffset = xrOrigin.CameraFloorOffsetObject;
        bool offsetChanged = cameraOffset != null && !Mathf.Approximately(cameraOffset.transform.localPosition.y, alignedOffsetHeight);

        if (realignRequested || offsetChanged)
        {
            realignRequested = false;
            Align();
        }
    }

    /// <summary>Recentre immédiatement la vue du joueur sur le point de vue.</summary>
    public void Align()
    {
        if (xrOrigin == null || viewPoint == null) return;
        MoveHeadTowards(xrOrigin, viewPoint.position, viewPoint.forward, 1f);

        isAligned = true;
        GameObject cameraOffset = xrOrigin.CameraFloorOffsetObject;
        alignedOffsetHeight = cameraOffset != null ? cameraOffset.transform.localPosition.y : 0f;
    }

    /// <summary>
    /// Rapproche la tête du joueur d'une pose cible en déplaçant le XR Origin (le suivi du casque n'est pas modifié).
    /// amount = 1 : alignement exact ; entre 0 et 1 : rapprochement partiel, pour un recalage progressif image par image.
    /// </summary>
    public static void MoveHeadTowards(XROrigin origin, Vector3 targetPosition, Vector3 targetForward, float amount)
    {
        if (origin == null || origin.Camera == null) return;

        Transform head = origin.Camera.transform;
        Vector3 up = origin.transform.up;
        Vector3 headForward = Vector3.ProjectOnPlane(head.forward, up);
        Vector3 wantedForward = Vector3.ProjectOnPlane(targetForward, up);

        // Cap uniquement : on ne force jamais l'inclinaison de la tête
        if (headForward.sqrMagnitude > 0.0001f && wantedForward.sqrMagnitude > 0.0001f)
        {
            origin.RotateAroundCameraUsingOriginUp(Vector3.SignedAngle(headForward, wantedForward, up) * amount);
        }

        origin.MoveCameraToWorldLocation(Vector3.Lerp(head.position, targetPosition, amount));
    }
}
