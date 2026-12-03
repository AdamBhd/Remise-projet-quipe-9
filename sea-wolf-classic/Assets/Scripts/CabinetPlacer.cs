using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;

/// <summary>
/// Pose de la borne dans le hub, pilotée par HubSetup selon le mode choisi :
/// - réalité mixte : posée par le joueur dans la pièce réelle (ARCabinetPlacement). La pose est mémorisée dans
///   l'espace de suivi, c'est-à-dire dans la pièce réelle : en revenant du menu ou d'un jeu, la borne retrouve sa
///   place physique. Un recentrage du casque l'oublie (le joueur la repose) ;
/// - réalité virtuelle : posée à son emplacement dans la salle d'arcade.
/// La borne reste cachée tant qu'elle n'est pas à sa place, pour ne pas la voir sauter.
/// À placer sur la racine de la borne : origine au sol au milieu de la façade, axe Z (bleu) vers l'arrière de la borne.
/// </summary>
public class CabinetPlacer : MonoBehaviour
{
    [Tooltip("XR Origin du joueur (trouvé automatiquement si vide)")]
    [SerializeField] private XROrigin xrOrigin;

    [Tooltip("Distance horizontale entre les yeux du joueur et la façade de la borne, en mètres")]
    [SerializeField] private float distanceFromPlayer = 0.9f;

    // Pose de la borne dans l'espace de suivi, conservée entre deux passages dans le hub
    private static Pose? savedTrackingPose;

    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
    private bool isHidden;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => savedTrackingPose = null;

    /// <summary>Oublie la place mémorisée : la borne sera reposée au prochain chargement du hub.</summary>
    public static void ForgetPlacement() => savedTrackingPose = null;

    /// <summary>Vrai si la borne a déjà été posée dans la pièce réelle pendant cette session.</summary>
    public static bool HasSavedPlacement => savedTrackingPose.HasValue;

    private Transform TrackingSpace => xrOrigin.CameraFloorOffsetObject != null
        ? xrOrigin.CameraFloorOffsetObject.transform
        : xrOrigin.transform;

    private void Awake()
    {
        if (xrOrigin == null) xrOrigin = FindAnyObjectByType<XROrigin>();
        SetVisible(false);
    }

    /// <summary>Affiche ou cache la borne (les éléments déjà masqués dans la scène le restent).</summary>
    public void SetVisible(bool visible)
    {
        if (visible == !isHidden) return;
        isHidden = !visible;

        if (!visible)
        {
            hiddenRenderers.Clear();
            hiddenCanvases.Clear();
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                r.enabled = false;
                hiddenRenderers.Add(r);
            }
            foreach (Canvas canvas in GetComponentsInChildren<Canvas>())
            {
                if (!canvas.enabled) continue;
                canvas.enabled = false;
                hiddenCanvases.Add(canvas);
            }
            return;
        }

        foreach (Renderer r in hiddenRenderers)
        {
            if (r != null) r.enabled = true;
        }
        foreach (Canvas canvas in hiddenCanvases)
        {
            if (canvas != null) canvas.enabled = true;
        }
    }

    /// <summary>Pose la borne. remember : mémorise la pose dans la pièce réelle (réalité mixte).</summary>
    public void Place(Vector3 position, Quaternion rotation, bool remember)
    {
        transform.SetPositionAndRotation(position, rotation);
        if (remember) SavePlacement();
    }

    /// <summary>Remet la borne à la place mémorisée dans la pièce réelle. Faux s'il n'y en a pas.</summary>
    public bool RestoreSavedPlacement()
    {
        if (!savedTrackingPose.HasValue || xrOrigin == null) return false;

        Pose trackingPose = savedTrackingPose.Value;
        Transform space = TrackingSpace;
        transform.SetPositionAndRotation(space.TransformPoint(trackingPose.position), space.rotation * trackingPose.rotation);
        return true;
    }

    /// <summary>Pose la borne au sol, face au joueur, à distanceFromPlayer devant ses yeux.</summary>
    public void PlaceInFrontOfPlayer(bool remember)
    {
        if (xrOrigin == null || xrOrigin.Camera == null) return;

        Transform head = xrOrigin.Camera.transform;
        Vector3 up = xrOrigin.transform.up;

        // Direction du regard à l'horizontale ; tête penchée à la verticale : direction du sommet du crâne
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, up);
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.ProjectOnPlane(head.up, up);
        forward.Normalize();

        // Le sol réel est à la hauteur du XR Origin (mode de suivi Floor)
        Vector3 feet = head.position - up * Vector3.Dot(head.position - xrOrigin.transform.position, up);

        Place(feet + forward * distanceFromPlayer, Quaternion.LookRotation(forward, up), remember);
    }

    private void SavePlacement()
    {
        if (xrOrigin == null) return;

        Transform space = TrackingSpace;
        savedTrackingPose = new Pose(space.InverseTransformPoint(transform.position), Quaternion.Inverse(space.rotation) * transform.rotation);
    }
}
