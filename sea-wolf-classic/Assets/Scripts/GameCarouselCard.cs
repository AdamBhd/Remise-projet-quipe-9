using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Carte du carrousel du menu. Pour un jeu, c'est sa fiche descriptive : vignette, titre, règles,
/// schéma des contrôles et record local. Elle sert aussi d'entrée vers les paramètres de la borne.
/// Le carrousel lui indique à chaque image à quel point elle est mise en avant (1 = sélectionnée, au centre ;
/// 0 = voisine, grisée) et sa visibilité (les cartes au-delà des voisines s'effacent derrière la sélection).
/// </summary>
[RequireComponent(typeof(CanvasGroup), typeof(Button))]
public class GameCarouselCard : MonoBehaviour
{
    [Header("Fiche")]
    [SerializeField] private Image frame;
    [SerializeField] private Image thumbnail;
    [SerializeField] private GameObject thumbnailPlaceholder;
    [SerializeField] private TextMeshProUGUI numberLabel;
    [SerializeField] private TextMeshProUGUI titleLabel;
    [SerializeField] private TextMeshProUGUI rulesHeader;
    [SerializeField] private TextMeshProUGUI rulesLabel;
    [SerializeField] private TextMeshProUGUI actionLabel;

    [Header("Record local")]
    [SerializeField] private GameObject recordGroup;
    [SerializeField] private TextMeshProUGUI recordValueLabel;

    [Header("Schéma des contrôles")]
    [SerializeField] private GameObject controlsGroup;
    [Tooltip("Ligne modèle (enfants Key/Label et Action), clonée pour chaque contrôle du jeu")]
    [SerializeField] private RectTransform controlRowTemplate;

    [Tooltip("Voile posé sur toute la carte quand elle n'est pas sélectionnée")]
    [SerializeField] private Image dimOverlay;

    [Header("Couleurs")]
    [SerializeField] private Color frameColor = new Color(0.08f, 0.35f, 0.36f, 1f);
    [SerializeField] private Color focusedFrameColor = new Color(0.45f, 1f, 0.9f, 1f);
    [SerializeField] private Color actionColor = new Color(1f, 0.92f, 0.6f, 1f);
    [SerializeField] private Color lockedColor = new Color(1f, 0.78f, 0.3f, 1f);
    [SerializeField] private Color deniedColor = new Color(1f, 0.35f, 0.3f, 1f);

    [Tooltip("Voile des cartes voisines : un gris presque opaque les éteint nettement")]
    [SerializeField] private Color dimColor = new Color(0.12f, 0.12f, 0.12f, 0.72f);

    [Header("Textes")]
    [SerializeField] private string playText = "GÂCHETTE OU A : JOUER";
    [SerializeField] private string lockedText = "BIENTÔT DISPONIBLE";
    [SerializeField] private string rulesHeaderText = "RÈGLES";
    [SerializeField] private string noRecordText = "—";
    [SerializeField] private string settingsTitle = "PARAMÈTRES";
    [SerializeField] private string settingsHeaderText = "RÉGLAGES DE LA BORNE";
    [SerializeField] private string openSettingsText = "GÂCHETTE OU A : OUVRIR";

    private CanvasGroup group;
    private int cardIndex;
    private bool isAvailable;
    private Action<int> onClicked;
    private Coroutine deniedRoutine;
    private float shownFocus = -1f;
    private float shownVisibility = -1f;
    private GameObject recordPanel;
    private GameObject numberPill;
    private readonly List<(Image image, float alpha)> actionDecor = new List<(Image, float)>();

    public int Index => cardIndex;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        GetComponent<Button>().onClick.AddListener(() => onClicked?.Invoke(cardIndex));
        controlRowTemplate.gameObject.SetActive(false);
        ApplyOceanTheme();
    }

    // Habillage marin : carte aux coins arrondis, eau profonde, cyan sonar et or pour l'action
    private void ApplyOceanTheme()
    {
        frameColor = OceanUI.Dim;
        focusedFrameColor = OceanUI.HullBright;
        actionColor = OceanUI.Gold;
        lockedColor = new Color(1f, 0.7f, 0.3f, 1f);
        openSettingsText = "GÂCHETTE OU A : MODIFIER";
        settingsTitle = "Paramètres"; // comme les titres des jeux : pas tout en majuscules
        actionFontSize = actionLabel.fontSize;

        OceanUI.Round(frame, 54f);
        OceanUI.Round(dimOverlay, 54f);
        Transform background = transform.Find("Background");
        if (background != null)
        {
            Image fill = OceanUI.Round(background.GetComponent<Image>(), 46f);
            if (fill != null) fill.color = new Color(0.01f, 0.08f, 0.15f, 0.95f);
        }

        BuildFicheDesign();

        Image key = controlRowTemplate.Find("Key") != null ? controlRowTemplate.Find("Key").GetComponent<Image>() : null;
        if (key != null)
        {
            OceanUI.Round(key, 14f);
            key.color = new Color(OceanUI.Hull.r, OceanUI.Hull.g, OceanUI.Hull.b, 0.7f);
        }
    }

    // Centre d'un élément dans l'espace local de son parent, repère centré sur le pivot
    private static Vector2 CenterOf(RectTransform target) => (Vector2)target.localPosition + target.rect.center;

    // Élément décoratif centré sur une position (repère du parent), rangé juste derrière « before »
    private Image Decor(RectTransform parent, string name, Sprite sprite, Color color, Vector2 size, Vector2 center, float radius, Transform before)
    {
        Image image = OceanUI.NewImage(parent, name, sprite, color, size, center - parent.rect.center);
        if (radius > 0f) OceanUI.Round(image, radius);
        if (before != null) image.transform.SetSiblingIndex(before.GetSiblingIndex());
        return image;
    }

    // Positionne un élément ancré en haut à gauche de son parent (unités du Canvas, y négatif vers le bas)
    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    // Disposition de la fiche : titre en haut ; vignette large à gauche ; règles et record à droite ; contrôles en bandeau
    // sur deux colonnes sous la vignette ; action en bas
    private void ArrangeLayout()
    {
        Place(titleLabel.rectTransform, 40f, -24f, 1000f, 84f);

        Transform thumbBackdrop = transform.Find("ThumbnailBackdrop");
        if (thumbBackdrop != null) Place((RectTransform)thumbBackdrop, 40f, -118f, 800f, 450f);

        Place(rulesHeader.rectTransform, 880f, -118f, 580f, 36f);
        Place(rulesLabel.rectTransform, 880f, -162f, 580f, 296f);
        rulesLabel.enableAutoSizing = true;
        rulesLabel.fontSizeMin = 22f;
        rulesLabel.fontSizeMax = 34f;
        rulesLabel.alignment = TextAlignmentOptions.TopLeft;

        // Record : bandeau dont la base est alignée sur celle de la vignette
        var recordRect = (RectTransform)recordGroup.transform;
        Place(recordRect, 880f, -468f, 580f, 100f);
        Transform recordLabel = recordGroup.transform.Find("Label");
        if (recordLabel != null)
        {
            Place((RectTransform)recordLabel, 30f, -32f, 300f, 36f);
            var text = recordLabel.GetComponent<TextMeshProUGUI>();
            if (text != null)
            {
                text.alignment = TextAlignmentOptions.MidlineLeft;
                text.enableAutoSizing = true;
                text.fontSizeMin = 18f;
                text.fontSizeMax = 32f;
            }
        }
        recordValueLabel.enableAutoSizing = true;
        recordValueLabel.fontSizeMin = 30f;
        recordValueLabel.fontSizeMax = 72f;
        recordValueLabel.alignment = TextAlignmentOptions.MidlineRight;
        Place(recordValueLabel.rectTransform, 300f, -6f, 250f, 88f);

        // Contrôles : deux colonnes sous la vignette
        var controlsRect = (RectTransform)controlsGroup.transform;
        Place(controlsRect, 40f, -596f, 1420f, 170f);
        Transform header = controlsGroup.transform.Find("Header");
        if (header != null) Place((RectTransform)header, 0f, 0f, 1420f, 36f);
        var list = (RectTransform)controlRowTemplate.parent;
        Place(list, 0f, -48f, 1420f, 124f);
        VerticalLayoutGroup vertical = list.GetComponent<VerticalLayoutGroup>();
        if (vertical != null) DestroyImmediate(vertical);
        if (list.GetComponent<GridLayoutGroup>() == null)
        {
            var grid = list.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(700f, 56f);
            grid.spacing = new Vector2(20f, 12f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperLeft;
        }

        Transform divider = transform.Find("Divider");
        if (divider != null) Place((RectTransform)divider, 40f, -778f, 1420f, 3f);
    }

    // Fiche de jeu : fond en eau profonde éclairée par le haut, vignette en hublot, bandeaux de titre, pastille de numéro,
    // encart du record et bouton d'action en pilule dorée
    private void BuildFicheDesign()
    {
        ArrangeLayout();
        var card = (RectTransform)transform;

        Transform background = transform.Find("Background");
        if (background != null)
        {
            var bgRect = (RectTransform)background;
            background.GetComponent<Image>().color = OceanUI.Abyss;
            background.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            OceanUI.NewImage(bgRect, "Lumière", OceanUI.Gradient, new Color(OceanUI.Shallow.r, OceanUI.Shallow.g, OceanUI.Shallow.b, 0.5f),
                new Vector2(0f, 0.3f), Vector2.one, Vector2.zero, Vector2.zero);
            OceanUI.NewImage(bgRect, "Lueur", OceanUI.Glow, new Color(OceanUI.HullBright.r, OceanUI.HullBright.g, OceanUI.HullBright.b, 0.28f),
                new Vector2(0.3f, -0.3f), new Vector2(1.15f, 0.7f), Vector2.zero, Vector2.zero);
        }

        // Numéro du jeu dans une pastille : texte centré, pastille centrée sur la même zone
        numberLabel.alignment = TextAlignmentOptions.Midline;
        numberPill = Decor(card, "Pastille numéro", OceanUI.Rounded, new Color(OceanUI.Deep.r, OceanUI.Deep.g, OceanUI.Deep.b, 0.95f),
            new Vector2(numberLabel.rectTransform.rect.width, 62f), CenterOf(numberLabel.rectTransform), 31f, numberLabel.transform).gameObject;

        // Vignette dans un hublot arrondi au liseré bleu océan
        Transform thumbBackdrop = transform.Find("ThumbnailBackdrop");
        if (thumbBackdrop != null)
        {
            var thumbRect = (RectTransform)thumbBackdrop;
            Decor(card, "Hublot", OceanUI.Rounded, OceanUI.Hull, thumbRect.rect.size + new Vector2(14f, 14f), CenterOf(thumbRect), 38f, thumbBackdrop);
            Image backdropImage = OceanUI.Round(thumbBackdrop.GetComponent<Image>(), 30f);
            backdropImage.color = new Color(0.01f, 0.06f, 0.12f, 1f);
            thumbBackdrop.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        }

        // Barres d'accent devant les intertitres
        AccentBar(card, rulesHeader.rectTransform);
        if (controlsGroup != null)
        {
            Transform header = controlsGroup.transform.Find("Header");
            if (header != null) AccentBar((RectTransform)controlsGroup.transform, (RectTransform)header);
        }

        // Record local dans un bandeau
        var recordRect = (RectTransform)recordGroup.transform;
        recordPanel = Decor(card, "Encart record", OceanUI.Rounded, new Color(OceanUI.Deep.r, OceanUI.Deep.g, OceanUI.Deep.b, 0.7f),
            recordRect.rect.size, CenterOf(recordRect), 28f, recordGroup.transform).gameObject;

        // Action : pilule au liseré doré
        var actionRect = actionLabel.rectTransform;
        Vector2 actionCenter = CenterOf(actionRect);
        Image ring = Decor(card, "Action liseré", OceanUI.Rounded, new Color(OceanUI.Gold.r, OceanUI.Gold.g, OceanUI.Gold.b, 0.8f),
            new Vector2(800f, 80f), actionCenter, 40f, actionLabel.transform);
        Image fill = Decor(card, "Action fond", OceanUI.Rounded, new Color(OceanUI.Abyss.r, OceanUI.Abyss.g, OceanUI.Abyss.b, 1f),
            new Vector2(792f, 72f), actionCenter, 36f, actionLabel.transform);
        actionDecor.Add((ring, 0.8f));
        actionDecor.Add((fill, 1f));

        Transform divider = transform.Find("Divider");
        if (divider != null) divider.GetComponent<Image>().color = new Color(OceanUI.Hull.r, OceanUI.Hull.g, OceanUI.Hull.b, 0.9f);

        BuildSettingsDashboard(card);
    }

    // ---------- Tableau de bord de la carte « Paramètres » ----------

    // Tuiles dans l'ordre des lignes du panneau des paramètres (ArcadeSettingsPanel.Row)
    private const int AgentTile = 3;

    private GameObject dashboard;
    private readonly List<Image> volumeSegments = new List<Image>();
    private readonly List<Image> musicSegments = new List<Image>();
    private TextMeshProUGUI volumeValue, musicValue, volumeTitle, musicTitle;
    private TextMeshProUGUI languageTitle, agentTitle, agentName, agentState;
    private TextMeshProUGUI frenchText, englishText;
    private Image frenchPill, englishPill, agentDot;
    private float nextDashboardRefresh;
    private readonly List<Image> tiles = new List<Image>();
    private Image agentHintBadge;
    private TextMeshProUGUI agentHintKey, agentHintText;
    private bool editing;
    private int editRow = -1;
    private float actionFontSize;
    private static readonly Color TileColor = new Color(0.02f, 0.18f, 0.28f, 0.7f);

    private Image Box(RectTransform parent, string name, Color color, float x, float y, float width, float height, float radius)
    {
        Image image = OceanUI.NewImage(parent, name, OceanUI.Rounded, color, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Place(image.rectTransform, x, y, width, height);
        OceanUI.Round(image, radius);
        return image;
    }

    private TextMeshProUGUI Label(RectTransform parent, string name, float size, Color color, TextAlignmentOptions alignment,
        float x, float y, float width, float height, bool bold = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.layer = gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        Place(rect, x, y, width, height);
        var text = go.GetComponent<TextMeshProUGUI>();
        text.font = titleLabel.font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.characterSpacing = bold ? 3f : 0f;
        if (bold) text.fontStyle = FontStyles.Bold;
        text.raycastTarget = false;
        return text;
    }

    // Tuile de volume compacte : titre et valeur sur une ligne, barre de 10 segments dessous (haut de la tuile en « top »)
    private void VolumeTile(RectTransform root, string name, float top, List<Image> segments,
        out TextMeshProUGUI title, out TextMeshProUGUI value)
    {
        tiles.Add(Box(root, name + " fond", TileColor, 880f, top, 580f, 126f, 28f));
        title = Label(root, name + " titre", 28f, OceanUI.TextDim, TextAlignmentOptions.MidlineLeft, 912f, top - 14f, 340f, 36f, true);
        value = Label(root, name + " valeur", 44f, OceanUI.Gold, TextAlignmentOptions.MidlineRight, 1250f, top - 8f, 180f, 48f, true);
        for (int i = 0; i < 10; i++)
        {
            segments.Add(Box(root, "Segment", OceanUI.Dim, 912f + i * 53f, top - 60f, 40f, 50f, 10f));
        }
    }

    // Volume général et musique (barres graduées), langue (deux pastilles) et agent vocal (adresse et état) : occupe la
    // place du texte de résumé
    private void BuildSettingsDashboard(RectTransform card)
    {
        var container = new GameObject("Tableau réglages", typeof(RectTransform));
        container.layer = gameObject.layer;
        var root = (RectTransform)container.transform;
        root.SetParent(card, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        root.SetSiblingIndex(actionDecor[0].image.transform.GetSiblingIndex());
        dashboard = container;

        Color tile = TileColor;
        Color dim = OceanUI.TextDim;

        // Volume général et musique : trois tuiles de 126 entre le haut de la vignette (-162) et sa base (-568)
        VolumeTile(root, "Volume", -162f, volumeSegments, out volumeTitle, out volumeValue);
        VolumeTile(root, "Musique", -302f, musicSegments, out musicTitle, out musicValue);

        // Langue
        tiles.Add(Box(root, "Langue fond", tile, 880f, -442f, 580f, 126f, 28f));
        languageTitle = Label(root, "Langue titre", 28f, dim, TextAlignmentOptions.MidlineLeft, 912f, -456f, 380f, 36f, true);
        frenchPill = Box(root, "Pastille FR", OceanUI.Dim, 912f, -498f, 255f, 56f, 28f);
        englishPill = Box(root, "Pastille EN", OceanUI.Dim, 1185f, -498f, 255f, 56f, 28f);
        frenchText = Label(root, "FR", 30f, dim, TextAlignmentOptions.Midline, 912f, -498f, 255f, 56f, true);
        frenchText.text = ArcadeSettings.LanguageName(ArcadeSettings.Language.French).ToUpperInvariant();
        englishText = Label(root, "EN", 30f, dim, TextAlignmentOptions.Midline, 1185f, -498f, 255f, 56f, true);
        englishText.text = ArcadeSettings.LanguageName(ArcadeSettings.Language.English).ToUpperInvariant();

        // Agent vocal, en bandeau sous la vignette
        tiles.Add(Box(root, "Agent fond", tile, 40f, -596f, 1420f, 170f, 28f));
        agentTitle = Label(root, "Agent titre", 28f, dim, TextAlignmentOptions.MidlineLeft, 80f, -620f, 600f, 36f, true);
        agentName = Label(root, "Agent adresse", 54f, OceanUI.Text, TextAlignmentOptions.MidlineLeft, 80f, -676f, 800f, 70f);
        agentDot = Box(root, "Agent point", OceanUI.Dim, 1000f, -690f, 36f, 36f, 18f);
        agentState = Label(root, "Agent état", 38f, OceanUI.Text, TextAlignmentOptions.MidlineLeft, 1056f, -682f, 380f, 52f, true);
        agentState.enableAutoSizing = true;
        agentState.fontSizeMin = 26f;
        agentState.fontSizeMax = 38f;

        // Indicateur : la touche A permet de modifier l'adresse IP de l'agent vocal
        agentHintBadge = Box(root, "Touche A fond", OceanUI.Gold, 1000f, -618f, 44f, 44f, 22f);
        agentHintKey = Label(root, "Touche A", 28f, OceanUI.Abyss, TextAlignmentOptions.Midline, 1000f, -618f, 44f, 44f, true);
        agentHintKey.text = "A";
        agentHintText = Label(root, "Aide adresse", 26f, OceanUI.Text, TextAlignmentOptions.MidlineLeft, 1056f, -618f, 380f, 44f, true);
        SetAgentHintAlpha(0.55f);

        container.SetActive(false);
    }

    /// <summary>Carte « Paramètres » : réglage en cours dans la fiche (tuile choisie surlignée, aide de navigation dans l'action).</summary>
    public void SetEditState(bool isEditing, int row)
    {
        if (isEditing == editing && row == editRow) return;
        editing = isEditing;
        editRow = row;

        for (int i = 0; i < tiles.Count; i++)
        {
            bool selected = editing && i == editRow;
            tiles[i].color = selected ? new Color(OceanUI.Hull.r, OceanUI.Hull.g, OceanUI.Hull.b, 0.95f) : TileColor;
        }

        actionLabel.enableAutoSizing = true;
        actionLabel.fontSizeMax = actionFontSize;
        actionLabel.fontSizeMin = 26f;
        UpdateSettingsAction();
        SetAgentHintAlpha(editing && editRow == AgentTile ? 1f : 0.55f);
        RefreshDashboard();
    }

    // Texte de l'action de la fiche Paramètres (aide de navigation pendant les réglages), dans la langue courante
    private void UpdateSettingsAction()
    {
        string text = editing
            ? Loc.T("▲ ▼ CHOISIR     ◄ ► RÉGLER     B : TERMINER", "▲ ▼ SELECT     ◄ ► ADJUST     B: DONE")
            : Loc.Tr(openSettingsText);
        if (actionLabel.text == text) return;
        actionLabel.text = text;
        FitActionPill();
    }

    private void SetAgentHintAlpha(float alpha)
    {
        if (agentHintBadge == null) return;
        Color badge = agentHintBadge.color; badge.a = alpha; agentHintBadge.color = badge;
        Color key = agentHintKey.color; key.a = alpha; agentHintKey.color = key;
        Color text = agentHintText.color; text.a = alpha; agentHintText.color = text;
    }

    // La pilule dorée s'ajuste à la largeur du texte (longue aide de navigation pendant les réglages)
    private void FitActionPill()
    {
        if (actionDecor.Count < 2) return;
        float width = 800f;
        if (editing)
        {
            actionLabel.ForceMeshUpdate();
            width = Mathf.Clamp(actionLabel.GetPreferredValues(actionLabel.text).x + 120f, 800f, 1380f);
        }
        actionDecor[0].image.rectTransform.sizeDelta = new Vector2(width, 80f);
        actionDecor[1].image.rectTransform.sizeDelta = new Vector2(width - 8f, 72f);
    }

    private static string AgentStateText(SeaWolf.Voice.VoiceConnectionState state)
    {
        switch (state)
        {
            case SeaWolf.Voice.VoiceConnectionState.Ready: return Loc.Tr("CONNECTÉ");
            case SeaWolf.Voice.VoiceConnectionState.WaitingForAgent: return Loc.Tr("PRÉPARATION…");
            case SeaWolf.Voice.VoiceConnectionState.Reconnecting: return Loc.Tr("RECONNEXION…");
            case SeaWolf.Voice.VoiceConnectionState.Connecting:
            case SeaWolf.Voice.VoiceConnectionState.Negotiating: return Loc.Tr("CONNEXION…");
            case SeaWolf.Voice.VoiceConnectionState.Unconfigured: return Loc.Tr("NON CONFIGURÉ");
            default: return Loc.Tr("DÉCONNECTÉ");
        }
    }

    private void RefreshDashboard()
    {
        if (dashboard == null || !dashboard.activeInHierarchy) return;

        UpdateSettingsAction();
        volumeTitle.text = Loc.T("VOLUME GÉNÉRAL", "MAIN VOLUME");
        ShowLevel(volumeSegments, volumeValue, ArcadeSettings.MasterVolume);
        musicTitle.text = Loc.T("MUSIQUE", "MUSIC");
        ShowLevel(musicSegments, musicValue, ArcadeSettings.MusicVolume);

        bool french = ArcadeSettings.CurrentLanguage == ArcadeSettings.Language.French;
        languageTitle.text = Loc.T("LANGUE", "LANGUAGE");
        frenchPill.color = french ? OceanUI.HullBright : OceanUI.Dim;
        englishPill.color = french ? OceanUI.Dim : OceanUI.HullBright;
        frenchText.color = french ? OceanUI.Text : OceanUI.TextDim;
        englishText.color = french ? OceanUI.TextDim : OceanUI.Text;

        agentTitle.text = Loc.T("AGENT VOCAL", "VOICE AGENT");
        agentHintText.text = Loc.T("MODIFIER L'ADRESSE IP", "EDIT THE IP ADDRESS");
        agentName.text = ArcadeSettingsPanel.AgentSummary();
        RefreshAgentStatus();
    }

    private static void ShowLevel(List<Image> segments, TextMeshProUGUI value, float volume)
    {
        int lit = Mathf.RoundToInt(volume * segments.Count);
        for (int i = 0; i < segments.Count; i++) segments[i].color = i < lit ? OceanUI.HullBright : OceanUI.Dim;
        value.text = $"{Mathf.RoundToInt(volume * 100f)} %";
    }

    private void RefreshAgentStatus()
    {
        var client = SeaWolf.Voice.PipecatVoiceClient.Instance;
        var state = client != null ? client.State : SeaWolf.Voice.VoiceConnectionState.Connecting;
        if (!SeaWolf.Voice.PipecatVoiceGlyph.TryGetLanguageStatus(client, out string text, out Color color))
        {
            text = AgentStateText(state);
            color = SeaWolf.Voice.PipecatVoiceGlyph.ConnectionColor(state);
        }
        agentState.text = text;
        agentDot.color = color;
    }

    private void OnEnable() => ArcadeSettings.Changed += RefreshDashboard;

    private void OnDisable() => ArcadeSettings.Changed -= RefreshDashboard;

    private void Update()
    {
        if (dashboard == null || !dashboard.activeInHierarchy) return;
        if (Time.unscaledTime < nextDashboardRefresh)
        {
            RefreshAgentStatus();
            return;
        }
        nextDashboardRefresh = Time.unscaledTime + 0.5f;
        RefreshDashboard();
    }

    private void AccentBar(RectTransform parent, RectTransform header)
    {
        float left = header.localPosition.x + header.rect.xMin;
        Vector2 center = new Vector2(left - 20f, header.localPosition.y + header.rect.center.y);
        Decor(parent, "Barre", OceanUI.Rounded, OceanUI.HullBright, new Vector2(8f, 30f), center, 4f, header);
    }

    /// <summary>Fiche descriptive d'un jeu du catalogue.</summary>
    public void Setup(int index, int count, GameEntry game, Action<int> clickedCallback)
    {
        cardIndex = index;
        onClicked = clickedCallback;
        isAvailable = game != null && game.IsPlayable;

        numberLabel.text = $"{index + 1:00} / {count:00}";
        if (numberPill != null) numberPill.SetActive(true);
        if (dashboard != null) dashboard.SetActive(false);
        rulesLabel.gameObject.SetActive(true);
        titleLabel.text = game != null ? game.gameTitle : "---";
        rulesHeader.text = Loc.Tr(rulesHeaderText);
        rulesLabel.text = game != null ? Loc.Tr(game.description) : string.Empty;
        actionLabel.text = Loc.Tr(isAvailable ? playText : lockedText);
        actionLabel.color = isAvailable ? actionColor : lockedColor;
        SetThumbnail(game != null ? game.gameThumbnail : null);

        recordGroup.SetActive(true);
        if (recordPanel != null) recordPanel.SetActive(true);
        recordValueLabel.text = game != null && game.HasHighScore ? game.HighScore.ToString("D4") : noRecordText;

        GameEntry.ControlHint[] controls = game != null ? game.controls : null;
        bool hasControls = controls != null && controls.Length > 0;
        controlsGroup.SetActive(hasControls);
        if (hasControls)
        {
            foreach (GameEntry.ControlHint control in controls)
            {
                RectTransform row = Instantiate(controlRowTemplate, controlRowTemplate.parent);
                row.gameObject.SetActive(true);
                row.Find("Key/Label").GetComponent<TextMeshProUGUI>().text = Loc.Tr(control.input);
                row.Find("Action").GetComponent<TextMeshProUGUI>().text = Loc.Tr(control.action);
            }
        }
    }

    /// <summary>Entrée du carrousel menant aux paramètres de la borne.</summary>
    public void SetupSettings(int index, Sprite icon, string summary, Action<int> clickedCallback)
    {
        cardIndex = index;
        onClicked = clickedCallback;
        isAvailable = true;

        numberLabel.text = string.Empty;
        if (numberPill != null) numberPill.SetActive(false);
        if (dashboard != null) dashboard.SetActive(true);
        rulesLabel.gameObject.SetActive(false);
        titleLabel.text = Loc.Tr(settingsTitle);
        rulesHeader.text = Loc.Tr(settingsHeaderText);
        rulesLabel.text = summary;
        actionLabel.text = Loc.Tr(openSettingsText);
        actionLabel.color = actionColor;
        SetThumbnail(icon);
        thumbnail.color = new Color(0.72f, 0.75f, 0.78f, 1f); // engrenage gris

        recordGroup.SetActive(false);
        if (recordPanel != null) recordPanel.SetActive(false);
        controlsGroup.SetActive(false);
    }

    /// <summary>Met à jour le résumé affiché sous le titre (réglages courants pour la carte des paramètres).</summary>
    public void SetSummary(string summary)
    {
        rulesLabel.text = summary;
        RefreshDashboard();
    }

    /// <param name="focus">1 : carte sélectionnée, au centre ; 0 : carte voisine, grisée</param>
    /// <param name="visibility">1 : visible ; 0 : effacée</param>
    public void SetPresentation(float focus, float visibility)
    {
        // Pas de reconstruction du Canvas tant que rien ne change
        if (Mathf.Abs(focus - shownFocus) < 0.002f && Mathf.Abs(visibility - shownVisibility) < 0.002f) return;
        shownFocus = focus;
        shownVisibility = visibility;

        frame.color = Color.Lerp(frameColor, focusedFrameColor, focus);
        dimOverlay.color = new Color(dimColor.r, dimColor.g, dimColor.b, dimColor.a * (1f - focus));
        dimOverlay.enabled = focus < 0.999f;
        // L'action ne concerne que la carte sélectionnée
        actionLabel.alpha = focus;
        foreach ((Image image, float alpha) in actionDecor)
        {
            Color decor = image.color;
            decor.a = alpha * focus;
            image.color = decor;
        }

        group.alpha = visibility;
        group.blocksRaycasts = visibility > 0.5f;
    }

    /// <summary>Signale qu'un jeu à venir ne peut pas encore être lancé.</summary>
    public void ShowUnavailable()
    {
        if (deniedRoutine != null) StopCoroutine(deniedRoutine);
        deniedRoutine = StartCoroutine(FlashDenied());
    }

    private void SetThumbnail(Sprite sprite)
    {
        thumbnail.sprite = sprite;
        thumbnail.enabled = sprite != null;
        thumbnailPlaceholder.SetActive(sprite == null);
    }

    private IEnumerator FlashDenied()
    {
        Color baseColor = isAvailable ? actionColor : lockedColor;
        for (int i = 0; i < 3; i++)
        {
            SetActionColor(deniedColor);
            yield return new WaitForSecondsRealtime(0.12f);
            SetActionColor(baseColor);
            yield return new WaitForSecondsRealtime(0.12f);
        }
        deniedRoutine = null;
    }

    // Garde la transparence liée à la mise en avant de la carte
    private void SetActionColor(Color color) => actionLabel.color = new Color(color.r, color.g, color.b, Mathf.Clamp01(shownFocus));
}
