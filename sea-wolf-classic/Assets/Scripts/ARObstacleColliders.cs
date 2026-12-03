using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

/// <summary>
/// Obstacles réels de la pièce, d'après la configuration d'espace du Quest : murs (plans verticaux : murs, portes,
/// fenêtres) et meubles (boîtes englobantes). Chacun reçoit un BoxCollider en trigger, que la pose de la borne
/// interroge (Overlaps) pour refuser un emplacement occupé. Le sol et les plans horizontaux sont ignorés.
/// Les gestionnaires AR (plans, boîtes) restent désactivés jusqu'à Begin et à l'accord de la permission
/// « données spatiales ». Sans casque, ou sans pièce configurée, aucun obstacle n'est connu.
/// À placer sur le XR Origin, avec un ARPlaneManager et un ARBoundingBoxManager désactivés.
/// </summary>
public class ARObstacleColliders : MonoBehaviour
{
    [SerializeField] private ARPlaneManager planeManager;
    [SerializeField] private ARBoundingBoxManager boundingBoxManager;

    [Tooltip("Épaisseur donnée aux murs, en mètres")]
    [SerializeField, Min(0.01f)] private float wallThickness = 0.1f;

    private readonly HashSet<Collider> obstacles = new HashSet<Collider>();
    private readonly Collider[] overlapResults = new Collider[64];
    private bool isRunning;

    private void Awake()
    {
        if (planeManager == null) planeManager = GetComponent<ARPlaneManager>();
        if (boundingBoxManager == null) boundingBoxManager = GetComponent<ARBoundingBoxManager>();

        if (planeManager != null)
        {
            planeManager.enabled = false;
            planeManager.trackablesChanged.AddListener(OnPlanesChanged);
        }
        if (boundingBoxManager != null)
        {
            boundingBoxManager.enabled = false;
            boundingBoxManager.trackablesChanged.AddListener(OnBoundingBoxesChanged);
        }
    }

    private void OnDestroy()
    {
        if (planeManager != null) planeManager.trackablesChanged.RemoveListener(OnPlanesChanged);
        if (boundingBoxManager != null) boundingBoxManager.trackablesChanged.RemoveListener(OnBoundingBoxesChanged);
    }

    /// <summary>Démarre la détection des obstacles (demande la permission si besoin).</summary>
    public void Begin()
    {
        if (isRunning) return;
        isRunning = true;
        if (XRPresence.IsXRLoaded) ScenePermission.Request();
    }

    private void Update()
    {
        if (!isRunning || !XRPresence.IsXRLoaded || !ScenePermission.IsGranted) return;

        // Activer un gestionnaire sans sous-système (casque relié au PC) le fait planter : on vérifie d'abord
        XRLoader loader = XRGeneralSettings.Instance.Manager.activeLoader;
        if (loader == null) return;
        if (planeManager != null && !planeManager.enabled && loader.GetLoadedSubsystem<XRPlaneSubsystem>() != null)
        {
            planeManager.enabled = true;
        }
        if (boundingBoxManager != null && !boundingBoxManager.enabled && loader.GetLoadedSubsystem<XRBoundingBoxSubsystem>() != null)
        {
            boundingBoxManager.enabled = true;
        }
        enabled = false;
    }

    /// <summary>Vrai si la boîte donnée (monde) touche un obstacle réel connu.</summary>
    public bool Overlaps(Vector3 center, Vector3 halfExtents, Quaternion rotation)
    {
        if (obstacles.Count == 0) return false;

        // La synchronisation automatique des Transforms est désactivée : les obstacles ont pu bouger depuis
        Physics.SyncTransforms();
        int count = Physics.OverlapBoxNonAlloc(center, halfExtents, overlapResults, rotation, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            if (obstacles.Contains(overlapResults[i])) return true;
        }
        return false;
    }

    private void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> changes)
    {
        foreach (ARPlane plane in changes.added) FitPlane(plane);
        foreach (ARPlane plane in changes.updated) FitPlane(plane);
        foreach (KeyValuePair<TrackableId, ARPlane> removed in changes.removed) Forget(removed.Value);
    }

    private void OnBoundingBoxesChanged(ARTrackablesChangedEventArgs<ARBoundingBox> changes)
    {
        foreach (ARBoundingBox box in changes.added) FitBoundingBox(box);
        foreach (ARBoundingBox box in changes.updated) FitBoundingBox(box);
        foreach (KeyValuePair<TrackableId, ARBoundingBox> removed in changes.removed) Forget(removed.Value);
    }

    // Murs, portes, fenêtres : plaque verticale de l'épaisseur d'un mur (axe Y du plan = sa normale)
    private void FitPlane(ARPlane plane)
    {
        if (plane.alignment != PlaneAlignment.Vertical)
        {
            Forget(plane);
            return;
        }

        BoxCollider box = ColliderOf(plane);
        Vector2 center = plane.centerInPlaneSpace;
        box.center = new Vector3(center.x, -wallThickness * 0.5f, center.y);
        box.size = new Vector3(plane.size.x, wallThickness, plane.size.y);
    }

    // Meubles : la pose de la boîte est son centre
    private void FitBoundingBox(ARBoundingBox boundingBox)
    {
        BoxCollider box = ColliderOf(boundingBox);
        box.center = Vector3.zero;
        box.size = boundingBox.size;
    }

    private BoxCollider ColliderOf(Component trackable)
    {
        if (!trackable.TryGetComponent(out BoxCollider box))
        {
            box = trackable.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
        }
        obstacles.Add(box);
        return box;
    }

    private void Forget(Component trackable)
    {
        if (trackable != null && trackable.TryGetComponent(out BoxCollider box)) obstacles.Remove(box);
        obstacles.RemoveWhere(c => c == null);
    }
}
