using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

/// <summary>
/// Écran LCD de la vue du périscope, propre à la scène hôte : le menu et tous les jeux s'affichent sur ce même écran,
/// à la même distance du joueur, avec son contour, la grille de sa dalle et, selon le jeu, un filtre coloré
/// (voir GameEntry.screenFilter). L'écran a la même taille pour tous, sauf pour un jeu qui demande un écran plus grand
/// (GameEntry.screenScale) : il reprend la taille commune quand ce jeu est déchargé.
/// Un jeu qui rend son image dans une RenderTexture (caméra du jeu avec une Target Texture) y est affiché tel quel ;
/// une scène sans cette caméra (le menu, construit en 3D devant le joueur) est filmée depuis son point de vue.
/// L'écran est placé devant le point de vue du contenu (XRViewAligner), et la caméra du joueur ne voit plus que lui.
/// Les écrans propres aux scènes (ex. celui de Sea Wolf Classic, gardé pour y jouer seul) restent cachés au casque.
/// </summary>
public class PeriscopeScreen : MonoBehaviour
{
    [Tooltip("Shader Arcade/LCD Screen")]
    [SerializeField] private Shader lcdShader;

    [Header("Forme")]
    [Tooltip("Taille commune de l'image de l'écran, en mètres (sans le contour)")]
    [FormerlySerializedAs("menuScreenSize")]
    [SerializeField] private Vector2 screenSize = new Vector2(6.4f, 4f);

    [Tooltip("Distance de l'écran devant le point de vue du contenu, en mètres")]
    [FormerlySerializedAs("menuScreenDistance")]
    [SerializeField, Min(0.5f)] private float screenDistance = 5f;

    [Tooltip("Rayon de la courbure horizontale de l'écran, en mètres. 0 = écran plat.")]
    [SerializeField, Min(0f)] private float curveRadius = 0f;

    [Tooltip("Largeur du contour autour de l'image, en mètres")]
    [SerializeField, Min(0f)] private float bezelWidth = 0.22f;

    [SerializeField, Min(0f)] private float cornerRadius = 0.15f;
    [SerializeField] private Color bezelColor = new Color(0.045f, 0.045f, 0.05f);

    [Tooltip("Découpage de la courbure (plus = plus lisse)")]
    [SerializeField, Range(4, 128)] private int curveSegments = 48;

    [Header("Dalle LCD")]
    [Tooltip("Pixels de la dalle (colonnes, lignes) dont la grille est visible de près")]
    [SerializeField] private Vector2 pixelGrid = new Vector2(480f, 300f);

    [SerializeField, Range(0f, 1f)] private float gridStrength = 0.35f;
    [SerializeField, Range(0.5f, 2f)] private float brightness = 1.1f;

    [Tooltip("Lueur du rétroéclairage dans les noirs, typique d'un LCD")]
    [SerializeField] private Color backlight = new Color(0.015f, 0.02f, 0.03f);

    [Header("Scène filmée (menu)")]
    [Tooltip("Résolution de l'image d'une scène filmée sur l'écran")]
    [FormerlySerializedAs("menuResolution")]
    [SerializeField] private Vector2Int filmResolution = new Vector2Int(1920, 1200);

    [Tooltip("Recul de la caméra qui filme : 1 = la scène garde sa taille apparente, 1,4 = champ 1,4 fois plus large " +
             "(le menu paraît plus petit et tient en entier dans la fenêtre de la lunette)")]
    [SerializeField, Range(1f, 3f)] private float filmZoomOut = 1.4f;

    [Tooltip("Layer de l'écran : la caméra du joueur ne voit que lui, les caméras du contenu l'ignorent")]
    [SerializeField] private string screenLayerName = "PeriscopeScreen";

    /// <summary>L'écran, s'il affiche un contenu (null sinon) : la lunette se cale dessus.</summary>
    public Transform MainScreen => screenObject != null && screenObject.activeSelf ? screenObject.transform : null;

    /// <summary>Taille de l'image de l'écran, en mètres (sans le contour).</summary>
    public Vector2 MainImageSize => screenSize;

    /// <summary>Distance horizontale entre le point de vue du contenu et l'écran, en mètres.</summary>
    public float MainScreenDistance => screenDistance;

    /// <summary>Point de vue du contenu, sur lequel la tête du joueur est alignée (null s'il n'y en a pas).</summary>
    public Transform MainViewPoint { get; private set; }

    /// <summary>Caméra du jeu dont l'image est affichée sur l'écran (null : scène filmée ou écran éteint).</summary>
    public Camera GameCamera { get; private set; }

    private int screenLayer = -1;
    private Vector2 commonSize;
    private GameObject screenObject;
    private Mesh mesh;
    private Material material;
    private RenderTexture filmImage;

    private void Awake()
    {
        screenLayer = LayerMask.NameToLayer(screenLayerName);
        if (screenLayer < 0)
        {
            Debug.LogError($"Périscope : le layer « {screenLayerName} » n'existe pas (Project Settings > Tags and Layers).", this);
            return;
        }
        if (lcdShader == null)
        {
            Debug.LogError("Périscope : le shader de l'écran LCD n'est pas assigné.", this);
            return;
        }

        commonSize = screenSize;
        CreateScreen();
    }

    private void OnDestroy()
    {
        Destroy(screenObject);
        Destroy(mesh);
        Destroy(material);
        if (filmImage != null)
        {
            filmImage.Release();
            Destroy(filmImage);
        }
    }

    /// <summary>
    /// Affiche une scène de contenu sur l'écran : l'image de la caméra de son jeu, ou la scène filmée depuis son point
    /// de vue, sur un écran de la taille commune multipliée par sizeScale. Renvoie le masque de rendu à donner à la
    /// caméra du joueur.
    /// </summary>
    public int Dress(Scene scene, Color filter, int contentMask, Vector2 sizeScale)
    {
        if (screenObject == null) return contentMask;

        XRViewAligner viewAligner = null;
        Camera gameCamera = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (viewAligner == null) viewAligner = root.GetComponentInChildren<XRViewAligner>(true);

            // Caméra du jeu : celle qui rend dans une RenderTexture (pas celle du casque, désactivée par PeriscopeView)
            foreach (Camera candidate in root.GetComponentsInChildren<Camera>(true))
            {
                if (gameCamera != null) break;
                if (candidate.targetTexture != null && candidate.GetComponentInParent<XROrigin>(true) == null) gameCamera = candidate;
            }
        }

        // Sans point de vue, rien à afficher (ex. les scènes additives de Sea Wolf Escape)
        if (viewAligner == null) return contentMask;

        Resize(Vector2.Scale(commonSize, sizeScale));

        Transform viewPoint = viewAligner.ViewPoint;
        GameCamera = gameCamera;
        Texture image;
        if (gameCamera != null)
        {
            image = gameCamera.targetTexture;
            gameCamera.cullingMask &= ~(1 << screenLayer);
        }
        else
        {
            image = Film(scene, viewPoint, contentMask);
        }

        Show(image, filter, viewPoint);
        return 1 << screenLayer;
    }

    /// <summary>Force l'intensité de la grille de la dalle (valeur négative = celle de l'inspecteur). Utilisé par un jeu à la fois.</summary>
    public void SetGridStrength(float strength)
    {
        if (material != null) material.SetFloat("_GridStrength", strength >= 0f ? strength : gridStrength);
    }

    /// <summary>Éteint l'écran (contenu déchargé).</summary>
    public void Clear()
    {
        Resize(commonSize);
        if (screenObject != null) screenObject.SetActive(false);
        if (material != null) material.mainTexture = null;
        MainViewPoint = null;
        GameCamera = null;
    }

    // Nouvelle taille d'image : maillage et contour refaits
    private void Resize(Vector2 size)
    {
        if (screenObject == null || size == screenSize || size.x <= 0f || size.y <= 0f) return;
        screenSize = size;
        Mesh previous = mesh;
        mesh = BuildCurvedMesh(screenSize);
        screenObject.GetComponent<MeshFilter>().sharedMesh = mesh;
        Destroy(previous);
        material.SetVector("_LcdSize", screenSize);
    }

    // Place l'écran devant le point de vue, à l'horizontale, et y affiche l'image
    private void Show(Texture image, Color filter, Transform viewPoint)
    {
        material.mainTexture = image;
        material.SetColor("_Tint", filter);

        Quaternion rotation = FlatRotation(viewPoint);
        screenObject.transform.SetPositionAndRotation(viewPoint.position + rotation * Vector3.forward * screenDistance, rotation);
        screenObject.SetActive(true);
        MainViewPoint = viewPoint;
    }

    private static Quaternion FlatRotation(Transform viewPoint)
    {
        Vector3 forward = Vector3.ProjectOnPlane(viewPoint.forward, Vector3.up);
        return Quaternion.LookRotation(forward.sqrMagnitude > 0.0001f ? forward : Vector3.forward);
    }

    // Filme la scène depuis son point de vue, avec un champ filmZoomOut fois plus large que l'écran vu du joueur.
    // Créée dans la scène filmée, elle disparaît avec elle ; l'image est réutilisée d'un contenu à l'autre.
    private Texture Film(Scene scene, Transform viewPoint, int contentMask)
    {
        if (filmImage == null)
        {
            filmImage = new RenderTexture(filmResolution.x, filmResolution.y, 24) { name = "Écran du périscope" };
            filmImage.Create();
        }

        var cameraObject = new GameObject("Caméra de l'écran du périscope");
        SceneManager.MoveGameObjectToScene(cameraObject, scene);
        cameraObject.transform.SetPositionAndRotation(viewPoint.position, FlatRotation(viewPoint));

        Camera filmCamera = cameraObject.AddComponent<Camera>();
        filmCamera.stereoTargetEye = StereoTargetEyeMask.None;
        filmCamera.targetTexture = filmImage;
        filmCamera.clearFlags = CameraClearFlags.SolidColor;
        filmCamera.backgroundColor = Color.black;
        filmCamera.nearClipPlane = 0.02f;
        filmCamera.fieldOfView = 2f * Mathf.Atan(filmZoomOut * screenSize.y * 0.5f / screenDistance) * Mathf.Rad2Deg;
        filmCamera.aspect = screenSize.x / screenSize.y;
        filmCamera.cullingMask = contentMask & ~(1 << screenLayer);
        filmCamera.depth = -10f;
        return filmImage;
    }

    // L'écran, rangé dans la scène hôte et éteint tant qu'aucun contenu n'est affiché
    private void CreateScreen()
    {
        screenObject = new GameObject("Écran LCD du périscope", typeof(MeshFilter), typeof(MeshRenderer));
        screenObject.transform.SetParent(transform, false);
        screenObject.layer = screenLayer;

        mesh = BuildCurvedMesh(screenSize);
        screenObject.GetComponent<MeshFilter>().sharedMesh = mesh;

        material = new Material(lcdShader) { name = "Écran LCD du périscope" };
        material.SetFloat("_Brightness", brightness);
        material.SetColor("_Backlight", backlight);
        material.SetVector("_PixelGrid", pixelGrid);
        material.SetFloat("_GridStrength", gridStrength);
        material.SetColor("_BezelColor", bezelColor);
        material.SetVector("_LcdSize", screenSize);
        material.SetFloat("_BezelWidth", bezelWidth);
        material.SetFloat("_CornerRadius", cornerRadius);

        var screenRenderer = screenObject.GetComponent<MeshRenderer>();
        screenRenderer.sharedMaterial = material;
        screenRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        screenRenderer.receiveShadows = false;

        screenObject.SetActive(false);
    }

    // Bande cylindrique (courbée à l'horizontale, comme un moniteur incurvé) dont les bords se rapprochent du joueur.
    // Elle déborde de l'image de la largeur du contour ; les UV restent de 0 à 1 sur l'image.
    private Mesh BuildCurvedMesh(Vector2 size)
    {
        float halfWidth = size.x * 0.5f + bezelWidth;
        float halfHeight = size.y * 0.5f + bezelWidth;
        int columns = curveRadius > 0f ? curveSegments : 1;

        var vertices = new Vector3[(columns + 1) * 2];
        var uvs = new Vector2[vertices.Length];
        var triangles = new int[columns * 6];

        for (int i = 0; i <= columns; i++)
        {
            // Abscisse le long de l'arc, en mètres : l'image garde sa largeur une fois courbée
            float arc = Mathf.Lerp(-halfWidth, halfWidth, (float)i / columns);
            float x = arc;
            float z = 0f;
            if (curveRadius > 0f)
            {
                float angle = arc / curveRadius;
                x = curveRadius * Mathf.Sin(angle);
                // L'écran est vu depuis -Z : les bords avancent vers le joueur
                z = -curveRadius * (1f - Mathf.Cos(angle));
            }

            float u = (arc + size.x * 0.5f) / size.x;
            for (int row = 0; row < 2; row++)
            {
                float y = row == 0 ? -halfHeight : halfHeight;
                int index = i * 2 + row;
                vertices[index] = new Vector3(x, y, z);
                uvs[index] = new Vector2(u, (y + size.y * 0.5f) / size.y);
            }
        }

        for (int i = 0; i < columns; i++)
        {
            int vertex = i * 2;
            int triangle = i * 6;
            triangles[triangle] = vertex;
            triangles[triangle + 1] = vertex + 1;
            triangles[triangle + 2] = vertex + 2;
            triangles[triangle + 3] = vertex + 2;
            triangles[triangle + 4] = vertex + 1;
            triangles[triangle + 5] = vertex + 3;
        }

        var result = new Mesh { name = "Écran LCD incurvé", vertices = vertices, uv = uvs, triangles = triangles };
        result.RecalculateNormals();
        result.RecalculateBounds();
        return result;
    }
}
