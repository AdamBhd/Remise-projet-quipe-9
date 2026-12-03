using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Construction des panneaux du hub (choix du mode, aide) en Canvas World Space, aux couleurs du menu de la borne.
/// 1 unité du Canvas = 1 mm.
/// </summary>
public static class HubUI
{
    public static readonly Color PanelColor = new Color(0.02f, 0.06f, 0.07f, 0.88f);
    public static readonly Color FrameColor = new Color(0.08f, 0.35f, 0.36f, 1f);
    public static readonly Color AccentColor = new Color(0.97f, 0.99f, 1f, 1f);
    public static readonly Color TextColor = new Color(0.82f, 0.84f, 0.86f, 1f);
    public static readonly Color WarningColor = new Color(1f, 0.35f, 0.3f, 1f);

    /// <summary>Canvas World Space de la taille donnée (mm), enfant de parent, sur le layer de ce dernier.</summary>
    public static RectTransform CreateCanvas(string name, Transform parent, Vector2 sizeMm, int sortingOrder)
    {
        var canvasObject = new GameObject(name, typeof(RectTransform), typeof(Canvas));
        canvasObject.layer = parent != null ? parent.gameObject.layer : 0;
        var rect = (RectTransform)canvasObject.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = sizeMm;
        rect.localScale = Vector3.one * 0.001f;

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = sortingOrder;
        return rect;
    }

    /// <summary>Rectangle uni, ancré sur tout son parent avec une marge (mm).</summary>
    public static Image CreatePanel(string name, RectTransform parent, Color color, float inset = 0f)
    {
        var panelObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        panelObject.layer = parent.gameObject.layer;
        var rect = (RectTransform)panelObject.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.one * inset;
        rect.offsetMax = -Vector2.one * inset;

        var image = panelObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>Texte ancré entre les fractions verticales yMin et yMax de son parent, avec une marge latérale (mm).</summary>
    public static TextMeshProUGUI CreateText(string name, RectTransform parent, float fontSize, Color color,
        float yMin, float yMax, float sideMargin, TextAlignmentOptions alignment)
    {
        var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.layer = parent.gameObject.layer;
        var rect = (RectTransform)textObject.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, yMin);
        rect.anchorMax = new Vector2(1f, yMax);
        rect.offsetMin = new Vector2(sideMargin, 0f);
        rect.offsetMax = new Vector2(-sideMargin, 0f);

        var text = textObject.GetComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        return text;
    }
}
