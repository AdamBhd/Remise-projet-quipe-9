using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Implémenté par le gestionnaire de chaque jeu : une partie est en cours (le bouton retour ouvre alors ArcadePause
/// au lieu de quitter directement).
/// </summary>
public interface IArcadeGameSession
{
    bool IsGameInProgress { get; }
}

/// <summary>
/// Pause commune aux jeux de la borne, ouverte par ReturnToArcade quand le joueur appuie sur retour pendant une partie :
/// le jeu est figé (temps, sons, commandes) et une fenêtre demande s'il veut vraiment quitter, le score de la partie
/// n'étant pas enregistré. OUI : retour au menu ; NON (choix par défaut) ou retour à nouveau : la partie reprend.
/// La fenêtre fait partie de l'image du jeu, comme le menu d'un jeu classique : la caméra du jeu la dessine dans l'image
/// affichée sur l'écran du périscope, elle ne suit donc pas le casque. Un jeu immersif (sans écran) la reçoit fixe dans
/// la pièce, posée une fois devant le joueur à l'ouverture ; sans image de jeu (test au clavier), elle recouvre la
/// fenêtre. Habillage du menu principal (OceanUI : fond marin, liseré bleu océan, choix en pilule dorée). Tout ce que la pause change (Time.timeScale, AudioListener.pause, actions d'entrée désactivées)
/// est rétabli à la fermeture, y compris si la scène est déchargée pendant la pause.
/// </summary>
public class ArcadePause : MonoBehaviour
{
    private const float Distance = 1.3f;       // m devant la tête, jeu immersif sans écran
    private const float PixelSize = 0.00045f;  // m par unité du canvas, jeu immersif sans écran
    private const float InputDelay = 0.25f;    // s avant de lire les choix (l'appui qui ouvre la fenêtre ne compte pas)
    private static readonly Vector2 Reference = new Vector2(1600f, 1000f); // image des jeux (16:10)
    private static readonly Vector2 CardSize = new Vector2(1060f, 600f);

    private static ArcadePause current;

    /// <summary>Une partie est en pause (fenêtre ouverte).</summary>
    public static bool IsPaused => current != null;

    /// <summary>Image où la pause s'est refermée : l'appui qui la ferme ne doit pas être relu par le jeu.</summary>
    public static int ClosedFrame { get; private set; } = -1;

    private Action onQuit;
    private float previousTimeScale = 1f;
    private bool previousAudioPause;
    private readonly List<InputAction> disabledActions = new List<InputAction>();
    private InputAction stickAction, confirmAction, backAction;
    private bool restored;
    private float openedAt;
    private bool quitSelected;
    private bool stickNeutral;
    private Image yesButton, noButton, yesRing, noRing;
    private TMP_Text yesText, noText, titleText, subtitleText, hintText;

    // Le rechargement du domaine est désactivé en Play Mode
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        current = null;
        ClosedFrame = -1;
    }

    /// <summary>Une partie est en cours dans un des jeux chargés.</summary>
    public static bool IsGameInProgress()
    {
        foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (behaviour is IArcadeGameSession session && behaviour.isActiveAndEnabled && session.IsGameInProgress) return true;
        }
        return false;
    }

    /// <summary>
    /// Met la partie en pause et ouvre la fenêtre de confirmation, sous « owner » (détruite avec sa scène).
    /// onQuit est appelé si le joueur confirme, une fois le jeu rétabli.
    /// </summary>
    public static ArcadePause Open(Transform owner, Action onQuit)
    {
        if (current != null) return current;

        var root = new GameObject("ArcadePause", typeof(RectTransform));
        root.transform.SetParent(owner, false);
        current = root.AddComponent<ArcadePause>();
        current.onQuit = onQuit;
        current.Pause();
        current.Build();
        return current;
    }

    private void Pause()
    {
        openedAt = Time.unscaledTime;
        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        Time.timeScale = 0f;
        AudioListener.pause = true;

        // Plus aucune commande du jeu (tir, plongée, déplacement...) ; le suivi de la tête et des mains reste actif
        foreach (InputAction action in InputSystem.ListEnabledActions())
        {
            if (KeepsTracking(action)) continue;
            action.Disable();
            disabledActions.Add(action);
        }

        stickAction = ArcadeInputBindings.CreateStickAction("PauseChoice");
        confirmAction = ArcadeInputBindings.CreateConfirmAction();
        backAction = ArcadeInputBindings.CreateExitAction();
        stickAction.Enable();
        confirmAction.Enable();
        backAction.Enable();
        stickNeutral = false;
    }

    // Actions de suivi (position, rotation, état de suivi des appareils XR) : elles ne commandent pas le jeu
    private static bool KeepsTracking(InputAction action)
    {
        string type = action.expectedControlType;
        if (type == "Vector3" || type == "Quaternion" || type == "Pose") return true;
        foreach (InputBinding binding in action.bindings)
        {
            string path = binding.effectivePath;
            if (string.IsNullOrEmpty(path)) continue;
            path = path.ToLowerInvariant();
            if (path.Contains("position") || path.Contains("rotation") || path.Contains("trackingstate") ||
                path.Contains("istracked") || path.Contains("pose")) return true;
        }
        return false;
    }

    private void Update()
    {
        if (restored) return;

        if (Time.unscaledTime - openedAt < InputDelay) return;

        float x = stickAction.ReadValue<Vector2>().x;
        if (Mathf.Abs(x) < 0.3f) stickNeutral = true;
        else if (stickNeutral && Mathf.Abs(x) > 0.6f)
        {
            stickNeutral = false;
            quitSelected = x < 0f; // OUI à gauche, NON à droite
            ShowSelection();
        }

        if (backAction.WasPressedThisFrame()) Resume();
        else if (confirmAction.WasPressedThisFrame())
        {
            if (quitSelected) Quit();
            else Resume();
        }
    }

    /// <summary>Reprend la partie.</summary>
    public void Resume()
    {
        Restore();
        Destroy(gameObject);
    }

    /// <summary>Quitte la partie (jeu rétabli, puis onQuit).</summary>
    public void Quit()
    {
        Action quit = onQuit;
        Restore();
        Destroy(gameObject);
        quit?.Invoke();
    }

    private void OnDestroy()
    {
        ArcadeSettings.Changed -= ApplyLanguage;
        Restore();
    }

    private void Restore()
    {
        if (restored) return;
        restored = true;

        foreach (InputAction action in new[] { stickAction, confirmAction, backAction })
        {
            if (action == null) continue;
            action.Disable();
            action.Dispose();
        }
        foreach (InputAction action in disabledActions)
        {
            if (action != null) action.Enable();
        }
        disabledActions.Clear();

        Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
        AudioListener.pause = previousAudioPause;
        ClosedFrame = Time.frameCount;
        if (current == this) current = null;
    }

    // ---------- Fenêtre ----------

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.sortingOrder = short.MaxValue - 1;
        RectTransform root = (RectTransform)transform;
        Camera gameCamera = ScreenGameCamera();
        Camera headCamera = Camera.main;
        bool worldSpace = false;

        if (gameCamera != null)
        {
            // Dans l'image du jeu (écran du périscope), devant son HUD
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = gameCamera;
            canvas.planeDistance = gameCamera.nearClipPlane + 0.002f;
            AddScaler();
            gameObject.layer = ScreenFader.FirstRenderedLayer(gameCamera.cullingMask);
        }
        else if (XRPresence.IsXRLoaded && headCamera != null && headCamera.isActiveAndEnabled)
        {
            // Jeu immersif : fixe dans la pièce, posée une fois devant le joueur, à hauteur des yeux et bien droite
            worldSpace = true;
            canvas.renderMode = RenderMode.WorldSpace;
            root.sizeDelta = Reference;
            root.localScale = Vector3.one * PixelSize;
            Transform head = headCamera.transform;
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            forward.Normalize();
            transform.SetPositionAndRotation(head.position + forward * Distance, Quaternion.LookRotation(forward, Vector3.up));
            gameObject.layer = ScreenFader.FirstRenderedLayer(headCamera.cullingMask);
        }
        else
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            AddScaler();
        }

        // Le jeu s'assombrit derrière la fenêtre (dans la pièce : seulement derrière la carte)
        if (!worldSpace)
        {
            RectTransform dim = NewRect("Dim", root, Vector2.zero, Vector2.zero);
            Stretch(dim);
            NewImage(dim, new Color(0f, 0.02f, 0.04f, 0.6f));
        }

        // Carte comme les fiches du menu : halo, liseré bleu océan, fond marin animé (bulles)
        Image halo = OceanUI.NewImage(root, "Halo", OceanUI.Glow, new Color(OceanUI.Cyan.r, OceanUI.Cyan.g, OceanUI.Cyan.b, 0.22f),
            CardSize * 1.35f, Vector2.zero);
        Image border = OceanUI.NewImage(root, "Border", OceanUI.Rounded, OceanUI.HullBright, CardSize + new Vector2(14f, 14f), Vector2.zero);
        OceanUI.Round(border, 54f);
        RectTransform card = NewRect("Card", root, Vector2.zero, CardSize);
        OceanUI.AddBackdrop(card, 48f, false, 14, true);

        titleText = NewText(card, "", 70f, FontStyles.Bold, OceanUI.Text, new Vector2(0f, 190f), 960f);
        RectTransform divider = NewRect("Divider", card, new Vector2(0f, 128f), new Vector2(760f, 4f));
        OceanUI.Round(NewImage(divider, new Color(OceanUI.Hull.r, OceanUI.Hull.g, OceanUI.Hull.b, 0.9f)), 2f);
        subtitleText = NewText(card, "",
            38f, FontStyles.Normal, OceanUI.TextDim, new Vector2(0f, 70f), 960f);

        yesButton = NewButton(card, "", new Vector2(-200f, -65f), out yesRing, out yesText);
        noButton = NewButton(card, "", new Vector2(200f, -65f), out noRing, out noText);

        hintText = NewText(card, "", 28f, FontStyles.Bold, OceanUI.TextDim, new Vector2(0f, -220f), 980f);

        SetLayer(transform, gameObject.layer);
        ApplyLanguage();
        ArcadeSettings.Changed += ApplyLanguage;
        ShowSelection();
    }

    // Textes de la fenêtre dans la langue courante, aussi quand elle change pendant que la fenêtre est ouverte
    private void ApplyLanguage()
    {
        titleText.text = Loc.T("QUITTER LA PARTIE ?", "QUIT THE GAME?");
        subtitleText.text = Loc.T("Le score de cette partie ne sera pas enregistré.", "The score of this game will not be saved.");
        yesText.text = Loc.T("OUI", "YES");
        noText.text = Loc.T("NON", "NO");
        hintText.text = XRPresence.IsXRLoaded
            ? Loc.T("◄ ►  CHOISIR      GÂCHETTE : VALIDER      B : REPRENDRE", "◄ ►  CHOOSE      TRIGGER: CONFIRM      B: RESUME")
            : Loc.T("◄ ►  CHOISIR      ENTRÉE : VALIDER      ÉCHAP : REPRENDRE", "◄ ►  CHOOSE      ENTER: CONFIRM      ESC: RESUME");
    }

    private void AddScaler()
    {
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = Reference;
        scaler.matchWidthOrHeight = 0.5f;
    }

    // Caméra du jeu dont l'image est affichée sur l'écran du périscope (aucune pour un jeu immersif ou hors périscope)
    private static Camera ScreenGameCamera()
    {
        PeriscopeView view = PeriscopeView.Instance;
        if (view == null || view.Screen == null || view.Screen.MainScreen == null) return null;
        Camera camera = view.Screen.GameCamera;
        return camera != null && camera.isActiveAndEnabled && camera.targetTexture != null ? camera : null;
    }

    private void ShowSelection()
    {
        Style(yesButton, yesRing, yesText, quitSelected);
        Style(noButton, noRing, noText, !quitSelected);
    }

    // Choix en cours : pilule au liseré doré, comme le bouton d'action des fiches du menu ; l'autre reste éteint
    private static void Style(Image fill, Image ring, TMP_Text text, bool selected)
    {
        ring.color = selected ? OceanUI.Gold : new Color(OceanUI.Hull.r, OceanUI.Hull.g, OceanUI.Hull.b, 0.8f);
        fill.color = selected ? OceanUI.Abyss : OceanUI.Dim;
        text.color = selected ? OceanUI.Gold : OceanUI.TextDim;
        ring.rectTransform.localScale = Vector3.one * (selected ? 1.08f : 1f);
    }

    private static Image NewButton(RectTransform parent, string label, Vector2 position, out Image ring, out TMP_Text text)
    {
        RectTransform ringRect = NewRect("Button " + label, parent, position, new Vector2(300f, 100f));
        ring = OceanUI.Round(NewImage(ringRect, OceanUI.Gold), 50f);
        RectTransform fillRect = NewRect("Fill", ringRect, Vector2.zero, new Vector2(290f, 90f));
        Image fill = OceanUI.Round(NewImage(fillRect, OceanUI.Abyss), 45f);
        text = NewText(ringRect, label, 52f, FontStyles.Bold, OceanUI.Gold, Vector2.zero, 290f);
        text.characterSpacing = 4f;
        return fill;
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

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Image NewImage(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text NewText(RectTransform parent, string value, float size, FontStyles style, Color color, Vector2 position, float width)
    {
        RectTransform rect = NewRect("Text", parent, position, new Vector2(width, size * 1.6f));
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
        text.text = value;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.enableAutoSizing = true;
        text.fontSizeMin = size * 0.6f;
        text.fontSizeMax = size;
        text.raycastTarget = false;
        return text;
    }

    private static void SetLayer(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform child in t) SetLayer(child, layer);
    }
}
