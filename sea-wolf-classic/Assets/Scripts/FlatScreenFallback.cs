using UnityEngine;

/// <summary>
/// Sans casque XR actif (tests au clavier dans l'éditeur, ou PC sans casque), le jeu 2D s'affiche
/// directement en plein écran au lieu de l'écran du périscope : la caméra du jeu rend à l'écran
/// au lieu de la RenderTexture, et la caméra du casque est désactivée.
/// Dans le périscope, l'écran reste affiché dans la lunette, même sans casque (tête simulée au clavier / souris).
/// </summary>
public class FlatScreenFallback : MonoBehaviour
{
    [Tooltip("Caméra du jeu 2D (rend normalement dans la RenderTexture affichée dans le périscope)")]
    [SerializeField] private Camera gameCamera;

    [Tooltip("Caméra du casque (XR Origin), désactivée en mode écran plat. Vide = la scène n'a pas de vue casque.")]
    [SerializeField] private Camera xrCamera;

    private void Awake()
    {
        // Une scène sans caméra de casque (ex. Sea Wolf Remastered) s'affiche toujours à plat hors du périscope
        bool hasHeadsetView = XRPresence.IsXRLoaded && xrCamera != null;
        if (hasHeadsetView || PeriscopeView.Instance != null || gameCamera == null) return;

        gameCamera.targetTexture = null; // rendu direct dans la Game view
        if (xrCamera != null) xrCamera.enabled = false;
    }
}
