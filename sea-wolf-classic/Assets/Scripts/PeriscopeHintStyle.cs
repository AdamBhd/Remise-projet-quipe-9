using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Habillage marin de l'écriteau « Approchez-vous du périscope » du hub (canvas « PeriscopeHint ») : hublot arrondi
/// au cadre cyan qui respire, eau profonde avec quelques bulles, titre en écume et sous-titre en cyan.
/// Appliqué au chargement de la scène : le canvas et ses textes restent ceux de la scène.
/// </summary>
public class PeriscopeHintStyle : MonoBehaviour
{
    private const string CanvasName = "PeriscopeHint";

    private Image contour;
    private Image halo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded += (scene, mode) => Apply();
        Apply();
    }

    private static void Apply()
    {
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (canvas.name != CanvasName || canvas.GetComponent<PeriscopeHintStyle>() != null) continue;
            canvas.gameObject.AddComponent<PeriscopeHintStyle>().Build((RectTransform)canvas.transform);
        }
    }

    private void Build(RectTransform root)
    {
        // Fenêtre déjà enregistrée dans la scène (Halo, Contour, Eau) : on y ajoute seulement les bulles et la pulsation
        Transform bakedContour = root.Find("Contour");
        if (bakedContour != null)
        {
            contour = bakedContour.GetComponent<Image>();
            Transform bakedHalo = root.Find("Halo");
            halo = bakedHalo != null ? bakedHalo.GetComponent<Image>() : null;
            Transform bakedWater = root.Find("Eau");
            OceanBackdrop bubbles = OceanUI.AddBackdrop(root, 33f, false, 12, false, default, true);
            var bubbleRect = (RectTransform)bubbles.transform;
            bubbleRect.offsetMin = new Vector2(3f, 3f);
            bubbleRect.offsetMax = new Vector2(-3f, -3f);
            if (bakedWater != null) bubbles.transform.SetSiblingIndex(bakedWater.GetSiblingIndex() + 1);
            return;
        }

        // L'écriteau d'origine a déjà un cadre et un fond pleins, rangés avant les textes : ils masqueraient l'habillage
        foreach (Image original in root.GetComponentsInChildren<Image>(true))
        {
            if (original.transform.parent == root && (original.name == "Frame" || original.name == "Background")) original.enabled = false;
        }

        // Du plus loin au plus proche : halo, cadre, eau animée (tous derrière les textes de la scène)
        halo = OceanUI.NewImage(root, "Halo", OceanUI.Glow, new Color(OceanUI.HullBright.r, OceanUI.HullBright.g, OceanUI.HullBright.b, 0.22f),
            Vector2.zero, Vector2.one, new Vector2(-45f, -45f), new Vector2(45f, 45f));
        contour = OceanUI.Round(OceanUI.NewImage(root, "Contour", OceanUI.Rounded, OceanUI.HullBright,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), 36f);

        OceanBackdrop water = OceanUI.AddBackdrop(root, 33f, false, 12, false);
        var waterRect = (RectTransform)water.transform;
        waterRect.offsetMin = new Vector2(3f, 3f);
        waterRect.offsetMax = new Vector2(-3f, -3f);
        water.GetComponent<Image>().color = new Color(OceanUI.Abyss.r, OceanUI.Abyss.g, OceanUI.Abyss.b, 0.92f);

        halo.transform.SetAsFirstSibling();
        contour.transform.SetSiblingIndex(1);
        water.transform.SetSiblingIndex(2);

        foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
        {
            bool title = text.name == "Title";
            text.color = title ? OceanUI.Text : OceanUI.TextDim;
            text.characterSpacing = title ? 6f : 2f;
            if (title) text.fontStyle |= FontStyles.Bold;
        }
    }

    private void Update()
    {
        if (contour == null) return;
        if (halo == null) return;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f);
        Color c = contour.color;
        c.a = Mathf.Lerp(0.55f, 1f, pulse);
        contour.color = c;
        Color h = halo.color;
        h.a = Mathf.Lerp(0.12f, 0.3f, pulse);
        halo.color = h;
    }
}
