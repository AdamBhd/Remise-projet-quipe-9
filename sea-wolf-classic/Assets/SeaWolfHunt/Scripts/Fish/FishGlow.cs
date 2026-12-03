using UnityEngine;

/// <summary>
/// Traînée lumineuse laissée derrière un poisson rare (orange) ou légendaire (jaune doré, plus large et plus brillante,
/// avec un cœur clair). Créée par FishSwimmer ; aucun halo autour du poisson.
/// Matériau : Resources/FishGlowMaterial (URP Particles/Unlit additif), teinté via MaterialPropertyBlock.
/// </summary>
public static class FishGlow
{
    private const string MaterialResource = "FishGlowMaterial";

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly Color RareColor = new Color(1f, 0.45f, 0.05f, 1f);
    private static readonly Color LegendaryColor = new Color(1f, 0.82f, 0.15f, 1f);
    private static readonly Color LegendaryCoreColor = new Color(1f, 0.97f, 0.7f, 1f);

    private static Texture2D trailTexture;
    private static Material sharedMaterial;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        trailTexture = null;
        sharedMaterial = null;
    }

    /// <summary>Ajoute la traînée correspondant à la rareté (rien pour Common).</summary>
    public static void Attach(FishSwimmer fish, FishRarity rarity, float length)
    {
        if (rarity == FishRarity.Common)
        {
            return;
        }

        Material material = GetMaterial();
        if (material == null)
        {
            Debug.LogWarning("FishGlow : matériau « " + MaterialResource + " » introuvable dans Resources.", fish);
            return;
        }

        // Point d'émission à la queue (axe +Z local = tête).
        Transform emitter = new GameObject("Trail").transform;
        emitter.SetParent(fish.transform, false);
        emitter.localPosition = new Vector3(0f, 0f, -length * 0.4f);

        if (rarity == FishRarity.Legendary)
        {
            AddTrail(emitter.gameObject, material, length * 0.34f, 1.5f, LegendaryColor);
            // Cœur clair et étroit, très brillant : un second objet car un objet ne porte qu'un TrailRenderer.
            Transform core = new GameObject("Trail Core").transform;
            core.SetParent(emitter, false);
            AddTrail(core.gameObject, material, length * 0.12f, 1.1f, LegendaryCoreColor);
        }
        else
        {
            AddTrail(emitter.gameObject, material, length * 0.24f, 1f, RareColor);
        }
    }

    private static void AddTrail(GameObject target, Material material, float width, float time, Color color)
    {
        TrailRenderer trail = target.AddComponent<TrailRenderer>();
        trail.sharedMaterial = material;
        trail.time = time;
        trail.minVertexDistance = 0.05f;
        trail.alignment = LineAlignment.View;
        trail.textureMode = LineTextureMode.Stretch;
        trail.numCapVertices = 4;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.35f, 0.7f), new Keyframe(1f, 0f));
        trail.widthMultiplier = width;

        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.Lerp(color, Color.white, 0.35f), 0f),
                new GradientColorKey(color, 0.4f),
                new GradientColorKey(color, 1f)
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.75f, 0.4f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = gradient;

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetTexture(BaseMapId, GetTrailTexture());
        block.SetColor(BaseColorId, Color.white);
        trail.SetPropertyBlock(block);
        trail.Clear();
    }

    private static Material GetMaterial()
    {
        if (sharedMaterial == null)
        {
            sharedMaterial = Resources.Load<Material>(MaterialResource);
        }

        return sharedMaterial;
    }

    /// <summary>Dégradé en travers de la traînée : opaque au centre, transparent sur les bords.</summary>
    private static Texture2D GetTrailTexture()
    {
        if (trailTexture == null)
        {
            const int w = 4;
            const int h = 32;
            trailTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "FishTrail",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h * 2f - 1f; // -1 .. 1 en travers
                float a = Mathf.Pow(1f - Mathf.Abs(v), 1.4f);
                for (int x = 0; x < w; x++)
                {
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            trailTexture.SetPixels32(px);
            trailTexture.Apply(false, true);
        }

        return trailTexture;
    }
}
