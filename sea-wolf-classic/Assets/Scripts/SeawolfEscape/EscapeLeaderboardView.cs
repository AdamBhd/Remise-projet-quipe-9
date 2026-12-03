using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Classement de Sea Wolf Escape sur l'écran de fin, à l'image de celui de Sea Wolf Hunt : saisie des initiales (trois
/// lettres, joystick haut / bas pour la lettre, gauche / droite pour la position, gâchette pour valider), puis top 10,
/// la ligne du joueur en or (hors du top, elle remplace la dixième avec son rang). Les deux vues occupent la colonne
/// de droite de l'écran de fin ; le bouton du bas indique l'action attendue. Piloté par EscapeHud.
/// La hiérarchie est enregistrée dans la scène (créée une fois par Build, depuis l'éditeur).
/// </summary>
public class EscapeLeaderboardView : MonoBehaviour
{
    internal static readonly Color Abyss = new Color(0.01f, 0.09f, 0.17f, 0.92f);
    internal static readonly Color Cyan = new Color(0.35f, 0.92f, 1f, 1f);
    internal static readonly Color Foam = new Color(0.86f, 0.97f, 1f, 1f);
    internal static readonly Color Muted = new Color(0.5f, 0.78f, 0.88f, 1f);
    internal static readonly Color Gold = new Color(1f, 0.82f, 0.35f, 1f);
    internal static readonly Color Card = new Color(0.03f, 0.22f, 0.33f, 0.85f);

    private const float LetterSpacing = 180f;

    [SerializeField] private GameObject entryGroup;
    [SerializeField] private GameObject resultsGroup;
    [SerializeField] private Image[] letterBoxes;
    [SerializeField] private TMP_Text[] letterTexts;
    [SerializeField] private RectTransform cursorUp;
    [SerializeField] private RectTransform cursorDown;
    [SerializeField] private Image[] rowBackgrounds;
    [SerializeField] private TMP_Text[] rowRanks;
    [SerializeField] private TMP_Text[] rowInitials;
    [SerializeField] private TMP_Text[] rowScores;
    [SerializeField] private RectTransform prompt;
    [SerializeField] private Image promptImage;
    [SerializeField] private TMP_Text promptLabel;
    [SerializeField] private float lettersY = -15f;

    private int cursor;

    /// <summary>Saisie des initiales.</summary>
    public void ShowEntry(string initials, int cursorIndex)
    {
        entryGroup.SetActive(true);
        resultsGroup.SetActive(false);
        promptLabel.text = Loc.Tr("GÂCHETTE POUR VALIDER");
        SetInitials(initials, cursorIndex);
    }

    public void SetInitials(string initials, int cursorIndex)
    {
        cursor = cursorIndex;
        for (int i = 0; i < letterTexts.Length; i++)
            letterTexts[i].text = i < initials.Length ? initials[i].ToString() : "A";
    }

    /// <summary>
    /// Top 10. « rank » est le rang (0 = premier) du score qui vient d'être enregistré, ou -1 ; hors du top affiché,
    /// il remplace la dernière ligne.
    /// </summary>
    public void ShowResults(IReadOnlyList<ArcadeLeaderboard.Entry> board, int rank, ArcadeLeaderboard.Entry player)
    {
        entryGroup.SetActive(false);
        resultsGroup.SetActive(true);
        promptLabel.text = Loc.Tr("APPUYEZ SUR UNE TOUCHE POUR REJOUER");

        int rows = rowRanks.Length;
        for (int i = 0; i < rows; i++)
        {
            bool outsideTop = i == rows - 1 && rank >= rows;
            bool hasEntry = outsideTop || i < board.Count;
            ArcadeLeaderboard.Entry entry = outsideTop ? player : hasEntry ? board[i] : default;
            bool mine = rank >= 0 && (outsideTop || i == rank);
            Color color = mine ? Gold : hasEntry ? Foam : new Color(Muted.r, Muted.g, Muted.b, 0.4f);
            rowBackgrounds[i].color = mine ? new Color(Gold.r, Gold.g, Gold.b, 0.3f) : new Color(Card.r, Card.g, Card.b, i % 2 == 0 ? 0.6f : 0.35f);
            rowRanks[i].text = (outsideTop ? rank + 1 : i + 1).ToString();
            rowInitials[i].text = hasEntry ? entry.initials : "---";
            rowScores[i].text = hasEntry ? entry.score.ToString("N0") : "0";
            rowRanks[i].color = rowInitials[i].color = rowScores[i].color = color;
        }
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        float pulse = 0.5f + 0.5f * Mathf.Sin(now * 3.2f);
        prompt.localScale = Vector3.one * (1f + 0.025f * pulse);
        Color c = promptImage.color;
        c.a = Mathf.Lerp(0.7f, 1f, pulse);
        promptImage.color = c;

        if (!entryGroup.activeSelf) return;
        for (int i = 0; i < letterBoxes.Length; i++)
        {
            bool selected = i == cursor;
            letterBoxes[i].color = selected ? Color.Lerp(new Color(0.1f, 0.5f, 0.65f, 1f), Cyan, pulse) : Card;
            letterTexts[i].color = selected ? Color.white : Foam;
        }
        float x = (cursor - (letterBoxes.Length - 1) * 0.5f) * LetterSpacing;
        cursorUp.anchoredPosition = new Vector2(x, lettersY + 105f + 4f * pulse);
        cursorDown.anchoredPosition = new Vector2(x, lettersY - 105f - 4f * pulse);
    }

    // ---------- Construction (depuis l'éditeur, une fois ; la hiérarchie est enregistrée dans la scène) ----------

    /// <summary>
    /// Crée les vues dans « parent » (le panneau de fin, plein écran) : carte de droite centrée en « column »,
    /// bouton en bas au centre à la hauteur « promptY ».
    /// </summary>
    public static EscapeLeaderboardView Build(RectTransform parent, TMP_FontAsset font, Sprite rounded, Sprite triangle,
                                              Vector2 column, Vector2 cardSize, float promptY)
    {
        RectTransform root = NewRect("Leaderboard", parent, Vector2.zero, Vector2.zero);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        EscapeLeaderboardView view = root.gameObject.AddComponent<EscapeLeaderboardView>();

        // Carte de fond de la colonne, cadre lumineux comme dans Hunt
        NewImage("Card Halo", root, rounded, new Color(Cyan.r, Cyan.g, Cyan.b, 0.14f), cardSize + Vector2.one * 28f, column, true);
        NewImage("Card Border", root, rounded, new Color(Cyan.r, Cyan.g, Cyan.b, 0.9f), cardSize, column, true);
        NewImage("Card", root, rounded, Abyss, cardSize - Vector2.one * 8f, column, true);
        float top = column.y + cardSize.y * 0.5f;

        // Saisie des initiales
        RectTransform entry = NewRect("Entry Group", root, column, cardSize);
        view.entryGroup = entry.gameObject;
        NewText(font, "Entry Title", entry, "ENTREZ VOS INITIALES", 40f, Muted, new Vector2(0f, cardSize.y * 0.5f - 80f), new Vector2(cardSize.x - 60f, 50f), FontStyles.Normal, 10f);
        NewImage("Divider", entry, rounded, new Color(Cyan.r, Cyan.g, Cyan.b, 0.5f), new Vector2(cardSize.x - 180f, 3f), new Vector2(0f, cardSize.y * 0.5f - 120f), false);
        view.letterBoxes = new Image[ArcadeLeaderboard.InitialsLength];
        view.letterTexts = new TMP_Text[ArcadeLeaderboard.InitialsLength];
        for (int i = 0; i < view.letterBoxes.Length; i++)
        {
            Vector2 position = new Vector2((i - (view.letterBoxes.Length - 1) * 0.5f) * LetterSpacing, view.lettersY);
            view.letterBoxes[i] = NewImage("Letter Box", entry, rounded, Card, new Vector2(140f, 140f), position, true);
            view.letterTexts[i] = NewText(font, "Letter", entry, "A", 110f, Foam, position, new Vector2(130f, 140f), FontStyles.Bold, 0f);
        }
        view.cursorUp = NewImage("Cursor Up", entry, triangle, Cyan, new Vector2(40f, 30f), Vector2.zero, false).rectTransform;
        view.cursorDown = NewImage("Cursor Down", entry, triangle, Cyan, new Vector2(40f, 30f), Vector2.zero, false).rectTransform;
        view.cursorDown.localRotation = Quaternion.Euler(0f, 0f, 180f);
        NewText(font, "Entry Hint", entry, "JOYSTICK : LETTRE ET POSITION", 30f, Muted, new Vector2(0f, -cardSize.y * 0.5f + 70f), new Vector2(cardSize.x - 60f, 40f), FontStyles.Normal, 6f);

        // Top 10
        RectTransform results = NewRect("Results Group", root, column, cardSize);
        view.resultsGroup = results.gameObject;
        const int rows = ArcadeLeaderboard.DisplayedCount;
        float rowStep = (cardSize.y - 110f) / rows;
        float rowWidth = cardSize.x - 60f;
        NewText(font, "Board Title", results, "TOP 10", 32f, Muted, new Vector2(0f, cardSize.y * 0.5f - 42f), new Vector2(400f, 40f), FontStyles.Normal, 10f);
        view.rowBackgrounds = new Image[rows];
        view.rowRanks = new TMP_Text[rows];
        view.rowInitials = new TMP_Text[rows];
        view.rowScores = new TMP_Text[rows];
        for (int i = 0; i < rows; i++)
        {
            float y = cardSize.y * 0.5f - 95f - i * rowStep;
            view.rowBackgrounds[i] = NewImage("Row", results, rounded, Card, new Vector2(rowWidth, rowStep - 6f), new Vector2(0f, y), true);
            view.rowRanks[i] = NewText(font, "Rank", results, "", 32f, Foam, new Vector2(-rowWidth * 0.5f + 70f, y), new Vector2(100f, rowStep), FontStyles.Normal, 0f);
            view.rowRanks[i].alignment = TextAlignmentOptions.Left;
            view.rowInitials[i] = NewText(font, "Initials", results, "", 32f, Foam, new Vector2(-40f, y), new Vector2(200f, rowStep), FontStyles.Bold, 6f);
            view.rowScores[i] = NewText(font, "Row Score", results, "", 32f, Foam, new Vector2(rowWidth * 0.5f - 160f, y), new Vector2(260f, rowStep), FontStyles.Normal, 0f);
            view.rowScores[i].alignment = TextAlignmentOptions.Right;
        }

        // Bouton du bas : action attendue (valider, puis rejouer)
        view.prompt = NewRect("Prompt", root, new Vector2(0f, promptY), new Vector2(820f, 76f));
        view.promptImage = view.prompt.gameObject.AddComponent<Image>();
        view.promptImage.sprite = rounded;
        view.promptImage.type = Image.Type.Sliced;
        view.promptImage.color = new Color(0.1f, 0.62f, 0.78f, 1f);
        view.promptImage.raycastTarget = false;
        view.promptLabel = NewText(font, "Prompt Text", view.prompt, "GÂCHETTE POUR VALIDER", 36f, Color.white, Vector2.zero, new Vector2(780f, 66f), FontStyles.Bold, 2f);
        view.promptLabel.enableAutoSizing = true;
        view.promptLabel.fontSizeMin = 20f;
        view.promptLabel.fontSizeMax = 36f;

        entry.gameObject.SetActive(true);
        results.gameObject.SetActive(false);
        return view;
    }

    private static RectTransform NewRect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite, Color color, Vector2 size, Vector2 position, bool sliced)
    {
        RectTransform rect = NewRect(name, parent, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text NewText(TMP_FontAsset font, string name, Transform parent, string text, float size, Color color,
                                    Vector2 position, Vector2 box, FontStyles style, float spacing)
    {
        RectTransform rect = NewRect(name, parent, position, box);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.fontStyle = style;
        label.characterSpacing = spacing;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        return label;
    }
}
