using UnityEngine;

/// <summary>
/// HUD d'un jeu 2D (viseur, torpilles) qui reste au milieu de la fenêtre de la lunette du périscope : il est placé,
/// dans le monde du jeu, à l'endroit de l'image de la caméra du jeu où se trouve le centre de la fenêtre.
/// Sans périscope (scène lancée seule), il suit la tête sur la même course : maxScreenOffset de part et d'autre
/// du milieu de l'image, atteint à maxHeadYaw.
/// Après le déplacement de la caméra du jeu (PeriscopeViewCamera) et de la lunette.
/// </summary>
[DefaultExecutionOrder(100)]
public class PeriscopeWindowFollow : MonoBehaviour
{
    [Tooltip("Caméra orthographique du jeu, dont l'image est affichée sur l'écran du périscope")]
    [SerializeField] private Camera gameCamera;

    [Header("Sans périscope")]
    [Tooltip("Caméra du casque (remplacée par celle du périscope s'il est ouvert)")]
    [SerializeField] private Transform xrCamera;

    [Tooltip("Rotation de la tête, en degrés, qui amène le HUD en butée")]
    [SerializeField] private float maxHeadYaw = 18f;

    [Tooltip("Course du HUD de part et d'autre du milieu de l'image, en fraction de sa largeur (0,5 = bord de l'écran). " +
             "Dans le périscope, elle remplace celle de la lunette tant que ce jeu est affiché.")]
    [SerializeField, Range(0f, 0.5f)] private float maxScreenOffset = 0.38f;

    private float baseHeadYaw;
    private PeriscopeLens overriddenLens;

    private void OnDisable()
    {
        if (overriddenLens != null) overriddenLens.SetMaxScreenOffsetOverride(-1f);
        overriddenLens = null;
    }

    private void Start()
    {
        xrCamera = PeriscopeView.ResolveHead(xrCamera);
        baseHeadYaw = xrCamera != null ? xrCamera.eulerAngles.y : 0f;
    }

    private void LateUpdate()
    {
        if (gameCamera == null) return;

        float offset;
        if (PeriscopeLens.Active != null)
        {
            // La lunette est partagée par tous les jeux : sa course n'est élargie que pendant celui-ci
            overriddenLens = PeriscopeLens.Active;
            overriddenLens.SetMaxScreenOffsetOverride(maxScreenOffset);
            offset = overriddenLens.WindowOffset;
        }
        else if (xrCamera != null)
        {
            float yawDelta = Mathf.DeltaAngle(baseHeadYaw, xrCamera.eulerAngles.y);
            offset = Mathf.Clamp(yawDelta / Mathf.Max(0.01f, maxHeadYaw), -1f, 1f) * maxScreenOffset;
        }
        else
        {
            return;
        }

        // Largeur de l'image de la caméra du jeu, dans le monde du jeu
        float width = 2f * ScreenEdgeSpawn.HalfWidth(gameCamera);

        Vector3 position = transform.position;
        position.x = gameCamera.transform.position.x + offset * width;
        transform.position = position;
    }
}
