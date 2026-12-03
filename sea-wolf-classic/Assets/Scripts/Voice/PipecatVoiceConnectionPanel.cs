using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SeaWolf.Voice
{
    /// <summary>A controller-friendly address editor. Settings owns its input while this modal is open.</summary>
    public sealed class PipecatVoiceConnectionPanel : MonoBehaviour
    {
        private sealed class Control
        {
            public Button Button;
            public Image Background;
            public TextMeshProUGUI Label;
            public Vector2 Center;
            public Action Activate;
            public bool LanOnly;
        }

        private readonly List<Control> controls = new List<Control>();
        private TextMeshProUGUI title;
        private TextMeshProUGUI help;
        private TextMeshProUGUI address;
        private TextMeshProUGUI message;
        private TextMeshProUGUI footer;
        private PipecatConnectionMode mode;
        private string draftHost;
        private string errorMessage;
        private Action onClosed;
        private Keyboard keyboard;
        private int selected;
        private int openedFrame;
        private int lastActionFrame = -1;
        private bool navigationHeld;
        private bool replaceAddress;

        public bool IsOpen { get; private set; }
        private static bool IsQuestPlayer => Application.platform == RuntimePlatform.Android && !Application.isEditor;
        private static bool English => ArcadeSettings.CurrentLanguage == ArcadeSettings.Language.English;
        private static string Text(string french, string english) => English ? english : french;

        public static PipecatVoiceConnectionPanel Create(RectTransform parent)
        {
            var instance = new GameObject("Voice Agent Connection", typeof(RectTransform), typeof(PipecatVoiceConnectionPanel));
            instance.layer = parent.gameObject.layer;
            var rect = (RectTransform)instance.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var panel = instance.GetComponent<PipecatVoiceConnectionPanel>();
            panel.Build(rect);
            instance.SetActive(false);
            return panel;
        }

        public void Open(Action closed)
        {
            var config = PipecatVoiceClient.Instance != null ? PipecatVoiceClient.Instance.Config : null;
            mode = IsQuestPlayer ? PipecatConnectionMode.LocalNetwork
                : config != null ? config.connectionMode : PipecatConnectionMode.SameComputer;
            draftHost = config != null ? config.lanServerAddress ?? "" : "";
            errorMessage = null;
            onClosed = closed;
            IsOpen = true;
            openedFrame = Time.frameCount;
            lastActionFrame = -1;
            navigationHeld = true;
            replaceAddress = true;
            selected = mode == PipecatConnectionMode.LocalNetwork ? 2 : 0;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            UpdateKeyboardSubscription();
            Refresh();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            DetachKeyboard();
            var callback = onClosed;
            onClosed = null;
            gameObject.SetActive(false);
            ClearEventSelection();
            callback?.Invoke();
        }

        private void OnDisable() => DetachKeyboard();
        private void OnDestroy() => DetachKeyboard();

        public void HandleInput(Vector2 stick, bool confirm, bool back)
        {
            if (!IsOpen || Time.frameCount == openedFrame) return;
            UpdateKeyboardSubscription();
            ClearEventSelection();
            if (back) { Close(); return; }
            if (keyboard != null && mode == PipecatConnectionMode.LocalNetwork)
            {
                if (keyboard.backspaceKey.wasPressedThisFrame) { Backspace(); selected = 13; Refresh(); }
                if (keyboard.deleteKey.wasPressedThisFrame) { ClearAddress(); selected = 13; Refresh(); }
                if ((keyboard.ctrlKey.isPressed || keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed) && keyboard.vKey.wasPressedThisFrame)
                    PasteAddress();
            }
            float tilt = Mathf.Max(Mathf.Abs(stick.x), Mathf.Abs(stick.y));
            if (!navigationHeld && tilt >= 0.6f)
            {
                navigationHeld = true;
                MoveSelection(Mathf.Abs(stick.x) > Mathf.Abs(stick.y)
                    ? new Vector2(Mathf.Sign(stick.x), 0f) : new Vector2(0f, Mathf.Sign(stick.y)));
            }
            else if (navigationHeld && tilt < 0.3f) navigationHeld = false;
            if (confirm) Activate(controls[selected]);
        }

        private void UpdateKeyboardSubscription()
        {
            if (keyboard == Keyboard.current) return;
            DetachKeyboard();
            keyboard = Keyboard.current;
            if (keyboard != null) keyboard.onTextInput += OnTextInput;
        }

        private void DetachKeyboard()
        {
            if (keyboard != null) keyboard.onTextInput -= OnTextInput;
            keyboard = null;
        }

        private void OnTextInput(char character)
        {
            if (!IsOpen || Time.frameCount == openedFrame || mode != PipecatConnectionMode.LocalNetwork) return;
            if ((character >= '0' && character <= '9') || character == '.')
            {
                Append(character.ToString());
                selected = 13; // Enter applies a typed address; controller keypad presses retain their own focus.
                Refresh();
            }
        }

        private void Append(string value)
        {
            if (replaceAddress) draftHost = "";
            replaceAddress = false;
            if (draftHost.Length + value.Length <= 15) draftHost += value;
            errorMessage = null;
            Refresh();
        }

        private void Backspace()
        {
            draftHost = replaceAddress || draftHost.Length == 0 ? "" : draftHost.Substring(0, draftHost.Length - 1);
            replaceAddress = false;
            errorMessage = null;
            Refresh();
        }

        private void ClearAddress()
        {
            draftHost = "";
            replaceAddress = false;
            errorMessage = null;
            Refresh();
        }

        private void PasteAddress()
        {
            string value = GUIUtility.systemCopyBuffer?.Trim() ?? "";
            if (value.Length > 15) return;
            foreach (char c in value) if ((c < '0' || c > '9') && c != '.') return;
            draftHost = value;
            replaceAddress = false;
            errorMessage = null;
            selected = 13;
            Refresh();
        }

        private void SelectMode(PipecatConnectionMode selectedMode)
        {
            if (IsQuestPlayer && selectedMode == PipecatConnectionMode.SameComputer) return;
            mode = selectedMode;
            replaceAddress = true;
            errorMessage = null;
        }

        private void Apply()
        {
            var client = PipecatVoiceClient.Instance;
            if (client == null)
            {
                errorMessage = Text("L'agent vocal démarre. Réessayer dans un instant.", "The voice service is starting. Try again shortly.");
                return;
            }
            if (!client.TrySetConnection(mode, draftHost, out string error))
            {
                errorMessage = Loc.Tr(error);
                return;
            }
            Close();
        }

        private void Activate(Control control)
        {
            if (!IsOpen || Time.frameCount == openedFrame || lastActionFrame == Time.frameCount || !control.Button.interactable) return;
            lastActionFrame = Time.frameCount;
            selected = controls.IndexOf(control);
            ClearEventSelection();
            control.Activate();
            if (IsOpen) Refresh();
        }

        private void MoveSelection(Vector2 direction)
        {
            Vector2 origin = controls[selected].Center;
            float best = float.PositiveInfinity;
            int next = selected;
            for (int i = 0; i < controls.Count; i++)
            {
                if (!controls[i].Button.gameObject.activeInHierarchy || !controls[i].Button.interactable) continue;
                Vector2 difference = controls[i].Center - origin;
                float forward = Vector2.Dot(difference, direction);
                if (forward <= 1f) continue;
                float cross = Mathf.Abs(difference.x * direction.y - difference.y * direction.x);
                float score = forward + 3f * cross;
                if (score < best) { best = score; next = i; }
            }
            selected = next;
            Refresh();
        }

        private void Refresh()
        {
            title.text = Text("AGENT VOCAL", "VOICE AGENT");
            help.text = Text("Adresse IPv4 du laptop Pipecat, sans http:// ni port. La saisie remplace l'adresse sélectionnée.",
                "Pipecat laptop IPv4 address, without http:// or a port. Typing replaces the selected address.");
            address.text = mode == PipecatConnectionMode.SameComputer ? "127.0.0.1"
                : string.IsNullOrEmpty(draftHost) ? Text("Adresse IP du laptop", "Laptop IP address") : draftHost;
            address.color = string.IsNullOrEmpty(draftHost) && mode == PipecatConnectionMode.LocalNetwork
                ? HubUI.TextColor : HubUI.AccentColor;
            message.text = errorMessage ?? Text("Appliquer enregistre l'adresse et reconnecte l'agent.", "Apply saves the address and reconnects the agent.");
            message.color = errorMessage == null ? HubUI.TextColor : HubUI.WarningColor;
            footer.text = Text("Joystick / flèches : choisir    A / gâchette / Entrée : valider    B / Échap : annuler",
                "Stick / arrows: choose    A / trigger / Enter: confirm    B / Escape: cancel");
            controls[0].Label.text = Text("Même ordinateur", "Same computer");
            controls[1].Label.text = Text("Quest vers laptop (LAN)", "Quest to laptop (LAN)");
            controls[5].Label.text = Text("Effacer un chiffre", "Backspace");
            controls[9].Label.text = Text("Tout effacer", "Clear address");
            controls[13].Label.text = Text("Appliquer et connecter", "Apply and connect");
            controls[17].Label.text = Text("Annuler", "Cancel");
            for (int i = 0; i < controls.Count; i++)
            {
                Control control = controls[i];
                control.Button.interactable = !control.LanOnly || mode == PipecatConnectionMode.LocalNetwork;
                bool activeMode = i == 0 && mode == PipecatConnectionMode.SameComputer || i == 1 && mode == PipecatConnectionMode.LocalNetwork;
                control.Background.color = i == selected ? new Color(0.12f, 0.37f, 0.38f, 1f)
                    : activeMode ? new Color(0.07f, 0.25f, 0.27f, 1f) : new Color(0.035f, 0.115f, 0.13f, 1f);
                control.Label.color = !control.Button.interactable ? new Color(0.3f, 0.4f, 0.41f)
                    : i == selected || activeMode ? HubUI.AccentColor : HubUI.TextColor;
            }
        }

        private void Build(RectTransform parent)
        {
            HubUI.CreatePanel("Background", parent, new Color(0.018f, 0.055f, 0.065f, 1f)).raycastTarget = true;
            title = CreateText("Title", parent, new Vector2(60f, -32f), new Vector2(1380f, 70f), 54f);
            help = CreateText("Help", parent, new Vector2(60f, -110f), new Vector2(1380f, 55f), 27f);
            AddControl(parent, "Same Computer", new Vector2(60f, -180f), new Vector2(680f, 74f),
                () => SelectMode(PipecatConnectionMode.SameComputer));
            AddControl(parent, "Local Network", new Vector2(760f, -180f), new Vector2(680f, 74f),
                () => SelectMode(PipecatConnectionMode.LocalNetwork));
            if (IsQuestPlayer)
            {
                controls[0].Button.gameObject.SetActive(false);
                var lan = (RectTransform)controls[1].Button.transform;
                lan.anchoredPosition = new Vector2(60f, -180f);
                lan.sizeDelta = new Vector2(1380f, 74f);
                controls[1].Center = new Vector2(750f, -217f);
            }
            var field = new GameObject("Current Address", typeof(RectTransform), typeof(Image));
            field.layer = parent.gameObject.layer;
            var fieldRect = (RectTransform)field.transform;
            fieldRect.SetParent(parent, false);
            Place(fieldRect, new Vector2(60f, -278f), new Vector2(1380f, 78f));
            field.GetComponent<Image>().color = new Color(0.035f, 0.115f, 0.13f, 1f);
            field.GetComponent<Image>().raycastTarget = false;
            address = CreateText("Address", fieldRect, new Vector2(25f, 0f), new Vector2(1330f, 78f), 47f);
            address.textWrappingMode = TextWrappingModes.NoWrap;
            address.overflowMode = TextOverflowModes.Ellipsis;
            message = CreateText("Feedback", parent, new Vector2(60f, -365f), new Vector2(1380f, 48f), 27f);
            string[] digits = { "1", "2", "3", "4", "5", "6", "7", "8", "9", ".", "0", "" };
            for (int row = 0; row < 4; row++)
            {
                for (int column = 0; column < 3; column++)
                {
                    string digit = digits[row * 3 + column];
                    AddControl(parent, digit.Length == 0 ? "Reserved" : digit,
                        new Vector2(60f + column * 350f, -425f - row * 99f), new Vector2(330f, 84f),
                        () => Append(digit), true);
                    if (digit.Length == 0) controls[controls.Count - 1].Button.gameObject.SetActive(false);
                }
                Action action = row == 0 ? (Action)Backspace : row == 1 ? ClearAddress : row == 2 ? Apply : Close;
                AddControl(parent, "Action", new Vector2(1110f, -425f - row * 99f), new Vector2(330f, 84f), action, row < 2);
            }
            footer = CreateText("Controls", parent, new Vector2(60f, -832f), new Vector2(1380f, 45f), 25f);
        }

        private void AddControl(RectTransform parent, string label, Vector2 position, Vector2 size, Action action, bool lanOnly = false)
        {
            var instance = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            instance.layer = parent.gameObject.layer;
            var rect = (RectTransform)instance.transform;
            rect.SetParent(parent, false);
            Place(rect, position, size);
            var control = new Control {
                Button = instance.GetComponent<Button>(), Background = instance.GetComponent<Image>(),
                Center = position + new Vector2(size.x * 0.5f, -size.y * 0.5f), Activate = action, LanOnly = lanOnly
            };
            control.Label = CreateText("Label", rect, Vector2.zero, size, label.Length > 1 ? 31f : 43f);
            control.Label.alignment = TextAlignmentOptions.Center;
            control.Label.text = label;
            control.Button.transition = Selectable.Transition.None;
            control.Button.navigation = new Navigation { mode = Navigation.Mode.None };
            control.Button.onClick.AddListener(() => Activate(control));
            controls.Add(control);
        }

        private static TextMeshProUGUI CreateText(string name, RectTransform parent, Vector2 position, Vector2 size, float fontSize)
        {
            var instance = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            instance.layer = parent.gameObject.layer;
            var rect = (RectTransform)instance.transform;
            rect.SetParent(parent, false);
            Place(rect, position, size);
            var text = instance.GetComponent<TextMeshProUGUI>();
            text.fontSize = fontSize;
            text.color = HubUI.TextColor;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.richText = false;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void ClearEventSelection()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
    }
}