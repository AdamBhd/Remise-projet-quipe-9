using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Orientation du périscope de Sea Wolf Remastered (sur le pivot de la caméra du jeu).
/// Dans le périscope de la borne, la visée suit la tête comme dans les autres jeux : la caméra tourne avec la fenêtre
/// de la lunette (PeriscopeLens.Aim) et le viseur reste au centre de la fenêtre. Le reste du HUD (score, vies, balles) reste fixe.
/// Scène lancée seule : souris, HUD sur toute la largeur.
/// </summary>
public class PeriscopeController : MonoBehaviour
{
    [Header("Sensibilité")]
    public float sensitivity = 0.12f;
    public float vrSensitivity = 0.65f;

    [Header("Yaw")]
    public float minYaw = -30f;
    public float maxYaw = 30f;
    [Header("Pitch")]
    public float minPitch = -10f;
    public float maxPitch = 10f;

    [Header("Inclinaison initiale")]
    public float startingPitch = 3.5f;

    [Header("Périscope de la borne")]
    [Tooltip("Caméra du jeu, dont l'image est affichée sur l'écran du périscope (enfant de ce pivot si vide)")]
    [SerializeField] private Camera viewCamera;

    [Tooltip("Viseur du HUD : sa bande suit à l'écran la trajectoire de la torpille (de son point de départ vers l'avant)")]
    [SerializeField] private RectTransform crosshair;

    [Tooltip("Lanceur dont part la torpille (cherché dans la scène si vide)")]
    [SerializeField] private FireController fireController;

    [Tooltip("Distance, devant le point de tir, du bas de la bande du viseur (m) : sous le bord de l'image, derrière la barre du bas")]
    [SerializeField, Min(0.1f)] private float crosshairNearDistance = 1.5f;

    [Tooltip("Distance, devant le point de tir, du haut de la bande du viseur (m) : au-delà de la voie de navires la plus lointaine")]
    [SerializeField, Min(1f)] private float crosshairFarDistance = 85f;

    [Header("Suivi de la tête dans le périscope")]
    [Tooltip("Coché : l'image du jeu reste fixe, seuls la fenêtre et le viseur suivent la tête. Décoché : la caméra suit la tête.")]
    [SerializeField] private bool fixedViewInPeriscope = false;

    [Tooltip("Rotation maximale de la caméra de chaque côté (degrés). Plus petit = image qui bouge moins vite.")]
    [SerializeField, Range(0f, 90f)] private float periscopeMaxYaw = 50f;

    [Tooltip("Temps de lissage de la rotation de la caméra (s) : filtre le bruit du suivi et les balayages rapides de la tête")]
    [SerializeField, Range(0f, 0.5f)] private float yawSmoothTime = 0.1f;

    [Tooltip("Vitesse maximale de rotation de la caméra (degrés/s) : évite que l'image se dédouble lors de mouvements rapides")]
    [SerializeField, Min(10f)] private float yawMaxSpeed = 160f;

    [Tooltip("Coché : le viseur suit le centre de la fenêtre noire (il bouge sur l'image en plus de la caméra). " +
             "Décoché : il reste au centre de l'image du jeu, donc toujours au centre de la caméra (pas de tremblement).")]
    [SerializeField] private bool crosshairFollowsWindow = false;

    [Tooltip("Coché : le viseur est collé au bas de l'écran (aucun calcul de projection, donc aucun tremblement " +
             "quand la tête bouge). Décoché : l'ancien viseur projeté sur l'image.")]
    [SerializeField] private bool crosshairFixedAtCenter = true;

    [Tooltip("Longueur du viseur fixe, en fraction de la hauteur du canvas")]
    [SerializeField, Range(0.1f, 1f)] private float fixedCrosshairLength = 0.45f;

    [Tooltip("Efface la grille de sous-pixels de l'écran LCD pendant ce jeu (elle crée un moiré coloré sur l'image 3D en mouvement)")]
    [SerializeField] private bool disableLcdGrid = true;

    float yawVelocity;
    PeriscopeScreen lcdScreen;

    float pitch = 0f;
    float yaw = 0f;
    float crosshairWidth;
    Canvas crosshairCanvas;

    /// <summary>Point de vue du joueur dans le jeu (cible des torpilles et des mines ennemies).</summary>
    public static Transform PlayerView { get; private set; }

    /// <summary>Cap visé, en degrés : celui du viseur (au centre de la fenêtre de la lunette dans le périscope).</summary>
    public float AimYaw { get; private set; }

    void Awake()
    {
        if (viewCamera == null) viewCamera = GetComponentInChildren<Camera>(true);
        PlayerView = viewCamera != null ? viewCamera.transform : transform;
        AimYaw = transform.eulerAngles.y;
        if (fireController == null) fireController = FindFirstObjectByType<FireController>(FindObjectsInactive.Include);
        if (crosshair != null)
        {
            // Largeur de la bande telle que dessinée dans la scène (unités du canvas)
            crosshairWidth = crosshair.sizeDelta.x * crosshair.localScale.x;
            crosshairCanvas = crosshair.GetComponentInParent<Canvas>();

            // Canvas imbriqué propre au viseur : il bouge à chaque image, sans refaire le maillage du reste du HUD
            if (crosshair.GetComponent<Canvas>() == null) crosshair.gameObject.AddComponent<Canvas>();

            if (crosshairFixedAtCenter && crosshairCanvas != null) PinCrosshairToCenter();
        }
    }

    // Le viseur est replacé juste avant le rendu, après la lunette (abonnée avant, à l'ouverture du périscope) :
    // il reste au centre de la fenêtre noire, sans retard d'une image sur la tête
    void OnEnable()
    {
        Application.onBeforeRender += SyncWithLens;
        if (disableLcdGrid)
        {
            lcdScreen = FindAnyObjectByType<PeriscopeScreen>();
            if (lcdScreen != null) lcdScreen.SetGridStrength(0f);
        }
    }

    void OnDisable()
    {
        Application.onBeforeRender -= SyncWithLens;
        if (lcdScreen != null) lcdScreen.SetGridStrength(-1f);
        lcdScreen = null;
    }

    void SyncWithLens()
    {
        if (PeriscopeLens.Active != null) FollowLens(PeriscopeLens.Active);
    }

    void OnDestroy()
    {
        if (PlayerView != null && PlayerView.IsChildOf(transform)) PlayerView = null;
    }

    void Start()
    {
        if (PeriscopeView.Instance == null) Cursor.lockState = CursorLockMode.Locked;
    }

    void Update()
    {
        // Dans le périscope, la caméra est mise à jour juste avant le rendu (SyncWithLens)
        if (PeriscopeLens.Active != null) return;

        if (Mouse.current == null || ArcadePause.IsPaused) return;

        Vector2 delta = Mouse.current.delta.ReadValue();

        yaw += delta.x * sensitivity;
        yaw = Mathf.Clamp(yaw, minYaw, maxYaw);

        pitch -= delta.y * sensitivity;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        AimYaw = yaw;
        UpdateCrosshair();
    }

    // Même course que la fenêtre de la lunette : butée gauche = minYaw, butée droite = maxYaw
    private void FollowLens(PeriscopeLens lens)
    {
        // Image fixe : la caméra ne tourne pas, c'est le viseur qui glisse sur l'écran avec la fenêtre
        float target = fixedViewInPeriscope ? 0f : Mathf.Clamp(lens.Aim, -1f, 1f) * periscopeMaxYaw;
        yaw = yawSmoothTime > 0f
            ? Mathf.SmoothDamp(yaw, target, ref yawVelocity, yawSmoothTime, yawMaxSpeed, Time.unscaledDeltaTime)
            : target;
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        AimYaw = yaw;

        if (viewCamera == null) return;

        // Le viseur est au centre de la caméra (ou de la fenêtre, selon l'option) : il vise le long du rayon de la caméra qui passe par ce point
        float offset = crosshairFollowsWindow ? lens.WindowOffset : 0f;
        Vector3 direction = viewCamera.ViewportPointToRay(new Vector3(0.5f + offset, 0.5f, 0f)).direction;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.0001f) AimYaw = Quaternion.LookRotation(direction).eulerAngles.y;

        UpdateCrosshair();
    }

    // La bande du viseur est la trajectoire de la torpille (droite horizontale au niveau de l'eau, au cap visé, depuis
    // le point de tir) projetée sur l'image : une droite aussi à l'écran, entre les projections de ses deux extrémités.
    // Posée à plat sur le canvas, elle n'est pas faussée par la perspective ni par le décalage latéral du viseur.
    // Viseur fixe : posé une fois en bas du canvas (qui suit la caméra de rendu), vertical, sans projection ni mise à
    // jour. Le cap visé est déjà celui du centre de la caméra (AimYaw), donc la torpille part bien là où il pointe.
    private void PinCrosshairToCenter()
    {
        float canvasHeight = ((RectTransform)crosshairCanvas.transform).rect.height;
        if (canvasHeight < 1f) canvasHeight = 1080f;
        // Bas de l'écran, centré horizontalement : la bande part du bord inférieur et monte vers le large
        crosshair.anchorMin = crosshair.anchorMax = new Vector2(0.5f, 0f);
        crosshair.pivot = new Vector2(0.5f, 0f);
        crosshair.localScale = Vector3.one;
        crosshair.localRotation = Quaternion.identity;
        crosshair.anchoredPosition3D = Vector3.zero;
        crosshair.sizeDelta = new Vector2(crosshairWidth, canvasHeight * fixedCrosshairLength);
    }

    // La bande monte du bas de l'écran jusqu'à la ligne d'eau (là où le point de l'eau visé, loin devant, se projette).
    // Seule la longueur suit l'inclinaison de la tête, très lissée ; la position et le cap ne bougent jamais.
    private void UpdateFixedCrosshairLength()
    {
        if (crosshair == null || crosshairCanvas == null || viewCamera == null) return;

        Transform cam = viewCamera.transform;
        Vector3 flatForward = cam.forward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.0001f) return;
        flatForward.Normalize();

        Vector3 waterPoint = cam.position + flatForward * crosshairFarDistance;
        waterPoint.y = 0f;
        Vector3 vp = viewCamera.WorldToViewportPoint(waterPoint);
        if (vp.z <= 0f) return;

        float canvasHeight = ((RectTransform)crosshairCanvas.transform).rect.height;
        if (canvasHeight < 1f) canvasHeight = 1080f;
        float target = Mathf.Clamp(vp.y, 0.2f, 0.9f) * canvasHeight;

        fixedLength = fixedLength <= 0f
            ? target
            : Mathf.SmoothDamp(fixedLength, target, ref fixedLengthVelocity, 0.4f, Mathf.Infinity, Time.unscaledDeltaTime);

        Vector2 size = new Vector2(crosshairWidth, fixedLength);
        if ((crosshair.sizeDelta - size).sqrMagnitude > 0.25f) crosshair.sizeDelta = size;
    }

    private float fixedLength;
    private float fixedLengthVelocity;

    // Sans souris ni lunette (casque seul), rien d'autre ne met la longueur à jour
    void LateUpdate()
    {
        if (crosshairFixedAtCenter) UpdateFixedCrosshairLength();
    }

    private void UpdateCrosshair()
    {
        if (crosshairFixedAtCenter)
        {
            UpdateFixedCrosshairLength();
            return;
        }
        if (crosshair == null || crosshairCanvas == null || viewCamera == null || fireController == null) return;

        Vector3 origin = fireController.MuzzlePosition;
        Vector3 direction = Quaternion.Euler(0f, AimYaw, 0f) * Vector3.forward;
        Vector3 near = viewCamera.WorldToViewportPoint(origin + direction * crosshairNearDistance);
        Vector3 far = viewCamera.WorldToViewportPoint(origin + direction * crosshairFarDistance);
        if (near.z <= 0f || far.z <= 0f) return;

        Rect canvasRect = ((RectTransform)crosshairCanvas.transform).rect;
        float dx = (far.x - near.x) * canvasRect.width;
        float dy = (far.y - near.y) * canvasRect.height;
        float length = Mathf.Sqrt(dx * dx + dy * dy);
        if (length < 1f) return;

        Vector3 middle = viewCamera.ViewportToWorldPoint(
            new Vector3((near.x + far.x) * 0.5f, (near.y + far.y) * 0.5f, crosshairCanvas.planeDistance));
        float angle = Mathf.Atan2(-dx, dy) * Mathf.Rad2Deg;

        // Le bas de l'image de la bande est côté torpille, le haut vers le large
        // (les propriétés de mise en page ne sont réécrites que si elles changent : chaque écriture salit le canvas)
        if (crosshair.pivot != new Vector2(0.5f, 0.5f)) crosshair.pivot = new Vector2(0.5f, 0.5f);
        if (crosshair.localScale != Vector3.one) crosshair.localScale = Vector3.one;
        Vector2 size = new Vector2(crosshairWidth, length);
        if ((crosshair.sizeDelta - size).sqrMagnitude > 0.01f) crosshair.sizeDelta = size;
        crosshair.SetPositionAndRotation(middle, crosshairCanvas.transform.rotation * Quaternion.Euler(0f, 0f, angle));
    }
}
