using UnityEngine;

/// <summary>
/// Ambiance de la caméra du jeu selon qu'elle est sous l'eau (vue de côté de l'attract mode) ou au-dessus (partie) :
/// couleur du fond, du brouillard et de l'horizon du ciel (shader Arcade/Escape Sky) passent en douceur de l'eau sombre
/// et proche au ciel clair et lointain. La mer (Arcade/Escape Ocean) reflète la même couleur d'horizon.
/// </summary>
[RequireComponent(typeof(Camera))]
public class EscapeWaterAmbience : MonoBehaviour
{
    private static readonly int UnderwaterId = Shader.PropertyToID("_EscapeUnderwater");

    [Tooltip("Hauteur de la surface de l'eau (niveau de la mer au repos si une mer EscapeOcean est présente)")]
    [SerializeField] private float waterLevel = 0.5f;

    [Tooltip("Épaisseur (m) de la transition autour de la surface")]
    [SerializeField] private float blendHeight = 0.6f;

    [Header("Sous l'eau")]
    [SerializeField] private Color underwaterColor = new Color(0.03f, 0.2f, 0.26f, 1f);
    [SerializeField] private float underwaterFogStart = 12f;
    [SerializeField] private float underwaterFogEnd = 85f;

    [Header("Au-dessus de l'eau")]
    [Tooltip("Horizon : brouillard et bas du ciel")]
    [SerializeField] private Color skyColor = new Color(0.66f, 0.78f, 0.86f, 1f);
    [SerializeField] private float airFogStart = 45f;
    [Tooltip("Fin du brouillard, en deçà de la distance d'affichage de la caméra : les objets lointains se fondent dans l'horizon")]
    [SerializeField] private float airFogEnd = 175f;

    private Camera cam;

    private void Awake() => cam = GetComponent<Camera>();

    private void OnDisable() => Shader.SetGlobalFloat(UnderwaterId, 0f);

    private void LateUpdate()
    {
        float level = EscapeOcean.Active != null ? EscapeOcean.Active.WaterLevel : waterLevel;
        float above = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(level - blendHeight * 0.5f, level + blendHeight * 0.5f, transform.position.y));
        Color color = Color.Lerp(underwaterColor, skyColor, above);
        cam.backgroundColor = color;
        RenderSettings.fogColor = color;
        RenderSettings.fogStartDistance = Mathf.Lerp(underwaterFogStart, airFogStart, above);
        RenderSettings.fogEndDistance = Mathf.Lerp(underwaterFogEnd, airFogEnd, above);
        Shader.SetGlobalFloat(UnderwaterId, 1f - above);
    }
}
