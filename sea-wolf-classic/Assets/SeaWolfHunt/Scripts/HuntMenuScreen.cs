using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Écrans hors partie de Sea Wolf Hunt (départ et fin) : panneau « sous-marin » en monde (écran de sonar,
/// bulles, cartes de commandes, saisie des initiales, score final, statistiques et classement). La hiérarchie est
/// enregistrée dans la scène (menu « Sea Wolf/Hunt/Créer l'écran de départ et de fin dans la scène ») ; sans elle,
/// HuntGameManager la construit par code au lancement avec Create. Piloté par HuntGameManager.
/// </summary>
public class HuntMenuScreen : MonoBehaviour
{
    private const float Width = 1000f;
    private const float Height = 640f;
    // Écran des scores : plus étroit et nettement plus haut, pour laisser la place au top 10.
    private const float TallWidth = 860f;
    private const float TallHeight = 1200f;
    private const float StartScale = 0.002f;
    private const float TallScale = 0.0018f;
    private const float PopDuration = 0.4f;

    internal static readonly Color Abyss = new Color(0.01f, 0.09f, 0.17f, 0.92f);
    internal static readonly Color Cyan = new Color(0.35f, 0.92f, 1f, 1f);
    internal static readonly Color Foam = new Color(0.86f, 0.97f, 1f, 1f);
    internal static readonly Color Muted = new Color(0.5f, 0.78f, 0.88f, 1f);
    internal static readonly Color Gold = new Color(1f, 0.82f, 0.35f, 1f);
    internal static readonly Color Card = new Color(0.03f, 0.22f, 0.33f, 0.85f);

    internal static Sprite roundedSprite;
    internal static Sprite ringsSprite;
    internal static Sprite sweepSprite;
    internal static Sprite glowSprite;
    internal static Sprite dotSprite;
    internal static Sprite triangleSprite;

    private TMP_FontAsset font;
    [SerializeField] private RectTransform content;
    [SerializeField] private RectTransform sweep;
    [SerializeField] private RectTransform prompt;
    [SerializeField] private Image promptImage;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private TMP_Text promptLabel;
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text bestText;
    [SerializeField] private TMP_Text[] statTexts;
    [SerializeField] private RectTransform haloRect;
    [SerializeField] private RectTransform borderRect;
    [SerializeField] private RectTransform bodyRect;
    [SerializeField] private RectTransform waterGlowRect;
    [SerializeField] private RectTransform ringsRect;
    [SerializeField] private RectTransform titleRect;
    [SerializeField] private RectTransform subtitleRect;
    [SerializeField] private RectTransform dividerRect;
    [SerializeField] private float panelWidth = Width;
    [SerializeField] private float panelHeight = Height;
    [SerializeField] private TMP_Text entryScoreText;
    [SerializeField] private GameObject startGroup;
    [SerializeField] private GameObject entryGroup;
    [SerializeField] private GameObject resultsGroup;
    [SerializeField] private Image[] letterBoxes = new Image[HuntLeaderboard.InitialsLength];
    [SerializeField] private TMP_Text[] letterTexts = new TMP_Text[HuntLeaderboard.InitialsLength];
    [SerializeField] private RectTransform cursorUp;
    [SerializeField] private RectTransform cursorDown;
    [SerializeField] private Image[] rowBackgrounds;
    [SerializeField] private TMP_Text[] rowRanks;
    [SerializeField] private TMP_Text[] rowInitials;
    [SerializeField] private TMP_Text[] rowScores;
    private int cursor;
    [SerializeField] private RectTransform[] bubbles;
    [SerializeField] private float[] bubbleSpeed;
    [SerializeField] private float[] bubblePhase;
    private bool newRecord;
    private float shownAt;

    /// <summary>Crée l'écran à la place de « anchor » (même parent, même position locale).</summary>
    public static HuntMenuScreen Create(Transform anchor, TMP_FontAsset font)
    {
        GameObject go = new GameObject("Hunt Menu Screen");
        go.transform.SetParent(anchor.parent, false);
        go.transform.localPosition = anchor.localPosition;
        go.transform.localRotation = anchor.localRotation;
        HuntMenuScreen menu = go.AddComponent<HuntMenuScreen>();
        menu.font = font != null ? font : TMP_Settings.defaultFontAsset;
        menu.Build();
        go.SetActive(false);
        return menu;
    }

#if UNITY_EDITOR
    /// <summary>
    /// Construit l'écran dans la scène ouverte (appelé par le menu de l'éditeur) : les sprites générés sont d'abord
    /// enregistrés comme assets dans « spriteFolder » pour que la hiérarchie les référence.
    /// </summary>
    public static HuntMenuScreen BuildInEditor(Transform anchor, TMP_FontAsset font, string spriteFolder)
    {
        EnsureSprites();
        roundedSprite = SaveSprite(roundedSprite, spriteFolder, "Menu Rounded");
        ringsSprite = SaveSprite(ringsSprite, spriteFolder, "Menu Rings");
        sweepSprite = SaveSprite(sweepSprite, spriteFolder, "Menu Sweep");
        glowSprite = SaveSprite(glowSprite, spriteFolder, "Menu Glow");
        dotSprite = SaveSprite(dotSprite, spriteFolder, "Menu Dot");
        triangleSprite = SaveSprite(triangleSprite, spriteFolder, "Menu Triangle");

        HuntMenuScreen menu = Create(anchor, font);
        menu.gameObject.SetActive(true);
        menu.startGroup.SetActive(true);
        menu.entryGroup.SetActive(false);
        menu.resultsGroup.SetActive(false);
        return menu;
    }

    private static Sprite SaveSprite(Sprite sprite, string folder, string fileName)
    {
        string path = $"{folder}/{fileName}.png";
        string existing = UnityEditor.AssetDatabase.GetAssetPath(sprite);
        if (!string.IsNullOrEmpty(existing))
        {
            return sprite; // déjà un asset
        }

        Vector4 border = sprite.border;
        System.IO.File.WriteAllBytes(path, sprite.texture.EncodeToPNG());
        UnityEditor.AssetDatabase.ImportAsset(path, UnityEditor.ImportAssetOptions.ForceUpdate);
        UnityEditor.TextureImporter importer = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);
        importer.textureType = UnityEditor.TextureImporterType.Sprite;
        importer.spriteImportMode = UnityEditor.SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f;
        importer.spriteBorder = border;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = UnityEditor.TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
#endif

    /// <summary>Écran de départ.</summary>
    public void ShowStart()
    {
        SetScreen(startGroup, "CHASSE EN EAUX PROFONDES", "APPUYEZ SUR UNE GÂCHETTE POUR PLONGER");
    }

    /// <summary>Saisie des initiales après la partie.</summary>
    public void ShowInitials(int score, string initials, int cursorIndex)
    {
        SetScreen(entryGroup, "ENTREZ VOS INITIALES", "GÂCHETTE POUR VALIDER");
        entryScoreText.text = $"<size=30><color=#FFFFFF>SCORE  </color></size>{score:N0}";
        SetInitials(initials, cursorIndex);
    }

    public void SetInitials(string initials, int cursorIndex)
    {
        cursor = cursorIndex;
        for (int i = 0; i < letterTexts.Length; i++)
        {
            letterTexts[i].text = i < initials.Length ? initials[i].ToString() : "A";
        }
    }

    /// <summary>
    /// Résultats : score, meilleur score, statistiques et classement. « rank » est le rang (0 = premier) du score
    /// qui vient d'être enregistré, ou -1 s'il n'y en a pas ; hors du top affiché, il remplace la dernière ligne.
    /// </summary>
    public void ShowResults(int score, int bestScore, bool isNewRecord, int fish, int submarines, int missiles,
                            System.Collections.Generic.IReadOnlyList<HuntLeaderboard.Entry> board, int rank,
                            HuntLeaderboard.Entry player)
    {
        newRecord = isNewRecord;
        SetScreen(resultsGroup, "MISSION TERMINÉE", "GÂCHETTE POUR REJOUER");
        scoreText.text = score.ToString("N0");
        bestText.text = isNewRecord ? Loc.Tr("NOUVEAU RECORD !") : Loc.Tr("MEILLEUR SCORE") + $"  <color=#FFD15A>{bestScore:N0}</color>";
        statTexts[0].text = StatText(Loc.Tr("POISSONS"), fish);
        statTexts[1].text = StatText(Loc.Tr("SOUS-MARINS"), submarines);
        statTexts[2].text = StatText("MISSILES", missiles);

        int rows = rowRanks.Length;
        for (int i = 0; i < rows; i++)
        {
            bool outsideTop = i == rows - 1 && rank >= rows;
            bool hasEntry = outsideTop || i < board.Count;
            HuntLeaderboard.Entry entry = outsideTop ? player : hasEntry ? board[i] : default;
            bool mine = rank >= 0 && (outsideTop || i == rank);
            Color color = mine ? Gold : hasEntry ? Foam : new Color(Muted.r, Muted.g, Muted.b, 0.4f);
            rowBackgrounds[i].color = mine ? new Color(Gold.r, Gold.g, Gold.b, 0.3f) : new Color(Card.r, Card.g, Card.b, i % 2 == 0 ? 0.6f : 0.35f);
            rowRanks[i].text = (outsideTop ? rank + 1 : i + 1).ToString();
            rowInitials[i].text = hasEntry ? entry.initials : "---";
            rowScores[i].text = hasEntry ? entry.score.ToString("N0") : "0";
            rowRanks[i].color = rowInitials[i].color = rowScores[i].color = color;
        }
    }

    private static string StatText(string label, int value) =>
        $"<size=22><color=#FFFFFF>{label}</color></size>\n<size=40>{value}</size>";

    /// <summary>Redimensionne le panneau : format paysage pour le départ et la saisie, portrait pour les scores.</summary>
    private void ApplyLayout(bool tall)
    {
        float w = tall ? TallWidth : Width;
        float h = tall ? TallHeight : Height;
        panelWidth = w;
        panelHeight = h;

        RectTransform canvasRect = (RectTransform)transform;
        canvasRect.sizeDelta = new Vector2(w, h);
        canvasRect.localScale = Vector3.one * (tall ? TallScale : StartScale);
        content.sizeDelta = new Vector2(w, h);
        startGroup.GetComponent<RectTransform>().sizeDelta = new Vector2(w, h);
        entryGroup.GetComponent<RectTransform>().sizeDelta = new Vector2(w, h);
        resultsGroup.GetComponent<RectTransform>().sizeDelta = new Vector2(w, h);

        haloRect.sizeDelta = new Vector2(w + 36f, h + 36f);
        borderRect.sizeDelta = new Vector2(w, h);
        bodyRect.sizeDelta = new Vector2(w - 10f, h - 10f);
        waterGlowRect.sizeDelta = tall ? new Vector2(w - 60f, h - 160f) : new Vector2(900f, 520f);
        ringsRect.sizeDelta = Vector2.one * (tall ? 760f : 600f);
        ringsRect.anchoredPosition = new Vector2(0f, tall ? -60f : -10f);
        sweep.sizeDelta = ringsRect.sizeDelta;
        sweep.anchoredPosition = ringsRect.anchoredPosition;

        float top = h * 0.5f;
        titleRect.anchoredPosition = new Vector2(0f, top - 85f);
        titleRect.sizeDelta = new Vector2(w - 100f, 130f);
        subtitleRect.anchoredPosition = new Vector2(0f, top - 160f);
        subtitleRect.sizeDelta = new Vector2(w - 200f, 50f);
        dividerRect.anchoredPosition = new Vector2(0f, top - 195f);
        prompt.anchoredPosition = new Vector2(0f, -top + 58f);
        prompt.sizeDelta = new Vector2(tall ? 660f : 800f, 76f);
        ((RectTransform)promptLabel.transform).sizeDelta = new Vector2(prompt.sizeDelta.x - 40f, 66f);
    }

    private void SetScreen(GameObject group, string subtitle, string promptText)
    {
        ApplyLayout(group == resultsGroup);
        startGroup.SetActive(group == startGroup);
        entryGroup.SetActive(group == entryGroup);
        resultsGroup.SetActive(group == resultsGroup);
        subtitleText.text = Loc.Tr(subtitle);
        promptLabel.text = Loc.Tr(promptText);
        if (group != resultsGroup)
        {
            newRecord = false;
        }

        shownAt = Time.unscaledTime;
        gameObject.SetActive(true);
        Animate();
    }

    public void Hide() => gameObject.SetActive(false);

    private void Update() => Animate();

    private void Animate()
    {
        float now = Time.unscaledTime;
        float pop = Mathf.Clamp01((now - shownAt) / PopDuration);
        float eased = 1f + 2.2f * Mathf.Pow(pop - 1f, 3f) + 1.2f * Mathf.Pow(pop - 1f, 2f); // dépassement léger
        content.localScale = Vector3.one * Mathf.LerpUnclamped(0.8f, 1f, eased);
        content.GetComponent<CanvasGroup>().alpha = Mathf.Clamp01(pop * 2.5f);

        sweep.localRotation = Quaternion.Euler(0f, 0f, -now * 70f);

        float pulse = 0.5f + 0.5f * Mathf.Sin(now * 3.2f);
        prompt.localScale = Vector3.one * (1f + 0.025f * pulse);
        Color c = promptImage.color;
        c.a = Mathf.Lerp(0.7f, 1f, pulse);
        promptImage.color = c;

        if (newRecord && resultsGroup.activeSelf)
        {
            bestText.color = Color.Lerp(Gold, Color.white, 0.5f * pulse);
        }
        else
        {
            bestText.color = Foam;
        }

        if (entryGroup.activeSelf)
        {
            for (int i = 0; i < letterBoxes.Length; i++)
            {
                bool selected = i == cursor;
                letterBoxes[i].color = selected ? Color.Lerp(new Color(0.1f, 0.5f, 0.65f, 1f), Cyan, pulse) : Card;
                letterTexts[i].color = selected ? Color.white : Foam;
            }

            float x = (cursor - (letterBoxes.Length - 1) * 0.5f) * 150f;
            cursorUp.anchoredPosition = new Vector2(x, 12f + 4f * pulse);
            cursorDown.anchoredPosition = new Vector2(x, -152f - 4f * pulse);
        }

        for (int i = 0; i < bubbles.Length; i++)
        {
            Vector2 p = bubbles[i].anchoredPosition;
            p.y += bubbleSpeed[i] * Time.unscaledDeltaTime;
            if (p.y > panelHeight * 0.5f + 20f)
            {
                p.y = -panelHeight * 0.5f - 20f;
            }

            p.x += Mathf.Sin(now * 1.3f + bubblePhase[i]) * 8f * Time.unscaledDeltaTime;
            p.x = Mathf.Clamp(p.x, -panelWidth * 0.5f + 25f, panelWidth * 0.5f - 25f);
            bubbles[i].anchoredPosition = p;
        }
    }

    // ---------- Construction ----------

    private void Build()
    {
        EnsureSprites();

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        RectTransform canvasRect = (RectTransform)transform;
        canvasRect.sizeDelta = new Vector2(Width, Height);
        canvasRect.localScale = Vector3.one * 0.002f;

        content = NewRect("Content", transform, Vector2.zero, new Vector2(Width, Height));
        content.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;

        // Cadre lumineux puis fond
        haloRect = NewImage("Glow Halo", content, roundedSprite, new Color(Cyan.r, Cyan.g, Cyan.b, 0.14f), new Vector2(Width + 36f, Height + 36f), Vector2.zero, true).rectTransform;
        borderRect = NewImage("Border", content, roundedSprite, new Color(Cyan.r, Cyan.g, Cyan.b, 0.9f), new Vector2(Width, Height), Vector2.zero, true).rectTransform;
        bodyRect = NewImage("Panel", content, roundedSprite, Abyss, new Vector2(Width - 10f, Height - 10f), Vector2.zero, true).rectTransform;
        waterGlowRect = NewImage("Water Glow", content, glowSprite, new Color(0.05f, 0.55f, 0.65f, 0.4f), new Vector2(900f, 520f), new Vector2(0f, -40f), false).rectTransform;

        // Écran de sonar en fond
        ringsRect = NewImage("Sonar Rings", content, ringsSprite, new Color(Cyan.r, Cyan.g, Cyan.b, 0.16f), Vector2.one * 600f, new Vector2(0f, -10f), false).rectTransform;
        sweep = NewRect("Sonar Sweep", content, new Vector2(0f, -10f), Vector2.one * 600f);
        Image sweepImage = sweep.gameObject.AddComponent<Image>();
        sweepImage.sprite = sweepSprite;
        sweepImage.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.28f);
        sweepImage.raycastTarget = false;

        BuildBubbles();

        // En-tête
        TMP_Text title = NewText("Title", content, "SEA WOLF HUNT", 104f, Cyan, new Vector2(0f, 235f), new Vector2(900f, 130f), FontStyles.Bold, 4f);
        title.enableAutoSizing = true;
        title.fontSizeMin = 40f;
        title.fontSizeMax = 104f;
        title.outlineWidth = 0.2f;
        title.outlineColor = new Color32(2, 40, 64, 255);
        titleRect = title.rectTransform;
        subtitleText = NewText("Subtitle", content, "CHASSE EN EAUX PROFONDES", 36f, Muted, new Vector2(0f, 160f), new Vector2(800f, 50f), FontStyles.Normal, 10f);
        subtitleRect = subtitleText.rectTransform;
        dividerRect = NewImage("Divider", content, dotSprite, new Color(Cyan.r, Cyan.g, Cyan.b, 0.5f), new Vector2(620f, 3f), new Vector2(0f, 125f), false).rectTransform;

        BuildStartGroup();
        BuildEntryGroup();
        BuildResultsGroup();
        BuildPrompt();
        ApplyLayout(false);
    }

    private void BuildStartGroup()
    {
        startGroup = NewRect("Start Group", content, Vector2.zero, new Vector2(Width, Height)).gameObject;
        Transform g = startGroup.transform;
        NewImage("Left Card", g, roundedSprite, Card, new Vector2(430f, 210f), new Vector2(-230f, 10f), true);
        NewImage("Right Card", g, roundedSprite, Card, new Vector2(430f, 210f), new Vector2(230f, 10f), true);
        NewText("Left Text", g,
                "<size=28><color=#FFFFFF>MAIN GAUCHE</color></size>\n<size=50>TORPILLE</size>\n<size=28>Sous-marin 100 · Missile 50</size>",
                44f, Foam, new Vector2(-230f, 10f), new Vector2(420f, 200f), FontStyles.Normal, 0f);
        NewText("Right Text", g,
                "<size=28><color=#FFFFFF>MAIN DROITE</color></size>\n<size=50>HARPON</size>\n<size=26>Commun 100 · <color=#FF8A2A>Rare 500</color></size>\n<size=26><color=#FFD84A>Légendaire 2000</color></size>",
                44f, Foam, new Vector2(230f, 10f), new Vector2(420f, 200f), FontStyles.Normal, 0f);
        NewText("Space Hint", g, "JOUEZ DEBOUT, DANS UN ESPACE DÉGAGÉ", 28f, Gold, new Vector2(0f, -155f),
                new Vector2(860f, 40f), FontStyles.Normal, 4f);
    }

    private void BuildEntryGroup()
    {
        entryGroup = NewRect("Entry Group", content, Vector2.zero, new Vector2(Width, Height)).gameObject;
        Transform g = entryGroup.transform;
        entryScoreText = NewText("Entry Score", g, "", 84f, Gold, new Vector2(0f, 70f), new Vector2(800f, 100f), FontStyles.Bold, 2f);
        entryScoreText.outlineWidth = 0.18f;
        entryScoreText.outlineColor = new Color32(60, 30, 0, 255);

        for (int i = 0; i < letterBoxes.Length; i++)
        {
            Vector2 position = new Vector2((i - (letterBoxes.Length - 1) * 0.5f) * 150f, -70f);
            letterBoxes[i] = NewImage("Letter Box", g, roundedSprite, Card, new Vector2(120f, 120f), position, true);
            letterTexts[i] = NewText("Letter", g, "A", 96f, Foam, position, new Vector2(110f, 120f), FontStyles.Bold, 0f);
        }

        cursorUp = NewImage("Cursor Up", g, triangleSprite, Cyan, new Vector2(34f, 26f), Vector2.zero, false).rectTransform;
        cursorDown = NewImage("Cursor Down", g, triangleSprite, Cyan, new Vector2(34f, 26f), Vector2.zero, false).rectTransform;
        cursorDown.localRotation = Quaternion.Euler(0f, 0f, 180f);
        NewText("Entry Hint", g, "JOYSTICK : LETTRE ET POSITION", 26f, Muted, new Vector2(0f, -192f), new Vector2(800f, 36f),
                FontStyles.Normal, 6f);
    }

    private void BuildResultsGroup()
    {
        // Coordonnées pour le panneau portrait (TallWidth × TallHeight) : statistiques en haut, top 10 au centre,
        // bouton « rejouer » en bas (voir ApplyLayout).
        resultsGroup = NewRect("Results Group", content, Vector2.zero, new Vector2(TallWidth, TallHeight)).gameObject;
        Transform g = resultsGroup.transform;

        // Statistiques personnelles
        NewText("Score Label", g, "SCORE FINAL", 26f, Muted, new Vector2(0f, 372f), new Vector2(500f, 34f), FontStyles.Normal, 8f);
        scoreText = NewText("Score", g, "0", 100f, Gold, new Vector2(0f, 312f), new Vector2(700f, 110f), FontStyles.Bold, 2f);
        scoreText.enableAutoSizing = true;
        scoreText.fontSizeMin = 50f;
        scoreText.fontSizeMax = 100f;
        scoreText.outlineWidth = 0.18f;
        scoreText.outlineColor = new Color32(60, 30, 0, 255);
        bestText = NewText("Best", g, "", 30f, Foam, new Vector2(0f, 255f), new Vector2(700f, 40f), FontStyles.Normal, 2f);

        statTexts = new TMP_Text[3];
        for (int i = 0; i < statTexts.Length; i++)
        {
            Vector2 position = new Vector2((i - 1) * 270f, 192f);
            NewImage("Stat Card", g, roundedSprite, Card, new Vector2(250f, 82f), position, true);
            statTexts[i] = NewText("Stat", g, "", 26f, Foam, position, new Vector2(240f, 76f), FontStyles.Normal, 1f);
        }

        // Classement : top 10
        const int rows = HuntLeaderboard.DisplayedCount;
        NewText("Board Title", g, "TOP 10", 26f, Muted, new Vector2(0f, 128f), new Vector2(500f, 32f), FontStyles.Normal, 10f);
        rowBackgrounds = new Image[rows];
        rowRanks = new TMP_Text[rows];
        rowInitials = new TMP_Text[rows];
        rowScores = new TMP_Text[rows];
        for (int i = 0; i < rows; i++)
        {
            float y = 84f - i * 58f;
            rowBackgrounds[i] = NewImage("Row", g, roundedSprite, Card, new Vector2(760f, 52f), new Vector2(0f, y), true);
            rowRanks[i] = NewText("Rank", g, "", 30f, Foam, new Vector2(-300f, y), new Vector2(100f, 52f), FontStyles.Normal, 0f);
            rowRanks[i].alignment = TextAlignmentOptions.Left;
            rowInitials[i] = NewText("Initials", g, "", 30f, Foam, new Vector2(-50f, y), new Vector2(200f, 52f), FontStyles.Bold, 6f);
            rowScores[i] = NewText("Row Score", g, "", 30f, Foam, new Vector2(230f, y), new Vector2(260f, 52f), FontStyles.Normal, 0f);
            rowScores[i].alignment = TextAlignmentOptions.Right;
        }
    }

    private void BuildPrompt()
    {
        prompt = NewRect("Prompt", content, new Vector2(0f, -262f), new Vector2(800f, 76f));
        promptImage = prompt.gameObject.AddComponent<Image>();
        promptImage.sprite = roundedSprite;
        promptImage.type = Image.Type.Sliced;
        promptImage.color = new Color(0.1f, 0.62f, 0.78f, 1f);
        promptImage.raycastTarget = false;
        TMP_Text label = promptLabel = NewText("Prompt Text", prompt, "APPUYEZ SUR UNE GÂCHETTE POUR PLONGER", 34f, Color.white,
                                 Vector2.zero, new Vector2(760f, 66f), FontStyles.Bold, 2f);
        label.enableAutoSizing = true;
        label.fontSizeMin = 20f;
        label.fontSizeMax = 34f;
    }

    private void BuildBubbles()
    {
        const int count = 14;
        bubbles = new RectTransform[count];
        bubbleSpeed = new float[count];
        bubblePhase = new float[count];
        Random.State saved = Random.state;
        Random.InitState(7);
        for (int i = 0; i < count; i++)
        {
            float size = Random.Range(8f, 30f);
            Vector2 pos = new Vector2(Random.Range(-470f, 470f), Random.Range(-Height * 0.5f, Height * 0.5f));
            Image bubble = NewImage("Bubble", content, dotSprite,
                                    new Color(Foam.r, Foam.g, Foam.b, Random.Range(0.12f, 0.3f)), Vector2.one * size, pos, false);
            bubbles[i] = bubble.rectTransform;
            bubbleSpeed[i] = Random.Range(25f, 70f);
            bubblePhase[i] = Random.Range(0f, 6.28f);
        }

        Random.state = saved;
    }

    internal static RectTransform NewRect(string name, Transform parent, Vector2 position, Vector2 size)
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

    internal static Image NewImage(string name, Transform parent, Sprite sprite, Color color, Vector2 size, Vector2 position, bool sliced)
    {
        RectTransform rect = NewRect(name, parent, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private TMP_Text NewText(string name, Transform parent, string text, float size, Color color, Vector2 position,
                             Vector2 box, FontStyles style, float spacing) =>
        NewText(font, name, parent, text, size, color, position, box, style, spacing);

    internal static TMP_Text NewText(TMP_FontAsset font, string name, Transform parent, string text, float size, Color color,
                                     Vector2 position, Vector2 box, FontStyles style, float spacing)
    {
        RectTransform rect = NewRect(name, parent, position, box);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null)
        {
            label.font = font;
        }

        label.text = Loc.Tr(text);
        label.fontSize = size;
        label.color = color;
        label.fontStyle = style;
        label.characterSpacing = spacing;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        return label;
    }

    // ---------- Sprites générés ----------

    internal static void EnsureSprites()
    {
        if (roundedSprite != null && ringsSprite != null && sweepSprite != null && glowSprite != null && dotSprite != null && triangleSprite != null)
        {
            return;
        }

        roundedSprite = MakeRounded(64, 28f);
        dotSprite = MakeDot(64);
        triangleSprite = MakeTriangle(64);
        glowSprite = MakeGlow(128);
        ringsSprite = MakeRings(512);
        sweepSprite = MakeSweep(512);
    }

    private static Sprite ToSprite(Texture2D texture, Vector4 border = default)
    {
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0,
                             SpriteMeshType.FullRect, border);
    }

    private static Sprite MakeRounded(int size, float radius)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(Mathf.Abs(x + 0.5f - half), Mathf.Abs(y + 0.5f - half)) - Vector2.one * (half - radius);
                float d = Vector2.Max(p, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(p.x, p.y), 0f) - radius;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
            }
        }

        tex.SetPixels32(pixels);
        return ToSprite(tex, new Vector4(radius, radius, radius, radius));
    }

    private static Sprite MakeDot(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude - (half - 1f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
            }
        }

        tex.SetPixels32(pixels);
        return ToSprite(tex);
    }

    private static Sprite MakeTriangle(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];
        const int samples = 3;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int inside = 0;
                for (int sy = 0; sy < samples; sy++)
                {
                    for (int sx = 0; sx < samples; sx++)
                    {
                        float u = (x + (sx + 0.5f) / samples) / size;
                        float v = (y + (sy + 0.5f) / samples) / size;
                        if (v > 0.08f && v < 0.92f && Mathf.Abs(u - 0.5f) < (0.92f - v) * 0.5f / 0.84f)
                        {
                            inside++;
                        }
                    }
                }

                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * inside / (samples * samples)));
            }
        }

        tex.SetPixels32(pixels);
        return ToSprite(tex);
    }

    private static Sprite MakeGlow(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float r = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half;
                float a = Mathf.Pow(1f - Mathf.Clamp01(r), 2f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(pixels);
        return ToSprite(tex);
    }

    // Cercles concentriques et réticule, comme un écran de sonar
    private static Sprite MakeRings(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float r = new Vector2(dx, dy).magnitude;
                float a = 0f;
                for (int ring = 1; ring <= 3; ring++)
                {
                    a = Mathf.Max(a, 1f - Mathf.Abs(r - half * (ring / 3f) + (ring == 3 ? 2f : 0f)) / 2f);
                }

                if (r < half)
                {
                    a = Mathf.Max(a, 1f - Mathf.Min(Mathf.Abs(dx), Mathf.Abs(dy)) / 1.5f);
                }
                else
                {
                    a = Mathf.Min(a, 1f - (r - half));
                }

                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        }

        tex.SetPixels32(pixels);
        return ToSprite(tex);
    }

    // Secteur de balayage : arête franche en haut, qui s'estompe dans le sens antihoraire sur 75° (il tourne dans le sens horaire)
    private static Sprite MakeSweep(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;
        const float arc = 75f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float a = 0f;
                if (new Vector2(dx, dy).magnitude < half - 1f)
                {
                    float behind = Mathf.Repeat(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg - 90f, 360f); // 0 sur l'arête, croît dans le sens antihoraire
                    if (behind < arc)
                    {
                        a = Mathf.Pow(1f - behind / arc, 2f);
                    }
                }

                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(pixels);
        return ToSprite(tex);
    }
}
