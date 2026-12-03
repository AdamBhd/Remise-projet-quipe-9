using UnityEngine;

/// <summary>
/// Outils communs aux sous-marins et aux missiles : alignement et mise à l'échelle automatique d'un modèle,
/// boîte englobante exprimée dans le repère de l'objet, et test de touche par rayon contre cette boîte.
/// </summary>
public static class HuntModelUtility
{
    /// <summary>
    /// Aligne l'axe le plus long du modèle sur l'avant (+Z) de son parent, applique la correction
    /// d'orientation, met le modèle à la longueur voulue puis recentre son volume sur le pivot du parent.
    /// </summary>
    public static void FitModel(Transform model, float length, Vector3 rotationOffset)
    {
        Transform root = model.parent;
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);

        model.localPosition = Vector3.zero;
        model.localRotation = Quaternion.identity;
        if (!TryGetLocalBounds(root, renderers, out Bounds bounds))
        {
            return;
        }

        Vector3 e = bounds.extents;
        Vector3 longest = e.x >= e.y && e.x >= e.z ? Vector3.right : e.y >= e.z ? Vector3.up : Vector3.forward;
        model.localRotation = Quaternion.Euler(rotationOffset) * Quaternion.FromToRotation(longest, Vector3.forward);

        if (TryGetLocalBounds(root, renderers, out bounds) && bounds.size.z > 1e-4f)
        {
            model.localScale *= length / bounds.size.z;
        }

        if (TryGetLocalBounds(root, renderers, out bounds))
        {
            model.localPosition -= bounds.center;
        }
    }

    /// <summary>Boîte englobante des renderers, exprimée dans le repère de « space ».</summary>
    public static bool TryGetLocalBounds(Transform space, Renderer[] renderers, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (Renderer r in renderers)
        {
            if (r == null)
            {
                continue;
            }

            Bounds world = r.bounds;
            Vector3 min = world.min;
            Vector3 max = world.max;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? min.x : max.x,
                                             (i & 2) == 0 ? min.y : max.y,
                                             (i & 4) == 0 ? min.z : max.z);
                Vector3 local = space.InverseTransformPoint(corner);
                if (!found)
                {
                    bounds = new Bounds(local, Vector3.zero);
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(local);
                }
            }
        }

        return found;
    }

    /// <summary>
    /// Rayon monde contre une boîte exprimée dans le repère de « space » (échelle 1),
    /// ce qui suit l'orientation de l'objet au lieu d'une boîte alignée sur les axes du monde.
    /// </summary>
    public static bool IntersectLocalBounds(Transform space, Bounds localBounds, Ray ray, float maxDistance,
                                            float margin, out float distance)
    {
        localBounds.Expand(margin * 2f);
        Ray local = new Ray(space.InverseTransformPoint(ray.origin), space.InverseTransformDirection(ray.direction));
        if (localBounds.IntersectRay(local, out distance) && distance <= maxDistance)
        {
            return true;
        }

        distance = 0f;
        return false;
    }

    /// <summary>Matériau transparent non éclairé (explosions, flash de dégâts, traînées).</summary>
    public static Material CreateTransparentMaterial(string materialName, Color color, bool additive)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        var material = new Material(shader) { name = materialName };
        SetColor(material, color);
        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)(additive
                ? UnityEngine.Rendering.BlendMode.One
                : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        return material;
    }

    public static void SetColor(Material material, Color color)
    {
        material.color = color;
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }
    }
}
