using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using System.Collections;

/// <summary>
/// Écrans de Sea Wolf Reborn, construits en code dans le canvas du jeu (affiché par la caméra du jeu), dans un style
/// sobre et sombre (graphite, acier, laiton) pour accompagner les graphismes réalistes du jeu, avec des animations
/// discrètes (fondu et léger zoom à l'ouverture, score qui défile, lettres qui réagissent, classement qui se déroule) :
/// - écran de début : « gâchette pour commencer » (A / X : mode infini), affiché dès l'ouverture de la scène ;
/// - écran de fin, en deux écrans distincts : 1) résultat de la partie et saisie des 3 initiales (joystick, gâchette
///   pour valider) ; 2) top 10, puis gâchette pour rejouer (A / X : mode infini).
/// Pendant ces écrans la partie n'est pas en cours (GameManagerRemastered.isPlaying est faux) : aucun tir de torpille.
/// Le jeu ne repart qu'à l'image suivante, pour que la gâchette qui valide ne tire pas aussitôt.
/// </summary>
public class RebornMenus : MonoBehaviour
{
    private enum Phase { Hidden, Title, GameOverWait, Initials, Results }

    private const float StickThreshold = 0.6f;
    private const float StickFirstRepeat = 0.4f;
    private const float StickRepeat = 0.15f;
    private const float LetterSpacing = 170f;
    private const float LettersY = -165f;
    private const float RevealDuration = 0.35f;
    private const int Rows = ArcadeLeaderboard.DisplayedCount;

    private const float RowWidth = 760f;
    private const float RowRankX = -RowWidth * 0.5f + 70f;
    private const float RowInitialsX = -60f;
    private const float RowScoreX = RowWidth * 0.5f - 180f;

    // Palette : graphite, acier, os, laiton
    private static readonly Color Veil = new Color(0.015f, 0.02f, 0.025f, 0.9f);
    private static readonly Color Panel = new Color(0.07f, 0.078f, 0.086f, 0.97f);
    private static readonly Color PanelRaised = new Color(0.105f, 0.115f, 0.125f, 1f);
    private static readonly Color Steel = new Color(0.36f, 0.4f, 0.44f, 1f);
    private static readonly Color Bone = new Color(0.9f, 0.89f, 0.85f, 1f);
    private static readonly Color Muted = new Color(0.55f, 0.58f, 0.6f, 1f);
    private static readonly Color Brass = new Color(0.8f, 0.62f, 0.3f, 1f);
    private static readonly Color BrassBright = new Color(1f, 0.85f, 0.5f, 1f);

    private static ArcadeLeaderboard timedBoard;
    private static ArcadeLeaderboard infiniteBoard;

    // Un écran : voile plein écran (fondu) portant un contenu (zoom et glissement)
    private class Screen
    {
        public GameObject root;
        public CanvasGroup group;
        public RectTransform content;
        public float shownAt;
    }

    private GameManagerRemastered manager;
    private TMP_FontAsset font;
    private Sprite rounded;
    private Sprite triangle;
    private ScreenFader fader;

    private Image flash;
    private float flashAt = -10f;

    // Écran de début
    private Screen title;
    private TMP_Text titleName;
    private TMP_Text titleSub;
    private RectTransform titleLine;
    private RectTransform titleSweep;
    private TMP_Text titlePrompt;
    private TMP_Text titleHelp;
    private TMP_Text titleRecord;

    // Écran 1 : résultat + initiales
    private Screen result;
    private TMP_Text endScore;
    private TMP_Text endDetail;
    private TMP_Text endRecord;
    private TMP_Text initialsLabel;
    private Image[] letterBoxes;
    private Image[] letterFrames;
    private TMP_Text[] letterTexts;
    private float[] letterPunch;
    private RectTransform cursorUp;
    private RectTransform cursorDown;
    private TMP_Text initialsHint;
    private TMP_Text initialsPrompt;

    // Écran 2 : top 10
    private Screen results;
    private TMP_Text resultsRank;
    private Image[] rowBackgrounds;
    private TMP_Text[] rowRanks;
    private TMP_Text[] rowInitials;
    private TMP_Text[] rowScores;
    private Color[] rowBackgroundColors;
    private Color[] rowTextColors;
    private int mineRow = -1;
    private TMP_Text resultsPrompt;

    private static readonly int MenuOpenId = Shader.PropertyToID("_SeaWolfMenuOpen");
    private Phase phase = Phase.Hidden;
    private float phaseSince;
    private int endScoreValue;
    private bool newRecord;
    private ArcadeLeaderboard board;
    private readonly char[] initials = new char[ArcadeLeaderboard.InitialsLength];
    private int initialsCursor;
    private int lastCursor = -1;
    private float stickNextRepeat;

    private InputAction fireAction;
    private InputAction infiniteAction;
    private InputAction stickAction;

    [SerializeField] private float gameOverDelay = 0.45f;
    [SerializeField] private float initialsInputDelay = 0.9f;
    [SerializeField] private float restartDelay = 0.6f;
    [SerializeField] private float titleInputDelay = 0.5f;

    public bool IsShowing => phase != Phase.Hidden;

    /// <summary>Crée les écrans dans le canvas donné (au-dessus du HUD).</summary>
    public static RebornMenus Create(Canvas canvas, GameManagerRemastered manager)
    {
        var go = new GameObject("RebornMenus", typeof(RectTransform));
        go.transform.SetParent(canvas.rootCanvas.transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        var menus = go.AddComponent<RebornMenus>();
        menus.manager = manager;
        menus.font = TMP_Settings.defaultFontAsset;
        menus.Build(rect);
        return menus;
    }

    private static ArcadeLeaderboard BoardFor(bool infinite)
    {
        if (infinite)
        {
            return infiniteBoard ??= new ArcadeLeaderboard("seawolf_remastered_infinite_leaderboard.json",
                GameManagerRemastered.HighScoreInfiniteKey, "SeaWolfRemastered.LastInitials");
        }
        return timedBoard ??= new ArcadeLeaderboard("seawolf_remastered_leaderboard.json",
            GameManagerRemastered.HighScoreKey, "SeaWolfRemastered.LastInitials");
    }

    // Le rechargement du domaine est désactivé en Play Mode : on relit les fichiers à chaque lancement
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        timedBoard = null;
        infiniteBoard = null;
    }

    private void Awake()
    {
        fireAction = ArcadeInputBindings.CreateFireAction();
        stickAction = ArcadeInputBindings.CreateStickAction("RebornInitials");
        infiniteAction = new InputAction("RebornInfinite", InputActionType.Button);
        infiniteAction.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
        infiniteAction.AddBinding("<XRController>{LeftHand}/{PrimaryButton}");
        infiniteAction.AddBinding("<Keyboard>/i");
        infiniteAction.AddBinding("<Gamepad>/buttonWest");
    }

    private void OnEnable()
    {
        fireAction.Enable();
        stickAction.Enable();
        infiniteAction.Enable();
    }

    private void OnDisable()
    {
        fireAction.Disable();
        stickAction.Disable();
        infiniteAction.Disable();
    }

    // ---------- Affichage ----------

    /// <summary>Écran de début : la partie attend la gâchette.</summary>
    public void ShowTitle()
    {
        titleRecord.text = Loc.T("RECORD", "BEST") + "   " + BoardFor(false).BestScore.ToString("N0");
        SetPhase(Phase.Title);
    }

    /// <summary>Écran de fin : résultat et initiales, puis top 10.</summary>
    public void ShowGameOver(int score, bool infinite, float timeSeconds)
    {
        endScoreValue = score;
        board = BoardFor(infinite);
        board.Invalidate();
        newRecord = score > board.BestScore;

        if (infinite)
        {
            int total = Mathf.FloorToInt(timeSeconds);
            endDetail.text = $"{Loc.T("SURVIE", "SURVIVED")}   {total / 60}:{total % 60:00}";
        }
        else
        {
            endDetail.text = Loc.T("MODE CHRONO", "TIMED MODE");
        }
        endRecord.text = newRecord
            ? Loc.T("NOUVEAU RECORD", "NEW BEST SCORE")
            : Loc.T("RECORD", "BEST") + "   " + board.BestScore.ToString("N0");
        endRecord.color = newRecord ? Brass : Muted;

        // Le panneau n'apparaît qu'après le délai (le temps de voir l'explosion)
        SetPhase(Phase.GameOverWait);
    }

    private void SetPhase(Phase next)
    {
        phase = next;
        Shader.SetGlobalFloat(MenuOpenId, next != Phase.Hidden ? 1f : 0f);
        phaseSince = Time.time;
        Activate(title, next == Phase.Title);
        Activate(result, next == Phase.Initials);
        Activate(results, next == Phase.Results);
    }

    private static void Activate(Screen screen, bool active)
    {
        if (active && !screen.root.activeSelf) screen.shownAt = Time.time;
        screen.root.SetActive(active);
    }

    private void Flash() => flashAt = Time.time;

    // ---------- Boucle ----------

    private void Update()
    {
        float now = Time.time;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f);

        UpdateFlash(now);
        AnimateReveal(title, now);
        AnimateReveal(result, now);
        AnimateReveal(results, now);

        switch (phase)
        {
            case Phase.Title:
                // Pas de lancement tant que le fondu d'ouverture du périscope n'est pas terminé
                if (FadeVisible()) phaseSince = now;
                AnimateTitle(now - title.shownAt, pulse);
                if (now - phaseSince < titleInputDelay) break;
                if (fireAction.WasPressedThisFrame()) Begin(false);
                else if (infiniteAction.WasPressedThisFrame()) Begin(true);
                break;

            case Phase.GameOverWait:
                if (now - phaseSince >= gameOverDelay) BeginInitials();
                break;

            case Phase.Initials:
                AnimateResult(now - result.shownAt, now, pulse);
                UpdateInitials(pulse);
                break;

            case Phase.Results:
                AnimateResults(now - results.shownAt, pulse);
                if (now - phaseSince < restartDelay) break;
                if (fireAction.WasPressedThisFrame()) Begin(false);
                else if (infiniteAction.WasPressedThisFrame()) Begin(true);
                break;
        }
    }

    // Vrai tant que le périscope est noir (fondu d'ouverture)
    private bool FadeVisible()
    {
        if (PeriscopeView.Instance == null) return false;
        if (fader == null)
        {
            Camera head = Camera.main;
            fader = head != null ? head.GetComponent<ScreenFader>() : null;
        }
        return fader != null && fader.Alpha > 0.05f;
    }

    private static float EaseOut(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);

    private static float EaseOutBack(float t)
    {
        t = Mathf.Clamp01(t) - 1f;
        return 1f + 2.2f * t * t * t + 1.2f * t * t;
    }

    private static void SetAlpha(TMP_Text text, float alpha)
    {
        Color c = text.color;
        c.a = alpha;
        text.color = c;
    }

    // Ouverture d'un écran : fondu du voile, contenu qui monte et grossit légèrement
    private static void AnimateReveal(Screen screen, float now)
    {
        if (!screen.root.activeSelf) return;
        float t = (now - screen.shownAt) / RevealDuration;
        screen.group.alpha = EaseOut(t);
        float scale = Mathf.LerpUnclamped(0.92f, 1f, EaseOutBack(t));
        screen.content.localScale = new Vector3(scale, scale, 1f);
        screen.content.anchoredPosition = new Vector2(0f, (1f - EaseOut(t)) * -28f);
    }

    private void UpdateFlash(float now)
    {
        float a = Mathf.Clamp01(1f - (now - flashAt) / 0.28f);
        Color c = flash.color;
        c.a = a * a * 0.22f;
        flash.color = c;
    }

    private void AnimateTitle(float t, float pulse)
    {
        // Le titre se resserre en arrivant, le filet s'étire, un reflet le parcourt
        titleName.characterSpacing = Mathf.Lerp(60f, 18f, EaseOut(t / 1.3f));
        titleSub.characterSpacing = Mathf.Lerp(90f, 40f, EaseOut((t - 0.15f) / 1.3f));
        SetAlpha(titleSub, Mathf.Clamp01((t - 0.2f) / 0.5f));
        float line = EaseOut((t - 0.25f) / 0.7f);
        titleLine.sizeDelta = new Vector2(520f * line, 2f);
        float sweep = Mathf.Repeat(t * 0.45f, 1f);
        titleSweep.anchoredPosition = new Vector2(Mathf.Lerp(-260f, 260f, sweep), titleLine.anchoredPosition.y);
        titleSweep.GetComponent<Image>().color = new Color(BrassBright.r, BrassBright.g, BrassBright.b, Mathf.Sin(sweep * Mathf.PI) * 0.9f * line);

        SetAlpha(titlePrompt, Mathf.Clamp01((t - 0.7f) / 0.4f) * Mathf.Lerp(0.55f, 1f, pulse));
        SetAlpha(titleHelp, Mathf.Clamp01((t - 0.9f) / 0.4f));
        SetAlpha(titleRecord, Mathf.Clamp01((t - 1.0f) / 0.4f));
    }

    private void AnimateResult(float t, float now, float pulse)
    {
        // Le score défile jusqu'à sa valeur, puis « claque » ; le reste apparaît à la suite
        float count = EaseOut((t - 0.1f) / 0.8f);
        endScore.text = Mathf.RoundToInt(endScoreValue * count).ToString("N0");
        float settled = Mathf.Clamp01((t - 0.9f) / 0.3f);
        float punch = t > 0.9f ? 1f + 0.14f * (1f - EaseOut(settled)) : 1f;
        endScore.rectTransform.localScale = new Vector3(punch, punch, 1f);
        endScore.color = Color.Lerp(newRecord ? BrassBright : Bone, Bone, t > 0.9f ? EaseOut(settled) * 0.6f : 0f);

        SetAlpha(endDetail, Mathf.Clamp01((t - 0.3f) / 0.3f));
        float recordIn = Mathf.Clamp01((t - 0.9f) / 0.3f);
        SetAlpha(endRecord, recordIn * (newRecord ? Mathf.Lerp(0.75f, 1f, pulse) : 1f));
        endRecord.rectTransform.localScale = Vector3.one * (newRecord ? 1f + 0.04f * pulse * recordIn : 1f);

        float initialsIn = Mathf.Clamp01((t - 0.45f) / 0.3f);
        SetAlpha(initialsLabel, initialsIn);
        SetAlpha(initialsHint, initialsIn);
        SetAlpha(initialsPrompt, Mathf.Clamp01((t - initialsInputDelay + 0.2f) / 0.4f) * Mathf.Lerp(0.55f, 1f, pulse));
        for (int i = 0; i < letterBoxes.Length; i++)
        {
            float delay = 0.45f + i * 0.08f;
            float s = t < delay ? 0f : Mathf.LerpUnclamped(0.6f, 1f, EaseOutBack((t - delay) / 0.35f));
            float punchLetter = 1f + 0.2f * Mathf.Clamp01(1f - (now - letterPunch[i]) / 0.16f);
            float selectedScale = i == initialsCursor ? 1f + 0.03f * pulse : 1f;
            Vector3 scale = Vector3.one * (s * punchLetter * selectedScale);
            letterFrames[i].rectTransform.localScale = scale;
            letterBoxes[i].rectTransform.localScale = scale;
            letterTexts[i].rectTransform.localScale = scale;
        }
        bool arrows = t > 0.8f;
        cursorUp.gameObject.SetActive(arrows);
        cursorDown.gameObject.SetActive(arrows);
    }

    private void AnimateResults(float t, float pulse)
    {
        float rank = Mathf.Clamp01((t - 0.15f) / 0.3f);
        SetAlpha(resultsRank, rank);
        resultsRank.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, EaseOut(rank));
        SetAlpha(resultsPrompt, Mathf.Clamp01((t - 0.9f) / 0.4f) * Mathf.Lerp(0.55f, 1f, pulse));

        // Les lignes se déroulent l'une après l'autre ; la tienne respire ensuite doucement
        for (int i = 0; i < Rows; i++)
        {
            float a = EaseOut((t - 0.25f - i * 0.05f) / 0.3f);
            float dx = (1f - a) * 70f;
            float glow = i == mineRow ? Mathf.Lerp(0.8f, 1.4f, pulse) : 1f;

            Color bg = rowBackgroundColors[i];
            bg.a = Mathf.Clamp01(bg.a * a * glow);
            rowBackgrounds[i].color = bg;
            Color text = rowTextColors[i];
            text.a *= a;
            rowRanks[i].color = rowInitials[i].color = rowScores[i].color = text;

            float y = rowBackgrounds[i].rectTransform.anchoredPosition.y;
            rowBackgrounds[i].rectTransform.anchoredPosition = new Vector2(dx, y);
            rowRanks[i].rectTransform.anchoredPosition = new Vector2(RowRankX + dx, y);
            rowInitials[i].rectTransform.anchoredPosition = new Vector2(RowInitialsX + dx, y);
            rowScores[i].rectTransform.anchoredPosition = new Vector2(RowScoreX + dx, y);
        }
    }

    // ---------- Initiales ----------

    private void BeginInitials()
    {
        SetPhase(Phase.Initials);
        Flash();
        board.LastInitials.CopyTo(0, initials, 0, initials.Length);
        initialsCursor = 0;
        lastCursor = -1;
        stickNextRepeat = 0f;
        for (int i = 0; i < letterPunch.Length; i++) letterPunch[i] = -10f;
        endScore.text = "0";
        RefreshLetters();
    }

    // Joystick haut / bas : lettre ; gauche / droite : position ; gâchette : valider
    private void UpdateInitials(float pulse)
    {
        Vector2 stick = stickAction.ReadValue<Vector2>();
        if (stick.magnitude < StickThreshold)
        {
            stickNextRepeat = 0f;
        }
        else if (Time.time >= stickNextRepeat)
        {
            if (Mathf.Abs(stick.y) >= Mathf.Abs(stick.x))
            {
                int step = stick.y > 0f ? 1 : -1;
                int letter = ((initials[initialsCursor] - 'A' + step) % 26 + 26) % 26;
                initials[initialsCursor] = (char)('A' + letter);
                letterPunch[initialsCursor] = Time.time;
            }
            else
            {
                initialsCursor = Mathf.Clamp(initialsCursor + (stick.x > 0f ? 1 : -1), 0, initials.Length - 1);
            }
            stickNextRepeat = Time.time + (stickNextRepeat == 0f ? StickFirstRepeat : StickRepeat);
        }
        if (initialsCursor != lastCursor)
        {
            if (lastCursor >= 0) letterPunch[initialsCursor] = Time.time;
            lastCursor = initialsCursor;
        }
        RefreshLetters();

        float x = (initialsCursor - (letterBoxes.Length - 1) * 0.5f) * LetterSpacing;
        cursorUp.anchoredPosition = new Vector2(x, LettersY + 97f + 5f * pulse);
        cursorDown.anchoredPosition = new Vector2(x, LettersY - 97f - 5f * pulse);

        // Délai : la gâchette des derniers tirs retombe avant de pouvoir valider
        if (Time.time - phaseSince >= initialsInputDelay && fireAction.WasPressedThisFrame()) ShowResults();
    }

    private void RefreshLetters()
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
        for (int i = 0; i < letterTexts.Length; i++)
        {
            bool selected = i == initialsCursor;
            letterTexts[i].text = initials[i].ToString();
            letterTexts[i].color = selected ? Bone : Muted;
            letterFrames[i].color = selected ? Color.Lerp(Brass, BrassBright, pulse * 0.6f) : Steel;
            letterBoxes[i].color = selected ? PanelRaised : Panel;
        }
    }

    private void ShowResults()
    {
        string typed = ArcadeLeaderboard.Sanitize(new string(initials));
        int rank = board.Add(typed, endScoreValue);
        manager.highScore = board.BestScore;

        SetPhase(Phase.Results);
        Flash();
        resultsRank.text = Loc.T("VOTRE RANG", "YOUR RANK") + "   #" + (rank + 1);
        mineRow = rank >= Rows ? Rows - 1 : rank;

        var entries = board.Entries;
        for (int i = 0; i < Rows; i++)
        {
            bool outsideTop = i == Rows - 1 && rank >= Rows;
            bool hasEntry = outsideTop || i < entries.Count;
            ArcadeLeaderboard.Entry entry = outsideTop
                ? new ArcadeLeaderboard.Entry { initials = typed, score = endScoreValue }
                : hasEntry ? entries[i] : default;
            bool mine = i == mineRow;

            rowTextColors[i] = mine ? BrassBright : hasEntry ? Bone : new Color(Muted.r, Muted.g, Muted.b, 0.45f);
            rowBackgroundColors[i] = mine ? new Color(Brass.r, Brass.g, Brass.b, 0.2f)
                                          : new Color(PanelRaised.r, PanelRaised.g, PanelRaised.b, i % 2 == 0 ? 0.9f : 0.45f);
            rowRanks[i].text = (outsideTop ? rank + 1 : i + 1).ToString();
            rowInitials[i].text = hasEntry ? entry.initials : "---";
            rowScores[i].text = hasEntry ? entry.score.ToString("N0") : "0";
        }
        AnimateResults(0f, 0f);
    }

    // La partie repart à l'image suivante : la gâchette de validation ne doit pas tirer une torpille
    private void Begin(bool infinite)
    {
        Flash();
        SetPhase(Phase.Hidden);
        StartCoroutine(BeginNextFrame(infinite));
    }

    private IEnumerator BeginNextFrame(bool infinite)
    {
        yield return null;
        manager.BeginSession(infinite ? GameManagerRemastered.GameMode.Infinite : GameManagerRemastered.GameMode.Timed);
    }

    // ---------- Construction ----------

    private void Build(RectTransform root)
    {
        rounded = MakeRoundedSprite();
        triangle = MakeTriangleSprite();

        // --- Écran de début ---
        title = NewScreen("Écran de début", root);
        RectTransform t = title.content;
        Card(t, new Vector2(1100f, 560f));
        titleName = NewText("Titre", t, "SEA WOLF", 150f, Bone, new Vector2(0f, 135f), new Vector2(1060f, 170f), FontStyles.Bold, 18f);
        titleSub = NewText("Sous-titre", t, "REBORN", 60f, Brass, new Vector2(0f, 12f), new Vector2(1000f, 76f), FontStyles.Normal, 40f);
        titleLine = Line("Filet", t, new Vector2(0f, -55f), new Vector2(520f, 2f), new Color(Steel.r, Steel.g, Steel.b, 0.8f)).rectTransform;
        titleSweep = Line("Reflet", t, new Vector2(0f, -55f), new Vector2(110f, 2f), BrassBright).rectTransform;
        titlePrompt = NewText("Invite", t, Loc.T("GÂCHETTE POUR COMMENCER", "PULL THE TRIGGER TO START"),
                              46f, Bone, new Vector2(0f, -120f), new Vector2(1000f, 64f), FontStyles.Normal, 10f);
        titleHelp = NewText("Aide", t, Loc.T("A / X   MODE INFINI", "A / X   ENDLESS MODE"), 30f, Muted,
                            new Vector2(0f, -185f), new Vector2(1000f, 40f), FontStyles.Normal, 8f);
        titleRecord = NewText("Record", t, "", 32f, Brass, new Vector2(0f, -232f), new Vector2(1000f, 40f), FontStyles.Normal, 8f);

        // --- Écran 1 : résultat et initiales ---
        result = NewScreen("Écran de fin 1", root);
        RectTransform a = result.content;
        Card(a, new Vector2(1000f, 820f));
        NewText("Titre", a, Loc.T("PARTIE TERMINÉE", "GAME OVER"), 50f, Bone, new Vector2(0f, 345f), new Vector2(900f, 64f), FontStyles.Bold, 14f);
        Line("Filet", a, new Vector2(0f, 297f), new Vector2(680f, 2f), new Color(Brass.r, Brass.g, Brass.b, 0.8f));
        NewText("Libellé score", a, "SCORE", 28f, Muted, new Vector2(0f, 262f), new Vector2(600f, 36f), FontStyles.Normal, 14f);
        endScore = NewText("Score", a, "0", 130f, Bone, new Vector2(0f, 182f), new Vector2(900f, 130f), FontStyles.Bold, 4f);
        endScore.enableAutoSizing = true;
        endScore.fontSizeMin = 60f;
        endScore.fontSizeMax = 130f;
        endDetail = NewText("Détail", a, "", 28f, Muted, new Vector2(0f, 82f), new Vector2(800f, 36f), FontStyles.Normal, 8f);
        endRecord = NewText("Record", a, "", 30f, Muted, new Vector2(0f, 38f), new Vector2(800f, 40f), FontStyles.Bold, 8f);
        Line("Filet 2", a, new Vector2(0f, -6f), new Vector2(680f, 2f), new Color(Steel.r, Steel.g, Steel.b, 0.5f));
        initialsLabel = NewText("Titre initiales", a, Loc.T("VOS INITIALES", "YOUR INITIALS"), 28f, Muted,
                                new Vector2(0f, -32f), new Vector2(800f, 36f), FontStyles.Normal, 14f);

        int count = ArcadeLeaderboard.InitialsLength;
        letterBoxes = new Image[count];
        letterFrames = new Image[count];
        letterTexts = new TMP_Text[count];
        letterPunch = new float[count];
        for (int i = 0; i < count; i++)
        {
            Vector2 position = new Vector2((i - (count - 1) * 0.5f) * LetterSpacing, LettersY);
            letterFrames[i] = NewImage("Cadre lettre", a, rounded, Steel, new Vector2(140f, 150f), position);
            letterBoxes[i] = NewImage("Fond lettre", a, rounded, Panel, new Vector2(132f, 142f), position);
            letterTexts[i] = NewText("Lettre", a, "A", 100f, Muted, position, new Vector2(130f, 130f), FontStyles.Bold, 0f);
        }
        cursorUp = NewImage("Flèche haut", a, triangle, Brass, new Vector2(40f, 30f), Vector2.zero).rectTransform;
        cursorDown = NewImage("Flèche bas", a, triangle, Brass, new Vector2(40f, 30f), Vector2.zero).rectTransform;
        cursorDown.localRotation = Quaternion.Euler(0f, 0f, 180f);

        initialsHint = NewText("Aide", a, Loc.T("JOYSTICK : LETTRE ET POSITION", "JOYSTICK: LETTER AND POSITION"), 26f, Muted,
                               new Vector2(0f, -318f), new Vector2(900f, 34f), FontStyles.Normal, 6f);
        initialsPrompt = NewText("Invite", a, Loc.T("GÂCHETTE POUR VALIDER", "TRIGGER TO CONFIRM"), 38f, Bone,
                                 new Vector2(0f, -372f), new Vector2(900f, 50f), FontStyles.Normal, 10f);

        // --- Écran 2 : top 10 ---
        results = NewScreen("Écran de fin 2", root);
        RectTransform r = results.content;
        Card(r, new Vector2(900f, 940f));
        NewText("Titre", r, Loc.T("CLASSEMENT", "LEADERBOARD"), 50f, Bone, new Vector2(0f, 405f), new Vector2(800f, 64f), FontStyles.Bold, 14f);
        Line("Filet", r, new Vector2(0f, 357f), new Vector2(620f, 2f), new Color(Brass.r, Brass.g, Brass.b, 0.8f));
        resultsRank = NewText("Rang", r, "", 30f, Brass, new Vector2(0f, 318f), new Vector2(800f, 40f), FontStyles.Normal, 10f);

        rowBackgrounds = new Image[Rows];
        rowRanks = new TMP_Text[Rows];
        rowInitials = new TMP_Text[Rows];
        rowScores = new TMP_Text[Rows];
        rowBackgroundColors = new Color[Rows];
        rowTextColors = new Color[Rows];
        const float rowStep = 64f;
        for (int i = 0; i < Rows; i++)
        {
            float y = 245f - i * rowStep;
            rowBackgrounds[i] = NewImage("Ligne", r, rounded, PanelRaised, new Vector2(RowWidth, rowStep - 6f), new Vector2(0f, y));
            rowRanks[i] = NewText("Rang", r, "", 32f, Bone, new Vector2(RowRankX, y), new Vector2(100f, rowStep - 8f), FontStyles.Normal, 2f);
            rowRanks[i].alignment = TextAlignmentOptions.Left;
            rowInitials[i] = NewText("Initiales", r, "", 34f, Bone, new Vector2(RowInitialsX, y), new Vector2(240f, rowStep - 8f), FontStyles.Bold, 10f);
            rowScores[i] = NewText("Score", r, "", 34f, Bone, new Vector2(RowScoreX, y), new Vector2(300f, rowStep - 8f), FontStyles.Normal, 2f);
            rowScores[i].alignment = TextAlignmentOptions.Right;
        }
        resultsPrompt = NewText("Invite", r, Loc.T("GÂCHETTE : REJOUER   ·   A / X : MODE INFINI",
                                                    "TRIGGER: PLAY AGAIN   ·   A / X: ENDLESS MODE"),
                                30f, Bone, new Vector2(0f, -420f), new Vector2(860f, 44f), FontStyles.Normal, 6f);

        // Éclair discret lors des transitions (au-dessus de tout)
        var flashGo = new GameObject("Éclair", typeof(RectTransform));
        var flashRect = (RectTransform)flashGo.transform;
        flashRect.SetParent(root, false);
        flashRect.anchorMin = Vector2.zero;
        flashRect.anchorMax = Vector2.one;
        flashRect.offsetMin = flashRect.offsetMax = Vector2.zero;
        flash = flashGo.AddComponent<Image>();
        flash.color = new Color(1f, 0.93f, 0.8f, 0f);
        flash.raycastTarget = false;

        title.root.SetActive(false);
        result.root.SetActive(false);
        results.root.SetActive(false);
    }

    // Voile sombre plein écran (fondu) qui porte le contenu de l'écran (zoom et glissement)
    private Screen NewScreen(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var image = go.AddComponent<Image>();
        image.color = Veil;
        image.raycastTarget = false;
        var group = go.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        RectTransform content = NewRect("Contenu", rect, Vector2.zero, Vector2.zero);
        content.anchorMin = Vector2.zero;
        content.anchorMax = Vector2.one;
        content.offsetMin = content.offsetMax = Vector2.zero;
        return new Screen { root = go, group = group, content = content };
    }

    // Carte : cadre d'acier fin, fond graphite, liseré de laiton en haut
    private void Card(Transform parent, Vector2 size)
    {
        NewImage("Cadre", parent, rounded, Steel, size, Vector2.zero);
        NewImage("Fond", parent, rounded, Panel, size - Vector2.one * 4f, Vector2.zero);
        Line("Liseré", parent, new Vector2(0f, size.y * 0.5f - 3f), new Vector2(size.x - 12f, 3f), Brass);
    }

    private Image Line(string name, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        RectTransform rect = NewRect(name, parent, position, size);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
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

    private Image NewImage(string name, Transform parent, Sprite sprite, Color color, Vector2 size, Vector2 position)
    {
        RectTransform rect = NewRect(name, parent, position, size);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = sprite == triangle ? Image.Type.Simple : Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private TMP_Text NewText(string name, Transform parent, string text, float size, Color color, Vector2 position,
                             Vector2 box, FontStyles style, float spacing)
    {
        RectTransform rect = NewRect(name, parent, position, box);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.fontStyle = style;
        label.characterSpacing = spacing;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.raycastTarget = false;
        return label;
    }

    // Rectangle aux petits coins arrondis, 9-slice, généré une fois (pas d'asset à maintenir)
    private static Sprite MakeRoundedSprite()
    {
        const int size = 32, radius = 6;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
            float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
            float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
            byte alpha = (byte)(Mathf.Clamp01(radius - distance + 0.5f) * 255f);
            pixels[y * size + x] = new Color32(255, 255, 255, alpha);
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                             new Vector4(radius, radius, radius, radius));
    }

    private static Sprite MakeTriangleSprite()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float half = (1f - (y + 0.5f) / size) * size * 0.5f;
            float edge = half - Mathf.Abs(x + 0.5f - size * 0.5f);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(edge + 0.5f) * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
