using UnityEngine;

/// <summary>
/// Nuages de Sea Wolf Remastered : une couche de nuages qui dérive lentement dans le ciel, au-dessus de la mer.
/// Ce composant construit un grand plan horizontal en altitude et la texture de bruit (répétable, sans couture) dont
/// le shader Arcade/Remastered Clouds tire la forme des nuages ; le vent, les couleurs et le fondu vers l'horizon
/// se règlent sur le matériau. Le ciel se couvre de phase en phase, à l'approche de la tempête.
/// Les nuages sont derrière tout le reste (bateaux, montagnes, oiseaux).
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class RemasteredClouds : MonoBehaviour
{
    [Tooltip("Matériau Arcade/Remastered Clouds")]
    [SerializeField] private Material material;

    [Header("Plan des nuages")]
    [Tooltip("Altitude des nuages au-dessus de cet objet, en mètres")]
    [SerializeField] private float altitude = 160f;
    [Tooltip("Demi-largeur du plan (x), en mètres")]
    [SerializeField] private float halfWidth = 1400f;
    [Tooltip("Étendue en z : derrière la caméra, puis vers l'horizon")]
    [SerializeField] private Vector2 zRange = new Vector2(-150f, 1000f);

    [Header("Couverture nuageuse par phase (0 = ciel dégagé, 1 = couvert)")]
    [Range(0f, 1f)] [SerializeField] private float coveragePhase1 = 0.47f;
    [Range(0f, 1f)] [SerializeField] private float coveragePhase2 = 0.54f;
    [Range(0f, 1f)] [SerializeField] private float coveragePhase3 = 0.6f;
    [Tooltip("Temps pour passer d'une couverture à l'autre, en secondes")]
    [SerializeField] private float coverageChangeDuration = 4f;

    private const int NoiseSize = 256;
    private static readonly int NoiseId = Shader.PropertyToID("_CloudNoise");
    private static readonly int CoverageId = Shader.PropertyToID("_Coverage");

    private Texture2D noise;
    private Mesh mesh;
    private MeshRenderer meshRenderer;
    private MaterialPropertyBlock block;
    private float coverage;

    private void Awake()
    {
        BuildMesh();
        noise = BuildNoise();

        meshRenderer = GetComponent<MeshRenderer>();
        if (material != null) meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;

        block = new MaterialPropertyBlock();
        coverage = TargetCoverage();
        Apply();
    }

    private void OnDestroy()
    {
        if (noise != null) Destroy(noise);
        if (mesh != null) Destroy(mesh);
    }

    private void Update()
    {
        float target = TargetCoverage();
        if (Mathf.Approximately(coverage, target)) return;
        float step = Time.deltaTime / Mathf.Max(0.01f, coverageChangeDuration) * 0.2f;
        coverage = Mathf.MoveTowards(coverage, target, step);
        Apply();
    }

    private float TargetCoverage()
    {
        int phase = GameManagerRemastered.Instance != null ? GameManagerRemastered.Instance.currentPhase : 1;
        return phase >= 3 ? coveragePhase3 : phase == 2 ? coveragePhase2 : coveragePhase1;
    }

    private void Apply()
    {
        block.SetTexture(NoiseId, noise);
        block.SetFloat(CoverageId, coverage);
        meshRenderer.SetPropertyBlock(block);
    }

    private void BuildMesh()
    {
        mesh = new Mesh { name = "Couche de nuages" };
        mesh.vertices = new[]
        {
            new Vector3(-halfWidth, altitude, zRange.x), new Vector3(halfWidth, altitude, zRange.x),
            new Vector3(-halfWidth, altitude, zRange.y), new Vector3(halfWidth, altitude, zRange.y)
        };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateBounds();
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    // Bruit de valeur à plusieurs octaves, périodique : la texture se répète sans couture dans les deux sens
    private static Texture2D BuildNoise()
    {
        var texture = new Texture2D(NoiseSize, NoiseSize, TextureFormat.R8, true, true)
        {
            name = "Bruit des nuages",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
            anisoLevel = 4
        };

        var values = new float[NoiseSize * NoiseSize];
        float min = float.MaxValue, max = float.MinValue;
        for (int y = 0; y < NoiseSize; y++)
        for (int x = 0; x < NoiseSize; x++)
        {
            float u = x / (float)NoiseSize, v = y / (float)NoiseSize;
            float sum = 0f, amplitude = 0.5f;
            int period = 4;
            for (int octave = 0; octave < 5; octave++)
            {
                sum += PeriodicNoise(u * period, v * period, period, octave) * amplitude;
                amplitude *= 0.5f;
                period *= 2;
            }
            values[y * NoiseSize + x] = sum;
            if (sum < min) min = sum;
            if (sum > max) max = sum;
        }

        var pixels = new Color32[values.Length];
        float range = Mathf.Max(1e-5f, max - min);
        for (int i = 0; i < values.Length; i++)
        {
            byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01((values[i] - min) / range) * 255f);
            pixels[i] = new Color32(b, b, b, 255);
        }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }

    private static float PeriodicNoise(float x, float y, int period, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float tx = x - x0, ty = y - y0;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        int xa = x0 % period, xb = (x0 + 1) % period;
        int ya = y0 % period, yb = (y0 + 1) % period;
        return Mathf.Lerp(
            Mathf.Lerp(Hash(xa, ya, seed), Hash(xb, ya, seed), tx),
            Mathf.Lerp(Hash(xa, yb, seed), Hash(xb, yb, seed), tx),
            ty);
    }

    private static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }
    }
}
