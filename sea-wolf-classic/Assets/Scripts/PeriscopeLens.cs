using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Lunette du périscope : un cadre noir ne laisse voir qu'une fenêtre rectangulaire, de la hauteur de l'écran
/// (du bord haut au bord bas de l'image) et un peu moins large que lui.
/// La fenêtre suit la tête du joueur à l'horizontale seulement : tourner la tête la fait glisser le long de l'écran,
/// lever ou baisser la tête ne la déplace pas (on regarde alors le cadre noir). Elle suit le regard de la même façon
/// dans tous les jeux et s'arrête quand son centre atteint maxScreenOffset de part et d'autre du milieu de l'écran
/// (par défaut le quart de l'écran). Sa position est publiée (WindowOffset, Aim) pour les jeux dont le viseur la suit.
/// Le cadre est placé à la distance de l'écran, pour que ses bords se confondent avec ceux de l'image dans le casque,
/// et dessiné par-dessus tout le reste (shader Arcade/Periscope Lens) : hors de la fenêtre, tout est d'un noir profond.
/// Dans la fenêtre, un fond recouvre tout ce qui n'est pas l'écran LCD : quand la fenêtre dépasse de l'écran, on voit
/// le même décor pour tous les jeux, un noir légèrement éclairé par l'écran. À placer sur la caméra du casque ;
/// PeriscopeView le cale sur l'écran du contenu affiché (voir Fit).
/// </summary>
[RequireComponent(typeof(Camera))]
public class PeriscopeLens : MonoBehaviour
{
    // Assez grand pour couvrir tout le champ du casque autour de la fenêtre
    private const float FrameHalfSize = 500f;

    [Tooltip("Shader Arcade/Periscope Lens")]
    [SerializeField] private Shader lensShader;

    [Tooltip("Affiche le cadre noir et le fond. Décoché : la fenêtre n'est plus dessinée, mais elle suit toujours la tête " +
             "(WindowOffset, Aim) pour les viseurs et le HUD")]
    [SerializeField] private bool showFrame = true;

    [Tooltip("Largeur de la fenêtre par rapport à celle de l'image de l'écran")]
    [SerializeField, Range(0.3f, 1.2f)] private float widthRatio = 0.85f;

    [Tooltip("Marge ajoutée en haut et en bas de la fenêtre, en mètres (négative = rogne l'image)")]
    [SerializeField] private float verticalMargin = 0f;

    [Tooltip("Course du centre de la fenêtre à gauche et à droite du milieu de l'écran, en fraction de la largeur " +
             "de l'image (0,25 = la fenêtre s'arrête au quart de l'écran)")]
    [SerializeField, Range(0f, 0.5f)] private float maxScreenOffset = 0.25f;

    [Tooltip("Zone morte de la visée (Aim), en fraction de la course : le bruit du suivi du casque en dessous de ce seuil " +
             "ne bouge pas la caméra du jeu ni le viseur. La fenêtre noire, elle, suit la tête sans filtre")]
    [SerializeField, Range(0f, 0.1f)] private float aimDeadZone = 0.02f;

    [Tooltip("Largeur du dégradé entre la fenêtre et le noir, en mètres (0 = bord net)")]
    [SerializeField, Min(0f)] private float edgeSoftness = 0.04f;

    [Tooltip("Couleur du cadre, hors de la fenêtre")]
    [SerializeField] private Color frameColor = Color.black;

    [Header("Fond (dans la fenêtre, autour de l'écran)")]
    [Tooltip("Noir loin de l'écran")]
    [SerializeField] private Color baseColor = new Color(0.035f, 0.037f, 0.045f);

    [Tooltip("Lueur au bord de l'image, comme si l'écran éclairait ce qui l'entoure")]
    [SerializeField] private Color glowColor = new Color(0.17f, 0.18f, 0.21f);

    [Tooltip("Distance au bord de l'image sur laquelle la lueur s'éteint, en mètres")]
    [SerializeField, Min(0.01f)] private float glowFalloff = 1.2f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
    private static readonly int GlowFalloffId = Shader.PropertyToID("_GlowFalloff");
    private static readonly int DarkenId = Shader.PropertyToID("_Darken");
    private static readonly int StencilCompId = Shader.PropertyToID("_StencilComp");
    private static readonly int ScreenCenterId = Shader.PropertyToID("_ScreenCenter");
    private static readonly int ScreenRightId = Shader.PropertyToID("_ScreenRight");
    private static readonly int ScreenUpId = Shader.PropertyToID("_ScreenUp");
    private static readonly int ScreenHalfSizeId = Shader.PropertyToID("_ScreenHalfSize");

    /// <summary>Lunette affichée dans le périscope (null s'il n'y a pas d'écran à cadrer).</summary>
    public static PeriscopeLens Active { get; private set; }

    /// <summary>Position du centre de la fenêtre sur l'écran, en fraction de la largeur de l'image (0 = milieu).</summary>
    public float WindowOffset { get; private set; }

    /// <summary>Largeur de la fenêtre, en fraction de la largeur de l'image de l'écran.</summary>
    public float WidthRatio => widthRatio;

    /// <summary>Course maximale du centre de la fenêtre de part et d'autre du milieu de l'écran (fraction de la largeur).</summary>
    public float MaxScreenOffset => maxScreenOffsetOverride >= 0f ? maxScreenOffsetOverride : maxScreenOffset;

    /// <summary>Position de la fenêtre dans sa course : -1 en butée à gauche, 1 en butée à droite.</summary>
    /// <remarks>Filtrée par une zone morte (aimDeadZone) : le bruit du suivi du casque ne fait pas trembler la visée.</remarks>
    public float Aim => MaxScreenOffset > 0f ? filteredAim : 0f;

    private float filteredAim;

    /// <summary>
    /// Course propre à un jeu, qui remplace celle de la lunette tant qu'il est affiché (valeur négative = course par défaut).
    /// </summary>
    public void SetMaxScreenOffsetOverride(float value) => maxScreenOffsetOverride = value;

    private float maxScreenOffsetOverride = -1f;
    private Camera cam;
    private GameObject lensObject;
    private Mesh mesh;
    private Material material;
    private GameObject backdropObject;
    private Mesh backdropMesh;
    private Material backdropMaterial;
    private ScreenFader fader;

    private Transform screen;
    private Vector2 imageSize;
    private float screenDistance;
    private Transform viewPoint;
    private Vector3 lastForward = Vector3.forward;

    // Le rechargement du domaine est désactivé en Play Mode : on repart d'une lunette vide à chaque lancement
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Active = null;
    }

    private void Awake()
    {
        cam = GetComponent<Camera>();
        CreateLens();
        Hide();
    }

    // Après le Tracked Pose Driver (ajouté avant sur la caméra) : la fenêtre suit la pose rendue du casque
    private void OnEnable()
    {
        Application.onBeforeRender += FollowHead;
        if (lensObject != null && screen != null) lensObject.SetActive(showFrame);
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= FollowHead;
        if (lensObject != null) lensObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Active == this) Active = null;
        Destroy(lensObject);
        Destroy(mesh);
        Destroy(material);
        Destroy(backdropMesh);
        Destroy(backdropMaterial);
    }

    private void OnValidate()
    {
        if (mesh != null && screen != null) BuildFrame();
        if (material != null) ApplyColors();
        if (lensObject != null) lensObject.SetActive(enabled && showFrame && screen != null);
    }

    /// <summary>
    /// Cale la fenêtre sur un écran : image de taille donnée (m), à une distance horizontale donnée (m).
    /// La course de la fenêtre est limitée autour de l'axe du point de vue.
    /// </summary>
    public void Fit(Transform screenTransform, Vector2 screenImageSize, float distance, Transform contentViewPoint)
    {
        screen = screenTransform;
        viewPoint = contentViewPoint;
        Active = this;
        imageSize = screenImageSize;
        screenDistance = Mathf.Max(0.1f, distance);
        if (mesh == null) return;

        BuildFrame();
        ApplyColors();
        lensObject.SetActive(enabled && showFrame);
        FollowHead();
    }

    /// <summary>Retire la lunette (aucun écran à cadrer).</summary>
    public void Hide()
    {
        screen = null;
        WindowOffset = 0f;
        filteredAim = 0f;
        if (Active == this) Active = null;
        if (lensObject != null) lensObject.SetActive(false);
    }

    /// <summary>À appeler quand le masque de rendu de la caméra change : la lunette doit rester sur un layer affiché.</summary>
    public void MatchCameraLayer()
    {
        if (lensObject == null) return;
        lensObject.layer = ScreenFader.FirstRenderedLayer(cam.cullingMask);
        backdropObject.layer = lensObject.layer;
    }

    private void LateUpdate()
    {
        FollowHead();
        FollowFade();
    }

    // Le fondu au noir est dessiné sous la lunette : le fond s'éteint avec lui
    private void FollowFade()
    {
        if (fader == null) fader = GetComponent<ScreenFader>();
        float darken = fader != null ? fader.Alpha : 0f;
        if (material != null) material.SetFloat(DarkenId, darken);
        if (backdropMaterial != null) backdropMaterial.SetFloat(DarkenId, darken);
    }

    // Cap uniquement : la fenêtre tourne autour du joueur, à la hauteur de l'écran
    private void FollowHead()
    {
        if (screen == null || lensObject == null) return;

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        // Regard presque vertical : on garde le dernier cap
        if (forward.sqrMagnitude > 0.0001f) lastForward = ClampYaw(forward.normalized);

        Vector3 center = transform.position + lastForward * screenDistance;
        center.y = screen.position.y;
        lensObject.transform.SetPositionAndRotation(center, Quaternion.LookRotation(lastForward, Vector3.up));
    }

    // Limite la course de la fenêtre de part et d'autre de l'axe du point de vue : son centre ne dépasse pas
    // maxScreenOffset de la largeur de l'image, de chaque côté du milieu de l'écran
    private Vector3 ClampYaw(Vector3 forward)
    {
        if (viewPoint == null) return forward;

        Vector3 axis = Vector3.ProjectOnPlane(viewPoint.forward, Vector3.up);
        if (axis.sqrMagnitude < 0.0001f) return forward;
        axis.Normalize();

        float maxYaw = Mathf.Atan(MaxScreenOffset * imageSize.x / screenDistance) * Mathf.Rad2Deg;
        float yaw = Mathf.Clamp(Vector3.SignedAngle(axis, forward, Vector3.up), -maxYaw, maxYaw);
        WindowOffset = screenDistance * Mathf.Tan(yaw * Mathf.Deg2Rad) / Mathf.Max(0.01f, imageSize.x);
        UpdateFilteredAim();
        return Quaternion.AngleAxis(yaw, Vector3.up) * axis;
    }

    // Suiveur à zone morte : immobile tant que la tête bouge de moins de aimDeadZone, puis suit sans à-coup.
    // Aux butées, la valeur brute est constante (course bornée) : on la rejoint exactement.
    private void UpdateFilteredAim()
    {
        if (MaxScreenOffset <= 0f) { filteredAim = 0f; return; }
        float raw = WindowOffset / MaxScreenOffset;
        filteredAim = Mathf.Abs(raw) >= 0.999f
            ? raw
            : raw - Mathf.Clamp(raw - filteredAim, -aimDeadZone, aimDeadZone);
    }

    // Cadre rectangulaire : fenêtre transparente → dégradé → noir jusqu'au bord
    private void BuildFrame()
    {
        Vector2 window = new Vector2(imageSize.x * widthRatio * 0.5f, Mathf.Max(0.01f, imageSize.y * 0.5f + verticalMargin));
        Vector2 soft = window + Vector2.one * edgeSoftness;
        Vector2 outer = Vector2.one * FrameHalfSize;

        // Seul l'alpha sert : la couleur est calculée par le shader
        Color clear = new Color(1f, 1f, 1f, 0f);
        Vector2[] halfSizes = { window, soft, outer };
        Color[] colors = { clear, Color.white, Color.white };

        // 4 coins par rectangle, dans l'ordre : bas gauche, bas droit, haut droit, haut gauche
        var vertices = new Vector3[halfSizes.Length * 4];
        var vertexColors = new Color[vertices.Length];
        for (int ring = 0; ring < halfSizes.Length; ring++)
        {
            Vector2 h = halfSizes[ring];
            vertices[ring * 4] = new Vector3(-h.x, -h.y, 0f);
            vertices[ring * 4 + 1] = new Vector3(h.x, -h.y, 0f);
            vertices[ring * 4 + 2] = new Vector3(h.x, h.y, 0f);
            vertices[ring * 4 + 3] = new Vector3(-h.x, h.y, 0f);
            for (int corner = 0; corner < 4; corner++) vertexColors[ring * 4 + corner] = colors[ring];
        }

        // Entre deux rectangles voisins : un quadrilatère par côté
        var triangles = new int[(halfSizes.Length - 1) * 4 * 6];
        int t = 0;
        for (int ring = 0; ring < halfSizes.Length - 1; ring++)
        {
            for (int side = 0; side < 4; side++)
            {
                int inner = ring * 4 + side;
                int innerNext = ring * 4 + (side + 1) % 4;
                int outerVertex = inner + 4;
                int outerNext = innerNext + 4;
                triangles[t++] = inner;
                triangles[t++] = outerVertex;
                triangles[t++] = innerNext;
                triangles[t++] = innerNext;
                triangles[t++] = outerVertex;
                triangles[t++] = outerNext;
            }
        }

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.colors = vertexColors;
        mesh.triangles = triangles;
        // Toujours dans le champ de la caméra : jamais éliminé par le frustum culling
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (FrameHalfSize * 4f));
    }

    // Couleurs du cadre (uni) et du fond, et position de l'image de l'écran, dont la lueur du fond part
    private void ApplyColors()
    {
        foreach (Material target in new[] { material, backdropMaterial })
        {
            if (target == null) continue;
            bool isFrame = target == material;
            target.SetColor(BaseColorId, isFrame ? frameColor : baseColor);
            target.SetColor(GlowColorId, isFrame ? frameColor : glowColor);
            target.SetFloat(GlowFalloffId, glowFalloff);
            if (screen == null) continue;
            target.SetVector(ScreenCenterId, screen.position);
            target.SetVector(ScreenRightId, screen.right);
            target.SetVector(ScreenUpId, screen.up);
            target.SetVector(ScreenHalfSizeId, imageSize * 0.5f);
        }
    }

    // Grand quad opaque qui suit le cadre, dessiné partout sauf sur l'écran LCD (test du stencil) ; le cadre le recouvre
    // hors de la fenêtre
    private void CreateBackdrop()
    {
        backdropObject = new GameObject("PeriscopeLensBackdrop", typeof(MeshFilter), typeof(MeshRenderer));
        backdropObject.transform.SetParent(lensObject.transform, false);

        backdropMesh = new Mesh
        {
            name = "Fond de la lunette",
            vertices = new[]
            {
                new Vector3(-FrameHalfSize, -FrameHalfSize, 0f), new Vector3(FrameHalfSize, -FrameHalfSize, 0f),
                new Vector3(FrameHalfSize, FrameHalfSize, 0f), new Vector3(-FrameHalfSize, FrameHalfSize, 0f)
            },
            colors = new[] { Color.white, Color.white, Color.white, Color.white },
            triangles = new[] { 0, 2, 1, 0, 3, 2 },
            bounds = new Bounds(Vector3.zero, Vector3.one * (FrameHalfSize * 4f))
        };
        backdropObject.GetComponent<MeshFilter>().sharedMesh = backdropMesh;

        backdropMaterial = new Material(lensShader) { name = "Fond de la lunette" };
        backdropMaterial.SetFloat(StencilCompId, (float)CompareFunction.NotEqual);
        // Avant le cadre, dont le dégradé du bord de la fenêtre se fond par-dessus
        backdropMaterial.renderQueue = material.renderQueue - 1;
        ConfigureRenderer(backdropObject.GetComponent<MeshRenderer>(), backdropMaterial);
    }

    private static void ConfigureRenderer(MeshRenderer target, Material sharedMaterial)
    {
        target.sharedMaterial = sharedMaterial;
        target.shadowCastingMode = ShadowCastingMode.Off;
        target.receiveShadows = false;
        target.lightProbeUsage = LightProbeUsage.Off;
        target.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private void CreateLens()
    {
        if (lensShader == null) lensShader = Shader.Find("Arcade/Periscope Lens");
        if (lensShader == null)
        {
            Debug.LogError("Périscope : le shader de la lunette n'est pas assigné.", this);
            return;
        }

        // Rangé sous le XR Origin (scène hôte) ; sa pose est recalculée à chaque image, pas héritée de la tête
        lensObject = new GameObject("PeriscopeLens", typeof(MeshFilter), typeof(MeshRenderer));
        lensObject.transform.SetParent(transform.root, false);

        mesh = new Mesh { name = "Lunette du périscope" };
        mesh.MarkDynamic();
        lensObject.GetComponent<MeshFilter>().sharedMesh = mesh;

        material = new Material(lensShader) { name = "Lunette du périscope" };
        ConfigureRenderer(lensObject.GetComponent<MeshRenderer>(), material);

        CreateBackdrop();
        ApplyColors();
        MatchCameraLayer();
    }
}
