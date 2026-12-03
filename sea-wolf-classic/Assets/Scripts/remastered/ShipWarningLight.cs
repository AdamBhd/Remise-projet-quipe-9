using UnityEngine;

/// <summary>
/// Feu d'alerte d'un bateau de Sea Wolf Remastered : un halo lumineux qui clignote au-dessus du bateau juste avant
/// qu'il tire sa torpille, de plus en plus vite et de plus en plus fort, puis un éclair au moment du tir.
/// Remplace l'ancien tremblement du bateau. Créé par Target.AttackSequence ; il se détruit tout seul après le tir,
/// ou si le bateau est coulé avant.
/// Le halo est un quad dessiné par le shader Arcade/Remastered Warning Light (matériau Resources/Remastered/
/// WarningLight) ; une lumière ponctuelle éclaire aussi la coque du bateau.
/// </summary>
public class ShipWarningLight : MonoBehaviour
{
    private const string MaterialResourcePath = "Remastered/WarningLight";

    // Réglages du feu
    private const float BaseDiameter = 2.6f;      // diamètre du halo éteint → allumé, en mètres
    private const float PulseDiameter = 4.2f;
    private const float FlashDiameter = 7f;       // éclair du tir
    private const float StartBlinksPerSecond = 3f;
    private const float EndBlinksPerSecond = 9f;
    private const float FlashDuration = 0.18f;
    private const float HeightAboveShip = 0.4f;
    private const float LightIntensity = 14f;
    private const float LightRange = 12f;

    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    private static Material sharedMaterial;
    private static Mesh quad;

    private Transform ship;
    private Vector3 offsetFromShip;
    private float duration;
    private float elapsed;
    private float blinkPhase;
    private MeshRenderer haloRenderer;
    private MaterialPropertyBlock block;
    private Light pointLight;

    /// <summary>Allume le feu d'alerte sur ce bateau pendant <paramref name="duration"/> secondes (délai avant le tir).</summary>
    public static ShipWarningLight Play(Transform ship, float duration)
    {
        if (ship == null) return null;

        if (sharedMaterial == null) sharedMaterial = Resources.Load<Material>(MaterialResourcePath);
        if (sharedMaterial == null)
        {
            Debug.LogWarning("ShipWarningLight : matériau Resources/" + MaterialResourcePath + " introuvable.");
            return null;
        }

        // Pas enfant du bateau : son échelle n'est pas uniforme et déformerait le halo
        var go = new GameObject("Ship Warning Light");
        var light = go.AddComponent<ShipWarningLight>();
        light.Setup(ship, Mathf.Max(0.05f, duration));
        return light;
    }

    private void Setup(Transform target, float time)
    {
        ship = target;
        duration = time;

        // Au-dessus du point le plus haut du bateau, au milieu
        Vector3 top = ship.position + Vector3.up * 2f;
        bool hasBounds = false;
        Bounds bounds = default;
        foreach (Renderer r in ship.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer) continue;
            if (hasBounds) bounds.Encapsulate(r.bounds);
            else { bounds = r.bounds; hasBounds = true; }
        }
        if (hasBounds) top = new Vector3(bounds.center.x, bounds.max.y + HeightAboveShip, bounds.center.z);
        offsetFromShip = top - ship.position;
        transform.position = top;

        if (quad == null) quad = BuildQuad();
        gameObject.AddComponent<MeshFilter>().sharedMesh = quad;
        haloRenderer = gameObject.AddComponent<MeshRenderer>();
        haloRenderer.sharedMaterial = sharedMaterial;
        haloRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        haloRenderer.receiveShadows = false;
        block = new MaterialPropertyBlock();

        pointLight = gameObject.AddComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = sharedMaterial.HasProperty("_Color") ? sharedMaterial.GetColor("_Color") : new Color(1f, 0.01f, 0.01f);
        pointLight.range = LightRange;
        pointLight.shadows = LightShadows.None;

        Apply(0f, BaseDiameter);
    }

    private void Update()
    {
        if (ship == null)
        {
            Destroy(gameObject);
            return;
        }
        if (GameManagerRemastered.Instance != null && !GameManagerRemastered.Instance.isPlaying) return;

        elapsed += Time.deltaTime;

        if (elapsed >= duration)
        {
            // Éclair du tir, qui s'éteint très vite
            float f = (elapsed - duration) / FlashDuration;
            if (f >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            float fade = 1f - f;
            Apply(2.2f * fade * fade, Mathf.Lerp(FlashDiameter, PulseDiameter, f));
            return;
        }

        // Clignotement de plus en plus rapide et de plus en plus fort à l'approche du tir
        float t = elapsed / duration;
        blinkPhase += Time.deltaTime * Mathf.Lerp(StartBlinksPerSecond, EndBlinksPerSecond, t);
        float blink = 0.5f - 0.5f * Mathf.Cos(blinkPhase * Mathf.PI * 2f);
        blink *= blink;
        float intensity = Mathf.Lerp(0.15f, 1f, blink) * Mathf.Lerp(0.7f, 1.25f, t);
        Apply(intensity, Mathf.Lerp(BaseDiameter, PulseDiameter, blink));
    }

    private void LateUpdate()
    {
        if (ship != null) transform.position = ship.position + offsetFromShip;

        // Ce feu est dessiné après l'interface : caché pendant les écrans de début et de fin (RebornMenus)
        var game = GameManagerRemastered.Instance;
        bool visible = game == null || game.isPlaying;
        haloRenderer.enabled = visible;
        pointLight.enabled = visible;
    }

    private void Apply(float intensity, float diameter)
    {
        transform.localScale = Vector3.one * diameter;
        block.SetFloat(IntensityId, intensity);
        haloRenderer.SetPropertyBlock(block);
        pointLight.intensity = LightIntensity * intensity;
    }

    // Quad de 1 x 1 centré ; le shader l'oriente face à la caméra. Boîte englobante cubique : le quad tourne.
    private static Mesh BuildQuad()
    {
        var mesh = new Mesh { name = "Warning Light Quad" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f)
        };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one);
        mesh.hideFlags = HideFlags.HideAndDontSave;
        return mesh;
    }
}
