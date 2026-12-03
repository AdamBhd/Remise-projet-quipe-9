using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Compteurs de Sea Wolf Escape (interface de la partie, piloté par EscapeHud) :
/// - en partie, dans le coin supérieur gauche : distance parcourue, coquillages ramassés et obstacles détruits
///   (icône + nombre) ;
/// - en fin de partie, le décompte du score : les trois compteurs glissent au centre en grossissant, rejoints par le
///   score, à 0 ; tous les compteurs se vident pendant que le score monte de
///   leur valeur en points (EscapeScore) ; puis l'ensemble glisse vers la gauche en s'effaçant, remplacé par l'écran
///   de fin (résumé et saisie des initiales). Le décompte s'interrompt d'une touche (valeurs finales directement).
/// La hiérarchie est enregistrée dans la scène (créée une fois par Build, depuis l'éditeur).
/// </summary>
public class EscapeScoreCounters : MonoBehaviour
{
    public enum Stage { Hidden, InGame, Gather, Count, Done, Exit, Finished }

    [SerializeField] private CanvasGroup group;
    [SerializeField] private Image dim;
    [SerializeField] private RectTransform distanceRow;
    [SerializeField] private TMP_Text distanceText;
    [SerializeField] private RectTransform shellRow;
    [SerializeField] private TMP_Text shellText;
    [SerializeField] private RectTransform obstacleRow;
    [SerializeField] private TMP_Text obstacleText;
    [SerializeField] private CanvasGroup obstacleGroup;
    [SerializeField] private RectTransform scoreRow;
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private CanvasGroup scoreGroup;

    [Header("Écran de fin (destination des compteurs à la fin du décompte)")]
    [SerializeField] private RectTransform finalScore;
    [SerializeField] private RectTransform finalDistance;
    [SerializeField] private RectTransform finalDetails;

    [Header("Disposition")]
    [Tooltip("Marge depuis le coin supérieur gauche, en unités du canvas")]
    [SerializeField] private Vector2 cornerMargin = new Vector2(46f, 52f);
    [SerializeField] private float cornerRowSpacing = 74f;
    [Tooltip("Bord gauche des compteurs au centre de l'écran, et hauteurs des lignes (distance, coquillages, obstacles, score)")]
    [SerializeField] private float centerLeft = -300f;
    [SerializeField] private Vector4 centerRows = new Vector4(215f, 105f, -5f, -150f);
    [SerializeField] private float centerScale = 1.45f;
    [SerializeField] private float scoreScale = 1.9f;
    [SerializeField, Range(0f, 1f)] private float dimAlpha = 0.6f;

    [Header("Durées")]
    [SerializeField] private float gatherDuration = 0.7f;
    [Tooltip("Durée du décompte : de min à max selon le score")]
    [SerializeField] private Vector2 countDuration = new Vector2(1.6f, 3.2f);
    [SerializeField] private float exitDuration = 0.8f;

    [Header("Textes (police arcade : chasse fixe, elle n'a pas d'espace)")]
    [SerializeField] private string distanceFormat = "<mspace=0.6em>{0} M</mspace>";
    [SerializeField] private string countFormat = "<mspace=0.6em>{0}</mspace>";
    [SerializeField] private string scoreFormat = "<mspace=0.6em>SCORE  {0}</mspace>";

    public Stage Current { get; private set; } = Stage.Hidden;

    private float stageSince;
    private float shownAlpha;
    private int distance, shells, obstacles, total;
    private float pointsPerMeterShown;
    private int pointsPerShell, pointsPerObstacle;
    private float duration;
    private int lastScore = -1;
    private float scorePunch;
    private Vector2 cornerDistance, cornerShell, cornerObstacle;

    private void Awake()
    {
        group.alpha = 0f;
        SetDim(0f);
    }

    // ---------- En partie ----------

    /// <summary>Compteurs du coin, mis à jour pendant la partie (visible : fondu d'apparition).</summary>
    public void UpdateInGame(bool visible, float meters, int shellCount, int obstacleCount)
    {
        if (Current != Stage.Hidden && Current != Stage.InGame) return;
        Current = visible ? Stage.InGame : Stage.Hidden;
        shownAlpha = Mathf.MoveTowards(shownAlpha, visible ? 1f : 0f, Time.deltaTime / 0.4f);
        group.alpha = shownAlpha;
        PlaceCorner();
        SetRow(distanceRow, cornerDistance, 1f);
        SetRow(shellRow, cornerShell, 1f);
        SetRow(obstacleRow, cornerObstacle, 1f);
        obstacleGroup.alpha = 1f;
        scoreGroup.alpha = 0f;
        distanceText.text = string.Format(distanceFormat, Mathf.FloorToInt(meters));
        shellText.text = string.Format(countFormat, shellCount);
        obstacleText.text = string.Format(countFormat, obstacleCount);
    }

    // ---------- Décompte de fin de partie ----------

    /// <summary>Lance le décompte : les compteurs se rassemblent au centre, puis se vident dans le score.</summary>
    public void BeginTally(EscapeScore score)
    {
        PlaceCorner();
        distance = score != null ? Mathf.FloorToInt(score.Distance) : 0;
        shells = score != null ? score.Shells : 0;
        obstacles = score != null ? score.ObstaclesDestroyed : 0;
        total = score != null ? score.Total : 0;
        pointsPerShell = score != null ? score.PointsPerShell : 0;
        pointsPerObstacle = score != null ? score.PointsPerObstacle : 0;
        // Points de la distance répartis sur les mètres affichés (le total reste exact)
        int distancePoints = Mathf.Max(0, total - shells * pointsPerShell - obstacles * pointsPerObstacle);
        pointsPerMeterShown = distance > 0 ? (float)distancePoints / distance : 0f;
        duration = Mathf.Lerp(countDuration.x, countDuration.y, Mathf.Clamp01(total / 4000f));
        lastScore = -1;
        group.alpha = 1f;
        ShowValues(1f);
        SetStage(Stage.Gather);
    }

    /// <summary>Interrompt le décompte : valeurs finales directement.</summary>
    public void Skip()
    {
        if (Current != Stage.Gather && Current != Stage.Count) return;
        LayoutCenter(1f);
        ShowValues(0f);
        SetStage(Stage.Done);
    }

    /// <summary>
    /// Les compteurs, revenus à leurs valeurs, rejoignent leur place dans l'écran de fin (score, distance, détail)
    /// puis s'effacent pendant qu'il apparaît.
    /// </summary>
    public void BeginExit()
    {
        if (Current == Stage.Exit || Current == Stage.Finished) return;
        distanceText.text = string.Format(distanceFormat, distance);
        shellText.text = string.Format(countFormat, shells);
        obstacleText.text = string.Format(countFormat, obstacles);
        scoreText.text = string.Format(scoreFormat, total);
        exitFrom = new[] { distanceRow.anchoredPosition, shellRow.anchoredPosition, obstacleRow.anchoredPosition, scoreRow.anchoredPosition };
        exitScaleFrom = new[] { distanceRow.localScale.x, shellRow.localScale.x, obstacleRow.localScale.x, scoreRow.localScale.x };
        SetStage(Stage.Exit);
    }

    /// <summary>Avancement du départ vers l'écran de fin (0 à 1).</summary>
    public float ExitProgress => Current == Stage.Finished ? 1f : Current == Stage.Exit ? Mathf.Clamp01(StageTime / exitDuration) : 0f;

    private Vector2[] exitFrom;
    private float[] exitScaleFrom;

    /// <summary>Temps écoulé depuis le début de l'étape en cours.</summary>
    public float StageTime => Time.time - stageSince;

    private void SetStage(Stage stage)
    {
        Current = stage;
        stageSince = Time.time;
    }

    private void Update()
    {
        float t = StageTime;
        switch (Current)
        {
            case Stage.Gather:
            {
                float u = Ease(t / gatherDuration);
                LayoutCenter(u);
                SetDim(dimAlpha * u);
                if (t >= gatherDuration) SetStage(Stage.Count);
                break;
            }
            case Stage.Count:
            {
                LayoutCenter(1f);
                float u = Mathf.Clamp01(t / duration);
                // Démarre vite, ralentit à la fin : le score « se pose » sur sa valeur
                ShowValues(1f - (1f - (1f - u) * (1f - u)));
                if (u >= 1f) SetStage(Stage.Done);
                break;
            }
            case Stage.Done:
                LayoutCenter(1f);
                SetDim(dimAlpha);
                break;
            case Stage.Exit:
            {
                float raw = Mathf.Clamp01(t / exitDuration);
                float u = Ease(raw / 0.75f);
                // Score, distance et détail (coquillages à gauche, obstacles à droite) vers leur place dans l'écran de fin
                // Chaque nombre se pose sur le même nombre du texte final (score : le texte entier)
                MoveTo(0, distanceRow, distanceText, finalDistance, 0, u);
                MoveTo(1, shellRow, shellText, finalDetails, 0, u);
                MoveTo(2, obstacleRow, obstacleText, finalDetails, 1, u);
                MoveTo(3, scoreRow, scoreText, finalScore, -1, u);
                // Ils s'effacent quand l'écran de fin apparaît à leur place
                group.alpha = 1f - Mathf.Clamp01((raw - 0.6f) / 0.4f);
                SetDim(dimAlpha * (1f - raw));
                if (t >= exitDuration) SetStage(Stage.Finished);
                break;
            }
        }

        // Petit sursaut du score à chaque augmentation
        scorePunch = Mathf.MoveTowards(scorePunch, 0f, Time.deltaTime * 4f);
    }

    // remaining : part restante dans les compteurs (1 : rien n'est encore compté, 0 : tout est dans le score)
    private void ShowValues(float remaining)
    {
        int d = Mathf.RoundToInt(distance * remaining);
        int s = Mathf.RoundToInt(shells * remaining);
        int o = Mathf.RoundToInt(obstacles * remaining);
        int value = remaining <= 0f ? total
            : Mathf.Max(0, total - Mathf.RoundToInt(d * pointsPerMeterShown) - s * pointsPerShell - o * pointsPerObstacle);
        distanceText.text = string.Format(distanceFormat, d);
        shellText.text = string.Format(countFormat, s);
        obstacleText.text = string.Format(countFormat, o);
        scoreText.text = string.Format(scoreFormat, value);
        if (value != lastScore && lastScore >= 0) scorePunch = 1f;
        lastScore = value;
    }

    // Compteurs au centre : u = avancement du rassemblement (0 : dans le coin, 1 : au centre)
    private void LayoutCenter(float u, Vector2 offset = default, float scaleFactor = 1f)
    {
        float left = centerLeft;
        SetRow(distanceRow, Vector2.Lerp(cornerDistance, new Vector2(left, centerRows.x), u) + offset, Mathf.Lerp(1f, centerScale, u) * scaleFactor);
        SetRow(shellRow, Vector2.Lerp(cornerShell, new Vector2(left, centerRows.y), u) + offset, Mathf.Lerp(1f, centerScale, u) * scaleFactor);
        SetRow(obstacleRow, Vector2.Lerp(cornerObstacle, new Vector2(left, centerRows.z), u) + offset, Mathf.Lerp(1f, centerScale, u) * scaleFactor);
        float appear = Mathf.Clamp01((u - 0.4f) / 0.6f);
        obstacleGroup.alpha = 1f;
        scoreGroup.alpha = appear;
        float punch = 1f + 0.08f * scorePunch;
        SetRow(scoreRow, new Vector2(left, centerRows.w) + offset, Mathf.Lerp(0.6f, scoreScale, appear) * scaleFactor * punch);
    }

    // Ligne i : de sa place au centre jusqu'à poser son texte sur le « group »-ième nombre du texte cible (-1 : son
    // premier caractère), à la taille de texte de la cible
    private void MoveTo(int i, RectTransform row, TMP_Text rowText, RectTransform target, int group, float u)
    {
        var targetText = target != null ? target.GetComponent<TMP_Text>() : null;
        if (targetText == null || exitFrom == null || !CharacterLeft(targetText, group, out float charLeft))
        {
            if (exitFrom != null) SetRow(row, exitFrom[i] + new Vector2(-420f * u, 0f), exitScaleFrom[i]);
            return;
        }
        var root = (RectTransform)transform;
        float scale = FontRatio(target, rowText);
        Vector2 to = root.InverseTransformPoint(target.TransformPoint(new Vector3(charLeft, target.rect.center.y, 0f)));
        // Le texte de la ligne commence à sa position dans la ligne (après l'icône) ; sa propre marge de départ aussi
        float textStart = ((RectTransform)rowText.transform).anchoredPosition.x;
        if (CharacterLeft(rowText, -1, out float ownLeft)) textStart += ownLeft - ((RectTransform)rowText.transform).rect.xMin;
        to.x -= textStart * scale;
        SetRow(row, Vector2.Lerp(exitFrom[i], to, u), Mathf.Lerp(exitScaleFrom[i], scale, u));
    }

    // Bord gauche (repère local du texte) du premier caractère du « group »-ième nombre ; -1 : du premier caractère
    private static bool CharacterLeft(TMP_Text text, int group, out float left)
    {
        text.ForceMeshUpdate();
        TMP_TextInfo info = text.textInfo;
        int found = -1;
        bool inDigits = false;
        for (int c = 0; c < info.characterCount; c++)
        {
            TMP_CharacterInfo ch = info.characterInfo[c];
            if (!ch.isVisible) { inDigits = false; continue; }
            if (group < 0)
            {
                left = ch.bottomLeft.x;
                return true;
            }
            bool digit = char.IsDigit(ch.character);
            if (digit && !inDigits && ++found == group)
            {
                left = ch.bottomLeft.x;
                return true;
            }
            inDigits = digit;
        }
        left = 0f;
        return false;
    }

    // Échelle qui donne au compteur la taille de texte de sa destination dans l'écran de fin
    private static float FontRatio(RectTransform target, TMP_Text text)
    {
        var targetText = target != null ? target.GetComponent<TMP_Text>() : null;
        return targetText != null && text.fontSize > 0f ? targetText.fontSize / text.fontSize : 1f;
    }

    private void PlaceCorner()
    {
        Rect area = ((RectTransform)transform).rect;
        cornerDistance = new Vector2(area.xMin + cornerMargin.x, area.yMax - cornerMargin.y);
        cornerShell = cornerDistance + Vector2.down * cornerRowSpacing;
        cornerObstacle = cornerShell + Vector2.down * cornerRowSpacing;
    }

    private static void SetRow(RectTransform row, Vector2 position, float scale)
    {
        row.anchoredPosition = position;
        row.localScale = Vector3.one * scale;
    }

    private void SetDim(float alpha)
    {
        if (dim == null) return;
        Color c = dim.color;
        c.a = alpha;
        dim.color = c;
    }

    private static float Ease(float u)
    {
        u = Mathf.Clamp01(u);
        return u * u * (3f - 2f * u);
    }

    // ---------- Construction (depuis l'éditeur, une fois ; la hiérarchie est enregistrée dans la scène) ----------

    /// <summary>Crée les compteurs dans « parent » (le canvas de l'interface, plein écran).</summary>
    public static EscapeScoreCounters Build(RectTransform parent, TMP_FontAsset font, Material fontMaterial, Sprite shellIcon, Sprite mineIcon)
    {
        RectTransform root = NewRect("ScoreCounters", parent, Vector2.zero, Vector2.zero);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        EscapeScoreCounters c = root.gameObject.AddComponent<EscapeScoreCounters>();
        c.group = root.gameObject.AddComponent<CanvasGroup>();
        c.group.blocksRaycasts = false;
        c.group.interactable = false;

        RectTransform dimRect = NewRect("Dim", root, Vector2.zero, Vector2.zero);
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        c.dim = dimRect.gameObject.AddComponent<Image>();
        c.dim.color = new Color(0f, 0.03f, 0.05f, 0f);
        c.dim.raycastTarget = false;

        c.distanceRow = NewRow("Distance", root);
        c.distanceText = NewText("Value", c.distanceRow, font, fontMaterial, 50f, Color.white, 0f, 520f);
        c.shellRow = NewRow("Shells", root);
        NewIcon("Icon", c.shellRow, shellIcon, 64f);
        c.shellText = NewText("Value", c.shellRow, font, fontMaterial, 50f, new Color(1f, 0.86f, 0.55f), 78f, 300f);
        c.obstacleRow = NewRow("Obstacles", root);
        c.obstacleGroup = c.obstacleRow.gameObject.AddComponent<CanvasGroup>();
        NewIcon("Icon", c.obstacleRow, mineIcon, 64f);
        c.obstacleText = NewText("Value", c.obstacleRow, font, fontMaterial, 50f, new Color(1f, 0.6f, 0.45f), 78f, 300f);
        c.scoreRow = NewRow("Score", root);
        c.scoreGroup = c.scoreRow.gameObject.AddComponent<CanvasGroup>();
        c.scoreText = NewText("Value", c.scoreRow, font, fontMaterial, 50f, new Color(0.45f, 1f, 0.9f), 0f, 700f);
        return c;
    }

    private static RectTransform NewRect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    // Ligne : origine au bord gauche, centrée en hauteur (grossit vers la droite)
    private static RectTransform NewRow(string name, Transform parent)
    {
        RectTransform row = NewRect(name, parent, Vector2.zero, new Vector2(10f, 60f));
        row.pivot = new Vector2(0f, 0.5f);
        return row;
    }

    private static void NewIcon(string name, RectTransform row, Sprite sprite, float size)
    {
        RectTransform rect = NewRect(name, row, Vector2.zero, Vector2.one * size);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    private static TMP_Text NewText(string name, RectTransform row, TMP_FontAsset font, Material material, float size, Color color, float x, float width)
    {
        RectTransform rect = NewRect(name, row, new Vector2(x, 0f), new Vector2(width, 70f));
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        if (material != null) text.fontSharedMaterial = material;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Left;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.text = "0";
        return text;
    }
}
