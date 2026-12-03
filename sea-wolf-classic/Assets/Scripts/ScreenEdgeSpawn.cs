using UnityEngine;

/// <summary>
/// Place les objets qui traversent l'image d'un jeu 2D (bateaux, mines) juste à l'extérieur de son bord, pour qu'ils
/// entrent aussitôt dans l'image, et calcule où ils en sont sortis par le bord opposé.
/// L'image est celle de la caméra orthographique du jeu (rendue dans une RenderTexture affichée sur l'écran du périscope).
/// </summary>
public static class ScreenEdgeSpawn
{
    /// <summary>Demi-largeur de l'image de la caméra, dans le monde du jeu.</summary>
    public static float HalfWidth(Camera camera)
    {
        RenderTexture image = camera.targetTexture;
        float aspect = image != null ? (float)image.width / image.height : camera.aspect;
        return camera.orthographicSize * aspect;
    }

    /// <summary>Décale l'objet à l'horizontale : son bord le plus proche de l'image est à margin du bord gauche ou droit.</summary>
    public static void PlaceOutside(GameObject target, Camera camera, bool leftSide, float margin)
    {
        float edge = HalfWidth(camera) + margin + HalfExtent(target);
        Vector3 position = target.transform.position;
        position.x = camera.transform.position.x + (leftSide ? -edge : edge);
        target.transform.position = position;
    }

    /// <summary>
    /// Abscisse au-delà de laquelle l'objet est entièrement sorti par le bord gauche ou droit de l'image,
    /// même si la caméra se décale ensuite de panRange dans ce sens.
    /// </summary>
    public static float ExitX(GameObject target, Camera camera, bool rightSide, float margin, float panRange)
    {
        float edge = HalfWidth(camera) + margin + HalfExtent(target) + panRange;
        return camera.transform.position.x + (rightSide ? edge : -edge);
    }

    // Demi-largeur de l'objet (ensemble de ses sprites)
    private static float HalfExtent(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return 0f;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return Mathf.Max(Mathf.Abs(bounds.min.x - target.transform.position.x), Mathf.Abs(bounds.max.x - target.transform.position.x));
    }
}
