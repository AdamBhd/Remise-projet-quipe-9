using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD de partie de Sea Wolf Hunt, assorti aux écrans de départ et de fin (HuntMenuScreen) : cadre cyan, fond abyssal,
/// temps restant (qui passe à l'ambre puis au rouge), score avec compteur animé et vies en cœurs.
/// Construit par code comme enfant du panneau de contrôle ; remplace l'affichage d'origine de la scène, dont les
/// rendus sont désactivés. Alimenté par HuntGameManager.
/// </summary>
public class HuntHud : MonoBehaviour
{
    private const float Width = 600f;
    private const float Height = 230f;
    private const float PunchDuration = 0.3f;

    private static readonly Color Amber = new Color(1f, 0.65f, 0.2f, 1f);
    private static readonly Color Alarm = new Color(1f, 0.3f, 0.3f, 1f);
    private static readonly Color HeartColor = new Color(1f, 0.32f, 0.42f, 1f);
    private static Sprite heartSprite;

    private TMP_FontAsset font;
    private Image border;
    private Image halo;
    private TMP_Text timeText;
    private TMP_Text scoreText;
    private Image[] hearts;
    private float timeRemaining;
    private float displayedScore;
    private int targetScore;
    private float punchStart = -10f;
    private int lastHealth = -1;
    private float damageStart = -10f;

    /// <summary>Crée le HUD sous « panel » et désactive les rendus d'origine de ce panneau.</summary>
    public static HuntHud Create(Transform panel, TMP_FontAsset font)
    {
        foreach (Renderer renderer in panel.GetComponentsInChildren<Renderer>(true))
        {
            renderer.enabled = false;
        }

        GameObject go = new GameObject("Hunt HUD");
        go.transform.SetParent(panel, false);
        go.transform.localPosition = new Vector3(0f, -0.02f, 0f);
        HuntHud hud = go.AddComponent<HuntHud>();
        hud.font = font != null ? font : TMP_Settings.defaultFontAsset;
        hud.Build();
        return hud;
    }

    /// <summary>Met à jour temps et score.</summary>
    public void Set(float remaining, int score)
    {
        timeRemaining = remaining;
        if (score != targetScore)
        {
            if (score > targetScore)
            {
                punchStart = Time.unscaledTime;
            }
            else
            {
                displayedScore = score; // nouvelle partie : remise à zéro immédiate
            }

            targetScore = score;
        }
    }

    private void OnEnable()
    {
        displayedScore = targetScore;
        lastHealth = -1;
        damageStart = -10f;
        punchStart = -10f;
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        // Temps : couleur d'urgence
        Color timeColor = HuntMenuScreen.Foam;
        if (timeRemaining <= 10f)
        {
            float blink = 0.5f + 0.5f * Mathf.Sin(now * 8f);
            timeColor = Color.Lerp(Alarm, Color.white, 0.35f * blink);
        }
        else if (timeRemaining <= 20f)
        {
            timeColor = Amber;
        }

        timeText.text = Mathf.CeilToInt(timeRemaining).ToString();
        timeText.color = timeColor;

        // Score : compteur qui rattrape la valeur réelle, avec un petit « pop » à chaque gain
        displayedScore = Mathf.MoveTowards(displayedScore, targetScore, Mathf.Max(60f, Mathf.Abs(targetScore - displayedScore) * 6f) * Time.unscaledDeltaTime);
        scoreText.text = Mathf.RoundToInt(displayedScore).ToString("N0");
        float punch = Mathf.Clamp01((now - punchStart) / PunchDuration);
        scoreText.rectTransform.localScale = Vector3.one * (1f + 0.22f * (1f - punch) * (1f - punch));

        UpdateHearts(now);
    }

    private void UpdateHearts(float now)
    {
        PlayerHealth player = PlayerHealth.Instance;
        if (player == null)
        {
            return;
        }

        if (hearts == null)
        {
            BuildHearts(player.MaxHealth);
        }

        int health = player.CurrentHealth;
        if (lastHealth >= 0 && health < lastHealth)
        {
            damageStart = now;
        }

        lastHealth = health;

        float hit = Mathf.Clamp01((now - damageStart) / 0.6f);
        float flash = 1f - hit;
        Color borderColor = Color.Lerp(new Color(HuntMenuScreen.Cyan.r, HuntMenuScreen.Cyan.g, HuntMenuScreen.Cyan.b, 0.9f),
                                       new Color(Alarm.r, Alarm.g, Alarm.b, 1f), flash);
        border.color = borderColor;
        halo.color = new Color(borderColor.r, borderColor.g, borderColor.b, Mathf.Lerp(0.14f, 0.4f, flash));

        for (int i = 0; i < hearts.Length; i++)
        {
            bool alive = i < health;
            hearts[i].color = alive ? HeartColor : new Color(0.3f, 0.45f, 0.55f, 0.28f);
            float beat = alive ? 1f + 0.05f * Mathf.Sin(now * 4f + i) : 0.85f;
            Vector2 shake = i == health && flash > 0f ? new Vector2(Mathf.Sin(now * 70f) * 6f * flash, 0f) : Vector2.zero; // le cœur perdu tremble
            hearts[i].rectTransform.localScale = Vector3.one * beat;
            hearts[i].rectTransform.anchoredPosition = HeartPosition(i, hearts.Length) + shake;
        }
    }

    // ---------- Construction ----------

    private void Build()
    {
        HuntMenuScreen.EnsureSprites();
        // « == null » (et non « ??= ») : Unity décharge les sprites créés par code au changement de scène, et la
        // référence statique devient alors un objet détruit, qui donnait des cœurs carrés (sprite vide).
        if (heartSprite == null)
        {
            heartSprite = MakeHeart(96);
        }

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        RectTransform canvasRect = (RectTransform)transform;
        canvasRect.sizeDelta = new Vector2(Width, Height);
        canvasRect.localScale = Vector3.one * 0.0005f; // le panneau parent est à l'échelle 2 : 1 unité = 1 mm

        Color cyan = HuntMenuScreen.Cyan;
        halo = HuntMenuScreen.NewImage("Glow Halo", transform, HuntMenuScreen.roundedSprite, new Color(cyan.r, cyan.g, cyan.b, 0.14f),
                                       new Vector2(Width + 22f, Height + 22f), Vector2.zero, true);
        border = HuntMenuScreen.NewImage("Border", transform, HuntMenuScreen.roundedSprite, new Color(cyan.r, cyan.g, cyan.b, 0.9f),
                                         new Vector2(Width, Height), Vector2.zero, true);
        HuntMenuScreen.NewImage("Panel", transform, HuntMenuScreen.roundedSprite, HuntMenuScreen.Abyss,
                                new Vector2(Width - 8f, Height - 8f), Vector2.zero, true);
        HuntMenuScreen.NewImage("Water Glow", transform, HuntMenuScreen.glowSprite, new Color(0.05f, 0.55f, 0.65f, 0.4f),
                                new Vector2(560f, 190f), Vector2.zero, false);
        // Colonne gauche : temps
        const float left = -150f;
        HuntMenuScreen.NewText(font, "Time Label", transform, "TEMPS", 26f, HuntMenuScreen.Muted, new Vector2(left, 62f),
                               new Vector2(260f, 36f), FontStyles.Normal, 8f);
        timeText = HuntMenuScreen.NewText(font, "Time", transform, "70", 96f, HuntMenuScreen.Foam, new Vector2(left, 0f),
                                          new Vector2(260f, 110f), FontStyles.Bold, 1f);
        // Séparateur vertical
        HuntMenuScreen.NewImage("Divider", transform, HuntMenuScreen.dotSprite, new Color(cyan.r, cyan.g, cyan.b, 0.5f),
                                new Vector2(3f, 120f), new Vector2(0f, 8f), false);

        // Colonne droite : score (les cœurs, centrés en bas, sont créés avec la santé du joueur)
        const float right = 150f;
        HuntMenuScreen.NewText(font, "Score Label", transform, "SCORE", 26f, HuntMenuScreen.Muted, new Vector2(right, 62f),
                               new Vector2(260f, 36f), FontStyles.Normal, 8f);
        scoreText = HuntMenuScreen.NewText(font, "Score", transform, "0", 96f, HuntMenuScreen.Gold, new Vector2(right, 0f),
                                           new Vector2(270f, 110f), FontStyles.Bold, 1f);
        scoreText.enableAutoSizing = true;
        scoreText.fontSizeMin = 48f;
        scoreText.fontSizeMax = 96f;
        scoreText.outlineWidth = 0.15f;
        scoreText.outlineColor = new Color32(60, 30, 0, 255);
    }

    private static Vector2 HeartPosition(int index, int count) =>
        new Vector2((index - (count - 1) * 0.5f) * 62f, -76f);

    private void BuildHearts(int count)
    {
        hearts = new Image[count];
        for (int i = 0; i < count; i++)
        {
            hearts[i] = HuntMenuScreen.NewImage("Heart", transform, heartSprite, HeartColor, Vector2.one * 50f, HeartPosition(i, count), false);
        }
    }

    private static Sprite MakeHeart(int size)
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
                        // Courbe en cœur : (x² + y² - 1)³ - x²·y³ < 0, ramenée dans [-1.3, 1.3]
                        float px = ((x + (sx + 0.5f) / samples) / size * 2f - 1f) * 1.3f;
                        float py = ((y + (sy + 0.5f) / samples) / size * 2f - 1f) * 1.3f + 0.1f;
                        float a = px * px + py * py - 1f;
                        if (a * a * a - px * px * py * py * py < 0f)
                        {
                            inside++;
                        }
                    }
                }

                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * inside / (samples * samples)));
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
