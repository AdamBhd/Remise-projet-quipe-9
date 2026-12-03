using UnityEngine;

/// <summary>
/// Effet d'un sous-marin touché par une torpille sous l'eau, entièrement en particules (aucun prefab requis) :
/// bref éclair chaud, onde de choc, éclats incandescents qui s'éteignent vite, nuage sombre de vase et de
/// mazout, débris qui coulent et grosses bulles qui remontent vers la surface.
/// </summary>
public static class HuntUnderwaterExplosion
{
    private const float MaxLifetime = 6f;

    private static Texture2D softTexture;
    private static Texture2D bubbleTexture;
    private static Material additiveMaterial;
    private static Material alphaMaterial;
    private static Material bubbleMaterial;

    /// <param name="size">Taille approximative de l'effet (en mètres, ~ longueur du sous-marin).</param>
    /// <param name="flashColor">Couleur de l'éclair et des éclats chauds.</param>
    public static void Play(Vector3 position, float size, Color flashColor)
    {
        size = Mathf.Max(0.5f, size);
        EnsureResources();

        var root = new GameObject("Underwater Explosion");
        root.transform.position = position;

        Flash(root.transform, size, flashColor);
        ShockWave(root.transform, size);
        HotSparks(root.transform, size, flashColor);
        SiltCloud(root.transform, size);
        Debris(root.transform, size);
        Bubbles(root.transform, size);

        Object.Destroy(root, MaxLifetime);
    }

    /// <summary>
    /// Mort d'un poisson touché par une torpille : uniquement de petits éclats de sang rouge, projetés puis
    /// freinés par l'eau. Volontairement discret (ni bulles, ni débris, ni nuage).
    /// </summary>
    /// <param name="size">Longueur approximative du poisson, en mètres.</param>
    public static void PlayFishDeath(Vector3 position, float size)
    {
        size = Mathf.Max(0.3f, size);
        EnsureResources();

        var root = new GameObject("Fish Death");
        root.transform.position = position;

        // Éclats : petites particules d'un rouge vif projetées dans toutes les directions, freinées par l'eau
        ParticleSystem drops = Create("Blood Drops", root.transform, alphaMaterial, 1.2f, 24);
        ParticleSystem.MainModule dropsMain = drops.main;
        dropsMain.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
        dropsMain.startSpeed = new ParticleSystem.MinMaxCurve(size * 0.8f, size * 2f);
        dropsMain.startSize = new ParticleSystem.MinMaxCurve(size * 0.03f, size * 0.07f);
        dropsMain.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.7f, 0.05f, 0.07f, 1f), new Color(0.9f, 0.12f, 0.12f, 1f));
        dropsMain.gravityModifier = 0.03f;
        Sphere(drops, size * 0.1f);
        drops.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });
        Drag(drops, 1f, 0.04f);
        ColorOverLifetime(drops, Color.white, 0.4f, 1f);
        drops.Play();

        Object.Destroy(root, 2.5f);
    }

    // ---------------------------------------------------------------- couches

    private static void Flash(Transform parent, float size, Color color)
    {
        ParticleSystem ps = Create("Flash", parent, additiveMaterial, 0.3f, 1);
        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = 0.28f;
        main.startSpeed = 0f;
        main.startSize = size * 0.9f;
        main.startColor = new Color(1f, 0.85f, 0.55f, 1f);

        ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        SizeOverLifetime(ps, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1f));
        ColorOverLifetime(ps, Color.Lerp(color, Color.white, 0.5f), 0.2f, 1f);
        ps.Play();
    }

    private static void ShockWave(Transform parent, float size)
    {
        ParticleSystem ps = Create("Shock Wave", parent, additiveMaterial, 0.8f, 1);
        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = 0.7f;
        main.startSpeed = 0f;
        main.startSize = size * 0.5f;

        ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        SizeOverLifetime(ps, new AnimationCurve(
            new Keyframe(0f, 0.2f, 0f, 4f), new Keyframe(1f, 3.2f, 0.5f, 0f)));
        ColorOverLifetime(ps, new Color(0.55f, 0.85f, 1f, 0.35f), 0.0f, 1f);
        ps.Play();
    }

    private static void HotSparks(Transform parent, float size, Color color)
    {
        ParticleSystem ps = Create("Hot Sparks", parent, additiveMaterial, 1f, 40);
        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(size * 1.2f, size * 3f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.04f, size * 0.1f);
        main.startColor = new ParticleSystem.MinMaxGradient(color, new Color(1f, 0.9f, 0.6f, 1f));

        Sphere(ps, size * 0.15f);
        ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
        Drag(ps, 1f, 0.04f);
        ColorOverLifetime(ps, color, 0.0f, 0.5f);
        ps.Play();
    }

    private static void SiltCloud(Transform parent, float size)
    {
        ParticleSystem ps = Create("Silt Cloud", parent, alphaMaterial, 4f, 16);
        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(size * 0.3f, size * 0.9f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size * 0.9f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.08f, 0.1f, 0.12f, 0.6f), new Color(0.2f, 0.17f, 0.12f, 0.5f));
        main.gravityModifier = -0.01f;

        Sphere(ps, size * 0.2f);
        ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 16) });
        Drag(ps, 1f, 0.03f);
        SizeOverLifetime(ps, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.6f));
        ColorOverLifetime(ps, Color.white, 0.15f, 1f);
        ps.Play();
    }

    private static void Debris(Transform parent, float size)
    {
        ParticleSystem ps = Create("Debris", parent, alphaMaterial, 3f, 18);
        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(size * 0.8f, size * 2f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.04f, size * 0.1f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.12f, 0.12f, 0.13f, 1f), new Color(0.3f, 0.26f, 0.22f, 1f));
        main.gravityModifier = 0.12f; // les débris coulent doucement

        Sphere(ps, size * 0.2f);
        ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
        Drag(ps, 1f, 0.05f);
        ColorOverLifetime(ps, Color.white, 0.6f, 1f);
        ps.Play();
    }

    private static void Bubbles(Transform parent, float size)
    {
        ParticleSystem ps = Create("Bubbles", parent, bubbleMaterial, 1.6f, 200);
        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(size * 0.1f, size * 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.02f, size * 0.08f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.95f, 1f, 0.9f), Color.white);
        main.gravityModifier = -0.08f; // flottabilité : les bulles remontent

        Sphere(ps, size * 0.35f);
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 30f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 70) });

        // Les bulles perdent vite leur élan horizontal puis se balancent en montant
        ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.dampen = 0.08f;
        limit.limit = size * 0.5f;

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = size * 0.08f;
        noise.frequency = 0.8f;
        noise.scrollSpeed = 0.5f;

        ColorOverLifetime(ps, Color.white, 0.7f, 1f);
        ps.Play();
    }

    // ---------------------------------------------------------------- utilitaires

    private static ParticleSystem Create(string name, Transform parent, Material material, float duration, int maxParticles)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = duration;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxParticles + 50;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return ps;
    }

    private static void Sphere(ParticleSystem ps, float radius)
    {
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
    }

    /// <summary>Ralentit les particules (traînée de l'eau) : vitesse × (1 → end) sur la durée de vie.</summary>
    private static void Drag(ParticleSystem ps, float start, float end)
    {
        ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = 0f;
        velocity.y = 0f;
        velocity.z = 0f;
        velocity.speedModifier = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, start, 0f, -2.5f), new Keyframe(0.5f, Mathf.Lerp(start, end, 0.75f)), new Keyframe(1f, end)));
    }

    private static void SizeOverLifetime(ParticleSystem ps, AnimationCurve curve)
    {
        ParticleSystem.SizeOverLifetimeModule module = ps.sizeOverLifetime;
        module.enabled = true;
        module.size = new ParticleSystem.MinMaxCurve(1f, curve);
    }

    /// <summary>Multiplie la couleur de départ ; opaque jusqu'à « fadeStart », puis fondu jusqu'à la fin.</summary>
    private static void ColorOverLifetime(ParticleSystem ps, Color tint, float fadeStart, float peakAlpha)
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint * 0.35f, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f), new GradientAlphaKey(Mathf.Max(tint.a, 0.01f) * Mathf.Min(peakAlpha, 1f), 0.05f),
                new GradientAlphaKey(Mathf.Max(tint.a, 0.01f) * Mathf.Min(peakAlpha, 1f), fadeStart), new GradientAlphaKey(0f, 1f)
            });
        ParticleSystem.ColorOverLifetimeModule module = ps.colorOverLifetime;
        module.enabled = true;
        module.color = gradient;
    }

    private static void EnsureResources()
    {
        if (softTexture == null)
        {
            softTexture = MakeTexture("Soft Particle", rim: false);
        }

        if (bubbleTexture == null)
        {
            bubbleTexture = MakeTexture("Bubble Particle", rim: true);
        }

        additiveMaterial = Ensure(additiveMaterial, "Underwater Additive", softTexture, true);
        alphaMaterial = Ensure(alphaMaterial, "Underwater Alpha", softTexture, false);
        bubbleMaterial = Ensure(bubbleMaterial, "Underwater Bubble", bubbleTexture, false);
    }

    private static Material Ensure(Material material, string name, Texture2D texture, bool additive)
    {
        if (material != null)
        {
            return material;
        }

        material = HuntModelUtility.CreateTransparentMaterial(name, Color.white, additive);
        material.mainTexture = texture;
        if (material.HasProperty("_BaseMap"))
        {
            material.SetTexture("_BaseMap", texture);
        }

        return material;
    }

    private static Texture2D MakeTexture(string name, bool rim)
    {
        const int N = 64;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[N * N];
        for (int y = 0; y < N; y++)
        {
            for (int x = 0; x < N; x++)
            {
                float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                float a;
                if (rim)
                {
                    // Bulle : fin anneau lumineux + léger remplissage + petit reflet
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.82f) / 0.14f);
                    float fill = r < 0.82f ? 0.12f : 0f;
                    Vector2 hl = new Vector2(x + 0.5f - N * 0.35f, y + 0.5f - N * 0.68f) / (N * 0.12f);
                    float highlight = Mathf.Clamp01(1f - hl.magnitude);
                    a = Mathf.Clamp01(ring + fill + highlight) * Mathf.Clamp01((1f - r) / 0.05f);
                }
                else
                {
                    a = Mathf.Clamp01(1f - r);
                    a *= a * (3f - 2f * a); // smoothstep : bord doux
                }

                pixels[y * N + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }
}
