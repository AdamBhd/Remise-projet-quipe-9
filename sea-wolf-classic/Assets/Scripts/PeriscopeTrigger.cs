using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Zone de déclenchement (BoxCollider en trigger) placée devant l'oculaire du périscope.
/// Quand la tête du joueur y entre en regardant dans le périscope, la vue est verrouillée sur
/// l'oculaire pendant un fondu au noir, puis la vue du périscope est chargée (elle ouvre le menu de sélection des jeux).
/// La Main Camera doit porter un collider et un Rigidbody cinématique pour générer les évènements trigger.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class PeriscopeTrigger : MonoBehaviour
{
    [Header("Configuration")]
    [Tooltip("Tag de la caméra VR (par défaut MainCamera)")]
    public string playerCameraTag = "MainCamera";

    [Tooltip("Vue du périscope chargée si aucun ArcadeGameManager n'est présent")]
    public string periscopeViewScene = "PeriscopeView";

    [Tooltip("Menu de sélection chargé si la vue du périscope n'est pas dans les Build Settings")]
    public string targetScene = "Periscope_Menu";

    [Tooltip("Écart max (degrés) entre le regard et l'axe de l'oculaire pour déclencher")]
    [Range(0f, 180f)] public float maxLookAngle = 45f;

    [Header("Entrée alternative")]
    [Tooltip("Bouton Confirm (A / X, gâchette, Entrée, Espace ou bouton Sud) pour entrer sans se pencher")]
    [SerializeField] private InputAction confirmAction = new InputAction("Confirm", InputActionType.Button);

    [Header("Alignement de la vue")]
    [Tooltip("Position idéale des yeux ; l'axe Z (bleu) pointe vers l'intérieur du périscope")]
    public Transform eyeAnchor;

    [Tooltip("XR Origin du joueur (trouvé automatiquement si vide)")]
    public XROrigin xrOrigin;

    [Tooltip("Vitesse du recalage de la vue sur l'oculaire")]
    public float alignSharpness = 12f;

    [Header("Transition")]
    public float fadeDuration = 0.4f;

    private bool isTransitioning;
    private string lastMissingScene;
    private Collider playerCameraInTrigger;

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        if (xrOrigin == null) xrOrigin = FindAnyObjectByType<XROrigin>();
        if (eyeAnchor == null) eyeAnchor = transform;
        confirmAction = ArcadeInputBindings.OrDefault(confirmAction, ArcadeInputBindings.CreateConfirmAction);
    }

    private void OnEnable() => confirmAction.Enable();

    private void OnDisable() => confirmAction.Disable();

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(playerCameraTag)) playerCameraInTrigger = other;
        TryEnter(other, true);
    }

    // Déclenche aussi si le joueur, déjà dans la zone, tourne ensuite la tête vers l'oculaire
    private void OnTriggerStay(Collider other) => TryEnter(other, true);

    private void OnTriggerExit(Collider other)
    {
        if (other == playerCameraInTrigger) playerCameraInTrigger = null;
    }

    private void Update()
    {
        if (!confirmAction.WasPressedThisFrame()) return;

        Collider playerCamera = playerCameraInTrigger;
        if (playerCamera == null && Camera.main != null)
        {
            playerCamera = Camera.main.GetComponent<Collider>();
        }

        if (playerCamera != null)
        {
            TryEnter(playerCamera, false);
        }
    }

    private void TryEnter(Collider other, bool requireLookAlignment)
    {
        // Vérifie si c'est la tête du joueur qui entre dans le viseur. Les évènements trigger arrivent aussi
        // composant désactivé (borne pas encore posée, voir HubSetup) : on les ignore alors.
        if (!isActiveAndEnabled || isTransitioning || !other.CompareTag(playerCameraTag)) return;

        Transform head = other.transform;
        if (requireLookAlignment && Vector3.Angle(head.forward, eyeAnchor.forward) > maxLookAngle) return;

        string sceneToLoad = GetSceneToLoad();
        if (!Application.CanStreamedLevelBeLoaded(sceneToLoad))
        {
            if (lastMissingScene != sceneToLoad)
            {
                Debug.LogError($"Périscope : la scène « {sceneToLoad} » est introuvable dans les Build Settings.", this);
                lastMissingScene = sceneToLoad;
            }
            return;
        }

        StartCoroutine(EnterPeriscope(head, sceneToLoad));
    }

    private string GetSceneToLoad()
    {
        // Le catalogue de la borne est prioritaire
        ArcadeGameManager manager = ArcadeGameManager.Instance;
        string viewScene = manager != null ? manager.PeriscopeViewSceneName : periscopeViewScene;
        if (Application.CanStreamedLevelBeLoaded(viewScene)) return viewScene;

        return manager != null ? manager.MenuSceneName : targetScene;
    }

    private IEnumerator EnterPeriscope(Transform head, string sceneToLoad)
    {
        isTransitioning = true;

        ScreenFader fader = ScreenFader.ForCamera(head.GetComponent<Camera>());
        float startAlpha = fader != null ? fader.Alpha : 1f;

        // La vue est recalée en douceur sur l'oculaire pendant le fondu au noir
        for (float t = 0f; t < fadeDuration; t += Time.deltaTime)
        {
            LockView(1f - Mathf.Exp(-alignSharpness * Time.deltaTime));
            if (fader != null) fader.SetAlpha(Mathf.Lerp(startAlpha, 1f, t / fadeDuration));
            yield return null;
        }
        if (fader != null) fader.SetAlpha(1f);

        // Puis reste verrouillée jusqu'à l'activation de la scène suivante
        AsyncOperation loading = SceneManager.LoadSceneAsync(sceneToLoad);
        while (loading != null && !loading.isDone)
        {
            LockView(1f);
            yield return null;
        }
    }

    private void LockView(float amount)
    {
        if (xrOrigin != null && eyeAnchor != null)
        {
            XRViewAligner.MoveHeadTowards(xrOrigin, eyeAnchor.position, eyeAnchor.forward, amount);
        }
    }

    private void OnDrawGizmos()
    {
        var zone = GetComponent<BoxCollider>();
        if (zone != null)
        {
            Gizmos.color = new Color(0f, 1f, 0.6f, 0.3f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(zone.center, zone.size);
            Gizmos.matrix = Matrix4x4.identity;
        }

        if (eyeAnchor != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(eyeAnchor.position, 0.03f);
            Gizmos.DrawRay(eyeAnchor.position, eyeAnchor.forward * 0.25f);
        }
    }
}
