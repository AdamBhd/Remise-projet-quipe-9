using UnityEngine;

/// <summary>
/// Explosions de Sea Wolf Hunt : un prefab d'explosion (War FX, comme dans les autres jeux) joué à une position,
/// ou, à défaut, une sphère lumineuse qui grossit puis s'estompe avant de disparaître.
/// </summary>
public class HuntExplosion : MonoBehaviour
{
    // Filet de sécurité : les prefabs War FX se détruisent seuls à la fin des particules (CFX_AutoDestructShuriken)
    private const float PrefabMaxLifetime = 15f;

    private static Mesh sphereMesh;

    private Material material;
    private Color color;
    private float size;
    private float duration;
    private float elapsed;

    /// <summary>
    /// Joue le prefab d'explosion à cette position. Sans prefab, retombe sur la sphère lumineuse
    /// (taille et couleur de secours).
    /// </summary>
    public static void Play(GameObject prefab, float prefabScale, Vector3 position, float fallbackSize, Color fallbackColor,
                            float fallbackDuration)
    {
        if (prefab == null)
        {
            Spawn(position, fallbackSize, fallbackColor, fallbackDuration);
            return;
        }

        GameObject effect = Instantiate(prefab, position, Quaternion.identity);
        effect.transform.localScale *= prefabScale;
        Destroy(effect, PrefabMaxLifetime);
    }

    public static void Spawn(Vector3 position, float size, Color color, float duration = 0.8f)
    {
        if (sphereMesh == null)
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphereMesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temp);
        }

        var go = new GameObject("Explosion");
        go.transform.position = position;
        go.transform.localScale = Vector3.zero;
        go.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        HuntExplosion explosion = go.AddComponent<HuntExplosion>();
        explosion.material = HuntModelUtility.CreateTransparentMaterial("Explosion Material", color, true);
        explosion.color = color;
        explosion.size = size;
        explosion.duration = Mathf.Max(0.05f, duration);
        mr.sharedMaterial = explosion.material;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        transform.localScale = Vector3.one * (size * (1f - (1f - t) * (1f - t)));
        Color c = color;
        c.a *= 1f - t;
        HuntModelUtility.SetColor(material, c);

        if (t >= 1f)
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (material != null)
        {
            Destroy(material);
        }
    }
}
