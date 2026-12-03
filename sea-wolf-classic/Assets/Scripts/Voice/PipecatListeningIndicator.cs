using UnityEngine;

namespace SeaWolf.Voice
{
    /// <summary>
    /// Head-locked microphone in the top-right of the view while push-to-talk is held, in every scene.
    /// Lit while the agent is listening; struck through while the grip is held but the microphone cannot send
    /// (agent not connected, permission missing). Hidden otherwise. Installed by <see cref="PipecatVoiceBootstrap"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PipecatListeningIndicator : MonoBehaviour
    {
        [Tooltip("Distance from the eyes, in metres.")]
        [SerializeField] private float distance = 1.2f;
        [Tooltip("Position in the view (0..1). Kept away from the corner: in a headset the extreme corner is seen by one eye only.")]
        [SerializeField] private Vector2 viewportPosition = new Vector2(0.7f, 0.66f);
        [Tooltip("Icon diameter, in metres.")]
        [SerializeField] private float diameter = 0.11f;
        [SerializeField] private float fadeSpeed = 10f;

        private const float GlyphUnits = 48f;

        private Camera head;
        private Canvas canvas;
        private CanvasGroup group;
        private PipecatVoiceGlyph glyph;
        private float alpha;

        private void LateUpdate()
        {
            var client = PipecatVoiceClient.Instance;
            bool held = client != null && client.IsPushToTalkHeld;
            alpha = Mathf.MoveTowards(alpha, held ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);

            if (alpha <= 0f)
            {
                if (canvas != null) canvas.enabled = false;
                return;
            }
            if (!Attach()) return;

            bool listening = client.IsMicrophoneEnabled;
            glyph.SetState(client.State, listening);
            // A gentle pulse tells "listening" apart from a frozen icon.
            float pulse = listening ? 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;
            canvas.transform.localScale = Vector3.one * (diameter / GlyphUnits * pulse);
            group.alpha = alpha;
            canvas.enabled = true;
        }

        /// <summary>Follows the current main camera (each scene has its own) and its rendered layers.</summary>
        private bool Attach()
        {
            Camera main = Camera.main;
            if (main == null) return false;
            if (canvas == null) Build();
            if (head != main)
            {
                head = main;
                canvas.transform.SetParent(head.transform, false);
                canvas.transform.localRotation = Quaternion.identity;
            }
            // The periscope changes the camera's culling mask; stay on a layer it renders.
            int layer = ScreenFader.FirstRenderedLayer(head.cullingMask);
            if (canvas.gameObject.layer != layer)
            {
                canvas.gameObject.layer = layer;
                glyph.gameObject.layer = layer;
            }
            Vector3 world = head.ViewportToWorldPoint(new Vector3(viewportPosition.x, viewportPosition.y, distance));
            canvas.transform.localPosition = head.transform.InverseTransformPoint(world);
            return true;
        }

        private void Build()
        {
            var canvasObject = new GameObject("Voice Listening Indicator", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            // Below the screen fader (short.MaxValue), so fades to black still cover it.
            canvas.sortingOrder = short.MaxValue - 1;
            ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(GlyphUnits, GlyphUnits);
            group = canvasObject.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            var glyphObject = new GameObject("Microphone", typeof(RectTransform), typeof(PipecatVoiceGlyph));
            var rect = (RectTransform)glyphObject.transform;
            rect.SetParent(canvasObject.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            glyph = glyphObject.GetComponent<PipecatVoiceGlyph>();
            glyph.ShowConnection = false;
            glyph.raycastTarget = false;
            canvas.enabled = false;
        }

        private void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
        }
    }
}
