using UnityEngine;

/// <summary>
/// Surface de la mer de Sea Wolf Escape, faite des vagues animées de l'asset « water-waves » (simulation d'océan
/// Cinema 4D, fichier Alembic de 498 images sur une grille de 81 x 81). La simulation a été convertie hors ligne en un
/// « flipbook » de vagues qui se répète sans couture : dans l'espace, une période de l'océan simulé (~41,7 cellules),
/// raccordée sur ses bords ; dans le temps, un fondu enchaîné de la fin sur le début (boucle de 13,3 s, 200 images).
/// Pour chaque image, 48 x 48 texels : hauteur de l'eau, pentes de la surface déplacée et écume (jacobien), fichier .bytes.
/// Le flipbook est joué deux fois, à deux échelles et deux orientations (houle + clapot), pour casser la répétition ;
/// un troisième passage, très petit, ne sert qu'aux reflets.
/// La surface défile avec le décor (le motif recule à la vitesse du sous-marin) et la même hauteur est calculée sur le
/// CPU (HeightAt, SlopeAt) pour que le sous-marin, les bateaux, les mines et les coquillages suivent les vagues.
/// Le maillage est une grille plus fine près de la caméra, déformée par le shader Arcade/Escape Ocean.
/// </summary>
[DefaultExecutionOrder(-50)]
public class EscapeOcean : MonoBehaviour
{
    private const int HeaderSize = 32;

    [Tooltip("Vagues pré-calculées (EscapeOceanWaves.bytes)")]
    [SerializeField] private TextAsset waveData;

    [Tooltip("Matériau Arcade/Escape Ocean")]
    [SerializeField] private Material material;

    [Tooltip("Défilement du décor (trouvé dans la scène si vide)")]
    [SerializeField] private EscapeWorldScroller scroller;

    [Header("Maillage")]
    [Tooltip("Demi-largeur couverte, en mètres (au-delà des parois rocheuses)")]
    [SerializeField] private float halfWidth = 45f;

    [Tooltip("Étendue en z : derrière la caméra, puis jusqu'à l'horizon")]
    [SerializeField] private Vector2 zRange = new Vector2(-30f, 210f);

    [Tooltip("Pas de la grille au plus près (m), puis au loin")]
    [SerializeField] private Vector2 cellSize = new Vector2(0.3f, 3f);

    [Header("Houle (flipbook à grande échelle)")]
    [Tooltip("Taille d'une période des vagues, en mètres")]
    [SerializeField] private float swellTile = 11f;
    [Tooltip("Hauteur des vagues (multiplie la hauteur de la simulation, rapportée à la période)")]
    [SerializeField] private float swellHeight = 0.55f;
    [Tooltip("Vitesse de lecture du flipbook (1 = vitesse de la simulation)")]
    [SerializeField] private float swellSpeed = 0.75f;

    [Header("Clapot (flipbook plus petit, tourné)")]
    [SerializeField] private float chopTile = 4.3f;
    [SerializeField] private float chopHeight = 0.35f;
    [SerializeField] private float chopSpeed = 1.1f;
    [SerializeField] private float chopAngle = 63f;

    [Header("Reflets (pentes seulement)")]
    [SerializeField] private float detailTile = 1.4f;
    [SerializeField] private float detailStrength = 0.45f;
    [SerializeField] private float detailSpeed = 1.6f;

    private static readonly int WaveTexId = Shader.PropertyToID("_WaveTex");
    private static readonly int WaveTileId = Shader.PropertyToID("_WaveTile");
    private static readonly int WaveFrameId = Shader.PropertyToID("_WaveFrame");
    private static readonly int WaveAmpId = Shader.PropertyToID("_WaveAmp");
    private static readonly int WaveRotId = Shader.PropertyToID("_WaveRot");
    private static readonly int WaveScrollId = Shader.PropertyToID("_WaveScroll");
    private static readonly int WaveDecodeId = Shader.PropertyToID("_WaveDecode");
    private static readonly int SkyZenithId = Shader.PropertyToID("_SkyZenith");

    private int size;
    private int frames;
    private float fps;
    private float heightRange;
    private float slopeRange;
    private float[] heights;
    private Texture2DArray texture;
    private Mesh mesh;
    private MaterialPropertyBlock block;
    private MeshRenderer meshRenderer;
    private float time;

    /// <summary>Mer de la scène en cours (null sans mer).</summary>
    public static EscapeOcean Active { get; private set; }

    /// <summary>Niveau de la mer au repos.</summary>
    public float WaterLevel => transform.position.y;

    /// <summary>Multiplie la hauteur de la houle et du clapot (1 = réglages de l'inspecteur). Sert à Sea Wolf
    /// Remastered, où la mer grossit de phase en phase.</summary>
    public float WaveScale { get; set; } = 1f;

    /// <summary>Couleur du ciel reflétée par l'eau ; sans valeur, celle du matériau. Sert à Sea Wolf Remastered,
    /// où le ciel change de phase en phase.</summary>
    public Color? SkyZenith { get; set; }

    // Le rechargement du domaine est désactivé en Play Mode : on repart sans mer à chaque lancement
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Active = null;

    private void Awake()
    {
        if (scroller == null) scroller = FindAnyObjectByType<EscapeWorldScroller>();
        Load();
        BuildMesh();
    }

    private void OnEnable() => Active = this;

    private void OnDisable()
    {
        if (Active == this) Active = null;
    }

    private void OnDestroy()
    {
        if (texture != null) Destroy(texture);
        if (mesh != null) Destroy(mesh);
    }

    private void Update()
    {
        time += Time.deltaTime;
        Apply();
    }

    /// <summary>Hauteur de la surface de l'eau (y monde) à la verticale de ce point.</summary>
    public float HeightAt(Vector3 world)
    {
        if (heights == null) return WaterLevel;
        float scroll = scroller != null ? scroller.Distance : 0f;
        Vector2 p = new Vector2(world.x, world.z + scroll);
        GetOctaves(p, out Vector2 uv1, out Vector2 uv2);
        float h = SampleHeight(uv1, SwellFrame) * swellHeight * swellTile + SampleHeight(uv2, ChopFrame) * chopHeight * chopTile;
        return WaterLevel + h * WaveScale;
    }

    /// <summary>Pente moyenne de l'eau autour de ce point (dh/dx, dh/dz), mesurée sur ± span mètres.</summary>
    public Vector2 SlopeAt(Vector3 world, float span)
    {
        float hx = HeightAt(world + Vector3.right * span) - HeightAt(world - Vector3.right * span);
        float hz = HeightAt(world + Vector3.forward * span) - HeightAt(world - Vector3.forward * span);
        return new Vector2(hx, hz) / (2f * span);
    }

    private float SwellFrame => time * fps * swellSpeed;
    private float ChopFrame => time * fps * chopSpeed + frames * 0.37f;
    private float DetailFrame => time * fps * detailSpeed + frames * 0.71f;

    // Coordonnées dans le flipbook (en périodes) de la houle et du clapot ; le clapot est tourné et décalé
    private void GetOctaves(Vector2 p, out Vector2 uv1, out Vector2 uv2)
    {
        uv1 = p / swellTile;
        float a = chopAngle * Mathf.Deg2Rad;
        float c = Mathf.Cos(a), s = Mathf.Sin(a);
        uv2 = new Vector2(c * p.x - s * p.y, s * p.x + c * p.y) / chopTile + new Vector2(0.31f, 0.67f);
    }

    // Hauteur du flipbook (en périodes), interpolée dans l'espace et entre deux images
    private float SampleHeight(Vector2 uv, float frame)
    {
        float f = Mathf.Repeat(frame, frames);
        int f0 = (int)f;
        int f1 = (f0 + 1) % frames;
        float t = f - f0;
        return Mathf.Lerp(Bilinear(f0, uv), Bilinear(f1, uv), t);
    }

    private float Bilinear(int frame, Vector2 uv)
    {
        float x = Mathf.Repeat(uv.x, 1f) * size - 0.5f;
        float y = Mathf.Repeat(uv.y, 1f) * size - 0.5f;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float tx = x - x0, ty = y - y0;
        int xa = (x0 + size) % size, xb = (x0 + 1 + size) % size;
        int ya = (y0 + size) % size, yb = (y0 + 1 + size) % size;
        int b = frame * size * size;
        float h00 = heights[b + ya * size + xa], h10 = heights[b + ya * size + xb];
        float h01 = heights[b + yb * size + xa], h11 = heights[b + yb * size + xb];
        return Mathf.Lerp(Mathf.Lerp(h00, h10, tx), Mathf.Lerp(h01, h11, tx), ty);
    }

    // En-tête : "ESCW", taille, images, images par seconde, plage des hauteurs et des pentes (en périodes) ;
    // puis, par image, size × size texels RGBA8 : hauteur, pente u, pente v, écume
    private void Load()
    {
        if (waveData == null)
        {
            Debug.LogError("Sea Wolf Escape : les vagues pré-calculées ne sont pas assignées.", this);
            return;
        }

        byte[] bytes = waveData.bytes;
        if (bytes.Length < HeaderSize || bytes[0] != 'E' || bytes[1] != 'S' || bytes[2] != 'C' || bytes[3] != 'W')
        {
            Debug.LogError("Sea Wolf Escape : fichier de vagues invalide.", this);
            return;
        }
        size = System.BitConverter.ToInt32(bytes, 4);
        frames = System.BitConverter.ToInt32(bytes, 8);
        fps = System.BitConverter.ToSingle(bytes, 12);
        heightRange = System.BitConverter.ToSingle(bytes, 16);
        slopeRange = System.BitConverter.ToSingle(bytes, 20);

        int texels = size * size;
        texture = new Texture2DArray(size, size, frames, TextureFormat.RGBA32, true, true)
        {
            name = "Vagues (flipbook)",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
            anisoLevel = 2
        };
        heights = new float[texels * frames];
        var pixels = new Color32[texels];
        for (int f = 0; f < frames; f++)
        {
            int offset = HeaderSize + f * texels * 4;
            for (int i = 0; i < texels; i++)
            {
                int o = offset + i * 4;
                pixels[i] = new Color32(bytes[o], bytes[o + 1], bytes[o + 2], bytes[o + 3]);
                heights[f * texels + i] = (bytes[o] / 255f * 2f - 1f) * heightRange;
            }
            texture.SetPixels32(pixels, f);
        }
        texture.Apply(true, true);
    }

    // Grille plus serrée près de la caméra (z proche de 0, x proche de l'axe), plus lâche vers l'horizon et les parois
    private void BuildMesh()
    {
        var xs = new System.Collections.Generic.List<float>();
        for (float x = 0f; x < halfWidth; x += Mathf.Lerp(cellSize.x, cellSize.y, Mathf.Clamp01(x / 25f)))
        {
            xs.Add(x);
        }
        xs.Add(halfWidth);
        var columns = new System.Collections.Generic.List<float>();
        for (int i = xs.Count - 1; i > 0; i--) columns.Add(-xs[i]);
        columns.AddRange(xs);

        var rows = new System.Collections.Generic.List<float>();
        for (float z = zRange.x; z < zRange.y;)
        {
            rows.Add(z);
            z += Mathf.Lerp(cellSize.x, cellSize.y, Mathf.Clamp01((Mathf.Abs(z) - 8f) / 120f));
        }
        rows.Add(zRange.y);

        int w = columns.Count, h = rows.Count;
        var vertices = new Vector3[w * h];
        for (int j = 0; j < h; j++)
        for (int i = 0; i < w; i++)
        {
            vertices[j * w + i] = new Vector3(columns[i], 0f, rows[j]);
        }
        var triangles = new int[(w - 1) * (h - 1) * 6];
        int t = 0;
        for (int j = 0; j < h - 1; j++)
        for (int i = 0; i < w - 1; i++)
        {
            int v = j * w + i;
            triangles[t++] = v;
            triangles[t++] = v + w;
            triangles[t++] = v + 1;
            triangles[t++] = v + 1;
            triangles[t++] = v + w;
            triangles[t++] = v + w + 1;
        }

        mesh = new Mesh
        {
            name = "Surface de la mer",
            indexFormat = vertices.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16,
            vertices = vertices,
            triangles = triangles
        };
        mesh.normals = System.Array.ConvertAll(vertices, _ => Vector3.up);
        // Les vagues déplacent les sommets dans le shader : boîte élargie pour ne jamais être éliminée à tort
        mesh.bounds = new Bounds(new Vector3(0f, 0f, (zRange.x + zRange.y) * 0.5f), new Vector3(halfWidth * 2f, 6f, zRange.y - zRange.x));

        var filter = GetComponent<MeshFilter>();
        if (filter == null) filter = gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        meshRenderer = GetComponent<MeshRenderer>();
        if (meshRenderer == null) meshRenderer = gameObject.AddComponent<MeshRenderer>();
        if (material != null) meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        block = new MaterialPropertyBlock();
        Apply();
    }

    private void Apply()
    {
        if (meshRenderer == null || texture == null) return;
        float a = chopAngle * Mathf.Deg2Rad;
        block.SetTexture(WaveTexId, texture);
        block.SetVector(WaveTileId, new Vector4(swellTile, chopTile, detailTile, 0f));
        block.SetVector(WaveFrameId, new Vector4(Mathf.Repeat(SwellFrame, frames), Mathf.Repeat(ChopFrame, frames), Mathf.Repeat(DetailFrame, frames), frames));
        block.SetVector(WaveAmpId, new Vector4(swellHeight * WaveScale, chopHeight * WaveScale, detailStrength, 0f));
        if (SkyZenith.HasValue) block.SetColor(SkyZenithId, SkyZenith.Value);
        block.SetVector(WaveRotId, new Vector4(Mathf.Cos(a), Mathf.Sin(a), 0f, 0f));
        float scroll = scroller != null ? scroller.Distance : 0f;
        block.SetFloat(WaveScrollId, scroll);
        block.SetVector(WaveDecodeId, new Vector4(heightRange, slopeRange, 0f, 0f));
        meshRenderer.SetPropertyBlock(block);
    }
}
