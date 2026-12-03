using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

/// <summary>
/// Occlusion du virtuel par le monde réel en réalité mixte : les mains, les manettes ou un meuble placés devant
/// la borne la cachent, comme pour un objet physique. Sans elle, le passthrough est toujours dessiné derrière
/// le contenu virtuel, quelle que soit la distance.
/// Utilise la Depth API du Quest 3 (AR Occlusion Manager + AR Shader Occlusion) et les shaders
/// « Arcade/Occlusion Lit » et « Arcade/Occlusion Unlit », qui doivent équiper les matériaux à occulter.
/// Le virtuel tout proche des yeux (moins de unoccludedDistance) n'est jamais caché : les mains et les manettes
/// qui touchent la borne ne la font pas disparaître, la profondeur réelle étant trop imprécise au contact.
/// À placer sur la Main Camera du XR Origin. L'AR Occlusion Manager reste désactivé tant que la permission
/// « données spatiales » du Quest (voir ScenePermission) n'est pas accordée.
/// </summary>
[RequireComponent(typeof(AROcclusionManager), typeof(ARShaderOcclusion))]
public class MixedRealityOcclusion : MonoBehaviour
{
    private static readonly int ModeId = Shader.PropertyToID("_ArcadeOcclusionMode");
    private static readonly int BiasId = Shader.PropertyToID("_ArcadeOcclusionBias");
    private static readonly int WorldToTrackingSpaceId = Shader.PropertyToID("_ArcadeWorldToTrackingSpace");
    private static readonly int UnoccludedDistanceId = Shader.PropertyToID("_ArcadeUnoccludedDistance");
    private static readonly int UnoccludedFadeId = Shader.PropertyToID("_ArcadeUnoccludedFade");

    [Tooltip("Tolérance relative avant qu'un objet réel cache le virtuel : 0.03 = 3 % de la distance. " +
             "Évite le scintillement là où la borne touche le sol ou un mur.")]
    [Range(0f, 0.1f)]
    [SerializeField] private float depthBias = 0.03f;

    [Tooltip("Distance aux yeux, en mètres, en deçà de laquelle le virtuel n'est jamais caché par le monde réel " +
             "(mains et manettes au contact de la borne)")]
    [SerializeField, Min(0f)] private float unoccludedDistance = 1f;

    [Tooltip("Largeur, en mètres, de la transition entre virtuel toujours visible et virtuel occulté")]
    [SerializeField, Min(0.01f)] private float unoccludedFade = 0.25f;

    private AROcclusionManager occlusionManager;
    private ARShaderOcclusion shaderOcclusion;
    private bool canOcclude;

    private void Awake()
    {
        occlusionManager = GetComponent<AROcclusionManager>();
        shaderOcclusion = GetComponent<ARShaderOcclusion>();

        // Démarré uniquement quand la permission est connue (voir Start)
        occlusionManager.enabled = false;
        Shader.SetGlobalFloat(ModeId, 0f);
    }

    private void OnEnable() => occlusionManager.frameReceived += OnFrameReceived;

    private void OnDisable()
    {
        occlusionManager.frameReceived -= OnFrameReceived;
        // Les autres scènes (menu, jeux) n'ont pas de données de profondeur : rendu normal
        Shader.SetGlobalFloat(ModeId, 0f);
    }

    private void Start()
    {
        // Mac, éditeur au clavier : pas de casque, donc pas de profondeur.
        // Casque relié au PC (Link) : pas de Depth API. Activer l'AR Occlusion Manager sans sous-système fait planter
        // son OnDisable (NullReferenceException dans ARFoundation) quand on quitte la scène.
        if (!XRPresence.IsXRLoaded || !HasOcclusionSubsystem()) return;

        canOcclude = true;
        ScenePermission.Request();
    }

    private static bool HasOcclusionSubsystem()
    {
        XRLoader loader = XRGeneralSettings.Instance.Manager.activeLoader;
        return loader != null && loader.GetLoadedSubsystem<XROcclusionSubsystem>() != null;
    }

    private void Update()
    {
        if (canOcclude && !occlusionManager.enabled && ScenePermission.IsGranted)
        {
            occlusionManager.enabled = true;
        }
    }

    // Appelé juste avant le rendu, à chaque nouvelle image de profondeur
    private void OnFrameReceived(AROcclusionFrameEventArgs args)
    {
        // Les poses de la caméra de profondeur sont exprimées dans l'espace de suivi, parent de la caméra XR :
        // le shader y ramène la position monde, même si le XR Origin a été déplacé
        Transform trackingSpace = transform.parent;
        Shader.SetGlobalMatrix(WorldToTrackingSpaceId, trackingSpace != null ? trackingSpace.worldToLocalMatrix : Matrix4x4.identity);
        Shader.SetGlobalFloat(BiasId, depthBias);
        Shader.SetGlobalFloat(UnoccludedDistanceId, unoccludedDistance);
        Shader.SetGlobalFloat(UnoccludedFadeId, unoccludedFade);
        Shader.SetGlobalFloat(ModeId, ShaderModeValue(shaderOcclusion.occlusionShaderMode));
    }

    private static float ShaderModeValue(AROcclusionShaderMode mode)
    {
        switch (mode)
        {
            case AROcclusionShaderMode.HardOcclusion: return 1f;
            case AROcclusionShaderMode.SoftOcclusion: return 2f;
            default: return 0f;
        }
    }
}
