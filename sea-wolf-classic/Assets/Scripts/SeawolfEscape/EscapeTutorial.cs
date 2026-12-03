using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Fenêtre explicative de Sea Wolf Escape, montrée à chaque lancement (scène SeawolfEscape_Game, sur le HUD) : à la fin de
/// l'intro, la partie est retenue (EscapeGameFlow.HoldStart) le temps de lire la légende des contours lumineux,
/// en pictogrammes : orange = à torpiller (destructible), vert = bonus ; tout ce qui n'a pas de halo orange est
/// indestructible et s'évite (bateaux sans halo, ancien sous-marin, anguille, tornade) ; puis le rappel des commandes.
/// Elle se ferme d'une touche, après un court délai pour ne pas être passée par mégarde.
/// </summary>
public class EscapeTutorial : MonoBehaviour
{
    // Couleurs des contours lumineux en jeu (matériaux Mat_*Glow) ; acier pour la ligne « à éviter » (pas de halo orange)
    public static readonly Color SolidColor = new Color(0.74f, 0.78f, 0.84f);
    public static readonly Color DestructibleColor = new Color(1f, 0.65f, 0.15f);
    public static readonly Color BonusColor = new Color(0.36f, 0.92f, 0.45f);

    [Tooltip("Panneau de la fenêtre, avec son CanvasGroup")]
    [SerializeField] private CanvasGroup panel;

    [Header("Légende (pictogrammes)")]
    [Tooltip("Indestructibles, sans halo orange : bateaux, ancien sous-marin, anguille, tornade")]
    [SerializeField] private Sprite[] dangerIcons;
    [Tooltip("Contour orange : mines")]
    [SerializeField] private Sprite[] destructibleIcons;
    [Tooltip("Contour vert : bidon d'huile, rampe")]
    [SerializeField] private Sprite[] bonusIcons;
    [Tooltip("Police des textes de la légende (celle du titre)")]
    [SerializeField] private TMP_FontAsset font;

    [Tooltip("Délai avant qu'une touche ferme la fenêtre, en secondes")]
    [SerializeField] private float minDisplayTime = 1.5f;

    [SerializeField] private float fadeDuration = 0.4f;

    [Tooltip("Sans binding : n'importe quelle gâchette, bouton ou touche")]
    [SerializeField] private InputAction continueAction = new InputAction("Continue", InputActionType.Button);

    private EscapeGameFlow flow;
    private bool holding;

    private void Awake()
    {
        continueAction = ArcadeInputBindings.OrDefault(continueAction, ArcadeInputBindings.CreateAnyButtonAction);
        if (panel != null)
        {
            BuildLegend((RectTransform)panel.transform);
            panel.alpha = 0f;
            panel.gameObject.SetActive(false);
        }
    }

    private void OnEnable() => continueAction.Enable();

    private void OnDisable() => continueAction.Disable();

    private void Start()
    {
        flow = EscapeGameFlow.Instance;
        if (flow == null || panel == null) return;

        holding = true;
        flow.HoldStart = true;
        StartCoroutine(Show());
    }

    private void OnDestroy()
    {
        if (holding && flow != null) flow.HoldStart = false;
    }

    private IEnumerator Show()
    {
        // À la fin du travelling, quand la caméra est derrière le sous-marin
        while (!flow.WaitingToStart) yield return null;

        panel.gameObject.SetActive(true);
        yield return Fade(1f);

        float shownAt = Time.time;
        while (Time.time - shownAt < minDisplayTime || !continueAction.WasPressedThisFrame()) yield return null;

        yield return Fade(0f);
        panel.gameObject.SetActive(false);

        holding = false;
        flow.HoldStart = false;
    }

    private IEnumerator Fade(float target)
    {
        float start = panel.alpha;
        for (float t = 0f; t < fadeDuration; t += Time.deltaTime)
        {
            panel.alpha = Mathf.Lerp(start, target, t / fadeDuration);
            yield return null;
        }
        panel.alpha = target;
    }

    // ---------- Légende ----------

    // Trois lignes (couleur, mot-clé, pictogrammes) sous le titre : à torpiller, à éviter, bonus, puis le rappel des commandes au-dessus de « appuyez »
    private void BuildLegend(RectTransform root)
    {
        if (root.Find("Legend") != null) return;
        var legend = NewRect("Legend", root, new Vector2(0f, 20f), new Vector2(1300f, 470f));
        LegendRow(legend, 160f, DestructibleColor, Loc.T("À TORPILLER", "TORPEDO"), Loc.T("halo orange : destructible", "orange glow: destructible"), destructibleIcons);
        LegendRow(legend, 10f, SolidColor, Loc.T("À ÉVITER", "AVOID"), Loc.T("sans halo orange : indestructible", "no orange glow: indestructible"), dangerIcons);
        LegendRow(legend, -140f, BonusColor, Loc.T("BONUS", "BONUS"), Loc.T("halo vert : à attraper", "green glow: grab it"), bonusIcons);

        TMP_Text controls = NewText(legend, Loc.T("◄ ►  SE DÉPLACER     MAINTENIR GÂCHETTE GAUCHE  PLONGER     GÂCHETTE DROITE  TORPILLE",
            "◄ ►  MOVE     HOLD LEFT TRIGGER  DIVE     RIGHT TRIGGER  TORPEDO"), 28f, FontStyles.Bold, OceanUI.Gold,
            TextAlignmentOptions.Center, new Vector2(0f, -250f), new Vector2(1300f, 50f));
        controls.enableAutoSizing = true;
        controls.fontSizeMin = 20f;
        controls.fontSizeMax = 28f;
    }

    private void LegendRow(RectTransform parent, float y, Color color, string title, string subtitle, Sprite[] icons)
    {
        var row = NewRect(title, parent, new Vector2(0f, y), new Vector2(1300f, 130f));

        // Fond de ligne teinté et barre de couleur, comme le contour lumineux en jeu
        Image band = NewImage(row, "Fond", new Color(color.r, color.g, color.b, 0.1f), Vector2.zero, new Vector2(1300f, 130f));
        OceanUI.Round(band, 30f);
        Image bar = NewImage(row, "Couleur", color, new Vector2(-628f, 0f), new Vector2(14f, 100f));
        OceanUI.Round(bar, 7f);

        NewText(row, title, 48f, FontStyles.Bold, color, TextAlignmentOptions.BottomLeft, new Vector2(-370f, 14f), new Vector2(470f, 60f));
        TMP_Text sub = NewText(row, subtitle, 30f, FontStyles.Normal, OceanUI.TextDim, TextAlignmentOptions.TopLeft, new Vector2(-370f, -34f), new Vector2(470f, 44f));
        sub.enableAutoSizing = true;
        sub.fontSizeMin = 20f;
        sub.fontSizeMax = 30f;

        if (icons == null) return;
        const float step = 160f;
        for (int i = 0; i < icons.Length; i++)
        {
            if (icons[i] == null) continue;
            Image icon = NewImage(row, icons[i].name, Color.white, new Vector2(-30f + step * i, 0f), new Vector2(150f, 120f));
            icon.sprite = icons[i];
            icon.preserveAspect = true;
        }
    }

    private static RectTransform NewRect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static Image NewImage(RectTransform parent, string name, Color color, Vector2 position, Vector2 size)
    {
        var image = NewRect(name, parent, position, size).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private TMP_Text NewText(RectTransform parent, string value, float size, FontStyles style, Color color,
        TextAlignmentOptions alignment, Vector2 position, Vector2 box)
    {
        var text = NewRect("Texte", parent, position, box).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = value;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }
}
