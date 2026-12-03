using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Habillage « océan » des menus de la borne : palette (abysses, cyan sonar, écume, or), sprites générés par code
/// (coins arrondis, halo, dégradé, bulles, anneaux et balayage de sonar) et fond animé OceanBackdrop.
/// Rien n'est stocké dans le projet : les textures sont créées au premier usage.
/// </summary>
public static class OceanUI
{
    public static readonly Color Abyss = new Color(0.01f, 0.07f, 0.14f, 1f);
    public static readonly Color Deep = new Color(0.02f, 0.18f, 0.28f, 1f);
    public static readonly Color Shallow = new Color(0.05f, 0.42f, 0.52f, 1f);
    public static readonly Color Cyan = new Color(0.35f, 0.92f, 1f, 1f);
    /// <summary>Blanc des textes ; TextDim pour les textes secondaires (assez peu saturé pour échapper à OceanTextTint).</summary>
    public static readonly Color Text = new Color(0.97f, 0.99f, 1f, 1f);
    public static readonly Color TextDim = new Color(0.82f, 0.84f, 0.86f, 1f);
    public static readonly Color Foam = new Color(0.86f, 0.97f, 1f, 1f);
    public static readonly Color Muted = new Color(0.5f, 0.78f, 0.88f, 1f);
    public static readonly Color Gold = new Color(1f, 0.82f, 0.35f, 1f);
    public static readonly Color Dim = new Color(0.05f, 0.17f, 0.30f, 1f);
    /// <summary>Bleu océan profond des contours ; HullBright pour l'élément sélectionné.</summary>
    public static readonly Color Hull = new Color(0.07f, 0.30f, 0.52f, 1f);
    public static readonly Color HullBright = new Color(0.14f, 0.46f, 0.74f, 1f);

    private const int RoundedSize = 96;
    private const int RoundedRadius = 28;

    private static Sprite rounded, glow, gradient, dot, rings, sweep;

    public static Sprite Rounded => rounded != null ? rounded : rounded = MakeRounded();
    public static Sprite Glow => glow != null ? glow : glow = MakeGlow();
    /// <summary>Alpha de 0 (bas) à 1 (haut) : à teinter avec la couleur de l'Image.</summary>
    public static Sprite Gradient => gradient != null ? gradient : gradient = MakeGradient();
    public static Sprite Dot => dot != null ? dot : dot = MakeBubble();
    public static Sprite Rings => rings != null ? rings : rings = MakeRings();
    public static Sprite Sweep => sweep != null ? sweep : sweep = MakeSweep();

    /// <summary>Donne des coins arrondis (rayon en unités du Canvas, borné à la moitié du plus petit côté) à une Image pleine.</summary>
    public static Image Round(Image image, float radius)
    {
        if (image == null) return null;
        Rect rect = image.rectTransform.rect;
        float max = rect.width > 0f && rect.height > 0f ? Mathf.Min(rect.width, rect.height) * 0.5f : radius;
        radius = Mathf.Clamp(radius, 1f, max);
        image.sprite = Rounded;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = RoundedRadius / radius;
        return image;
    }

    /// <summary>Image enfant sans interaction, ancrée par fractions + marges.</summary>
    public static Image NewImage(RectTransform parent, string name, Sprite sprite, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        if (sprite == Rounded) image.type = Image.Type.Sliced;
        return image;
    }

    /// <summary>Image de taille fixe, centrée sur une position.</summary>
    public static Image NewImage(RectTransform parent, string name, Sprite sprite, Color color, Vector2 size, Vector2 position)
    {
        Image image = NewImage(parent, name, sprite, color, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        image.rectTransform.sizeDelta = size;
        image.rectTransform.anchoredPosition = position;
        return image;
    }

    /// <summary>Fond marin animé : dégradé de profondeur, halo, bulles qui montent et, en option, sonar.</summary>
    /// <param name="overscan">Débord (unités du Canvas) ajouté de chaque côté : le fond dépasse alors le panneau, par exemple pour remplir tout l'écran filmé.</param>
    public static OceanBackdrop AddBackdrop(RectTransform parent, float cornerRadius, bool sonar, int bubbles, bool behindEverything, Vector2 overscan = default, bool bubblesOnly = false)
    {
        var go = new GameObject("Ocean Backdrop", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(OceanBackdrop));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = -overscan;
        rect.offsetMax = overscan;
        if (behindEverything) rect.SetAsFirstSibling();
        var backdrop = go.GetComponent<OceanBackdrop>();
        backdrop.Build(cornerRadius, sonar, bubbles, parent.rect.height, bubblesOnly);
        return backdrop;
    }

    // ---------- Textures ----------

    private static Sprite ToSprite(Texture2D texture, Vector4 border = default)
    {
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        texture.hideFlags = HideFlags.DontSave;
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, border);
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }

    private static Texture2D NewTexture(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false);

    private static Sprite MakeRounded()
    {
        var texture = NewTexture(RoundedSize, RoundedSize);
        var pixels = new Color32[RoundedSize * RoundedSize];
        for (int y = 0; y < RoundedSize; y++)
        {
            for (int x = 0; x < RoundedSize; x++)
            {
                // Distance au coin le plus proche du carré intérieur
                float cx = Mathf.Clamp(x + 0.5f, RoundedRadius, RoundedSize - RoundedRadius);
                float cy = Mathf.Clamp(y + 0.5f, RoundedRadius, RoundedSize - RoundedRadius);
                float distance = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                byte a = (byte)(Mathf.Clamp01(RoundedRadius - distance + 0.5f) * 255f);
                pixels[y * RoundedSize + x] = new Color32(255, 255, 255, a);
            }
        }
        texture.SetPixels32(pixels);
        return ToSprite(texture, new Vector4(RoundedRadius, RoundedRadius, RoundedRadius, RoundedRadius));
    }

    private static Sprite MakeGlow()
    {
        const int size = 128;
        var texture = NewTexture(size, size);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float fall = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(fall * fall * 255f));
            }
        }
        texture.SetPixels32(pixels);
        return ToSprite(texture);
    }

    private static Sprite MakeGradient()
    {
        const int height = 64;
        var texture = NewTexture(4, height);
        for (int y = 0; y < height; y++)
        {
            float t = y / (height - 1f);
            for (int x = 0; x < 4; x++) texture.SetPixel(x, y, new Color(1f, 1f, 1f, t * t * (3f - 2f * t)));
        }
        return ToSprite(texture);
    }

    private static Sprite MakeBubble()
    {
        const int size = 64;
        var texture = NewTexture(size, size);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float edge = Mathf.Clamp01((1f - r) * size * 0.5f);
                float rim = Mathf.Clamp01((r - 0.7f) / 0.3f);
                float highlight = Mathf.Clamp01(1f - Mathf.Sqrt((dx + 0.35f) * (dx + 0.35f) + (dy - 0.35f) * (dy - 0.35f)) * 5f);
                float alpha = edge * Mathf.Clamp01(0.12f + rim * 0.7f + highlight);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }
        texture.SetPixels32(pixels);
        return ToSprite(texture);
    }

    private static Sprite MakeRings()
    {
        const int size = 256;
        var texture = NewTexture(size, size);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = 0f;
                foreach (float ring in new[] { 0.33f, 0.66f, 0.98f })
                {
                    a = Mathf.Max(a, Mathf.Clamp01(1f - Mathf.Abs(r - ring) * size * 0.35f));
                }
                a = Mathf.Max(a, Mathf.Clamp01(1f - Mathf.Min(Mathf.Abs(dx), Mathf.Abs(dy)) * size * 0.35f) * 0.5f);
                if (r > 1f) a = 0f;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        texture.SetPixels32(pixels);
        return ToSprite(texture);
    }

    private static Sprite MakeSweep()
    {
        const int size = 256;
        var texture = NewTexture(size, size);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                // Secteur de 70° qui s'éteint derrière le rayon pointant vers le haut
                float angle = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg; // 0 = haut, positif = droite
                float behind = -angle;                               // degrés derrière le rayon
                float a = behind >= 0f && behind <= 70f ? 1f - behind / 70f : 0f;
                if (r > 1f) a = 0f;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
        }
        texture.SetPixels32(pixels);
        return ToSprite(texture);
    }
}

/// <summary>
/// Passe les textes bleu ciel (cyan, turquoise, bleu clair) en blanc dans toute scène, y compris ceux créés en cours de jeu.
/// Les couleurs sombres, or, orange, rouge et vert (états) ne sont pas touchées ; la transparence est conservée.
/// </summary>
internal sealed class OceanTextTint : MonoBehaviour
{
    private float nextPass;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        var host = new GameObject("OceanTextTint") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        host.AddComponent<OceanTextTint>();
    }

    internal static bool IsSkyBlue(Color c)
    {
        Color.RGBToHSV(c, out float h, out float s, out float v);
        return h >= 0.46f && h <= 0.64f && s > 0.1f && v > 0.55f;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextPass) return;
        nextPass = Time.unscaledTime + 0.25f;
        foreach (TMPro.TMP_Text text in FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Color c = text.color;
            if (!IsSkyBlue(c)) continue;
            text.color = new Color(OceanUI.Text.r, OceanUI.Text.g, OceanUI.Text.b, c.a);
        }
    }
}

/// <summary>Fond marin animé d'un panneau (voir OceanUI.AddBackdrop). Les bulles suivent la taille du panneau.</summary>
public class OceanBackdrop : MonoBehaviour
{
    private RectTransform rect;
    private RectTransform[] bubbles;
    private float[] speeds, phases, drift;
    private RectTransform sweep;
    private Image halo;

    public void Build(float cornerRadius, bool sonar, int bubbleCount, float sizeReference = 0f, bool bubblesOnly = false)
    {
        rect = (RectTransform)transform;
        // Taille des bulles et du sonar : celle du panneau d'origine, pas du fond débordant
        float refHeight = sizeReference > 0f ? sizeReference : rect.rect.height;

        // Le fond lui-même sert de masque : bulles, sonar et dégradé restent dans les coins arrondis
        Image body = GetComponent<Image>();
        body.sprite = OceanUI.Rounded;
        body.type = Image.Type.Sliced;
        body.color = OceanUI.Abyss;
        body.raycastTarget = false;
        OceanUI.Round(body, cornerRadius);
        GetComponent<Mask>().showMaskGraphic = !bubblesOnly;
        // Fond et halo déjà posés dans la scène : seules les bulles (animées) restent à créer, masquées aux coins arrondis
        if (bubblesOnly)
        {
            BuildBubbles(bubbleCount, refHeight);
            return;
        }

        // Dégradé de profondeur : lumière turquoise en surface, abysses en bas
        OceanUI.NewImage(rect, "Depth Gradient", OceanUI.Gradient, new Color(OceanUI.Shallow.r, OceanUI.Shallow.g, OceanUI.Shallow.b, 0.55f),
            new Vector2(0f, 0.2f), Vector2.one, Vector2.zero, Vector2.zero);

        halo = OceanUI.NewImage(rect, "Halo", OceanUI.Glow, new Color(OceanUI.Cyan.r, OceanUI.Cyan.g, OceanUI.Cyan.b, 0.18f),
            new Vector2(0.1f, 0f), new Vector2(0.9f, 0.7f), Vector2.zero, Vector2.zero);

        if (sonar)
        {
            Image rings = OceanUI.NewImage(rect, "Sonar Rings", OceanUI.Rings, new Color(OceanUI.Cyan.r, OceanUI.Cyan.g, OceanUI.Cyan.b, 0.1f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rings.rectTransform.sizeDelta = Vector2.one * refHeight * 0.95f;
            Image sweepImage = OceanUI.NewImage(rect, "Sonar Sweep", OceanUI.Sweep, new Color(OceanUI.Cyan.r, OceanUI.Cyan.g, OceanUI.Cyan.b, 0.16f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            sweepImage.rectTransform.sizeDelta = rings.rectTransform.sizeDelta;
            sweep = sweepImage.rectTransform;
        }

        BuildBubbles(bubbleCount, refHeight);
    }

    private void BuildBubbles(int bubbleCount, float refHeight)
    {
        bubbles = new RectTransform[bubbleCount];
        speeds = new float[bubbleCount];
        phases = new float[bubbleCount];
        drift = new float[bubbleCount];
        for (int i = 0; i < bubbleCount; i++)
        {
            float size = Mathf.Lerp(0.012f, 0.045f, Random.value * Random.value) * refHeight;
            Image bubble = OceanUI.NewImage(rect, "Bubble", OceanUI.Dot,
                new Color(OceanUI.Foam.r, OceanUI.Foam.g, OceanUI.Foam.b, Mathf.Lerp(0.2f, 0.5f, Random.value)),
                Vector2.one * size, Vector2.zero);
            bubble.rectTransform.anchorMin = bubble.rectTransform.anchorMax = Vector2.zero;
            bubbles[i] = bubble.rectTransform;
            speeds[i] = Mathf.Lerp(0.04f, 0.14f, 1f - size / (0.045f * refHeight)) * refHeight;
            phases[i] = Random.value * 6.28f;
            drift[i] = Random.Range(0.01f, 0.03f) * rect.rect.width;
            bubbles[i].anchoredPosition = new Vector2(Random.value * rect.rect.width, Random.value * rect.rect.height);
        }
    }

    private void Update()
    {
        if (bubbles == null) return;
        float time = Time.unscaledTime;
        float width = rect.rect.width, height = rect.rect.height;

        for (int i = 0; i < bubbles.Length; i++)
        {
            Vector2 p = bubbles[i].anchoredPosition;
            p.y += speeds[i] * Time.unscaledDeltaTime;
            p.x += Mathf.Sin(time * 1.1f + phases[i]) * drift[i] * Time.unscaledDeltaTime;
            if (p.y > height + 20f)
            {
                p.y = -20f;
                p.x = Random.value * width;
            }
            bubbles[i].anchoredPosition = p;
        }

        if (sweep != null) sweep.localRotation = Quaternion.Euler(0f, 0f, -time * 60f);
        if (halo != null)
        {
            Color c = halo.color;
            c.a = 0.15f + 0.06f * Mathf.Sin(time * 0.9f);
            halo.color = c;
        }
    }
}
