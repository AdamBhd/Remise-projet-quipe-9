using UnityEngine;
using UnityEngine.UI;

namespace SeaWolf.Voice
{
    /// <summary>Mesh icons remain crisp without emoji fonts, textures, or platform-specific assets.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PipecatVoiceGlyph : MaskableGraphic
    {
        private VoiceConnectionState state = VoiceConnectionState.Connecting;
        private bool microphone;
        private bool showConnection = true;

        /// <summary>When false, the ring and light only reflect the microphone (connection is shown elsewhere).</summary>
        public bool ShowConnection
        {
            get => showConnection;
            set { if (showConnection == value) return; showConnection = value; SetVerticesDirty(); }
        }

        public static bool IsConnecting(VoiceConnectionState connection) =>
            connection == VoiceConnectionState.Connecting || connection == VoiceConnectionState.Negotiating ||
            connection == VoiceConnectionState.WaitingForAgent || connection == VoiceConnectionState.Reconnecting;

        public static Color ConnectionColor(VoiceConnectionState connection) =>
            connection == VoiceConnectionState.Ready ? new Color(0.26f, 0.91f, 0.56f) :
            IsConnecting(connection) ? new Color(1f, 0.77f, 0.22f) : new Color(1f, 0.32f, 0.3f);

        internal static bool TryGetLanguageStatus(PipecatVoiceClient client, out string text, out Color color)
        {
            text = null;
            color = default;
            if (client == null || !client.IsReady) return false;

            switch (client.LanguageState)
            {
                case VoiceLanguageState.Checking:
                    text = Loc.Tr("PRÉPARATION…");
                    color = ConnectionColor(VoiceConnectionState.WaitingForAgent);
                    return true;
                case VoiceLanguageState.Switching:
                    text = Loc.T("CHANGEMENT DE LANGUE…", "SWITCHING LANGUAGE…");
                    color = ConnectionColor(VoiceConnectionState.WaitingForAgent);
                    return true;
                case VoiceLanguageState.Legacy:
                    text = Loc.T("LANGUE NON SYNCHRONISÉE", "LANGUAGE NOT SYNCED");
                    color = ConnectionColor(VoiceConnectionState.WaitingForAgent);
                    return true;
                case VoiceLanguageState.Unavailable:
                    text = Loc.T("LANGUE INDISPONIBLE", "LANGUAGE UNAVAILABLE");
                    color = ConnectionColor(VoiceConnectionState.Unavailable);
                    return true;
                default:
                    return false;
            }
        }

        public void SetState(VoiceConnectionState connection, bool microphoneEnabled)
        {
            bool sending = connection == VoiceConnectionState.Ready && microphoneEnabled;
            if (state == connection && microphone == sending) return;
            state = connection;
            microphone = sending;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var center = rectTransform.rect.center;
            Color signal = showConnection ? ConnectionColor(state)
                : microphone ? ConnectionColor(VoiceConnectionState.Ready) : new Color(0.4f, 0.52f, 0.54f);
            var plate = Color.Lerp(new Color(0.025f, 0.065f, 0.075f), signal, 0.1f);
            var ink = microphone ? new Color(0.92f, 1f, 0.98f) : new Color(0.68f, 0.79f, 0.8f);
            VoiceBadgeMesh.Disc(mesh, center, 23f, plate);
            // An open ring distinguishes an in-progress connection even without color.
            bool open = showConnection && IsConnecting(state);
            float start = open ? Mathf.PI * 0.25f : 0f;
            float end = open ? Mathf.PI * 1.75f : Mathf.PI * 2f;
            VoiceBadgeMesh.Arc(mesh, center, 21.5f, start, end, 1.5f, signal);
            VoiceBadgeMesh.RoundedRectangle(mesh, new Rect(center.x - 4f, center.y + 1f, 8f, 14f), 4f, ink);
            VoiceBadgeMesh.Arc(mesh, center + new Vector2(0f, 2f), 10f, Mathf.PI, Mathf.PI * 2f, 1.7f, ink);
            VoiceBadgeMesh.Line(mesh, center + new Vector2(-10f, 2f), center + new Vector2(-10f, 6f), 1.7f, ink);
            VoiceBadgeMesh.Line(mesh, center + new Vector2(10f, 2f), center + new Vector2(10f, 6f), 1.7f, ink);
            VoiceBadgeMesh.Line(mesh, center + new Vector2(0f, -8f), center + new Vector2(0f, -14f), 1.7f, ink);
            VoiceBadgeMesh.Line(mesh, center + new Vector2(-5f, -14f), center + new Vector2(5f, -14f), 1.7f, ink);
            if (!microphone)
            {
                var from = center + new Vector2(-11f, -14f);
                var to = center + new Vector2(11f, 15f);
                VoiceBadgeMesh.Line(mesh, from, to, 5f, plate);
                VoiceBadgeMesh.Line(mesh, from, to, 2.3f, new Color(0.9f, 0.96f, 0.96f));
            }
            if (!showConnection) return;
            var lightCenter = center + new Vector2(17f, -16f);
            VoiceBadgeMesh.Disc(mesh, lightCenter, 5f, new Color(0.018f, 0.045f, 0.055f));
            VoiceBadgeMesh.Disc(mesh, lightCenter, 3.5f, signal);
        }
    }

    /// <summary>Rounded surfaces use the same UI mesh as the icons; no imported sprites.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PipecatVoiceSurface : MaskableGraphic
    {
        private Color fill = new Color(0.018f, 0.045f, 0.055f, 0.97f);
        private Color border = HubUI.FrameColor;
        private float radius = 12f;

        public void SetStyle(Color background, Color outline, float cornerRadius)
        {
            if (fill == background && border == outline && Mathf.Approximately(radius, cornerRadius)) return;
            fill = background; border = outline; radius = cornerRadius;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            VoiceBadgeMesh.RoundedRectangle(mesh, rect, radius, border);
            rect.xMin += 1f; rect.xMax -= 1f; rect.yMin += 1f; rect.yMax -= 1f;
            VoiceBadgeMesh.RoundedRectangle(mesh, rect, Mathf.Max(0f, radius - 1f), fill);
        }
    }

    internal static class VoiceBadgeMesh
    {
        public static void RoundedRectangle(VertexHelper mesh, Rect rect, float radius, Color32 color)
        {
            if (rect.width <= 0f || rect.height <= 0f) return;
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(rect.width, rect.height) * 0.5f);
            int first = mesh.currentVertCount;
            mesh.AddVert(rect.center, color, Vector2.zero);
            var corners = new[] {
                new Vector2(rect.xMax - radius, rect.yMax - radius),
                new Vector2(rect.xMin + radius, rect.yMax - radius),
                new Vector2(rect.xMin + radius, rect.yMin + radius),
                new Vector2(rect.xMax - radius, rect.yMin + radius)
            };
            const int cornerSegments = 8;
            for (int corner = 0; corner < 4; corner++)
                for (int index = 0; index <= cornerSegments; index++)
                {
                    float angle = (corner + index / (float)cornerSegments) * Mathf.PI * 0.5f;
                    mesh.AddVert(corners[corner] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color, Vector2.zero);
                }
            int count = mesh.currentVertCount - first - 1;
            for (int index = 0; index < count; index++)
                mesh.AddTriangle(first, first + 1 + index, first + 1 + (index + 1) % count);
        }

        public static void Disc(VertexHelper mesh, Vector2 center, float radius, Color32 color)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(center, color, Vector2.zero);
            const int segments = 40;
            for (int index = 0; index <= segments; index++)
            {
                float angle = index * Mathf.PI * 2f / segments;
                mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color, Vector2.zero);
                if (index > 0) mesh.AddTriangle(first, first + index, first + index + 1);
            }
        }

        public static void Arc(VertexHelper mesh, Vector2 center, float radius, float start, float end, float width, Color32 color)
        {
            int first = mesh.currentVertCount;
            const int segments = 48;
            for (int index = 0; index <= segments; index++)
            {
                float angle = Mathf.Lerp(start, end, index / (float)segments);
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(center + direction * (radius - width * 0.5f), color, Vector2.zero);
                mesh.AddVert(center + direction * (radius + width * 0.5f), color, Vector2.zero);
                if (index == 0) continue;
                int current = first + index * 2;
                mesh.AddTriangle(current - 2, current - 1, current);
                mesh.AddTriangle(current, current - 1, current + 1);
            }
        }

        public static void Line(VertexHelper mesh, Vector2 start, Vector2 end, float width, Color32 color)
        {
            Vector2 offset = new Vector2(-(end - start).y, (end - start).x).normalized * (width * 0.5f);
            int first = mesh.currentVertCount;
            mesh.AddVert(start - offset, color, Vector2.zero);
            mesh.AddVert(start + offset, color, Vector2.zero);
            mesh.AddVert(end + offset, color, Vector2.zero);
            mesh.AddVert(end - offset, color, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
