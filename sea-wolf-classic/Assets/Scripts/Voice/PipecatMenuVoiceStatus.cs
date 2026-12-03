using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SeaWolf.Voice
{
    /// <summary>
    /// Fixed voice indicators on the launcher's help row: microphone state and push-to-talk key in the
    /// lower-left, connection to the SeaWolf agent in the lower-right. Non-interactive; lives in the menu canvas
    /// (1 unit = 1 mm) and therefore fades with the carousel view.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PipecatMenuVoiceStatus : MonoBehaviour
    {
        private const float BlockWidth = 330f;
        private const float BlockHeight = 64f;
        private static readonly Color LabelColor = new Color(0.55f, 0.7f, 0.72f);

        private PipecatVoiceGlyph microphoneGlyph;
        private TextMeshProUGUI microphoneText;
        private TextMeshProUGUI agentText;
        private PipecatVoiceSurface agentLight;
        private string previousMicrophone;
        private string previousAgent;
        private Color previousAgentColor;

        /// <summary>Adds the indicators to <paramref name="parent"/>, vertically centred on <paramref name="rowY"/>.</summary>
        public static PipecatMenuVoiceStatus Attach(RectTransform parent, float rowY, TMP_FontAsset font)
        {
            var status = parent.GetComponent<PipecatMenuVoiceStatus>();
            if (status == null) status = parent.gameObject.AddComponent<PipecatMenuVoiceStatus>();
            status.Build(parent, rowY, font);
            return status;
        }

        private void Build(RectTransform parent, float rowY, TMP_FontAsset font)
        {
            if (microphoneGlyph != null) return;
            float halfWidth = parent.rect.width * 0.5f;

            // Lower-left: microphone + push-to-talk key
            var left = CreateBlock("Voice Microphone", parent, new Vector2(-halfWidth, rowY), new Vector2(0f, 0.5f));
            var glyphObject = new GameObject("Microphone", typeof(RectTransform), typeof(PipecatVoiceGlyph));
            glyphObject.layer = left.gameObject.layer;
            var glyphRect = (RectTransform)glyphObject.transform;
            glyphRect.SetParent(left, false);
            glyphRect.anchorMin = glyphRect.anchorMax = glyphRect.pivot = new Vector2(0f, 0.5f);
            glyphRect.sizeDelta = new Vector2(48f, 48f);
            glyphRect.localScale = Vector3.one * 1.25f;
            microphoneGlyph = glyphObject.GetComponent<PipecatVoiceGlyph>();
            microphoneGlyph.ShowConnection = false;
            microphoneGlyph.raycastTarget = false;
            microphoneText = CreateText("State", left, font, 24f, HubUI.TextColor, 74f, 0.5f, 1f, TextAlignmentOptions.BottomLeft);
            var key = CreateText("Key", left, font, 18f, LabelColor, 74f, 0f, 0.5f, TextAlignmentOptions.TopLeft);
            key.text = Loc.Tr("<color=#FFFFFF>GRIP DROIT</color> : PARLER");

            // Lower-right: SeaWolf agent connection
            var right = CreateBlock("Voice Agent", parent, new Vector2(halfWidth, rowY), new Vector2(1f, 0.5f));
            var label = CreateText("Label", right, font, 18f, LabelColor, 0f, 0.5f, 1f, TextAlignmentOptions.BottomRight);
            label.text = "AGENT SEAWOLF";
            label.characterSpacing = 4f;
            agentText = CreateText("State", right, font, 24f, HubUI.TextColor, 26f, 0f, 0.5f, TextAlignmentOptions.TopRight);
            agentText.enableAutoSizing = true;
            agentText.fontSizeMin = 19f;
            agentText.fontSizeMax = 24f;
            var lightObject = new GameObject("Light", typeof(RectTransform), typeof(PipecatVoiceSurface));
            lightObject.layer = right.gameObject.layer;
            var lightRect = (RectTransform)lightObject.transform;
            lightRect.SetParent(right, false);
            lightRect.anchorMin = lightRect.anchorMax = lightRect.pivot = new Vector2(1f, 0.25f);
            lightRect.sizeDelta = new Vector2(16f, 16f);
            lightRect.anchoredPosition = new Vector2(0f, 2f);
            agentLight = lightObject.GetComponent<PipecatVoiceSurface>();
            agentLight.raycastTarget = false;

            previousMicrophone = previousAgent = null;
            Refresh();
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            if (microphoneGlyph == null) return;
            var client = PipecatVoiceClient.Instance;
            var state = client != null ? client.State : VoiceConnectionState.Connecting;
            if (state == VoiceConnectionState.Unconfigured && client != null && client.DiagnosticCode == "configuration")
                state = VoiceConnectionState.Connecting;
            bool ready = state == VoiceConnectionState.Ready;
            bool microphone = ready && client.IsMicrophoneEnabled;
            microphoneGlyph.SetState(state, microphone);

            string microphoneState = MicrophoneText(client, ready, microphone);
            if (microphoneState != previousMicrophone)
            {
                microphoneText.text = microphoneState;
                microphoneText.color = microphone ? HubUI.AccentColor : HubUI.TextColor;
                previousMicrophone = microphoneState;
            }

            if (!PipecatVoiceGlyph.TryGetLanguageStatus(client, out string agentState, out Color agentColor))
            {
                agentState = AgentText(client, state);
                agentColor = PipecatVoiceGlyph.ConnectionColor(state);
            }
            if (agentState != previousAgent || agentColor != previousAgentColor)
            {
                agentText.text = agentState;
                agentText.color = agentColor;
                var border = agentColor;
                border.a = 0.5f;
                agentLight.SetStyle(agentColor, border, 8f);
                previousAgent = agentState;
                previousAgentColor = agentColor;
            }
        }

        private static string MicrophoneText(PipecatVoiceClient client, bool ready, bool microphone)
        {
            if (client != null && client.DiagnosticCode?.StartsWith("microphone.permission", System.StringComparison.Ordinal) == true)
                return Loc.Tr("AUTORISER LE MICRO");
            if (!ready) return Loc.Tr("MICRO INDISPONIBLE");
            return Loc.Tr(microphone ? "MICRO ACTIF" : "MICRO COUPÉ");
        }

        private static string AgentText(PipecatVoiceClient client, VoiceConnectionState state)
        {
            switch (state)
            {
                case VoiceConnectionState.Ready: return Loc.Tr("CONNECTÉ");
                case VoiceConnectionState.WaitingForAgent: return Loc.Tr("PRÉPARATION…");
                case VoiceConnectionState.Reconnecting: return Loc.Tr("RECONNEXION…");
                case VoiceConnectionState.Connecting:
                case VoiceConnectionState.Negotiating: return Loc.Tr("CONNEXION…");
                case VoiceConnectionState.Unconfigured:
                    return client != null && client.DiagnosticCode == "configuration.invalid" ? Loc.Tr("ADRESSE À CONFIGURER") : Loc.Tr("NON CONFIGURÉ");
                default: return Loc.Tr("DÉCONNECTÉ");
            }
        }

        private static RectTransform CreateBlock(string name, RectTransform parent, Vector2 position, Vector2 pivot)
        {
            var block = new GameObject(name, typeof(RectTransform));
            block.layer = parent.gameObject.layer;
            var rect = (RectTransform)block.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(BlockWidth, BlockHeight);
            return rect;
        }

        /// <summary>Text spanning the block horizontally (minus <paramref name="leftInset"/>/<paramref name="rightInset"/>) between two vertical fractions.</summary>
        private static TextMeshProUGUI CreateText(string name, RectTransform parent, TMP_FontAsset font, float size, Color color,
            float inset, float yMin, float yMax, TextAlignmentOptions alignment)
        {
            bool rightAligned = alignment == TextAlignmentOptions.TopRight || alignment == TextAlignmentOptions.BottomRight;
            var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.layer = parent.gameObject.layer;
            var rect = (RectTransform)textObject.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, yMin);
            rect.anchorMax = new Vector2(1f, yMax);
            rect.offsetMin = new Vector2(rightAligned ? 0f : inset, 0f);
            rect.offsetMax = new Vector2(rightAligned ? -inset : 0f, 0f);
            var text = textObject.GetComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }
    }
}
