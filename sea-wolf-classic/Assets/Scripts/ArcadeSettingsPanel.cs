using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using SeaWolf.Voice;

/// <summary>
/// Panneau des paramètres de la borne : volume global, volume de la musique, langue et adresse de l'agent vocal.
/// Joystick haut / bas pour choisir une ligne, gauche / droite pour régler, gâchette ou A pour valider,
/// B / Y / Menu pour revenir au carrousel ; grip droit maintenu pour parler. Clic souris sur les flèches, la langue et « Retour » dans l'éditeur.
/// Le volume est appliqué immédiatement à toute la borne (voir ArcadeSettings) et un bip court est joué au nouveau niveau.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class ArcadeSettingsPanel : MonoBehaviour
{
    // Même ordre que les tuiles de la fiche « Paramètres » du carrousel (GameCarouselCard)
    private enum Row
    {
        Volume,
        Music,
        Language,
        Agent,
        Back
    }

    [Header("Lignes de la scène : volume, langue, retour (agent ajouté au lancement)")]
    [SerializeField] private Image[] rowBackgrounds = new Image[3];
    [SerializeField] private TextMeshProUGUI[] rowLabels = new TextMeshProUGUI[3];

    [Header("Volume")]
    [SerializeField] private Image[] volumeSegments;
    [SerializeField] private TextMeshProUGUI volumeValueLabel;
    [SerializeField] private Button volumeDownButton;
    [SerializeField] private Button volumeUpButton;

    [Tooltip("Source qui joue le bip de volume à chaque cran (son clip est remplacé par le bip généré)")]
    [SerializeField] private AudioSource previewSound;

    // Bip généré : la8 (880 Hz) pendant 0,12 s, au niveau moyen des sons des jeux
    private const float BeepFrequency = 880f;
    private const float BeepDuration = 0.12f;
    private const float BeepAmplitude = 0.25f;
    private static AudioClip beepClip;

    [Header("Langue")]
    [SerializeField] private Image frenchSegment;
    [SerializeField] private Image englishSegment;
    [SerializeField] private TextMeshProUGUI frenchLabel;
    [SerializeField] private TextMeshProUGUI englishLabel;

    [Header("Retour")]
    [SerializeField] private Button backButton;

    [Header("Couleurs")]
    [SerializeField] private Color rowColor = new Color(0f, 0f, 0f, 0f);
    [SerializeField] private Color selectedRowColor = new Color(0.05f, 0.2f, 0.22f, 1f);
    [SerializeField] private Color labelColor = new Color(0.7f, 0.85f, 0.85f, 1f);
    [SerializeField] private Color selectedLabelColor = new Color(0.45f, 1f, 0.9f, 1f);
    [SerializeField] private Color onColor = new Color(0.45f, 1f, 0.9f, 1f);
    [SerializeField] private Color offColor = new Color(0.1f, 0.27f, 0.29f, 1f);
    [SerializeField] private Color onTextColor = new Color(0.02f, 0.06f, 0.07f, 1f);
    [SerializeField] private Color offTextColor = new Color(0.7f, 0.85f, 0.85f, 1f);

    [Header("Entrées (sans binding : bindings par défaut de la borne)")]
    [SerializeField] private InputAction navigateAction = new InputAction("Navigate", InputActionType.Value, expectedControlType: "Vector2");
    [SerializeField] private InputAction confirmAction = new InputAction("Confirm", InputActionType.Button);
    [SerializeField] private InputAction backAction = new InputAction("Back", InputActionType.Button);

    [Tooltip("Inclinaison du joystick nécessaire pour un cran")]
    [SerializeField, Range(0.2f, 1f)] private float navigateThreshold = 0.6f;

    [Header("Transition")]
    [SerializeField] private float fadeDuration = 0.2f;

    private CanvasGroup group;
    private Row selectedRow;
    private bool isOpen;
    private int openedFrame = -1;
    private bool navigationHeld;
    private Action onClosed;
    private PipecatVoiceConnectionPanel connectionPanel;
    private TextMeshProUGUI agentSummary;
    private int connectionClosedFrame = -1;

    [Header("Mode")]
    [Tooltip("Les réglages se font directement dans la fiche « Paramètres » du carrousel : le panneau ne montre plus " +
             "ses propres lignes, seulement la fenêtre de l'agent vocal quand elle est ouverte")]
    [SerializeField] private bool inlineMode = true;

    public bool IsOpen => isOpen;

    /// <summary>Ligne en cours de réglage (0 volume, 1 musique, 2 langue, 3 agent vocal).</summary>
    public int SelectedRowIndex => (int)selectedRow;

    /// <summary>La fenêtre de configuration de l'agent vocal est affichée.</summary>
    public bool ConnectionOpen => connectionPanel != null && connectionPanel.IsOpen;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        navigateAction = ArcadeInputBindings.OrDefault(navigateAction, () => ArcadeInputBindings.CreateStickAction("Navigate"));
        confirmAction = ArcadeInputBindings.OrDefault(confirmAction, ArcadeInputBindings.CreateConfirmAction);
        backAction = ArcadeInputBindings.OrDefault(backAction, ArcadeInputBindings.CreateExitAction);

        volumeDownButton.onClick.AddListener(() => { Select(Row.Volume); ChangeVolume(-1); });
        volumeUpButton.onClick.AddListener(() => { Select(Row.Volume); ChangeVolume(1); });
        AddClick(frenchSegment, () => { Select(Row.Language); ArcadeSettings.SetLanguage(ArcadeSettings.Language.French); });
        AddClick(englishSegment, () => { Select(Row.Language); ArcadeSettings.SetLanguage(ArcadeSettings.Language.English); });
        backButton.onClick.AddListener(Close);
        CreateAgentSettings();
        ApplyOceanTheme();
        if (inlineMode) HideOwnVisuals();
    }

    // Les lignes et le fond du panneau ne servent plus : seuls la fenêtre de l'agent et la source du bip restent actifs
    private void HideOwnVisuals()
    {
        foreach (Transform child in transform)
        {
            if (connectionPanel != null && child == connectionPanel.transform) continue;
            if (previewSound != null && (child == previewSound.transform || previewSound.transform.IsChildOf(child))) continue;
            child.gameObject.SetActive(false);
        }
    }

    // Habillage marin : cadre et fond arrondis (l'eau animée du menu reste visible à travers), lignes, segments et boutons arrondis
    private void ApplyOceanTheme()
    {
        Transform frameTransform = transform.Find("Frame");
        if (frameTransform != null)
        {
            Image frameImage = OceanUI.Round(frameTransform.GetComponent<Image>(), 54f);
            if (frameImage != null) frameImage.color = OceanUI.Hull;
        }
        Transform background = transform.Find("Background");
        if (background != null)
        {
            Image fill = OceanUI.Round(background.GetComponent<Image>(), 46f);
            if (fill != null) fill.color = new Color(0.01f, 0.07f, 0.14f, 0.82f);
        }

        foreach (Image row in rowBackgrounds) OceanUI.Round(row, 30f);
        foreach (Image segment in volumeSegments) OceanUI.Round(segment, 8f);
        OceanUI.Round(frenchSegment, 28f);
        OceanUI.Round(englishSegment, 28f);
        OceanUI.Round(volumeDownButton.image, 28f);
        OceanUI.Round(volumeUpButton.image, 28f);
        OceanUI.Round(backButton.image, 28f);

        selectedRowColor = new Color(OceanUI.Deep.r, OceanUI.Deep.g, OceanUI.Deep.b, 0.95f);
        onColor = OceanUI.Cyan;
        offColor = OceanUI.Dim;
        selectedLabelColor = OceanUI.Text;
        labelColor = OceanUI.TextDim;
    }

    private void OnEnable()
    {
        navigateAction.Enable();
        confirmAction.Enable();
        backAction.Enable();
        ArcadeSettings.Changed += Refresh;
    }

    private void OnDisable()
    {
        navigateAction.Disable();
        confirmAction.Disable();
        backAction.Disable();
        ArcadeSettings.Changed -= Refresh;
        if (connectionPanel != null) connectionPanel.Close();
    }

    /// <summary>Affiche le panneau ; onClosedCallback est appelé quand le joueur en sort.</summary>
    public void Open(Action onClosedCallback)
    {
        onClosed = onClosedCallback;
        isOpen = true;
        // La pression qui a ouvert le panneau ne doit pas aussi agir dedans
        openedFrame = Time.frameCount;
        navigationHeld = true;
        group.blocksRaycasts = true;
        group.interactable = true;
        Select(Row.Volume);
        Refresh();
    }

    public void Close()
    {
        if (!isOpen) return;
        if (connectionPanel != null) connectionPanel.Close();
        isOpen = false;
        group.blocksRaycasts = false;
        group.interactable = false;

        Action callback = onClosed;
        onClosed = null;
        callback?.Invoke();
    }

    private void Update()
    {
        bool visible = inlineMode ? ConnectionOpen : isOpen;
        group.alpha = Mathf.MoveTowards(group.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeDuration));

        if (!isOpen || Time.frameCount == openedFrame) return;

        if (connectionPanel != null && connectionPanel.IsOpen)
        {
            connectionPanel.HandleInput(navigateAction.ReadValue<Vector2>(),
                confirmAction.WasPressedThisFrame(), backAction.WasPressedThisFrame());
            return;
        }
        if (Time.frameCount == connectionClosedFrame) return;
        RefreshAgentSummary();

        // La navigation est gérée ici : un bouton cliqué ne doit pas rester sélectionné dans l'EventSystem,
        // sinon Entrée / bouton Sud le déclencherait une seconde fois
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        if (backAction.WasPressedThisFrame())
        {
            Close();
            return;
        }

        // Un cran de joystick = une action ; il faut revenir au centre pour la suivante
        Vector2 stick = navigateAction.ReadValue<Vector2>();
        float tilt = Mathf.Max(Mathf.Abs(stick.x), Mathf.Abs(stick.y));
        if (!navigationHeld && tilt >= navigateThreshold)
        {
            navigationHeld = true;
            if (Mathf.Abs(stick.y) > Mathf.Abs(stick.x))
            {
                // Haut = ligne précédente
                Select((Row)Mathf.Clamp((int)selectedRow + (stick.y > 0f ? -1 : 1), 0, inlineMode ? (int)Row.Agent : (int)Row.Back));
            }
            else
            {
                Adjust(stick.x > 0f ? 1 : -1);
            }
        }
        else if (navigationHeld && tilt < navigateThreshold * 0.5f)
        {
            navigationHeld = false;
        }

        if (confirmAction.WasPressedThisFrame())
        {
            Validate();
        }
    }

    private void Adjust(int direction)
    {
        switch (selectedRow)
        {
            case Row.Volume:
                ChangeVolume(direction);
                break;
            case Row.Music:
                ChangeMusicVolume(direction);
                break;
            case Row.Language:
                ToggleLanguage();
                break;
        }
    }

    private void Validate()
    {
        switch (selectedRow)
        {
            case Row.Language:
                ToggleLanguage();
                break;
            case Row.Agent:
                OpenAgentSettings();
                break;
            case Row.Back:
                Close();
                break;
        }
    }

    private void CreateAgentSettings()
    {
        // The scene keeps its original volume/language/back references. Insert one row at runtime.
        if (rowBackgrounds.Length != 3 || rowLabels.Length != 3 || rowBackgrounds[2] == null) return;
        var backRect = rowBackgrounds[2].rectTransform;
        var rowObject = new GameObject("AgentConnectionRow", typeof(RectTransform), typeof(Image), typeof(Button));
        rowObject.layer = gameObject.layer;
        var rect = (RectTransform)rowObject.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = backRect.anchorMin;
        rect.anchorMax = backRect.anchorMax;
        rect.pivot = backRect.pivot;
        rect.anchoredPosition = backRect.anchoredPosition;
        rect.sizeDelta = backRect.sizeDelta;
        backRect.anchoredPosition -= new Vector2(0f, backRect.sizeDelta.y + 20f);

        var background = rowObject.GetComponent<Image>();
        background.color = rowColor;
        var button = rowObject.GetComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => { Select(Row.Agent); OpenAgentSettings(); });
        var title = HubUI.CreateText("Agent", rect, 44f, labelColor, 0f, 1f, 40f, TextAlignmentOptions.MidlineLeft);
        agentSummary = HubUI.CreateText("Destination", rect, 38f, labelColor, 0f, 1f, 40f, TextAlignmentOptions.MidlineRight);
        agentSummary.textWrappingMode = TextWrappingModes.NoWrap;
        agentSummary.overflowMode = TextOverflowModes.Ellipsis;
        agentSummary.rectTransform.anchorMin = new Vector2(0.42f, 0f);
        // La musique n'a pas de ligne dans la scène (elle se règle dans la fiche du carrousel) : emplacement vide pour
        // garder les index alignés sur Row
        rowBackgrounds = new[] { rowBackgrounds[0], null, rowBackgrounds[1], background, rowBackgrounds[2] };
        rowLabels = new[] { rowLabels[0], null, rowLabels[1], title, rowLabels[2] };
        connectionPanel = PipecatVoiceConnectionPanel.Create((RectTransform)transform);
        RefreshAgentSummary();
    }

    private void OpenAgentSettings()
    {
        if (connectionPanel == null || connectionPanel.IsOpen) return;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        connectionPanel.Open(() => {
            connectionClosedFrame = Time.frameCount;
            navigationHeld = true;
            RefreshAgentSummary();
        });
    }

    private void RefreshAgentSummary()
    {
        if (agentSummary == null) return;
        bool english = ArcadeSettings.CurrentLanguage == ArcadeSettings.Language.English;
        rowLabels[(int)Row.Agent].text = english ? "Voice agent" : "Agent vocal";
        agentSummary.text = AgentSummary();
    }

    /// <summary>Destination de l'agent vocal en une ligne, dans la langue courante.</summary>
    public static string AgentSummary()
    {
        bool english = ArcadeSettings.CurrentLanguage == ArcadeSettings.Language.English;
        var config = PipecatVoiceClient.Instance != null ? PipecatVoiceClient.Instance.Config : null;
        return config == null ? (english ? "Configure address" : "Configurer l'adresse")
            : config.connectionMode == PipecatConnectionMode.SameComputer ? (english ? "This computer" : "Cet ordinateur")
            : string.IsNullOrWhiteSpace(config.lanServerAddress) ? (english ? "Set laptop IP" : "Renseigner l'IP du laptop")
            : config.lanServerAddress;
    }

    private void ChangeVolume(int direction)
    {
        ArcadeSettings.SetMasterVolume(ArcadeSettings.MasterVolume + direction * ArcadeSettings.VolumeStep);

        // Bip au nouveau volume (AudioListener.volume s'applique aussi à lui) : son intensité donne le niveau
        if (previewSound != null)
        {
            previewSound.Stop();
            previewSound.loop = false;
            previewSound.clip = Beep();
            previewSound.Play();
        }
    }

    private void ChangeMusicVolume(int direction)
    {
        ArcadeSettings.SetMusicVolume(ArcadeSettings.MusicVolume + direction * ArcadeSettings.VolumeStep);

        // Même bip, joué au niveau de la musique (en plus du volume global)
        if (previewSound != null)
        {
            previewSound.Stop();
            previewSound.PlayOneShot(Beep(), ArcadeSettings.MusicGain);
        }
    }

    private static AudioClip Beep()
    {
        if (beepClip != null) return beepClip;

        const int sampleRate = 44100;
        int count = Mathf.RoundToInt(sampleRate * BeepDuration);
        int fade = sampleRate / 200; // 5 ms d'attaque et de relâche pour éviter les clics
        var samples = new float[count];
        for (int i = 0; i < count; i++)
        {
            float envelope = Mathf.Min(1f, Mathf.Min(i, count - 1 - i) / (float)fade);
            samples[i] = BeepAmplitude * envelope * Mathf.Sin(2f * Mathf.PI * BeepFrequency * i / sampleRate);
        }

        beepClip = AudioClip.Create("VolumeBeep", count, 1, sampleRate, false);
        beepClip.SetData(samples, 0);
        return beepClip;
    }

    private static void ToggleLanguage()
    {
        ArcadeSettings.SetLanguage(ArcadeSettings.CurrentLanguage == ArcadeSettings.Language.French
            ? ArcadeSettings.Language.English
            : ArcadeSettings.Language.French);
    }

    private void Select(Row row)
    {
        selectedRow = row;
        for (int i = 0; i < rowBackgrounds.Length; i++)
        {
            bool selected = i == (int)row;
            if (rowBackgrounds[i] != null) rowBackgrounds[i].color = selected ? selectedRowColor : rowColor;
            if (rowLabels[i] != null) rowLabels[i].color = selected ? selectedLabelColor : labelColor;
        }
    }

    private void Refresh()
    {
        float volume = ArcadeSettings.MasterVolume;
        int litSegments = Mathf.RoundToInt(volume * volumeSegments.Length);
        for (int i = 0; i < volumeSegments.Length; i++)
        {
            volumeSegments[i].color = i < litSegments ? onColor : offColor;
        }
        volumeValueLabel.text = $"{Mathf.RoundToInt(volume * 100f)} %";
        volumeDownButton.interactable = volume > 0f;
        volumeUpButton.interactable = volume < 1f;

        bool french = ArcadeSettings.CurrentLanguage == ArcadeSettings.Language.French;
        frenchSegment.color = french ? onColor : offColor;
        englishSegment.color = french ? offColor : onColor;
        frenchLabel.color = french ? onTextColor : offTextColor;
        englishLabel.color = french ? offTextColor : onTextColor;
        RefreshAgentSummary();
    }

    private static void AddClick(Graphic target, Action action)
    {
        Button button = target.GetComponent<Button>();
        if (button == null) button = target.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => action());
    }
}
