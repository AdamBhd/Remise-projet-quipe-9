using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Fondu au noir compatible casque XR : un panneau noir (Canvas World Space) collé juste devant la caméra.
/// À placer sur la Main Camera. Masque les chargements de scène et les recentrages de la vue.
/// </summary>
[RequireComponent(typeof(Camera))]
public class ScreenFader : MonoBehaviour
{
    [Header("Fondu d'ouverture")]
    [Tooltip("Démarre au noir puis révèle la scène")]
    [SerializeField] private bool fadeInOnStart = true;
    [SerializeField] private float fadeInDelay = 0.2f;
    [SerializeField] private float fadeInDuration = 0.5f;

    [Header("Apparence")]
    [SerializeField] private Color fadeColor = Color.black;

    private Camera cam;
    private Image overlay;

    public float Alpha => overlay != null ? overlay.color.a : 0f;

    /// <summary>Renvoie le ScreenFader de la caméra (ajouté, transparent, s'il est absent).</summary>
    public static ScreenFader ForCamera(Camera cam)
    {
        if (cam == null) return null;

        ScreenFader fader = cam.GetComponent<ScreenFader>();
        if (fader == null)
        {
            fader = cam.gameObject.AddComponent<ScreenFader>();
            fader.fadeInOnStart = false;
            fader.SetAlpha(0f);
        }
        return fader;
    }

    /// <summary>
    /// Fondu au noir sur la caméra principale, puis chargement asynchrone de la scène.
    /// Dans le périscope, la scène y est affichée à la place du contenu actuel (voir PeriscopeView) ; hors du périscope,
    /// le menu s'ouvre dans le périscope.
    /// </summary>
    public static void LoadSceneWithFade(string sceneName, float fadeDuration)
    {
        if (PeriscopeView.TryShow(sceneName, fadeDuration)) return;
        long transition = SeaWolf.Voice.PipecatContentLifecycle.Begin(sceneName);
        sceneName = PeriscopeView.SceneToLoad(sceneName);

        ScreenFader fader = ForCamera(Camera.main);
        if (fader == null)
        {
            LoadObserved(sceneName, transition);
            return;
        }
        fader.StartCoroutine(fader.FadeOutAndLoad(sceneName, fadeDuration, transition));
    }

    private IEnumerator FadeOutAndLoad(string sceneName, float fadeDuration, long transition)
    {
        yield return FadeTo(1f, fadeDuration);
        LoadObserved(sceneName, transition);
    }

    private static void LoadObserved(string sceneName, long transition)
    {
        try {
            var operation = SceneManager.LoadSceneAsync(sceneName);
            if (operation == null) { SeaWolf.Voice.PipecatContentLifecycle.Fail(transition); return; }
            operation.completed += _ => {
                // The host is not the requested content. Its Start coroutine confirms that separately.
                if (sceneName != "PeriscopeView")
                    SeaWolf.Voice.PipecatContentLifecycle.Complete(transition, sceneName);
            };
        } catch (System.Exception) {
            SeaWolf.Voice.PipecatContentLifecycle.Fail(transition);
            throw;
        }
    }

    private void Awake()
    {
        CreateOverlay();
        SetAlpha(fadeInOnStart ? 1f : 0f);
    }

    private IEnumerator Start()
    {
        if (!fadeInOnStart) yield break;

        if (fadeInDelay > 0f) yield return new WaitForSecondsRealtime(fadeInDelay);
        yield return FadeTo(0f, fadeInDuration);
    }

    public IEnumerator FadeTo(float targetAlpha, float duration)
    {
        float startAlpha = Alpha;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            SetAlpha(Mathf.Lerp(startAlpha, targetAlpha, t / duration));
            yield return null;
        }
        SetAlpha(targetAlpha);
    }

    public void SetAlpha(float alpha)
    {
        if (overlay == null) return;

        Color color = fadeColor;
        color.a = Mathf.Clamp01(alpha);
        overlay.color = color;
        overlay.enabled = color.a > 0.001f;
    }

    /// <summary>À appeler quand le masque de rendu de la caméra change : le fondu doit rester sur un layer affiché.</summary>
    public void MatchCameraLayer()
    {
        if (overlay == null) return;

        int layer = FirstRenderedLayer(cam.cullingMask);
        overlay.canvas.gameObject.layer = layer;
        overlay.gameObject.layer = layer;
    }

    private void CreateOverlay()
    {
        cam = GetComponent<Camera>();

        var canvasObject = new GameObject("ScreenFade", typeof(RectTransform), typeof(Canvas));
        canvasObject.layer = FirstRenderedLayer(cam.cullingMask);
        canvasObject.transform.SetParent(transform, false);
        // Juste derrière le plan de clipping proche : le panneau recouvre tout le champ de vision
        canvasObject.transform.localPosition = new Vector3(0f, 0f, cam.nearClipPlane + 0.01f);

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = short.MaxValue;
        ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(4f, 4f);

        var overlayObject = new GameObject("Overlay", typeof(RectTransform), typeof(Image));
        overlayObject.layer = canvasObject.layer;
        var rect = (RectTransform)overlayObject.transform;
        rect.SetParent(canvasObject.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        overlay = overlayObject.GetComponent<Image>();
        overlay.raycastTarget = false;
    }

    // Le panneau doit être sur un layer que la caméra affiche
    internal static int FirstRenderedLayer(int cullingMask)
    {
        for (int layer = 0; layer < 32; layer++)
        {
            if ((cullingMask & (1 << layer)) != 0) return layer;
        }
        return 0;
    }
}
