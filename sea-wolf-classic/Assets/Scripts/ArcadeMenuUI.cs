using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Menu de sélection des jeux en carrousel horizontal, affiché dans le périscope. Le jeu sélectionné est au centre
/// et occupe l'essentiel du champ de vision ; le précédent et le suivant restent visibles en grisé, en retrait derrière
/// lui à gauche et à droite. La liste boucle : après le dernier jeu, on revient au premier.
/// Joystick gauche / droite pour choisir, gâchette ou A / X pour lancer, clic souris dans l'éditeur.
/// Les emplacements « bientôt » ne se lancent pas. La dernière carte ouvre les paramètres de la borne
/// (volume, langue) ; pendant ce temps, B ferme les paramètres au lieu de revenir à la borne.
/// </summary>
public class ArcadeMenuUI : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("Parent des cartes, dans le Canvas world space (1 unité = 1 mm)")]
    public RectTransform cardContainer;
    public GameCarouselCard cardPrefab;

    [Tooltip("Modèle d'un point de l'indicateur de position, cloné pour chaque jeu")]
    [SerializeField] private Image pageDotTemplate;
    [SerializeField] private Color pageDotColor = new Color(0.08f, 0.35f, 0.36f, 1f);
    [SerializeField] private Color pageDotActiveColor = new Color(0.45f, 1f, 0.9f, 1f);

    [Tooltip("Titre, cartes, points et aide du carrousel : masqués pendant les paramètres")]
    [SerializeField] private CanvasGroup carouselView;

    [Header("Paramètres")]
    [Tooltip("Panneau des paramètres ; sans panneau, le carrousel ne propose que les jeux")]
    [SerializeField] private ArcadeSettingsPanel settingsPanel;
    [SerializeField] private Sprite settingsIcon;

    [Header("Carrousel (unités du Canvas)")]
    [Tooltip("Écart latéral entre la carte sélectionnée et ses voisines")]
    [SerializeField] private float sideOffset = 1550f;

    [Tooltip("Recul des voisines derrière la carte sélectionnée")]
    [SerializeField] private float sideDepth = 1000f;

    [Tooltip("Taille des voisines par rapport à la carte sélectionnée")]
    [SerializeField, Range(0.3f, 1f)] private float sideScale = 0.8f;

    [Tooltip("Rotation des voisines vers le joueur, en degrés")]
    [SerializeField, Range(0f, 90f)] private float sideYaw = 30f;

    [Tooltip("Vitesse du défilement")]
    [SerializeField] private float scrollSharpness = 10f;

    [Header("Entrées")]
    [Tooltip("Choix du jeu : joystick des manettes Quest, stick / croix de manette ou flèches. " +
             "Sans binding, les bindings par défaut sont utilisés.")]
    [SerializeField] private InputAction navigateAction = new InputAction("Navigate", InputActionType.Value, expectedControlType: "Vector2");

    [Tooltip("Lancement du jeu : gâchette ou A / X des manettes Quest, Entrée / Espace ou bouton Sud de la manette. " +
             "Sans binding, les bindings par défaut sont utilisés.")]
    [SerializeField] private InputAction confirmAction = new InputAction("Confirm", InputActionType.Button);

    [Tooltip("Inclinaison du joystick nécessaire pour changer de jeu")]
    [SerializeField, Range(0.2f, 1f)] private float navigateThreshold = 0.6f;

    [Header("Transition")]
    [SerializeField] private float fadeDuration = 0.4f;
    [SerializeField] private float settingsFadeDuration = 0.2f;

    private readonly List<GameCarouselCard> cards = new List<GameCarouselCard>();
    private readonly List<Image> pageDots = new List<Image>();
    private readonly List<(float distance, GameCarouselCard card)> drawOrder = new List<(float, GameCarouselCard)>();
    private static readonly Comparison<(float distance, GameCarouselCard card)> FarthestFirst = (a, b) => b.distance.CompareTo(a.distance);
    private ArcadeGameManager manager;
    private ReturnToArcade returnToArcade;
    private GameCarouselCard settingsCard;
    private int settingsIndex = -1;
    private int settingsClosedFrame = -1;
    // Position non bornée dans la liste : elle boucle, l'indice du jeu est pris modulo le nombre de jeux
    private int targetPosition;
    private float scrollPosition;
    private bool navigationHeld;
    private bool isLaunching;

    private int FocusedIndex => Wrap(targetPosition, cards.Count);

    private bool SettingsOpen => settingsPanel != null && settingsPanel.IsOpen;

    // Le carrousel ne s'efface que devant la fenêtre de l'agent vocal ; les autres réglages se font sur la fiche elle-même
    private bool CarouselHidden => settingsPanel != null && settingsPanel.ConnectionOpen;

    private void Awake()
    {
        returnToArcade = GetComponentInParent<ReturnToArcade>();
        navigateAction = ArcadeInputBindings.OrDefault(navigateAction, () => ArcadeInputBindings.CreateStickAction("Navigate"));
        confirmAction = ArcadeInputBindings.OrDefault(confirmAction, ArcadeInputBindings.CreateConfirmAction);
    }

    private void OnEnable()
    {
        navigateAction.Enable();
        confirmAction.Enable();
    }

    private void OnDisable()
    {
        navigateAction.Disable();
        confirmAction.Disable();
    }

    private void Start()
    {
        manager = ArcadeGameManager.Instance;
        if (manager == null || manager.Catalog == null)
        {
            Debug.LogWarning("ArcadeMenuUI : aucun ArcadeGameManager avec catalogue dans la scène.", this);
            return;
        }

        ApplyOceanTheme();
        BuildCarousel();
        AttachVoiceStatus();

        // Le dernier jeu lancé est au centre à l'ouverture du menu
        targetPosition = Mathf.Max(manager.SelectedIndex, 0);
        scrollPosition = targetPosition;
        ApplyLayout();
        UpdatePageDots();
    }

    private void Update()
    {
        if (cards.Count == 0) return;

        if (carouselView != null)
        {
            carouselView.alpha = Mathf.MoveTowards(carouselView.alpha, CarouselHidden ? 0f : 1f,
                Time.unscaledDeltaTime / Mathf.Max(0.01f, settingsFadeDuration));
        }

        if (settingsCard != null && settingsPanel != null) settingsCard.SetEditState(SettingsOpen, settingsPanel.SelectedRowIndex);

        // Pas d'entrée dans le carrousel pendant les paramètres, ni à l'image où on les quitte
        if (!isLaunching && !SettingsOpen && Time.frameCount != settingsClosedFrame)
        {
            // Un cran de joystick = un jeu ; il faut revenir au centre pour passer au suivant
            float x = navigateAction.ReadValue<Vector2>().x;
            if (!navigationHeld && Mathf.Abs(x) >= navigateThreshold)
            {
                navigationHeld = true;
                MoveBy(x > 0f ? 1 : -1);
            }
            else if (navigationHeld && Mathf.Abs(x) < navigateThreshold * 0.5f)
            {
                navigationHeld = false;
            }

            if (confirmAction.WasPressedThisFrame())
            {
                Launch(FocusedIndex);
            }
        }

        if (scrollPosition != targetPosition)
        {
            scrollPosition = Mathf.Lerp(scrollPosition, targetPosition, 1f - Mathf.Exp(-scrollSharpness * Time.unscaledDeltaTime));
            if (Mathf.Abs(scrollPosition - targetPosition) < 0.001f) scrollPosition = targetPosition;
            ApplyLayout();
        }
    }

    /// <summary>Micro + touche en bas à gauche, état de l'agent SeaWolf en bas à droite, sur la ligne d'aide.</summary>
    private void AttachVoiceStatus()
    {
        if (carouselView == null) return;
        var view = (RectTransform)carouselView.transform;
        float rowY = -545f;
        TMPro.TMP_FontAsset font = null;
        Transform hint = view.Find("Hint");
        if (hint != null && hint.TryGetComponent(out TMPro.TMP_Text hintText))
        {
            rowY = ((RectTransform)hint).anchoredPosition.y;
            font = hintText.font;
        }
        SeaWolf.Voice.PipecatMenuVoiceStatus.Attach(view, rowY, font);
    }

    // Habillage marin : eau profonde animée (bulles, sonar) derrière les cartes, points de pagination ronds
    private void ApplyOceanTheme()
    {
        Canvas canvas = cardContainer.GetComponentInParent<Canvas>();
        if (canvas != null)
        {
            var canvasRect = (RectTransform)canvas.transform;
            // L'écran filme un champ plus large que le canvas : l'eau déborde largement pour le remplir en entier, sans bord noir
            Vector2 overscan = canvasRect.rect.size * 1.5f;
            OceanUI.AddBackdrop(canvasRect, 1f, true, 80, true, overscan);
            DecorateTitleAndHints(canvasRect);
        }

        if (pageDotTemplate != null) OceanUI.Round(pageDotTemplate, 11f);
    }

    // Titre encadré de deux filets qui s'effacent vers les bords, aides de navigation dans une pastille
    private static void DecorateTitleAndHints(RectTransform canvasRect)
    {
        foreach (TMPro.TMP_Text text in canvasRect.GetComponentsInChildren<TMPro.TMP_Text>(true))
        {
            var rect = text.rectTransform;
            Transform parent = rect.parent;
            if (parent == null || !(parent is RectTransform parentRect)) continue;

            bool centered = rect.anchorMin == new Vector2(0.5f, 0.5f) && rect.anchorMax == new Vector2(0.5f, 0.5f);
            if (text.name == "Title" && centered && Mathf.Abs(rect.anchoredPosition.y - 520f) < 1f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    // Dégradé vertical couché : opaque côté titre, transparent vers le bord
                    Image line = OceanUI.NewImage(parentRect, "Filet", OceanUI.Gradient, new Color(OceanUI.HullBright.r, OceanUI.HullBright.g, OceanUI.HullBright.b, 0.9f),
                        new Vector2(4f, 380f), new Vector2(side * 520f, rect.anchoredPosition.y));
                    line.transform.localRotation = Quaternion.Euler(0f, 0f, side * 90f);
                    line.transform.SetSiblingIndex(rect.GetSiblingIndex());
                }
            }
            else if (text.name == "Hint" && centered)
            {
                Image pill = OceanUI.NewImage(parentRect, "Pastille aide", OceanUI.Rounded, new Color(OceanUI.Deep.r, OceanUI.Deep.g, OceanUI.Deep.b, 0.8f),
                    new Vector2(parentRect.rect.width * 1.15f, 62f), new Vector2(0f, rect.anchoredPosition.y));
                OceanUI.Round(pill, 31f);
                pill.transform.SetSiblingIndex(rect.GetSiblingIndex());
            }
        }
    }

    private void BuildCarousel()
    {
        foreach (Transform child in cardContainer)
        {
            Destroy(child.gameObject);
        }
        cards.Clear();

        int gameCount = manager.Catalog.Count;
        for (int i = 0; i < gameCount; i++)
        {
            GameCarouselCard card = Instantiate(cardPrefab, cardContainer);
            card.Setup(i, gameCount, manager.Catalog.Get(i), OnCardClicked);
            cards.Add(card);
        }

        // Dernière carte de la boucle : les paramètres de la borne
        if (settingsPanel != null)
        {
            settingsIndex = cards.Count;
            settingsCard = Instantiate(cardPrefab, cardContainer);
            settingsCard.SetupSettings(settingsIndex, settingsIcon, SettingsSummary(), OnCardClicked);
            cards.Add(settingsCard);
        }

        int count = cards.Count;

        if (pageDotTemplate != null)
        {
            pageDotTemplate.gameObject.SetActive(false);
            for (int i = 0; i < count; i++)
            {
                Image dot = Instantiate(pageDotTemplate, pageDotTemplate.transform.parent);
                dot.gameObject.SetActive(true);
                pageDots.Add(dot);
            }
        }
    }

    private void MoveBy(int step)
    {
        targetPosition += step;
        UpdatePageDots();
    }

    // Clic sur une voisine : elle vient au centre (par le chemin le plus court) ; clic sur la carte centrale : lancement
    private void OnCardClicked(int index)
    {
        // Le clic ne doit pas laisser la carte sélectionnée dans l'EventSystem (Entrée la relancerait)
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        if (isLaunching || SettingsOpen) return;

        if (index == FocusedIndex)
        {
            Launch(index);
            return;
        }

        int count = cards.Count;
        int delta = Wrap(index - FocusedIndex, count);
        if (delta > count / 2) delta -= count;
        MoveBy(delta);
    }

    /// <summary>Place chaque carte selon son écart (continu pendant le défilement) avec la position courante.</summary>
    private void ApplyLayout()
    {
        int count = cards.Count;
        drawOrder.Clear();

        for (int i = 0; i < count; i++)
        {
            // Écart dans [-count/2, count/2[ : la liste boucle, les cartes passent d'un bord à l'autre par l'arrière
            float offset = Mathf.Repeat(i - scrollPosition + count * 0.5f, count) - count * 0.5f;
            float distance = Mathf.Abs(offset);
            float side = Mathf.Sign(offset);
            float toSide = Mathf.Min(distance, 1f);       // 0 au centre, 1 en place de voisine
            float beyond = Mathf.Max(distance - 1f, 0f);   // au-delà des voisines : la carte s'efface vers l'arrière
            float recede = 1f - (1f - toSide) * (1f - toSide); // la carte quittant le centre recule d'abord

            RectTransform rect = (RectTransform)cards[i].transform;
            rect.anchoredPosition3D = new Vector3(
                side * sideOffset * (toSide + 0.5f * beyond),
                0f,
                sideDepth * (recede + beyond));
            rect.localRotation = Quaternion.Euler(0f, side * sideYaw * (toSide + beyond), 0f);
            rect.localScale = Vector3.one * Mathf.Lerp(1f, sideScale, toSide);

            cards[i].SetPresentation(1f - toSide, 1f - Mathf.Clamp01(beyond * 2f));
            drawOrder.Add((distance, cards[i]));
        }

        // Dans un Canvas, l'ordre des enfants fait l'ordre de rendu : les plus éloignées d'abord, la sélection en dernier
        drawOrder.Sort(FarthestFirst);
        for (int i = 0; i < drawOrder.Count; i++)
        {
            Transform card = drawOrder[i].card.transform;
            if (card.GetSiblingIndex() != i) card.SetSiblingIndex(i);
        }
    }

    private void UpdatePageDots()
    {
        for (int i = 0; i < pageDots.Count; i++)
        {
            pageDots[i].color = i == FocusedIndex ? pageDotActiveColor : pageDotColor;
        }
    }

    private void Launch(int index)
    {
        if (index == settingsIndex)
        {
            OpenSettings();
            return;
        }

        GameEntry game = manager.Catalog.Get(index);
        if (game == null || !game.IsPlayable)
        {
            cards[index].ShowUnavailable();
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(game.sceneName))
        {
            Debug.LogError($"Menu : la scène « {game.sceneName} » est introuvable dans les Build Settings.", this);
            cards[index].ShowUnavailable();
            return;
        }

        isLaunching = true;
        manager.SelectGame(index);
        ScreenFader.LoadSceneWithFade(game.sceneName, fadeDuration);
    }

    private void OpenSettings()
    {
        // B ferme les paramètres : le retour vers la borne est suspendu pendant ce temps
        if (returnToArcade != null) returnToArcade.enabled = false;
        if (carouselView != null) carouselView.blocksRaycasts = false;
        settingsPanel.Open(OnSettingsClosed);
    }

    private void OnSettingsClosed()
    {
        settingsClosedFrame = Time.frameCount;
        if (carouselView != null) carouselView.blocksRaycasts = true;
        settingsCard.SetSummary(SettingsSummary());
        StartCoroutine(EnableReturnNextFrame());
    }

    // Réactivé à l'image suivante : la pression de B qui a fermé les paramètres ne doit pas aussi quitter le menu
    private IEnumerator EnableReturnNextFrame()
    {
        yield return null;
        if (returnToArcade != null) returnToArcade.enabled = true;
    }

    private static string SettingsSummary()
    {
        return Loc.T("Volume de la borne", "Cabinet volume") + $" : {Mathf.RoundToInt(ArcadeSettings.MasterVolume * 100f)} %\n" +
               Loc.T("Musique", "Music") + $" : {Mathf.RoundToInt(ArcadeSettings.MusicVolume * 100f)} %\n" +
               Loc.T("Langue", "Language") + $" : {ArcadeSettings.LanguageName(ArcadeSettings.CurrentLanguage)}";
    }

    private static int Wrap(int value, int count) => count > 0 ? (value % count + count) % count : 0;
}
